using System.Text.Json;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// The rig clip a monster skill plays when its .act has no key for the skill's action (data/monster-skill-clips.json).
/// <para>A monster's action clip is chosen on the client by the GrantedEffects row's Animation, then by that
/// Animation's Id looked up in the model's .act (stance chain, stance only). 111 variety/effect pairs in 3.29 have a
/// skill whose Animation row exists but whose .act has no such entry: the actor stands still through the cast (audit
/// 2026-12-04, 77 of them on varieties the server reaches). For the pairs whose model rig does carry the matching
/// motion, this table names it; after the skill's 0x1ab the server sends S→C 0x1b2 kind 0 with that clip's index, which
/// plays it directly and ignores an index past the actor's count. The other 31 pairs have no motion on the rig at all
/// (a drone's dash, a pillar's spell) and are left as they are.</para>
/// <para>Keys are the variety Id and the GrantedEffects Id (stable across client builds, unlike the row number), and
/// the clip index is the one the model's .amd lists (scripts/re/ot_components.py amd_animations), so a client build that
/// reorders a rig would need this file regenerated: an out-of-range index is ignored by the client, never fatal.</para>
/// </summary>
public static class MonsterSkillClips
{
    /// <summary>A clip of the model's rig: its name, the .amd index the client plays, its length and whether it loops.</summary>
    public readonly record struct Clip(string Name, uint Index, int LengthMs, bool Loop);

    static Dictionary<string, Dictionary<string, Clip>>? _clips;

    /// <summary>The clip this variety plays for this GrantedEffects Id, or null when its .act already has the key or the
    /// rig has no matching motion.</summary>
    public static Clip? For(string? varietyId, string? effectId)
    {
        if (string.IsNullOrEmpty(varietyId) || string.IsNullOrEmpty(effectId)) return null;
        var clips = _clips ??= Load();
        return clips.TryGetValue(varietyId, out var byEffect) && byEffect.TryGetValue(effectId, out var clip) ? clip : null;
    }

    /// <summary>Sends the substitute clip right after a skill's 0x1ab. A summoning action that plays its actor's clip
    /// instead (0x1d1, Monsters.MonsterSwingCore) is skipped: it already names a clip.</summary>
    public static Task PlayIfMissing(Player player, uint id, SpawnedMonster m, MonsterAttack a, string? log)
    {
        if (a.Summon is { KeepsAttack: false } || a.Effect is not int row || m.Variety is not { } variety)
            return Task.CompletedTask;
        return PlayMissing(player, id, variety.Id, row, log);
    }

    /// <summary>A substitute clip is only for an actor the client still holds: once the death screen is up the client
    /// has dropped its own actor, and the clip then reads a freed object (live 2026-12-05 at 0x1BA5E6A, about 3 s after
    /// the death screen with 30 clips in the last 8 s; the 0x1B2 handler is a client plugin's GetObjectType).</summary>
    public static bool CanPlay(Player player, uint id) =>
        player.PlayerLife != 0 && player.Area.Monsters.ContainsKey(id);

    /// <summary>The same substitute clip for a skill cast outside <see cref="Monsters.MonsterSwingCore"/>: a
    /// hand-scripted controller's 0x1ab (Act6To8Driver.CastAction and its callers) never runs that path, and a boss
    /// whose skill carries no Animation row at all (Brutus' BrutusHook and BrutusGroundSlam) stands still otherwise.</summary>
    public static Task PlayMissing(Player player, uint id, string? varietyId, int effectRow, string? log)
    {
        if (!CanPlay(player, id)) return Task.CompletedTask;
        if (For(varietyId, Game.SkillsFor(player).EffectId(effectRow)) is not { } clip) return Task.CompletedTask;
        return Game.SendWorldRecord(player, id, InstanceProtocol.AnimationUpdate(id, 0, clip.Index, 1f),
            log is null ? null : $"{log}, its .act has no key for it: plays {clip.Name} #{clip.Index}",
            still: () => CanPlay(player, id));
    }

    static Dictionary<string, Dictionary<string, Clip>> Load()
    {
        var clips = new Dictionary<string, Dictionary<string, Clip>>(StringComparer.Ordinal);
        string? path = null;
        foreach (var root in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            if (Path.Combine(root, "data", "monster-skill-clips.json") is var candidate && File.Exists(candidate))
            {
                path = candidate;
                break;
            }
        if (path is null) return clips;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var variety in doc.RootElement.EnumerateObject())
            {
                var byEffect = new Dictionary<string, Clip>(StringComparer.Ordinal);
                foreach (var effect in variety.Value.EnumerateObject())
                {
                    var row = effect.Value;
                    string? name = row.TryGetProperty("clip", out var n) ? n.GetString() : null;
                    if (name is null || !row.TryGetProperty("index", out var index) || index.ValueKind != JsonValueKind.Number)
                        continue;
                    byEffect[effect.Name] = new Clip(name, index.GetUInt32(),
                        row.TryGetProperty("length", out var length) && length.TryGetInt32(out int ms) ? ms : 0,
                        row.TryGetProperty("loop", out var loop) && loop.ValueKind == JsonValueKind.True);
                }
                if (byEffect.Count > 0) clips[variety.Name] = byEffect;
            }
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.WriteLine($"[gateway] monster-skill-clips.json not read ({error.GetType().Name}: {error.Message}); skills without an action key stay as they are");
        }
        return clips;
    }
}
