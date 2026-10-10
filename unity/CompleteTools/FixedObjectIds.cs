using System.Collections.Generic;

namespace CompleteTools
{
    /// <summary>
    /// The fixed numeric ObjectID of every <see cref="ToolCatalog.NewTools"/> entry, derived from the
    /// object name alone so that every process computes the same number.
    /// </summary>
    public static class FixedObjectIds
    {
        /// <summary>First id of the reserved range, far above where the conversion counter (from 32768) reaches; ids are ints, no 16-bit limit applies.</summary>
        public const int RangeStart = 50000;

        /// <summary>Number of ids in the reserved range: 50000–59999.</summary>
        public const int RangeSize = 10000;

        /// <summary>
        /// Name to id for the whole catalogue, independent of which prefabs actually registered, so a
        /// tool that fails to load renumbers nothing. Changing an id breaks multiplayer between versions.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int> ByName = Assign(CatalogueNames());

        private static IEnumerable<string> CatalogueNames()
        {
            foreach (var tool in ToolCatalog.NewTools)
                yield return tool.ObjectName;
        }

        /// <summary>
        /// Hashes each name into the range; a name whose slot is taken probes upwards (wrapping).
        /// Names are processed in the given order, so new catalogue entries belong at the end.
        /// </summary>
        public static Dictionary<string, int> Assign(IEnumerable<string> names)
        {
            var ids = new Dictionary<string, int>();
            var taken = new HashSet<int>();
            foreach (var name in names)
            {
                if (ids.ContainsKey(name))
                    continue;
                int slot = (int)(Fnv1a32(name) % RangeSize);
                for (int probes = 0; taken.Contains(RangeStart + slot); probes++)
                {
                    if (probes >= RangeSize)
                        throw new System.InvalidOperationException("FixedObjectIds: reserved range is full");
                    slot = (slot + 1) % RangeSize;
                }
                ids[name] = RangeStart + slot;
                taken.Add(RangeStart + slot);
            }
            return ids;
        }

        /// <summary>FNV-1a 32-bit over the UTF-16 code units; <c>string.GetHashCode</c> is not guaranteed stable across runtimes or processes.</summary>
        public static uint Fnv1a32(string text)
        {
            uint hash = 2166136261u;
            foreach (char c in text)
            {
                hash ^= c;
                hash = unchecked(hash * 16777619u);
            }
            return hash;
        }
    }
}
