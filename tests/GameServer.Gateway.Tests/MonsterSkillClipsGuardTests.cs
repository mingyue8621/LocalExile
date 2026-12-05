namespace GameServer.Gateway.Tests;

public sealed class MonsterSkillClipsGuardTests
{
    // A substitute clip needs an actor the client still holds. After the death screen the client has dropped its own
    // actor, and its 0x1B2 handler (a plugin's GetObjectType) then reads a freed object: live 2026-12-05 at 0x1BA5E6A,
    // about 3 s after the death screen, 30 clips in the last 8 s. The same goes for a creature already removed.
    [Fact]
    public void A_clip_is_not_sent_after_the_death_screen_or_for_a_creature_that_is_gone()
    {
        using var runtime = new PartyFollowerTests.Runtime();
        using var wire = new PartyFollowerTests.Wire();
        var player = runtime.PlayerOf(new(), wire);
        player.Clock.Stop();

        player.Area.Monsters[0x901] = new SpawnedMonster("rotting-pack", new(102, 100, 0), 0, 0, 500) { Hostile = true };
        Assert.True(MonsterSkillClips.CanPlay(player, 0x901));

        player.PlayerLife = 0;
        Assert.False(MonsterSkillClips.CanPlay(player, 0x901));
        player.PlayerLife = 1000;

        player.Area.Monsters.Remove(0x901);
        Assert.False(MonsterSkillClips.CanPlay(player, 0x901));
    }
}
