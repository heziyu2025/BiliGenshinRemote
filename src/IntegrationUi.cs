using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

partial class Remote
{
    ReleaseUpdates updates;
    ToolStripMenuItem automaticItem, checkItem, setupItem;
    bool settingsBusy, triggeredCheck, linked;
    int lastUserCheck = -60000;
    DateTime nextCheck;
    const string SetupDetail = "把遥控器安装到 Program Files，备份并联动现有的 B 站桌面、开始菜单和本账户的任务栏快捷方式，保留原图标。公共快捷方式对其他未启用的账户仍普通启动。此操作需要一次 Windows 授权。";
    const string ConnectDetail = "只在本机开启 B 站临时调试端口，将攻略列表送到 B 站主窗口和播放页，读取进度和字幕。其他本机程序也可能接触已登录的页面。可在托盘关闭连接，完全退出 B 站才会关闭端口。";
    const string UpdateDetail = "默认每天检查 GitHub 正式版，失败时通过第三方 GH-Proxy 重试。只提醒，不自动下载安装。可在书签设置中关闭。";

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
        setupItem = new ToolStripMenuItem("启用 B 站插件", null, (s, e) => ChangeInstallation());
        var settings = new ToolStripMenuItem("插件设置  ·  v" + ClientShortcuts.Version);
        settings.DropDownItems.Add("游戏与 UP 主", null, (s, e) => OpenSupport());
        settings.DropDownItems.Add(checkItem);
        settings.DropDownItems.Add(automaticItem);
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
        enabledMenu.Checked = !PanelOnly && updates.Settings.hotkeys;
        guide.SettingCommand = id =>
        {
            if (!quitting && IsHandleCreated)
                BeginInvoke(new Action(() => FromSettings(id)));
        };
        nextCheck = DateTime.UtcNow.AddSeconds(12);
        RefreshPlugin();
    }

    void RefreshPlugin()
    {
        if (Worker || updates == null || quitting) return;
        var state = new PluginSettings {
            permissions = permissions?.Panel(),
            version = updates.Current, update = updates.Status, latest = updates.NewVersion,
            checking = updates.Busy, automatic = updates.Settings.automatic, installed = linked,
            hotkeys = enabledMenu.Checked, elevated = AdminKeys, elevatedHost = Admin
        };
        guide.Settings = state;
        automaticItem.Checked = state.automatic;
        checkItem.Enabled = !state.checking;
        checkItem.Text = state.checking ? "正在检查更新…" : state.latest == null ? "检查更新" : "发现新版 v" + state.latest;
        setupItem.Text = linked ? "卸载插件并还原快捷方式" : "启用 B 站启动联动";
    }

    void PeriodicCheck()
    {
        if (updates == null || DateTime.UtcNow < nextCheck || settingsBusy) return;
        nextCheck = DateTime.UtcNow.AddMinutes(15);
        if (updates.Due(DateTime.UtcNow)) CheckForUpdates(false);
    }

    async void CheckForUpdates(bool manual)
    {
        if (updates == null || quitting) return;
        if (updates.Busy) { triggeredCheck |= manual; return; }
        if (manual && unchecked(Environment.TickCount - lastUserCheck) < 10000 &&
            unchecked(Environment.TickCount - lastUserCheck) >= 0)
        {
            Say(updates.Status);
            return;
        }
        lastUserCheck = Environment.TickCount;
        triggeredCheck = manual;
        var check = updates.Check();
        RefreshPlugin();
        await check;
        if (quitting) return;
        RefreshPlugin();
        var version = updates.NewVersion;
        if (version != null && !updates.Settings.failed &&
            (triggeredCheck || (updates.Settings.automatic && updates.Settings.notified != version)))
        {
            Say(updates.Status + "，可在插件设置中选择夸克网盘或 GitHub 下载。");
            updates.Settings.notified = version;
            updates.Save();
        }
        else if (triggeredCheck) Say(updates.Status);
    }

    void ChangeAutomatic()
    {
        updates.Settings.automatic = !updates.Settings.automatic;
        if (!updates.Save()) Say("设置未写入磁盘，只在本次运行有效");
        nextCheck = DateTime.UtcNow.AddSeconds(1);
        RefreshPlugin();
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
            case "auto": ChangeAutomatic(); break;
            case "check": CheckForUpdates(true); break;
            case "keys": enabledMenu.Checked = !enabledMenu.Checked; break;
            case "admin":
                if (!AdminKeys && !requesting &&
                    MessageBox.Show("只为游戏热键申请管理员权限？内嵌书签和 B 站仍以普通权限运行。",
                        NameText, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
                    StartKeys();
                break;
            case "release": OpenRelease(false, confirm: true); break;
            case "quark": OpenRelease(true, confirm: true); break;
            case "install": if (!linked) ChangeInstallation(); break;
            case "uninstall": if (linked) ChangeInstallation(); break;
        }
    }

    void ChangeInstallation()
    {
        if (quitting || settingsBusy) return;
        settingsBusy = true;
        try
        {
            bool restore = linked;
            var text = restore ?
                "恢复本机公共桌面、开始菜单和当前账户的任务栏快捷方式，卸载联动程序并退出遥控器？\n\n会保留攻略进度、原始备份和下载的文件。请完全退出 B 站以关闭当前端口。" :
                SetupDetail + "\n\n" + (Admin ? ElevatedDetail + "\n" : "") + ConnectDetail;
            if (MessageBox.Show(text, NameText, MessageBoxButtons.OKCancel, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            int result = ClientShortcuts.Configure(restore);
            if (result != 0) MessageBox.Show(SetupMessage(result), NameText);
            if (result != 0 && result != 5 && result != 6) return;
            linked = !restore;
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
