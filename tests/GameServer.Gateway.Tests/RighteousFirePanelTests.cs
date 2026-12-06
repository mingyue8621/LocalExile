using GameServer.Core.Protocol.Instance;

namespace GameServer.Gateway.Tests;

/// <summary>Righteous Fire's skill panel used to show only its duration and area rows. Both rows the player expects are
/// read off this skill record and never derived: the popup description binds fire_skill_dot_area_damage_per_minute to
/// intermediary_fire_skill_dot_area_damage_to_deal_per_minute (0x2006), and CharacterPanelStats row 10 reads
/// hundred_times_damage_per_second for the Offence tab's "Damage per Second". 2026-12-05/06 live reports.</summary>
public class RighteousFirePanelTests
{
    [Fact]
    public void The_client_row_is_the_virtual_per_minute_stat()
    {
        var stat = GameServer.Core.ClientTables.Table("Stats")
            .First(r => r.Index + 1 == (int)Stat.RighteousFireBaseFireDamageToDealPerMinute);

        Assert.Equal("righteous_fire_base_fire_damage_to_deal_per_minute", stat.Text("Id"));
        // A virtual panel stat, like the ailment rows: published by the server, never derived by the client.
        Assert.Equal(1, stat.Int("IsVirtual"));
        Assert.Equal(0, stat.Int("IsPublic"));
    }

    [Fact]
    public void The_skill_panel_publishes_its_damage_per_minute()
    {
        using var battle = new ArrowRainAndMirageTests.Battle("Righteous Fire");
        var player = battle.Player;
        player.Pools = Game.PoolsFor(player, 100);
        var gem = Assert.Single(Game.GemSkillEffects(player));
        var skill = Assert.Single(Game.PlayerSkills(player), s => s.Id == gem.Id);
        var rows = skill.Stats!.ToDictionary(row => row.Key, row => row.Value);

        Assert.True(rows.TryGetValue(Stat.RighteousFireBaseFireDamageToDealPerMinute, out int perMinute));
        // Level 1 Righteous Fire burns 70% of maximum life and energy shield a second, with no gear or passives.
        double expected = (player.PlayerMaxLife + player.Pools.EnergyShield) * .7 * 60;
        Assert.InRange(perMinute, expected * .95, expected * 1.05);
        // The row the client actually draws is the one its own popup description binds: skillpopup_stat_filters.txt lists
        // fire_skill_dot_area_damage_per_minute under righteous_fire, and skill_stat_descriptions.txt binds that
        // description to intermediary_fire_skill_dot_area_damage_to_deal_per_minute (0x2006) alone, formatted
        // per_minute_to_per_second ("每秒造成 {0} 火焰伤害"). Publishing the plain or virtual forms instead drew nothing
        // (live 2026-12-06, read from the official client's own description files).
        Assert.Equal(perMinute, rows.GetValueOrDefault(Stat.IntermediaryFireSkillDotAreaDamageToDealPerMinute));
        // The character panel's Offence tab draws "Damage per Second" from hundred_times_damage_per_second, read off
        // this same skill record (CharacterPanelStats row 10: Keys1 = 678/679, ContextFlags [1] = skill context).
        Assert.Equal((int)Math.Round(perMinute * 100.0 / 60.0, MidpointRounding.AwayFromZero),
            rows.GetValueOrDefault(Stat.HundredTimesDamagePerSecond));
    }
}
