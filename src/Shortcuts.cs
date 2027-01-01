using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// Keep the full Unicode paths even when the Windows system locale is not Chinese.
// The SDK defines IShellLinkW in ShObjIdl_core.h. Method order matches its vtable.
[ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellLinkW
{
    void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, IntPtr find, uint flags);
    void GetIDList(out IntPtr list);
    void SetIDList(IntPtr list);
    void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
    void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
    void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size);
    void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
    void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int size);
    void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
    void GetHotkey(out ushort key);
    void SetHotkey(ushort key);
    void GetShowCmd(out int show);
    void SetShowCmd(int show);
    void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
    void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
    void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
    void Resolve(IntPtr window, uint flags);
    void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
}

internal sealed class ShortcutFile : IDisposable
{
    readonly IShellLinkW link;
    readonly string path;

    public ShortcutFile(string path, bool create = false)
    {
        this.path = path;
        link = (IShellLinkW)Activator.CreateInstance(Type.GetTypeFromCLSID(
            new Guid("00021401-0000-0000-C000-000000000046"), true));
        if (!create)
        {
            try { ((IPersistFile)link).Load(path, 0); }
            catch { Dispose(); throw; }
        }
    }

    public string TargetPath
    {
        get { var b = new StringBuilder(32768); link.GetPath(b, b.Capacity, IntPtr.Zero, 0); return b.ToString(); }
        set => link.SetPath(value);
    }
    public string Arguments
    {
        get { var b = new StringBuilder(32768); link.GetArguments(b, b.Capacity); return b.ToString(); }
        set => link.SetArguments(value);
    }
    public string Description
    {
        get { var b = new StringBuilder(1024); link.GetDescription(b, b.Capacity); return b.ToString(); }
        set => link.SetDescription(value);
    }
    public string WorkingDirectory { set => link.SetWorkingDirectory(value); }
    public string IconPath { set => link.SetIconLocation(value, 0); }
    public void Save() => ((IPersistFile)link).Save(path, true);
    public void Dispose() => Marshal.FinalReleaseComObject(link);
}

internal static class ClientShortcuts
{
    internal static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "BiliGenshinRemote");
    internal static readonly string Installed = Path.Combine(Root, "原神攻略遥控器.exe");
    internal static string Client => Remote.ClientStartInfo(false).FileName;
    static string Taskbar => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");

    internal static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    internal static bool Stock(string target, string args) => Same(target, Client) && string.IsNullOrWhiteSpace(args);
    internal static bool Linked(string target, string args) => Same(target, Installed) && args == "--bili";
    internal static bool IsInstalled => File.Exists(Installed);
    internal static bool Current => Same(Application.ExecutablePath, Installed);
    internal static string Version => typeof(Remote).Assembly.GetName().Version.ToString(3);

    // Explicit, fixed paths only. Elevated setup never follows a user-supplied path.
    static void CheckPath(string path)
    {
        if ((Directory.Exists(path) || File.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("快捷方式或目录为重解析点，已停止。");
    }

    static void EnsureFolder(string path)
    {
        CheckPath(path);
        Directory.CreateDirectory(path);
        CheckPath(path);
    }

    static void AtomicCopy(string source, string destination)
    {
        CheckPath(source);
        CheckPath(destination);
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.Copy(source, temporary);
        try
        {
            if (Same(destination, Installed) && File.Exists(destination))
                ReplaceRunning(temporary, destination);
            else if (File.Exists(destination))
                File.Replace(temporary, destination, null);
            else
                File.Move(temporary, destination);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    internal static bool Change(string path, string backup, bool restore, bool preview = false)
    {
        if (!File.Exists(path)) return false;
        CheckPath(path);
        using (var shortcut = new ShortcutFile(path))
        {
            string target = shortcut.TargetPath, args = shortcut.Arguments;
            if (restore ? !Linked(target, args) : !Stock(target, args)) return false;
            if (preview) return true;
            EnsureFolder(Path.GetDirectoryName(backup));
            CheckPath(backup);
            if (!File.Exists(backup))
            {
                if (restore) throw new IOException("找不到原快捷方式备份。");
                File.Copy(path, backup);
            }
            using (var original = new ShortcutFile(backup))
            {
                if (!Stock(original.TargetPath, original.Arguments))
                    throw new IOException("快捷方式备份与 B 站不匹配。");
            }
            if (restore)
                AtomicCopy(backup, path);
            else
            {
                // Start with a copy to retain the Bilibili AppUserModelID and pin metadata.
                string temp = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N") + ".lnk");
                File.Copy(path, temp);
                try
                {
                    using (var edited = new ShortcutFile(temp))
                    {
                        edited.TargetPath = Installed;
                        edited.WorkingDirectory = Root;
                        edited.Arguments = "--bili";
                        edited.IconPath = Client;
                        edited.Description = "哔哩哔哩 · 原神攻略遥控器";
                        edited.Save();
                    }
                    using (var saved = new ShortcutFile(temp))
                        if (!Linked(saved.TargetPath, saved.Arguments))
                            throw new IOException("快捷方式未能保存，保留原入口。");
                    File.Replace(temp, path, null);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            return true;
        }
    }

    // Preserve separate backups and AppUserModelIDs for numbered Windows pins.
    internal static IEnumerable<KeyValuePair<string, string>> Candidates(string folder, string originals, string label)
    {
        if (String.IsNullOrEmpty(folder) || !Directory.Exists(folder)) yield break;
        if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) yield break;
        foreach (string path in Directory.GetFiles(folder, "哔哩哔哩*.lnk", SearchOption.TopDirectoryOnly))
        {
            var match = Regex.Match(Path.GetFileName(path), @"\A哔哩哔哩( \([1-9][0-9]{0,8}\))?\.lnk\z", RegexOptions.IgnoreCase);
            if (!match.Success || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) continue;
            yield return new KeyValuePair<string, string>(path, Path.Combine(originals, label + match.Groups[1].Value + ".lnk"));
        }
    }

    static IEnumerable<KeyValuePair<string, string>> Common()
    {
        string originals = Path.Combine(Root, "Originals");
        foreach (var pair in Candidates(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), originals, "Desktop"))
            yield return pair;
        foreach (var pair in Candidates(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), originals, "StartMenu"))
            yield return pair;
    }

    static IEnumerable<KeyValuePair<string, string>> Personal()
    {
        string originals = Path.Combine(Guide.Folder, "Originals");
        foreach (var pair in Candidates(Taskbar, originals, "Taskbar")) yield return pair;
        foreach (var pair in Candidates(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), originals, "UserDesktop"))
            yield return pair;
        foreach (var pair in Candidates(Environment.GetFolderPath(Environment.SpecialFolder.Programs), originals, "UserStartMenu"))
            yield return pair;
    }

    internal static bool NeedsSharedRepair()
    {
        foreach (var p in Common())
            if (Change(p.Key, p.Value, false, true)) return true;
        return false;
    }

    internal static List<KeyValuePair<string, string>> ChangeBatch(IEnumerable<KeyValuePair<string, string>> links, bool restore)
    {
        var changed = new List<KeyValuePair<string, string>>();
        try
        {
            foreach (var pair in links)
                if (Change(pair.Key, pair.Value, restore)) changed.Add(pair);
            return changed;
        }
        catch
        {
            foreach (var pair in changed) Change(pair.Key, pair.Value, !restore);
            throw;
        }
    }

    // Elevated work stays in the protected install directory and public shortcut locations.
    internal static int Shared(bool restore)
    {
        try
        {
            if (!restore && !File.Exists(Client)) return 3;
            EnsureFolder(Root);
            CheckPath(Installed);
            if (!restore && !Current)
            {
                if (File.Exists(Installed) && FileVersionInfo.GetVersionInfo(Installed).ProductName != Application.ProductName)
                    return 4;
                AtomicCopy(Application.ExecutablePath, Installed);
            }
            ChangeBatch(Common(), restore);
            if (restore && File.Exists(Installed))
            {
                if (FileVersionInfo.GetVersionInfo(Installed).ProductName != Application.ProductName) return 4;
                // The running copy may be locked. Never queue deletion of a future installation.
                try { File.Delete(Installed); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    var retired = Path.Combine(Root, "retired-" + Guid.NewGuid().ToString("N") + ".exe");
                    File.Move(Installed, retired);
                    if (!MoveFileEx(retired, null, 4)) return 5;
                }
            }
            return 0;
        }
        catch (Exception) { return 2; }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool MoveFileEx(string from, string to, int flags);

    // Both paths are in the protected install directory. Windows can rename a
    // running image even when it cannot overwrite it. Keep the old image until
    // the rename succeeds; a locked retired copy is removed on reboot.
    internal static void ReplaceRunning(string staged, string installed)
    {
        CheckPath(staged);
        CheckPath(installed);
        string old = Path.Combine(Path.GetDirectoryName(installed), "retired-" + Guid.NewGuid().ToString("N") + ".exe");
        try
        {
            try { File.Replace(staged, installed, old); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                if (File.Exists(old) || !File.Exists(staged)) throw;
                File.Move(installed, old);
                File.Move(staged, installed);
            }
        }
        catch
        {
            if (!File.Exists(installed) && File.Exists(old)) File.Move(old, installed);
            throw;
        }
        try { File.Delete(old); }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            if (Same(installed, Installed)) MoveFileEx(old, null, 4);
        }
    }

    internal static int RepairPersonal() => ChangeBatch(Personal(), false).Count;

    static void RollbackRestore(List<KeyValuePair<string, string>> restored)
    {
        if (restored != null && IsInstalled) ChangeBatch(restored, false);
    }

    internal static int Configure(bool restore)
    {
        List<KeyValuePair<string, string>> restored = null;
        try
        {
            if (restore) restored = ChangeBatch(Personal(), true);
            var info = new ProcessStartInfo(Application.ExecutablePath, restore ? "--restore-shared" : "--install-shared")
            {
                UseShellExecute = true, Verb = "runas", WorkingDirectory = Application.StartupPath
            };
            using (var child = Process.Start(info))
            {
                child.WaitForExit();
                if (child.ExitCode != 0)
                {
                    if (child.ExitCode != 5) RollbackRestore(restored);
                    return child.ExitCode;
                }
            }
            if (!restore)
            {
                try { RepairPersonal(); }
                catch (Exception) { return 6; }
            }
            return 0;
        }
        catch (Exception ex)
        {
            try { RollbackRestore(restored); } catch (Exception) { }
            var win = ex as System.ComponentModel.Win32Exception;
            return win != null && win.NativeErrorCode == 1223 ? 1 : 2;
        }
    }
}

internal static class StartupIdentity
{
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool GetTokenInformation(IntPtr handle, int type, out int value, int size, out int returned);

    internal static string SafeArguments(string[] args)
    {
        var safe = new List<string> { "--from-explorer" };
        foreach (var flag in new[] { "--bili", "--tray", "--manage", "--panel-only", "--setup" })
            if (Array.IndexOf(args, flag) >= 0) safe.Add(flag);
        return string.Join(" ", safe);
    }

    // Only a split, elevated token should be sent back through Explorer.
    // A non-null reason is shown when offering elevated integration or basic keys.
    internal static string FallbackReason(int tokenKind, bool uacOff, bool builtin, bool retried)
    {
        if (tokenKind == 2) // TokenElevationTypeFull
            return retried ? "重启后仍为管理员权限，请检查程序和快捷方式的「以管理员身份运行」。" : null;
        if (uacOff) return "检测到 UAC 已关闭，当前桌面无法切换到普通权限。";
        if (builtin) return "当前使用内置管理员账户，桌面没有普通权限会话。";
        return tokenKind == 0 ? "无法读取 Windows 权限信息，当前进程仍以管理员权限运行。" :
            "当前桌面未提供可用的普通权限会话。";
    }

    static bool UacDisabled()
    {
        try
        {
            return Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
                "EnableLUA", null) is int value && value == 0;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is IOException)
        {
            return false;
        }
    }

    internal static string RestartNormally(string[] args)
    {
        using (var identity = WindowsIdentity.GetCurrent())
        {
            if (!GetTokenInformation(identity.Token, 18, out int kind, sizeof(int), out int size) || size != sizeof(int))
                kind = 0;
            string reason = FallbackReason(kind, kind != 2 && UacDisabled(),
                identity.User?.IsWellKnown(WellKnownSidType.AccountAdministratorSid) == true,
                Array.IndexOf(args, "--from-explorer") >= 0);
            if (reason != null) return reason;
        }
        try
        {
            // Ask the desktop's existing Explorer instance, not a second elevated process.
            dynamic all = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"), true));
            object desktop = 0, root = null;
            int hwnd;
            dynamic explorer = all.FindWindowSW(ref desktop, ref root, 8, out hwnd, 1);
            explorer.Document.Application.ShellExecute(Application.ExecutablePath,
                SafeArguments(args), Application.StartupPath, "open", 1);
            return null;
        }
        catch (Exception)
        {
            return "资源管理器未能以普通权限重启遥控器，请从桌面普通双击程序。";
        }
    }
}
