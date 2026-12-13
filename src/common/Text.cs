using System.Collections.Generic;
using System.Globalization;

namespace CoCHD
{
    static class Version
    {
        public const string Text = "0.4.17";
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

    /// <summary>UI texts in every language of the launcher: the Windows display language, or the choice under About.
    /// A text that changes in one language has to change in all of them: tests\languages_test.ps1 checks it.</summary>
    static class T
    {
        /// <summary>The languages, in the order of the texts below: code and own name.</summary>
        public static readonly string[,] Languages = { { "de", "Deutsch" }, { "en", "English" }, { "es", "Español" }, { "fr", "Français" }, { "ja", "日本語" } };

        static readonly int WindowsLanguage = IndexOf(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        static int current = WindowsLanguage < 0 ? IndexOf("en") : WindowsLanguage;
        public static string Language = "auto";     // auto, or a code from Languages

        static int IndexOf(string code)
        {
            for (int i = 0; i < Languages.GetLength(0); i++)
                if (Languages[i, 0] == code)
                    return i;
            return -1;
        }

        /// <summary>The code of the language in use, also when the choice is automatic.</summary>
        public static string Code { get { return Languages[current, 0]; } }

        public static void SetLanguage(string lang)
        {
            lang = (lang ?? "auto").Trim().ToLowerInvariant();
            int i = IndexOf(lang);
            Language = i < 0 ? "auto" : lang;
            if (i < 0)
                i = WindowsLanguage < 0 ? IndexOf("en") : WindowsLanguage;
            current = i;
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
            string[] texts;
            if (!Texts.TryGetValue(key, out texts))
                return key;
            var s = texts[current];
            return args.Length > 0 ? string.Format(s, args) : s;
        }

        /// <summary>A text in every language, for names that an earlier setup may have used.</summary>
        public static string[] All(string key) { return Texts[key]; }

        // German, English, Spanish, French, Japanese
        static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            // game check
            { "chk_nodir", new[] {
                "Ordner nicht gefunden.",
                "Folder not found.",
                "No se encontró la carpeta.",
                "Dossier introuvable.",
                "フォルダーが見つかりません。" } },
            { "chk_missing", new[] {
                "{0} fehlt.",
                "{0} is missing.",
                "Falta {0}.",
                "{0} est manquant.",
                "{0} がありません。" } },
            { "chk_sig", new[] {
                "CoCMainWin32.exe ist eine unbekannte Spielversion ({0}-Code nicht gefunden). Benötigt wird die GOG-Version.",
                "CoCMainWin32.exe is an unknown game version ({0} code not found). The GOG release is required.",
                "CoCMainWin32.exe es una versión desconocida del juego (no se encontró el código {0}). Se necesita la versión de GOG.",
                "CoCMainWin32.exe est une version inconnue du jeu (code {0} introuvable). La version GOG est requise.",
                "CoCMainWin32.exe は不明なバージョンです({0} のコードが見つかりません)。GOG 版が必要です。" } },
            { "chk_unknown_build", new[] {
                "unbekannter Build, kompatibel",
                "unknown build, compatible",
                "compilación desconocida, compatible",
                "build inconnu, compatible",
                "不明なビルド(互換性あり)" } },

            // launcher frame
            { "kiss_caption", new[] {
                "Keep It Simple Stupid",
                "Keep It Simple Stupid",
                "Keep It Simple Stupid",
                "Keep It Simple Stupid",
                "Keep It Simple Stupid" } },
            { "kiss_on", new[] {
                "Ausgeblendete Einstellungen gelten weiter.",
                "Hidden settings still apply.",
                "Los ajustes ocultos siguen activos.",
                "Les réglages masqués restent actifs.",
                "非表示の設定も引き続き有効です。" } },
            { "kiss_off", new[] {
                "Alle Einstellungen werden gezeigt.",
                "All settings are shown.",
                "Se muestran todos los ajustes.",
                "Tous les réglages sont affichés.",
                "すべての設定を表示しています。" } },
            { "nav_gfx", new[] {
                "Grafik",
                "Graphics",
                "Gráficos",
                "Graphismes",
                "グラフィック" } },
            { "nav_display", new[] {
                "Anzeige",
                "Display",
                "Pantalla",
                "Affichage",
                "画面" } },
            { "nav_reshade", new[] {
                "ReShade",
                "ReShade",
                "ReShade",
                "ReShade",
                "ReShade" } },
            { "addon_none", new[] {
                "Noch nicht hinzugefügt.",
                "Not added yet.",
                "Aún no se ha añadido.",
                "Pas encore ajouté.",
                "まだ追加されていません。" } },
            { "addon_page", new[] {
                "Webseite",
                "Open page",
                "Abrir página",
                "Ouvrir la page",
                "ページを開く" } },
            { "addon_archives", new[] {
                "Archive wählen",
                "Choose archives",
                "Elegir archivos",
                "Choisir les archives",
                "アーカイブを選択" } },
            { "addon_file", new[] {
                "Datei wählen",
                "Choose file",
                "Elegir archivo",
                "Choisir un fichier",
                "ファイルを選択" } },
            { "addon_folder", new[] {
                "Ordner wählen",
                "Choose folder",
                "Elegir carpeta",
                "Choisir un dossier",
                "フォルダーを選択" } },
            { "addon_folder_hint", new[] {
                "Den Ordner mit dem entpackten Download wählen.",
                "Choose the folder with the unpacked download.",
                "Elige la carpeta con la descarga descomprimida.",
                "Choisissez le dossier contenant le téléchargement décompressé.",
                "展開したダウンロードのフォルダーを選択してください。" } },
            { "addon_filter", new[] {
                "Downloads",
                "Downloads",
                "Descargas",
                "Téléchargements",
                "ダウンロード" } },
            { "addon_remove", new[] {
                "Entfernen",
                "Remove",
                "Quitar",
                "Supprimer",
                "削除" } },
            { "addon_removing", new[] {
                "Wird entfernt...",
                "Removing...",
                "Quitando...",
                "Suppression...",
                "削除しています..." } },
            { "addon_removed", new[] {
                "Entfernt.",
                "Removed.",
                "Quitado.",
                "Supprimé.",
                "削除しました。" } },
            { "addon_failed", new[] {
                "Das hat nicht funktioniert:\n\n{0}",
                "That didn't work:\n\n{0}",
                "No ha funcionado:\n\n{0}",
                "Cela n'a pas fonctionné\u00A0:\n\n{0}",
                "処理できませんでした:\n\n{0}" } },
            { "dl_empty", new[] {
                "{0} ist leer oder fehlt. Ist der Download fertig?",
                "{0} is empty or missing. Has the download finished?",
                "{0} está vacío o no existe. ¿Ha terminado la descarga?",
                "{0} est vide ou manquant. Le téléchargement est-il terminé\u00A0?",
                "{0} が空か、見つかりません。ダウンロードは完了していますか?" } },
            { "dl_unreadable", new[] {
                "{0} lässt sich nicht entpacken. Vielleicht ist der Download unvollständig. Sonst mit 7-Zip selbst entpacken und den Ordner wählen.",
                "{0} can't be unpacked. The download may be incomplete. If it isn't, unpack it yourself with 7-Zip and choose the folder.",
                "No se puede descomprimir {0}. Puede que la descarga esté incompleta. Si no lo está, descomprímela con 7-Zip y elige la carpeta.",
                "Impossible de décompresser {0}. Le téléchargement est peut-être incomplet. Sinon, décompressez-le avec 7-Zip et choisissez le dossier.",
                "{0} を展開できません。ダウンロードが不完全な可能性があります。完了している場合は、7-Zip で展開してからフォルダーを選択してください。" } },
            { "dl_space", new[] {
                "Zu wenig freier Speicherplatz: {0} GB werden benötigt, {1} GB sind frei.",
                "Not enough free space: {0} GB needed, {1} GB free.",
                "No hay espacio suficiente: se necesitan {0} GB y hay {1} GB libres.",
                "Espace libre insuffisant\u00A0: {0} Go nécessaires, {1} Go libres.",
                "空き容量が足りません。{0} GB 必要ですが、空きは {1} GB です。" } },
            { "tex_group", new[] {
                "Texturen",
                "Textures",
                "Texturas",
                "Textures",
                "テクスチャ" } },
            { "tex_title", new[] {
                "Sharp Corners of the Earth",
                "Sharp Corners of the Earth",
                "Sharp Corners of the Earth",
                "Sharp Corners of the Earth",
                "Sharp Corners of the Earth" } },
            { "tex_add", new[] {
                "Texturpaket hinzufügen",
                "Add the texture pack",
                "Añadir el paquete de texturas",
                "Ajouter le pack de textures",
                "テクスチャパックを追加" } },
            { "tex_add_desc", new[] {
                "Hauptdatei und Patch 1 von Ridiculous Death bei Nexus Mods laden, dann hier die Archive wählen. Die Dateien des Spiels werden nicht ersetzt.",
                "Download the main file and Patch 1 by Ridiculous Death from Nexus Mods, then choose the archives here. The game's own files aren't replaced.",
                "Descarga de Nexus Mods el archivo principal y el Patch 1 de Ridiculous Death y elige aquí los archivos comprimidos. Los archivos del juego no se sustituyen.",
                "Téléchargez le fichier principal et le Patch 1 de Ridiculous Death sur Nexus Mods, puis choisissez les archives ici. Les fichiers du jeu ne sont pas remplacés.",
                "Nexus Mods から Ridiculous Death のメインファイルと Patch 1 をダウンロードし、ここでアーカイブを選択します。ゲーム本体のファイルは置き換えません。" } },
            { "tex_note", new[] {
                "Benötigt entpackt etwa 5 GB. Large Address Aware (Kompatibilität) eingeschaltet lassen. Ändert ein Mod dieselbe Datei, gilt die des Mods. Für schärfere Texturen: qUINT unter ReShade.",
                "Takes about 5 GB unpacked. Keep Large Address Aware (Compatibility) on. If a mod changes the same file, the mod's is used. For sharper textures, add qUINT under ReShade.",
                "Ocupa unos 5 GB descomprimido. Deja activado Large Address Aware (Compatibilidad). Si un mod cambia el mismo archivo, se usa el del mod. Para texturas más nítidas, añade qUINT en ReShade.",
                "Occupe environ 5 Go une fois décompressé. Laissez Large Address Aware (Compatibilité) activé. Si un mod modifie le même fichier, celui du mod est utilisé. Pour des textures plus nettes, ajoutez qUINT dans ReShade.",
                "展開後のサイズは約 5 GB です。「互換性」の Large Address Aware はオンのままにしてください。MOD が同じファイルを変更する場合は、MOD のファイルが使われます。テクスチャをよりくっきりさせるには、ReShade で qUINT を追加してください。" } },
            { "tex_installed", new[] {
                "{0} Dateien, {1} GB.",
                "{0} files, {1} GB.",
                "{0} archivos, {1} GB.",
                "{0} fichiers, {1} Go.",
                "{0} ファイル、{1} GB。" } },
            { "tex_working", new[] {
                "Texturpaket wird hinzugefügt...",
                "Adding the texture pack...",
                "Añadiendo el paquete de texturas...",
                "Ajout du pack de textures...",
                "テクスチャパックを追加しています..." } },
            { "tex_added", new[] {
                "Texturpaket hinzugefügt: {0} Dateien. Zum Speichern Übernehmen wählen.",
                "Texture pack added: {0} files. Select Apply to save.",
                "Paquete de texturas añadido: {0} archivos. Selecciona Aplicar para guardar.",
                "Pack de textures ajouté\u00A0: {0} fichiers. Sélectionnez Appliquer pour enregistrer.",
                "テクスチャパックを追加しました({0} ファイル)。「適用」を選ぶと保存されます。" } },
            { "tex_newer", new[] {
                "Neuere Versionen dieser Dateien sind schon vorhanden.",
                "Newer versions of these files are already there.",
                "Ya hay versiones más recientes de estos archivos.",
                "Des versions plus récentes de ces fichiers sont déjà présentes.",
                "これらのファイルの新しいバージョンがすでにあります。" } },
            { "tex_wrong", new[] {
                "{0} enthält keine Texturen für dieses Spiel.",
                "{0} has no textures for this game.",
                "{0} no contiene texturas para este juego.",
                "{0} ne contient aucune texture pour ce jeu.",
                "{0} にはこのゲームのテクスチャが含まれていません。" } },
            { "tex_same", new[] {
                "Das Spiel hat diese Dateien schon. Wurde das Paket von Hand in den Spielordner kopiert, ist hier nichts zu tun.",
                "The game already has these files. If you copied the pack into the game folder yourself, there's nothing to do here.",
                "El juego ya tiene estos archivos. Si copiaste el paquete a mano en la carpeta del juego, no tienes que hacer nada aquí.",
                "Le jeu possède déjà ces fichiers. Si vous avez copié le pack vous-même dans le dossier du jeu, il n'y a rien à faire ici.",
                "これらのファイルはすでにゲームにあります。パックを手動でゲームフォルダーにコピーした場合、ここでの操作は不要です。" } },
            { "tex_remove", new[] {
                "Das Texturpaket aus dem Spielordner entfernen? Die heruntergeladenen Archive bleiben.",
                "Remove the texture pack from the game folder? Your downloaded archives stay.",
                "¿Quitar el paquete de texturas de la carpeta del juego? Los archivos descargados se conservan.",
                "Supprimer le pack de textures du dossier du jeu\u00A0? Les archives téléchargées sont conservées.",
                "テクスチャパックをゲームフォルダーから削除しますか? ダウンロードしたアーカイブは残ります。" } },
            { "rs_use", new[] {
                "ReShade verwenden",
                "Use ReShade",
                "Usar ReShade",
                "Utiliser ReShade",
                "ReShade を使う" } },
            { "rs_installed", new[] {
                "ReShade {0}. Gilt beim nächsten Spielstart.",
                "ReShade {0}. Applies on the next game launch.",
                "ReShade {0}. Se aplica la próxima vez que inicies el juego.",
                "ReShade {0}. S'applique au prochain lancement du jeu.",
                "ReShade {0}。次回のゲーム起動時に適用されます。" } },
            { "rs_nobase", new[] {
                "ReShade {0}. Es fehlen noch Effekte: Nostalgy oder die Standardeffekte hinzufügen.",
                "ReShade {0}. Effects are missing: add Nostalgy or the standard effects.",
                "ReShade {0}. Faltan efectos: añade Nostalgy o los efectos estándar.",
                "ReShade {0}. Il manque des effets\u00A0: ajoutez Nostalgy ou les effets standard.",
                "ReShade {0}。エフェクトがありません。Nostalgy または標準エフェクトを追加してください。" } },
            { "rs_other", new[] {
                "Im Ordner Engine liegt die d3d9.dll eines anderen Programms. Sie muss weg, bevor ReShade laufen kann.",
                "Another program's d3d9.dll is in the Engine folder. It has to go before ReShade can run.",
                "En la carpeta Engine hay un d3d9.dll de otro programa. Hay que quitarlo para poder usar ReShade.",
                "Le dossier Engine contient le d3d9.dll d'un autre programme. Il faut le retirer pour que ReShade puisse fonctionner.",
                "Engine フォルダーに別のプログラムの d3d9.dll があります。ReShade を使うには、取り除く必要があります。" } },
            { "rs_look", new[] {
                "Effekte",
                "Effects",
                "Efectos",
                "Effets",
                "エフェクト" } },
            { "rs_preset", new[] {
                "Voreinstellung",
                "Preset",
                "Preajuste",
                "Préréglage",
                "プリセット" } },
            { "rs_preset_desc", new[] {
                "Die ReShade-Voreinstellung, die unten geändert wird.",
                "The ReShade preset that the settings below change.",
                "El preajuste de ReShade que cambian los ajustes de abajo.",
                "Le préréglage ReShade modifié par les réglages ci-dessous.",
                "下の設定で変更する ReShade プリセットです。" } },
            { "rs_sharp", new[] {
                "Schärfen",
                "Sharpening",
                "Nitidez",
                "Netteté",
                "シャープ" } },
            { "rs_sharp_desc", new[] {
                "Holt Details zurück, die das Spiel verwischt. Aus qUINT.",
                "Brings back detail that the game blurs. From qUINT.",
                "Recupera detalles que el juego difumina. De qUINT.",
                "Fait ressortir les détails que le jeu rend flous. Issu de qUINT.",
                "ゲームがぼかしたディテールを復元します。qUINT のエフェクトです。" } },
            { "rs_smaa", new[] {
                "Kantenglättung (SMAA)",
                "Smooth edges (SMAA)",
                "Suavizado de bordes (SMAA)",
                "Lissage des contours (SMAA)",
                "輪郭を滑らかに(SMAA)" } },
            { "rs_smaa_desc", new[] {
                "Aus Nostalgy oder SweetFX.",
                "From Nostalgy or SweetFX.",
                "De Nostalgy o SweetFX.",
                "Issu de Nostalgy ou de SweetFX.",
                "Nostalgy または SweetFX のエフェクトです。" } },
            { "rs_bloom", new[] {
                "Leuchten (Bloom)",
                "Bloom",
                "Resplandor (bloom)",
                "Halo lumineux (bloom)",
                "ブルーム" } },
            { "rs_bloom_desc", new[] {
                "Lichthof um helle Stellen. Aus qUINT.",
                "A glow around bright areas. From qUINT.",
                "Un halo alrededor de las zonas brillantes. De qUINT.",
                "Une lueur autour des zones claires. Issu de qUINT.",
                "明るい部分の周りに光のにじみを加えます。qUINT のエフェクトです。" } },
            { "rs_film", new[] {
                "Filmfarben",
                "Film colors",
                "Colores de película",
                "Couleurs de film",
                "フィルム調の色" } },
            { "rs_film_desc", new[] {
                "Technicolor-Look. Aus SweetFX.",
                "A Technicolor look. From SweetFX.",
                "Un aspecto Technicolor. De SweetFX.",
                "Un rendu Technicolor. Issu de SweetFX.",
                "テクニカラー風の色合いにします。SweetFX のエフェクトです。" } },
            { "rs_crt", new[] {
                "Röhrenbildschirm",
                "CRT screen",
                "Pantalla CRT",
                "Écran cathodique",
                "ブラウン管" } },
            { "rs_crt_desc", new[] {
                "Bildzeilen und Wölbung. Aus SweetFX.",
                "Scanlines and curvature. From SweetFX.",
                "Líneas de barrido y curvatura. De SweetFX.",
                "Lignes de balayage et courbure. Issu de SweetFX.",
                "走査線と画面の湾曲を加えます。SweetFX のエフェクトです。" } },
            { "rs_exposure", new[] {
                "Farbkorrektur: Belichtung",
                "Color: exposure",
                "Color: exposición",
                "Couleur\u00A0: exposition",
                "色補正: 露出" } },
            { "rs_exposure_desc", new[] {
                "Der Schalter gilt für alle drei Regler. Aus qUINT.",
                "The switch is for all three sliders. From qUINT.",
                "El interruptor sirve para los tres controles. De qUINT.",
                "L'interrupteur vaut pour les trois curseurs. Issu de qUINT.",
                "このスイッチは 3 つのスライダー共通です。qUINT のエフェクトです。" } },
            { "rs_contrast", new[] {
                "Farbkorrektur: Kontrast",
                "Color: contrast",
                "Color: contraste",
                "Couleur\u00A0: contraste",
                "色補正: コントラスト" } },
            { "rs_contrast_desc", new[] {
                "0 % ändert nichts.",
                "0% changes nothing.",
                "0 % no cambia nada.",
                "0\u00A0% ne change rien.",
                "0% で変化なしです。" } },
            { "rs_saturation", new[] {
                "Farbkorrektur: Sättigung",
                "Color: saturation",
                "Color: saturación",
                "Couleur\u00A0: saturation",
                "色補正: 彩度" } },
            { "rs_saturation_desc", new[] {
                "0 % ändert nichts.",
                "0% changes nothing.",
                "0 % no cambia nada.",
                "0\u00A0% ne change rien.",
                "0% で変化なしです。" } },
            { "rs_keys", new[] {
                "Im Spiel: Pos1 öffnet das ReShade-Menü mit allen Einstellungen, Einfg schaltet die Effekte um. Reagiert die Maus dort nicht: Strg+Tab, Pfeiltasten und Leertaste. Effekte mit Tiefeninformation brauchen Kantenglättung (MSAA) auf Aus.",
                "In the game, Home opens ReShade's menu with every setting, and Insert turns the effects on and off. If the mouse doesn't work there, use Ctrl+Tab, the arrow keys, and Space. Effects that use depth need anti-aliasing (MSAA) off.",
                "En el juego, Inicio abre el menú de ReShade con todos los ajustes e Insert activa o desactiva los efectos. Si el ratón no responde ahí, usa Ctrl+Tab, las flechas y Espacio. Los efectos que usan la profundidad necesitan el suavizado de bordes (MSAA) desactivado.",
                "Dans le jeu, Origine ouvre le menu de ReShade avec tous les réglages et Inser active ou désactive les effets. Si la souris n'y répond pas, utilisez Ctrl+Tab, les flèches et Espace. Les effets qui utilisent la profondeur nécessitent de désactiver l'anticrénelage (MSAA).",
                "ゲーム中は Home で全設定を含む ReShade メニューが開き、Insert でエフェクトのオンとオフを切り替えます。メニューでマウスが動かない場合は、Ctrl+Tab、矢印キー、スペースを使ってください。深度を使うエフェクトには、アンチエイリアス(MSAA)をオフにする必要があります。" } },
            { "rs_trust", new[] {
                "Nur Dateien von diesen Seiten oder aus anderen vertrauenswürdigen Quellen hinzufügen: ReShade läuft im Spiel mit.",
                "Only add files from these pages or other sources you trust. ReShade runs inside the game.",
                "Añade solo archivos de estas páginas u otras fuentes de confianza. ReShade se ejecuta dentro del juego.",
                "N'ajoutez que des fichiers provenant de ces pages ou d'autres sources fiables. ReShade s'exécute dans le jeu.",
                "追加するのは、これらのページか、信頼できる配布元のファイルだけにしてください。ReShade はゲーム内で動作します。" } },
            { "rs_setup", new[] {
                "Einrichten",
                "Set up",
                "Configuración",
                "Configuration",
                "セットアップ" } },
            { "rs_setup_note", new[] {
                "Jeden gewünschten Download über Webseite holen, dann daneben über Datei wählen hinzufügen. Beginne mit ReShade. Die Setup-Datei muss nicht ausgeführt werden.",
                "Get each download you want with Open page, then add it with Choose file next to it. Start with ReShade. You don't need to run its setup file.",
                "Consigue cada descarga que quieras con Abrir página y añádela con Elegir archivo, justo al lado. Empieza por ReShade. No hace falta ejecutar su instalador.",
                "Récupérez chaque téléchargement voulu avec Ouvrir la page, puis ajoutez-le avec Choisir un fichier juste à côté. Commencez par ReShade. Il n'est pas nécessaire de lancer son programme d'installation.",
                "必要なものを「ページを開く」からダウンロードし、隣の「ファイルを選択」で追加します。最初に ReShade を追加してください。セットアップファイルを実行する必要はありません。" } },
            { "rs_get", new[] {
                "Die aktuelle Version von crosire. Für Effekte zusätzlich Nostalgy oder die Standardeffekte hinzufügen.",
                "The current version by crosire. For effects, also add Nostalgy or the standard effects.",
                "La versión actual, de crosire. Para tener efectos, añade también Nostalgy o los efectos estándar.",
                "La version actuelle, par crosire. Pour avoir des effets, ajoutez aussi Nostalgy ou les effets standard.",
                "crosire による最新版です。エフェクトを使うには、Nostalgy または標準エフェクトも追加してください。" } },
            { "rs_nostalgy", new[] {
                "Fertiger Look für dieses Spiel von Losk333, mit ReShade 5.3 und Effekten.",
                "A ready-made look for this game by Losk333, with ReShade 5.3 and effects.",
                "Un aspecto ya preparado para este juego, de Losk333, con ReShade 5.3 y efectos.",
                "Un rendu prêt à l'emploi pour ce jeu, par Losk333, avec ReShade 5.3 et des effets.",
                "Losk333 によるこのゲーム用のプリセットです。ReShade 5.3 とエフェクトが含まれます。" } },
            { "rs_quint", new[] {
                "Schärfen und mehr von Pascal Gilcher. Bei GitHub: Code, dann Download ZIP.",
                "Sharpening and more by Pascal Gilcher. On GitHub, select Code, then Download ZIP.",
                "Nitidez y más, de Pascal Gilcher. En GitHub, selecciona Code y luego Download ZIP.",
                "Netteté et plus encore, par Pascal Gilcher. Sur GitHub, sélectionnez Code, puis Download ZIP.",
                "Pascal Gilcher によるシャープなどのエフェクトです。GitHub で Code、Download ZIP の順に選択します。" } },
            { "rs_standard", new[] {
                "Standardeffekte",
                "Standard effects",
                "Efectos estándar",
                "Effets standard",
                "標準エフェクト" } },
            { "rs_standard_desc", new[] {
                "Nur ohne Nostalgy nötig. Bei GitHub: Code, dann Download ZIP.",
                "Only needed without Nostalgy. On GitHub, select Code, then Download ZIP.",
                "Solo hacen falta sin Nostalgy. En GitHub, selecciona Code y luego Download ZIP.",
                "Nécessaires uniquement sans Nostalgy. Sur GitHub, sélectionnez Code, puis Download ZIP.",
                "Nostalgy を使わない場合のみ必要です。GitHub で Code、Download ZIP の順に選択します。" } },
            { "rs_there", new[] {
                "{0} (hinzugefügt)",
                "{0} (added)",
                "{0} (añadido)",
                "{0} (ajouté)",
                "{0}(追加済み)" } },
            { "rs_more", new[] {
                "Andere Dateien",
                "Other files",
                "Otros archivos",
                "Autres fichiers",
                "その他のファイル" } },
            { "rs_more_desc", new[] {
                "Ein entpackter Download oder ein anderes Paket mit ReShade-Effekten.",
                "An unpacked download, or any other pack of ReShade effects.",
                "Una descarga descomprimida o cualquier otro paquete de efectos de ReShade.",
                "Un téléchargement décompressé ou tout autre pack d'effets ReShade.",
                "展開済みのダウンロードや、その他の ReShade エフェクトパックを追加します。" } },
            { "rs_working", new[] {
                "ReShade wird eingerichtet...",
                "Setting up ReShade...",
                "Configurando ReShade...",
                "Configuration de ReShade...",
                "ReShade をセットアップしています..." } },
            { "rs_added", new[] {
                "ReShade ist eingerichtet.",
                "ReShade is set up.",
                "ReShade está configurado.",
                "ReShade est configuré.",
                "ReShade のセットアップが完了しました。" } },
            { "rs_added_nodll", new[] {
                "Effekte hinzugefügt. ReShade selbst fehlt noch.",
                "Effects added. ReShade itself is still missing.",
                "Efectos añadidos. Aún falta ReShade.",
                "Effets ajoutés. ReShade lui-même manque encore.",
                "エフェクトを追加しました。ReShade 本体がまだありません。" } },
            { "rs_wrong", new[] {
                "{0} enthält weder ReShade noch Effekte.",
                "{0} has neither ReShade nor effects in it.",
                "{0} no contiene ni ReShade ni efectos.",
                "{0} ne contient ni ReShade ni effets.",
                "{0} には ReShade もエフェクトも含まれていません。" } },
            { "rs_notthis", new[] {
                "{1} fehlt noch.\n\nDie Datei {0} enthielt etwas anderes für ReShade. Es wurde hinzugefügt.",
                "{1} is still missing.\n\nThe file {0} had something else for ReShade in it, which was added.",
                "Aún falta {1}.\n\nEl archivo {0} contenía otra cosa para ReShade y se ha añadido.",
                "{1} manque encore.\n\nLe fichier {0} contenait autre chose pour ReShade, qui a été ajouté.",
                "{1} がまだありません。\n\nファイル {0} には ReShade 用の別の内容が含まれていたため、それを追加しました。" } },
            { "rs_remove", new[] {
                "ReShade mit allen hier hinzugefügten Effekten und Voreinstellungen entfernen? Eigene Änderungen daran gehen verloren.",
                "Remove ReShade with all effects and presets added here? Your changes to them are lost.",
                "¿Quitar ReShade con todos los efectos y preajustes añadidos aquí? Perderás los cambios que hayas hecho en ellos.",
                "Supprimer ReShade avec tous les effets et préréglages ajoutés ici\u00A0? Les modifications que vous y avez apportées seront perdues.",
                "ReShade と、ここで追加したすべてのエフェクトとプリセットを削除しますか? 変更した内容は失われます。" } },
            { "nav_compatibility", new[] {
                "Kompatibilität",
                "Compatibility",
                "Compatibilidad",
                "Compatibilité",
                "互換性" } },
            { "gfx_quality", new[] {
                "Bildqualität",
                "Image quality",
                "Calidad de imagen",
                "Qualité d'image",
                "画質" } },
            { "gfx_effects", new[] {
                "Beleuchtung und Effekte",
                "Lighting and effects",
                "Iluminación y efectos",
                "Éclairage et effets",
                "ライティングとエフェクト" } },
            { "gfx_shader_profile", new[] {
                "Shader-Paket",
                "Shader pack",
                "Paquete de shaders",
                "Pack de shaders",
                "シェーダーパック" } },
            { "gfx_shader_none", new[] {
                "Keins",
                "None",
                "Ninguno",
                "Aucun",
                "なし" } },
            { "gfx_shader_multiple", new[] {
                "Mehrere im Mods-Tab aktiv",
                "Multiple enabled in Mods",
                "Varios activados en Mods",
                "Plusieurs activés dans Mods",
                "「MOD」で複数有効" } },
            { "gfx_shader_desc", new[] {
                "Shader-Pakete im Mods-Tab importieren. Gilt beim nächsten Spielstart.",
                "Import shader-only packs in Mods. Applies on the next game launch.",
                "Importa paquetes solo de shaders en Mods. Se aplica la próxima vez que inicies el juego.",
                "Importez les packs de shaders seuls dans Mods. S'applique au prochain lancement du jeu.",
                "シェーダーのみのパックは「MOD」でインポートします。次回のゲーム起動時に適用されます。" } },
            { "display_vsync_desc", new[] {
                "Synchronisiert die Ausgabe mit dem Monitor. Das Spiel bleibt auf 60 FPS begrenzt.",
                "Syncs frames to the display. The game stays capped at 60 FPS.",
                "Sincroniza los fotogramas con la pantalla. El juego sigue limitado a 60 FPS.",
                "Synchronise les images avec l'écran. Le jeu reste limité à 60 FPS.",
                "フレームを画面に同期します。ゲームの上限は 60 FPS のままです。" } },
            { "gfx_msaa_desc", new[] {
                "Glättet Kanten. Mehr Samples benötigen mehr GPU-Leistung.",
                "Smooths edges. More samples cost GPU time.",
                "Suaviza los bordes. Más muestras exigen más a la GPU.",
                "Lisse les contours. Plus il y a d'échantillons, plus le GPU est sollicité.",
                "輪郭を滑らかにします。サンプル数が多いほど GPU に負荷がかかります。" } },
            { "ga_startup_group", new[] {
                "Spielstart",
                "Startup",
                "Inicio",
                "Démarrage",
                "起動" } },
            { "ga_gameplay_group", new[] {
                "Spielverhalten",
                "Gameplay",
                "Juego",
                "Jeu",
                "ゲームプレイ" } },
            { "ga_body_fade", new[] {
                "Körper nach dem Tod",
                "Bodies After Death",
                "Cuerpos tras la muerte",
                "Corps après la mort",
                "死体の表示時間" } },
            { "ga_body_original", new[] {
                "Originalverhalten",
                "Game Original",
                "Como en el original",
                "Comme dans l'original",
                "オリジナルと同じ" } },
            { "ga_body_one", new[] {
                "1 Minute sichtbar",
                "Stay 1 Minute",
                "Permanecen 1 minuto",
                "Restent 1 minute",
                "1 分間残る" } },
            { "ga_body_five", new[] {
                "5 Minuten sichtbar",
                "Stay 5 Minutes",
                "Permanecen 5 minutos",
                "Restent 5 minutes",
                "5 分間残る" } },
            { "ga_body_fifteen", new[] {
                "15 Minuten sichtbar",
                "Stay 15 Minutes",
                "Permanecen 15 minutos",
                "Restent 15 minutes",
                "15 分間残る" } },
            { "ga_body_never", new[] {
                "Nie ausblenden",
                "Never Fade",
                "No desaparecen nunca",
                "Ne disparaissent jamais",
                "消えない" } },
            { "ga_body_fade_desc", new[] {
                "Legt fest, wann Körper ausgeblendet werden. Standard: 5 Minuten. Ein aktives Mod-Projekt oder Mod-Paket kann diese Auswahl überschreiben.",
                "Sets when bodies start fading. The default is 5 minutes. An applied mod project or pack can override this setting.",
                "Indica cuándo empiezan a desaparecer los cuerpos. Por defecto, 5 minutos. Un proyecto o paquete de mods aplicado puede anular este ajuste.",
                "Définit quand les corps commencent à disparaître. Par défaut\u00A0: 5 minutes. Un projet ou pack de mods appliqué peut remplacer ce réglage.",
                "死体が消え始めるまでの時間です。既定は 5 分です。適用中の MOD プロジェクトやパックが、この設定を上書きすることがあります。" } },
            { "ga_saves_group", new[] {
                "Spielstände",
                "Saved games",
                "Partidas guardadas",
                "Sauvegardes",
                "セーブデータ" } },
            { "enh_lighting", new[] {
                "Beleuchtung",
                "Lighting",
                "Iluminación",
                "Éclairage",
                "ライティング" } },
            { "enh_characters", new[] {
                "Figurenbeleuchtung",
                "Character lighting",
                "Iluminación de personajes",
                "Éclairage des personnages",
                "キャラクターのライティング" } },
            { "enh_characters_follow", new[] {
                "Wie Beleuchtung",
                "Match lighting preset",
                "Igual que la iluminación",
                "Comme l'éclairage",
                "ライティングの設定に合わせる" } },
            { "enh_characters_desc", new[] {
                "PC-Figurenbeleuchtung lässt sich mit Xbox-Umgebung kombinieren.",
                "Use PC character lighting with the Xbox scenery preset, or vice versa.",
                "Combina la iluminación de personajes de PC con los escenarios de Xbox, o al revés.",
                "Associez l'éclairage PC des personnages aux décors Xbox, ou l'inverse.",
                "PC 版のキャラクターと Xbox 版の背景、またはその逆の組み合わせにできます。" } },
            { "enh_specular", new[] {
                "Glanz der Figuren",
                "Character highlights",
                "Brillos de los personajes",
                "Reflets des personnages",
                "キャラクターのハイライト" } },
            { "enh_specular_desc", new[] {
                "Regelt den Glanz der Xbox-Figurenbeleuchtung.",
                "Adjusts specular highlights in Xbox character lighting.",
                "Ajusta los reflejos en la iluminación de personajes de Xbox.",
                "Règle les reflets de l'éclairage Xbox des personnages.",
                "Xbox 版キャラクターライティングの反射の強さを調整します。" } },
            { "pad_rumble", new[] {
                "Vibration",
                "Vibration",
                "Vibración",
                "Vibrations",
                "振動" } },
            { "pad_rumble_desc", new[] {
                "Spieleffekte auf XInput-Controllern.",
                "Game effects on XInput controllers.",
                "Efectos del juego en mandos XInput.",
                "Effets du jeu sur les manettes XInput.",
                "XInput コントローラーでゲームの振動効果を使います。" } },
            { "pad_lean", new[] {
                "Analoges Lehnen",
                "Analog lean",
                "Inclinación analógica",
                "Inclinaison analogique",
                "アナログリーン" } },
            { "pad_lean_desc", new[] {
                "Linken Stick drücken, um seitliches Lehnen ein- oder auszuschalten.",
                "Click the left stick to toggle sideways leaning.",
                "Pulsa el stick izquierdo para activar o desactivar la inclinación lateral.",
                "Appuyez sur le stick gauche pour activer ou désactiver l'inclinaison latérale.",
                "左スティックを押し込むと、左右へのリーンのオンとオフを切り替えます。" } },
            { "ga_legal_skip", new[] {
                "Rechtshinweis überspringbar",
                "Allow skipping the legal notice",
                "Permitir saltar el aviso legal",
                "Autoriser à passer la mention légale",
                "著作権表示のスキップを許可" } },
            { "ga_legal_skip_desc", new[] {
                "Wenn der Hinweis abgespielt wird, kann er per Tastendruck beendet werden.",
                "Dismiss the legal video with a button press when it plays.",
                "Cierra el vídeo legal pulsando un botón cuando se reproduce.",
                "Ferme la vidéo légale d'une simple pression pendant sa lecture.",
                "著作権表示の動画をボタン操作で飛ばせます。" } },
            { "diag_title", new[] {
                "Diagnose",
                "Diagnostics",
                "Diagnóstico",
                "Diagnostic",
                "診断" } },
            { "diag_report", new[] {
                "Absturzberichte",
                "Crash reports",
                "Informes de errores",
                "Rapports de plantage",
                "クラッシュレポート" } },
            { "diag_report_desc", new[] {
                "Speichert Berichte im Spieleordner Engine\\crashes.",
                "Writes details to Engine\\crashes after a game crash.",
                "Guarda los detalles en Engine\\crashes si el juego se cierra por un error.",
                "Enregistre les détails dans Engine\\crashes après un plantage du jeu.",
                "ゲームがクラッシュしたとき、詳細を Engine\\crashes に保存します。" } },
            { "diag_dump", new[] {
                "Minidumps",
                "Crash minidumps",
                "Minivolcados de memoria",
                "Minidumps de plantage",
                "ミニダンプ" } },
            { "diag_dump_desc", new[] {
                "Speichert zusätzlich eine kleine Speicherauszugdatei.",
                "Saves a small memory dump alongside the crash report.",
                "Guarda un pequeño volcado de memoria junto al informe.",
                "Enregistre une petite image mémoire avec le rapport.",
                "クラッシュレポートと一緒に小さなメモリダンプを保存します。" } },
            { "enh_lighting_desc", new[] {
                "Xbox-Beleuchtung für Umgebung, Figuren und Objekte.",
                "Xbox lighting for scenery, characters, and props.",
                "Iluminación de Xbox para escenarios, personajes y objetos.",
                "Éclairage Xbox pour les décors, les personnages et les objets.",
                "背景、キャラクター、小物に Xbox 版のライティングを使います。" } },
            { "enh_brightness", new[] {
                "Helligkeitskurve",
                "Brightness curve",
                "Curva de brillo",
                "Courbe de luminosité",
                "明るさのカーブ" } },
            { "enh_brightness_desc", new[] {
                "Xbox ist bei gleicher Reglerstellung dunkler.",
                "Xbox is darker at the same in-game setting.",
                "Xbox es más oscuro con el mismo ajuste en el juego.",
                "La version Xbox est plus sombre avec le même réglage en jeu.",
                "ゲーム内の設定が同じでも、Xbox の方が暗くなります。" } },
            { "enh_fov", new[] {
                "Vertikales Sichtfeld",
                "Vertical field of view",
                "Campo de visión vertical",
                "Champ de vision vertical",
                "垂直視野角" } },
            { "enh_fov_desc", new[] {
                "100 % entspricht dem ursprünglichen Sichtfeld.",
                "100% uses the original field of view.",
                "100 % es el campo de visión original.",
                "100\u00A0% correspond au champ de vision d'origine.",
                "100% で元の視野角になります。" } },
            { "enh_cursor", new[] {
                "Menüzeigergröße",
                "Menu cursor size",
                "Tamaño del cursor del menú",
                "Taille du curseur des menus",
                "メニューカーソルのサイズ" } },
            { "enh_cursor_desc", new[] {
                "Automatisch vergrößert den Zeiger oberhalb von 720p.",
                "Automatic grows the cursor above 720p.",
                "Automático agranda el cursor por encima de 720p.",
                "Automatique agrandit le curseur au-delà de 720p.",
                "「自動」では 720p を超えるとカーソルが大きくなります。" } },
            { "enh_auto", new[] {
                "Automatisch",
                "Automatic",
                "Automático",
                "Automatique",
                "自動" } },
            { "gfx_videos", new[] {
                "Videos in 4:3",
                "Keep videos in 4:3",
                "Mantener los vídeos en 4:3",
                "Garder les vidéos en 4:3",
                "動画を 4:3 で表示" } },
            { "gfx_videos_desc", new[] {
                "Behält das Seitenverhältnis von Intro- und Zwischensequenzvideos bei.",
                "Preserves the shape of intro videos and prerecorded cutscenes.",
                "Conserva la proporción de los vídeos de introducción y las escenas pregrabadas.",
                "Conserve les proportions des vidéos d'intro et des cinématiques préenregistrées.",
                "オープニング動画と収録済みムービーの縦横比を保ちます。" } },
            { "enh_core", new[] {
                "Ein CPU-Kern",
                "Single CPU core",
                "Un solo núcleo de CPU",
                "Un seul cœur de processeur",
                "シングル CPU コア" } },
            { "enh_core_desc", new[] {
                "Bei wiederholten Abstürzen versuchen. Kann die Leistung senken.",
                "Try for repeated crashes. May reduce performance.",
                "Pruébalo si el juego falla a menudo. Puede reducir el rendimiento.",
                "À essayer en cas de plantages répétés. Peut réduire les performances.",
                "クラッシュが続く場合に試してください。パフォーマンスが下がることがあります。" } },
            { "reset_title", new[] {
                "Zurücksetzen",
                "Reset",
                "Restablecer",
                "Réinitialisation",
                "リセット" } },
            { "reset_all", new[] {
                "Alle Einstellungen zurücksetzen",
                "Reset all settings",
                "Restablecer todos los ajustes",
                "Réinitialiser tous les réglages",
                "すべての設定をリセット" } },
            { "reset_desc", new[] {
                "Auch Tastenbelegung und Cheats.",
                "Includes key bindings and cheats.",
                "Incluye los controles y los trucos.",
                "Y compris les touches et les triches.",
                "キー割り当てとチートも含みます。" } },
            { "reset_button", new[] {
                "Zurücksetzen",
                "Reset",
                "Restablecer",
                "Réinitialiser",
                "リセット" } },
            { "reset_confirm", new[] {
                "Alle Einstellungen auf die Standardwerte zurücksetzen?\n\nDas gilt auch für Tastenbelegung, Cheats und von Hand geänderte Werte in CoCHD.ini. Spielsprache, Mods und Spielstände bleiben unverändert.\n\nGespeichert wird erst mit Übernehmen oder Spielen.",
                "Reset all settings to their defaults?\n\nThis includes key bindings, cheats, and values edited by hand in CoCHD.ini. Your game language, mods, and saved games don't change.\n\nNothing is saved until you select Apply or Play.",
                "¿Restablecer todos los ajustes a sus valores predeterminados?\n\nIncluye los controles, los trucos y los valores editados a mano en CoCHD.ini. El idioma del juego, los mods y las partidas guardadas no cambian.\n\nNo se guarda nada hasta que selecciones Aplicar o Jugar.",
                "Rétablir la valeur par défaut de tous les réglages\u00A0?\n\nCela comprend les touches, les triches et les valeurs modifiées à la main dans CoCHD.ini. La langue du jeu, les mods et les sauvegardes ne changent pas.\n\nRien n'est enregistré tant que vous n'avez pas sélectionné Appliquer ou Jouer.",
                "すべての設定を既定値に戻しますか?\n\nキー割り当て、チート、CoCHD.ini で手動編集した値も含みます。ゲームの言語、MOD、セーブデータは変わりません。\n\n「適用」または「プレイ」を選ぶまで保存されません。" } },
            { "reset_done", new[] {
                "Standardwerte geladen. Zum Speichern Übernehmen wählen.",
                "Defaults loaded. Select Apply to save them.",
                "Valores predeterminados cargados. Selecciona Aplicar para guardarlos.",
                "Valeurs par défaut chargées. Sélectionnez Appliquer pour les enregistrer.",
                "既定値を読み込みました。「適用」を選ぶと保存されます。" } },
            { "enh_restart", new[] {
                "Änderungen gelten beim nächsten Spielstart.",
                "Changes take effect the next time the game starts.",
                "Los cambios se aplican la próxima vez que inicies el juego.",
                "Les changements s'appliquent au prochain lancement du jeu.",
                "変更は次回のゲーム起動時に適用されます。" } },
            { "nav_audio", new[] {
                "Ton",
                "Sound",
                "Sonido",
                "Son",
                "サウンド" } },
            { "nav_mouse", new[] {
                "Maus & Tastatur",
                "Mouse & Keyboard",
                "Ratón y teclado",
                "Souris et clavier",
                "マウスとキーボード" } },
            { "nav_pad", new[] {
                "Controller",
                "Controller",
                "Mando",
                "Manette",
                "コントローラー" } },
            { "nav_game", new[] {
                "Spiel",
                "Game",
                "Juego",
                "Jeu",
                "ゲーム" } },
            { "nav_cheats", new[] {
                "Cheats",
                "Cheats",
                "Trucos",
                "Triches",
                "チート" } },
            { "cheat_restart", new[] {
                "Starte das Spiel neu, um Änderungen anzuwenden. Freischaltungen können im Profil bleiben.",
                "Restart the game to apply changes. Unlocks can stay in your profile.",
                "Reinicia el juego para aplicar los cambios. Los desbloqueos pueden quedarse en tu perfil.",
                "Redémarrez le jeu pour appliquer les changements. Les éléments débloqués peuvent rester dans votre profil.",
                "変更を適用するには、ゲームを再起動してください。解除した内容はプロフィールに残ることがあります。" } },
            { "cheat_Play", new[] {
                "Spielverlauf",
                "Gameplay",
                "Juego",
                "Jeu",
                "ゲームプレイ" } },
            { "cheat_GodMode", new[] {
                "Gottmodus",
                "God mode",
                "Modo dios",
                "Mode invincible",
                "無敵モード" } },
            { "cheat_GodMode_desc", new[] {
                "Jack ist unverwundbar.",
                "Makes Jack immune to damage.",
                "Jack no recibe daño.",
                "Jack ne subit aucun dégât.",
                "ジャックがダメージを受けなくなります。" } },
            { "cheat_InfiniteAmmo", new[] {
                "Unendlich Munition",
                "Infinite ammo",
                "Munición infinita",
                "Munitions infinies",
                "弾薬無限" } },
            { "cheat_InfiniteAmmo_desc", new[] {
                "Beim Schießen wird keine Munition verbraucht.",
                "Firing keeps your ammo count the same.",
                "Disparar no gasta munición.",
                "Tirer ne consomme pas de munitions.",
                "撃っても弾薬が減りません。" } },
            { "cheat_GiveAllWeapons", new[] {
                "Alle Waffen",
                "All weapons",
                "Todas las armas",
                "Toutes les armes",
                "すべての武器" } },
            { "cheat_GiveAllWeapons_desc", new[] {
                "Gibt dir zu Levelbeginn Waffen und Munition. Waffen, die in diesem Level nicht vorgesehen sind, können bei geskripteten Aktionen einen Absturz verursachen.",
                "Grants weapons and ammo at level start. Carrying a gun the level does not normally give you can crash the game during scripted character actions.",
                "Da armas y munición al empezar el nivel. Llevar un arma que el nivel no suele dar puede cerrar el juego durante acciones guionizadas de los personajes.",
                "Donne des armes et des munitions au début du niveau. Porter une arme que le niveau ne donne pas normalement peut faire planter le jeu pendant les actions scriptées des personnages.",
                "レベル開始時に武器と弾薬を入手します。本来そのレベルで手に入らない銃を持っていると、キャラクターの演出中にクラッシュすることがあります。" } },
            { "cheat_DoubleEscapeTime", new[] {
                "Doppelte Fluchtzeit",
                "Double escape time",
                "Doble tiempo de huida",
                "Temps de fuite doublé",
                "脱出時間 2 倍" } },
            { "cheat_DoubleEscapeTime_desc", new[] {
                "Verdoppelt die Zeit für jeden Abschnitt der Flucht durch die Lufttunnel.",
                "Doubles each timed stage in the air-filled tunnels.",
                "Duplica cada tramo con límite de tiempo en los túneles de aire.",
                "Double chaque étape chronométrée dans les tunnels remplis d'air.",
                "空気のあるトンネルの制限時間を、区間ごとに 2 倍にします。" } },
            { "cheat_Unlocks", new[] {
                "Freischaltungen",
                "Unlocks",
                "Desbloqueos",
                "Déblocages",
                "解除" } },
            { "cheat_UnlockDifficulty", new[] {
                "Schwierigkeitsgrade freischalten",
                "Unlock difficulties",
                "Desbloquear dificultades",
                "Débloquer les difficultés",
                "難易度を解除" } },
            { "cheat_UnlockDifficulty_desc", new[] {
                "Starte einmal ein neues Spiel, um alle Schwierigkeitsgrade freizuschalten.",
                "Start a new game once to unlock all difficulty levels.",
                "Empieza una partida nueva una vez para desbloquear todas las dificultades.",
                "Commencez une nouvelle partie une fois pour débloquer tous les niveaux de difficulté.",
                "ニューゲームを一度始めると、すべての難易度が解除されます。" } },
            { "cheat_UnlockCinematics", new[] {
                "Filmsequenzen freischalten",
                "Unlock cinematics",
                "Desbloquear cinemáticas",
                "Débloquer les cinématiques",
                "ムービーを解除" } },
            { "cheat_UnlockCinematics_desc", new[] {
                "Starte einmal ein neues Spiel, um die Filmgalerie im Menü freizuschalten.",
                "Start a new game once to unlock the cinematics gallery in the main menu.",
                "Empieza una partida nueva una vez para desbloquear la galería de cinemáticas del menú principal.",
                "Commencez une nouvelle partie une fois pour débloquer la galerie de cinématiques du menu principal.",
                "ニューゲームを一度始めると、メインメニューのムービーギャラリーが解除されます。" } },
            { "cheat_UnlockAllContent", new[] {
                "Bonusinhalte freischalten",
                "Unlock bonus content",
                "Desbloquear contenido extra",
                "Débloquer les bonus",
                "特典を解除" } },
            { "cheat_UnlockAllContent_desc", new[] {
                "Öffnet die Bonusinhalte unabhängig vom Spielfortschritt.",
                "Opens the bonus content menu without the usual progression requirements.",
                "Abre el menú de contenido extra sin los requisitos de progreso habituales.",
                "Ouvre le menu des bonus sans les conditions de progression habituelles.",
                "通常の進行条件なしで、特典メニューを開けるようにします。" } },
            { "cheat_ExtendedEndMovie", new[] {
                "Immer das erweiterte Ende zeigen",
                "Always show the extended ending",
                "Mostrar siempre el final extendido",
                "Toujours montrer la fin étendue",
                "拡張エンディングを常に表示" } },
            { "cheat_ExtendedEndMovie_desc", new[] {
                "Zeigt das erweiterte Ende unabhängig von der Abschlusswertung.",
                "Plays the extended ending regardless of completion score.",
                "Muestra el final extendido sea cual sea la puntuación final.",
                "Affiche la fin étendue quel que soit le score final.",
                "クリア評価に関係なく、拡張エンディングを再生します。" } },
            { "cheat_Presentation", new[] {
                "Zwischensequenzen",
                "Cutscenes",
                "Escenas",
                "Cinématiques",
                "カットシーン" } },
            { "cheat_NoFilmEffects", new[] {
                "Filmfilter in Zwischensequenzen ausblenden",
                "Hide in-engine cutscene overlays",
                "Ocultar filtros en las escenas del juego",
                "Masquer les filtres des cinématiques en temps réel",
                "リアルタイムカットシーンのフィルターを非表示" } },
            { "cheat_NoFilmEffects_desc", new[] {
                "Entfernt Filmkorn und Balken in Echtzeit-Zwischensequenzen. Das 4:3-Format vorgerenderter Videos stellst du unter Grafik ein.",
                "Hides film grain and letterboxing in real-time cutscenes. Use Graphics to set the 4:3 format of prerecorded videos.",
                "Oculta el grano y las bandas negras en las escenas en tiempo real. El formato 4:3 de los vídeos pregrabados se ajusta en Gráficos.",
                "Masque le grain et les bandes noires des cinématiques en temps réel. Le format 4:3 des vidéos préenregistrées se règle dans Graphismes.",
                "リアルタイムカットシーンのフィルムグレインと黒帯を消します。収録済みムービーの 4:3 表示は「グラフィック」で設定します。" } },
            { "cheat_Developer", new[] {
                "Entwickleroptionen",
                "Developer options",
                "Opciones de desarrollo",
                "Options de développement",
                "開発者オプション" } },
            { "cheat_DebugMenu", new[] {
                "Debug-Menü",
                "Debug menu",
                "Menú de depuración",
                "Menu de débogage",
                "デバッグメニュー" } },
            { "cheat_DebugMenu_desc", new[] {
                "Öffne das Menü mit F1. Navigiere mit W und X und bestätige mit Enter.",
                "Open with F1. Use W and X to navigate, and Enter to select.",
                "Ábrelo con F1. Usa W y X para moverte y Enter para seleccionar.",
                "Ouvrez-le avec F1. Utilisez W et X pour naviguer et Entrée pour valider.",
                "F1 で開きます。W と X で移動し、Enter で選択します。" } },
            { "cheat_DevContinue", new[] {
                "Entwickler-Fortsetzen",
                "Developer continue",
                "Continuar de desarrollo",
                "Continuer (développeur)",
                "開発者用コンティニュー" } },
            { "cheat_DevContinue_desc", new[] {
                "Aktiviert die Entwickleroption zum Fortsetzen nach dem Tod.",
                "Enables the developer continue option after death.",
                "Activa la opción de desarrollo para continuar tras morir.",
                "Active l'option de développement pour continuer après la mort.",
                "死亡後に開発者用のコンティニューを使えるようにします。" } },
            { "cheat_StartInFlyMode", new[] {
                "Im Flugmodus starten",
                "Start in fly mode",
                "Empezar en modo vuelo",
                "Commencer en mode vol",
                "飛行モードで開始" } },
            { "cheat_StartInFlyMode_desc", new[] {
                "Wechsle über das Debug-Menü zurück zur normalen Bewegung.",
                "Enable the debug menu as well to return to normal movement with F1.",
                "Activa también el menú de depuración para volver al movimiento normal con F1.",
                "Activez aussi le menu de débogage pour revenir au déplacement normal avec F1.",
                "F1 で通常の移動に戻せるよう、デバッグメニューも有効にしてください。" } },
            { "cheat_ReachArm", new[] {
                "Greifarm",
                "Reach arm",
                "Brazo extensible",
                "Bras extensible",
                "リーチアーム" } },
            { "cheat_ReachArm_desc", new[] {
                "Aktiviert die unfertige Greifarm-Funktion.",
                "Enables the game’s unfinished reach-arm feature.",
                "Activa la función inacabada del brazo del juego.",
                "Active la fonction inachevée du bras dans le jeu.",
                "ゲームの未完成のリーチアーム機能を有効にします。" } },
            { "cheat_PickStartMap", new[] {
                "Startkarte auswählen",
                "Choose a starting map",
                "Elegir el mapa inicial",
                "Choisir la carte de départ",
                "開始マップを選択" } },
            { "cheat_PickStartMap_desc", new[] {
                "Ersetzt bei einem neuen Spiel die normale Startkarte durch eine Auswahl.",
                "Replaces the normal starting map when you choose New Game.",
                "Sustituye el mapa inicial normal al elegir Nueva partida.",
                "Remplace la carte de départ normale quand vous choisissez Nouvelle partie.",
                "ニューゲームを選んだときの開始マップを変更します。" } },
            { "nav_mods", new[] {
                "Mods",
                "Mods",
                "Mods",
                "Mods",
                "MOD" } },
            { "nav_info", new[] {
                "Info",
                "About",
                "Acerca de",
                "À propos",
                "情報" } },
            { "motto", new[] {
                "„Was ewig liegt,\nist nicht tot\u00A0…“",
                "\"That is not dead\nwhich can eternal lie\u00A0…\"",
                "«No está muerto\nlo que yace eternamente\u00A0…»",
                "«\u00A0N'est pas mort\nce qui à jamais dort …\u00A0»",
                "「永遠に横たわるものは\n死せるにあらず\u00A0…」" } },
            { "btn_play", new[] {
                "Spielen",
                "Play",
                "Jugar",
                "Jouer",
                "プレイ" } },
            { "btn_apply", new[] {
                "Übernehmen",
                "Apply",
                "Aplicar",
                "Appliquer",
                "適用" } },
            { "btn_close", new[] {
                "Schließen",
                "Close",
                "Cerrar",
                "Fermer",
                "閉じる" } },
            { "btn_ok", new[] {
                "OK",
                "OK",
                "Aceptar",
                "OK",
                "OK" } },
            { "btn_cancel", new[] {
                "Abbrechen",
                "Cancel",
                "Cancelar",
                "Annuler",
                "キャンセル" } },
            { "tg_on", new[] {
                "An",
                "On",
                "Sí",
                "Oui",
                "オン" } },
            { "tg_off", new[] {
                "Aus",
                "Off",
                "No",
                "Non",
                "オフ" } },
            { "hint_page", new[] {
                "Seite",
                "Page",
                "Página",
                "Page",
                "ページ" } },
            { "hint_select", new[] {
                "Wählen",
                "Select",
                "Elegir",
                "Choisir",
                "選択" } },
            { "hint_apply", new[] {
                "Übernehmen",
                "Apply",
                "Aplicar",
                "Appliquer",
                "適用" } },
            { "hint_play", new[] {
                "Spielen",
                "Play",
                "Jugar",
                "Jouer",
                "プレイ" } },
            { "win_min", new[] {
                "Minimieren",
                "Minimize",
                "Minimizar",
                "Réduire",
                "最小化" } },
            { "opt_custom", new[] {
                "Eigene Einstellung ({0})",
                "Custom ({0})",
                "Personalizado ({0})",
                "Personnalisé ({0})",
                "カスタム({0})" } },

            // graphics
            { "gfx_res", new[] {
                "Auflösung",
                "Resolution",
                "Resolución",
                "Résolution",
                "解像度" } },
            { "gfx_res_auto", new[] {
                "Automatisch ({0} × {1})",
                "Automatic ({0} × {1})",
                "Automática ({0} × {1})",
                "Automatique ({0} × {1})",
                "自動({0} × {1})" } },
            { "gfx_res_custom_row", new[] {
                "Eigene Auflösung",
                "Custom resolution",
                "Resolución personalizada",
                "Résolution personnalisée",
                "カスタム解像度" } },
            { "gfx_res_custom_ok", new[] {
                "= {0} × {1} (nur die Breite ergibt 16:9)",
                "= {0} × {1} (a width alone gives 16:9)",
                "= {0} × {1} (solo el ancho da 16:9)",
                "= {0} × {1} (la largeur seule donne du 16:9)",
                "= {0} × {1}(幅だけなら 16:9)" } },
            { "gfx_res_custom_bad", new[] {
                "Zum Beispiel 2560x1440 (1440p) oder nur die Breite, 2560.",
                "For example 2560x1440 (1440p), or just the width, 2560.",
                "Por ejemplo, 2560x1440 (1440p) o solo el ancho, 2560.",
                "Par exemple 2560x1440 (1440p), ou seulement la largeur, 2560.",
                "例: 2560x1440(1440p)、または幅だけの 2560。" } },
            { "gfx_res_custom_off", new[] {
                "Eine Größe eingeben, die nicht in der Liste steht.",
                "Enter a size that isn't in the list.",
                "Escribe un tamaño que no esté en la lista.",
                "Saisissez une taille absente de la liste.",
                "一覧にないサイズを入力します。" } },
            { "gfx_res_hint", new[] {
                "Automatisch verwendet die native Auflösung deines Monitors. Du kannst auch eine andere unterstützte Auflösung wählen.",
                "Automatic uses your monitor's native resolution. You can also choose another resolution it supports.",
                "Automática usa la resolución nativa de tu monitor. También puedes elegir otra que admita.",
                "Automatique utilise la résolution native de votre écran. Vous pouvez aussi choisir une autre résolution prise en charge.",
                "「自動」ではモニター本来の解像度を使います。対応している他の解像度も選べます。" } },
            { "gfx_mode", new[] {
                "Anzeigemodus",
                "Display mode",
                "Modo de pantalla",
                "Mode d'affichage",
                "表示モード" } },
            { "gfx_mode_fs", new[] {
                "Vollbild (60 Hz)",
                "Fullscreen (60 Hz)",
                "Pantalla completa (60 Hz)",
                "Plein écran (60 Hz)",
                "フルスクリーン(60 Hz)" } },
            { "gfx_mode_bl", new[] {
                "Randloses Fenster",
                "Borderless window",
                "Ventana sin bordes",
                "Fenêtre sans bordure",
                "ボーダーレスウィンドウ" } },
            { "gfx_mode_win", new[] {
                "Fenster",
                "Window",
                "Ventana",
                "Fenêtre",
                "ウィンドウ" } },
            { "gfx_aa", new[] {
                "Kantenglättung",
                "Anti-aliasing",
                "Suavizado de bordes",
                "Anticrénelage",
                "アンチエイリアス" } },
            { "gfx_off", new[] {
                "Aus",
                "Off",
                "Desactivado",
                "Désactivé",
                "オフ" } },
            { "gfx_af", new[] {
                "Texturfilter",
                "Texture filtering",
                "Filtrado de texturas",
                "Filtrage des textures",
                "テクスチャフィルタリング" } },
            { "gfx_af_off", new[] {
                "Trilinear",
                "Trilinear",
                "Trilineal",
                "Trilinéaire",
                "トライリニア" } },
            { "gfx_af_x", new[] {
                "{0}x anisotrop",
                "{0}x anisotropic",
                "Anisótropo {0}x",
                "Anisotrope {0}x",
                "異方性 {0}x" } },
            { "gfx_vsync", new[] {
                "VSync",
                "VSync",
                "VSync",
                "VSync",
                "垂直同期(VSync)" } },
            { "gfx_grain", new[] {
                "Filmkorn und Filmkratzer",
                "Film grain and scratches",
                "Grano y arañazos de película",
                "Grain et rayures de film",
                "フィルムグレインと傷" } },

            // sound
            { "au_windows", new[] {
                "Lautsprecher",
                "Speakers",
                "Altavoces",
                "Haut-parleurs",
                "スピーカー" } },
            { "spk_unknown", new[] {
                "unbekannt",
                "unknown",
                "desconocido",
                "inconnu",
                "不明" } },
            { "spk_headphone", new[] {
                "Kopfhörer",
                "Headphones",
                "Auriculares",
                "Casque",
                "ヘッドホン" } },
            { "spk_mono", new[] {
                "Mono",
                "Mono",
                "Mono",
                "Mono",
                "モノラル" } },
            { "spk_quad", new[] {
                "Quadro (4.0)",
                "Quad (4.0)",
                "Cuadrafónico (4.0)",
                "Quadriphonie (4.0)",
                "クアッド(4.0)" } },
            { "spk_stereo", new[] {
                "Stereo",
                "Stereo",
                "Estéreo",
                "Stéréo",
                "ステレオ" } },
            { "spk_surround", new[] {
                "Surround",
                "Surround",
                "Envolvente",
                "Surround",
                "サラウンド" } },
            { "spk_51", new[] {
                "5.1 Surround",
                "5.1 surround",
                "Envolvente 5.1",
                "Surround 5.1",
                "5.1 サラウンド" } },
            { "spk_71", new[] {
                "7.1 Surround",
                "7.1 surround",
                "Envolvente 7.1",
                "Surround 7.1",
                "7.1 サラウンド" } },
            { "au_open", new[] {
                "Windows-Sound",
                "Windows sound",
                "Sonido de Windows",
                "Son de Windows",
                "Windows のサウンド" } },
            { "au_windows_desc", new[] {
                "In Windows eingestellt: {0}.",
                "Set in Windows: {0}.",
                "Configurado en Windows: {0}.",
                "Défini dans Windows\u00A0: {0}.",
                "Windows の設定: {0}。" } },
            { "au_output", new[] {
                "Audioprofil",
                "Audio profile",
                "Perfil de audio",
                "Profil audio",
                "オーディオプロファイル" } },
            { "au_output_default", new[] {
                "Lautsprecher (Standard)",
                "Speakers (default)",
                "Altavoces (predeterminado)",
                "Haut-parleurs (par défaut)",
                "スピーカー(既定)" } },
            { "au_headphones", new[] {
                "Kopfhörer (Stereo)",
                "Headphones (stereo)",
                "Auriculares (estéreo)",
                "Casque (stéréo)",
                "ヘッドホン(ステレオ)" } },
            { "au_output_desc", new[] {
                "Gilt ab dem nächsten Spielstart.",
                "Applies on the next game launch.",
                "Se aplica la próxima vez que inicies el juego.",
                "S'applique au prochain lancement du jeu.",
                "次回のゲーム起動時に適用されます。" } },
            { "au_surround_note", new[] {
                "5.1 ist für Surround-Lautsprecher vorgesehen. Bei Stereo können laute Effekte verzerren und Dialoge ausfallen. Lautstärken stellst du im Spiel ein.",
                "5.1 requires physical surround speakers. On stereo devices, loud effects may distort and dialogue may drop out. Set the volume levels in the game.",
                "5.1 requiere altavoces envolventes físicos. En dispositivos estéreo, los efectos fuertes pueden distorsionarse y los diálogos pueden perderse. Ajusta los niveles de volumen en el juego.",
                "Le 5.1 nécessite de vrais haut-parleurs surround. En stéréo, les effets forts peuvent saturer et des dialogues peuvent disparaître. Réglez les volumes dans le jeu.",
                "5.1 には実際のサラウンドスピーカーが必要です。ステレオ機器では、大きな効果音が歪んだり、セリフが途切れたりすることがあります。音量はゲーム内で調整してください。" } },
            { "au_subtitles", new[] {
                "Untertitel",
                "Subtitles",
                "Subtítulos",
                "Sous-titres",
                "字幕" } },

            // mouse & keyboard
            { "mo_modern", new[] {
                "Moderne Maussteuerung",
                "Modern mouse control",
                "Control moderno del ratón",
                "Contrôle moderne de la souris",
                "モダンなマウス操作" } },
            { "mo_modern_desc", new[] {
                "Gleiche Drehung bei jeder Bildrate, Empfindlichkeit auf der Counter-Strike-Skala.",
                "The same turn at any frame rate, with sensitivity on the Counter-Strike scale.",
                "El mismo giro con cualquier velocidad de fotogramas y sensibilidad en la escala de Counter-Strike.",
                "La même rotation quel que soit le nombre d'images par seconde, avec une sensibilité à l'échelle de Counter-Strike.",
                "フレームレートに関係なく同じ量だけ回転します。感度は Counter-Strike と同じ尺度です。" } },
            { "mo_sens", new[] {
                "Empfindlichkeit",
                "Sensitivity",
                "Sensibilidad",
                "Sensibilité",
                "感度" } },
            { "mo_sens_game", new[] {
                "Im Spiel",
                "In game",
                "En el juego",
                "Dans le jeu",
                "ゲーム内" } },
            { "mo_invert", new[] {
                "Maus umkehren",
                "Invert mouse",
                "Invertir ratón",
                "Inverser la souris",
                "マウスを反転" } },
            { "keys_title", new[] {
                "Tastenbelegung",
                "Key bindings",
                "Controles",
                "Touches",
                "キー割り当て" } },
            { "keys_hint", new[] {
                "Doppelklicken und eine Taste drücken.",
                "Double-click a binding, then press a key.",
                "Haz doble clic en un control y pulsa una tecla.",
                "Double-cliquez sur une action, puis appuyez sur une touche.",
                "割り当てをダブルクリックして、キーを押します。" } },
            { "keys_nofile", new[] {
                "Starte das Spiel einmal, dann erscheint die Belegung hier.",
                "Start the game once, then the bindings show here.",
                "Inicia el juego una vez y los controles aparecerán aquí.",
                "Lancez le jeu une fois, et les touches s'afficheront ici.",
                "ゲームを一度起動すると、ここに割り当てが表示されます。" } },
            { "keys_edit", new[] {
                "Ändern",
                "Change",
                "Cambiar",
                "Modifier",
                "変更" } },
            { "keys_modern", new[] {
                "Modern (WASD)",
                "Modern (WASD)",
                "Moderno (WASD)",
                "Moderne (WASD)",
                "モダン(WASD)" } },
            { "keys_original", new[] {
                "Original",
                "Original",
                "Original",
                "Original",
                "オリジナル" } },
            { "keys_press", new[] {
                "Taste, Maustaste oder Mausrad drücken.",
                "Press a key, mouse button or wheel.",
                "Pulsa una tecla, un botón del ratón o mueve la rueda.",
                "Appuyez sur une touche ou un bouton de la souris, ou tournez la molette.",
                "キーかマウスボタンを押すか、ホイールを回してください。" } },
            { "keys_esc", new[] {
                "Esc bricht ab. Entf gedrückt halten löscht die Belegung.",
                "Esc cancels. Hold Del to clear the binding.",
                "Esc cancela. Mantén pulsado Supr para borrar el control.",
                "Échap annule. Maintenez Suppr pour effacer la touche.",
                "Esc でキャンセルします。Del を長押しすると割り当てを消去します。" } },
            { "key_none", new[] {
                "–",
                "–",
                "–",
                "–",
                "–" } },
            { "key_mouse_l", new[] {
                "Linke Maustaste",
                "Left mouse button",
                "Clic izquierdo",
                "Clic gauche",
                "マウス左ボタン" } },
            { "key_mouse_r", new[] {
                "Rechte Maustaste",
                "Right mouse button",
                "Clic derecho",
                "Clic droit",
                "マウス右ボタン" } },
            { "key_mouse_m", new[] {
                "Mittlere Maustaste",
                "Middle mouse button",
                "Clic central",
                "Clic central",
                "マウス中ボタン" } },
            { "key_mouse_4", new[] {
                "Maustaste 4",
                "Mouse button 4",
                "Botón 4",
                "Bouton 4",
                "マウスボタン 4" } },
            { "key_wheel_up", new[] {
                "Mausrad hoch",
                "Mouse wheel up",
                "Rueda arriba",
                "Molette haut",
                "ホイール上" } },
            { "key_wheel_down", new[] {
                "Mausrad runter",
                "Mouse wheel down",
                "Rueda abajo",
                "Molette bas",
                "ホイール下" } },
            { "key_backspace", new[] {
                "Rücktaste",
                "Backspace",
                "Retroceso",
                "Retour arrière",
                "Backspace" } },
            { "key_space", new[] {
                "Leertaste",
                "Space",
                "Espacio",
                "Espace",
                "スペース" } },
            { "key_mouse_axis", new[] {
                "Mausachse {0}",
                "Mouse axis {0}",
                "Eje {0} del ratón",
                "Axe {0} de la souris",
                "マウス軸 {0}" } },

            // the game's key actions
            { "act_fwd", new[] {
                "Vorwärts",
                "Forwards",
                "Avanzar",
                "Avancer",
                "前進" } },
            { "act_back", new[] {
                "Rückwärts",
                "Backwards",
                "Retroceder",
                "Reculer",
                "後退" } },
            { "act_left", new[] {
                "Seitschritt links",
                "Strafe Left",
                "Paso lateral izquierdo",
                "Pas à gauche",
                "左へ平行移動" } },
            { "act_right", new[] {
                "Seitschritt rechts",
                "Strafe Right",
                "Paso lateral derecho",
                "Pas à droite",
                "右へ平行移動" } },
            { "act_crouch", new[] {
                "Ducken",
                "Crouch",
                "Agacharse",
                "S'accroupir",
                "しゃがむ" } },
            { "act_jump", new[] {
                "Springen",
                "Jump",
                "Saltar",
                "Sauter",
                "ジャンプ" } },
            { "act_sneak", new[] {
                "Schleichen",
                "Sneak",
                "Sigilo",
                "Marche discrète",
                "忍び歩き" } },
            { "act_leanl", new[] {
                "Nach links lehnen",
                "Lean Left",
                "Inclinarse a la izquierda",
                "Se pencher à gauche",
                "左にリーン" } },
            { "act_leanr", new[] {
                "Nach rechts lehnen",
                "Lean Right",
                "Inclinarse a la derecha",
                "Se pencher à droite",
                "右にリーン" } },
            { "act_look", new[] {
                "Blick/Seitschritt",
                "Look Strafe",
                "Mirar/paso lateral",
                "Regarder/pas latéral",
                "視点/平行移動" } },
            { "act_action", new[] {
                "Aktion",
                "Action",
                "Acción",
                "Action",
                "アクション" } },
            { "act_inv", new[] {
                "Inventar",
                "Inventory",
                "Inventario",
                "Inventaire",
                "インベントリ" } },
            { "act_heal", new[] {
                "Schnellheilung",
                "Quick Heal",
                "Curación rápida",
                "Soin rapide",
                "クイック治療" } },
            { "act_skip", new[] {
                "Szene überspringen",
                "Skip Scene",
                "Saltar escena",
                "Passer la scène",
                "シーンをスキップ" } },
            { "act_aim", new[] {
                "Zielen",
                "Aim",
                "Apuntar",
                "Viser",
                "狙う" } },
            { "act_fire", new[] {
                "Feuer",
                "Fire",
                "Disparar",
                "Tirer",
                "射撃" } },
            { "act_reload", new[] {
                "Nachladen",
                "Reload",
                "Recargar",
                "Recharger",
                "リロード" } },
            { "act_weapon", new[] {
                "Waffen zeigen/verstecken",
                "Hide/Show Weapon",
                "Mostrar/ocultar arma",
                "Montrer/cacher l'arme",
                "武器を出す/しまう" } },

            // controller
            { "pad_enable", new[] {
                "Controller verwenden",
                "Use controller",
                "Usar mando",
                "Utiliser une manette",
                "コントローラーを使う" } },
            { "pad_on", new[] {
                "Controller verbunden.",
                "Controller connected.",
                "Mando conectado.",
                "Manette connectée.",
                "コントローラーが接続されています。" } },
            { "pad_on_ps", new[] {
                "PlayStation-Controller verbunden.",
                "PlayStation controller connected.",
                "Mando de PlayStation conectado.",
                "Manette PlayStation connectée.",
                "PlayStation コントローラーが接続されています。" } },
            { "pad_off", new[] {
                "Kein Controller gefunden.",
                "No controller found.",
                "No se encontró ningún mando.",
                "Aucune manette détectée.",
                "コントローラーが見つかりません。" } },
            { "pad_look", new[] {
                "Kamera-Tempo",
                "Camera speed",
                "Velocidad de la cámara",
                "Vitesse de la caméra",
                "カメラ速度" } },
            { "pad_invert", new[] {
                "Kamera vertikal umkehren",
                "Invert camera vertically",
                "Invertir la cámara en vertical",
                "Inverser la caméra verticalement",
                "カメラの上下を反転" } },
            { "pad_layout", new[] {
                "Belegung",
                "Layout",
                "Distribución",
                "Disposition",
                "ボタン配置" } },
            { "pad_layout_hint", new[] {
                "Folgt deiner Tastenbelegung.",
                "Follows your key bindings.",
                "Sigue tus controles de teclado.",
                "Suit vos touches.",
                "キー割り当てに従います。" } },
            { "pad_move", new[] {
                "Bewegen",
                "Move",
                "Moverse",
                "Se déplacer",
                "移動" } },
            { "pad_lookaround", new[] {
                "Umsehen",
                "Look around",
                "Mirar",
                "Regarder autour",
                "視点移動" } },
            { "pad_menu", new[] {
                "Menü",
                "Menu",
                "Menú",
                "Menu",
                "メニュー" } },
            { "pad_nextweapon", new[] {
                "Nächste Waffe",
                "Next weapon",
                "Arma siguiente",
                "Arme suivante",
                "次の武器" } },
            { "pad_menus", new[] {
                "In Menüs wählt das Steuerkreuz aus, der Stick bewegt den Zeiger, A oder Kreuz bestätigt, Menu oder Options geht zurück.",
                "In menus, the d-pad selects, the stick moves the pointer, A or Cross confirms, and Menu or Options goes back.",
                "En los menús, la cruceta selecciona, el stick mueve el puntero, A o Cruz confirma y Menu u Options vuelve atrás.",
                "Dans les menus, la croix directionnelle sélectionne, le stick déplace le pointeur, A ou Croix valide, et Menu ou Options revient en arrière.",
                "メニューでは、方向パッドで選択、スティックでポインター移動、A または × で決定、Menu または Options で戻ります。" } },
            { "pad_lstick", new[] {
                "Linker Stick",
                "Left stick",
                "Stick izquierdo",
                "Stick gauche",
                "左スティック" } },
            { "pad_rstick", new[] {
                "Rechter Stick",
                "Right stick",
                "Stick derecho",
                "Stick droit",
                "右スティック" } },
            { "pad_l3", new[] {
                "Linker Stick drücken",
                "Left stick click",
                "Pulsar stick izquierdo",
                "Appui stick gauche",
                "左スティック押し込み" } },
            { "pad_r3", new[] {
                "Rechter Stick drücken",
                "Right stick click",
                "Pulsar stick derecho",
                "Appui stick droit",
                "右スティック押し込み" } },
            { "pad_view", new[] {
                "View / Share",
                "View / Share",
                "View / Share",
                "View / Share",
                "View / Share" } },
            { "pad_a", new[] {
                "A / Kreuz",
                "A / Cross",
                "A / Cruz",
                "A / Croix",
                "A / ×" } },
            { "pad_b", new[] {
                "B / Kreis",
                "B / Circle",
                "B / Círculo",
                "B / Rond",
                "B / ○" } },
            { "pad_x", new[] {
                "X / Quadrat",
                "X / Square",
                "X / Cuadrado",
                "X / Carré",
                "X / □" } },
            { "pad_y", new[] {
                "Y / Dreieck",
                "Y / Triangle",
                "Y / Triángulo",
                "Y / Triangle",
                "Y / △" } },
            { "pad_dup", new[] {
                "Steuerkreuz ↑",
                "D-pad ↑",
                "Cruceta ↑",
                "Croix directionnelle ↑",
                "方向パッド ↑" } },
            { "pad_ddown", new[] {
                "Steuerkreuz ↓",
                "D-pad ↓",
                "Cruceta ↓",
                "Croix directionnelle ↓",
                "方向パッド ↓" } },
            { "pad_dleft", new[] {
                "Steuerkreuz ←",
                "D-pad ←",
                "Cruceta ←",
                "Croix directionnelle ←",
                "方向パッド ←" } },
            { "pad_dright", new[] {
                "Steuerkreuz →",
                "D-pad →",
                "Cruceta →",
                "Croix directionnelle →",
                "方向パッド →" } },

            // game
            { "ga_lang", new[] {
                "Spielsprache",
                "Game language",
                "Idioma del juego",
                "Langue du jeu",
                "ゲームの言語" } },
            { "ga_intro", new[] {
                "Intro-Videos",
                "Intro videos",
                "Vídeos de introducción",
                "Vidéos d'intro",
                "オープニング動画" } },
            { "ga_intro_none", new[] {
                "Alle abspielen",
                "Play all",
                "Reproducir todos",
                "Tout lire",
                "すべて再生" } },
            { "ga_intro_rec", new[] {
                "Empfohlene überspringen",
                "Skip recommended",
                "Saltar los recomendados",
                "Passer celles recommandées",
                "推奨分をスキップ" } },
            { "ga_intro_all", new[] {
                "Alle überspringen",
                "Skip all",
                "Saltar todos",
                "Tout passer",
                "すべてスキップ" } },
            { "ga_intro_custom", new[] {
                "Eigene Auswahl",
                "Custom",
                "Personalizado",
                "Personnalisé",
                "カスタム" } },
            { "ga_intro_desc_none", new[] {
                "Alle Intro-Videos laufen beim Start.",
                "Every intro video plays at startup.",
                "Todos los vídeos de introducción se reproducen al iniciar.",
                "Toutes les vidéos d'intro sont lues au démarrage.",
                "起動時にすべてのオープニング動画を再生します。" } },
            { "ga_intro_desc_recommended", new[] {
                "Überspringt den Copyright-Hinweis und das Bethesda-Logo. Headfirst-Logo, Warnung und Call-of-Cthulhu-Intro laufen weiter.",
                "Skips the copyright notice and the Bethesda logo. The Headfirst logo, the warning and the Call of Cthulhu intro still play.",
                "Salta el aviso de copyright y el logo de Bethesda. El logo de Headfirst, la advertencia y la introducción de Call of Cthulhu se siguen viendo.",
                "Passe la mention de copyright et le logo Bethesda. Le logo Headfirst, l'avertissement et l'intro de Call of Cthulhu sont toujours lus.",
                "著作権表示と Bethesda のロゴをスキップします。Headfirst のロゴ、警告、Call of Cthulhu のオープニングは再生されます。" } },
            { "ga_intro_desc_all", new[] {
                "Überspringt alle Intro-Videos. Die Story-Videos bleiben.",
                "Skips every intro video. Story videos still play.",
                "Salta todos los vídeos de introducción. Los vídeos de la historia se siguen viendo.",
                "Passe toutes les vidéos d'intro. Les vidéos de l'histoire sont toujours lues.",
                "すべてのオープニング動画をスキップします。ストーリームービーは再生されます。" } },
            { "ga_intro_desc_custom", new[] {
                "Wähle unten die Videos, die übersprungen werden. Story-Videos laufen immer.",
                "Choose the videos to skip below. Story videos always play.",
                "Elige abajo los vídeos que quieres saltar. Los vídeos de la historia se ven siempre.",
                "Choisissez ci-dessous les vidéos à passer. Les vidéos de l'histoire sont toujours lues.",
                "スキップする動画を下で選びます。ストーリームービーは常に再生されます。" } },
            { "ga_intro_list", new[] {
                "Beim Start übersprungen",
                "Skipped at startup",
                "Se saltan al iniciar",
                "Passées au démarrage",
                "起動時にスキップ" } },
            { "intro_legal", new[] {
                "Copyright-Hinweis",
                "Copyright notice",
                "Aviso de copyright",
                "Mention de copyright",
                "著作権表示" } },
            { "intro_beth_logo", new[] {
                "Bethesda-Softworks-Logo",
                "Bethesda Softworks logo",
                "Logo de Bethesda Softworks",
                "Logo Bethesda Softworks",
                "Bethesda Softworks のロゴ" } },
            { "intro_hf_logo", new[] {
                "Headfirst-Productions-Logo",
                "Headfirst Productions logo",
                "Logo de Headfirst Productions",
                "Logo Headfirst Productions",
                "Headfirst Productions のロゴ" } },
            { "intro_warning", new[] {
                "Warnung",
                "Warning",
                "Advertencia",
                "Avertissement",
                "警告" } },
            { "intro_cocdcote_logo", new[] {
                "Call-of-Cthulhu-Intro",
                "Call of Cthulhu intro",
                "Introducción de Call of Cthulhu",
                "Intro de Call of Cthulhu",
                "Call of Cthulhu のオープニング" } },
            { "ga_savetime", new[] {
                "Spielstände mit 24-Stunden-Zeit",
                "24-hour time in save names",
                "Hora de 24 horas en las partidas guardadas",
                "Heure sur 24 h dans les sauvegardes",
                "セーブ名を 24 時間表記にする" } },
            { "ga_savetime_note", new[] {
                "Mit dem 12-Stunden-Format (AM/PM) überschreibt das Spiel volle Speicherplätze nicht. Gilt nur für das Spiel.",
                "With a 12-hour (AM/PM) Windows time format, the game doesn't overwrite full save slots. Applies to the game only.",
                "Si Windows usa el formato de 12 horas (AM/PM), el juego no sobrescribe las ranuras de guardado llenas. Solo afecta al juego.",
                "Avec le format 12 heures (AM/PM) de Windows, le jeu n'écrase pas les emplacements de sauvegarde pleins. Concerne uniquement le jeu.",
                "Windows の時刻が 12 時間表記(AM/PM)だと、ゲームは使用済みのセーブスロットに上書きできません。この設定はゲームだけに適用されます。" } },
            { "ga_laa", new[] {
                "Large Address Aware",
                "Large Address Aware",
                "Large Address Aware",
                "Large Address Aware",
                "Large Address Aware" } },
            { "ga_laa_desc", new[] {
                "Das 32-Bit-Spiel nutzt 4 GB Speicher statt 2 GB.",
                "Lets the 32-bit game use 4 GB of memory instead of 2 GB.",
                "Permite que el juego de 32 bits use 4 GB de memoria en lugar de 2 GB.",
                "Permet au jeu 32 bits d'utiliser 4 Go de mémoire au lieu de 2 Go.",
                "32 ビットのゲームが 2 GB ではなく 4 GB のメモリを使えるようにします。" } },
            { "ga_saves", new[] {
                "Spielstände",
                "Saved games",
                "Partidas guardadas",
                "Sauvegardes",
                "セーブデータ" } },
            { "ga_saves_open", new[] {
                "Öffnen",
                "Open",
                "Abrir",
                "Ouvrir",
                "開く" } },

            // info
            { "info_game", new[] {
                "Spiel: {0}",
                "Game: {0}",
                "Juego: {0}",
                "Jeu\u00A0: {0}",
                "ゲーム: {0}" } },
            { "info_studio_desc", new[] {
                "Mods für dieses Spiel erstellen und bearbeiten.",
                "Create and edit mods for this game.",
                "Crea y edita mods para este juego.",
                "Créez et modifiez des mods pour ce jeu.",
                "このゲームの MOD を作成、編集できます。" } },
            { "info_by_maintainer", new[] {
                "Launcher und Mod Studio",
                "Launcher and Mod Studio",
                "Launcher y Mod Studio",
                "Launcher et Mod Studio",
                "ランチャーと Mod Studio" } },
            { "info_by_original", new[] {
                "Ursprünglicher HD Patch",
                "Original HD Patch",
                "HD Patch original",
                "HD Patch d'origine",
                "オリジナルの HD Patch" } },
            { "info_by_tools", new[] {
                "DCoTETools und Forschung",
                "DCoTETools and research",
                "DCoTETools e investigación",
                "DCoTETools et recherches",
                "DCoTETools と調査" } },
            { "info_by_wiki", new[] {
                "Hinweise zum Spiel",
                "Notes on the game",
                "Notas sobre el juego",
                "Notes sur le jeu",
                "ゲームに関する情報" } },
            { "info_license", new[] {
                "Lizenz: PolyForm Noncommercial 1.0.0. Alle Danksagungen und Lizenzen liegen im Spielordner unter _HDPatch.",
                "License: PolyForm Noncommercial 1.0.0. Full credits and licenses are in the game folder, under _HDPatch.",
                "Licencia: PolyForm Noncommercial 1.0.0. Los créditos y licencias completos están en la carpeta del juego, en _HDPatch.",
                "Licence\u00A0: PolyForm Noncommercial 1.0.0. Les crédits et licences complets se trouvent dans le dossier du jeu, sous _HDPatch.",
                "ライセンス: PolyForm Noncommercial 1.0.0。クレジットとライセンスの全文は、ゲームフォルダーの _HDPatch にあります。" } },
            { "info_credits", new[] {
                "Danksagung",
                "Credits",
                "Créditos",
                "Crédits",
                "クレジット" } },
            { "info_site", new[] {
                "Projektseite",
                "Project page",
                "Página del proyecto",
                "Page du projet",
                "プロジェクトページ" } },
            { "info_version", new[] {
                "Version {0}",
                "Version {0}",
                "Versión {0}",
                "Version {0}",
                "バージョン {0}" } },
            { "info_gamecard", new[] {
                "Spiel",
                "Game",
                "Juego",
                "Jeu",
                "ゲーム" } },
            { "info_problems", new[] {
                "Probleme:",
                "Problems:",
                "Problemas:",
                "Problèmes\u00A0:",
                "問題:" } },
            { "info_tested", new[] {
                "Getestete Spielversion.",
                "Tested game version.",
                "Versión del juego probada.",
                "Version du jeu testée.",
                "動作確認済みのバージョンです。" } },
            { "info_untested", new[] {
                "Kompatible, nicht getestete Spielversion.",
                "Compatible, untested game version.",
                "Versión del juego compatible, pero no probada.",
                "Version du jeu compatible, mais non testée.",
                "互換性はありますが、動作未確認のバージョンです。" } },
            { "info_lang", new[] {
                "Sprache / Language",
                "Language / Sprache",
                "Idioma / Language",
                "Langue / Language",
                "言語 / Language" } },
            { "lang_auto", new[] {
                "Automatisch (Windows-Sprache)",
                "Automatic (Windows language)",
                "Automático (idioma de Windows)",
                "Automatique (langue de Windows)",
                "自動(Windows の言語)" } },
            { "info_open", new[] {
                "Spielordner",
                "Game folder",
                "Carpeta del juego",
                "Dossier du jeu",
                "ゲームフォルダー" } },
            { "info_readme", new[] {
                "Liesmich",
                "Readme",
                "Léeme",
                "Lisez-moi",
                "Readme" } },
            { "info_manual", new[] {
                "Handbuch",
                "Game manual",
                "Manual del juego",
                "Manuel du jeu",
                "ゲームの説明書" } },
            { "manual_pick", new[] {
                "Wo ist das Handbuch (PDF)? GOG bietet es Besitzern des Spiels als Extra zum Download an.",
                "Where is the game manual (PDF)? GOG offers it to owners of the game as an extra download.",
                "¿Dónde está el manual del juego (PDF)? GOG lo ofrece como descarga adicional a quienes tienen el juego.",
                "Où se trouve le manuel du jeu (PDF)\u00A0? GOG le propose en téléchargement supplémentaire aux propriétaires du jeu.",
                "ゲームの説明書(PDF)はどこにありますか? GOG では、ゲームの所有者が特典としてダウンロードできます。" } },
            { "info_uninstall", new[] {
                "Entfernen",
                "Uninstall",
                "Desinstalar",
                "Désinstaller",
                "アンインストール" } },
            { "info_updates", new[] {
                "Beim Start nach Updates suchen",
                "Check for updates on start",
                "Buscar actualizaciones al iniciar",
                "Mises à jour au démarrage",
                "起動時に更新を確認" } },
            { "info_updates_desc", new[] {
                "Fragt höchstens einmal am Tag bei GitHub nach einer neueren Version. Es wird nichts heruntergeladen.",
                "Asks GitHub for a newer version at most once a day. Nothing is downloaded.",
                "Pregunta a GitHub si hay una versión nueva, como mucho una vez al día. No se descarga nada.",
                "Demande à GitHub s'il existe une nouvelle version, au plus une fois par jour. Rien n'est téléchargé.",
                "1 日 1 回まで、GitHub で新しいバージョンを確認します。ダウンロードは行いません。" } },
            { "info_check_now", new[] {
                "Jetzt suchen",
                "Check now",
                "Buscar ahora",
                "Rechercher",
                "今すぐ確認" } },
            { "upd_available", new[] {
                "Version {0} ist verfügbar (installiert ist {1}). Die Seite der Version öffnen?",
                "Version {0} is available (you have {1}). Open the release page?",
                "La versión {0} está disponible (tienes la {1}). ¿Abrir la página de la versión?",
                "La version {0} est disponible (vous avez la {1}). Ouvrir la page de la version\u00A0?",
                "バージョン {0} が公開されています(現在は {1})。リリースページを開きますか?" } },
            { "upd_open", new[] {
                "Seite öffnen",
                "Open page",
                "Abrir página",
                "Ouvrir la page",
                "ページを開く" } },
            { "upd_current", new[] {
                "Version {0} ist die neueste.",
                "Version {0} is the latest.",
                "La versión {0} es la más reciente.",
                "La version {0} est la plus récente.",
                "バージョン {0} は最新です。" } },
            { "upd_failed", new[] {
                "GitHub war nicht erreichbar. Später noch einmal versuchen.",
                "Could not reach GitHub. Try again later.",
                "No se pudo conectar con GitHub. Inténtalo más tarde.",
                "Impossible de joindre GitHub. Réessayez plus tard.",
                "GitHub に接続できませんでした。後でもう一度お試しください。" } },

            // status / errors
            { "st_saved", new[] {
                "Einstellungen gespeichert.",
                "Settings saved.",
                "Ajustes guardados.",
                "Réglages enregistrés.",
                "設定を保存しました。" } },
            { "hero_launcher", new[] {
                "Launcher  ·  Version {0}",
                "Launcher  ·  Version {0}",
                "Launcher  ·  Versión {0}",
                "Launcher  ·  Version {0}",
                "ランチャー  ·  バージョン {0}" } },
            { "mods_note", new[] {
                "Mod-Pakete aus dem Ordner mods\\ModPacks des Spiels. Angehakte Pakete werden beim Spielen angewandt. Ändern zwei Pakete dasselbe, gewinnt das untere.",
                "Mod packs from the game's mods\\ModPacks folder. Ticked packs are applied when you select Play. Where two packs change the same thing, the lower one wins.",
                "Paquetes de mods de la carpeta mods\\ModPacks del juego. Los paquetes marcados se aplican al seleccionar Jugar. Si dos paquetes cambian lo mismo, prevalece el de abajo.",
                "Packs de mods du dossier mods\\ModPacks du jeu. Les packs cochés sont appliqués quand vous sélectionnez Jouer. Si deux packs modifient la même chose, celui du bas l'emporte.",
                "ゲームの mods\\ModPacks フォルダーにある MOD パックです。「プレイ」を選ぶと、チェックしたパックが適用されます。2 つのパックが同じものを変更する場合は、下にある方が優先されます。" } },
            { "mods_none", new[] {
                "Keine Mod-Pakete gefunden. Mit DCoTE Mod Studio exportierte Pakete erscheinen hier.",
                "No mod packs found. Packs exported from DCoTE Mod Studio show up here.",
                "No se encontraron paquetes de mods. Los que exportes desde DCoTE Mod Studio aparecerán aquí.",
                "Aucun pack de mods trouvé. Les packs exportés depuis DCoTE Mod Studio apparaissent ici.",
                "MOD パックが見つかりません。DCoTE Mod Studio から書き出したパックがここに表示されます。" } },
            { "mods_up", new[] {
                "Nach oben",
                "Move up",
                "Subir",
                "Monter",
                "上へ移動" } },
            { "mods_down", new[] {
                "Nach unten",
                "Move down",
                "Bajar",
                "Descendre",
                "下へ移動" } },
            { "mods_folder", new[] {
                "Mod-Ordner",
                "Mods folder",
                "Carpeta de mods",
                "Dossier des mods",
                "MOD フォルダー" } },
            { "mods_refresh", new[] {
                "Aktualisieren",
                "Refresh",
                "Actualizar",
                "Actualiser",
                "更新" } },
            { "mods_import", new[] {
                "Importieren",
                "Import",
                "Importar",
                "Importer",
                "インポート" } },
            { "mods_studio_get", new[] {
                "DCoTE Mod Studio",
                "Get DCoTE Mod Studio",
                "Obtener DCoTE Mod Studio",
                "Obtenir DCoTE Mod Studio",
                "DCoTE Mod Studio を入手" } },
            { "mods_studio_desc", new[] {
                "Mit DCoTE Mod Studio änderst du Skripte, Level, Texturen, Töne und Texte und exportierst sie als Paket für diese Liste.",
                "DCoTE Mod Studio changes scripts, levels, textures, sounds and text, and exports them as a pack for this list.",
                "DCoTE Mod Studio cambia scripts, niveles, texturas, sonidos y textos, y los exporta como paquete para esta lista.",
                "DCoTE Mod Studio modifie les scripts, les niveaux, les textures, les sons et les textes, et les exporte en pack pour cette liste.",
                "DCoTE Mod Studio では、スクリプト、レベル、テクスチャ、サウンド、テキストを変更し、この一覧で使えるパックとして書き出せます。" } },
            { "mods_studio", new[] {
                "Eigene Mods erstellen",
                "Make your own mods",
                "Crea tus propios mods",
                "Créez vos propres mods",
                "自分の MOD を作る" } },
            { "mods_zipfilter", new[] {
                "Mod-Paket",
                "Mod pack",
                "Paquete de mods",
                "Pack de mods",
                "MOD パック" } },
            { "mods_replace", new[] {
                "Das Paket {0} ist schon da. Durch das aus der Zip-Datei ersetzen?",
                "The pack {0} is here already. Replace it with the one in the zip?",
                "El paquete {0} ya está aquí. ¿Sustituirlo por el del zip?",
                "Le pack {0} est déjà présent. Le remplacer par celui du zip\u00A0?",
                "パック {0} はすでにあります。zip 内のものに置き換えますか?" } },
            { "mods_replace_yes", new[] {
                "Ersetzen",
                "Replace",
                "Sustituir",
                "Remplacer",
                "置き換える" } },
            { "mods_imported", new[] {
                "{0} hinzugefügt. Hake es an, um es zu nutzen.",
                "Added {0}. Tick it to use it.",
                "{0} añadido. Márcalo para usarlo.",
                "{0} ajouté. Cochez-le pour l'utiliser.",
                "{0} を追加しました。使うにはチェックを入れてください。" } },
            { "mods_importedon", new[] {
                "{0} ersetzt; es bleibt angehakt.",
                "Replaced {0}; it stays ticked.",
                "{0} sustituido; sigue marcado.",
                "{0} remplacé\u00A0; il reste coché.",
                "{0} を置き換えました。チェックはそのままです。" } },
            { "mods_importfail", new[] {
                "Das Paket konnte nicht importiert werden:\n{0}",
                "The pack could not be imported:\n{0}",
                "No se pudo importar el paquete:\n{0}",
                "Impossible d'importer le pack\u00A0:\n{0}",
                "パックをインポートできませんでした:\n{0}" } },
            { "mods_level", new[] {
                "1 Level",
                "1 level",
                "1 nivel",
                "1 niveau",
                "1 レベル" } },
            { "mods_levels", new[] {
                "{0} Level",
                "{0} levels",
                "{0} niveles",
                "{0} niveaux",
                "{0} レベル" } },
            { "mods_textline", new[] {
                "1 Textzeile",
                "1 text line",
                "1 línea de texto",
                "1 ligne de texte",
                "テキスト 1 行" } },
            { "mods_textlines", new[] {
                "{0} Textzeilen",
                "{0} text lines",
                "{0} líneas de texto",
                "{0} lignes de texte",
                "テキスト {0} 行" } },
            { "mods_by", new[] {
                "von {0}",
                "by {0}",
                "de {0}",
                "par {0}",
                "作者: {0}" } },
            { "mods_scripts", new[] {
                "{0} Skripte",
                "{0} scripts",
                "{0} scripts",
                "{0} scripts",
                "スクリプト {0} 個" } },
            { "mods_script", new[] {
                "1 Skript",
                "1 script",
                "1 script",
                "1 script",
                "スクリプト 1 個" } },
            { "mods_settings", new[] {
                "{0} Einstellungen",
                "{0} settings",
                "{0} ajustes",
                "{0} réglages",
                "設定 {0} 個" } },
            { "mods_setting", new[] {
                "1 Einstellung",
                "1 setting",
                "1 ajuste",
                "1 réglage",
                "設定 1 個" } },
            { "mods_files", new[] {
                "{0} Dateien",
                "{0} files",
                "{0} archivos",
                "{0} fichiers",
                "{0} ファイル" } },
            { "mods_file", new[] {
                "1 Datei",
                "1 file",
                "1 archivo",
                "1 fichier",
                "1 ファイル" } },
            { "mods_broken", new[] {
                "fehlerhaft",
                "can't be read",
                "no se puede leer",
                "illisible",
                "読み込めません" } },
            { "mods_brokeninfo", new[] {
                "Das Paket im Ordner {0} kann nicht gelesen werden:\n{1}",
                "The pack in the folder {0} can't be read:\n{1}",
                "No se puede leer el paquete de la carpeta {0}:\n{1}",
                "Impossible de lire le pack du dossier {0}\u00A0:\n{1}",
                "フォルダー {0} のパックを読み込めません:\n{1}" } },
            { "mods_credits", new[] {
                "Danksagung:",
                "Credits:",
                "Créditos:",
                "Crédits\u00A0:",
                "クレジット:" } },
            { "mods_changes", new[] {
                "Änderungen:",
                "Changes:",
                "Cambios:",
                "Modifications\u00A0:",
                "変更内容:" } },
            { "mods_madewith", new[] {
                "Erstellt mit {0}, {1}",
                "Made with {0}, {1}",
                "Hecho con {0}, {1}",
                "Créé avec {0}, {1}",
                "作成ツール: {0}、{1}" } },
            { "mods_ai_yes", new[] {
                "KI-Nutzung: Laut Autor wurde KI für Inhalte dieser Mod verwendet (Bilder, Modelle, Töne, Stimmen oder Texte).",
                "AI usage: the author says AI was used to make art in this mod (pictures, models, sounds, voices or writing).",
                "Uso de IA: el autor indica que se usó IA para crear contenido de este mod (imágenes, modelos, sonidos, voces o textos).",
                "Utilisation de l'IA\u00A0: l'auteur indique avoir utilisé l'IA pour créer du contenu de ce mod (images, modèles, sons, voix ou textes).",
                "AI の使用: 作者によると、この MOD の素材(画像、モデル、サウンド、音声、文章)の制作に AI が使われています。" } },
            { "mods_ai_no", new[] {
                "KI-Nutzung: Laut Autor wurde für die Inhalte dieser Mod keine KI verwendet.",
                "AI usage: the author says no AI was used to make art in this mod.",
                "Uso de IA: el autor indica que no se usó IA para crear contenido de este mod.",
                "Utilisation de l'IA\u00A0: l'auteur indique ne pas avoir utilisé l'IA pour créer le contenu de ce mod.",
                "AI の使用: 作者によると、この MOD の素材の制作に AI は使われていません。" } },
            { "mods_ai_unknown", new[] {
                "KI-Nutzung: vom Autor nicht angegeben.",
                "AI usage: not stated by the author.",
                "Uso de IA: el autor no lo indica.",
                "Utilisation de l'IA\u00A0: non précisée par l'auteur.",
                "AI の使用: 作者による記載はありません。" } },
            { "mods_ai_note", new[] {
                "KI verwendet für: {0}",
                "AI was used for: {0}",
                "Se usó IA para: {0}",
                "IA utilisée pour\u00A0: {0}",
                "AI の使用箇所: {0}" } },
            { "mods_tags", new[] {
                "Schlagwörter: {0}",
                "Tags: {0}",
                "Etiquetas: {0}",
                "Étiquettes\u00A0: {0}",
                "タグ: {0}" } },
            { "mods_newgame", new[] {
                "Wirkt erst in einem neuen Spiel.",
                "Takes effect in a new game.",
                "Se aplica en una partida nueva.",
                "Prend effet dans une nouvelle partie.",
                "ニューゲームから反映されます。" } },
            { "mods_needtool", new[] {
                "Ändert Level-Skripte, Objekte oder Texte: dafür wird dcotemod.exe gebraucht, das nicht gefunden wurde. Führe das Setup erneut aus.",
                "Changes level scripts, props or text: this needs dcotemod.exe, which was not found. Run the setup again.",
                "Cambia scripts de niveles, objetos o textos: necesita dcotemod.exe, que no se encontró. Ejecuta de nuevo el instalador.",
                "Modifie des scripts de niveau, des objets ou des textes\u00A0: nécessite dcotemod.exe, qui est introuvable. Relancez le programme d'installation.",
                "レベルのスクリプト、小物、テキストを変更します。必要な dcotemod.exe が見つかりません。セットアップをもう一度実行してください。" } },
            { "st_mods", new[] {
                "Mods werden angewandt …",
                "Applying mods…",
                "Aplicando mods…",
                "Application des mods…",
                "MOD を適用しています…" } },
            { "err_mods", new[] {
                "Nicht alle Mods konnten angewandt werden:\n\n{0}\n\nTrotzdem spielen?",
                "Not all mods could be applied:\n\n{0}\n\nPlay anyway?",
                "No se pudieron aplicar todos los mods:\n\n{0}\n\n¿Jugar de todos modos?",
                "Certains mods n'ont pas pu être appliqués\u00A0:\n\n{0}\n\nJouer quand même\u00A0?",
                "一部の MOD を適用できませんでした:\n\n{0}\n\nこのままプレイしますか?" } },
            { "st_problem", new[] {
                "Diese Spielversion wird nicht vollständig unterstützt. Siehe Info.",
                "This game version isn't fully supported. See About.",
                "Esta versión del juego no es totalmente compatible. Consulta Acerca de.",
                "Cette version du jeu n'est pas entièrement prise en charge. Voir À propos.",
                "このバージョンのゲームには完全には対応していません。「情報」を確認してください。" } },
            { "st_notinstalled", new[] {
                "Dateien des Launchers fehlen. Führe das Setup erneut aus.",
                "Launcher files are missing. Run the setup again.",
                "Faltan archivos del launcher. Ejecuta de nuevo el instalador.",
                "Des fichiers du launcher sont manquants. Relancez le programme d'installation.",
                "ランチャーのファイルが足りません。セットアップをもう一度実行してください。" } },
            { "err_running", new[] {
                "Das Spiel läuft gerade. Bitte zuerst beenden.",
                "The game is running. Please quit it first.",
                "El juego está abierto. Ciérralo primero.",
                "Le jeu est en cours d'exécution. Quittez-le d'abord.",
                "ゲームが実行中です。先に終了してください。" } },
            { "err_save", new[] {
                "Speichern fehlgeschlagen: {0}",
                "Saving failed: {0}",
                "No se pudo guardar: {0}",
                "Échec de l'enregistrement\u00A0: {0}",
                "保存できませんでした: {0}" } },
            { "err_start", new[] {
                "Spielstart fehlgeschlagen: {0}",
                "Could not start the game: {0}",
                "No se pudo iniciar el juego: {0}",
                "Impossible de lancer le jeu\u00A0: {0}",
                "ゲームを起動できませんでした: {0}" } },
            { "err_nogame", new[] {
                "Call of Cthulhu: Dark Corners of the Earth (GOG) wurde nicht gefunden.",
                "Call of Cthulhu: Dark Corners of the Earth (GOG) was not found.",
                "No se encontró Call of Cthulhu: Dark Corners of the Earth (GOG).",
                "Call of Cthulhu: Dark Corners of the Earth (GOG) est introuvable.",
                "Call of Cthulhu: Dark Corners of the Earth(GOG 版)が見つかりませんでした。" } },

            // setup
            { "su_title", new[] {
                "Dark Corners of the Earth Launcher: Setup",
                "Dark Corners of the Earth Launcher Setup",
                "Instalador de Dark Corners of the Earth Launcher",
                "Installation de Dark Corners of the Earth Launcher",
                "Dark Corners of the Earth Launcher セットアップ" } },
            { "su_options", new[] {
                "Optionen",
                "Options",
                "Opciones",
                "Options",
                "オプション" } },
            { "su_hero", new[] {
                "Setup  ·  Version {0}",
                "Setup  ·  Version {0}",
                "Instalador  ·  Versión {0}",
                "Installation  ·  Version {0}",
                "セットアップ  ·  バージョン {0}" } },
            { "su_folder", new[] {
                "Spielordner (GOG-Version)",
                "Game folder (GOG release)",
                "Carpeta del juego (versión de GOG)",
                "Dossier du jeu (version GOG)",
                "ゲームフォルダー(GOG 版)" } },
            { "su_browse", new[] {
                "Durchsuchen",
                "Browse",
                "Examinar",
                "Parcourir",
                "参照" } },
            { "su_browse_desc", new[] {
                "Ordner von Call of Cthulhu: Dark Corners of the Earth wählen (enthält den Ordner Engine)",
                "Choose the Call of Cthulhu: Dark Corners of the Earth folder (contains the Engine folder)",
                "Elige la carpeta de Call of Cthulhu: Dark Corners of the Earth (contiene la carpeta Engine)",
                "Choisissez le dossier de Call of Cthulhu: Dark Corners of the Earth (il contient le dossier Engine)",
                "Call of Cthulhu: Dark Corners of the Earth のフォルダーを選択してください(Engine フォルダーを含むもの)" } },
            { "su_bad", new[] {
                "Hier kann der Launcher nicht installiert werden:",
                "The launcher can't be installed here:",
                "El launcher no se puede instalar aquí:",
                "Le launcher ne peut pas être installé ici\u00A0:",
                "ここにはランチャーをインストールできません:" } },
            { "su_ok_tested", new[] {
                "Spiel gefunden: getestete GOG-Version.",
                "Game found: tested GOG release.",
                "Juego encontrado: versión de GOG probada.",
                "Jeu trouvé\u00A0: version GOG testée.",
                "ゲームが見つかりました。動作確認済みの GOG 版です。" } },
            { "su_ok_untested", new[] {
                "Spiel gefunden: kompatible, aber nicht getestete Version.",
                "Game found: compatible but untested version.",
                "Juego encontrado: versión compatible, pero no probada.",
                "Jeu trouvé\u00A0: version compatible, mais non testée.",
                "ゲームが見つかりました。互換性はありますが、動作未確認のバージョンです。" } },
            { "su_install", new[] {
                "Installieren",
                "Install",
                "Instalar",
                "Installer",
                "インストール" } },
            { "su_update", new[] {
                "Aktualisieren",
                "Update",
                "Actualizar",
                "Mettre à jour",
                "更新" } },
            { "su_uninstall", new[] {
                "Deinstallieren",
                "Uninstall",
                "Desinstalar",
                "Désinstaller",
                "アンインストール" } },
            { "su_launch", new[] {
                "Launcher starten",
                "Start launcher",
                "Abrir el launcher",
                "Ouvrir le launcher",
                "ランチャーを起動" } },
            { "su_desktop", new[] {
                "Verknüpfung auf dem Desktop",
                "Desktop shortcut",
                "Acceso directo en el escritorio",
                "Raccourci sur le bureau",
                "デスクトップのショートカット" } },
            { "su_startmenu", new[] {
                "Einträge im Startmenü",
                "Start menu entries",
                "Entradas en el menú Inicio",
                "Entrées du menu Démarrer",
                "スタートメニューの項目" } },
            { "su_success", new[] {
                "Installiert.\n\nStarte das Spiel über „Dark Corners of the Earth Launcher“ oder wie gewohnt über GOG Galaxy.",
                "Installed.\n\nStart the game from \"Dark Corners of the Earth Launcher\" or from GOG Galaxy as usual.",
                "Instalado.\n\nInicia el juego desde «Dark Corners of the Earth Launcher» o desde GOG Galaxy, como siempre.",
                "Installation terminée.\n\nLancez le jeu depuis «\u00A0Dark Corners of the Earth Launcher\u00A0» ou depuis GOG Galaxy, comme d'habitude.",
                "インストールしました。\n\n「Dark Corners of the Earth Launcher」か、いつもどおり GOG Galaxy からゲームを起動してください。" } },
            { "su_removed", new[] {
                "Entfernt. Die Originaldateien sind wiederhergestellt, Spielstände bleiben.",
                "Removed. The original files are restored and your saved games are kept.",
                "Desinstalado. Se han restaurado los archivos originales y se conservan tus partidas guardadas.",
                "Désinstallation terminée. Les fichiers d'origine sont restaurés et vos sauvegardes sont conservées.",
                "削除しました。元のファイルを復元し、セーブデータは残しています。" } },
            { "su_uninstall_confirm", new[] {
                "Den Launcher wirklich deinstallieren?\nAlle Originaldateien werden wiederhergestellt.",
                "Uninstall the launcher?\nAll original files will be restored.",
                "¿Desinstalar el launcher?\nSe restaurarán todos los archivos originales.",
                "Désinstaller le launcher\u00A0?\nTous les fichiers d'origine seront restaurés.",
                "ランチャーをアンインストールしますか?\n元のファイルはすべて復元されます。" } },
            { "su_note", new[] {
                "Nach „Dateien prüfen“ in GOG Galaxy das Setup erneut ausführen.",
                "After \"Verify / Repair\" in GOG Galaxy, run the setup again.",
                "Después de «Verificar / Reparar» en GOG Galaxy, ejecuta de nuevo el instalador.",
                "Après «\u00A0Vérifier / Réparer\u00A0» dans GOG Galaxy, relancez le programme d'installation.",
                "GOG Galaxy で「確認/修復」を行った後は、セットアップをもう一度実行してください。" } },
            { "lnk_uninstall", new[] {
                "Dark Corners of the Earth Launcher entfernen",
                "Uninstall Dark Corners of the Earth Launcher",
                "Desinstalar Dark Corners of the Earth Launcher",
                "Désinstaller Dark Corners of the Earth Launcher",
                "Uninstall Dark Corners of the Earth Launcher" } },
            { "err_check", new[] {
                "Die Spieldateien passen nicht:",
                "The game files don't match:",
                "Los archivos del juego no coinciden:",
                "Les fichiers du jeu ne correspondent pas\u00A0:",
                "ゲームのファイルが一致しません:" } },
            { "err_nobackup", new[] {
                "Keine Sicherung gefunden. Der Launcher scheint nicht installiert zu sein.",
                "No backup found. The launcher doesn't seem to be installed.",
                "No se encontró ninguna copia de seguridad. Parece que el launcher no está instalado.",
                "Aucune sauvegarde des fichiers trouvée. Le launcher ne semble pas être installé.",
                "バックアップが見つかりません。ランチャーはインストールされていないようです。" } },
            { "err_nowrite", new[] {
                "Keine Schreibrechte für {0}.",
                "No write access to {0}.",
                "No hay permiso de escritura en {0}.",
                "Pas d'accès en écriture à {0}.",
                "{0} への書き込み権限がありません。" } },
            { "log_backup", new[] {
                "Originaldateien gesichert nach {0}",
                "Original files backed up to {0}",
                "Copia de seguridad de los archivos originales en {0}",
                "Fichiers d'origine sauvegardés dans {0}",
                "元のファイルを {0} にバックアップしました" } },
            { "log_update", new[] {
                "Aktualisierung: vorhandene Sicherung wird beibehalten",
                "Update: keeping the existing backup",
                "Actualización: se conserva la copia de seguridad existente",
                "Mise à jour\u00A0: la sauvegarde existante est conservée",
                "更新: 既存のバックアップを保持します" } },
            { "log_copy", new[] {
                "kopiert: {0}",
                "copied: {0}",
                "copiado: {0}",
                "copié\u00A0: {0}",
                "コピー: {0}" } },
            { "log_keep", new[] {
                "behalten (eigene Einstellungen): {0}",
                "kept (your settings): {0}",
                "conservado (tus ajustes): {0}",
                "conservé (vos réglages)\u00A0: {0}",
                "保持(ユーザー設定): {0}" } },
            { "log_laa", new[] {
                "CoCMainWin32.exe: Large Address Aware gesetzt",
                "CoCMainWin32.exe: Large Address Aware set",
                "CoCMainWin32.exe: Large Address Aware activado",
                "CoCMainWin32.exe\u00A0: Large Address Aware activé",
                "CoCMainWin32.exe: Large Address Aware を設定しました" } },
            { "log_registry", new[] {
                "Spieleinstellungen (Registry) gesetzt",
                "Game settings (registry) written",
                "Ajustes del juego (registro) escritos",
                "Réglages du jeu (registre) écrits",
                "ゲームの設定(レジストリ)を書き込みました" } },
            { "log_intro", new[] {
                "Logo-Videos beiseitegelegt",
                "Logo videos moved aside",
                "Vídeos de logos apartados",
                "Vidéos des logos mises de côté",
                "ロゴ動画を移動しました" } },
            { "log_shortcuts", new[] {
                "Verknüpfungen angelegt",
                "Shortcuts created",
                "Accesos directos creados",
                "Raccourcis créés",
                "ショートカットを作成しました" } },
            { "log_done", new[] {
                "Fertig.",
                "Done.",
                "Listo.",
                "Terminé.",
                "完了しました。" } },
            { "log_delete", new[] {
                "entfernt: {0}",
                "removed: {0}",
                "eliminado: {0}",
                "supprimé\u00A0: {0}",
                "削除: {0}" } },
            { "log_restore", new[] {
                "wiederhergestellt: {0}",
                "restored: {0}",
                "restaurado: {0}",
                "restauré\u00A0: {0}",
                "復元: {0}" } },
            { "log_leftover", new[] {
                "Ordner {0} konnte nicht entfernt werden ({1}). Lösche ihn später von Hand.",
                "Folder {0} could not be removed ({1}). Delete it later by hand.",
                "No se pudo eliminar la carpeta {0} ({1}). Elimínala más tarde a mano.",
                "Impossible de supprimer le dossier {0} ({1}). Supprimez-le plus tard à la main.",
                "フォルダー {0} を削除できませんでした({1})。後で手動で削除してください。" } },
            { "log_uninstalled", new[] {
                "Launcher entfernt.",
                "Launcher removed.",
                "Launcher desinstalado.",
                "Launcher désinstallé.",
                "ランチャーを削除しました。" } },
        };
    }
}
