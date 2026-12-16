using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace CoCHD
{
    struct DisplayMode
    {
        public int Width, Height, Hz;
        public override string ToString() { return Width + " × " + Height; }
    }

    /// <summary>Display modes of the primary monitor - the same choice CoCHD.asi makes for "auto".</summary>
    static class Display
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE dm);

        const int ENUM_CURRENT_SETTINGS = -1;

        static IEnumerable<DEVMODE> Raw()
        {
            for (int i = 0; ; i++)
            {
                var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
                if (!EnumDisplaySettings(null, i, ref dm))
                    yield break;
                yield return dm;
            }
        }

        public static DisplayMode Current()
        {
            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
            EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm);
            return new DisplayMode { Width = dm.dmPelsWidth, Height = dm.dmPelsHeight, Hz = dm.dmDisplayFrequency };
        }

        /// <summary>The launcher's list, largest first, including the monitor's 32-bit modes.</summary>
        public static List<DisplayMode> Modes()
        {
            return Raw().Where(d => d.dmBitsPerPel == 32 && d.dmPelsWidth >= 800 && d.dmPelsWidth <= 16384 &&
                                    d.dmPelsHeight >= 480 && d.dmPelsHeight <= 16384)
                .GroupBy(d => new { d.dmPelsWidth, d.dmPelsHeight })
                .Select(g => new DisplayMode { Width = g.Key.dmPelsWidth, Height = g.Key.dmPelsHeight, Hz = g.Max(x => x.dmDisplayFrequency) })
                .OrderByDescending(m => m.Width * m.Height).ThenByDescending(m => m.Width)
                .ToList();
        }

        /// <summary>What "auto" renders at: the monitor's current resolution.</summary>
        public static DisplayMode Auto()
        {
            return Current();
        }
    }

    /// <summary>The speaker setup Windows reports to DirectSound - FMOD Ex mixes the game's 3D sound for it.</summary>
    static class Speakers
    {
        [ComImport, Guid("279AFA83-4981-11CE-A521-0020AF0BE560"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDirectSound
        {
            void CreateSoundBuffer();
            void GetCaps();
            void DuplicateSoundBuffer();
            void SetCooperativeLevel();
            void Compact();
            [PreserveSig] int GetSpeakerConfig(out uint config);
        }

        [DllImport("dsound.dll")]
        static extern int DirectSoundCreate(IntPtr guid, out IDirectSound ds, IntPtr outer);

        /// <summary>Text key of the configuration (spk_stereo, spk_51, ...), or null if unknown.</summary>
        public static string Config()
        {
            try
            {
                IDirectSound ds;
                uint cfg;
                if (DirectSoundCreate(IntPtr.Zero, out ds, IntPtr.Zero) != 0 || ds == null)
                    return null;
                try
                {
                    if (ds.GetSpeakerConfig(out cfg) != 0)
                        return null;
                }
                finally
                {
                    Marshal.ReleaseComObject(ds);
                }
                switch (cfg & 0xFF)
                {
                    case 1: return "spk_headphone";
                    case 2: return "spk_mono";
                    case 3: return "spk_quad";
                    case 4: return "spk_stereo";
                    case 5: return "spk_surround";
                    case 6: case 9: return "spk_51";
                    case 7: case 8: return "spk_71";
                    default: return null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    /// <summary>Is a gamepad connected that CoCHD.asi will use: XInput, or a DualShock 4 / DualSense (HID)?</summary>
    static class Gamepad
    {
        public enum Kind { None, Xbox, PlayStation }

        public static Kind Detect()
        {
            if (Connected())
                return Kind.Xbox;
            return PlayStationConnected() ? Kind.PlayStation : Kind.None;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID, ProductID, VersionNumber; }

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(Microsoft.Win32.SafeHandles.SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr parent, int flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid guid, int index, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, int size, out int required, IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sa, uint disposition, uint flags, IntPtr template);

        // DualShock 4 (v1, v2, wireless adapter), DualSense, DualSense Edge - the same list as CoCHD.asi
        static readonly ushort[] SonyPads = { 0x05C4, 0x09CC, 0x0BA0, 0x0CE6, 0x0DF2 };

        static bool PlayStationConnected()
        {
            Guid guid;
            try { HidD_GetHidGuid(out guid); } catch (Exception) { return false; }
            IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12 /* PRESENT | DEVICEINTERFACE */);
            if (set == new IntPtr(-1))
                return false;
            try
            {
                var data = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                IntPtr detail = Marshal.AllocHGlobal(2048);
                try
                {
                    for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref data); i++)
                    {
                        // SP_DEVICE_INTERFACE_DETAIL_DATA_W: cbSize is 8 on 64-bit, 6 on 32-bit processes
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        int required;
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref data, detail, 2048, out required, IntPtr.Zero))
                            continue;
                        string path = Marshal.PtrToStringUni(detail + 4);
                        using (var h = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                        {
                            if (h.IsInvalid)
                                continue;
                            var at = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES)) };
                            if (HidD_GetAttributes(h, ref at) && at.VendorID == 0x054C && Array.IndexOf(SonyPads, at.ProductID) >= 0)
                                return true;
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(detail);
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }
            return false;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct XINPUT_STATE
        {
            public uint dwPacketNumber;
            public ushort wButtons;
            public byte bLeftTrigger, bRightTrigger;
            public short sThumbLX, sThumbLY, sThumbRX, sThumbRY;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        static extern int GetState14(int index, out XINPUT_STATE state);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        static extern int GetState910(int index, out XINPUT_STATE state);

        public static bool Connected()
        {
            for (int i = 0; i < 4; i++)
            {
                XINPUT_STATE s;
                try
                {
                    if (GetState14(i, out s) == 0)
                        return true;
                }
                catch (DllNotFoundException)
                {
                    try
                    {
                        if (GetState910(i, out s) == 0)
                            return true;
                    }
                    catch (DllNotFoundException)
                    {
                        return false;
                    }
                }
            }
            return false;
        }
    }

    static class NativeMethods
    {
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hwnd, int how);

        /// <summary>Shows a window minimized on the taskbar without taking the focus (SW_SHOWMINNOACTIVE).</summary>
        public static void ShowMinimizedQuietly(IntPtr hwnd) { ShowWindow(hwnd, 7); }

        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr hwnd);

        /// <summary>
        /// Restores a window that is minimized (SW_RESTORE). After ShowMinimizedQuietly, WinForms still takes the window
        /// for hidden, so its own Show leaves it minimized.
        /// </summary>
        public static void RestoreIfMinimized(IntPtr hwnd) { if (IsIconic(hwnd)) ShowWindow(hwnd, 9); }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr OpenEventW(int access, bool inherit, string name);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);

        /// <summary>
        /// True when CoCHD.asi in the process marked itself: Local\CoCHD.loaded.&lt;pid&gt; when Windows loaded it,
        /// Local\CoCHD.started.&lt;pid&gt; once its fixes run (src\asi\cochd.c, mark_running). A marker that this
        /// launcher may not open (a game with admin rights) still exists. CoCHD.asi before 0.6.9 makes none.
        /// </summary>
        public static bool HookMarked(int pid, string what)
        {
            var handle = OpenEventW(0x00100000 /* SYNCHRONIZE */, false, @"Local\CoCHD." + what + "." + pid);
            if (handle != IntPtr.Zero)
            {
                CloseHandle(handle);
                return true;
            }
            return Marshal.GetLastWin32Error() == 5;      // ERROR_ACCESS_DENIED
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32W
        {
            public int dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public int th32ModuleID, cntThreads, th32ParentProcessID, pcPriClassBase, dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateToolhelp32Snapshot(int flags, int pid);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool Process32FirstW(IntPtr snapshot, ref PROCESSENTRY32W entry);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool Process32NextW(IntPtr snapshot, ref PROCESSENTRY32W entry);

        /// <summary>"name (id)" of the program that started process <paramref name="pid"/>, or "unknown".</summary>
        public static string ParentOf(int pid)
        {
            var snapshot = CreateToolhelp32Snapshot(2 /* TH32CS_SNAPPROCESS */, 0);
            if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1))
                return "unknown";
            try
            {
                var names = new Dictionary<int, string>();
                int parent = -1;
                var e = new PROCESSENTRY32W { dwSize = Marshal.SizeOf(typeof(PROCESSENTRY32W)) };
                for (bool ok = Process32FirstW(snapshot, ref e); ok; ok = Process32NextW(snapshot, ref e))
                {
                    names[e.th32ProcessID] = e.szExeFile;
                    if (e.th32ProcessID == pid)
                        parent = e.th32ParentProcessID;
                }
                string name;
                return parent < 0 ? "unknown" : (names.TryGetValue(parent, out name) ? name : "a program that has exited") + " (" + parent + ")";
            }
            finally
            {
                CloseHandle(snapshot);
            }
        }

        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int pid);

        [DllImport("psapi.dll", SetLastError = true)]
        static extern bool EnumProcessModulesEx(IntPtr process, [Out] IntPtr[] modules, int size, out int needed, int filter);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetDllDirectoryW(int length, System.Text.StringBuilder buffer);

        /// <summary>
        /// The DLL folder this process set (SetDllDirectory), "" for none. A program it starts directly gets its DLL
        /// search path from it, which can put Windows' own DLLs before the game's (#184).
        /// </summary>
        public static string DllDirectory()
        {
            try
            {
                var buffer = new System.Text.StringBuilder(1024);
                return GetDllDirectoryW(buffer.Capacity, buffer) > 0 ? buffer.ToString() : "";
            }
            catch (EntryPointNotFoundException) { return ""; }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(int access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetProcessMitigationPolicy(IntPtr process, int policy, out int flags, UIntPtr size);

        /// <summary>
        /// How Windows picks the DLLs of a process (its image load policy). "prefers Windows' own DLLs" makes it load
        /// System32's dinput8.dll and d3dx9_28.dll instead of the game's, and then the fixes don't load (#184).
        /// </summary>
        public static string ImageLoadPolicy(int pid)
        {
            var handle = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
            if (handle == IntPtr.Zero)
                return "could not be read (error " + Marshal.GetLastWin32Error() + ")";
            try
            {
                int flags;
                if (!GetProcessMitigationPolicy(handle, 10 /* ProcessImageLoadPolicy */, out flags, new UIntPtr(4)))
                    return "could not be read (error " + Marshal.GetLastWin32Error() + ")";
                if (flags == 0)
                    return "normal";
                var parts = new List<string>();
                if ((flags & 1) != 0)
                    parts.Add("no DLLs from other computers");
                if ((flags & 2) != 0)
                    parts.Add("no low-integrity DLLs");
                if ((flags & 4) != 0)
                    parts.Add("prefers Windows' own DLLs");
                return string.Join(", ", parts.ToArray()) + " (0x" + flags.ToString("X") + ")";
            }
            catch (EntryPointNotFoundException) { return "not available on this Windows"; }
            finally { CloseHandle(handle); }
        }

        [DllImport("psapi.dll", CharSet = CharSet.Unicode)]
        static extern int GetModuleFileNameExW(IntPtr process, IntPtr module, System.Text.StringBuilder name, int size);

        /// <summary>The files of the DLLs a process has loaded, also of a 32-bit process from this 64-bit one.
        /// Empty if they can't be read.</summary>
        public static string[] ModulesOf(System.Diagnostics.Process process)
        {
            var names = new System.Collections.Generic.List<string>();
            try
            {
                int needed;
                var modules = new IntPtr[1024];
                if (EnumProcessModulesEx(process.Handle, modules, modules.Length * IntPtr.Size, out needed, 3))
                {
                    var name = new System.Text.StringBuilder(1024);
                    for (int i = 0; i < Math.Min(needed / IntPtr.Size, modules.Length); i++)
                        if (GetModuleFileNameExW(process.Handle, modules[i], name, name.Capacity) > 0)
                            names.Add(name.ToString());
                }
            }
            catch (Exception) { }
            return names.ToArray();
        }
    }
}
