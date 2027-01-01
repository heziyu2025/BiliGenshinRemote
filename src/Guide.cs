using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class GuideCommand
{
    [ScriptIgnore] public bool FromHome { get; set; }
    public string alias { get; set; }
    public string folder { get; set; }
    public string key { get; set; }
    public string label { get; set; }
    public bool? on { get; set; }
    public string op { get; set; }
    public string id { get; set; }
}

class GuideState
{
    public RouteInfo[] routes { get; set; }
    public Entry now { get; set; }
    public GuideCommand action { get; set; }
    public bool blockedCreator { get; set; }
    public bool showing { get; set; }
    public bool full { get; set; }
    public bool ended { get; set; }
    public bool seeking { get; set; }
    public VideoArea viewport { get; set; }
}

class SoundLine
{
    public string game { get; set; }
    public string id => game + "|" + kind;
    internal bool Managed => kind == "active" || kind == "raised";
    public string kind { get; set; }
    public string text { get; set; }
    public string detail { get; set; }
    public string button { get; set; }
    public bool visible { get; set; }

    public bool SameLine(SoundLine other) => other != null && id == other.id && text == other.text && detail == other.detail && button == other.button && visible == other.visible;
}

sealed class SoundBadge : SoundLine
{
    public AudioPreference audio { get; set; }
    public string mode { get; set; }
    public SoundLine[] games { get; set; } = new SoundLine[0];

    public bool Same(SoundBadge other) => SameLine(other) && audio == other.audio && mode == other.mode && games.Length == other.games.Length && games.Select((v, i) => v.SameLine(other.games[i])).All(v => v);
}

class Guide
{
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GenshinBiliRemote");
    const string K = "window.__yyGuideRemote2";
    sealed class ConnectionPreference
    {
        public bool enabled { get; set; }
        public bool elevated { get; set; }
    }

    readonly bool elevated;
    readonly LocalFile preference;
    volatile bool allowIntegration;
    public bool IntegrationEnabled => allowIntegration;

    internal static bool HasPermission(LocalFile preference, bool elevated = false)
    {
        var pref = preference.Read<ConnectionPreference>(x => true);
        return pref.Length == 1 && pref[0].enabled && (!elevated || pref[0].elevated) &&
            String.IsNullOrEmpty(preference.Warning);
    }

    internal bool PersistentConnection => allowIntegration && HasPermission(preference, elevated);
    internal void AllowOnce() => allowIntegration = true;

    public bool SetIntegration(bool enabled)
    {
        try
        {
            preference.Write(new[] { new ConnectionPreference { enabled = enabled, elevated = enabled && elevated } });
            allowIntegration = enabled;
            return true;
        }
        catch
        {
            return false;
        }
    }

    readonly SupportStore support;
    internal Func<string, bool> ConfirmGame;
    public readonly Library Library;
    public volatile Entry[] Entries;
    public volatile Book[] Books;
    readonly Categories categories;
    readonly PlayerScreens monitors;
    public readonly OverlaySettings Overlay;
    public volatile VideoArea Preview;
    internal volatile bool BlockedCreator, PlaybackPanelOpen;
    internal volatile string DisplayedGuide;
    int metaVersion = -1, uiVersion = 0;
    void Rebuild()
    {
        if (displayed == Library.Revision && metaVersion == categories.Revision)
            return;
        Entries = Library.Rows();
        Books = categories.Build(Entries);
        displayed = Library.Revision;
        metaVersion = categories.Revision;
        uiVersion++;
    }

    Entry FindRoute(string key)
    {
        var saved = Library.Find(key);
        if (saved != null)
            return saved;
        return Books.SelectMany(b => b.pages).FirstOrDefault(x => x.Id == key);
    }

    internal void Edit(GuideCommand request)
    {
        var previous = categories.Undo;
        Notice = feedback = categories.Change(request, Books);
        Rebuild();
        var next = categories.Undo;
        feedbackUndo = next != null && previous != next ? next.Token : "";
    }

    public CompletionUndo Undo => categories.Undo;

    public static bool Metadata(string op) => op == "star" || op == "edit" || op == "complete" || op == "restore" || op == "undoCompletion";
    public Entry LatestActive => Books.FirstOrDefault(b => !b.completed && GameRegistry.Supports(b.owner))?.Last;

    public void Organize(string bv, string title, string category)
    {
        commands.Enqueue(new GuideCommand { op = "edit", id = bv, alias = title, folder = category });
    }

    public volatile string Status = "正在连接 B 站…", Notice = "";
    public volatile bool Online, Stopping;
    public volatile Entry Current;
    public volatile Entry OpenGuide;
    public volatile bool Ended, Seeking;
    public volatile int GuideTick;
    public volatile SoundBadge Sound = null;
    public Action<string> ToggleSound = null;
    public Action<string> SettingCommand;
    public volatile PluginSettings Settings;
    public readonly ConcurrentQueue<GuideCommand> commands = new ConcurrentQueue<GuideCommand>();
    readonly JavaScriptSerializer json = new JavaScriptSerializer
    {
        MaxJsonLength = 16777216
    };
    string panel;
    // Both documents can be recreated independently while the library stays alive.
    sealed class Surface
    {
        public readonly string Page;
        public PageLink Link;
        public DateTime Retry;
        public int Sent = -1;
        public Book[] Published;
        public bool Showing, Two;
        public SoundBadge Sound;
        public OverlayOptions Overlay;
        public PluginSettings Settings;
        public GameRegistry.Snapshot Roster;

        public Surface(string page) { Page = page; }

        public void Disconnect()
        {
            Link?.Dispose();
            Link = null;
            Showing = false;
            Published = null;
            Sent = -1;
            Retry = DateTime.UtcNow.AddMilliseconds(950);
        }
    }

    readonly Surface home = new Surface("index"), watch = new Surface("player");
    int displayed = -1;
    string feedback = "", feedbackUndo = "";
    Task loop;
    public Guide(string path = null, bool elevated = false)
    {
        this.elevated = elevated;
        support = new SupportStore(path == null ? SupportStore.FileName : path + ".support.json");
        monitors = new PlayerScreens(path == null ? Folder : Path.GetDirectoryName(Path.GetFullPath(path)));
        Overlay = new OverlaySettings(path == null ? Path.Combine(Folder, "overlay.json") : path + ".overlay.json");
        preference = new LocalFile(path == null ? Path.Combine(Folder, "integration.json") : path + ".integration.json");
        allowIntegration = HasPermission(preference, elevated);
        Library = new Library(path ?? Path.Combine(Folder, "guides.json"));
        categories = new Categories(path == null ? Path.Combine(Folder, "categories.json") : path + ".categories.json");
        Rebuild();
        panel = PanelScripts.Build();
    }

    public void Start()
    {
        loop = Task.Run(Run);
    }

    public void Stop()
    {
        Stopping = true;
        if (loop != null)
            try
            {
                loop.Wait(2000);
            }
            catch
            {
            }
    }

    public void Request(string op, string id = "")
    {
        commands.Enqueue(new GuideCommand { op = op, id = id,
            key = op == "overlay" && Overlay.Simulating ? "simulation" : null });
    }

    internal string ApplyOverlay(GuideCommand cmd) =>
        Overlay.SingleScreen ? Overlay.Apply(cmd.id, cmd.key == "simulation") : "";

    async Task<string> SwitchScreen(bool second, PageLink player)
    {
        if (Overlay.SingleScreen) return Overlay.Simulating ? "请先退出单屏模拟" : "当前仅有一个屏幕";
        return await monitors.Switch(second, player);
    }

    async Task Offline(string message)
    {
        Preview = null;
        BlockedCreator = false;
        Online = false;
        Current = null;
        OpenGuide = null;
        Status = message;
        GuideCommand skipped;
        while (commands.TryDequeue(out skipped))
        {
            if (Metadata(skipped.op))
                Edit(skipped);
            else if (skipped.op == "overlay")
                Notice = ApplyOverlay(skipped);
            else if (skipped.op == "main" || skipped.op == "second")
            {
                try
                {
                    Notice = await SwitchScreen(skipped.op == "second", null);
                }
                catch
                {
                    Notice = "切屏失败，请检查播放窗口";
                }
            }
            else
                Notice = "请先连接 B 站";
        }

        bool initial = allowIntegration;
        for (int i = 0; i < 18 && !Stopping && commands.IsEmpty && allowIntegration == initial; i++)
            await Task.Delay(100);
    }

    async Task Remove(Surface view)
    {
        if (view.Link == null) return;
        try { await view.Link.Eval(K + "?.remove()"); }
        catch (Exception) { /* The window may already be gone. */ }
        finally { view.Disconnect(); }
    }

    async Task Run()
    {
        while (!Stopping)
        {
            try
            {
                if (!allowIntegration)
                {
                    await Task.WhenAll(Remove(home), Remove(watch));
                    Library.Flush();
                    await Offline("内嵌连接已关闭");
                    continue;
                }
                if (home.Link == null && watch.Link == null && !PageLink.Available())
                {
                    await Offline("等待 B 站启动");
                    continue;
                }
                await Tick();
                for (int i = 0; i < (watch.Showing || home.Showing ? 3 : 5) &&
                    !Stopping && allowIntegration && commands.IsEmpty; i++)
                    await Task.Delay(55);
            }
            catch (Exception)
            {
                Library.Flush();
                await Offline("等待 B 站窗口就绪");
            }
        }

        await Task.WhenAll(Remove(home), Remove(watch));
        GuideCommand last;
        while (commands.TryDequeue(out last))
        {
            if (Metadata(last.op))
                Edit(last);
            else if (last.op == "overlay")
                ApplyOverlay(last);
        }

        Library.Flush();
    }

    object Delta(Surface view)
    {
        var current = Books;
        var published = view.Published;
        var changed = published == null ? current : current.Except(published).ToArray();
        var delta = new
        {
            reset = published == null,
            list = changed.Select(b => b.Panel()).ToArray(),
            order = current.Select(b => b.bv).ToArray()
        };
        view.Published = current;
        return delta;
    }

    async Task Push(Surface view, GuideState state, bool reply)
    {
        if (state == null || view.Link == null || Stopping || !allowIntegration)
            return;
        bool playback = view == watch;
        bool multi = playback && !Overlay.SingleScreen;
        bool open = state.showing && !view.Showing;
        view.Showing = state.showing;
        var sound = Sound;
        var overlay = playback && !multi ? Overlay.Current : null;
        var message = reply ? feedback : "";
        var settings = Settings;
        var roster = GameRegistry.Current;
        if (view.Sent >= 0 && !open && multi == view.Two && overlay == view.Overlay &&
            roster == view.Roster && settings == view.Settings && message == "" &&
            (playback ? sound == view.Sound : sound?.audio == view.Sound?.audio) && (!state.showing || view.Sent == uiVersion))
            return;
        string payload = view.Sent != uiVersion ? json.Serialize(Delta(view)) : "null";
        var receipt = Undo;
        string token = reply && receipt != null && receipt.Active && receipt.Message == message && receipt.Token == feedbackUndo ? receipt.Token : "";
        try
        {
            object audio = playback ? (object)sound : new { audio = sound?.audio };
            await view.Link.Eval(K + ".update(" + payload + "," + (multi ? "true" : "false") + "," + json.Serialize(message) + "," + json.Serialize(audio) + "," + json.Serialize(token) + "," + json.Serialize(overlay) + "," + json.Serialize(view.Settings == settings && view.Sent >= 0 ? null : settings) + "," + (view.Sent >= 0 && roster == view.Roster ? "null" : json.Serialize(roster.Panel())) + ")");
            view.Roster = roster;
            view.Settings = settings;
            view.Overlay = overlay;
            view.Sent = uiVersion;
            view.Two = multi;
            view.Sound = sound;
        }
        catch (Exception)
        {
            view.Disconnect();
        }
    }

    string ActiveName(Entry e)
    {
        if (e == null)
            return "";
        return Books.FirstOrDefault(b => b.bv == e.bv)?.name ?? Book.Identify(e.title).name;
    }

    void ReportErrors()
    {
        if (Library.Error != "")
            Status = Library.Error;
        if (categories.Error != "")
            Status = categories.Error;
    }

    public string Recovery
    {
        get
        {
            return (Library.Recovery + " " + categories.Recovery + " " + support.Warning).Trim();
        }
    }

    async Task<GuideState> Poll(Surface view, bool probe = false)
    {
        if (!allowIntegration || Stopping)
            return null;
        try
        {
            if (view.Link == null)
            {
                if (!probe && DateTime.UtcNow < view.Retry)
                    return null;
                view.Link = new PageLink();
                await view.Link.Connect(view.Page);
                if (!allowIntegration || Stopping)
                    return null;
                if (await view.Link.Eval(panel) != "\"ready\"")
                    throw new IOException("窗口尚未就绪");
            }
            var data = await view.Link.Eval(K + (probe ? "?.poll(true)" : "?.poll()"));
            var state = json.Deserialize<GuideState>(data);
            if (state == null)
                view.Disconnect();
            return state;
        }
        catch (Exception)
        {
            // Closing a player or refreshing the home page must not detach the other window.
            view.Disconnect();
            return null;
        }
    }

    internal void ReadPlayback(GuideState state, int tick)
    {
        var current = state.now;
        if (current != null && !current.Valid)
            current = null;
        var preview = current != null && !state.ended && !state.showing && Overlay.SingleScreen && Overlay.Current.enabled
            ? state.viewport?.For(current, tick) : null;
        // Chromium may mark a covered, paused player hidden even while the user is
        // watching it in the overlay. Only credit the exact part shown by DWM.
        if (preview != null && !current.visible && DisplayedGuide == current.Id)
            current.visible = true;
        BlockedCreator = current == null && state.blockedCreator;
        PlaybackPanelOpen = state.showing;
        Ended = state.ended;
        Seeking = state.seeking;
        OpenGuide = current;
        GuideTick = tick;
        Preview = preview;
        Current = current != null && current.visible ? current : null;
    }

    internal string ChangeSupport(GuideCommand cmd)
    {
        var before = GameRegistry.Current;
        var message = support.Change(cmd, ConfirmGame);
        if (before != GameRegistry.Current)
        {
            panel = PanelScripts.Build();
            categories.Invalidate();
            displayed = -1;
            if (OpenGuide != null && !OpenGuide.Valid)
            {
                Library.Flush();
                ReadPlayback(new GuideState(), Environment.TickCount);
                Library.Sample(null);
            }
            Rebuild();
        }
        return message;
    }

    async Task Tick()
    {
        var s = await Poll(watch);
        var index = await Poll(home);
        if (!allowIntegration || Stopping)
            return;
        if (s == null && index == null)
        {
            Library.Flush();
            await Offline("等待 B 站主窗口或播放窗口就绪");
            return;
        }
        Online = true;
        if (s == null && OpenGuide != null)
            Library.Flush();
        ReadPlayback(s ?? new GuideState(), Environment.TickCount);
        Library.Sample(Current);
        Library.SaveIfDue();
        if (s != null)
            categories.Collect(Current, s.routes);
        Rebuild();
        var e = Current;
        Status = e != null ? ActiveName(e) + "   ·   P" + e.p + "   " + e.Progress + "   ·   " + e.part :
            "已连接  ·  点击 B 站顶栏书签查看攻略";
        if (s?.action != null)
            commands.Enqueue(s.action);
        if (index?.action != null && HomeCommand(index.action.op))
        {
            index.action.FromHome = true;
            commands.Enqueue(index.action);
        }
        GuideCommand cmd;
        if (commands.TryDequeue(out cmd))
        {
            try
            {
                switch (cmd.op)
                {
                    case "support":
                        feedback = ChangeSupport(cmd);
                        break;
                    case "setting":
                        if (cmd.id?.StartsWith("audio:", StringComparison.Ordinal) == true)
                        {
                            var change = cmd.id.Substring(6);
                            if (Sound?.audio?.Change(change) != null) ToggleSound?.Invoke(change);
                        }
                        else SettingCommand?.Invoke(cmd.id);
                        break;
                    case "manageSupport":
                    case "show":
                        var target = home.Link ?? watch.Link;
                        if (target != null) await target.Eval(K + (cmd.op == "manageSupport" ? "?.show(true)" : "?.show()"), true);
                        break;
                    case "overlay":
                        feedback = ApplyOverlay(cmd);
                        break;
                    case "sound":
                        var badge = Sound;
                        if (OpenGuide != null && badge != null && badge.games.Any(g => g.id == cmd.id && !String.IsNullOrEmpty(g.button)))
                            ToggleSound?.Invoke(cmd.id);
                        break;
                    case "star":
                    case "edit":
                    case "complete":
                    case "restore":
                    case "undoCompletion":
                        Edit(cmd);
                        break;
                    case "save":
                        feedback = Library.Sample(Current, true) ? "已保存定位点 " + Entry.Clock(Current.sec) : "请先播放已启用 UP 主的攻略";
                        if (Library.Error != "")
                            feedback = Library.Error;
                        break;
                    case "resume":
                    case "anchor":
                    case "begin":
                        var record = FindRoute(cmd.id);
                        if (record == null)
                        {
                            feedback = "找不到这条路线";
                            break;
                        }

                        if (cmd.op == "anchor" && !record.anchor.HasValue)
                        {
                            feedback = "没有已保存的定位点";
                            break;
                        }

                        Library.Flush();
                        feedback = await Jump(record, cmd.op == "anchor" ? record.anchor.Value : cmd.op == "begin" ? 0 : record.sec, cmd.FromHome);
                        break;
                    case "main":
                    case "second":
                        feedback = await SwitchScreen(cmd.op == "second", watch.Link);
                        break;
                    default:
                        return;
                }
            }
            catch
            {
                feedback = "操作失败，请检查播放窗口是否已打开";
            }

            Notice = feedback;
        }

        Rebuild();
        ReportErrors();
        bool replyHome = index != null && (cmd?.FromHome == true || s == null);
        await Push(home, index, replyHome);
        await Push(watch, s, !replyHome);
        feedback = feedbackUndo = "";
    }

    internal static bool HomeCommand(string op) =>
        Metadata(op) || op == "support" || op == "setting" || op == "resume" || op == "anchor" || op == "begin";

    public async Task<string> Jump(Entry r, double position, bool fromHome = false)
    {
        if (!GameRegistry.Supports(r.owner)) return "请先在插件设置中启用该 UP 主";
        if (!r.Valid || position < 0 || position > r.len + 1)
            return "记录不完整";
        double t = Math.Round(Math.Max(0, Math.Min(position, r.len - .25)), 3);
        string seek = K + ".seek('" + r.bv + "','" + r.cid + "'," + t.ToString(CultureInfo.InvariantCulture) + ")";
        if (!fromHome && watch.Link != null && Current?.Id == r.Id && await watch.Link.Eval(seek, true) == "true")
            return "已跳转到 " + Entry.Clock(t);
        using (var index = new PageLink())
        {
            await index.Connect("index");
            var opts = json.Serialize(new { type = "ugc", bvid = r.bv, cid = long.Parse(r.cid), p = r.p, t = (int)Math.Floor(t) });
            if (!allowIntegration || Stopping)
                return "内嵌连接已关闭";
            var open = "(()=>{if(location.origin!=='https://bilipc.bilibili.com'||location.pathname!=='/index.html')return false;window.biliBridgePc.callNative('window/openPlayerWindow'," + opts + ");return true})()";
            if (await index.Eval(open, true) != "true")
                return "请打开 B 站主窗口重试";
        }

        for (int i = 0; i < 32 && !Stopping && allowIntegration; i++)
        {
            await Task.Delay(250);
            // Home can start playback before player.html even exists.
            var v = await Poll(watch, true);
            if (v == null || !allowIntegration || Stopping)
                continue;
            if (v.now?.Id == r.Id && v.now.Valid && v.now.visible)
            {
                if (Math.Abs(v.now.sec - t) > .6 || v.now.paused)
                {
                    if (await watch.Link.Eval(seek, true) != "true")
                        continue;
                }

                return "已打开 P" + r.p + " · " + Entry.Clock(t);
            }
        }

        return "已请求播放，尚未确认分 P 和进度";
    }
}
