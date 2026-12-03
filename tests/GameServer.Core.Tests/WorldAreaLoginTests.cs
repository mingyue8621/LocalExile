using GameServer.Core.World;

namespace GameServer.Core.Tests;

/// <summary>
/// The areas a login may put a campaign character back into: the WorldAreas rows the Gateway plays as ordinary areas,
/// towns included, with maps, hideouts and the Labyrinth left out (their instances are opened through the Atlas, the
/// hideout's entry or the Labyrinth, not by logging in).
/// </summary>
public class WorldAreaLoginTests
{
    const ushort LioneyesWatch = 0x235c, TwilightStrand = 0xf00a;

    static ClientTable WriteTable(string json) => TestTables.Rows("WorldAreas", json);

    [Fact]
    public void Loads_the_playable_rows_and_skips_maps_hideouts_and_the_labyrinth()
    {
        var areas = WriteTable($$"""
            [{"Id":"1_1_1","HASH16":{{TwilightStrand}}},
             {"Id":"1_1_town","IsTown":true,"HASH16":{{LioneyesWatch}}},
             {"Id":"MapBeach","IsMapArea":true,"HASH16":{{0x1234}}},
             {"Id":"MapBeachUnique","IsUniqueMapArea":true,"HASH16":{{0x1235}}},
             {"Id":"HideoutTowering","IsHideout":true,"HASH16":{{0x9f31}}},
             {"Id":"LabAspirants","IsLabyrinthArea":true,"HASH16":{{0x4321}}},
             {"Id":"LabAirlock","IsLabyrinthAirlock":true,"HASH16":{{0x4322}}}]
            """);
        var loaded = WorldAreaLogin.LoadAreas(areas);
        Assert.Equal(TwilightStrand, loaded["1_1_1"]);
        Assert.Equal(LioneyesWatch, loaded["1_1_town"]);
        Assert.Equal(2, loaded.Count);
    }

    [Fact]
    public void Without_the_table_no_area_can_be_logged_back_into()
    {
        Assert.Empty(WorldAreaLogin.LoadAreas(null));
    }
}
