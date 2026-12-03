using GameServer.Core.Protocol.Instance;
using GameServer.Data.Terrain.Generation;

/// <summary>
/// Vaal side areas (the corrupted areas a map's "map_vaal_side_area_chance_%" rolls): the arch a layout's
/// "sideareaN" node stands (<see cref="ExitKind.SideArea"/>) leads into a small area of its own — its own instance,
/// played at the level of the area it was entered from — and the way back is the arch the side area itself authors
/// (its entrance room's transition object, and the <c>portal_vaal_inmap.ao</c> of <c>vaal_side_area.arm</c>), a
/// SideAreaReturn gate (kind 3) at the cell the room gives it.
/// <para>The parent area's WorldAreas <c>VaalArea</c> list names the side areas it may roll, in the game's order; the
/// Gateway's <see cref="AreaTransitionCatalog"/> already turned the arch into a kind 2 AreaTransitionObject (see
/// <c>AreaTransitionCatalog.FromExits</c>). Only the instance and the way back are decided here: the area a side area
/// returns to is the instance it was entered from (the map's own instance for a map), not a fresh one.</para>
/// </summary>
public static partial class Game
{
    /// <summary>The instance state key of a side area's return portals: the object ids, comma-separated.</summary>
    const string VaalReturnKey = "vaal.return";

    /// <summary>Whether <paramref name="transition"/> is a Vaal side area's way in (kind 2 to a WorldAreas
    /// <c>IsVaalArea</c> row).</summary>
    public static bool IsVaalEntrance(AreaTransitionObject transition) =>
        transition.Kind == 2 && AreaTransitionCatalog.IdOf(transition.DestinationHash16) is { } id && AreaTransitionCatalog.IsVaalArea(id);

    /// <summary>Whether <paramref name="transition"/> is a way back out of the Vaal side area the player is in: kind 3
    /// (SideAreaReturn). Other leagues use the kind too (the Abyssal Depths, a Breach boss's way out, the Settlers'
    /// portals), each in its own area; only a side area's own layout has them here.</summary>
    public static bool IsVaalReturn(Player player, AreaTransitionObject transition) =>
        transition.Kind == 3 && AreaTransitionCatalog.IsVaalArea(player.Layout.Id);

    /// <summary><see cref="Travel"/>'s transfer for a Vaal side area's arch: into the side area as an instance of its
    /// own (<see cref="MapDevice.Run"/> with the entering area as its <see cref="MapDevice.Origin"/>, so a map's side
    /// area comes back to that map's instance), played at the level the player entered at; and back out to the origin.
    /// The side area's instance is kept in the arch's own area instance, so going back in returns to the area as it was
    /// left (its Vaal Vessel still open) instead of a fresh one to loot again. Null for every other gate, which then
    /// takes <see cref="Travel"/>'s usual way.</summary>
    public static async Task<PendingTransfer?> VaalTransfer(Player player, AreaTransitionObject transition)
    {
        if (IsVaalReturn(player, transition))
        {
            if (MapRunOf(player)?.ReturnTo is not { } origin) return null;
            return new PendingTransfer(origin.Area, origin.Instance, false, ArriveAt: (origin.X, origin.Y))
            { TransitionType = InstanceTransfer.TransitionMapPortal };
        }
        if (!IsVaalEntrance(transition)) return null;
        if (AreaTransitionCatalog.IdOf(transition.DestinationHash16) is not { } id) return null;
        // The side area plays at the level of the area whose arch it is: a map's, or the campaign zone's own.
        int level = MapRunOf(player) is { Area.Level: > 0 } run ? run.Area.Level : ServerLevels.AreaLevel(player.Layout.Id);
        var area = new MapDevice.MapArea(transition.DestinationHash16, id, AreaTransitionCatalog.NameOf(transition.DestinationHash16) ?? id, 0)
        { Level = Math.Clamp(level, 1, 100) };
        var map = new MapDevice.Run(CharacterName(player), area, MapMods.None, ReturnTo: Origin(player, transition)) { Atlas = false };
        var state = player.Instance.ContentState;
        string key = $"vaal.instance.{transition.GridX}.{transition.GridY}";
        ulong instance = state.TryGetValue(key, out var text) && ulong.TryParse(text, out var id2) ? id2 : 0;
        // Six minutes after its last player the instance is gone and Auth would refuse the transfer: ask before reusing.
        if (instance != 0 && await AreaInstances.Gone(player, area.Hash16, instance)) instance = 0;
        return new PendingTransfer(area.Hash16, instance, instance == 0, AtSpawn: true)
        {
            TransitionType = InstanceTransfer.TransitionMapPortal,
            Map = map,
            Done = response => { if (response.Ok) state[key] = response.Instance.ToString(); },
        };
    }

    // Where the player comes back to: the walkable cell beside the arch, not the arch itself.
    static MapDevice.Origin Origin(Player player, AreaTransitionObject arch)
    {
        var (x, y) = player.Layout.Near((arch.GridX, arch.GridY));
        return new(player.Layout.Hash, player.InstanceNumber, x, y);
    }

    /// <summary>What fills a Vaal side area: the WorldAreas pack data names no scattered pack for one (only its unique
    /// boss), so the area it was entered from lends its own — the act's monsters, or a map's signature packs — which is
    /// what the corrupted area is full of in the game. The side area keeps its own boss rows and level; its
    /// <see cref="PackCatalog.AreaPacks.Named"/> stays empty (its rooms' points name no "&lt;area&gt;-" pack).</summary>
    public static PackCatalog.AreaPacks VaalPacks(Player player, PackCatalog.AreaPacks area)
    {
        if (area.Scattered.Count > 0 || !AreaTransitionCatalog.IsVaalArea(area.AreaId)) return area;
        if (MapRunOf(player)?.ReturnTo is not { } origin || AreaTransitionCatalog.IdOf(origin.Area) is not { } parentId) return area;
        return Packs.For(parentId) is { Scattered.Count: > 0 } parent ? area with { Scattered = parent.Scattered } : area;
    }

    /// <summary>GameEvents.PlayerEntered: a Vaal side area's own ways back. The layout's unused transition objects are
    /// the arch the player came in through (<c>inside_entrance_1.arm</c>'s cave up, <c>toislandcliff.arm</c>'s dock) and
    /// <c>vaal_side_area.arm</c>'s portal; in the game each leads to the area the player came from, so each is created
    /// here as a kind 3 gate with the object's own model. Nothing when the side area was entered outside a run (a
    /// <c>/goto</c>): there is no instance to return to.</summary>
    public static async Task EnteredVaalSideArea(Player player)
    {
        if (!AreaTransitionCatalog.IsVaalArea(player.Layout.Id) || MapRunOf(player)?.ReturnTo is not { } origin) return;
        if (player.Layout.Level is not { } level) return;
        var ids = player.Instance.ContentState.TryGetValue(VaalReturnKey, out var text)
            ? text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(uint.Parse).ToList()
            : [];
        var cells = level.Exits.Where(e => e.Kind == ExitKind.Unused && e.Object.Model is { Length: > 0 })
            .Select(e => (X: e.Object.X, Y: e.Object.Y, Model: e.Object.Model)).Distinct().ToList();
        if (cells.Count == 0)
        {
            // No arch of its own (a side area room that names none): stand the portal beside the arrival point instead.
            var near = player.Layout.Near((player.Layout.SpawnX + 6, player.Layout.SpawnY));
            cells.Add((near.X, near.Y, "Metadata/MiscellaneousObjects/PortalTransition"));
        }
        while (ids.Count < cells.Count) ids.Add(player.TakeObjectId());
        player.Instance.ContentState[VaalReturnKey] = string.Join(',', ids);
        for (int i = 0; i < cells.Count; i++)
        {
            var gate = new AreaTransitionObject(cells[i].X, cells[i].Y, origin.Area, cells[i].Model) { Kind = 3 };
            foreach (var member in player.Instance.PlayersExcept(player.Id).Prepend(player).Distinct())
                if (!member.Layout.AreaTransitions.Any(t => t.Id == ids[i]))
                    member.AddAreaTransition(ids[i], gate);
            if (!player.Area.Objects.Has(ids[i]))
                await SendWorldCreate(player, ids[i],
                    () => InstanceEntities.CreateObject(ids[i], InstanceEntities.ObjectTypeHash(AreaTransitionObject.MetadataPath), gate.Blob()),
                    $"Vaal side area return 0x{ids[i]:x} at ({cells[i].X}, {cells[i].Y}) → {AreaTransitionCatalog.IdOf(origin.Area)}",
                    wake: true, awaitBirth: false);
        }
    }
}
