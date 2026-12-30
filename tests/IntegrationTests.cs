using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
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
        const string stable = "{\"tag_name\":\"v3.10.0\",\"draft\":false,\"prerelease\":false," +
            "\"html_url\":\"https://github.com/heziyu2025/BiliGenshinRemote/releases/tag/v3.10.0\"}";
        Check(ReleaseUpdates.Quark == "https://pan.quark.cn/s/15999d007d9a" &&
            ReleaseUpdates.Releases == "https://github.com/heziyu2025/BiliGenshinRemote/releases/latest", "Fixed download pages");
        Check(ReleaseUpdates.Parse(stable) == "3.10.0", "Stable version");
        foreach (var bad in new[] { stable.Replace("false", "true"), stable.Replace("0\"", "0-rc.2\""),
            stable.Replace("v3.", "https://example.com/v3."), stable.Replace("heziyu2025", "other"),
            "{}", "null", new string('0', 550000) })
        {
            try { ReleaseUpdates.Parse(bad); throw new Exception("Invalid release accepted"); }
            catch (InvalidDataException) { }
        }
        var link = new ReleaseUpdates(Path.GetFullPath("qa/version.json"));
        Check(link.Due(DateTime.UtcNow), "First automatic check");
        int hits = 0;
        var check = link.Check(url => { Interlocked.Increment(ref hits); Thread.Sleep(150); return stable.Replace("3.10.0", "99.1.1"); });
        await link.Check(url => { Interlocked.Increment(ref hits); return stable; });
        await check;
        Check(hits == 1 && link.NewVersion == "99.1.1" && !link.Due(DateTime.UtcNow.AddHours(23)) &&
            link.Due(DateTime.UtcNow.AddHours(25)), "Coalesce and throttle");
        var urls = new System.Collections.Generic.List<string>();
        await link.Check(url => {
            urls.Add(url);
            if (url == ReleaseUpdates.Endpoint) throw new System.Net.WebException("timeout");
            return stable.Replace("3.10.0", "99.1.2");
        });
        Check(urls.SequenceEqual(new[] { ReleaseUpdates.Endpoint, "https://gh-proxy.com/" + ReleaseUpdates.Endpoint }) &&
            !link.Settings.failed && link.Settings.viaMirror && link.NewVersion == "99.1.2" &&
            link.Status.Contains("备用源") && !link.Due(DateTime.UtcNow.AddHours(23)), "Mirror after timeout");
        await link.Check(url => url == ReleaseUpdates.Endpoint ? "<html>blocked</html>" : stable.Replace("3.10.0", "99.1.3"));
        Check(link.Settings.viaMirror && link.NewVersion == "99.1.3", "Mirror after malformed primary");
        await link.Check(url => url == ReleaseUpdates.Endpoint ? "{}" : stable);
        Check(link.Settings.failed && link.NewVersion == "99.1.3", "Stale mirror preserves update");
        await link.Check(url => url == ReleaseUpdates.Endpoint ? "{}" : stable.Replace("3.10.0", "99.1.4").Replace("false", "true"));
        Check(link.Settings.failed && link.NewVersion == "99.1.3", "Mirror rejects drafts and prereleases");
        await link.Check(url => stable.Replace("3.10.0", "99.1.3"));
        Check(!link.Settings.viaMirror && !link.Settings.failed, "Primary recovers");
        urls.Clear();
        await link.Check(url => { urls.Add(url); throw new IOException("offline"); });
        Check(urls.Count == 2 && link.Settings.failed && link.NewVersion == "99.1.3" && !link.Due(DateTime.UtcNow.AddMinutes(10)) &&
            link.Due(DateTime.UtcNow.AddMinutes(61)), "Failure backoff and cache");
        link.Settings.automatic = false;
        link.Save();
        Check(!new ReleaseUpdates(Path.GetFullPath("qa/version.json")).Due(DateTime.UtcNow.AddDays(9)), "Preference persisted");
        Console.WriteLine("PASS stable versions, GitHub/mirror failover, stale cache, fixed download links, scheduling and opt-out");
    }

    static void BasicHotkeys()
    {
        string uac = StartupIdentity.FallbackReason(1, true, false, false);
        Check(uac.Contains("UAC") && StartupIdentity.FallbackReason(1, false, true, false).Contains("内置管理员"),
            "Explain disabled UAC separately from built-in Administrator");
        Check(StartupIdentity.FallbackReason(0, false, false, false).Contains("读取") &&
            StartupIdentity.FallbackReason(1, false, false, false) != null, "Unknown token stays basic");
        Check(StartupIdentity.FallbackReason(2, false, false, false) == null &&
            StartupIdentity.FallbackReason(2, false, false, true).Contains("管理员身份"),
            "Try a normal restart only once");

        string prompt = Remote.ElevatedPrompt(uac, false);
        Check(prompt.Contains("允许高权限连接（推荐）") && prompt.Contains("仅使用基础热键") &&
            prompt.Contains("其他本机程序") && !Remote.ElevatedPrompt(uac, true).Contains("仅使用基础热键"),
            "Elevated disclosure, basic option and panel-only choice");

        // Exercise the real WinForms hotkey loop without changing UAC, launching Bili,
        // registering keys for a live game or reading the user's preferences.
        var prior = GameRegistry.Current.Options;
        Exception error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var none = SupportOptions.Initial();
                none.enabled = new string[0];
                GameRegistry.Apply(none);
                using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset))
                using (var app = new Remote(signal, uac))
                using (var stop = new System.Windows.Forms.Timer { Interval = 650 })
                {
                    var items = app.menu.Items.OfType<ToolStripMenuItem>().ToArray();
                    Check(!app.Visible && app.IsHandleCreated && app.Controls.Count == 0 &&
                        items.Length == 5 && items[0].Text.Contains("基础热键") && items.Last().Text == "退出",
                        "Basic mode has a hotkey handle and tray only");
                    var toggle = items.Single(i => i.Text == "启用游戏热键");
                    Check(toggle.Checked, "Hotkeys on by default");
                    toggle.PerformClick();
                    Check(!toggle.Checked, "Pause without a privileged worker signal");
                    var games = items.Single(i => i.Text.StartsWith("选择游戏"));
                    var game = (ToolStripMenuItem)games.DropDownItems[0];
                    game.PerformClick();
                    Check(GameRegistry.All.Single().Name == game.Text && none.enabled.Length == 0,
                        "Session-only preset selection");
                    game.PerformClick();
                    toggle.PerformClick();
                    Check(toggle.Checked && GameRegistry.All.Length == 0, "Resume without a guide");
                    stop.Tick += (s, e) => { stop.Stop(); items.Last().PerformClick(); };
                    stop.Start();
                    Application.Run();
                    Check(app.menu.IsDisposed, "Exit cleans up the menu and timers");
                }
            }
            catch (Exception ex) { error = ex; }
            finally { GameRegistry.Apply(prior); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Check(thread.Join(10000), "Basic hotkey loop exited");
        if (error != null) throw new Exception("Basic hotkeys", error);
        Console.WriteLine("PASS UAC fallback, restart guard, tray-only hotkeys, session game selection and clean exit");
    }

    internal static void Run()
    {
        BasicHotkeys();
        Updates().GetAwaiter().GetResult();
        var guidePath = Path.GetFullPath("qa/session.json");
        var session = new Guide(guidePath);
        session.AllowOnce();
        Check(session.IntegrationEnabled && !new Guide(guidePath).IntegrationEnabled, "One-time consent");
        string elevatedPath = Path.GetFullPath("qa/elevated.json");
        File.WriteAllText(elevatedPath + ".integration.json", "[{\"enabled\":true}]");
        File.WriteAllText(elevatedPath + ".integration.json.tmp", "untouched");
        var elevated = new Guide(elevatedPath, true);
        Check(new Guide(elevatedPath).IntegrationEnabled && !elevated.IntegrationEnabled,
            "Legacy normal consent is never silently upgraded");
        elevated.AllowOnce();
        Check(elevated.IntegrationEnabled && !new Guide(elevatedPath, true).IntegrationEnabled, "One-time high permission");
        Check(elevated.SetIntegration(true) && new Guide(elevatedPath, true).IntegrationEnabled &&
            new Guide(elevatedPath).IntegrationEnabled, "Explicit elevated consent persists");
        Check(new Guide(elevatedPath).SetIntegration(false) && !new Guide(elevatedPath, true).IntegrationEnabled &&
            !new Guide(elevatedPath).IntegrationEnabled, "Revoke both modes");
        File.WriteAllText(elevatedPath + ".integration.json", "invalid");
        Check(!new Guide(elevatedPath, true).IntegrationEnabled, "No elevated permission from stale backups");
        Check(File.ReadAllText(elevatedPath + ".integration.json.tmp") == "untouched", "Avoid fixed temp paths");
        Console.WriteLine("PASS elevated opt-in, legacy migration, session-only use, revocation and damaged preferences");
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
        string path = Path.GetFullPath("qa/哔哩哔哩.lnk");
        string backup = Path.GetFullPath("qa/backup/demo.lnk");
        using (var shortcut = new ShortcutFile(path, true))
        {
            shortcut.TargetPath = original.FileName;
            shortcut.Description = "原始快捷方式";
            shortcut.Save();
        }
        Check(ClientShortcuts.Change(path, backup, false) && File.Exists(backup), "Link created with backup");
        Check(ClientShortcuts.Change(path, backup, true, true) && !ClientShortcuts.Change(path, backup, false), "Idempotent");
        Check(ClientShortcuts.Change(path, backup, true), "Restore");
        using (var restored = new ShortcutFile(path))
        {
            Check(restored.Description == "原始快捷方式" && ClientShortcuts.Stock(restored.TargetPath, restored.Arguments), "Restore original");
            restored.Arguments = "--custom";
            restored.Save();
        }
        Check(!ClientShortcuts.Change(path, backup, false), "Do not replace customized links");
        Console.WriteLine("PASS local shortcut backup, activation, repeated setup, restoration and customized links");
    }
}
