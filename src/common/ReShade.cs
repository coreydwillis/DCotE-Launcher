using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace CoCHD
{
    /// <summary>One effect the launcher has a switch for, and the value of its slider (Key null: none).</summary>
    class ReShadeEffect
    {
        public string Id, Technique, File, Key;
        public int Min, Max;            // hundredths of the effect's own value
        public double Default;          // the effect's default, for a preset without the value

        public string Name { get { return Technique + "@" + File; } }
    }

    /// <summary>
    /// ReShade, from the player's own downloads: its setup, qUINT, Nostalgy, or any pack with shaders and a preset. The
    /// files go where ReShade wants them, next to the game's exe. The game loads Engine\d3d9.dll by itself, so ReShade is
    /// off while that file has another name. A list of the added files lets Remove and the uninstaller take them out
    /// again, and a ReShade the player installed by hand can be switched as well.
    /// </summary>
    class ReShade
    {
        public const string Url = "https://reshade.me/#download", QuintUrl = "https://github.com/martymcmodding/qUINT",
            NostalgyUrl = "https://www.nexusmods.com/callofcthulhudarkcornersoftheearth/mods/12",
            StandardUrl = "https://github.com/crosire/reshade-shaders/tree/slim";
        const string Dll = "d3d9.dll", OffDll = "d3d9.dll.off", Ini = "ReShade.ini", OwnPreset = "DCotE-Preset.ini", NostalgyPreset = "Cthulhu-Preset.ini",
            ShaderRoot = @"reshade-shaders\Shaders", TextureRoot = @"reshade-shaders\Textures";
        const string Record = Game.PatchDir + @"\ReShade-files.txt";
        static readonly string[] ShaderTypes = { ".fx", ".fxh" }, TextureTypes = { ".png", ".jpg", ".jpeg", ".bmp", ".dds", ".tga", ".cube" };
        static readonly Encoding Utf8 = new UTF8Encoding(false);
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static readonly ReShadeEffect[] Effects =
        {
            new ReShadeEffect { Id = "sharp", Technique = "DELC_Sharpen", File = "qUINT_sharp.fx", Key = "SHARP_STRENGTH", Max = 100, Default = 0.7 },
            new ReShadeEffect { Id = "smaa", Technique = "SMAA", File = "SMAA.fx" },
            new ReShadeEffect { Id = "bloom", Technique = "Bloom", File = "qUINT_bloom.fx", Key = "BLOOM_INTENSITY", Max = 300, Default = 1.2 },
            new ReShadeEffect { Id = "film", Technique = "Technicolor2", File = "Technicolor2.fx", Key = "Strength", Max = 100, Default = 1 },
            new ReShadeEffect { Id = "crt", Technique = "AdvancedCRT", File = "CRT.fx", Key = "Amount", Max = 100, Default = 1 },
            // one technique with three values: the switch is on the first
            new ReShadeEffect { Id = "exposure", Technique = "Lightroom", File = "qUINT_lightroom.fx", Key = "LIGHTROOM_GLOBAL_EXPOSURE", Min = -100, Max = 100 },
            new ReShadeEffect { Id = "contrast", Technique = "Lightroom", File = "qUINT_lightroom.fx", Key = "LIGHTROOM_GLOBAL_CONTRAST", Min = -100, Max = 100 },
            new ReShadeEffect { Id = "saturation", Technique = "Lightroom", File = "qUINT_lightroom.fx", Key = "LIGHTROOM_GLOBAL_SATURATION", Min = -100, Max = 100 },
        };

        readonly string dir, engine;

        public ReShade(string dir)
        {
            this.dir = dir;
            engine = Path.Combine(dir, Game.EngineDir);
        }

        string At(string relative) { return Path.Combine(engine, relative); }

        // ---- state -----------------------------------------------------------------------------------

        public bool On { get { return IsReShade(At(Dll)); } }
        public bool Installed { get { return On || IsReShade(At(OffDll)); } }
        /// <summary>Another program's d3d9.dll is in the way (dgVoodoo, DXVK): it is left alone.</summary>
        public bool Blocked { get { return File.Exists(At(Dll)) && !On; } }
        /// <summary>The launcher added files, so it can take them out again.</summary>
        public bool CanRemove { get { return File.Exists(Path.Combine(dir, Record)); } }
        /// <summary>Nearly every effect includes ReShade.fxh, which neither ReShade's setup file nor qUINT contains.</summary>
        public bool HasBase { get { return HasShader("ReShade.fxh"); } }
        public bool HasNostalgy { get { return File.Exists(At(NostalgyPreset)); } }
        /// <summary>qUINT from its own page. Nostalgy has only parts of it, without the sharpening.</summary>
        public bool HasQuint { get { return HasShader(Effects[0].File); } }
        public bool HasShader(string file) { return Shaders().ContainsKey(file); }

        public string VersionText
        {
            get
            {
                string f = On ? At(Dll) : At(OffDll);
                return File.Exists(f) ? VersionOf(f).ToString(3) : "";
            }
        }

        static System.Version VersionOf(string file)
        {
            var v = FileVersionInfo.GetVersionInfo(file);
            return new System.Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart);
        }

        /// <summary>ReShade's 32-bit DLL. The game can't load the 64-bit one.</summary>
        static bool IsReShade(string file)
        {
            if (!File.Exists(file) || FileVersionInfo.GetVersionInfo(file).ProductName != "ReShade")
                return false;
            using (var r = new BinaryReader(File.OpenRead(file)))
            {
                if (r.BaseStream.Length < 0x40 || r.ReadUInt16() != 0x5A4D) return false;
                r.BaseStream.Position = 0x3C;
                uint pe = r.ReadUInt32();
                if (pe + 6 > r.BaseStream.Length) return false;
                r.BaseStream.Position = pe + 4;
                return r.ReadUInt16() == 0x14C;
            }
        }

        // file name -> path; the first one found when a name is there twice
        Dictionary<string, string> Shaders() { return Index(At(ShaderRoot)); }

        static Dictionary<string, string> Index(string folder)
        {
            var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(folder))
                foreach (var f in Trees.Files(folder))
                    if (!found.ContainsKey(Path.GetFileName(f))) found[Path.GetFileName(f)] = f;
            return found;
        }

        public void SetOn(bool on)
        {
            if (on == On || !Installed)
                return;
            if (on && Blocked)
                throw new DownloadException(T.Get("rs_other"));
            string from = At(on ? OffDll : Dll), to = At(on ? Dll : OffDll);
            DeleteFile(to);
            File.Move(from, to);
        }

        static void DeleteFile(string path)
        {
            if (!File.Exists(path)) return;
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        }

        // ---- presets ---------------------------------------------------------------------------------

        IniDoc Config() { return IniDoc.Load(At(Ini), Utf8); }

        static bool IsPreset(string file)
        {
            return Path.GetExtension(file).Equals(".ini", StringComparison.OrdinalIgnoreCase) &&
                   !Path.GetFileName(file).Equals(Ini, StringComparison.OrdinalIgnoreCase) &&
                   new FileInfo(file).Length < (4 << 20) && IniDoc.Load(file, Utf8).Get("", "Techniques") != null;
        }

        /// <summary>The presets next to the game's exe, by file name.</summary>
        public List<string> Presets()
        {
            return Directory.GetFiles(engine, "*.ini").Where(IsPreset).Select(Path.GetFileName).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>The preset ReShade loads, null when it's missing or somewhere else.</summary>
        public string Preset
        {
            get
            {
                string p = Config().Get("GENERAL", "PresetPath");
                if (string.IsNullOrEmpty(p)) return null;
                try { p = Path.GetFullPath(Path.Combine(engine, p)); }
                catch (ArgumentException) { return null; }
                catch (NotSupportedException) { return null; }
                return File.Exists(p) && string.Equals(Path.GetDirectoryName(p), Path.GetFullPath(engine).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                    ? Path.GetFileName(p) : null;
            }
        }

        public void SelectPreset(string name)
        {
            if (name == null || string.Equals(name, Preset, StringComparison.OrdinalIgnoreCase)) return;
            var ini = Config();
            ini.Set("GENERAL", "PresetPath", @".\" + name);
            ini.Save();
        }

        static List<string> Techniques(IniDoc preset, string key)
        {
            return (preset.Get("", key) ?? "").Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).ToList();
        }

        /// <summary>Switch and slider of every effect in a preset.</summary>
        public Dictionary<string, KeyValuePair<bool, int>> Read(string preset)
        {
            var doc = preset != null ? IniDoc.Load(At(preset), Utf8) : null;
            var on = doc != null ? Techniques(doc, "Techniques") : new List<string>();
            return Effects.ToDictionary(e => e.Id, e =>
            {
                double v = e.Default;
                if (doc != null && e.Key != null &&
                    !double.TryParse(doc.Get(e.File, e.Key), NumberStyles.Float, Inv, out v)) v = e.Default;
                int slider = (int)Math.Round(Math.Max(e.Min, Math.Min(e.Max, v * 100)));
                return new KeyValuePair<bool, int>(on.Contains(e.Name, StringComparer.OrdinalIgnoreCase), slider);
            });
        }

        /// <summary>Writes what changed since Read, so values the player set in ReShade's own menu stay as they are.</summary>
        public void Write(string preset, Dictionary<string, KeyValuePair<bool, int>> before, Dictionary<string, KeyValuePair<bool, int>> after)
        {
            if (preset == null || !Effects.Any(e => !before[e.Id].Equals(after[e.Id])))
                return;
            var doc = IniDoc.Load(At(preset), Utf8);
            var on = Techniques(doc, "Techniques");
            var sorting = Techniques(doc, "TechniqueSorting");
            foreach (var e in Effects)
            {
                var old = before[e.Id];
                var now = after[e.Id];
                if (now.Key != old.Key)
                {
                    on.RemoveAll(t => t.Equals(e.Name, StringComparison.OrdinalIgnoreCase));
                    if (now.Key)
                    {
                        // at its place in the preset's order, else last
                        int place = sorting.FindIndex(t => t.Equals(e.Name, StringComparison.OrdinalIgnoreCase));
                        int at = place < 0 ? on.Count : on.Count(t =>
                        {
                            int i = sorting.FindIndex(x => x.Equals(t, StringComparison.OrdinalIgnoreCase));
                            return i >= 0 && i < place;
                        });
                        on.Insert(at, e.Name);
                        if (place < 0 && sorting.Count > 0) sorting.Add(e.Name);
                    }
                }
                if (e.Key != null && now.Value != old.Value)
                    doc.Set(e.File, e.Key, (now.Value / 100.0).ToString("0.000000", Inv));
            }
            doc.Set("", "Techniques", string.Join(",", on.ToArray()));
            if (sorting.Count > 0)
                doc.Set("", "TechniqueSorting", string.Join(",", sorting.ToArray()));
            doc.Save();
        }

        // ---- adding and removing ---------------------------------------------------------------------

        /// <summary>Takes ReShade itself, effects, textures, and presets out of archives or unpacked folders.</summary>
        public void Add(IEnumerable<string> sources, Job job)
        {
            string work = Path.Combine(dir, Game.PatchDir, "ReShade-new");
            var added = new List<string>();
            try
            {
                foreach (var source in sources)
                {
                    string from = source;
                    if (!Directory.Exists(source))
                    {
                        Trees.Delete(work);
                        Directory.CreateDirectory(from = work);
                        Archive.Extract(source, work, job);
                    }
                    if (!AddFolder(from, added, job))
                        throw new DownloadException(T.Get("rs_wrong", Path.GetFileName(source.TrimEnd('\\'))));
                }
            }
            finally
            {
                // also after an error, so whatever was added before it can be removed again
                SaveRecord(added);
                try { Trees.Delete(work); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        bool AddFolder(string folder, List<string> added, Job job)
        {
            var files = new List<string>();
            foreach (var f in Trees.Files(folder)) { job.Check(); files.Add(f); }
            var dll = files.Where(f => Path.GetExtension(f).Equals(".dll", StringComparison.OrdinalIgnoreCase) && IsReShade(f)).OrderByDescending(VersionOf).FirstOrDefault();
            var shaders = files.Where(f => ShaderTypes.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
            var textures = files.Where(f => TextureTypes.Contains(Path.GetExtension(f).ToLowerInvariant()) && Below(folder, f, "Textures") != null).ToList();
            var presets = files.Where(IsPreset).ToList();
            if (dll == null && shaders.Count == 0 && presets.Count == 0)
                return false;
            if (dll != null)
                AddDll(dll, added);

            var have = Shaders();       // before this pack: files of one pack may share a name
            foreach (var f in shaders)
            {
                string name = Path.GetFileName(f), there;
                string rel = Below(folder, f, "Shaders") ?? name;
                if (rel == name && name.StartsWith("qUINT_", StringComparison.OrdinalIgnoreCase))
                    rel = Path.Combine("qUINT", name);      // where Nostalgy has them, and its preset's folders point to
                // one copy of each file: ReShade would list and run an effect twice
                Copy(f, have.TryGetValue(name, out there) ? there : At(Path.Combine(ShaderRoot, rel)), added);
            }
            foreach (var f in textures)
                Copy(f, At(Path.Combine(TextureRoot, Below(folder, f, "Textures"))), added);

            string preset = null;
            foreach (var f in presets)
            {
                preset = Path.GetFileName(f);
                if (!File.Exists(At(preset)))       // a preset that's there may have the player's own values
                    Copy(f, At(preset), added);
            }
            Configure(files.FirstOrDefault(f => Path.GetFileName(f).Equals(Ini, StringComparison.OrdinalIgnoreCase)), preset, added);
            return true;
        }

        void AddDll(string dll, List<string> added)
        {
            if (Blocked)
                throw new DownloadException(T.Get("rs_other"));
            bool first = !Installed;
            string target = At(first || On ? Dll : OffDll);
            if (!first && VersionOf(target) > VersionOf(dll))
                return;
            if (first) added.Add(Path.Combine(Game.EngineDir, Dll));
            DeleteFile(target);
            CopyClean(dll, target);
        }

        // the part of the path after the last folder with this name, null without one
        static string Below(string root, string file, string name)
        {
            var parts = Trees.Relative(root, file).Split('\\');
            int i = Array.FindLastIndex(parts, parts.Length - 2, p => p.Equals(name, StringComparison.OrdinalIgnoreCase));
            return i < 0 ? null : string.Join("\\", parts.Skip(i + 1).ToArray());
        }

        void Copy(string from, string to, List<string> added)
        {
            if (File.Exists(to))
            {
                if (File.GetLastWriteTimeUtc(to) >= File.GetLastWriteTimeUtc(from)) return;
                DeleteFile(to);
            }
            else
                added.Add(Trees.Relative(dir, to));
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            CopyClean(from, to);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "DeleteFileW")]
        static extern bool DeleteStream(string path);

        static void CopyClean(string from, string to)
        {
            File.Copy(from, to);
            File.SetAttributes(to, FileAttributes.Normal);
            DeleteStream(to + ":Zone.Identifier");      // "from the internet": the game would fail to load the DLL
        }

        void Configure(string shippedIni, string newPreset, List<string> added)
        {
            bool fresh = !File.Exists(At(Ini));
            var ini = Config();
            if (fresh)
            {
                added.Add(Path.Combine(Game.EngineDir, Ini));
                // this game's depth buffer isn't reversed, unlike ReShade's default
                string depth = shippedIni != null ? IniDoc.Load(shippedIni, Utf8).Get("GENERAL", "PreprocessorDefinitions") : null;
                ini.Set("GENERAL", "PreprocessorDefinitions", string.IsNullOrEmpty(depth)
                    ? "RESHADE_DEPTH_LINEARIZATION_FAR_PLANE=1000.0,RESHADE_DEPTH_INPUT_IS_UPSIDE_DOWN=0,RESHADE_DEPTH_INPUT_IS_REVERSED=0,RESHADE_DEPTH_INPUT_IS_LOGARITHMIC=0" : depth);
                ini.Set("INPUT", "KeyEffects", "45,0,0,0");     // Insert
                ini.Set("INPUT", "KeyOverlay", "36,0,0,0");     // Home
                ini.Set("OVERLAY", "TutorialProgress", "4");    // skip ReShade's first-start tour
            }
            SearchPaths(ini, "EffectSearchPaths", ShaderRoot, ShaderTypes);
            SearchPaths(ini, "TextureSearchPaths", TextureRoot, TextureTypes);
            ini.Save();
            if (newPreset == null && Preset == null)
            {
                newPreset = Presets().FirstOrDefault();
                if (newPreset == null && Shaders().Count > 0)
                {
                    newPreset = OwnPreset;
                    var doc = IniDoc.Load(At(newPreset), Utf8);
                    doc.Set("", "Techniques", HasShader(Effects[0].File) ? Effects[0].Name : "");
                    doc.Save();
                    added.Add(Path.Combine(Game.EngineDir, newPreset));
                }
            }
            SelectPreset(newPreset);
        }

        // adds each folder that has files for ReShade to the list, keeping what is in it
        void SearchPaths(IniDoc ini, string key, string root, string[] types)
        {
            if (!Directory.Exists(At(root))) return;
            var paths = (ini.Get("GENERAL", key) ?? "").Split(',').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
            if (paths.Any(p => p.TrimEnd('\\').EndsWith(root + @"\**", StringComparison.OrdinalIgnoreCase))) return;
            foreach (var folder in Trees.Files(At(root)).Where(f => types.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(Path.GetDirectoryName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                string p = @".\" + Trees.Relative(engine, folder);
                if (!paths.Any(x => string.Equals(x.TrimEnd('\\'), p, StringComparison.OrdinalIgnoreCase) || string.Equals(x.TrimEnd('\\'), folder, StringComparison.OrdinalIgnoreCase)))
                    paths.Add(p);
            }
            ini.Set("GENERAL", key, string.Join(",", paths.ToArray()));
        }

        IEnumerable<string> ReadRecord()
        {
            string record = Path.Combine(dir, Record);
            return File.Exists(record) ? File.ReadAllLines(record, Utf8).Where(l => l.Length > 0) : new string[0];
        }

        void SaveRecord(List<string> added)
        {
            var all = ReadRecord().Concat(added).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (all.Length == 0) return;
            Directory.CreateDirectory(Path.Combine(dir, Game.PatchDir));
            File.WriteAllLines(Path.Combine(dir, Record), all, Utf8);
        }

        /// <summary>Takes out what Add put in. A ReShade installed by hand stays.</summary>
        public void Remove()
        {
            string root = Path.GetFullPath(engine).TrimEnd('\\') + "\\", own = Path.Combine(Game.EngineDir, Dll);
            bool dll = false;
            foreach (var rel in ReadRecord().ToList())
            {
                string path = Path.GetFullPath(Path.Combine(dir, rel));
                if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                if (rel.Equals(own, StringComparison.OrdinalIgnoreCase))
                {
                    // the player may have put something else there since
                    dll = true;
                    if (IsReShade(At(Dll))) DeleteFile(At(Dll));
                    if (IsReShade(At(OffDll))) DeleteFile(At(OffDll));
                }
                else
                    DeleteFile(path);
                Trees.DeleteEmpty(Path.GetDirectoryName(path), engine);
            }
            if (dll)
                foreach (var log in new[] { "ReShade.log", "ReShade.log1" }) DeleteFile(At(log));
            DeleteFile(Path.Combine(dir, Record));
        }

        /// <summary>For the uninstaller: the launcher's files go, and the player's own ReShade is on again.</summary>
        public void Uninstall()
        {
            Remove();
            if (!Blocked) SetOn(true);
        }
    }
}
