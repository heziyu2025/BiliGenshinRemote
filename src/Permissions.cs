using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

// A higher game token is a reason to offer help, not proof that the hotkeys failed.
sealed class PermissionRecord
{
    public string id { get; set; }
    public int observed { get; set; }
    public int elevated { get; set; }
}

sealed class GameRun
{
    internal GameInfo Game;
    internal int Pid;
    internal bool? Elevated;
}

sealed class GamePermissions
{
    [DllImport("kernel32.dll")]
    static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("advapi32.dll")]
    static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll")]
    static extern bool GetTokenInformation(IntPtr token, int type, out int elevated, int size, out int returned);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);

    internal static bool? IsElevated(int pid)
    {
        var handle = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
        if (handle == IntPtr.Zero) return null;
        try
        {
            if (!OpenProcessToken(handle, 8, out var token)) return null; // TOKEN_QUERY
            try
            {
                if (GetTokenInformation(token, 20, out int value, sizeof(int), out int read) && read == sizeof(int))
                    return value != 0; // TokenElevation
                return null;
            }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(handle); }
    }

    internal static GameRun[] Scan()
    {
        var games = GameRegistry.All.ToDictionary(g => g.Badge);
        var runs = new List<GameRun>();
        foreach (var kv in SessionMixer.Games())
            if (games.TryGetValue(kv.Value, out var g))
                runs.Add(new GameRun { Game = g, Pid = kv.Key, Elevated = IsElevated(kv.Key) });
        return runs.ToArray();
    }

    readonly LocalFile file;
    readonly Dictionary<string, PermissionRecord> stats;
    HashSet<string> counted = new HashSet<string>(), alerted = new HashSet<string>();
    string lastState = "";
    internal GameRun[] Active = new GameRun[0], Pending = new GameRun[0];
    internal bool Dirty;
    internal bool SaveFailed;
    internal GamePermissions(string path)
    {
        file = new LocalFile(path);
        stats = file.Read<PermissionRecord>(s => s.id != null && s.observed >= s.elevated && s.elevated >= 0)
            .GroupBy(s => s.id).ToDictionary(g => g.Key, g => g.First());
    }
    static string Key(GameRun r) => r.Game.Id + "/" + r.Pid;
    internal static bool NeedsHelp(bool? elevated, string mode) => mode == "required" || (mode == "auto" && elevated == true);
    internal GameRun[] Observe(GameRun[] runs, bool enabled, bool granted)
    {
        var config = GameRegistry.Current;
        Active = runs.Where(r => config.Allowed.Contains(r.Game.Id)).OrderBy(r => r.Pid).ToArray();
        var ids = Active.Select(Key).ToArray();
        counted.IntersectWith(ids);
        alerted.IntersectWith(ids);
        bool save = false;
        foreach (var r in Active)
        {
            if (!r.Elevated.HasValue || !counted.Add(Key(r))) continue;
            if (!stats.TryGetValue(r.Game.Id, out var s)) stats[r.Game.Id] = s = new PermissionRecord { id = r.Game.Id };
            s.observed++;
            if (r.Elevated.Value) s.elevated++;
            save = true;
        }
        foreach (var id in stats.Keys.Except(config.Catalog.Select(g => g.Id)).ToList())
        {
            stats.Remove(id);
            save = true;
        }
        if (save)
        {
            try { file.Write(stats.Values.ToArray()); SaveFailed = false; }
            catch { SaveFailed = true; }
        }
        Pending = !enabled || granted ? new GameRun[0] :
            Active.Where(r => NeedsHelp(r.Elevated, config.Options.Mode(r.Game.Id))).ToArray();
        string state = string.Join(",", Active.Select(r => Key(r) + "=" + r.Elevated)) + "|" + string.Join(",", Pending.Select(Key));
        Dirty = save || lastState != state;
        lastState = state;
        return Pending.Where(r => alerted.Add(Key(r))).ToArray();
    }

    internal object Panel() => new {
        stats = stats.Values.Select(s => new { s.id, s.observed, s.elevated }).ToArray(),
        running = Active.Select(r => new { id = r.Game.Id, elevated = r.Elevated }).ToArray(),
        pending = Pending.Select(r => r.Game.Badge).Distinct().ToArray(),
        failed = SaveFailed
    };

    internal string Status(string id)
    {
        var games = Active.Where(r => r.Game.Id == id).ToArray();
        if (games.Length == 0) return "未运行";
        if (games.Any(g => g.Elevated == true)) return "管理员";
        return games.Any(g => !g.Elevated.HasValue) ? "未知" : "普通";
    }
}

// No keyboard focus or automatic elevation. The player can also grant access in the bookmark.
sealed class PermissionPrompt : Form
{
    readonly Timer timer = new Timer { Interval = 12000 };
    readonly Label title = new Label(), note = new Label();
    readonly Button grant = new Button(), later = new Button();
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; return p; }
    }
    internal PermissionPrompt(Action request)
    {
        Text = "原神攻略遥控器 · 热键权限提醒";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Color.FromArgb(36, 34, 39);
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        title.ForeColor = Color.FromArgb(255, 207, 100);
        title.AutoEllipsis = note.AutoEllipsis = true;
        note.ForeColor = Color.White;
        foreach (var button in new[] { grant, later })
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.Cursor = Cursors.Hand;
        }
        grant.BackColor = title.ForeColor;
        grant.ForeColor = Color.FromArgb(58, 38, 15);
        grant.Text = "申请权限";
        later.ForeColor = Color.Gainsboro;
        later.Text = "稍后";
        Controls.AddRange(new Control[] { title, note, grant, later });
        grant.Click += (s, e) => { Hide(); request(); };
        later.Click += (s, e) => Hide();
        timer.Tick += (s, e) => { timer.Stop(); Hide(); };
    }
    internal void Present(GameRun[] runs, float scale)
    {
        var area = SoundToast.Locate(runs[0].Pid).WorkingArea;
        scale = Math.Min(scale, area.Width / 465f);
        int U(int n) => (int)Math.Round(n * scale);
        Bounds = new Rectangle(area.Left + (area.Width - U(448)) / 2, area.Top + U(14), U(448), U(92));
        title.SetBounds(U(16), U(14), U(323), U(28));
        note.SetBounds(U(16), U(49), U(323), U(31));
        grant.SetBounds(U(343), U(12), U(90), U(36));
        later.SetBounds(U(343), U(50), U(90), U(30));
        title.Font = new Font("Microsoft YaHei UI", U(16), FontStyle.Bold, GraphicsUnit.Pixel);
        note.Font = new Font("Microsoft YaHei UI", U(12), GraphicsUnit.Pixel);
        grant.Font = new Font("Microsoft YaHei UI", U(14), FontStyle.Bold, GraphicsUnit.Pixel);
        later.Font = note.Font;
        string names = string.Join("、", runs.Select(r => r.Game.Badge).Distinct());
        title.Text = names + (runs.All(r => r.Elevated == true) ? " 正以管理员权限运行" : " · 游戏热键需要授权");
        note.Text = "遥控器热键若无响应，可单独授权热键进程。";
        timer.Stop();
        if (!Visible) Show();
        timer.Start();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}

partial class Remote
{
    GamePermissions permissions;
    PermissionPrompt permissionPrompt;
    bool scanning;
    GameRegistry.Snapshot observedOptions;
    async void ScanGamePermissions()
    {
        if (scanning || quitting || permissions == null || Worker) return;
        scanning = true;
        try
        {
            var profile = GameRegistry.Current;
            bool changed = observedOptions != profile;
            if (changed) Sync(true);
            var games = await Task.Run(GamePermissions.Scan);
            if (quitting || profile != GameRegistry.Current) return;
            observedOptions = profile;
            var fresh = permissions.Observe(games, enabledMenu.Checked, AdminKeys || requesting);
            AutoInstallAfterScan();
            if (permissions.Pending.Length == 0) permissionPrompt?.Hide();
            if (changed || permissions.Dirty) RefreshPlugin();
            if (fresh.Length == 0) return;
            if (permissionPrompt == null) permissionPrompt = new PermissionPrompt(StartKeys);
            permissionPrompt.Present(permissions.Pending, scale);
        }
        catch (Exception ex) { if (!quitting) Log("游戏权限检测 " + ex.GetType().Name); }
        finally { scanning = false; }
    }
}
