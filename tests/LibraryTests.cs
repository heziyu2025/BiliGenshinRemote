using System;
using System.Linq;
using System.IO;
using System.Web.Script.Serialization;
using System.Threading;

class LibraryTests
{
    static int checks;
    static void Assert(bool ok, string test)
    {
        if (!ok)
            throw new Exception("FAILED " + test);
        checks++;
    }

    static Entry Sample(int p, double seconds, bool paused = true)
    {
        return new Entry
        {
            owner = "431073645",
            bv = "BVDemo000005",
            cid = (241010 + p).ToString(),
            p = p,
            part = "路线" + p,
            title = "【原神宝箱全收集】纳塔5.0(成就数100)示例岛/原神5.0",
            sec = seconds,
            len = 555,
            visible = true,
            paused = paused
        };
    }

    public static void Run()
    {
        Assert(Book.Identify("【崩坏：星穹铁道】示例/活动攻略/星穹铁道2.5").game == "星穹铁道", "honkai");
        Assert(Book.Identify("【明日方舟：终末地】示例 宝箱全收集").game == "终末地", "endfield");
        var root = Path.Combine(Environment.CurrentDirectory, "qa", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "history.json");
        string cat = Path.Combine(root, "class.json");
        var lib = new Library(path);
        var meta = new Categories(cat);
        var other = Sample(1, 15);
        other.owner = "333";
        Assert(!lib.Sample(other), "other creator");
        var bad = Sample(1, 15);
        bad.cid = "3131\n";
        Assert(!lib.Sample(bad), "reject cid");
        bad = Sample(1, 15);
        bad.bv = "BVDemo000005'";
        Assert(!lib.Sample(bad), "reject bv");
        lib.Sample(Sample(1, 152.55));
        lib.Sample(Sample(2, 98));
        lib.Sample(Sample(2, 107, false));
        lib.Flush();
        lib = new Library(path);
        Assert(lib.Rows().Length == 2 && lib.Rows().First().sec == 107, "persist");
        Assert(!lib.Sample(Sample(1, 0)) && lib.Find(Sample(1, 0).Id).sec == 152.55, "reopen defense");
        lib.Sample(Sample(1, 13));
        Assert(lib.Rows()[0].anchor == 152.55 && !lib.Rows()[0].pinned, "restore");
        lib.Sample(Sample(1, 35.45), true);
        lib.Sample(Sample(1, 304.22));
        lib.Sample(Sample(1, 1.2));
        lib = new Library(path);
        Assert(lib.Rows()[0].anchor == 35.45 && lib.Rows()[0].pinned, "marker preserved");
        var parts = new[]
        {
            1,
            2,
            3,
            4
        }.Select(i => new RouteInfo { cid = (241010 + i).ToString(), part = "路线" + i, len = 555, p = i }).ToArray();
        meta.Collect(lib.Rows()[0], parts);
        var groups = meta.Build(lib.Rows());
        var b1 = groups.Single();
        Assert(b1.pages.Length == 4 && b1.count == 2 && !b1.pages[3].Watched && b1.pages[1].Watched, "virtual routes");
        meta.Change(new GuideCommand { op = "star", id = b1.bv }, groups);
        meta.Change(new GuideCommand { op = "edit", id = b1.bv, alias = "纳塔 宝箱 · 北区", folder = "正在收集" }, groups);
        meta = new Categories(cat);
        var b2 = meta.Build(lib.Rows()).Single();
        Assert(b2.fav && b2.name == "纳塔 宝箱 · 北区" && b2.folder == "正在收集" && b2.pages.Length == 4, "group metadata persists");
        lib.Sample(Sample(3, 9));
        var b3 = meta.Build(lib.Rows()).Single();
        Assert(b3.count == 3 && b3.fav && b3.name == b2.name && b3.Last.p == 3, "progress update");
        meta.Change(new GuideCommand { op = "edit", id = b1.bv, folder = "", alias = "" }, groups);
        var b4 = meta.Build(lib.Rows()).Single();
        Assert(b4.name == "纳塔 5.0 · 宝箱全收集" && b4.folder == "" && b4.fav, "auto name restored");
        File.WriteAllText(path, "invalid");
        lib = new Library(path);
        Assert(lib.Rows().Length == 2 && lib.Recovery.Length > 0, "recover");
        lib.Sample(Sample(3, 4));
        Assert(Directory.GetFiles(root, "*.invalid-*").Length > 0 && new Library(path).Rows().Length == 3, "preserve corrupted version");
        Console.WriteLine("PASS " + checks + " checks");
    }
}
