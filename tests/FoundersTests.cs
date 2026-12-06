// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;
using WardensReckoning.Sim;
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 44a, library Review 58 (adopted 6 Dec 2026): the founders' pasts and their rumours. Drawn once per game by the
/// colony's seed; each founder from a living settlement anywhere, named as their people name their own, bringing one
/// or two rumours from before they left: accurate, garbled in one detail, or a tall tale, by the first values of
/// rumours.json; placed for the colony's site when it is founded, and saved with it.
/// </summary>
public class FoundersTests
{
    static readonly Content Real = TestContent.Real;
    static string Fixture => Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7");
    static readonly ExportedWorld World = ExportedWorld.Read(Fixture);
    static readonly Game TheGame = new(World, 1);

    static IReadOnlyList<Founder> Draw(long seed) => Founders.Draw(World, TheGame, seed, Real);

    static string Text(IReadOnlyList<Founder> founders) => string.Join("\n", founders.Select(f => f.Past + " | "
        + string.Join(" | ", f.Rumours.Select(r => r.Claim + " " + r.Provenance))));

    [Fact]
    public void The_same_seed_gives_the_same_founders_and_rumours_and_another_seed_others()
    {
        Assert.Equal(Text(Draw(11)), Text(Draw(11)));
        Assert.NotEqual(Text(Draw(11)), Text(Draw(12)));
    }

    [Fact]
    public void Each_founder_comes_from_a_living_settlement_named_as_their_people_name_their_own_and_brings_one_or_two_rumours()
    {
        var facts = new WorldFacts(World, TheGame);
        for (long seed = 1; seed <= 30; seed++)
        {
            var founders = Draw(seed);
            Assert.Equal(Real.Founding.Founders, founders.Count);
            Assert.Equal(founders.Count, founders.Select(f => f.Past.Name).Distinct().Count());
            foreach (var founder in founders)
            {
                var past = founder.Past;
                var home = World.Town(past.Home, TheGame.Year);
                Assert.NotNull(home);
                Assert.False(home!.Ruined);
                Assert.True(home.People > 0);
                Assert.Equal(World.Towns[past.Home].Name, past.HomeName);
                Assert.Equal(Rumours.Peoples(facts.RaceOf(home.Holder)), past.People);
                var names = facts.PersonNames(home.Holder);
                Assert.Contains(past.Name, names.Count > 0 ? names : Real.Founding.Names);
                Assert.InRange(founder.Rumours.Count, Real.Rumours.PerFounder.Least, Real.Rumours.PerFounder.Most);
                foreach (var rumour in founder.Rumours)
                    Assert.InRange(rumour.Provenance.Learned, past.Left - Real.Rumours.LearnedYears, past.Left);
            }
        }
    }

    [Fact]
    public void An_accurate_rumour_of_a_settlement_ruin_or_threat_was_true_when_the_teller_learned_it()
    {
        var facts = new WorldFacts(World, TheGame);
        int checkedOnes = 0;
        for (long seed = 1; seed <= 60; seed++)
            foreach (var founder in Draw(seed))
                foreach (var rumour in founder.Rumours.Where(r => r.Provenance.Truth == "accurate"))
                {
                    var p = rumour.Provenance;
                    var c = rumour.Claim;
                    // The lead it came from is among those of the year it was learned, at the place it names.
                    // (Several events can share a place, as two wars at one capital: one of them matches.)
                    var lead = facts.LeadsAt(p.Learned, founder.Past.Left)
                        .FirstOrDefault(l => l.Kind == c.Kind && l.About == p.About && l.Subject == p.Subject && l.X == c.X && l.Y == c.Y
                                             && l.Size == c.Size && l.People == c.People);
                    Assert.True(lead != null, "no such " + c.Kind + " in year " + p.Learned + ": " + rumour.Claim);
                    if (c.Kind is "city" or "town" or "village" or "settlement" or "hamlet")
                    {
                        var town = World.Town(p.Subject!.Value, p.Learned)!;
                        Assert.False(town.Ruined);
                        Assert.Equal(WorldFacts.SizeWord(World.SizeOf(town.People)), c.Size);
                    }
                    if (p.About == "town" && c.Kind is "old_ruins" or "fallen_city" or "sacked_town" or "plague_town" or "abandoned"
                        or "ruin_treasure" or "haunted_ruin" or "picked_over")
                        Assert.True(ExportedWorld.RuinedAt(World.Towns[p.Subject!.Value], p.Learned));
                    checkedOnes++;
                }
        Assert.True(checkedOnes > 50, "only " + checkedOnes + " accurate rumours checked");
    }

    [Fact]
    public void A_garbled_rumour_has_exactly_one_detail_off()
    {
        var facts = new WorldFacts(World, TheGame);
        int seen = 0;
        for (long seed = 1; seed <= 100; seed++)
            foreach (var founder in Draw(seed))
                foreach (var rumour in founder.Rumours.Where(r => r.Provenance.Truth == "garbled"))
                {
                    var p = rumour.Provenance;
                    var c = rumour.Claim;
                    var candidates = facts.LeadsAt(p.Learned, founder.Past.Left)
                        .Where(l => l.Kind == c.Kind && l.About == p.About && l.Subject == p.Subject && l.X == c.X && l.Y == c.Y).ToList();
                    int Off(Lead l) => (l.Size != c.Size ? 1 : 0) + (l.People != c.People ? 1 : 0) + (p.Turn != 0 ? 1 : 0);
                    var lead = candidates.FirstOrDefault(l => Off(l) == 1);
                    Assert.True(lead != null, "no lead one detail off: " + rumour.Claim + " " + p);
                    if (p.Garbled == "size")
                        Assert.Equal(1, Math.Abs(Array.IndexOf(Founders.SizeSteps, lead!.Size) - Array.IndexOf(Founders.SizeSteps, c.Size)));
                    if (p.Garbled == "direction")
                        Assert.Contains(p.Turn, new[] { -1, 1 });
                    seen++;
                }
        Assert.True(seen > 20, "only " + seen + " garbled rumours");
    }

    [Fact]
    public void Over_many_games_the_shares_are_near_the_first_values()
    {
        var all = Enumerable.Range(1, 300).SelectMany(seed => Draw(seed)).SelectMany(f => f.Rumours).ToList();
        double Share(string truth) => all.Count(r => r.Provenance.Truth == truth) / (double)all.Count;
        Assert.InRange(Share("accurate"), Real.Rumours.Founders.Accurate - 0.06, Real.Rumours.Founders.Accurate + 0.06);
        Assert.InRange(Share("garbled"), Real.Rumours.Founders.Garbled - 0.05, Real.Rumours.Founders.Garbled + 0.05);
        Assert.InRange(Share("invented"), Real.Rumours.Founders.Invented - 0.04, Real.Rumours.Founders.Invented + 0.04);
        // A tall tale points at nothing in the records.
        Assert.All(all.Where(r => r.Provenance.Truth == "invented"), r => Assert.Null(r.Provenance.Subject));
    }

    [Theory]
    [InlineData(40, 100, 0, "far to the east")]
    [InlineData(100, 140, 0, "some days to the north")]
    [InlineData(100, 140, 1, "some days to the north-west")]
    [InlineData(100, 140, -1, "some days to the north-east")]
    [InlineData(97, 100, 0, "close by to the east")]
    public void A_rumour_is_placed_from_the_colony_with_a_garbled_direction_turned_one_step(int x, int y, int turn, string where)
    {
        // A town at (100, 100) on a world 256 cells wide, told at a colony at (x, y) (y grows southwards), turned by
        // `turn` if garbled.
        var claim = new Claim("town", 100, 100, "a village", "dwarves", null, "lately", null, "they say {0}", null);
        var rumour = new Rumour(claim, "", "Kari", 0, new Provenance(300, turn == 0 ? "accurate" : "garbled", turn == 0 ? null : "direction", "town", 3, turn));
        var told = Founders.Place(rumour, new FounderPast("Kari", "dwarves", 3, "Brasshold", 0, 0, "village", 300), 256, x, y, 99, Real.Rumours);
        Assert.Equal("They say a village of dwarves lies " + where + ".", told.Words);
        Assert.Equal(99, told.Heard);
    }

    [Fact]
    public void The_words_never_give_a_number_and_name_no_settlement_but_the_tellers_home()
    {
        for (long seed = 1; seed <= 40; seed++)
        {
            var founders = Draw(seed);
            foreach (var founder in founders)
                foreach (var rumour in Founders.Told(new[] { founder }, World.Size, 120, 120, 0, Real))
                {
                    Assert.DoesNotMatch(@"\d", rumour.Words);
                    foreach (var town in World.Towns.Where(t => t.Name != founder.Past.HomeName && t.Name.Length > 3))
                        Assert.DoesNotContain(" " + town.Name + " ", " " + rumour.Words + " ");
                }
        }
    }

    [Fact]
    public void Founders_arrive_with_their_names_pasts_and_rumours_and_all_is_saved()
    {
        // On the flat test ground (this fixture has no local maps), as if its site were at (120, 130) on the world.
        var founders = Draw(21);
        var (colony, _) = Founding.Found(21, Founding.Start(0), Real, 24, 20, founders.Select(f => f.Past.Name).ToList());
        colony.Join(TheGame, TheGame.Year);
        Founders.Arrive(colony, founders, World.Size, 120, 130);
        var workers = colony.Work!.Workers.ToList();
        Assert.Equal(founders.Select(f => f.Past.Name), workers.Select(w => w.Name));
        Assert.Equal(founders.Sum(f => f.Rumours.Count), colony.Rumours.Count);
        Assert.All(colony.Rumours, r => Assert.NotEqual("", r.Words));
        Assert.Equal(founders[0].Past, colony.Pasts[workers[0].Id]);
        Assert.Equal((120, 130), colony.Site);
        // The inspector shows the past and what they told.
        var card = Inspect.Worker(colony, workers[0].Id);
        Assert.Contains(card.Lines, l => l.Label == "Past" && l.Text.StartsWith("of the " + founders[0].Past.People));
        Assert.Equal(founders[0].Rumours.Count, card.Lines.Count(l => l.Label == "Told"));
        // Saved and loaded: the same.
        string saved = ColonySave.Text(colony);
        var loaded = ColonySave.Read(saved, Real);
        Assert.Equal(saved, ColonySave.Text(loaded));
        Assert.Equal(colony.Rumours, loaded.Rumours);
        Assert.Equal(colony.Pasts, loaded.Pasts);
    }

    [Fact]
    public void Rumours_json_must_give_words_for_every_kind()
    {
        var files = Content.Files.ToDictionary(f => f, f => (string?)File.ReadAllText(Path.Combine(TestContent.Folder, f)));
        files["rumours.json"] = files["rumours.json"]!.Replace("\"lair\": \"{a_other} keeps its lair {where}\",", "");
        var problems = Assert.Throws<ContentException>(() => Content.Read(files)).Message;
        Assert.Contains("rumours.json.templates: no words for the kind \"lair\"", problems);
    }

    [Fact]
    public void An_exclaimed_claim_keeps_its_mark_only_at_the_end_of_the_sentence()
    {
        // Step 47e: the rumours book showed "…in the north-west of the world!, so a drunk at an inn told me."
        var rules = Real.Rumours;
        var told = new Claim("false_treasure", null, null, null, null, null, null, null, "{0}, so a drunk at an inn told me", null);
        Assert.Equal("A hoard lies untouched in ruins far to the north, so a drunk at an inn told me.",
                     Founders.Sentence("a hoard lies untouched in ruins {where}!", told, "far to the north", rules));
        var plain = told with { Certainty = "they say {0}" };
        Assert.Equal("They say a hoard lies untouched in ruins far to the north!",
                     Founders.Sentence("a hoard lies untouched in ruins {where}!", plain, "far to the north", rules));
    }
}
