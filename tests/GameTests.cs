using System;
using System.IO;
using System.Linq;

static class GameTests
{
    static void Require(bool ok, string label)
    {
        if (!ok)
            throw new Exception("Game catalog: " + label);
    }

    public static void Run()
    {
        var all = GameRegistry.All;
        Require(all.Length >= 28 && all.Select(g => g.Badge).Distinct().Count() == all.Length, "unique badges");
        Require(all.Select(g => g.Journal).Distinct(StringComparer.OrdinalIgnoreCase).Count() == all.Length, "unique journals");
        Require(GameRegistry.MatchProcess("yuanshen").Journal == "audio-restore.json" &&
            GameRegistry.MatchProcess("StarRail").Journal == "audio-restore-starrail.json" &&
            GameRegistry.MatchProcess("Endfield").Journal == "audio-restore-endfield.json", "legacy filenames");
        foreach (var game in all)
        {
            foreach (string process in game.Processes)
            {
                Require(GameRegistry.MatchProcess(process.ToUpperInvariant(), game.Name) == game, process);
                Require(game.MatchesSearch(process.ToLowerInvariant() + ".exe"), "search " + process);
                Require(GameRegistry.MatchProcess(process + "Launcher", game.Name) == null, "launcher " + process);
            }
            foreach (string alias in game.Titles)
                Require(Book.Identify("【" + alias + "】示例任务").game == game.CatalogName, alias);
        }
        foreach (string other in new[] { "Chrome", "哔哩哔哩", "launcher", "NTEGame", "Client",
            "Game", "Client-Win64-Shipping", "UnrealGame-Win64-Shipping", "MuMuPlayer", "P5XLauncher" })
            Require(GameRegistry.MatchProcess(other, "其他", @"D:\Other\Game\Binaries\Win64\Game.exe") == null, other);
        Require(GameRegistry.MatchProcess("Game", "鸣潮") == null, "unrelated same-name process");
        Require(GameRegistry.MatchProcess("Game", "", @"D:\Snowbreak\Game\Binaries\Win64\Game.exe").Badge == "尘白", "Snowbreak");
        Require(GameRegistry.MatchProcess("Client-Win64-Shipping", "", @"D:\Wuthering Waves Game\Client\Binaries\Win64\Client-Win64-Shipping.exe").Name == "鸣潮", "WuWa");
        Require(GameRegistry.MatchProcess("Client-Win64-Shipping", "Wuthering Waves").Name == "鸣潮", "WuWa title");
        Require(GameRegistry.FromWindow("UnityWndClass", "Honkai: Star Rail").Badge == "星铁" &&
            GameRegistry.FromWindow("Chrome_WidgetWin_1", "原神") == null, "engine-only fallback");
        Require(Book.Identify("【明日方舟终末地】测试").game == "终末地" &&
            Book.Identify("【明日方舟】测试").game == "明日方舟", "overlapping titles");
        Require(Book.Identify("【鸣潮】原神玩家入门").game == "鸣潮", "heading wins");
        Console.WriteLine("PASS " + all.Length + " games, process names, aliases, search and collision checks");
    }

    sealed class Channel : IGameSound
    {
        public int Pid { get; }
        public float Original { get; }
        volatile float value;
        public Channel(int pid, float original) { Pid = pid; Original = value = original; }
        public int State => 1;
        public string Key => "device-" + Pid;
        public string Instance => "channel-" + Pid;
        public bool Muted => false;
        public float Read() => value;
        public void SetLevel(float level) { value = level; }
        public void Dispose() { }
    }

    public static void Audio(Guide g, string root, Action<Func<bool>, string> wait)
    {
        var all = GameRegistry.All;
        var levels = all.Select((game, i) => new Channel(301 + i, .50f + i * .01f)).ToList();
        var running = all.Select((game, i) => new { pid = 301 + i, game.Badge }).ToDictionary(x => x.pid, x => x.Badge);
        g.GuideTick = Environment.TickCount;
        using (var mixer = new GameVolume(g, _ => { }, root, 0, () => running,
            ids => levels.Where(c => ids.Contains(c.Pid)).Cast<IGameSound>().ToList()))
        {
            mixer.Start();
            wait(() => g.Sound.games.Length == all.Length && levels.All(c => c.Read() == .20f) &&
                g.Sound.games.All(row => row.kind == "active"), "all supported games capped independently");
            Require(all.All(game => File.Exists(Path.Combine(root, game.Journal))), "one journal per game");
            g.ToggleSound("鸣潮|active");
            wait(() => g.Sound.games.Any(row => row.game == "鸣潮" && row.kind == "bypass") &&
                levels.All(c => c.Read() == (running[c.Pid] == "鸣潮" ? c.Original : .20f)), "restore Wuthering Waves alone");
        }
        Require(levels.All(c => c.Read() == c.Original), "restore all games on exit");
    }
}
