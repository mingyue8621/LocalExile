using GameServer.Core.Protocol.Instance;
using GameServer.Data.Terrain.Generation;
using Xunit;

namespace GameServer.Gateway.Tests;

/// <summary>
/// A Vaal side area: the layout's "sideareaN" node stands an arch (AreaExits.ExitKind.SideArea, which 0x142038b70
/// marks "accessible" when the area kept one), and AreaTransitionCatalog turns it into a kind 2 gate to the side area
/// the parent area's WorldAreas VaalArea list names for that slot.
/// </summary>
public class VaalSideAreaTests
{
    const string Arch = "Metadata/MiscellaneousObjects/AreaTransition";

    // A 4 × 4 room with no named points.
    const string Encoded = "version 36\n0\n\"test\"\nk 4 4 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0\n-1\n";

    static PlacedTileObject At(int x, int y) => new(Arch, "side_arch.ao", x, y, 0, float.NaN);

    static PlacedRoom Room(string name, int tileX, string[] descriptions) =>
        new(new RoomDef($"Metadata/Terrain/Test/{name}.arm", "test", new TileKey { Width = 4, Height = 4 }, new RoomSlot[4, 4]),
            tileX, 0, 4, 4, descriptions);

    static DoodadRecord Record(params PlacedRoom[] rooms) => new(0, 0, 40, 40, [], "test.tsi", rooms);

    static TerrainCache Files() => new(path => path.EndsWith("side_entrance.arm", StringComparison.Ordinal)
        ? System.Text.Encoding.UTF8.GetBytes(Encoded) : null);

    [Fact]
    public void AnAccessibleSideAreaNodeGivesItsArchTheSideAreaKind()
    {
        var records = new[] { Record(Room("side_entrance", 0, ["sidearea2", "accessible"])) };

        var (exits, _) = AreaExits.Resolve(Files(), records, [At(30, 27)]);

        var exit = Assert.Single(exits);
        Assert.Equal(ExitKind.SideArea, exit.Kind);
        Assert.Equal(2, exit.Number);
        Assert.True(exit.Enabled);
    }

    [Fact]
    public void ASideAreaNodeTheRollDroppedIsNotEnabled()
    {
        // 0x142038b70 clears the descriptions of every node but the kept one; a node that names "sideareaN" without
        // "accessible" was not kept, so its arch is never created.
        var records = new[] { Record(Room("side_entrance", 0, ["sidearea1"])) };

        var (exits, _) = AreaExits.Resolve(Files(), records, [At(30, 27)]);

        var exit = Assert.Single(exits);
        Assert.Equal(ExitKind.SideArea, exit.Kind);
        Assert.False(exit.Enabled);
    }

    [Fact]
    public void AClaimedSlotDoesNotTakeAnEntrancePoint()
    {
        // The room's "entrance1" point belongs to the entrance, not to the side area's arch (which has no point).
        var rooms = new Dictionary<string, string>
        {
            ["Metadata/Terrain/Test/both.arm"] =
                "version 36\n0\n\"test\"\nk 4 4 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0\n40 40 0 \"entrance1\"\n-1\n",
        };
        var files = new TerrainCache(path => rooms.TryGetValue(path, out var text) ? System.Text.Encoding.UTF8.GetBytes(text) : null);
        var records = new[] { Record(Room("both", 0, ["sidearea1", "accessible", "entrance1"])) };

        var (exits, entrances) = AreaExits.Resolve(files, records, [At(30, 27), At(50, 50)]);

        var entrance = Assert.Single(entrances);
        Assert.True(entrance.NamedPoint);
        var side = Assert.Single(exits, e => e.Kind == ExitKind.SideArea);
        Assert.Equal((30, 27), (side.Object.X, side.Object.Y));
    }

    [Fact]
    public void TheArchLeadsToTheSideAreaTheParentsVaalAreaListNamesForItsSlot()
    {
        // The Coast's WorldAreas VaalArea is [170, 169, 174]: 1_SideArea1_2, 1_SideArea1_1, 1_SideArea1_6.
        ushort coast = AreaTransitionCatalog.HashOf("1_1_2")!.Value;
        foreach (var (slot, expected) in new[] { (1, "1_SideArea1_2"), (2, "1_SideArea1_1"), (3, "1_SideArea1_6") })
        {
            var notes = new List<string>();
            var exit = new PlacedExit(At(30, 27), ExitKind.SideArea, slot, true, null, null, "side_entrance.arm", "its only exit");

            var gate = Assert.Single(AreaTransitionCatalog.FromExits("1_1_2", coast, [], [exit], notes));

            Assert.Equal(2, gate.Kind);
            Assert.Equal(AreaTransitionCatalog.HashOf(expected), gate.DestinationHash16);
            Assert.Equal("side_arch.ao", gate.Model);
            Assert.Contains($"→ {expected}", string.Join("\n", notes));
        }
    }

    [Fact]
    public void ASlotPastTheListCreatesNothing()
    {
        ushort coast = AreaTransitionCatalog.HashOf("1_1_2")!.Value;
        var notes = new List<string>();
        var exit = new PlacedExit(At(30, 27), ExitKind.SideArea, 4, true, null, null, "side_entrance.arm", "its only exit");

        Assert.Empty(AreaTransitionCatalog.FromExits("1_1_2", coast, [], [exit], notes));
        Assert.Contains("lists no Vaal side area", string.Join("\n", notes));
    }

    [Fact]
    public void AnUnkeptSideAreaIsNotCreated()
    {
        ushort coast = AreaTransitionCatalog.HashOf("1_1_2")!.Value;
        var notes = new List<string>();
        var exit = new PlacedExit(At(30, 27), ExitKind.SideArea, 1, false, null, null, "side_entrance.arm", "its only exit");

        Assert.Empty(AreaTransitionCatalog.FromExits("1_1_2", coast, [], [exit], notes));
        Assert.Contains("kept no Vaal side area", string.Join("\n", notes));
    }

    [Fact]
    public void TheSideAreaItselfIsRecognisedForItsReturnPortal()
    {
        Assert.True(AreaTransitionCatalog.IsVaalArea("1_SideArea1_1"));
        Assert.True(AreaTransitionCatalog.IsVaalArea("MapSideArea1_3"));
        Assert.False(AreaTransitionCatalog.IsVaalArea("1_1_2"));
        // A map lists its side areas too: Beach's VaalArea is [224], MapSideArea1_3.
        Assert.Equal("MapSideArea1_3", AreaTransitionCatalog.VaalSideArea("MapWorldsBeach", 1)?.Id);
        Assert.Null(AreaTransitionCatalog.VaalSideArea("MapWorldsBeach", 2));
    }

    [Fact]
    public void TheVaalSideAreaExtraRoomArchIsTheWayIn()
    {
        // A graph with no side area node rolls the area as the ExtraTerrainFeatures row "VaalSideArea" (0x1420460e0):
        // its room is placed with the row's "sidearea" and a node that names no exit (MapWorldsInfestedValley,
        // 2026-12-05), so the room's presence is the roll and its arch the way in (group 1).
        var room = Room("vaal_side_area", 0, []) with { Feature = "VaalSideArea", FeatureDescriptions = ["sidearea"] };

        var (exits, _) = AreaExits.Resolve(Files(), [Record(room)], [At(30, 27)]);

        var exit = Assert.Single(exits);
        Assert.Equal(ExitKind.SideArea, exit.Kind);
        Assert.Equal(1, exit.Number);
        Assert.True(exit.Enabled);
    }

    [Fact]
    public void ASideAreaRoomsOwnArchIsNoSecondWayIn()
    {
        // A side area's own layout places the same room without the row: that arch is the way back, which the module makes
        // from the layout's unused objects — never a kind 2 gate into another side area.
        var (exits, _) = AreaExits.Resolve(Files(), [Record(Room("vaal_side_area", 0, []))], [At(30, 27)]);

        Assert.Equal(ExitKind.Unused, Assert.Single(exits).Kind);
    }

    [Fact]
    public void AMapWithoutAVaalAreaListRollsAMapSideArea()
    {
        // 49 of 641 map areas list a VaalArea row; the rest (Infested Valley) still roll the side area, whose pool is the
        // MapSideArea rows. The pick follows the instance's seed, so a reopening map keeps the one it rolled.
        ushort valley = AreaTransitionCatalog.HashOf("MapWorldsInfestedValley")!.Value;
        var exit = new PlacedExit(At(30, 27), ExitKind.SideArea, 1, true, null, null, "vaal_side_area.arm", "the area's only exit");

        string? Destination(uint seed)
        {
            var notes = new List<string>();
            var gate = Assert.Single(AreaTransitionCatalog.FromExits("MapWorldsInfestedValley", valley, [], [exit], notes, seed: seed));
            Assert.Equal(2, gate.Kind);
            Assert.Null(gate.TeleportTo);
            return AreaTransitionCatalog.IdOf(gate.DestinationHash16);
        }

        var first = Destination(1785868957);
        Assert.StartsWith("MapSideArea", first);
        Assert.Equal(first, Destination(1785868957));
        Assert.True(AreaTransitionCatalog.IsVaalArea(first!));
    }

    [Fact]
    public void AnAreaThatListsNoneAndIsNoMapCreatesNothing()
    {
        ushort act = AreaTransitionCatalog.HashOf("1_1_2")!.Value;
        var notes = new List<string>();
        var exit = new PlacedExit(At(30, 27), ExitKind.SideArea, 1, true, null, null, "side_entrance.arm", "its only exit");

        // The Coast names three, so its own slot 1 still resolves; a campaign area outside the atlas has neither list nor
        // pool. Infested Valley's pool answer is no map side area for a non-map id.
        Assert.Null(AreaTransitionCatalog.VaalSideArea("MapWorldsInfestedValley", 0));
        Assert.NotNull(AreaTransitionCatalog.VaalSideArea("MapWorldsInfestedValley", 1));
        Assert.Empty(AreaTransitionCatalog.FromExits("MapSideArea1_1", act, [], [exit], notes));
    }
}
