using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

sealed class GuideCreator
{
    public string uid { get; set; }
    public string name { get; set; }
    public bool enabled { get; set; }
}

sealed class ExtraGame
{
    public string id { get; set; }
    public string name { get; set; }
    public string process { get; set; }
}

// Store selections, never paths, commands or the list of running applications.
sealed class SupportOptions
{
    public string[] enabled { get; set; }
    public ExtraGame[] custom { get; set; }
    public GuideCreator[] creators { get; set; }

    public string[] required { get; set; } = new string[0];
    public string[] muted { get; set; } = new string[0];
    internal string Mode(string id) => required.Contains(id) ? "required" : muted.Contains(id) ? "muted" : "auto";

    internal const string Yue = "431073645", Woju = "1773346";
    internal static readonly string[] Defaults = { "genshin", "starrail", "endfield", "zzz", "hi3", "tof", "snowbreak" };
    internal static SupportOptions Initial() => new SupportOptions {
        enabled = Defaults.ToArray(), custom = new ExtraGame[0],
        creators = new[] {
            new GuideCreator { uid = Yue, name = "你的影月月", enabled = true },
            new GuideCreator { uid = Woju, name = "莴苣某人", enabled = true }
        }
    };
    internal static bool BuiltIn(string uid) => uid == Yue || uid == Woju;
    internal static bool Uid(string value) => Regex.IsMatch(value ?? "", @"\A[1-9][0-9]{0,17}\z");
    static bool Label(string s) => !String.IsNullOrWhiteSpace(s) && s.Length <= 24 && s == s.Trim() &&
        !Regex.IsMatch(s, @"[|<>\\/\p{Cc}\p{Cf}]");
    static bool ProcessName(string s) => s != null && s.Length <= 72 &&
        Regex.IsMatch(s, @"\A[\p{L}\p{N}_][\p{L}\p{N}_ .()\-]*\z") && s == s.Trim() &&
        !Regex.IsMatch(s, @"\.exe(?:\s|\z)|(?:\.|launcher)\z|\A(?:哔哩哔哩|bilibili(?:pc)?|原神攻略遥控器|BiliGenshinRemote.*|explorer|svchost|system|services|csrss|dwm|winlogon|taskmgr|cmd|powershell|pwsh|chrome|msedge|firefox|client|game|conhost|wininit|lsass|logonui|rundll32|audiodg|applicationframehost|steam)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal GameInfo[] Catalog() => GameRegistry.Presets.Concat(custom.Select(c =>
        new GameInfo(c.id, c.name, c.name, c.process, c.name))).ToArray();

    internal bool Valid()
    {
        if (enabled == null || custom == null || creators == null || creators.Length > 102 || custom.Length > 64 ||
            creators.Any(c => c == null || !Uid(c.uid) || !Label(c.name)) ||
            creators.Select(c => c.uid).Distinct().Count() != creators.Length ||
            Initial().creators.Any(b => !creators.Any(c => c.uid == b.uid && c.name == b.name)) ||
            custom.Any(c => c == null || !Regex.IsMatch(c.id ?? "", @"\Auser_[a-f0-9]{32}\z") ||
                !Label(c.name) || !ProcessName(c.process))) return false;
        var list = Catalog();
        if (required == null || muted == null || required.Concat(muted).Distinct().Count() != required.Length + muted.Length ||
            required.Concat(muted).Except(list.Select(g => g.Id)).Any() || list.Select(g => g.Id).Distinct().Count() != list.Length ||
            enabled.Distinct().Count() != enabled.Length || enabled.Except(list.Select(g => g.Id)).Any()) return false;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var processes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return list.All(g => g.Processes.All(processes.Add) && g.Titles.Select(GameRegistry.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).All(names.Add));
    }

    internal SupportOptions Copy() => new SupportOptions {
        enabled = enabled.ToArray(), custom = custom.ToArray(), required = required.ToArray(), muted = muted.ToArray(),
        creators = creators.Select(c => new GuideCreator { uid = c.uid, name = c.name, enabled = c.enabled }).ToArray()
    };

    internal string Edit(GuideCommand cmd, Func<string, bool> confirm)
    {
        var key = (cmd.key ?? "").Trim();
        var label = (cmd.label ?? "").Trim();
        if (key.Length > 128 || label.Length > 24) return "输入内容过长";
        var author = creators.FirstOrDefault(c => c.uid == key);
        var game = Catalog().FirstOrDefault(g => g.Id == key);
        switch (cmd.id)
        {
            case "creator":
                if (author == null || !cmd.on.HasValue) return "请重新选择 UP 主";
                author.enabled = cmd.on.Value;
                break;
            case "addCreator":
                if (!Uid(key)) return "请输入正确的 B 站 UID";
                if (author != null)
                {
                    if (author.enabled) return "该 UP 主已启用";
                    author.enabled = true;
                    break;
                }
                if (creators.Length >= 102) return "最多添加 100 位 UP 主";
                if (label == "") label = "UID " + key;
                if (!Label(label)) return "请检查 UP 主备注";
                creators = creators.Concat(new[] { new GuideCreator { uid = key, name = label, enabled = true } }).ToArray();
                break;
            case "dropCreator":
                if (author == null || BuiltIn(key)) return "预设 UP 主可关闭";
                creators = creators.Where(c => c.uid != key).ToArray();
                break;
            case "reminder":
                if (game == null || (label != "auto" && label != "required" && label != "muted")) return "请选择提醒方式";
                required = required.Where(x => x != key).Concat(label == "required" ? new[] { key } : new string[0]).ToArray();
                muted = muted.Where(x => x != key).Concat(label == "muted" ? new[] { key } : new string[0]).ToArray();
                break;
            case "game":
                if (game == null || !cmd.on.HasValue) return "请重新选择游戏";
                enabled = cmd.on.Value ? enabled.Union(new[] { key }).ToArray() : enabled.Where(x => x != key).ToArray();
                break;
            case "addGame":
                if (custom.Length >= 64) return "最多添加 64 款自定义游戏";
                string process = Regex.Replace(key, @"\.exe\z", "", RegexOptions.IgnoreCase);
                if (!Label(label)) return "请填写游戏名称，最多 24 字";
                if (!ProcessName(process)) return "请填写游戏本体进程名，不含路径";
                if (Catalog().Any(g => g.Processes.Contains(process, StringComparer.OrdinalIgnoreCase)))
                    return "该进程已在名单中，请搜索后启用";
                var item = new ExtraGame { id = "user_" + Guid.NewGuid().ToString("N"), name = label, process = process };
                custom = custom.Concat(new[] { item }).ToArray();
                enabled = enabled.Concat(new[] { item.id }).ToArray();
                if (!Valid()) return "游戏名称与现有游戏或别名重复";
                if (confirm == null || !confirm(label + "  ·  " + process + ".exe")) return "已取消添加游戏";
                break;
            case "dropGame":
                if (!custom.Any(c => c.id == key)) return "预设游戏可关闭";
                custom = custom.Where(c => c.id != key).ToArray();
                required = required.Where(x => x != key).ToArray();
                muted = muted.Where(x => x != key).ToArray();
                enabled = enabled.Where(x => x != key).ToArray();
                break;
            case "presets":
                if (key != "default" && key != "all" && key != "none") return "请重新选择预设";
                var selection = key == "default" ? Defaults : key == "all" ? GameRegistry.Presets.Select(g => g.Id) : Enumerable.Empty<string>();
                enabled = selection.Concat(custom.Where(c => enabled.Contains(c.id)).Select(c => c.id)).ToArray();
                break;
            default: return "未知名单操作";
        }
        return null;
    }
}

sealed class SupportStore
{
    internal static string FileName => Path.Combine(Guide.Folder, "support.json");
    readonly LocalFile file;
    DateTime lastWrite;
    public string Warning => file.Warning;
    public SupportStore(string path)
    {
        file = new LocalFile(path);
        Reload(true);
    }

    // The optional elevated worker reads the same data but never writes it.
    public bool Reload(bool force = false)
    {
        DateTime time = File.GetLastWriteTimeUtc(file.PathName);
        if (!force && time == lastWrite) return false;
        var saved = file.Read<SupportOptions>(v => v.Valid());
        if (!force && file.Warning != "" && saved.Length != 1) return false;
        GameRegistry.Apply(saved.Length == 1 ? saved[0] : SupportOptions.Initial());
        lastWrite = time;
        return true;
    }

    internal string Change(GuideCommand cmd, Func<string, bool> confirm = null)
    {
        var next = GameRegistry.Current.Options.Copy();
        string error = next.Edit(cmd, confirm);
        if (error != null) return error;
        if (!next.Valid()) return "名单内容无效，未保存";
        try { file.Write(new[] { next }); }
        catch { return "无法写入名单，请检查存档目录"; }
        GameRegistry.Apply(next);
        return "已保存，立即生效";
    }
}