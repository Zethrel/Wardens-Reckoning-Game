// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Maker;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 63c, the factions, their tastes and the routes. Given the generator's first factions and deposit sizes (its
/// own dice), everything else is checked against the generator on the land worlds (MakerLandCheck: the extra
/// settlements, the factions' traits, metal, borders and opinions, the deposits' holders, the waiting factions, every
/// route). Here, what the game's own dice choose is checked by its rules.
/// </summary>
public class MakerFactionsTests
{
    static readonly FactionRules Rules = LandCheck.FactionRules_;
    static readonly RaceRules Races = LandCheck.RaceRules_;
    static readonly IReadOnlyList<Culture> Cultures = LandCheck.CultureRules_.Cultures;

    /// <summary>Homelands of the humans, dwarves and elves, two each.</summary>
    static readonly List<Homeland> Lands = new()
    {
        new(10, 10, "human"), new(50, 10, "human"), new(10, 50, "dwarf"), new(50, 50, "dwarf"), new(30, 30, "elf"), new(30, 60, "elf"),
    };

    [Fact]
    public void The_first_factions_are_as_many_as_the_settlements_ask_for_each_at_a_homeland_of_its_race()
    {
        var chosen = Factions.ChooseFirst(Lands, 30, Cultures, Rules, Races, 7);
        Assert.Equal(Math.Max(Rules.Fewest, (int)Math.Round(30 / Rules.TownsPerFaction)), chosen.Count);
        foreach (var starter in chosen)
        {
            var start = Rules.Find(starter.Key)!;
            string race = Factions.RaceOf(start.Race, Races);
            Assert.Equal(race, Cultures[starter.People].Name);
            Assert.Contains(Lands, l => l.X == starter.X && l.Y == starter.Y && l.Kind == race);
        }
        Assert.Equal(chosen.Count, chosen.Select(s => s.Key).Distinct().Count());
        // The always-first factions whose race has a homeland lead, in their order.
        var leading = Rules.AlwaysFirst.Where(k => Lands.Any(l => l.Kind == Factions.RaceOf(Rules.Find(k)!.Race, Races))).ToList();
        Assert.Equal(leading, chosen.Take(leading.Count).Select(s => s.Key));
    }

    [Fact]
    public void Factions_of_one_race_spread_over_its_homelands_before_they_share_one()
    {
        var chosen = Factions.ChooseFirst(Lands, 60, Cultures, Rules, Races, 11);
        foreach (var race in Lands.Select(l => l.Kind).Distinct())
        {
            var counts = Lands.Where(l => l.Kind == race)
                              .Select(l => chosen.Count(s => s.X == l.X && s.Y == l.Y)).ToList();
            Assert.True(counts.Max() - counts.Min() <= 1, race + ": " + string.Join(", ", counts));
        }
    }

    [Fact]
    public void The_same_seed_chooses_the_same_factions_and_deposits()
    {
        Assert.Equal(Factions.ChooseFirst(Lands, 40, Cultures, Rules, Races, 5), Factions.ChooseFirst(Lands, 40, Cultures, Rules, Races, 5));
        var check = new LandCheck(Path.Combine(AppContext.BaseDirectory, "fixtures", "port", "land"));
        check.Run();
        var a = Factions.PlaceDeposits(check.LastHeights!, check.LastWater!, 0.45, Rules, 3);
        var b = Factions.PlaceDeposits(check.LastHeights!, check.LastWater!, 0.45, Rules, 3);
        Assert.Equal(a.Select(d => (d.X, d.Y, d.Metal)), b.Select(d => (d.X, d.Y, d.Metal)));
        Assert.Equal(Rules.MetalDeposits, a.Count);
        Assert.All(a, d => Assert.InRange(d.Metal, Rules.DepositSize.Low, Rules.DepositSize.High));
        Assert.All(a, d => Assert.False(check.LastWater!.Ocean[d.Y, d.X]));
    }

    [Fact]
    public void Every_route_runs_from_one_settlement_to_the_other_one_step_at_a_time()
    {
        var check = new LandCheck(Path.Combine(AppContext.BaseDirectory, "fixtures", "port", "land"));
        check.Run();
        var places = check.LastSettled!.Settlements;
        Assert.NotEmpty(check.Routes_!);
        foreach (var route in check.Routes_!)
        {
            Assert.True(route.A < route.B);
            Assert.Equal((places[route.A].X, places[route.A].Y), route.Cells[0]);
            Assert.Equal((places[route.B].X, places[route.B].Y), route.Cells[^1]);
            for (int i = 1; i < route.Cells.Count; i++)
                Assert.True(Math.Max(Math.Abs(route.Cells[i].X - route.Cells[i - 1].X), Math.Abs(route.Cells[i].Y - route.Cells[i - 1].Y)) == 1);
        }
    }

    [Fact]
    public void Opinions_are_words_by_the_relations_table()
    {
        Assert.Equal("hostile", Factions.RelationWord(-1.0, Rules.Relations));
        Assert.Equal("wary", Factions.RelationWord(-0.3, Rules.Relations));
        Assert.Equal("neutral", Factions.RelationWord(0.1, Rules.Relations));
        Assert.Equal("allied", Factions.RelationWord(0.9, Rules.Relations));
        Assert.Equal("Vernier Guild", Factions.WithoutArticle("The Vernier Guild"));
    }

    [Fact]
    public void The_factions_file_holds_the_generators_first_values()
    {
        Assert.Equal(30, Rules.Factions.Count);
        Assert.Equal("hearthfall_commons", Rules.Factions[0].Key);
        Assert.Equal(new[] { "hearthfall_commons", "glowgrave_conclave", "vernier_guild" }, Rules.AlwaysFirst);
        Assert.Equal(6, Rules.MetalDeposits);
        Assert.Equal((1000.0, 5000.0), Rules.DepositSize);
        Assert.Equal(("coast", "planning", 0.1), Rules.LandInfluences[0]);
        Assert.Equal(0.7, Rules.PathOpinions["handcraft"]["handcraft"]);
        Assert.Contains(Rules.Factions.Single(f => f.Key == "grimtide").Traits, t => t.Trait == "war_readiness");
        Assert.Equal(10, LandCheck.SettlementRules_.PeopleSites["human"].Extra);
        Assert.Throws<InvalidDataException>(() => FactionRules.Read(Content().Replace("\"path\": \"handcraft\"", "\"path\": \"nowhere\"")));
    }

    static string Content() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "content", "world", "factions.json"));
}
