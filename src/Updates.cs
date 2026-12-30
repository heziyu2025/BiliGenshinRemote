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
    const string Endpoint = "https://api.github.com/repos/" + Repo + "/releases/latest";
    const int MaxSize = 512 * 1024;
    readonly LocalFile file;
    public readonly UpdatePreferences Settings;
    public bool Busy { get; private set; }
    public string Current => ClientShortcuts.Version;
    public string NewVersion => IsNewer(Settings.latest, Current) ? Settings.latest : null;
    // Never use an asset URL, HTML or command provided by a release response.
    public const string Releases = "https://github.com/" + Repo + "/releases/latest";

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
            if (Busy) return "正在检查 GitHub 正式版…";
            if (Settings.failed) return "暂时无法连接 GitHub，可稍后重试";
            if (NewVersion != null) return "发现新版 v" + NewVersion;
            if (Settings.lastCheck == 0) return "从 GitHub 检查最新正式版";
            return "暂无新版 · " + new DateTime(Settings.lastCheck, DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm") + " 已检查";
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
        public bool? draft { get; set; }
        public bool? prerelease { get; set; }
    }

    internal static string Parse(string json)
    {
        if (string.IsNullOrEmpty(json) || json.Length > MaxSize) throw new InvalidDataException();
        var release = new JavaScriptSerializer { MaxJsonLength = MaxSize }.Deserialize<Release>(json);
        var tag = release?.tag_name;
        if (release?.draft != false || release.prerelease != false || string.IsNullOrEmpty(tag) ||
            !tag.StartsWith("v", StringComparison.Ordinal) || !ValidVersion(tag.Substring(1)))
            throw new InvalidDataException();
        return tag.Substring(1);
    }

    internal static string Latest()
    {
        var request = (HttpWebRequest)WebRequest.Create(Endpoint);
        request.UserAgent = "BiliGenshinRemote-UpdateCheck";
        request.Accept = "application/vnd.github+json";
        request.AllowAutoRedirect = false;
        request.Timeout = request.ReadWriteTimeout = 10000;
        using (var response = (HttpWebResponse)request.GetResponse())
        {
            if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > MaxSize)
                throw new InvalidDataException();
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                var buffer = new char[MaxSize + 1];
                int count = reader.ReadBlock(buffer, 0, buffer.Length);
                return Parse(new string(buffer, 0, count));
            }
        }
    }

    public async Task Check(Func<string> fetch)
    {
        if (Busy) return;
        Busy = true;
        try
        {
            Settings.latest = await Task.Run(fetch);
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
