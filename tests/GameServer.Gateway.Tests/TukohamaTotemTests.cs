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

    [Fact]
    public void EveryTotemOfTheShieldPhaseCanActuallyBeSpawned()
    {
        var monsters = Game.Monsters;

        // The 50% phase drops the shield only once all four Tukohama's Protection totems are destroyed. A variety the
        // server cannot serialise would make every spawn return 0, and a phase whose totems never existed can never be
        // closed: the life gate then pins the god at 50% for good (players report "still invulnerable, cannot be killed").
        foreach (string variety in (string[])[
            TukohamaEncounter.ShieldTotem, TukohamaEncounter.SunderTotem, TukohamaEncounter.SlamTotem,
            TukohamaEncounter.RageTotem, TukohamaEncounter.BeamTotem])
            Assert.True(monsters.Find(variety)?.Supported == true, $"{variety} is not spawnable");
    }
}
