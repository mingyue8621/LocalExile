using GameServer.Core;

namespace GameServer.Gateway.Tests;

// Storm Burst (风暴漩涡): a channelled spell that spawns a stationary orb in front of the caster, zaps the enemies in its
// area every display_storm_burst_jump_time_ms, and explodes when the channel is released. The orbs are spawned by
// ProjectileSession.AddStormBurstOrbs, which is also where the first (spawn) hit lands.
public sealed class StormBurstDamageTests
{
    [Fact]
    public void A_spawned_orb_zaps_a_monster_in_front()
    {
        using var f = new TriggeredSummonTests.Fixture();
        var player = f.Player;
        player.Use(new(1, "storm-burst", 200, 200, 100, 100, (x, y) => x >= 0 && y >= 0 && x < 200 && y < 200, []));
        ushort skillId = f.Equip(("Storm Burst", 20)).First();
        var gem = Game.GemSkillEffects(player).Single(g => g.Id == skillId);
        Assert.Equal("StormBurst", Game.SkillsFor(player).EffectId(gem.Effect));

        const uint targetId = 0x900101u;
        player.Area.Monsters[targetId] = new SpawnedMonster("burst-target", new(108, 100, 0), 0, 0, 5000)
        {
            Hostile = true,
            ObjectId = targetId,
            Level = 1,
        };

        int action = ++player.ActionCount;
        int generation = Game.BeginPaidChannel(player, skillId, gem.Effect, action, 1);
        var burst = Game.BeginStormBurst(player, skillId, 1, Game.SupportedSkill(player, skillId), action);
        Assert.NotNull(burst);
        var channel = new Game.AimedPulseChannel(skillId, generation, (108, 100)) { StormBurst = burst };

        long before = player.Area.Monsters[targetId].Life;
        f.Session.AddStormBurstOrbs(channel, burst, gem, 1.0);
        long after = player.Area.Monsters[targetId].Life;
        // Level 20: spell_minimum/maximum_base_physical_damage 192-288. The spawn is the orb's first of three zaps, so
        // storm_burst_new_damage_+%_final_per_remaining_teleport_zap (75) makes it 3.25x before the monster's
        // mitigation: above 600, where the bare base alone would stay below 300.
        Assert.True(before - after > 600, $"the spawn zap under-dealt: {before} -> {after}");
    }
}
