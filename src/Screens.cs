using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class PlayerScreens
{
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowPos(IntPtr win, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")]
    static extern bool ShowWindowAsync(IntPtr win, int cmd);
    [DllImport("user32.dll")]
    static extern bool IsZoomed(IntPtr win);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr win, out NativeRect rect);
    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect
    {
        public int left, top, right, bottom;
    }

    sealed class Saved
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
        public int DesktopWidth { get; set; }
        public int DesktopHeight { get; set; }
    }

    readonly LocalFile history;
    Saved home;
    public PlayerScreens(string folder)
    {
        history = new LocalFile(Path.Combine(folder, "window.json"));
        home = history.Read<Saved>(s => s.W > 0 && s.H > 0 && s.DesktopWidth > 0 && s.DesktopHeight > 0).FirstOrDefault();
    }

    internal static Rectangle Bounds(IntPtr h)
    {
        NativeRect r;
        if (!GetWindowRect(h, out r))
            return Rectangle.Empty;
        return Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
    }

    public static Screen ScreenFor(bool second)
    {
        var displays = Screen.AllScreens;
        var primary = displays.FirstOrDefault(s => s.Primary) ?? displays.FirstOrDefault();
        if (!second)
            return primary;
        return displays.Where(s => !s.Primary).OrderBy(s => s.DeviceName).FirstOrDefault();
    }

    internal static Rectangle Constrain(Rectangle desired, Rectangle area)
    {
        int minWidth = Math.Min(780, area.Width * 85 / 100), minHeight = Math.Min(430, area.Height * 85 / 100);
        int maxWidth = Math.Max(minWidth, area.Width * 93 / 100), maxHeight = Math.Max(minHeight, area.Height * 93 / 100);
        int w = Math.Min(maxWidth, Math.Max(minWidth, desired.Width));
        int h = Math.Min(maxHeight, Math.Max(minHeight, desired.Height));
        return new Rectangle(Math.Min(Math.Max(area.Left, desired.X), area.Right - w), Math.Min(Math.Max(area.Top, desired.Y), area.Bottom - h), w, h);
    }

    static Rectangle DefaultBounds(Rectangle area)
    {
        int w = area.Width * 74 / 100, h = area.Height * 73 / 100;
        return Constrain(new Rectangle(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h), area);
    }

    Rectangle Home(Rectangle area)
    {
        if (home == null || area.Width != home.DesktopWidth || area.Height != home.DesktopHeight)
            return DefaultBounds(area);
        return Constrain(new Rectangle(area.X + home.X, area.Y + home.Y, home.W, home.H), area);
    }

    void Remember(Rectangle pos, Rectangle area)
    {
        if (pos.Width < 400 || pos.Height < 260 || pos.Width > area.Width * .96 || pos.Height > area.Height * .96)
            return;
        if (Rectangle.Intersect(area, pos).Width < pos.Width * 0.85)
            return;
        home = new Saved
        {
            X = pos.X - area.X,
            Y = pos.Y - area.Y,
            W = pos.Width,
            H = pos.Height,
            DesktopWidth = area.Width,
            DesktopHeight = area.Height
        };
        try
        {
            history.Write(new[] { home });
        }
        catch
        {
        }
    }

    static bool Nearly(Rectangle a, Rectangle b, int tolerance)
    {
        return Math.Abs(a.Left - b.Left) <= tolerance && Math.Abs(a.Top - b.Top) <= tolerance && Math.Abs(a.Right - b.Right) <= tolerance && Math.Abs(a.Bottom - b.Bottom) <= tolerance;
    }

    static async Task<bool> Restore(IntPtr h)
    {
        if (!Native.IsIconic(h) && !IsZoomed(h))
            return true;
        ShowWindowAsync(h, 9);
        for (int i = 0; i < 20; i++)
        {
            await Task.Delay(60);
            if (Native.IsIconic(h))
                continue;
            if (i == 5 && IsZoomed(h))
                ShowWindowAsync(h, 9);
            if (!IsZoomed(h))
            {
                await Task.Delay(160);
                return true;
            }
        }

        return false;
    }

    // This operation controls the Windows player window. It never requests fullscreen video.
    public async Task<string> Switch(bool second, PageLink browser)
    {
        var goal = ScreenFor(second);
        if (goal == null)
            return second ? "未检测到副屏" : "未检测到主屏";
        var player = Player.Find();
        var h = player.Window;
        if (h == IntPtr.Zero || !Player.IsBili(h))
            return "请先打开 B 站播放窗口";
        if (browser != null)
        {
            if (await browser.Eval("!!document.fullscreenElement") == "true")
            {
                await browser.Eval("window.__yyGuideRemote2?.exitVideo()", true);
                for (int i = 0; i < 20 && await browser.Eval("!!document.fullscreenElement") == "true"; i++)
                    await Task.Delay(75);
                if (await browser.Eval("!!document.fullscreenElement") == "true")
                    return "请先按 Esc 退出视频全屏";
                await Task.Delay(250);
            }
        }
        else if (!IsZoomed(h) && Nearly(Bounds(h), Screen.FromHandle(h).Bounds, 2))
        {
            return "请先按 Esc 退出视频全屏";
        }

        if (!Native.IsWindowVisible(h) || !Player.IsBili(h))
            return "播放窗口已关闭";
        return await Arrange(h, second, goal);
    }

    internal async Task<string> Arrange(IntPtr h, bool second, Screen goal)
    {
        var original = Screen.FromHandle(h);
        if (second && !Native.IsIconic(h) && IsZoomed(h) && original.DeviceName == goal.DeviceName)
            return "已在 2 号屏最大化";
        bool maximized = IsZoomed(h);
        if (!await Restore(h))
            return "无法还原 B 站窗口，请退出迷你模式后重试";
        original = Screen.FromHandle(h);
        var pos = Bounds(h);
        if (second && original.Primary)
            Remember(pos, original.WorkingArea);
        if (!second && original.Primary && !maximized && Rectangle.Intersect(pos, goal.WorkingArea) == pos && pos.Width <= goal.WorkingArea.Width * 0.94 && pos.Height <= goal.WorkingArea.Height * 0.94)
        {
            Remember(pos, goal.WorkingArea);
            return "已在 1 号屏窗口显示";
        }

        var place = second ? DefaultBounds(goal.WorkingArea) : Home(goal.WorkingArea);
        for (int i = 0; i < 2; i++)
        {
            // Win32 may adjust the size on a mixed-DPI monitor transition.
            if (!SetWindowPos(h, IntPtr.Zero, place.X, place.Y, place.Width, place.Height, 0x214))
                return "无法移动 B 站播放窗口";
            await Task.Delay(230);
            if (Screen.FromHandle(h).DeviceName == goal.DeviceName && (second || Nearly(Bounds(h), place, 6)))
                break;
        }

        if (Screen.FromHandle(h).DeviceName != goal.DeviceName)
            return "未能切换显示器，请检查窗口置顶状态";
        if (!second)
        {
            if (IsZoomed(h) || Nearly(Bounds(h), goal.Bounds, 6))
                return "窗口仍处于全屏，请退出全屏后再试";
            Remember(Bounds(h), goal.WorkingArea);
            return "已回到 1 号屏窗口";
        }

        ShowWindowAsync(h, 3);
        for (int i = 0; i < 18; i++)
        {
            await Task.Delay(70);
            if (IsZoomed(h) && Screen.FromHandle(h).DeviceName == goal.DeviceName && Nearly(Bounds(h), goal.WorkingArea, 28))
                return "已在 2 号屏最大化";
        }

        return IsZoomed(h) && Screen.FromHandle(h).DeviceName == goal.DeviceName ? "已在 2 号屏最大化" : "已移到 2 号屏，窗口未最大化";
    }
}
