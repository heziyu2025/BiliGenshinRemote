using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

class ArchiveTest
{
    static int n;
    static void Check(bool v, string label)
    {
        if (!v)
            throw new Exception("FAIL " + label);
        Console.WriteLine("PASS " + label);
        n++;
    }

    static JavaScriptSerializer j = new JavaScriptSerializer();
    public static void Run()
    {
        var original = File.ReadAllText("qa/archive.json");
        string path = Path.GetFullPath("qa/archive.json");
        string meta = path + ".categories.json";
        File.Copy("qa/legacy-completed.json", meta, true);
        var g = new Guide(path);
        var initial = g.Books.Single(b => b.completed);
        Check(initial.version == "7.0" && initial.folder == "" && initial.completedAt == 1, "legacy completed folder merged");
        Check(!File.ReadAllText(meta).Contains("已完成") && File.ReadAllText(meta + ".bak") == File.ReadAllText("qa/legacy-completed.json"), "migration backed up, no duplicate folder");
        var md = File.GetLastWriteTimeUtc(meta);
        g = new Guide(path);
        Check(File.GetLastWriteTimeUtc(meta) == md && g.Books.Count(b => b.completed) == 1, "idempotent migration");
        File.WriteAllText("qa/archivemenu.json", j.Serialize(new { reset = true, list = g.Books.Select(b => b.Panel()), order = g.Books.Select(b => b.bv) }));
        var series = g.Books.Single(b => b.chapter == 1).seriesKey;
        string up = g.Books.Single(b => b.chapter == 1).bv, down = g.Books.Single(b => b.chapter == 2).bv;
        string route = g.Books.Single(b => b.pages.Length == 23).bv;
        Action<string, string> edit = (op, id) => g.Edit(new GuideCommand { op = op, id = id });
        Func<string, Book> book = id => g.Books.Single(b => b.bv == id);
        edit("complete", up);
        var token = g.Undo.Token;
        Check(book(up).completed && !book(down).completed, "only selected chapter archived");
        Check(g.LatestActive.bv == down, "tray skips completed episode");
        Check(new Guide(path).Books.Single(b => b.bv == up).completed, "completion survives restart");
        edit("star", up);
        g.Edit(new GuideCommand { op = "edit", id = up, folder = "正在跟跑", alias = "星灯峡谷" });
        edit("undoCompletion", token);
        Check(!book(up).completed && book(up).name == "星灯峡谷" && book(up).folder == "正在跟跑" && book(up).fav, "undo preserves edits");
        edit("complete", series);
        Check(book(up).completed && book(down).completed && book(up).completedAt == book(down).completedAt, "whole series single transaction");
        edit("undoCompletion", token);
        Check(book(down).completed && book(up).completed, "stale undo rejected");
        edit("undoCompletion", g.Undo.Token);
        Check(!book(up).completed && !book(down).completed, "undo entire series");
        edit("complete", up);
        edit("complete", series);
        Check(g.Undo.Previous.Count == 1, "already completed chapters unaffected");
        edit("undoCompletion", g.Undo.Token);
        Check(book(up).completed && !book(down).completed, "partial undo preserves previously archived chapter");
        edit("complete", series);
        edit("restore", series);
        Check(!book(up).completed && !book(down).completed && book(up).fav && book(up).folder == "正在跟跑", "restore keeps favorite and custom folder");
        edit("undoCompletion", g.Undo.Token);
        Check(book(up).completed && book(down).completed, "undo series restore");
        var saved = book(route).Last;
        edit("complete", route);
        Check(g.LatestActive == null && g.Books.All(b => b.completed), "all archived has no auto-resume");
        g = new Guide(path);
        Check(book(route).pages.Length == 23 && book(route).Last.anchor == saved.anchor && book(route).Last.sec == saved.sec, "23 parts, playback and marker retained on reload");
        edit("restore", initial.bv);
        Check(!book(initial.bv).completed && book(initial.bv).folder == "", "legacy restore clears reserved folder");
        g.Edit(new GuideCommand { op = "edit", id = initial.bv, folder = "已完成", alias = "示例城7.0" });
        Check(book(initial.bv).completed && book(initial.bv).folder == "" && book(initial.bv).alias == "示例城7.0", "reserved folder input resolves to same state");
        var old = File.ReadAllText(meta);
        edit("complete", "");
        edit("restore", "not-real");
        edit("complete", up);
        Check(old == File.ReadAllText(meta), "ignore invalid and duplicate commands");
        Check(File.ReadAllText(path) == original, "playback storage unchanged");
        var copy = book(route).Last.Copy();
        copy.sec += 3;
        copy.visible = true;
        copy.paused = true;
        var c = new Categories(meta);
        c.Collect(copy, book(route).pages.Select(e => new RouteInfo { p = e.p, cid = e.cid, part = e.part + " 更新", len = e.len }).ToArray());
        Check(new Categories(meta).Build(new[] { copy }).Single().completed, "replay and refreshed route metadata stay archived");
        File.Copy("qa/legacy-completed.json", meta, true);
        g = new Guide(path);
        Check(g.Books.Count(b => b.completed) == 1, "reset isolated test fixtures");
        Console.WriteLine("OK " + n);
    }
}
