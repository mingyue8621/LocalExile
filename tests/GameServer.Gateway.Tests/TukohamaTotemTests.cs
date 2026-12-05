namespace GameServer.Gateway.Tests;

/// <summary>Locks the part of Tukohama's fight that decides whether it can be finished at all: which totems may be
/// destroyed, and that the god himself never starts out invulnerable.</summary>
public sealed class TukohamaTotemTests
{
    [Fact]
    public void OnlyTheBeamTotemIsInvulnerableAndTheBossIsDamageable()
    {
        var monsters = Game.Monsters;

        // Tukohama's Suffering is the Scorching Ray totem the fight opens with; its own row says it cannot be damaged
        // (Mods 9033 MonsterCannotBeDamaged), so the controller may keep it invulnerable.
        Assert.True(BossMods.Has(monsters.Find(TukohamaEncounter.BeamTotem), "MonsterCannotBeDamaged"));

        // Tukohama's Protection holds the 50% shield and Tukohama's Rage is the fire-mortar totem: both are targets,
        // and a fight in which they cannot be hit never ends (players stalled exactly there).
        Assert.False(BossMods.Has(monsters.Find(TukohamaEncounter.ShieldTotem), "MonsterCannotBeDamaged"));
        Assert.False(BossMods.Has(monsters.Find(TukohamaEncounter.RageTotem), "MonsterCannotBeDamaged"));

        // The god's own row carries no invulnerability: the shield is the controller's buff, never the data's.
        Assert.False(BossMods.Has(monsters.Find(TukohamaEncounter.Boss), "MonsterCannotBeDamaged"));
    }
}
