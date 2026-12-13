using System;
using System.Collections.Generic;
using System.Linq;
using DCoTEMods.Packs;

namespace CoCHD
{
    sealed class ModFileOverlap
    {
        public readonly string Path;
        public readonly ModPack Winner;

        ModFileOverlap(string path, ModPack winner)
        {
            Path = path;
            Winner = winner;
        }

        // Preview the loose-file stage of Apply. The list is already in load order,
        // so the last enabled pack with an allowed path supplies that file.
        public static Dictionary<ModPack, List<ModFileOverlap>> Find(
            IEnumerable<ModPack> enabled, IDictionary<ModPack, List<string>> files)
        {
            var owners = new Dictionary<string, List<ModPack>>(StringComparer.OrdinalIgnoreCase);
            foreach (var pack in enabled)
            {
                foreach (string path in files[pack].Where(ModPack.DataFile))
                {
                    List<ModPack> packs;
                    if (!owners.TryGetValue(path, out packs))
                        owners.Add(path, packs = new List<ModPack>());
                    packs.Add(pack);
                }
            }

            var result = new Dictionary<ModPack, List<ModFileOverlap>>();
            foreach (var entry in owners.Where(kv => kv.Value.Count > 1).OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
            {
                var overlap = new ModFileOverlap(entry.Key, entry.Value.Last());
                foreach (var pack in entry.Value)
                {
                    List<ModFileOverlap> packOverlaps;
                    if (!result.TryGetValue(pack, out packOverlaps))
                        result.Add(pack, packOverlaps = new List<ModFileOverlap>());
                    packOverlaps.Add(overlap);
                }
            }
            return result;
        }
    }
}
