using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using DCoTEMods.Packs;

namespace CoCHD
{
    // The Mods page: mod packs in <game>\mods\ModPacks (made with DCoTE Mod Studio or added by the player),
    // ticked on or off and put in order. Play writes the ticked ones into <game>\mods, which CoCHD.asi reads.
    // mods\ is the folder other tools (Vortex, DCoTEHook) use too; packs in the old <game>\ModPacks are moved there.
    partial class LauncherForm
    {
        ModLibrary mods;
        DataGridView modGrid;
        TextField modInfo;
        bool modFilling;
        readonly Dictionary<ModPack, List<string>> modFiles = new Dictionary<ModPack, List<string>>();
        Dictionary<ModPack, List<ModOverlap>> fileOverlaps, settingOverlaps;
        FluentCombo shaderProfile;
        bool fillingShaderProfiles;

        Control BuildModsPage()
        {
            int y;
            var p = NewPage(T.Get("nav_mods"), out y);
            Note(p, ref y, T.Get("mods_note"));

            modGrid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                ColumnHeadersVisible = false,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                EditMode = DataGridViewEditMode.EditOnEnter,
                ScrollBars = ScrollBars.Vertical,
            };
            modGrid.DefaultCellStyle.Font = Theme.Body;
            modGrid.DefaultCellStyle.Padding = new Padding(Theme.S(4), 0, Theme.S(4), 0);
            modGrid.RowTemplate.Height = Math.Max(TextRenderer.MeasureText("Ag", Theme.Body).Height + Theme.S(14), Theme.S(36));
            var on = new DataGridViewCheckBoxColumn { Width = Theme.S(44), AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable };
            // the pack's logo (modpack.json "logo"), or a tile with the Mods icon when it has none or it fails a check
            var logo = new DataGridViewImageColumn { Width = Theme.S(40), AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable, ImageLayout = DataGridViewImageCellLayout.Normal };
            logo.DefaultCellStyle.NullValue = null;
            logo.DefaultCellStyle.Padding = new Padding(0);
            var name = new DataGridViewTextBoxColumn { ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 60, SortMode = DataGridViewColumnSortMode.NotSortable, Tag = "value" };
            var what = new DataGridViewTextBoxColumn { ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 40, SortMode = DataGridViewColumnSortMode.NotSortable };
            modGrid.Columns.AddRange(new DataGridViewColumn[] { on, logo, name, what });
            // the tick column is drawn as a Fluent check box
            modGrid.CellPainting += (o, e) =>
            {
                if (e.ColumnIndex != 0 || e.RowIndex < 0)
                    return;
                e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);
                int b = Theme.S(20);
                var box = new Rectangle(e.CellBounds.X + (e.CellBounds.Width - b) / 2, e.CellBounds.Y + (e.CellBounds.Height - b) / 2, b, b);
                var cell = modGrid.Rows[e.RowIndex].Cells[0];
                Theme.CheckBox(e.Graphics, box, e.Value is bool && (bool)e.Value, !cell.ReadOnly, false);
                e.Handled = true;
            };
            GridCard(p, ref y, modGrid, 172);
            grids.Add(new KeyValuePair<DataGridView, bool>(modGrid, true));
            StyleGrid(modGrid, true);
            modGrid.HandleCreated += (o, e) => StyleGrid(modGrid, true);
            modGrid.CurrentCellDirtyStateChanged += (o, e) =>
            {
                if (modGrid.IsCurrentCellDirty) modGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            modGrid.CellValueChanged += OnModToggled;
            modGrid.SelectionChanged += (o, e) => ShowModInfo();

            // the selected pack: its description, credits and the list of what it changes, which can be long, so it scrolls
            modInfo = Stretch(new TextField(true) { Bounds = new Rectangle(0, y, CardWidth(), Theme.S(118)) });
            modInfo.Box.Font = Theme.Caption;
            p.Controls.Add(modInfo);
            y = modInfo.Bottom + Theme.S(10);

            var up = Theme.Button(T.Get("mods_up"), false, Theme.GlyphUp);
            up.Click += (o, e) => MoveMod(-1);
            var down = Theme.Button(T.Get("mods_down"), false, Theme.GlyphDown);
            down.Click += (o, e) => MoveMod(1);
            var folder = Theme.Button(T.Get("mods_folder"), false, Theme.GlyphFolder);
            folder.Click += (o, e) =>
            {
                var d = Path.Combine(dir, ModLibrary.PacksFolder);
                Directory.CreateDirectory(d);
                WindowsFiles.OpenFolder(d);
            };
            var refresh = Theme.Button(T.Get("mods_refresh"), false, Theme.GlyphRefresh);
            refresh.Click += (o, e) => LoadMods();
            var import = Theme.Button(T.Get("mods_import"), false, Theme.GlyphImport);
            import.Click += (o, e) => ImportZip();
            ButtonRow(p, ref y, up, down, folder, refresh, import);

            // where mods come from: DCoTE Mod Studio, the mod maker that goes with this launcher
            var get = Theme.Button(T.Get("mods_studio_get"), false, Theme.GlyphOpen).Fit(160);
            get.Click += (o, e) => OpenUrl(Product.ModStudio);
            Card(p, ref y, Theme.GlyphCode, T.Get("mods_studio"), T.Get("mods_studio_desc"), get);

            LoadMods();
            return p;
        }

        void LoadMods()
        {
            string keep = SelectedModId();
            try { mods = new ModLibrary(dir); }
            catch (Exception ex)
            {
                mods = null;
                modInfo.Text = ex.Message;
                LoadShaderProfiles();
                return;
            }
            modFilling = true;
            foreach (DataGridViewRow old in modGrid.Rows)
            {
                var img = old.Cells[1].Value as Image;
                if (img != null && img != fallbackLogo) img.Dispose();
            }
            modGrid.Rows.Clear();
            modFiles.Clear();
            foreach (var pack in mods.Packs)
            {
                var parts = new List<string>();
                Count(parts, "mods_script", pack.Scripts.Count);
                Count(parts, "mods_setting", pack.Settings.Count);
                var files = pack.OverrideFiles();
                modFiles.Add(pack, files);
                Count(parts, "mods_file", files.Count + pack.Textures.Count);
                Count(parts, "mods_level", pack.Levels.Count);
                Count(parts, "mods_textline", pack.Text.Count);
                int r = modGrid.Rows.Add(mods.IsEnabled(pack.Id), PackLogoImage(pack), pack.Name + "  " + pack.Version, string.Join(", ", parts.ToArray()));
                modGrid.Rows[r].Tag = pack.Id;
                if (string.Equals(pack.Id, keep, StringComparison.OrdinalIgnoreCase))
                    modGrid.CurrentCell = modGrid.Rows[r].Cells[2];
            }
            // packs whose modpack.json can't be read: listed greyed out, so a typo doesn't make a pack vanish
            foreach (var b in mods.Broken)
            {
                int r = modGrid.Rows.Add(false, FallbackLogo(), Path.GetFileName(b.Key.TrimEnd('\\')), T.Get("mods_broken"));
                var row = modGrid.Rows[r];
                row.Tag = "!" + b.Key;
                row.Cells[0].ReadOnly = true;
                row.DefaultCellStyle.ForeColor = Theme.TextDisabled;
                row.Cells[3].Style.ForeColor = Theme.Warn;
            }
            RefreshModOverlaps();
            modFilling = false;
            LoadShaderProfiles();
            ShowModInfo();
        }

        void LoadShaderProfiles()
        {
            if (shaderProfile == null)
                return;
            var profiles = mods == null ? new List<ModPack>() : mods.Packs.Where(p => p.IsShaderOnly).ToList();
            var enabled = profiles.Where(p => mods.IsEnabled(p.Id)).ToList();
            fillingShaderProfiles = true;
            try
            {
                shaderProfile.Items.Clear();
                shaderProfile.Items.Add(new Choice("", T.Get("gfx_shader_none")));
                foreach (var profile in profiles)
                    shaderProfile.Items.Add(new Choice(profile.Id, profile.Name));
                if (enabled.Count > 1)
                    shaderProfile.Items.Add(new Choice("!multiple", T.Get("gfx_shader_multiple")));
                Select(shaderProfile, enabled.Count > 1 ? "!multiple" : enabled.Count == 1 ? enabled[0].Id : "");
                shaderProfile.Enabled = profiles.Count > 0;
            }
            finally { fillingShaderProfiles = false; }
        }

        void SelectShaderProfile()
        {
            if (fillingShaderProfiles || mods == null || shaderProfile.SelectedItem == null)
                return;
            string id = Value(shaderProfile);
            if (id == "!multiple")
                return;
            try
            {
                foreach (var profile in mods.Packs.Where(p => p.IsShaderOnly))
                    mods.SetEnabled(profile.Id, string.Equals(profile.Id, id, StringComparison.OrdinalIgnoreCase));
                mods.Save();
            }
            catch (Exception ex) { SetStatus(ex.Message, Ink.Warn); }
            LoadMods();
        }

        // a mod pack someone shared as a .zip: unpacked into mods\ModPacks (left off), then picked in the list
        void ImportZip()
        {
            using (var d = new OpenFileDialog { Filter = T.Get("mods_zipfilter") + " (*.zip)|*.zip", Title = T.Get("mods_import") })
            {
                if (d.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    var lib = mods ?? new ModLibrary(dir);
                    bool exists;
                    string id = lib.ZipPackId(d.FileName, out exists);
                    if (exists && !MessageDialog.Ask(this, Text, T.Get("mods_replace", id), Severity.Info, T.Get("mods_replace_yes")))
                        return;
                    Archive.CheckZipSpace(d.FileName, dir);
                    bool wasOn = lib.IsEnabled(id);
                    id = lib.ImportZip(d.FileName);
                    LoadMods();
                    foreach (DataGridViewRow row in modGrid.Rows)
                        if (string.Equals(row.Tag as string, id, StringComparison.OrdinalIgnoreCase))
                            modGrid.CurrentCell = row.Cells[2];
                    SetStatus(T.Get(wasOn ? "mods_importedon" : "mods_imported", lib.Get(id) != null ? lib.Get(id).Name : id), Ink.Secondary);
                }
                catch (Exception ex)
                {
                    MessageDialog.Show(this, Text, T.Get("mods_importfail", ex.Message), Severity.Warning);
                }
            }
        }

        Bitmap fallbackLogo;

        int LogoSide { get { return Math.Max(modGrid.RowTemplate.Height - Theme.S(8), Theme.S(16)); } }

        /// <summary>A pack's logo, drawn to the row's size, or the fallback tile. The file passes PackLogo's checks
        /// (kind by its first bytes, file and picture size, inside the pack, no links) before it is decoded, from the
        /// same bytes that were checked; a decode that fails, or a picture of another size than its header said, gets
        /// the fallback too.</summary>
        Image PackLogoImage(ModPack pack)
        {
            string error;
            string file = pack.LogoFile(out error);
            if (file == null)
                return FallbackLogo();
            try
            {
                byte[] data = File.ReadAllBytes(file);
                string kind;
                int w, h;
                if (PackLogo.CheckBytes(data, out kind, out w, out h) != null)
                    return FallbackLogo();
                using (var ms = new MemoryStream(data))
                using (var img = Image.FromStream(ms, false, true))
                {
                    var want = kind == "png" ? ImageFormat.Png : ImageFormat.Jpeg;
                    if (img.Width != w || img.Height != h || !img.RawFormat.Equals(want))
                        return FallbackLogo();
                    int side = LogoSide;
                    var bmp = new Bitmap(side, side, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        float k = (float)side / Math.Max(w, h);
                        float dw = w * k, dh = h * k;
                        g.DrawImage(img, new RectangleF((side - dw) / 2, (side - dh) / 2, dw, dh));
                    }
                    return bmp;
                }
            }
            catch (Exception)
            {
                return FallbackLogo();
            }
        }

        /// <summary>The tile shown for a pack without a usable logo: the Mods icon on a rounded square.</summary>
        Image FallbackLogo()
        {
            int side = LogoSide;
            if (fallbackLogo != null && fallbackLogo.Width == side)
                return fallbackLogo;
            fallbackLogo = new Bitmap(side, side, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(fallbackLogo))
            {
                Theme.Surface(g, new RectangleF(0, 0, side, side), Theme.S(4), Theme.Control, Theme.ControlStroke);
                Theme.Glyph(g, Theme.GlyphPuzzle, Theme.Icon16, new Rectangle(0, 0, side, side), Theme.TextSecondary);
            }
            return fallbackLogo;
        }

        static void Count(List<string> parts, string key, int n)
        {
            if (n == 1) parts.Add(T.Get(key));
            else if (n > 1) parts.Add(T.Get(key + "s", n));
        }

        string SelectedModId()
        {
            return modGrid != null && modGrid.CurrentRow != null ? modGrid.CurrentRow.Tag as string : null;
        }

        void ShowModInfo()
        {
            if (mods == null || modFilling)
                return;
            if (mods.Packs.Count == 0 && mods.Broken.Count == 0)
            {
                modInfo.TextColor = Theme.TextSecondary;
                modInfo.Text = T.Get("mods_none");
                return;
            }
            string id = SelectedModId();
            if (id != null && id.StartsWith("!"))
            {
                string folder = id.Substring(1), error;
                mods.Broken.TryGetValue(folder, out error);
                modInfo.TextColor = Theme.Warn;
                modInfo.Text = T.Get("mods_brokeninfo", Path.GetFileName(folder.TrimEnd('\\')), error);
                return;
            }
            var pack = mods.Get(id);
            if (pack == null)
            {
                modInfo.Text = "";
                return;
            }
            var lines = new List<string>();
            lines.Add(pack.Name + " " + pack.Version + (pack.Author.Length > 0 ? "  ·  " + T.Get("mods_by", pack.Author) : ""));
            if (pack.Description.Length > 0)
                lines.Add(pack.Description);
            bool warn = false;
            if (pack.NewGame)
                lines.Add(T.Get("mods_newgame"));
            if (pack.NeedsTool && ModTool() == null)
            {
                lines.Add(T.Get("mods_needtool"));
                warn = true;
            }
            warn |= AddModOverlaps(lines, pack, fileOverlaps, "mods_overlap");
            warn |= AddModOverlaps(lines, pack, settingOverlaps, "mods_setting_overlap");
            // AI usage is the author's own answer (nothing checks it): shown for every pack, "not stated" when
            // the pack says nothing, as older packs don't
            lines.Add("");
            lines.Add(T.Get(pack.AiArt == "yes" ? "mods_ai_yes" : pack.AiArt == "no" ? "mods_ai_no" : "mods_ai_unknown"));
            if (pack.AiArt == "yes" && pack.AiNote.Length > 0)
                lines.Add(T.Get("mods_ai_note", pack.AiNote));
            if (pack.Attribution.Length > 0)
            {
                lines.Add("");
                lines.Add(T.Get("mods_credits"));
                lines.Add(pack.Attribution);
            }
            if (pack.Changes.Count > 0)
            {
                lines.Add("");
                lines.Add(T.Get("mods_changes"));
                foreach (var c in pack.Changes)
                    lines.Add("  - " + c);
            }
            if (pack.Tags.Count > 0)
            {
                lines.Add("");
                lines.Add(T.Get("mods_tags", string.Join(", ", pack.Tags.ToArray())));
            }
            if (pack.MadeWith.Length > 0 || pack.Updated.Length > 0)
            {
                if (pack.Tags.Count == 0)
                    lines.Add("");
                lines.Add(T.Get("mods_madewith", pack.MadeWith.Length > 0 ? pack.MadeWith : "?", pack.Updated.Length > 0 ? pack.Updated : "?"));
            }
            modInfo.TextColor = warn ? Theme.Warn : Theme.TextSecondary;
            // a TextBox wants \r\n; descriptions and credits come with \n
            modInfo.Text = string.Join("\n", lines.ToArray()).Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        void RefreshModOverlaps()
        {
            var enabled = mods.EnabledPacks();
            fileOverlaps = ModOverlap.FindFiles(enabled, modFiles);
            settingOverlaps = ModOverlap.FindSettings(enabled);
        }

        static bool AddModOverlaps(List<string> lines, ModPack pack, Dictionary<ModPack, List<ModOverlap>> byPack, string heading)
        {
            List<ModOverlap> overlaps;
            if (!byPack.TryGetValue(pack, out overlaps))
                return false;
            lines.Add("");
            lines.Add(T.Get(heading));
            foreach (var overlap in overlaps)
                lines.Add("  - " + T.Get("mods_overlap_winner", overlap.Path, overlap.Winner.Name));
            return true;
        }

        void OnModToggled(object sender, DataGridViewCellEventArgs e)
        {
            if (modFilling || mods == null || e.RowIndex < 0 || e.ColumnIndex != 0)
                return;
            var row = modGrid.Rows[e.RowIndex];
            try
            {
                mods.SetEnabled((string)row.Tag, (bool)row.Cells[0].Value);
                mods.Save();
                RefreshModOverlaps();
                LoadShaderProfiles();
                ShowModInfo();
            }
            catch (Exception ex) { SetStatus(ex.Message, Ink.Warn); }
        }

        void MoveMod(int by)
        {
            var id = SelectedModId();
            if (mods == null || id == null || id.StartsWith("!"))
                return;
            mods.Move(id, by);
            try { mods.Save(); }
            catch (Exception ex) { SetStatus(ex.Message, Ink.Warn); }
            LoadMods();
        }

        /// <summary>dcotemod.exe, which builds the level scripts of packs that edit them: the one DCoTE Mod
        /// Studio last recorded, the one the HD Patch installs, or one put next to the game exe or into mods\ModPacks.</summary>
        string ModTool()
        {
            var candidates = new List<string>();
            // the path is from a file in the mods folder, which may be someone else's: only dcotemod, and only from this PC
            if (mods != null && !string.IsNullOrEmpty(mods.Tool) && !mods.Tool.StartsWith(@"\\") && !mods.Tool.StartsWith("//") &&
                mods.Tool.Replace('/', '\\').EndsWith(@"\dcotemod.exe", StringComparison.OrdinalIgnoreCase))
                candidates.Add(mods.Tool);
            candidates.Add(Path.Combine(dir, Game.PatchDir, @"DCoTE-mods\dcotemod.exe"));
            candidates.Add(Path.Combine(dir, Game.LegacyPatchDir, @"DCoTE-mods\dcotemod.exe"));
            candidates.Add(Path.Combine(dir, @"Engine\dcotemod.exe"));
            candidates.Add(Path.Combine(dir, ModLibrary.PacksFolder, "dcotemod.exe"));
            return candidates.FirstOrDefault(File.Exists);
        }

        /// <summary>Writes the ticked packs into the mods folder before the game starts, or clears applied mod files
        /// without changing the player's saved mod selection when allowMods is false. False: don't start.</summary>
        bool ApplyMods(bool allowMods = true)
        {
            ModLibrary lib;
            try { lib = new ModLibrary(dir); }
            catch (Exception) { return true; }
            var errors = new List<string>();
            var old = Cursor;
            try
            {
                if (!allowMods || lib.EnabledPacks().Count == 0)
                {
                    lib.Clear();
                    return true;
                }
                Cursor = Cursors.WaitCursor;
                SetStatus(T.Get("st_mods"), Ink.Secondary);
                Application.DoEvents();
                string tool = lib.EnabledPacks().Any(p => p.NeedsTool) ? ModTool() : null;
                if (tool != null)
                    errors.AddRange(RunModTool(tool));
                else
                    errors.AddRange(lib.Apply(null, null).Errors);
            }
            catch (Exception ex)
            {
                errors.Add(ex.Message);
            }
            finally
            {
                Cursor = old;
            }
            if (errors.Count == 0)
                return true;
            return MessageDialog.Ask(this, Text, T.Get("err_mods", string.Join("\n", errors.ToArray())), Severity.Warning, T.Get("btn_play"));
        }

        // dcotemod mods apply, without a window; its errors are the lines that start with "ERROR: "
        List<string> RunModTool(string tool)
        {
            var errors = new List<string>();
            var output = new StringBuilder();
            var psi = new ProcessStartInfo(tool, "mods apply --game \"" + dir.TrimEnd('\\') + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var proc = new Process { StartInfo = psi })
            {
                string last = null;
                DataReceivedEventHandler collect = (o, e) =>
                {
                    if (e.Data == null) return;
                    lock (output) { output.AppendLine(e.Data); if (e.Data.Trim().Length > 0) last = e.Data.Trim(); }
                };
                proc.OutputDataReceived += collect;
                proc.ErrorDataReceived += collect;
                proc.Start();
                try { proc.StandardInput.Close(); } catch (Exception) { }
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                string shown = null;
                var sw = Stopwatch.StartNew();
                bool timedOut = false;
                while (!proc.WaitForExit(50))
                {
                    if (sw.ElapsedMilliseconds > 90000)
                    {
                        timedOut = true;
                        try { proc.Kill(); } catch (Exception) { }
                        break;
                    }
                    // the first apply rebuilds the level scripts (about half a minute): show what it is doing
                    string now;
                    lock (output) now = last;
                    if (now != null && now != shown)
                    {
                        shown = now;
                        SetStatus(T.Get("st_mods") + "  " + (now.Length > 60 ? now.Substring(0, 60) + "..." : now), Ink.Secondary);
                    }
                    Application.DoEvents();
                }
                if (timedOut)
                {
                    errors.Add("Mod tool timed out after 90 seconds.");
                    return errors;
                }
                proc.WaitForExit();
                string text;
                lock (output) text = output.ToString();
                foreach (var line in text.Split('\n'))
                    if (line.StartsWith("ERROR: ")) errors.Add(line.Substring(7).Trim());
                if (proc.ExitCode != 0 && errors.Count == 0)
                    errors.Add(text.Trim());
            }
            return errors;
        }
    }
}
