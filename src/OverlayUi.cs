using System;
using System.Drawing;
using System.Windows.Forms;

partial class Remote
{
    const int OverlayToggle = FirstId + 10, OverlayMove = FirstId + 11;
    readonly ContextMenuStrip overlayChoices = new ContextMenuStrip();
    readonly ToolStripMenuItem overlayMenu = new ToolStripMenuItem("单屏游戏小窗");
    readonly ToolStripMenuItem simulateMenu = new ToolStripMenuItem("调试模式 · 模拟单屏")
    {
        ToolTipText = "仅本次运行，保留 Windows 多屏布局。关闭后恢复原来的小窗设置。"
    };
    ToolStripItem mainScreenMenu, secondScreenMenu;
    IconButton screenOne, overlayButton;
    GuideOverlay overlay;
    bool hiddenInGame, toggleRegistered, moveRegistered, minimizedHint;
    DateTime nextOverlayHint;
    IntPtr overlaySource;
    string overlayTitle;
    int lastDiscovery;
    bool? singleMode;
    OverlayOptions displayedOptions;

    void SetupScreenMenu()
    {
        mainScreenMenu = menu.Items.Add("1 号屏 · 恢复窗口", null, (s, e) => Command("main"));
        secondScreenMenu = menu.Items.Add("2 号屏 · 界面最大化", null, (s, e) => Command("second"));
        menu.Items.Add(overlayMenu);
        menu.Items.Add(simulateMenu);
        simulateMenu.Click += (s, e) => SetSingleSimulation(!simulateMenu.Checked);
        overlayMenu.DropDownItems.Add("小窗");
        overlayMenu.DropDownOpening += (s, e) => FillOverlayChoices(overlayMenu.DropDownItems);
        menu.Opening += (s, e) => RefreshScreenTools();
        RefreshScreenTools();
    }

    void SetSingleSimulation(bool enabled)
    {
        if (guide == null || quitting || guide.Overlay.Simulating == enabled) return;
        guide.Overlay.Simulate(enabled);
        ResetOverlay();
        RefreshScreenTools();
        RefreshPlugin();
    }

    void FillOverlayChoices(ToolStripItemCollection items)
    {
        while (items.Count != 0)
        {
            var item = items[0];
            items.RemoveAt(0);
            item.Dispose();
        }
        var settings = guide.Overlay.Current;
        Action<ToolStripItemCollection, string, string, bool> add = (parent, label, cmd, selected) =>
        {
            var item = new ToolStripMenuItem(label) { Checked = selected };
            item.Click += (s, e) => Command("overlay", cmd);
            parent.Add(item);
        };
        add(items, "进入游戏时显示攻略小窗", settings.enabled ? "off" : "on", settings.enabled);
        var size = new ToolStripMenuItem("大小  ·  " + OverlaySettings.Sizes[settings.size]);
        var corner = new ToolStripMenuItem("位置  ·  " + OverlaySettings.Corners[settings.corner]);
        for (int i = 0; i < OverlaySettings.Sizes.Length; i++)
            add(size.DropDownItems, OverlaySettings.Sizes[i], "size" + i, settings.size == i);
        for (int i = 0; i < OverlaySettings.Corners.Length; i++)
            add(corner.DropDownItems, OverlaySettings.Corners[i], "corner" + i, settings.corner == i);
        items.Add(size);
        items.Add(corner);
        items.Add(new ToolStripSeparator());
        items.Add(new ToolStripMenuItem(keyNames[3] + "  显示 / 隐藏    " + keyNames[4] + "  换角") { Enabled = false });
        items.Add("配置游戏与 UP 主", null, (s, e) => OpenSupport());
        items.Add(new ToolStripMenuItem(guide.BlockedCreator && guide.Online ? "小窗未显示 · 当前 UP 主未启用" : guide.Online ? "播放攻略视频，保持播放窗口未最小化" : "请连接 B 站并打开攻略视频") { Enabled = false });
    }

    void RefreshScreenTools()
    {
        bool single = guide?.Overlay.SingleScreen == true;
        simulateMenu.Checked = guide?.Overlay.Simulating == true;
        var settings = guide?.Overlay.Current;
        if (singleMode == single && displayedOptions == settings)
            return;
        singleMode = single;
        displayedOptions = settings;
        screenOne.Visible = screenTwo.Visible = !single;
        mainScreenMenu.Visible = secondScreenMenu.Visible = !single;
        overlayButton.Visible = overlayMenu.Visible = single;
        if (settings == null || !single)
            return;
        overlayButton.Checked = settings.enabled;
        overlayButton.Text = settings.enabled ? "小窗已开" : "小窗已关";
        overlayMenu.Text = (simulateMenu.Checked ? "模拟单屏  ·  " : "单屏游戏小窗  ·  ") + (settings.enabled ? OverlaySettings.Corners[settings.corner] : "已关闭");
        overlayButton.AccessibleName = overlayMenu.Text + "，点击设置位置和大小";
        tips.SetToolTip(overlayButton, overlayButton.AccessibleName);
        overlayButton.Invalidate();
    }

    void OverlayKeys(bool active)
    {
        if (active && h != IntPtr.Zero)
        {
            if (!toggleRegistered)
                toggleRegistered = Native.RegisterHotKey(h, OverlayToggle, 0x4000 | HotkeyOptions.Mod(bindings[3]), HotkeyOptions.Code(bindings[3]));
            if (!moveRegistered)
                moveRegistered = Native.RegisterHotKey(h, OverlayMove, 0x4000 | HotkeyOptions.Mod(bindings[4]), HotkeyOptions.Code(bindings[4]));
            return;
        }
        if (toggleRegistered)
            Native.UnregisterHotKey(h, OverlayToggle);
        if (moveRegistered)
            Native.UnregisterHotKey(h, OverlayMove);
        toggleRegistered = moveRegistered = false;
    }

    void OverlayShortcut(int id)
    {
        if (Worker || quitting || !inGame || !enabledMenu.Checked || !Native.InGame() || guide == null ||
            !guide.Overlay.Current.enabled || !guide.Overlay.SingleScreen)
            return;
        if (id == OverlayToggle && toggleRegistered)
        {
            hiddenInGame = !hiddenInGame;
            if (hiddenInGame) Say("小窗已临时隐藏，按 " + keyNames[3] + " 重新显示。");
        }
        else if (id == OverlayMove && moveRegistered)
            guide.Request("overlay", "move");
        RefreshOverlay();
    }

    void HidePreview(bool keepKeys = false)
    {
        if (!keepKeys)
            OverlayKeys(false);
        overlay?.Clear();
        if (guide != null)
            guide.DisplayedGuide = null;
    }

    void ResetOverlay()
    {
        HidePreview();
        hiddenInGame = false;
        minimizedHint = false;
        overlayProblem = null;
        overlaySource = IntPtr.Zero;
    }

    string overlayProblem;
    int problemFrames;
    // Skip transient geometry changes during a seek, resize or window switch.
    void ReportOverlayProblem(string problem)
    {
        if (problem != overlayProblem)
        {
            overlayProblem = problem;
            problemFrames = 0;
        }
        if (problem == null || ++problemFrames != 5 || DateTime.UtcNow < nextOverlayHint) return;
        nextOverlayHint = DateTime.UtcNow.AddSeconds(30);
        Say("小窗未显示 · " + problem);
    }

    void RefreshOverlay()
    {
        if (Worker || guide == null || quitting)
            return;
        RefreshScreenTools();
        var video = guide.Preview;
        var settings = guide.Overlay.Current;
        int now = Environment.TickCount;
        if (singleMode != true || !settings.enabled || !inGame || !guide.IntegrationEnabled ||
            !guide.Online || Native.GetForegroundWindow() != lastFg)
        {
            ResetOverlay();
            return;
        }

        if (video == null || !video.Fresh(now))
        {
            HidePreview();
            overlaySource = IntPtr.Zero;
            ReportOverlayProblem(guide.BlockedCreator ? "当前 UP 主未启用，请点播放页黄色小窗图标查看。" :
                guide.OpenGuide == null || guide.Ended ? null :
                guide.PlaybackPanelOpen ? "请收起播放页书签后切回游戏。" :
                "未取得视频画面，请还原播放窗口，确保画面完整可见。");
            return;
        }

        try
        {
            if (overlaySource == IntPtr.Zero || overlayTitle != video.title || unchecked((uint)(now - lastDiscovery)) > 1600)
            {
                overlayTitle = video.title;
                overlaySource = Player.FindWindow(String.IsNullOrEmpty(video.title) ? video.Guide.title : video.title, true);
                lastDiscovery = now;
            }

            if (overlaySource == IntPtr.Zero || !Player.IsBili(overlaySource) || !Native.IsWindowVisible(overlaySource))
            {
                HidePreview();
                ReportOverlayProblem("未找到唯一的 B 站播放窗口，请保留一个可见的播放窗口。");
                return;
            }
            if (Native.IsIconic(overlaySource))
            {
                HidePreview();
                if (!minimizedHint)
                {
                    minimizedHint = true;
                    Say("请还原 B 站播放窗口，再切回游戏显示攻略小窗。");
                }
                return;
            }
            minimizedHint = false;
            OverlayKeys(enabledMenu.Checked);
            if (hiddenInGame)
            {
                HidePreview(keepKeys: true);
                return;
            }

            var area = Rectangle.Intersect(Screen.FromHandle(lastFg).WorkingArea, GuideOverlay.ClientArea(lastFg));
            if (overlay == null)
                overlay = new GuideOverlay(Say);
            if (overlay.Display(overlaySource, video, area, settings, scale, toggleRegistered, KeysAvailable && enabledMenu.Checked, keyNames[0], keyNames[3]))
            {
                overlayProblem = null;
                guide.DisplayedGuide = video.Guide.Id;
            }
            else
            {
                HidePreview();
                ReportOverlayProblem("无法生成窗口预览。请还原播放窗口，将游戏切换到无边框或窗口模式。");
            }
        }
        catch (Exception ex)
        {
            ResetOverlay();
            Log("攻略小窗暂不可用 " + ex.GetType().Name);
        }
    }
}
