using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.IO;

class RouteInfo
{
    public int p { get; set; }
    public string cid { get; set; }
    public string part { get; set; }
    public double len { get; set; }
}

class Category
{
    public string bv { get; set; }
    public string alias { get; set; } = "";
    public string folder { get; set; } = "";
    public bool fav { get; set; }
    public long completedAt { get; set; }
    public RouteInfo[] parts { get; set; } = new RouteInfo[0];

    public Category Copy() => (Category)MemberwiseClone();
}

static class Quest
{
    public const string Map = "开图主线", World = "世界任务";
    public static bool IsType(string s) => s == Map || s == World;
    static string Compact(string s) => Regex.Replace((s ?? "").Normalize(System.Text.NormalizationForm.FormKC), @"[\s·・_丨\-]", "").Replace('開', '开').Replace('圖', '图').Replace('線', '线').Replace('務', '务');
    public static string Version(string title)
    {
        // Keep circled chapter numbers separate from the digits of the game version.
        var text = Regex.Replace(title, @"[０-９．]", m => m.Value.Normalize(System.Text.NormalizationForm.FormKC));
        const string pattern = @"(?<![\d.])(\d{1,2}\.\d{1,2})(?![\d.])";
        var nearby = Regex.Match(text, pattern + @"\s*(?:版本)?\s*[·\-]?\s*[开開][图圖]\s*主[线線]");
        return (nearby.Success ? nearby : Regex.Match(text, pattern)).Groups[1].Value;
    }

    public static string[] Tags(string title)
    {
        string s = Compact(title);
        var result = new List<string>();
        if (Regex.IsMatch(s, @"(?<!同步)(?<!非)(?<!不含)(?<!不做)(?<!无需)开图主线"))
            result.Add(Map);
        if (Regex.IsMatch(s, @"(?<!同步)(?<!非)(?<!不含)(?<!不做)(?<!无需)世界任务"))
            result.Add(World);
        return result.ToArray();
    }

    public static int Chapter(string title)
    {
        var s = Compact(title);
        var match = Regex.Match(s, @"开图主线[：:#(【]*第?([1-9]\d{0,2}|[一二三四五六七八九十]{1,3})(?![\d.])");
        var number = match.Groups[1].Value;
        int n;
        if (Int32.TryParse(number, out n))
            return n;
        const string digits = "〇一二三四五六七八九";
        if (number.Length == 1 && digits.Contains(number))
            return digits.IndexOf(number, StringComparison.Ordinal);
        if (Regex.IsMatch(number, @"^[一二三四五六七八九]?十[一二三四五六七八九]?$"))
        {
            var t = number.Split('十');
            return (t[0] == "" ? 1 : digits.IndexOf(t[0], StringComparison.Ordinal)) * 10 + (t[1] == "" ? 0 : digits.IndexOf(t[1], StringComparison.Ordinal));
        }

        return 0;
    }

    public static string Number(int n) => n <= 0 ? "" : n <= 20 ? ((char)('①' + n - 1)).ToString() : "第" + n + "章";
    public static string Label(string[] tags, int number)
    {
        var suffix = Number(number);
        return String.Join(" · ", tags.Where(IsType).Select(t => t == Map ? t + suffix : t));
    }

    public static string Subtitles(string body)
    {
        return String.Join(" · ", body.Split('/', '／', '|', '丨').Skip(1).Select(s => s.Trim()).Where(s => s != "" && Tags(s).Length == 0 && !Regex.IsMatch(s, @"^(原神|版本)?\s*\d+\.\d+$")).Distinct().Take(2));
    }
}

class Book
{
    public string bv { get; set; }
    public string name { get; set; }
    public string original { get; set; }
    public string area { get; set; }
    public string game { get; set; }
    public string kind { get; set; }
    public string[] kinds { get; set; }
    public int chapter { get; set; }

    public int versionOrder
    {
        get
        {
            int major, minor;
            var pair = (version ?? "").Split('.');
            return pair.Length == 2 && Int32.TryParse(pair[0], out major) && Int32.TryParse(pair[1], out minor) ? major * 100 + minor : 0;
        }
    }

    // View only. An episode keeps its real BV, CID, progress and user metadata.
    public string owner, creator;
    public string seriesKey => !String.IsNullOrEmpty(version) && (kind == Quest.Map || kinds.Length == 1 && kinds[0] == Quest.Map) ? "map:" + owner + ":" + game + ":" + version : "";
    public string seriesTitle => seriesKey == "" ? "" : version + " 开图主线";
    public string episodeTitle => chapter > 0 && !name.Contains(Quest.Number(chapter)) ? Quest.Number(chapter) + " " + name : name;
    public int chapterOrder => chapter > 0 ? chapter : 1000;
    public int partOrder => seriesKey == "" ? 4 : Regex.IsMatch(original, @"[·\s（(]上[)）集篇]?$") ? 1 : Regex.IsMatch(original, @"[·\s（(]中[)）集篇]?$") ? 2 : Regex.IsMatch(original, @"[·\s（(]下[)）集篇]?$") ? 3 : 4;

    string questLine = "";
    Dictionary<string, string[]> routeKinds;
    public string[] TypesFor(Entry e) => routeKinds == null ? kinds : routeKinds[e.cid];
    int ChapterFor(Entry e) => routeKinds == null ? chapter : Quest.Chapter(e.part);
    public string QuestLabel(Entry e)
    {
        var types = TypesFor(e);
        if (!types.Any(Quest.IsType))
            return "";
        string label = Quest.Label(types, ChapterFor(e));
        return version != "" && !name.Contains(version) ? version + " · " + label : label;
    }

    public string Caption(Entry e)
    {
        if (pages.Length == 1 && Quest.IsType(kind) && (e.part == e.title || String.IsNullOrWhiteSpace(e.part)))
            return questLine != "" ? questLine : original;
        return e.Label.text;
    }

    // Presentation only. Keep the original title, part and category keys intact for search and navigation.
    public string OverviewType(Entry e)
    {
        string type = TypesFor(e).FirstOrDefault(t => t != "其他") ?? kind;
        if (type == "一条龙" && e.title.Contains("全收集")) return "一条龙全收集";
        if (type == "宝箱" && Regex.IsMatch(e.title, @"(?:宝箱|战利品)\s*全收集")) return "宝箱全收集";
        if (type == "神瞳" && e.title.Contains("全收集")) return "神瞳全收集";
        return type == "其他" ? "" : type;
    }

    public string OverviewTitle(Entry e)
    {
        var title = String.Join("  ", new[] { game == "其他" ? "" : game, version, OverviewType(e) }
            .Where(s => !String.IsNullOrEmpty(s)));
        return title.Length == 0 ? name : title;
    }

    public string OverviewDetail(Entry e)
    {
        string part = e.part == e.title || String.IsNullOrWhiteSpace(e.part) ? questLine : Caption(e);
        string topic = name;
        if (String.IsNullOrEmpty(alias))
        {
            // The parser builds collection names like “至冬 7.2 · 一条龙全收集”.
            if (kind == "一条龙" || kind == "宝箱" || kind == "神瞳" || kind == "全收集")
                topic = Regex.Replace(topic, @"\s*·\s*(?:\d+\.\d+\s*)?(?:新增)?(?:一条龙|宝箱|神瞳|战利品)?全收集$", "");
            if (!String.IsNullOrEmpty(version))
                topic = Clean(Regex.Replace(topic, @"(?<![\d.])" + Regex.Escape(version) + @"(?![\d.])(?:版本)?", ""));
            if (topic == game || topic == OverviewType(e)) topic = "";
        }
        if (String.IsNullOrWhiteSpace(part)) return topic != "" ? topic : area;
        if (topic.Length == 0 || RouteLabel.Normalize(part).Contains(RouteLabel.Normalize(topic))) return part;
        if (RouteLabel.Normalize(topic).Contains(RouteLabel.Normalize(part))) return topic;
        return topic + " · " + part;
    }

    public string version { get; set; }
    public bool fav { get; set; }
    public long completedAt { get; set; }
    public bool completed => completedAt > 0;
    public string folder { get; set; }
    public string alias { get; set; }
    public string latest { get; set; }
    public bool indexed { get; set; }

    public object Panel()
    {
        return new
        {
            bv,
            owner, creator,
            name,
            original,
            area,
            game,
            kind,
            kinds,
            chapter,
            versionOrder,
            version,
            seriesKey,
            seriesTitle,
            episodeTitle,
            chapterOrder,
            partOrder,
            fav,
            folder,
            alias,
            latest,
            count,
            indexed,
            completedAt,
            completed,
            title = Last.title,
            pages = pages.Select(e => new
            {
                e.cid, e.p, e.part, e.sec, e.len, e.stamp, e.anchor, e.pinned, label = e.Label,
                types = routeKinds == null ? null : TypesFor(e),
                partChapter = routeKinds == null ? 0 : ChapterFor(e),
                quest = QuestLabel(e), caption = Quest.IsType(kind) ? Caption(e) : null,
                overviewType = OverviewType(e), overviewDetail = OverviewDetail(e)
            }).ToArray()
        };
    }

    public int count { get; set; }
    public Entry[] pages { get; set; }

    [ScriptIgnore]
    public Entry Last => pages.First(p => p.cid == latest);

    [ScriptIgnore]
    public string Keywords => String.Join(" ", bv, name, owner, creator, original, alias, area, game, kind, version, folder, seriesTitle, episodeTitle, Last.title);

    static string Clean(string line) => Regex.Replace(line ?? "", @"\s+", " ").Trim(' ', '、', '|', '丨', '/', '·', '：', ':', '-');
    static bool Has(string text, string re) => Regex.IsMatch(text, re, RegexOptions.IgnoreCase);
    public Entry[] Matches(string[] words, string selected = "")
    {
        if (words.Length == 0 && (String.IsNullOrEmpty(selected) || routeKinds == null && kinds.Contains(selected)))
            return pages;
        var common = RouteLabel.Normalize(Keywords);
        return pages.Where(e => (String.IsNullOrEmpty(selected) || TypesFor(e).Contains(selected)) && words.All(w =>
        {
            if (Quest.IsType(w))
                return TypesFor(e).Contains(w);
            if (Regex.IsMatch(w, @"^开图主线[0-9]{1,3}$"))
                return TypesFor(e).Contains(Quest.Map) && ChapterFor(e) == Int32.Parse(w.Substring(Quest.Map.Length));
            return e.Label.Match(w, e, common);
        })).ToArray();
    }

    public static Book Identify(string raw)
    {
        string title = (raw ?? "").Trim().Replace("〖", "【").Replace("〗", "】").Replace("（", "(").Replace("）", ")");
        var head = Regex.Match(title, @"^[【\[]([^】\]]+)[】\]]");
        string rawTag;
        string game = GameRegistry.GuideName(title, head.Groups[1].Value, out rawTag);
        string tag = Clean(rawTag);
        string body = title.Substring(head.Length);
        string first = Clean(Regex.Replace(body, @"\((?:[^()]|\([^()]*\))*\)", m => Has(m.Value, "成就|宝箱|完结|已更新|摩拉|合集|共[0-9]|神瞳|持续更新") ? "" : m.Value).Split('/', '／', '|', '丨')[0]);
        var ver = Quest.Version(title);
        string intent = tag + " " + first;
        string kind = Has(intent, "一条龙") ? "一条龙" : Has(intent, "神瞳|风瞳|岩瞳|火瞳|冰瞳") ? "神瞳" : Has(intent, "宝箱|战利品") ? "宝箱" : Has(intent, "全收集|收集攻略") ? "全收集" : Has(intent, "隐藏成就|成就攻略") ? "成就" : Has(intent, "材料|采集|突破|特产|采集路线") ? "材料" : Has(title, "活动攻略|限时活动|活动玩法|活动彩蛋") ? "活动" : Has(title, "世界任务|魔神任务|开图主线|传说任务|主线任务|开拓任务|剧情攻略|支线任务|任务攻略|任务流程|伴星任务|开拓续闻|任务合集") ? "任务" : Has(title, "解密|解谜|机关|谜题") ? "解谜" : Has(title, "成就攻略|隐藏成就") ? "成就" : Has(title, "材料|采集|特产") ? "材料" : Has(title, "深渊|配队|打法|混沌回忆|阵容") ? "战斗" : Has(title, "宝箱") ? "宝箱" : Has(title, "全收集|收集路线") ? "全收集" : "其他";
        string summary = first, area = "";
        if (kind == "其他" && Has(title, "限时|活动"))
            kind = "活动";
        if (kind == "其他" && Has(title, "任务|传说|主线"))
            kind = "任务";
        if (ver != "" && first.Contains(ver) && tag != "" && Has(tag, "一条龙|全收集|收集|神瞳|宝箱|材料"))
        {
            int i = first.IndexOf(ver, StringComparison.Ordinal);
            string location = Clean(first.Substring(0, i));
            area = Clean(first.Substring(i + ver.Length)).Replace("+", " · ");
            summary = Clean(location + " " + ver) + (tag.Contains(ver) ? "" : " · " + tag);
            if (location.Length == 0 && area.Length > 0 && area.Length <= 20)
            {
                summary = Clean(area + " " + ver) + " · " + tag;
                area = "";
            }
        }
        else if (first == "" || Regex.IsMatch(first, @"^\d+\.\d$"))
            summary = Clean(first + " " + tag);
        else if (tag != "" && Has(tag, "一条龙|全收集|神瞳|宝箱") && !first.Contains(tag) && first.Length < 22)
            summary = first + " · " + tag;
        if (String.IsNullOrWhiteSpace(summary))
            summary = title.Split('/')[0];
        if (String.IsNullOrWhiteSpace(summary))
            summary = "未命名攻略";
        // Collection guides can mention a prerequisite quest without being a walkthrough of it.
        var tags = Has(kind, "^(一条龙|全收集|神瞳|宝箱|材料)$") ? new string[0] : Quest.Tags(title);
        if (tags.Length > 0)
            kind = tags[0];
        return new Book
        {
            name = summary,
            original = summary,
            game = game,
            kind = kind,
            version = ver,
            area = area,
            kinds = tags.Length > 0 ? tags : new[]
            {
                kind
            },
            chapter = kind == Quest.Map ? Quest.Chapter(title) : 0,
            questLine = tags.Length > 0 ? Quest.Subtitles(body) : ""
        };
    }

    public static Book Make(IEnumerable<Entry> rows, Category category)
    {
        var first = rows.First();
        var b = Identify(first.title);
        b.bv = first.bv;
        b.owner = first.owner;
        b.creator = GameRegistry.Author(first.owner, first.uploader);
        b.latest = first.cid;
        b.fav = category.fav;
        b.folder = category.folder ?? "";
        b.alias = category.alias ?? "";
        b.completedAt = category.completedAt;
        if (b.alias != "")
            b.name = b.alias;
        b.indexed = category.parts != null && category.parts.Length > 0;
        var pageMap = rows.GroupBy(x => x.cid).ToDictionary(x => x.Key, x => x.First());
        b.count = pageMap.Count;
        foreach (var part in category.parts ?? new RouteInfo[0])
        {
            if (part == null || String.IsNullOrEmpty(part.cid))
                continue;
            if (pageMap.ContainsKey(part.cid))
            {
                var known = pageMap[part.cid];
                if (known.p != part.p)
                {
                    known = known.Copy();
                    known.p = part.p;
                    pageMap[part.cid] = known;
                }

                continue;
            }

            var r = new Entry
            {
                bv = first.bv,
                cid = part.cid,
                part = part.part,
                p = part.p,
                len = part.len,
                title = first.title,
                owner = first.owner, uploader = first.uploader,
                sec = 0,
                stamp = "",
                paused = true
            };
            if (r.Stored)
                pageMap[r.cid] = r;
        }

        b.pages = pageMap.Values.OrderBy(x => x.p).ToArray();
        // In untitled or mixed task series match the actual part, not the last watched one.
        if (b.kind == "任务" || b.kind == "其他")
        {
            var tags = b.pages.ToDictionary(e => e.cid, e => Quest.Tags(e.part));
            if (tags.Values.Any(t => t.Length > 0))
            {
                foreach (var e in b.pages)
                    if (tags[e.cid].Length == 0)
                        tags[e.cid] = new[]
                        {
                            b.kind
                        };
                b.routeKinds = tags;
                b.kinds = tags.Values.SelectMany(t => t).Distinct().ToArray();
                b.chapter = b.pages.Where(e => tags[e.cid].Contains(Quest.Map)).Select(e => Quest.Chapter(e.part)).Where(n => n > 0).DefaultIfEmpty().Min();
            }
        }

        return b;
    }
}

sealed class CompletionUndo
{
    public readonly string Token = Guid.NewGuid().ToString("N");
    public readonly int Created = Environment.TickCount;
    public readonly Dictionary<string, long> Previous;
    public readonly string Message;
    public CompletionUndo(Dictionary<string, long> previous, string message)
    {
        Previous = previous;
        Message = message;
    }

    public bool Active => unchecked((uint)(Environment.TickCount - Created)) < 6500;
}

class Categories
{
    readonly LocalFile file;
    Dictionary<string, Category> map = new Dictionary<string, Category>();
    public int Revision;
    public string Error = "";
    public string Recovery => file.Warning;

    public volatile CompletionUndo Undo;
    public Categories(string path)
    {
        file = new LocalFile(path);
        bool migrate = false;
        foreach (var v in file.Read<Category>(r => Entry.GoodBv(r.bv)))
        {
            v.alias = Field(v.alias, 72);
            v.folder = Field(v.folder, 24);
            // Older versions used a folder for completion. Retain every other user field.
            if (v.folder == "已完成")
            {
                v.completedAt = Math.Max(1L, v.completedAt);
                v.folder = "";
                migrate = true;
            }

            v.parts = (v.parts ?? new RouteInfo[0]).Where(ValidPart).GroupBy(p => p.cid).Select(g => g.First()).ToArray();
            map[v.bv] = v;
        }

        if (migrate && String.IsNullOrEmpty(Recovery))
            Store();
    }

    static bool ValidPart(RouteInfo r) => r != null && r.p > 0 && r.p < 10000 && r.len > 0 && r.len < 999999 && Entry.GoodId(r.cid) && (r.part ?? "").Length < 512;
    Category Lookup(string id) => map.ContainsKey(id) ? map[id] : new Category
    {
        bv = id
    };
    readonly Dictionary<string, Tuple<Entry, Category, Book>> cache = new Dictionary<string, Tuple<Entry, Category, Book>>();
    public void Invalidate() => cache.Clear();
    public Book[] Build(Entry[] rows)
    {
        return rows.GroupBy(e => e.bv).Select(g =>
        {
            var first = g.First();
            Category settings;
            map.TryGetValue(g.Key, out settings);
            Tuple<Entry, Category, Book> saved;
            if (cache.TryGetValue(g.Key, out saved) && saved.Item1 == first && saved.Item2 == settings)
                return saved.Item3;
            var b = Book.Make(g, settings ?? new Category { bv = g.Key });
            cache[g.Key] = Tuple.Create(first, settings, b);
            return b;
        }).ToArray();
    }

    bool Store(params Category[] values)
    {
        try
        {
            var next = new Dictionary<string, Category>(map);
            foreach (var value in values)
                next[value.bv] = value;
            file.Write(next.Values.ToArray());
            map = next;
            Revision++;
            Error = "";
            return true;
        }
        catch
        {
            Error = "无法保存攻略分类";
            return false;
        }
    }

    public void Collect(Entry e, RouteInfo[] parts)
    {
        if (e == null || !e.Valid || parts == null || parts.Length == 0 || parts.Length > 5000 || !parts.Any(r => r != null && r.cid == e.cid))
            return;
        var val = Lookup(e.bv).Copy();
        if (parts.Any(p => !ValidPart(p)) || parts.Select(x => x.cid).Distinct().Count() != parts.Length)
            return;
        var old = val.parts;
        if (old != null && old.Length == parts.Length && parts.Select((p, i) => old[i] != null && old[i].cid == p.cid && old[i].part == p.part && old[i].len == p.len && old[i].p == p.p).All(x => x))
            return;
        val.parts = parts;
        Store(val);
    }

    static string Field(string t, int max)
    {
        var s = Regex.Replace(t ?? "", @"[\p{Cc}\p{Cf}]", "").Trim();
        if (s.Length <= max)
            return s;
        return s.Substring(0, Char.IsHighSurrogate(s[max - 1]) ? max - 1 : max).TrimEnd();
    }

    string Complete(Book[] targets, bool done, Category edited = null)
    {
        if (targets.Length == 0)
            return done ? "已经在已完成列表中" : "已在常用列表中";
        long stamp = done ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() : 0;
        var before = targets.ToDictionary(b => b.bv, b => b.completedAt);
        var updates = targets.Select(b =>
        {
            var v = edited ?? Lookup(b.bv).Copy();
            v.completedAt = stamp;
            return v;
        }).ToArray();
        if (!Store(updates))
            return Error;
        string message = done ? "已完成并归档" : "已恢复到常用列表";
        if (targets.Length > 1)
            message += " · " + targets.Length + " 集";
        Undo = new CompletionUndo(before, message);
        return message;
    }

    string UndoCompletion(string token)
    {
        var item = Undo;
        if (item == null || !item.Active || item.Token != token)
            return "撤销已过期，可在列表里手动恢复";
        var updates = item.Previous.Select(pair =>
        {
            var v = Lookup(pair.Key).Copy();
            v.completedAt = pair.Value;
            return v;
        }).ToArray();
        if (!Store(updates))
            return Error;
        Undo = null;
        return "已撤销";
    }

    public string Change(GuideCommand c, Book[] books)
    {
        if (c.op == "undoCompletion")
            return UndoCompletion(c.id);
        if (c.op == "complete" || c.op == "restore")
        {
            if (String.IsNullOrEmpty(c.id))
                return "找不到这份攻略";
            var scope = books.Where(b => b.bv == c.id || b.seriesKey == c.id).ToArray();
            if (scope.Length == 0)
                return "找不到这份攻略";
            bool done = c.op == "complete";
            return Complete(scope.Where(b => b.completed != done).ToArray(), done);
        }

        if (!books.Any(b => b.bv == c.id))
            return "找不到这份攻略";
        var v = Lookup(c.id).Copy();
        if (c.op == "star")
            v.fav = !v.fav;
        else if (c.op == "edit")
        {
            v.alias = Field(c.alias, 72);
            string folder = Field(c.folder, 24);
            if (folder == "已完成")
            {
                if (v.completedAt == 0)
                    return Complete(books.Where(b => b.bv == c.id).ToArray(), true, v);
            }
            else
                v.folder = folder;
        }
        else
            return "";
        if (!Store(v))
            return Error;
        return c.op == "star" ? (v.fav ? "已收藏" : "已取消收藏") : "已保存名称和分组";
    }
}

sealed class RouteLabel
{
    public string text { get; set; }
    public string description { get; set; }
    public List<RangeTag> ranges { get; set; } = new List<RangeTag>();

    public sealed class RangeTag
    {
        public string name { get; set; }
        public int from { get; set; }
        public int to { get; set; }
    }

    static readonly Regex sequence = new Regex(@"共\s*(\d+)\s*个\s*[(（]\s*(\d+)(?:\s*[-~–—至到]\s*(\d+))?\s*[)）](?:\s*成就数\s*(\d+))?", RegexOptions.Compiled);
    static readonly Regex item = new Regex(@"(神瞳|影生翼滴|枪械蓝图|宝箱|摩拉堆|玉帛|纹路精巧的纽扣|绯红玉髓|流明晶石|地灵龛)\s*(\d{1,5})(?:\s*[-~–—至到]\s*(\d{1,5}))?(?!\d|级)", RegexOptions.Compiled);
    static readonly Regex split = new Regex(@"\s+(?=共\d+个|神瞳\d|影生翼滴\d|枪械蓝图\d|宝箱\d|摩拉堆\d|玉帛\d|纹路精巧的纽扣\d|【)", RegexOptions.Compiled);
    static int Number(Group group)
    {
        int result;
        return int.TryParse(group.Value, out result) ? result : 0;
    }

    public static RouteLabel Parse(string label)
    {
        label = Regex.Replace(label ?? "", @"\s+", " ").Trim();
        var o = new RouteLabel
        {
            text = label,
            description = ""
        };
        var parts = split.Split(label, 2);
        if (parts.Length == 2)
        {
            o.text = parts[0];
            o.description = sequence.Replace(parts[1], m =>
            {
                int from = Number(m.Groups[2]), to = m.Groups[3].Success ? Number(m.Groups[3]) : from;
                if (from <= 0 || to < from || to > 99999)
                    return m.Value;
                o.ranges.Add(new RangeTag { name = "#", from = from, to = to });
                var num = "#" + from + (to == from ? "" : "–" + to);
                if (m.Groups[4].Success && Number(m.Groups[4]) != to)
                    num += " · 成就数 " + Number(m.Groups[4]);
                return num;
            });
            o.description = Regex.Replace(o.description, @"(?<=\d)\s*[-~—]\s*(?=\d)", "–");
            o.description = Regex.Replace(o.description, @"\s+(?=[\u4e00-\u9fff]+[\d])", " · ");
        }

        foreach (Match m in item.Matches(label))
        {
            int start = Number(m.Groups[2]), end = m.Groups[3].Success ? Number(m.Groups[3]) : start;
            if (start > 0 && end >= start)
                o.ranges.Add(new RangeTag { name = m.Groups[1].Value, from = start, to = end });
        }

        return o;
    }

    public static string Normalize(string s) => Regex.Replace((s ?? "").Normalize(System.Text.NormalizationForm.FormKC).ToLowerInvariant(), @"[·\s，、\-_/（）()]", "");
    public static string[] Terms(string search) => Regex.Split((search ?? "").Trim(), @"\s+").Where(x => x != "").Select(w => (Regex.IsMatch(w, @"^[①-⑳]$") ? Quest.Map : "") + w.Normalize(System.Text.NormalizationForm.FormKC).ToLowerInvariant()).ToArray();
    public bool Match(string term, Entry page, string common)
    {
        if (Regex.IsMatch(term, @"^p\d{1,4}$"))
            return page.p == Int32.Parse(term.Substring(1));
        var m = Regex.Match(term, @"^(#|[风岩雷草水火冰]?神瞳|影生翼滴|枪械蓝图|宝箱|摩拉堆|玉帛|纹路精巧的纽扣|绯红玉髓|流明晶石|地灵龛)(\d{1,5})$");
        if (m.Success)
        {
            string name = m.Groups[1].Value.EndsWith("神瞳") ? "神瞳" : m.Groups[1].Value;
            int n = Number(m.Groups[2]);
            return ranges.Any(r => (r.name == name || name == "宝箱" && r.name == "#") && r.from <= n && r.to >= n);
        }

        string key = Normalize(term);
        return common.Contains(key) || Normalize(page.part).Contains(key);
    }
}
