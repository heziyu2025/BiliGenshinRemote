using System;
using System.Linq;
using System.IO;
using System.Web.Script.Serialization;

class QuestTest
{
    static int count;
    static void Assert(bool ok, string id)
    {
        if (!ok)
            throw new Exception("FAIL " + id);
        Console.WriteLine("PASS " + id);
        count++;
    }

    static Entry Part(int n, string title, string part)
    {
        return new Entry
        {
            bv = "BVDemo000005",
            cid = (23921 + n).ToString(),
            sec = 12.5,
            p = n,
            owner = "431073645",
            len = 200,
            title = title,
            part = part,
            stamp = "2000-01-01 12:00",
            paused = true
        };
    }

    public static void Run()
    {
        var g = new Guide(Path.GetFullPath("qa/archive.json"));
        var j = new JavaScriptSerializer();
        File.WriteAllText("qa/tasks.json", j.Serialize(new { reset = true, list = g.Books.Select(b => b.Panel()), order = g.Books.Select(b => b.bv) }));
        foreach (var b in g.Books)
            Console.WriteLine($"{b.name}   {b.QuestLabel(b.Last)}   {b.Caption(b.Last)} {b.kind}   {b.count}/{b.pages.Length}");
        var up = g.Books.First(b => b.bv == "BVDemo000001");
        var down = g.Books.First(b => b.bv == "BVDemo000002");
        Assert(up.seriesKey == down.seriesKey && down.seriesTitle == "7.2 开图主线", "single version series");
        Assert(up.episodeTitle == "① 星灯峡谷·上" && down.episodeTitle == "② 星灯峡谷·下", "chapter headings");
        Assert(g.Books.Where(b => b.kind != "开图主线").All(b => b.seriesKey == ""), "collection stays independent");
        Assert(Book.Identify("【原神】须弥/3.2世界任务").seriesKey == "", "ordinary world quest does not join series");
        Assert(Book.Identify("【原神】测试/开图主线③").seriesKey == "", "unknown version not merged");
        Assert(Book.Identify("【原神】测试/7.0开图主线①").seriesKey != up.seriesKey, "different versions");
        Assert(Book.Identify("【终末地】测试/7.2开图主线①").seriesKey != up.seriesKey, "different games");
        Assert(Book.Identify("【原神】7.10开图主线").versionOrder > up.versionOrder, "numeric versions");
        Assert(Book.Identify("【原神】7.2①/开图主线①").version == "7.2", "circled numeral is not version digit");
        Assert(Book.Identify("【原神】前置7.0/示例城７．２开图主线②").version == "7.2", "prefer adjacent fullwidth version");
        Assert(up.chapter == 1 && down.chapter == 2, "circled chapter numbers");
        Assert(g.Books.Count(b => b.kinds.Contains("开图主线")) == 2 && g.Books.Count(b => b.kinds.Contains("世界任务")) == 2, "dual tags");
        Assert(up.name == "星灯峡谷·上" && up.Caption(up.Last).StartsWith("向北出发") && down.Caption(down.Last).StartsWith("寻找灯塔"), "task subtitles");
        Assert(g.Books.Where(b => b.kind == "一条龙").All(b => b.kinds.Length == 1 && b.Matches(new[] { "开图主线" }).Length == 0 && b.Matches(new[] { "同步开图主线" }).Length == 1), "collection reference excluded, literal still found");
        Assert(g.Books.Count(b => b.Matches(RouteLabel.Terms("世界任务 7.2 星灯峡谷")).Any()) == 2, "compound search");
        Assert(g.Books.Single(b => b.Matches(RouteLabel.Terms("开图主线②")).Any()) == down, "numbered search");
        Assert(Book.Identify("【原神】测试任务/示例城7.2世界任务").kinds.SequenceEqual(new[] { "世界任务" }), "world only");
        Assert(Book.Identify("【原神】测试任务/开图主线③").kinds.SequenceEqual(new[] { "开图主线" }), "map only");
        Assert(Book.Identify("【原神】测试任务/主线任务/魔神任务").kind == "任务", "archon remains separate");
        Assert(Book.Identify("【原神】测试任务/开图/传说任务").kind == "任务", "map word alone");
        Assert(Book.Identify("【原神】非开图主线/世界任务").kind == "世界任务", "negative label");
        Assert(Book.Identify("【原神一条龙全收集】地图7.2/同步开图主线/世界任务汇总").kind == "一条龙", "collection title remains separate");
        Assert(Book.Identify("【原神】開圖 主線第十二章/世界任務").chapter == 12 && Book.Identify("【原神】開圖 主線第十二章/世界任務").kinds.Length == 2, "spaced and traditional forms");
        Assert(Book.Identify("【原神】开图主线⑩").chapter == 10 && Book.Identify("【原神】开图主线 ２").chapter == 2, "numeric order");
        var cat = new Category
        {
            folder = "我在做",
            alias = "跟进",
            fav = true
        };
        var a = Book.Make(new[] { Part(2, "【原神】任务合集", "第二天 · 世界任务"), Part(1, "【原神】任务合集", "第一天 · 开图主线①"), Part(3, "【原神】任务合集", "委托") }, cat);
        Assert(a.Matches(new string[0], "开图主线").Single().p == 1 && a.Matches(new string[0], "世界任务").Single().p == 2 && a.Matches(new string[0], "任务").Single().p == 3, "mixed series selects matching part");
        Assert(a.Matches(new[] { "世界任务" }, "开图主线").Length == 0, "no cross-part leakage");
        Assert(a.name == "跟进" && a.fav && a.folder == "我在做" && a.Last.p == 2, "user customization and latest preserved");
        var extra = new[]
        {
            a
        };
        File.WriteAllText("qa/mixed.json", j.Serialize(new { reset = true, list = extra.Select(b => b.Panel()), order = extra.Select(b => b.bv) }));
        var testTitles = new[]
        {
            "【原神】夜晚/原神7.0开图主线⑩/世界任务",
            "【原神】白天/原神7.0开图主线②",
            "【原神】早晨/原神7.0开图主线①",
            "【原神】间章/原神7.2世界任务",
            "【原神】无版本/开图主线①",
            "【原神】新地图/原神7.10开图主线①",
            "【终末地】实验区域/7.2开图主线①"
        };
        var simulated = testTitles.Select((t, i) =>
        {
            var e = Part(1, t, t);
            e.bv = "BVDemo0000" + (10 + i);
            e.cid = (500000 + i).ToString();
            return Book.Make(new[] { e }, new Category { fav = i == 1, folder = i == 1 ? "最爱" : "" });
        }).Concat(g.Books).ToArray();
        Assert(simulated.Where(b => b.version == "7.0").Single(b => b.Matches(RouteLabel.Terms("①")).Any()).name == "早晨", "exact circled chapter search");
        File.WriteAllText("qa/versions.json", j.Serialize(new { reset = true, list = simulated.Select(b => b.Panel()), order = simulated.Select(b => b.bv) }));
        Console.WriteLine("OK " + count + " tests");
    }
}
