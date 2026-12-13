using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace CoCHD
{
    // Sharp Corners of the Earth (on the Graphics page) and the ReShade page. The player downloads both from their
    // authors' pages and chooses the files here; the launcher puts them in place. Nothing of theirs comes with it.
    partial class LauncherForm
    {
        TexturePack textures;
        ToggleSwitch chkTextures;
        InkLabel lblTextures;
        FluentButton btnTexturesRemove;

        ReShade reshade;
        ToggleSwitch chkReShade;
        InkLabel lblReShade;
        FluentButton btnReShadeRemove;
        FluentCombo cbPreset;
        Panel reshadePage;
        bool presetFilling;
        readonly Dictionary<string, EffectRow> effectRows = new Dictionary<string, EffectRow>();
        Dictionary<string, KeyValuePair<bool, int>> effectsLoaded;
        readonly List<Control> lookSection = new List<Control>(), setupSection = new List<Control>();

        class EffectRow
        {
            public ToggleSwitch Switch;      // null: the technique's switch is on another row
            public FluentSlider Slider;
            public InkLabel Value;
        }

        // ---- texture pack ------------------------------------------------------------------------

        void BuildTextureCards(Panel p, ref int y)
        {
            textures = new TexturePack(dir);
            SubHead(p, ref y, T.Get("tex_group"), null);
            chkTextures = new ToggleSwitch();
            Card(p, ref y, Theme.GlyphPhoto, T.Get("tex_title"), T.Get("addon_none"), chkTextures, out lblTextures);
            var open = Theme.Button(T.Get("addon_page"), false, Theme.GlyphOpen).Fit(120);
            open.Click += (o, e) => OpenUrl(TexturePack.Url);
            Card(p, ref y, Theme.GlyphImport, T.Get("tex_add"), T.Get("tex_add_desc"), open);
            y += 4;
            AddButtons(p, ref y, AddTextures, out btnTexturesRemove);
            btnTexturesRemove.Click += (o, e) => RemoveAddOn(T.Get("tex_remove"), () => textures.Remove(), () => chkTextures.Checked = false);
            Note(p, ref y, T.Get("tex_note"));
        }

        void AddButtons(Panel p, ref int y, Action<string[]> add, out FluentButton remove)
        {
            var archives = Theme.Button(T.Get("addon_archives"), false, Theme.GlyphImport);
            archives.Click += (o, e) =>
            {
                using (var d = new OpenFileDialog { Multiselect = true, Title = T.Get("addon_archives"), Filter = T.Get("addon_filter") + "|*.zip;*.rar;*.7z;ReShade_Setup*.exe" })
                    if (d.ShowDialog(this) == DialogResult.OK) add(d.FileNames);
            };
            var folder = Theme.Button(T.Get("addon_folder"), false, Theme.GlyphFolder);
            folder.Click += (o, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = T.Get("addon_folder_hint"), ShowNewFolderButton = false })
                    if (d.ShowDialog(this) == DialogResult.OK) add(new[] { d.SelectedPath });
            };
            remove = Theme.Button(T.Get("addon_remove"), false, Theme.GlyphDelete);
            ButtonRow(p, y, archives, folder, remove);
            y += 44;
        }

        void AddTextures(string[] sources)
        {
            int added = 0;
            if (!RunJob(T.Get("tex_working"), job => added = textures.Add(sources, job)))
                return;
            chkTextures.Checked = true;
            ShowTextures();
            SetStatus(added > 0 ? T.Get("tex_added", added) : T.Get("tex_newer"), added > 0 ? Ink.Good : Ink.Secondary);
        }

        void ShowTextures()
        {
            int files;
            long size = 0;
            files = 0;
            try { size = textures.Size(out files); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            lblTextures.Text = files == 0 ? T.Get("addon_none") : T.Get("tex_installed", files, (size / 1e9).ToString("0.0"));
            chkTextures.Enabled = btnTexturesRemove.Enabled = files > 0;
            if (files == 0) chkTextures.Checked = false;
        }

        // ---- ReShade -----------------------------------------------------------------------------

        Control BuildReShadePage()
        {
            int y;
            var p = NewPage(T.Get("nav_reshade"), out y);
            reshadePage = p;
            reshade = new ReShade(dir);
            chkReShade = new ToggleSwitch();
            Card(p, ref y, Theme.GlyphFilter, T.Get("rs_use"), T.Get("addon_none"), chkReShade, out lblReShade);
            chkReShade.CheckedChanged += (o, e) => ArrangeReShade();

            int before = p.Controls.Count;
            SubHead(p, ref y, T.Get("rs_look"), null);
            cbPreset = ComboRow(p, ref y, Theme.GlyphDocument, T.Get("rs_preset"), Options(), T.Get("rs_preset_desc"));
            cbPreset.SelectedIndexChanged += (o, e) => { if (!presetFilling) ShowEffects(); };
            foreach (var effect in ReShade.Effects)
                EffectCard(p, ref y, effect);
            Note(p, ref y, T.Get("rs_keys"));
            lookSection.AddRange(p.Controls.Cast<Control>().Skip(before));

            before = p.Controls.Count;
            SubHead(p, ref y, T.Get("rs_setup"), null);
            Note(p, ref y, T.Get("rs_setup_note"));
            Download(p, ref y, "ReShade", T.Get("rs_get"), ReShade.Url);
            Download(p, ref y, "Nostalgy ReShade", T.Get("rs_nostalgy"), ReShade.NostalgyUrl);
            Download(p, ref y, "qUINT", T.Get("rs_quint"), ReShade.QuintUrl);
            Download(p, ref y, T.Get("rs_standard"), T.Get("rs_standard_desc"), ReShade.StandardUrl);
            y += 4;
            AddButtons(p, ref y, AddReShade, out btnReShadeRemove);
            Note(p, ref y, T.Get("rs_trust"));
            btnReShadeRemove.Click += (o, e) => RemoveAddOn(T.Get("rs_remove"), () => reshade.Remove(), () => { });
            setupSection.AddRange(p.Controls.Cast<Control>().Skip(before));
            return p;
        }

        void Download(Panel p, ref int y, string title, string text, string url)
        {
            var open = Theme.Button(T.Get("addon_page"), false, Theme.GlyphOpen).Fit(120);
            open.Click += (o, e) => OpenUrl(url);
            Card(p, ref y, Theme.GlyphLink, title, text, open);
        }

        void EffectCard(Panel p, ref int y, ReShadeEffect effect)
        {
            var row = new EffectRow();
            string title = T.Get("rs_" + effect.Id);
            bool first = ReShade.Effects.First(e => e.Name == effect.Name) == effect;
            var box = new Panel { BackColor = Color.Transparent, Size = new Size(336, 32) };
            if (first)
            {
                row.Switch = new ToggleSwitch { Location = new Point(240, 0), AccessibleName = title };
                row.Switch.CheckedChanged += (o, e) => UpdateEffects();
                box.Controls.Add(row.Switch);
            }
            if (effect.Key != null)
            {
                row.Value = Theme.Label("", Theme.Body, Ink.Secondary);
                row.Value.AutoSize = false;
                row.Value.TextAlign = ContentAlignment.MiddleRight;
                row.Value.Bounds = new Rectangle(0, 0, 60, 32);
                row.Slider = new FluentSlider
                {
                    Minimum = effect.Min, Maximum = effect.Max, Bounds = new Rectangle(66, 0, 164, 32),
                    AccessibleName = title, AccessibleRole = AccessibleRole.Slider,
                };
                row.Slider.ValueChanged += (o, e) => row.Value.Text = row.Slider.Value + "%";
                row.Value.Text = row.Slider.Value + "%";
                box.Controls.Add(row.Value);
                box.Controls.Add(row.Slider);
            }
            effectRows.Add(effect.Id, row);
            Card(p, ref y, Theme.GlyphFilter, title, T.Get("rs_" + effect.Id + "_desc"), box);
        }

        /// <summary>The effects come first once ReShade is in use; until then only the setup is shown.</summary>
        void ArrangeReShade()
        {
            if (setupSection.Count == 0)
                return;
            bool look = chkReShade.Checked && reshade.Installed;
            var all = lookSection.Concat(setupSection).ToList();
            int top = all.Min(c => c.Top);      // the scroll position is part of every Top
            reshadePage.SuspendLayout();
            if (look)
                top = Place(lookSection, top) + Theme.S(14);
            foreach (var c in lookSection)
                c.Visible = look;
            Place(setupSection, top);
            if (!look)
                Place(lookSection, top);        // out of the way of the scroll range
            reshadePage.ResumeLayout(true);
        }

        static int Place(List<Control> section, int top)
        {
            int by = top - section.Min(c => c.Top);
            foreach (var c in section) c.Top += by;
            return section.Max(c => c.Bottom);
        }

        void ShowReShade()
        {
            bool installed = reshade.Installed;
            lblReShade.Text = reshade.Blocked ? T.Get("rs_other") : !installed ? T.Get("addon_none")
                : T.Get(reshade.HasBase ? "rs_installed" : "rs_nobase", reshade.VersionText);
            lblReShade.Ink = reshade.Blocked || installed && !reshade.HasBase ? Ink.Warn : Ink.Secondary;
            chkReShade.Enabled = installed && !reshade.Blocked;
            btnReShadeRemove.Enabled = reshade.CanRemove;
            presetFilling = true;
            cbPreset.Items.Clear();
            foreach (var name in reshade.Presets())
                cbPreset.Items.Add(new Choice(name, Path.GetFileNameWithoutExtension(name)));
            string preset = reshade.Preset;
            foreach (Choice c in cbPreset.Items)
                if (string.Equals(c.Value, preset, StringComparison.OrdinalIgnoreCase)) cbPreset.SelectedItem = c;
            cbPreset.Enabled = cbPreset.Items.Count > 0;
            presetFilling = false;
            ShowEffects();
            chkReShade.Checked = reshade.On;
            ArrangeReShade();
        }

        string SelectedPreset() { return cbPreset.SelectedItem != null ? Value(cbPreset) : null; }

        void ShowEffects()
        {
            effectsLoaded = reshade.Read(SelectedPreset());
            foreach (var e in ReShade.Effects)
            {
                var row = effectRows[e.Id];
                if (row.Switch != null) row.Switch.Checked = effectsLoaded[e.Id].Key;
                if (row.Slider != null) row.Slider.Value = effectsLoaded[e.Id].Value;
            }
            UpdateEffects();
        }

        ToggleSwitch SwitchOf(ReShadeEffect effect)
        {
            return effectRows[ReShade.Effects.First(e => e.Name == effect.Name).Id].Switch;
        }

        void UpdateEffects()
        {
            foreach (var e in ReShade.Effects)
            {
                var row = effectRows[e.Id];
                bool there = SelectedPreset() != null && reshade.HasShader(e.File);
                if (row.Switch != null) row.Switch.Enabled = there;
                if (row.Slider != null) row.Slider.Enabled = there && SwitchOf(e).Checked;
            }
        }

        void SaveReShade()
        {
            if (reshade.Installed && SelectedPreset() != null)
            {
                var now = ReShade.Effects.ToDictionary(e => e.Id, e => new KeyValuePair<bool, int>(SwitchOf(e).Checked,
                    effectRows[e.Id].Slider != null ? effectRows[e.Id].Slider.Value : effectsLoaded[e.Id].Value));
                reshade.SelectPreset(SelectedPreset());
                reshade.Write(SelectedPreset(), effectsLoaded, now);
                effectsLoaded = now;
            }
            if (!reshade.Blocked) reshade.SetOn(chkReShade.Checked);
        }

        void AddReShade(string[] sources)
        {
            bool done = RunJob(T.Get("rs_working"), job => reshade.Add(sources, job));
            ShowReShade();      // an error in the second file leaves the first one added
            if (done)
                SetStatus(T.Get(reshade.Installed ? "rs_added" : "rs_added_nodll"), reshade.Installed ? Ink.Good : Ink.Warn);
        }

        // ---- both --------------------------------------------------------------------------------

        void RemoveAddOn(string question, Action remove, Action after)
        {
            if (Busy() || MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            if (!RunJob(T.Get("addon_removing"), job => remove()))
                return;
            after();
            ShowTextures();
            ShowReShade();
            SetStatus(T.Get("addon_removed"), Ink.Good);
        }

        bool Busy()
        {
            if (!Game.IsRunning()) return false;
            MessageBox.Show(this, T.Get("err_running"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return true;
        }

        /// <summary>Runs work on another thread behind a progress window. False: it failed (and said so) or was cancelled.</summary>
        bool RunJob(string title, Action<Job> work)
        {
            if (Busy())
                return false;
            Exception error;
            using (var d = new JobDialog(title, work))
            {
                d.ShowDialog(this);
                error = d.Error;
            }
            if (error == null)
                return true;
            if (!(error is OperationCanceledException))
                MessageBox.Show(this, error is DownloadException ? error.Message : T.Get("addon_failed", error.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    class JobDialog : Form
    {
        readonly Job job = new Job();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 150 };
        readonly Action<Job> work;
        bool finished;
        public Exception Error { get; private set; }

        public JobDialog(string title, Action<Job> work)
        {
            this.work = work;
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(440, 148);
            var label = Theme.Label(title, Theme.Body);
            label.Location = new Point(24, 22);
            var bar = new ProgressBar { Bounds = new Rectangle(24, 58, 392, 8), Style = ProgressBarStyle.Marquee };
            var cancel = Theme.Button(T.Get("addon_cancel")).Fit(112);
            cancel.Location = new Point(416 - cancel.Width, 92);
            cancel.Click += (o, e) => { job.Cancel(); cancel.Enabled = false; };
            Controls.AddRange(new Control[] { label, bar, cancel });
            timer.Tick += (o, e) =>
            {
                if (finished) { Close(); return; }
                if (job.Percent <= 0) return;
                if (bar.Style != ProgressBarStyle.Blocks) bar.Style = ProgressBarStyle.Blocks;
                bar.Value = Math.Min(100, job.Percent);
            };
            Theme.ScaleToDpi(this);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleFrame(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            new Thread(() =>
            {
                try { work(job); }
                catch (Exception ex) { Error = ex; }
                Thread.MemoryBarrier();
                finished = true;
            }) { IsBackground = true }.Start();
            timer.Start();
        }

        // closing the window cancels; it goes away once the work has stopped and cleaned up
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!finished)
            {
                job.Cancel();
                e.Cancel = true;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
