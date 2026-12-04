# usage: python -I scripts/re/monster_skill_clips.py [--check]
#
# Writes data/monster-skill-clips.json: for each monster skill whose .act has no key for its action, the clip of the
# model's own rig that stands in for it, with the .amd index the client plays through S->C 0x1b2 kind 0 (kind 0 bails
# when the index is past the actor's animation count, so a wrong one is ignored rather than fatal).
#
# Why the table exists: a monster skill's action clip is chosen on the client from the GrantedEffects row's Animation,
# then that Animation's Id looked up in the model's .act (root or stance chain; monster_contacts.stance_entry only walks
# the stance it is in). 110 variety/effect pairs in 3.29 name an Animation whose Id the .act does not have, so the actor
# stands still through the cast (audit 2026-12-04, scripts/re/monster_skill_coverage.py + ot_components.py). A skill
# whose Animation row is NULL has no row to ask for at all and stands still the same way (Brutus).
#
# Only the pairs whose rig does carry the matching motion are listed. The ones left out on purpose:
#   * no motion on the rig at all: ThaumaturgyMoltenEruptionDaemon (bubbles.ao, idle/start only), BarghestBoss (no
#     submerge), WildBreachBoss (no spell cast), VoodooKingBoss2RitualPillar (shrine model, idle/shatter),
#     Drone1-3 (no dodge), OlrothRelic/ThaumaturgyMoltenEruptionDaemon (spell effects, not bodies);
#   * a rig clip that would show the wrong motion: male Thaumaturgist (no channel clip), BlackguardMelee/Slow (a
#     lightning-thorns cast on an attack-only rig), ExpeditionArbalest (rain_arrow for an object explosion);
#   * low confidence, held back for a live look: AfflictionDemon (teleport_lightning_storm for a bolt nova),
#     AncestralNgamahuDrunk (pour_liquid for a rage), VerisiumGuardBoss (raise_up for a summon), MilitaryRanged1_
#     (snipe for a lever pull).
#
# To add a pair: append (variety Id, GrantedEffects Id, rig clip name) to DECISIONS and run this. The clip must exist
# exactly once in the model's .amd; the index written is that one (scripts/re/ot_components.py amd_animations).
import json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(HERE)), "scripts", "dev"))
import clientdb  # noqa: E402
import ot_components as oc  # noqa: E402

REPO = oc.REPO
OUT = os.path.join(REPO, "data", "monster-skill-clips.json")

# (variety Id, GrantedEffects Id) -> the rig clip that stands in for the action its .act cannot name.
DECISIONS = {
    # Melee attacks: the rig has the swing, the .act just has no key for this action name.
    ("Metadata/Monsters/AtlasBosses/Zana", "ZanaSwordTest"): 'attack_01',
    ("Metadata/Monsters/Breach/BreachElitePale2", "EAABreachEliteHellscapeStabbyStab"): 'attack_01',
    ("Metadata/Monsters/Breach/BreachElitePale2Spectre", "EAABreachEliteHellscapeStabbyStab"): 'attack_01',
    ("Metadata/Monsters/LeagueExpedition/Zombies/ExpeditionZombieLarge", "GAExpeditionZombieEarthquakeExplosion"):
        'attack_01',
    ("Metadata/Monsters/LeagueExpedition/Zombies/ExpeditionZombieLargeSpectre", "GAExpeditionZombieEarthquakeExplosion"):
        'attack_01',
    ("Metadata/Monsters/LeagueExpedition/Zombies/ExpeditionZombieLargeStandalone", "GAExpeditionZombieEarthquakeExplosion"):
        'attack_01',
    ("Metadata/Monsters/LeagueHeist/NPCAllies/HeistIllusionist1_", "EGHeistDeceptionTrickGuard"): 'attack_01',
    ("Metadata/Monsters/LeagueHeist/NPCAllies/HeistIllusionist1_", "EGHeistPullLever"): 'attack_01',
    ("Metadata/Monsters/LeagueHeist/NPCAllies/HeistDetector1", "EGHeistPullLever"): 'attack_01',
    ("Metadata/Monsters/LeagueHeist/NPCAllies/HeistInterrogator1", "EGHeistDeceptionTrickGuard"):
        'mind_control_combat_01',

    # Spells: the rig's casting, area or channel clip.
    ("Metadata/Monsters/AtlasMemory/BenevolenceBoss", "MPSBenevolenceBossLightningPortal"): 'skill_02',
    ("Metadata/Monsters/AtlasMemory/BenevolenceBossGAUNTLET", "MPSBenevolenceBossLightningPortal"): 'skill_02',
    ("Metadata/Monsters/AtlasMemory/BenevolenceBossGAUNTLETUBER", "MPSBenevolenceBossLightningPortal"): 'skill_02',
    ("Metadata/Monsters/AtlasMemory/BenevolenceBossStandalone", "MPSBenevolenceBossLightningPortal"): 'skill_02',
    ("Metadata/Monsters/AtlasMemory/BenevolenceBossStandaloneMirage", "MPSBenevolenceBossLightningPortal"):
        'skill_02',
    ("Metadata/Monsters/AtlasMemory/BenevolenceBossUBER", "MPSBenevolenceBossLightningPortal"): 'skill_02',
    ("Metadata/Monsters/Axis/PietyBeastBossGauntlet", "SOPietyGauntletBloodOrb"): 'spellcast_aoe',
    ("Metadata/Monsters/BrineKing/BrineKingGauntlet", "EASGauntletBrineKingAnchorDrop"): 'spellcast',
    ("Metadata/Monsters/Cannibal/CannibalMaleBossHailrakeGauntlet", "SSMGauntletHailrake"): 'spellcast_aoe',
    ("Metadata/Monsters/LeagueBlight/Generic/BlackguardMeleeElite", "MonsterLightningThorns"): 'spellcast_buff_01',
    ("Metadata/Monsters/LeagueSanctum/Fodder/LithomancerAtlasUber", "ProtoVaalMapBossVolatileSummonSanctum"):
        'spellcast_aoe_01',
    ("Metadata/Monsters/ReligiousTemplar/AbyssLichBoss1", "AbyssLichSlashConeTriggeredGeometrySpell"):
        'aoe_spellcast',
    ("Metadata/Monsters/ReligiousTemplar/AbyssLichBoss1Map", "AbyssLichSlashConeTriggeredGeometrySpell"):
        'aoe_spellcast',
    ("Metadata/Monsters/LeagueHeist/Science/ThaumaturgistFemaleMiniBoss", "GSHeistTemplarCasterChannelledBlast"):
        'channel_01',
    ("Metadata/Monsters/LeagueHeist/Science/ThaumaturgistFemaleMiniBossAtlas", "GSHeistTemplarCasterChannelledBlast"):
        'channel_01',
    ("Metadata/Monsters/LeagueHeist/Military/MilitaryMelee1Miniboss", "EASHeistMilitaryMinibossFireCloneWall"):
        'cleave_projectile_01',
    ("Metadata/Monsters/LeagueHeist/Military/MilitaryMelee1MinibossAtlas", "EASHeistMilitaryMinibossFireCloneWall"):
        'cleave_projectile_01',
    ("Metadata/Monsters/MilitaryMapBoss/IvoryTempleMilitaryBoss1", "EASIvoryTempleMilitaryBossFireCloneWall"):
        'cleave_projectile_01',
    ("Metadata/Monsters/MilitaryMapBoss/IvoryTempleMilitaryBoss1Standalone", "EASIvoryTempleMilitaryBossFireCloneWall"):
        'cleave_projectile_01',
    ("Metadata/Monsters/AtlasMemory/FragmentOfIgnorance/FragmentOfIgnoranceSTANDALONE", "FragmentOfIgnornaceCorridorBlast"):
        'beam_barrage_01',
    ("Metadata/Monsters/AtlasMemory/FragmentOfIgnorance/FragmentOfIgnorance__", "FragmentOfIgnornaceCorridorBlast"):
        'beam_barrage_01',
    ("Metadata/Monsters/AtlasMemory/FragmentOfIgnorance/FragmentOfIgnoranceSTANDALONE", "FragmentOfIgnornaceMeteorArena"):
        'meteor_maze_01',
    ("Metadata/Monsters/AtlasMemory/FragmentOfIgnorance/FragmentOfIgnorance__", "FragmentOfIgnornaceMeteorArena"):
        'meteor_maze_01',
    ("Metadata/Monsters/LegionLeague/LegionVaalCultistSergeantMelee", "LegionVaalSoulrend"):
        'janus_spell_projectile_01',
    ("Metadata/Monsters/LegionLeague/LegionVaalCultistSergeantMeleeSpectre", "LegionVaalSoulrend"):
        'janus_spell_projectile_01',
    ("Metadata/Monsters/LegionLeague/LegionVaalCultistSergeantMeleeStandalone", "LegionVaalSoulrend"):
        'janus_spell_projectile_01',

    # Movement, summoning and explosions.
    ("Metadata/Monsters/BeehiveBehemoth/BeehiveBehemothBoss", "EGSwampBehemothWarp"): 'teleport_01',
    ("Metadata/Monsters/BeehiveBehemoth/BeehiveBehemothBoss", "SwampWarp"): 'teleport_01',
    ("Metadata/Monsters/BeehiveBehemoth/BeehiveBehemothBossStandalone", "EGSwampBehemothWarp"): 'teleport_01',
    ("Metadata/Monsters/BeehiveBehemoth/BeehiveBehemothBossStandaloneAllFlame", "EGSwampBehemothWarp"): 'teleport_01',
    ("Metadata/Monsters/BeehiveBehemoth/BeehiveBehemothBossStandaloneAtlasUber", "EGSwampBehemothWarp"):
        'teleport_01',
    ("Metadata/Monsters/LeagueAzmeri/BeehiveBehemoth", "EGSwampBehemothWarp"): 'teleport_01',
    ("Metadata/Monsters/LeagueHeist/NPCAllies/HeistDetector1", "EASHeistGiannaDisappear"): 'transform_01',
    ("Metadata/Monsters/LeagueHeist/NPCAllies/HeistInterrogator1", "EASHeistGiannaDisappear"): 'transform_01',
    ("Metadata/Monsters/LeagueHarvest/Green/HarvestDevourerT3", "GTHarvestDevourerSummonShroomRing"): 'summon',
    ("Metadata/Monsters/LeagueExpedition/Zombies/ExpeditionZombieLargeExplodeOnDeath", "GSExpeditionZombieOnDeath"):
        'death_explosion_01',

    # Skills whose GrantedEffects.Animation is NULL: the client has no row to ask the .act for and plays nothing at
    # all (Brutus' chain hook and ground slam, live 2026-12-04; his spiked ground carries SpellAreaOfEffect and plays).
    # The same Brute.ao/rig.amd serve every variety below; Act6To8Driver.CastAction sends this clip after its 0x1ab.
    ("Metadata/Monsters/Brute/BossBrute", "BrutusHook"): 'spellcast_chain_out',
    ("Metadata/Monsters/Brute/BossBrute", "BrutusGroundSlam"): 'groundslam2',
    ("Metadata/Monsters/Brute/BossBruteStandalone", "BrutusHook"): 'spellcast_chain_out',
    ("Metadata/Monsters/Brute/BossBruteStandalone", "BrutusGroundSlam"): 'groundslam2',
    ("Metadata/Monsters/Brute/BossBruteGAUNTLET", "BrutusHook"): 'spellcast_chain_out',
    ("Metadata/Monsters/Brute/BossBruteGAUNTLET", "BrutusGroundSlam"): 'groundslam2',
    ("Metadata/Monsters/Brute/MapBossBrute", "BrutusHook"): 'spellcast_chain_out',
    ("Metadata/Monsters/Brute/MapBossBrute", "BrutusGroundSlam"): 'groundslam2',
    ("Metadata/Monsters/Brute/MapBossBruteStandalone", "BrutusHook"): 'spellcast_chain_out',
    ("Metadata/Monsters/Brute/MapBossBruteStandalone", "BrutusGroundSlam"): 'groundslam2',
    ("Metadata/Monsters/Brute/MapBossBruteStandaloneAtlasUber", "BrutusHook"): 'spellcast_chain_out',
    ("Metadata/Monsters/Brute/MapBossBruteStandaloneAtlasUber", "BrutusGroundSlam"): 'groundslam2',
    ("Metadata/Monsters/Brute/MapBossBruteShaper", "BrutusHook"): 'spellcast_chain_out',
    ("Metadata/Monsters/Brute/MapBossBruteShaper", "BrutusGroundSlam"): 'groundslam2',
    ("Metadata/Monsters/Brute/EndlessLedge2BossBrute", "BrutusHook"): 'spellcast_chain_out',
    ("Metadata/Monsters/Brute/EndlessLedge2BossBrute", "BrutusGroundSlam"): 'groundslam2',
    ("Metadata/Monsters/Brute/MapBossBrutePantheon", "BrutusHook"): 'spellcast_chain_out',
}

def main():
    var = {r["Id"]: r for r in clientdb.table("MonsterVarieties")}
    out, missing = {}, []
    for (vid, effect), clip in sorted(DECISIONS.items()):
        variety = var.get(vid)
        if variety is None:
            missing.append((vid, effect, "no such variety"))
            continue
        ao = (variety["AOFiles"] or [None])[0]
        amd = oc.amd_of(ao) if ao else None
        anims = oc.amd_animations(amd) if amd else None
        if not anims:
            missing.append((vid, effect, "no rig animations"))
            continue
        hits = [(i, a) for i, a in enumerate(anims) if a["name"] == clip]
        if len(hits) != 1:
            missing.append((vid, effect, f"{clip} appears {len(hits)} times"))
            continue
        i, a = hits[0]
        out.setdefault(vid, {})[effect] = {
            "clip": clip, "index": i, "length": a["length"], "loop": not a["once"],
        }

    text = json.dumps(dict(sorted(out.items())), ensure_ascii=False, indent=1) + "\n"
    if "--check" in sys.argv:
        current = open(OUT, encoding="utf-8").read() if os.path.exists(OUT) else None
        if current != text:
            raise SystemExit(f"{OUT} is out of date; run without --check to rewrite it")
        print(f"up to date: {len(out)} varieties, {sum(len(v) for v in out.values())} skills")
        return
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(f"wrote {OUT}: {len(out)} varieties, {sum(len(v) for v in out.values())} skills")
    for vid, effect, why in missing:
        print(f"  skipped {vid} {effect}: {why}")


main()
