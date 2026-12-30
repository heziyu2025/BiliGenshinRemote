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
        var verified = new[] { "genshin", "starrail", "endfield", "zzz", "hi3", "tof", "snowbreak" };
        Require(all.Length == verified.Length && verified.All(id => all.Any(g => g.Id == id)), "games with verified guides");
        Require(GameRegistry.MatchProcess("Client-Win64-Shipping", "鸣潮") == null &&
            GameRegistry.MatchProcess("Arknights", "明日方舟") == null &&
            GameRegistry.FromWindow("UnrealWindow", "鸣潮") == null &&
            GameRegistry.FromWindow("UnityWndClass", "明日方舟") == null, "excluded games and window fallback");
        Require(all.Select(g => g.Badge).Distinct().Count() == all.Length, "unique badges");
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
        Require(GameRegistry.FromWindow("UnityWndClass", "Honkai: Star Rail").Badge == "星铁" &&
            GameRegistry.FromWindow("Chrome_WidgetWin_1", "原神") == null, "engine-only fallback");
        Require(Book.Identify("【明日方舟终末地】测试").game == "终末地" &&
            Book.Identify("【明日方舟】测试").game == "明日方舟", "guide classification independent of game controls");
        Require(Book.Identify("【绝区零】原神玩家入门").game == "绝区零", "heading wins");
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
            g.ToggleSound("星铁|active");
            wait(() => g.Sound.games.Any(row => row.game == "星铁" && row.kind == "bypass") &&
                levels.All(c => c.Read() == (running[c.Pid] == "星铁" ? c.Original : .20f)), "restore Star Rail alone");
            g.ChangeSupport(new GuideCommand { op = "support", id = "game", key = "genshin", on = false });
            wait(() => levels[0].Read() == levels[0].Original && g.Sound.games.All(row => row.game != "原神") &&
                levels[2].Read() == .20f, "disabling a running game immediately restores only its own channels");
            g.ChangeSupport(new GuideCommand { op = "support", id = "game", key = "genshin", on = true });
            wait(() => levels[0].Read() == .20f && levels[1].Read() == levels[1].Original, "re-enable keeps other bypasses");
        }
        Require(levels.All(c => c.Read() == c.Original), "restore all games on exit");
    }
}
