using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

internal static class IntegrationTests
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
    }

    static async Task Updates()
    {
        Check(ReleaseUpdates.IsNewer("3.10.0", "3.9.9") && !ReleaseUpdates.IsNewer("3.0.0", "3.0.0") &&
            !ReleaseUpdates.IsNewer("2.8.3","3.0.0"), "Numerical comparison");
        const string stable = "{\"tag_name\":\"v3.10.0\",\"draft\":false,\"prerelease\":false,\"html_url\":\"https://invalid.invalid\"}";
        Check(ReleaseUpdates.Parse(stable) == "3.10.0", "Stable version");
        foreach (var bad in new[] { stable.Replace("false", "true"), stable.Replace("0\"", "0-rc.2\""),
            stable.Replace("v3.", "https://example.com/v3."), "{}", "null", new string('0', 550000) })
        {
            try { ReleaseUpdates.Parse(bad); throw new Exception("Invalid release accepted"); }
            catch (InvalidDataException) { }
        }
        var link = new ReleaseUpdates(Path.GetFullPath("qa/version.json"));
        Check(link.Due(DateTime.UtcNow), "First automatic check");
        int hits = 0;
        var check = link.Check(() => { Interlocked.Increment(ref hits); Thread.Sleep(150); return "99.1.1"; });
        await link.Check(() => { Interlocked.Increment(ref hits); return "99.2.2"; });
        await check;
        Check(hits == 1 && link.NewVersion == "99.1.1" && !link.Due(DateTime.UtcNow.AddHours(23)) &&
            link.Due(DateTime.UtcNow.AddHours(25)), "Coalesce and throttle");
        await link.Check(() => { throw new IOException("offline"); });
        Check(link.Settings.failed && link.NewVersion == "99.1.1" && !link.Due(DateTime.UtcNow.AddMinutes(10)) &&
            link.Due(DateTime.UtcNow.AddMinutes(61)), "Failure backoff and cache");
        link.Settings.automatic = false;
        link.Save();
        Check(!new ReleaseUpdates(Path.GetFullPath("qa/version.json")).Due(DateTime.UtcNow.AddDays(9)), "Preference persisted");
        Console.WriteLine("PASS stable releases, version ordering, duplicate checks, scheduling, offline updates and opt-out");
    }

    internal static void Run()
    {
        Updates().GetAwaiter().GetResult();
        var guidePath = Path.GetFullPath("qa/session.json");
        var session = new Guide(guidePath);
        session.AllowOnce();
        Check(session.IntegrationEnabled && !new Guide(guidePath).IntegrationEnabled, "One-time consent");
        var original = Remote.ClientStartInfo(false);
        var embedded = Remote.ClientStartInfo(true);
        Check(Remote.NeedsPort(true, false) && !Remote.NeedsPort(true, true) &&
            !Remote.NeedsPort(false, false) && !Remote.NeedsPort(false, true),
            "Only the first authorized launch requests an ephemeral port");
        Check(original.Arguments == "" && !embedded.UseShellExecute &&
            embedded.Arguments == "--remote-debugging-port=0 --remote-debugging-address=127.0.0.1", "Launch options");
        Check(StartupIdentity.SafeArguments(new [] { "--keys", "--install-shared", "--bili", "x", "--bili" })
            == "--from-explorer --bili", "No forwarding of arbitrary arguments");
        Check(Guide.HomeCommand("resume") && Guide.HomeCommand("star") && Guide.HomeCommand("setting") &&
            !Guide.HomeCommand("sound") && !Guide.HomeCommand("save") && !Guide.HomeCommand("main"), "Home action scope");
        Check(ClientShortcuts.Stock(original.FileName, "") && !ClientShortcuts.Stock(original.FileName,"--custom") &&
            !ClientShortcuts.Linked(original.FileName,"--bili"), "Guard custom entries");
        string path = Path.GetFullPath("qa/demo.lnk");
        string backup = Path.GetFullPath("qa/backup/demo.lnk");
        var type = Type.GetTypeFromProgID("WScript.Shell", true);
        dynamic shell = Activator.CreateInstance(type);
        dynamic shortcut = shell.CreateShortcut(path);
        shortcut.TargetPath = original.FileName;
        shortcut.Description = "Original";
        shortcut.Save();
        Check(ClientShortcuts.Change(path, backup, false) && File.Exists(backup), "Link created with backup");
        Check(ClientShortcuts.Change(path, backup, true, true) && !ClientShortcuts.Change(path, backup, false), "Idempotent");
        Check(ClientShortcuts.Change(path, backup, true), "Restore");
        dynamic restored = shell.CreateShortcut(path);
        Check(restored.Description == "Original" && ClientShortcuts.Stock(restored.TargetPath, restored.Arguments), "Restore original");
        restored.Arguments = "--custom";
        restored.Save();
        Check(!ClientShortcuts.Change(path, backup, false), "Do not replace customized links");
        Console.WriteLine("PASS local shortcut backup, activation, repeated setup, restoration and customized links");
    }
}
