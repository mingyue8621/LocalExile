namespace GameServer.Gateway.Tests;

/// <summary>Needs data/monster-skill-clips.json, the table scripts/re/monster_skill_clips.py writes (data/* is local).</summary>
sealed class SkillClipTableFactAttribute : FactAttribute
{
    public SkillClipTableFactAttribute()
    {
        if (!File.Exists(Path.Combine("data", "monster-skill-clips.json"))
            && !File.Exists(Path.Combine(AppContext.BaseDirectory, "data", "monster-skill-clips.json")))
            Skip = "needs data/monster-skill-clips.json (scripts/re/monster_skill_clips.py)";
    }
}

// MonsterSkillClips (data/monster-skill-clips.json): a skill whose GrantedEffect has an Animation row but whose .act has
// no key for it plays no clip on the client — the actor stands still through the cast. For the models whose rig does
// carry the motion the table names it, and the server sends S→C 0x1b2 kind 0 with that clip's .amd index right after
// the skill's 0x1ab. Audit 2026-12-04: 111 such variety/effect pairs, 46 of them covered here; a skill whose Animation
// row is NULL (Brutus) has no row to ask for at all and needed the same substitute.
public class MonsterSkillClipTests
{
    [SkillClipTableFact]
    public void A_skill_missing_from_its_act_plays_the_model_clip_the_table_names()
    {
        var clip = MonsterSkillClips.For("Metadata/Monsters/Breach/BreachElitePale2",
            "EAABreachEliteHellscapeStabbyStab");

        Assert.NotNull(clip);
        Assert.Equal("attack_01", clip!.Value.Name);
        Assert.Equal(0u, clip.Value.Index);
        Assert.False(clip.Value.Loop);
    }

    [SkillClipTableFact]
    public void A_skill_the_table_does_not_name_keeps_its_own_animation()
    {
        // The male Thaumaturgist's rig has no channel clip and the pillar has no cast at all: those stay as they are,
        // and so does a skill or a variety the table does not list.
        Assert.Null(MonsterSkillClips.For("Metadata/Monsters/LeagueHeist/Science/ThaumaturgistMaleMiniBoss",
            "GSHeistTemplarCasterChannelledBlast"));
        Assert.Null(MonsterSkillClips.For("Metadata/Monsters/Breach/BreachElitePale2", "SomeOtherSkill"));
        Assert.Null(MonsterSkillClips.For(null, "EAABreachEliteHellscapeStabbyStab"));
        Assert.Null(MonsterSkillClips.For("Metadata/Monsters/Breach/BreachElitePale2", null));
    }

    [SkillClipTableFact]
    public void Brutus_skills_with_no_animation_row_play_his_rigs_own_clips()
    {
        // BrutusHook and BrutusGroundSlam carry no GrantedEffects.Animation, so the client has no row to ask his .act
        // for and he cast them standing still (live 2026-12-04). His .act names HookOut = spellcast_chain_out and
        // GroundSlam = groundslam2; BrutusSpikedGround carries SpellAreaOfEffect and needs no substitute.
        var hook = MonsterSkillClips.For("Metadata/Monsters/Brute/BossBrute", "BrutusHook");
        var slam = MonsterSkillClips.For("Metadata/Monsters/Brute/BossBrute", "BrutusGroundSlam");

        Assert.NotNull(hook);
        Assert.Equal("spellcast_chain_out", hook!.Value.Name);
        Assert.Equal(19u, hook.Value.Index);
        Assert.NotNull(slam);
        Assert.Equal("groundslam2", slam!.Value.Name);
        Assert.Equal(9u, slam.Value.Index);
        Assert.Null(MonsterSkillClips.For("Metadata/Monsters/Brute/BossBrute", "BrutusSpikedGround"));
    }
}
