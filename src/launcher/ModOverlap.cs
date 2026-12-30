using System;
using System.Collections.Generic;
using System.Linq;
using DCoTEMods.Packs;

namespace CoCHD
{
    sealed class ModOverlap
    {
        public readonly string Path;
        public readonly ModPack Winner;

        ModOverlap(string path, ModPack winner)
        {
            Path = path;
            Winner = winner;
        }

        // Preview the loose-file stage of Apply. The list is already in load order,
        // so the last enabled pack with an allowed path supplies that file.
        public static Dictionary<ModPack, List<ModOverlap>> FindFiles(
            IEnumerable<ModPack> enabled, IDictionary<ModPack, List<string>> files)
        {
            return Find(enabled, pack => files[pack].Where(ModPack.DataFile));
        }

        public static Dictionary<ModPack, List<ModOverlap>> FindSettings(IEnumerable<ModPack> enabled)
        {
            return Find(enabled, pack => pack.Settings.Select(edit =>
                SettingsXml.OverlayPath(edit.Xml) + " / " +
                SettingsXml.Display(edit.Path.Replace('\\', '/').Trim('/'))));
        }

        static Dictionary<ModPack, List<ModOverlap>> Find(
            IEnumerable<ModPack> enabled, Func<ModPack, IEnumerable<string>> targets)
        {
            var owners = new Dictionary<string, List<ModPack>>(StringComparer.OrdinalIgnoreCase);
            foreach (var pack in enabled)
            {
                foreach (string path in targets(pack).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    List<ModPack> packs;
                    if (!owners.TryGetValue(path, out packs))
                        owners.Add(path, packs = new List<ModPack>());
                    packs.Add(pack);
                }
            }

            var result = new Dictionary<ModPack, List<ModOverlap>>();
            foreach (var entry in owners.Where(kv => kv.Value.Count > 1).OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
            {
                var overlap = new ModOverlap(entry.Key, entry.Value.Last());
                foreach (var pack in entry.Value)
                {
                    List<ModOverlap> packOverlaps;
                    if (!result.TryGetValue(pack, out packOverlaps))
                        result.Add(pack, packOverlaps = new List<ModOverlap>());
                    packOverlaps.Add(overlap);
                }
            }
            return result;
        }
    }
}
