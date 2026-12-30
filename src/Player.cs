using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Diagnostics;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using State = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

static class Native
{
    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd, StringBuilder buf, int len);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr hwnd, StringBuilder buf, int len);
    [DllImport("user32.dll")]
    internal static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]
    internal static extern bool IsIconic(IntPtr hwnd);
    internal delegate bool EnumProc(IntPtr hwnd, IntPtr data);
    [DllImport("user32.dll")]
    internal static extern bool EnumWindows(EnumProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")]
    internal static extern uint MapVirtualKey(uint code, uint mode);
    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mod, uint key);
    [DllImport("user32.dll")]
    internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    internal static string TextOf(IntPtr h, bool cls = false)
    {
        var b = new StringBuilder(1024);
        if (cls)
            GetClassName(h, b, b.Capacity);
        else
            GetWindowText(h, b, b.Capacity);
        return b.ToString();
    }

    internal static string Owner(IntPtr h)
    {
        int pid;
        GetWindowThreadProcessId(h, out pid);
        if (pid > 0)
            try
            {
                using (var p = Process.GetProcessById(pid))
                    return p.ProcessName;
            }
            catch
            {
            }

        return "";
    }

    internal static string GameName(IntPtr h)
    {
        if (h == IntPtr.Zero || IsIconic(h))
            return null;
        int pid;
        GetWindowThreadProcessId(h, out pid);
        if (pid <= 0)
            return null;
        try
        {
            using (var p = Process.GetProcessById(pid))
                return GameRegistry.Identify(p, h)?.Name;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Only an unreadable owner may fall back to an exact engine window title.
            return GameRegistry.FromWindow(TextOf(h, true), TextOf(h))?.Name;
        }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    internal static bool InGame() => GameName(GetForegroundWindow()) != null;
}

class Player
{
    public Session Media;
    public IntPtr Window;
    public string Title = "";
    public bool Available => Media != null || Window != IntPtr.Zero;

    public static bool IsBili(IntPtr h)
    {
        var name = Native.Owner(h);
        return name == "哔哩哔哩" || name.Equals("bilibili", StringComparison.OrdinalIgnoreCase);
    }

    static Manager manager;
    static Session FindSession()
    {
        try
        {
            if (manager == null)
                manager = Manager.RequestAsync().AsTask().GetAwaiter().GetResult();
            foreach (var s in manager.GetSessions())
            {
                var id = s.SourceAppUserModelId;
                if (id.Equals("com.bilibili.bilibiliPC", StringComparison.OrdinalIgnoreCase) || id.Equals("BiliBiliPC", StringComparison.OrdinalIgnoreCase))
                    return s;
            }
        }
        catch
        {
            manager = null;
        }

        return null;
    }

    public static Player Find()
    {
        var p = new Player
        {
            Media = FindSession()
        };
        if (p.Media != null)
            try
            {
                p.Title = p.Media.TryGetMediaPropertiesAsync().AsTask().GetAwaiter().GetResult().Title ?? "";
            }
            catch
            {
            }

        p.Window = FindWindow(p.Title);
        if (p.Window != IntPtr.Zero)
            p.Title = Native.TextOf(p.Window);
        return p;
    }

    internal static IntPtr FindWindow(string preferredTitle, bool requireUnique = false)
    {
        IntPtr result = IntPtr.Zero;
        int score = 0;
        bool tied = false;
        Native.EnumWindows((h, d) =>
        {
            if (!Native.IsWindowVisible(h) || Native.TextOf(h, true) != "Chrome_WidgetWin_1" || !IsBili(h))
                return true;
            string title = Native.TextOf(h).Trim();
            if (title == "" || title == "哔哩哔哩" || title.StartsWith("哔哩哔哩 (") || title.EndsWith("乾杯~-bilibili"))
                return true;
            int v = (title == preferredTitle ? 10 : !String.IsNullOrEmpty(preferredTitle) && title.Contains(preferredTitle) ? 7 : 1) + (Native.IsIconic(h) ? 0 : 1);
            if (v > score)
            {
                score = v;
                result = h;
                tied = false;
            }
            else if (v == score)
                tied = true;

            return true;
        }, IntPtr.Zero);
        return requireUnique && tied ? IntPtr.Zero : result;
    }

    public State Status
    {
        get
        {
            try
            {
                if (Media != null)
                    return Media.GetPlaybackInfo().PlaybackStatus;
            }
            catch
            {
            }

            return State.Closed;
        }
    }

    bool Send(int msg, int w = 0, int l = 0) => Native.PostMessage(Window, msg, (IntPtr)w, (IntPtr)l);
    bool Key(int key)
    {
        if (Window == IntPtr.Zero || !IsBili(Window) || Native.GetForegroundWindow() == Window)
            return false;
        int data = 1 | ((int)Native.MapVirtualKey((uint)key, 0) << 16) | (key == 32 ? 0 : 0x1000000);
        // Notify the Electron player of a short activation without changing Windows foreground focus.
        if (!Send(6, 1))
            return false;
        try
        {
            Send(7);
            Thread.Sleep(60);
            if (!Send(256, key, data))
                return false;
            Thread.Sleep(32);
            return Send(257, key, data | unchecked((int)0xc0000000));
        }
        finally
        {
            Thread.Sleep(35);
            if (Native.GetForegroundWindow() != Window)
            {
                Send(8);
                Send(6);
            }
        }
    }

    public string Control(int action)
    {
        if (!Available)
            return "请先用哔哩哔哩客户端打开视频";
        if (action == 0)
        {
            try
            {
                if (Media != null && Media.TryTogglePlayPauseAsync().AsTask().GetAwaiter().GetResult())
                    return "已切换播放状态";
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is COMException)
            {
                // Some desktops expose a media session but deny transport control.
            }
            return Key(32) ? "已发送空格键" : "未找到可控制的播放窗口";
        }

        bool paused = Status == State.Paused;
        if (!Key(action < 0 ? 37 : 39))
            return "无法操作，请检查 B 站播放窗口";
        if (paused)
        {
            for (int i = 0; i < 10; i++)
            {
                if (Native.GetForegroundWindow() == Window)
                    break;
                if (Status == State.Playing)
                {
                    Thread.Sleep(60);
                    if (Native.GetForegroundWindow() != Window && Status == State.Playing)
                        Media.TryPauseAsync().AsTask().GetAwaiter().GetResult();
                    break;
                }

                Thread.Sleep(45);
            }
        }

        return action < 0 ? "已发送回退指令" : "已发送快进指令";
    }
}
