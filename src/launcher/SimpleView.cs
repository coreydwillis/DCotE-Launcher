using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CoCHD
{
    // KISS (Keep It Simple Stupid): the switch in the header hides every page and card that isn't needed to get the
    // game running. It changes only what is shown. Hidden settings keep their values and still apply.
    partial class LauncherForm
    {
        ToggleSwitch chkSimple;
        bool simple;
        static readonly HashSet<string> extraPages = new HashSet<string> { "graphics", "reshade", "cheats", "mods" };
        readonly List<Extra> extras = new List<Extra>();
        Dictionary<Control, int> fullTops;      // where the cards of the pages with extras are in the full view

        /// <summary>A part of a page that the simple view leaves out, with the space it takes.</summary>
        class Extra
        {
            public Panel Page;
            public List<Control> Parts;
            public int Top, Height;             // 96-DPI units
            public Func<bool> Keep;             // null: never shown in the simple view
        }

        delegate void Build(ref int y);

        /// <summary>Builds a part of a page that the simple view leaves out, unless keep says it's in use.</summary>
        void Optional(Panel p, ref int y, Build build, Func<bool> keep = null)
        {
            int before = p.Controls.Count, top = y;
            build(ref y);
            extras.Add(new Extra { Page = p, Parts = p.Controls.Cast<Control>().Skip(before).ToList(), Top = top, Height = y - top, Keep = keep });
        }

        void BuildSimpleSwitch()
        {
            simple = Program.Simple || Game.DemoDir == null && LauncherIni("Simple") == "1";
            chkSimple = new ToggleSwitch
            {
                Word = "KISS", Checked = simple, Size = new Size(120, 32), AccessibleName = "KISS: " + T.Get("kiss_caption"),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Backdrop = g => Banner.Background(g, new Rectangle(-chkSimple.Left, -chkSimple.Top, hero.Width, hero.Height), Theme.Window),
            };
            chkSimple.Location = new Point(hero.Width - 22 - chkSimple.Width, 24);
            chkSimple.CheckedChanged += (o, e) =>
            {
                if (Game.DemoDir == null)
                    SaveLauncherIni("Simple", chkSimple.Checked ? "1" : "0");
            };
            // moving every page takes longer than a frame, so it waits for the knob
            chkSimple.Settled += (o, e) =>
            {
                if (simple == chkSimple.Checked)
                    return;         // switched there and back
                simple = chkSimple.Checked;
                ArrangeView();
                SetStatus(T.Get(simple ? "kiss_on" : "kiss_off"), Ink.Secondary);
            };
            hero.Controls.Add(chkSimple);
            hero.Paint += (o, e) => TextRenderer.DrawText(e.Graphics, T.Get("kiss_caption"), Theme.Caption,
                new Rectangle(hero.Width / 2, chkSimple.Bottom, hero.Width - hero.Width / 2 - Theme.S(24), Theme.S(22)), Banner.Soft,
                TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        string LauncherIni(string key)
        {
            try { return IniDoc.Load(System.IO.Path.Combine(dir, PatchSettings.CocHdIni)).Get("Launcher", key, ""); }
            catch (Exception) { return ""; }
        }

        void SaveLauncherIni(string key, string value)
        {
            try
            {
                var ini = IniDoc.Load(System.IO.Path.Combine(dir, PatchSettings.CocHdIni));
                ini.Set("Launcher", key, value);
                ini.Save();
            }
            catch (Exception) { }       // only the view isn't remembered then
        }

        bool PageShown(int index) { return !simple || !extraPages.Contains(pageSnapshotNames[index]); }

        /// <summary>The next or previous page that's shown.</summary>
        int PageAfter(int index, int step)
        {
            do index = (index + step + pages.Count) % pages.Count;
            while (!PageShown(index));
            return index;
        }

        void ArrangeView()
        {
            for (int i = 0; i < navItems.Count; i++)
                navItems[i].Visible = PageShown(i);
            LayoutNavigation();
            foreach (var p in extras.Select(x => x.Page).Distinct())
                ArrangeExtras(p);
            if (!PageShown(page))
                ShowPage(0);
        }

        /// <summary>Hides a page's extras and closes the gaps they leave, or puts everything back.</summary>
        void ArrangeExtras(Panel p)
        {
            if (fullTops == null)
                return;         // still being built
            var hidden = extras.Where(x => x.Page == p && simple && (x.Keep == null || !x.Keep())).ToList();
            p.SuspendLayout();
            foreach (Control c in p.Controls)
            {
                int top = fullTops[c];
                c.Visible = !hidden.Any(x => x.Parts.Contains(c));
                c.Top = top - hidden.Where(x => Theme.S(x.Top) < top).Sum(x => Theme.S(x.Height)) + p.AutoScrollPosition.Y;
            }
            p.ResumeLayout(true);
        }

        /// <summary>Called once, after the window has been scaled.</summary>
        void RememberFullView()
        {
            fullTops = extras.Select(x => x.Page).Distinct().SelectMany(p => p.Controls.Cast<Control>()).ToDictionary(c => c, c => c.Top);
            ArrangeView();
        }
    }
}
