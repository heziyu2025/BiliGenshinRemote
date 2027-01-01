using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;

partial class Remote : Form
{
    const string NameText = "原神攻略遥控器", RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "GenshinBiliRemote";
    const int FirstId = 0x5151;
    readonly int[] actions =
    {
        0,
        -1,
        1
    };
    readonly bool[] registered = new bool[3];
    readonly bool[] held = new bool[3];
    readonly long[] lastPress =
    {
        -1000,
        -1000,
        -1000
    };
    readonly Stopwatch elapsed = Stopwatch.StartNew();
    readonly System.Windows.Forms.Timer scan = new System.Windows.Forms.Timer
    {
        Interval = 12
    };
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    static bool Down(int key) => GetAsyncKeyState(key) < 0;
    static readonly bool Admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    static readonly string logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GenshinBiliRemote", "status.log");
    void Log(string message)
    {
        // An elevated worker must not write files under a user-controlled directory.
        if (Basic || Worker || Admin)
            return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            var file = new FileInfo(logPath);
            if (file.Exists && file.Length > 32768)
                File.WriteAllText(logPath, "");
            File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + message + Environment.NewLine);
        }
        catch
        {
        }
    }

    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer
    {
        Interval = 250
    };
    readonly NotifyIcon tray = new NotifyIcon();
    internal readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly ToolStripMenuItem enabledMenu = new ToolStripMenuItem("启用游戏热键")
    {
        CheckOnClick = true,
        Checked = true
    };
    readonly ToolStripMenuItem startup = new ToolStripMenuItem("登录 Windows 时启动并常驻检测 B 站");
    readonly Label status = new Label(), player = new Label(), hint = new Label();
    readonly Color ink = Color.FromArgb(25, 41, 72), sub = Color.FromArgb(86, 102, 128);
    readonly SemaphoreSlim transport = new SemaphoreSlim(1);
    readonly EventWaitHandle showRequest;
    IntPtr h, lastFg, listener;
    int pending, ticks;
    bool inGame, quitting, polling;
    string lastError = "";
    DateTime hintUntil;
    float scale;
    delegate void ForegroundCallback(IntPtr hook, uint type, IntPtr hwnd, int obj, int child, uint thread, uint time);
    ForegroundCallback onFocus;
    [DllImport("user32.dll")]
    static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, ForegroundCallback cb, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")]
    static extern bool UnhookWinEvent(IntPtr hook);
    static Process owner;
    static EventWaitHandle allowHotkeys;
    static bool Worker => owner != null;

    readonly string basicReason;
    bool Basic => basicReason != null;
    static SupportStore workerSupport;
    static bool PanelOnly;
    Process worker;
    bool requesting, followClient;
    int absentChecks;
    bool KeysAvailable => !PanelOnly || WorkerRunning;
    bool AdminKeys => Admin || WorkerRunning;
    bool WorkerRunning
    {
        get
        {
            try
            {
                return worker != null && !worker.HasExited;
            }
            catch
            {
                return false;
            }
        }
    }

    Guide guide;
    Label guideInfo = new Label(), perm = new Label();
    TextBox search = new TextBox();
    IconButton connect;
    static string Signal(int pid) => @"Local\BiliGuideKeys2." + pid;
    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        int parent;
        if (args.Length == 2 && args[0] == "--keys" && int.TryParse(args[1], out parent))
        {
            if (!Admin)
                return;
            try
            {
                owner = Process.GetProcessById(parent);
                if (owner.SessionId != Process.GetCurrentProcess().SessionId || !String.Equals(owner.MainModule.FileName, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                    return;
                allowHotkeys = EventWaitHandle.OpenExisting(Signal(parent));
                workerSupport = new SupportStore(SupportStore.FileName);
            }
            catch
            {
                return;
            }

            using (var ev = new EventWaitHandle(false, EventResetMode.AutoReset))
            using (var app = new Remote(ev))
                Application.Run();
            return;
        }

        if (args.Length == 2 && args[0] == "--update-shared")
        {
            Environment.ExitCode = Admin && ClientShortcuts.Current ? ReleaseInstaller.Install(args[1]) : 2;
            return;
        }

        if (args.Length == 1 && (args[0] == "--install-shared" || args[0] == "--restore-shared"))
        {
            Environment.ExitCode = Admin ? ClientShortcuts.Shared(args[0] == "--restore-shared") : 2;
            return;
        }

        string reason = Admin ? StartupIdentity.RestartNormally(args) : null;
        if (Admin && reason == null) return; // Explorer accepted the normal restart.

        bool launch = args.Contains("--bili");
        bool background = args.Contains("--tray");
        bool setup = args.Contains("--setup");
        var preference = new LocalFile(Path.Combine(Guide.Folder, "integration.json"));
        // Unlinked users of the shared shortcut still open the stock client without a port.
        if (launch && !Guide.HasPermission(preference))
        {
            LaunchClient(false);
            return;
        }

        bool first;
        using (var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GenshinBiliRemote.Open.02", out first))
        {
            if (!first)
            {
                if (setup) Environment.ExitCode = 2;
                else if (!background) ev.Set();
                return;
            }

            PanelOnly = args.Contains("--panel-only");
            bool grant = false;
            if (Admin && !Guide.HasPermission(preference, true))
            {
                if (setup) { Environment.ExitCode = 1; return; }
                var choice = background ? DialogResult.No : ChooseElevated(reason, PanelOnly);
                if (choice == DialogResult.Cancel) return;
                if (choice == DialogResult.No)
                {
                    if (PanelOnly) return;
                    if (launch) LaunchClient(false);
                    RunBasic(ev, reason);
                    return;
                }
                grant = true;
            }

            var library = new Guide(elevated: Admin);
            if (grant && !library.SetIntegration(true))
            {
                library.AllowOnce();
                MessageBox.Show("连接偏好未能保存，授权仅本次有效。", NameText);
            }
            if (setup)
            {
                Environment.ExitCode = InitialSetup(library, true) ? 0 : 1;
                return;
            }
            bool normal = !launch && !background && !args.Contains("--manage") && !PanelOnly;
            if (normal && !Admin && !InitialSetup(library, false))
                return;
            using (allowHotkeys = new EventWaitHandle(false, EventResetMode.ManualReset, Signal(Process.GetCurrentProcess().Id)))
            using (var app = new Remote(ev))
            {
                app.guide = library;
                app.InitPlugin();
                app.guide.Start();
                try
                {
                    int keepPid = 0;
                    string keep = args.FirstOrDefault(a => a.StartsWith("--keep-volume=", StringComparison.Ordinal));
                    if (keep != null)
                        int.TryParse(keep.Substring("--keep-volume=".Length), out keepPid);
                    app.StartVolume(keepPid);
                    app.followClient = (launch || normal) && !app.startup.Checked;
                    if (launch)
                        app.StartClient();
                    else if (!background)
                    {
                        if (args.Contains("--manage"))
                            app.OpenPanel();
                        else
                            app.AttachClient();
                    }
                    Application.Run();
                }
                finally
                {
                    app.StopVolume();
                }
            }
        }
    }

    static void RunBasic(EventWaitHandle ev, string reason)
    {
        // Game and keyboard choices are read-only on disk in this mode.
        try { new SupportStore(SupportStore.FileName); }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            reason += " 游戏名单读取失败，已使用默认名单。";
        }
        using (var app = new Remote(ev, reason))
        {
            app.NotifyBasic();
            Application.Run();
        }
    }

    async void StartKeys()
    {
        if (Basic || Worker || requesting || AdminKeys)
            return;
        requesting = true;
        if (!enabledMenu.Checked) enabledMenu.Checked = true;
        allowHotkeys.Reset();
        var info = new ProcessStartInfo(Application.ExecutablePath, "--keys " + Process.GetCurrentProcess().Id)
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Application.StartupPath
        };
        try
        {
            worker = await Task.Run(() => Process.Start(info));
            Log("已请求启动管理员热键服务");
        }
        catch (Exception)
        {
            Log("未获得管理员热键权限");
            if (!quitting)
                tray.ShowBalloonTip(4000, NameText, "未获得管理员权限。可从托盘菜单重试，内嵌书签仍可用。", ToolTipIcon.Warning);
        }
        finally
        {
            requesting = false;
            if (!quitting)
            {
                Sync(true);
                if (WorkerRunning && enabledMenu.Checked) allowHotkeys.Set();
                RefreshPlugin();
            }
        }
    }

    int U(float value) => (int)Math.Round(value * scale);
    Rectangle R(int x, int y, int w, int height) => new Rectangle(U(x), U(y), U(w), U(height));
    Font F(float px, bool bold = false) => new Font("Microsoft YaHei UI", px * scale, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    void Caption(Label label, string text, int x, int y, int w, int height, float font, Color color, bool bold = false)
    {
        label.Bounds = R(x, y, w, height);
        label.Text = text;
        label.ForeColor = color;
        label.Font = F(font, bold);
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.AutoEllipsis = true;
        label.UseMnemonic = false;
        Controls.Add(label);
    }

    void NotifyBasic()
    {
        tray.ShowBalloonTip(6500, NameText + " · 基础热键模式",
            basicReason + "\n请单独打开 B 站客户端播放视频，切到支持的游戏后使用热键。\n" + KeyHelp,
            ToolTipIcon.Info);
    }

    void BasicMenu()
    {
        menu.Items.Add(new ToolStripMenuItem("基础热键模式  ·  v" + ClientShortcuts.Version) { Enabled = false });
        menu.Items.Add(enabledMenu);
        menu.Items.Add(Basic ? "按键设置（仅本次）" : "按键设置", null, (s, e) => EditHotkeys());
        // Allow games outside the default list without writing user files as administrator.
        var games = new ToolStripMenuItem("选择游戏（仅本次）");
        foreach (var game in GameRegistry.Current.Catalog)
        {
            var item = new ToolStripMenuItem(game.Name.Replace("&", "&&")) {
                Checked = GameRegistry.Current.Allowed.Contains(game.Id), CheckOnClick = true
            };
            item.Click += (s, e) =>
            {
                var next = GameRegistry.Current.Options.Copy();
                next.Edit(new GuideCommand { id = "game", key = game.Id, on = item.Checked }, null);
                GameRegistry.Apply(next);
                Sync(true);
            };
            games.DropDownItems.Add(item);
        }
        menu.Items.Add(games);
        menu.Items.Add("使用说明与权限提示", null, (s, e) => MessageBox.Show(
            basicReason + "\n\n请单独打开哔哩哔哩桌面客户端并播放视频，再切回已启用的游戏。\n" +
            KeyHelp + "\n\n本模式不连接登录页面，书签、进度、小窗、自动暂停和降音均未启用。" +
            "\n如需完整功能，请从托盘退出后双击遥控器，选择「是」。\nB 站客户端默认位置\n" + ClientShortcuts.Client +
            "\n\n右键托盘图标可临时切换游戏，退出后恢复原名单。", NameText + " · 基础热键", MessageBoxButtons.OK, MessageBoxIcon.Information));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出", null, (s, e) => Quit());
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left) NotifyBasic();
        };
    }

    internal Remote(EventWaitHandle ev, string basic = null, string keyPath = null)
    {
        showRequest = ev;
        basicReason = basic;
        shortcuts = new HotkeyStore(keyPath ?? Path.Combine(Guide.Folder, "hotkeys.json"));
        keyboard = KeyboardProfile.Detect();
        bindings = shortcuts.Value.Resolve(keyboard.Compact);
        keyNames = bindings.Select(HotkeyOptions.Label).ToArray();
        AutoScaleMode = AutoScaleMode.None;
        Text = NameText;
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
            scale = g.DpiX / 96f;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Color.FromArgb(246, 248, 252);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        if (Basic) BasicMenu();
        else if (!Worker) SetupFullMenu();
        enabledMenu.CheckedChanged += (s, e) =>
        {
            if (!Worker && !Basic)
            {
                if (enabledMenu.Checked) PanelOnly = false;
                if (enabledMenu.Checked && WorkerRunning) allowHotkeys.Set();
                else allowHotkeys.Reset();
                if (updates != null && !PanelOnly && updates.Settings.hotkeys != enabledMenu.Checked)
                {
                    updates.Settings.hotkeys = enabledMenu.Checked;
                    if (!updates.Save()) Say("未能保存热键设置");
                }
                RefreshPlugin();
            }

            Sync(true);
        };
        tray.Icon = Icon;
        tray.ContextMenuStrip = menu;
        tray.Text = NameText;
        tray.Visible = !Worker;
        FormClosing += (s, e) =>
        {
            if (!quitting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        };
        Resize += (s, e) =>
        {
            if (WindowState == FormWindowState.Minimized)
                Hide();
        };
        HandleDestroyed += (s, e) =>
        {
            OverlayKeys(false);
            for (int i = 0; i < registered.Length; i++)
                if (registered[i])
                {
                    Native.UnregisterHotKey(h, FirstId + i);
                    registered[i] = false;
                }

            h = IntPtr.Zero;
        };
        HandleCreated += (s, e) =>
        {
            h = Handle;
            if (!quitting)
                Sync(true);
        };
        if (Worker || PanelOnly) enabledMenu.Checked = Worker && allowHotkeys.WaitOne(0);
        h = Handle;
        onFocus = (hook, type, hwnd, obj, child, thread, time) =>
        {
            if (!quitting)
                Sync(false);
        };
        listener = SetWinEventHook(3, 3, IntPtr.Zero, onFocus, 0, 0, 0);
        tick.Tick += (s, e) =>
        {
            if (deviceRefresh > 0 && editor == null && --deviceRefresh == 0 && shortcuts.Value.mode == 0)
                RefreshBindings();
            if (Worker)
            {
                if (owner.HasExited)
                {
                    Quit();
                    return;
                }

                if (ticks % 4 == 0)
                    try
                    {
                        if (workerSupport.Reload()) Sync(true);
                        if (shortcuts.Reload()) RefreshBindings();
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                bool enable = allowHotkeys.WaitOne(0);
                if (enabledMenu.Checked != enable)
                    enabledMenu.Checked = enable;
            }
            else if (Basic)
            {
                if (showRequest.WaitOne(0)) NotifyBasic();
            }
            else
            {
                if (showRequest.WaitOne(0)) StartClient();
                if (worker != null && !WorkerRunning)
                {
                    worker.Dispose();
                    worker = null;
                    Sync(true);
                    RefreshPlugin();
                }
                PeriodicCheck();
                if (ticks % 6 == 0) ScanGamePermissions();
                if (!settingsBusy && !installing && !requesting && ticks % 8 == 0)
                {
                    bool running = ClientRunning();
                    if (WatchClient(running)) running = true;
                    absentChecks = !followClient || running ? 0 : absentChecks + 1;
                    if (absentChecks >= 3)
                    {
                        Quit();
                        return;
                    }
                }
                if (guide != null)
                {
                    RefreshGuide();
                    RefreshVolume();
                }
            }

            // Shared executable names can become identifiable once the game sets its title.
            Sync(++ticks % 12 == 0);
            if (Basic || Worker) return;
            RefreshOverlay();
            if (Visible && ticks % 8 == 0)
                RefreshPlayer();
            if (Visible && DateTime.Now > hintUntil)
                hint.Text = defaultHint;
        };
        scan.Tick += (s, e) => PollKeys();
        Log(Application.ProductVersion + " 启动 / " + (Worker ? "管理员热键" : PanelOnly ? "仅面板" : "普通权限"));
        Sync(true);
        tick.Start();
    }

    void SetupFullMenu()
    {
        MakePanel();
        records.MouseDoubleClick += (s, e) =>
        {
            int i = records.IndexFromPoint(e.Location);
            if (i >= 0 && i < items.Count && RowAction(items[i], e.Location, records.GetItemRectangle(i)) == "")
                Command("resume", items[i].Page.Id);
        };
        menu.Items.Add("打开 B 站攻略书签", null, (s, e) => OpenBookmarks());
        menu.Items.Add(enabledMenu);
        menu.Items.Add(Basic ? "按键设置（仅本次）" : "按键设置", null, (s, e) => EditHotkeys());
        menu.Items.Add(volumeItem);
        var gameMenu = menu.Items.Add("游戏检测与权限", null, (s, e) => ShowGames());
        menu.Opening += (s, e) => gameMenu.Text = "游戏检测与权限  ·  " + GameRegistry.All.Length + " 款";
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        SetupScreenMenu();
        menu.Items.Add("继续最近攻略", null, (s, e) =>
        {
            var r = guide?.LatestActive;
            if (r != null)
                Command("resume", r.Id);
            else
                OpenBookmarks();
        });
        menu.Items.Add(new ToolStripSeparator());
        if (Admin)
            menu.Items.Add(new ToolStripMenuItem("遥控器已使用管理员权限") { Enabled = false });
        else
            menu.Items.Add("游戏热键无响应？申请管理员权限", null, (s, e) => StartKeys());
        PluginMenu();
        menu.Items.Add("关闭内嵌连接", null, (s, e) =>
        {
            if (guide == null)
                return;
            if (!guide.SetIntegration(false))
            {
                Say("关闭连接失败，请检查配置目录");
                return;
            }

            Say("已停止连接。请从 B 站托盘退出客户端以关闭本机调试端口。");
        });
        if (!Admin) menu.Items.Add("查看运行记录", null, (s, e) =>
        {
            try
            {
                Process.Start(Path.Combine(Environment.SystemDirectory, "notepad.exe"), "\"" + logPath + "\"");
            }
            catch
            {
                MessageBox.Show("无法打开记录", NameText);
            }
        });
        menu.Items.Add("退出", null, (s, e) => Quit());
        startup.Checked = StartsWithWindows();
        startup.Click += (s, e) => ChangeStartup();
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
                OpenBookmarks();
        };
    }

    void Say(string message)
    {
        hint.Text = message;
        hintUntil = DateTime.Now.AddSeconds(4);
        if (!Visible && !quitting && !Worker)
            tray.ShowBalloonTip(2400, NameText, message, ToolTipIcon.Info);
    }

    bool ConfirmIntegration(bool launch)
    {
        var action = (Admin ? ElevatedDetail + "\n\n" : "") +
            (launch ? "启动 B 站，开启仅限本机的临时调试端口。" : "连接当前 B 站客户端已开启的本机调试端口。");
        var detail = "\n\n将读取已启用 UP 主的视频进度和字幕，把本地攻略列表送到主窗口和播放页以显示菜单。其他本机程序也可能接触已登录页面。\n\n允许后会记住此选择。可从本工具托盘关闭连接。完全退出 B 站才能关闭端口。";
        if (MessageBox.Show(this, action + detail, "允许连接 B 站？", MessageBoxButtons.OKCancel, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.OK)
            return false;
        if (guide.SetIntegration(true))
            return true;
        Say("无法保存连接设置，请检查配置目录");
        return false;
    }

    static bool ClientRunning()
    {
        int session;
        using (var self = Process.GetCurrentProcess()) session = self.SessionId;
        var clients = Process.GetProcessesByName("哔哩哔哩");
        try
        {
            foreach (var p in clients)
            {
                try { if (p.SessionId == session && !p.HasExited) return true; }
                catch (InvalidOperationException) { }
            }
            return false;
        }
        finally { foreach (var p in clients) p.Dispose(); }
    }

    internal static ProcessStartInfo ClientStartInfo(bool embedded)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "bilibili");
        var exe = Path.Combine(dir, "哔哩哔哩.exe");
        var args = embedded ? "--remote-debugging-port=0 --remote-debugging-address=127.0.0.1" : "";
        return new ProcessStartInfo(exe, args) { UseShellExecute = false, WorkingDirectory = dir };
    }

    // A second Electron startup with port=0 overwrites the active instance's
    // DevToolsActivePort before the second process exits. Only cold-start with it.
    internal static bool NeedsPort(bool allowed, bool running) => allowed && !running;

    static void LaunchClient(bool embedded)
    {
        try
        {
            using (Process.Start(ClientStartInfo(embedded))) { }
        }
        catch (Exception)
        {
            MessageBox.Show("无法启动 B 站，请检查哔哩哔哩桌面客户端的安装位置。", NameText);
        }
    }

    void StartClient()
    {
        absentChecks = 0;
        bool running = ClientRunning();
        // Re-running the official binary activates the existing Electron instance.
        LaunchClient(NeedsPort(guide.IntegrationEnabled, running));
        if (!running) missingChecks = 0;
    }

    void OpenBookmarks()
    {
        if (!guide.Online)
        {
            AttachClient();
            return;
        }
        StartClient();
        guide.Request("show");
    }

    void AttachClient()
    {
        if (guide == null) return;
        bool available = PageLink.Available();
        if (!guide.IntegrationEnabled && !ConfirmIntegration(!available)) return;
        if (!available && ClientRunning()) { RequestReconnect(); return; }
        if (!available) StartClient();
    }

    void Command(string op, string id = "")
    {
        if (guide == null)
            return;
        if (!guide.Online && !Guide.Metadata(op) && op != "main" && op != "second" && op != "overlay")
        {
            Say("请先连接 B 站客户端");
            return;
        }

        guide.Request(op, id);
    }

    bool StartsWithWindows()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunPath))
                return (k?.GetValue(RunName) as string) == StartupCommand;
        }
        catch
        {
            return false;
        }
    }

    string StartupCommand => "\"" + Application.ExecutablePath + "\" --tray";

    void ChangeStartup()
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunPath))
            {
                if (StartsWithWindows())
                    k.DeleteValue(RunName, false);
                else
                    k.SetValue(RunName, StartupCommand);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, NameText);
        }

        startup.Checked = StartsWithWindows();
        if (startup.Checked) followClient = false;
        else if (ClientRunning()) followClient = true;
        RefreshPlugin();
    }

    void RefreshGuideIfReady()
    {
        if (guide != null)
            RefreshGuide();
    }

    void OpenPanel()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        RefreshPlayer();
        RefreshGuideIfReady();
        if (DateTime.Now > hintUntil)
            hint.Text = defaultHint;
    }

    void Sync(bool force)
    {
        IntPtr fg = Native.GetForegroundWindow();
        if (h == IntPtr.Zero || (!force && fg == lastFg))
            return;
        lastFg = fg;
        string game = Native.GameName(fg);
        inGame = game != null;
        if (!inGame && !Worker && !Basic)
            ResetOverlay();
        bool active = (Worker || (!PanelOnly && !WorkerRunning)) && enabledMenu.Checked && inGame;
        var failed = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            if (!active && registered[i])
            {
                Native.UnregisterHotKey(h, FirstId + i);
                registered[i] = false;
            }

            if (active && !registered[i])
            {
                registered[i] = Native.RegisterHotKey(h, FirstId + i, 0x4000 | HotkeyOptions.Mod(bindings[i]), HotkeyOptions.Code(bindings[i]));
                if (!registered[i])
                    failed.Add(keyNames[i]);
            }
        }

        string err = String.Join("、", failed);
        if (!Worker && err != "" && lastError != err && tray.Visible)
            tray.ShowBalloonTip(3500, NameText, err + " 注册失败，已启用备用检测。若快捷键被占用，请右键托盘打开「按键设置」换键。", ToolTipIcon.Warning);
        if (scan.Enabled != active || lastError != err)
        {
            Log(active ? game + " / " + (err == "" ? "三键已注册" : "注册冲突 " + err) + " / 备用检测已开" : "退出游戏前台或热键已停用");
            Array.Clear(held, 0, held.Length);
            scan.Enabled = active;
        }

        lastError = err;
        status.Text = !KeysAvailable ? "仅面板模式" : !enabledMenu.Checked ? "已停用热键，可在托盘菜单中恢复" : !inGame ? "待命中  ·  切到支持的游戏后自动启用热键" : err != "" ? err + " 使用备用检测" : "热键已启用  ·  " + game + "在前台";
        RefreshTrayText();
    }

    void PollKeys()
    {
        if (!enabledMenu.Checked || !inGame || quitting)
            return;
        if (Native.GetForegroundWindow() != lastFg)
        {
            Sync(false);
            return;
        }

        for (int i = 0; i < 3; i++)
        {
            bool pressed = Down((int)HotkeyOptions.Code(bindings[i]));
            bool changed = pressed && !held[i];
            held[i] = pressed;
            if (changed && !Down(91) && !Down(92) &&
                HotkeyOptions.Mod(bindings[i]) == ((Down(16) ? 4u : 0u) | (Down(17) ? 2u : 0u) | (Down(18) ? 1u : 0u)))
                Press(i);
        }
    }

    void Press(int i)
    {
        long now = elapsed.ElapsedMilliseconds;
        if (now - lastPress[i] < 90 || !enabledMenu.Checked || !Native.InGame())
            return;
        lastPress[i] = now;
        Dispatch(actions[i], true);
    }

    protected override void WndProc(ref Message m)
    {
        // Coalesce device changes. Do not subscribe to a stream of keyboard input.
        if (m.Msg == 0x219 && m.WParam.ToInt64() == 7) deviceRefresh = 4;
        if (m.Msg == 0x16 && m.WParam != IntPtr.Zero)
            volume?.Dispose();
        if (m.Msg == 0x312)
        {
            if (m.WParam.ToInt32() == OverlayToggle || m.WParam.ToInt32() == OverlayMove)
            {
                if (HotkeyOptions.MatchesMessage(bindings[m.WParam.ToInt32() == OverlayToggle ? 3 : 4], m.LParam))
                    OverlayShortcut(m.WParam.ToInt32());
                return;
            }
            int i = m.WParam.ToInt32() - FirstId;
            if (i >= 0 && i < 3 && registered[i] && HotkeyOptions.MatchesMessage(bindings[i], m.LParam))
                Press(i);
            return;
        }

        base.WndProc(ref m);
    }

    async void RefreshPlayer()
    {
        if (polling || !transport.Wait(0))
            return;
        polling = true;
        try
        {
            var p = await Task.Run(() => Player.Find());
            if (!quitting)
            {
                videoTitle = p.Available ? p.Title : "";
                RefreshGuideIfReady();
            }
        }
        catch
        {
            if (!quitting)
                videoTitle = "暂时无法读取 B 站播放器";
        }
        finally
        {
            polling = false;
            transport.Release();
        }
    }

    async void Dispatch(int action, bool hotkey)
    {
        if (pending >= 5 || quitting)
            return;
        pending++;
        await transport.WaitAsync();
        try
        {
            if (quitting || (hotkey && (!enabledMenu.Checked || !Native.InGame())))
                return;
            string result;
            try
            {
                result = await Task.Run(() =>
                {
                    var target = Player.Find();
                    return hotkey && !Native.InGame() ? null : target.Control(action);
                });
                if (result == null)
                {
                    Log("前台切换，跳过操作");
                    return;
                }
            }
            catch (Exception ex)
            {
                result = "操作失败，请检查 B 站播放器";
                Log(ex.GetType().Name + " " + ex.HResult);
            }

            Log(result);
            if (quitting)
                return;
            hint.Text = result;
            hintUntil = DateTime.Now.AddSeconds(3);
            if (hotkey && !result.StartsWith("已"))
                tray.ShowBalloonTip(2000, NameText, result, ToolTipIcon.Info);
        }
        finally
        {
            pending--;
            transport.Release();
        }
    }

    void Quit()
    {
        if (quitting)
            return;
        quitting = true;
        editor?.Close();
        permissionPrompt?.Dispose();
        ResetOverlay();
        overlay?.Dispose();
        overlay = null;
        overlayChoices.Dispose();
        StopVolume();
        if (!Basic && !Worker) allowHotkeys?.Reset();
        guide?.Stop();
        scan.Stop();
        scan.Dispose();
        tick.Stop();
        if (listener != IntPtr.Zero)
            UnhookWinEvent(listener);
        for (int i = 0; i < 3; i++)
            if (registered[i])
            {
                Native.UnregisterHotKey(h, FirstId + i);
                registered[i] = false;
            }

        tray.Visible = false;
        tray.Dispose();
        menu.Dispose();
        tick.Dispose();
        tips.Dispose();
        filtersMenu.Dispose();
        itemMenu.Dispose();
        Application.ExitThread();
    }
}
