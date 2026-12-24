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
            Text = "支持的游戏 · " + NameText,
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
        rows.Columns.Add("游戏", U(184));
        rows.Columns.Add("进程名", U(239));
        rows.Columns.Add("状态", U(75));
        var footer = new Label
        {
            Bounds = R(20, 388, 525, 52), ForeColor = Art.Gray,
            Text = "切到游戏前台即可使用 End、Del 和 PgDn。打开影月月攻略后可自动降音。\r\n仅识别 Windows 客户端。不同区服进程名可能不同，悬停可看完整名称。"
        };
        view.Controls.AddRange(new Control[] { query, heading, prompt, refresh, rows, footer });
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
                rows.Items.Add(new ListViewItem(new[] { g.Name, g.Executables, found ? "已检测" : "—" })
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
