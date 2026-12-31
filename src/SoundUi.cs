using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;

sealed class SoundToast : Form
{
    readonly Timer timer = new Timer
    {
        Interval = 4200
    };
    SoundNotice notice;
    float scale;
    public SoundToast()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.FromArgb(24, 29, 40);
        DoubleBuffered = true;
        Opacity = .985;
        timer.Tick += (s, e) =>
        {
            timer.Stop();
            Hide();
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // Non-activating, click-through tool window. No game window or process modifications.
            cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000020 | 0x00080000;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84)
        {
            m.Result = new IntPtr(-1);
            return;
        }

        if (m.Msg == 0x21)
        {
            m.Result = new IntPtr(3);
            return;
        }

        base.WndProc(ref m);
    }

    int U(int value) => (int)Math.Round(value * scale);
    public static Screen Locate(int pid)
    {
        try
        {
            using (var game = Process.GetProcessById(pid))
            {
                var h = game.MainWindowHandle;
                if (h != IntPtr.Zero && GameRegistry.Identify(game, h) != null)
                    return Screen.FromHandle(h);
            }
        }
        catch
        {
        }

        return Screen.PrimaryScreen;
    }

    public void Display(SoundNotice n, float dpi, IEnumerable<SoundToast> others)
    {
        var display = Locate(n.GamePid);
        if (display == null)
            return;
        var area = display.WorkingArea;
        int step = (int)Math.Round(dpi * 92);
        var taken = others.Where(t => t != this && t.Visible && area.IntersectsWith(t.Bounds)).Select(t => t.Bounds).ToList();
        int y = area.Top + Math.Min((int)Math.Round(115 * dpi), area.Height / 5);
        while (taken.Any(b => b.Bottom > y && b.Top < y + step - 2) && y + 2 * step <= area.Bottom)
            y += step;
        DisplayOn(n, dpi, area, y);
    }

    internal void DisplayOn(SoundNotice n, float dpi, Rectangle area, int? top = null)
    {
        notice = n;
        scale = dpi;
        timer.Stop();
        timer.Interval = n.Kind == "raised" || n.Kind == "resumed" ? 1800 : 4200;
        int w = Math.Min(area.Width - 16, U(354)), height = U(83);
        Bounds = new Rectangle(area.Left + (area.Width - w) / 2, top ?? area.Top + Math.Min(U(50), area.Height / 16), w, height);
        using (var shape = new GraphicsPath())
        {
            int d = U(30);
            shape.AddArc(0, 0, d, d, 180, 90);
            shape.AddArc(Width - d, 0, d, d, 270, 90);
            shape.AddArc(Width - d, Height - d, d, d, 0, 90);
            shape.AddArc(0, Height - d, d, d, 90, 90);
            shape.CloseFigure();
            var previous = Region;
            Region = new Region(shape);
            previous?.Dispose();
        }

        if (!Visible)
            Show();
        Invalidate();
        timer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (notice == null)
            return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        Color c = notice.Kind == "raised" ? Color.FromArgb(143, 207, 255) :
            notice.Kind == "restored" ? Color.FromArgb(95, 232, 193) : notice.Kind == "error" ? Color.FromArgb(255, 143, 147) : Color.FromArgb(255, 204, 95);
        int size = U(46), x = U(17), y = (Height - size) / 2;
        Art.Box(g, new Rectangle(x, y, size, size), c, U(14));
        Art.Glyph(g, notice.Kind == "restored" ? "check" : "volume", x + size / 2, y + size / 2, U(28), BackColor);
        using (var title = new Font("Microsoft YaHei UI", 19 * scale, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var small = new Font("Microsoft YaHei UI", 12 * scale, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            Art.Text(g, notice.Title, title, new Rectangle(U(78), U(12), Width - U(87), U(32)), Color.White);
            Art.Text(g, notice.Detail, small, new Rectangle(U(79), U(45), Width - U(88), U(23)), Color.FromArgb(208, 217, 232));
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            timer.Dispose();
        base.Dispose(disposing);
    }
}

partial class Remote
{
    GameVolume volume;
    readonly Dictionary<string, SoundToast> toasts = new Dictionary<string, SoundToast>();
    IconButton volumeButton;
    SoundBadge lastBadge;
    readonly ContextMenuStrip volumeChoices = new ContextMenuStrip();
    readonly ToolStripMenuItem volumeItem = new ToolStripMenuItem("游戏自动降音 · 20%");
    void SetupVolumeButton()
    {
        volumeButton = ActionIcon("volume", "游戏降音", "设置游戏自动降音和单独恢复", 314, 15, 91, 32, () =>
        {
            FillAudioChoices(volumeChoices.Items);
            volumeChoices.Show(volumeButton, new Point(0, volumeButton.Height));
        }, Art.Paper, Art.Gray, true, 11);
        volumeItem.DropDownItems.Add("游戏音量");
        volumeItem.DropDownOpening += (s, e) => FillAudioChoices(volumeItem.DropDownItems);
    }

    void FillAudioChoices(ToolStripItemCollection list)
    {
        while (list.Count > 0)
        {
            var item = list[0];
            list.RemoveAt(0);
            item.Dispose();
        }

        var badge = guide?.Sound;
        var options = badge?.audio ?? new AudioPreference();
        var games = badge?.games ?? new SoundLine[0];
        if (games.Length == 0 && !String.IsNullOrEmpty(badge?.button))
            games = new SoundLine[]
            {
                badge
            };
        if (games.Length == 0)
            list.Add(new ToolStripMenuItem(badge?.detail ?? "游戏音量上限 20%  ·  B 站音量不变") { Enabled = false });
        foreach (var row in games)
        {
            list.Add(new ToolStripMenuItem(row.detail) { Enabled = false });
            if (!String.IsNullOrEmpty(row.button))
            {
                string cmd = row.id;
                list.Add(row.Managed ? "恢复" + row.game + "原音量，本次不再降低" : "重新降低" + row.game + "音量", null, (s, e) => volume?.Request(cmd));
            }
        }

        list.Add(new ToolStripSeparator());
        bool enabled = options.mode != "off";
        list.Add(new ToolStripMenuItem("自动降音 · 播放时最多 20%", null,
            (s, e) => volume?.Request(enabled ? "off" : "on")) { Checked = enabled });
        var limits = new ToolStripMenuItem("攻略暂停时 · " + AudioPreference.Label(options.Paused)) { Enabled = enabled };
        foreach (int cap in AudioPreference.Limits)
            limits.DropDownItems.Add(new ToolStripMenuItem(AudioPreference.Label(cap), null,
                (s, e) => volume?.Request("pause-" + cap)) { Checked = options.Paused == cap });
        list.Add(limits);
        list.Add(new ToolStripMenuItem("暂停和继续时显示音量提示", null,
            (s, e) => volume?.Request(options.pauseTips ? "tips-off" : "tips-on"))
            { Checked = options.pauseTips, Enabled = enabled && options.Paused != 20 });
    }

    void StartVolume(int keepPid)
    {
        volume = new GameVolume(guide, Log, keepPid: keepPid);
        volume.Start();
        AppDomain.CurrentDomain.ProcessExit += OnVolumeExit;
    }

    void OnVolumeExit(object sender, EventArgs e)
    {
        volume?.Dispose();
    }

    void StopVolume()
    {
        AppDomain.CurrentDomain.ProcessExit -= OnVolumeExit;
        volume?.Dispose();
        volume = null;
        foreach (var t in toasts.Values)
            t.Dispose();
        toasts.Clear();
        if (!volumeChoices.IsDisposed)
            volumeChoices.Dispose();
    }

    void RefreshVolume()
    {
        if (volume == null || quitting)
            return;
        var badge = guide.Sound;
        if (badge != null && badge != lastBadge)
        {
            lastBadge = badge;
            bool on = badge.Managed, error = badge.kind == "error", raised = badge.kind == "raised";
            volumeButton.Text = on ? (badge.game?.Length > 3 ? (raised ? "攻略暂停" : "已降至 20%") : badge.text) : error ? "降音异常" : badge.kind == "off" ? "降音已关" : badge.kind == "bypass" ? "本次恢复" : badge.kind == "manual" ? "手动音量" : badge.kind == "kept" ? "游戏音量" : "游戏降音";
            volumeButton.BackColor = raised ? Color.FromArgb(160, 212, 255) : on ? Color.FromArgb(255, 220, 133) : error ? Art.Soft : Art.Paper;
            volumeButton.ForeColor = on ? Color.FromArgb(89, 51, 4) : error ? Art.Pink : Art.Gray;
            volumeButton.AccessibleName = badge.detail + "，点击设置游戏降音";
            tips.SetToolTip(volumeButton, volumeButton.AccessibleName);
            volumeButton.Invalidate();
            volumeItem.Text = "游戏自动降音  ·  " + (badge.kind == "idle" ? "20%" : badge.text);
            RefreshTrayText();
        }

        SoundNotice note;
        while (volume.Notices.TryDequeue(out note))
        {
            try
            {
                string name = note.Game ?? "";
                if (!toasts.ContainsKey(name))
                    toasts.Add(name, new SoundToast());
                toasts[name].Display(note, scale, toasts.Values);
            }
            catch
            {
                tray.ShowBalloonTip(4000, note.Title, note.Detail, ToolTipIcon.Info);
            }
        }
    }

    void RefreshTrayText()
    {
        string label = NameText + (Basic ? " · 基础热键" : Admin ? " · 管理员" : "") + "\n" + status.Text + (lastBadge?.visible == true ? "\n" + lastBadge.text : "");
        tray.Text = label.Length <= 63 ? label : label.Substring(0, 63);
    }
}
