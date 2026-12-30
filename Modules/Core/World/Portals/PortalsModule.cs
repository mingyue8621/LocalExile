using System.Net.Sockets;
using GameServer.Core.Protocol.Instance;
using GameServer.Core.Protocol.Login;
using GameServer.Core.World;
using GameServer.Modding;
using static Program;
using static PortalsFeature;

namespace GameServer.Modules.M_portals;

/// <summary>Town portals, Portal Scrolls, the map device and map portals.</summary>
public sealed class PortalsModule : IModule
{
    /// <summary>This module's game data, built in a fixed order when it loads: before the Gateway listens, as the
    /// Gateway's own (WorldLoader). Tests that use the module call it once.</summary>
    public static void LoadData()
    {
        global::PortalsRules.LoadRulesSettingsData();
    }

    static readonly string[] FlagNone = [];
    static readonly string[] FlagInMapArea = ["InMapArea"];
    static readonly string[] FlagMapDeviceActive = ["MapDeviceActive"];

    static IReadOnlyList<string> TransientMapAreaFlags(Player player)
    {
        if (MapDevices.IsMapArea(player.Layout.Hash)) return FlagInMapArea;
        if (HideoutCatalog.ByArea(player.Layout.Hash) is not null)
        {
            if (!player.Character.LeagueQuestFlags.Contains(Quests.League.UnlockedMapDevice))
                return FlagNone;
            // Keep MapDeviceActive off while mid-a11q1 (LQF 1036 seen, 1038 not completed) until portals are opened
            // so the quest tracker waits at state 4 ("Place it in the Map Device and activate it") instead of skipping.
            const int kiracMapTutorialSeen = 1036, kiracMapTutorialDone = 1038;
            if (!player.Character.LeagueQuestFlags.Contains(kiracMapTutorialSeen)
                || player.Character.LeagueQuestFlags.Contains(kiracMapTutorialDone)
                || MapDevice.AtEntrance(player.Layout.Hash, player.InstanceNumber) is { PortalsLeft: > 0 })
                return FlagMapDeviceActive;
        }
        return FlagNone;
    }

    /// <inheritdoc/>
    public void Load(IModuleContext module)
    {
        LoadData();
        var stopping = module.Lifetime.Stopping;
        RegisterDeviceOpener(stopping);
        // A refusal after spending a portal ends the owner's run for everyone.
        GameHooks.MapPortalRefusal.Add(module.Manifest.Id, (player, map) => LeceHandshake.Refusal(player, map.Area.Hash16));
        GameEvents.AreaQuestFlags.Add(module.Manifest.Id, TransientMapAreaFlags);
        GameEvents.ArrivalSpot.Add(module.Manifest.Id, (player, kind) =>
            kind == InstanceTransfer.TransitionTownPortal ? TownPortalSpot(player) : null);
        // A portal does not outlive its owner (ForgetPortals).
        GameEvents.CharacterAtRest.Add(module.Manifest.Id, ForgetPortals);
        GameEvents.PlayerLeaving.Add(module.Manifest.Id, (player, _) =>
        {
            ClearMapDeviceWindow(player);
            return Task.CompletedTask;
        });
        module.Lifetime.Own(new MapDeviceCleanup());
        foreach (var run in MapDevice.ActivePortalTimers()) _ = RunMapPortalTimer(run, module);
        GameEvents.ClientReady.Add(module.Manifest.Id, player =>
        {
            if (MapDevice.ForInstance(player) is { PortalExpirySeconds: > 0 } run
                && MapDevice.StartPortalTimer(run, Environment.TickCount64) is { } timed)
                _ = RunMapPortalTimer(timed, module);
            return Task.CompletedTask;
        });
        GameEvents.Kill.Add(module.Manifest.Id, SirusKilled);
        GameEvents.PlayerDied.Add(module.Manifest.Id, (player, _) =>
        {
            ClearMapDeviceWindow(player);
            return MapDevice.ForInstance(player) is { PortalsCloseOnDeath: true } run
                ? ExpireMapPortals(run, onDeath: true)
                : Task.CompletedTask;
        });
        GameEvents.InventoryPlace.Add(module.Manifest.Id, (player, place) =>
        {
            if (PlayerInventories.Row(place.InventoryId) != PlayerInventories.MapDevice)
                return Task.FromResult(false);
            int limit = MapDeviceSlotLimit(player);
            bool locked = (place.X == 2 && place.Y == 0 && limit < 5)
                || (place.X == 2 && place.Y == 1 && limit < 6)
                || place.X >= 3 || place.Y >= 2;
            return Task.FromResult(locked);
        });
        GameEvents.InventoryChanged.Add(module.Manifest.Id, (player, row) =>
            row == PlayerInventories.MapDevice ? EjectScarabsBesideMaplessSet(player) : Task.CompletedTask);
        // The portals a player can take are their own view (each keeps its own portal state): theirs alone to see.
        GameEvents.PlayerEntered.Add(module.Manifest.Id, async player =>
        {
            var previousView = Program.ViewOf.Value;
            Program.ViewOf.Value = player;
            try
            {
                ushort area = player.Layout.Hash;
                ulong instance = player.InstanceNumber;
                // 每一步各自兜住：前面任何一步失败（例如角色名还没绑上就去查地图装置），都不能把后面的步骤带掉。
                async Task Step(string name, Func<Task> run)
                {
                    try { await run(); }
                    catch (Exception e) { Console.WriteLine($"[gateway] {player.Connection.Remote} 区域生成：{name} 失败 {e.GetType().Name}: {e.Message}"); }
                }
                // 这几步都要创建世界对象，而 0x7d 的收尾阶段 WorldOutput 还没有 Begin（StartWorldFrames 是在本回调
                // 返回之后才调用的）：这时 lockstep 的批次发送会在 SendRecords 里被静默拒掉 —— 返回 false，
                // 一条日志都不写 —— 门在服务端"建好了"却从来没有发到客户端，城镇里一直没有返回的门就是这个原因。
                // 所以这些步骤排到世界帧启动之后的独立任务里跑：本回调立即返回，不阻塞 StartWorldFrames（否则死锁）。
                _ = Task.Run(async () =>
                {
                    var previousView = Program.ViewOf.Value;
                    Program.ViewOf.Value = player;
                    try
                    {
                        for (int i = 0; i < 300 && !player.Closed && !player.Connection.WorldOutput.Started; i++) await Task.Delay(10);
                        // 还要等客户端把 Network Mode 报上来：LockstepClient 默认 false，客户端连上后约 1 s 才随 tick 到达。
                        // 在那之前建的对象会按 predictive 写出（0x2bb 的 ordering 是 0），lockstep 客户端解析不了，
                        // 于是门"发出去了"却从不出现（19:07 抓包对比：野外 ordering=ffffffff，城镇 00000000）。
                        for (int i = 0; i < 250 && !player.Closed && !player.Connection.LockstepClient; i++) await Task.Delay(10);
                        Console.WriteLine($"[gateway] {player.Connection.Remote} 区域生成：帧已启动={player.Connection.WorldOutput.Started} lockstep={player.Connection.LockstepClient}，开始放置传送门/摆设");
                        if (player.Closed || player.Layout.Hash != area || player.InstanceNumber != instance) return;
                        // 上游顺序：装置（含按钮与碰撞、宠物、装饰）→ 终局城镇装置 → 地图返回门 → Sirus 出口 → 回城门 → 跟随装置实例 → 地图门。
                        await Step("藏身处装置", () => global::Game.SpawnHideoutDevice(player));
                        await Step("终局城镇装置", () => global::Game.SpawnEndgameTownDevice(player));
                        await Step("地图返回门", () => SpawnMapReturnPortal(player));
                        await Step("Sirus 出口", () => ShowSirusExit(player));
                        await Step("回城门", () => SpawnTownPortals(player));
                        // 藏身处实例在最后一个人离开六分钟后消失，装置也跟着消失：那一局的传送门原本立在那里，
                        // 现在跟随角色来到脚下这个实例，所以要在摆门之前把它们挪过来。
                        await Step("跟随装置实例", () => PortalsRules.FollowDeviceToThisInstance(player, stopping));
                        // 上游把两种情形收成一个 open，由 RestoreMapPortals 自己校验观者与这一局的余量
                        // （EndgameTownArea 只看自己的那一局，其余看入口装置）。
                        var open = player.Layout.Id == MapDevice.EndgameTownArea ? TownRun(player)
                            : MapDevice.AtEntrance(player.Layout.Hash, player.InstanceNumber);
                        if (open is { PortalsLeft: > 0 })
                            await Step("地图装置的门", () => RestoreMapPortals(player, open, stopping));
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine($"[gateway] {player.Connection.Remote} 区域生成：帧后放置失败 {e.GetType().Name}: {e.Message}");
                    }
                    finally { Program.ViewOf.Value = previousView; }
                });
            }
            finally { Program.ViewOf.Value = previousView; }
        });
        GameEvents.ObjectUse.Add(module.Manifest.Id, async (player, use, requestedAt) =>
        {
            if (player.BackPortal is { } home && use.TargetId == home.Id && OpenPortals.TryGetValue(CharacterName(player), out var origin))
            {
                if (!TryBeginObjectWalk(player, requestedAt, home.X, home.Y, AreaTransitionObjectSize, out var homeWalk)) return true;
                var (homeAction, homeNow, _, homeStop, homeArrive) = homeWalk;
                if (homeArrive > homeNow) await AreaDelay(player, homeArrive - homeNow);
                if (!PlayerActionCurrent(player, homeAction)) return true;
                if (!PlayerWalk.InWalkUpRange(homeStop, (home.X, home.Y), AreaTransitionObjectSize))
                {
                    Console.WriteLine($"[gateway] {player.Connection.Remote} town portal 0x{home.Id:x} out of reach from ({homeStop.X}, {homeStop.Y})");
                    return true;
                }
                if (await ExpireTownPortal(player, origin))
                {
                    if (!player.Closed && !player.LeavingArea && player.BackPortal?.Id == home.Id)
                    {
                        player.BackPortal = null;
                        await global::Game.SendWorldRemoval(player, home.Id, "expired town portal");
                    }
                    return true;
                }
                if (PlayerActionCurrent(player, homeAction) && OpenPortals.TryGetValue(CharacterName(player), out var current) && current == origin)
                    await ChangeArea(player, new PendingTransfer(origin.Area, origin.Instance, false, ArriveAt: (origin.X, origin.Y))
                    {
                        TransitionType = InstanceTransfer.TransitionTownPortal,
                        // A campaign town portal is consumed only when its owner returns from town back into the area.
                        Done = r => { if (r.Ok) ConsumeTownPortal(CharacterName(player), origin); },
                    }, "back through the town portal");
                return true;
            }
            if (player.ReturnPortal is { } back && use.TargetId == back.Id)
            {
                await UseMapReturnPortal(player, use, (back.X, back.Y), requestedAt,
                    portalStillOpen: () => player.ReturnPortal?.Id == use.TargetId);
                return true;
            }
            (string Owner, int X, int Y, ushort ReturnToTown, ushort BackArea, ulong BackInstance)? peerPortal = null;
            lock (player.PeerPortals)
                if (player.PeerPortals.TryGetValue(use.TargetId, out var pp))
                {
                    var backInfo = player.PeerBackPortals.GetValueOrDefault(use.TargetId);
                    peerPortal = (pp.Owner, pp.X, pp.Y, pp.ReturnToTown, backInfo.BackArea, backInfo.BackInstance);
                }
            if (peerPortal is { } clickedPeer)
            {
                // In the town the owner's portal leads to: it leads back into the area instance it was opened in.
                if (clickedPeer.BackArea != 0)
                {
                    await UsePeerBackPortal(player, use, clickedPeer, requestedAt);
                    return true;
                }
                await UseMapReturnPortal(player, use, (clickedPeer.X, clickedPeer.Y), requestedAt, clickedPeer.ReturnToTown,
                    portalStillOpen: () =>
                    {
                        lock (player.PeerPortals)
                            return player.PeerPortals.TryGetValue(use.TargetId, out var live)
                                && live.X == clickedPeer.X && live.Y == clickedPeer.Y;
                    });
                return true;
            }
            (int X, int Y, int Index)? portal;
            lock (player.MapPortals) portal = player.MapPortals.TryGetValue(use.TargetId, out var at) ? at : null;
            if (portal is { } p)
            {
                await UseMapPortal(player, use, p, requestedAt);
                return true;
            }
            if (global::Game.EndgameTownDevice(player) is { } townDevice && use.TargetId == townDevice.Id)
            {
                await UseEndgameTownMapDevice(player, use, (townDevice.X, townDevice.Y), requestedAt);
                return true;
            }
            HideoutCatalog.Doodad? doodad;
            lock (player.HideoutDoodads) doodad = player.HideoutDoodads.GetValueOrDefault(use.TargetId);
            // A device variant's button opens its device: walk to the button, open the device's window.
            if (doodad is null && global::Game.MapDeviceOfButton(player, use.TargetId) is var (device, button))
            {
                await UseMapDevice(player, use with { TargetId = device }, button, requestedAt);
                return true;
            }
            if (doodad is null || !HideoutCatalog.IsPlaced(doodad)) return false;
            await UseMapDevice(player, use, doodad, requestedAt);
            return true;
        });
        // The Portal skill: a town portal, as the Portal Scroll's, once its cast (2.5 s) is over.
        GameEvents.SkillCast.Add(module.Manifest.Id, (player, effect, skillId, from, current) =>
        {
            if (effect != "Portal") return null;
            if (!PortalAllowed(player)) { Console.WriteLine($"[gateway] {player.Connection.Remote} skill 0x{skillId:x4} Portal: not here"); return false; }
            var gem = GemSkillEffects(player).FirstOrDefault(g => g.Id == skillId);
            if (CastMs(player, gem.Effect, skillId) is not int castMs) return false;
            _ = AreaFrames.Start(async () =>
            {
                await AreaDelay(player, castMs / 1000.0);
                if (current()) await OpenTownPortal(player, from.X, from.Y, "Portal skill");
            });
            return true;
        });
        GameEvents.ItemUse.Add(module.Manifest.Id, async (player, use, item, type) =>
        {
            if (type.Id != PortalScroll) return false;
            await UsePortalScroll(player, use, item, type);
            return true;
        });
        GameEvents.PortalRequested.Add(module.Manifest.Id, async (player, x, y, why) =>
        {
            if (!PortalAllowed(player)) return false;
            await OpenTownPortal(player, x, y, why);
            return true;
        });
        GameEvents.Packet(InstanceMapDevice.ActivateId).Add(module.Manifest.Id, async (player, bytes) =>
        {
            await ActivateMapDevice(player, InstanceMapDevice.ReadActivate(bytes));
            return true;
        });
        GameEvents.Packet(InstanceMapDevice.ActivateMemoryLineId).Add(module.Manifest.Id, async (player, bytes) =>
        {
            await ActivateMemoryLine(player, InstanceMapDevice.ReadActivateMemoryLine(bytes));
            return true;
        });
        GameEvents.Packet(InstanceMapDevice.ActivateMavenInvitationId).Add(module.Manifest.Id, async (player, bytes) =>
        {
            await ActivateMavenInvitation(player, InstanceMapDevice.ReadActivateMavenInvitation(bytes));
            return true;
        });
        GameEvents.Packet(InstanceMapDevice.SelectOptionId).Add(module.Manifest.Id, async (player, bytes) =>
        {
            await SelectMapDeviceOption(player, InstanceMapDevice.ReadSelectOption(bytes));
            return true;
        });
        GameEvents.Packet(InstanceMapDevice.SelectMapId).Add(module.Manifest.Id, async (player, bytes) =>
        {
            await SelectAtlasMap(player, InstanceMapDevice.ReadSelectMap(bytes));
            return true;
        });
        GameEvents.Packet(InstanceMapDevice.MoveId).Add(module.Manifest.Id, async (player, bytes) =>
        {
            await MoveToMapDevice(player, InstanceMapDevice.ReadMove(bytes));
            return true;
        });
        GameEvents.MapDeviceOpenableLabel.Add(module.Manifest.Id, OpenableNonAtlasLabel);
        GameEvents.ActivateMapDevice.Add(module.Manifest.Id, ActivateMapDeviceCommand);
        GameEvents.AreaQuestFlags.Add(module.Manifest.Id, TransientMapDeviceFlags);
        // Ctrl + click with the map device open, for the items that are not Atlas Idols: a map moves with one of these, and
        // without them the click reached no one and the map had to be dragged in.
        foreach (ushort clicked in new[] { InstanceMapDevice.MoveIntoDeviceId, InstanceMapDevice.MoveOutOfDeviceId })
            GameEvents.Packet(clicked).Add(module.Manifest.Id, async (player, bytes) =>
            {
                // Eagon's window has slots of its own and sends the same message: the Atlas module moves those items.
                if (player.ModuleWindow == "memory-line-map") return false;
                var click = InstanceMapDevice.ReadItemClick(bytes);
                // Which way it goes is where the item is, so the message's own direction flag is not needed here
                // (ItemMoves.MoveToMapDevice says so): a click in the inventory takes it in, one in the slots takes it out.
                Console.WriteLine($"[gateway] {player.Connection.Remote} <= 0x{clicked:x4} Ctrl + click item {click.ItemId} on the map device " +
                    $"({(click.IntoDevice ? "into" : "out")}, device 0x{click.Device:x})");
                await MoveToMapDevice(player,
                    new InstanceMapDevice.Move(click.ItemId, click.Flags, click.IntoDevice, 0, 0));
                return true;
            });
    }

    sealed class MapDeviceCleanup : IDisposable
    {
        public void Dispose() => ClearMapDeviceTransientState();
    }
}
