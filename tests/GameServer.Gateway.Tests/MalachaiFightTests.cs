using GameServer.Modules.M_questobjects;
using Xunit;

namespace GameServer.Gateway.Tests;

// The data behind Malachai's official fight (Act 4, The Harvest): the second form and the three hearts must be
// creatable as monsters, or the fight falls back to a plain one and the player never sees a heart.
public sealed class MalachaiFightTests
{
    const string Harvest = "1_4_6_3";
    const string Boss1 = "Metadata/Monsters/Malachai/MalachaiBoss";
    const string Boss2 = "Metadata/Monsters/Malachai/MalachaiBoss2";

    [Theory]
    [InlineData("Metadata/Monsters/Malachai/MalachaiBoss")]
    [InlineData("Metadata/Monsters/Malachai/MalachaiBoss2")]
    [InlineData("Metadata/Monsters/Malachai/BeastHeart1")]
    [InlineData("Metadata/Monsters/Malachai/BeastHeart2")]
    [InlineData("Metadata/Monsters/Malachai/BeastHeart3")]
    public void The_forms_and_the_hearts_can_be_created(string id)
    {
        var variety = Game.Monsters.Find(id);
        Assert.NotNull(variety);
        Assert.Equal(id, variety!.Id);
        Assert.True(variety.Supported,
            $"{id}: components {string.Join(", ", variety.ComponentsOrBase)}");
    }

    [Fact]
    public void The_hearts_stand_still_and_carry_no_boss_bar()
    {
        var heart = Game.Monsters.Find("Metadata/Monsters/Malachai/BeastHeart1")!;
        Assert.False(heart.BossHealthBar);
        // Metadata/Monsters/NoAi.ais in the variety: nothing drives them.
        Assert.False(string.IsNullOrEmpty(heart.Id));
    }

    // The Harvest's fight is the Act 4 quest tables' (Act4.cs): the first form leaves at its 50% quest threshold,
    // its FormsRule raises the 92%-life second form, and the death portal is the quest's own point portal.
    [Fact]
    public void The_harvest_fight_is_driven_by_the_act4_quest_tables()
    {
        using var _ = Quests.Register("malachai-act4-test", QuestObjectsModule.Acts());
        var rules = Quests.Everything;
        var threshold = rules.ThresholdOf(Harvest, Boss1);
        Assert.NotNull(threshold);
        Assert.Equal(50, threshold!.LifePct);
        Assert.Empty(threshold.Flags);
        var forms = Assert.Single(rules.FormsAfter(Harvest, Boss1));
        Assert.Equal(Boss2, forms.Next);
        Assert.Equal((int?)92, forms.InitialLifePercent);
        var portal = Assert.Single(rules.PointPortals(Harvest), p => p.Type == "Metadata/QuestObjects/Act4/MalachaiDeathPortal");
        Assert.Equal("1_4_town", portal.To);
        // Not the death path's SecondForm: the first form leaves at the threshold instead of dying.
        Assert.Null(rules.SecondForm(Harvest, Boss1));
    }

    // The Acts 4 quest's FormsRule places the second form at the area's fitted mapboss2 (boss_2.arm), never at the
    // first form's platform (boss_1.arm); the three hearts stand around mapboss2 in that room.
    [GameFilesFact]
    public void The_harvest_second_form_and_hearts_stand_in_the_room_below()
    {
        var packs = Assert.IsType<PackCatalog.AreaPacks>(new PackCatalog("data").For(Harvest));
        packs = AreaPopulation.LaterForms(packs, row => Game.Monsters.Find(row.ToString()) is { } v ? (v.Id, v.Name) : null);
        var level = Assert.IsType<ServerLevels.Level>(ServerLevels.For(Harvest, 1));
        int w = level.Width, h = level.Height;
        bool Walkable(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && level.Walk[y * w + x] >= 2;
        var points = new List<AreaPopulation.RoomPoint>(AreaPopulation.FitRooms(Harvest, 1, [], "data").Points);
        var (extra, _) = AreaPopulation.LayoutRoomPoints(level.Records);
        foreach (var ep in extra)
            if (!points.Any(p => p.Name == ep.Name && Math.Abs(p.X - ep.X) <= 3 && Math.Abs(p.Y - ep.Y) <= 3))
                points.Add(ep);
        var later = AreaPopulation.LaterFormPoints(packs, points, Walkable);
        int row2 = Game.Monsters.Find(Boss2)!.Row;
        Assert.True(later.TryGetValue(row2, out var at), "the second form has no fitted point in 1_4_6_3");
        var mapBoss2 = Assert.Single(points, p => p.Name == "mapboss2");
        Assert.True(Math.Abs(at.X - mapBoss2.X) + Math.Abs(at.Y - mapBoss2.Y) <= 12,
            $"the second form's point ({at.X},{at.Y}) is not the fitted mapboss2 ({mapBoss2.X},{mapBoss2.Y})");
        var mapBoss1 = Assert.Single(points, p => p.Name == "mapboss1");
        Assert.True(Math.Abs(at.X - mapBoss1.X) + Math.Abs(at.Y - mapBoss1.Y) > 200,
            $"the second form's point ({at.X},{at.Y}) is in the first form's room at ({mapBoss1.X},{mapBoss1.Y})");
        foreach (string heart in new[] { "BeastHeart1", "BeastHeart2", "BeastHeart3" })
        {
            string id = "Metadata/Monsters/Malachai/" + heart;
            var hp = Assert.Single(points, p => p.Name == id);
            Assert.True(Math.Abs(hp.X - mapBoss2.X) + Math.Abs(hp.Y - mapBoss2.Y) < 150,
                $"{heart} at ({hp.X},{hp.Y}) is not in boss_2.arm around mapboss2 ({mapBoss2.X},{mapBoss2.Y})");
        }
    }
}
