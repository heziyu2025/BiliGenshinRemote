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
    public bool SharedName => Id == "wuwa" || Id == "snowbreak";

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
    public static readonly GameInfo[] Presets =
    {
        new GameInfo("genshin", "原神", "原神", "YuanShen|GenshinImpact", "Genshin Impact"),
        new GameInfo("starrail", "崩坏：星穹铁道", "星铁", "StarRail", "崩坏星穹铁道|星穹铁道|崩铁|Honkai: Star Rail", "星穹铁道"),
        new GameInfo("endfield", "明日方舟：终末地", "终末地", "Endfield", "明日方舟终末地|Arknights: Endfield", "终末地"),
        new GameInfo("zzz", "绝区零", "绝区零", "ZenlessZoneZero", "Zenless Zone Zero"),
        new GameInfo("hi3", "崩坏3", "崩坏3", "BH3", "崩坏三|Honkai Impact 3rd"),
        new GameInfo("wuwa", "鸣潮", "鸣潮", "Client-Win64-Shipping", "鳴潮|Wuthering Waves"),
        new GameInfo("pgr", "战双帕弥什", "战双", "PGR", "战双|Punishing: Gray Raven"),
        new GameInfo("arknights", "明日方舟", "明日方舟", "Arknights", "Arknights"),
        new GameInfo("nte", "异环", "异环", "HTGame", "異環|Neverness to Everness"),
        new GameInfo("tof", "幻塔", "幻塔", "QRSL", "Tower of Fantasy"),
        new GameInfo("nikki", "无限暖暖", "无限暖暖", "X6Game-Win64-Shipping", "Infinity Nikki"),
        new GameInfo("snowbreak", "尘白禁区", "尘白", "Game", "塵白禁域|Snowbreak: Containment Zone|Snowbreak"),
        new GameInfo("dna", "二重螺旋", "二重螺旋", "EM-Win64-Shipping", "Duet Night Abyss"),
        new GameInfo("aether", "深空之眼", "深空之眼", "AetherGazer", "Aether Gazer"),
        new GameInfo("reverse", "重返未来：1999", "重返未来", "reverse1999", "重返未来1999|Reverse: 1999"),
        new GameInfo("gfl2", "少女前线2：追放", "少前2", "GF2_Exilium", "少女前线2|少前2追放|Girls' Frontline 2: Exilium"),
        new GameInfo("nikke", "胜利女神：妮姬", "妮姬", "NIKKE", "胜利女神：新的希望|胜利女神|NIKKE"),
        new GameInfo("bluearchive", "蔚蓝档案", "蔚蓝档案", "BlueArchive", "碧蓝档案|蔚藍檔案|Blue Archive"),
        new GameInfo("onmyoji", "阴阳师", "阴阳师", "onmyoji", "Onmyoji"),
        new GameInfo("p5x", "女神异闻录：夜幕魅影", "P5X", "P5X|P5XGame", "夜幕魅影|P5X"),
        new GameInfo("uma", "赛马娘", "赛马娘", "umamusume|UmamusumePrettyDerby", "闪耀！优俊少女|ウマ娘|Umamusume: Pretty Derby"),
        new GameInfo("hbr", "炽焰天穹", "炽焰天穹", "HeavenBurnsRed", "绯染天空|Heaven Burns Red"),
        new GameInfo("limbus", "边狱巴士公司", "边狱巴士", "LimbusCompany", "Limbus Company"),
        new GameInfo("bd2", "棕色尘埃2", "棕尘2", "BrownDust II", "棕色尘埃II|Brown Dust 2|棕色塵埃2"),
        new GameInfo("starresonance", "星痕共鸣", "星痕共鸣", "StarASIA_STEAM|StarSEA_STEAM", "Blue Protocol: Star Resonance"),
        new GameInfo("stella", "星塔旅人", "星塔旅人", "StellaSora", "Stella Sora"),
        new GameInfo("shadowverse", "影之诗：Worlds Beyond", "影之诗", "ShadowverseWB", "Shadowverse: Worlds Beyond"),
        new GameInfo("masterduel", "游戏王：大师决斗", "大师决斗", "masterduel", "游戏王MD|Yu-Gi-Oh! Master Duel"),
    };

    static readonly Regex SpacedColon = new Regex(@"\s*:\s*");
    internal static string Normalize(string value) => SpacedColon.Replace((value ?? "").Trim().Replace('：', ':'), ":");

    internal sealed class Snapshot
    {
        internal readonly SupportOptions Options;
        internal readonly GameInfo[] All, Catalog;
        internal readonly Dictionary<string, GameInfo> Processes, Titles;
        internal readonly Regex GuideTitle;
        internal readonly HashSet<string> Allowed;
        internal readonly Dictionary<string, GuideCreator> Creators;
        internal Snapshot(SupportOptions options)
        {
            Options = options;
            Allowed = new HashSet<string>(options.enabled);
            Creators = options.creators.ToDictionary(c => c.uid);
            Catalog = options.Catalog();
            All = Catalog.Where(g => Allowed.Contains(g.Id)).ToArray();
            Processes = All.SelectMany(g => g.Processes.Select(p => new { p, g }))
                .ToDictionary(x => x.p, x => x.g, StringComparer.OrdinalIgnoreCase);
            Titles = Catalog.SelectMany(g => g.Titles.Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(t => new { t, g })).ToDictionary(x => x.t, x => x.g, StringComparer.OrdinalIgnoreCase);
            GuideTitle = new Regex(String.Join("|", Titles.Keys.OrderByDescending(k => k.Length)
                .Select(Regex.Escape)), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        internal object Panel() => new {
            games = Catalog.Select(g => new {
                id = g.Id, name = g.Name, badge = g.Badge, process = g.Executables,
                keywords = string.Join(" ", g.Titles), custom = g.Id.StartsWith("user_"),
                enabled = Allowed.Contains(g.Id), reminder = Options.Mode(g.Id)
            }).ToArray(),
            creators = Options.creators.Select(c => new { c.uid, c.name, c.enabled, custom = !SupportOptions.BuiltIn(c.uid) }).ToArray()
        };
    }

    static volatile Snapshot current = new Snapshot(SupportOptions.Initial());
    internal static Snapshot Current => current;
    internal static void Apply(SupportOptions options) => current = new Snapshot(options);
    public static GameInfo[] All => Current.All;
    public static bool Supports(string owner) => current.Creators.TryGetValue(owner ?? "", out var c) && c.enabled;
    public static string Author(string owner, string fallback = null) =>
        current.Creators.TryGetValue(owner ?? "", out var c) && !c.name.StartsWith("UID ") ? c.name :
        !String.IsNullOrEmpty(fallback) ? fallback : "UID " + owner;

    public static string GuideName(string title, string heading, out string tag)
    {
        var state = Current;
        string normalized = Normalize(heading);
        Match prefix = state.GuideTitle.Match(normalized);
        bool labeled = prefix.Success && prefix.Index == 0;
        tag = labeled ? normalized.Substring(prefix.Length) : heading;
        Match match = labeled ? prefix : state.GuideTitle.Match(Normalize(title));
        GameInfo game;
        if (match.Success && state.Titles.TryGetValue(match.Value, out game))
            return game.CatalogName;
        return title.Contains("提瓦特") || title.Contains("神瞳") ? "原神" : "其他";
    }

    public static GameInfo MatchProcess(string process, string title = null, string path = null)
    {
        GameInfo game;
        if (!Current.Processes.TryGetValue(process ?? "", out game))
            return null;
        if (!game.SharedName)
            return game;
        GameInfo named;
        if (Current.Titles.TryGetValue(Normalize(title), out named) && named == game)
            return game;
        // Neither "Game.exe" nor a generic Unreal client alone identifies a game.
        string image = (path ?? "").Replace('/', '\\');
        string tail = game.Id == "wuwa" ? @"\Client\Binaries\Win64\Client-Win64-Shipping.exe" : @"\Game\Binaries\Win64\Game.exe";
        if (!image.EndsWith(tail, StringComparison.OrdinalIgnoreCase))
            return null;
        var folders = image.Substring(0, image.Length - tail.Length).Split('\\');
        string[] markers = game.Id == "wuwa" ? new[] { "鸣潮", "鳴潮", "Wuthering Waves", "Wuthering Waves Game", "WutheringWaves" }
            : new[] { "尘白禁区", "尘白禁区国际服", "Snowbreak", "SnowbreakContainmentZone", "Snowbreak Containment Zone", "SeasunSnowBreak" };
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
        if (!Current.Processes.TryGetValue(name, out game) || !game.SharedName)
            return game;
        string title = window == IntPtr.Zero ? process.MainWindowTitle : Native.TextOf(window);
        return MatchProcess(name, title) ?? MatchProcess(name, title, Image(process.Id));
    }

    public static GameInfo FromWindow(string windowClass, string title)
    {
        GameInfo game;
        var state = Current;
        return (windowClass == "UnityWndClass" || windowClass == "UnrealWindow") &&
            state.Titles.TryGetValue(Normalize(title), out game) && state.Allowed.Contains(game.Id) && !game.Id.StartsWith("user_") ? game : null;
    }
}
