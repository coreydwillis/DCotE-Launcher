// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace CoCHD
{
    [Flags]
    public enum PadButtons
    {
        None  = 0,
        Up    = 1 << 0,
        Down  = 1 << 1,
        Left  = 1 << 2,
        Right = 1 << 3,
        A     = 1 << 4,
        B     = 1 << 5,
        LB    = 1 << 6,
        RB    = 1 << 7,
        Start = 1 << 8,
        X     = 1 << 9,
        Y     = 1 << 10,
        Back  = 1 << 11,
    }

    public struct PadState
    {
        public bool Connected;
        public bool IsPlayStation;
        public bool IsNintendo;
        public string DeviceName;
        public PadButtons Buttons;
        public float LX;
        public float LY;
    }

    /// <summary>XInput and Sony HID (DS4/DualSense over USB and Bluetooth) detection and polling.</summary>
    public static class Pad
    {
        [StructLayout(LayoutKind.Sequential)]
        struct XINPUT_STATE
        {
            public uint dwPacketNumber;
            public ushort wButtons;
            public byte bLeftTrigger, bRightTrigger;
            public short sThumbLX, sThumbLY, sThumbRX, sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct HIDD_ATTRIBUTES
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        const int DIGCF_PRESENT = 0x02;
        const int DIGCF_DEVICEINTERFACE = 0x10;
        const uint GENERIC_READ = 0x80000000;
        const uint GENERIC_WRITE = 0x40000000;
        const uint FILE_SHARE_READ = 1;
        const uint FILE_SHARE_WRITE = 2;
        const uint OPEN_EXISTING = 3;

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        static extern uint XInputGetState14(uint index, out XINPUT_STATE state);

        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetState")]
        static extern uint XInputGetState13(uint index, out XINPUT_STATE state);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        static extern uint XInputGetState91(uint index, out XINPUT_STATE state);

        [DllImport("hid.dll")]
        static extern void HidD_GetHidGuid(out Guid hidGuid);

        [DllImport("hid.dll")]
        static extern bool HidD_GetAttributes(SafeFileHandle hidDeviceObject, ref HIDD_ATTRIBUTES attributes);

        [DllImport("hid.dll")]
        static extern bool HidD_GetPreparsedData(SafeFileHandle hidDeviceObject, out IntPtr preparsedData);

        [DllImport("hid.dll")]
        static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

        [DllImport("hidparse.dll")]
        static extern int HidP_GetCaps(IntPtr preparsedData, out HIDP_CAPS capabilities);

        [DllImport("setupapi.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern IntPtr SetupDiGetClassDevsA(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, int flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

        [DllImport("setupapi.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern bool SetupDiGetDeviceInterfaceDetailA(IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr deviceInterfaceDetailData, int deviceInterfaceDetailDataSize, out int requiredSize, IntPtr deviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        const int ERROR_IO_PENDING = 997;
        const long SONY_STALE_MS = 3000;

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern SafeFileHandle CreateFileA(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadFile(SafeFileHandle handle, IntPtr buffer, uint bytesToRead, out uint bytesRead, ref NativeOverlapped overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetOverlappedResult(SafeFileHandle handle, ref NativeOverlapped overlapped, out uint bytesTransferred, bool wait);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CancelIo(SafeFileHandle handle);

        static readonly object _lock = new object();
        static Thread _sonyThread;
        static volatile bool _stop;
        static volatile bool _started;
        static bool _sonyConnected;
        static long _sonyLastReportMs;
        static string _sonyName = "";
        static bool _sonyIsNintendo;
        static PadButtons _sonyButtons;
        static float _sonyLX, _sonyLY;

        public static void Start()
        {
            if (_started) return;
            _started = true;
            _stop = false;
            _sonyThread = new Thread(SonyReaderLoop) { IsBackground = true, Name = "SonyHidReader" };
            _sonyThread.Start();
        }

        public static void Stop()
        {
            _stop = true;
            _started = false;
        }

        public static bool AnyXInputConnected()
        {
            XINPUT_STATE st;
            uint slot;
            return TryPollXInput(out st, out slot);
        }

        static bool TryPollXInput(out XINPUT_STATE state, out uint slot)
        {
            for (uint i = 0; i < 4; i++)
            {
                try
                {
                    if (XInputGetState14(i, out state) == 0) { slot = i; return true; }
                }
                catch (DllNotFoundException)
                {
                    try
                    {
                        if (XInputGetState13(i, out state) == 0) { slot = i; return true; }
                    }
                    catch (DllNotFoundException)
                    {
                        try
                        {
                            if (XInputGetState91(i, out state) == 0) { slot = i; return true; }
                        }
                        catch (Exception)
                        {
                            state = default(XINPUT_STATE);
                            slot = 0;
                            return false;
                        }
                    }
                    catch (Exception) { }
                }
                catch (Exception) { }
            }
            state = default(XINPUT_STATE);
            slot = 0;
            return false;
        }

        public static PadState Poll()
        {
            if (!_started) Start();

            XINPUT_STATE xi;
            uint slot;
            if (TryPollXInput(out xi, out slot))
            {
                PadButtons b = PadButtons.None;
                if ((xi.wButtons & 0x0001) != 0) b |= PadButtons.Up;
                if ((xi.wButtons & 0x0002) != 0) b |= PadButtons.Down;
                if ((xi.wButtons & 0x0004) != 0) b |= PadButtons.Left;
                if ((xi.wButtons & 0x0008) != 0) b |= PadButtons.Right;
                if ((xi.wButtons & 0x0010) != 0) b |= PadButtons.Start;
                if ((xi.wButtons & 0x0020) != 0) b |= PadButtons.Back;
                if ((xi.wButtons & 0x0100) != 0) b |= PadButtons.LB;
                if ((xi.wButtons & 0x0200) != 0) b |= PadButtons.RB;
                if ((xi.wButtons & 0x1000) != 0) b |= PadButtons.A;
                if ((xi.wButtons & 0x2000) != 0) b |= PadButtons.B;
                if ((xi.wButtons & 0x4000) != 0) b |= PadButtons.X;
                if ((xi.wButtons & 0x8000) != 0) b |= PadButtons.Y;
                return new PadState
                {
                    Connected = true,
                    IsPlayStation = false,
                    DeviceName = "Xbox / XInput Controller (Slot " + (slot + 1) + ")",
                    Buttons = b,
                    LX = xi.sThumbLX / 32768f,
                    LY = -xi.sThumbLY / 32768f,
                };
            }

            lock (_lock)
            {
                if (_sonyConnected)
                {
                    long ageMs = unchecked((uint)Environment.TickCount - (uint)_sonyLastReportMs);
                    if (ageMs > SONY_STALE_MS)
                    {
                        _sonyConnected = false;
                        _sonyName = "";
                        _sonyButtons = PadButtons.None;
                        _sonyLX = 0f;
                        _sonyLY = 0f;
                        return default(PadState);
                    }
                    return new PadState
                    {
                        Connected = true,
                        IsPlayStation = !_sonyIsNintendo,
                        IsNintendo = _sonyIsNintendo,
                        DeviceName = _sonyName,
                        Buttons = _sonyButtons,
                        LX = _sonyLX,
                        LY = _sonyLY,
                    };
                }
            }
            return default(PadState);
        }

        // Sony DualShock 4 / DualSense match helper (handles both USB vid_054c and Bluetooth vid&0002054c)
        public static bool IsNintendoDeviceName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string low = name.ToLowerInvariant();
            return low.Contains("nintendo") || low.Contains("switch pro") ||
                   low.Contains("pro controller") || low.Contains("joy-con") || low.Contains("joycon");
        }

        public static bool IsSwitchDevicePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string low = path.ToLowerInvariant();
            if (!low.Contains("vid_057e") && !low.Contains("vid&0002057e")) return false;
            return low.Contains("pid_2009") || low.Contains("pid&2009")
                || low.Contains("pid_2006") || low.Contains("pid&2006")
                || low.Contains("pid_2007") || low.Contains("pid&2007")
                || low.Contains("pid_200e") || low.Contains("pid&200e")
                || low.Contains("pid_2017") || low.Contains("pid&2017")
                || low.Contains("pid_2019") || low.Contains("pid&2019");
        }

        static bool IsKnownNintendoPid(ushort pid)
        {
            return pid == 0x2009 || pid == 0x2006 || pid == 0x2007
                || pid == 0x200E || pid == 0x2017 || pid == 0x2019;
        }

        static string NintendoDeviceName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "Nintendo Controller";
            string low = path.ToLowerInvariant();
            string conn = IsBluetoothPath(low) ? " (Bluetooth)" : " (USB)";
            if (low.Contains("pid_2009") || low.Contains("pid&2009")) return "Nintendo Switch Pro Controller" + conn;
            if (low.Contains("pid_200e") || low.Contains("pid&200e")) return "Nintendo Joy-Con Charging Grip" + conn;
            if (low.Contains("pid_2006") || low.Contains("pid&2006")) return "Nintendo Joy-Con (L)" + conn;
            if (low.Contains("pid_2007") || low.Contains("pid&2007")) return "Nintendo Joy-Con (R)" + conn;
            if (low.Contains("pid_2017") || low.Contains("pid&2017")) return "Nintendo SNES Controller" + conn;
            if (low.Contains("pid_2019") || low.Contains("pid&2019")) return "Nintendo N64 Controller" + conn;
            return "Nintendo Controller" + conn;
        }

        public static bool IsSonyDevicePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string low = path.ToLowerInvariant();
            if (!low.Contains("054c")) return false;
            return low.Contains("05c4") || low.Contains("09cc") || low.Contains("0ba0") ||
                   low.Contains("0ce6") || low.Contains("0df2");
        }

        public static bool IsBluetoothPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string low = path.ToLowerInvariant();
            return low.Contains("vid&0002054c") || low.Contains("vid&0002057e") || low.Contains("bth") ||
                   low.Contains("{00001124-0000-1000-8000-00805f9b34fb}");
        }

        public static string SonyDeviceName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "PlayStation Controller";
            string low = path.ToLowerInvariant();
            string conn = IsBluetoothPath(low) ? " (Bluetooth)" : " (USB)";
            if (low.Contains("0df2")) return "DualSense Edge" + conn;
            if (low.Contains("0ce6")) return "DualSense" + conn;
            if (low.Contains("09cc")) return "DualShock 4 v2" + conn;
            if (low.Contains("05c4")) return "DualShock 4 v1" + conn;
            if (low.Contains("0ba0")) return "DualShock 4 (Wireless Adapter)";
            return "PlayStation Controller" + conn;
        }

        static bool IsDualSensePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string low = path.ToLowerInvariant();
            return low.Contains("0ce6") || low.Contains("0df2");
        }

        static bool IsGamePadHandle(SafeFileHandle handle, out ushort inputReportLength)
        {
            inputReportLength = 0;
            IntPtr ppd = IntPtr.Zero;
            try
            {
                if (!HidD_GetPreparsedData(handle, out ppd) || ppd == IntPtr.Zero)
                    return false;
                HIDP_CAPS caps;
                if (HidP_GetCaps(ppd, out caps) != 0x00110000)
                    return false;
                inputReportLength = caps.InputReportByteLength;
                return caps.UsagePage == 0x01 &&
                       (caps.Usage == 0x05 || caps.Usage == 0x04);
            }
            catch (Exception) { return false; }
            finally
            {
                if (ppd != IntPtr.Zero)
                {
                    try { HidD_FreePreparsedData(ppd); } catch (Exception) { }
                }
            }
        }

        static System.Collections.Generic.List<string> FindSonyDevicePaths()
        {
            var results = new System.Collections.Generic.List<string>();
            var nintendo = new System.Collections.Generic.List<string>();
            IntPtr devs = IntPtr.Zero;
            try
            {
                Guid hidGuid;
                HidD_GetHidGuid(out hidGuid);
                devs = SetupDiGetClassDevsA(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
                if (devs == IntPtr.Zero || devs == new IntPtr(-1)) return results;

                var ifdata = new SP_DEVICE_INTERFACE_DATA();
                ifdata.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                int detailSize = 2048;
                IntPtr detailBuf = Marshal.AllocHGlobal(detailSize);
                try
                {
                    for (uint i = 0; SetupDiEnumDeviceInterfaces(devs, IntPtr.Zero, ref hidGuid, i, ref ifdata); i++)
                    {
                        Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 5);
                        int required;
                        if (!SetupDiGetDeviceInterfaceDetailA(devs, ref ifdata, detailBuf, detailSize, out required, IntPtr.Zero))
                            continue;
                        // SP_DEVICE_INTERFACE_DETAIL_DATA_A.DevicePath is a CHAR[1] immediately following the 4-byte DWORD cbSize
                        string devPath = Marshal.PtrToStringAnsi(IntPtr.Add(detailBuf, 4));
                        if (IsSonyDevicePath(devPath))
                            results.Add(devPath);
                        else if (IsSwitchDevicePath(devPath))
                            nintendo.Add(devPath);
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(detailBuf);
                }
            }
            catch (Exception) { }
            finally
            {
                if (devs != IntPtr.Zero && devs != new IntPtr(-1))
                    SetupDiDestroyDeviceInfoList(devs);
            }
            results.AddRange(nintendo);
            return results;
        }

        static bool IsKnownSonyPid(ushort pid, out bool isDualSense)
        {
            isDualSense = (pid == 0x0CE6 || pid == 0x0DF2);
            return isDualSense || pid == 0x05C4 || pid == 0x09CC || pid == 0x0BA0;
        }

        static SafeFileHandle OpenSonyDevice(out string chosenPath, out ushort chosenVid, out ushort chosenPid, out ushort chosenInputLen)
        {
            chosenPath = null;
            chosenVid = 0;
            chosenPid = 0;
            chosenInputLen = 0;
            var paths = FindSonyDevicePaths();
            SafeFileHandle fallback = null;
            string fallbackPath = null;
            ushort fallbackVid = 0;
            ushort fallbackPid = 0;
            ushort fallbackInputLen = 0;
            foreach (string path in paths)
            {
                SafeFileHandle probe = null;
                ushort vid = 0;
                ushort pid = 0;
                try
                {
                    probe = CreateFileA(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                    if (probe != null && !probe.IsInvalid)
                    {
                        var attr = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES)) };
                        bool ds;
                        if (HidD_GetAttributes(probe, ref attr))
                        {
                            bool okSony = attr.VendorID == 0x054C && IsKnownSonyPid(attr.ProductID, out ds);
                            bool okNin = attr.VendorID == 0x057E && IsKnownNintendoPid(attr.ProductID);
                            if (!okSony && !okNin)
                            {
                                probe.Dispose();
                                continue;
                            }
                            vid = attr.VendorID;
                            pid = attr.ProductID;
                        }
                    }
                }
                catch (Exception) { }
                finally
                {
                    if (probe != null) probe.Dispose();
                }

                SafeFileHandle handle = null;
                try
                {
                    handle = CreateFileA(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                    if (handle == null || handle.IsInvalid)
                    {
                        if (handle != null) handle.Dispose();
                        handle = CreateFileA(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                    }
                    if (handle == null || handle.IsInvalid)
                    {
                        if (handle != null) handle.Dispose();
                        continue;
                    }
                    ushort inputLen;
                    if (IsGamePadHandle(handle, out inputLen))
                    {
                        if (fallback != null) fallback.Dispose();
                        chosenPath = path;
                        chosenVid = vid;
                        chosenPid = pid;
                        chosenInputLen = inputLen;
                        return handle;
                    }
                    if (fallback == null)
                    {
                        fallback = handle;
                        fallbackPath = path;
                        fallbackVid = vid;
                        fallbackPid = pid;
                        fallbackInputLen = inputLen;
                    }
                    else
                    {
                        handle.Dispose();
                    }
                }
                catch (Exception)
                {
                    if (handle != null) handle.Dispose();
                }
            }
            chosenPath = fallbackPath;
            chosenVid = fallbackVid;
            chosenPid = fallbackPid;
            chosenInputLen = fallbackInputLen;
            return fallback;
        }

        static void SonyReaderLoop()
        {
            var buf = new byte[1024];
            IntPtr rawBuf = Marshal.AllocHGlobal(buf.Length);
            try
            {
            using (var ev = new ManualResetEvent(false))
            while (!_stop)
            {
                string path;
                ushort vid;
                ushort pid;
                ushort inputLen;
                SafeFileHandle handle = OpenSonyDevice(out path, out vid, out pid, out inputLen);
                if (handle == null || handle.IsInvalid || string.IsNullOrEmpty(path))
                {
                    if (handle != null) handle.Dispose();
                    lock (_lock) { _sonyConnected = false; _sonyName = ""; _sonyButtons = PadButtons.None; _sonyLX = 0f; _sonyLY = 0f; }
                    Thread.Sleep(1000);
                    continue;
                }

                try
                {
                    bool isNin = vid != 0 ? (vid == 0x057E) : IsSwitchDevicePath(path);
                    bool isDs = !isNin && (pid != 0 ? (pid == 0x0CE6 || pid == 0x0DF2) : IsDualSensePath(path));
                    bool isBt = IsBluetoothPath(path);
                    string name = isNin ? NintendoDeviceName(path) : SonyDeviceName(path);
                    uint readLen = (inputLen > 0 && inputLen <= buf.Length) ? (uint)inputLen : (uint)buf.Length;
                    int lastReportTick = Environment.TickCount;

                    while (!_stop)
                    {
                        ev.Reset();
                        var ov = new NativeOverlapped { EventHandle = ev.SafeWaitHandle.DangerousGetHandle() };
                        uint read;
                        bool okIo = ReadFile(handle, rawBuf, readLen, out read, ref ov);
                        if (!okIo)
                        {
                            int err = Marshal.GetLastWin32Error();
                            if (err == ERROR_IO_PENDING)
                            {
                                if (!ev.WaitOne(2000))
                                {
                                    CancelIo(handle);
                                    uint dummy;
                                    GetOverlappedResult(handle, ref ov, out dummy, true);
                                    long idleMs = unchecked((uint)Environment.TickCount - (uint)lastReportTick);
                                    if (idleMs >= SONY_STALE_MS)
                                        break;
                                    continue;
                                }
                                if (!GetOverlappedResult(handle, ref ov, out read, false) || read == 0)
                                    break;
                            }
                            else
                            {
                                break;
                            }
                        }
                        else if (read == 0)
                        {
                            break;
                        }

                        int count = (int)Math.Min(read, (uint)buf.Length);
                        Marshal.Copy(rawBuf, buf, 0, count);
                        PadButtons buttons;
                        float lx, ly;
                        bool parsed = isNin
                            ? ParseNintendoReport(buf, count, out buttons, out lx, out ly)
                            : ParseSonyReport(buf, count, isDs, isBt, out buttons, out lx, out ly);
                        if (parsed)
                        {
                            lastReportTick = Environment.TickCount;
                            lock (_lock)
                            {
                                _sonyConnected = true;
                                _sonyIsNintendo = isNin;
                                _sonyLastReportMs = lastReportTick;
                                _sonyName = name;
                                _sonyButtons = buttons;
                                _sonyLX = lx;
                                _sonyLY = ly;
                            }
                        }
                    }
                }
                catch (Exception) { }
                finally
                {
                    handle.Dispose();
                    lock (_lock) { _sonyConnected = false; _sonyName = ""; _sonyButtons = PadButtons.None; _sonyLX = 0f; _sonyLY = 0f; }
                }
                Thread.Sleep(500);
            }
            }
            finally
            {
                Marshal.FreeHGlobal(rawBuf);
            }
        }

        static bool ParseNintendoReport(byte[] buf, int len, out PadButtons buttons, out float lx, out float ly)
        {
            buttons = PadButtons.None;
            lx = 0f;
            ly = 0f;
            if (buf == null || len < 1) return false;
            if (buf[0] == 0x3F && len >= 8)
            {
                byte b1 = buf[1], b2 = buf[2], hat = buf[3];
                int rawLx = buf[4] | (buf[5] << 8);
                int rawLy = buf[6] | (buf[7] << 8);
                lx = Math.Max(-1f, Math.Min(1f, (rawLx - 32768) / 32768f));
                ly = Math.Max(-1f, Math.Min(1f, (rawLy - 32768) / 32768f));
                if ((b1 & 0x01) != 0) buttons |= PadButtons.A;
                if ((b1 & 0x02) != 0) buttons |= PadButtons.B;
                if ((b1 & 0x04) != 0) buttons |= PadButtons.X;
                if ((b1 & 0x08) != 0) buttons |= PadButtons.Y;
                if ((b1 & 0x10) != 0) buttons |= PadButtons.LB;
                if ((b1 & 0x20) != 0) buttons |= PadButtons.RB;
                if ((b2 & 0x01) != 0) buttons |= PadButtons.Back;
                if ((b2 & 0x02) != 0) buttons |= PadButtons.Start;
                if (hat == 0 || hat == 1 || hat == 7) buttons |= PadButtons.Up;
                if (hat == 3 || hat == 4 || hat == 5) buttons |= PadButtons.Down;
                if (hat == 5 || hat == 6 || hat == 7) buttons |= PadButtons.Left;
                if (hat == 1 || hat == 2 || hat == 3) buttons |= PadButtons.Right;
                return true;
            }
            if ((buf[0] == 0x30 || buf[0] == 0x21 || buf[0] == 0x31) && len >= 9)
            {
                byte br = buf[3], bs = buf[4], bl = buf[5];
                int rawLx = buf[6] | ((buf[7] & 0x0F) << 8);
                int rawLy = (buf[7] >> 4) | (buf[8] << 4);
                lx = Math.Max(-1f, Math.Min(1f, (rawLx - 2048) / 1400f));
                ly = Math.Max(-1f, Math.Min(1f, -(rawLy - 2048) / 1400f));
                if ((br & 0x01) != 0) buttons |= PadButtons.X;
                if ((br & 0x02) != 0) buttons |= PadButtons.Y;
                if ((br & 0x04) != 0) buttons |= PadButtons.A;
                if ((br & 0x08) != 0) buttons |= PadButtons.B;
                if ((br & 0x40) != 0) buttons |= PadButtons.RB;
                if ((bs & 0x01) != 0) buttons |= PadButtons.Back;
                if ((bs & 0x02) != 0) buttons |= PadButtons.Start;
                if ((bl & 0x01) != 0) buttons |= PadButtons.Down;
                if ((bl & 0x02) != 0) buttons |= PadButtons.Up;
                if ((bl & 0x04) != 0) buttons |= PadButtons.Right;
                if ((bl & 0x08) != 0) buttons |= PadButtons.Left;
                if ((bl & 0x40) != 0) buttons |= PadButtons.LB;
                return true;
            }
            return false;
        }

        static bool ParseSonyReport(byte[] buf, int len, bool isDualSense, bool isBluetooth, out PadButtons buttons, out float lx, out float ly)
        {
            buttons = PadButtons.None;
            lx = 0f;
            ly = 0f;
            int off;
            if (isDualSense)
            {
                if (buf[0] == 0x01 && len >= 10)
                {
                    off = 1;
                    lx = (buf[off + 0] - 128) / 128f;
                    ly = (buf[off + 1] - 128) / 128f;
                    // DualSense over Bluetooth in basic HID mode (report 0x01) places D-pad/buttons at off+4/off+5 (same as DS4),
                    // whereas USB report 0x01 (64 bytes) places L2/R2 at off+4/off+5 and D-pad/buttons at off+7/off+8.
                    if (isBluetooth || len == 10)
                        buttons = DecodeFaceDpad(buf[off + 4], buf[off + 5]);
                    else if (len >= 11)
                        buttons = DecodeFaceDpad(buf[off + 7], buf[off + 8]);
                    else
                        return false;
                    return true;
                }
                if (buf[0] == 0x31 && len >= 12)
                {
                    off = 2;
                    lx = (buf[off + 0] - 128) / 128f;
                    ly = (buf[off + 1] - 128) / 128f;
                    buttons = DecodeFaceDpad(buf[off + 7], buf[off + 8]);
                    return true;
                }
                return false;
            }
            if (buf[0] == 0x01 && len >= 10) off = 1;
            else if (buf[0] == 0x11 && len >= 12) off = 3;
            else return false;
            lx = (buf[off + 0] - 128) / 128f;
            ly = (buf[off + 1] - 128) / 128f;
            buttons = DecodeFaceDpad(buf[off + 4], buf[off + 5]);
            return true;
        }

        static PadButtons DecodeFaceDpad(byte b0, byte b1)
        {
            PadButtons b = PadButtons.None;
            int hat = b0 & 0x0F;
            if (hat == 0 || hat == 1 || hat == 7) b |= PadButtons.Up;
            if (hat == 3 || hat == 4 || hat == 5) b |= PadButtons.Down;
            if (hat == 5 || hat == 6 || hat == 7) b |= PadButtons.Left;
            if (hat == 1 || hat == 2 || hat == 3) b |= PadButtons.Right;
            if ((b0 & 0x10) != 0) b |= PadButtons.X;      // Square
            if ((b0 & 0x20) != 0) b |= PadButtons.A;      // Cross
            if ((b0 & 0x40) != 0) b |= PadButtons.B;      // Circle
            if ((b0 & 0x80) != 0) b |= PadButtons.Y;      // Triangle
            if ((b1 & 0x01) != 0) b |= PadButtons.LB;     // L1
            if ((b1 & 0x02) != 0) b |= PadButtons.RB;     // R1
            if ((b1 & 0x10) != 0) b |= PadButtons.Back;   // Share / Create
            if ((b1 & 0x20) != 0) b |= PadButtons.Start;  // Options
            return b;
        }
    }
}
