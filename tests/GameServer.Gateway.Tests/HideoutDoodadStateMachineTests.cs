using GameServer.Core.Protocol.Instance;

namespace GameServer.Gateway.Tests;

// The client's creation blob reader for StateMachine (0x141e42430) takes u8 shared-state count, u8 shared-timer count and
// throws when either differs from the type's own (10-chat-and-commands.md: "the client throws unless both match the
// type"). HideoutObject therefore has to write one idle timer (f32 0 s, u8 paused) per define_shared_timer entry, or the
// decoration's client object fails as it is created — the Enchanter's Crafting Bench (HideoutCraftingBenchArcane) has
// four, and it was the decoration that errored the client (live 2026-12-04).
public class HideoutDoodadStateMachineTests
{
    static byte[] Blob(int timers, int[] states) =>
        new HideoutObject(0, 0, 0f, ["StateMachine"], States: states) { SharedTimers = timers }.Blob();

    [Fact]
    public void Every_declared_timer_is_written_as_an_idle_one()
    {
        var none = Blob(0, []);
        var four = Blob(4, []);

        // u8 object flags, u8 base data entries, u8 states, u8 timers.
        Assert.Equal(0, none[2]);
        Assert.Equal(0, none[3]);
        Assert.Equal(4, four[3]);
        // Per timer: f32 seconds left (0 = idle) and u8 paused; then the trailing tasks byte.
        Assert.Equal(none.Length + 4 * 5, four.Length);
        Assert.All(four[4..], b => Assert.Equal(0, b));
    }

    [Fact]
    public void The_state_count_is_the_one_that_was_passed()
    {
        var blob = Blob(1, [0, 1, 0]);

        Assert.Equal(3, blob[2]);
        Assert.Equal(1, blob[3]);
        Assert.True(blob.Length > 3 + 3 + 5);
    }

    [Fact]
    public void The_enchanters_bench_type_declares_four_shared_timers()
    {
        var type = HideoutCatalog.TypeOf("Metadata/Terrain/Missions/Hideouts/Objects/HideoutCraftingBenchArcane");

        Assert.NotNull(type);
        var (components, states) = type!.Value;
        Assert.Contains("StateMachine", components);
        Assert.Equal(11, states.Count);
        Assert.Equal(4, HideoutCatalog.SharedTimers("Metadata/Terrain/Missions/Hideouts/Objects/HideoutCraftingBenchArcane"));
    }

    [Fact]
    public void A_type_without_shared_timers_still_writes_a_zero_count()
    {
        Assert.Equal(0, HideoutCatalog.SharedTimers("Metadata/Terrain/Missions/Hideouts/Objects/HideoutCraftingBench"));
    }
}
