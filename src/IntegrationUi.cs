using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Remote
{
    ReleaseUpdates updates;
    ToolStripMenuItem automaticItem, checkItem, setupItem;
    ToolStripMenuItem autoInstallItem, installItem;
    bool installing, canUpdate;
    string installStatus, readyVersion;
    DateTime nextInstall;
    bool settingsBusy, triggeredCheck, linked;
    int lastUserCheck = -60000;
    DateTime nextCheck;
    const string SetupDetail = "把遥控器安装到 Program Files，备份并联动 B 站桌面、开始菜单和本账户的任务栏快捷方式，保留原图标。运行时会自动修复个人标准入口（含编号副本）。公共快捷方式对其他未启用的账户仍普通启动。此操作需要一次 Windows 授权。";
    const string ConnectDetail = "只在本机开启 B 站临时调试端口，将攻略列表送到 B 站主窗口和播放页，读取进度和字幕。其他本机程序也可能接触已登录的页面。可在托盘关闭连接，完全退出 B 站才会关闭端口。";
    const string UpdateDetail = "联动版默认每天检查并自动安装新版，游戏中延后，下次启动生效。可能需要 Windows 授权。GitHub 失败时尝试第三方 GH-Proxy 或 ghproxy.net，安装前核对 SHA-256。可在插件设置中关闭。";

    const string ElevatedDetail = "遥控器当前具有管理员权限。由它启动的 B 站也可能以管理员权限运行，若已登录页面被其他程序控制，影响可能更大。";

    internal static string ElevatedPrompt(string reason, bool panelOnly)
    {
        return reason + "\n\n" + ElevatedDetail + "\n" + ConnectDetail + "\n" + UpdateDetail +
            "\n\n是　允许高权限连接（推荐）\n启用内嵌书签、进度等完整功能并记住授权。启动联动可另行在托盘设置中开启。" +
            (panelOnly ? "\n否　退出，不启用热键" : "\n否　仅使用基础热键，不连接页面，本次有效") +
            "\n取消　退出遥控器";
    }

    static DialogResult ChooseElevated(string reason, bool panelOnly) =>
        MessageBox.Show(ElevatedPrompt(reason, panelOnly), "选择连接方式 · " + NameText,
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

    internal static bool InitialSetup(Guide guide, bool explicitSetup)
    {
        if (!File.Exists(ClientShortcuts.Client))
            return !explicitSetup;
        if (!explicitSetup && ClientShortcuts.Current && guide.IntegrationEnabled)
            return true;
        if (!explicitSetup && ClientShortcuts.IsInstalled && guide.IntegrationEnabled &&
            FileVersionInfo.GetVersionInfo(ClientShortcuts.Installed).FileVersion == Application.ProductVersion)
            return true;
        if (explicitSetup && !guide.IntegrationEnabled) return false;
        if (!explicitSetup)
        {
            var choice = MessageBox.Show(SetupDetail + "\n\n" + ConnectDetail + "\n\n" + UpdateDetail +
                "\n\n「是」启用 B 站插件　「否」仅本次运行，不改快捷方式　「取消」退出",
                "启用 B 站插件 · 原神攻略遥控器", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
            if (choice == DialogResult.Cancel) return false;
            if (choice == DialogResult.No)
            {
                guide.AllowOnce();
                return true;
            }
        }
        int result = ClientShortcuts.Configure(false);
        if (result != 0 && !explicitSetup) MessageBox.Show(SetupMessage(result), NameText);
        if (result != 0 && result != 6) return false;
        if (!guide.SetIntegration(true))
        {
            MessageBox.Show("已安装，但无法保存连接偏好，请检查本地数据目录。", NameText);
            return false;
        }
        return true;
    }

    static string SetupMessage(int result)
    {
        switch (result)
        {
            case 1: return "已取消 Windows 授权，未更改公共快捷方式。";
            case 3: return "没有找到默认位置的 B 站客户端。";
            case 4: return "安装目录内已有其他程序，未覆盖。";
            case 5: return "快捷方式已恢复，安装目录有待清理的旧版文件。";
            case 6: return "公共入口已联动，任务栏入口未能更新，请使用桌面入口。";
            default: return "快捷方式操作未完成，请先退出旧版遥控器，检查安装目录和快捷方式权限。";
        }
    }

    void OpenSupport()
    {
        if (!guide.Online) { AttachClient(); Say("连接后请点书签设置里的「游戏与 UP 主」"); return; }
        StartClient();
        guide.Request("manageSupport");
    }

    void PluginMenu()
    {
        if (Worker) return;
        checkItem = new ToolStripMenuItem("检查更新", null, (s, e) => CheckForUpdates(true));
        automaticItem = new ToolStripMenuItem("自动检查更新", null, (s, e) => ChangeAutomatic());
        autoInstallItem = new ToolStripMenuItem("自动下载安装 · 游戏中延后", null, (s, e) => ChangeAutoInstall());
        installItem = new ToolStripMenuItem("下载并安装", null, (s, e) => InstallUpdate(true));
        setupItem = new ToolStripMenuItem("启用 B 站插件", null, (s, e) => ChangeInstallation());
        var settings = new ToolStripMenuItem("插件设置  ·  v" + ClientShortcuts.Version);
        reconnectItem = new ToolStripMenuItem("重开 B 站并连接书签", null, (s, e) => RequestReconnect()) { Visible = false };
        menu.Items.Insert(0, reconnectItem);
        repairItem = new ToolStripMenuItem("检查并修复 B 站快捷方式", null, (s, e) => RepairLinks(true));
        settings.DropDownItems.Add(repairItem);
        settings.DropDownItems.Add("游戏与 UP 主", null, (s, e) => OpenSupport());
        settings.DropDownItems.Add(checkItem);
        settings.DropDownItems.Add(installItem);
        settings.DropDownItems.Add(automaticItem);
        settings.DropDownItems.Add(autoInstallItem);
        settings.DropDownItems.Add("夸克网盘下载", null, (s, e) => OpenRelease(true));
        settings.DropDownItems.Add("GitHub 正式版", null, (s, e) => OpenRelease(false));
        settings.DropDownItems.Add(new ToolStripSeparator());
        settings.DropDownItems.Add(setupItem);
        menu.Items.Add(settings);
    }

    void InitPlugin()
    {
        permissions = new GamePermissions(Path.Combine(Guide.Folder, "permissions.json"));
        guide.ConfirmGame = display => !quitting && IsHandleCreated && (bool)Invoke(new Func<bool>(() =>
            !quitting && guide.IntegrationEnabled && MessageBox.Show("确认将以下进程识别为游戏？\n\n" + display +
                "\n\n前台时会启用游戏热键和小窗，观看攻略时可自动调节该程序的音量。请只添加游戏本体。",
                NameText, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.OK));
        updates = new ReleaseUpdates(Path.Combine(Guide.Folder, "updates.json"));
        linked = ClientShortcuts.IsInstalled;
        autoRepair = linked && ClientShortcuts.Current && !Admin && guide.PersistentConnection;
        canUpdate = linked && ReleaseInstaller.InstalledMatches();
        enabledMenu.Checked = !PanelOnly && updates.Settings.hotkeys;
        if (enabledMenu.Checked && keyboard.Compact && shortcuts.Value.mode == 0)
            tray.ShowBalloonTip(5000, NameText + " · " + KeyMode, KeyHelp + "\n右键托盘可调整按键。", ToolTipIcon.Info);
        guide.SettingCommand = id =>
        {
            if (!quitting && IsHandleCreated)
                BeginInvoke(new Action(() => FromSettings(id)));
        };
        nextInstall = nextCheck = DateTime.UtcNow.AddSeconds(12);
        RefreshPlugin();
    }

    void RefreshPlugin()
    {
        if (Worker || updates == null || quitting) return;
        var state = new PluginSettings {
            resident = startup.Checked, canRepair = autoRepair, separateMini = !updates.Settings.legacyMini,
            permissions = permissions?.Panel(), simulateSingle = guide.Overlay.Simulating,
            version = updates.Current, update = updates.Busy ? updates.Status : installStatus ?? updates.Status,
            latest = readyVersion == null ? updates.NewVersion : null,
            autoInstall = updates.Settings.autoInstall, installing = installing, canUpdate = canUpdate, ready = readyVersion != null,
            checking = updates.Busy, automatic = updates.Settings.automatic, installed = linked,
            hotkeys = enabledMenu.Checked, keyMode = KeyMode, keyNames = keyNames, elevated = AdminKeys, elevatedHost = Admin
        };
        guide.Settings = state;
        automaticItem.Checked = state.automatic;
        automaticItem.Enabled = !installing;
        autoInstallItem.Checked = state.automatic && state.autoInstall && canUpdate;
        autoInstallItem.Enabled = !installing && state.automatic && canUpdate;
        installItem.Visible = state.latest != null && canUpdate;
        installItem.Enabled = !state.checking && !installing;
        installItem.Text = installing ? "正在下载安装…" : "下载并安装 v" + state.latest;
        checkItem.Enabled = !state.checking && !installing && readyVersion == null;
        checkItem.Text = readyVersion != null ? installStatus : state.checking ? "正在检查更新…" :
            state.latest == null ? "检查更新" : "发现新版 v" + state.latest;
        repairItem.Visible = autoRepair;
        repairItem.Enabled = !installing;
        setupItem.Enabled = !installing;
        setupItem.Text = linked ? "卸载插件并还原快捷方式" : "启用 B 站启动联动";
    }

    void PeriodicCheck()
    {
        if (updates == null || settingsBusy || installing || readyVersion != null) return;
        if (DateTime.UtcNow < nextCheck) return;
        nextCheck = DateTime.UtcNow.AddMinutes(15);
        if (updates.Due(DateTime.UtcNow)) CheckForUpdates(false);
    }

    // Called only after a successful scan of the current game list, including
    // background games. A failed scan must not be interpreted as an empty list.
    void AutoInstallAfterScan()
    {
        var now = DateTime.UtcNow;
        if (!canUpdate || now < nextInstall || quitting || installing || settingsBusy || requesting ||
            readyVersion != null || !guide.IntegrationEnabled) return;
        switch (updates.PlanInstall(now, inGame || permissions.Active.Length > 0))
        {
            case ReleaseUpdates.Plan.WaitForGame:
                string text = "发现 v" + updates.NewVersion + " · 游戏退出后自动安装";
                if (installStatus == text) return;
                installStatus = text;
                RefreshPlugin();
                break;
            case ReleaseUpdates.Plan.Start:
                InstallUpdate(false);
                break;
            default:
                nextInstall = now.AddSeconds(15);
                break;
        }
    }

    async void CheckForUpdates(bool manual)
    {
        if (updates == null || quitting || installing || settingsBusy || readyVersion != null) return;
        if (updates.Busy) { triggeredCheck |= manual; return; }
        if (manual && unchecked(Environment.TickCount - lastUserCheck) < 10000 &&
            unchecked(Environment.TickCount - lastUserCheck) >= 0)
        {
            Say(updates.Status);
            return;
        }
        lastUserCheck = Environment.TickCount;
        triggeredCheck = manual;
        installStatus = null;
        var check = updates.Check();
        RefreshPlugin();
        await check;
        if (quitting) return;
        nextInstall = DateTime.UtcNow.AddSeconds(5);
        RefreshPlugin();
        var version = updates.NewVersion;
        if (version != null && !updates.Settings.failed &&
            (triggeredCheck || (updates.Settings.automatic && updates.Settings.notified != version)))
        {
            Say(updates.Status + (canUpdate && updates.InstallDue(DateTime.UtcNow)
                ? "，即将自动安装，游戏中延后，可能需要 Windows 授权。" : "，请在插件设置中查看下载选项。"));
            updates.Settings.notified = version;
            updates.Save();
        }
        else if (triggeredCheck) Say(updates.Status);
    }

    void ChangeAutomatic()
    {
        if (installing) return;
        updates.Settings.automatic = !updates.Settings.automatic;
        if (readyVersion == null) installStatus = null;
        if (!updates.Save()) Say("设置未写入磁盘，只在本次运行有效");
        nextCheck = DateTime.UtcNow.AddSeconds(1);
        RefreshPlugin();
    }

    void ChangeAutoInstall()
    {
        if (installing || !canUpdate || !updates.Settings.automatic) return;
        var prefs = updates.Settings;
        prefs.autoInstall = !prefs.autoInstall;
        if (readyVersion == null) installStatus = null;
        if (prefs.autoInstall)
        {
            prefs.declined = prefs.attempted = null;
            nextInstall = DateTime.UtcNow.AddSeconds(5);
        }
        if (!updates.Save()) Say("设置未写入磁盘，只在本次运行有效");
        RefreshPlugin();
    }

    void DeclineUpdate(string version)
    {
        updates.Settings.declined = version;
        installStatus = "已取消 v" + version + " 安装，可手动重试";
        if (!updates.Save()) installStatus += "（仅本次运行有效）";
        RefreshPlugin();
        Say(installStatus);
    }

    async void InstallUpdate(bool manual)
    {
        string version = updates.NewVersion;
        if (!canUpdate || version == null || quitting || installing || settingsBusy || updates.Busy || readyVersion != null) return;
        if (manual)
        {
            settingsBusy = true;
            try
            {
                if (MessageBox.Show("下载并安装 v" + version + "？\n\n" + UpdateDetail +
                    "\n当前游戏和 B 站不会被关闭。", NameText, MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Information) != DialogResult.OK)
                {
                    if (!quitting) DeclineUpdate(version);
                    return;
                }
            }
            finally { settingsBusy = false; }
            if (quitting) return;
        }
        var prefs = updates.Settings;
        installing = true;
        prefs.attempted = version;
        prefs.lastAttempt = DateTime.UtcNow.Ticks;
        updates.Save();
        installStatus = "正在下载安装 v" + version + "，请留意 Windows 授权";
        RefreshPlugin();
        int result = await Task.Run(() => ReleaseInstaller.Request(version));
        installing = false;
        if (quitting) return;
        switch (result)
        {
            case ReleaseInstaller.Success:
            case ReleaseInstaller.ViaMirror:
                readyVersion = version;
                installStatus = "已安装 v" + version + (result == ReleaseInstaller.ViaMirror ? "（备用源）" : "") + "，下次启动生效";
                break;
            case ReleaseInstaller.Canceled:
                DeclineUpdate(version);
                return;
            case ReleaseInstaller.Unavailable:
                installStatus = "下载或校验失败，保留旧版，可手动下载";
                break;
            default: installStatus = "未能安装新版，请重试或手动下载"; break;
        }
        RefreshPlugin();
        Say(installStatus);
    }

    void OpenRelease(bool quark, bool confirm = false)
    {
        string url = quark ? ReleaseUpdates.Quark : ReleaseUpdates.Releases;
        string name = quark ? "夸克网盘" : "GitHub 正式版";
        if (confirm && MessageBox.Show("在默认浏览器打开原神攻略遥控器的" + name + "下载页？\n\n" + url,
            NameText, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        try
        {
            using (Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })) { }
        }
        catch (Exception) { Say("未能打开" + name + "，请检查默认浏览器"); }
    }

    void FromSettings(string id)
    {
        if (quitting || settingsBusy || !guide.IntegrationEnabled) return;
        switch (id)
        {
            case "repair": RepairLinks(true); break;
            case "resident":
                if (autoRepair && MessageBox.Show(startup.Checked ?
                    "关闭登录启动和常驻检测？以后完全退出 B 站时遥控器也会退出。" :
                    "允许当前账户登录 Windows 时启动遥控器并保留在托盘？\n\n从网页或原版 EXE 启动 B 站时可提示重新连接。不会自动关闭 B 站。可在插件设置中关闭。",
                    NameText, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.OK)
                    ChangeStartup();
                break;
            case "auto": ChangeAutomatic(); break;
            case "autoInstall": ChangeAutoInstall(); break;
            case "updateNow": InstallUpdate(true); break;
            case "check": CheckForUpdates(true); break;
            case "miniSeparate":
            case "miniLegacy":
                updates.Settings.legacyMini = id == "miniLegacy";
                if (!updates.Save()) Say("小窗菜单偏好仅本次有效，未能保存设置。");
                RefreshPlugin();
                break;
            case "simulateSingleOn": SetSingleSimulation(true); break;
            case "simulateSingleOff": SetSingleSimulation(false); break;
            case "editKeys": EditHotkeys(); break;
            case "keys": enabledMenu.Checked = !enabledMenu.Checked; break;
            case "admin": StartKeys(); break;
            case "release": OpenRelease(false, confirm: true); break;
            case "quark": OpenRelease(true, confirm: true); break;
            case "install": if (!linked) ChangeInstallation(); break;
            case "uninstall": if (linked) ChangeInstallation(); break;
        }
    }

    void ChangeInstallation()
    {
        if (quitting || settingsBusy || installing) return;
        settingsBusy = true;
        try
        {
            bool restore = linked;
            var text = restore ?
                "恢复本机公共桌面、开始菜单和当前账户的任务栏快捷方式，卸载联动程序并退出遥控器？\n\n会保留攻略进度、原始备份和下载的文件。请完全退出 B 站以关闭当前端口。" :
                SetupDetail + "\n\n" + (Admin ? ElevatedDetail + "\n" : "") + ConnectDetail + "\n" + UpdateDetail;
            if (MessageBox.Show(text, NameText, MessageBoxButtons.OKCancel, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            int result = ClientShortcuts.Configure(restore);
            if (result != 0) MessageBox.Show(SetupMessage(result), NameText);
            if (result != 0 && result != 5 && result != 6) return;
            linked = !restore;
            canUpdate = linked && ReleaseInstaller.InstalledMatches();
            if (restore)
            {
                RemoveStartup();
                if (!guide.SetIntegration(false)) MessageBox.Show("无法保存关闭连接偏好", NameText);
                Quit();
            }
            else
            {
                RefreshPlugin();
                Say(guide.SetIntegration(true) ? "启动联动已启用，下次打开 B 站即可使用。" : "已安装，但无法保存连接许可");
            }
        }
        finally { settingsBusy = false; }
    }

    ToolStripMenuItem reconnectItem, repairItem;
    bool autoRepair, warnedRepair, warnedShared;
    int missingChecks;
    DateTime reconnectUntil, nextRepair;

    void RepairLinks(bool manual)
    {
        if (!autoRepair || !guide.IntegrationEnabled || !ClientShortcuts.IsInstalled ||
            quitting || installing || settingsBusy || !File.Exists(ClientShortcuts.Client)) return;
        settingsBusy = true;
        try
        {
            int count = ClientShortcuts.RepairPersonal();
            bool shared = ClientShortcuts.NeedsSharedRepair();
            repairItem.Text = shared ? "修复公共快捷方式（需授权）" : "检查并修复 B 站快捷方式";
            if (manual && shared)
            {
                if (MessageBox.Show("公共桌面或开始菜单有未联动的 B 站入口。要备份并修复吗？需要 Windows 授权。",
                    NameText, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                int result = ClientShortcuts.Configure(false);
                if (result != 0) { Say(SetupMessage(result)); return; }
                repairItem.Text = "检查并修复 B 站快捷方式";
                Say("已修复 B 站启动入口，下次启动生效。");
            }
            else if (shared && !warnedShared)
                Say("公共入口未联动，请右键托盘 → 插件设置 → 修复公共快捷方式。");
            else if (count > 0)
                Say("已备份并修复 " + count + " 个 B 站入口，下次启动生效。");
            else if (manual) Say("未发现需要修复的标准 B 站快捷方式。");
            warnedShared = shared;
            warnedRepair = false;
        }
        catch (Exception ex)
        {
            if (manual || !warnedRepair)
            {
                Log("快捷方式检查失败 " + ex.GetType().Name);
                Say("入口修复未完成，请检查备份和快捷方式权限，或从托盘打开 B 站。");
            }
            warnedRepair = true;
        }
        finally { settingsBusy = false; }
    }

    // Never close a client in response to a page event, a timer, or a shortcut.
    // Only a local user confirmation can request a normal close. No force kill.
    void RequestReconnect()
    {
        if (quitting || settingsBusy || installing || !guide.IntegrationEnabled) return;
        if (reconnectUntil != default(DateTime))
        {
            reconnectUntil = default(DateTime);
            reconnectItem.Text = "重开 B 站并连接书签";
            Say("已取消自动重开。");
            return;
        }
        if (PageLink.Available() || !ClientRunning()) { StartClient(); return; }
        settingsBusy = true;
        try
        {
            if (MessageBox.Show("B 站已运行，但启动时没有开启书签连接。要请求正常关闭并重新打开吗？\n\n当前播放可能中断。若 B 站只缩到托盘，请在两分钟内从 B 站托盘选择「退出」，遥控器会自动重开。可在遥控器托盘取消。",
                NameText, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            if (quitting || !guide.IntegrationEnabled || PageLink.Available()) return;
            reconnectUntil = DateTime.UtcNow.AddMinutes(2);
            reconnectItem.Text = "等待 B 站退出 · 取消重开";
            reconnectItem.Visible = true;
            var clients = Process.GetProcessesByName("哔哩哔哩");
            try
            {
                int session;
                using (var self = Process.GetCurrentProcess()) session = self.SessionId;
                foreach (var process in clients)
                {
                    if (process.SessionId != session || process.MainWindowHandle == IntPtr.Zero ||
                        !ClientShortcuts.Same(process.MainModule.FileName, ClientShortcuts.Client)) continue;
                    process.CloseMainWindow();
                    break;
                }
            }
            catch (Exception ex) { Log("请求正常退出未完成 " + ex.GetType().Name); }
            finally { foreach (var process in clients) process.Dispose(); }
            if (ClientRunning()) Say("如 B 站仍在托盘，请点 B 站「退出」。完全退出后会自动重开。");
        }
        finally { settingsBusy = false; }
    }

    internal static bool MissingConnection(bool enabled, bool running, bool online, Func<bool> available) =>
        enabled && running && !online && !available();

    bool WatchClient(bool running)
    {
        var now = DateTime.UtcNow;
        if (guide.IntegrationEnabled && autoRepair && (now >= nextRepair || (!running && followClient && absentChecks == 0)))
        {
            nextRepair = now.AddSeconds(30);
            RepairLinks(false);
        }
        bool missing = MissingConnection(guide.IntegrationEnabled, running, guide.Online, PageLink.Available);
        if (reconnectUntil != default(DateTime))
        {
            bool expired = now >= reconnectUntil;
            if (!expired && missing) return false;
            reconnectUntil = default(DateTime);
            reconnectItem.Text = "重开 B 站并连接书签";
            if (!expired && !running && guide.IntegrationEnabled)
            {
                reconnectItem.Visible = false;
                StartClient();
                return true;
            }
            if (expired) Say("等待 B 站退出超时，已取消重开。");
        }
        missingChecks = missing ? Math.Min(missingChecks + 1, 4) : 0;
        reconnectItem.Visible = missingChecks >= 2;
        if (missingChecks == 3)
            Say("B 站未联动，书签和小窗不可用。右键遥控器托盘，选择「重开 B 站并连接书签」。");
        return false;
    }

    void RemoveStartup()
    {
        using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunPath, true))
        {
            var command = key?.GetValue(RunName) as string;
            if (command == StartupCommand || command == "\"" + ClientShortcuts.Installed + "\" --tray")
                key.DeleteValue(RunName, false);
        }
    }
}
