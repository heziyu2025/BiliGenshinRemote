using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;

static class FakeMixer
{
    public static volatile int mask = 7;
    public static readonly float[] levels =
    {
        .21f,
        .63f,
        .89f
    };
    public static readonly string[] names =
    {
        "原神",
        "星铁",
        "终末地"
    };
    public static Dictionary<int, string> Games()
    {
        var found = new Dictionary<int, string>();
        int flag = mask;
        for (int i = 0; i < 3; i++)
            if ((flag & (1 << i)) != 0)
                found[101 + i] = names[i];
        return found;
    }

    public static List<IGameSound> Open(HashSet<int> pids) => pids.Select(pid => (IGameSound)new FakeChannel(pid)).ToList();
    class FakeChannel : IGameSound
    {
        public FakeChannel(int pid)
        {
            Pid = pid;
        }

        public int Pid { get; private set; }
        public int State => 1;
        public string Key => "default-speaker-" + Pid;
        public string Instance => "pid-" + Pid;
        public bool Muted => false;

        public float Read() => Volatile.Read(ref levels[Pid - 101]);
        public void SetLevel(float value)
        {
            Volatile.Write(ref levels[Pid - 101], value);
        }

        public void Dispose()
        {
        }
    }
}

class MultiSoundTest
{
    static Guide g;
    static int checks;
    static bool Levels(params int[] v) => FakeMixer.levels.Select(f => VolumeAdjuster.Percent(f)).SequenceEqual(v);
    static bool Status(string name, string kind) => g.Sound != null && g.Sound.games.Any(row => row.game == name && row.kind == kind);
    static void Check(bool v, string label)
    {
        if (!v)
            throw new Exception("FAIL " + label + " levels=" + string.Join(",", FakeMixer.levels) + " badge=" + g.Sound?.detail);
        Console.WriteLine("PASS " + label);
        checks++;
    }

    static void WaitFor(Func<bool> predicate, string label)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            g.GuideTick = Environment.TickCount;
            if (predicate())
                break;
            Thread.Sleep(35);
        }
        while (sw.ElapsedMilliseconds < 5000);
        Check(predicate(), label);
    }

    public static void Run()
    {
        string root = Path.GetFullPath("qa/multi-audio-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        g = new Guide(Path.GetFullPath("qa/archive.json"));
        var e = g.Entries[0].Copy();
        e.visible = true;
        e.paused = false;
        g.Online = true;
        g.GuideTick = Environment.TickCount;
        g.OpenGuide = e;
        using (var m = new GameVolume(g, s =>
        {
        }, root, 101, FakeMixer.Games, FakeMixer.Open))
        {
            m.Start();
            WaitFor(() => Levels(21, 20, 20) && Status("原神", "bypass") && Status("星铁", "active") && Status("终末地", "active"), "preserve only Genshin override, lower both other games");
            Check(m.Notices.Select(n => n.Game).SequenceEqual(new[] { "星铁", "终末地" }), "separate notifications");
            Check(m.Notices.Select(n => n.GamePid).SequenceEqual(new[] { 102, 103 }), "target the correct game screens");
            Check(g.Sound.games.Length == 3 && g.Sound.text == "2 款 20%", "multiple game status");
            File.WriteAllText("qa/sound-multi.json", new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(g.Sound));
            g.ToggleSound("星铁|active");
            WaitFor(() => Levels(21, 63, 20) && Status("星铁", "bypass"), "restore Star Rail alone");
            g.ToggleSound("星铁|active");
            Thread.Sleep(480);
            Check(Levels(21, 63, 20), "ignore stale restore and repeated clicks");
            g.ToggleSound("星铁|bypass");
            g.ToggleSound("原神|bypass");
            WaitFor(() => Levels(20, 20, 20) && Status("原神", "active") && Status("星铁", "active"), "all three games capped at 20");
            Check(Directory.GetFiles(root, "audio-restore*.json").Length == 3, "separate volume journals");
            Volatile.Write(ref FakeMixer.levels[2], .42f);
            WaitFor(() => Levels(20, 20, 42) && Status("终末地", "manual"), "Endfield manual change isolated");
            g.ToggleSound("终末地|manual");
            WaitFor(() => Levels(20, 20, 20) && Status("终末地", "active"), "resume Endfield only");
            FakeMixer.mask = 6;
            WaitFor(() => Levels(21, 20, 20) && g.Sound.games.Length == 2, "closing Genshin restores its original level");
            e.paused = true;
            WaitFor(() => Levels(21, 40, 40) && g.Sound.kind == "raised", "pause raises games to 40");
            Check(m.Notices.Count(n => n.Kind == "raised") == 2, "short pause notice for each managed game");
            g.ToggleSound("星铁|active");
            m.Request("pause-50");
            WaitFor(() => Levels(21, 50, 42) && g.Sound.games.Any(row => row.text == "终末地 42%"), "live cap respects per-game baseline and stale clicks");
            g.ToggleSound("星铁|raised");
            WaitFor(() => Levels(21, 63, 42) && Status("星铁", "bypass"), "restore during pause");
            g.ToggleSound("星铁|bypass");
            m.Request("tips-off");
            WaitFor(() => Levels(21, 50, 42) && !g.Sound.audio.pauseTips, "silent transitions enabled");
            int notices = m.Notices.Count;
            e.paused = false;
            WaitFor(() => Levels(21, 20, 20) && g.Sound.kind == "active", "resume lowers games to 20");
            e.visible = false;
            e.paused = true;
            WaitFor(() => Levels(21, 50, 42) && g.Sound.kind == "raised", "covered paused guide stays active");
            Check(m.Notices.Count == notices, "silent pause and resume keep badge");
            e.visible = true;
            m.Request("pause-20");
            WaitFor(() => Levels(21, 20, 20) && g.Sound.audio.Paused == 20, "fixed original behavior");
            m.Request("pause-100");
            WaitFor(() => Levels(21, 63, 42) && g.Sound.kind == "paused", "play-only pause restores each original level");
            e.paused = false;
            WaitFor(() => Levels(21, 20, 20) && g.Sound.games.Length == 2, "play-only resume");
            g.OpenGuide = null;
            WaitFor(() => Levels(21, 63, 42) && g.Sound.kind == "idle", "leaving the guide restores game levels");
            FakeMixer.mask = 2;
            notices = m.Notices.Count;
            m.Request("pause-40");
            e.paused = true;
            g.OpenGuide = e;
            WaitFor(() => Levels(21, 40, 42) && Status("星铁", "raised"), "open an already paused guide");
            Check(m.Notices.Count == notices, "opening paused stays silent with transition tips off");
            m.Request("pause-100");
            e.paused = false;
            WaitFor(() => Levels(21, 20, 42) && g.Sound.text == "星铁 20%", "Star Rail alone");
            FakeMixer.mask = 4;
            WaitFor(() => Levels(21, 63, 20) && g.Sound.text == "终末地 20%", "Endfield alone");
            FakeMixer.mask = 7;
            WaitFor(() => Levels(20, 20, 20) && g.Sound.games.Length == 3, "reopening Genshin clears previous one-time bypass");
            m.Request("off");
            WaitFor(() => Levels(21, 63, 42) && g.Sound.kind == "off", "off restores all three games");
            m.Request("on");
            WaitFor(() => Levels(20, 20, 20) && g.Sound.games.Length == 3, "simultaneous mode restores default behavior");
        }

        Check(Levels(21, 63, 42), "exit restores per-game levels");
        var saved = new LocalFile(Path.Combine(root, "audio.json")).Read<AudioPreference>(p => true).Single();
        Check(saved.Paused == 100 && !saved.pauseTips, "audio settings survive restart");
        Check(Directory.GetFiles(root, "audio-restore*.json").All(path => File.ReadAllText(path) == "[]"), "exit clears all recovery journals");
        GameTests.Audio(g, root, WaitFor);
        Console.WriteLine("OK " + checks);
    }
}
