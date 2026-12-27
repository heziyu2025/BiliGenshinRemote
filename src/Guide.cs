using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class GuideCommand
{
    public string alias { get; set; }
    public string folder { get; set; }
    public string op { get; set; }
    public string id { get; set; }
}

class GuideState
{
    public RouteInfo[] routes { get; set; }
    public Entry now { get; set; }
    public GuideCommand action { get; set; }
    public bool showing { get; set; }
    public bool full { get; set; }
    public bool ended { get; set; }
    public VideoArea viewport { get; set; }
}

class SoundLine
{
    public string game { get; set; }
    public string id => game + "|" + kind;
    public string kind { get; set; }
    public string text { get; set; }
    public string detail { get; set; }
    public string button { get; set; }
    public bool visible { get; set; }

    public bool SameLine(SoundLine other) => other != null && id == other.id && text == other.text && detail == other.detail && button == other.button && visible == other.visible;
}

sealed class SoundBadge : SoundLine
{
    public string mode { get; set; }
    public SoundLine[] games { get; set; } = new SoundLine[0];

    public bool Same(SoundBadge other) => SameLine(other) && mode == other.mode && games.Length == other.games.Length && games.Select((v, i) => v.SameLine(other.games[i])).All(v => v);
}

class Guide
{
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GenshinBiliRemote");
    const string K = "window.__yyGuideRemote2";
    sealed class ConnectionPreference
    {
        public bool enabled { get; set; }
    }

    readonly LocalFile preference;
    volatile bool allowIntegration;
    public bool IntegrationEnabled => allowIntegration;

    public bool SetIntegration(bool enabled)
    {
        try
        {
            preference.Write(new[] { new ConnectionPreference { enabled = enabled } });
            allowIntegration = enabled;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public readonly Library Library;
    public volatile Entry[] Entries;
    public volatile Book[] Books;
    readonly Categories categories;
    readonly PlayerScreens monitors;
    public readonly OverlaySettings Overlay;
    public volatile VideoArea Preview;
    internal volatile string DisplayedGuide;
    OverlayOptions sentOverlay;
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
    public Entry LatestActive => Books.FirstOrDefault(b => !b.completed)?.Last;

    public void Organize(string bv, string title, string category)
    {
        commands.Enqueue(new GuideCommand { op = "edit", id = bv, alias = title, folder = category });
    }

    public volatile string Status = "正在连接 B 站…", Notice = "";
    public volatile bool Online, Stopping;
    public volatile Entry Current;
    public volatile Entry OpenGuide;
    public volatile bool Ended;
    public volatile int GuideTick;
    public volatile SoundBadge Sound = null;
    public Action<string> ToggleSound = null;
    SoundBadge previousSound;
    public readonly ConcurrentQueue<GuideCommand> commands = new ConcurrentQueue<GuideCommand>();
    readonly JavaScriptSerializer json = new JavaScriptSerializer
    {
        MaxJsonLength = 16777216
    };
    readonly string panel;
    PageLink player;
    int sent = -1, displayed = -1;
    Book[] published;
    bool priorOpen;
    bool two;
    string feedback = "", feedbackUndo = "";
    Task loop;
    public Guide(string path = null)
    {
        monitors = new PlayerScreens(path == null ? Folder : Path.GetDirectoryName(Path.GetFullPath(path)));
        Overlay = new OverlaySettings(path == null ? Path.Combine(Folder, "overlay.json") : path + ".overlay.json");
        preference = new LocalFile(path == null ? Path.Combine(Folder, "integration.json") : path + ".integration.json");
        var pref = preference.Read<ConnectionPreference>(x => true);
        // A missing or corrupted permission always requires fresh confirmation.
        allowIntegration = pref.Length == 1 && pref[0].enabled && String.IsNullOrEmpty(preference.Warning);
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
        commands.Enqueue(new GuideCommand { op = op, id = id });
    }

    async Task Offline(string message)
    {
        Preview = null;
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
                Notice = Overlay.Apply(skipped.id);
            else if (skipped.op == "main" || skipped.op == "second")
            {
                try
                {
                    Notice = await monitors.Switch(skipped.op == "second", null);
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

    async Task Run()
    {
        while (!Stopping)
        {
            if (!allowIntegration)
            {
                await Offline("本地模式  ·  点「连接 B 站」使用攻略面板");
                continue;
            }

            try
            {
                using (player = new PageLink())
                {
                    await player.Connect("player");
                    if (!allowIntegration || Stopping)
                        continue;
                    await Install();
                    while (!Stopping && allowIntegration)
                    {
                        await Tick();
                        for (int i = 0; i < (priorOpen ? 3 : 5) && !Stopping && commands.IsEmpty; i++)
                            await Task.Delay(55);
                    }

                    await player.Eval(K + "?.remove()");
                }
            }
            catch (Exception ex)
            {
                await Offline(ex is InvalidOperationException ? "等待 B 站播放页就绪" : "未连接内嵌面板，请点「连接 B 站」");
            }
            finally
            {
                Library.Flush();
            }
        }

        GuideCommand last;
        while (commands.TryDequeue(out last))
        {
            if (Metadata(last.op))
                Edit(last);
            else if (last.op == "overlay")
                Overlay.Apply(last.id);
        }

        Library.Flush();
    }

    object Delta()
    {
        var current = Books;
        var changed = published == null ? current : current.Except(published).ToArray();
        var delta = new
        {
            reset = published == null,
            list = changed.Select(b => b.Panel()).ToArray(),
            order = current.Select(b => b.bv).ToArray()
        };
        published = current;
        return delta;
    }

    async Task Push(GuideState s)
    {
        bool multi = Screen.AllScreens.Length > 1;
        bool open = s.showing && !priorOpen;
        priorOpen = s.showing;
        var sound = Sound;
        var overlay = multi ? null : Overlay.Current;
        if (sent < 0 || open || multi != two || overlay != sentOverlay || feedback != "" || sound != previousSound || s.showing && sent != uiVersion)
        {
            string payload = sent != uiVersion ? json.Serialize(Delta()) : "null";
            var receipt = Undo;
            string token = receipt != null && receipt.Active && receipt.Message == feedback && receipt.Token == feedbackUndo ? receipt.Token : "";
            await player.Eval(K + ".update(" + payload + "," + (multi ? "true" : "false") + "," + json.Serialize(feedback) + "," + json.Serialize(sound) + "," + json.Serialize(token) + "," + json.Serialize(overlay) + ")");
            sentOverlay = overlay;
            sent = uiVersion;
            feedback = feedbackUndo = "";
            two = multi;
            previousSound = sound;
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
            return (Library.Recovery + " " + categories.Recovery).Trim();
        }
    }

    async Task Install()
    {
        Preview = null;
        if (await player.Eval(panel) != "\"ready\"")
            throw new IOException("无播放页");
        sent = -1;
        published = null;
        priorOpen = false;
        Online = true;
    }

    internal void ReadPlayback(GuideState state, int tick)
    {
        var current = state.now;
        if (current != null && !current.Valid)
            current = null;
        var preview = current != null && !state.ended && !state.showing && Overlay.Current.enabled
            ? state.viewport?.For(current, tick) : null;
        // Chromium may mark a covered, paused player hidden even while the user is
        // watching it in the overlay. Only credit the exact part shown by DWM.
        if (preview != null && !current.visible && DisplayedGuide == current.Id)
            current.visible = true;
        OpenGuide = current;
        Ended = state.ended;
        GuideTick = tick;
        Preview = preview;
        Current = current != null && current.visible ? current : null;
    }

    async Task Tick()
    {
        string data = await player.Eval(K + "?.poll()");
        if (!allowIntegration || Stopping)
            return;
        if (data == "null")
        {
            await Install();
            return;
        }

        var s = json.Deserialize<GuideState>(data);
        ReadPlayback(s, Environment.TickCount);
        Entry e = Current;
        Library.Sample(Current);
        Library.SaveIfDue();
        categories.Collect(Current, s.routes);
        Rebuild();
        Status = Current != null ? ActiveName(e) + "   ·   P" + e.p + "   " + e.Progress + "   " + e.part : "已连接  ·  播放你的影月月的视频时自动保存";
        if (s.action != null)
            commands.Enqueue(s.action);
        GuideCommand cmd;
        if (commands.TryDequeue(out cmd))
        {
            try
            {
                switch (cmd.op)
                {
                    case "overlay":
                        if (Screen.AllScreens.Length == 1)
                            feedback = Overlay.Apply(cmd.id);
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
                        feedback = Library.Sample(Current, true) ? "已保存定位点 " + Entry.Clock(Current.sec) : "请先播放你的影月月的攻略";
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
                        feedback = await Jump(record, cmd.op == "anchor" ? record.anchor.Value : cmd.op == "begin" ? 0 : record.sec);
                        break;
                    case "main":
                    case "second":
                        feedback = await monitors.Switch(cmd.op == "second", player);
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
        await Push(s);
    }

    public async Task<string> Jump(Entry r, double position)
    {
        if (!r.Valid || position < 0 || position > r.len + 1)
            return "记录不完整";
        double t = Math.Round(Math.Max(0, Math.Min(position, r.len - .25)), 3);
        string seek = K + ".seek('" + r.bv + "','" + r.cid + "'," + t.ToString(CultureInfo.InvariantCulture) + ")";
        if (Current?.Id == r.Id && await player.Eval(seek, true) == "true")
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
            var v = json.Deserialize<GuideState>(await player.Eval(K + "?.poll(true)"));
            if (v == null)
            {
                await Install();
                continue;
            }

            if (v.now?.Id == r.Id && v.now.Valid && v.now.visible)
            {
                if (Math.Abs(v.now.sec - t) > .6 || v.now.paused)
                {
                    if (await player.Eval(seek, true) != "true")
                        continue;
                }

                return "已打开 P" + r.p + " · " + Entry.Clock(t);
            }
        }

        return "已请求播放，尚未确认分 P 和进度";
    }
}
