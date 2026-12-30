using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Two generations, on the same volume, so an interrupted save never truncates the previous one.
sealed class LocalFile
{
    readonly JavaScriptSerializer json = new JavaScriptSerializer
    {
        MaxJsonLength = 32 * 1024 * 1024
    };
    public readonly string PathName;
    bool broken;
    public string Warning = "";
    public LocalFile(string path)
    {
        PathName = path;
    }

    public T[] Read<T>(Func<T, bool> valid)
        where T : class
    {
        var files = new[]
        {
            PathName,
            PathName + ".bak"
        };
        foreach (var path in files)
        {
            if (!File.Exists(path))
                continue;
            try
            {
                var items = json.Deserialize<T[]>(File.ReadAllText(path, Encoding.UTF8));
                if (items == null || items.Any(x => x == null || !valid(x)))
                    throw new InvalidDataException();
                if (path != PathName)
                    Warning = "已从备份恢复 " + Path.GetFileName(PathName);
                return items;
            }
            catch
            {
                if (path == PathName)
                    broken = true;
            }
        }

        if (broken)
            Warning = "存档无法读取，原文件将单独保留";
        return new T[0];
    }

    public void Write(object rows)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(PathName));
        Directory.CreateDirectory(dir);
        // Never truncate a pre-existing, predictable temp path when running as administrator.
        var tmp = Path.Combine(dir, Path.GetRandomFileName());
        var bytes = new UTF8Encoding(false).GetBytes(json.Serialize(rows));
        var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream)
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(PathName))
            {
                string previous = broken ? PathName + ".invalid-" + DateTime.Now.ToString("yyyyMMddHHmmssfff") : PathName + ".bak";
                File.Replace(tmp, PathName, previous, true);
            }
            else
                File.Move(tmp, PathName);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        broken = false;
    }
}

sealed class Entry
{
    public string bv { get; set; }
    public string cid { get; set; }
    public int p { get; set; }
    public string title { get; set; }
    public string part { get; set; }
    public string owner { get; set; }
    public string uploader { get; set; }
    public double sec { get; set; }
    public double len { get; set; }
    public string stamp { get; set; }
    public bool paused { get; set; }
    public bool visible { get; set; }
    public double? anchor { get; set; }
    public bool pinned { get; set; }

    RouteLabel label;
    [ScriptIgnore]
    public RouteLabel Label => label ?? (label = RouteLabel.Parse(part));

    [ScriptIgnore]
    public string Id => bv + "_" + cid;

    [ScriptIgnore]
    public bool Valid => GameRegistry.Supports(owner) && Stored;
    [ScriptIgnore]
    internal bool Stored => SupportOptions.Uid(owner) && (uploader ?? "").Length <= 64 && GoodBv(bv) && GoodId(cid) && p >= 1 && p < 10000 && len > 0 && len < 999999 && sec >= 0 && sec <= len + 1 && (title ?? "").Length < 512 && (part ?? "").Length < 512;

    public static bool GoodBv(string s) => Regex.IsMatch(s ?? "", @"\ABV[A-Za-z0-9]{10}\z");
    public static bool GoodId(string s) => Regex.IsMatch(s ?? "", @"\A[1-9][0-9]{0,14}\z");
    public static string Clock(double n)
    {
        n = Math.Floor(Math.Max(0, Math.Min(999999, n)));
        return (n >= 3600 ? ((int)n / 3600) + ":" : "") + TimeSpan.FromSeconds(n).ToString(@"mm\:ss");
    }

    [ScriptIgnore]
    public string Progress => Clock(sec) + " / " + Clock(len);

    [ScriptIgnore]
    public bool Watched => !String.IsNullOrEmpty(stamp);

    public Entry Copy() => (Entry)MemberwiseClone();
}

sealed class Library
{
    readonly LocalFile file;
    readonly List<Entry> list;
    public int Revision { get; private set; }

    DateTime lastWrite = DateTime.MinValue;
    bool dirty, protect;
    string active = "";
    public string Error = "";
    public string Recovery => file.Warning;

    public Library(string path)
    {
        file = new LocalFile(path);
        list = file.Read<Entry>(e => e.Stored).GroupBy(x => x.Id).Select(g => g.First()).ToList();
        foreach (var e in list)
        {
            if (!(e.anchor >= 0 && e.anchor <= e.len))
            {
                e.anchor = null;
                e.pinned = false;
            }
        }
    }

    public Entry[] Rows() => list.ToArray();
    public Entry Find(string id) => list.Find(e => e.Id == id);
    public bool Sample(Entry fresh, bool manual = false)
    {
        if (fresh == null || !fresh.Valid || (!manual && !fresh.visible))
        {
            if (fresh == null || !fresh.Valid)
                active = "";
            return false;
        }

        var e = fresh.Copy();
        var prior = Find(e.Id);
        if (prior != null && prior.owner != fresh.owner) return false;
        bool opening = active != e.Id;
        if (opening)
        {
            active = e.Id;
            protect = prior != null && prior.sec > e.sec + 5;
        }

        if (!manual && protect && e.sec < 12 && prior != null && e.sec < prior.sec - 5)
            return false;
        e.anchor = prior?.anchor;
        e.pinned = prior != null && prior.pinned;
        if (manual)
        {
            e.anchor = e.sec;
            e.pinned = true;
        }
        else if (!e.pinned)
        {
            // Preserve a previous point after an automatic reset or a large backward seek.
            if (prior != null && prior.sec - e.sec > (protect ? 5 : 20))
                e.anchor = Math.Max(prior.sec, e.anchor ?? 0);
            if (e.anchor != null && e.sec >= e.anchor - .5)
                e.anchor = null;
        }

        protect = false;
        if (!manual && prior != null && Math.Abs(prior.sec - e.sec) < 0.4 && prior.paused == e.paused && prior.p == e.p && prior.title == e.title && prior.part == e.part && (!opening || prior == list[0]))
            return false;
        if (prior != null)
            list.Remove(prior);
        e.stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        list.Insert(0, e);
        Revision++;
        dirty = true;
        if (manual || e.paused || prior == null || opening)
            Flush();
        return true;
    }

    public void SaveIfDue()
    {
        if ((DateTime.UtcNow - lastWrite).TotalSeconds >= 3)
            Flush();
    }

    public void Flush()
    {
        if (!dirty)
            return;
        lastWrite = DateTime.UtcNow;
        try
        {
            file.Write(list);
            dirty = false;
            Error = "";
        }
        catch
        {
            Error = "保存失败，请检查磁盘和文件权限";
        }
    }
}
