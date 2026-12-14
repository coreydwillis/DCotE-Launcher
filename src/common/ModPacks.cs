// DCoTE-mods - mod packs: reading them, turning them on and off, and applying the enabled ones.
// Shared by dcotemod.exe and the DCoTE Launcher (C# 7.3 on .NET Framework 4: nothing newer here).
// Format: docs/mod-packs.md. MIT License - see LICENSE in the DCoTE-mods repository.
//
//   <game>\mods\                        the game reads <game>\mods\X instead of <game>\X through the
//                                       CreateFileA hook in CoCHD.asi, or sucklead's DCoTEHook, which uses the
//                                       same folder; it is also where Vortex installs this game's mods.
//                                       mods\Settings\<Name>.xml replaces a settings XML built into the exe.
//   <game>\mods\ModPacks\<id>\modpack.json   one pack (files\ next to it holds files that override the game's)
//   <game>\mods\ModPacks\modpacks.json       which packs are on, and their order (later packs win)
//   <game>\mods\.modpacks.txt           the files Apply wrote, so Clear removes only those
//   <game>\ModPacks\                    where packs were kept before; moved into mods\ModPacks when read
// Format 2 adds new scripts ("new": true), moved props ("levels"), changed text ("text"), pictures for textures
// inside the game's packed files ("textures") and changed collision ("collision"); a pack that uses none of them is
// still written as format 1, so older launchers read it. Format 3 adds new use points ("uses"); only a pack that has
// them is written as 3, so older tools refuse it rather than leave the use points out. Format 3 also adds changed
// tuning tables ("tables"), kept as the change (scale, add, your own points), never the game's numbers, and changed
// shader constants ("shaders": shader file -> register -> four numbers; a replaced shader is a file in files\).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace DCoTEMods.Packs
{
    public sealed class ModPackException : Exception
    {
        public ModPackException(string message) : base(message) { }
    }

    /// <summary>One change to a text file: replace, insert_after, insert_before or append.</summary>
    public sealed class TextEdit
    {
        public string Op = "replace";
        public string Find;
        public string Text = "";
        /// <summary>How many times Find must occur; 0 = at least once (all are changed).</summary>
        public int Count = 1;

        public static TextEdit FromJson(IDictionary<string, object> o)
        {
            var e = new TextEdit
            {
                Op = MiniJson.Str(o, "op", "replace"),
                Find = MiniJson.Text(o, "find"),
                Text = MiniJson.Text(o, "text") ?? MiniJson.Text(o, "replace") ?? "",
                Count = MiniJson.Int(o, "count", 1),
            };
            if (e.Op != "append" && string.IsNullOrEmpty(e.Find))
                throw new ModPackException("a script edit (" + e.Op + ") has no \"find\" text");
            if (e.Op != "replace" && e.Op != "insert_after" && e.Op != "insert_before" && e.Op != "append")
                throw new ModPackException("unknown script edit op '" + e.Op + "' (replace, insert_after, insert_before, append)");
            return e;
        }

        public Dictionary<string, object> ToJson()
        {
            var o = new Dictionary<string, object>();
            o["op"] = Op;
            if (Op != "append") o["find"] = Find;
            o["text"] = Text;
            if (Count != 1) o["count"] = (double)Count;
            return o;
        }

        /// <summary>Applies the edit; line endings in the file are kept. Throws if Find is not there Count times.</summary>
        public string Apply(string source)
        {
            bool crlf = source.Contains("\r\n");
            string s = source.Replace("\r\n", "\n");
            string text = (Text ?? "").Replace("\r\n", "\n");
            string result;
            if (Op == "append")
                result = s + (s.EndsWith("\n") || s.Length == 0 ? "" : "\n") + text;
            else
            {
                string find = Find.Replace("\r\n", "\n");
                int n = Occurrences(s, find);
                if (n == 0)
                    throw new ModPackException("text not found: " + Short(find));
                if (Count > 0 && n != Count)
                    throw new ModPackException("expected " + Count + " match(es), found " + n + ": " + Short(find));
                string with = Op == "replace" ? text : Op == "insert_after" ? find + text : text + find;
                result = s.Replace(find, with);
            }
            return crlf ? result.Replace("\n", "\r\n") : result;
        }

        static int Occurrences(string s, string find)
        {
            int n = 0;
            for (int i = s.IndexOf(find, StringComparison.Ordinal); i >= 0; i = s.IndexOf(find, i + find.Length, StringComparison.Ordinal))
                n++;
            return n;
        }

        static string Short(string s)
        {
            s = s.Replace("\n", " / ");
            return "\"" + (s.Length > 60 ? s.Substring(0, 57) + "..." : s) + "\"";
        }
    }

    /// <summary>Edits to one level script, by its path under the decompiled src (e.g. scripts/general/x.hfs).</summary>
    public sealed class ScriptPatch
    {
        public string File;
        /// <summary>A script the game doesn't have (made in the Mod Studio): its whole text is one append edit, and
        /// it goes into the bundle of the level whose scripts share its folder.</summary>
        public bool New;
        public List<TextEdit> Edits = new List<TextEdit>();
    }

    /// <summary>A texture inside one of the game's packed files (.pc.xbd, .pc.naf) replaced by a picture the pack
    /// carries: the player's dcotemod encodes it into their own copy of the file.</summary>
    public sealed class TextureReplace
    {
        /// <summary>The packed file, relative to the game folder (backslashes).</summary>
        public string File;
        public int Id;
        /// <summary>The picture (.png or .tga), relative to the pack's folder; an absolute path once loaded.</summary>
        public string Image;
    }

    /// <summary>A pack's change to a level's collision: which of the game's triangles go (their numbers in the game's
    /// order, as dcotemod level collision --obj lists them, from 0) and the triangles the pack adds. Never the game's
    /// own collision.</summary>
    public sealed class CollisionEdit
    {
        public List<int> Removed = new List<int>();
        /// <summary>Each: three corners (X, Y, Z in game units, centimetres, Z up: nine numbers), then the surface.</summary>
        public List<double[]> Added = new List<double[]>();
        public bool Empty { get { return Removed.Count == 0 && Added.Count == 0; } }
    }

    /// <summary>A use point a pack adds to a level: a spot the player can use, which runs a script.</summary>
    public sealed class UseAdd
    {
        /// <summary>Its name in the level (capital letters, digits and "_"), unique in the level.</summary>
        public string Name;
        /// <summary>Where it is: X, Y, Z in game units (centimetres, Z up).</summary>
        public double[] At;
        /// <summary>The script it runs, as the game names them (gamescripts\01_house\...\x.hfs).</summary>
        public string Script;

        public static bool GoodName(string n)
        {
            return !string.IsNullOrEmpty(n) && n.Length <= 64 && n.All(c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_');
        }

        public static bool GoodScript(string s)
        {
            if (string.IsNullOrEmpty(s) || !ModPack.SafeRelative(s) || !s.EndsWith(".hfs", StringComparison.OrdinalIgnoreCase)) return false;
            string r = s.Replace('/', '\\');
            return r.StartsWith("scripts\\", StringComparison.OrdinalIgnoreCase) || r.StartsWith("gamescripts\\", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>A pack's change to one of common.xbd's tuning tables (dcotemod table set): its outputs scaled and
    /// shifted, or replaced by a curve through the pack's own points. Never the game's numbers.</summary>
    public sealed class TableChange
    {
        /// <summary>Its number in common.xbd, its name (for people) and its size (to check it is the same table).</summary>
        public int Index, Count;
        public string Name = "";
        public double Scale = 1, Add;
        /// <summary>[input, output] pairs, or null for the game's curve.</summary>
        public List<double[]> Points;
    }

    /// <summary>Builds the level archives (Resources\Xbox\LEVEL.xbd, and what moved pieces and rooms need) with
    /// moved props and changed text. dcotemod.exe does it; the launcher runs dcotemod.exe instead.</summary>
    public interface ILevelBuilder
    {
        /// <summary>moves: level -> prop id -> [x, y, z, turn(, scale(, tilt, roll))] in game units and degrees,
        /// as dcotemod model moves --json gives them; text: line id -> text; textures: pictures to encode into packed
        /// files (applied first, so moved pieces and room parts keep them); collision: level -> its changed
        /// collision; uses: level -> the use points added to it. Writes the changed archives under
        /// outDir at their paths in the game folder and returns those paths, relative to outDir.</summary>
        IList<string> BuildLevels(IDictionary<string, IDictionary<string, double[]>> moves, IDictionary<int, string> text,
                                  IList<TextureReplace> textures, IDictionary<string, CollisionEdit> collision,
                                  IDictionary<string, IList<UseAdd>> uses, IList<TableChange> tables,
                                  IDictionary<string, IDictionary<int, double[]>> shaders,
                                  string outDir, Action<string> log);
    }

    /// <summary>One value in one of the game's settings XMLs (path below the root element; [n] picks the n-th of a name, from 1).</summary>
    public sealed class SettingEdit
    {
        public string Xml;
        public string Path;
        public string Value;
    }

    public sealed class ModPack
    {
        public const string FileName = "modpack.json";
        public const int Format = 3;
        /// <summary>The format modpacks.json (which packs are on) is written as: it has not changed since 2.</summary>
        public const int ListFormat = 2;

        public string Id, Name, Version, Author, Description, Folder;
        /// <summary>Credits: whose work the mod uses or builds on, written by the mod's author.</summary>
        public string Attribution = "";
        /// <summary>What the mod changes, one line each; made by the tool that exported it.</summary>
        public List<string> Changes = new List<string>();
        /// <summary>The tool that made the pack, e.g. "DCoTE Mod Studio 0.2.0", and when (yyyy-MM-dd).</summary>
        public string MadeWith = "", Updated = "";
        /// <summary>Changes that only take effect when a new game is started (scripts that run once per level, etc.).</summary>
        public bool NewGame;
        /// <summary>Whether AI was used to make the art in the mod (pictures, models, sounds, voices, writing): "yes",
        /// "no", or "" when the author did not say. The author states it; nothing checks it.</summary>
        public string AiArt = "";
        /// <summary>What the AI was used for, in the author's words (optional).</summary>
        public string AiNote = "";
        /// <summary>The pack's logo: a PNG or JPEG in the pack folder, relative to it ("logo.png"), or "". Read it
        /// with <see cref="LogoFile"/>, which checks it (see <see cref="PackLogo"/>).</summary>
        public string Logo = "";
        public List<string> Tags = new List<string>();
        public List<ScriptPatch> Scripts = new List<ScriptPatch>();
        public List<SettingEdit> Settings = new List<SettingEdit>();
        /// <summary>Moved props: level -> prop id -> [x, y, z, turn(, scale(, tilt, roll))] (dcotemod model move).</summary>
        public Dictionary<string, Dictionary<string, double[]>> Levels = new Dictionary<string, Dictionary<string, double[]>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Changed on-screen text: line id -> text (dcotemod text set).</summary>
        public Dictionary<int, string> Text = new Dictionary<int, string>();
        /// <summary>Pictures for textures inside packed files (dcotemod texture replace on a .pc.xbd or .pc.naf).</summary>
        public List<TextureReplace> Textures = new List<TextureReplace>();
        /// <summary>Level -> its changed collision (dcotemod level collision --import).</summary>
        public Dictionary<string, CollisionEdit> Collision = new Dictionary<string, CollisionEdit>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Level -> the use points the pack adds to it (dcotemod level uses --add).</summary>
        public Dictionary<string, List<UseAdd>> Uses = new Dictionary<string, List<UseAdd>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Changed tuning tables (dcotemod table set).</summary>
        public List<TableChange> Tables = new List<TableChange>();
        /// <summary>Changed built-in shader constants: shader file name (BlackNWhite.pso) -> register number -> x, y, z, w.</summary>
        public Dictionary<string, Dictionary<int, double[]>> Shaders = new Dictionary<string, Dictionary<int, double[]>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>"yes", "no" or "" from what an author or a pack file says (yes/no/true/false/1/0).</summary>
        public static string NormalizeAi(string value)
        {
            string v = (value ?? "").Trim().ToLowerInvariant();
            if (v == "yes" || v == "y" || v == "true" || v == "1") return "yes";
            if (v == "no" || v == "n" || v == "false" || v == "0") return "no";
            return "";
        }

        public string FilesDir { get { return System.IO.Path.Combine(Folder, "files"); } }

        /// <summary>The full path of the pack's logo when it passes every check of <see cref="PackLogo.Check"/>, else
        /// null (no logo, or a bad one: show the fallback icon). error says why a named logo was refused.</summary>
        public string LogoFile(out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(Logo)) return null;
            string full;
            error = PackLogo.Check(Folder, Logo, out full);
            return error == null ? full : null;
        }

        public static ModPack Load(string folder)
        {
            string file = System.IO.Path.Combine(folder, FileName);
            var o = MiniJson.Parse(File.ReadAllText(file, Encoding.UTF8)) as Dictionary<string, object>;
            if (o == null)
                throw new ModPackException(file + ": not a JSON object");
            int format = MiniJson.Int(o, "format", Format);
            if (format > Format)
                throw new ModPackException(file + ": made for a newer version (format " + format + ")");
            var p = new ModPack
            {
                Folder = System.IO.Path.GetFullPath(folder),
                Id = MiniJson.Str(o, "id", System.IO.Path.GetFileName(folder.TrimEnd('\\', '/'))),
                Version = MiniJson.Str(o, "version", "1.0"),
                Author = MiniJson.Str(o, "author", ""),
                Description = MiniJson.Text(o, "description") ?? "",
                NewGame = MiniJson.Bool(o, "new_game"),
                Attribution = MiniJson.Text(o, "attribution") ?? "",
                MadeWith = MiniJson.Str(o, "made_with", ""),
                Updated = MiniJson.Str(o, "updated", ""),
                AiArt = NormalizeAi(MiniJson.Str(o, "ai_art", "")),
                AiNote = MiniJson.Text(o, "ai_note") ?? "",
                Logo = MiniJson.Str(o, "logo", "").Replace('\\', '/'),
            };
            foreach (object c in MiniJson.List(o, "changes"))
                if (c != null) p.Changes.Add(c.ToString());
            p.Name = MiniJson.Str(o, "name", p.Id);
            foreach (object t in MiniJson.List(o, "tags"))
                if (t != null) p.Tags.Add(t.ToString());
            foreach (object so in MiniJson.List(o, "scripts"))
            {
                var d = so as Dictionary<string, object>;
                if (d == null) continue;
                var sp = new ScriptPatch { File = NormalizeScript(MiniJson.Str(d, "file", "")), New = MiniJson.Bool(d, "new") };
                if (sp.File.Length == 0)
                    throw new ModPackException(file + ": a script entry has no \"file\"");
                if (!SafeRelative(sp.File) || !sp.File.EndsWith(".hfs", StringComparison.OrdinalIgnoreCase))
                    throw new ModPackException(file + ": script \"" + sp.File + "\" is not a level script path (like 01_HOUSE/x.hfs)");
                foreach (object eo in MiniJson.List(d, "edits"))
                {
                    var ed = eo as Dictionary<string, object>;
                    if (ed != null)
                    {
                        try { sp.Edits.Add(TextEdit.FromJson(ed)); }
                        catch (ModPackException ex) { throw new ModPackException(file + ", " + sp.File + ": " + ex.Message); }
                    }
                }
                p.Scripts.Add(sp);
            }
            var levels = o.ContainsKey("levels") ? o["levels"] as Dictionary<string, object> : null;
            if (levels != null)
                foreach (var lv in levels)
                {
                    var props = lv.Value as Dictionary<string, object>;
                    if (props == null) continue;
                    if (!SafeName(lv.Key))
                        throw new ModPackException(file + ": \"" + lv.Key + "\" is not a level name");
                    var m = new Dictionary<string, double[]>(StringComparer.Ordinal);
                    foreach (var kv in props)
                    {
                        var a = kv.Value as List<object>;
                        if (a == null || a.Count < 4 || a.Count > 7 || a.Count == 6 || !a.All(v => v is double))
                            throw new ModPackException(file + ": " + lv.Key + " " + kv.Key + ": a move is 4, 5 or 7 numbers");
                        m[kv.Key] = a.Select(v => (double)v).ToArray();
                    }
                    if (m.Count > 0) p.Levels[lv.Key.ToUpperInvariant()] = m;
                }
            var text = o.ContainsKey("text") ? o["text"] as Dictionary<string, object> : null;
            if (text != null)
                foreach (var kv in text)
                {
                    int id;
                    if (!int.TryParse(kv.Key, out id) || kv.Value == null)
                        throw new ModPackException(file + ": text \"" + kv.Key + "\" is not a line id with its text");
                    p.Text[id] = kv.Value.ToString();
                }
            var col = o.ContainsKey("collision") ? o["collision"] as Dictionary<string, object> : null;
            if (col != null)
                foreach (var kv in col)
                {
                    var d = kv.Value as Dictionary<string, object>;
                    if (d == null) throw new ModPackException(file + ": collision " + kv.Key + " needs \"removed\" and \"added\"");
                    if (!SafeName(kv.Key)) throw new ModPackException(file + ": collision \"" + kv.Key + "\" is not a level name");
                    var e = new CollisionEdit();
                    foreach (object x in MiniJson.List(d, "removed"))
                    {
                        if (!(x is double) || (double)x < 0) throw new ModPackException(file + ": collision " + kv.Key + ": \"removed\" lists triangle numbers");
                        e.Removed.Add((int)(double)x);
                    }
                    foreach (object x in MiniJson.List(d, "added"))
                    {
                        var a = x as List<object>;
                        if (a == null || a.Count != 10 || !a.All(v => v is double))
                            throw new ModPackException(file + ": collision " + kv.Key + ": an added triangle is nine numbers (three corners) and a surface");
                        e.Added.Add(a.Select(v => (double)v).ToArray());
                    }
                    if (!e.Empty) p.Collision[kv.Key.ToUpperInvariant()] = e;
                }
            var uses = o.ContainsKey("uses") ? o["uses"] as Dictionary<string, object> : null;
            if (uses != null)
                foreach (var kv in uses)
                {
                    if (!SafeName(kv.Key)) throw new ModPackException(file + ": uses \"" + kv.Key + "\" is not a level name");
                    var l = new List<UseAdd>();
                    foreach (object x in (kv.Value as List<object>) ?? new List<object>())
                    {
                        var d = x as Dictionary<string, object>;
                        var at = d != null && d.ContainsKey("at") ? d["at"] as List<object> : null;
                        string name = d != null ? MiniJson.Str(d, "name", "") : "", script = d != null ? MiniJson.Str(d, "script", "").Replace('/', '\\') : "";
                        if (!UseAdd.GoodName(name) || at == null || at.Count != 3 || !at.All(v => v is double) || !UseAdd.GoodScript(script))
                            throw new ModPackException(file + ": uses " + kv.Key + ": a use point is a \"name\" (A-Z, 0-9, _), \"at\" (three numbers) and a \"script\" (scripts\\...\\x.hfs)");
                        if (l.Any(u => u.Name == name)) throw new ModPackException(file + ": uses " + kv.Key + ": " + name + " is there twice");
                        l.Add(new UseAdd { Name = name, At = at.Select(v => (double)v).ToArray(), Script = script });
                    }
                    if (l.Count > 0) p.Uses[kv.Key.ToUpperInvariant()] = l;
                }
            var tabs = o.ContainsKey("tables") ? o["tables"] as Dictionary<string, object> : null;
            if (tabs != null)
                foreach (var kv in tabs)
                {
                    int ti;
                    var d = kv.Value as Dictionary<string, object>;
                    if (!int.TryParse(kv.Key, out ti) || ti < 0 || d == null)
                        throw new ModPackException(file + ": tables \"" + kv.Key + "\" is not a table number with its change");
                    var tc = new TableChange { Index = ti, Count = MiniJson.Int(d, "count", 0), Name = MiniJson.Str(d, "name", "") };
                    if (d.ContainsKey("scale")) { if (!(d["scale"] is double)) throw new ModPackException(file + ": tables " + kv.Key + ": \"scale\" is a number"); tc.Scale = (double)d["scale"]; }
                    if (d.ContainsKey("add")) { if (!(d["add"] is double)) throw new ModPackException(file + ": tables " + kv.Key + ": \"add\" is a number"); tc.Add = (double)d["add"]; }
                    if (d.ContainsKey("points"))
                    {
                        tc.Points = new List<double[]>();
                        foreach (object x in MiniJson.List(d, "points"))
                        {
                            var a = x as List<object>;
                            if (a == null || a.Count != 2 || !a.All(v => v is double))
                                throw new ModPackException(file + ": tables " + kv.Key + ": a point is [input, output]");
                            tc.Points.Add(new[] { (double)a[0], (double)a[1] });
                        }
                        if (tc.Points.Count == 0) tc.Points = null;
                    }
                    p.Tables.Add(tc);
                }
            var shs = o.ContainsKey("shaders") ? o["shaders"] as Dictionary<string, object> : null;
            if (shs != null)
                foreach (var kv in shs)
                {
                    var d = kv.Value as Dictionary<string, object>;
                    string ext = System.IO.Path.GetExtension(kv.Key).ToLowerInvariant();
                    if (d == null || !(ext == ".vso" || ext == ".pso") || !SafeName(System.IO.Path.GetFileNameWithoutExtension(kv.Key)))
                        throw new ModPackException(file + ": shaders \"" + kv.Key + "\" is not a shader file name with its constants");
                    var m = new Dictionary<int, double[]>();
                    foreach (var c in d)
                    {
                        int reg;
                        var a = c.Value as List<object>;
                        if (!c.Key.StartsWith("c") || !int.TryParse(c.Key.Substring(1), out reg) || reg < 0 || a == null || a.Count != 4 || !a.All(v => v is double))
                            throw new ModPackException(file + ": shaders " + kv.Key + ": a constant is \"cN\": [x, y, z, w]");
                        m[reg] = a.Select(v => (double)v).ToArray();
                    }
                    if (m.Count > 0) p.Shaders[kv.Key] = m;
                }
            foreach (object to in MiniJson.List(o, "textures"))
            {
                var d = to as Dictionary<string, object>;
                if (d == null) continue;
                string tf = MiniJson.Str(d, "file", "").Replace('/', '\\').Trim('\\');
                string img = MiniJson.Str(d, "image", "").Replace('/', '\\').Trim('\\');
                int tid = MiniJson.Int(d, "id", -1);
                if (tf.Length == 0 || img.Length == 0 || tid < 0 || !SafeRelative(img) || !SafeRelative(tf))
                    throw new ModPackException(file + ": a texture entry needs \"file\", \"id\" and \"image\" (a picture in the pack)");
                p.Textures.Add(new TextureReplace { File = tf, Id = tid, Image = System.IO.Path.Combine(p.Folder, img) });
            }
            foreach (object xo in MiniJson.List(o, "settings"))
            {
                var d = xo as Dictionary<string, object>;
                if (d == null) continue;
                string xml = SettingsXml.Normalize(MiniJson.Str(d, "xml", "settings"));
                if (SettingsXml.Find(xml) == null)
                    throw new ModPackException(file + ": unknown settings XML '" + xml + "' (see 'dcotemod xml list')");
                var values = d.ContainsKey("values") ? d["values"] as Dictionary<string, object> : null;
                if (values != null)
                {
                    foreach (var kv in values)
                        p.Settings.Add(new SettingEdit { Xml = xml, Path = kv.Key, Value = MiniJson.Str(values, kv.Key, "") });
                }
                else
                    p.Settings.Add(new SettingEdit { Xml = xml, Path = MiniJson.Str(d, "path", ""), Value = MiniJson.Str(d, "value", "") });
            }
            return p;
        }

        public void Save()
        {
            var o = new Dictionary<string, object>();
            o["format"] = (double)(HasUses || HasTables || HasShaders ? 3 : HasLevels || HasText || HasTextures || HasCollision || Scripts.Any(x => x.New) ? 2 : 1);
            o["id"] = Id;
            o["name"] = Name;
            o["version"] = Version;
            o["author"] = Author ?? "";
            o["description"] = Description ?? "";
            if (!string.IsNullOrEmpty(Attribution)) o["attribution"] = Attribution;
            if (Changes.Count > 0) o["changes"] = Changes.Cast<object>().ToList();
            if (!string.IsNullOrEmpty(MadeWith)) o["made_with"] = MadeWith;
            if (!string.IsNullOrEmpty(Updated)) o["updated"] = Updated;
            o["new_game"] = NewGame;
            if (!string.IsNullOrEmpty(AiArt)) o["ai_art"] = AiArt;
            if (!string.IsNullOrEmpty(AiNote)) o["ai_note"] = AiNote;
            if (!string.IsNullOrEmpty(Logo)) o["logo"] = Logo.Replace('\\', '/');
            o["tags"] = Tags.Cast<object>().ToList();
            var scripts = new List<object>();
            foreach (var s in Scripts)
            {
                var so = new Dictionary<string, object>();
                so["file"] = s.File;
                if (s.New) so["new"] = true;
                so["edits"] = s.Edits.Select(e => (object)e.ToJson()).ToList();
                scripts.Add(so);
            }
            if (scripts.Count > 0) o["scripts"] = scripts;
            var settings = new List<object>();
            foreach (var g in Settings.GroupBy(e => e.Xml))
            {
                var so = new Dictionary<string, object>();
                so["xml"] = g.Key;
                var values = new Dictionary<string, object>();
                foreach (var e in g) values[e.Path] = e.Value;
                so["values"] = values;
                settings.Add(so);
            }
            if (settings.Count > 0) o["settings"] = settings;
            if (HasLevels)
            {
                var lv = new Dictionary<string, object>();
                foreach (var l in Levels.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                {
                    var m = new Dictionary<string, object>();
                    foreach (var kv in l.Value.OrderBy(k => k.Key, StringComparer.Ordinal))
                        m[kv.Key] = kv.Value.Select(v => (object)v).ToList();
                    lv[l.Key] = m;
                }
                o["levels"] = lv;
            }
            if (HasCollision)
            {
                var c = new Dictionary<string, object>();
                foreach (var kv in Collision.OrderBy(k => k.Key, StringComparer.Ordinal))
                    c[kv.Key] = new Dictionary<string, object>
                    {
                        { "removed", kv.Value.Removed.Select(i => (object)(double)i).ToList() },
                        { "added", kv.Value.Added.Select(a => (object)a.Select(v => (object)v).ToList()).ToList() },
                    };
                o["collision"] = c;
            }
            if (HasShaders)
            {
                var sh = new Dictionary<string, object>();
                foreach (var kv in Shaders.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
                {
                    var c = new Dictionary<string, object>();
                    foreach (var r in kv.Value.OrderBy(x => x.Key)) c["c" + r.Key] = r.Value.Select(v => (object)v).ToList();
                    sh[kv.Key] = c;
                }
                o["shaders"] = sh;
            }
            if (HasTables)
            {
                var tb = new Dictionary<string, object>();
                foreach (var t in Tables.OrderBy(x => x.Index))
                {
                    var to = new Dictionary<string, object> { { "name", t.Name }, { "count", (double)t.Count } };
                    if (t.Scale != 1) to["scale"] = t.Scale;
                    if (t.Add != 0) to["add"] = t.Add;
                    if (t.Points != null) to["points"] = t.Points.Select(a => (object)new List<object> { a[0], a[1] }).ToList();
                    tb[t.Index.ToString()] = to;
                }
                o["tables"] = tb;
            }
            if (HasUses)
            {
                var u = new Dictionary<string, object>();
                foreach (var kv in Uses.OrderBy(k => k.Key, StringComparer.Ordinal))
                    u[kv.Key] = kv.Value.Select(a => (object)new Dictionary<string, object>
                    {
                        { "name", a.Name },
                        { "at", a.At.Select(v => (object)v).ToList() },
                        { "script", a.Script },
                    }).ToList();
                o["uses"] = u;
            }
            if (HasTextures)
                o["textures"] = Textures.Select(t => (object)new Dictionary<string, object>
                {
                    { "file", t.File.Replace('\\', '/') },
                    { "id", (double)t.Id },
                    { "image", (System.IO.Path.IsPathRooted(t.Image) ? Paths.Relative(Folder, t.Image) : t.Image).Replace('\\', '/') },
                }).ToList();
            if (HasText)
            {
                var t = new Dictionary<string, object>();
                foreach (var kv in Text.OrderBy(k => k.Key)) t[kv.Key.ToString()] = kv.Value;
                o["text"] = t;
            }
            Directory.CreateDirectory(Folder);
            File.WriteAllText(System.IO.Path.Combine(Folder, FileName), MiniJson.Write(o), new UTF8Encoding(false));
        }

        /// <summary>Files under files\, relative to it (backslashes).</summary>
        public List<string> OverrideFiles()
        {
            var list = new List<string>();
            if (Directory.Exists(FilesDir))
                AddFiles(FilesDir, list);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        // the files under a folder of the pack, leaving out links (a file or a folder that is a link): one could point
        // out of the pack and put any file of the PC into the mods folder
        void AddFiles(string dir, List<string> list)
        {
            foreach (string f in Directory.GetFiles(dir))
                if ((File.GetAttributes(f) & FileAttributes.ReparsePoint) == 0)
                    list.Add(Paths.Relative(FilesDir, f));
            foreach (string d in Directory.GetDirectories(dir))
                if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0)
                    AddFiles(d, list);
        }

        public bool HasScripts { get { return Scripts.Count > 0; } }
        public bool HasLevels { get { return Levels.Count > 0; } }
        public bool HasText { get { return Text.Count > 0; } }
        public bool HasTextures { get { return Textures.Count > 0; } }
        public bool HasCollision { get { return Collision.Count > 0; } }
        public bool HasUses { get { return Uses.Count > 0; } }
        public bool HasTables { get { return Tables.Count > 0; } }
        public bool HasShaders { get { return Shaders.Count > 0; } }

        public static bool IsShaderFile(string rel)
        {
            const string folder = @"Resources\PC\SHADERS\";
            if (!rel.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) return false;
            string name = rel.Substring(folder.Length);
            if (name.IndexOfAny(new[] { '\\', '/' }) >= 0) return false;
            string ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
            return (ext == ".pso" || ext == ".vso") && SafeName(System.IO.Path.GetFileNameWithoutExtension(name));
        }

        /// <summary>A selectable graphics profile uses the normal mod pack format and carries only shader changes.</summary>
        public bool IsShaderOnly
        {
            get
            {
                if (HasScripts || HasLevels || HasText || HasTextures || HasCollision || HasUses || HasTables || Settings.Count > 0)
                    return false;
                var files = OverrideFiles();
                return (HasShaders || files.Count > 0) && files.All(IsShaderFile);
            }
        }
        /// <summary>Applying it needs dcotemod.exe: it edits or adds scripts, moves props, changes text or collision, adds
        /// use points, tuning tables or shader constants, or replaces textures inside packed files.</summary>
        public bool NeedsTool { get { return HasScripts || HasLevels || HasText || HasTextures || HasCollision || HasUses || HasTables || HasShaders; } }

        public static string NormalizeScript(string rel)
        {
            rel = rel.Replace('\\', '/').TrimStart('/');
            if (rel.StartsWith("src/", StringComparison.OrdinalIgnoreCase)) rel = rel.Substring(4);
            return rel;
        }

        /// <summary>Whether a path a pack names stays inside the folder it is used in: relative, with no ".." part, no
        /// drive and no stream (":"). A pack is someone else's file: what it names becomes a path we write to.</summary>
        public static bool SafeRelative(string rel)
        {
            if (string.IsNullOrWhiteSpace(rel) || rel.IndexOf(':') >= 0 || rel.IndexOf('\0') >= 0) return false;
            string r = rel.Replace('/', '\\');
            if (r.StartsWith("\\") || System.IO.Path.IsPathRooted(r)) return false;
            // a part ending in "." or " " is refused too: Windows drops those when it opens the path, so "Engine \x" or
            // "x.exe." would get past the checks below and land as Engine\x or x.exe
            return !r.Split('\\').Any(part => part == ".." || part.Trim().Trim('.').Length == 0 && part.Length > 0 ||
                                              part.EndsWith(".") || part.EndsWith(" "));
        }

        static readonly string[] CodeExtensions = { ".exe", ".dll", ".asi", ".com", ".scr", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe",
            ".js", ".jse", ".wsf", ".wsh", ".msi", ".msp", ".sys", ".drv", ".ocx", ".cpl", ".lnk", ".url", ".reg", ".hta", ".jar", ".pif",
            ".psd1", ".ps1xml", ".inf", ".chm", ".msc", ".scf", ".ax", ".xll", ".application", ".appref-ms", ".settingcontent-ms" };

        /// <summary>Whether a file in a pack's files\ may go in the mods folder: game data only. Programs, and anything
        /// in Engine\ (where the game and the hook that reads the mods folder live), would run when the game starts.</summary>
        public static bool DataFile(string rel)
        {
            string r = rel.Replace('/', '\\');
            if (!SafeRelative(r) || r.StartsWith("Engine\\", StringComparison.OrdinalIgnoreCase) || r.StartsWith(".")) return false;   // ".": the lists dcotemod keeps (what to reset)
            string ext = System.IO.Path.GetExtension(r);
            return !CodeExtensions.Any(e => string.Equals(e, ext, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Whether a level name a pack uses is one: letters, digits, "_" and "-" only.</summary>
        public static bool SafeName(string name)
        {
            return !string.IsNullOrEmpty(name) && name.Length <= 64 && name.All(c => char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-');
        }

        /// <summary>A folder-safe id from a name: lower case letters, digits and dashes.</summary>
        public static string MakeId(string name)
        {
            var b = new StringBuilder();
            foreach (char c in (name ?? "").ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) b.Append(c);
                else if (b.Length > 0 && b[b.Length - 1] != '-') b.Append('-');
            }
            string id = b.ToString().Trim('-');
            return id.Length == 0 ? "my-mod" : id;
        }
    }

    /// <summary>A mod pack's logo: shown by the Mod Studio and the launcher, so it is checked before it is read. A
    /// pack is someone else's file. The rules (docs/mod-packs.md): a PNG or JPEG, known by its first bytes and not
    /// only its name; at most 512 KB; from 64 x 64 to 512 x 512 pixels; square or near square (the long side at
    /// most 1.25 times the short one); a path inside the pack folder, with no "..", no drive and no link out of it.
    /// The size is read from the file's header, so a picture is never decoded before its size is known; whoever
    /// decodes it still treats a failure as "no logo" and checks the decoded size matches.</summary>
    public static class PackLogo
    {
        public const long MaxBytes = 512 * 1024;
        public const int MinSide = 64, MaxSide = 512;
        public const double MaxAspect = 1.25;

        /// <summary>Checks the logo a pack names. Returns null when it is good (full is then its path), else why not.</summary>
        public static string Check(string packFolder, string rel, out string full)
        {
            full = null;
            if (string.IsNullOrEmpty(rel) || !ModPack.SafeRelative(rel))
                return "the logo must be a file in the pack folder (no \"..\", no drive)";
            string ext = System.IO.Path.GetExtension(rel).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
                return "the logo must be a .png, .jpg or .jpeg file";
            string root, path;
            try
            {
                root = System.IO.Path.GetFullPath(packFolder).TrimEnd('\\', '/');
                path = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, rel.Replace('/', System.IO.Path.DirectorySeparatorChar)));
            }
            catch (Exception ex) { return "bad logo path: " + ex.Message; }
            if (!path.StartsWith(root + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal))
                return "the logo must be a file in the pack folder";
            // no link anywhere from the pack folder down: a link could point out of the pack
            for (string p = path; p.Length > root.Length; p = System.IO.Path.GetDirectoryName(p))
            {
                if (!File.Exists(p) && !Directory.Exists(p))
                    return "the logo file is missing: " + rel;
                if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                    return "the logo must not be a link or be in a linked folder";
            }
            if (!File.Exists(path))
                return "the logo file is missing: " + rel;
            string why = CheckFile(path);
            if (why != null) return why;
            full = path;
            return null;
        }

        /// <summary>Checks a picture file's size, kind and pixel size (the Mod Studio's export checks the author's
        /// picture with it before copying it into a pack). Null when it is good, else why not.</summary>
        public static string CheckFile(string path)
        {
            int w, h;
            string kind;
            return CheckFile(path, out kind, out w, out h);
        }

        /// <summary>As CheckFile, giving its kind ("png" or "jpeg") and the size its header says.</summary>
        public static string CheckFile(string path, out string kind, out int width, out int height)
        {
            kind = null; width = height = 0;
            byte[] data;
            try
            {
                var fi = new FileInfo(path);
                if (!fi.Exists) return "the logo file is missing";
                if (fi.Length > MaxBytes) return "the logo is " + (fi.Length / 1024) + " KB; at most " + (MaxBytes / 1024) + " KB";
                if (fi.Length < 24) return "the logo is not a PNG or JPEG picture";
                data = File.ReadAllBytes(path);
            }
            catch (Exception ex) { return "could not read the logo: " + ex.Message; }
            return CheckBytes(data, out kind, out width, out height);
        }

        /// <summary>Checks a picture's bytes: kind by its first bytes, size from its header.</summary>
        public static string CheckBytes(byte[] data, out string kind, out int width, out int height)
        {
            kind = null; width = height = 0;
            if (data == null || data.Length < 24) return "the logo is not a PNG or JPEG picture";
            if (data.LongLength > MaxBytes) return "the logo is larger than " + (MaxBytes / 1024) + " KB";
            if (!PngSize(data, out width, out height) && !JpegSize(data, out width, out height))
                return IsPng(data) || IsJpeg(data) ? "the logo's header can't be read" : "the logo is not a PNG or JPEG picture";
            kind = IsPng(data) ? "png" : "jpeg";
            if (width < MinSide || height < MinSide) return "the logo is " + width + " x " + height + "; at least " + MinSide + " x " + MinSide;
            if (width > MaxSide || height > MaxSide) return "the logo is " + width + " x " + height + "; at most " + MaxSide + " x " + MaxSide;
            if (Math.Max(width, height) > MaxAspect * Math.Min(width, height)) return "the logo is " + width + " x " + height + "; it must be square or near square";
            return null;
        }

        static readonly byte[] PngMagic = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        public static bool IsPng(byte[] d) { return d.Length >= 8 && PngMagic.Select((b, i) => d[i] == b).All(x => x); }
        public static bool IsJpeg(byte[] d) { return d.Length >= 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF; }

        /// <summary>A PNG's size, from its first chunk, which must be IHDR.</summary>
        static bool PngSize(byte[] d, out int w, out int h)
        {
            w = h = 0;
            if (!IsPng(d) || d.Length < 24 || d[12] != 'I' || d[13] != 'H' || d[14] != 'D' || d[15] != 'R') return false;
            long lw = (long)d[16] << 24 | (long)d[17] << 16 | (long)d[18] << 8 | d[19];
            long lh = (long)d[20] << 24 | (long)d[21] << 16 | (long)d[22] << 8 | d[23];
            if (lw <= 0 || lh <= 0 || lw > int.MaxValue || lh > int.MaxValue) return false;
            w = (int)lw; h = (int)lh;
            return true;
        }

        /// <summary>A JPEG's size, from its first start-of-frame segment.</summary>
        static bool JpegSize(byte[] d, out int w, out int h)
        {
            w = h = 0;
            if (!IsJpeg(d)) return false;
            int i = 2;
            while (i + 4 <= d.Length)
            {
                if (d[i] != 0xFF) return false;
                byte m = d[i + 1];
                if (m == 0xFF) { i++; continue; }   // fill byte
                if (m == 0xD8 || m == 0x01 || (m >= 0xD0 && m <= 0xD7)) { i += 2; continue; }   // no length
                if (m == 0xD9 || m == 0xDA) return false;   // end, or the picture data before any frame
                int len = d[i + 2] << 8 | d[i + 3];
                if (len < 2) return false;
                bool sof = m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC;
                if (sof)
                {
                    if (i + 9 > d.Length) return false;
                    h = d[i + 5] << 8 | d[i + 6];
                    w = d[i + 7] << 8 | d[i + 8];
                    return w > 0 && h > 0;
                }
                i += 2 + len;
            }
            return false;
        }
    }

    /// <summary>Builds level script bundles from edited sources. dcotemod.exe has the script compiler;
    /// the launcher, which has none, runs dcotemod.exe instead.</summary>
    public interface IScriptBuilder
    {
        /// <summary>The decompiled source of a script (path under src, forward slashes) in each script tree
        /// that has it: tree name ("" for the shared tree, else a bundle with its own tree) -> text.</summary>
        IDictionary<string, string> Sources(string script);

        /// <summary>Compiles the changed sources (tree -> script -> text) and writes every bundle that holds
        /// one of them to outDir as &lt;bundle&gt;.bat. Returns the bundle files written.</summary>
        IList<string> Build(IDictionary<string, IDictionary<string, string>> changed, string outDir, Action<string> log);
    }

    public sealed class ApplyResult
    {
        public readonly List<string> Applied = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Errors = new List<string>();
        public int Files;
        public bool NewGame;
    }

    /// <summary>The ModPacks folder of one game install.</summary>
    public sealed class ModLibrary
    {
        /// <summary>Inside the mods folder, which other tools (Vortex, DCoTEHook) use too.</summary>
        public const string PacksFolder = @"mods\ModPacks";
        /// <summary>Where packs were kept before; moved into PacksFolder by Reload.</summary>
        public const string OldPacksFolder = "ModPacks";
        public const string StateFile = "modpacks.json";
        public const string OverlayFolder = "mods";
        public const string Manifest = ".modpacks.txt";

        public readonly string Game;
        public readonly List<ModPack> Packs = new List<ModPack>();
        /// <summary>Folders that hold a modpack.json that could not be read: folder -> error.</summary>
        public readonly Dictionary<string, string> Broken = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Enabled = new List<string>();
        /// <summary>dcotemod.exe, as last recorded by dcotemod itself (the launcher uses it for script packs).</summary>
        public string Tool;

        public ModLibrary(string game)
        {
            Game = Path.GetFullPath(game);
            Reload();
        }

        public string Root { get { return Path.Combine(Game, PacksFolder.Replace('\\', Path.DirectorySeparatorChar)); } }

        /// <summary>The id of the pack in a .zip (its modpack.json is at the top of the zip or in one folder), and
        /// whether a pack with that id is here already. Throws when the zip holds no readable pack.</summary>
        public string ZipPackId(string zip, out bool exists)
        {
            string tmp = Unzip(zip);
            try
            {
                string id = IdOf(ModPack.Load(tmp), zip);
                exists = Get(id) != null || Directory.Exists(Path.Combine(Root, id));
                return id;
            }
            finally { Directory.Delete(tmp, true); }
        }

        /// <summary>Adds the pack in a .zip to the packs folder (replacing one with the same id) and reloads. It is
        /// left off. Returns its id.</summary>
        public string ImportZip(string zip)
        {
            string tmp = Unzip(zip);
            try
            {
                string id = IdOf(ModPack.Load(tmp), zip);
                string dest = Path.Combine(Root, id);
                if (Directory.Exists(dest)) Directory.Delete(dest, true);
                Directory.CreateDirectory(Root);
                Directory.Move(tmp, dest);
                Reload();
                return id;
            }
            finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
        }

        // a pack's id, or for one whose modpack.json names none, the zip's name (not the temporary folder's)
        static string IdOf(ModPack p, string zip)
        {
            return ModPack.MakeId(p.Id.StartsWith(".import-") || p.Id.StartsWith("import-") ? Path.GetFileNameWithoutExtension(zip) : p.Id);
        }

        public const int MaxZipFiles = 50000;
        public const long MaxZipBytes = 8L << 30;

        // a small zip can unpack to far more than the drive holds: look at the sizes before writing anything
        static void CheckZipSize(ZipArchive z, string zip, string folder)
        {
            string name = Path.GetFileName(zip);
            if (z.Entries.Count > MaxZipFiles)
                throw new ModPackException(name + " has " + z.Entries.Count + " files. A mod pack can have " + MaxZipFiles + ".");
            decimal total = z.Entries.Sum(e => (decimal)e.Length);
            if (total > MaxZipBytes)
                throw new ModPackException(name + " unpacks to " + (total / (1 << 30)).ToString("0.#") + " GB. A mod pack can have " + (MaxZipBytes >> 30) + " GB.");
            long free;
            try
            {
                string full = Path.GetFullPath(folder);
                free = new DriveInfo(Path.DirectorySeparatorChar == '/' ? full : Path.GetPathRoot(full)).AvailableFreeSpace;
            }
            catch (ArgumentException) { return; }   // a network path
            catch (IOException) { return; }
            if (total + (256L << 20) > free)
                throw new ModPackException(name + " needs " + (total / (1 << 20)).ToString("0") + " MB, and the drive does not have enough free space.");
        }

        /// <summary>A zip's pack unpacked into a temporary folder (checked as for import); the caller deletes it.</summary>
        public string UnzipToTemp(string zip) => Unzip(zip);

        // the pack's folder from a zip, unpacked into a temporary folder in the packs folder: entries outside it are
        // refused (no "..", no rooted paths), and the folder that holds modpack.json becomes the pack
        string Unzip(string zip)
        {
            string tmp = Path.Combine(Root, ".import-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tmp);
            try
            {
                using (var z = ZipFile.OpenRead(zip))
                {
                    var json = z.Entries.Where(e => string.Equals(e.Name, ModPack.FileName, StringComparison.OrdinalIgnoreCase))
                                        .OrderBy(e => e.FullName.Count(c => c == '/' || c == '\\')).FirstOrDefault();
                    if (json == null) throw new ModPackException(Path.GetFileName(zip) + " has no " + ModPack.FileName + ": it is not a mod pack");
                    string prefix = json.FullName.Substring(0, json.FullName.Length - json.Name.Length);
                    CheckZipSize(z, zip, tmp);
                    string full = Path.GetFullPath(tmp) + Path.DirectorySeparatorChar;
                    foreach (var e in z.Entries)
                    {
                        if (!e.FullName.StartsWith(prefix, StringComparison.Ordinal) || e.FullName.EndsWith("/") || e.FullName.EndsWith("\\"))
                            continue;
                        // this system's separator, also in the check below: elsewhere than on Windows, a \ would be part of a name
                        string rel = e.FullName.Substring(prefix.Length).Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                        string dest = Path.GetFullPath(Path.Combine(tmp, rel));
                        if (Path.IsPathRooted(rel) || !dest.StartsWith(full, StringComparison.Ordinal))
                            throw new ModPackException(Path.GetFileName(zip) + ": " + e.FullName + " points outside the pack");
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        using (var from = e.Open())
                        using (var to = File.Create(dest))
                        {
                            // no more than the size the zip gives, which is what CheckZipSize looked at
                            var buffer = new byte[81920];
                            long left = e.Length;
                            int n;
                            while ((n = from.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                if ((left -= n) < 0) throw new ModPackException(Path.GetFileName(zip) + ": " + e.FullName + " is larger than the zip says");
                                to.Write(buffer, 0, n);
                            }
                        }
                    }
                }
                return tmp;
            }
            catch (InvalidDataException ex)
            {
                Directory.Delete(tmp, true);
                throw new ModPackException(Path.GetFileName(zip) + " is not a readable zip: " + ex.Message);
            }
            catch
            {
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                throw;
            }
        }
        public string Overlay { get { return Path.Combine(Game, OverlayFolder); } }
        public string CacheDir { get { return Path.Combine(Root, ".cache"); } }

        public ModPack Get(string id)
        {
            return Packs.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        public bool IsEnabled(string id)
        {
            return Enabled.Any(e => string.Equals(e, id, StringComparison.OrdinalIgnoreCase));
        }

        public void Reload()
        {
            Packs.Clear();
            Broken.Clear();
            Enabled.Clear();
            MoveOldPacks();
            var order = new List<string>();
            string state = Path.Combine(Root, StateFile);
            if (File.Exists(state))
            {
                try
                {
                    var o = MiniJson.Parse(File.ReadAllText(state, Encoding.UTF8)) as Dictionary<string, object>;
                    foreach (object e in MiniJson.List(o, "enabled")) if (e != null) Enabled.Add(e.ToString());
                    foreach (object e in MiniJson.List(o, "order")) if (e != null) order.Add(e.ToString());
                    Tool = MiniJson.Str(o, "tool");
                }
                catch (FormatException) { /* a broken state file: start with nothing enabled */ }
            }
            if (!Directory.Exists(Root))
                return;
            var found = new List<ModPack>();
            foreach (string dir in Directory.GetDirectories(Root))
            {
                if (Path.GetFileName(dir).StartsWith(".") || !File.Exists(Path.Combine(dir, ModPack.FileName)))
                    continue;
                try { found.Add(ModPack.Load(dir)); }
                catch (Exception ex) { Broken[dir] = ex.Message; }
            }
            // known order first, then new packs by name
            Func<ModPack, int> rank = p =>
            {
                int i = order.FindIndex(x => string.Equals(x, p.Id, StringComparison.OrdinalIgnoreCase));
                return i < 0 ? int.MaxValue : i;
            };
            Packs.AddRange(found.OrderBy(rank).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase));
            Enabled.RemoveAll(e => Get(e) == null);
        }

        /// <summary>Moves packs (and the on/off state) from the old ModPacks folder into mods\ModPacks. When a pack
        /// id is in both, the newer copy is kept. The old folder is removed once it is empty.</summary>
        private void MoveOldPacks()
        {
            string old = Path.Combine(Game, OldPacksFolder);
            if (!Directory.Exists(old))
                return;
            try
            {
                Directory.CreateDirectory(Root);
                foreach (string entry in Directory.GetFileSystemEntries(old))
                {
                    string dest = Path.Combine(Root, Path.GetFileName(entry));
                    bool isDir = Directory.Exists(entry);
                    // in both places (an older tool wrote to the old folder after the move): the newer copy wins
                    if (isDir ? Directory.Exists(dest) : File.Exists(dest))
                    {
                        if (Stamp(entry) <= Stamp(dest))
                        {
                            if (isDir) Directory.Delete(entry, true); else File.Delete(entry);
                            continue;
                        }
                        if (isDir) Directory.Delete(dest, true); else File.Delete(dest);
                    }
                    if (isDir) Directory.Move(entry, dest); else File.Move(entry, dest);
                }
                if (!Directory.EnumerateFileSystemEntries(old).Any())
                    Directory.Delete(old);
            }
            catch (IOException) { /* in use or not allowed: read them next time */ }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>When a pack (its modpack.json) or a file was last changed.</summary>
        private static DateTime Stamp(string path)
        {
            if (File.Exists(path)) return File.GetLastWriteTimeUtc(path);
            string json = Path.Combine(path, ModPack.FileName);
            return File.Exists(json) ? File.GetLastWriteTimeUtc(json) : Directory.GetLastWriteTimeUtc(path);
        }

        public void Save()
        {
            Directory.CreateDirectory(Root);
            var o = new Dictionary<string, object>();
            o["format"] = (double)ModPack.ListFormat;
            o["enabled"] = Packs.Where(p => IsEnabled(p.Id)).Select(p => (object)p.Id).ToList();
            o["order"] = Packs.Select(p => (object)p.Id).ToList();
            if (!string.IsNullOrEmpty(Tool)) o["tool"] = Tool;
            File.WriteAllText(Path.Combine(Root, StateFile), MiniJson.Write(o), new UTF8Encoding(false));
        }

        public void SetEnabled(string id, bool on)
        {
            var p = Get(id);
            if (p == null)
                throw new ModPackException("no mod pack '" + id + "' in " + Root);
            Enabled.RemoveAll(e => string.Equals(e, id, StringComparison.OrdinalIgnoreCase));
            if (on) Enabled.Add(p.Id);
        }

        /// <summary>Moves a pack up (-1) or down (+1) in the load order; later packs win.</summary>
        public void Move(string id, int by)
        {
            int i = Packs.FindIndex(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return;
            int j = Math.Max(0, Math.Min(Packs.Count - 1, i + by));
            var p0 = Packs[i];
            Packs.RemoveAt(i);
            Packs.Insert(j, p0);
        }

        public List<ModPack> EnabledPacks()
        {
            return Packs.Where(p => IsEnabled(p.Id)).ToList();
        }

        // ---- applying -------------------------------------------------------------------------

        /// <summary>Removes the files the last Apply wrote to the mods folder (and nothing else).</summary>
        public int Clear()
        {
            string manifest = Path.Combine(Overlay, Manifest);
            if (!File.Exists(manifest))
                return 0;
            int n = 0;
            var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadAllLines(manifest))
            {
                string rel = line.Trim();
                if (rel.Length == 0 || !ModPack.SafeRelative(rel)) continue;
                string f = Path.Combine(Overlay, rel);
                if (File.Exists(f)) { File.Delete(f); n++; }
                for (string d = Path.GetDirectoryName(f); d != null && d.Length > Overlay.Length; d = Path.GetDirectoryName(d))
                    dirs.Add(d);
            }
            foreach (string d in dirs.OrderByDescending(x => x.Length))
                if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any())
                    Directory.Delete(d);
            File.Delete(manifest);
            if (Directory.Exists(Overlay) && !Directory.EnumerateFileSystemEntries(Overlay).Any())
                Directory.Delete(Overlay);
            return n;
        }

        /// <summary>Writes the enabled packs into the mods folder. A pack with an error is left out (see the
        /// result's Errors); builder may be null when no enabled pack edits scripts.</summary>
        public ApplyResult Apply(IScriptBuilder builder, Action<string> log)
        {
            if (log == null) log = s => { };
            var r = new ApplyResult();
            Clear();
            var written = new List<string>();
            var owner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // mods-relative -> pack

            // 1. files\ of each pack, in order (a later pack replaces an earlier one's file)
            var copies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var enabled = EnabledPacks();
            var lastShaderFile = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in enabled)
                foreach (string rel in p.OverrideFiles())
                {
                    if (!ModPack.DataFile(rel))
                    {
                        r.Warnings.Add(p.Name + ": " + rel + " was left out (a pack carries game data, not programs)");
                        continue;
                    }
                    string prev;
                    if (owner.TryGetValue(rel, out prev))
                        r.Warnings.Add(p.Name + " replaces " + rel + " from " + prev);
                    owner[rel] = p.Name;
                    copies[rel] = Path.Combine(p.FilesDir, rel);
                    if (ModPack.IsShaderFile(rel))
                        lastShaderFile[rel.Split('\\').Last()] = enabled.IndexOf(p);
                }

            // 2. settings edits, applied to the pack's own copy of the XML if one has it, else to the exe's
            var xmlText = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string exe = Path.Combine(Game, "Engine", "CoCMainWin32.exe");
            foreach (var p in EnabledPacks())
            {
                if (p.Settings.Count == 0) continue;
                var backup = new Dictionary<string, string>(xmlText, StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (var e in p.Settings)
                    {
                        string cur;
                        if (!xmlText.TryGetValue(e.Xml, out cur))
                        {
                            string fromPack;
                            string rel = SettingsXml.OverlayPath(e.Xml);
                            cur = copies.TryGetValue(rel, out fromPack)
                                ? File.ReadAllText(fromPack, SettingsXml.Encoding)
                                : SettingsXml.ReadFromExe(exe, e.Xml);
                        }
                        xmlText[e.Xml] = SettingsXml.Set(cur, e.Path, e.Value);
                    }
                }
                catch (Exception ex)
                {
                    xmlText = backup;
                    Fail(r, p, ex.Message);
                }
            }
            foreach (var kv in xmlText)
            {
                string rel = SettingsXml.OverlayPath(kv.Key);
                try
                {
                    int capacity = SettingsXml.Encoding.GetByteCount(SettingsXml.ReadFromExe(exe, kv.Key));
                    string text = SettingsXml.Fit(kv.Key, kv.Value, capacity);
                    if (!text.Contains("<!--") && kv.Value.Contains("<!--"))
                        r.Warnings.Add(kv.Key + ".xml: comments removed to fit the space the game has for it");
                    copies.Remove(rel);
                    Write(Path.Combine(Overlay, rel), SettingsXml.Encoding.GetBytes(text), r, written, rel);
                }
                catch (ModPackException ex) { r.Errors.Add(ex.Message); }
            }

            // 3. script edits, in pack order, per script tree
            var changed = new Dictionary<string, IDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            var scriptPacks = EnabledPacks().Where(p => p.HasScripts).ToList();
            if (scriptPacks.Count > 0 && builder == null)
            {
                foreach (var p in scriptPacks)
                    Fail(r, p, "it edits level scripts, which needs dcotemod.exe (DCoTE-mods) to rebuild them");
                scriptPacks.Clear();
            }
            var originals = new Dictionary<string, IDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // new scripts, from any pack
            foreach (var p in scriptPacks)
            {
                var snapshot = Copy(changed);
                try
                {
                    foreach (var sp in p.Scripts)
                    {
                        IDictionary<string, string> trees;
                        if (!originals.TryGetValue(sp.File, out trees))
                            originals[sp.File] = trees = builder.Sources(sp.File);
                        if (sp.New)
                        {
                            if (trees.Count > 0 && !added.Contains(sp.File))
                                throw new ModPackException("adds " + sp.File + ", which the game already has");
                            originals[sp.File] = trees = new Dictionary<string, string> { { "", "" } };   // added by a pack
                            added.Add(sp.File);
                        }
                        if (trees.Count == 0)
                            throw new ModPackException("no level script " + sp.File);
                        foreach (var t in trees)
                        {
                            IDictionary<string, string> inTree;
                            if (!changed.TryGetValue(t.Key, out inTree))
                                changed[t.Key] = inTree = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                            string text;
                            if (sp.New || !inTree.TryGetValue(sp.File, out text)) text = t.Value;   // a later pack's new script replaces
                            try
                            {
                                foreach (var e in sp.Edits) text = e.Apply(text);
                                inTree[sp.File] = text;
                            }
                            catch (ModPackException ex)
                            {
                                if (t.Key.Length == 0) throw new ModPackException(sp.File + ": " + ex.Message);
                                // a bundle with its own (older) copy of the script: leave it as it is
                                r.Warnings.Add(p.Name + ": " + sp.File + " in " + t.Key + " left unchanged (" + ex.Message + ")");
                            }
                        }
                    }
                }
                catch (ModPackException ex)
                {
                    changed = snapshot;
                    Fail(r, p, ex.Message);
                }
            }
            foreach (var t in changed.Keys.ToList())
                if (changed[t].Count == 0) changed.Remove(t);
            if (changed.Count > 0)
            {
                string tmp = Path.Combine(CacheDir, "out");
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                try
                {
                    foreach (string bat in builder.Build(changed, tmp, log))
                    {
                        string rel = Path.Combine("Scripts", Path.GetFileName(bat));
                        if (copies.Remove(rel))
                            r.Warnings.Add(rel + " from a pack's files is replaced by the script edits");
                        Write(Path.Combine(Overlay, rel), File.ReadAllBytes(bat), r, written, rel);
                    }
                }
                catch (Exception ex)
                {
                    foreach (var p in scriptPacks)
                        Fail(r, p, "building the level scripts failed: " + ex.Message);
                }
                finally
                {
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                }
            }

            // 4. moved props and changed text, in pack order (a later pack's move of the same prop or line wins)
            var levelPacks = enabled.Where(p => p.HasLevels || p.HasText || p.HasTextures || p.HasCollision || p.HasUses || p.HasTables || p.HasShaders).ToList();
            var levelBuilder = builder as ILevelBuilder;
            if (levelPacks.Count > 0 && levelBuilder == null)
            {
                foreach (var p in levelPacks)
                    Fail(r, p, "it moves props, changes text or collision, adds use points or replaces packed textures, which needs dcotemod.exe (DCoTE-mods) to rebuild the levels");
                levelPacks.Clear();
            }
            if (levelPacks.Count > 0)
            {
                var moves = new Dictionary<string, IDictionary<string, double[]>>(StringComparer.OrdinalIgnoreCase);
                var text = new Dictionary<int, string>();
                var pictures = new Dictionary<string, TextureReplace>(StringComparer.OrdinalIgnoreCase);   // file|id -> the last pack's
                var collision = new Dictionary<string, CollisionEdit>(StringComparer.OrdinalIgnoreCase);   // every pack's, together
                var tableChanges = new Dictionary<int, TableChange>();   // a later pack's change of the same table wins
                var shaderDefs = new Dictionary<string, IDictionary<int, double[]>>(StringComparer.OrdinalIgnoreCase);   // and of the same constant
                var useAdds = new Dictionary<string, IList<UseAdd>>(StringComparer.OrdinalIgnoreCase);   // every pack's; a later pack's of the same name wins
                foreach (var p in levelPacks.ToList())
                {
                    var missing = p.Textures.FirstOrDefault(t => !File.Exists(t.Image));
                    if (missing != null)
                    {
                        Fail(r, p, "its picture for texture " + missing.Id + " of " + missing.File + " is missing");
                        levelPacks.Remove(p);
                        continue;
                    }
                    foreach (var t in p.Textures)
                    {
                        string k = t.File + "|" + t.Id;
                        if (pictures.ContainsKey(k)) r.Warnings.Add(p.Name + " replaces texture " + t.Id + " of " + t.File + " from an earlier pack");
                        pictures[k] = t;
                    }
                    foreach (var l in p.Levels)
                    {
                        IDictionary<string, double[]> m;
                        if (!moves.TryGetValue(l.Key, out m)) moves[l.Key] = m = new Dictionary<string, double[]>(StringComparer.Ordinal);
                        foreach (var kv in l.Value) m[kv.Key] = kv.Value;
                    }
                    foreach (var kv in p.Text) text[kv.Key] = kv.Value;
                    foreach (var kv in p.Collision)
                    {
                        CollisionEdit e;
                        if (!collision.TryGetValue(kv.Key, out e)) collision[kv.Key] = e = new CollisionEdit();
                        else r.Warnings.Add(p.Name + " also changes the collision of " + kv.Key + ": both packs' changes are used");
                        e.Removed.AddRange(kv.Value.Removed);
                        e.Added.AddRange(kv.Value.Added);
                    }
                    foreach (var kv in p.Shaders)
                    {
                        // A whole replacement starts a new shader. Edits after it apply to the stock shader,
                        // since the registers in a compiled replacement might have different meanings.
                        int replacement;
                        if (lastShaderFile.TryGetValue(kv.Key, out replacement) && replacement >= enabled.IndexOf(p))
                        {
                            r.Warnings.Add(p.Name + " shader constants for " + kv.Key + " were superseded by " + enabled[replacement].Name);
                            continue;
                        }
                        IDictionary<int, double[]> m;
                        if (!shaderDefs.TryGetValue(kv.Key, out m)) shaderDefs[kv.Key] = m = new Dictionary<int, double[]>();
                        foreach (var c in kv.Value)
                        {
                            if (m.ContainsKey(c.Key)) r.Warnings.Add(p.Name + " changes c" + c.Key + " of shader " + kv.Key + " that an earlier pack changes too: its own is used");
                            m[c.Key] = c.Value;
                        }
                    }
                    foreach (var t in p.Tables)
                    {
                        if (tableChanges.ContainsKey(t.Index)) r.Warnings.Add(p.Name + " changes tuning table " + t.Index + " " + t.Name + " that an earlier pack changes too: its own is used");
                        tableChanges[t.Index] = t;
                    }
                    foreach (var kv in p.Uses)
                    {
                        IList<UseAdd> l;
                        if (!useAdds.TryGetValue(kv.Key, out l)) useAdds[kv.Key] = l = new List<UseAdd>();
                        foreach (var u in kv.Value)
                        {
                            var old = l.FirstOrDefault(x => x.Name == u.Name);
                            if (old != null)
                            {
                                r.Warnings.Add(p.Name + " adds use point " + u.Name + " to " + kv.Key + " that an earlier pack adds too: its own is used");
                                l.Remove(old);
                            }
                            l.Add(u);
                        }
                    }
                }
                string tmp = Path.Combine(CacheDir, "levels-out");
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                try
                {
                    foreach (string rel in levelBuilder.BuildLevels(moves, text, pictures.Values.ToList(), collision, useAdds, tableChanges.Values.ToList(), shaderDefs, tmp, log))
                    {
                        if (copies.Remove(rel))
                            r.Warnings.Add(rel + (ModPack.IsShaderFile(rel)
                                ? " from an earlier pack is replaced by stock shader bytecode with the later constant edits"
                                : " from a pack's files is replaced by generated game data"));
                        Write(Path.Combine(Overlay, rel), File.ReadAllBytes(Path.Combine(tmp, rel)), r, written, rel);
                    }
                }
                catch (Exception ex)
                {
                    foreach (var p in levelPacks)
                        Fail(r, p, "building the levels failed: " + ex.Message);
                }
                finally
                {
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                }
            }

            foreach (var kv in copies)
                Write(Path.Combine(Overlay, kv.Key), File.ReadAllBytes(kv.Value), r, written, kv.Key);

            if (written.Count > 0)
            {
                Directory.CreateDirectory(Overlay);
                File.WriteAllLines(Path.Combine(Overlay, Manifest), written.ToArray());
            }
            foreach (var p in EnabledPacks())
                if (!r.Errors.Any(e => e.StartsWith(p.Name + ": ", StringComparison.Ordinal)))
                {
                    r.Applied.Add(p.Name);
                    r.NewGame |= p.NewGame;
                }
            r.Files = written.Count;
            return r;
        }

        static void Fail(ApplyResult r, ModPack p, string why)
        {
            r.Errors.Add(p.Name + ": " + why + ". The pack was left out.");
        }

        void Write(string path, byte[] data, ApplyResult r, List<string> written, string rel)
        {
            if (File.Exists(path) && !written.Contains(rel, StringComparer.OrdinalIgnoreCase))
            {
                // not ours (Clear removed ours): another mod put it there by hand
                r.Warnings.Add("mods\\" + rel + " was already there (not from a mod pack) and was kept");
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, data);
            if (!written.Contains(rel, StringComparer.OrdinalIgnoreCase))
                written.Add(rel);
        }

        static Dictionary<string, IDictionary<string, string>> Copy(Dictionary<string, IDictionary<string, string>> d)
        {
            var c = new Dictionary<string, IDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in d)
                c[kv.Key] = new Dictionary<string, string>(kv.Value, StringComparer.OrdinalIgnoreCase);
            return c;
        }
    }

    /// <summary>The settings XMLs built into CoCMainWin32.exe (1.0.2 / GOG and Steam), as listed by sucklead's
    /// DCoTEHook (MIT): name, root element, and the range of the exe they live in (relative to 0x400000).</summary>
    public static class SettingsXml
    {
        public sealed class Entry
        {
            public string Name, Root;
            public int Start, End;
            /// <summary>Bytes of the game's text before Start (a comment header DCoTEHook's range leaves out).</summary>
            public int Lead;
            /// <summary>The most bytes the game's text can have here (DCoTEHook's range, End included).</summary>
            public int Range { get { return End - Start + 1; } }
        }

        public const uint ImageBase = 0x400000;
        public static readonly Encoding Encoding = Encoding.GetEncoding(28591); // Latin-1: bytes pass through unchanged

        public static readonly Entry[] Table =
        {
            E("settings", "DCoTESettings", 2369008, 2388297),
            E("LanguageRemap", "LangRemap", 2395928, 2396562),
            E("Weapons", "WeaponAndDamageData", 2396568, 2400578),
            E("SoundData", "SoundData", 2400584, 2401924),
            E("PoolSizes", "PoolSizes", 2401936, 2419349),
            E("MythosRanking", "MythosRanking", 2419360, 2423708),
            E("MusicData", "SoundData", 2423720, 2440279),
            E("MemoryLayout", "MemoryLayout", 2440288, 2466408),
            E("Materials", "Materials", 2466416, 2483354),
            E("Levels", "LevelSettings", 2483360, 2517592),
            E("Journal", "Journal", 2517600, 2518100),
            E("Inventory", "Inventory", 2518112, 2530049),
            E("DebugUser", "DebugSettings", 2530056, 2530130),
            E("DebugScripts", "DebugScripts", 2530136, 2537597),
            E("DebugCulling", "DebugCulling", 2537608, 2537830),
            E("Cinematics", "Cinematics", 2537840, 2538508),
            E("Category0", "Category", 2538520, 2543333),
            E("Category1", "Category", 2543344, 2562311),
            E("Category2", "Category", 2562320, 2576933),
            E("BonusItem", "BonusItems", 2576944, 2578223),
            E("BloodSettings", "BloodData", 2578232, 2578340),
            E("AnimSettings", "Anim_Settings", 2578352, 2595597),
            E("AITacticsSettings", "Tactics_Settings", 2595608, 2600487),
            E("AISpeedSettings", "AI_Speed_Settings", 2600496, 2618971),
            E("AICharacterTypeSettings", "AI_Settings", 2620320, 2661040, 1344),
        };

        static Entry E(string n, string r, int s, int e, int lead = 0) { return new Entry { Name = n, Root = r, Start = s, End = e, Lead = lead }; }

        public static Entry Find(string name)
        {
            name = Normalize(name);
            return Table.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        public static string Normalize(string name)
        {
            name = (name ?? "").Trim();
            if (name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            var e = Table.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            return e != null ? e.Name : name;
        }

        public static string OverlayPath(string name) { return Path.Combine("Settings", Normalize(name) + ".xml"); }

        /// <summary>Reads one XML from the game's exe (mapping the address through the PE section table).</summary>
        public static string ReadFromExe(string exe, string name)
        {
            var e = Find(name);
            if (e == null) throw new ModPackException("unknown settings XML '" + name + "'");
            if (!File.Exists(exe)) throw new ModPackException("game exe not found: " + exe);
            byte[] d = File.ReadAllBytes(exe);
            long off = FileOffset(d, ImageBase + (uint)e.Start);
            if (off < 0 || off + e.Range + 8 > d.Length)
                throw new ModPackException("this CoCMainWin32.exe is not the version the settings table is for");
            // The game keeps each XML's length in the 4 bytes after it (at the next multiple of 4), and parses
            // that many bytes: when the length is a multiple of 4 there is no zero after the text at all.
            int z = 0;
            while (z < e.Range + 8 && d[off + z] != 0) z++;
            int len = -1;
            for (int l = z; l >= Math.Max(0, z - 4) && len < 0; l--)
                if (BitConverter.ToInt32(d, (int)off + ((l + e.Lead + 3) & ~3) - e.Lead) == l + e.Lead) len = l;
            if (len < 0)
                throw new ModPackException("this CoCMainWin32.exe is not the version the settings table is for (" + e.Name + " has no length)");
            string text = Encoding.GetString(d, (int)off, len);
            if (RootName(text) != e.Root)
                throw new ModPackException("this CoCMainWin32.exe is not the version the settings table is for (" + e.Name + " not found)");
            return text;
        }

        /// <summary>The name of the first element, after any comments.</summary>
        public static string RootName(string xml)
        {
            int i = 0;
            while (true)
            {
                int lt = xml.IndexOf('<', i);
                if (lt < 0) return null;
                if (string.CompareOrdinal(xml, lt, "<!--", 0, 4) == 0)
                {
                    int end = xml.IndexOf("-->", lt + 4, StringComparison.Ordinal);
                    if (end < 0) return null;
                    i = end + 3;
                    continue;
                }
                if (lt + 1 < xml.Length && (xml[lt + 1] == '?' || xml[lt + 1] == '!')) { i = lt + 1; continue; }
                int stop = lt + 1;
                while (stop < xml.Length && " \t\r\n/>".IndexOf(xml[stop]) < 0) stop++;
                return xml.Substring(lt + 1, stop - lt - 1);
            }
        }

        static long FileOffset(byte[] d, uint va)
        {
            if (d.Length < 0x40 || d[0] != 'M' || d[1] != 'Z') return -1;
            int pe = BitConverter.ToInt32(d, 0x3c);
            int sections = BitConverter.ToUInt16(d, pe + 6);
            int optSize = BitConverter.ToUInt16(d, pe + 20);
            uint imageBase = BitConverter.ToUInt32(d, pe + 24 + 28);
            uint rva = va - imageBase;
            int sec = pe + 24 + optSize;
            for (int i = 0; i < sections; i++)
            {
                int s = sec + 40 * i;
                uint vsize = BitConverter.ToUInt32(d, s + 8), vaddr = BitConverter.ToUInt32(d, s + 12);
                uint rsize = BitConverter.ToUInt32(d, s + 16), raw = BitConverter.ToUInt32(d, s + 20);
                if (rva >= vaddr && rva < vaddr + Math.Max(vsize, rsize))
                    return rva - vaddr < rsize ? (long)(raw + (rva - vaddr)) : -1L;
            }
            return -1;
        }

        /// <summary>The text made exactly capacity bytes long (the length of the game's own text, which the game
        /// stores next to it): padded with a comment, after dropping comments if it is too long.</summary>
        public static string Fit(string name, string text, int capacity)
        {
            // earlier padding (an empty comment, or spaces before 0.7.2), but not the line break after the last tag
            text = System.Text.RegularExpressions.Regex.Replace(text, @"<!--\s*-->\s*\z", "");
            int end = text.TrimEnd(' ', '\t', '\r', '\n').Length;
            if (string.CompareOrdinal(text, end, "\r\n", 0, 2) == 0) end += 2;
            else if (end < text.Length && text[end] == '\n') end++;
            text = text.Substring(0, end);
            if (Encoding.GetByteCount(text) > capacity)
                text = StripComments(text);
            // the game stops reading at a line without any character
            text = System.Text.RegularExpressions.Regex.Replace(text, "^\n|\n(?=\n)", " ");
            int over = Encoding.GetByteCount(text) - capacity;
            if (over <= 0)
            {
                // in lines, as the game reads a line into 1024 bytes without a check; and in a comment, as it counts
                // spaces as text, which goes into 256 bytes without a check
                var pad = new StringBuilder(new string(' ', -over));
                for (int i = 99; i + 4 < pad.Length; i += 100) pad[i] = '\n';
                if (pad.Length >= 7)
                {
                    pad.Remove(0, 4).Insert(0, "<!--");
                    pad.Remove(pad.Length - 3, 3).Append("-->");
                }
                text += pad;
                string problem = Problem(text);
                if (problem != null) throw new ModPackException(Normalize(name) + ".xml would crash the game: " + problem);
                return text;
            }
            throw new ModPackException(Normalize(name) + ".xml is " + over + " bytes too long for the space the game has for it (" + capacity + " bytes)");
        }

        /// <summary>Why the game's own parser (0x421C50) can't read the text, or null. It reads a line into 1024 bytes and
        /// stops at an empty one. The text between two tags goes into 256 bytes, without line ends and comments but with
        /// spaces, and 128 characters of it before a tag stop the game. A tag's name goes into 128 bytes. The same as
        /// xml_safe in the launcher's cochd.c and in DCoTE Recomp.</summary>
        public static string Problem(string text)
        {
            int between = 0, tag = 0, line = 0;
            bool inTag = false, comment = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '\n')
                {
                    if (i == line) return "it has an empty line";
                    line = i + 1;
                    continue;
                }
                if (i - line >= 1022) return "a line has more than 1022 characters";
                if (ch == '\r') continue;
                if (comment)
                {
                    if (ch == '-' && i + 1 < text.Length && text[i + 1] == '>') { comment = inTag = false; i++; }
                }
                else if (inTag)
                {
                    if (ch == '>') { inTag = false; between = 0; }
                    else if (ch == '!' && tag == 0) comment = true;
                    else if (!(ch == '/' && tag == 0) && ++tag >= 128) return "a tag has 128 characters or more";
                }
                else if (ch == '<')
                {
                    if (between >= 128) return "there are 128 characters or more between two tags";
                    inTag = true;
                    tag = 0;
                }
                else if (++between >= 256) return "there are 256 characters or more after the last tag";
            }
            return null;
        }

        public static string StripComments(string text)
        {
            var b = new StringBuilder(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                int c = text.IndexOf("<!--", i, StringComparison.Ordinal);
                if (c < 0) { b.Append(text, i, text.Length - i); break; }
                b.Append(text, i, c - i);
                int end = text.IndexOf("-->", c + 4, StringComparison.Ordinal);
                i = end < 0 ? text.Length : end + 3;
            }
            // drop the lines the comments leave empty
            var lines = b.ToString().Replace("\r\n", "\n").Split('\n');
            var kept = lines.Where(l => l.Trim().Length > 0 || l.Length == 0).Select(l => l.TrimEnd());
            return string.Join("\r\n", kept.ToArray());
        }

        // ---- reading and setting values ---------------------------------------------------------

        /// <summary>A leaf element: its path (below the root, [n] when a name repeats), value and position.</summary>
        public sealed class Leaf
        {
            public string Path, Value, Comment;
            public int ValueStart, ValueLength;
        }

        /// <summary>All elements that hold a value, in order. Paths give every step an index ("a[1]/b[2]");
        /// Display drops the [1]s. A comment right after a value, on the same line, is kept as Comment.</summary>
        public static List<Leaf> Leaves(string xml)
        {
            var leaves = new List<Leaf>();
            var stack = new List<string>();
            var counts = new List<Dictionary<string, int>>();
            int i = 0, textStart = -1;
            while (i < xml.Length)
            {
                int lt = xml.IndexOf('<', i);
                if (lt < 0) break;
                if (string.CompareOrdinal(xml, lt, "<!--", 0, 4) == 0)
                {
                    int end = xml.IndexOf("-->", lt + 4, StringComparison.Ordinal);
                    i = end < 0 ? xml.Length : end + 3;
                    continue;
                }
                int gt = xml.IndexOf('>', lt);
                if (gt < 0) break;
                string tag = xml.Substring(lt + 1, gt - lt - 1).Trim();
                i = gt + 1;
                if (tag.StartsWith("?") || tag.StartsWith("!"))
                    continue;
                if (tag.StartsWith("/"))
                {
                    if (stack.Count == 0) continue;
                    string path = stack[stack.Count - 1];
                    if (textStart >= 0 && path.Length > 0)
                        leaves.Add(new Leaf
                        {
                            Path = path,
                            Value = xml.Substring(textStart, lt - textStart),
                            ValueStart = textStart,
                            ValueLength = lt - textStart,
                            Comment = TrailingComment(xml, gt + 1),
                        });
                    stack.RemoveAt(stack.Count - 1);
                    counts.RemoveAt(counts.Count - 1);
                    textStart = -1;
                    continue;
                }
                bool selfClosing = tag.EndsWith("/");
                string name = tag.TrimEnd('/').Split(' ', '\t', '\r', '\n')[0];
                string own = "";
                if (stack.Count > 0)
                {
                    var c = counts[counts.Count - 1];
                    int n;
                    c.TryGetValue(name, out n);
                    c[name] = ++n;
                    string parent = stack[stack.Count - 1];
                    own = (parent.Length > 0 ? parent + "/" : "") + name + "[" + n + "]";
                }
                textStart = -1; // the parent has a child, so it is not a leaf
                if (!selfClosing)
                {
                    stack.Add(own);
                    counts.Add(new Dictionary<string, int>(StringComparer.Ordinal));
                    textStart = gt + 1;
                }
            }
            return leaves;
        }

        /// <summary>A path as people write it: "[1]" left out.</summary>
        public static string Display(string path)
        {
            return path.Replace("[1]", "");
        }

        static string TrailingComment(string xml, int from)
        {
            int eol = xml.IndexOf('\n', from);
            string rest = (eol < 0 ? xml.Substring(from) : xml.Substring(from, eol - from)).Trim();
            if (!rest.StartsWith("<!--")) return null;
            int end = rest.IndexOf("-->", StringComparison.Ordinal);
            return (end < 0 ? rest.Substring(4) : rest.Substring(4, end - 4)).Trim();
        }

        /// <summary>Sets one value. The path is below the root element; "Name[2]" is the second Name, and
        /// "Name" alone the first one.</summary>
        public static string Set(string xml, string path, string value)
        {
            var leaf = Resolve(xml, path);
            if (leaf == null)
                throw new ModPackException("no setting '" + path + "'");
            return xml.Substring(0, leaf.ValueStart) + Escape(value) + xml.Substring(leaf.ValueStart + leaf.ValueLength);
        }

        public static string Get(string xml, string path)
        {
            var leaf = Resolve(xml, path);
            return leaf == null ? null : leaf.Value.Trim();
        }

        public static Leaf Resolve(string xml, string path)
        {
            string want = Canonical(path);
            foreach (var l in Leaves(xml))
                if (string.Equals(l.Path, want, StringComparison.OrdinalIgnoreCase))
                    return l;
            return null;
        }

        /// <summary>Path with every step given an index ("a/b" -> "a[1]/b[1]").</summary>
        static string Canonical(string path)
        {
            var parts = path.Replace('\\', '/').Trim('/').Split('/');
            for (int k = 0; k < parts.Length; k++)
                if (!parts[k].EndsWith("]")) parts[k] += "[1]";
            return string.Join("/", parts);
        }

        static string Escape(string v)
        {
            return (v ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }

    public static class Paths
    {
        public static string Relative(string root, string path)
        {
            char separator = Path.DirectorySeparatorChar;
            string r = Path.GetFullPath(root.Replace('\\', separator).Replace('/', separator)).TrimEnd('\\', '/') + separator;
            string p = Path.GetFullPath(path.Replace('\\', separator).Replace('/', separator));
            if (!p.StartsWith(r, StringComparison.OrdinalIgnoreCase))
                throw new ModPackException(path + " is not under " + root);
            return p.Substring(r.Length).Replace('/', '\\');
        }

        public static string Sha256(IEnumerable<string> parts)
        {
            using (var sha = SHA256.Create())
            {
                var b = new StringBuilder();
                foreach (string s in parts) b.Append(s).Append('\0');
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(b.ToString()));
                return BitConverter.ToString(h).Replace("-", "");
            }
        }
    }
}
