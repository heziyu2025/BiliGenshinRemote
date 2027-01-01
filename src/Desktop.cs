using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

static class Art
{
    public static readonly Color Pink = Color.FromArgb(199, 45, 98), Soft = Color.FromArgb(255, 238, 244), Ink = Color.FromArgb(29, 36, 51), Gray = Color.FromArgb(88, 98, 117), Line = Color.FromArgb(228, 232, 239), Paper = Color.FromArgb(245, 247, 250);
    public static void Box(Graphics g, Rectangle r, Color color, int radius)
    {
        if (r.Width < 1 || r.Height < 1)
            return;
        using (var b = new SolidBrush(color))
        {
            if (radius < 1 || r.Width < 4 || r.Height < 4)
            {
                g.FillRectangle(b, r);
                return;
            }

            float d = Math.Min(2 * radius, Math.Min(r.Width, r.Height));
            using (var path = new GraphicsPath())
            {
                for (int i = 0; i < 4; i++)
                    path.AddArc(i == 0 || i == 3 ? r.X : r.Right - d, i < 2 ? r.Y : r.Bottom - d, d, d, 180 + 90 * i, 90);
                path.CloseFigure();
                g.FillPath(b, path);
            }
        }
    }

    public static void Text(Graphics g, string text, Font font, Rectangle rect, Color color, bool center = false, bool right = false)
    {
        TextRenderer.DrawText(g, text ?? "", font, rect, color, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | (center ? TextFormatFlags.HorizontalCenter : right ? TextFormatFlags.Right : TextFormatFlags.Left));
    }

    public static void Glyph(Graphics g, string k, float cx, float cy, float size, Color c)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(cx - size / 2, cy - size / 2);
        g.ScaleTransform(size / 24f, size / 24f);
        using (var p = new Pen(c, 1.85f)
        {
            LineJoin = LineJoin.Round,
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        }

        )
        using (var b = new SolidBrush(c))
        {
            Action<float[]> lines = a =>
            {
                var pts = new PointF[a.Length / 2];
                for (int i = 0; i < pts.Length; i++)
                    pts[i] = new PointF(a[2 * i], a[2 * i + 1]);
                g.DrawLines(p, pts);
            };
            switch (k)
            {
                case "volume":
                    lines(new float[] { 3, 9, 7, 9, 12, 5, 12, 19, 7, 15, 3, 15, 3, 9 });
                    g.DrawArc(p, 12, 8, 6, 8, -52, 104);
                    g.DrawArc(p, 10, 5, 12, 14, -48, 96);
                    break;
                case "overlay":
                    g.DrawRectangle(p, 2, 4, 20, 16);
                    g.FillRectangle(b, 11, 11, 8, 6);
                    lines(new float[] { 5, 7, 9, 11, 9, 8 });
                    break;
                case "first":
                case "second":
                    g.DrawRectangle(p, 2, 4, 20, 13);
                    g.DrawLine(p, 8, 21, 16, 21);
                    g.DrawLine(p, 12, 17, 12, 21);
                    p.Width = 1.6f;
                    if (k == "first")
                        lines(new float[] { 10.7f, 8.5f, 12.3f, 7.2f, 12.3f, 13.8f });
                    else
                    {
                        g.DrawBezier(p, 10, 8.5f, 10, 5.8f, 14, 6.4f, 14, 8.8f);
                        g.DrawBezier(p, 14, 8.8f, 14, 10, 11, 11.6f, 10, 13.5f);
                        g.DrawLine(p, 10, 13.5f, 14, 13.5f);
                    }

                    break;
                case "search":
                    g.DrawEllipse(p, 3, 3, 14, 14);
                    g.DrawLine(p, 15.5f, 15.5f, 21, 21);
                    break;
                case "clear":
                    g.DrawLine(p, 6, 6, 18, 18);
                    g.DrawLine(p, 6, 18, 18, 6);
                    break;
                case "play":
                    g.FillPolygon(b, new[] { new Point(7, 4), new Point(20, 12), new Point(7, 20) });
                    break;
                case "pause":
                    g.FillRectangle(b, 6, 5, 4, 14);
                    g.FillRectangle(b, 14, 5, 4, 14);
                    break;
                case "toggle":
                    g.FillPolygon(b, new[] { new Point(3, 5), new Point(12, 12), new Point(3, 19) });
                    p.Width = 2.6f;
                    g.DrawLine(p, 15, 6, 15, 18);
                    g.DrawLine(p, 20, 6, 20, 18);
                    break;
                case "rewind":
                case "forward":
                    for (int x = 3; x < 20; x += 10)
                    {
                        int start = x + (k == "forward" ? 0 : 8), end = x + (k == "forward" ? 8 : 0);
                        g.FillPolygon(b, new[] { new Point(start, 5), new Point(end, 12), new Point(start, 19) });
                    }

                    break;
                case "more":
                    foreach (int x in new[]
                    {
                        4,
                        12,
                        20
                    }

                    )
                        g.FillEllipse(b, x - 1.7f, 10.3f, 3.4f, 3.4f);
                    break;
                case "edit":
                    lines(new float[] { 4, 16, 3, 21, 8, 20, 21, 7, 17, 3, 4, 16 });
                    g.DrawLine(p, 14, 6, 18, 10);
                    break;
                case "star":
                case "filled":
                    var a = new PointF[10];
                    for (int i = 0; i < a.Length; i++)
                    {
                        var rad = (i - 2.5) * Math.PI / 5;
                        float l = i % 2 == 0 ? 10 : 5.4f;
                        a[i] = new PointF(12 + l * (float)Math.Cos(rad), 12 + l * (float)Math.Sin(rad));
                    }

                    if (k == "filled")
                        g.FillPolygon(b, a);
                    g.DrawPolygon(p, a);
                    break;
                case "back":
                    lines(new float[] { 14, 5, 7, 12, 14, 19 });
                    break;
                case "right":
                    lines(new float[] { 9, 6, 15, 12, 9, 18 });
                    break;
                case "options":
                    g.DrawLine(p, 2, 7, 6, 7);
                    g.DrawLine(p, 11, 7, 22, 7);
                    g.DrawLine(p, 2, 17, 13, 17);
                    g.DrawLine(p, 18, 17, 22, 17);
                    g.DrawEllipse(p, 6, 4.5f, 5, 5);
                    g.DrawEllipse(p, 13, 14.5f, 5, 5);
                    break;
                case "save":
                case "bookmark":
                    lines(new float[] { 5, 3, 19, 3, 19, 21, 12, 16.7f, 5, 21, 5, 3 });
                    if (k == "save")
                    {
                        g.DrawLine(p, 9, 10, 15, 10);
                        g.DrawLine(p, 12, 7, 12, 13);
                    }

                    break;
                case "tray":
                    lines(new float[] { 3, 14, 3, 20, 21, 20, 21, 14 });
                    g.DrawLine(p, 12, 3, 12, 15);
                    lines(new float[] { 7, 10, 12, 15, 17, 10 });
                    break;
                case "check":
                    lines(new float[] { 4, 12, 9, 17, 20, 6 });
                    break;
                case "finish":
                    g.DrawEllipse(p, 3, 3, 18, 18);
                    lines(new float[] { 8, 12, 11, 15, 16, 9 });
                    break;
                case "archive":
                    g.DrawRectangle(p, 3, 4, 18, 4);
                    lines(new float[] { 5, 8, 5, 20, 19, 20, 19, 8 });
                    g.DrawLine(p, 9, 12, 15, 12);
                    break;
                case "restore":
                    g.DrawArc(p, 4, 4, 16, 16, 196, 304);
                    lines(new float[] { 4, 5, 4, 10, 9, 10 });
                    lines(new float[] { 12, 8, 12, 12, 15, 14 });
                    break;
                case "link":
                    g.DrawLine(p, 8, 16, 16, 8);
                    g.DrawArc(p, 2, 11, 11, 11, 0, 270);
                    g.DrawArc(p, 11, 2, 11, 11, 180, 270);
                    break;
                case "connected":
                    g.FillEllipse(b, 6, 6, 12, 12);
                    break;
                case "repeat":
                    g.DrawArc(p, 4, 4, 16, 16, 196, 304);
                    lines(new float[] { 4, 4, 4, 10, 10, 10 });
                    break;
            }
        }

        g.Restore(state);
    }
}

sealed class IconButton : Button
{
    public string Symbol;
    public float ScaleFactor;
    public bool Checked, Quiet;
    bool hovered, pressed;
    public IconButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    static extern bool SystemParametersInfo(int action, int param, out int enabled, int flags);
    static bool UseAnimation()
    {
        int enabled;
        return !SystemInformation.HighContrast && SystemParametersInfo(0x1042, 0, out enabled, 0) && enabled != 0;
    }

    Timer fade;
    float strength, from, to;
    int since;
    void Transition()
    {
        from = strength;
        to = hovered ? 1 : 0;
        since = Environment.TickCount;
        if (!UseAnimation())
        {
            fade?.Stop();
            strength = to;
            Invalidate();
            return;
        }

        if (fade == null)
        {
            fade = new Timer
            {
                Interval = 16
            };
            fade.Tick += (s, e) =>
            {
                float t = Math.Min(1, unchecked((uint)(Environment.TickCount - since)) / 115f);
                strength = from + (to - from) * (1 - (1 - t) * (1 - t));
                if (t >= 1)
                    fade.Stop();
                Invalidate();
            };
        }

        fade.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            fade?.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hovered = true;
        Transition();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovered = pressed = false;
        Transition();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        pressed = true;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        pressed = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent.BackColor);
        float s = ScaleFactor;
        var fill = Checked ? Art.Soft : BackColor;
        var color = Checked ? Art.Pink : ForeColor;
        if (!Enabled)
        {
            fill = Art.Paper;
            color = Color.FromArgb(163, 169, 179);
        }
        else if (pressed)
            fill = ControlPaint.Dark(fill, .12f);
        else if (strength > 0)
        {
            var over = Quiet || fill == Color.White ? Art.Paper : Color.FromArgb((int)(fill.R * .94), (int)(fill.G * .94), (int)(fill.B * .94));
            fill = Color.FromArgb((int)(fill.R + (over.R - fill.R) * strength), (int)(fill.G + (over.G - fill.G) * strength), (int)(fill.B + (over.B - fill.B) * strength));
        }

        Art.Box(g, ClientRectangle, fill, (int)(s * 9));
        if (ShowFocusCues && Focused)
            ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4), color, fill);
        bool hasIcon = !String.IsNullOrEmpty(Symbol);
        float size = Symbol == "connected" ? 14 * s : Symbol == "clear" ? 16 * s : Text.Length > 0 ? 19 * s : 21 * s;
        float tw = Text.Length == 0 ? 0 : TextRenderer.MeasureText(g, Text, Font, new Size(999, 999), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        float start = (Width - tw - (hasIcon ? size + (tw > 0 ? 7 * s : 0) : 0)) / 2;
        if (hasIcon)
            Art.Glyph(g, Symbol, start + size / 2, Height / 2f, size, color);
        if (tw > 0)
            Art.Text(g, Text, Font, new Rectangle((int)(start + (hasIcon ? size + 7 * s : 0)), 0, (int)tw + 3, Height), color);
    }
}

sealed class GuideList : ListBox
{
}

sealed class Pick
{
    public Book Book;
    public Entry Page;
    public string Key;
    public int Total, Hits;
    public bool IsSeries => Total > 0;
    public string CountText => Total == Hits ? "已收录 " + Total + " 集" : "匹配 " + Hits + " / " + Total + " 集";

    public override string ToString() => (IsSeries ? Book.seriesTitle + " " + CountText + " " + Book.episodeTitle : Book.name) + " P" + Page.p + " " + Page.part;
    public static List<Pick> Overview(List<Pick> matches, Book[] books)
    {
        var totals = books.Where(b => b.seriesKey != "").GroupBy(b => b.seriesKey).ToDictionary(g => g.Key, g => g.Count());
        // Preserve first occurrence so playing a series resumes the most recent matching episode.
        return matches.GroupBy(v => v.Book.seriesKey != "" ? v.Book.seriesKey : v.Key).Select(g =>
        {
            var first = g.First();
            if (first.Book.seriesKey == "")
                return first;
            return new Pick
            {
                Key = g.Key,
                Book = first.Book,
                Page = first.Page,
                Total = totals[g.Key],
                Hits = g.Count()
            };
        }).ToList();
    }
}

partial class Remote
{
    readonly ToolTip tips = new ToolTip
    {
        InitialDelay = 350,
        ReshowDelay = 90,
        AutoPopDelay = 8000,
        ShowAlways = true
    };
    readonly GuideList records = new GuideList();
    readonly Label sectionTitle = new Label(), emptyText = new Label(), filterDesc = new Label();
    readonly ContextMenuStrip filtersMenu = new ContextMenuStrip(), itemMenu = new ContextMenuStrip();
    readonly Dictionary<string, string> criteria = new Dictionary<string, string>();
    readonly Dictionary<string, Func<Book, string>> selectors = new Dictionary<string, Func<Book, string>>
    {
        {
            "游戏",
            b => b.game
        },
        {
            "类型",
            b => b.kind
        },
        {
            "版本",
            b => b.version
        },
        {
            "分组",
            b => String.IsNullOrEmpty(b.folder) ? "未分组" : b.folder
        }
    };
    string detail = "", priorSearch = "", videoTitle = "", lastTip = "";
    string series = "", seriesQuery = "";
    int seriesScroll;
    bool completedView, priorStar;
    string priorQuery = "";
    int priorTop, completionTick;
    Dictionary<string, string> priorCriteria;
    IconButton completedButton, undoButton;
    IconButton favOnly, filterButton, backButton, clearButton, moreButton, saveButton, screenTwo, resetFilter;
    Book[] shownBooks;
    List<Pick> items = new List<Pick>();
    Font rowTitle, rowDetail, rowSmall;
    int hoveredIndex = -1;
    bool suppress;
    public static readonly string defaultHint = "双击续播   ·   点击选集切换分 P   ·   右键管理";
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
    static extern IntPtr Cue(IntPtr h, int msg, IntPtr show, string cue);
    IconButton ActionIcon(string symbol, string text, string help, int x, int y, int w, int height, Action click, Color? bg = null, Color? fg = null, bool bold = false, int px = 13)
    {
        var b = new IconButton
        {
            Symbol = symbol,
            ScaleFactor = scale,
            Bounds = R(x, y, w, height),
            BackColor = bg ?? Color.White,
            ForeColor = fg ?? Art.Ink,
            Text = text,
            Font = F(px, bold),
            AccessibleName = help,
            Quiet = !bg.HasValue,
            Cursor = Cursors.Hand
        };
        b.Click += (s, e) => click();
        tips.SetToolTip(b, help);
        Controls.Add(b);
        return b;
    }

    // Keep the search box, at least one complete row and the hotkey status on small laptop displays.
    internal static int FitPanel(Size work, int frameHeight, ref float dpi)
    {
        int usable = Math.Max(1, work.Height - frameHeight - 16);
        dpi = Math.Min(dpi, Math.Max(.7f, Math.Min((work.Width - 36) / 608f, usable / 470f)));
        return Math.Max(470, Math.Min(612, (int)Math.Floor(usable / dpi)));
    }

    void MakePanel()
    {
        BackColor = Color.White;
        DoubleBuffered = true;
        var workspace = Screen.PrimaryScreen.WorkingArea.Size;
        int height = FitPanel(workspace, SystemInformation.CaptionHeight + 2 * SystemInformation.FrameBorderSize.Height + 8, ref scale);
        int trim = 612 - height;
        ClientSize = new Size(U(608), U(height));
        rowTitle = F(14, true);
        rowDetail = F(12);
        rowSmall = F(11);
        var logo = new PictureBox
        {
            Image = Icon.ToBitmap(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Bounds = R(22, 16, 30, 30)
        };
        Controls.Add(logo);
        Caption(new Label(), NameText, 58, 12, 135, 37, 17, Art.Ink, true);
        connect = ActionIcon("link", "连接 B 站", "连接 B 站客户端", 196, 15, 111, 32, AttachClient, Art.Paper, Art.Gray, false, 12);
        SetupVolumeButton();
        screenOne = ActionIcon("first", "", "1 号屏 · 恢复普通窗口", 410, 12, 38, 38, () => Command("main"));
        screenTwo = ActionIcon("second", "", "2 号屏 · 最大化播放窗口，保留界面", 451, 12, 38, 38, () => Command("second"));
        overlayButton = ActionIcon("overlay", "小窗", "设置单屏游戏小窗", 411, 15, 80, 32, () =>
        {
            FillOverlayChoices(overlayChoices.Items);
            overlayChoices.Show(overlayButton, new Point(0, overlayButton.Height));
        }, Art.Paper, Art.Gray, true, 11);
        ActionIcon("tray", "", "收起到托盘", 507, 12, 38, 38, Hide);
        moreButton = ActionIcon("more", "", "更多设置与退出", 548, 12, 38, 38, () => menu.Show(moreButton, new Point(0, moreButton.Height)));
        Caption(player, "正在查找播放窗口…", 22, 72, 505, 27, 15, Art.Ink, true);
        Caption(guideInfo, "正在连接 B 站…", 22, 102, 535, 23, 12, Art.Gray);
        saveButton = ActionIcon("save", "", "保存定位点，继续播放后仍能回到这里", 548, 76, 38, 38, () => Command("save"), Art.Soft, Art.Pink);
        saveButton.Enabled = false;
        keyButtons[1] = ActionIcon("rewind", keyNames[1], "回退  ·  " + keyNames[1], 22, 137, 180, 43, () => Dispatch(-1, false), Art.Paper, Art.Ink, true, 14);
        keyButtons[0] = ActionIcon("toggle", keyNames[0], "暂停或继续  ·  " + keyNames[0], 212, 137, 184, 43, () => Dispatch(0, false), Art.Pink, Color.White, true, 14);
        keyButtons[2] = ActionIcon("forward", keyNames[2], "快进  ·  " + keyNames[2], 406, 137, 180, 43, () => Dispatch(1, false), Art.Paper, Art.Ink, true, 14);
        backButton = ActionIcon("back", "", "返回攻略列表", 12, 199, 34, 34, BackToList);
        backButton.Visible = false;
        Caption(sectionTitle, "攻略视频", 22, 198, 435, 33, 16, Art.Ink, true);
        completedButton = ActionIcon("archive", "已完成", "查看已完成的攻略", 393, 199, 104, 32, CompletionAction, Art.Paper, Art.Gray, false, 12);
        favOnly = ActionIcon("star", "", "只看收藏", 506, 197, 36, 36, () =>
        {
            favOnly.Checked = !favOnly.Checked;
            favOnly.Symbol = favOnly.Checked ? "filled" : "star";
            favOnly.Invalidate();
            RenderRows(true);
        });
        filterButton = ActionIcon("options", "", "按游戏、类型、版本或分组筛选", 550, 197, 36, 36, ShowFilters);
        Caption(filterDesc, "", 22, 278, 458, 24, 12, Art.Gray);
        resetFilter = ActionIcon("clear", "重置", "清空搜索及筛选", 508, 275, 78, 29, ResetFilter, null, Art.Pink, false, 12);
        resetFilter.Visible = false;
        search.Font = F(13);
        search.BorderStyle = BorderStyle.None;
        search.Bounds = R(59, 245, 478, 25);
        search.BackColor = Art.Paper;
        search.ForeColor = Art.Ink;
        search.MaxLength = 80;
        search.AccessibleName = "搜索攻略、分 P 和收集编号";
        search.TextChanged += (s, e) =>
        {
            clearButton.Visible = search.Text.Length > 0;
            if (!suppress)
                RenderRows(true);
        };
        search.GotFocus += (s, e) => Invalidate(R(20, 235, 568, 42));
        search.LostFocus += (s, e) => Invalidate(R(20, 235, 568, 42));
        search.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                ResumeSelected();
                e.SuppressKeyPress = true;
            }

            if (e.KeyCode == Keys.Down && items.Count > 0)
            {
                records.Focus();
                if (records.SelectedIndex < 0)
                    records.SelectedIndex = 0;
                e.SuppressKeyPress = true;
            }
        };
        clearButton = ActionIcon("clear", "", "清除搜索", 550, 240, 29, 29, () =>
        {
            search.Clear();
            search.Focus();
        }, Art.Paper, Art.Gray);
        clearButton.Visible = false;
        Controls.Add(search);
        search.HandleCreated += (s, e) => Cue(search.Handle, 0x1501, (IntPtr)1, "搜索攻略、地区、P3、#12 或神瞳10");
        records.Bounds = R(16, 305, 576, 231 - trim);
        records.IntegralHeight = false;
        records.BorderStyle = BorderStyle.None;
        records.DrawMode = DrawMode.OwnerDrawFixed;
        records.ItemHeight = U(76);
        records.AccessibleName = "攻略与分 P";
        records.Font = rowDetail;
        records.DrawItem += PaintRow;
        records.MouseMove += HoverRow;
        records.MouseLeave += (s, e) =>
        {
            if (hoveredIndex >= 0)
            {
                hoveredIndex = -1;
                records.Invalidate();
            }
        };
        records.MouseUp += RowClicked;
        records.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                ResumeSelected();
                e.Handled = true;
            }

            if (e.KeyCode == Keys.Right && detail == "")
            {
                OpenRoutes(Selected());
                e.Handled = true;
            }

            if (e.KeyCode == Keys.Left && (detail != "" || series != "" || completedView))
            {
                BackToList();
                e.Handled = true;
            }

            if (e.KeyCode == Keys.F2 && Selected() != null)
            {
                if (Selected().IsSeries)
                    OpenRoutes(Selected());
                else
                    EditBook(Selected().Book);
                e.Handled = true;
            }

            if (e.KeyCode == Keys.Apps && Selected() != null)
                ShowItemMenu(Selected(), new Point(U(180), U(34)));
        };
        Controls.Add(records);
        Caption(emptyText, "播放已启用 UP 主的视频后，攻略会自动出现在这里。", 24, Math.Max(305, 368 - trim / 2), 560, 74, 14, Art.Gray);
        emptyText.TextAlign = ContentAlignment.MiddleCenter;
        emptyText.BringToFront();
        Caption(hint, defaultHint, 22, 538 - trim, 477, 28, 12, Art.Gray);
        undoButton = ActionIcon("restore", "撤销", "撤销上一次完成或恢复操作", 508, 538 - trim, 78, 27, UndoCompletion, Art.Soft, Art.Pink, false, 12);
        undoButton.Visible = false;
        Caption(status, "", 22, 574 - trim, 415, 28, 12, Art.Gray);
        Caption(perm, "", 425, 574 - trim, 162, 28, 12, Art.Pink, true);
        perm.TextAlign = ContentAlignment.MiddleRight;
        perm.Cursor = Admin ? Cursors.Default : Cursors.Hand;
        perm.Click += (s, e) =>
        {
            if (!KeysAvailable)
                StartKeys();
        };
        tips.SetToolTip(perm, Admin ? "遥控器已使用管理员权限，无需再次申请。" : "普通热键没有响应时，可在托盘申请权限。");
        status.Cursor = Cursors.Hand;
        status.Click += (s, e) => ShowGames();
        tips.SetToolTip(status, "点击查看已启用的游戏和运行权限。切出游戏即释放快捷键。");
        KeyPreview = true;
        KeyDown += (s, e) =>
        {
            if (e.Control && e.KeyCode == Keys.F)
            {
                search.Focus();
                search.SelectAll();
                e.SuppressKeyPress = true;
            }

            if (e.Control && e.KeyCode == Keys.Z && !search.Focused && undoButton.Visible)
            {
                UndoCompletion();
                e.SuppressKeyPress = true;
            }

            if (e.KeyCode == Keys.Escape)
            {
                if (search.Text != "")
                    search.Clear();
                else if (detail != "" || series != "" || completedView)
                    BackToList();
                else
                    Hide();
                e.SuppressKeyPress = true;
            }
        };
        Paint += (s, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Art.Line, Math.Max(1, scale)))
            {
                g.DrawLine(pen, U(22), U(61), U(586), U(61));
                g.DrawLine(pen, U(498), U(21), U(498), U(41));
                g.DrawLine(pen, U(22), U(568 - trim), U(586), U(568 - trim));
            }

            Art.Box(g, R(22, 236, 564, 37), search.Focused ? Color.FromArgb(250, 144, 174) : Art.Paper, U(9));
            Art.Box(g, R(23, 237, 562, 35), Art.Paper, U(8));
            Art.Glyph(g, "search", U(41), U(254), U(17), Art.Gray);
        };
    }

    Pick Selected() => items.Count == 0 ? null : items[Math.Max(0, Math.Min(records.SelectedIndex, items.Count - 1))];
    void SetCompleted(string key, bool done)
    {
        int now = Environment.TickCount;
        if (String.IsNullOrEmpty(key) || completionTick != 0 && unchecked((uint)(now - completionTick)) < 330)
            return;
        completionTick = now;
        Command(done ? "complete" : "restore", key);
    }

    void UndoCompletion()
    {
        var undo = guide?.Undo;
        if (undo != null && undo.Active)
        {
            undoButton.Visible = false;
            Command("undoCompletion", undo.Token);
        }
    }

    void CompletionAction()
    {
        if (detail != "" || series != "")
        {
            SetCompleted(detail != "" ? detail : series, !completedView);
            return;
        }

        if (completedView)
        {
            BackToList();
            return;
        }

        priorQuery = search.Text;
        priorStar = favOnly.Checked;
        priorCriteria = new Dictionary<string, string>(criteria);
        priorTop = records.TopIndex;
        completedView = true;
        ResetFilter();
        if (items.Count > 0)
            records.TopIndex = 0;
    }

    string CompletionLabel(Pick v)
    {
        string name = v.IsSeries ? "本栏 " + v.Total + " 集" : v.Book.pages.Length > 1 ? "整份攻略" : "攻略";
        return v.Book.completed ? "恢复" + name + "到常用列表" : "标记完成并归档" + name;
    }

    void ChangeCompletion(Pick v)
    {
        if (v == null || v.IsSeries && v.Total != v.Hits)
            return;
        SetCompleted(v.IsSeries ? v.Key : v.Book.bv, !v.Book.completed);
    }

    void ResumeSelected()
    {
        var v = Selected();
        if (v == null)
            Say("暂时没有匹配的攻略");
        else
            Command("resume", v.Page.Id);
    }

    void OpenRoutes(Pick v)
    {
        if (v == null)
            return;
        if (v.IsSeries)
        {
            series = v.Key;
            seriesQuery = search.Text;
            seriesScroll = records.TopIndex;
            suppress = true;
            search.Clear();
            suppress = false;
            RenderRows(true);
            records.SelectedIndex = items.FindIndex(x => x.Book.bv == v.Book.bv);
            if (v.Total == v.Hits && items.Count > 0)
                records.TopIndex = 0;
            records.Focus();
            return;
        }

        detail = v.Book.bv;
        priorSearch = search.Text;
        suppress = true;
        search.Clear();
        suppress = false;
        RenderRows(true);
        records.SelectedIndex = items.FindIndex(x => x.Page.cid == v.Page.cid);
        records.Focus();
    }

    void BackToList()
    {
        if (detail == "" && series == "" && completedView)
        {
            completedView = false;
            suppress = true;
            search.Text = priorQuery;
            suppress = false;
            favOnly.Checked = priorStar;
            favOnly.Symbol = priorStar ? "filled" : "star";
            favOnly.Invalidate();
            criteria.Clear();
            if (priorCriteria != null)
                foreach (var x in priorCriteria)
                    criteria[x.Key] = x.Value;
            RenderRows(true);
            if (items.Count > 0)
                records.TopIndex = Math.Max(0, Math.Min(priorTop, items.Count - 1));
            records.Focus();
            return;
        }

        if (detail == "" && series != "")
        {
            var prior = series;
            series = "";
            suppress = true;
            search.Text = seriesQuery;
            suppress = false;
            RenderRows(true);
            records.SelectedIndex = items.FindIndex(x => x.Key == prior);
            if (items.Count > 0)
                records.TopIndex = Math.Max(0, Math.Min(seriesScroll, items.Count - 1));
            records.Focus();
            return;
        }

        var old = detail;
        detail = "";
        suppress = true;
        search.Text = priorSearch;
        suppress = false;
        RenderRows(true);
        records.SelectedIndex = items.FindIndex(v => v.Book.bv == old);
        records.Focus();
    }

    void ResetFilter()
    {
        criteria.Clear();
        favOnly.Checked = false;
        favOnly.Symbol = "star";
        favOnly.Invalidate();
        suppress = true;
        search.Clear();
        suppress = false;
        RenderRows(true);
    }

    bool HasFilter(Book b, string key, string value) => key == "类型" ? b.kinds.Contains(value) : selectors[key](b) == value;
    void ShowFilters()
    {
        filtersMenu.Items.Clear();
        var books = (guide?.Books ?? new Book[0]).Where(b => b.completed == completedView).ToArray();
        foreach (var pair in selectors)
        {
            string key = pair.Key;
            var fn = pair.Value;
            var values = books.SelectMany(b => key == "类型" ? b.kinds : new[] { fn(b) }).Where(x => !String.IsNullOrEmpty(x)).Distinct().OrderBy(x => x).ToList();
            if (key == "版本")
                values.Reverse();
            string current;
            criteria.TryGetValue(key, out current);
            var group = new ToolStripMenuItem(key + (current == null ? "" : " · " + current.Replace("&", "&&")));
            values.Insert(0, "");
            foreach (var value in values)
            {
                string v = value;
                var mi = new ToolStripMenuItem(v == "" ? "全部" : v.Replace("&", "&&"))
                {
                    Checked = (current ?? "") == v
                };
                mi.Click += (s, e) =>
                {
                    if (v == "")
                        criteria.Remove(key);
                    else
                        criteria[key] = v;
                    RenderRows(true);
                };
                group.DropDownItems.Add(mi);
            }

            filtersMenu.Items.Add(group);
        }

        filtersMenu.Items.Add(new ToolStripSeparator());
        filtersMenu.Items.Add("重置筛选", null, (s, e) => ResetFilter());
        filtersMenu.Show(filterButton, new Point(0, filterButton.Height));
    }

    void ShowItemMenu(Pick item, Point where)
    {
        var r = item.Page;
        var b = item.Book;
        itemMenu.Items.Clear();
        itemMenu.Items.Add(r.Watched ? "继续播放  " + Entry.Clock(r.sec) : "播放", null, (s, e) => Command("resume", r.Id));
        if (r.anchor != null)
            itemMenu.Items.Add((r.pinned ? "定位点  " : "上次位置  ") + Entry.Clock(r.anchor.Value), null, (s, e) => Command("anchor", r.Id));
        if (r.sec > 2)
            itemMenu.Items.Add("从头播放", null, (s, e) => Command("begin", r.Id));
        if (detail == "")
            itemMenu.Items.Add(item.IsSeries ? "查看本版本全部章节" : "查看分 P", null, (s, e) => OpenRoutes(item));
        if (!item.IsSeries || item.Total == item.Hits)
            itemMenu.Items.Add(CompletionLabel(item), null, (s, e) => ChangeCompletion(item));
        if (item.IsSeries)
        {
            itemMenu.Show(records, where);
            return;
        }

        itemMenu.Items.Add(new ToolStripSeparator());
        itemMenu.Items.Add(b.fav ? "取消收藏" : "收藏", null, (s, e) => Command("star", b.bv));
        itemMenu.Items.Add("重命名和分组…", null, (s, e) => EditBook(b));
        itemMenu.Show(records, where);
    }

    void RefreshGuide()
    {
        var incoming = guide.Notice;
        if (!String.IsNullOrEmpty(incoming))
        {
            guide.Notice = "";
            if (Visible || !incoming.StartsWith("已"))
                Say(incoming);
        }

        if (!Visible)
            return;
        undoButton.Visible = guide.Undo?.Active == true;
        perm.Text = requesting ? "等待管理员授权" : !KeysAvailable ? "仅面板模式" : AdminKeys ? "管理员热键已就绪" : "普通权限热键";
        perm.ForeColor = KeysAvailable ? Color.FromArgb(17, 118, 100) : Art.Pink;
        bool online = guide.Online;
        if (connect.Symbol != (online ? "connected" : "link"))
        {
            connect.Symbol = online ? "connected" : "link";
            connect.Text = online ? "B 站已连接" : "连接 B 站";
            connect.BackColor = online ? Color.FromArgb(231, 247, 241) : Art.Paper;
            connect.ForeColor = online ? Color.FromArgb(13, 116, 92) : Art.Gray;
            connect.Invalidate();
        }

        var current = guide.Current;
        var currentBook = current != null ? guide.Books.FirstOrDefault(b => b.bv == current.bv) : null;
        string head = currentBook?.OverviewTitle(currentBook.Last) ?? (videoTitle != "" ? videoTitle : "请在 B 站客户端打开视频");
        if (player.Text != head)
        {
            player.Text = head;
            tips.SetToolTip(player, current?.title ?? head);
        }

        string caption = current == null ? guide.Status : (currentBook?.completed == true ? "已完成   ·   " : "") + "P" + current.p + "   " + current.Progress + "   ·   " + (currentBook?.OverviewDetail(currentBook.Last) ?? current.part);
        if (guide.Status.Contains("失败") || guide.Status.Contains("无法"))
            caption = guide.Status;
        guideInfo.Text = caption;
        saveButton.Enabled = online && current != null;
        RenderRows(false);
    }

    void RenderRows(bool force)
    {
        if (guide == null)
            return;
        var all = guide.Books;
        if (shownBooks == all && !force)
            return;
        shownBooks = all;
        var books = all.Where(b => b.completed == completedView).ToArray();
        if (detail != "" && !books.Any(b => b.bv == detail))
        {
            detail = "";
            suppress = true;
            search.Text = priorSearch;
            suppress = false;
        }

        if (series != "" && !books.Any(b => b.seriesKey == series))
        {
            series = "";
            suppress = true;
            search.Text = seriesQuery;
            suppress = false;
        }

        foreach (string name in criteria.Keys.ToArray())
            if (!books.Any(b => HasFilter(b, name, criteria[name])))
                criteria.Remove(name);
        string selectedType;
        criteria.TryGetValue("类型", out selectedType);
        var group = books.FirstOrDefault(b => b.bv == detail);
        bool sub = group != null;
        if (!sub)
            detail = "";
        var seriesBook = series == "" ? null : books.FirstOrDefault(b => b.seriesKey == series);
        if (seriesBook == null)
            series = "";
        bool inSeries = seriesBook != null;
        var words = RouteLabel.Terms(search.Text);
        var fresh = new List<Pick>();
        foreach (var b in books)
        {
            if (sub)
            {
                if (b == group)
                    foreach (var p in b.Matches(words))
                        fresh.Add(new Pick { Book = b, Page = p, Key = p.Id });
                continue;
            }

            if (inSeries ? b.seriesKey != series : (favOnly.Checked && !b.fav || criteria.Any(kv => !HasFilter(b, kv.Key, kv.Value))))
                continue;
            var routes = b.Matches(words, inSeries ? "" : selectedType);
            if (routes.Length == 0)
                continue;
            var r = routes.FirstOrDefault(p => p.cid == b.latest) ?? routes.FirstOrDefault(p => p.Watched) ?? routes[0];
            fresh.Add(new Pick { Book = b, Page = r, Key = b.bv });
        }

        bool byVersion = !sub && !inSeries && selectedType == Quest.Map;
        if (!sub)
        {
            if (inSeries)
                fresh = fresh.OrderBy(x => x.Book.chapterOrder).ThenBy(x => x.Book.partOrder).ToList();
            else
            {
                if (completedView)
                    fresh = fresh.OrderByDescending(x => x.Book.completedAt).ToList();
                fresh = Pick.Overview(fresh, books);
            }

            if (byVersion)
                fresh = fresh.OrderByDescending(x => x.Book.versionOrder).ToList();
        }

        backButton.Visible = sub || inSeries || completedView;
        favOnly.Visible = filterButton.Visible = !sub && !inSeries;
        sectionTitle.Bounds = sub || inSeries ? R(47, 198, 423, 33) : completedView ? R(47, 198, 437, 33) : R(22, 198, 363, 33);
        sectionTitle.Text = sub ? group.name : inSeries ? seriesBook.seriesTitle : completedView ? "已完成" : "攻略视频";
        bool inside = sub || inSeries;
        completedButton.Visible = inside ? sub || words.Length == 0 : !completedView;
        int done = all.Count(b => b.completed);
        var label = inside ? (sub ? (completedView ? "恢复攻略" : "标记完成") : (completedView ? "整栏恢复" : "整栏完成")) : "已完成" + (done == 0 ? "" : "  " + done);
        var symbol = inside ? (completedView ? "restore" : "finish") : "archive";
        var help = inside ? (completedView ? "恢复到常用列表" : "标记完成并归档，保留观看进度") : "查看已完成的攻略";
        completedButton.Bounds = inside ? R(482, 199, 104, 32) : R(393, 199, 104, 32);
        if (completedButton.Text != label || completedButton.Symbol != symbol)
        {
            completedButton.Text = label;
            completedButton.Symbol = symbol;
            completedButton.AccessibleName = help;
            tips.SetToolTip(completedButton, help);
            completedButton.Invalidate();
        }

        filterButton.Checked = criteria.Count > 0;
        if (force)
            filterButton.Invalidate();
        resetFilter.Visible = !sub && !inSeries && (favOnly.Checked || criteria.Count > 0 || words.Length > 0);
        string tags = String.Join("  ·  ", criteria.Values);
        filterDesc.Text = sub ? (words.Length > 0 ? "匹配 " + fresh.Count + " 个分 P" : group.indexed ? "已记录 " + group.count + " / " + group.pages.Length + " 个分 P" : "已记录 " + group.count + " 个分 P，播放时可补全选集") : inSeries ? (words.Length > 0 ? "匹配 " : completedView ? "已完成 " : "已收录 ") + fresh.Count + " 集  ·  按章节排列" : (byVersion ? "按版本" : words.Length > 0 ? "搜索结果" : favOnly.Checked ? "我的收藏" : completedView ? "最近完成" : "最近观看") + "  ·  " + fresh.Count + (tags == "" ? "" : "   /   " + tags);
        emptyText.Visible = fresh.Count == 0;
        if (fresh.Count == 0)
            emptyText.Text = books.Length > 0 ? "没有匹配的记录，请更换关键词或重置筛选。" : completedView ? "暂无已完成的攻略。点击攻略右侧的勾即可归档。" : all.Length == 0 ? "播放已启用 UP 主的视频后，攻略会自动出现在这里。" : "攻略都已完成，点上方「已完成」可查看或恢复。";
        string keep = records.SelectedIndex >= 0 ? Selected()?.Key : null;
        bool same = fresh.Count == items.Count && fresh.Select((v, i) => v.Key == items[i].Key).All(x => x);
        var previous = items;
        items = fresh;
        if (same)
        {
            for (int i = 0; i < items.Count; i++)
                if (force || previous[i].Page != items[i].Page || previous[i].Total != items[i].Total || previous[i].Hits != items[i].Hits || !sub && previous[i].Book != items[i].Book)
                {
                    var rect = records.GetItemRectangle(i);
                    if (rect.IntersectsWith(records.ClientRectangle))
                        records.Invalidate(rect);
                }

            return;
        }

        records.BeginUpdate();
        records.Items.Clear();
        records.Items.AddRange(items.Select(v => (object)v.ToString()).ToArray());
        if (keep != null)
            records.SelectedIndex = items.FindIndex(v => v.Key == keep);
        hoveredIndex = -1;
        records.EndUpdate();
    }
}

partial class Remote
{
    void PaintRow(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= items.Count)
            return;
        var item = items[e.Index];
        var b = item.Book;
        var p = item.Page;
        bool sub = detail != "";
        bool selected = (e.State & DrawItemState.Selected) != 0, hot = hoveredIndex == e.Index;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = e.Bounds;
        int right = r.Right, cy = r.Top + r.Height / 2;
        g.FillRectangle(Brushes.White, r);
        Art.Box(g, Rectangle.Inflate(r, -U(1), -U(2)), selected ? Color.FromArgb(255, 243, 247) : hot ? Art.Paper : Color.White, U(9));
        if (!hot && !selected)
            using (var pen = new Pen(Art.Line))
                g.DrawLine(pen, U(8), r.Bottom - 1, right - U(8), r.Bottom - 1);
        Art.Box(g, new Rectangle(U(8), cy - U(16), U(32), U(32)), Art.Soft, U(16));
        Art.Glyph(g, "play", U(24), cy, U(19), Art.Pink);
        int textRight = right - U(sub ? 121 : item.IsSeries ? 241 : 195);
        var heading = sub ? "P" + p.p + "  " + b.Caption(p) : series != "" ? b.episodeTitle : b.OverviewTitle(p);
        Art.Text(g, heading, rowTitle, new Rectangle(U(51), r.Top + U(7), textRight - U(51), U(23)), Art.Ink);
        var quest = b.QuestLabel(p);
        var line = sub ? (quest != "" ? quest : p.Label.description) : String.Join(" · ", new[] { b.folder, "P" + p.p + "  " + b.OverviewDetail(p) }.Where(t => !String.IsNullOrEmpty(t)));
        if (item.IsSeries)
            line = (item.Hits < item.Total ? "匹配  " : p.Watched ? "续看  " : "播放  ") + b.episodeTitle + (b.pages.Length > 1 ? " · P" + p.p : "");
        else if (!sub && series != "")
            line = String.Join(" · ", new[] { b.folder, b.kinds.Contains(Quest.World) ? Quest.World : "", b.pages.Length > 1 ? "P" + p.p : "", b.Caption(p) }.Where(t => !String.IsNullOrEmpty(t)));
        if (String.IsNullOrEmpty(line))
            line = b.name;
        Art.Text(g, line, rowDetail, new Rectangle(U(51), r.Top + U(30), right - U(178), U(19)), Art.Gray);
        Art.Box(g, new Rectangle(U(51), r.Top + U(59), U(80), U(3)), Art.Line, U(2));
        Art.Box(g, new Rectangle(U(51), r.Top + U(59), U((float)Math.Min(80, p.sec * 80 / p.len)), U(3)), Color.FromArgb(251, 114, 153), U(2));
        var note = p.Watched ? p.Progress + "    " + (p.stamp ?? "").Replace(DateTime.Now.Year + "-", "") : "未看   " + Entry.Clock(p.len);
        Art.Text(g, note, rowSmall, new Rectangle(U(140), r.Top + U(50), right - U(255), U(19)), Art.Gray);
        if (!sub)
        {
            if (item.IsSeries)
                Art.Text(g, completedView ? item.CountText.Replace("已收录", "已完成") : item.CountText, rowDetail, new Rectangle(right - U(237), r.Top + U(8), U(111), U(23)), Art.Gray, false, true);
            else
            {
                Art.Glyph(g, b.fav ? "filled" : "star", right - U(169), r.Top + U(19), U(17), b.fav ? Art.Pink : Art.Gray);
                Art.Glyph(g, "edit", right - U(137), r.Top + U(19), U(17), Art.Gray);
            }

            if (!item.IsSeries || item.Hits == item.Total)
                Art.Glyph(g, completedView ? "restore" : "finish", right - U(105), r.Top + U(19), U(18), hot ? Color.FromArgb(17, 118, 100) : Art.Gray);
            Art.Box(g, new Rectangle(right - U(81), cy - U(15), U(74), U(30)), Art.Soft, U(8));
            Art.Text(g, item.IsSeries ? "选集" : b.indexed && b.pages.Length > 1 ? "选集 " + b.pages.Length : "详情", rowDetail, new Rectangle(right - U(80), cy - U(15), U(58), U(30)), Art.Pink, true);
            Art.Glyph(g, "right", right - U(19), cy, U(13), Art.Pink);
        }
        else if (p.anchor.HasValue)
        {
            Art.Text(g, (p.pinned ? "定位点 " : "上次 ") + Entry.Clock(p.anchor.Value), rowDetail, new Rectangle(right - U(116), cy - U(15), U(108), U(30)), Art.Pink, false, true);
        }
        else if (p.sec > 2)
        {
            Art.Glyph(g, "repeat", right - U(32), cy, U(19), Art.Gray);
        }
    }

    string RowAction(Pick v, Point pt, Rectangle rect)
    {
        int x = rect.Right - pt.X, y = pt.Y - rect.Top;
        if (pt.X < U(48))
            return "play";
        if (detail == "")
        {
            if (y < U(33) && x >= U(88) && x < U(121) && (!v.IsSeries || v.Hits == v.Total))
                return "finish";
            if (v.IsSeries)
                return x < U(88) || y < U(30) ? "routes" : "";
            if (x < U(88))
                return "routes";
            if (y < U(33) && x >= U(121) && x < U(186))
                return x < U(153) ? "edit" : "star";
        }
        else if (x < U(115) && v.Page.anchor.HasValue)
            return "anchor";
        else if (detail != "" && x < U(58) && v.Page.sec > 2)
            return "begin";
        return "";
    }

    void HoverRow(object sender, MouseEventArgs e)
    {
        var index = records.IndexFromPoint(e.Location);
        if (hoveredIndex != index)
        {
            int old = hoveredIndex;
            hoveredIndex = index;
            if (old >= 0 && old < items.Count)
                records.Invalidate(records.GetItemRectangle(old));
            if (index >= 0)
                records.Invalidate(records.GetItemRectangle(index));
        }

        if (index < 0 || index >= items.Count)
        {
            records.Cursor = Cursors.Default;
            return;
        }

        var v = items[index];
        var op = RowAction(v, e.Location, records.GetItemRectangle(index));
        records.Cursor = op == "" ? Cursors.Default : Cursors.Hand;
        var tip = op == "play" ? "播放  ·  " + v.Page.Progress : op == "routes" ? (v.IsSeries ? "按章节查看、收藏和管理各集" : "查看分 P") : op == "star" ? (v.Book.fav ? "取消收藏" : "收藏") : op == "edit" ? "重命名和分组" : op == "anchor" ? "跳转到定位点" : op == "begin" ? "从头播放" : v.Page.title + "\nP" + v.Page.p + "  " + v.Page.part;
        if (op == "finish")
            tip = CompletionLabel(v);
        if (tip != lastTip)
        {
            tips.SetToolTip(records, tip);
            lastTip = tip;
        }
    }

    void RowClicked(object sender, MouseEventArgs e)
    {
        int index = records.IndexFromPoint(e.Location);
        if (index < 0 || index >= items.Count)
            return;
        var v = items[index];
        if (e.Button == MouseButtons.Right)
        {
            ShowItemMenu(v, e.Location);
            return;
        }

        if (e.Button != MouseButtons.Left)
            return;
        string op = RowAction(v, e.Location, records.GetItemRectangle(index));
        if (op == "play")
            Command("resume", v.Page.Id);
        if (op == "star")
            Command("star", v.Book.bv);
        if (op == "finish")
            ChangeCompletion(v);
        if (op == "routes")
            OpenRoutes(v);
        if (op == "edit")
            EditBook(v.Book);
        if (op == "anchor" || op == "begin")
            Command(op, v.Page.Id);
    }

    void EditBook(Book b)
    {
        using (var dlg = new Form
        {
            Text = "编辑攻略",
            Icon = Icon,
            ClientSize = new Size(U(430), U(263)),
            BackColor = Color.White,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            AutoScaleMode = AutoScaleMode.None
        }

        )
        {
            dlg.Controls.Add(new Label { Text = "攻略名称", Bounds = R(20, 15, 385, 24), Font = F(13, true), ForeColor = Art.Ink });
            var name = new TextBox
            {
                Text = b.alias,
                MaxLength = 72,
                Bounds = R(20, 44, 390, 29),
                Font = F(14)
            };
            dlg.Controls.Add(name);
            dlg.Controls.Add(new Label { Text = "留空恢复为「" + b.original + "」", Bounds = R(20, 80, 390, 23), Font = F(12), AutoEllipsis = true, ForeColor = Art.Gray, UseMnemonic = false });
            dlg.Controls.Add(new Label { Text = "我的分组  ·  可输入新组名，留空可移出分组", Bounds = R(20, 113, 390, 23), Font = F(13, true), ForeColor = Art.Ink });
            var group = new ComboBox
            {
                Bounds = R(20, 142, 390, 30),
                Font = F(14),
                MaxLength = 24
            };
            group.Items.AddRange(guide.Books.Select(x => x.folder).Concat(new[] { "正在跟跑", "稍后补漏" }).Where(x => !String.IsNullOrEmpty(x)).Distinct().ToArray());
            group.Text = b.folder;
            dlg.Controls.Add(group);
            var ok = new IconButton
            {
                Text = "保存",
                Symbol = "check",
                ScaleFactor = scale,
                Font = F(14, true),
                Bounds = R(295, 202, 115, 40),
                BackColor = Art.Pink,
                ForeColor = Color.White,
                DialogResult = DialogResult.OK
            };
            var cancel = new IconButton
            {
                Text = "取消",
                ScaleFactor = scale,
                Font = F(14),
                Bounds = R(179, 202, 104, 40),
                BackColor = Art.Paper,
                ForeColor = Art.Gray,
                DialogResult = DialogResult.Cancel
            };
            dlg.Controls.AddRange(new Control[] { cancel, ok });
            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;
            if (dlg.ShowDialog(this) == DialogResult.OK)
                guide.Organize(b.bv, name.Text, group.Text);
        }
    }
}
