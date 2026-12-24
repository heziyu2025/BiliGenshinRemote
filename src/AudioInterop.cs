using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

// Only per-application render sessions. No audio endpoint volume interface is used.
interface IGameSound : IDisposable
{
    string Key { get; }

    string Instance { get; }

    int Pid { get; }

    float Read();
    bool Muted { get; }

    int State { get; }

    void SetLevel(float level);
}

static class SessionMixer
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    sealed class DeviceEnumerator
    {
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices
    {
        void EnumAudioEndpoints(int flow, int mask, out IDeviceList devices);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceList
    {
        void GetCount(out uint count);
        void Item(uint index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        void Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object service);
        void OpenPropertyStore(int mode, out IntPtr properties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessionManager2
    {
        void GetAudioSessionControl(IntPtr id, uint flags, out IntPtr control);
        void GetSimpleAudioVolume(IntPtr id, uint flags, out IntPtr volume);
        void GetSessionEnumerator(out ISessions sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions
    {
        void GetCount(out int count);
        void GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IControl2
    {
        void GetState(out int state);
        void GetDisplayName(out IntPtr name);
        void SetDisplayName(IntPtr name, IntPtr context);
        void GetIconPath(out IntPtr path);
        void SetIconPath(IntPtr path, IntPtr context);
        void GetGroupingParam(out Guid id);
        void SetGroupingParam(ref Guid id, IntPtr context);
        void RegisterAudioSessionNotification(IntPtr notify);
        void UnregisterAudioSessionNotification(IntPtr notify);
        void GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string instance);
        [PreserveSig]
        int GetProcessId(out int pid);
        [PreserveSig]
        int IsSystemSoundsSession();
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        void SetMasterVolume(float value, IntPtr context);
        void GetMasterVolume(out float value);
        void SetMute(int mute, IntPtr context);
        void GetMute(out int mute);
    }

    static void Release(object value)
    {
        if (value != null && Marshal.IsComObject(value))
            Marshal.ReleaseComObject(value);
    }

    public static string GameName(string processName)
    {
        switch ((processName ?? "").ToLowerInvariant())
        {
            case "yuanshen":
            case "genshinimpact":
                return "原神";
            case "starrail":
                return "星铁";
            case "endfield":
                return "终末地";
            default:
                return null;
        }
    }

    public static bool IsGame(string name) => GameName(name) != null;
    static readonly int login = Login();
    static int Login()
    {
        using (var p = Process.GetCurrentProcess())
            return p.SessionId;
    }

    static bool IsGameProcess(int pid)
    {
        try
        {
            using (var p = Process.GetProcessById(pid))
                return p.SessionId == login && IsGame(p.ProcessName);
        }
        catch
        {
            return false;
        }
    }

    public static Dictionary<int, string> Games()
    {
        var ids = new Dictionary<int, string>();
        foreach (var p in Process.GetProcesses())
            using (p)
            {
                try
                {
                    string game = GameName(p.ProcessName);
                    if (game != null && p.SessionId == login)
                        ids[p.Id] = game;
                }
                catch
                {
                }
            }

        return ids;
    }

    sealed class Channel : IGameSound
    {
        object token;
        IControl2 control;
        ISimpleAudioVolume volume;
        public string Key { get; private set; }
        public string Instance { get; private set; }
        public int Pid { get; private set; }

        public Channel(object raw, IControl2 info, int pid, string device)
        {
            string id, instance;
            info.GetSessionIdentifier(out id);
            info.GetSessionInstanceIdentifier(out instance);
            if (String.IsNullOrEmpty(id) || String.IsNullOrEmpty(instance))
                throw new InvalidOperationException();
            token = raw;
            control = info;
            volume = (ISimpleAudioVolume)raw;
            Pid = pid;
            Key = device + "|" + id;
            Instance = device + "|" + instance;
            game = IsGameProcess(pid);
        }

        public int State
        {
            get
            {
                int state;
                control.GetState(out state);
                return state;
            }
        }

        public bool Muted
        {
            get
            {
                int muted;
                volume.GetMute(out muted);
                return muted != 0;
            }
        }

        public float Read()
        {
            float value;
            volume.GetMasterVolume(out value);
            if (!(value >= 0 && value <= 1))
                throw new InvalidOperationException();
            return value;
        }

        public void SetLevel(float level)
        {
            int pid;
            if (!(level >= 0 && level <= 1) || control.GetProcessId(out pid) != 0 || pid != Pid || control.IsSystemSoundsSession() != 1)
                throw new InvalidOperationException("无法确认游戏音频会话");
            // An existing channel may outlive the game by a moment. Only that same channel
            // may receive its saved level during shutdown, never another process's channel.
            if (!game)
                throw new InvalidOperationException("只允许调节支持的游戏");
            volume.SetMasterVolume(level, IntPtr.Zero);
        }

        readonly bool game;
        public void Dispose()
        {
            var raw = token;
            token = null;
            control = null;
            volume = null;
            Release(raw);
        }
    }

    // Caller owns the returned session handles. Non-target sessions are immediately released.
    public static List<IGameSound> Open(HashSet<int> processIds)
    {
        var result = new List<IGameSound>();
        if (processIds.Count == 0)
            return result;
        object endpoints = null;
        IDeviceList devices = null;
        try
        {
            endpoints = new DeviceEnumerator();
            ((IDevices)endpoints).EnumAudioEndpoints(0, 1, out devices);
            uint count;
            devices.GetCount(out count);
            int good = 0;
            for (uint i = 0; i < count; i++)
            {
                IDevice device = null;
                object service = null;
                ISessions sessions = null;
                try
                {
                    devices.Item(i, out device);
                    string deviceId;
                    device.GetId(out deviceId);
                    var id = typeof(ISessionManager2).GUID;
                    device.Activate(ref id, 23, IntPtr.Zero, out service);
                    ((ISessionManager2)service).GetSessionEnumerator(out sessions);
                    int n;
                    sessions.GetCount(out n);
                    good++;
                    for (int j = 0; j < n; j++)
                    {
                        object raw = null;
                        try
                        {
                            sessions.GetSession(j, out raw);
                            var c = (IControl2)raw;
                            int pid, state;
                            if (c.GetProcessId(out pid) != 0 || !processIds.Contains(pid) || c.IsSystemSoundsSession() != 1)
                                continue;
                            c.GetState(out state);
                            if (state == 2)
                                continue;
                            var s = new Channel(raw, c, pid, deviceId);
                            result.Add(s);
                            raw = null;
                        }
                        catch (COMException)
                        {
                        }
                        catch (InvalidCastException)
                        {
                        }
                        catch (InvalidOperationException)
                        {
                        }
                        finally
                        {
                            Release(raw);
                        }
                    }
                }
                catch (COMException)
                {
                }
                catch (InvalidCastException)
                {
                }
                finally
                {
                    Release(sessions);
                    Release(service);
                    Release(device);
                }
            }

            if (count > 0 && good == 0)
                throw new InvalidOperationException("无法读取 Windows 音量混合器");
            return result;
        }
        catch
        {
            foreach (var channel in result)
                channel.Dispose();
            throw;
        }
        finally
        {
            Release(devices);
            Release(endpoints);
        }
    }
}
