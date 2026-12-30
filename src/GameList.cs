using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Remote
{
    Form gameList;

    void ShowGames()
    {
        if (gameList != null && !gameList.IsDisposed)
        {
            gameList.Activate();
            return;
        }

        var view = gameList = new Form
        {
            Text = "游戏检测与权限 · " + NameText,
            Icon = Icon,
            BackColor = Color.White,
            Font = F(13),
            AutoScaleMode = AutoScaleMode.None,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(U(564), U(450)),
            KeyPreview = true
        };
        var heading = new Label { Bounds = R(20, 16, 520, 28), Font = F(17, true), ForeColor = Art.Ink };
        var prompt = new Label { Bounds = R(20, 57, 70, 25), Text = "搜索游戏", ForeColor = Art.Gray };
        var query = new TextBox { Bounds = R(96, 53, 335, 28), MaxLength = 100, AccessibleName = "游戏名称或进程名" };
        var refresh = new Button { Text = "刷新检测", Bounds = R(440, 49, 103, 31), FlatStyle = FlatStyle.Flat, BackColor = Art.Soft, ForeColor = Art.Pink };
        refresh.FlatAppearance.BorderSize = 0;
        var rows = new ListView
        {
            Bounds = R(20, 92, 524, 286), View = View.Details, FullRowSelect = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable, MultiSelect = false,
            BorderStyle = BorderStyle.None, ForeColor = Art.Ink, ShowItemToolTips = true,
            AccessibleName = "支持的 Windows 游戏"
        };
        rows.Columns.Add("游戏", U(169));
        rows.Columns.Add("进程名", U(229));
        rows.Columns.Add("运行权限", U(99));
        var footer = new Label
        {
            Bounds = R(20, 388, 382, 52), ForeColor = Art.Gray,
            Text = "仅列出已启用的游戏，F5 刷新检测。\r\n管理员权限可能影响热键，未知表示未能读取权限。"
        };
        view.Controls.AddRange(new Control[] { query, heading, prompt, refresh, rows, footer });
        var manage = new Button { Text = "管理游戏和 UP 主", Bounds = R(404, 389, 140, 34), FlatStyle = FlatStyle.Flat, BackColor = Art.Soft, ForeColor = Art.Pink };
        manage.FlatAppearance.BorderSize = 0;
        manage.Click += (s, e) => { view.Close(); OpenSupport(); };
        view.Controls.Add(manage);
        var running = new HashSet<string>();
        Action render = () =>
        {
            var games = GameRegistry.All.Where(g => g.MatchesSearch(query.Text.Trim()))
                .OrderByDescending(g => running.Contains(g.Badge)).ToArray();
            heading.Text = "支持的游戏  ·  " + GameRegistry.All.Length + " 款    /    " +
                (games.Length == 0 ? "没有匹配项" : "显示 " + games.Length + " 款，已检测到 " + games.Count(g => running.Contains(g.Badge)) + " 款");
            rows.BeginUpdate();
            rows.Items.Clear();
            foreach (var g in games)
            {
                bool found = running.Contains(g.Badge);
                rows.Items.Add(new ListViewItem(new[] { g.Name, g.Executables, found ? permissions?.Status(g.Id) ?? "已检测" : "—" })
                {
                    ForeColor = found ? Color.FromArgb(0, 120, 89) : Art.Ink,
                    BackColor = rows.Items.Count % 2 == 0 ? Color.White : Art.Paper,
                    ToolTipText = g.Name + " · " + g.Executables + (g.SharedName ? "（另核对窗口标题或路径）" : "")
                });
            }
            rows.EndUpdate();
        };
        Action detect = () =>
        {
            running = new HashSet<string>(SessionMixer.Games().Values);
            render();
        };
        query.TextChanged += (s, e) => render();
        refresh.Click += (s, e) => detect();
        view.Shown += (s, e) => { detect(); query.Focus(); };
        view.Activated += (s, e) => detect();
        view.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape)
                view.Close();
            else if (e.KeyCode == Keys.F5)
                detect();
        };
        view.FormClosed += (s, e) => gameList = null;
        view.Show();
    }
}
