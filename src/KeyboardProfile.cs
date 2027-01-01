using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// Enumerate capabilities only. No Raw Input key stream, device identifiers on disk or network lookups.
internal sealed class KeyboardProfile
{
    internal readonly bool Compact;
    internal readonly string Reason;
    KeyboardProfile(bool compact, string reason) { Compact = compact; Reason = reason; }

    [StructLayout(LayoutKind.Sequential)]
    struct Device { public IntPtr Handle; public uint Type; }

    [StructLayout(LayoutKind.Sequential)]
    struct Info
    {
        public uint Size, Type, KeyboardType, Subtype, Mode, Functions, Indicators, Keys;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Property { public Guid Format; public uint Id; }

    [DllImport("user32.dll")]
    static extern uint GetRawInputDeviceList([Out] Device[] items, ref uint count, uint size);

    [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", ExactSpelling = true)]
    static extern uint ReadInfo(IntPtr handle, uint command, ref Info data, ref uint size);

    [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    static extern uint ReadPath(IntPtr handle, uint command, StringBuilder data, ref uint size);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern uint CM_Locate_DevNodeW(out uint node, string path, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern uint CM_Get_DevNode_PropertyW(uint node, ref Property key, out uint type,
        [Out] byte[] data, ref uint size, uint flags);

    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_Parent(out uint parent, uint node, uint flags);

    [DllImport("powrprof.dll")]
    static extern int PowerDeterminePlatformRole();

    // A gaming mouse may advertise a second keyboard interface. Check the parent product description too.
    static string Product(IntPtr handle)
    {
        uint size = 1024;
        var path = new StringBuilder((int)size);
        if (ReadPath(handle, 0x20000007, path, ref size) == uint.MaxValue) return "";
        string[] parts = path.ToString().Split('#');
        if (parts.Length < 4 || parts[0].Length < 5) return "";
        string instance = parts[0].Substring(4) + "\\" + parts[1] + "\\" + parts[2];
        uint node;
        if (CM_Locate_DevNodeW(out node, instance, 0) != 0) return "";
        var property = new Property { Format = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), Id = 4 };
        var buffer = new byte[512];
        for (int depth = 0; depth < 3; depth++)
        {
            size = (uint)buffer.Length;
            uint type, parent;
            if (CM_Get_DevNode_PropertyW(node, ref property, out type, buffer, ref size, 0) == 0 && type == 18 && size > 2)
                return Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd('\0');
            if (CM_Get_Parent(out parent, node, 0) != 0) break;
            node = parent;
        }
        return "";
    }

    internal static int Classify(string name, uint count)
    {
        if (Regex.IsMatch(name, @"mouse|鼠标|touchpad|gamepad|controller|手柄", RegexOptions.IgnoreCase)) return -1;
        if (Regex.IsMatch(name, @"compact|紧凑|(?<!\d)(60|65|68|70|75)\s*%|(?<!\d)(6[0-9]|7[0-9]|8[0-6])\s*(键|keys?\b)", RegexOptions.IgnoreCase)) return 2;
        if (Regex.IsMatch(name, @"full[- ]?size|全尺寸|\bTKL\b|(?<!\d)80\s*%|(?<!\d)(87|104|105|108)\s*(键|keys?\b)", RegexOptions.IgnoreCase)) return 1;
        // Many HID drivers report a generic key count regardless of its physical layout.
        if (count >= 58 && count <= 86) return 2;
        if (count == 87 || (count >= 103 && count <= 108)) return 1;
        return 0;
    }

    internal static KeyboardProfile Choose(IEnumerable<int> kinds, bool portable)
    {
        var observed = new HashSet<int>(kinds);
        if (observed.Contains(1) && observed.Contains(2)) return new KeyboardProfile(false, "检测到不同布局，暂用标准键位");
        if (observed.Contains(1)) return new KeyboardProfile(false, "检测到标准布局，使用导航键");
        if (observed.Contains(2)) return new KeyboardProfile(true, "检测到紧凑布局，使用字母组合键");
        if (portable) return new KeyboardProfile(true, "便携电脑，推测使用紧凑布局");
        return new KeyboardProfile(false, "无法确认物理布局，沿用标准键位");
    }

    internal static KeyboardProfile Detect()
    {
        var kinds = new List<int>();
        bool portable = false;
        try
        {
            int role = PowerDeterminePlatformRole();
            portable = role == 2 || role == 8;
            uint count = 0, stride = (uint)Marshal.SizeOf(typeof(Device));
            if (GetRawInputDeviceList(null, ref count, stride) == 0 && count > 0 && count <= 512)
            {
                var devices = new Device[count];
                uint n = GetRawInputDeviceList(devices, ref count, stride);
                for (int i = 0; n <= devices.Length && i < n; i++)
                {
                    var device = devices[i];
                    if (device.Type != 1) continue;
                    uint size = (uint)Marshal.SizeOf(typeof(Info));
                    var info = new Info { Size = size };
                    if (ReadInfo(device.Handle, 0x2000000b, ref info, ref size) == uint.MaxValue) continue;
                    kinds.Add(Classify(Product(device.Handle), info.Keys));
                }
            }
        }
        catch (EntryPointNotFoundException) { }
        catch (DllNotFoundException) { }
        return Choose(kinds, portable);
    }
}
