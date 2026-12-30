using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class UpdatePreferences
{
    public bool automatic { get; set; } = true;
    public long lastCheck { get; set; }
    public string latest { get; set; }
    public string notified { get; set; }
    public bool failed { get; set; }
    public bool viaMirror { get; set; }
    public bool hotkeys { get; set; } = true;
}

internal sealed class PluginSettings
{
    public object permissions { get; set; }
    public string version { get; set; }
    public string update { get; set; }
    public string latest { get; set; }
    public bool checking { get; set; }
    public bool automatic { get; set; }
    public bool installed { get; set; }
    public bool hotkeys { get; set; }
    public bool elevated { get; set; }
    public bool elevatedHost { get; set; }
}

internal sealed class ReleaseUpdates
{
    const string Repo = "heziyu2025/BiliGenshinRemote";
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

    internal static bool ValidVersion(string v) =>
        v != null && Regex.IsMatch(v, @"\A(?:0|[1-9]\d{0,4})(?:\.(?:0|[1-9]\d{0,4})){2}\z", RegexOptions.CultureInvariant) &&
        Version.TryParse(v, out _);

    internal static bool IsNewer(string candidate, string current) =>
        ValidVersion(candidate) && ValidVersion(current) && new Version(candidate) > new Version(current);

    sealed class Release
    {
        public string tag_name { get; set; }
        public string html_url { get; set; }
        public bool? draft { get; set; }
        public bool? prerelease { get; set; }
    }

    internal static string Parse(string json)
    {
        if (string.IsNullOrEmpty(json) || json.Length > MaxSize) throw new InvalidDataException();
        var release = new JavaScriptSerializer { MaxJsonLength = MaxSize }.Deserialize<Release>(json);
        var tag = release?.tag_name;
        if (release?.draft != false || release.prerelease != false || string.IsNullOrEmpty(tag) ||
            !tag.StartsWith("v", StringComparison.Ordinal) || !ValidVersion(tag.Substring(1)) ||
            release.html_url != "https://github.com/" + Repo + "/releases/tag/" + tag)
            throw new InvalidDataException();
        return tag.Substring(1);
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

    public async Task Check(Func<string, string> fetch = null)
    {
        if (Busy) return;
        Busy = true;
        if (fetch == null) fetch = ReadRelease;
        try
        {
            string version;
            bool mirror = false;
            try { version = await Task.Run(() => Parse(fetch(Endpoint))); }
            catch (Exception)
            {
                mirror = true;
                version = await Task.Run(() => Parse(fetch(Mirror)));
                // A stale mirror must not clear a newer notification or report a downgrade.
                if (IsNewer(Settings.latest, version))
                    throw new InvalidDataException();
            }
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
