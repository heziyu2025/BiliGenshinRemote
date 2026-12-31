using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;

sealed class VolumeRecord
{
    public string key { get; set; }
    public string instance { get; set; }
    public float original { get; set; }
    // Older journals were always written at 20%. During a switch either value
    // can be present in the mixer if Windows shuts down between the two writes.
    public int limit { get; set; } = 20;
    public int pending { get; set; }
    internal float At(int cap) => Math.Min(original, cap / 100f);
    internal bool Matches(float value) => VolumeAdjuster.Same(value, At(limit)) ||
        (pending != 0 && VolumeAdjuster.Same(value, At(pending)));
}

sealed class AudioPreference
{
    public string mode { get; set; } = "open";
    public int pauseLevel { get; set; } = 40;
    public bool pauseTips { get; set; } = true;
    internal static readonly int[] Limits = { 20, 30, 40, 50, 60, 100 };
    internal static bool Capped(int level) => level >= 20 && level <= 60 && level % 10 == 0;
    internal int Paused => mode == "playing" ? 100 : pauseLevel;
    internal static string Label(int level) => level == 100 ? "恢复原音量" : level == 20 ? "保持 20%" : "最多 " + level + "%";

    public static bool Valid(string mode) => mode == "open" || mode == "playing" || mode == "off";

    internal AudioPreference Change(string action)
    {
        var next = (AudioPreference)MemberwiseClone();
        next.pauseLevel = Paused;
        switch (action)
        {
            case "off": next.mode = "off"; break;
            case "on": next.mode = Paused == 100 ? "playing" : "open"; break;
            case "tips-on": next.pauseTips = true; break;
            case "tips-off": next.pauseTips = false; break;
            default:
                int cap = Limits.FirstOrDefault(n => action == "pause-" + n);
                if (cap == 0 || mode == "off") return null;
                next.pauseLevel = cap;
                next.mode = cap == 100 ? "playing" : "open";
                break;
        }
        return next;
    }
}

// Session levels are absolute scalars, independent of the system volume.
sealed class VolumeAdjuster
{
    public const float Target = 0.20f;
    readonly LocalFile journal;
    readonly List<VolumeRecord> records;
    readonly HashSet<string> owned = new HashSet<string>();
    public bool Overridden { get; private set; }
    public bool Pending => records.Count != 0;
    public bool Active => owned.Count != 0;
    public bool Failed { get; private set; }
    public int LastRestore { get; private set; } = -1;
    public int Before { get; private set; } = -1;
    public int Level { get; private set; } = -1;
    public bool Muted { get; private set; }

    public static int Percent(float value) => (int)Math.Round(100.0 * value, MidpointRounding.AwayFromZero);
    internal static bool Same(float a, float b) => Math.Abs(a - b) < 0.00005f;
    public VolumeAdjuster(string path)
    {
        journal = new LocalFile(path);
        records = journal.Read<VolumeRecord>(r => r.original > Target && r.original <= 1 &&
            AudioPreference.Capped(r.limit) && (r.pending == 0 || AudioPreference.Capped(r.pending)) &&
            !String.IsNullOrEmpty(r.key) && !String.IsNullOrEmpty(r.instance)).GroupBy(r => r.instance).Select(g => g.First()).ToList();
    }

    public void ResetOverride()
    {
        Overridden = false;
    }

    void Store(VolumeRecord add)
    {
        // Record the original before touching Windows. A write failure leaves the mixer alone.
        journal.Write(records.Concat(new[] { add }).ToArray());
        records.Add(add);
    }

    void Drop(VolumeRecord record)
    {
        owned.Remove(record.instance);
        if (records.Remove(record))
            journal.Write(records.ToArray());
    }

    VolumeRecord Lookup(IGameSound channel) => records.FirstOrDefault(r => r.instance == channel.Instance && r.key == channel.Key);
    void Restore(IGameSound channel, VolumeRecord record)
    {
        float value = channel.Read();
        if (record.Matches(value))
        {
            if (!Same(value, record.original)) channel.SetLevel(record.original);
            value = channel.Read();
            if (!Same(value, record.original))
            {
                Failed = true;
                return;
            }

            LastRestore = Percent(value);
        }
        else if (owned.Contains(record.instance))
            Overridden = true;
        Drop(record);
    }

    public void Retire(IGameSound channel)
    {
        var record = Lookup(channel);
        if (record == null)
            return;
        try
        {
            Restore(channel, record);
        }
        catch
        {
            Failed = true;
        }
        finally
        {
            owned.Remove(record.instance);
        }
    }

    void Recover(IGameSound channel, IList<IGameSound> all)
    {
        if (Lookup(channel) != null)
            return;
        // Windows may retain the previous per-app level across a game relaunch. Only
        // recover a unique match on the same endpoint and app, still exactly at our target.
        var found = records.Where(x => x.key == channel.Key && !owned.Contains(x.instance)).ToArray();
        if (found.Length != 1 || all.Count(x => x.Key == channel.Key) != 1)
            return;
        var record = found[0];
        if (!record.Matches(channel.Read()))
        {
            Drop(record);
            return;
        }

        record.instance = channel.Instance;
        journal.Write(records.ToArray());
    }

    public void Step(IList<IGameSound> sessions, bool want, int limit = 20)
    {
        if (!AudioPreference.Capped(limit)) throw new ArgumentOutOfRangeException(nameof(limit));
        Failed = false;
        LastRestore = -1;
        Before = -1;
        Level = -1;
        Muted = false;
        foreach (var channel in sessions)
        {
            try
            {
                if (records.Count > 0)
                    Recover(channel, sessions);
                var record = Lookup(channel);
                if (record == null)
                    continue;
                float actual = channel.Read();
                if (!record.Matches(actual))
                {
                    if (owned.Contains(record.instance))
                        Overridden = true;
                    Drop(record);
                }
                else if (record.pending != 0)
                {
                    if (Same(actual, record.At(record.pending))) record.limit = record.pending;
                    record.pending = 0;
                    journal.Write(records.ToArray());
                }
            }
            catch
            {
                Failed = true;
            }
        }

        if (Overridden)
            want = false;
        foreach (var channel in sessions)
        {
            try
            {
                var record = Lookup(channel);
                if (!want || Overridden)
                {
                    if (record != null)
                        Restore(channel, record);
                    if (Level < 0)
                        Level = Percent(channel.Read());
                    continue;
                }

                float current = channel.Read();
                bool muted = channel.Muted;
                bool first = record == null;
                if (first && current > limit / 100f + 0.00005f && !muted)
                {
                    record = new VolumeRecord
                    {
                        key = channel.Key,
                        instance = channel.Instance,
                        original = current,
                        limit = limit
                    };
                    Store(record);
                }
                else if (!first && !record.Matches(current))
                {
                    Overridden = true;
                    Drop(record);
                    continue;
                }
                if (record != null && !muted && !Same(current, record.At(limit)))
                {
                    if (!first)
                    {
                        record.pending = limit;
                        try { journal.Write(records.ToArray()); }
                        catch { record.pending = 0; throw; }
                    }
                    // The user may have moved the slider while the journal was being written.
                    if (!Same(channel.Read(), current))
                    {
                        Drop(record);
                        Overridden = true;
                        continue;
                    }

                    channel.SetLevel(record.At(limit));
                    current = channel.Read();
                    if (!Same(current, record.At(limit)))
                    {
                        Failed = true;
                        if (!record.Matches(current)) Drop(record);
                        continue;
                    }
                    if (!first)
                    {
                        record.limit = limit;
                        record.pending = 0;
                        journal.Write(records.ToArray());
                    }
                }

                if (record != null && record.Matches(current))
                {
                    owned.Add(channel.Instance);
                    if (Before < 0 || !muted)
                    {
                        Before = Percent(record.original);
                        Level = Percent(current);
                        Muted = muted;
                    }
                }
                else if (Level < 0 || Before < 0 && Muted && !muted)
                {
                    Level = Percent(current);
                    Muted = muted;
                }
            }
            catch
            {
                Failed = true;
            }
        }
    }
}

// A manual override, pending volume restore or terminated process affects only one game.
sealed class GameTrack
{
    public readonly string Name;
    readonly VolumeAdjuster adjust;
    readonly List<IGameSound> channels = new List<IGameSound>();
    readonly Action<SoundNotice> report;
    bool bypass;
    int screenPid;
    public bool Present { get; private set; }
    public bool Pending => adjust.Pending;
    public SoundLine Last { get; private set; }

    public GameTrack(string name, string path, Action<SoundNotice> report)
    {
        Name = name;
        adjust = new VolumeAdjuster(path);
        this.report = report;
    }

    public void Reset()
    {
        bypass = false;
        adjust.ResetOverride();
    }

    public void Toggle(string id)
    {
        if (Present && Last != null && Last.id == id && !String.IsNullOrEmpty(Last.button))
        {
            bypass = Last.Managed;
            adjust.ResetOverride();
        }
    }

    public void Replace(Dictionary<int, string> games, List<IGameSound> fresh, bool open, int keepPid)
    {
        var ids = games.Where(x => x.Value == Name).Select(x => x.Key).ToArray();
        bool same = ids.Contains(screenPid);
        if (!same)
            Reset();
        Present = open && ids.Length > 0;
        if (Present)
        {
            if (!same)
                screenPid = ids[0];
            if (keepPid != 0 && ids.Contains(keepPid))
                bypass = true;
        }

        foreach (var old in channels)
        {
            if (!fresh.Any(c => c.Instance == old.Instance && ids.Contains(c.Pid)))
                adjust.Retire(old);
            old.Dispose();
        }

        channels.Clear();
        channels.AddRange(fresh.Where(c => ids.Contains(c.Pid)));
    }

    public void Release()
    {
        foreach (var ch in channels)
        {
            adjust.Retire(ch);
            ch.Dispose();
        }

        channels.Clear();
        Present = false;
        Reset();
    }

    void Note(string kind, string title, string detail)
    {
        report(new SoundNotice { Kind = kind, Title = title, Detail = detail, Game = Name, GamePid = screenPid });
    }

    SoundLine State(string kind, string text, string detail, string button = "", bool show = true, bool tips = true)
    {
        var value = new SoundLine
        {
            game = Name,
            kind = kind,
            text = text,
            detail = detail,
            button = button,
            visible = show
        };
        if (value.SameLine(Last))
            return Last;
        bool transition = (kind == "raised" && Last?.Managed == true) ||
            (kind == "active" && (Last?.kind == "raised" || Last?.kind == "paused")) ||
            (kind == "paused" && Last?.Managed == true);
        if (transition)
        {
            if (tips && (kind != "paused" || adjust.LastRestore >= 0))
                Note(kind == "active" ? "resumed" : "raised", Name + "音量 " +
                    (kind == "paused" ? adjust.LastRestore : adjust.Level) + "%",
                    (kind == "active" ? "攻略继续播放" : "攻略已暂停") + "  ·  B 站音量不变");
        }
        else if (kind == "raised" && tips)
            Note(kind, Name + "音量 " + adjust.Level + "%", "攻略已暂停  ·  播放时最多 20%");
        else if (kind == "active" && Last?.kind != "active")
            Note(kind, Name + "音量已降至 20%", detail);
        else if (adjust.LastRestore >= 0 && kind != "active")
            Note("restored", Name + "音量已恢复至 " + adjust.LastRestore + "%", "已恢复原有设置  ·  B 站音量不变");
        else if (kind == "manual" && Last?.kind != kind)
            Note(kind, Name + "已保留手动音量", detail);
        else if ((kind == "kept" || kind == "error") && Last?.kind != kind)
            Note(kind, text, detail);
        Last = value;
        return value;
    }

    public SoundLine Update(bool open, bool playing, AudioPreference options)
    {
        string mode = options.mode;
        bool active = Present && open && mode != "off";
        if (!active && !adjust.Pending && Last?.kind == "idle" && channels.Count == 0) return Last;
        bool wanted = GameVolume.Requested(mode, active, playing, bypass);
        int limit = playing || mode != "open" ? 20 : options.pauseLevel;
        adjust.Step(channels, wanted, limit);
        if (!active)
            Release();
        if (adjust.Failed)
            return State("error", Name + "调音失败", Name + "调音失败，请检查 Windows 音量混合器");
        if (!active)
            return State("idle", "", "", "", false);
        if (bypass)
            return State("bypass", Name + "已恢复", Name + "本次不再调低  ·  B 站音量不变", "重新降低");
        if (adjust.Overridden)
            return State("manual", Name + "手动音量", Name + "保留手动音量  ·  B 站音量不变", "重新降低");
        if (!wanted)
            return State("paused", "等待播放", "攻略播放时" + Name + "将降至 20%", "", false, options.pauseTips);
        if (channels.Count == 0)
            return State("waiting", "等待游戏声音", Name + "暂时没有可调节的音频会话", "", false);
        if (adjust.Muted)
            return State("kept", Name + "已静音", "保留" + Name + "静音  ·  B 站音量不变");
        if (adjust.Active)
        {
            if (limit > 20)
                return State("raised", Name + " " + adjust.Level + "%", "攻略暂停 · " + Name + " " + adjust.Level +
                    "% · 继续播放时 20%", "恢复", tips: options.pauseTips);
            return State("active", Name + " 20%", Name + " " + adjust.Before + "% → 20%  ·  B 站音量不变", "恢复", tips: options.pauseTips);
        }
        return State("kept", Name + " " + adjust.Level + "%", Name + " " + adjust.Level + "%，保持原值  ·  B 站不变");
    }

    public void Stop(Action<string> log)
    {
        adjust.Step(channels, false);
        if (adjust.LastRestore >= 0)
            log("退出时恢复" + Name + "音量 " + adjust.LastRestore + "%");
        Release();
    }
}

// One device scan for all games. Only the ordinary panel owns the audio service.
sealed class GameVolume : IDisposable
{
    readonly Guide guide;
    GameTrack[] tracks;
    GameInfo[] selected;
    readonly string dataFolder;
    void SyncGames()
    {
        var games = GameRegistry.All;
        if (games == selected) return;
        var retained = new Dictionary<string, GameTrack>();
        if (selected != null)
            for (int i = 0; i < selected.Length; i++)
                if (games.Any(g => g.Id == selected[i].Id)) retained[selected[i].Id] = tracks[i];
                else tracks[i].Stop(log);
        tracks = games.Select(g => retained.TryGetValue(g.Id, out var track) ? track :
            new GameTrack(g.Badge, Path.Combine(dataFolder, g.Journal), Report)).ToArray();
        selected = games;
        nextScan = 0;
    }
    readonly LocalFile prefs;
    readonly Thread thread;
    readonly AutoResetEvent wake = new AutoResetEvent(false);
    readonly ConcurrentQueue<string> actions = new ConcurrentQueue<string>();
    readonly Action<string> log;
    readonly Stopwatch time = Stopwatch.StartNew();
    public readonly ConcurrentQueue<SoundNotice> Notices = new ConcurrentQueue<SoundNotice>();
    volatile bool stopping;
    AudioPreference options;
    string mode => options.mode;
    readonly GuidePause pause = new GuidePause();
    long nextScan, until;
    int keepPid;
    readonly Func<Dictionary<int, string>> gamesProvider;
    readonly Func<HashSet<int>, List<IGameSound>> channelsProvider;
    public GameVolume(Guide guide, Action<string> log, string folder = null, int keepPid = 0, Func<Dictionary<int, string>> gamesProvider = null, Func<HashSet<int>, List<IGameSound>> channelsProvider = null)
    {
        this.gamesProvider = gamesProvider ?? SessionMixer.Games;
        this.channelsProvider = channelsProvider ?? SessionMixer.Open;
        this.guide = guide;
        this.log = log;
        this.keepPid = keepPid;
        folder = folder ?? Guide.Folder;
        prefs = new LocalFile(Path.Combine(folder, "audio.json"));
        options = prefs.Read<AudioPreference>(p => AudioPreference.Valid(p.mode) &&
            (AudioPreference.Capped(p.pauseLevel) || p.mode != "open" && p.pauseLevel == 100)).FirstOrDefault() ?? new AudioPreference();
        if (options.mode == "playing") options.pauseLevel = 100;
        dataFolder = folder;
        SyncGames();
        thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "游戏音量"
        };
        thread.SetApartmentState(ApartmentState.MTA);
        guide.ToggleSound = Request;
    }

    void Report(SoundNotice notice)
    {
        log(notice.Title + " / " + notice.Detail);
        Notices.Enqueue(notice);
    }

    public void Start()
    {
        thread.Start();
    }

    public void Request(string action)
    {
        if (stopping)
            return;
        actions.Enqueue(action);
        wake.Set();
    }

    public void Dispose()
    {
        if (stopping)
            return;
        guide.ToggleSound = null;
        stopping = true;
        wake.Set();
        if (thread.IsAlive)
            thread.Join(2200);
    }

    static bool PlayerMinimized(Entry page)
    {
        bool found = false;
        Native.EnumWindows((h, d) =>
        {
            if (Native.IsWindowVisible(h) && Native.IsIconic(h) && Native.TextOf(h, true) == "Chrome_WidgetWin_1" && Native.TextOf(h).Contains(page.title ?? "") && Player.IsBili(h))
            {
                found = true;
                return false;
            }

            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static bool Eligible(Entry page, bool online, int age)
    {
        return online && age >= 0 && age < 4200 && page != null && page.Valid;
    }

    public static bool Requested(string setting, bool open, bool playing, bool skip)
    {
        return open && !skip && (setting == "open" || setting == "playing" && playing);
    }

    void ProcessActions()
    {
        string action;
        while (actions.TryDequeue(out action))
        {
            var change = options.Change(action);
            if (change != null)
            {
                try { prefs.Write(new[] { change }); }
                catch (Exception)
                {
                    Report(new SoundNotice { Kind = "error", Title = "音量设置未保存", Detail = "请检查本地数据目录，仍使用原设置" });
                    continue;
                }
                if ((mode == "off") != (change.mode == "off")) nextScan = 0;
                options = change;
                if (mode == "off")
                    foreach (var track in tracks)
                        track.Reset();
            }
            else if (mode != "off")
            {
                foreach (var track in tracks)
                    track.Toggle(action);
                nextScan = 0;
            }
        }
    }

    void Scan(bool open)
    {
        var games = gamesProvider().Where(kv => selected.Any(g => g.Badge == kv.Value)).ToDictionary(x => x.Key, x => x.Value);
        var pids = new HashSet<int>(games.Keys);
        var fresh = pids.Count > 0 ? channelsProvider(pids) : new List<IGameSound>();
        // A one-time transfer during an in-place update is limited to an existing game PID.
        int hold = open && time.ElapsedMilliseconds < 10000 ? keepPid : 0;
        if (open)
            keepPid = 0;
        foreach (var track in tracks)
            track.Replace(games, fresh, open, hold);
    }

    static SoundBadge Badge(string kind, string text, string detail, string mode)
    {
        return new SoundBadge
        {
            kind = kind,
            text = text,
            detail = detail,
            mode = mode,
            button = ""
        };
    }

    public static SoundBadge Combine(SoundLine[] states, string mode, bool open)
    {
        var shown = states.Where(s => s.visible).ToArray();
        if (shown.Length == 0)
        {
            if (mode == "off")
                return Badge("off", "降音已关", "未自动调节游戏音量", mode);
            if (states.Any(s => s.kind == "paused"))
                return Badge("paused", "等待播放", "播放攻略视频时游戏降至 20%", mode);
            if (states.Any(s => s.kind == "waiting"))
                return Badge("waiting", "等待游戏声音", "等待游戏音频会话", mode);
            return Badge("idle", "自动降音", open ? "等待支持的游戏启动" : "等待游戏和攻略视频同时打开", mode);
        }

        var first = shown[0];
        if (shown.Length == 1)
            return new SoundBadge
            {
                game = first.game,
                kind = first.kind,
                text = first.text,
                detail = first.detail,
                button = first.button,
                mode = mode,
                visible = true,
                games = shown
            };
        int count = shown.Count(x => x.Managed);
        bool raised = shown.Any(x => x.kind == "raised");
        bool error = shown.Any(x => x.kind == "error");
        return new SoundBadge
        {
            kind = error ? "error" : raised ? "raised" : count > 0 ? "active" : "kept",
            text = error ? "调音异常" : raised ? count + " 款 · 暂停" : count > 0 ? count + " 款 20%" : "游戏音量",
            detail = String.Join("  ·  ", shown.Select(s => s.text)) + "  ·  B 站音量不变",
            mode = mode,
            button = "查看",
            visible = true,
            games = shown
        };
    }

    void Publish(SoundBadge badge)
    {
        badge.audio = options;
        if (!badge.Same(guide.Sound))
            guide.Sound = badge;
    }

    void Update()
    {
        SyncGames();
        ProcessActions();
        long ms = time.ElapsedMilliseconds;
        var page = guide.OpenGuide;
        bool current = Eligible(page, guide.Online, unchecked(Environment.TickCount - guide.GuideTick));
        if (current && !page.visible && !pause.Known(page))
            current = PlayerMinimized(page);
        if (current)
            until = ms + 1150;
        bool open = current || ms < until;
        bool enabled = open && mode != "off";
        if ((enabled || tracks.Any(t => t.Pending)) && ms >= nextScan)
        {
            nextScan = ms + (tracks.Any(t => t.Present) ? 1500 : 1000);
            Scan(enabled);
        }

        bool paused = pause.Sample(current ? page : null, open, guide.Ended, guide.Seeking, ms);
        bool playing = !paused && !(mode == "playing" && guide.Ended);
        var states = tracks.Select(t => t.Update(open, playing, options)).ToArray();
        if (!enabled && !tracks.Any(t => t.Pending))
            nextScan = 0;
        Publish(Combine(states, mode, open));
    }

    void Run()
    {
        try
        {
            while (!stopping)
            {
                try
                {
                    Update();
                }
                catch (Exception e)
                {
                    log("音量检查失败 " + e.GetType().Name);
                    foreach (var track in tracks)
                        track.Stop(log);
                    var error = Badge("error", "游戏音量检查失败", "请检查音频设备和 Windows 音量混合器", mode);
                    error.visible = true;
                    if (guide.Sound?.kind != "error")
                        Report(new SoundNotice { Title = error.text, Detail = error.detail, Game = "", Kind = "error" });
                    Publish(error);
                    nextScan = time.ElapsedMilliseconds + 2000;
                }

                wake.WaitOne(guide.Sound?.kind == "error" ? 2400 : 330);
            }
        }
        finally
        {
            foreach (var track in tracks)
                track.Stop(log);
        }
    }
}

sealed class SoundNotice
{
    public int GamePid;
    public string Game, Kind, Title, Detail;
}

// Hold the last confirmed state across short page gaps. A seek or a split-second
// pause while switching parts should not bring the game up over the narration.
sealed class GuidePause
{
    string part;
    bool paused;
    long since = -1;
    public bool Known(Entry page) => page != null && page.Id == part;

    public bool Sample(Entry page, bool open, bool ended, bool seeking, long ms)
    {
        if (!open) { part = null; since = -1; return paused = false; }
        if (page == null || seeking) { since = -1; return paused; }
        bool first = part == null;
        if (!Known(page)) { part = page.Id; since = -1; }
        if (!page.paused || ended) { since = -1; return paused = false; }
        if (since < 0) since = ms;
        if (first || ms - since >= 320) paused = true;
        return paused;
    }
}
