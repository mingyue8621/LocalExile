using GameServer.Core.Protocol.Instance;

namespace GameServer.Gateway.Tests;

// A legendary map drops from a map's monsters (mostly its boss) as a UniqueMaps identity a map device opens, and a
// name the game marks drop-disabled never rolls.
public sealed class LegendaryMapDropTests
{
    [Fact]
    public void A_legendary_map_dropping_is_an_unidentified_unique_the_device_opens()
    {
        var catalog = new ItemCatalog();
        var drops = new ItemDrops(catalog);
        var rng = new Random(4);
        var found = new List<ItemDrops.Drop>();
        // 2% a boss kill: 4000 kills is about 80 legendary maps.
        for (int i = 0; i < 4000; i++)
            if (drops.UniqueMap(77, MonsterRarity.Unique, 11, rng) is { } drop)
                found.Add(drop);
        Assert.NotEmpty(found);
        Assert.All(found, d =>
        {
            Assert.Equal(ItemRarity.Unique, d.Item.Rarity);
            Assert.NotEmpty(d.Item.NameWords);
            Assert.False(d.Item.Identified);
            Assert.Equal((byte)79, d.Item.ItemLevel);   // 77 + the unique monster's 2
        });

        // Each opens an area: a name word is a UniqueMaps row's.
        var device = MapDevice.Load("data", _ => null);
        foreach (var drop in found)
            Assert.NotNull(device.UniqueAreaOf(drop.Item.NameWords));

        // A tier-11 map rolls a legendary map within two tiers of it.
        Assert.All(found, d =>
        {
            var entry = catalog.MapStock.First(m => m.Item.Rarity == ItemRarity.Unique
                && m.Item.NameWords.SequenceEqual(d.Item.NameWords));
            Assert.InRange(entry.Tier, 9, 13);
        });
    }

    [Fact]
    public void The_drop_disabled_names_never_roll()
    {
        var catalog = new ItemCatalog();
        var disabled = catalog.MapStock.Where(m => m.DropDisabled).Select(m => m.Name).ToHashSet();
        // Untainted Paradise and Perandus Manor are UniqueMaps rows with IsDropDisabled, and The Beachhead's rows all
        // are; the development shop still sells them.
        Assert.Contains("Untainted Paradise", disabled);
        Assert.Contains("The Perandus Manor", disabled);
        Assert.Contains("The Beachhead", disabled);

        var disabledWords = catalog.MapStock.Where(m => m.DropDisabled)
            .SelectMany(m => m.Item.NameWords).ToHashSet();
        var drops = new ItemDrops(catalog);
        var rng = new Random(9);
        for (int i = 0; i < 4000; i++)
            if (drops.UniqueMap(77, MonsterRarity.Unique, 8, rng) is { } drop)
                Assert.DoesNotContain(drop.Item.NameWords[0], disabledWords);
    }

    [Fact]
    public void A_campaign_area_and_a_zero_chance_roll_no_legendary_map()
    {
        var drops = new ItemDrops(new ItemCatalog());
        var rng = new Random(2);
        for (int i = 0; i < 2000; i++)
            Assert.Null(drops.UniqueMap(70, MonsterRarity.Unique, 0, rng));
        for (int i = 0; i < 2000; i++)
            Assert.Null(drops.UniqueMap(77, MonsterRarity.Unique, 11, rng, chanceFactor: 0));
    }
}
