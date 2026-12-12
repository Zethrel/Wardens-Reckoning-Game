// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.World;

namespace WardensReckoning.Sim;

/// <summary>
/// The rules for newcomers and the floor, from the world's empty_world.json (see EmptyWorld). Every number is a first value
/// to tweak.
/// </summary>
/// <param name="EmptyShare">The world counts as emptying once it holds fewer people than this share of its people at
/// the start (year 0). At half (0.5), a world that has kept half its people or more gets no newcomers.</param>
/// <param name="MostChance">The chance a year that newcomers come, when the world is quite empty; it grows from 0 as
/// the world empties: chance = MostChance x emptiness (emptiness is 0 at the EmptyShare line and 1 with no one left).</param>
/// <param name="MostTowns">How many ruins a band may settle beyond its first, at the most: a band settles 1 + emptiness x
/// MostTowns ruins (the extra ones rounded down), so more come the fewer people are left. With 3, a band settles up to
/// three more ruins, four in all, and four only when no one is left; fewer if fewer ruins lie within Reach.</param>
/// <param name="People">How many people settle each ruin.</param>
/// <param name="Reach">How far from the first ruin (in cells of a history grid 256 wide, as migration's REACH) the
/// band's other ruins may be.</param>
/// <param name="QuietYears">At least this many years pass after a band before the next comes, so an empty world fills
/// with a few new peoples rather than many small ones.</param>
/// <param name="Floor">The last safety net: when the world's people fall below this many, the year's losses stop:
/// no town that is the last thing between the world and the floor falls into ruin, and the towns that lost people this
/// year get them back, largest first, until the world is at the floor again. 0 turns the floor off.</param>
public sealed record EmptyWorldRules(double EmptyShare, double MostChance, int MostTowns, int People, double Reach, int QuietYears,
                                  int Floor)
{
    /// <summary>The rules from the "empty_world" module of the world's settings (keys in capitals, as every module).</summary>
    public static EmptyWorldRules Read(JsonObject o) => new(
        (double)o["EMPTY_SHARE"]!, (double)o["MOST_CHANCE"]!, (int)o["MOST_TOWNS"]!, (int)o["PEOPLE"]!,
        (double)o["REACH"]!, (int)o["QUIET_YEARS"]!, (int)o["FLOOR"]!);
}

/// <summary>
/// A world keeps at least some people alive (game step 64c, library Review 65 K12). Two parts:
///
/// 1. **Newcomers** (Newcomers): when the world holds fewer people than EmptyShare of its people at the start, a band of
///    newcomers may come each year, by sea to a ruin near the coast or over the border to one inland. The emptier the
///    world, the likelier they come and the more ruins they settle. They are kin of a people the world has known
///    (drawn among every faction there has been): a faction of that people that has not started yet rises, as in a
///    split, or else a new faction of that people. The chronicle tells of them ("newcomers_came").
/// 2. **The floor** (Spared and Floor): the last safety net. Below Floor people, no town falls into ruin if the
///    world would then be under the floor, and at the year's end the towns that lost people this year get them back
///    (largest first) until the world is at the floor again ("held_on").
///
/// A world without empty_world.json (one the generator made) has neither, so its years play out as the generator's.
/// The newcomers roll their own dice ("empty world"); the new faction's ways and ruler use the dice the splits use for
/// a new faction ("newcomers", "rulers"), as every new faction does.
/// </summary>
public static class EmptyWorld
{
    /// <summary>The world's people at the start: every faction's people in year 0, as the world's records keep them.</summary>
    public static int StartPeople(Game game) =>
        game.World.Population.Sum(years => years.Count > 0 ? years[0] : 0);

    /// <summary>The people living now: every town that is not a ruin.</summary>
    public static int Alive(Game game) => game.Towns.Where(t => !t.Ruined).Sum(t => t.Population);

    /// <summary>How empty the world is, from 0 (at or above the EmptyShare line) to 1 (no one left).</summary>
    public static double Emptiness(Game game, EmptyWorldRules rules)
    {
        double line = rules.EmptyShare * StartPeople(game);
        return line <= 0 ? 0.0 : Math.Clamp(1.0 - Alive(game) / line, 0.0, 1.0);
    }

    /// <summary>
    /// A year's newcomers, after the year's migrations. Nothing comes to a world without the rules, a world not
    /// emptying, within QuietYears of the last band, in a year the dice say no, or when there is no ruin to settle. Returns the new faction, or null.
    /// </summary>
    public static int? Newcomers(Game game, int year)
    {
        if (game.Settings.EmptyWorld is not { } rules)
            return null;
        double empty = Emptiness(game, rules);
        if (empty <= 0)
            return null;
        // The last band's year, from the book (so a save needs to keep nothing more).
        int last = game.Events.FindLastIndex(e => e.What == "newcomers_came");
        if (last >= 0 && year - game.Events[last].Year < rules.QuietYears)
            return null;
        var dice = game.DiceFor("empty world");
        if (dice.Random() >= rules.MostChance * empty)
            return null;

        // The ruins they may settle: every ruin not on a rift. The first is the best for people to live in (the
        // town's site score, the lower number on a tie); the others the nearest ruins to it within reach.
        var ruins = Enumerable.Range(0, game.Towns.Count)
            .Where(i => game.Towns[i].Ruined && !Migration.IsRift(game, game.Towns[i].HX, game.Towns[i].HY)).ToList();
        if (ruins.Count == 0)
            return null;
        var scores = game.Moving.TownScores;
        int first = ruins.OrderByDescending(i => i < scores.Count ? scores[i] : 0.0).ThenBy(i => i).First();
        var place = game.Towns[first];
        double reach = rules.Reach * game.Grid.Columns / 256.0;
        int count = 1 + (int)Math.Floor(empty * rules.MostTowns);
        var band = ruins.Where(i => i != first)
            .Select(i => (Index: i, Distance: Migration.Hypot(game.Towns[i].HX - place.HX, game.Towns[i].HY - place.HY)))
            .Where(r => r.Distance <= reach)
            .OrderBy(r => r.Distance).ThenBy(r => r.Index)
            .Take(count - 1).Select(r => r.Index).Prepend(first).ToList();

        // Whose kin they are: any faction there has been, drawn evenly.
        int kin = (int)(dice.Random() * game.Factions.Count);
        int faction = NewFaction(game, kin, band[0], year, out var told);
        foreach (int town in band)
        {
            var settled = game.Towns[town];
            settled.Ruined = false;
            settled.Holder = settled.Origin = faction;
            settled.ConqueredIn = null;
            settled.FoundedFrom = null;
            settled.People = rules.People;
            settled.Size = YearCore.BandOf(settled.Population, game.Settings.SizeLows);
            settled.LowYears = settled.Hungry = 0;
        }
        Splits.HandOver(game, band, faction);
        var newcomers = game.Factions[faction];
        newcomers.People = band.Sum(t => game.Towns[t].Population);

        bool bySea = place.Near.Contains("coast");
        string how = bySea ? "by sea" : "over the border";
        string places = string.Join(", ", band.Select(t => game.World.Towns[t].Name));
        game.Record(new GameEvent(year, "newcomers", "newcomers_came",
            string.Format("newcomers came {0}, {1} strong, and settled the ruins of {2}: the {3}, ruled by {4}",
                          how, newcomers.People, places, newcomers.Name, newcomers.Ruler!.Name),
            new[] { faction }, new Dictionary<string, string>
            {
                ["how"] = how, ["people"] = newcomers.People.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["places"] = places, ["place"] = game.World.Towns[first].Name, ["faction"] = newcomers.Name,
                ["ruler"] = newcomers.Ruler.Name,
            }));
        foreach (var e in told)
            game.Record(e);
        return faction;
    }

    /// <summary>
    /// A new faction of `kin`'s people, holding nothing yet, its capital `capital`; returns its number. As a split's
    /// new faction (Splits.Secede), without a mother: a faction of FACTIONS of the same people that has not started
    /// yet rises with its own name, colour, path and traits; or else a faction like its kin, with a name of its own.
    /// It knows no one yet: every memory and opinion of it, and its of the others, starts at 0. `told` gets the events
    /// of how it differs, to record after its arrival.
    /// </summary>
    public static int NewFaction(Game game, int kinIndex, int capital, int year, out List<GameEvent> told)
    {
        var settings = game.Settings;
        int index = game.Factions.Count;
        var kin = game.Factions[kinIndex];
        var kinInfo = game.World.Factions[kinIndex];
        told = new List<GameEvent>();
        int rising = game.Waiting.FindIndex(w => w.Folk == kin.Folk);
        FactionNow child;
        FactionInfo info;
        if (rising >= 0)
        {
            var (key, _) = game.Waiting[rising];
            game.Waiting.RemoveAt(rising);
            var start = settings.Starts[key];
            child = new FactionNow
            {
                Name = Splits.WithoutArticle(start.Name), Path = start.Path, Folk = kin.Folk, Lineage = key,
                Traits = new Dictionary<string, double>(start.Traits),
                Values = new Dictionary<string, double>(start.Traits),
                Nature = Splits.Traits.ToDictionary(t => t, t => start.Traits[t]),
                Learned = new HashSet<string>(), Held = null, Skills = new Dictionary<string, double>(),
            };
            info = new FactionInfo(child.Name, start.Red, start.Green, start.Blue, key, start.Race, null, year);
        }
        else
        {
            var others = Enumerable.Range(0, index).Where(f => Splits.Holdings(game, f).Count > 0)
                .Select(f => ((int)game.World.Factions[f].Red, (int)game.World.Factions[f].Green, (int)game.World.Factions[f].Blue))
                .ToList();
            string name = Splits.NameFor(game, kin) ?? game.NextPeopleName(kin.Folk);
            var (r, g, b) = Colours.KinColour((kinInfo.Red, kinInfo.Green, kinInfo.Blue), others);
            child = new FactionNow
            {
                Name = name, Path = kin.Path, Folk = kin.Folk, Lineage = kin.Lineage,
                Traits = new Dictionary<string, double>(kin.Traits),
                Values = new Dictionary<string, double>(kin.Values),
                Nature = new Dictionary<string, double>(kin.Nature),
                Learned = new HashSet<string>(kin.Learned),
                Held = kin.Held == null ? null : new HashSet<string>(kin.Held),
                Skills = new Dictionary<string, double>(kin.Skills),
                Unlocked = new HashSet<string>(kin.Unlocked),
            };
            info = new FactionInfo(name, (byte)r, (byte)g, (byte)b, kinInfo.Lineage, kinInfo.Race, null, year);
        }
        child.Prejudice = new Dictionary<string, double>(kin.Prejudice);
        child.Government = kin.Government;
        child.Belief = kin.Belief;
        child.Capital = capital;
        child.Founded = year;
        if (rising < 0)
            Splits.Vary(game, child, year, told);
        game.AddFaction(child, info, year);

        for (int other = 0; other < index; other++)
        {
            game.Memory[(index, other)] = 0.0;
            game.Memory[(other, index)] = 0.0;
            if (Splits.Holdings(game, other).Count > 0)
            {
                child.Opinions[other] = 0.0;
                game.Factions[other].Opinions[index] = 0.0;
            }
        }
        if (rising < 0)
            Splits.Settle(game, index, year, told);

        string succession = settings.Governments.TryGetValue(child.Government, out var government) ? government.Succession : "chosen";
        child.Ruler = Rulers.NewRuler(game, succession, index, null, year);
        child.RulerCount = 1;
        return index;
    }

    /// <summary>Each town's people as the year begins (0 for a ruin), for the floor at the year's end.</summary>
    public static int[] Remember(Game game) => game.Towns.Select(t => t.Ruined ? 0 : t.Population).ToArray();

    /// <summary>
    /// Whether town `i`, about to fall into ruin, is spared by the floor: the world has the rules, and the people in
    /// every other town that stands add up to fewer than the floor.
    /// </summary>
    public static bool Spared(Game game, int i)
    {
        if (game.Settings.EmptyWorld is not { Floor: > 0 } rules)
            return false;
        int others = 0;
        for (int j = 0; j < game.Towns.Count; j++)
            if (j != i && !game.Towns[j].Ruined)
                others += game.Towns[j].Population;
        return others < rules.Floor;
    }

    /// <summary>
    /// The floor at the year's end: if the world holds fewer than Floor people and lost people this year, the towns
    /// that stood all year and lost people get them back (up to what they had as the year began), largest first,
    /// until the world is at the floor again (or has all it had). Every faction's people are counted again. Returns
    /// the towns that held on.
    /// </summary>
    public static List<int> Floor(Game game, int[] atStart, int year)
    {
        var held = new List<int>();
        if (game.Settings.EmptyWorld is not { Floor: > 0 } rules)
            return held;
        int alive = Alive(game);
        int goal = Math.Min(rules.Floor, atStart.Sum());
        if (alive >= goal)
            return held;
        var lost = Enumerable.Range(0, Math.Min(atStart.Length, game.Towns.Count))
            .Where(i => !game.Towns[i].Ruined && atStart[i] > game.Towns[i].Population)
            .OrderByDescending(i => atStart[i]).ThenBy(i => i).ToList();
        foreach (int i in lost)
        {
            if (alive >= goal)
                break;
            var town = game.Towns[i];
            int back = Math.Min(atStart[i] - town.Population, goal - alive);
            town.People += back;
            alive += back;
            town.LowYears = 0;
            town.Size = YearCore.KeepBand(town.Population, game.Settings.SizeLows, town.Size,
                                          game.Settings.SizeLows[town.Size] * YearCore.SizeMargin);
            held.Add(i);
        }
        if (held.Count == 0)
            return held;
        for (int f = 0; f < game.Factions.Count; f++)
            game.Factions[f].People = game.Towns.Where(t => !t.Ruined && t.Holder == f).Sum(t => t.Population);
        int largest = held[0];
        var holder = game.Towns[largest].Holder;
        string name = game.World.Towns[largest].Name;
        string who = holder is int h ? "the " + game.Factions[h].Name : "its people";
        game.Record(new GameEvent(year, "newcomers", "held_on",
            string.Format("{0} held on at {1}, when the world was nearly empty", who, name),
            holder is int f2 ? new[] { f2 } : Array.Empty<int>(),
            new Dictionary<string, string> { ["place"] = name, ["faction"] = holder is int f3 ? game.Factions[f3].Name : "" }));
        return held;
    }
}
