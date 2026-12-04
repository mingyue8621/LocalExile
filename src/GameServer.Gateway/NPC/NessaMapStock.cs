using System.Text.Json;
using GameServer.Core.Protocol.Instance;
using GameServer.Core;

/// <summary>The map catalogue Nessa's development shop sells, independent of ambiguous display-name lookup: one
/// generic "Map (Tier N)" key for every tier 1-16, the tier-17 Nightmare Map, the Originator-influenced entries and
/// the unique map identities.</summary>
public static class NessaMapStock
{
    public sealed record Entry(ItemCatalog.BaseType Type, Item Item, string Name, int Tier)
    {
        /// <summary>An Originator-influenced copy of a map key (the MapZanaInfluenced implicit).</summary>
        public bool Originator { get; init; }

        /// <summary>A unique map the game does not drop (UniqueMaps.IsDropDisabled: Untainted Paradise, the
        /// Beachheads, Perandus Manor, The Tower of Ordeals): the development shop still sells it, a map's drops
        /// never roll it.</summary>
        public bool DropDisabled { get; init; }
    }

    /// <summary>Built once by the item catalog (<see cref="ItemCatalog.MapStock"/>), when it is made.</summary>
    internal static List<Entry> Build(ItemCatalog items)
    {
        if (!ClientTables.Has("Maps")) return [];
        var byUniqueArea = ClientTables.Table("Maps").By("Unique_WorldAreasKey");
        // The generic map keys name their tier themselves (MapKey component); the client reads the tier from the base.
        var result = new List<Entry>();
        for (int tier = 1; tier <= 16; tier++)
            if (items.Find($"Metadata/Items/Maps/MapKeyTier{tier}") is { Supported: true } type)
                result.Add(new(type, ItemCatalog.Create(type), type.Name, tier));
        // 3.29's tier-17 map is the Nightmare Map key; the old area-named MapWorlds tier-17 items are not used.
        if (items.Find("Metadata/Items/Maps/MapKeyNightmareBoss") is { Supported: true } nightmare)
            result.Add(new(nightmare, ItemCatalog.Create(nightmare), nightmare.Name, 17));
        // Originator influence is the MapZanaInfluenced implicit (map_zana_influence: "Area is Influenced by the
        // Originator's Memories"). Show it on a tier-16 map and on the Nightmare Map.
        if (items.Mods.ById("MapZanaInfluenced") is { } originator)
        {
            AddInfluenced("Metadata/Items/Maps/MapKeyTier16", 16, "Originator Influenced Map (Tier 16)");
            AddInfluenced("Metadata/Items/Maps/MapKeyNightmareBoss", 17, "Originator Influenced Nightmare Map");

            void AddInfluenced(string id, int tier, string name)
            {
                if (items.Find(id) is not { Supported: true } type) return;
                var item = ItemCatalog.Create(type);
                result.Add(new(type, item with
                {
                    Mods = [.. item.Mods, originator.With(ModSection.Implicit, [1, 5], Random.Shared)],
                }, name, tier) { Originator = true });
            }
        }
        if (!ClientTables.Has("UniqueMaps") || !ClientTables.Has("Words") || !ClientTables.Has("ItemVisualIdentity")) return result;
        var uniques = ClientTables.Table("UniqueMaps");
        var words = ClientTables.Table("Words");
        var visuals = ClientTables.Table("ItemVisualIdentity");
        // The base the client itself expects each unique map under (see the note where it is used).
        var expectedBase = ClientTables.Has("MapStashUniqueMapInfo")
            ? ClientTables.Table("MapStashUniqueMapInfo").By("UniqueMap") : null;
        foreach (var group in uniques.GroupBy(r => r.Text("Name")).OrderBy(g => g.Key))
        {
            // A name can repeat (Cortex, Pillars of Arun, Poorjoy's Asylum): keep a row the game drops when one says it
            // may, and treat the name as drop-disabled only when every row does.
            var unique = group.First();
            foreach (var candidate in group)
                if (candidate.BoolOrNull("IsDropDisabled") != true) { unique = candidate; break; }
            bool dropDisabled = group.All(r => r.BoolOrNull("IsDropDisabled") == true);
            int area = unique.Int("WorldAreasKey");
            var match = byUniqueArea[area]
                .Select(r => (Row: r, Type: items.Row(r.Int("BaseItemTypesKey"))))
                .FirstOrDefault(p => p.Type is { Supported: true, Class: "Map" }
                    && p.Type.Id.StartsWith("Metadata/Items/Maps/MapWorlds", StringComparison.Ordinal));
            string name = unique.Text("Name")!;
            // Every 3.29 map is a MapKey item. MapStashUniqueMapInfo names the base the client itself expects each
            // unique map under: MapKeyTier1 for most of them, the Beachhead (Harbinger low/mid/high/uber) and Engraved
            // Ultimatum bases for the rest. A MapWorlds base carries the old Map component instead of MapKey, and the
            // 3.29 map device refuses such an item: it sits in the slot but Activate stays grey (live 2026-12-04, a
            // MapWorldsNecropolis-based Death and Taxes). The MapWorlds base is kept only as a fallback for a table
            // that names none.
            ItemCatalog.BaseType? declared = null;
            if (expectedBase is not null)
                foreach (var row in expectedBase[unique.Index])
                    if (items.Row(row.Int("BaseItem")) is { Supported: true, Class: "Map" } named) { declared = named; break; }
            var type = declared ?? match.Type ?? (name == "Infused Beachhead" ? items.Find("MapWorldsHarbingerUber")
                    : name == "The Tower of Ordeals" ? items.Find("MapWorldsTrialmaster")
                    : items.Find("Metadata/Items/Maps/MapKeyTier1"));
            if (type is not { Supported: true }) continue;
            uint word = words[unique.Int("WordsKey")].UInt("HASH32");
            var item = ItemCatalog.Create(type) with
            {
                Rarity = ItemRarity.Unique, NameWords = [word],
                VisualIdentity = (ushort)visuals[unique.Int("ItemVisualIdentityKey")].Int("HASH16")
            };
            // A unique Synthesis map's fixed modifiers are Mods.dat rows, not the WorldAreas row (which only carries the
            // hidden no-fractured-items mod): +100% quantity, +25% pack size, +100% experience, the monster-level
            // override and the two extra-mod counts. Without them the tooltip shows no modifiers and the area gets no
            // stats. The Cortex rows have their own Cortex Replica variants and are left alone.
            string? areaId = ClientTables.TableOrNull("WorldAreas")?.Row(area)?.Text("Id");
            if (SynthesisMods(items, areaId) is { Count: > 0 } synth) item = item with { Mods = [.. item.Mods, .. synth] };
            result.Add(new(type, item, name, match.Type is null ? 16 : match.Row.Int("Tier"))
            {
                DropDisabled = dropDisabled,
            });
        }
        return result;
    }

    /// <summary>The fixed modifiers of the four unique Synthesis maps (WorldAreas <c>Synthesis_MapGuardian1</c> to 4,
    /// the Distant Memory series): <c>SynthesisUniqueMapsMod_</c> is the 100% quantity / 25% pack size / 100%
    /// experience line, <c>MapMonsterLevelOverrideSynthesisGuardian_</c> the area level 81, and the two "adds extra
    /// synthesis mods" rows the random modifier counts the client prints. Empty for every other map.</summary>
    static List<ItemMod> SynthesisMods(ItemCatalog items, string? areaId)
    {
        List<ItemMod> mods = [];
        if (areaId is null || !areaId.StartsWith("Synthesis_MapGuardian", StringComparison.Ordinal)) return mods;
        void Add(string id, params int[] values)
        {
            if (items.Mods.ById(id) is not { } mod) return;
            mods.Add(values.Length > 0
                ? mod.With(ModSection.Implicit, values, Random.Shared)
                : mod.Roll(ModSection.Implicit, Random.Shared));
        }
        Add("SynthesisUniqueMapsMod_", 100, 0, 25, 100);
        Add("MapMonsterLevelOverrideSynthesisGuardian_", 81);
        Add("MapAddsExtraSynthesisMods");
        Add("MapAddsExtraSynthesisSpecialMods");
        return mods;
    }
}
