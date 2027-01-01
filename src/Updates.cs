using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class UpdatePreferences
{
    public bool automatic { get; set; } = true;
    public bool autoInstall { get; set; } = true;
    public string declined { get; set; }
    public long lastAttempt { get; set; }
    public string attempted { get; set; }
    public long lastCheck { get; set; }
    public string latest { get; set; }
    public string notified { get; set; }
    public bool failed { get; set; }
    public bool viaMirror { get; set; }
    public bool hotkeys { get; set; } = true;
    public bool legacyMini { get; set; }
}

internal sealed class PluginSettings
{
    public bool resident { get; set; }
    public bool canRepair { get; set; }
    public bool simulateSingle { get; set; }
    public bool separateMini { get; set; }
    public string keyMode { get; set; }
    public string[] keyNames { get; set; }
    public object permissions { get; set; }
    public string version { get; set; }
    public string update { get; set; }
    public string latest { get; set; }
    public bool checking { get; set; }
    public bool automatic { get; set; }
    public bool autoInstall { get; set; }
    public bool installing { get; set; }
    public bool ready { get; set; }
    public bool canUpdate { get; set; }
    public bool installed { get; set; }
    public bool hotkeys { get; set; }
    public bool elevated { get; set; }
    public bool elevatedHost { get; set; }
}

internal sealed class ReleaseUpdates
{
    internal const string Repo = "heziyu2025/BiliGenshinRemote";
    internal const string Endpoint = "https://api.github.com/repos/" + Repo + "/releases/latest";
    internal const string Mirror = "https://gh-proxy.com/" + Endpoint;
    const int MaxSize = 512 * 1024;
    readonly LocalFile file;
    public readonly UpdatePreferences Settings;
    public bool Busy { get; private set; }
    public string Current => ClientShortcuts.Version;
    public string NewVersion => IsNewer(Settings.latest, Current) ? Settings.latest : null;
    // Never use an asset URL, HTML or command provided by a release response.
    public const string Releases = "https://github.com/" + Repo + "/releases/latest";
    public const string Quark = "https://pan.quark.cn/s/15999d007d9a";

    public ReleaseUpdates(string path)
    {
        file = new LocalFile(path);
        var saved = file.Read<UpdatePreferences>(p => p.lastCheck >= 0 && p.lastCheck <= DateTime.MaxValue.Ticks);
        Settings = saved.Length == 1 ? saved[0] : new UpdatePreferences();
        if (file.Warning != "") Settings.automatic = false;
    }

    public bool Save()
    {
        try { file.Write(new[] { Settings }); return true; }
        catch (Exception) { return false; }
    }

    public string Status
    {
        get
        {
            if (Busy) return "正在检查最新正式版…";
            if (Settings.failed) return NewVersion == null ? "检查失败，可直接打开夸克网盘" : "检查失败 · 上次发现 v" + NewVersion;
            if (Settings.lastCheck == 0) return "可手动检查最新正式版";
            var source = Settings.viaMirror ? " · 备用源" : "";
            if (NewVersion != null) return "发现新版 v" + NewVersion + source;
            return "暂无新版 · " + new DateTime(Settings.lastCheck, DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm") + source;
        }
    }

    public bool Due(DateTime now)
    {
        if (Busy || !Settings.automatic) return false;
        long age = now.Ticks - Settings.lastCheck;
        return Settings.lastCheck == 0 || age < 0 || age >= TimeSpan.FromHours(Settings.failed ? 1 : 24).Ticks;
    }

    internal enum Plan { None, WaitForGame, Start }
    internal Plan PlanInstall(DateTime now, bool gameRunning) =>
        !InstallDue(now) ? Plan.None : gameRunning ? Plan.WaitForGame : Plan.Start;

    internal bool InstallDue(DateTime now)
    {
        if (Busy || Settings.failed || !Settings.automatic || !Settings.autoInstall || Due(now)) return false;
        var target = NewVersion;
        if (target == null || target == Settings.declined) return false;
        return Settings.attempted != target || now.Ticks < Settings.lastAttempt ||
            now.Ticks - Settings.lastAttempt >= TimeSpan.TicksPerDay;
    }

    internal static bool ValidVersion(string v) =>
        v != null && Regex.IsMatch(v, @"\A(?:0|[1-9]\d{0,4})(?:\.(?:0|[1-9]\d{0,4})){2}\z", RegexOptions.CultureInvariant) &&
        Version.TryParse(v, out _);

    internal static bool IsNewer(string candidate, string current) =>
        ValidVersion(candidate) && ValidVersion(current) && new Version(candidate) > new Version(current);

    sealed class Release
    {
        public Package[] assets { get; set; }
        public string tag_name { get; set; }
        public string html_url { get; set; }
        public bool? draft { get; set; }
        public bool? prerelease { get; set; }
    }

    internal sealed class Package
    {
        public string name { get; set; }
        public string state { get; set; }
        public string digest { get; set; }
        public long size { get; set; }
    }

    static Release ParseRelease(string json)
    {
        if (string.IsNullOrEmpty(json) || json.Length > MaxSize) throw new InvalidDataException();
        var release = new JavaScriptSerializer { MaxJsonLength = MaxSize }.Deserialize<Release>(json);
        var tag = release?.tag_name;
        if (release?.draft != false || release.prerelease != false || string.IsNullOrEmpty(tag) ||
            !tag.StartsWith("v", StringComparison.Ordinal) || !ValidVersion(tag.Substring(1)) ||
            release.html_url != "https://github.com/" + Repo + "/releases/tag/" + tag)
            throw new InvalidDataException();
        return release;
    }

    internal static string Parse(string json) => ParseRelease(json).tag_name.Substring(1);

    internal static Package LatestPackage(string version, out bool mirror, Func<string, string> fetch)
    {
        var release = FetchLatest(out mirror, fetch);
        if (release.tag_name != "v" + version || release.assets == null) throw new InvalidDataException();
        string name = "BiliGenshinRemote-" + version + "-win-x64.exe";
        var assets = release.assets.Where(a => a?.name == name).ToArray();
        if (assets.Length != 1 || assets[0].state != "uploaded" || assets[0].size < 4096 ||
            assets[0].size > ReleaseInstaller.MaxBytes ||
            !Regex.IsMatch(assets[0].digest ?? "", @"\Asha256:[0-9a-f]{64}\z"))
            throw new InvalidDataException();
        return assets[0];
    }

    static string ReadRelease(string endpoint)
    {
        var request = (HttpWebRequest)WebRequest.Create(endpoint);
        request.UserAgent = "BiliGenshinRemote-UpdateCheck";
        request.Accept = "application/vnd.github+json";
        request.AllowAutoRedirect = false;
        request.Timeout = request.ReadWriteTimeout = 6000;
        using (var response = (HttpWebResponse)request.GetResponse())
        {
            if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > MaxSize)
                throw new InvalidDataException();
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                var buffer = new char[MaxSize + 1];
                int count = reader.ReadBlock(buffer, 0, buffer.Length);
                if (count > MaxSize) throw new InvalidDataException();
                return new string(buffer, 0, count);
            }
        }
    }

    static Release FetchLatest(out bool mirror, Func<string, string> fetch)
    {
        if (fetch == null) fetch = ReadRelease;
        mirror = false;
        try
        {
            return ParseRelease(fetch(Endpoint));
        }
        catch (Exception)
        {
            mirror = true;
            return ParseRelease(fetch(Mirror));
        }
    }

    public async Task Check(Func<string, string> fetch = null)
    {
        if (Busy) return;
        Busy = true;
        try
        {
            bool mirror = false;
            string version = await Task.Run(() => FetchLatest(out mirror, fetch).tag_name.Substring(1));
            if (mirror && IsNewer(Settings.latest, version)) throw new InvalidDataException();
            Settings.latest = version;
            Settings.viaMirror = mirror;
            Settings.failed = false;
        }
        catch (Exception) { Settings.failed = true; }
        finally
        {
            Settings.lastCheck = DateTime.UtcNow.Ticks;
            Busy = false;
            Save();
        }
    }
}
