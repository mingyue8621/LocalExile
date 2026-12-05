namespace GameServer.Gateway.Tests;

public sealed class HungerDrowningCapTests
{
    [GameFilesFact]
    public void The_drowning_slow_stops_at_the_sixth_stack_the_client_survives()
    {
        using var runtime = new PartyFollowerTests.Runtime();
        using var wire = new PartyFollowerTests.Wire();
        var player = runtime.PlayerOf(new(), wire);
        player.Clock.Stop();

        var state = AtlasBosses.EffectsOf(player);
        state.HungerDrowningStacks = 20; // the 14 s mire would otherwise reach nine

        var sources = new Dictionary<uint, int>();
        AtlasBosses.PlayerStats(player, sources);

        // Two points of action speed per stack, capped at six: the 0x1b4 batch that carries
        // action_speed_-% = 14 (the seventh stack) is the one five client dumps faulted on
        // (RVA 0x17C457F, movd xmm3,[rcx] with RCX = 0); the batch at 12 does not.
        Assert.Equal(6, AtlasBosses.HungerDrowningMaxStacks);
        Assert.Equal(12, sources[Stat.ActionSpeedMinusPct]);
        Assert.Equal(-12, sources[Stat.MovementVelocityPlusPct]);
    }

    [GameFilesFact]
    public void The_phase_itself_still_builds_stacks_up_to_the_cap()
    {
        using var runtime = new PartyFollowerTests.Runtime();
        using var wire = new PartyFollowerTests.Wire();
        var player = runtime.PlayerOf(new(), wire);
        player.Clock.Stop();

        // The mire keeps its length and its damage over time; only the stat it publishes is capped,
        // so a stack counter that runs past the cap cannot put the client back on the faulting value.
        var state = AtlasBosses.EffectsOf(player);
        state.HungerDrowningStacks = AtlasBosses.HungerDrowningMaxStacks;
        var sources = new Dictionary<uint, int>();
        AtlasBosses.PlayerStats(player, sources);
        Assert.Equal(12, sources[Stat.ActionSpeedMinusPct]);

        state.HungerDrowningStacks = AtlasBosses.HungerDrowningMaxStacks + 4;
        var later = new Dictionary<uint, int>();
        AtlasBosses.PlayerStats(player, later);
        Assert.Equal(12, later[Stat.ActionSpeedMinusPct]);
    }
}
