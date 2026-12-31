// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CoCHD
{
    /// <summary>Minimal Win32 helpers used by the launcher modules.</summary>
    public static class NativeMethods
    {
        const uint TH32CS_SNAPMODULE = 0x00000008;
        const uint TH32CS_SNAPMODULE32 = 0x00000010;
        static readonly IntPtr InvalidHandle = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MODULEENTRY32W
        {
            public uint dwSize;
            public uint th32ModuleID;
            public uint th32ProcessID;
            public uint GlblcntUsage;
            public uint ProccntUsage;
            public IntPtr modBaseAddr;
            public uint modBaseSize;
            public IntPtr hModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExePath;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool Module32FirstW(IntPtr hSnapshot, ref MODULEENTRY32W lpme);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool Module32NextW(IntPtr hSnapshot, ref MODULEENTRY32W lpme);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern IntPtr OpenEventA(uint dwDesiredAccess, bool bInheritHandle, string lpName);

        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int dwProcessId);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        public static bool HookMarked(int pid, string what)
        {
            if (pid <= 0 || string.IsNullOrEmpty(what)) return false;
            const uint SYNCHRONIZE = 0x00100000;
            IntPtr h = OpenEventA(SYNCHRONIZE, false, "Local\\CoCHD." + what + "." + pid);
            if (h == IntPtr.Zero) return false;
            CloseHandle(h);
            return true;
        }

        public static string[] ModulesOf(Process process)
        {
            var list = new List<string>();
            if (process == null) return list.ToArray();
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, (uint)process.Id);
            if (snap == InvalidHandle || snap == IntPtr.Zero) return list.ToArray();
            try
            {
                var entry = new MODULEENTRY32W { dwSize = (uint)Marshal.SizeOf(typeof(MODULEENTRY32W)) };
                if (Module32FirstW(snap, ref entry))
                {
                    do
                    {
                        if (!string.IsNullOrEmpty(entry.szExePath)) list.Add(entry.szExePath);
                    } while (Module32NextW(snap, ref entry));
                }
            }
            finally
            {
                CloseHandle(snap);
            }
            return list.ToArray();
        }
    }
}
