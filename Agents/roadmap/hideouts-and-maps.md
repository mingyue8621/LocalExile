# 路线图：藏身处、制作台与地图

属于 [路线图索引](../Roadmap.md)；这个区域已经能用的功能见 [status/hideouts-and-maps.md](../status/hideouts-and-maps.md)。
条目沿用路线图的优先级分组，同一组内大致按优先级排列。

## 1. 体验优化

园艺台的摆放、原生配方浏览与物品配方的执行路径（定向/亲和重铸、增幅、词缀转换、原子化的生命之力付款）都已实现；
见状态文档与 protocol/21-hideouts.md。
剩下的丰收配方（势力、堆叠兑换、命运卡、宝石透镜、腐化地图与品质附魔）在等各自的前置系统。
丰收还差什么：轮作的阶级升级、精炼师交易的作物、自然恩赐的幸运制作，以及丰收圣甲虫的权重；几个客户端上的疑问
（作物开始之后提取器／灌溉器的状态顺序、种子落在哪），以及实机抓到的 Oshabi 灵魂树与首领状态序列（Sacred 之后三色的
顺序——此处目前按随机处理，以及根墙的 TriggerableBlockage 是否按"被阻挡"发送）；AtlasNode 158 `OshabiBoss` 的完成判定
（`HarvestLeagueBoss` 没有 `Bosses_MonsterVarietiesKeys`，所以 AtlasProgress 永远判不了它完成）；打开 Atlas 的
RandomContent 节点（MapDeviceRecipes 74-89，其 RecipeItems 放的是占位 3920）才能进到 Overgrown Grove；
`map_harvest_%_chance_for_faridun_seed`（Mirage 区域）在 3.29 的数据来源；Oshabi 的 Sacred Suffering 地面与藤蔓传送；
以及势力、兑换、命运卡、宝石透镜、腐化地图与附魔这些配方。
Harvest, what is left: Refiner's Bargain's crops, Nature's Favour's lucky crafts and the Harvest-scarab weighting; the
Harvest, what is left: Refiner's Bargain's crops; the
client questions (the Extractor/Irrigator state sequence after a crop starts, where seeds sit and what clears a hatched seed's plant; the crop label's button sends C→S 0x0275 with the Irrigator's id, which has no handler), and Oshabi's soul tree and boss state sequence captured live (the order of the three colours after
Sacred, random here, and whether a Root Wall's TriggerableBlockage is sent blocked); opening
the Atlas RandomContent nodes (MapDeviceRecipes 74-89, whose RecipeItems hold the placeholder 3920) to reach the
Overgrown Grove; Oshabi's Sacred Suffering
ground and vine teleports; the recipes for influences, exchanges, divination cards, gem lenses, corrupted maps and
enchants.

### 切换藏身处模板
Harvest attacks need live checks for party telegraphs, Brambleback's enrage duration and the Devourer's emergence radius.

### Switching hideout templates

- **已知：** Helena 现在站在 Niko 的画面右侧，并打开 HideoutSelectionWindow（0x7b kind 0x22）。
  已拥有的列表里包含默认的 Lush Hideout。
  [21](../docs/protocol/21-hideouts.md)。
- **入手：** 逆向出选择请求，持久化所选模板，并让 /hideout、玩家按键与传送门都用它。

普通制作台的有效配方、解锁以及背包/个人仓库付款都已实现（见状态文档与 protocol/21-hideouts.md）。
被停用的遗留配方、地图装置配方与其他专用制作台与普通制作台是分开的。
The ordinary crafting bench supports active recipes, plaque unlocks and payment from the inventory or personal stash.
The Catacombs and Ancient Pyramid plaques showed the named unlock banner on 3.29.3c ([bench protocol](../docs/protocol/21-hideouts.md)).
Disabled legacy recipes, map-device recipes and other specialised crafting stations are separate from the ordinary
bench.

## 2. 世界

### 地图与图鉴（3.29）
### Betrayal

Verify Jun's pre-fight marker on split terrain. Its offset can cross a wall while the convoy trigger stays reachable.
Check both players' loot labels when Game reloads between a shared chest opening and its drops appearing.
Check leader drop rates by rank and Ruthless area-level rounding against 3.29 observations.
Compare successor tie breaks, offer rates, dealer prices and stock, trap frequencies and timed
crafting budgets with retail observations. Check the per-rank supplies for Haku, Cameria and the
ten Ruthless Research gambles. Compare cart escape routes, Research loss thresholds, healing target selection,
guard wave frequency and the spread of member mortar shots against recordings.
Compare Catarina's life gates, grave groups, edge inclusion, rune charge time, pillar width and attack cadence with recordings.

### Maps and the Atlas (3.29)

- **已知：** 3.29 的规则与 20 个通用地图基底（`MapKeyTier1` …… `MapKeyTier16` 以及四个特殊的）在
  [game/maps.md](../docs/game/maps.md) 里。
  通用 `MapKeyTierN` 物品、`MapKeys.dat` 档位、MapKey 组件、默认图鉴布局与基础地图掉落都已实现；见状态文档。
  原生图鉴面板/进度与地图仓库尚未实现。
- **入手：** 图鉴的保存进度（已完成节点、相邻解锁、点数发放）与图鉴图谱校验；虚空石；地图仓库页签的布局（18 A5）；
  官方掉落池。
- **完成标准：** 地图能按 3.29 的方式掉落、存储与运行，图鉴能显示并保存进度。
- Live checks remaining for a party entering the Depths from a completed pit, a fresh Polaric Void with
  Twice Tempted and Paranormal Meeting, and Inspired Learning after a Mirage Archer kills a rare monster.
- Flask meteors passed a solo Ziggurat run with a mercenary. Party coverage for companion hits remains open.
- **Port:** both chains of a Twinned Unravelling Horror now finish independently.
  The 2 s transformation matches `monster_takehit`'s 2000 ms emerge clip (index 8); live realm timing
  remains unverified.
- **Boss placement** now follows the markers in Precinct, Whakawairua Tuahu, Olmec's Sanctum and The Coward's Trial.
  See [map encounters](../docs/game/maps.md#in-this-server-today). The Ancient Seal interaction remains to be checked.
  Olmec's four wing pairs and ordinary late arrival passed live with the route fix on production `48530ee95e`.
  The narrow arrival/guardian-kill publication race and wing resurrection checkpoints remain separate follow-ups.

- **Known:** the 3.29 rules and the 20 generic map bases (`MapKeyTier1` … `MapKeyTier16` and four special ones) are in
  [game/maps.md](../docs/game/maps.md).
  Generic `MapKeyTierN` items, `MapKeys.dat` tiers, Atlas saved progress (`0x01a3`/`0x01a4`), 4-slot Voidstones, Maven
  witnessing/Crucible, Eldritch influence/Altars/28-map trackers, Zana/Eagon Memory Tears, Astrolabes/Shaped Regions,
  Memory Vaults, 3.29 Atlas Anomalies, and all nine Atlas Books of Skill are implemented (offline verified); see Status.
- **Eater pack/altar follow-ups:** Tentacle Mass/Livewire, Thrall and Arthropod combos, Regurgitated Relics,
  general influenced item rolls, and live checks of pack counts, altar limits and HardMode pools.
- Check shared Eater progress across invitation milestones with multiple eligible accounts.
- **Atlas balance**. Compare pit odds, Natural Selection, guard sulphite, Doomed Spirits, Mortal fragments
  and improved Offering weights against recorded runs. Weapon and Hypnotic Eye Jewel troves belong to
  Kurgal's faction. His own boss room is in Delve, so the split between the two Depths bosses is an estimate.
  Check dagger Ruin stacks, guard family odds and unique side area probabilities against captures.
- **Known:** Standard catch-up was checked live with a carried Voidstone. Check the upper tier cut-off for unique
  maps against a low-tier retail completion.
- **Known:** the [Shaper Guardian arenas](../docs/game/maps.md#shaper-guardians) run their hazards and adds.
- **Atlas anomalies**. Compare discovery rates, Cadiro's stock and prices, Ventor's Lockpick odds, gift
  pools, Court of Chaos tier and quality weights, Lake reflections and safehouse invitations with recorded runs.
- **Open:** Restore God's Chosen and The Hallowed Husk in the Shaper's Nexus once the Sceptre phase change works.
- **Start:** verify the remaining Act 11 Atlas storylines in game, including Maven's Crucible and boss fight;
  the map stash tab's layout (18 A5); unique maps' own mechanics (Grandmaster build fidelity,
  Mao Kun pirate conversion and ghost damage rewards,
  The Apex Assembly's own arm skills, the Synthesis mods' ambush chests and veiled drops); official drop pools.
- **Open:** Nightmare Maven follower, rune placement and Shaper apparition timing and projectile acceleration.
- **Done when:** maps drop, are stored and run the 3.29 way, and the Atlas shows and saves progress live.

### 藏身处：装饰、编辑与地图装置
### Idols: what the side panel leaves out

- **Known:** the `idols` mod works with the map device's storage grid as the Idol inventory ([Idols](../docs/game/idols.md)).
  The client's own Idol inventories (three loadouts of up to 32 cells) have no panel in the 3.29.3 clients.
- **Start:** the slots unlocked by Atlas objectives (`MapRelicInventoryLayout`, league quest flags `AtlasIdolSlotsUnlocked1` to `6`);
  the Ruthless versions of two unique Idols;
  refusing Atlas passive allocations on the server while the tree is hidden; drop rates from recorded play.
- **Done when:** a later client build with an Idol panel shows the three loadouts, or the items above work in the side panel.

### Legion: live-client tuning and Enshrouding Crystals

- **Known:** the monolith, rewards, scarabs, Atlas passives and the Domain of Timeless Conflict are built
  ([Legion](../docs/game/legion.md)). Client checks cover scarab inputs, breakouts, drops and crystal redemption.
  Earlier logs show Lioneye's volleys and fire circle and Aukuna's thrusts. Party visuals still need verification.
  The Enshrouding Crystals drop from the Generals in maps (no Domain roll); the 3% General gem chance is ESTIMATED.
- **Start:** check crystal dismissal on controllers, calibrate power and rarity weights, then
  faction-vs-faction fighting and Domain rewards. Verify Legion sequences in parties and tune the estimated
  Imperial Banner bonuses against retail.
- **Done when:** the monoliths, scarabs, Domain and crystals match the real client.

### Hideouts: decorations, editing and the map device

- **已知：** Lush Hideout 可用：传送、传送点、仓库、Nessa、Edit 按钮与地图装置：槽位、
  Activate 以及六个通往地图的传送门（[21](../docs/protocol/21-hideouts.md) §5）。
  它的装饰数据（`data/hideouts.json`）列出每个装饰件的类型与模型。
  夺宝柜已摆放并打开其原生存储窗口；契约/蓝图转移需要另行处理。
  移动/旋转已安装的家具与 NPC 现在通过 C→S 0x5b 按角色/模板保存。
  地图装置、Nessa 与仓库已实机核对，包括重连后位置被恢复。
  其他已安装物件使用同一套处理逻辑；它们在编辑器里的具体交互需要人工核对。
  装置编辑通过 0x161 重建原生可行走性，并在保存位置替换服务端足迹。
  小型装置脚底逃逸与走过它原位，已在真实客户端核对。
  NPC 与功能性家具现在通过同一份注册表使用继承的 OT 足迹与静态模型外壳。
  传送点与掉落保持可通行。大型时装模型与贴墙布局要单独核对。
  所有受支持的 NPC 类型的保存/重进持久化与碰撞逃逸都有自动化覆盖。
  开发用 `/statue` 命令会在玩家处创建一个任意 MonsterVarieties 行的石制怪物雕像，并按角色/模板保存；
  C→S 0x0209 以同样方式替换被指向的藏身处怪物。雕像会播放待机动作，进入时重建。
  见 [21](../docs/protocol/21-hideouts.md) 的 Monster Statue。
- **入手：** 把其余装饰做出来（`HideoutObject`，各类型的组件来自 data/object-types.json）；编辑模式的摆放/移除与外观报文；
  地图：出生点、回程传送门、碎片与装置配方以及地图词缀；
  `An Audience With The King` 已经能打开虚无之核（其他碎片仍然无效）。
  个人模板选择与登录到所选家宅已实现（见状态文档）。
- **完成标准：** 藏身处看起来与真实版本一致，能编辑并保存，地图能从它的装置里开。
- **Known:** the Lush Hideout works: travel, waypoint, stash, Nessa, the Edit button and the map device: slots,
  Activate and six portals into the map ([21](../docs/protocol/21-hideouts.md) §5).
  Its decoration (`data/hideouts.json`) lists every doodad with its type and model.
  Moving/rotating installed furniture and NPCs now saves per character/template through C→S 0x5b.
  In-place variations (`0x02bc`), mirroring (`0x01bf`), `0x5d` reclaim, and singleton station/NPC placement passed
  live in 3.29.3d; Harvest skin craft and `0x0213` base map device imports remain for targeted live checks.
  The map device, Nessa and stash were checked live, including restored positions after reconnect.
  Live checks remain for guests using moved station skins and for waypoint and bench resets during a visit.
  Kingsmarch boundaries, queued configuration changes and unchanged-state publication have regression coverage (#1754).
  A retail comparison of the Kingsmarch wharf edge and a live check of building collision for late joiners remain.
  Per-item disenchant costs and the Orichalcum pickup sound and crew timing still need live verification.
  Other installed objects use the same handler; their individual editor interactions need manual verification.
  The seed 1 floor check covers 103 generated hideouts. Verify portal access on the three capture-only layouts when available.
  Device edits rebuild native walkability through 0x161 and replace the server footprint at the saved position.
  Live-verify entry hydration order (`0x0018`/`0x01a0`/`0x0021`/`0x0231`), `HideoutRules` (row 17) replacement/reversion,
  Tree Map Device shuffled portal coordinates, Brequel `0x2eb4` late-join replay, and Delve shard flight settle timing.
  Small-device underfoot escape and walking across its former position are verified in the real client.
  NPCs and functional furniture now use inherited OT footprints and static-model hulls through one registry.
  Waypoints and loot remain passable. Check large MTX models and wall-adjacent layouts separately.
  Save/reentry persistence and collision escape for all supported NPC types have automated coverage.
  The dev `/statue` command creates a stone Monster Statue of any MonsterVarieties row at the player and
  saves it per character/template; C→S 0x0209 replaces a targeted hideout monster the same way. The
  statues play their idle and are recreated on entry. See [21](../docs/protocol/21-hideouts.md), Monster Statue.
- Buried Sentinels still need retail timing for tag beams, empowerment scaling and reward rolls.
- Check the reported permanent Trialmaster freeze with the original modifiers. Both stops ended in solo tests.
  Multiple active challengers still fight at the altar. Verify shared travel and settlement before moving parties.
- Client clips establish Trialmaster contacts. The rotation, spear pulse interval and round prize
  weights still rely on estimates. The boss pool has 203 observations across two older versions.
  Room Vial weights are known. Measuring their absolute chance needs runs with every room tier recorded.
- **Start:** live-verify custom decoration placement/reclaim/reset (`0x59`/`0x5a`/`0x5d`/`0x5e`), `/save_hideout`,
  music box visitor/guild/import playback (`0x255`/`0x0213`), Item Display Case (`0x67`/`0x68`) and Horticrafting `0xf9`, plus default non-station doodads;
  maps: retail calibration of Resplendent Tempest placement/decay and Wildwood Wisp selection/scaling;
  live checks of the Act 7 Trialmaster introduction and party re-entry at both campaign altars;
  retail calibration for Ultimatum density, hazard placement, remaining boss contacts and reward weights;
  measure frame times near the Trialmaster after a capture trial with a rendered client,
  check both architect icons on a late join and their removal on a kill or timeout,
  compare Alva’s dialogue, return portal placement and early party departures with retail,
  calibrate Alva’s one-entry fallback, cache and Vial odds, normal Sadist’s Den possession count,
  wall volleys, phantasm count and shield per sacrifice,
  Betrayal board calibration,
  and retail calibration of Essence enhancement scaling (#505);
  Bestiary follow-up: the recipes' two unlock groups (BestiaryRecipes `Achievements`), exact red-beast weights and
  party capture rules, Craiceann's path order, phase timing and minion selection. Check the burrow seal
  and the drain against a retail capture of the pool, and whether the cave's teleport3disabled ever opens.
  Check the boss's SpellAreaOfEffectFire animation and pair the croaker's leap with its landing damage.
  Torment spirits' and Grips' skills (#1129);
  Harbinger follow-up: The Beachhead unique map (`HarbingerPortal` boss encounter, Harbinger unique piece drops,
  puzzle-grid assembly and Harbinger Scroll upgrades);
  `An Audience With The King` opens the Crux; Simulacrum has arena selection and a wave controller.
  Simulacrum's native reward/fog presentation, specialised boss behaviour and full clear need verification (reward
  pacing now uses one reward per active type per full wave).
  Personal template selection and login to the selected home are implemented (see Status).
- **Done when:** the hideout looks like the real one, can be edited and saved, and maps can be run from its device.
