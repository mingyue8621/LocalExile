namespace GameServer.Gateway.Tests;

// Hideouts.dat's SpawnAreas says where a hideout is found and ClaimSideArea is the subarea you enter to clear it.
// The Dread Thicket (1_2_13) lists the Lush Hideout, but that only names the hideout its "hideout" room leads to;
// claiming from the parent area unlocked a hideout just by walking to the arch (live 2026-12-05).
public class HideoutClaimTests
{
    [Fact]
    public void TheAreaThatListsAHideoutIsNotItsClaimArea()
    {
        Assert.Null(HideoutCatalog.ClaimForClaimArea("1_2_13"));

        var claim = HideoutCatalog.ClaimForClaimArea("HideoutForest_Claim");

        Assert.NotNull(claim);
        Assert.Equal("HideoutForest", claim!.AreaId);
        Assert.Equal("Lush Hideout", claim.Name);
    }

    [Fact]
    public void TheSpawnListIsHowTheParentNamesItsHideout()
    {
        // Still the lookup for "which hideout is here" (NpcScripts.CreateHideoutForPlayer), never a place to claim.
        Assert.Equal("HideoutForest", HideoutCatalog.ClaimForSpawnArea("1_2_13")?.AreaId);
    }

    [Fact]
    public void TheClaimAreaIsItsOwnWorldArea()
    {
        var areas = GameServer.Core.ClientTables.Table("WorldAreas");
        var claim = areas.First(a => a.Text("Id") == "HideoutForest_Claim");

        // The claim subarea is a normal combat area (not the IsHideout template it unlocks) with its own layout.
        Assert.Equal(0, claim.Int("IsHideout"));
        Assert.NotEmpty(claim.Ints("TopologiesKeys"));
        Assert.Equal("HideoutForest", areas.First(a => a.Text("Id") == "HideoutForest").Text("Id"));
    }

    [Fact]
    public void EveryDiscoverableHideoutNamesAnEnterableClaimSubarea()
    {
        // Clearing that subarea is what grants the hideout (Rules.HideoutClaim), so each discoverable row's
        // ClaimSideArea must be a real WorldAreas id and must resolve back to its own hideout area.
        var ids = GameServer.Core.ClientTables.Table("WorldAreas").Select(a => a.Text("Id")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var claims = HideoutCatalog.Claims.Where(c => c.ClaimAreaId is not null).ToList();
        Assert.True(claims.Count >= 26, $"only {claims.Count} hideouts name a claim subarea");
        foreach (var claim in claims)
        {
            Assert.Contains(claim.ClaimAreaId!, ids);
            Assert.Equal(claim.AreaId, HideoutCatalog.ClaimForClaimArea(claim.ClaimAreaId!)?.AreaId);
            Assert.True(HideoutCatalog.ByAreaId(claim.AreaId) is not null, claim.AreaId);
        }
    }
}
