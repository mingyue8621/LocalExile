using System.Net;
using System.Net.Sockets;
using GameServer.Core.Accounts;
using GameServer.Core.Protocol.Login;
using GameServer.Core.World;
using GameServer.Storage;

namespace GameServer.Core.Tests;

/// <summary>
/// Where Play (login 0x0e) puts a character: an account-wide hideout home is honoured for a character that has entered a
/// town, while a character that never left the Twilight Strand keeps starting the campaign there (a level 1 character
/// that has not done the opening quests must not log in inside the account's hideout).
/// </summary>
public sealed class LoginStartAreaTests
{
    const ushort LioneyesWatch = 0x235c, TwilightStrand = 0xf00a, ToweringHideout = 0x9f31;

    static AccountLogin LoginRequest(string name, string password) =>
        new(2, name, new byte[32], AccountService.ClientPasswordDigest(password), new byte[32], false, false, 0x40, 0);

    static async Task<ushort> PlayArea(InstanceDirectory directory, AccountService accounts, string account, string password)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var client = new TcpClient();
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint);
        using var peer = await listener.AcceptTcpClientAsync();
        var session = new LoginServerSession(accounts)
        {
            Assign = s => directory.AssignStart(s, new InstanceDirectory.LoginLink(peer.GetStream(), s.Keyring.Ciphers(1), s, "test")),
        };
        session.Handle(LoginRequest(account, password));
        var assignment = Assert.IsType<InstanceInfo>(Assert.Single(session.Handle(new U8U32(0, 0))));
        return assignment.AreaHash;
    }

    [Fact]
    public async Task A_character_that_never_entered_a_town_logs_in_on_the_strand_and_an_entered_one_in_the_hideout()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"login-area-{Guid.NewGuid():N}");
        var db = new SaveDatabase(Path.Combine(folder, "saves.db"));
        var accounts = new AccountService(new SqliteAccountStore(db));

        var fresh = accounts.Register("freshstart", "pw1234").Value!;
        Assert.True(accounts.CreateCharacter(fresh.Id, "FreshHero", CharacterClass.Witch, "Standard").Ok);
        var veteran = accounts.Register("townstart", "pw1234").Value!;
        Assert.True(accounts.CreateCharacter(veteran.Id, "Veteran", CharacterClass.Witch, "Standard").Ok);
        Assert.True(accounts.SetLastTown("Veteran", "1_1_town").Ok);

        // Every character of both accounts has a home hideout: the account-wide unlock stamps a selected hideout.
        var directory = new InstanceDirectory(new InstanceRegistry(), accounts,
            [("1_1_town", LioneyesWatch)], _ => ToweringHideout);

        Assert.Equal(TwilightStrand, await PlayArea(directory, accounts, "freshstart", "pw1234"));
        Assert.Equal(ToweringHideout, await PlayArea(directory, accounts, "townstart", "pw1234"));
    }
}
