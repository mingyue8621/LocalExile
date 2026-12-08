/// <summary>
/// Where a town's Stash stands (Agents/docs/protocol/18-stash.md §1). In most towns the client files do not place it
/// (Stash.ot has only its model; the town tiles' .tmd records hold the waypoint and doodads), so the cells are ours, as
/// for the NPCs. The three rooms that do name it as a server object line -- Oriath Docks, Kingsmarch and the Monastery
/// of the Keepers -- stand it at the room's own cell instead, through the room placement in TownNpcs. A hideout's comes
/// from its decoration (HideoutCatalog).
/// </summary>
public static class StashCatalog
{
    public sealed record Placement(int X, int Y, float Rotation);

    static readonly Dictionary<ushort, Placement> Towns = new()
    {
        // Lioneye's Watch (1_1_town): its room's own chest_v01_01.ao at room 134 313, angle 1.853, through the
        // room's placement (beach_town_unique_normal.arm, R270, origin 0 0).
        [AreaLayouts.LioneyesWatch] = new(313, 279, 0.281924f),
        // The Azurite Mine Encampment (Delve_Hub): placed live with /stash_place 355 295 180 (2026-10-30). It also gets
        // the guild stash (Program.SpawnTownStash), at TownGuildStashes.
        [DelveHub] = new(355, 295, MathF.PI),
        // The Sarn Encampment (1_3_town): chest_v01_01.ao at room 224 353, angle 0.406 (city_town.arm, I,
        // origin 69 69).
        [SarnEncampment] = new(293, 422, 0.405527f),
        // The Forest Encampment (1_2_town): the room's own Stash doodad (chest_v01_01.ao, room cell 186 191, angle 1.130),
        // turned into the area grid with the room's placement (R270, origin 0 92).
        [ForestEncampment] = new(191, 296, 5.842389f),
        // Highgate (1_4_town): its own chest_v01_01.ao at room 238 201, angle 0.225, through the room's placement
        // (R270, origin 0 0). Highgate's room is the same file in Act 9 with other doodad cells.
        [Highgate] = new(201, 520, 4.937389f),
        // The Overseer's Tower (1_5_town): chest_v01_01.ao at room 200 199, angle -1.102 (I, origin 138 138).
        [OverseersTower] = new(338, 337, 5.181185f),
        // The Bridge Encampment (2_7_town): chest_v01_01.ao at room 164 425, angle -0.446 (I, origin 437 207).
        [BridgeEncampment] = new(601, 632, 5.837185f),
        // Act 8's Sarn Encampment (2_8_town): chest_v01_01.ao at room 225 353, angle 0.398 (I, origin 69 69).
        [SarnEncampmentAct8] = new(294, 422, 0.398f),
        // Act 9's Highgate (2_9_town): chest_v01_01.ao at room 237 199, angle 0.360 (R270, origin 0 0).
        [HighgateAct9] = new(199, 521, 5.072389f),
        // The Oriath Docks (2_10_town): chest_v01_01.ao at room 532 296, angle -0.800 (I, origin 0 0).
        [OriathDocks] = new(532, 296, 5.483185f),
        // Act 6 Lioneye's Watch (2_6_town): the same lines as Act 1's room, in part2_beach_town.arm (552 wide,
        // R270, origin 0 0).
        [LioneyesWatchAct6] = new(313, 417, 0.281924f),
        // The Menagerie (Menagerie_Hub): placed live with /stash_place 455 480 0 (2026-10-30).
        [MenagerieHub] = new(455, 480, 0),
        // The Forbidden Sanctum (SanctumFoyer_Fellshrine): church_intro.arm's own Stash line (67 143 0 0.279523),
        // placed with code 0 at origin (46, 46) -> (113, 189), beside the Relic Altar (128, 190) and entrance (90, 189).
        [SanctumHub] = new(113, 189, 0.279523f),
        // Kingsmarch: kingsmarch.arm's own object line, at its room cell. The room is placed with code 0 at (138, 138)
        // (TownNpcs), so its line (420, 611) -1.5708 is the cell (558, 749) and the angle 2 * MathF.PI - 1.5708 = 4.71239,
        // by the tavern with the guild stash. No capture of ours enters Kingsmarch, so the room file is the only source.
        // The room has a second Stash line, (214, 533) -1.5708 = the cell (352, 671) by Isla and the recombinator; the
        // server creates one stash per town (Stash.SpawnTownStash), so the pair by the tavern is the one placed.
        [Kingsmarch] = new(558, 749, 2 * MathF.PI - 1.5708f),
        // The Rogue Harbour: hub_1.arm's own object line (174, 298, -1.07947), placed at (92, 92) with code 0 (TownNpcs), so
        // the cell is (266, 390) and the angle 2 pi - 1.07947. The official server creates its stash at that cell and angle.
        [HeistHub] = new(266, 390, 2 * MathF.PI - 1.07947f),
        // The Monastery of the Keepers: hub.arm's own object line, at its room cell. The room is placed with code 0 at
        // (0, 0) (TownNpcs), so the line (341, 202) 1.95822 is the cell itself -- which is what the official capture
        // creates there, byte for byte (an official capture of the Monastery: the stash's body `55010000 ca000000
        // f4a6fa3f`, the guild stash's `5e010000 ba000000 ec690f40`).
        [ChayulaHub] = new(341, 202, 1.95822f),
        // The Sovereign (DeepwaterHub): hub.arm's own object line (306, 218, -0.261801), placed at (0, 276) with code 0 by
        // hub.dgr on every seed, so area cell = room cell + (0, 276). The guild stash is its line (293, 219, 0.0799581).
        [DeepwaterHub] = new(306, 494, -0.261801f),
        // Oriath (2_11_town): fountain.arm's own Stash line (297, 352) 2.83875, at its room cell. epilogue.dgr places the
        // node "fountain" with rotation I at (299, 299) (TownNpcs), so the cell is (596, 651); the guild stash is the
        // room's line (284, 354) -3.05725 = the cell (583, 653).
        [Oriath] = new(596, 651, 2.83875f),
        // The Karui Shores (2_11_endgame_town): camp.arm's own Stash line (743, 747) -0.785397, at its room cell. island_camp.dgr
        // places the single node "island_camp" with rotation I at (92, 92) (TownNpcs), so the cell is (835, 839) and the
        // angle 2 pi - 0.785397.
        [KaruiShores] = new(835, 839, 2 * MathF.PI - 0.785397f),
    };

    /// <summary>A town's guild stash where it has a place of its own (else next to the stash). The campaign towns take
    /// their room's own guildstash_v01_01.ao line, as the stash does; the Mine Encampment 344 295 180 and the
    /// Menagerie 440 480 0 have no such line and were placed live with /guild_stash_place (2026-10-30).</summary>
    public static Placement? GuildIn(ushort areaHash) => areaHash switch
    {
        DelveHub => new(344, 295, MathF.PI),
        MenagerieHub => new(440, 480, 0),
        SanctumHub => new(105, 193, 0.279523f),
        // Kingsmarch: kingsmarch.arm's guild stash line (420, 641) -1.5708, the room cell (558, 779).
        Kingsmarch => new(558, 779, 2 * MathF.PI - 1.5708f),
        // The Rogue Harbour: hub_1.arm's guild stash line (174, 287, -1.56009), the cell (266, 379).
        HeistHub => new(266, 379, 2 * MathF.PI - 1.56009f),
        // The Monastery of the Keepers: hub.arm's guild stash line (350, 186) 2.24084, the room cell itself.
        ChayulaHub => new(350, 186, 2.24084f),
        AreaLayouts.LioneyesWatch => new(317, 270, 0),
        SarnEncampment => new(285, 418, 28 * MathF.PI / 180),
        // Its own guild stash doodad in the room (guildstash_v01_01.ao, room cell 180 206, angle 2.296).
        ForestEncampment => new(206, 302, 0.725204f),
        // The other campaign towns: each room's own guildstash_v01_01.ao line, through the same placement.
        Highgate => new(217, 484, 3.940389f),
        OverseersTower => new(336, 347, 4.760185f),
        BridgeEncampment => new(610, 622, 5.300185f),
        SarnEncampmentAct8 => new(303, 428, 0.749f),
        HighgateAct9 => new(217, 484, 3.940389f),
        OriathDocks => new(542, 276, -MathF.PI),
        LioneyesWatchAct6 => new(318, 408, 0),
        // The Sovereign (DeepwaterHub): hub.dgr places its own guildstash_v01_01.ao line (293, 219, 0.0799581) at
        // (0, 276) on every seed, so the area cell is the room cell + (0, 276).
        DeepwaterHub => new(293, 495, 0.0799581f),
        // Oriath: fountain.arm's guild stash line (284, 354) -3.05725, the room cell (583, 653), angle 2 pi - 3.05725.
        Oriath => new(583, 653, 2 * MathF.PI - 3.05725f),
        // The Karui Shores: camp.arm's guild stash line (724, 766) -0.785397, the room cell (816, 858).
        KaruiShores => new(816, 858, 2 * MathF.PI - 0.785397f),
        _ => null,
    };

    /// <summary>HASH16 of Act 6 Lioneye's Watch (WorldAreas 2_6_town).</summary>
    public const ushort LioneyesWatchAct6 = 0xb0fb;

    /// <summary>HASH16 of Oriath (WorldAreas 2_11_town).</summary>
    public const ushort Oriath = 0xf580;

    /// <summary>HASH16 of the Karui Shores (WorldAreas 2_11_endgame_town).</summary>
    public const ushort KaruiShores = 0xb4e7;

    /// <summary>HASH16 of the Sarn Encampment (WorldAreas 1_3_town).</summary>
    public const ushort SarnEncampment = 0x0431;

    /// <summary>HASH16 of the Forest Encampment, Act 2's town (WorldAreas 1_2_town).</summary>
    public const ushort ForestEncampment = 0x2233;

    /// <summary>HASH16 of Highgate, Act 4's town (WorldAreas 1_4_town).</summary>
    public const ushort Highgate = 0xb63e;

    /// <summary>HASH16 of the Overseer's Tower, Act 5's town (WorldAreas 1_5_town).</summary>
    public const ushort OverseersTower = 0xbeab;

    /// <summary>HASH16 of the Bridge Encampment, Act 7's town (WorldAreas 2_7_town).</summary>
    public const ushort BridgeEncampment = 0x2a6d;

    /// <summary>HASH16 of Act 8's Sarn Encampment (WorldAreas 2_8_town).</summary>
    public const ushort SarnEncampmentAct8 = 0x0334;

    /// <summary>HASH16 of Act 9's Highgate (WorldAreas 2_9_town).</summary>
    public const ushort HighgateAct9 = 0x23f3;

    /// <summary>HASH16 of the Oriath Docks, Act 10's town (WorldAreas 2_10_town).</summary>
    public const ushort OriathDocks = 0x95b0;

    /// <summary>HASH16 of the Azurite Mine Encampment (WorldAreas Delve_Hub).</summary>
    public const ushort DelveHub = 0x8b9b;

    /// <summary>HASH16 of the Menagerie (WorldAreas Menagerie_Hub).</summary>
    public const ushort MenagerieHub = 0xf3f4;

    /// <summary>HASH16 of the Forbidden Sanctum (WorldAreas SanctumFoyer_Fellshrine).</summary>
    public const ushort SanctumHub = 0xe217;

    /// <summary>HASH16 of Kingsmarch (WorldAreas KalguuranSettlersLeague).</summary>
    public const ushort Kingsmarch = 0x8f53;

    /// <summary>Areas whose stash, guild stash and NPC places are offsets from the arrival cell: not placed live yet.
    /// No town is on it now: Kingsmarch, the Rogue Harbour and the Monastery of the Keepers are placed from their
    /// rooms' lines (TownNpcs).</summary>
    public static bool FromArrival(ushort areaHash) => false;

    /// <summary>HASH16 of the Monastery of the Keepers (WorldAreas ChayulaLeague).</summary>
    public const ushort ChayulaHub = 0xcb44;

    /// <summary>HASH16 of The Sovereign (WorldAreas DeepwaterHub).</summary>
    public const ushort DeepwaterHub = 0x5844;

    /// <summary>HASH16 of the Rogue Harbour (WorldAreas HeistHub).</summary>
    public const ushort HeistHub = 0xb5be;

    public static Placement? In(ushort areaHash) =>
        Towns.GetValueOrDefault(areaHash)
        ?? (HideoutCatalog.ByArea(areaHash)?.First(GameServer.Core.Protocol.Instance.StashObject.MetadataPath) is { } d ? new(d.X, d.Y, d.Rotation) : null);
}
