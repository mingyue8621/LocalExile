namespace GameServer.Core.World;

/// <summary>
/// The areas a login may put a character back into while it is still in the campaign: WorldAreas rows the Gateway plays
/// as ordinary areas, as <c>Id</c> and <c>HASH16</c>. Towns are included — a character that logged out in a town comes
/// back to it — while maps, hideouts and the Labyrinth are not: their instances are opened through the Atlas, the
/// hideout's own entry or the Labyrinth, so logging in on one of their rows would start a fresh instance in the wrong
/// place.
/// </summary>
public static class WorldAreaLogin
{
    /// <summary>The rows of the WorldAreas table a login may return a campaign character to; empty without the table.</summary>
    public static IReadOnlyDictionary<string, ushort> LoadAreas(ClientTable? worldAreas)
    {
        if (worldAreas is null) return new Dictionary<string, ushort>();
        return worldAreas
            .Where(r => r.BoolOrNull("IsMapArea") != true && r.BoolOrNull("IsUniqueMapArea") != true
                     && r.BoolOrNull("IsHideout") != true && r.BoolOrNull("IsLabyrinthArea") != true
                     && r.BoolOrNull("IsLabyrinthBossArea") != true && r.BoolOrNull("IsLabyrinthAirlock") != true)
            .Select(r => (Id: r.Text("Id"), Hash: r.Int("HASH16")))
            .Where(row => !string.IsNullOrEmpty(row.Id) && row.Hash != 0)
            .ToDictionary(row => row.Id!, row => (ushort)row.Hash, StringComparer.Ordinal);
    }
}
