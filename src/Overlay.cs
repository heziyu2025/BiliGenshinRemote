using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Publish immutable snapshots. Only normal single-screen preferences are written to disk.
sealed class OverlayOptions
{
    public bool enabled { get; set; } = true;
    public int corner { get; set; } = 1;
    public int size { get; set; } = 1;
    internal bool Valid => corner >= 0 && corner < 4 && size >= 0 && size < 3;
}

sealed class OverlaySettings
{
    public static readonly string[] Corners = { "左上角", "右上角", "右下角", "左下角" };
    public static readonly string[] Sizes = { "小", "标准", "大" };
    readonly object gate = new object();
    readonly LocalFile file;
    volatile OverlayOptions saved, simulation;
    public OverlayOptions Current => simulation ?? saved;
    internal bool Simulating => simulation != null;
    internal bool UseSingleScreen(int displays) => Simulating || displays == 1;
    internal bool SingleScreen => UseSingleScreen(Screen.AllScreens.Length);

    public OverlaySettings(string path)
    {
        file = new LocalFile(path);
        saved = file.Read<OverlayOptions>(x => x.Valid).FirstOrDefault() ?? new OverlayOptions();
    }

    internal void Simulate(bool enabled)
    {
        lock (gate)
        {
            if (enabled == Simulating) return;
            // Start with a visible preview even if normal single-screen use was turned off.
            simulation = enabled ? new OverlayOptions { corner = saved.corner, size = saved.size } : null;
        }
    }

    public string Apply(string command, bool forSimulation = false)
    {
        lock (gate)
        {
            // A queued command from a previous mode must not change the user's saved layout.
            if (forSimulation != Simulating) return "";
            return Change(command);
        }
    }

    string Change(string command)
    {
        var old = Current;
        var next = new OverlayOptions { enabled = old.enabled, corner = old.corner, size = old.size };
        switch (command)
        {
            case "on": next.enabled = true; break;
            case "off": next.enabled = false; break;
            case "move": next.corner = (old.corner + 1) % 4; break;
            case "corner0": case "corner1": case "corner2": case "corner3":
                next.corner = command[6] - '0';
                break;
            case "size0": case "size1": case "size2":
                next.size = command[4] - '0';
                break;
            default: return "未知的小窗设置";
        }

        if (old.enabled != next.enabled || old.corner != next.corner || old.size != next.size)
        {
            if (Simulating) simulation = next;
            else
            {
                try { file.Write(new[] { next }); }
                catch { return "小窗设置保存失败，请检查配置目录"; }
                saved = next;
            }
        }
        if (!next.enabled)
            return "已关闭游戏小窗";
        return "已开启游戏小窗  ·  " + Corners[next.corner] + "  ·  " + Sizes[next.size];
    }
}

// The player supplies geometry only. No screen pixels cross the page connection.
sealed class VideoArea
{
    public double x { get; set; }
    public double y { get; set; }
    public double w { get; set; }
    public double h { get; set; }
    public double aspect { get; set; }
    public string title { get; set; }
    internal Entry Guide;
    internal int Tick;

    internal VideoArea For(Entry guide, int now)
    {
        if (!(aspect >= .2 && aspect < 10 && x >= 0 && y >= 0 && w > .04 && h > .04 &&
              x + w <= 1.00001 && y + h <= 1.00001 && (title ?? "").Length <= 512))
            return null;
        Guide = guide;
        Tick = now;
        return this;
    }

    internal bool Fresh(int now) => Guide != null && unchecked((uint)(now - Tick)) < 2500;

    internal Rectangle Crop(Size source, Rectangle window, Rectangle client)
    {
        // Include the non-client frame offset. DWM and WinForms may use different DPI units.
        if (source.Width < 1 || source.Height < 1 || window.Width < 1 || window.Height < 1 ||
            client.Width < 1 || client.Height < 1 || Math.Abs(client.Width / (client.Height * aspect) - 1) > .045)
            return Rectangle.Empty;
        double sx = (double)source.Width / window.Width, sy = (double)source.Height / window.Height;
        int left = client.Left - window.Left, top = client.Top - window.Top;
        var crop = Rectangle.FromLTRB(
            (int)Math.Round((left + client.Width * x) * sx),
            (int)Math.Round((top + client.Height * y) * sy),
            (int)Math.Round((left + client.Width * (x + w)) * sx),
            (int)Math.Round((top + client.Height * (y + h)) * sy));
        crop.Intersect(new Rectangle(Point.Empty, source));
        return crop.Width < 32 || crop.Height < 18 ? Rectangle.Empty : crop;
    }
}

// A separate owned window keeps the entire video surface click-through, even
// while the pointer is moving between the video and this one interactive area.
sealed class OpenPlayerButton : Form
{
    internal OpenPlayerButton()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        Text = "打开 B 站";
        BackColor = Color.FromArgb(38, 39, 47);
        ResizeRedraw = true;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // The WinForms TopMost setter can activate the form on first use.
            cp.ExStyle |= 0x08000000 | 0x80 | 0x8; // NOACTIVATE | TOOLWINDOW | TOPMOST
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        // Deliver the click without activating this form before the mouse-up.
        if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; } // WM_MOUSEACTIVATE, MA_NOACTIVATE
        base.WndProc(ref m);
    }

    internal static Rectangle Place(Rectangle video, int unit)
    {
        int gap = Math.Min(unit / 3, Math.Min(video.Width, video.Height) / 10);
        int height = Math.Min(unit * 5 / 4, video.Height - 2 * gap);
        int width = Math.Min(unit * 4, video.Width - 2 * gap);
        return new Rectangle(video.Right - gap - width, video.Top + gap, width, height);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        bool active = Bounds.Contains(Cursor.Position);
        var accent = Color.FromArgb(255, 132, 169);
        Art.Box(g, ClientRectangle, accent, Height / 4);
        Art.Box(g, Rectangle.Inflate(ClientRectangle, -1, -1), active ? Art.Pink : BackColor, Height / 4);
        bool compact = Width < Height * 3;
        float h = Math.Min(Height, Width);
        float x = compact ? Width / 2f : h * .53f, y = Height / 2f, a = h * .17f;
        using (var pen = new Pen(active ? Color.White : accent, Math.Max(1, h * .065f)))
        {
            g.DrawLine(pen, x - a, y + a, x + a, y - a);
            g.DrawLines(pen, new[] { new PointF(x - a, y - a), new PointF(x + a, y - a), new PointF(x + a, y + a) });
        }
        if (!compact)
            using (var font = new Font("Microsoft YaHei UI", h * .42f, FontStyle.Bold, GraphicsUnit.Pixel))
                Art.Text(g, Text, font, new Rectangle(Height, 0, Width - Height, Height), Color.White);
    }
}

sealed class GuideOverlay : Form
{
    [StructLayout(LayoutKind.Sequential)]
    struct Edges
    {
        public int left, top, right, bottom;
        public Edges(Rectangle r) { left = r.Left; top = r.Top; right = r.Right; bottom = r.Bottom; }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Thumbnail
    {
        public uint flags;
        public Edges destination, source;
        public byte opacity;
        public int visible, clientOnly;
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmRegisterThumbnail(IntPtr destination, IntPtr source, out IntPtr thumbnail);
    [DllImport("dwmapi.dll")]
    static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail, ref Thumbnail properties);
    [DllImport("dwmapi.dll")]
    static extern int DwmQueryThumbnailSourceSize(IntPtr thumbnail, out Size size);
    [DllImport("dwmapi.dll")]
    static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
    [DllImport("user32.dll")]
    static extern bool GetClientRect(IntPtr h, out Edges r);
    [DllImport("user32.dll")]
    static extern bool ClientToScreen(IntPtr h, ref Point pt);

    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr hwnd);

    // A transparent layered window receives no mouse-enter/leave events.
    readonly Timer hoverTimer = new Timer { Interval = 40 };
    readonly OpenPlayerButton open = new OpenPlayerButton();
    const double NormalOpacity = .995;
    IntPtr thumbnail, source;
    Rectangle lastCrop, lastDestination;
    string timeLabel = "", actionLabel = "";
    int progress, footer;
    public GuideOverlay(Action<string> notify = null)
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(27, 29, 35);
        Opacity = NormalOpacity;
        hoverTimer.Tick += (s, e) => UpdateHover(Cursor.Position);
        open.MouseClick += (s, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            if (!Native.IsWindowVisible(source) || Native.IsIconic(source) || !Player.IsBili(source))
                notify?.Invoke("请先还原 B 站播放窗口。");
            else if (!SetForegroundWindow(source))
                notify?.Invoke("未能切回 B 站，请按 Alt + Tab 切换。");
        };
        DoubleBuffered = true;
        Text = "攻略悬浮窗";
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // WS_EX_NOACTIVATE | TOOLWINDOW | TOPMOST | LAYERED | TRANSPARENT
            cp.ExStyle |= 0x08000000 | 0x80 | 0x8 | 0x80000 | 0x20;
            return cp;
        }
    }

    internal static Rectangle ClientArea(IntPtr hwnd)
    {
        Point origin = Point.Empty;
        Edges r;
        return GetClientRect(hwnd, out r) && ClientToScreen(hwnd, ref origin)
            ? new Rectangle(origin.X, origin.Y, r.right, r.bottom) : Rectangle.Empty;
    }

    internal static Rectangle Place(Rectangle area, Size video, OverlayOptions options, int footerHeight)
    {
        if (area.Width < 160 || area.Height < 110 || video.Width <= 0 || video.Height <= 0)
            return Rectangle.Empty;
        int gap = Math.Max(6, Math.Min(area.Width, area.Height) / 60);
        int width = Math.Min(area.Width - gap * 2, Math.Max(220, area.Width * (options.size == 0 ? 22 : options.size == 1 ? 28 : 36) / 100));
        int maxHeight = Math.Min(area.Height - gap * 2 - footerHeight, area.Height * (options.size == 0 ? 28 : options.size == 1 ? 36 : 45) / 100);
        if (maxHeight <= 0)
            return Rectangle.Empty;
        double factor = Math.Min(width / (double)video.Width, maxHeight / (double)video.Height);
        int w = Math.Max(1, (int)Math.Round(video.Width * factor));
        int h = Math.Max(1, (int)Math.Round(video.Height * factor)) + footerHeight;
        return new Rectangle(options.corner == 1 || options.corner == 2 ? area.Right - gap - w : area.Left + gap,
            options.corner < 2 ? area.Top + gap : area.Bottom - gap - h, w, h);
    }

    // Called only from the ordinary panel UI thread, never the elevated hotkey worker.
    internal bool Display(IntPtr window, VideoArea video, Rectangle area, OverlayOptions options, float scale,
        bool canHide = true, bool canPlay = true, string resumeKey = "End", string hideKey = "Ctrl+End")
    {
        if (window != source || thumbnail == IntPtr.Zero)
        {
            Clear();
            if (window == IntPtr.Zero || DwmRegisterThumbnail(Handle, window, out thumbnail) != 0)
                return false;
            source = window;
        }

        Size size;
        if (DwmQueryThumbnailSourceSize(thumbnail, out size) != 0)
            return false;
        var crop = video.Crop(size, PlayerScreens.Bounds(window), ClientArea(window));
        footer = Math.Max(20, (int)Math.Round(24 * scale));
        var target = Place(area, crop.Size, options, footer);
        if (target.IsEmpty)
            return false;
        if (Bounds != target)
            Bounds = target;
        var destination = new Rectangle(0, 0, target.Width, target.Height - footer);
        if (lastCrop != crop || lastDestination != destination)
        {
            var props = new Thumbnail
            {
                flags = 1 | 2 | 4 | 8, // destination rectangle, source rectangle, opacity, visible
                destination = new Edges(destination),
                source = new Edges(crop),
                opacity = 255,
                visible = 1
            };
            if (DwmUpdateThumbnailProperties(thumbnail, ref props) != 0)
                return false;
            lastCrop = crop;
            lastDestination = destination;
        }

        var entry = video.Guide;
        bool compact = Width < footer * 10;
        var left = "P" + entry.p + "   " + Entry.Clock(entry.sec);
        var right = entry.paused ? (canPlay && !compact ? "已暂停  ·  " + resumeKey + " 继续" : "已暂停")
            : (canHide && !compact ? hideKey + " 隐藏" : "播放中");
        if (Width < footer * 6)
            left = (entry.paused ? "Ⅱ " : "▶ ") + Entry.Clock(entry.sec);
        int at = (int)(Width * Math.Min(1, entry.sec / Math.Max(1, entry.len)));
        if (timeLabel != left || actionLabel != right || at != progress)
        {
            timeLabel = left;
            actionLabel = right;
            progress = at;
            Invalidate();
        }
        if (!Visible)
        {
            Show();
            hoverTimer.Start();
        }
        UpdateHover(Cursor.Position);
        return true;
    }

    internal void UpdateHover(Point pointer)
    {
        bool hover = Visible && Bounds.Contains(pointer);
        if (hover)
        {
            var video = new Rectangle(Location, new Size(Width, Height - footer));
            var target = OpenPlayerButton.Place(video, footer);
            if (open.Bounds != target) open.Bounds = target;
            if (!open.Visible) open.Show(this);
        }
        else if (open.Visible) open.Hide();
        double opacity = hover ? .50 : NormalOpacity;
        if (Opacity != opacity) Opacity = opacity;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int y = Height - footer;
        if (footer <= 0)
            return;
        using (var bar = new SolidBrush(Color.FromArgb(255, 111, 152)))
            e.Graphics.FillRectangle(bar, 0, y, progress, Math.Max(2, footer / 12));
        using (var font = new Font("Microsoft YaHei UI", footer * .48f, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            int split = Width >= footer * 10 ? Width * 44 / 100 : Width >= footer * 6 ? Width - 2 * footer : Width;
            Art.Text(e.Graphics, timeLabel, font, new Rectangle(footer / 3, y + 1, split - footer / 2, footer), Color.White);
            if (split < Width)
                Art.Text(e.Graphics, actionLabel, font, new Rectangle(split, y + 1, Width - split - footer / 3, footer), Color.FromArgb(242, 194, 209), right: true);
        }
    }

    public void Clear()
    {
        if (Visible)
        {
            hoverTimer.Stop();
            open.Hide();
            Hide();
            Opacity = NormalOpacity;
        }
        if (thumbnail != IntPtr.Zero)
            DwmUnregisterThumbnail(thumbnail);
        thumbnail = source = IntPtr.Zero;
        lastCrop = lastDestination = Rectangle.Empty;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            Clear();
            hoverTimer.Dispose();
            open.Dispose();
        }
        base.Dispose(disposing);
    }
}
