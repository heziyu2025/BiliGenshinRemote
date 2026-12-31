using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Net;
using System.Reflection;

// Only the installed copy can update itself. No URL, executable path or working
// directory comes from the embedded page, a release response or the command line.
internal static class ReleaseInstaller
{
    internal const int Success = 0, Canceled = 1, Failed = 2, ViaMirror = 3, Unavailable = 4;
    internal const int MaxBytes = 16 * 1024 * 1024;
    const string Primary = "https://github.com/" + ReleaseUpdates.Repo + "/releases/download/v";
    internal const string Mirror = "https://gh-proxy.com/";
    internal const string Second = "https://ghproxy.net/";

    internal static string Asset(string version)
    {
        if (!ReleaseUpdates.ValidVersion(version)) throw new InvalidDataException();
        return Primary + version + "/BiliGenshinRemote-" + version + "-win-x64.exe";
    }

    internal static bool AssetRedirect(Uri uri) => uri != null && uri.IsAbsoluteUri &&
        uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo == "" &&
        uri.Host == "release-assets.githubusercontent.com" &&
        uri.AbsolutePath.StartsWith("/github-production-release-asset/1509917826/", StringComparison.Ordinal);

    static byte[] Read(string url)
    {
        var request = (HttpWebRequest)WebRequest.Create(url);
        request.UserAgent = "BiliGenshinRemote-Updater";
        request.AllowAutoRedirect = false;
        request.Timeout = request.ReadWriteTimeout = 15000;
        using (var response = (HttpWebResponse)request.GetResponse())
        {
            if (response.StatusCode == HttpStatusCode.Found && url.StartsWith(Primary, StringComparison.Ordinal) &&
                Uri.TryCreate(response.Headers["Location"], UriKind.Absolute, out var asset) && AssetRedirect(asset))
                return Read(asset.AbsoluteUri);
            if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > MaxBytes)
                throw new InvalidDataException();
            using (var input = response.GetResponseStream())
            using (var output = new MemoryStream())
            {
                var chunk = new byte[32768];
                var timer = Stopwatch.StartNew();
                int n;
                while ((n = input.Read(chunk, 0, chunk.Length)) > 0)
                {
                    if (output.Length + n > MaxBytes || timer.Elapsed.TotalSeconds > 45) throw new InvalidDataException();
                    output.Write(chunk, 0, n);
                }
                if (response.ContentLength >= 0 && response.ContentLength != output.Length) throw new InvalidDataException();
                return output.ToArray();
            }
        }
    }

    static void CheckPackage(byte[] bytes, string path, string version, ReleaseUpdates.Package package)
    {
        if (bytes.Length != package.size || bytes.Length < 4096 || bytes.Length > MaxBytes || bytes[0] != 'M' || bytes[1] != 'Z')
            throw new InvalidDataException();
        using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            file.Write(bytes, 0, bytes.Length);
            file.Flush(true);
        }
        try
        {
            using (var input = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                string hex = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
                if (package.digest != "sha256:" + hex) throw new InvalidDataException();
            }
            var info = FileVersionInfo.GetVersionInfo(path);
            var identity = AssemblyName.GetAssemblyName(path);
            if (info.ProductName != "原神攻略遥控器" || info.OriginalFilename != "原神攻略遥控器.exe" ||
                identity.Name != "原神攻略遥控器" || identity.ProcessorArchitecture != ProcessorArchitecture.Amd64 ||
                identity.Version.ToString() != version + ".0" || info.FileVersion != version + ".0")
                throw new InvalidDataException();
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    // Never use the same proxy to supply both the digest and the executable.
    internal static bool Stage(string version, string path, Func<string, byte[]> fetch = null,
        Func<string, string> metadata = null)
    {
        string url = Asset(version);
        if (fetch == null) fetch = Read;
        var package = ReleaseUpdates.LatestPackage(version, out bool mirrored, metadata);
        var sources = mirrored ? new[] { "", Second } : new[] { "", Mirror, Second };
        foreach (var prefix in sources)
        {
            try
            {
                CheckPackage(fetch(prefix + url), path, version, package);
                return prefix != "";
            }
            catch (Exception ex) when (ex is WebException || ex is IOException ||
                ex is InvalidDataException || ex is BadImageFormatException)
            {
                if (File.Exists(path)) throw;
            }
        }
        throw new InvalidDataException();
    }

    internal static bool InstalledMatches(string version = null)
    {
        try
        {
            if (!ClientShortcuts.IsInstalled ||
                (File.GetAttributes(ClientShortcuts.Root) & FileAttributes.ReparsePoint) != 0 ||
                (File.GetAttributes(ClientShortcuts.Installed) & FileAttributes.ReparsePoint) != 0) return false;
            var info = FileVersionInfo.GetVersionInfo(ClientShortcuts.Installed);
            return info.ProductName == "原神攻略遥控器" && info.FileVersion == (version ?? ClientShortcuts.Version) + ".0";
        }
        catch (Exception) { return false; }
    }

    internal static int Request(string version)
    {
        if (!ReleaseUpdates.IsNewer(version, ClientShortcuts.Version) || !InstalledMatches()) return Failed;
        try
        {
            var info = new ProcessStartInfo(ClientShortcuts.Installed, "--update-shared " + version)
            {
                UseShellExecute = true, Verb = "runas", WorkingDirectory = ClientShortcuts.Root
            };
            using (var child = Process.Start(info))
            {
                child.WaitForExit();
                int result = child.ExitCode;
                if ((result == Success || result == ViaMirror) && !InstalledMatches(version)) return Failed;
                return result;
            }
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { return Canceled; }
        catch (Exception) { return Failed; }
    }

    internal static int Install(string version)
    {
        if (!ReleaseUpdates.IsNewer(version, ClientShortcuts.Version) || !InstalledMatches()) return Failed;
        string path = Path.Combine(ClientShortcuts.Root, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            bool mirror = Stage(version, path);
            if (!InstalledMatches()) return Failed;
            ClientShortcuts.ReplaceRunning(path, ClientShortcuts.Installed);
            return mirror ? ViaMirror : Success;
        }
        catch (WebException) { return Unavailable; }
        catch (InvalidDataException) { return Unavailable; }
        catch (Exception) { return Failed; }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }
    }
}
