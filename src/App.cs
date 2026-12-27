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
    readonly uint[] keys =
    {
        0x23,
        0x2e,
        0x22
    };
    readonly int[] actions =
    {
        0,
        -1,
        1
    };
    readonly string[] keyNames =
    {
        "End",
        "Del",
        "PgDn"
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
    static bool Admin => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    static readonly string logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GenshinBiliRemote", "status.log");
    static void Log(string message)
    {
        // An elevated worker must not write files under a user-controlled directory.
        if (Worker || Admin)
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
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly ToolStripMenuItem enabledMenu = new ToolStripMenuItem("启用游戏热键")
    {
        CheckOnClick = true,
        Checked = true
    };
    readonly ToolStripMenuItem startup = new ToolStripMenuItem("登录 Windows 时启动");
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

    static bool PanelOnly;
    Process worker;
    bool requesting;
    bool KeysAvailable
    {
        get
        {
            if (!PanelOnly)
                return true;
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

        if (Admin)
        {
            MessageBox.Show("请普通双击启动遥控器。它会单独为游戏热键申请管理员权限。", NameText);
            return;
        }

        bool first;
        using (var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GenshinBiliRemote.Open.02", out first))
        {
            if (!first)
            {
                ev.Set();
                return;
            }

            PanelOnly = !Admin;
            if (PanelOnly)
                allowHotkeys = new EventWaitHandle(true, EventResetMode.ManualReset, Signal(Process.GetCurrentProcess().Id));
            using (var app = new Remote(ev))
            {
                app.guide = new Guide();
                app.guide.Start();
                try
                {
                    int keepPid = 0;
                    string keep = args.FirstOrDefault(a => a.StartsWith("--keep-volume=", StringComparison.Ordinal));
                    if (keep != null)
                        int.TryParse(keep.Substring("--keep-volume=".Length), out keepPid);
                    app.StartVolume(keepPid);
                    if (Array.IndexOf(args, "--tray") < 0)
                        app.OpenPanel();
                    if (PanelOnly && Array.IndexOf(args, "--panel-only") < 0)
                        app.BeginInvoke(new Action(app.StartKeys));
                    Application.Run();
                }
                finally
                {
                    app.StopVolume();
                }
            }
        }
    }

    async void StartKeys()
    {
        if (requesting || KeysAvailable)
            return;
        requesting = true;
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
                tray.ShowBalloonTip(4000, NameText, "未获得管理员权限。可从托盘菜单重试，攻略面板仍可用。", ToolTipIcon.Warning);
        }
        finally
        {
            requesting = false;
            if (!quitting)
                Sync(true);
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

    Remote(EventWaitHandle ev)
    {
        showRequest = ev;
        AutoScaleMode = AutoScaleMode.None;
        Text = NameText;
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
            scale = g.DpiX / 96f;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Color.FromArgb(246, 248, 252);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        MakePanel();
        records.MouseDoubleClick += (s, e) =>
        {
            int i = records.IndexFromPoint(e.Location);
            if (i >= 0 && i < items.Count && RowAction(items[i], e.Location, records.GetItemRectangle(i)) == "")
                Command("resume", items[i].Page.Id);
        };
        menu.Items.Add("打开控制面板", null, (s, e) => OpenPanel());
        menu.Items.Add(enabledMenu);
        menu.Items.Add(volumeItem);
        menu.Items.Add("支持的游戏  ·  " + GameRegistry.All.Length + " 款", null, (s, e) => ShowGames());
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        SetupScreenMenu();
        menu.Items.Add("继续最近攻略", null, (s, e) =>
        {
            var r = guide?.LatestActive;
            if (r != null)
                Command("resume", r.Id);
            else
                OpenPanel();
        });
        menu.Items.Add(new ToolStripSeparator());
        if (PanelOnly)
            menu.Items.Add("重新申请管理员权限", null, (s, e) => StartKeys());
        if (!Worker)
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
        menu.Items.Add("查看运行记录", null, (s, e) =>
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
        enabledMenu.CheckedChanged += (s, e) =>
        {
            if (PanelOnly)
            {
                if (enabledMenu.Checked)
                    allowHotkeys.Set();
                else
                    allowHotkeys.Reset();
            }

            Sync(true);
        };
        startup.Checked = StartsWithWindows();
        startup.Click += (s, e) => ChangeStartup();
        tray.Icon = Icon;
        tray.ContextMenuStrip = menu;
        tray.Text = NameText;
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
                OpenPanel();
        };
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
        h = Handle;
        onFocus = (hook, type, hwnd, obj, child, thread, time) =>
        {
            if (!quitting)
                Sync(false);
        };
        listener = SetWinEventHook(3, 3, IntPtr.Zero, onFocus, 0, 0, 0);
        tick.Tick += (s, e) =>
        {
            if (Worker)
            {
                if (owner.HasExited)
                {
                    Quit();
                    return;
                }

                bool enable = allowHotkeys.WaitOne(0);
                if (enabledMenu.Checked != enable)
                    enabledMenu.Checked = enable;
            }
            else
            {
                if (showRequest.WaitOne(0))
                    OpenPanel();
                if (guide != null)
                {
                    RefreshGuide();
                    RefreshVolume();
                }
            }

            // Shared executable names can become identifiable once the game sets its title.
            Sync(++ticks % 12 == 0);
            RefreshOverlay();
            if (Visible && ticks % 8 == 0)
                RefreshPlayer();
            if (Visible && DateTime.Now > hintUntil)
                hint.Text = defaultHint;
        };
        scan.Tick += (s, e) => PollKeys();
        Log(Application.ProductVersion + " 启动 / " + (Worker ? "管理员热键" : PanelOnly ? "普通面板" : "管理员"));
        Sync(true);
        tick.Start();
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
        var action = launch ? "以普通权限启动 B 站，开启仅限本机的临时调试端口。" : "连接当前 B 站客户端已开启的本机调试端口。";
        var detail = "\n\n将读取影月月攻略的进度和字幕，把本地攻略列表送到播放页以显示菜单。其他本机程序也可能接触已登录页面。\n\n允许后会记住此选择。可从本工具托盘关闭连接。完全退出 B 站才能关闭端口。";
        if (MessageBox.Show(this, action + detail, "允许连接 B 站？", MessageBoxButtons.OKCancel, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.OK)
            return false;
        if (guide.SetIntegration(true))
            return true;
        Say("无法保存连接设置，请检查配置目录");
        return false;
    }

    void AttachClient()
    {
        if (guide == null)
            return;
        if (guide.Online)
        {
            Say("已连接当前 B 站客户端，完全退出客户端后调试端口关闭。");
            return;
        }

        if (PageLink.Available())
        {
            if (!guide.IntegrationEnabled && ConfirmIntegration(false))
                Say("已允许连接，请打开 B 站播放窗口");
            else if (guide.IntegrationEnabled)
                Say("正在等待 B 站播放窗口");
            return;
        }

        var clients = Process.GetProcessesByName("哔哩哔哩");
        foreach (var client in clients)
            client.Dispose();
        if (clients.Length != 0)
        {
            MessageBox.Show(this, "请从 B 站托盘菜单完全退出客户端，再点「连接 B 站」。如果刚刚启动，请等待几秒。", NameText);
            return;
        }

        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "bilibili", "哔哩哔哩.exe");
        if (!File.Exists(exe))
        {
            Say("没有找到已安装的 B 站客户端");
            return;
        }

        if (!ConfirmIntegration(true))
            return;
        try
        {
            Process.Start(new ProcessStartInfo(exe, "--remote-debugging-port=0 --remote-debugging-address=127.0.0.1") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) });
            Say("正在启动 B 站并连接播放器…");
        }
        catch
        {
            Say("B 站启动失败");
        }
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
        if (!inGame && !Worker)
            ResetOverlay();
        bool active = !PanelOnly && enabledMenu.Checked && inGame;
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
                registered[i] = Native.RegisterHotKey(h, FirstId + i, 0x4000, keys[i]);
                if (!registered[i])
                    failed.Add(keyNames[i]);
            }
        }

        string err = String.Join("、", failed);
        if (scan.Enabled != active || lastError != err)
        {
            Log(active ? game + " / " + (err == "" ? "三键已注册" : "注册冲突 " + err) + " / 备用检测已开" : "退出游戏前台或热键已停用");
            Array.Clear(held, 0, held.Length);
            scan.Enabled = active;
        }

        lastError = err;
        status.Text = !KeysAvailable ? "面板可用  ·  等待管理员热键服务" : !enabledMenu.Checked ? "已停用热键，可在托盘菜单中恢复" : !inGame ? "待命中  ·  切到支持的游戏后自动启用热键" : err != "" ? err + " 使用备用检测" : "热键已启用  ·  " + game + "在前台";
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
            bool pressed = Down((int)keys[i]);
            bool changed = pressed && !held[i];
            held[i] = pressed;
            if (changed && !Down(16) && !Down(17) && !Down(18) && !Down(91) && !Down(92))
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
        if (m.Msg == 0x16 && m.WParam != IntPtr.Zero)
            volume?.Dispose();
        if (m.Msg == 0x312)
        {
            if (m.WParam.ToInt32() == OverlayToggle || m.WParam.ToInt32() == OverlayMove)
            {
                OverlayShortcut(m.WParam.ToInt32());
                return;
            }
            int i = m.WParam.ToInt32() - FirstId;
            if (i >= 0 && i < 3 && registered[i])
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
        ResetOverlay();
        overlay?.Dispose();
        overlay = null;
        overlayChoices.Dispose();
        StopVolume();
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
