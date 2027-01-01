using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

// All identifiers, timestamps, labels and saved positions here are test data.
internal static class TestRunner
{
    private static Entry Example(int id, string title, string part = null)
    {
        return new Entry
        {
            bv = "BVDemo" + id.ToString("D6"),
            cid = (10000 + id).ToString(),
            p = 1,
            owner = "431073645",
            title = title,
            part = part ?? title,
            len = 360,
            visible = true,
            paused = true,
            stamp = "2000-01-01 12:00",
            sec = id == 1 ? 128 : 30,
            anchor = id == 3 ? (double? )15 : null,
            pinned = id == 3
        };
    }

    private static void WriteExamples()
    {
        var data = new[]
        {
            Example(1, "【原神】星灯峡谷·上/7.2开图主线①/向北出发/世界任务"),
            Example(2, "【原神】星灯峡谷·下/7.2开图主线②/寻找灯塔/世界任务"),
            Example(3, "【原神一条龙全收集】示例城7.2(成就数100)东岸+西岸/宝箱", "同步开图主线和路线预览"),
            Example(4, "【原神一条龙全收集】示例城7.0(成就数80)山谷/宝箱", "同步开图主线和路线预览")
        };
        var category = new[]
        {
            new Category
            {
                bv = data[3].bv,
                folder = "已完成"
            },
            new Category
            {
                bv = data[2].bv,
                parts = Enumerable.Range(1, 23).Select(n => new RouteInfo { p = n, cid = n == 1 ? data[2].cid : (20000 + n).ToString(), part = n == 1 ? data[2].part : "演示路线 " + n, len = data[2].len }).ToArray()
            }
        };
        var json = new JavaScriptSerializer();
        var chest = Example(5, "【星穹铁道4.7新增宝箱全收集】星舟港/战利品", "星舟港(1) 共17个(2-18)");
        chest.sec = 65;
        chest.len = 1034;
        var collection = Example(6, "【原神一条龙全收集】冬境7.2(成就数100)风雪城+银翼峰/宝箱", "风雪城市区(2) 共15个(52-66)");
        collection.p = 6;
        collection.sec = 510;
        collection.len = 1270;
        var examples = new[] { chest, collection }.Select(e =>
            Book.Make(new[] { e }, new Category { parts = Enumerable.Range(1, e == chest ? 6 : 23).Select(n =>
                new RouteInfo { p = n, cid = n == e.p ? e.cid : (50000 + n).ToString(), part = "演示路线 " + n, len = 600 }).ToArray() })).ToArray();
        if (examples[0].OverviewTitle(chest) != "星穹铁道  4.7  宝箱全收集" || examples[0].OverviewDetail(chest) != "星舟港(1)" ||
            examples[1].OverviewTitle(collection) != "原神  7.2  一条龙全收集" || examples[1].OverviewDetail(collection) != "冬境 · 风雪城市区(2)")
            throw new Exception("Recent guide hierarchy or repeated map name");
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "recent.json"), json.Serialize(examples.Select(b => b.Panel())));
        File.WriteAllText("qa/archive.json", json.Serialize(data));
        File.WriteAllText("qa/legacy-completed.json", json.Serialize(category));
    }

    private static void VerifyConnectionPolicy()
    {
        var file = Path.GetFullPath("qa/connection-test.json");
        var guide = new Guide(file);
        if (guide.IntegrationEnabled || !guide.SetIntegration(true) || !new Guide(file).IntegrationEnabled)
            throw new Exception("New users must opt in and the choice must persist");
        if (!guide.SetIntegration(false) || new Guide(file).IntegrationEnabled)
            throw new Exception("Revocation must persist");
        File.WriteAllText(file + ".integration.json", "invalid");
        if (new Guide(file).IntegrationEnabled)
            throw new Exception("Do not re-grant permission from a stale backup");
        const string root = "https://bilipc.bilibili.com/";
        if (!PageLink.MatchesPage(root + "player.html?test=1", "player") || !PageLink.MatchesPage(root + "index.html#ok", "index") || PageLink.MatchesPage(root + "index.html", "player") || PageLink.MatchesPage(root + "other.html", "other") || PageLink.MatchesPage("https://bilipc.bilibili.com.example.org/player.html", "player") || PageLink.MatchesPage("http://bilipc.bilibili.com/player.html", "player") || PageLink.MatchesPage(null, "player"))
            throw new Exception("Player target policy");
        Console.WriteLine("PASS connection opt-in, revocation, damaged preferences, allowed pages");
    }

    public static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--hold-image")
        {
            Console.WriteLine("ready");
            Console.ReadLine();
            return 0;
        }
        return RunTests();
    }

    static int RunTests()
    {
        try
        {
            var output = AppDomain.CurrentDomain.BaseDirectory;
            var temp = Path.Combine(output, "sandbox-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(temp, "qa"));
            Environment.CurrentDirectory = temp;
            WriteExamples();
            VerifyConnectionPolicy();
            HotkeyTests.Run();
            IntegrationTests.Run();
            GameTests.Run();
            SupportTests.Run();
            OverlayTests.Run();
            LibraryTests.Run();
            QuestTest.Run();
            ArchiveTest.Run();
            SoundTests.Run();
            MultiSoundTest.Run();
            // The browser tests run the exact script bundle that the desktop app embeds.
            File.WriteAllText(Path.Combine(output, "panel-bundle.js"), PanelScripts.Build());
            foreach (var name in new[]
            {
                "archivemenu.json",
                "sound-multi.json"
            }

            )
                File.Copy(Path.Combine("qa", name), Path.Combine(output, name), true);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
