// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Runtime.InteropServices;

namespace CoCHD
{
    /// <summary>Minimal XInput and Sony HID (USB + Bluetooth) controller presence detection.</summary>
    public static class Pad
    {
        [StructLayout(LayoutKind.Sequential)]
        struct XINPUT_STATE { public uint dwPacketNumber; public ushort wButtons; public byte bLeftTrigger, bRightTrigger; public short sThumbLX, sThumbLY, sThumbRX, sThumbRY; }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        static extern uint XInputGetState14(uint index, out XINPUT_STATE state);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        static extern uint XInputGetState91(uint index, out XINPUT_STATE state);

        public static bool AnyXInputConnected()
        {
            for (uint i = 0; i < 4; i++)
            {
                try
                {
                    XINPUT_STATE st;
                    if (XInputGetState14(i, out st) == 0) return true;
                }
                catch (DllNotFoundException)
                {
                    try
                    {
                        XINPUT_STATE st;
                        if (XInputGetState91(i, out st) == 0) return true;
                    }
                    catch (Exception) { return false; }
                }
                catch (Exception) { }
            }
            return false;
        }

        // Sony DualShock 4 / DualSense match helper (handles both USB vid_054c and Bluetooth vid&0002054c)
        public static bool IsSonyDevicePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string low = path.ToLowerInvariant();
            if (!low.Contains("054c")) return false;
            return low.Contains("05c4") || low.Contains("09cc") || low.Contains("0ba0") ||
                   low.Contains("0ce6") || low.Contains("0df2");
        }
    }
}
