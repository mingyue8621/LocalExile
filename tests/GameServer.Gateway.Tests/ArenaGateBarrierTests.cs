namespace GameServer.Gateway.Tests;

// Arena gates (CampaignBossHelpers.CreateGate/SetGateLocked): the .ot decides whether a gate may block at all, and a
// closing gate must never shut on a player. Live bug 2026-12-04, The Grand Arena: the player could not move at all after
// entering Daresso's arena, because ColosseumDoubleDoorsDaresso has no TriggerableBlockage in its .ot (no client
// collision) while the server still wrote a 14 x 6 guessed hull into the player's Barrier, over the doorway the player
// was standing in.
public class ArenaGateBarrierTests
{
    const string DaressoDoors = "Metadata/Terrain/Mountain/Arena/Colosseum/Objects/ColosseumDoubleDoorsDaresso";

    static AreaLayout Layout(int spawnX, int spawnY) =>
        new(0x1234, "gate-test", 200, 200, spawnX, spawnY, (_, _) => true, []);

    static Player At(int spawnX, int spawnY) =>
        new Player(Layout(spawnX, spawnY), 1, 1) { Instance = new(), PlayerLife = 100 };

    static CampaignBossHelpers.ArenaGate Gate(bool blockage) =>
        new(0x5001, DaressoDoors, null, 50, 50, 0, null, TransitionableIndex: 3, Size: 2,
            HasBlockage: blockage, LockedState: 1, UnlockedState: 2) { Locked = true };

    [Fact]
    public void A_gate_whose_type_has_no_TriggerableBlockage_never_gets_a_server_barrier()
    {
        var player = At(50, 50);
        CampaignBossHelpers.SyncGateForPlayer(player, Gate(blockage: false), now: 0);

        Assert.Empty(player.DoorBarriers);
        Assert.Empty(player.Barrier);
    }

    [Fact]
    public void A_closing_gate_waits_while_a_player_stands_in_its_hull()
    {
        // The door covers the cell the player stands on: it stays open instead of sealing the player in.
        var pinned = At(50, 50);
        CampaignBossHelpers.SyncGateForPlayer(pinned, Gate(blockage: true), now: 0);
        Assert.Empty(pinned.DoorBarriers);
        Assert.Empty(pinned.Barrier);

        // The same gate closes for a player who is not in it.
        var clear = At(10, 10);
        CampaignBossHelpers.SyncGateForPlayer(clear, Gate(blockage: true), now: 0);
        Assert.Single(clear.DoorBarriers);
        Assert.NotEmpty(clear.Barrier);
    }
}
