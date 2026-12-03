namespace GameServer.Gateway.Tests;

// The clock a session advances on is the area's, so entering another area starts it again from zero while the session
// (kept on the connection) still holds deadlines from the old base. That advance must not throw and must not throw the
// stacks away: the remaining lifetimes are what they are worth (2026-11-13, The Depraved Trinity; 2026-12-03, upstream's
// Mantra test grants on its own clock and presents on the area's).
public sealed class FortificationTimeBaseTests
{
    [Fact]
    public void A_new_time_base_keeps_the_grants_and_counts_their_remaining_lifetime()
    {
        var state = new FortificationState();
        Assert.True(state.TryGrantFromHit(100, 5));
        Assert.Equal(5, state.Read(100).Current);

        // The area changed: the same session is advanced on a base that starts at zero.
        Assert.Equal(5, state.Read(0).Current);
        // The six seconds still run, counted from the new base rather than the old deadlines.
        Assert.Equal(5, state.Read(5.9).Current);
        Assert.Equal(0, state.Read(6.1).Current);
    }

    [Fact]
    public void A_reader_a_little_behind_the_other_runtime_passes_no_time()
    {
        var state = new FortificationState();
        Assert.True(state.TryGrantFromHit(10, 3));
        // A projectile frame that is ahead reads first; the area's own frame then reads behind it.
        Assert.Equal(3, state.Read(10.5).Current);
        Assert.Equal(3, state.Read(10.2).Current);
        Assert.Equal(3, state.Read(15.9).Current);
        Assert.Equal(0, state.Read(16.1).Current);
    }
}
