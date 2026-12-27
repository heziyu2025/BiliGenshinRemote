using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// One entry per game, including regional executables. IDs are persistent volume journal keys.
sealed class GameInfo
{
    public readonly string Id, Name, Badge, CatalogName;
    public readonly string[] Processes, Titles;
    public string Journal => Id == "genshin" ? "audio-restore.json" : "audio-restore-" + Id + ".json";
    public string Executables => String.Join(" / ", Processes.Select(p => p + ".exe"));
    public bool SharedName => Id == "snowbreak";

    public GameInfo(string id, string name, string badge, string processes, string aliases, string catalog = null)
    {
        Id = id;
        Name = name;
        Badge = badge;
        CatalogName = catalog ?? name;
        Processes = processes.Split('|');
        Titles = (name + "|" + aliases + "|" + badge).Split('|').Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public bool MatchesSearch(string query) =>
        Executables.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
        Titles.Any(t => t.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
}

static class GameRegistry
{
    // Only Windows games with a guide by UID 431073645. Keep examples in docs/games.md.
    public static readonly GameInfo[] All =
    {
        new GameInfo("genshin", "原神", "原神", "YuanShen|GenshinImpact", "Genshin Impact"),
        new GameInfo("starrail", "崩坏：星穹铁道", "星铁", "StarRail", "崩坏星穹铁道|星穹铁道|崩铁|Honkai: Star Rail", "星穹铁道"),
        new GameInfo("endfield", "明日方舟：终末地", "终末地", "Endfield", "明日方舟终末地|Arknights: Endfield", "终末地"),
        new GameInfo("zzz", "绝区零", "绝区零", "ZenlessZoneZero", "Zenless Zone Zero"),
        new GameInfo("hi3", "崩坏3", "崩坏3", "BH3", "崩坏三|Honkai Impact 3rd"),
        new GameInfo("tof", "幻塔", "幻塔", "QRSL", "Tower of Fantasy"),
        new GameInfo("snowbreak", "尘白禁区", "尘白", "Game", "塵白禁域|Snowbreak: Containment Zone|Snowbreak"),
    };

    static readonly Dictionary<string, GameInfo> Processes = All
        .SelectMany(g => g.Processes.Select(p => new { p, g }))
        .ToDictionary(x => x.p, x => x.g, StringComparer.OrdinalIgnoreCase);
    static readonly Regex SpacedColon = new Regex(@"\s*:\s*");
    static string Normalize(string value) => SpacedColon.Replace((value ?? "").Trim().Replace('：', ':'), ":");
    static readonly Dictionary<string, GameInfo> Titles = All
        .SelectMany(g => g.Titles.Select(t => new { t = Normalize(t), g }))
        .ToDictionary(x => x.t, x => x.g, StringComparer.OrdinalIgnoreCase);
    // Prefer the longest name at the first match.
    static readonly Regex GuideTitle = new Regex(String.Join("|", Titles.Keys.OrderByDescending(k => k.Length)
        .Select(Regex.Escape)), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string GuideName(string title, string heading, out string tag)
    {
        string normalized = Normalize(heading);
        Match prefix = GuideTitle.Match(normalized);
        bool labeled = prefix.Success && prefix.Index == 0;
        tag = labeled ? normalized.Substring(prefix.Length) : heading;
        Match match = labeled ? prefix : GuideTitle.Match(Normalize(title));
        GameInfo game;
        if (match.Success && Titles.TryGetValue(match.Value, out game))
            return game.CatalogName;
        return title.Contains("提瓦特") || title.Contains("神瞳") ? "原神" : "其他";
    }

    public static GameInfo MatchProcess(string process, string title = null, string path = null)
    {
        GameInfo game;
        if (!Processes.TryGetValue(process ?? "", out game))
            return null;
        if (!game.SharedName)
            return game;
        GameInfo named;
        if (Titles.TryGetValue(Normalize(title), out named) && named == game)
            return game;
        // The generic name "Game.exe" alone does not identify Snowbreak.
        string image = (path ?? "").Replace('/', '\\');
        const string tail = @"\Game\Binaries\Win64\Game.exe";
        if (!image.EndsWith(tail, StringComparison.OrdinalIgnoreCase))
            return null;
        var folders = image.Substring(0, image.Length - tail.Length).Split('\\');
        string[] markers = new[] { "尘白禁区", "尘白禁区国际服", "Snowbreak", "SnowbreakContainmentZone", "Snowbreak Containment Zone", "SeasunSnowBreak" };
        return folders.Intersect(markers, StringComparer.OrdinalIgnoreCase).Any() ? game : null;
    }

    // Limited process queries work across elevation levels without reading game memory.
    [DllImport("kernel32.dll")]
    static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr handle, uint flags, StringBuilder path, ref int size);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
    static string Image(int pid)
    {
        var handle = OpenProcess(0x1000, false, pid);
        if (handle == IntPtr.Zero)
            return null;
        try
        {
            int size = 2048;
            var path = new StringBuilder(size);
            return QueryFullProcessImageName(handle, 0, path, ref size) ? path.ToString() : null;
        }
        finally { CloseHandle(handle); }
    }

    public static GameInfo Identify(Process process, IntPtr window = default(IntPtr))
    {
        GameInfo game;
        string name = process.ProcessName;
        if (!Processes.TryGetValue(name, out game) || !game.SharedName)
            return game;
        string title = window == IntPtr.Zero ? process.MainWindowTitle : Native.TextOf(window);
        return MatchProcess(name, title) ?? MatchProcess(name, title, Image(process.Id));
    }

    public static GameInfo FromWindow(string windowClass, string title)
    {
        GameInfo game;
        return (windowClass == "UnityWndClass" || windowClass == "UnrealWindow") &&
            Titles.TryGetValue(Normalize(title), out game) ? game : null;
    }
}
