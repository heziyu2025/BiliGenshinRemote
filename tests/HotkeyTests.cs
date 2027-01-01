using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal static class HotkeyTests
{
    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Hotkeys: " + label);
    }

    internal static void Run()
    {
        var automatic = new HotkeyOptions();
        var standard = automatic.Resolve(false);
        var compact = automatic.Resolve(true);
        Check(automatic.Valid() && standard[0] == Keys.End && standard[1] == Keys.Delete &&
            standard[2] == Keys.PageDown && standard[3] == (Keys.Control | Keys.End), "standard profile");
        Check(compact[0] == (Keys.Alt | Keys.K) && compact.Distinct().Count() == 5 &&
            compact.All(HotkeyOptions.Allowed), "compact profile");
        Check(new HotkeyOptions { mode = 1 }.Resolve(true).SequenceEqual(standard) &&
            new HotkeyOptions { mode = 2 }.Resolve(false).SequenceEqual(compact), "preset overrides detection");
        Check(KeyboardProfile.Classify("60% keyboard", 104) == 2 &&
            KeyboardProfile.Classify("Gaming Mouse", 68) == -1 &&
            KeyboardProfile.Classify("Full-size", 68) == 1 &&
            KeyboardProfile.Classify("Keyboard", 75) == 2 &&
            KeyboardProfile.Classify("Keyboard", 109) == 0, "generic USB counts and product description");
        var unknown = KeyboardProfile.Choose(new[] { -1, 0 }, false);
        Check(!unknown.Compact && KeyboardProfile.Choose(new[] { 0 }, true).Compact &&
            !KeyboardProfile.Choose(new[] { 1, 2 }, true).Compact &&
            KeyboardProfile.Choose(new[] { -1, 0, 2 }, false).Compact, "mixed devices and fallback");
        Check(HotkeyOptions.Label(Keys.Control | Keys.Shift | Keys.PageUp) == "Ctrl+Shift+PgUp" &&
            HotkeyOptions.Label(Keys.D1 | Keys.Alt) == "Alt+1", "friendly names");
        Check(!HotkeyOptions.Allowed(Keys.F12) && !HotkeyOptions.Allowed(Keys.ControlKey) &&
            !HotkeyOptions.Allowed(Keys.Control | Keys.Alt | Keys.Delete) && !HotkeyOptions.Allowed((Keys)(-1)) &&
            !HotkeyOptions.Allowed(Keys.Alt | Keys.F4), "reserved keys");
        var chord = Keys.Control | Keys.Shift | Keys.J;
        var message = new IntPtr(((int)Keys.J << 16) | 6);
        Check(HotkeyOptions.Mod(chord) == 6 && HotkeyOptions.Code(chord) == (uint)Keys.J &&
            HotkeyOptions.MatchesMessage(chord, message) && HotkeyOptions.MatchesMessage(chord, new IntPtr(message.ToInt32() | 0x4000)) &&
            !HotkeyOptions.MatchesMessage(Keys.J, message) &&
            !HotkeyOptions.MatchesMessage(Keys.Control | Keys.Shift | Keys.L, message), "exact modifiers and stale events");
        var path = Path.GetFullPath("qa/keyboard.json");
        var store = new HotkeyStore(path);
        var worker = new HotkeyStore(path);
        var custom = new HotkeyOptions { mode = 3, custom = compact.Select(k => (int)k).ToArray() };
        custom.custom[0] = (int)chord;
        Check(store.Save(custom, false) && worker.Reload() && worker.Value.Resolve(true)[0] == chord &&
            !worker.Reload(), "shared worker reload");
        Check(store.Save(automatic, true) && new HotkeyStore(path).Value.Resolve(false)[0] == chord,
            "basic session does not overwrite preferences");
        custom.custom[1] = (int)chord;
        Check(!store.Save(custom, false) && !new HotkeyOptions { mode = 3 }.Valid() &&
            !new HotkeyOptions { mode = 2, custom = new int[1] }.Valid(), "invalid and duplicate keys rejected");
        File.WriteAllText(path, "[{\"mode\":3,\"custom\":[1,2,3,4,5]}]");
        Check(new HotkeyStore(path).Value.mode == 0, "invalid file fallback");
        Console.WriteLine("PASS keyboard detection, forced layouts, validation, worker reload and session preferences");
    }

    // Exercise the actual editor controls on the existing isolated STA without sending system keystrokes.
    internal static void Editor()
    {
        var device = KeyboardProfile.Choose(new[] { 2 }, false);
        using (var dialog = new HotkeyDialog(new HotkeyOptions(), device, false, 1f))
        {
            var buttons = dialog.Controls.OfType<Button>().ToArray();
            var save = buttons.Single(b => b.Text == "保存");
            var modes = dialog.Controls.OfType<ComboBox>().Single();
            dialog.ShowInTaskbar = false;
            dialog.Opacity = 0;
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(-30000, -30000);
            dialog.Show();
            using (var picture = new Bitmap(dialog.Width, dialog.Height))
            {
                dialog.DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
                picture.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "keyboard.png"));
            }
            buttons[0].PerformClick();
            Check(dialog.CaptureKey(Keys.Escape) && save.Enabled && modes.SelectedIndex == 0, "cancel");
            dialog.BeginCapture(0);
            dialog.CaptureKey(Keys.ControlKey);
            dialog.CaptureKey(Keys.F12);
            Check(!save.Enabled, "unsupported key stays in capture");
            dialog.CaptureKey(Keys.Alt | Keys.J);
            Check(!save.Enabled && modes.SelectedIndex == 3, "duplicate blocks save");
            dialog.BeginCapture(1);
            dialog.CaptureKey(Keys.F8);
            Check(save.Enabled && buttons[1].Text == "F8", "swap and save");
            modes.SelectedIndex = 0;
            Check(buttons[1].Text == "Alt+J", "restore automatic");
            modes.SelectedIndex = 3;
            Check(buttons[1].Text == "F8", "restore saved custom draft");
            dialog.BeginCapture(2);
            dialog.CaptureKey(Keys.F8);
            modes.SelectedIndex = 1;
            Check(save.Enabled && buttons[2].Text == "PgDn", "discard invalid draft");
            save.PerformClick();
            Check(dialog.Result.Valid() && dialog.Result.mode == 1, "save clean preset");
        }
        using (var basic = new HotkeyDialog(new HotkeyOptions { mode = 1 }, device, true, 1f))
        {
            basic.BeginCapture(0);
            basic.CaptureKey(Keys.Control | Keys.End);
            Check(basic.Controls.OfType<Button>().Single(b => b.Text == "保存").Enabled,
                "unavailable overlay keys do not block a basic-mode binding");
        }
        Console.WriteLine("PASS hotkey editor, cancel, capture, duplicate, swap and reset");
    }
}
