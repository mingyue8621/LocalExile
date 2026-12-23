using GameServer.Core.Protocol.Instance;
using GameServer.Core.Protocol.Login;

namespace GameServer.Gateway.Tests;

public sealed class CycloneChannelReaimTests
{
    // A lockstep client sends no C→S 0x197 while Cyclone is held (live 2026-11-21: no 0x197/0x198/0x199 at all in a
    // 22 s channel): the cursor's moves come back as the same use, C→S 0x18e. They are re-aims — the channel runs on
    // and the player walks toward the new point — instead of the channel being ended and started again, which restarted
    // the whirl in place and left the player turning on the spot.
    [Fact]
    public void A_repeated_cyclone_use_reaims_the_running_channel_and_walks_toward_the_cursor()
    {
        var player = new Player(new(1, "cyclone-reaim", 400, 400, 100, 100, null, []), 1, 1)
        {
            Connection = { LockstepClient = true },
            ChannelSkill = 0x010e,
            ChannelSkillSequence = 0x8001,
            ChannelMovement = (0x010e, -28),
            LastChannelUpdateAt = 0,
        };
        player.ApplyMovementSpeedAt(0);
        player.LockstepSkill.Press((110, 100), null, 0x010e, 0x0409, repeats: false);
        player.LockstepSkill.Channelling(0x8001);
        var (channel, generation, action) = (player.ChannelSkill, player.ChannelGeneration, player.ActionCount);

        Game.OnLockstepRequest(player, InstanceProtocol.LockstepMoveStartId, Use(30, 5, 0x010e, 0x0409));

        // The channel is the one that was running: same skill, same generation, same action it was paid under.
        Assert.Equal(channel, player.ChannelSkill);
        Assert.Equal(generation, player.ChannelGeneration);
        Assert.Equal(action, player.ActionCount);
        // The aim is the client's cell plus the click's offset. The read handler only notes it: the frame pass walks to
        // it and answers with the 0x1ad.
        Assert.Equal((130, 105), player.LockstepSkill.Aim);
        Assert.True(player.LockstepChannelAimPending);
    }

    // A moving cursor re-aims several times in a row: the newest aim is kept for the frame pass, which throttles the
    // path search (StationaryChannelAimInterval / CycloneRepathInterval).
    [Fact]
    public void Repeated_aim_updates_keep_the_newest_aim_for_the_frame_pass()
    {
        var player = new Player(new(1, "cyclone-throttle", 400, 400, 100, 100, null, []), 1, 1)
        {
            Connection = { LockstepClient = true },
            ChannelSkill = 0x010e,
            ChannelSkillSequence = 0x8001,
            ChannelMovement = (0x010e, -30),
            LastChannelUpdateAt = 0,
        };
        player.ApplyMovementSpeedAt(0);
        player.LockstepSkill.Press((110, 100), null, 0x010e, 0x0409, repeats: false);
        player.LockstepSkill.Channelling(0x8001);

        Game.OnLockstepRequest(player, InstanceProtocol.LockstepMoveUpdateId, Aim(20, 0));
        Assert.Equal((120, 100), player.LockstepSkill.Aim);
        Assert.True(player.LockstepChannelAimPending);

        // Ten milliseconds later, a new cell replaces it and the aim stays owed.
        Game.OnLockstepRequest(player, InstanceProtocol.LockstepMoveUpdateId, Aim(24, 0));
        Assert.Equal((124, 100), player.LockstepSkill.Aim);
        Assert.True(player.LockstepChannelAimPending);
    }

    // Anything else still starts an action of its own (and ends the channel), as before.
    [Fact]
    public void Another_skill_pressed_while_cyclone_runs_is_a_new_action()
    {
        var player = new Player(new(1, "cyclone-other", 400, 400, 100, 100, null, []), 1, 1)
        {
            Connection = { LockstepClient = true },
            ChannelSkill = 0x010e,
            ChannelSkillSequence = 0x8001,
            ChannelMovement = (0x010e, -28),
            LastChannelUpdateAt = 0,
        };
        player.ApplyMovementSpeedAt(0);
        player.LockstepSkill.Press((110, 100), null, 0x010e, 0x0409, repeats: false);
        player.LockstepSkill.Channelling(0x8001);

        Game.OnLockstepRequest(player, InstanceProtocol.LockstepMoveStartId, Use(10, 0, 0x0103, 0x0408));

        Assert.Equal(0x0103, player.LockstepSkill.Skill);
        Assert.True(player.LockstepSkill.Pending);
        Assert.Equal((0x010e, -28), player.ChannelMovement);
    }

    // C→S 0x192 carries the held channel's newest aim, in place of a predictive client's 0x197. It re-aims the channel
    // (the server's walk goes there: the estimate is the cell the next 0x1ab puts the client's actor on) and owes the
    // frame a C→S 0x1ad, the only way a lockstep client learns where its channel points.
    [Fact]
    public void The_held_channels_new_aim_reaims_it_and_owes_a_0x1ad()
    {
        var player = new Player(new(1, "cyclone-aim", 400, 400, 100, 100, null, []), 1, 1)
        {
            Connection = { LockstepClient = true },
            PlayerLife = 1000,
            ChannelSkill = 0x010e,
            ChannelSkillSequence = 0x8001,
            ChannelMovement = (0x010e, -30),
            LastChannelUpdateAt = 0,
        };
        player.ApplyMovementSpeedAt(0);
        player.LockstepSkill.Press((110, 100), null, 0x010e, 0x0409, repeats: false);
        player.LockstepSkill.Channelling(0x8001);

        Game.OnLockstepRequest(player, InstanceProtocol.LockstepMoveUpdateId, Aim(20, -6));

        Assert.Equal((120, 94), player.LockstepSkill.Aim);
        Assert.True(player.LockstepChannelAimPending);
        Assert.Equal(0x8001, player.ChannelSkillSequence);
        // The held button itself keeps the channel alive: a lockstep client has no 0x197 to refresh the aim silence, so a
        // still cursor used to release a held Cyclone after a second (the whirl vanished mid-fight).
        Assert.True(Game.ChannelCurrent(player, 0x010e, player.ActionCount, player.ChannelGeneration));
    }

    // 10 bytes: u16 id, i32 dx, i32 dy.
    static byte[] Aim(int dx, int dy) =>
        new LoginWriter().U16(InstanceProtocol.LockstepMoveUpdateId).U32((uint)dx).U32((uint)dy).ToArray();

    // 15 bytes: u16 id, i32 dx, i32 dy, u16 skill, u16 flags, u8.
    static byte[] Use(int dx, int dy, ushort skill, ushort flags) =>
        new LoginWriter().U16(InstanceProtocol.LockstepMoveStartId).U32((uint)dx).U32((uint)dy).U16(skill).U16(flags).U8(0).ToArray();
}
