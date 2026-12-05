namespace GameServer.Gateway.Tests;

public sealed class RottingCoreCleanupTests
{
    [GameFilesFact]
    public void The_sweep_waits_for_a_dead_summoner_and_only_widens_around_the_npc_at_the_end()
    {
        using var runtime = new PartyFollowerTests.Runtime();
        using var wire = new PartyFollowerTests.Wire();
        var player = runtime.PlayerOf(new(), wire);
        player.Clock.Stop();

        // SinCore stands in the middle of the arena and a hostile pack is fighting next to it. Sweeping by distance
        // every second deleted exactly this pack, while the player was still hitting it.
        var core = Game.Npcs.Find("Metadata/NPC/Act9/SinCore");
        Assert.NotNull(core);
        lock (player.Npcs) player.Npcs[0x900] = new SpawnedNpc(core!, 100, 100);
        var pack = new SpawnedMonster("rotting-pack", new(102, 100, 0), 0, 0, 500) { Hostile = true };
        player.Area.Monsters[0x901] = pack;

        Assert.Empty(DepravedTrinity.RetireCreatures(player));
        Assert.False(pack.Dead);

        // Once the encounter is over the leftovers around the NPCs are retired: marked dead first and kept in the area,
        // because the client reads a removal of an actor that was alive a frame earlier against a freed object
        // (live 2026-12-05 at 0x1C6C4F2, SinCore's script reporting an empty location first).
        Assert.Contains(0x901u, DepravedTrinity.RetireCreatures(player, sweepAround: true));
        Assert.True(pack.Dead);
        Assert.Equal(0u, pack.Life);
        Assert.True(player.Area.Monsters.ContainsKey(0x901));
        // A second pass retires nothing: the pack is already dead and waiting for its removal.
        Assert.Empty(DepravedTrinity.RetireCreatures(player, sweepAround: true));
    }
}
