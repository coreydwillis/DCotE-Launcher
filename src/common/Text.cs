using System.Collections.Generic;
using System.Globalization;

namespace CoCHD
{
    static class Version
    {
        public const string Text = "0.4.11";
    }

    /// <summary>The product's name and its web pages.</summary>
    static class Product
    {
        public const string Name = "Dark Corners of the Earth Launcher";
        public const string Repo = "https://github.com/coreydwillis/DCotE-Launcher";
        public const string ModStudio = "https://github.com/coreydwillis/DCoTE-mods";
        /// <summary>The HD Patch by BockwurstWilly that this launcher is based on.</summary>
        public const string Original = "https://github.com/BockwurstWilly/CoC-DCotE-HD-Patch";
    }

    /// <summary>UI texts, German or English: the Windows display language, or the choice under Info.</summary>
    static class T
    {
        public static readonly bool WindowsGerman = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";
        public static bool German = WindowsGerman;
        public static string Language = "auto";     // auto | en | de

        public static void SetLanguage(string lang)
        {
            lang = (lang ?? "auto").Trim().ToLowerInvariant();
            Language = lang == "en" || lang == "de" ? lang : "auto";
            German = Language == "auto" ? WindowsGerman : Language == "de";
        }

        /// <summary>Reads the player's choice from Engine\scripts\CoCHD.ini ([Launcher] Language).</summary>
        public static void LoadLanguage(string dir)
        {
            try { SetLanguage(IniDoc.Load(System.IO.Path.Combine(dir, PatchSettings.CocHdIni)).Get("Launcher", "Language", "auto")); }
            catch (System.Exception) { }
        }

        public static void SaveLanguage(string dir, string lang)
        {
            var ini = IniDoc.Load(System.IO.Path.Combine(dir, PatchSettings.CocHdIni));
            ini.Set("Launcher", "Language", lang);
            ini.Save();
        }

        public static string Get(string key, params object[] args)
        {
            string[] pair;
            if (!Texts.TryGetValue(key, out pair))
                return key;
            var s = German ? pair[0] : pair[1];
            return args.Length > 0 ? string.Format(s, args) : s;
        }

        static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            // game check
            { "chk_nodir", new[] { "Ordner nicht gefunden.", "Folder not found." } },
            { "chk_missing", new[] { "{0} fehlt.", "{0} is missing." } },
            { "chk_sig", new[] { "CoCMainWin32.exe ist eine unbekannte Spielversion ({0}-Code nicht gefunden). Benötigt wird die GOG-Version.", "CoCMainWin32.exe is an unknown game version ({0} code not found). The GOG release is required." } },
            { "chk_unknown_build", new[] { "unbekannter Build, kompatibel", "unknown build, compatible" } },

            // launcher frame
            { "nav_gfx", new[] { "Grafik", "Graphics" } },
            { "nav_display", new[] { "Anzeige", "Display" } },
            { "nav_compatibility", new[] { "Kompatibilität", "Compatibility" } },
            { "gfx_quality", new[] { "Bildqualität", "Image quality" } },
            { "gfx_effects", new[] { "Beleuchtung und Effekte", "Lighting and effects" } },
            { "gfx_shader_profile", new[] { "Shader-Paket", "Shader pack" } },
            { "gfx_shader_none", new[] { "Keins", "None" } },
            { "gfx_shader_multiple", new[] { "Mehrere im Mods-Tab aktiv", "Multiple enabled in Mods" } },
            { "gfx_shader_desc", new[] { "Shader-Pakete im Mods-Tab importieren. Gilt beim nächsten Spielstart.", "Import shader-only packs in Mods. Applies on the next game launch." } },
            { "display_vsync_desc", new[] { "Synchronisiert die Ausgabe mit dem Monitor. Das Spiel bleibt auf 60 FPS begrenzt.", "Syncs frames to the display. The game stays capped at 60 FPS." } },
            { "gfx_msaa_desc", new[] { "Glättet Kanten. Mehr Samples benötigen mehr GPU-Leistung.", "Smooths edges. More samples cost GPU time." } },
            { "ga_startup_group", new[] { "Spielstart", "Startup" } },
            { "ga_gameplay_group", new[] { "Spielverhalten", "Gameplay" } },
            { "ga_body_fade", new[] { "Körper nach dem Tod", "Bodies After Death" } },
            { "ga_body_original", new[] { "Originalverhalten", "Game Original" } },
            { "ga_body_one", new[] { "1 Minute sichtbar", "Stay 1 Minute" } },
            { "ga_body_five", new[] { "5 Minuten sichtbar", "Stay 5 Minutes" } },
            { "ga_body_fifteen", new[] { "15 Minuten sichtbar", "Stay 15 Minutes" } },
            { "ga_body_never", new[] { "Nie ausblenden", "Never Fade" } },
            { "ga_body_fade_desc", new[] { "Legt fest, wann Körper ausgeblendet werden. Standard: 5 Minuten. Ein aktives Mod-Projekt oder Mod-Paket kann diese Auswahl überschreiben.", "Sets when bodies start fading. The default is 5 minutes. An applied mod project or pack can override this setting." } },
            { "ga_saves_group", new[] { "Spielstände", "Saved games" } },
            { "enh_lighting", new[] { "Beleuchtung", "Lighting" } },
            { "enh_characters", new[] { "Figurenbeleuchtung", "Character lighting" } },
            { "enh_characters_follow", new[] { "Wie Beleuchtung", "Match lighting preset" } },
            { "enh_characters_desc", new[] { "PC-Figurenbeleuchtung lässt sich mit Xbox-Umgebung kombinieren.", "Use PC character lighting with the Xbox scenery preset, or vice versa." } },
            { "enh_specular", new[] { "Glanz der Figuren", "Character highlights" } },
            { "enh_specular_desc", new[] { "Regelt den Glanz der Xbox-Figurenbeleuchtung.", "Adjusts specular highlights in Xbox character lighting." } },
            { "pad_rumble", new[] { "Vibration", "Vibration" } },
            { "pad_rumble_desc", new[] { "Spieleffekte auf XInput-Controllern.", "Game effects on XInput controllers." } },
            { "pad_lean", new[] { "Analoges Lehnen", "Analog lean" } },
            { "pad_lean_desc", new[] { "Linken Stick drücken, um seitliches Lehnen ein- oder auszuschalten.", "Click the left stick to toggle sideways leaning." } },
            { "ga_legal_skip", new[] { "Rechtshinweis überspringbar", "Allow skipping the legal notice" } },
            { "ga_legal_skip_desc", new[] { "Wenn der Hinweis abgespielt wird, kann er per Tastendruck beendet werden.", "Dismiss the legal video with a button press when it plays." } },
            { "diag_title", new[] { "Diagnose", "Diagnostics" } },
            { "diag_report", new[] { "Absturzberichte", "Crash reports" } },
            { "diag_report_desc", new[] { "Speichert Berichte im Spieleordner Engine\\crashes.", "Writes details to Engine\\crashes after a game crash." } },
            { "diag_dump", new[] { "Minidumps", "Crash minidumps" } },
            { "diag_dump_desc", new[] { "Speichert zusätzlich eine kleine Speicherauszugdatei.", "Saves a small memory dump alongside the crash report." } },
            { "enh_lighting_desc", new[] { "Xbox-Beleuchtung für Umgebung, Figuren und Objekte.", "Xbox lighting for scenery, characters, and props." } },
            { "enh_brightness", new[] { "Helligkeitskurve", "Brightness curve" } },
            { "enh_brightness_desc", new[] { "Xbox ist bei gleicher Reglerstellung dunkler.", "Xbox is darker at the same in-game setting." } },
            { "enh_fov", new[] { "Vertikales Sichtfeld", "Vertical field of view" } },
            { "enh_fov_desc", new[] { "100 % entspricht dem ursprünglichen Sichtfeld.", "100% uses the original field of view." } },
            { "enh_cursor", new[] { "Menüzeigergröße", "Menu cursor size" } },
            { "enh_cursor_desc", new[] { "Automatisch vergrößert den Zeiger oberhalb von 720p.", "Automatic grows the cursor above 720p." } },
            { "enh_auto", new[] { "Automatisch", "Automatic" } },
            { "gfx_videos", new[] { "Videos in 4:3", "Keep videos in 4:3" } },
            { "gfx_videos_desc", new[] { "Behält das Seitenverhältnis von Intro- und Zwischensequenzvideos bei.", "Preserves the shape of intro videos and prerecorded cutscenes." } },
            { "enh_core", new[] { "Ein CPU-Kern", "Single CPU core" } },
            { "enh_core_desc", new[] { "Bei wiederholten Abstürzen versuchen. Kann die Leistung senken.", "Try for repeated crashes. May reduce performance." } },
            { "enh_restart", new[] { "Änderungen gelten beim nächsten Spielstart.", "Changes take effect the next time the game starts." } },
            { "nav_audio", new[] { "Ton", "Sound" } },
            { "nav_mouse", new[] { "Maus & Tastatur", "Mouse & Keyboard" } },
            { "nav_pad", new[] { "Controller", "Controller" } },
            { "nav_game", new[] { "Spiel", "Game" } },
            { "nav_cheats", new[] { "Cheats", "Cheats" } },
            { "cheat_restart", new[] { "Starte das Spiel neu, um Änderungen anzuwenden. Freischaltungen können im Profil bleiben.", "Restart the game to apply changes. Unlocks can stay in your profile." } },
            { "cheat_Play", new[] { "Spielverlauf", "Gameplay" } },
            { "cheat_GodMode", new[] { "Gottmodus", "God mode" } },
            { "cheat_GodMode_desc", new[] { "Jack ist unverwundbar.", "Makes Jack immune to damage." } },
            { "cheat_InfiniteAmmo", new[] { "Unendlich Munition", "Infinite ammo" } },
            { "cheat_InfiniteAmmo_desc", new[] { "Beim Schießen wird keine Munition verbraucht.", "Firing keeps your ammo count the same." } },
            { "cheat_GiveAllWeapons", new[] { "Alle Waffen", "All weapons" } },
            { "cheat_GiveAllWeapons_desc", new[] { "Gibt dir zu Levelbeginn Waffen und Munition. Waffen, die in diesem Level nicht vorgesehen sind, können bei geskripteten Aktionen einen Absturz verursachen.", "Grants weapons and ammo at level start. Carrying a gun the level does not normally give you can crash the game during scripted character actions." } },
            { "cheat_DoubleEscapeTime", new[] { "Doppelte Fluchtzeit", "Double escape time" } },
            { "cheat_DoubleEscapeTime_desc", new[] { "Verdoppelt die Zeit für jeden Abschnitt der Flucht durch die Lufttunnel.", "Doubles each timed stage in the air-filled tunnels." } },
            { "cheat_Unlocks", new[] { "Freischaltungen", "Unlocks" } },
            { "cheat_UnlockDifficulty", new[] { "Schwierigkeitsgrade freischalten", "Unlock difficulties" } },
            { "cheat_UnlockDifficulty_desc", new[] { "Starte einmal ein neues Spiel, um alle Schwierigkeitsgrade freizuschalten.", "Start a new game once to unlock all difficulty levels." } },
            { "cheat_UnlockCinematics", new[] { "Filmsequenzen freischalten", "Unlock cinematics" } },
            { "cheat_UnlockCinematics_desc", new[] { "Starte einmal ein neues Spiel, um die Filmgalerie im Menü freizuschalten.", "Start a new game once to unlock the cinematics gallery in the main menu." } },
            { "cheat_UnlockAllContent", new[] { "Bonusinhalte freischalten", "Unlock bonus content" } },
            { "cheat_UnlockAllContent_desc", new[] { "Öffnet die Bonusinhalte unabhängig vom Spielfortschritt.", "Opens the bonus content menu without the usual progression requirements." } },
            { "cheat_ExtendedEndMovie", new[] { "Immer das erweiterte Ende zeigen", "Always show the extended ending" } },
            { "cheat_ExtendedEndMovie_desc", new[] { "Zeigt das erweiterte Ende unabhängig von der Abschlusswertung.", "Plays the extended ending regardless of completion score." } },
            { "cheat_Presentation", new[] { "Zwischensequenzen", "Cutscenes" } },
            { "cheat_NoFilmEffects", new[] { "Filmfilter in Zwischensequenzen ausblenden", "Hide in-engine cutscene overlays" } },
            { "cheat_NoFilmEffects_desc", new[] { "Entfernt Filmkorn und Balken in Echtzeit-Zwischensequenzen. Das 4:3-Format vorgerenderter Videos stellst du unter Grafik ein.", "Hides film grain and letterboxing in real-time cutscenes. Use Graphics to set the 4:3 format of prerecorded videos." } },
            { "cheat_Developer", new[] { "Entwickleroptionen", "Developer options" } },
            { "cheat_DebugMenu", new[] { "Debug-Menü", "Debug menu" } },
            { "cheat_DebugMenu_desc", new[] { "Öffne das Menü mit F1. Navigiere mit W und X und bestätige mit Enter.", "Open with F1. Use W and X to navigate, and Enter to select." } },
            { "cheat_DevContinue", new[] { "Entwickler-Fortsetzen", "Developer continue" } },
            { "cheat_DevContinue_desc", new[] { "Aktiviert die Entwickleroption zum Fortsetzen nach dem Tod.", "Enables the developer continue option after death." } },
            { "cheat_StartInFlyMode", new[] { "Im Flugmodus starten", "Start in fly mode" } },
            { "cheat_StartInFlyMode_desc", new[] { "Wechsle über das Debug-Menü zurück zur normalen Bewegung.", "Enable the debug menu as well to return to normal movement with F1." } },
            { "cheat_ReachArm", new[] { "Greifarm", "Reach arm" } },
            { "cheat_ReachArm_desc", new[] { "Aktiviert die unfertige Greifarm-Funktion.", "Enables the game’s unfinished reach-arm feature." } },
            { "cheat_PickStartMap", new[] { "Startkarte auswählen", "Choose a starting map" } },
            { "cheat_PickStartMap_desc", new[] { "Ersetzt bei einem neuen Spiel die normale Startkarte durch eine Auswahl.", "Replaces the normal starting map when you choose New Game." } },
            { "nav_mods", new[] { "Mods", "Mods" } },
            { "nav_info", new[] { "Info", "About" } },
            { "motto", new[] { "„Was ewig liegt,\nist nicht tot\u00A0…“", "\"That is not dead\nwhich can eternal lie\u00A0…\"" } },
            { "btn_play", new[] { "Spielen", "Play" } },
            { "btn_apply", new[] { "Übernehmen", "Apply" } },
            { "btn_close", new[] { "Schließen", "Close" } },
            { "tg_on", new[] { "An", "On" } },
            { "tg_off", new[] { "Aus", "Off" } },
            { "hint_page", new[] { "Seite", "Page" } },
            { "hint_select", new[] { "Wählen", "Select" } },
            { "hint_apply", new[] { "Übernehmen", "Apply" } },
            { "hint_play", new[] { "Spielen", "Play" } },
            { "win_min", new[] { "Minimieren", "Minimize" } },
            { "opt_custom", new[] { "Eigene Einstellung ({0})", "Custom ({0})" } },

            // graphics
            { "gfx_res", new[] { "Auflösung", "Resolution" } },
            { "gfx_res_auto", new[] { "Automatisch ({0} × {1})", "Automatic ({0} × {1})" } },
            { "gfx_res_custom_row", new[] { "Eigene Auflösung", "Custom resolution" } },
            { "gfx_res_custom_ok", new[] { "= {0} × {1} (nur die Breite ergibt 16:9)", "= {0} × {1} (a width alone gives 16:9)" } },
            { "gfx_res_custom_bad", new[] { "Zum Beispiel 2560x1440 (1440p) oder nur die Breite, 2560.", "For example 2560x1440 (1440p), or just the width, 2560." } },
            { "gfx_res_custom_off", new[] { "Eine Größe eingeben, die nicht in der Liste steht.", "Enter a size that isn't in the list." } },
            { "gfx_res_hint", new[] { "Automatisch verwendet die native Auflösung deines Monitors. Du kannst auch eine andere unterstützte Auflösung wählen.", "Automatic uses your monitor's native resolution. You can also choose another resolution it supports." } },
            { "gfx_mode", new[] { "Anzeigemodus", "Display mode" } },
            { "gfx_mode_fs", new[] { "Vollbild (60 Hz)", "Fullscreen (60 Hz)" } },
            { "gfx_mode_bl", new[] { "Randloses Fenster", "Borderless window" } },
            { "gfx_mode_win", new[] { "Fenster", "Window" } },
            { "gfx_aa", new[] { "Kantenglättung", "Anti-aliasing" } },
            { "gfx_off", new[] { "Aus", "Off" } },
            { "gfx_af", new[] { "Texturfilter", "Texture filtering" } },
            { "gfx_af_off", new[] { "Trilinear", "Trilinear" } },
            { "gfx_af_x", new[] { "{0}x anisotrop", "{0}x anisotropic" } },
            { "gfx_vsync", new[] { "VSync", "VSync" } },
            { "gfx_grain", new[] { "Filmkorn und Filmkratzer", "Film grain and scratches" } },

            // sound
            { "au_windows", new[] { "Lautsprecher", "Speakers" } },
            { "spk_unknown", new[] { "unbekannt", "unknown" } },
            { "spk_headphone", new[] { "Kopfhörer", "Headphones" } },
            { "spk_mono", new[] { "Mono", "Mono" } },
            { "spk_quad", new[] { "Quadro (4.0)", "Quad (4.0)" } },
            { "spk_stereo", new[] { "Stereo", "Stereo" } },
            { "spk_surround", new[] { "Surround", "Surround" } },
            { "spk_51", new[] { "5.1 Surround", "5.1 surround" } },
            { "spk_71", new[] { "7.1 Surround", "7.1 surround" } },
            { "au_open", new[] { "Windows-Sound", "Windows sound" } },
            { "au_windows_desc", new[] { "In Windows eingestellt: {0}.", "Set in Windows: {0}." } },
            { "au_output", new[] { "Audioprofil", "Audio profile" } },
            { "au_output_default", new[] { "Lautsprecher (Standard)", "Speakers (default)" } },
            { "au_headphones", new[] { "Kopfhörer (Stereo)", "Headphones (stereo)" } },
            { "au_output_desc", new[] { "Gilt ab dem nächsten Spielstart.", "Applies on the next game launch." } },
            { "au_surround_note", new[] { "5.1 ist für Surround-Lautsprecher vorgesehen. Bei Stereo können laute Effekte verzerren und Dialoge ausfallen.", "5.1 requires physical surround speakers. On stereo devices, loud effects may distort and dialogue may drop out." } },
            { "au_subtitles", new[] { "Untertitel", "Subtitles" } },
            { "au_note", new[] { "Das Spiel mischt seinen Ton selbst (FMOD Ex, ohne EAX). Lautstärken stellst du im Spiel ein.", "The game mixes its own sound (FMOD Ex, without EAX). Set the volume levels in the game." } },

            // mouse & keyboard
            { "mo_modern", new[] { "Moderne Maussteuerung", "Modern mouse control" } },
            { "mo_modern_desc", new[] { "Gleiche Drehung bei jeder Bildrate, Empfindlichkeit auf der Counter-Strike-Skala.", "The same turn at any frame rate, with sensitivity on the Counter-Strike scale." } },
            { "mo_sens", new[] { "Empfindlichkeit", "Sensitivity" } },
            { "mo_sens_game", new[] { "Im Spiel", "In game" } },
            { "mo_invert", new[] { "Maus umkehren", "Invert mouse" } },
            { "keys_title", new[] { "Tastenbelegung", "Key bindings" } },
            { "keys_hint", new[] { "Doppelklicken und eine Taste drücken.", "Double-click a binding, then press a key." } },
            { "keys_nofile", new[] { "Starte das Spiel einmal, dann erscheint die Belegung hier.", "Start the game once, then the bindings show here." } },
            { "keys_edit", new[] { "Ändern", "Change" } },
            { "keys_modern", new[] { "Modern (WASD)", "Modern (WASD)" } },
            { "keys_original", new[] { "Original", "Original" } },
            { "keys_press", new[] { "Taste, Maustaste oder Mausrad drücken.", "Press a key, mouse button or wheel." } },
            { "keys_esc", new[] { "Esc bricht ab. Entf gedrückt halten löscht die Belegung.", "Esc cancels. Hold Del to clear the binding." } },
            { "key_none", new[] { "–", "–" } },
            { "key_mouse_l", new[] { "Linke Maustaste", "Left mouse button" } },
            { "key_mouse_r", new[] { "Rechte Maustaste", "Right mouse button" } },
            { "key_mouse_m", new[] { "Mittlere Maustaste", "Middle mouse button" } },
            { "key_mouse_4", new[] { "Maustaste 4", "Mouse button 4" } },
            { "key_wheel_up", new[] { "Mausrad hoch", "Mouse wheel up" } },
            { "key_wheel_down", new[] { "Mausrad runter", "Mouse wheel down" } },
            { "key_backspace", new[] { "Rücktaste", "Backspace" } },
            { "key_space", new[] { "Leertaste", "Space" } },
            { "key_mouse_axis", new[] { "Mausachse {0}", "Mouse axis {0}" } },

            // controller
            { "pad_enable", new[] { "Controller verwenden", "Use controller" } },
            { "pad_on", new[] { "Controller verbunden.", "Controller connected." } },
            { "pad_on_ps", new[] { "PlayStation-Controller verbunden.", "PlayStation controller connected." } },
            { "pad_off", new[] { "Kein Controller gefunden.", "No controller found." } },
            { "pad_look", new[] { "Kamera-Tempo", "Camera speed" } },
            { "pad_invert", new[] { "Kamera vertikal umkehren", "Invert camera vertically" } },
            { "pad_layout", new[] { "Belegung", "Layout" } },
            { "pad_layout_hint", new[] { "Folgt deiner Tastenbelegung.", "Follows your key bindings." } },
            { "pad_move", new[] { "Bewegen", "Move" } },
            { "pad_lookaround", new[] { "Umsehen", "Look around" } },
            { "pad_menu", new[] { "Menü", "Menu" } },
            { "pad_nextweapon", new[] { "Nächste Waffe", "Next weapon" } },
            { "pad_menus", new[] { "In Menüs wählt das Steuerkreuz aus, der Stick bewegt den Zeiger, A oder Kreuz bestätigt, Menu oder Options geht zurück.", "In menus, the d-pad selects, the stick moves the pointer, A or Cross confirms, and Menu or Options goes back." } },
            { "pad_lstick", new[] { "Linker Stick", "Left stick" } },
            { "pad_rstick", new[] { "Rechter Stick", "Right stick" } },
            { "pad_l3", new[] { "Linker Stick drücken", "Left stick click" } },
            { "pad_r3", new[] { "Rechter Stick drücken", "Right stick click" } },
            { "pad_view", new[] { "View / Share", "View / Share" } },
            { "pad_a", new[] { "A / Kreuz", "A / Cross" } },
            { "pad_b", new[] { "B / Kreis", "B / Circle" } },
            { "pad_x", new[] { "X / Quadrat", "X / Square" } },
            { "pad_y", new[] { "Y / Dreieck", "Y / Triangle" } },
            { "pad_dup", new[] { "Steuerkreuz ↑", "D-pad ↑" } },
            { "pad_ddown", new[] { "Steuerkreuz ↓", "D-pad ↓" } },
            { "pad_dleft", new[] { "Steuerkreuz ←", "D-pad ←" } },
            { "pad_dright", new[] { "Steuerkreuz →", "D-pad →" } },

            // game
            { "ga_lang", new[] { "Spielsprache", "Game language" } },
            { "ga_intro", new[] { "Intro-Videos", "Intro videos" } },
            { "ga_intro_none", new[] { "Alle abspielen", "Play all" } },
            { "ga_intro_rec", new[] { "Empfohlene überspringen", "Skip recommended" } },
            { "ga_intro_all", new[] { "Alle überspringen", "Skip all" } },
            { "ga_intro_custom", new[] { "Eigene Auswahl", "Custom" } },
            { "ga_intro_desc_none", new[] { "Alle Intro-Videos laufen beim Start.", "Every intro video plays at startup." } },
            { "ga_intro_desc_recommended", new[] { "Überspringt den Copyright-Hinweis und das Bethesda-Logo. Headfirst-Logo, Warnung und Call-of-Cthulhu-Intro laufen weiter.", "Skips the copyright notice and the Bethesda logo. The Headfirst logo, the warning and the Call of Cthulhu intro still play." } },
            { "ga_intro_desc_all", new[] { "Überspringt alle Intro-Videos. Die Story-Videos bleiben.", "Skips every intro video. Story videos still play." } },
            { "ga_intro_desc_custom", new[] { "Wähle unten die Videos, die übersprungen werden. Story-Videos laufen immer.", "Choose the videos to skip below. Story videos always play." } },
            { "ga_intro_list", new[] { "Beim Start übersprungen", "Skipped at startup" } },
            { "intro_legal", new[] { "Copyright-Hinweis", "Copyright notice" } },
            { "intro_beth_logo", new[] { "Bethesda-Softworks-Logo", "Bethesda Softworks logo" } },
            { "intro_hf_logo", new[] { "Headfirst-Productions-Logo", "Headfirst Productions logo" } },
            { "intro_warning", new[] { "Warnung", "Warning" } },
            { "intro_cocdcote_logo", new[] { "Call-of-Cthulhu-Intro", "Call of Cthulhu intro" } },
            { "ga_savetime", new[] { "Spielstände mit 24-Stunden-Zeit", "24-hour time in save names" } },
            { "ga_savetime_note", new[] { "Mit dem 12-Stunden-Format (AM/PM) überschreibt das Spiel volle Speicherplätze nicht. Gilt nur für das Spiel.", "With a 12-hour (AM/PM) Windows time format, the game doesn't overwrite full save slots. Applies to the game only." } },
            { "ga_laa", new[] { "Large Address Aware", "Large Address Aware" } },
            { "ga_laa_desc", new[] { "Das 32-Bit-Spiel nutzt 4 GB Speicher statt 2 GB.", "Lets the 32-bit game use 4 GB of memory instead of 2 GB." } },
            { "ga_saves", new[] { "Spielstände", "Saved games" } },
            { "ga_saves_open", new[] { "Öffnen", "Open" } },

            // info
            { "info_game", new[] { "Spiel: {0}", "Game: {0}" } },
            { "info_studio", new[] { "Mod Studio", "Mod Studio" } },
            { "info_link_license", new[] { "Lizenz (PolyForm Noncommercial)", "License (PolyForm Noncommercial)" } },
            { "info_link_original", new[] { "HD Patch von BockwurstWilly", "HD Patch by BockwurstWilly" } },
            { "info_credits", new[] { "Danksagung", "Credits" } },
            { "info_site", new[] { "Projektseite", "Project page" } },
            { "info_version", new[] { "Version {0}", "Version {0}" } },
            { "info_gamecard", new[] { "Spiel", "Game" } },
            { "info_problems", new[] { "Probleme:", "Problems:" } },
            { "info_tested", new[] { "Getestete Spielversion.", "Tested game version." } },
            { "info_untested", new[] { "Kompatible, nicht getestete Spielversion.", "Compatible, untested game version." } },
            { "info_components", new[] { "Betreut von Corey Willis. Basiert auf dem CoC DCotE HD Patch von BockwurstWilly und nutzt Beiträge von cerwym, ThirteenAG und sucklead. Der Launcher steht unter der PolyForm Noncommercial License 1.0.0.", "Maintained by Corey Willis. Built on BockwurstWilly’s CoC DCotE HD Patch, with work by cerwym, ThirteenAG and sucklead. The launcher uses PolyForm Noncommercial 1.0.0." } },
            { "info_lang", new[] { "Sprache / Language", "Language / Sprache" } },
            { "lang_auto", new[] { "Automatisch (Windows-Sprache)", "Automatic (Windows language)" } },
            { "info_open", new[] { "Spielordner", "Game folder" } },
            { "info_readme", new[] { "Liesmich", "Readme" } },
            { "info_manual", new[] { "Handbuch", "Game manual" } },
            { "manual_pick", new[] { "Wo ist das Handbuch (PDF)? GOG bietet es Besitzern des Spiels als Extra zum Download an.", "Where is the game manual (PDF)? GOG offers it to owners of the game as an extra download." } },
            { "info_uninstall", new[] { "Entfernen", "Uninstall" } },
            { "info_updates", new[] { "Beim Start nach Updates suchen", "Check for updates on start" } },
            { "info_updates_desc", new[] { "Fragt höchstens einmal am Tag bei GitHub nach einer neueren Version. Es wird nichts heruntergeladen.", "Asks GitHub for a newer version at most once a day. Nothing is downloaded." } },
            { "info_check_now", new[] { "Jetzt suchen", "Check now" } },
            { "upd_available", new[] { "Version {0} ist verfügbar (installiert ist {1}). Die Seite der Version öffnen?", "Version {0} is available (you have {1}). Open the release page?" } },
            { "upd_current", new[] { "Version {0} ist die neueste.", "Version {0} is the latest." } },
            { "upd_failed", new[] { "GitHub war nicht erreichbar. Später noch einmal versuchen.", "Could not reach GitHub. Try again later." } },

            // status / errors
            { "st_saved", new[] { "Einstellungen gespeichert.", "Settings saved." } },
            { "hero_launcher", new[] { "Launcher  ·  Version {0}", "Launcher  ·  Version {0}" } },
            { "mods_note", new[] { "Mod-Pakete aus dem Ordner mods\\ModPacks des Spiels. Angehakte Pakete werden beim Spielen angewandt. Ändern zwei Pakete dasselbe, gewinnt das untere.", "Mod packs from the game's mods\\ModPacks folder. Ticked packs are applied when you select Play. Where two packs change the same thing, the lower one wins." } },
            { "mods_none", new[] { "Keine Mod-Pakete gefunden. Mit DCoTE Mod Studio exportierte Pakete erscheinen hier.", "No mod packs found. Packs exported from DCoTE Mod Studio show up here." } },
            { "mods_up", new[] { "Nach oben", "Move up" } },
            { "mods_down", new[] { "Nach unten", "Move down" } },
            { "mods_folder", new[] { "Mod-Ordner", "Mods folder" } },
            { "mods_refresh", new[] { "Aktualisieren", "Refresh" } },
            { "mods_import", new[] { "Importieren", "Import" } },
            { "mods_studio_get", new[] { "DCoTE Mod Studio", "Get DCoTE Mod Studio" } },
            { "mods_studio_desc", new[] { "Mit DCoTE Mod Studio änderst du Skripte, Level, Texturen, Töne und Texte und exportierst sie als Paket für diese Liste.", "DCoTE Mod Studio changes scripts, levels, textures, sounds and text, and exports them as a pack for this list." } },
            { "mods_studio", new[] { "Eigene Mods erstellen", "Make your own mods" } },
            { "mods_zipfilter", new[] { "Mod-Paket", "Mod pack" } },
            { "mods_replace", new[] { "Das Paket {0} ist schon da. Durch das aus der Zip-Datei ersetzen?", "The pack {0} is here already. Replace it with the one in the zip?" } },
            { "mods_imported", new[] { "{0} hinzugefügt. Hake es an, um es zu nutzen.", "Added {0}. Tick it to use it." } },
            { "mods_importedon", new[] { "{0} ersetzt; es bleibt angehakt.", "Replaced {0}; it stays ticked." } },
            { "mods_importfail", new[] { "Das Paket konnte nicht importiert werden:\n{0}", "The pack could not be imported:\n{0}" } },
            { "mods_level", new[] { "1 Level", "1 level" } },
            { "mods_levels", new[] { "{0} Level", "{0} levels" } },
            { "mods_textline", new[] { "1 Textzeile", "1 text line" } },
            { "mods_textlines", new[] { "{0} Textzeilen", "{0} text lines" } },
            { "mods_by", new[] { "von {0}", "by {0}" } },
            { "mods_scripts", new[] { "{0} Skripte", "{0} scripts" } },
            { "mods_script", new[] { "1 Skript", "1 script" } },
            { "mods_settings", new[] { "{0} Einstellungen", "{0} settings" } },
            { "mods_setting", new[] { "1 Einstellung", "1 setting" } },
            { "mods_files", new[] { "{0} Dateien", "{0} files" } },
            { "mods_file", new[] { "1 Datei", "1 file" } },
            { "mods_broken", new[] { "fehlerhaft", "can't be read" } },
            { "mods_brokeninfo", new[] { "Das Paket im Ordner {0} kann nicht gelesen werden:\n{1}", "The pack in the folder {0} can't be read:\n{1}" } },
            { "mods_credits", new[] { "Danksagung:", "Credits:" } },
            { "mods_changes", new[] { "Änderungen:", "Changes:" } },
            { "mods_madewith", new[] { "Erstellt mit {0}, {1}", "Made with {0}, {1}" } },
            { "mods_ai_yes", new[] { "KI-Nutzung: Laut Autor wurde KI für Inhalte dieser Mod verwendet (Bilder, Modelle, Töne, Stimmen oder Texte).", "AI usage: the author says AI was used to make art in this mod (pictures, models, sounds, voices or writing)." } },
            { "mods_ai_no", new[] { "KI-Nutzung: Laut Autor wurde für die Inhalte dieser Mod keine KI verwendet.", "AI usage: the author says no AI was used to make art in this mod." } },
            { "mods_ai_unknown", new[] { "KI-Nutzung: vom Autor nicht angegeben.", "AI usage: not stated by the author." } },
            { "mods_ai_note", new[] { "KI verwendet für: {0}", "AI was used for: {0}" } },
            { "mods_tags", new[] { "Schlagwörter: {0}", "Tags: {0}" } },
            { "mods_newgame", new[] { "Wirkt erst in einem neuen Spiel.", "Takes effect in a new game." } },
            { "mods_needtool", new[] { "Ändert Level-Skripte, Objekte oder Texte: dafür wird dcotemod.exe gebraucht, das nicht gefunden wurde. Führe das Setup erneut aus.", "Changes level scripts, props or text: this needs dcotemod.exe, which was not found. Run the setup again." } },
            { "st_mods", new[] { "Mods werden angewandt …", "Applying mods…" } },
            { "err_mods", new[] { "Nicht alle Mods konnten angewandt werden:\n\n{0}\n\nTrotzdem spielen?", "Not all mods could be applied:\n\n{0}\n\nPlay anyway?" } },
            { "st_problem", new[] { "Diese Spielversion wird nicht vollständig unterstützt. Siehe Info.", "This game version isn't fully supported. See About." } },
            { "st_notinstalled", new[] { "Dateien des Launchers fehlen. Führe das Setup erneut aus.", "Launcher files are missing. Run the setup again." } },
            { "err_running", new[] { "Das Spiel läuft gerade. Bitte zuerst beenden.", "The game is running. Please quit it first." } },
            { "err_save", new[] { "Speichern fehlgeschlagen: {0}", "Saving failed: {0}" } },
            { "err_start", new[] { "Spielstart fehlgeschlagen: {0}", "Could not start the game: {0}" } },
            { "err_nogame", new[] { "Call of Cthulhu: Dark Corners of the Earth (GOG) wurde nicht gefunden.", "Call of Cthulhu: Dark Corners of the Earth (GOG) was not found." } },

            // setup
            { "su_title", new[] { "Dark Corners of the Earth Launcher: Setup", "Dark Corners of the Earth Launcher Setup" } },
            { "su_options", new[] { "Optionen", "Options" } },
            { "su_hero", new[] { "Setup  ·  Version {0}", "Setup  ·  Version {0}" } },
            { "su_folder", new[] { "Spielordner (GOG-Version)", "Game folder (GOG release)" } },
            { "su_browse", new[] { "Durchsuchen", "Browse" } },
            { "su_browse_desc", new[] { "Ordner von Call of Cthulhu: Dark Corners of the Earth wählen (enthält den Ordner Engine)", "Choose the Call of Cthulhu: Dark Corners of the Earth folder (contains the Engine folder)" } },
            { "su_bad", new[] { "Hier kann der Launcher nicht installiert werden:", "The launcher can't be installed here:" } },
            { "su_ok_tested", new[] { "Spiel gefunden: getestete GOG-Version.", "Game found: tested GOG release." } },
            { "su_ok_untested", new[] { "Spiel gefunden: kompatible, aber nicht getestete Version.", "Game found: compatible but untested version." } },
            { "su_install", new[] { "Installieren", "Install" } },
            { "su_update", new[] { "Aktualisieren", "Update" } },
            { "su_uninstall", new[] { "Deinstallieren", "Uninstall" } },
            { "su_launch", new[] { "Launcher starten", "Start launcher" } },
            { "su_desktop", new[] { "Verknüpfung auf dem Desktop", "Desktop shortcut" } },
            { "su_startmenu", new[] { "Einträge im Startmenü", "Start menu entries" } },
            { "su_success", new[] { "Installiert.\n\nStarte das Spiel über „Dark Corners of the Earth Launcher“ oder wie gewohnt über GOG Galaxy.", "Installed.\n\nStart the game from \"Dark Corners of the Earth Launcher\" or from GOG Galaxy as usual." } },
            { "su_removed", new[] { "Entfernt. Die Originaldateien sind wiederhergestellt, Spielstände bleiben.", "Removed. The original files are restored and your saved games are kept." } },
            { "su_uninstall_confirm", new[] { "Den Launcher wirklich deinstallieren?\nAlle Originaldateien werden wiederhergestellt.", "Uninstall the launcher?\nAll original files will be restored." } },
            { "su_note", new[] { "Nach „Dateien prüfen“ in GOG Galaxy das Setup erneut ausführen.", "After \"Verify / Repair\" in GOG Galaxy, run the setup again." } },
            { "lnk_uninstall", new[] { "Dark Corners of the Earth Launcher entfernen", "Uninstall Dark Corners of the Earth Launcher" } },
            { "err_check", new[] { "Die Spieldateien passen nicht:", "The game files don't match:" } },
            { "err_nobackup", new[] { "Keine Sicherung gefunden. Der Launcher scheint nicht installiert zu sein.", "No backup found. The launcher doesn't seem to be installed." } },
            { "err_nowrite", new[] { "Keine Schreibrechte für {0}.", "No write access to {0}." } },
            { "log_backup", new[] { "Originaldateien gesichert nach {0}", "Original files backed up to {0}" } },
            { "log_update", new[] { "Aktualisierung: vorhandene Sicherung wird beibehalten", "Update: keeping the existing backup" } },
            { "log_copy", new[] { "kopiert: {0}", "copied: {0}" } },
            { "log_keep", new[] { "behalten (eigene Einstellungen): {0}", "kept (your settings): {0}" } },
            { "log_laa", new[] { "CoCMainWin32.exe: Large Address Aware gesetzt", "CoCMainWin32.exe: Large Address Aware set" } },
            { "log_registry", new[] { "Spieleinstellungen (Registry) gesetzt", "Game settings (registry) written" } },
            { "log_intro", new[] { "Logo-Videos beiseitegelegt", "Logo videos moved aside" } },
            { "log_shortcuts", new[] { "Verknüpfungen angelegt", "Shortcuts created" } },
            { "log_done", new[] { "Fertig.", "Done." } },
            { "log_delete", new[] { "entfernt: {0}", "removed: {0}" } },
            { "log_restore", new[] { "wiederhergestellt: {0}", "restored: {0}" } },
            { "log_leftover", new[] { "Ordner {0} konnte nicht entfernt werden ({1}). Lösche ihn später von Hand.", "Folder {0} could not be removed ({1}). Delete it later by hand." } },
            { "log_uninstalled", new[] { "Launcher entfernt.", "Launcher removed." } },
        };
    }
}
