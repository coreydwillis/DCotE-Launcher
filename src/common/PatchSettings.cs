using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace CoCHD
{
    /// <summary>
    /// Every setting the launcher offers, read from and written to the place that owns it:
    /// Engine\scripts\CoCHD.ini (display, frame rate, filtering, mouse, gamepad), the game's registry
    /// key (anti-aliasing, subtitles, language, resolution) and the intro videos.
    /// </summary>
    class PatchSettings
    {
        public const string CocHdIni = @"Engine\scripts\CoCHD.ini";
        public static readonly string[] IntroVideos =
        {
            "beth_logo.wmv", "hf_logo.wmv", "cocdcote_logo.wmv", "cocdcote_logo_french.wmv", "cocdcote_logo_german.wmv",
            "legal.wmv", "legal_french.wmv", "legal_german.wmv", "warning.wmv", "warning_french.wmv", "warning_german.wmv",
        };
        /// <summary>The five intro videos, each with its language versions: legal_french.wmv belongs to "legal".</summary>
        public static readonly string[] Intros = { "legal", "beth_logo", "hf_logo", "warning", "cocdcote_logo" };
        /// <summary>Skip recommended: the copyright notice and the publisher's logo. The studio's logo, the warning
        /// and the Call of Cthulhu logo still play.</summary>
        public static readonly string[] RecommendedSkips = { "legal", "beth_logo" };

        public static readonly string[][] CheatGroups =
        {
            new[] { "GodMode", "InfiniteAmmo", "GiveAllWeapons", "DoubleEscapeTime" },
            new[] { "UnlockDifficulty", "UnlockCinematics", "UnlockAllContent", "ExtendedEndMovie" },
            new[] { "NoFilmEffects" },
            new[] { "DebugMenu", "DevContinue", "StartInFlyMode", "ReachArm", "PickStartMap" },
        };
        public readonly HashSet<string> EnabledCheats = new HashSet<string>();

        public string Dir;

        // display
        public string Resolution = "auto";      // auto | WxH
        public string Mode = "fullscreen";      // fullscreen | borderless | windowed
        public bool VSync = true;
        public int FrameRate = 60;
        public const int MaxFrameRate = 240;
        public int Anisotropy = 16;
        public int Msaa = 4;                     // D3DMULTISAMPLE_TYPE: 0, 2, 4, 8
        public bool FilmGrain = true;
        public bool LampGlow = true;
        public bool XboxLighting, XboxBrightness, SingleCore;
        public string CharacterLighting = "Follow";
        public int CharacterSpecular = 100;
        public bool CrashReport = true, CrashDump;
        public bool PillarboxVideos = true;
        public string FovScale = "1.00", CursorScale = "0";

        // accessibility: percentages of what the game does, except the size (100 to 200) and the background's opacity
        public const string GameColor = "default";
        public string SubtitleColor = GameColor;    // or RRGGBB
        public int SubtitleSize = 100, SubtitleBackground = 80;
        public int ScreenShake = 100, Flashes = 100, ViewDistortion = 100, ControlDrift = 100;

        public static bool IsColor(string value)
        {
            int rgb;
            return value != null && value.Length == 6 && int.TryParse(value, NumberStyles.AllowHexSpecifier, Inv, out rgb);
        }

        static int Percent(IniDoc ini, string key, int standard, int min, int max)
        {
            return Math.Max(min, Math.Min(max, ParseInt(ini.Get("Accessibility", key), standard)));
        }

        // mouse
        public bool ModernMouse = true;         // [Mouse] Mode=sens + FrameIndependent=1, else original
        public double Sens = 2.0;               // Counter-Strike scale: 0.022 deg per count x Sens

        // gamepad
        public bool Pad = true;
        public double PadLook = 200;            // degrees per second at full tilt
        public bool PadInvert;
        public bool Rumble = true;
        public bool AnalogLean;

        // game
        public bool Subtitles = true;
        public bool Headphones;
        public bool Surround;
        public bool CzechDub;
        public string Language = "English";     // English | Deutsch | Francais
        public HashSet<string> SkippedIntros = new HashSet<string>();   // ids from Intros
        public bool LargeAddressAware;          // a header bit of the game's exe (the original is in the backup)
        public bool SaveTime24h = true;         // [Game] SaveTime24h: save names with a 24-hour time
        public bool AllowLegalSkip = true;
        public int BodyFadeSeconds = 300;
        public int LoadingScreenTime = 10;      // [Game] seconds, 0 = as in the game, -1 = until a button is pressed

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>The lines of the shipped CoCHD.ini: the next Save starts from them, so values that only the file has are
        /// reset as well. Null: the file is kept and only the launcher's values change.</summary>
        string[] resetIni;

        /// <summary>The ini values as the launcher shows them. Save writes only those that were changed since, so values
        /// edited by hand stay. Null: all are written.</summary>
        List<string[]> shown;
        public void MarkShown() { shown = IniValues(); }

        /// <summary>Everything Save writes, as one text: tells whether something was changed.</summary>
        public string State()
        {
            return string.Join("\n", IniValues().Select(v => v[2]).Concat(new[] { Msaa.ToString(Inv), Subtitles.ToString(), Language, LargeAddressAware.ToString() })
                .Concat(SkippedIntros.OrderBy(i => i, StringComparer.Ordinal)));
        }

        /// <summary>What a new install sets. The game's language stays, since the setup picks it from Windows.</summary>
        public static PatchSettings Defaults(string dir, string language, string[] shippedIni)
        {
            return new PatchSettings
            {
                Dir = dir, Language = language, LargeAddressAware = true, resetIni = shippedIni,
                SkippedIntros = new HashSet<string>(RecommendedSkips),
            };
        }

        public static PatchSettings Load(string dir)
        {
            var s = new PatchSettings { Dir = dir };

            var hd = IniDoc.Load(Path.Combine(dir, CocHdIni));
            s.CzechDub = hd.Get("Audio", "CzechDub", "0") == "1";
            s.Resolution = hd.Get("Display", "Resolution", s.Resolution);
            s.Mode = hd.Get("Display", "Mode", s.Mode).ToLowerInvariant();
            s.VSync = ParseInt(hd.Get("Display", "VSync"), 1) != 0;
            s.FrameRate = CheckFrameRate(ParseInt(hd.Get("Display", "FPSLimit"), 60));
            s.Anisotropy = ParseInt(hd.Get("Display", "Anisotropy"), s.Anisotropy);
            s.FilmGrain = ParseInt(hd.Get("Display", "FilmGrain"), 1) != 0;
            s.PillarboxVideos = ParseInt(hd.Get("Display", "PillarboxVideos"), 1) != 0;
            s.LampGlow = ParseInt(hd.Get("Enhancements", "LampGlow"), 1) != 0;
            s.XboxLighting = string.Equals(hd.Get("Enhancements", "Lighting", "PC"), "Xbox", StringComparison.OrdinalIgnoreCase);
            string characterLighting = hd.Get("Enhancements", "CharacterLighting", "Follow");
            if (string.Equals(characterLighting, "PC", StringComparison.OrdinalIgnoreCase)) s.CharacterLighting = "PC";
            if (string.Equals(characterLighting, "Xbox", StringComparison.OrdinalIgnoreCase)) s.CharacterLighting = "Xbox";
            s.CharacterSpecular = Math.Max(0, Math.Min(100, ParseInt(hd.Get("Enhancements", "CharacterSpecular"), 100)));
            s.CrashReport = ParseInt(hd.Get("Debug", "CrashReport"), 1) != 0;
            s.CrashDump = ParseInt(hd.Get("Debug", "CrashDump"), 0) != 0;
            s.XboxBrightness = string.Equals(hd.Get("Enhancements", "Brightness", "PC"), "Xbox", StringComparison.OrdinalIgnoreCase);
            s.SingleCore = ParseInt(hd.Get("Enhancements", "SingleCore"), 0) != 0;
            s.FovScale = hd.Get("Enhancements", "FovScale", s.FovScale);
            s.CursorScale = hd.Get("Enhancements", "CursorScale", s.CursorScale);
            s.ModernMouse = !string.Equals(hd.Get("Mouse", "Mode", "sens"), "off", StringComparison.OrdinalIgnoreCase);
            s.Sens = ParseDouble(hd.Get("Mouse", "Sens"), s.Sens);
            s.Pad = ParseInt(hd.Get("Pad", "Enabled"), 1) != 0;
            s.PadLook = ParseDouble(hd.Get("Pad", "LookSpeed"), s.PadLook);
            s.PadInvert = ParseInt(hd.Get("Pad", "InvertY"), 0) != 0;
            s.Rumble = ParseInt(hd.Get("Pad", "Rumble"), 1) != 0;
            s.AnalogLean = ParseInt(hd.Get("Pad", "AnalogLean"), 0) != 0;
            s.SaveTime24h = ParseInt(hd.Get("Game", "SaveTime24h"), 1) != 0;
            s.AllowLegalSkip = ParseInt(hd.Get("Game", "AllowLegalSkip"), 1) != 0;
            int bodyFade = ParseInt(hd.Get("Game", "BodyFadeSeconds"), s.BodyFadeSeconds);
            if (bodyFade == -1 || bodyFade == 0 || bodyFade == 60 || bodyFade == 300 || bodyFade == 900)
                s.BodyFadeSeconds = bodyFade;
            int loading = ParseInt(hd.Get("Game", "LoadingScreenTime"), s.LoadingScreenTime);
            if (loading == -1 || loading == 0 || loading == 5 || loading == 10 || loading == 20)
                s.LoadingScreenTime = loading;
            s.SubtitleColor = hd.Get("Accessibility", "SubtitleColor", GameColor);
            s.SubtitleColor = IsColor(s.SubtitleColor) ? s.SubtitleColor.ToUpperInvariant() : GameColor;
            s.SubtitleSize = Percent(hd, "SubtitleSize", 100, 50, 200);
            s.SubtitleBackground = Percent(hd, "SubtitleBackground", 80, 0, 100);
            s.ScreenShake = Percent(hd, "ScreenShake", 100, 0, 100);
            s.Flashes = Percent(hd, "Flashes", 100, 0, 100);
            s.ViewDistortion = Percent(hd, "ViewDistortion", 100, 0, 100);
            s.ControlDrift = Percent(hd, "ControlDrift", 100, 0, 100);
            s.Headphones = ParseInt(hd.Get("Audio", "Headphones"), 0) == 1;
            s.Surround = !s.Headphones && ParseInt(hd.Get("Audio", "Surround"), 0) == 1;
            foreach (string key in CheatGroups.SelectMany(group => group))
                if (ParseInt(hd.Get("Cheats", key), 0) == 1)
                    s.EnabledCheats.Add(key);

            using (var k = Registry.CurrentUser.OpenSubKey(Game.RegSettings))
            {
                if (k != null)
                {
                    s.Msaa = k.GetValue("MultisampleMode") is int ? (int)k.GetValue("MultisampleMode") : s.Msaa;
                    s.Language = k.GetValue("Language") as string ?? s.Language;
                }
            }
            s.Subtitles = SubtitlesOn(GameOptions.Load().Subtitles);
            s.SkippedIntros = HiddenIntros(dir);
            try { s.LargeAddressAware = Game.IsLargeAddressAware(Game.Header(dir)); }
            catch (Exception) { }
            return s;
        }

        /// <summary>Section, key and value of everything the launcher sets in CoCHD.ini, always in the same order.</summary>
        List<string[]> IniValues()
        {
            var list = new List<string[]>();
            Action<string, string, string> set = (section, key, value) => list.Add(new[] { section, key, value });
            set("Display", "Resolution", Resolution);
            set("Display", "Mode", Mode);
            set("Display", "VSync", VSync ? "1" : "0");
            set("Display", "FPSLimit", FrameRate.ToString(CultureInfo.InvariantCulture));
            set("Display", "Anisotropy", Anisotropy.ToString(Inv));
            set("Display", "FilmGrain", FilmGrain ? "1" : "0");
            set("Display", "PillarboxVideos", PillarboxVideos ? "1" : "0");
            set("Enhancements", "LampGlow", LampGlow ? "1" : "0");
            set("Enhancements", "Lighting", XboxLighting ? "Xbox" : "PC");
            set("Enhancements", "CharacterLighting", CharacterLighting);
            set("Enhancements", "CharacterSpecular", CharacterSpecular.ToString(Inv));
            set("Debug", "CrashReport", CrashReport ? "1" : "0");
            set("Debug", "CrashDump", CrashDump ? "1" : "0");
            set("Enhancements", "Brightness", XboxBrightness ? "Xbox" : "PC");
            set("Enhancements", "FovScale", FovScale);
            set("Enhancements", "CursorScale", CursorScale);
            set("Enhancements", "SingleCore", SingleCore ? "1" : "0");
            set("Mouse", "Mode", ModernMouse ? "sens" : "off");
            set("Mouse", "Sens", Sens.ToString("0.00", Inv));
            set("Mouse", "FrameIndependent", ModernMouse ? "1" : "0");
            set("Pad", "Enabled", Pad ? "1" : "0");
            set("Pad", "LookSpeed", PadLook.ToString("0", Inv));
            set("Pad", "InvertY", PadInvert ? "1" : "0");
            set("Pad", "Rumble", Rumble ? "1" : "0");
            set("Pad", "AnalogLean", AnalogLean ? "1" : "0");
            set("Game", "SaveTime24h", SaveTime24h ? "1" : "0");
            set("Game", "AllowLegalSkip", AllowLegalSkip ? "1" : "0");
            set("Game", "BodyFadeSeconds", BodyFadeSeconds.ToString(Inv));
            set("Game", "LoadingScreenTime", LoadingScreenTime.ToString(Inv));
            set("Accessibility", "SubtitleColor", SubtitleColor);
            set("Accessibility", "SubtitleSize", SubtitleSize.ToString(Inv));
            set("Accessibility", "SubtitleBackground", SubtitleBackground.ToString(Inv));
            set("Accessibility", "ScreenShake", ScreenShake.ToString(Inv));
            set("Accessibility", "Flashes", Flashes.ToString(Inv));
            set("Accessibility", "ViewDistortion", ViewDistortion.ToString(Inv));
            set("Accessibility", "ControlDrift", ControlDrift.ToString(Inv));
            foreach (string key in CheatGroups.SelectMany(group => group))
                set("Cheats", key, EnabledCheats.Contains(key) ? "1" : "0");
            set("Audio", "CzechDub", CzechDub ? "1" : "0");
            set("Audio", "Headphones", Headphones ? "1" : "0");
            set("Audio", "Surround", !Headphones && Surround ? "1" : "0");
            return list;
        }

        public void Save()
        {
            SaveIni();
            WriteRegistry(Resolution, Msaa, Subtitles, Language);
            SetHiddenIntros(Dir, SkippedIntros);
            SetLargeAddressAware(Dir, LargeAddressAware);
        }

        void SaveIni()
        {
            var ini = Path.Combine(Dir, CocHdIni);
            var hd = resetIni != null ? IniDoc.Replace(ini, resetIni, "Launcher") : IniDoc.Load(ini);
            var values = IniValues();
            for (int i = 0; i < values.Count; i++)
            {
                var v = values[i];
                if (shown == null || shown[i][2] != v[2] || hd.Get(v[0], v[1]) == null)
                    hd.Set(v[0], v[1], v[2]);
            }
            // a new sensitivity only counts in this mode, not in a hand-edited cm360 or scale
            if (shown != null && ModernMouse && values.First(v => v[1] == "Sens")[2] != shown.First(v => v[1] == "Sens")[2])
                hd.Set("Mouse", "Mode", "sens");
            int fps = ParseInt(hd.Get("Display", "FPSLimit"), 0);
            if (fps != CheckFrameRate(fps))
                hd.Set("Display", "FPSLimit", CheckFrameRate(fps).ToString(CultureInfo.InvariantCulture));
            hd.Save();
            resetIni = null;
            shown = values;
        }

        static int CheckFrameRate(int fps)
        {
            return fps < 1 ? 60 : Math.Min(fps, MaxFrameRate);
        }

        /// <summary>Turns the exe's Large Address Aware bit on or off; nothing is written when it's already right.</summary>
        public static void SetLargeAddressAware(string dir, bool on)
        {
            if (Game.IsSteam(dir) || Game.IsLargeAddressAware(Game.Header(dir)) == on)
                return;
            var exe = Path.Combine(dir, Game.Exe);
            var bytes = File.ReadAllBytes(exe);
            if (Game.SetLargeAddressAware(bytes, on))
                FileUtil.WriteAtomic(exe, bytes);
        }

        // ActivateSubtitles is a request, not the setting: on 1 the game turns subtitles on in its options file and
        // writes 2 (done). It never turns them off from here, so the options file is written as well.
        const int SubtitlesRequest = 1, SubtitlesNoRequest = 2;

        /// <summary>Whether the game will show subtitles. inOptions: what its options file says, null without one.</summary>
        public static bool SubtitlesOn(bool? inOptions)
        {
            object value;
            using (var k = Registry.CurrentUser.OpenSubKey(Game.RegSettings))
                value = k != null ? k.GetValue("ActivateSubtitles") : null;
            return SubtitlesOn(value, inOptions);
        }

        public static bool SubtitlesOn(object registry, bool? inOptions)
        {
            if (registry is int && (int)registry == SubtitlesRequest)
                return true;
            return inOptions ?? !(registry is int);   // never set anywhere: on
        }

        /// <summary>
        /// The game's own settings. Resolution is written as well, so the values are right even
        /// without the patch (CoCHD.asi answers the game's reads itself when set to auto).
        /// </summary>
        public static void WriteRegistry(string resolution, int msaa, bool subtitles, string language)
        {
            var m = resolution == "auto" ? Display.Auto() : ParseMode(resolution);
            using (var k = Registry.CurrentUser.CreateSubKey(Game.RegSettings))
            {
                k.SetValue("VideoModeSet", 1, RegistryValueKind.DWord);
                k.SetValue("ScreenWidth", m.Width, RegistryValueKind.DWord);
                k.SetValue("ScreenHeight", m.Height, RegistryValueKind.DWord);
                k.SetValue("RefreshRate", 60, RegistryValueKind.DWord);
                k.SetValue("MultisampleMode", msaa, RegistryValueKind.DWord);
                k.SetValue("ActivateSubtitles", subtitles ? SubtitlesRequest : SubtitlesNoRequest, RegistryValueKind.DWord);
                k.SetValue("Language", language, RegistryValueKind.String);
                if (k.GetValue("Adapter") == null)
                    k.SetValue("Adapter", 0, RegistryValueKind.DWord);
                k.SetValue("Executable", "CoCMainWin32.exe", RegistryValueKind.String);
            }
        }

        /// <summary>"WxH" as set: a custom resolution within the sanity range is accepted.</summary>
        public static DisplayMode ParseMode(string s)
        {
            DisplayMode m;
            return TryParseCustom(s, out m) ? m : Display.Auto();
        }

        /// <summary>"2816x1584", "2816 x 1584", "2816×1584" or a width alone ("2816", height for 16:9).</summary>
        public static bool TryParseCustom(string s, out DisplayMode m)
        {
            m = new DisplayMode();
            var p = (s ?? "").Trim().ToLowerInvariant().Replace('×', 'x').Replace('*', 'x').Split('x');
            int w, h;
            if (p.Length < 1 || p.Length > 2 || !int.TryParse(p[0].Trim(), out w))
                return false;
            if (p.Length == 2)
            {
                if (!int.TryParse(p[1].Trim(), out h))
                    return false;
            }
            else
                h = (int)Math.Round(w * 9 / 16.0);
            if (w < 640 || h < 480 || w > 16384 || h > 16384)
                return false;
            m = new DisplayMode { Width = w, Height = h };
            return true;
        }

        // ---- intro videos: moved aside into the backup folder, never deleted ----------------------

        static string HiddenVideoDir(string dir) { return Path.Combine(dir, Game.BackupDir, "pcvideo"); }

        public static bool IntrosHidden(string dir)
        {
            return HiddenIntros(dir).Count != 0;
        }

        static IEnumerable<string> FilesOf(string intro)
        {
            return IntroVideos.Where(v => v.Equals(intro + ".wmv", StringComparison.OrdinalIgnoreCase) ||
                                          v.StartsWith(intro + "_", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The intros whose videos are moved aside.</summary>
        public static HashSet<string> HiddenIntros(string dir)
        {
            var hidden = HiddenVideoDir(dir);
            return new HashSet<string>(Intros.Where(i => FilesOf(i).Any(v => File.Exists(Path.Combine(hidden, v)))));
        }

        /// <summary>Moves the videos of the given intros aside and brings all others back.</summary>
        public static void SetHiddenIntros(string dir, IEnumerable<string> skip)
        {
            var set = new HashSet<string>(skip ?? new string[0]);
            foreach (var i in Intros)
                MoveVideos(dir, FilesOf(i), set.Contains(i));
        }

        public static void SetIntrosHidden(string dir, bool hide)
        {
            MoveVideos(dir, IntroVideos, hide);
        }

        static void MoveVideos(string dir, IEnumerable<string> files, bool hide)
        {
            var videos = Path.Combine(dir, Game.VideoDir);
            var hidden = HiddenVideoDir(dir);
            foreach (var v in files)
            {
                string from = Path.Combine(hide ? videos : hidden, v), to = Path.Combine(hide ? hidden : videos, v);
                if (!File.Exists(from))
                    continue;
                if (File.Exists(to))
                {
                    // Earlier versions could leave an identical active copy in place when its backup
                    // already existed. Converge to the requested state without discarding differing files.
                    if (FilesIdentical(from, to))
                        File.Delete(from);
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Move(from, to);
            }
            if (!hide && Directory.Exists(hidden) && !Directory.EnumerateFileSystemEntries(hidden).Any())
                Directory.Delete(hidden);
        }

        static bool FilesIdentical(string left, string right)
        {
            var a = new FileInfo(left);
            var b = new FileInfo(right);
            if (a.Length != b.Length) return false;
            using (var x = File.OpenRead(left))
            using (var y = File.OpenRead(right))
            {
                var xb = new byte[81920];
                var yb = new byte[xb.Length];
                int nx;
                while ((nx = x.Read(xb, 0, xb.Length)) > 0)
                {
                    int ny = 0;
                    while (ny < nx)
                    {
                        int n = y.Read(yb, ny, nx - ny);
                        if (n == 0) return false;
                        ny += n;
                    }
                    for (int i = 0; i < nx; i++)
                        if (xb[i] != yb[i]) return false;
                }
                return y.ReadByte() == -1;
            }
        }

        static int ParseInt(string s, int fallback)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, Inv, out v) ? v : fallback;
        }

        static double ParseDouble(string s, double fallback)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float, Inv, out v) && v > 0 ? v : fallback;
        }
    }
}
