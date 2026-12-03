using System.Net;
using System.Net.Sockets;
using GameServer.Core.Accounts;
using GameServer.Core.Protocol.Login;
using GameServer.Core.World;
using GameServer.Storage;

namespace GameServer.Core.Tests;

/// <summary>
/// Where Play (login 0x0e) puts a character. A character that has finished the campaign (Act 10 Kitava's EndGameAvailable)
/// logs in at the account hideout it was given, else at its last town — the endgame is played from towns and hideouts. One
/// still in the campaign goes back to the area it logged out in, which may be a combat area, and is never put in a
/// hideout. A character with nothing recorded at all starts on the Twilight Strand.
/// </summary>
public sealed class LoginStartAreaTests
{
    const ushort LioneyesWatch = 0x235c, TwilightStrand = 0xf00a, ToweringHideout = 0x9f31, MudFlats = 0x7ad2;

    static readonly Dictionary<string, ushort> Areas = new(StringComparer.Ordinal)
    {
        ["1_1_1"] = TwilightStrand,
        ["1_1_2"] = MudFlats,
        ["1_1_town"] = LioneyesWatch,
    };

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

    /// <summary>Gives the character the EndGameAvailable flag the Gateway writes when Act 10 Kitava dies.</summary>
    static void FinishCampaign(SaveDatabase db, string character)
    {
        const string flags = """["EndGameAvailable"]""";
        if (db.Command("SELECT id FROM character_saves WHERE name = $n AND deleted_utc IS NULL", ("$n", character)).ExecuteScalar() is long id)
            db.Command("UPDATE character_saves SET quest_flags = $f WHERE id = $id", ("$f", flags), ("$id", id)).ExecuteNonQuery();
        else
            db.Command("INSERT INTO character_saves (name, has_inventories, quest_flags) VALUES ($n, 0, $f)",
                ("$n", character), ("$f", flags)).ExecuteNonQuery();
    }

    /// <summary>One fresh account with one character, its home <paramref name="hideout"/> and campaign state as arranged.</summary>
    static async Task<ushort> Login(ushort? hideout, Func<string, bool> finished, Action<SaveDatabase, AccountService> arrange)
    {
        string folder = Path.Combine(Path.GetTempPath(), $"login-area-{Guid.NewGuid():N}");
        using var db = new SaveDatabase(Path.Combine(folder, "saves.db"));
        var accounts = new AccountService(new SqliteAccountStore(db));
        var account = accounts.Register("tester", "pw1234").Value!;
        Assert.True(accounts.CreateCharacter(account.Id, "Hero", CharacterClass.Witch, "Standard").Ok);
        arrange(db, accounts);
        var directory = new InstanceDirectory(new InstanceRegistry(), accounts, [("1_1_town", LioneyesWatch)],
            _ => hideout, Areas, finished);
        return await PlayArea(directory, accounts, "tester", "pw1234");
    }

    [Fact]
    public async Task A_campaign_character_comes_back_to_the_area_it_logged_out_in()
    {
        // A hideout is set up, but a character that has not finished the campaign is never put in one.
        ushort area = await Login(ToweringHideout, _ => false, (_, accounts) =>
        {
            Assert.True(accounts.SetLastTown("Hero", "1_1_town").Ok);
            Assert.True(accounts.SetArea("Hero", "1_1_2").Ok);
        });
        Assert.Equal(MudFlats, area);
    }

    [Fact]
    public async Task A_saved_area_still_on_the_start_after_a_town_falls_back_to_the_last_town()
    {
        // What every character written before the Gateway reported areas carries: the starting area, whatever its town.
        ushort area = await Login(null, _ => false, (_, accounts) => Assert.True(accounts.SetLastTown("Hero", "1_1_town").Ok));
        Assert.Equal(LioneyesWatch, area);
    }

    [Fact]
    public async Task A_finished_character_logs_in_at_its_hideout_even_if_it_logged_out_in_a_combat_area()
    {
        ushort area = await Login(ToweringHideout, _ => true, (db, accounts) =>
        {
            Assert.True(accounts.SetLastTown("Hero", "1_1_town").Ok);
            Assert.True(accounts.SetArea("Hero", "1_1_2").Ok);
            FinishCampaign(db, "Hero");
        });
        Assert.Equal(ToweringHideout, area);
    }

    [Fact]
    public async Task A_finished_character_without_a_hideout_logs_in_at_its_last_town()
    {
        ushort area = await Login(null, _ => true, (db, accounts) =>
        {
            Assert.True(accounts.SetLastTown("Hero", "1_1_town").Ok);
            Assert.True(accounts.SetArea("Hero", "1_1_2").Ok);
            FinishCampaign(db, "Hero");
        });
        Assert.Equal(LioneyesWatch, area);
    }

    [Fact]
    public async Task A_fresh_character_starts_on_the_strand()
    {
        ushort area = await Login(ToweringHideout, _ => false, (_, _) => { });
        Assert.Equal(TwilightStrand, area);
    }
}
