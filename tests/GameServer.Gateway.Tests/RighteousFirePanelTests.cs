using GameServer.Core.Protocol.Instance;

namespace GameServer.Gateway.Tests;

/// <summary>Righteous Fire's skill panel used to show only its duration and area rows: the client draws the damage row
/// from righteous_fire_base_fire_damage_to_deal_per_minute (0x3848) and derives no value of its own, so the server has to
/// publish it. 2026-12-05 live report ("正义之火在面板不显示伤害多少").</summary>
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
        // The tooltip's own row is the skill-DoT aggregate, not the base key: the client keeps the base one for its
        // numbers and draws "Deals X Fire Damage per second" from these two (live 2026-12-05, second report).
        Assert.Equal(perMinute, rows.GetValueOrDefault(Stat.FireSkillDotDamageToDealPerMinute));
        Assert.Equal(perMinute, rows.GetValueOrDefault(Stat.FireSkillDotAreaDamageToDealPerMinute));
    }
}
