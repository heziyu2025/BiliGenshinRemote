using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class HotkeyDialog : Form
{
    readonly ComboBox mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly Button[] slots = new Button[5];
    readonly Label note;
    readonly Button save;
    readonly KeyboardProfile device;
    readonly string help;
    readonly Color accent = Color.FromArgb(205, 47, 100);
    readonly Color ink = Color.FromArgb(39, 51, 75);
    Keys[] current;
    int[] manual;
    int recording = -1;
    internal HotkeyOptions Result { get; private set; }

    internal HotkeyDialog(HotkeyOptions initial, KeyboardProfile keyboard, bool basic, float dpi)
    {
        device = keyboard;
        manual = initial.custom;
        help = basic ? "仅本次生效。基础模式只使用前三项。" : "仅在游戏前台生效。请避开游戏常用键。";
        Text = "原神攻略遥控器 · 按键设置";
        StartPosition = FormStartPosition.CenterScreen;
        Shown += (sender, e) => Activate();
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        BackColor = Color.FromArgb(246, 248, 252);
        ForeColor = ink;
        KeyPreview = true;
        float s = Math.Min(dpi, Math.Max(0.8f, (Screen.FromPoint(Cursor.Position).WorkingArea.Height - 70) / 502f));
        int U(int n) => (int)Math.Round(n * s);
        ClientSize = new Size(U(448), U(502));
        Font = new Font("Microsoft YaHei UI", 14 * s, GraphicsUnit.Pixel);

        T Place<T>(T control, int x, int y, int w, int h) where T : Control
        {
            control.SetBounds(U(x), U(y), U(w), U(h));
            Controls.Add(control);
            return control;
        }
        Label Caption(string text, int y, int size, bool bold = false) =>
            Place(new Label { Text = text, Font = new Font(Font.FontFamily, size * s,
                bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel),
                TextAlign = ContentAlignment.MiddleLeft, ForeColor = bold ? ink : Color.FromArgb(75, 91, 116) },
                24, y, 400, 28);
        Button Make(string text, int x, int y, int w)
        {
            var b = Place(new Button { FlatStyle = FlatStyle.Flat, BackColor = Color.White,
                Text = text, Cursor = Cursors.Hand, UseMnemonic = false }, x, y, w, 37);
            b.FlatAppearance.BorderColor = Color.FromArgb(211, 219, 231);
            return b;
        }

        Caption("游戏快捷键", 18, 20, true).Width = U(188);
        mode.AccessibleName = "键盘方案";
        Place(mode, 237, 18, 187, 32);
        mode.Items.AddRange(HotkeyOptions.Modes);
        Caption(device.Reason, 51, 13);
        Caption("点击右侧按键，再按单键或 Ctrl、Alt、Shift 组合。", 82, 13);
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i, y = 121 + i * 48;
            var label = Caption(HotkeyOptions.Actions[i], y + 4, 14, true);
            label.Width = U(156);
            slots[i] = Make("", 187, y, 237);
            slots[i].Click += (sender, e) => BeginCapture(slot);
            if (basic && i >= 3) label.Enabled = slots[i].Enabled = false;
        }

        note = Caption("", 368, 13);
        note.Height = U(50);
        var reset = Make("恢复自动", 24, 441, 104);
        reset.Click += (sender, e) => { mode.SelectedIndex = 0; StopCapture(); };
        var cancel = Make("取消", 222, 441, 90);
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;
        save = Make("保存", 324, 441, 100);
        save.BackColor = accent;
        save.ForeColor = Color.White;
        save.FlatAppearance.BorderSize = 0;
        save.Click += (sender, e) =>
        {
            Result = new HotkeyOptions { mode = mode.SelectedIndex, custom = manual };
            DialogResult = DialogResult.OK;
        };
        mode.SelectedIndexChanged += (sender, e) =>
        {
            if (mode.SelectedIndex != 3 && manual != null && manual.Distinct().Count() != manual.Length)
                manual = initial.custom;
            if (mode.SelectedIndex == 3 && manual == null) manual = current.Select(k => (int)k).ToArray();
            current = new HotkeyOptions { mode = mode.SelectedIndex, custom = manual }.Resolve(device.Compact);
            StopCapture();
        };
        current = initial.Resolve(device.Compact);
        mode.SelectedIndex = initial.mode;
        Deactivate += (sender, e) => StopCapture();
    }

    internal void BeginCapture(int slot)
    {
        if (!slots[slot].Enabled) return;
        if (recording == slot) { StopCapture(); return; }
        StopCapture();
        recording = slot;
        slots[slot].BackColor = Color.FromArgb(255, 229, 239);
        slots[slot].Text = "请按键…";
        note.Text = "按 Esc 取消本次录入。";
        note.ForeColor = accent;
        save.Enabled = false;
    }

    void StopCapture()
    {
        recording = -1;
        int conflict = -1;
        for (int i = 0; i < slots.Length; i++)
        {
            string key = HotkeyOptions.Label(current[i]);
            slots[i].Text = key;
            slots[i].AccessibleName = HotkeyOptions.Actions[i] + "，" + key;
            bool duplicate = current.Count(k => k == current[i]) > 1;
            slots[i].BackColor = duplicate ? Color.FromArgb(255, 229, 239) : Color.White;
            if (duplicate) conflict = i;
        }
        save.Enabled = conflict < 0;
        note.ForeColor = conflict < 0 ? ink : accent;
        note.Text = conflict < 0 ? help : HotkeyOptions.Label(current[conflict]) + " 已重复，请修改标出的按键。";
    }

    internal bool CaptureKey(Keys chord)
    {
        if (recording < 0) return false;
        var key = chord & Keys.KeyCode;
        if (key == Keys.Escape) { StopCapture(); return true; }
        if (key == Keys.ControlKey || key == Keys.Menu || key == Keys.ShiftKey) return true;
        if (!HotkeyOptions.Allowed(chord))
        {
            note.Text = "该键不支持或由系统保留，请换一个键。";
            return true;
        }
        // Basic mode has no overlay editor. Swap a hidden conflicting shortcut for this session.
        if (!slots[3].Enabled)
        {
            int hidden = Array.IndexOf(current, chord, 3);
            if (hidden >= 3) current[hidden] = current[recording];
        }
        current[recording] = chord;
        manual = current.Select(k => (int)k).ToArray();
        mode.SelectedIndex = 3;
        StopCapture();
        return true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        CaptureKey(keyData) || base.ProcessCmdKey(ref msg, keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (CaptureKey(e.KeyData)) e.SuppressKeyPress = true;
        else base.OnKeyDown(e);
    }
}
