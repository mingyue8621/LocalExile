namespace GameServer.Gateway.Tests;

/// <summary>
/// A monster skill whose client animation row the variety's own ACT pool does not hold, on an action class that
/// dereferences the clip it failed to find: a projectile leaves it NULL in ProjectileAction::StartAnimation
/// (+0x1BA5E6A), a trigger cascade asks for the fire area row (+0x1A2E537). The kit leaves such a row out when the body
/// has something else to fight with, and keeps it when that row is all it has.
/// </summary>
public sealed class MonsterAnimationRowTests
{
    // The Solaris Champion (The Solaris Temple): Spark asks for SpellProjectileLightning, and its pool holds
    // SpellProjectileFire and no lightning row (live 2026-12-03, a player's crash report).
    const string SolarisChampion = "Metadata/Monsters/Axis/AxisEliteSoldier3Champion";
    const int SolarisChampionSpark = 6033;

    // The Harbour Bridge's ice/fire guardian: its three GuardianTriggerCascade effects ask for SpellAreaOfEffectFire, and
    // the pool of its lightning rig holds only the lightning area rows (live 2026-12-03 22:10, "PlayAnimation failed!
    // [type: SpellAreaOfEffectFire] [actor_file: FireIceGuardian.act] [current_ao: rig_Ice.ao]", crash 15s later).
    const string HarbourGuardian = "Metadata/Monsters/Guardians/GuardianLightning_BlueNewTeam";
    const int GuardianCascade1 = 8476, GuardianCascade2 = 8477, GuardianCascade3 = 8478, GuardianIceNova = 6898;

    [Fact]
    public void A_projectile_row_the_rig_cannot_play_leaves_the_kit()
    {
        InGame(player =>
        {
            var catalog = Game.SkillsFor(player);
            var champion = Assert.IsType<MonsterCatalog.Variety>(Game.Monsters.Find(SolarisChampion));
            Assert.True(BossKits.IsUnplayableAnimationRow(catalog, champion, SolarisChampionSpark));
            Assert.DoesNotContain(SolarisChampionSpark, BossKits.Effects(catalog, champion));
            var kit = MonsterKits.TemplateFor(player, champion, 59).BaseKit;
            Assert.DoesNotContain(SolarisChampionSpark, kit.Select(k => k.Effect));
            // It still fights: its own melee and double strike are rows its rig does play.
            Assert.Contains(kit, k => k.Effect is 407 or 464);
        });
    }

    [Fact]
    public void A_body_whose_only_skill_is_that_row_keeps_it()
    {
        InGame(player =>
        {
            var catalog = Game.SkillsFor(player);
            // The Arcing Blight tower casts Arc and nothing else: taking the row away leaves a body that never acts.
            var tower = Assert.IsType<MonsterCatalog.Variety>(
                Game.Monsters.Find("Metadata/Monsters/LeagueBlight/BlightTowerArcingRank4"));
            Assert.True(BossKits.IsUnplayableAnimationRow(catalog, tower, 2327));
            Assert.Contains(2327, BossKits.Effects(catalog, tower));
            Assert.Contains(MonsterKits.TemplateFor(player, tower, 59).BaseKit, k => k.Effect == 2327);
        });
    }

    [Fact]
    public void A_trigger_cascade_row_the_rig_cannot_play_leaves_the_kit()
    {
        InGame(player =>
        {
            var catalog = Game.SkillsFor(player);
            var guardian = Assert.IsType<MonsterCatalog.Variety>(Game.Monsters.Find(HarbourGuardian));
            Assert.True(BossKits.IsUnplayableAnimationRow(catalog, guardian, GuardianCascade1));
            var effects = BossKits.Effects(catalog, guardian);
            Assert.DoesNotContain(GuardianCascade1, effects);
            Assert.DoesNotContain(GuardianCascade2, effects);
            Assert.DoesNotContain(GuardianCascade3, effects);
            // Its ice nova asks for a row the rig does hold, so the guardian still casts something.
            Assert.Contains(GuardianIceNova, effects);
        });
    }

    static void InGame(Action<Player> body)
    {
        var previousLogic = Program.GameLogicOrNull;
        var previousLifetime = Game.CombatLifetime;
        var lifetime = new ModuleLifetime("Game");
        try
        {
            Game.CombatLifetime = lifetime;
            Program.SetGameLogic(new GameServer.Modules.Game.GameLogic());
            body(new Player(new(1, "anim", 100, 100, 10, 10, null, []), 1, 1));
        }
        finally
        {
            lifetime.Stop(ex => throw ex);
            Game.CombatLifetime = previousLifetime;
            if (previousLogic is not null) Program.SetGameLogic(previousLogic);
        }
    }
}
