# 状态：环境搭建、工具与测试

属于 [状态索引](../Status.md)；这个区域接下来要做什么见 [路线图](../roadmap/setup-and-tooling.md)。

## 已实现（已用真实客户端验证）

- 3.29.3c 客户端：登录、角色、城镇、背包与仓库、时装、击杀、物品、药剂与技能、传送点与区域切换、NPC 与商店、
  藏身处、聊天与重登（2026-11-08 实机跑通）。
  移植工具：`scripts/re/port`、`PortMap.java`；文档：[工具](../docs/re/tooling.md) §11。
- 一步从 GGPK 解包游戏数据：`scripts/dev/extract-data.ps1`（由 `live.ps1` 每次启动时运行，`-NoExtract` 可跳过）
  会重新生成每个缺失、或清单版本已变化的数据文件（版本戳记在 `data/extract-stamps.json`），
  Gateway 启动时会对任何缺失文件警告一次。
  代码：`scripts/dev/extract-data.ps1`、`GameDataFiles.cs`。
  文档：[GettingStarted](../GettingStarted.md) 第 7 步。
- 服务端不需要 `Client/` 也能跑：等级生成与 Phrecia 图谱校验读 `data/game-files.zip`（它们要读的每种类型的全部文件），
  HNC mask 与 GGPK root hash 来自 `data/client-constants.json`，运行时不需要 Node。
  `live.ps1` 在每次启动客户端前刷新 root hash，因为 GGPK 里的网关列表会改变它。
  代码：`scripts/re/game-pack`、`GamePack.cs`、`ClientConstants.cs`。
- 玩家发布包，手动启动：一个 workflow 构建带自包含 zip 的草稿，`LocalExile.exe` 让玩家在没装 SDK、Python 或 Node 的机器上
  从客户端走到游戏里（给图形界面用 `--json`）。
  已构建并在某台 PC 的客户端上核对过解包；第一次完整客户端运行是维护者对首版草稿的核对。
  代码：`src/LocalExile`、`scripts/release`、`.github/workflows/release.yml`。
  文档：[发布](../docs/dev/releases.md)。
- 本地补丁服务端：客户端永远不会联系官方补丁服务器。
  代码：`GameServer.Patch`。
  文档：[01](../docs/protocol/01-login.md) §1、[GettingStarted](../GettingStarted.md) 第 6 步。
- 开发用账号服务：注册、登录、创建角色、列出全部账号（TCP 上的 JSON 行）。
  代码：`GameServer.Host`、`GameServer.DevClient`。
  文档：[dev-server.md](../docs/dev-server.md)。
- 给外部工具（例如桌面启动器）的钩子：`live.ps1 -Stop`（也可配 `-Only` 或 `-NoClient`）、
  `live.ps1 -ClientOnly -Walkmaps`（对着已运行的服务端起客户端与其行走地图录制器）、
  Gateway 的 `commands` 与 `values <kind>` 模式（它的聊天命令、参数类型与取值，以 JSON 行输出）、
  它的 `crafter` 模式与 `/item_give`（物品制作器的基底、词缀池与英文属性描述，以及它合成的物品：
  [item-crafter.md](../docs/dev/item-crafter.md)）、它的 `labyrinth [yyyy-mm-dd | seed]` 模式
  （某一天的四座迷宫：房间及其地图位置、连接与秘密，`LabyrinthDay.Listing`），以及开发宿主的 `accounts`。
  已在真实环境核对：`-Stop` 结束一个由 `dotnet watch` 托管、正在被观察的 Gateway、每种参数类型的取值，
  以及从真实存档数据库读出的账号列表。
  代码：`scripts/dev/live.ps1`、`Program.Completions.cs`、`ChatCommands.cs`、`GameSession.cs`。
  文档：[GettingStarted](../GettingStarted.md) 第 10 步、[10](../docs/protocol/10-chat-and-commands.md) §4、
  [dev-server.md](../docs/dev-server.md)。
- Gateway 热重载，默认开启（`live.ps1 -NoHotReload` 关闭）：Gateway 跑在 `dotnet watch` 下，会把保存的代码改动用在实际运行的
  服务端上；`HotReload.cs` 会记录每次应用的改动，并在聊天里告知玩家：某次保存开始了重载、何时应用、编译失败时
  （前三个错误，来自 `dotnet watch` 的输出）、改动没有带来任何变化时，以及该改动需要重启时。
  实机（客户端在游戏内且未掉线）：Gateway 改动 9 到 18 秒内应用（其中就有 Burning Arrow 的修复），Core 改动 0.08 秒，
  两个文件一起保存算一次重载，保存出错的代码会保留旧代码并列出错误（5 个显示为 3 个 +「还有 2 个」），随后修复被应用。
  删除成员会让 Gateway 按预期重启；在 `-NoHotReload` 之间来回切换会停掉还在加载中的 Gateway。
  错误行的解析有单元测试（`HotReloadTests`）。
  代码：`scripts/dev/live.ps1`、`HotReload.cs`。
  文档：[GettingStarted](../GettingStarted.md) 第 10 步（热重载）、[实机测试](../docs/dev/live-testing.md)。
- 客户端控制能区分显式的密码登录与记住密码的原生表单提交。
  替换密码会清除将要发出的已保存凭据标记，并保留「记住密码」偏好。
  记住密码表单的回归测试通过正常 Auth 走到角色选择；已保存登录的保留则是用 mock 验证的。
  代码：`scripts/dev/client-control.js`、`scripts/dev/test-client-login-writer.cjs`。
  文档：[客户端控制](../docs/dev/client-control.md)。
- The 3.29.3c client: login, characters, town, inventory and stash, cosmetics, kills, items, flasks and skills,
  waypoints and transitions, NPCs and shops, the hideout, chat and relog (live run, 2026-11-08). Both 3.29.3c builds
  work with the same code: the release (build 327984) and the 3.29.3.5 hotfix (build 328126; login, zones, combat,
  items and waypoints live 2026-11-09). 3.29.3d (build 328228) runs with the same code too: login, a new character,
  The Twilight Strand and a resync on a headless client, then the same character on 3.29.3.5 (2026-11-11).
  The live scripts (`scripts/re/frida`, the walk-map recorder) hold the release's data addresses and where each
  sits in the hotfix and in 3.29.3d: the component checker names all 537 component parts of 50 objects on both
  (2026-11-11; with the release's addresses alone it named 49 on the hotfix).
  Only the builds listed in `ClientBuilds.cs` run, each recognized by its
  executable's hash; any other is refused (the launcher's `check`, Auth's `keygen` and `patch` and the constants
  extraction on real 3.29.3.5, 3.29.3d and 3.29.3b executables, 2026-11-11).
  Port tools: `scripts/re/port`, `PortMap.java`; the hash-pinned network manifest reproduces selected branches and
  field/data references across 3.29.3b/c/hotfix/d, with whole-program comparator exceptions explicitly unresolved.
  Docs: [tooling](../docs/re/tooling.md) §11 and its network contract evidence.
- Game data extracted from the GGPK in one step: `scripts/dev/extract-data.ps1` regenerates each data file that is
  missing or whose manifest version changed (stamps in `data/extract-stamps.json`); `live.ps1` runs its `-Servers`
  entries (`game-files.zip`, the GGPK root hash) on every start (`-NoExtract` to skip), the full manifest is the
  maintainer's input to `client-sql.ps1 diff`, and the Gateway warns once at startup about any missing file.
  Each game pack build uses its own temporary archive, so an interrupted build cannot block the next one.
  Code: `scripts/dev/extract-data.ps1`, `GameDataFiles.cs`.
  Docs: [GettingStarted](../GettingStarted.md) step 7.
- The servers run without `Client/`: level generation and the Phrecia graph check read `data/game-files.zip` (every file
  of the types they read), the HNC mask and GGPK root hash
  come from `data/client-constants.json`, and Node is not needed
  at run time. `live.ps1` refreshes the root hash before each client start,
  because the gateway list in the GGPK changes it.
  Code: `scripts/re/game-pack`, `GamePack.cs`, `ClientConstants.cs`.
- Player releases, started by hand: a workflow builds a draft
  with a self-contained zip, and `LocalExile.exe` takes a player
  from the client to the game with no SDK, Python or Node installed (`--json` for a GUI).
  Built and its extraction checked on a PC's client;
  the first full client run is the maintainer's check of the first draft.
  Code: `src/LocalExile`, `scripts/release`, `.github/workflows/release.yml`.
  Docs: [releases](../docs/dev/releases.md).
- Steam's 3.29.3c (the release and 3.29.3.5, loose `Bundles2\`) as the client: data extraction, `live.ps1` and the
  player launcher take either layout, and the client runs in standalone mode without Steam (`LooseFilesPatch` in
  `Game.patched.exe`); login, character select and entering the game live 2026-11-11 (3.29.3.5) and 2026-11-12 (the
  release, through the launcher). The 942 tables of both decode identical to the standalone 3.29.3.5 client's.
  Code: `ClientFiles.cs`, `LooseFilesPatch.cs`. Docs: [GettingStarted](../GettingStarted.md) "What you need", step 5.
- Local patching server: the client never contacts the official patch servers. A GGPK whose root hash is zero (the
  client then always patches and times out at "Checking resources") gets one on each start (`root-hash --repair`).
  Code: `GameServer.Patch`, `GgpkMaintenance.RepairRootHash`.
  Docs: [01](../docs/protocol/01-login.md) §1, [GettingStarted](../GettingStarted.md) step 6.
- Dev account service: register, log in, create characters, list every account (JSON-lines over TCP).
  Waypoint's Accounts tab uses it to register accounts and create characters. Code: `GameServer.Host`.
  Docs: [dev-server.md](../docs/dev-server.md).
- Hooks for outside tools such as the desktop launcher: `live.ps1 -Stop` (also with `-Only` or `-NoClient`),
  `live.ps1 -ClientOnly -Walkmaps` (the client and its walk-map recorder against running servers), the
  Gateway's `commands` and `values <kind>` modes (its chat commands, their argument kinds and values, as JSON lines),
  its `crafter` mode with `/item_give` (an item crafter's bases, mod pools and English stat descriptions, and the item
  it composed: [item-crafter.md](../docs/dev/item-crafter.md)), its `labyrinth [yyyy-mm-dd | seed]` mode (a day's four
  Labyrinths: rooms with their map positions, connections and secrets,
  `LabyrinthDay.Listing`), and the dev host's `accounts`.
  Checked on a real setup: `-Stop` ending the servers, every argument kind's values, and
  the account list from the real save database.
  Code: `scripts/dev/live.ps1`, `Modules/Core/Game/Player/Completions.cs`, `ChatCommands.cs`, `GameSession.cs`.
  Docs: [GettingStarted](../GettingStarted.md) step 10, [10](../docs/protocol/10-chat-and-commands.md) §4,
  [dev-server.md](../docs/dev-server.md).
- No compiling in game, and hot reload for modules and mods only: every build precompiles the servers, modules and mods
  to machine code (crossgen2 after the compiler, Debug and Release alike, `Directory.Build.targets`), and each module or
  mod version loads into a context that keeps it (precompiled code is used only there) with every method compiled
  before its `Load`. The servers restart instead of hot reloading (`live.ps1` no longer runs `dotnet watch`).
  Bench (200 monsters): run-time compiles on an area entry 10,966 to 1,851 and on a first Righteous Fire 1,500 to 307;
  what is left is the framework's generic code used with framework types only. A reloaded version stays in memory until
  a restart.
  Code: `Directory.Build.targets`, `ModLoadContext.cs`, `scripts/dev/live.ps1`.
  Docs: [live testing](../docs/dev/live-testing.md) ("hot reload").
- Client control distinguishes explicit password login from a remembered native form submission.
  Password replacement clears the outgoing saved-credential flag and retains the Remember Password preference.
  A remembered-form regression reaches character selection through normal Auth; saved-login preservation is mocked.
  On 3.29.3d the bridge accepts LECE 1.6.0's inline hooks on the socket writer and the instance send;
  3.29.3c (release and 3.29.3.5 hotfix) does not.
  Code: `scripts/dev/client-control.js`, `scripts/dev/test-client-login-writer.cjs`,
  `scripts/dev/test-client-control-specs.cjs`.
  Docs: [client control](../docs/dev/client-control.md).

## 部分实现

- Linux：`live.ps1` 与 `extract-data.ps1` 能在 PowerShell 7 下运行，客户端在 Proton 下运行
  （[GettingStarted](../GettingStarted.md#linux)）。已核对：解包、三套测试、带热重载的服务端，以及真实客户端登录并在海岸游玩。
  `build-release.ps1` 在 pwsh 下能构建 linux-x64 包；其启动器以原生方式配置并运行服务端。发布 workflow 会在 Windows 版旁边
  一起构建它。尚未做：`-Walkmaps`、命名客户端，以及从 Linux 发布包里起客户端。
  代码：`scripts/dev/platform-linux.ps1`。
- mod：Gateway 会把每个 `Mods/Binaries/<id>/`（一个 `mod.json` 加一个程序集，在其依赖的 mod 之后）载入它自己的
  可回收加载上下文，并在其文件夹变化时连同依赖它的 mod 一起重载；聊天里有 `/mod`、`/mod_reload`、
  `/mod_enable` 与 `/mod_disable`（后两个能跨重启保留，记在 `mod-state.txt`；运行中的 Gateway 也会在启动器改写该文件后应用它）。
  mod 文件夹里的松散 `.cs` 在加载时用 Roslyn 编译，所以保存一个就会重载它；错误会进 `/mod`、日志与聊天。
  实机：把一个脚本保存进正在运行的 Gateway 的 `Mods/Binaries/` 会被载入，而写坏的改动会报告其行号。
  设置：mod 或模块的 `settings.json` 声明哪些可以调（十种类型、默认值、限制）；用户的值存放在 `data/mods/` 与
  `data/modules/`，会被校验，改动后会重载它（[modding](../docs/dev/modding.md) 的 "Settings"）。
  用户按赛季的模块在 `data/league-modules.json` 里增删，覆盖赛季自己的清单。
  赛季（[模块](../docs/dev/modules.md)）是 `Leagues/` 下的文件夹，启动时读一次：创建界面上的卡片与勾选框与真实一致，
  有一个可迁移到的父赛季、Void，以及在其 `modules.json` 里按赛季列出的模块。已删除或已结束赛季的角色无法进入。
  尚未在客户端试过：被阻挡的角色。
  丰收、夺宝（Heist）与夺宝（Delve）是带各自程序集的真实模块，可通过 `IPlayerWorld` 热重载。
  交易与组队、图鉴天赋、制作台、时装、商人、传送门与地图装置、纹身、剧情任务（QuestObjects）、藏身处编辑、
  聊天命令与传奇腰带也都是 Core 模块。游戏本身的规则是 `Game` 模块；Gateway 保留框架、游戏数据、存档与连接状态。
  NPC 选项做什么是 `npcdialogue` 模块。模块只为列出它的赛季的玩家运行，所以没有丰收的藏身处不会摆出园艺台。
  搬迁之后尚未在客户端试过。
  七个示例 mod（默认全部关闭）已搬到 [LocalExile-Mods](https://github.com/LocalExile/LocalExile-Mods)
  （2026-11-07）；Waypoint 会安装它们。发布包不带任何 mod。
  mod 只能看到 `GameServer.Modding`：聊天命令、玩家 tick、客户端消息（mod 可以接管一条）、区域生成、
  怪物被击杀，以及掉落、经验与属性修饰量；抛异常的 mod 会被记录并跳过。
  `live.ps1` 会把 `Mods\Source\` 里的工程构建到 `Mods\Binaries\`。
  实机：示例 mod 首次构建后，运行中的 Gateway 自己就把它载入了。
  已单元测试（`ModHostTests`）：每个钩子、两个 mod 的修饰量叠加、重载会重开状态、依赖稍后到达并重载其依赖者、
  加载失败不留钩子、观察器，以及卸载后的上下文被释放。
  程序集从私有的临时磁盘副本加载，而不是可回收内存流；原始构建产物保持不被占用，回收后的上下文会释放其副本文件。
  加载器与清理的回归覆盖了这条路径。
  同样已单元测试：脚本（加载、重载、编译错误、无服务端引用、依赖、卸载）、赛季模块（回落、必需特性、可调项、
  作用域钩子）与内置模块。
  缺口：mod 替换目录里的行，以及尚未用客户端试过的钩子（掉落、经验、属性、报文）。
  代码：`src/GameServer.Modding/`、`ModHost.cs`、`ModLoadContext.cs`、`ModScripts.cs`、`ServerLeagues.cs`、`Program.Mods.cs`、
  `Program.ModuleWorld.cs`、`Modules/`、`src/GameServer.Modding/Mod.props`。
  文档：[modding](../docs/dev/modding.md)。
- One owner for an area's state, its frame (`AreaFrames`, `GameArea`): sessions only read and queue messages, and the
  frame's input phase handles them; every continuation of game code runs in the frame (its SynchronizationContext), so
  the monsters (`GameArea.Monsters`, no longer reached through a player) have no lock, only a Debug owner check. The
  frame's records about its entities are made once (`AreaDelta`) and written to every client with the frame's end: one
  id per entity on every client, the players' own actions included. Life, stats and buffs are components of the area
  (`AreaLife`, `AreaStats`, `AreaBuffs`): systems set them,
  the frame writes what changed since the frame before. The area
  is generated once (`GameEvents.AreaGenerated`) and each player enters it (`GameEvents.PlayerEntered`): its shared
  objects are written once and given to a later client as they are (`AreaObjectRecords`), a player's quest view (NPCs,
  quest objects and blockers, portals) is theirs alone (`Program.ViewOf`). Each skill keeps a stat graph over the
  player's stats (`SkillGraph`). Hit targeting, the monster AI pass, damage auras and ground-item pickups query the area
  grid (`GameArea.MonstersNear`, `InstanceGround.Within`). Not yet checked with the real client; services that reach
  into an area from another one's frame (party, trade) still do.

- Databases from SQL in git ([#734](https://github.com/LocalExile/LocalExile/issues/734),
  [databases](../docs/dev/databases.md)): `auth.db`, `characters.db`, `client.db` (the client's 941 tables, 97 MB of
  SQL, and the 14 generated files the servers read as 45 snake_case tables) and `world.db` (game content, its item and
  jewel catalogues as typed tables) are built and updated from
  `sql/` by each server at startup, one transaction per
  file, a changed merged file refused. `Config/localexile.conf` (written with the defaults
  on the first start) holds the addresses, ports and client folder. CI builds every
  database from scratch and checks the SQL; the merge names pending updates. Verified: the Gateway starting on fresh
  databases with the former seed's counts, every client table and generated file rebuilt identically, a real `saves.db`
  migrated and played on. Not yet: the generated tables
  read from `client.db` in a real-client session.
  Every reader takes the client tables by name as typed rows (`ClientTable`), the servers, the tools and the Python
  scripts (`scripts/dev/clientdb.py`) alike; no `data/tables/` path is read. The Gateway holds every client table in
  memory and builds every catalog in a fixed, logged order before it listens (`WorldLoader`, each module's
  `LoadData`), so no game action reads SQLite or loads data on first use
  ([performance](../docs/dev/performance.md), "Game data in memory"). Not yet checked in a real-client session.
  Code: `GameServer.Storage/SqlUpdater.cs`, `GameServer.Core/Tables/ClientTables.cs`,
  `GameServer.Core/Tables/ClientTable.cs`,
  `GameServer.Gateway/World/WorldLoader.cs`, `GameServer.Core/Config/ServerConfig.cs`.
- Linux: `live.ps1` and `extract-data.ps1` run under PowerShell 7 and the client under Proton
  ([GettingStarted](../GettingStarted.md#linux)). Verified: the extraction, the three test suites, the servers with hot
  reload, and the real client logging in and playing on the Coast. `build-release.ps1` under pwsh builds a linux-x64
  package; its launcher sets up and runs the servers natively.
  The release workflow builds it beside the Windows one. Not yet:
  named clients and the client from a Linux release. Linux `-Walkmaps` captures the real 3.29.3c client;
  the Strand matches in tile hash, both grids, cell heights, doodads and transitions.
  Code: `scripts/dev/platform-linux.ps1`, `scripts/walkmaps/proton.py`.
- Mods: the Gateway loads each `Mods/Binaries/<id>/` (a `mod.json` and an assembly, after the mods it depends on) into a
  load context of its own per version and reloads it,
  with its dependents, when its folder changes; `/mod`, `/mod_reload`,
  `/mod_enable` and `/mod_disable` in chat (the last two last
  across restarts, in `mod-state.txt`; a running Gateway also
  applies that file when a launcher rewrites it).
  A mod with `"leagues": "listed"` loads and runs only where a
  league lists it (`league.json` `mods`), between the modules and the
  other mods; a mod's `Leagues/` and `sql/` (world data) join the
  repository's at start; modules and mods declare `conflicts` and
  `only` (`LeagueModTests`). Live: a module rebuilt as a listed mod, its source unchanged, with a league of its own; a
  character made and played in that league got the mod's content in a map, a Standard character did not.
  Loose `.cs` files in a mod's folder compile with Roslyn when it loads,
  so saving one reloads it; errors go to `/mod`, the log and chat.
  Live: a script saved into a running Gateway's `Mods/Binaries/` loaded, and a broken edit reported its line.
  New areas: `mod.json` `"areas"` copies a game area under its own id, name and HASH16 into the level generator's
  WorldAreas and client.db, and a mod's `files/` is read before `data/game-files.zip` (`DatAppend`, `ModAreaRows`); the
  client gets the same row from the mod's LECE datpatch ([modding](../docs/dev/modding.md), "New areas"). Travel there
  requires a matching `areaRowsDigest` in the LECE 1.7.0 handshake (`LeceHandshake`).
  Gateway verifies LECE table overlays in memory and checks gameplay or full digests before area output.
  Settings: a mod's or module's `settings.json` declares what
  can be tuned (ten types, defaults, limits); the user's values
  are in `data/mods/` and `data/modules/`, checked,
  and a change reloads it ([modding](../docs/dev/modding.md), "Settings").
  A user's modules per league are added and removed in `data/league-modules.json`, over the leagues' own lists.
  Leagues ([modules](../docs/dev/modules.md)) are folders in `Leagues/`,
  read once at start: cards and check boxes as in the real create screen, a parent to migrate to, Void, and
  modules listed per league in its `modules.json`. Characters of a deleted or ended league cannot be entered.
  Not tried in the client: a blocked character.
  Harvest, Heist and Delve are real modules with their own assemblies, which hot-reload, through `IPlayerWorld`.
  Trades and parties, Atlas passives, the crafting bench, cosmetics, vendors, portals and the map device, tattoos,
  the campaign's quests (QuestObjects), hideout editing, chat commands and unique belts are Core modules too.
  The game\'s rules are the `Game` module; the Gateway keeps the framework, game data, saves and connection state.
  What an NPC's options do is the `npcdialogue` module.
  A module runs only for the players whose league lists it, so a hideout
  without Harvest places no station. Not tried in the client after the move.
  The example mods moved to [LocalExile-Mods](https://github.com/LocalExile/LocalExile-Mods) (2026-11-07), where
  `example`, `hello`, `bossloot` and `doubleexperience` were
  later removed; Waypoint installs mods. A release ships none.
  A mod reaches what a module reaches (the Gateway and Game are public; `depends` may name a module). `GameEvents` is
  the shared hook system for modules and mods. `ItemStackLimit` lets a mod change an item type's per-cell stack limit in
  the player inventory and normal grid stash tabs without changing the catalogue's stack size for loot and rewards.
  Stackable types with a Stack component only; both directions of stack limit are allowed (stacks above a lowered limit
  stay until split or moved), while full-stack conversions, card sets, special stash tabs/lockers and generated
  reward piles stay on catalogue sizes. Subscribers run before inventory/stash locks are taken, so they may read
  another store without deadlocking.
  `InstancePacks` lets them change an instance's packs before the draw.
  Mods can read reflected ailments while active and use `PlayerDeath.Cause` for deaths such as an expired Offering.
  `DropRoll.AddTransform` can use the kill or preview's random stream in registration order with existing transforms.
  Changes to `DerivedStats`, pool, source and skill subscriptions refresh the affected player stats on the next frame.
  A mod runs in every league unless it requires listing. On unload the host releases its subscriptions and switches
  (`ChatRoutes.Use`, `ExchangeRateStore.Use`). `GameServer.Modding` is only
  the loader contract and host services (`IMod`, `IModule`, `League`, the context) and depends on nothing of the server;
  `IPlayer`, `IPlayerWorld` (`Program.WorldOf`) and build imports (`CharacterBuildApi.For(mod)`)
  are the Gateway's. A subscriber that throws is logged and skipped.
  League reward chests (Incursion, Heist, Betrayal, Expedition) run `ChestDrops` as other containers do.
  The dev chat commands are the `gm-commands` mod in LocalExile-Mods; `/reload` and `/lastpackets` are the Gateway's.
  Not tried in the client yet.
  `live.ps1` builds the projects in `Mods\Source\` into `Mods\Binaries\`.
  Live: the running Gateway loaded the example mod by itself when it was first built.
  Unit-tested (`ModHostTests`): every hook, two mods' modifiers together, a reload starting the state over, a
  dependency arriving later and reloading its dependent, a failed load leaving no hook, and the watcher.
  Live (2026-11-12, #822): a rebuild of the Game module with a player in The Twilight Strand reloaded the 24 modules
  seven times in a row: at rest, in a fight, and after a death and a new entry into the same
  instance; movement went on and a buried monster rose for the new rules afterwards.
  An occupied area picks up reloaded Game rules on its next frame, and an empty instance picks them up on re-entry.
  Assemblies load from a private temporary disk copy; original build outputs remain free, and a later start removes
  the copies.
  Unit-tested: the copies' cleanup (`ModCopyTests`), user settings over the declared defaults (`ModSettingsTests`), a
  user's module changes over the leagues' lists,
  and a module lifetime's stop releasing what it owns (`ModuleLifetimeTests`).
  Missing: mods replacing catalog rows, and the hooks not yet tried with the client (drops, experience, stats, packets).
  Code: `src/GameServer.Modding/`, `ModHost.cs`, `ModLoadContext.cs`,
  `ModScripts.cs`, `ServerLeagues.cs`, `Program.Mods.cs`,
  `Modules/Core/Game/Player/ModuleWorld.cs`, `Modules/`, `src/GameServer.Modding/Mod.props`.
  Docs: [modding](../docs/dev/modding.md).

- 只读的天赋图谱工具会把钉死的 3.29.3b 拓扑与合并后的 PSG 导出为 `data/` 下的分析产物。
  解析与合并有往返、畸形输入与普通天赋树保持的自动化覆盖。
  导出器拒绝被改动过的源图谱，且从不把产物安装进客户端归档。
  这只是数据工具；Gateway 侧的消费者与原生集成仍属后续工作。
  这一独立层没有新的原生启动证据；改动客户端归档需要另行同意。
  代码：`PassiveSkillGraph.cs`、`AdditionalAscendancyGraph.cs`、`GameFileSystem.cs`、`scripts/re/passive-graphs`。
  文档：[天赋图谱数据指南](../docs/dev/passive-graph-data.md)。
- `/god` (gm-commands) sets `Player.Immune`: no damage and no life or energy shield lost to enemies or the area, and
  no execute (Oba's trove, drowning, a linked target's death, a monster's Culling Strike); the character's skill costs
  (life costs, Bladefall) still apply. Robot-checked against a lethal `/hit` (2026-12-09).

- Read-only passive graph tooling exports pinned 3.29.3c topology and a merged PSG as `data/` analysis artifacts.
  Parsing and merging have automated round-trip, malformed-input and ordinary-tree preservation coverage.
  The exporter refuses modified source graphs and never installs its output into the client archive.
  This is data tooling only; Gateway consumers and native integration remain later work.
  This standalone layer has no new native launch proof; client archive mutation requires separate agreement.
  Code: `PassiveSkillGraph.cs`, `AdditionalAscendancyGraph.cs`, `GameFileSystem.cs`, `scripts/re/passive-graphs`.
  Docs: [passive graph data guide](../docs/dev/passive-graph-data.md).

- 一台 PC 上跑多套栈与多个客户端：`live.ps1 -PortBase N` 让一个 checkout 的服务端跑在它自己的五个端口上
  （记在 `data\stack.json`；Auth 现在会把客户端送到那个 Gateway），`-Session NAME` 再起该栈的更多客户端，
  每个在自己的文件夹里、有自己的设置文件、已保存登录、`Client.txt` 与 PID 记录，`-Stop` 只停该 checkout 自己的服务端与客户端。
  `live.ps1` 停的永远是这个 checkout 自己的；非默认端口的栈从不写共享的 GGPK 网关列表。
  桥接（`--session`）会挂到自己会话的客户端，并按该客户端的连接过滤 Gateway 的聊天回复。
  已核对：21000-21004 上的一个栈与另一个 checkout 在默认端口上运行着的实机栈和客户端并存，启动、重启、停止之后，
  后者仍在正常运行；会话客户端在该栈上以自己的文件夹启动（自己的 `Client.txt`、链接的 GGPK、共享的音效库与
  经 junction 的 Streamline）。测试：`scripts/dev/test_live_client_only.ps1`（端口、会话、PID 记录、进程归属、
  GGPK 被占用时真实读取网关列表）、`test_client_control.py`（通过真实 junction 启动的真实进程）、`GgpkMaintenanceTests`。
  尚未实机见到：会话设置文件被实际使用，以及在某会话上用桥接登录（内存守护在加载时把客户端停掉了）。
  代码：`scripts/dev/live.ps1`、`scripts/dev/client_control.py`、`GatewayEndpoint.cs`。
  文档：[实机测试](../docs/dev/live-testing.md#several-stacks-and-clients)。
- Several stacks and clients on one PC: `live.ps1 -PortBase N` runs a checkout's servers on their own five ports
  (remembered in `data\stack.json`; Auth now sends the client to that Gateway), `-Session NAME` starts more clients of a
  stack, each in its own folder with its own settings file, saved login, `Client.txt` and PID record, and `-Stop` stops
  the checkout's own servers and clients. Whatever `live.ps1` stops is the checkout's own; a stack off the default ports
  never writes the shared GGPK gateway list. The bridge (`--session`) attaches to its session's client and filters the
  Gateway's chat replies by that client's connection.
  Verified: a stack on 21000-21004 started,
  restarted and stopped next to another checkout's live stack and client on the
  default ports, which kept running; a session client started in its own folder on that stack (its own `Client.txt`,
  the linked GGPK, the shared sound banks and Streamline through junctions).
  Tests: `scripts/dev/test_live_client_only.ps1`
  (ports, sessions, PID records, process ownership, the real gateway-list read while the GGPK is held),
  `test_client_control.py` (a real process started through a real junction), `GgpkMaintenanceTests`. Not yet seen live:
  the session's settings file in use and a bridge login on a
  session (the memory guard stopped the client while loading).
  Code: `scripts/dev/live.ps1`, `scripts/dev/client_control.py`, `GatewayEndpoint.cs`.
  Docs: [live testing](../docs/dev/live-testing.md#several-stacks-and-clients).

- 剧情自动化：`scripts/dev/campaign.ps1` 会在需要时启动该 checkout 的服务端（`-PortBase`），打开它自己的会话客户端
  （`-Session`，默认 `campaign`；`-Nullifier`），登录、创建一个全新角色（或继续某个角色），并通过控制桥用
  `/god immune`、传送与 `/kill` 走完任务顺序；任务进度来自任务引擎对真实击杀、拾取、物件使用与 NPC 对话的反应。
  可续跑（已完成的任务与步骤会跳过），带诊断与卡住步骤的恢复；如果其端口上的服务端不属于该 checkout、
  `Game_SAVES_DB` 缺失（除非 `-AllowDefaultSaves`）、Gateway 用在另一个存档数据库上，或同一会话上已有第二次运行，
  都会中止运行。步骤文件：第一幕（a1q1-a1q9）；后续幕的任务在其所在幕进入任务引擎之前都是「未实现」。
  开发命令 `/state`、`/kill`、`/quest_preset`、`/god immune`；`/tp` 也能找到 `/state` 报告的 id 与任务规则关注的物件。
  同一个驱动在游戏搬进模块之前实机跑过第一到第十幕与尾声；在任务引擎的第一幕上它只做离线核对
  （对着模拟服务端的跑测器测试、`test_client_control.py`、`CampaignCommandTests`）。
  代码：`scripts/dev/campaign/`、`Modules/Core/Player/Commands/Rules.Campaign.cs`、`CampaignState.cs`。
  文档：[剧情自动化](../docs/dev/campaign-automation.md)、[10](../docs/protocol/10-chat-and-commands.md)。
- Campaign automation: `scripts/dev/campaign.ps1` starts the checkout's servers if needed (`-PortBase`), opens its
  own session client (`-Session`, default `campaign`; `-Nullifier`), logs in, creates a fresh character (or continues
  one) and plays the quest order through the control bridge with `/god immune`, teleports and `/kill`; quest progress
  comes from the quest engine reacting to the real kills, pickups, object use and NPC talk. Resumable (done quests and
  steps are skipped), with diagnostics and recoveries for stuck steps; servers on its ports that are not the
  checkout's, a missing `Game_CHARACTERS_DB` (unless `-AllowDefaultSaves`),
  a Gateway on another save database and a second
  run on the same session stop the run. Step files: Acts 1-10 and the
  Epilogue (`scripts/dev/campaign/quests/`); a quest without one is
  reported "not implemented". Dev commands `/state`, `/kill`, `/quest_preset`, `/god immune`; `/tp` also finds the ids
  `/state` reports and the objects quest rules watch.
  The same driver played Acts 1-10 and the Epilogue live before the game moved into modules; on the quest engine's Act 1
  it is checked offline only (runner tests against a simulated server, `test_client_control.py`).
  Code: `scripts/dev/campaign/`, the `gm-commands` mod (LocalExile-Mods).
  Docs: [campaign automation](../docs/dev/campaign-automation.md), [10](../docs/protocol/10-chat-and-commands.md).

- 调试辅助：带时间戳的服务端日志、带堆栈的完整异常（出错的报文处理函数会点名其消息）、每条 `DISCONNECT` 行的原因、
  最近 10 次完整运行的归档日志、每条连接最后的 256 个报文（出错或无法解释的断线后打印，可导出到 `logs\packets`、
  `/lastpackets`）、`Game_TRACE` 分类、`scripts/dev/bugreport.ps1` 与 `scripts/re/frida/trace-crash.js`。
  例行外发报文的摘要使用有界后台队列；显式报文追踪保持同步。
  已单元测试（`ServerLogTests`、`PacketHistoryTests`），归档清理与 bug 报告（日志被占用、各种形式的文件名）
  用脚本核对过；用 dump 与 `trace-crash.js` 捕获真实客户端崩溃的实机运行仍待做，`trace-crash.js` 是否正确读取客户端
  接收泵也待核对。
  代码：`ServerLog.cs`、`PacketHistory.cs`、`Program.Connection.cs`、`scripts/dev/live.ps1`。
  文档：[调试](../docs/dev/debugging.md)。
- Debugging aids: timestamped server logs, whole exceptions with stack traces (a failing packet handler names its
  messages), the reason on every `DISCONNECT` line, archived logs of the last 10 full runs, each connection's last 256
  packets (printed after an error or an unexplained disconnect, dumped to `logs\packets`, `/lastpackets`), `Game_TRACE`
  categories, `scripts/dev/bugreport.ps1` and `scripts/re/frida/trace-crash.js`.
  Routine outgoing packet summaries use a bounded background queue; explicit packet tracing stays synchronous.
  Unit-tested (`ServerLogTests`), the archive pruning and the bug report (logs held open, names
  in every form) checked with scripts; a live run that catches a client crash with the dumps and `trace-crash.js` is
  still to do, and so is checking that `trace-crash.js` reads the client's receive pump right.
  Code: `ServerLog.cs`, `PacketHistory.cs`, `Program.Connection.cs`, `scripts/dev/live.ps1`.
  Docs: [debugging](../docs/dev/debugging.md).

- 轻量会话客户端：`live.ps1 -Session S` 会通过 `scripts/dev/nullifier.py` 启动每个会话客户端，它把客户端生到自己的会话文件夹里、
  放进随关闭即杀的作业对象，并注入 Frida 代理：让它的两副本互斥量变成会话本地名字（这样它永远不会占用用户客户端需要的
  `Global\PoERunMutexA/B` 两个槽位）、不让其窗口抢焦点、绝不允许它限制、移动、捕获或隐藏用户的鼠标、不装全局输入钩子、
  不注册后台原始输入，并设为低于正常的优先级与 EcoQoS；`-Nullifier` 再加上引擎自己的 Null 渲染器（不用 GPU 设备；
  代理修好了 Null 索引缓冲缺失格式的问题，那曾导致进区域崩溃）、工作集裁剪、分配器立即归还释放的内存
  （mimalloc `purge_delay=0`），以及 Null 缓冲区未用的 CPU 副本在被触碰前不提交。`live.ps1 -Agent` 会启动服务端与一个这样的客户端
  （没有记录端口段时自动挑一段）。新的会话默认使用轻量 DirectX 11 预设。
  2026-10-31 实机：两种渲染器下的登录、游玩、斜杠命令、聊天、`/tp`、传送点旅行与 `/goto`；DirectX 11 预设提交 4.3 GB、
  显存 1.7 GB；Null（精简默认值）提交 1.58 GB（之前 1.93 GB）、无 GPU 显存、城镇里约占 0.2 个核心，旅行后站立 5% 到 9%
  （普通客户端：7.5 GB、3.4 GB 显存、37%）。覆盖巡检（`nullifier-tour.py`：每一幕的城镇与一个战斗区域、第一幕 Boss 区域、
  一张地图、藏身处，以及每个战斗区域里用普通攻击打一场）在 Null 与精简默认值下通过了 27/27；开场影片会跳过（`--nologo`），
  加载画面影片会自己关闭。游戏数据库无法在多个客户端间共享：已加载的表持有进程专有的指针（无头客户端 §6）。
  离线测试：`test_nullifier.py`、`test-nullifier-mutex.cjs`、`test_client_control.py`、`test_live_client_only.ps1`。
  代码：`scripts/dev/nullifier.js`、`nullifier.py`、`nullifier-measure.ps1`、`nullifier-bench.py`、`nullifier-tour.py`。
  文档：[无头客户端](../docs/dev/headless-client.md)。
- In-game bug reporting (`/bug`, `Game.BugReports`): captures redacted local drafts with 4-character short codes,
  co-op ownership checks, per-player cooldowns, and off-frame relay submission; mods call `Game.BugReports.CaptureAsync`
  and `SubmitAsync`. Unit-tested locally; live client confirmation flow not yet verified.
  Code: `src/GameServer.Gateway/BugReport/`, `Modules/Core/Game/BugReports.cs`.
  Docs: [bug reporting](../docs/dev/bug-reporting.md).

- Cheap session clients: `live.ps1 -Session S` starts every session client through `scripts/dev/nullifier.py`, which
  spawns it in its session folder inside a kill-on-close job, with a Frida agent that gives its two-copies mutexes
  session-local names (so it never takes one of the two Global\PoERunMutexA/B slots the user's client needs), keeps
  its window from taking focus, never lets it confine, move, capture or hide the user's mouse, install global input
  hooks or register background raw input, and sets below-normal priority and EcoQoS; `-Nullifier` adds the engine's
  own Null renderer (no GPU device; the agent fixes the Null index buffer's missing format, which crashed area entry),
  working-set trimming, the allocator returning freed memory at once (mimalloc `purge_delay=0`) and the Null buffers'
  unused CPU copies left uncommitted until touched. `live.ps1 -Agent` starts the servers and one such client (port
  block picked automatically when none is recorded). New sessions default to the cheap DirectX 11 preset. Live
  2026-10-31: login, play, slash commands, chat, `/tp`, waypoint travel and `/goto` with both renderers; DirectX 11
  preset 4.3 GB commit, 1.7 GB VRAM; Null (lean defaults) 1.58 GB commit (1.93 GB before), no GPU memory, ~20 % of a
  core in town, 5–9 % standing after travel (a normal client: 7.5 GB, 3.4 GB VRAM, 37 %). The coverage tour
  (`nullifier-tour.py`: every act's town and a combat area, the Act 1 boss area, a map, the hideout, a fight with the
  default attack in each combat area) passed 27/27 under Null with the lean defaults; startup movies are skipped
  (`--nologo`) and the loading-screen movies close by themselves. The game database cannot be shared between clients:
  loaded tables hold process-specific pointers (headless client §6).
  Offline tests: `test_nullifier.py`, `test-nullifier-mutex.cjs`, `test_client_control.py`, `test_live_client_only.ps1`.
  Code: `scripts/dev/nullifier.js`, `nullifier.py`, `nullifier-measure.ps1`, `nullifier-bench.py`, `nullifier-tour.py`.
  Docs: [headless client](../docs/dev/headless-client.md).

## 尚未实现

暂无。

## 测试

游戏搬进模块时 Gateway 的测试被清空了；`tests/GameServer.Gateway.Tests` 在新测试落地前只有共享的初始化。新测试的规则见 AGENTS.md。

传送名称类对照使用一个未映射的合成目标，所以真实的 WorldAreas 数据不会改变它们的标签。
弓击恢复的对照会显式在检查输入准入之前启动其连接时钟。
这些夹具修正不会改动生产目录与共享的模块初始化器。
Arcane Might 的区域夹具从武器接触原点测量到其目标的距离。
怪物 AI 节奏测试跑在非并行集合里：它们真实的 300 ms socket 延迟上限没变，
但无关的目录加载与 GC 停顿不再在旁边同时进行。
每目标范围精度的回归会等待一次完成的扫射，而不是与持续的 Cyclone 引导抢时序。
Gateway 的测试集合现在默认串行运行，以便让真实的 socket 时限与可回收的 mod 上下文远离无关的目录加载/GC 竞争。
个别并发测试仍会跑自己的并发任务。
The three suites are `tests/GameServer.Core.Tests`, `tests/GameServer.Data.Tests` and `tests/GameServer.Gateway.Tests`.
Gateway tests cover core Gateway invariants (saves, hot reload, module/mod hosts, client builds, lockstep); `tests/` is
maintainer-only (`AGENTS.md`, contributors run local tests without committing them).

## 工具

PR 检查：扫描新增行里的隐藏文本，以及只有维护者能批准的改动文件（[docs](../docs/dev/pr-checks.md)）。
Pull request checks: a scan of added lines for hidden text, the SQL rules and a from-scratch build of every database, and
files only the maintainer approves ([docs](../docs/dev/pr-checks.md)).
PR hygiene checks the template, status entries and test budget, and flags possible unused methods for review.
The Gateway suite checks save round-trips and module cache fields. Separate checks cover docs, SQL and protected files.
PerfBench measures [juiced T16 Lockstep frames](../docs/dev/performance.md#juiced-t16-lockstep) in process.
PR hygiene checks the template, status entries and maintainer-only `tests/` policy, and flags possible unused methods.
The Gateway suite checks save round-trips and framework invariants. Separate checks cover docs, SQL and protected files.
See the [PR checks](../docs/dev/pr-checks.md) and [review checklist](../docs/dev/review-checklist.md).

用来弄明白协议的一切都在仓库里：`scripts/re/` 下的 Ghidra、Frida 与 Python 脚本，`Tools/` 下我们自己的工具，
以及第三方工具的安装方法在 [GettingStarted](../GettingStarted.md)（"Third-party tools"）。
完整的逆向环境还没有从全新 clone 重建过；缺什么就改指南。

客户端的每条网络消息都按两个方向列出，由二进制生成。
S→C：[schema.md](../docs/protocol/schema.md)，四个工厂（副本 272、世界 63、登录 27、补丁 6 个类），
各自与其工厂 switch 的显式分支数量相等。
C→S：[c2s.md](../docs/protocol/c2s.md)，副本 354、登录 28 与补丁 4 个 id，来自每一处调用流刷新的地方。
其精确长度与 Gateway `KnownClientLength` 里全部 87 个可比较的 id 一致。
代码：`scripts/re/ghidra/ReadSchema.java`、`SendSites.java`、`scripts/re/schema_md.py`、`c2s_md.py`。
Every network message of the client is listed, in both directions, generated from the binary.
S→C: [schema.md](../docs/protocol/schema.md), the four factories (instance 272, world 63, login 27, patch 6 classes),
each equal to its factory switch's explicit cases.
C→S: [c2s.md](../docs/protocol/c2s.md), instance 354, login 28 and patch 4 ids, from every caller of the stream flush.
The [offline length audit](../docs/re/tooling.md) checks the Gateway's fixed lengths and emits instance candidates.
Code: `scripts/re/ghidra/ReadSchema.java`, `SendSites.java`, `scripts/re/schema_md.py`, `c2s_md.py`.

可选的[原生客户端控制](../docs/dev/client-control.md)提供 CLI/JSON RPC，便于开发时不必反复手动操作界面。
它只针对复制出来的独立 3.29.3c 客户端与本地服务。
登录在成功 0 先于已认证状态 3 时，会在其既有超时内继续等待。
用 mock 的执行/RPC 回归覆盖了这段等待、拒绝 6 与超时；这个修复没有新的原生验证。
它还能创建与删除角色、按传送点旅行（也可按 WorldAreas Id）、等待区域并获知当前区域；它能使用物品、存进仓库并
拾取地面物品（这些是剧情驱动脚本的请求）。

## 文档注意事项

`docs/re/003`–`004` 是带有已知错误的早期笔记（例如「登录是 HTTPS」；实际是自定义 TCP，见 `re/007`）。
把它们当作历史，而不是参考资料。
