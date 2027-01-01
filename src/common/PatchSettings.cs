// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CoCHD
{
    /// <summary>Reads and writes DCoTE Launcher settings in Engine\scripts\CoCHD.ini.</summary>
    public sealed class PatchSettings
    {
        public const string CocHdIni = @"Engine\scripts\CoCHD.ini";

        public int Resolution;
        public string CustomResolution = "";
        public int Mode;
        public bool VSync = true;
        public int FpsLimit = 60;
        public int Msaa = 4;
        public int Anisotropy = 16;
        public bool FilmGrain = true;
        public bool PillarboxVideos = true;

        public bool LampGlow = true;
        public int Lighting;
        public int CharacterLighting;
        public int CharacterSpecular = 100;
        public int Brightness;
        public double FovScale = 1.0;
        public double CursorScale = 1.0;
        public bool SingleCore;

        public int MouseMode = 1;
        public bool FrameIndependent = true;
        public double MouseSens = 1.0;
        public bool MouseInvert;

        public bool PadEnabled = true;
        public double PadLookSpeed = 1.0;
        public bool PadInvertY;
        public bool PadRumble = true;
        public bool PadAnalogLean = true;
        /// <summary>0 hold L3, 1 click L3 to toggle, 2 hold the aim trigger (LT/L2), while tilting the left stick.</summary>
        public int PadLeanMode = 0;
        /// <summary>DualShock 4 / DualSense motion: 0 off, 1 lean by tilting the pad, 2 aim, 3 aim only while holding LT/L2.</summary>
        public int PadGyroMode = 0;
        /// <summary>DualShock 4 / DualSense touchpad: 0 moves the mouse cursor, 1 its two halves are buttons.</summary>
        public int PadTouchpad = 0;
        /// <summary>The buttons of the touchpad's halves (0 none, 1 Back, 2 Start, 3 A, 4 B, 5 X, 6 Y, 7 LB, 8 RB, 9 L3, 10 R3, 11 to 14 D-pad up, down, left, right).</summary>
        public int PadTouchpadLeft = 1;
        public int PadTouchpadRight = 2;
        /// <summary>The [Pad] keys of the rebindable buttons, in the order of PadBind (see src/asi/pad_bindings.h).</summary>
        public static readonly string[] PadBindKeys = { "BindA", "BindB", "BindX", "BindY", "BindLB", "BindRB", "BindR3", "BindBack", "BindDUp", "BindDDown", "BindDLeft", "BindDRight" };
        /// <summary>What each button does: 0 none, 1 Action, 2 Crouch, 3 Reload, 4 Jump, 5 Quick heal, 6 Inventory, 7 Sneak, 8 Skip, 9 Holster, 10 Lean left, 11 Lean right, 12 Cycle weapons. The default is the layout in the controller diagram.</summary>
        public int[] PadBind = { 1, 2, 3, 4, 5, 12, 7, 6, 8, 9, 10, 11 };
        /// <summary>The button that opens the weapon wheel: 0 off, or 1 to 12 in the order of PadBind.</summary>
        public int PadRadial = 0;
        public double PadGyroSensitivity = 1.0;
        public bool PadGyroInvert;
        public double PadDeadzone = 0.15;
        public double PadCurve = 1.0;
        public double PadRumbleStrength = 1.0;

        public bool SaveTime24h = true;
        public bool AllowLegalSkip = true;
        public int SkipVideos = 3;
        public int BodyFadeSeconds = 300;
        public int LoadingScreenTime = 10;
        public int GameLanguage;

        public bool Subtitles = true;
        public string SubtitleColor = GameColor;
        public int SubtitleSize = 100;
        public int SubtitleBackground = 80;
        public int ScreenShake = 100;
        public int Flashes = 100;
        public int ViewDistortion = 100;
        public int ControlDrift = 100;

        public bool Headphones;
        public bool Surround;
        public bool CzechDub;

        public bool CheckUpdates = true;
        public string Language = "";
        public bool CrashReport = true;
        public bool CrashDump;
        public bool Log;
        public bool AudioTrace;
        public bool ControllerLog;
        public bool LargeAddressAware;

        public static bool TryParseCustom(string value, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (string.IsNullOrWhiteSpace(value)) return false;
            var m = Regex.Match(value.Trim(), @"^(\d{3,4})\s*[xX]\s*(\d{3,4})$");
            if (!m.Success) return false;
            int w, h;
            if (!int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out w)) return false;
            if (!int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out h)) return false;
            if (w < 640 || w > 7680 || h < 480 || h > 4320) return false;
            width = w;
            height = h;
            return true;
        }

        public static bool IsColor(string value)
        {
            return !string.IsNullOrEmpty(value) && Regex.IsMatch(value.Trim(), "^[0-9A-Fa-f]{6}$");
        }

        public const string GameColor = "game";

        public static int ParseGameColor(string hex)
        {
            if (!IsColor(hex)) return 0xFFFFFF;
            return int.Parse(hex.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        public static PatchSettings Load(string gameDir)
        {
            var s = new PatchSettings();
            var hd = IniDoc.Load(Path.Combine(gameDir ?? "", CocHdIni));
            string rawRes = hd.Get("Display", "Resolution", "0");
            int cw, ch;
            if (TryParseCustom(rawRes, out cw, out ch))
            {
                s.CustomResolution = cw.ToString(CultureInfo.InvariantCulture) + "x" + ch.ToString(CultureInfo.InvariantCulture);
                s.Resolution = cw;
            }
            else
            {
                s.CustomResolution = "";
                s.Resolution = Int(hd, "Display", "Resolution", s.Resolution);
            }
            s.Mode = Int(hd, "Display", "Mode", s.Mode);
            s.VSync = Bool(hd, "Display", "VSync", s.VSync);
            s.FpsLimit = Int(hd, "Display", "FPSLimit", s.FpsLimit);
            s.Anisotropy = Int(hd, "Display", "Anisotropy", s.Anisotropy);
            s.FilmGrain = Bool(hd, "Display", "FilmGrain", s.FilmGrain);
            s.PillarboxVideos = Bool(hd, "Display", "PillarboxVideos", s.PillarboxVideos);

            s.LampGlow = Bool(hd, "Enhancements", "LampGlow", s.LampGlow);
            s.Lighting = Int(hd, "Enhancements", "Lighting", s.Lighting);
            s.CharacterLighting = Int(hd, "Enhancements", "CharacterLighting", s.CharacterLighting);
            s.CharacterSpecular = ClampPercent(Int(hd, "Enhancements", "CharacterSpecular", 100), 100);
            s.Brightness = Int(hd, "Enhancements", "Brightness", s.Brightness);
            s.FovScale = Double(hd, "Enhancements", "FovScale", s.FovScale);
            s.CursorScale = Double(hd, "Enhancements", "CursorScale", s.CursorScale);
            s.SingleCore = Bool(hd, "Enhancements", "SingleCore", s.SingleCore);

            s.MouseMode = Int(hd, "Mouse", "Mode", s.MouseMode);
            s.FrameIndependent = Bool(hd, "Mouse", "FrameIndependent", s.FrameIndependent);
            s.MouseSens = Double(hd, "Mouse", "Sens", s.MouseSens);
            s.MouseInvert = Bool(hd, "Mouse", "Invert", s.MouseInvert);
            try
            {
                var opts = GameOptions.Load();
                if (opts.HasSettingsBlock)
                    s.MouseInvert = opts.InvertMouse;
            }
            catch (Exception) { }

            s.PadEnabled = Bool(hd, "Pad", "Enabled", s.PadEnabled);
            s.PadLookSpeed = Double(hd, "Pad", "LookSpeed", s.PadLookSpeed);
            if (s.PadLookSpeed > 10.0) s.PadLookSpeed /= 200.0;
            s.PadLookSpeed = Math.Max(0.60, Math.Min(4.00, s.PadLookSpeed));
            s.PadInvertY = Bool(hd, "Pad", "InvertY", s.PadInvertY);
            s.PadRumble = Bool(hd, "Pad", "Rumble", s.PadRumble);
            s.PadAnalogLean = Bool(hd, "Pad", "AnalogLean", s.PadAnalogLean);
            s.PadLeanMode = Math.Max(0, Math.Min(2, Int(hd, "Pad", "LeanMode", s.PadLeanMode)));
            s.PadTouchpad = Math.Max(0, Math.Min(1, Int(hd, "Pad", "Touchpad", s.PadTouchpad)));
            s.PadTouchpadLeft = Math.Max(0, Math.Min(14, Int(hd, "Pad", "TouchpadLeft", s.PadTouchpadLeft)));
            s.PadTouchpadRight = Math.Max(0, Math.Min(14, Int(hd, "Pad", "TouchpadRight", s.PadTouchpadRight)));
            for (int i = 0; i < PadBindKeys.Length; i++)
                s.PadBind[i] = Math.Max(0, Math.Min(12, Int(hd, "Pad", PadBindKeys[i], s.PadBind[i])));
            s.PadRadial = Math.Max(0, Math.Min(12, Int(hd, "Pad", "RadialButton", s.PadRadial)));
            s.PadGyroMode = Math.Max(0, Math.Min(3, Int(hd, "Pad", "GyroMode", s.PadGyroMode)));
            s.PadGyroSensitivity = Math.Max(0.25, Math.Min(4.0, Double(hd, "Pad", "GyroSensitivity", s.PadGyroSensitivity)));
            s.PadGyroInvert = Bool(hd, "Pad", "GyroInvert", s.PadGyroInvert);
            s.PadDeadzone = Math.Max(0.05, Math.Min(0.60, Double(hd, "Pad", "Deadzone", s.PadDeadzone)));
            s.PadCurve = Math.Max(1.0, Math.Min(3.0, Double(hd, "Pad", "Curve", s.PadCurve)));
            s.PadRumbleStrength = Math.Max(0.0, Math.Min(2.0, Double(hd, "Pad", "RumbleStrength", s.PadRumbleStrength)));

            s.SaveTime24h = Bool(hd, "Game", "SaveTime24h", s.SaveTime24h);
            s.AllowLegalSkip = Bool(hd, "Game", "AllowLegalSkip", s.AllowLegalSkip);
            s.SkipVideos = Math.Max(0, Math.Min(31, Int(hd, "Game", "SkipVideos", s.SkipVideos)));
            s.BodyFadeSeconds = Int(hd, "Game", "BodyFadeSeconds", s.BodyFadeSeconds);
            s.LoadingScreenTime = Int(hd, "Game", "LoadingScreenTime", s.LoadingScreenTime);
            s.GameLanguage = ReadRegistryLanguage(s.GameLanguage);

            s.Subtitles = ReadRegistrySubtitles(true);
            string color = hd.Get("Accessibility", "SubtitleColor", s.SubtitleColor);
            s.SubtitleColor = IsColor(color) ? color.Trim().ToUpperInvariant() : GameColor;
            s.SubtitleSize = Percent(hd, "SubtitleSize", s.SubtitleSize);
            s.SubtitleBackground = ClampPercent(Int(hd, "Accessibility", "SubtitleBackground", 80), 100);
            s.ScreenShake = Percent(hd, "ScreenShake", s.ScreenShake);
            s.Flashes = Percent(hd, "Flashes", s.Flashes);
            s.ViewDistortion = Percent(hd, "ViewDistortion", s.ViewDistortion);
            s.ControlDrift = ClampPercent(Int(hd, "Accessibility", "ControlDrift", 100), 100);

            s.Headphones = Bool(hd, "Audio", "Headphones", s.Headphones);
            s.Surround = Bool(hd, "Audio", "Surround", s.Surround);
            s.CzechDub = Bool(hd, "Audio", "CzechDub", s.CzechDub);

            s.CheckUpdates = Bool(hd, "Launcher", "CheckUpdates", s.CheckUpdates);
            s.Language = (hd.Get("Launcher", "Language", "") ?? "").Trim();
            s.CrashReport = Bool(hd, "Debug", "CrashReport", s.CrashReport);
            s.CrashDump = Bool(hd, "Debug", "CrashDump", s.CrashDump);
            s.Log = Bool(hd, "Debug", "Log", s.Log);
            s.AudioTrace = Bool(hd, "Debug", "AudioTrace", s.AudioTrace);
            s.ControllerLog = Bool(hd, "Debug", "ControllerLog", s.ControllerLog);
            s.Msaa = ReadRegistryMsaa(s.Msaa);
            s.LargeAddressAware = Game.IsLargeAddressAware(gameDir);
            return s;
        }

        public void Save(string gameDir)
        {
            if (string.IsNullOrWhiteSpace(gameDir))
                throw new InvalidOperationException("No game folder is selected.");
            string path = Path.Combine(gameDir, CocHdIni);
            var hd = IniDoc.Load(path);
            int cw, ch;
            string resVal = TryParseCustom(CustomResolution, out cw, out ch)
                ? cw.ToString(CultureInfo.InvariantCulture) + "x" + ch.ToString(CultureInfo.InvariantCulture)
                : Resolution.ToString(CultureInfo.InvariantCulture);
            hd.Set("Display", "Resolution", resVal);
            hd.Set("Display", "Mode", Mode.ToString(CultureInfo.InvariantCulture));
            hd.Set("Display", "VSync", VSync ? "1" : "0");
            hd.Set("Display", "FPSLimit", FpsLimit.ToString(CultureInfo.InvariantCulture));
            hd.Set("Display", "Anisotropy", Anisotropy.ToString(CultureInfo.InvariantCulture));
            hd.Set("Display", "FilmGrain", FilmGrain ? "1" : "0");
            hd.Set("Display", "PillarboxVideos", PillarboxVideos ? "1" : "0");

            hd.Set("Enhancements", "LampGlow", LampGlow ? "1" : "0");
            hd.Set("Enhancements", "Lighting", Lighting.ToString(CultureInfo.InvariantCulture));
            hd.Set("Enhancements", "CharacterLighting", CharacterLighting.ToString(CultureInfo.InvariantCulture));
            hd.Set("Enhancements", "CharacterSpecular", ClampPercent(CharacterSpecular, 100).ToString(CultureInfo.InvariantCulture));
            hd.Set("Enhancements", "Brightness", Brightness.ToString(CultureInfo.InvariantCulture));
            hd.Set("Enhancements", "FovScale", FovScale.ToString("0.00", CultureInfo.InvariantCulture));
            hd.Set("Enhancements", "CursorScale", CursorScale.ToString("0.00", CultureInfo.InvariantCulture));
            hd.Set("Enhancements", "SingleCore", SingleCore ? "1" : "0");

            hd.Set("Mouse", "Mode", MouseMode.ToString(CultureInfo.InvariantCulture));
            hd.Set("Mouse", "FrameIndependent", FrameIndependent ? "1" : "0");
            hd.Set("Mouse", "Sens", MouseSens.ToString("0.00", CultureInfo.InvariantCulture));
            hd.Set("Mouse", "Invert", MouseInvert ? "1" : "0");

            hd.Set("Pad", "Enabled", PadEnabled ? "1" : "0");
            hd.Set("Pad", "LookSpeed", PadLookSpeed.ToString("0.00", CultureInfo.InvariantCulture));
            hd.Set("Pad", "InvertY", PadInvertY ? "1" : "0");
            hd.Set("Pad", "Rumble", PadRumble ? "1" : "0");
            hd.Set("Pad", "AnalogLean", PadAnalogLean ? "1" : "0");
            hd.Set("Pad", "LeanMode", Math.Max(0, Math.Min(2, PadLeanMode)).ToString(CultureInfo.InvariantCulture));
            hd.Set("Pad", "Touchpad", Math.Max(0, Math.Min(1, PadTouchpad)).ToString(CultureInfo.InvariantCulture));
            hd.Set("Pad", "TouchpadLeft", Math.Max(0, Math.Min(14, PadTouchpadLeft)).ToString(CultureInfo.InvariantCulture));
            hd.Set("Pad", "TouchpadRight", Math.Max(0, Math.Min(14, PadTouchpadRight)).ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < PadBindKeys.Length; i++)
                hd.Set("Pad", PadBindKeys[i], Math.Max(0, Math.Min(12, PadBind[i])).ToString(CultureInfo.InvariantCulture));
            hd.Set("Pad", "RadialButton", Math.Max(0, Math.Min(12, PadRadial)).ToString(CultureInfo.InvariantCulture));
            hd.Set("Pad", "GyroMode", Math.Max(0, Math.Min(3, PadGyroMode)).ToString(CultureInfo.InvariantCulture));
            hd.Set("Pad", "GyroSensitivity", Math.Max(0.25, Math.Min(4.0, PadGyroSensitivity)).ToString("0.00", CultureInfo.InvariantCulture));
            hd.Set("Pad", "GyroInvert", PadGyroInvert ? "1" : "0");
            hd.Set("Pad", "Deadzone", Math.Max(0.05, Math.Min(0.60, PadDeadzone)).ToString("0.00", CultureInfo.InvariantCulture));
            hd.Set("Pad", "Curve", Math.Max(1.0, Math.Min(3.0, PadCurve)).ToString("0.00", CultureInfo.InvariantCulture));
            hd.Set("Pad", "RumbleStrength", Math.Max(0.0, Math.Min(2.0, PadRumbleStrength)).ToString("0.00", CultureInfo.InvariantCulture));

            hd.Set("Game", "SaveTime24h", SaveTime24h ? "1" : "0");
            hd.Set("Game", "AllowLegalSkip", AllowLegalSkip ? "1" : "0");
            hd.Set("Game", "SkipVideos", Math.Max(0, Math.Min(31, SkipVideos)).ToString(CultureInfo.InvariantCulture));
            hd.Set("Game", "BodyFadeSeconds", BodyFadeSeconds.ToString(CultureInfo.InvariantCulture));
            hd.Set("Game", "LoadingScreenTime", LoadingScreenTime.ToString(CultureInfo.InvariantCulture));

            hd.Set("Accessibility", "SubtitleColor", IsColor(SubtitleColor) ? SubtitleColor.Trim().ToUpperInvariant() : "default");
            hd.Set("Accessibility", "SubtitleSize", SubtitleSize.ToString(CultureInfo.InvariantCulture));
            hd.Set("Accessibility", "SubtitleBackground", ClampPercent(SubtitleBackground, 100).ToString(CultureInfo.InvariantCulture));
            hd.Set("Accessibility", "ScreenShake", ScreenShake.ToString(CultureInfo.InvariantCulture));
            hd.Set("Accessibility", "Flashes", Flashes.ToString(CultureInfo.InvariantCulture));
            hd.Set("Accessibility", "ViewDistortion", ViewDistortion.ToString(CultureInfo.InvariantCulture));
            hd.Set("Accessibility", "ControlDrift", ClampPercent(ControlDrift, 100).ToString(CultureInfo.InvariantCulture));

            hd.Set("Audio", "Headphones", Headphones ? "1" : "0");
            hd.Set("Audio", "Surround", Surround ? "1" : "0");
            hd.Set("Audio", "CzechDub", CzechDub ? "1" : "0");

            hd.Set("Launcher", "CheckUpdates", CheckUpdates ? "1" : "0");
            hd.Set("Launcher", "Language", (Language ?? "").Trim());
            hd.Set("Debug", "CrashReport", CrashReport ? "1" : "0");
            hd.Set("Debug", "CrashDump", CrashDump ? "1" : "0");
            hd.Set("Debug", "Log", Log ? "1" : "0");
            hd.Set("Debug", "AudioTrace", AudioTrace ? "1" : "0");
            hd.Set("Debug", "ControllerLog", ControllerLog ? "1" : "0");
            hd.Save();

            if (Game.DemoDir == null)
            {
                WriteRegistry();
                SyncIntroVideos(gameDir, SkipVideos);
                try { Game.SetLargeAddressAware(gameDir, LargeAddressAware); } catch (Exception) { }
                try
                {
                    var opts = GameOptions.Load();
                    if (opts.HasSettingsBlock && opts.InvertMouse != MouseInvert)
                    {
                        opts.InvertMouse = MouseInvert;
                        opts.Save();
                    }
                }
                catch (Exception) { }
            }
        }

        void WriteRegistry()
        {
            try
            {
                int w, h;
                if (TryParseCustom(CustomResolution, out w, out h))
                {
                    // Custom WxH resolution parsed
                }
                else if (Resolution > 0)
                {
                    w = Resolution;
                    h = w == 1280 ? 720
                        : w == 1920 ? 1080
                        : w == 2560 ? 1440
                        : w == 3840 ? 2160
                        : (int)Math.Round(w * 9.0 / 16.0);
                }
                else
                {
                    var bounds = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.Bounds : new System.Drawing.Rectangle(0, 0, 1920, 1080);
                    w = bounds.Width > 0 ? bounds.Width : 1920;
                    h = bounds.Height > 0 ? bounds.Height : 1080;
                }
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry32))
                using (var key = baseKey.CreateSubKey(Game.RegSettings))
                {
                    if (key == null) return;
                    key.SetValue("VideoModeSet", 1, RegistryValueKind.DWord);
                    key.SetValue("ScreenWidth", w, RegistryValueKind.DWord);
                    key.SetValue("ScreenHeight", h, RegistryValueKind.DWord);
                    key.SetValue("RefreshRate", 60, RegistryValueKind.DWord);
                    int msaa = (Msaa == 0 || Msaa == 2 || Msaa == 4 || Msaa == 8) ? Msaa : 4;
                    key.SetValue("MultisampleMode", msaa, RegistryValueKind.DWord);
                    key.SetValue("Executable", "CoCMainWin32.exe", RegistryValueKind.String);
                    key.SetValue("ActivateSubtitles", Subtitles ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue("Language", Math.Max(0, Math.Min(2, GameLanguage)), RegistryValueKind.DWord);
                    if (key.GetValue("Adapter") == null)
                        key.SetValue("Adapter", 0, RegistryValueKind.DWord);
                }
            }
            catch (Exception) { }
        }

        static int ReadRegistryLanguage(int fallback)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry32))
                using (var key = baseKey.OpenSubKey(Game.RegSettings))
                {
                    if (key == null) return fallback;
                    object val = key.GetValue("Language");
                    if (val is int)
                    {
                        int v = (int)val;
                        if (v >= 0 && v <= 2) return v;
                    }
                }
            }
            catch (Exception) { }
            return fallback;
        }

        static int ReadRegistryMsaa(int fallback)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry32))
                using (var key = baseKey.OpenSubKey(Game.RegSettings))
                {
                    if (key == null) return fallback;
                    object val = key.GetValue("MultisampleMode");
                    if (val is int)
                    {
                        int v = (int)val;
                        if (v == 0 || v == 2 || v == 4 || v == 8) return v;
                    }
                }
            }
            catch (Exception) { }
            return fallback;
        }

        static bool ReadRegistrySubtitles(bool fallback)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry32))
                using (var key = baseKey.OpenSubKey(Game.RegSettings))
                {
                    if (key == null) return fallback;
                    object val = key.GetValue("ActivateSubtitles");
                    if (val is int) return ((int)val) != 0;
                }
            }
            catch (Exception) { }
            return fallback;
        }

        static readonly string[] IntroVideoFiles =
        {
            "legal.wmv",
            "beth_logo.wmv",
            "hf_logo.wmv",
            "warning.wmv",
            "cocdcote_logo.wmv",
        };

        public static void SyncIntroVideos(string gameDir, int skipMask)
        {
            // CoCHD.asi skips intro videos cleanly by commenting out XML entries in memory.
            // Restore any .wmv files that older launcher builds moved into _DCoTELauncher_Backup\pcvideo
            // so the game's original video files remain intact on disk.
            try
            {
                string videoDir = Path.Combine(gameDir, @"Development\pcvideo");
                string backupDir = Path.Combine(gameDir, Game.BackupDir, "pcvideo");
                if (!Directory.Exists(backupDir))
                    return;

                for (int i = 0; i < IntroVideoFiles.Length; i++)
                {
                    string live = Path.Combine(videoDir, IntroVideoFiles[i]);
                    string backup = Path.Combine(backupDir, IntroVideoFiles[i]);
                    if (!File.Exists(live) && File.Exists(backup))
                    {
                        Directory.CreateDirectory(videoDir);
                        File.Move(backup, live);
                    }
                }
            }
            catch (Exception) { }
        }

        static bool Bool(IniDoc hd, string section, string key, bool fallback)
        {
            string v = hd.Get(section, key, "");
            if (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
            if (v == "0" || v.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
            return fallback;
        }

        static int Int(IniDoc hd, string section, string key, int fallback)
        {
            int n;
            return int.TryParse(hd.Get(section, key, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : fallback;
        }

        static double Double(IniDoc hd, string section, string key, double fallback)
        {
            double d;
            return double.TryParse(hd.Get(section, key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : fallback;
        }

        static int Percent(IniDoc hd, string key, int fallback)
        {
            int n = Int(hd, "Accessibility", key, fallback);
            return n < 0 ? 0 : n > 400 ? 400 : n;
        }

        static int ClampPercent(int value, int max)
        {
            return value < 0 ? 0 : value > max ? max : value;
        }
    }
}
