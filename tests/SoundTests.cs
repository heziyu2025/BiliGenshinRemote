using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

sealed class FakeAudio : IGameSound
{
    public string Key { get; set; } = "speaker:game";
    public string Instance { get; set; } = "session1";
    public int Pid => 111;
    public int State => 1;
    public bool Muted { get; set; }

    public float Level = .21f;
    public int Writes;
    public bool Fail;
    public float Read() => Level;
    public void SetLevel(float f)
    {
        if (Fail)
            throw new Exception("simulated device failure");
        Writes++;
        Level = f;
    }

    public void Dispose()
    {
    }
}

class SoundTests
{
    static int n;
    static void Check(bool v, string name)
    {
        if (!v)
            throw new Exception("FAIL " + name);
        Console.WriteLine("PASS " + name);
        n++;
    }

    public static void Run()
    {
        var root = Path.GetFullPath("qa/audio-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "undo.json");
        var c = new VolumeAdjuster(path);
        var g = new FakeAudio();
        var sessions = new List<IGameSound>
        {
            g
        };
        c.Step(sessions, true);
        Check(g.Level == .2f && c.Active && c.Before == 21 && c.Level == 20 && g.Writes == 1, "21% to fixed 20%");
        Check(File.Exists(path) && File.ReadAllText(path).Contains("0.21"), "volume backup");
        for (int i = 0; i < 32; i++)
            c.Step(sessions, true);
        Check(g.Writes == 1 && g.Level == .2f, "no repeated changes");
        c.Step(sessions, false);
        Check(g.Level == .21f && !c.Pending && !c.Active && c.LastRestore == 21, "restore original");
        c.Step(sessions, true);
        c.Step(sessions, true, 40);
        Check(g.Level == .21f && c.Level == 21, "pause never exceeds original");
        c.Step(sessions, true);
        Check(g.Level == .2f, "resume from low baseline");
        c.Step(sessions, false);
        g.Level = .82f;
        c.Step(sessions, true);
        c.Step(sessions, true, 40);
        int pausedWrites = g.Writes;
        c.Step(sessions, true, 40);
        Check(g.Level == .4f && c.Before == 82 && g.Writes == pausedWrites, "pause once and preserve baseline");
        c = new VolumeAdjuster(path);
        c.Step(sessions, false);
        Check(g.Level == .82f && !c.Pending, "recover paused volume on restart");
        foreach (var value in new[] { .2f, .4f, .37f })
        {
            File.WriteAllText(path, "[{\"key\":\"speaker:game\",\"instance\":\"session1\",\"original\":0.82,\"pending\":40}]");
            g.Level = value;
            c = new VolumeAdjuster(path);
            c.Step(sessions, false);
            Check(g.Level == (value == .37f ? value : .82f), "interrupted volume transition " + value);
        }
        g.Level = .69f;
        c.Step(sessions, true);
        g.Fail = true;
        c.Step(sessions, true, 40);
        Check(c.Failed && g.Level == .2f && c.Pending, "retain original on pause failure");
        g.Fail = false;
        c.Step(sessions, true, 40);
        g.Level = .34f;
        c.Step(sessions, true);
        Check(g.Level == .34f && c.Overridden && !c.Pending, "manual volume during pause wins on resume");
        c.ResetOverride();
        g.Level = .88f;
        c.Step(sessions, true);
        Check(g.Level == .2f && c.Before == 88, "absolute 20% for loud game");
        g.Level = .39f;
        c.Step(sessions, true);
        c.Step(sessions, true);
        Check(g.Level == .39f && c.Overridden && !c.Pending && !c.Active, "manual change while active");
        c.Step(sessions, false);
        Check(g.Level == .39f, "exit respects manual change");
        c.ResetOverride();
        c.Step(sessions, true);
        Check(g.Level == .2f && c.Before == 39, "manual resume");
        c.Step(sessions, false);
        Check(g.Level == .39f, "new baseline");
        g.Level = .11f;
        int writes = g.Writes;
        c.Step(sessions, true);
        Check(g.Level == .11f && g.Writes == writes && !c.Active, "quiet game stays quiet");
        g.Level = .2f;
        c.Step(sessions, true);
        Check(g.Writes == writes && !c.Pending, "already at 20%");
        g.Level = 0f;
        c.Step(sessions, true);
        Check(g.Writes == writes && c.Level == 0, "never raise zero volume");
        g.Level = 1;
        g.Muted = true;
        c.Step(sessions, true);
        Check(g.Writes == writes && c.Muted && !c.Active, "no change to muted game");
        g.Muted = false;
        c.Step(sessions, true);
        g.Muted = true;
        c.Step(sessions, false);
        Check(g.Level == 1 && g.Muted, "restore slider without changing mute");
        g.Muted = false;
        g.Level = .56f;
        c.Step(sessions, true);
        c = new VolumeAdjuster(path);
        c.Step(sessions, true);
        Check(g.Level == .2f && c.Active && c.Before == 56, "recover while guide still open");
        c = new VolumeAdjuster(path);
        c.Step(sessions, false);
        Check(g.Level == .56f && !c.Pending, "restore on restart without guide");
        c.Step(sessions, true);
        g.Instance = "session2";
        c = new VolumeAdjuster(path);
        c.Step(sessions, false);
        Check(g.Level == .56f && !c.Pending, "reopen after session ended");
        c.Step(sessions, true);
        g.Level = .36f;
        c = new VolumeAdjuster(path);
        c.Step(sessions, false);
        Check(g.Level == .36f && !c.Pending, "recovery respects manual change");
        var b = new FakeAudio
        {
            Key = "headphones:game",
            Instance = "session3",
            Level = .64f
        };
        sessions.Add(b);
        c.Step(sessions, true);
        Check(g.Level == .2f && b.Level == .2f, "multiple outputs");
        c.Retire(b);
        sessions.Remove(b);
        Check(b.Level == .64f && g.Level == .2f, "restore only detached device");
        c.Step(sessions, false);
        Check(g.Level == .36f && !c.Pending, "separate baselines");
        g.Fail = true;
        c.Step(sessions, true);
        Check(c.Failed && !c.Active && g.Level == .36f, "handle failed adjustment");
        g.Fail = false;
        c.Step(sessions, true);
        Check(g.Level == .2f && !c.Failed, "retry a failed adjustment");
        g.Fail = true;
        c.Step(sessions, false);
        Check(c.Pending && c.Failed, "retain failed restore");
        g.Fail = false;
        c.Step(sessions, false);
        Check(!c.Pending && g.Level == .36f, "retry restoration");
        var dummy = new Entry
        {
            bv = "BVDemo000001",
            cid = "1234",
            len = 20,
            title = "原神",
            owner = "431073645",
            p = 1,
            paused = true
        };
        Check(GameVolume.Eligible(dummy, true, 25) && !GameVolume.Eligible(dummy, false, 10) && !GameVolume.Eligible(dummy, true, 5000), "verified player and heartbeat");
        var pause = new GuidePause();
        dummy.paused = false;
        Check(!pause.Sample(dummy, true, false, false, 0), "initial play");
        dummy.paused = true;
        Check(!pause.Sample(dummy, true, false, true, 10) && !pause.Sample(dummy, true, false, true, 600) &&
            !pause.Sample(null, true, false, false, 900), "no boost on seek or page gap");
        Check(!pause.Sample(dummy, true, false, false, 1000) && pause.Sample(dummy, true, false, false, 1330) &&
            pause.Sample(null, true, false, false, 1400), "stable pause and gap");
        Check(!pause.Sample(dummy, true, true, false, 1800) && !pause.Sample(null, false, false, false, 1900),
            "end card and closing are not pauses");
        var pref = new AudioPreference();
        Check(pref.Paused == 40 && pref.pauseTips && pref.Change("pause-200") == null &&
            pref.Change("pause-100").Change("off").Change("on").Paused == 100 &&
            pref.Change("pause-20").Change("tips-off").Paused == 20, "audio preference bounds and re-enable");
        dummy.owner = "111";
        Check(!GameVolume.Eligible(dummy, true, 0), "reject different creator");
        Check(GameRegistry.MatchProcess("YuanShen")?.Badge == "原神" && GameRegistry.MatchProcess("genshinimpact")?.Badge == "原神" &&
            GameRegistry.MatchProcess("StarRail")?.Badge == "星铁" && GameRegistry.MatchProcess("Endfield")?.Badge == "终末地" &&
            GameRegistry.MatchProcess("star-rail-tools") == null && GameRegistry.MatchProcess("PlatformProcess") == null &&
            GameRegistry.MatchProcess("哔哩哔哩") == null && GameRegistry.MatchProcess("launcher") == null,
            "original game aliases, excluding launchers and Bilibili");
        Check(GameVolume.Requested("open", true, false, false) && GameVolume.Requested("open", true, true, false) && !GameVolume.Requested("open", false, true, false), "default includes paused guide");
        Check(!GameVolume.Requested("playing", true, false, false) && GameVolume.Requested("playing", true, true, false), "optional playing only");
        Check(!GameVolume.Requested("off", true, true, false) && !GameVolume.Requested("open", true, true, true), "off and temporary bypass");
        var failPath = Path.Combine(root, "file");
        File.WriteAllText(failPath, "x");
        var invalid = new VolumeAdjuster(Path.Combine(failPath, "no.json"));
        invalid.Step(sessions, true);
        Check(g.Level == .36f && invalid.Failed, "never lower before safe backup");
        Console.WriteLine("OK " + n + " checks");
    }
}
