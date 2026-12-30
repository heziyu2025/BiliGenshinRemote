using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

internal static class SupportTests
{
    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
    }
    static GuideCommand Command(string action, string key, string label = "", bool? on = null) =>
        new GuideCommand { op = "support", id = action, key = key, label = label, on = on };

    public static void Run()
    {
        var path = Path.GetFullPath("qa/multi.json");
        var guide = new Guide(path);
        var original = GameRegistry.Current;
        var json = new JavaScriptSerializer();
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "roster.json"), json.Serialize(original.Panel()));
        Check(original.Catalog.Length == 28 && original.All.Length == 7 && original.Options.Valid(), "presets");
        var part = new Entry { title = "【原神】3.0须弥宝箱全收集（成就数575）", p = 2, owner = SupportOptions.Woju,
            bv = "BVDemo004123", cid = "50311", len = 345, sec = 18, visible = true, part = "雨林 1-9" };
        Check(guide.Library.Sample(part, true), "Woju bookmark");
        var book = Book.Make(new[] { part }, new Category());
        Check(book.creator == "莴苣某人" && book.game == "原神" && book.version == "3.0" && book.kind == "宝箱", "Woju title");
        part.title = "【原神】新地区 7.2 开图主线①";
        var second = part.Copy();
        second.owner = SupportOptions.Yue;
        Check(Book.Make(new[] { second }, new Category()).seriesKey != Book.Make(new[] { part }, new Category()).seriesKey, "distinct map authors");
        string Apply(string action, string key, string name = "", bool? on = null) => guide.ChangeSupport(Command(action, key, name, on));
        Apply("creator", part.owner, on: false);
        Check(!part.Valid && !guide.Library.Sample(part) && !GameVolume.Eligible(part, true, 0), "disabled creator");
        guide = new Guide(path);
        Check(!part.Valid && guide.Books.Single().Last.anchor == 18 && guide.LatestActive == null, "stored while disabled");
        Apply("creator", part.owner, on: true);
        Check(guide.LatestActive?.anchor == 18, "restored bookmark");
        Apply("addCreator", "1234567890123456", "测试作者");
        part.owner = "1234567890123456";
        part.bv = "BVDemo004124";
        Check(guide.Library.Sample(part, true) && GameRegistry.Author(part.owner) == "测试作者", "custom author");
        Apply("dropCreator", part.owner);
        guide = new Guide(path);
        Check(!part.Valid && guide.Books.Length == 2, "removed author retains old data");
        Apply("addCreator", "1/2", "bad");
        Apply("dropCreator", SupportOptions.Yue);
        Check(GameRegistry.Current.Options.creators.Length == 2 && GameRegistry.Supports(SupportOptions.Yue), "invalid and protected authors");
        Console.WriteLine("PASS Woju, custom UID, independent map series, disabled bookmarks and data retention");

        Apply("presets", "all");
        Check(GameRegistry.All.Length == 28 && GameRegistry.MatchProcess("Client-Win64-Shipping", "鸣潮") != null &&
            GameRegistry.MatchProcess("Client-Win64-Shipping", "其他") == null, "preset list");
        foreach (var g in GameRegistry.All)
            foreach (var p in g.Processes)
                Check(GameRegistry.MatchProcess(p, g.Name) == g, "preset process " + p);
        Apply("presets", "none");
        Check(GameRegistry.All.Length == 0 && GameRegistry.FromWindow("UnityWndClass", "原神") == null, "all off");
        Apply("presets", "default");
        guide.ConfirmGame = _ => true;
        foreach (string process in new[] { "chrome.exe", "YuanShen", @"C:\Demo.exe", "哔哩哔哩", "Game", "A.exe --flag" })
            Apply("addGame", process, "测试游戏");
        Check(GameRegistry.All.Length == 7, "system apps, paths, duplicates and options rejected");
        Apply("addGame", "DemoGame.exe", "测试游戏");
        var game = GameRegistry.MatchProcess("demogame");
        Check(game != null && Book.Identify("【测试游戏】示例").game == "测试游戏", "custom process");
        Apply("reminder", game.Id, "required");
        guide = new Guide(path);
        Check(GameRegistry.Current.Options.Mode(game.Id) == "required", "reminder stored");
        Apply("dropGame",game.Id);
        Check(GameRegistry.MatchProcess("demogame") == null, "custom process removed");
        var worker = new SupportStore(path + ".support.json");
        Apply("game", "genshin", on: false);
        GameRegistry.Apply(original.Options);
        worker.Reload(true);
        Check(GameRegistry.MatchProcess("YuanShen") == null, "worker selection");
        Apply("game", "genshin", on: true);
        Console.WriteLine("PASS 28 game presets, custom games, duplicates, worker reload and process checks");

        string alerts = Path.GetFullPath("qa/permissions.json");
        using (var self = System.Diagnostics.Process.GetCurrentProcess())
            Check(GamePermissions.IsElevated(self.Id).HasValue, "Windows can query the current process token");
        var tracker = new GamePermissions(alerts);
        var run = new GameRun { Game = GameRegistry.MatchProcess("StarRail"), Pid = 322, Elevated = null };
        var games = new[] {run};
        Check(tracker.Observe(games,true,false).Length == 0, "unknown permissions");
        run.Elevated = true;
        Check(tracker.Observe(games,true,false).Length == 1 && tracker.Observe(games,true,false).Length == 0, "one reminder per game launch");
        Check(tracker.Observe(games,true,true).Length == 0 && tracker.Pending.Length == 0, "already authorized");
        run.Pid++;
        Apply("reminder", "starrail", "muted");
        Check(tracker.Observe(games,true,false).Length == 0, "muted");
        run.Pid++;
        run.Elevated = false;
        Apply("reminder", "starrail", "required");
        Check(tracker.Observe(games,false,false).Length == 0 && tracker.Observe(games,true,false).Length == 1, "manually required and enabled");
        var stat = new LocalFile(alerts).Read<PermissionRecord>(x => true).Single();
        Check(stat.observed == 3 && stat.elevated == 2, "aggregate counts excluding unknown and repeated observations");
        Apply("reminder", "starrail", "auto");
        Check(!GamePermissions.NeedsHelp(false,"auto") && GamePermissions.NeedsHelp(true,"auto"), "automatic prompt threshold");
        Console.WriteLine("PASS elevated session detection, opt-out, manual override and persistent counts");
        GameRegistry.Apply(original.Options);
    }
}