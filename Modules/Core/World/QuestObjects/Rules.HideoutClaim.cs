using System.Runtime.CompilerServices;
using GameServer.Core.Protocol.Instance;
using GameServer.Data.Terrain.Generation;

static partial class QuestobjectsRules
{
    const string HelenaClaimNpc = "Metadata/NPC/Missions/HelenaClaim";
    const string TemplarLabArea = "2_11_lab";
    const string ShapersRealmArea = "MapWorldsShapersRealm";

    sealed class HideoutClaimState
    {
        public required HideoutCatalog.ClaimInfo Claim { get; init; }
        public required (int X0, int Y0, int X1, int Y1) Bounds { get; init; }
        public bool Entered;
        public bool SawHostiles;
        public double EnteredAt;
        public bool Cleared;
    }

    static readonly ConditionalWeakTable<GameArea, HideoutClaimState> ClaimStates = new();

    static DoodadRecord? FindHideoutClaimRecord(ServerLevels.Level? level)
    {
        if (level?.Records is not { Count: > 1 } records) return null;
        for (int i = 1; i < records.Count; i++)
        {
            var rec = records[i];
            if (rec.FeatureWorldArea >= 0) continue;
            if (string.Equals(rec.SubAreaTag, "hideout", StringComparison.OrdinalIgnoreCase))
                return rec;
        }
        for (int i = 1; i < records.Count; i++)
        {
            var rec = records[i];
            if (rec.FeatureWorldArea >= 0) continue;
            if (rec.Rooms.Any(r => r.Room.Path.Contains("/Hideouts/", StringComparison.OrdinalIgnoreCase)
                || r.Room.Path.Contains("hideout", StringComparison.OrdinalIgnoreCase)))
                return rec;
        }
        return null;
    }

    static bool InsideBounds((int X, int Y) pos, (int X0, int Y0, int X1, int Y1) b) =>
        pos.X >= b.X0 && pos.X <= b.X1 && pos.Y >= b.Y0 && pos.Y <= b.Y1;

    static int LivingHostilesInBounds(Player player, (int X0, int Y0, int X1, int Y1) bounds)
    {
        double now = AreaTime(player);
        int count = 0;
        foreach (var monster in player.Area.Monsters.Values)
        {
            if (monster.Life == 0 || monster.Dead || !monster.Hostile) continue;
            var pos = monster.Walk.Position(now);
            if (InsideBounds(pos, bounds)) count++;
        }
        // The instance's monsters that are placed but not created yet (far from every player, InstanceWorld.HeldBackMonsters):
        // they are the area's, alive and hostile, standing where they rise. Counting only the created ones cleared a claim
        // whose whole population was still held back (QuestEngine.QuestChestReady counts both).
        foreach (var held in HeldBackLocked(player))
            if (held.Hostile && held.Life > 0 && InsideBounds((held.X, held.Y), bounds)) count++;
        return count;
    }

    static bool AnyLivingHostiles(Player player)
    {
        foreach (var monster in player.Area.Monsters.Values)
            if (monster.Life != 0 && !monster.Dead && monster.Hostile) return true;
        return false;
    }

    static (int X, int Y) NearestWalkable(AreaLayout layout, (int X, int Y) anchor, (int X0, int Y0, int X1, int Y1) bounds)
    {
        if (layout.Walkable is not { } walkable) return layout.Near(anchor);
        bool Valid(int cx, int cy) => cx >= bounds.X0 && cx <= bounds.X1 && cy >= bounds.Y0 && cy <= bounds.Y1 && walkable(cx, cy);
        if (Valid(anchor.X, anchor.Y)) return anchor;
        int maxR = Math.Max(64, Math.Max(bounds.X1 - bounds.X0, bounds.Y1 - bounds.Y0));
        for (int r = 1; r <= maxR; r++)
        {
            bool found = false;
            int bestX = 0, bestY = 0;
            long bestDistSq = long.MaxValue;
            void Consider(int cx, int cy)
            {
                if (!Valid(cx, cy)) return;
                long dx = cx - anchor.X, dy = cy - anchor.Y;
                long d2 = dx * dx + dy * dy;
                if (d2 < bestDistSq) { bestDistSq = d2; bestX = cx; bestY = cy; found = true; }
            }
            for (int d = -r; d <= r; d++)
            {
                Consider(anchor.X + d, anchor.Y - r);
                Consider(anchor.X + d, anchor.Y + r);
            }
            for (int d = -r + 1; d <= r - 1; d++)
            {
                Consider(anchor.X - r, anchor.Y + d);
                Consider(anchor.X + r, anchor.Y + d);
            }
            if (found) return (bestX, bestY);
        }
        return layout.Near(anchor);
    }

    internal static async Task SpawnHideoutClaim(Player player)
    {
        string areaId = player.Layout.Id;
        // Special non-ClaimSideArea hideouts: Templar Laboratory (Cartographer's Hideout).
        if (string.Equals(areaId, TemplarLabArea, StringComparison.OrdinalIgnoreCase))
        {
            if (!AccountUnlockedHideouts(player).Contains("HideoutTemplarLab"))
                await UnlockHideoutForPlayer(player, "HideoutTemplarLab", "entered Templar Laboratory");
            return;
        }

        // Only the claim subarea is the hideout: the area that lists it (The Dread Thicket, a map) carries the
        // "hideout" entrance room too, and claiming from that room unlocked a hideout the player never entered.
        var claim = HideoutCatalog.ClaimForClaimArea(areaId);
        if (claim is null) return;

        bool isStandaloneClaimArea = string.Equals(claim.ClaimAreaId, areaId, StringComparison.OrdinalIgnoreCase);
        (int X0, int Y0, int X1, int Y1) bounds;
        (int X, int Y) helenaAt;
        float helenaRot = 4.0f;
        if (isStandaloneClaimArea)
        {
            bounds = (0, 0, player.Layout.GridW - 1, player.Layout.GridH - 1);
            var placedHelena = player.Layout.Level?.RoomObjects.FirstOrDefault(o => string.Equals(o.Type, HelenaClaimNpc, StringComparison.OrdinalIgnoreCase));
            if (placedHelena is not null)
            {
                helenaAt = NearestWalkable(player.Layout, (placedHelena.X, placedHelena.Y), bounds);
                helenaRot = placedHelena.Rotation;
            }
            else
            {
                helenaAt = NearestWalkable(player.Layout, (player.Layout.SpawnX, player.Layout.SpawnY), bounds);
            }
        }
        else
        {
            var rec = FindHideoutClaimRecord(player.Layout.Level);
            if (rec is null) return;
            bounds = (rec.X * 23, rec.Y * 23, (rec.X + rec.W) * 23, (rec.Y + rec.H) * 23);
            var placedHelena = player.Layout.Level?.RoomObjects.FirstOrDefault(o =>
                string.Equals(o.Type, HelenaClaimNpc, StringComparison.OrdinalIgnoreCase) && InsideBounds((o.X, o.Y), bounds));
            if (placedHelena is not null)
            {
                helenaAt = NearestWalkable(player.Layout, (placedHelena.X, placedHelena.Y), bounds);
                helenaRot = placedHelena.Rotation;
            }
            else
            {
                var anchor = rec.Rooms.SelectMany(r => r.Room.Points.Where(p => p.Name is "default" or "telepad")
                        .Select(p => AreaObjects.Place(r, p.X, p.Y, p.Angle)))
                    .Select(p => (p.X, p.Y))
                    .FirstOrDefault();
                if (anchor == default) anchor = ((bounds.X0 + bounds.X1) / 2, (bounds.Y0 + bounds.Y1) / 2);
                helenaAt = NearestWalkable(player.Layout, anchor, bounds);
            }
        }

        var state = ClaimStates.GetValue(player.Area, _ => new HideoutClaimState { Claim = claim, Bounds = bounds });
        bool helenaForPlayer;
        lock (player.Npcs)
            helenaForPlayer = player.Npcs.Values.Any(n => string.Equals(n.Npc.Id, HelenaClaimNpc, StringComparison.OrdinalIgnoreCase));
        if (!helenaForPlayer && Npcs.Place(new NpcCatalog.Placement(HelenaClaimNpc, helenaAt.X, helenaAt.Y, helenaRot)) is { Supported: true } helena)
            await SpawnNpc(player, helena, helenaAt.X, helenaAt.Y, helenaRot);

        bool clearedBefore = state.Cleared;
        if (isStandaloneClaimArea)
        {
            state.Entered = true;
            if (!ClientHasQuestFlag(player, Quests.HideoutFound))
                await SetQuestFlags(player, [Quests.HideoutFound]);
            // Standalone Hideout*_Claim zones inherit scattered packs from their parent spawn area (PackCatalog.For),
            // and HideoutForest_Claim also spawns its WorldAreas Bosses (Nadia the Soothing and Aidan the Frenzied).
            // LivingHostilesInBounds counts both live monsters and HeldBackMonsters, and CheckHideoutClaimCleared waits
            // until PopulateArea has settled before clearing the claim.
            await CheckHideoutClaimCleared(player, state);
            if (!state.Cleared && !AccountUnlockedHideouts(player).Contains(state.Claim.AreaId))
                await MissionTrackers.SendHideoutTracker(player, (ushort)state.Claim.Row, Quests.HideoutFound, "HideoutMissionQuest");
        }
        if (clearedBefore)
        {
            var missing = new List<string>(2);
            if (!ClientHasQuestFlag(player, Quests.HideoutFound)) missing.Add(Quests.HideoutFound);
            if (!ClientHasQuestFlag(player, Quests.HideoutCleared)) missing.Add(Quests.HideoutCleared);
            if (missing.Count > 0) await SetQuestFlags(player, missing);
            if (!AccountUnlockedHideouts(player).Contains(state.Claim.AreaId))
                await UnlockHideoutForPlayer(player, state.Claim.AreaId, $"cleared {state.Claim.Name}");
            await MissionTrackers.SendHideoutTracker(player, (ushort)state.Claim.Row, Quests.HideoutCleared, "HideoutMissionComplete",
                clearQuestFlagId: Quests.HideoutFound);
        }
    }

    internal static async Task TickHideoutClaim(Player player)
    {
        if (!ClaimStates.TryGetValue(player.Area, out var state)) return;
        if (state.Cleared) return;
        double now = AreaTime(player);
        if (!state.Entered)
        {
            if (!InsideBounds(player.Walk.Position(now), state.Bounds)) return;
            state.Entered = true;
            state.EnteredAt = now;
            if (!ClientHasQuestFlag(player, Quests.HideoutFound))
                await SetQuestFlags(player, [Quests.HideoutFound]);
            if (!AccountUnlockedHideouts(player).Contains(state.Claim.AreaId))
                await MissionTrackers.SendHideoutTracker(player, (ushort)state.Claim.Row, Quests.HideoutFound, "HideoutMissionQuest");
        }
        // Clearing is what claims it, so the room has to be entered first and either have held a hostile (the usual
        // hideout) or have had a moment to spawn its guards (a hideout whose packs never came): otherwise an empty
        // room's first tick would claim it by walking in, and so would a room whose monsters stand outside it.
        if (!state.SawHostiles)
        {
            if (LivingHostilesInBounds(player, state.Bounds) > 0) state.SawHostiles = true;
            else if (now - state.EnteredAt < 3.0 || AnyLivingHostiles(player)) return;
        }
        await CheckHideoutClaimCleared(player, state);
    }

    static async Task CheckHideoutClaimCleared(Player player, HideoutClaimState state)
    {
        if (state.Cleared) return;
        // While a connection is placing the instance's packs (PopulateArea → ClaimMonsterHost) the area has no monsters to
        // count yet: an empty count then says nothing about it, and the claim would be won before any fighting. The test is
        // ClaimMonsterHost's own (a pass that died or left is not one), so a claim is never held for good; the tick after
        // the pass settles evaluates it again.
        if (player.Instance is { World: var world } && !world.Populated && world.Populating is { } placing
            && !placing.Closed && !placing.LeavingArea && InGame.ContainsKey(placing)) return;
        if (LivingHostilesInBounds(player, state.Bounds) > 0) return;
        lock (state)
        {
            if (state.Cleared) return;
            state.Cleared = true;
        }
        var peers = player.Instance is { } inst
            ? inst.PlayersExcept(player.Id).Prepend(player).Distinct().ToArray()
            : [player];
        foreach (var peer in peers)
        {
            if (peer.Closed || peer.LeavingArea) continue;
            var flags = new List<string>(2);
            if (!ClientHasQuestFlag(peer, Quests.HideoutFound)) flags.Add(Quests.HideoutFound);
            if (!ClientHasQuestFlag(peer, Quests.HideoutCleared)) flags.Add(Quests.HideoutCleared);
            if (flags.Count > 0) await SetQuestFlags(peer, flags);
            await GrantClaimedHideout(peer, state.Claim);
            await MissionTrackers.SendHideoutTracker(peer, (ushort)state.Claim.Row, Quests.HideoutCleared, "HideoutMissionComplete",
                clearQuestFlagId: Quests.HideoutFound);
        }
    }

    /// <summary>Clearing the claim subarea grants its hideout, as in retail: the template joins the account's unlocked
    /// list, and the first hideout the account ever claims becomes its home, so the World panel and <c>/hideout</c>
    /// work without a trip to Helena. Later clears only add their template to the picker.</summary>
    static async Task GrantClaimedHideout(Player player, HideoutCatalog.ClaimInfo claim)
    {
        await UnlockHideoutForPlayer(player, claim.AreaId, $"cleared {claim.ClaimAreaId ?? claim.AreaId}");
        if (HomeHideout(player) is not null && player.Character.LeagueQuestFlags.Contains(Quests.League.HaveHideout)) return;
        if (CreateAccountHideout(player, claim.AreaId) is not { } area) return;
        if (HideoutCatalog.ByAreaId(area) is not { } hideout) return;
        await SetLeagueQuestFlags(player, [Quests.League.UnlockedHideouts, Quests.League.HaveHideout]);
        // Quest flag 2037 (QuestFlags "HaveThisHideout"): quest "hideout" (WorldAreas' little tracker) keeps
        // "this hideout is yours" pending without it, and the client only clears it when the hideout is claimed.
        if (!ClientHasQuestFlag(player, Quests.HaveThisHideout))
            await SetQuestFlags(player, [Quests.HaveThisHideout]);
        if (player.Connection.PlayerSent && !player.Closed && !player.LeavingArea)
        {
            await Send(player, InstanceMicrotransactions.HideoutUnlocks(AccountCampaignHideoutRows(player)),
                $"0x01f6 campaign hideout unlocks (claimed {hideout.Name})");
            await SendWorldRecord(player, player.Id,
                InstanceEntities.PlayerHideoutsUpdate(player.Id, hideout.Hash16, GameEvents.ResolveGuildHideoutHash(player) ?? 0),
                $"0x02bc claimed hideout: {hideout.Name}");
        }
        Console.WriteLine($"[gateway] {CharacterName(player)} claimed {hideout.AreaId} as their hideout");
    }

    internal static void OnHideoutClaimKill(KillContext kill)
    {
        if (string.Equals(kill.Player.Layout.Id, ShapersRealmArea, StringComparison.OrdinalIgnoreCase)
            && kill.Monster.Variety?.Id.Contains("AtlasBoss", StringComparison.OrdinalIgnoreCase) == true)
        {
            var player = kill.Player;
            kill.Later(async () =>
            {
                if (!AccountUnlockedHideouts(player).Contains("HideoutShapersRealm"))
                    await UnlockHideoutForPlayer(player, "HideoutShapersRealm", "defeated The Shaper");
            });
            return;
        }
        if (!ClaimStates.TryGetValue(kill.Player.Area, out var state) || state.Cleared || !state.Entered) return;
        if (!InsideBounds(kill.At, state.Bounds)) return;
        var p = kill.Player;
        kill.Later(() => CheckHideoutClaimCleared(p, state));
    }
}
