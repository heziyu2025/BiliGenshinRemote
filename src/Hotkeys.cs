using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// The numeric values are WinForms Keys (virtual key plus modifier flags), never commands.
internal sealed class HotkeyOptions
{
    internal static readonly string[] Actions = { "暂停 / 继续", "回退", "快进", "显示 / 隐藏小窗", "小窗换角" };
    internal static readonly string[] Modes = { "自动识别", "标准键盘", "紧凑键盘", "自定义" };
    internal static readonly Keys[] Standard = { Keys.End, Keys.Delete, Keys.PageDown, Keys.Control | Keys.End, Keys.Control | Keys.PageDown };
    internal static readonly Keys[] Compact = { Keys.Alt | Keys.K, Keys.Alt | Keys.J, Keys.Alt | Keys.L,
        Keys.Control | Keys.Alt | Keys.K, Keys.Control | Keys.Alt | Keys.L };

    public int mode { get; set; }
    public int[] custom { get; set; }

    internal Keys[] Resolve(bool compact)
    {
        if (mode == 3 && custom != null) return custom.Select(k => (Keys)k).ToArray();
        return ((mode == 2 || (mode == 0 && compact)) ? Compact : Standard).ToArray();
    }

    internal bool Valid() => mode >= 0 && mode <= 3 && (custom == null ? mode != 3 :
        custom.Length == Actions.Length && custom.Distinct().Count() == custom.Length &&
        custom.All(k => Allowed((Keys)k)));

    internal static bool Allowed(Keys chord)
    {
        if ((chord & ~(Keys.KeyCode | Keys.Control | Keys.Shift | Keys.Alt)) != 0) return false;
        var k = chord & Keys.KeyCode;
        if (k == Keys.F12 || (k == Keys.F4 && chord.HasFlag(Keys.Alt)) ||
            (k == Keys.Delete && chord.HasFlag(Keys.Control | Keys.Alt))) return false;
        return (k >= Keys.Space && k <= Keys.Down) || k == Keys.Insert || k == Keys.Delete ||
            (k >= Keys.D0 && k <= Keys.D9) || (k >= Keys.A && k <= Keys.Z) ||
            (k >= Keys.NumPad0 && k <= Keys.F24) || (k >= Keys.Oem1 && k <= Keys.Oemtilde) ||
            (k >= Keys.OemOpenBrackets && k <= Keys.OemQuotes) || k == Keys.Oem102 ||
            k == Keys.Back || k == Keys.Enter || k == Keys.Pause || k == Keys.Scroll ||
            (k >= Keys.MediaNextTrack && k <= Keys.MediaPlayPause);
    }

    internal static uint Mod(Keys key) => (key.HasFlag(Keys.Control) ? 2u : 0u) |
        (key.HasFlag(Keys.Alt) ? 1u : 0u) | (key.HasFlag(Keys.Shift) ? 4u : 0u);
    internal static uint Code(Keys key) => (uint)(key & Keys.KeyCode);
    internal static bool MatchesMessage(Keys key, IntPtr data)
    {
        // MOD_NOREPEAT is a registration option, not a physical modifier.
        long n = data.ToInt64();
        return (n & 0xbfff) == Mod(key) && ((n >> 16) & 0xffff) == Code(key);
    }

    internal static string Label(Keys chord)
    {
        var k = chord & Keys.KeyCode;
        string name;
        switch (k)
        {
            case Keys.Delete: name = "Del"; break;
            case Keys.Insert: name = "Ins"; break;
            case Keys.Next: name = "PgDn"; break;
            case Keys.Prior: name = "PgUp"; break;
            case Keys.Back: name = "Backspace"; break;
            case Keys.Return: name = "Enter"; break;
            case Keys.Oem1: name = ";"; break;
            case Keys.Oemplus: name = "="; break;
            case Keys.Oemcomma: name = ","; break;
            case Keys.OemMinus: name = "-"; break;
            case Keys.OemPeriod: name = "."; break;
            case Keys.OemQuestion: name = "/"; break;
            case Keys.Oemtilde: name = "\u0060"; break;
            case Keys.OemOpenBrackets: name = "["; break;
            case Keys.OemPipe: name = "\\"; break;
            case Keys.OemCloseBrackets: name = "]"; break;
            case Keys.OemQuotes: name = "'"; break;
            default:
                name = k >= Keys.D0 && k <= Keys.D9 ? ((char)k).ToString() :
                    k >= Keys.NumPad0 && k <= Keys.NumPad9 ? "Num " + ((int)k - (int)Keys.NumPad0) : k.ToString();
                break;
        }
        return (chord.HasFlag(Keys.Control) ? "Ctrl+" : "") + (chord.HasFlag(Keys.Alt) ? "Alt+" : "") +
            (chord.HasFlag(Keys.Shift) ? "Shift+" : "") + name;
    }
}

internal sealed class HotkeyStore
{
    readonly LocalFile file;
    DateTime stamp;
    public HotkeyOptions Value { get; private set; } = new HotkeyOptions();

    internal HotkeyStore(string path)
    {
        file = new LocalFile(path);
        Reload(true);
    }

    internal bool Reload(bool force = false)
    {
        try
        {
            DateTime time = File.GetLastWriteTimeUtc(file.PathName);
            if (!force && stamp == time) return false;
            var items = file.Read<HotkeyOptions>(x => x.Valid());
            if (items.Length != 1 && file.Warning.Length != 0) return false;
            Value = items.SingleOrDefault() ?? new HotkeyOptions();
            stamp = time;
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal bool Save(HotkeyOptions options, bool temporary)
    {
        if (options == null || !options.Valid()) return false;
        if (!temporary)
        {
            try { file.Write(new[] { options }); }
            catch (Exception) { return false; }
        }
        Value = options;
        return true;
    }
}

partial class Remote
{
    readonly HotkeyStore shortcuts;
    KeyboardProfile keyboard;
    Keys[] bindings;
    string[] keyNames;
    readonly IconButton[] keyButtons = new IconButton[3];
    int deviceRefresh;
    HotkeyDialog editor;
    string KeyHelp => keyNames[0] + " 暂停或继续  ·  " + keyNames[1] + " 回退  ·  " + keyNames[2] + " 快进";
    string KeyMode => shortcuts.Value.mode == 0 ? "自动 · " + (keyboard.Compact ? "紧凑键盘" : "标准键盘") :
        HotkeyOptions.Modes[shortcuts.Value.mode];

    void RefreshBindings()
    {
        keyboard = KeyboardProfile.Detect();
        var next = shortcuts.Value.Resolve(keyboard.Compact);
        if (!next.SequenceEqual(bindings))
        {
            OverlayKeys(false);
            for (int i = 0; i < registered.Length; i++)
            {
                if (registered[i]) Native.UnregisterHotKey(h, FirstId + i);
                registered[i] = false;
                held[i] = false;
                lastPress[i] = -1000;
            }
            bindings = next;
            keyNames = next.Select(HotkeyOptions.Label).ToArray();
            for (int i = 0; i < keyButtons.Length; i++)
            {
                var button = keyButtons[i];
                if (button == null) continue;
                button.Text = keyNames[i];
                button.AccessibleName = HotkeyOptions.Actions[i] + "  ·  " + keyNames[i];
                tips.SetToolTip(button, button.AccessibleName);
                button.Invalidate();
            }
            Sync(true);
            if (!Worker && tray.Visible && editor == null)
                tray.ShowBalloonTip(4500, NameText + " · " + KeyMode, KeyHelp, ToolTipIcon.Info);
        }
        RefreshPlugin();
    }

    void EditHotkeys()
    {
        if (editor != null) { editor.Activate(); return; }
        RefreshBindings();
        using (var dialog = new HotkeyDialog(shortcuts.Value, keyboard, Basic, scale))
        {
            editor = dialog;
            try
            {
                if (editor.ShowDialog() != DialogResult.OK || quitting) return;
                if (!shortcuts.Save(editor.Result, Basic))
                {
                    MessageBox.Show("无法保存按键设置，已保留原方案。请检查存档目录。", NameText);
                    return;
                }
                RefreshBindings();
            }
            finally { editor = null; }
        }
    }
}
