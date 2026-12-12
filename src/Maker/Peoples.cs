// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Sim;

namespace WardensReckoning.Maker;

/// <summary>A river, lake, peak or region with a name: its kind, name, cell, the people who named it (an index into
/// the cultures), its size (a river's flow, a lake's cells, a peak's height, a region's cells), the year it came to be
/// and was lost (null while it lasts), and a note on how.</summary>
public sealed class NamedPlace
{
    public required string Kind { get; init; }
    public required string Name { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public required int Culture { get; init; }
    public double Size { get; set; }
    public int Since { get; set; }
    public int? Gone { get; set; }
    public string Note { get; set; } = "";
}

/// <summary>What the peoples work out: each first faction's home (an index into the settlements, or -1), the faction
/// holding each cell (-1: none), the named places, the namer (kept so later parts name things uniquely too), each first
/// faction's people (an index into the cultures) and its key in the factions' rules.</summary>
public sealed class PeopleMap
{
    public required IReadOnlyList<Culture> Cultures { get; init; }
    public required List<int> Homes { get; init; }
    public required int[,] CultureOf { get; init; }
    public List<NamedPlace> Places { get; } = new();
    public required Namer Namer { get; init; }
    public required List<int> PeopleOf { get; init; }
    public List<string>? Firsts { get; init; }

    /// <summary>The people of a first faction (-1 for -1).</summary>
    public int PeopleAt(int faction) => faction < 0 ? -1 : PeopleOf[faction];

    /// <summary>The people of each cell's first faction, or -1.</summary>
    public int[,] PeopleGrid()
    {
        int rows = CultureOf.GetLength(0), columns = CultureOf.GetLength(1);
        var grid = new int[rows, columns];
        Coasts.Each(rows, columns, (r, c) => grid[r, c] = PeopleAt(CultureOf[r, c]));
        return grid;
    }
}

/// <summary>A faction that starts the history: its key in the factions' rules, its people (an index into the
/// cultures), and the homeland it starts from.</summary>
public sealed record Starter(string Key, int People, int X, int Y);

/// <summary>
/// Makes names in each people's style, never the same name twice. A name is a few of the people's syllables joined,
/// never the same syllable twice in a row, sometimes with an ending for the kind of place ("-ford" for a town); a
/// letter tripled by the joins is cut to two, and the first letter is a capital. The namer's dice are its own (the
/// game's, not the generator's: the same seed names differently from the Python generator, Review 65 K3).
/// </summary>
public sealed class Namer
{
    /// <summary>A name is made again up to this many times to find one not used yet.</summary>
    public const int NameTries = 50;

    readonly IReadOnlyList<Culture> cultures;
    Dice dice;

    /// <summary>Every name given so far, by this namer and any that share it.</summary>
    public HashSet<string> Used { get; set; } = new();

    public Namer(IReadOnlyList<Culture> cultures, long seed, string dice = "names")
    {
        this.cultures = cultures;
        this.dice = new Dice(seed, dice);
    }

    /// <summary>New dice for the names still to come (a history with a seed of its own); the names given stay taken.</summary>
    public void Reseed(long seed, string dice = "history names") => this.dice = new Dice(seed, dice);

    /// <summary>A new, unused name for a place of `kind` among people `culture`; numbered ("Kato 2") if no new one is found.</summary>
    public string Name(int culture, string kind)
    {
        var rules = cultures[culture];
        for (int i = 0; i < NameTries; i++)
        {
            string candidate = MakeName(rules, kind, dice);
            if (Used.Add(candidate))
                return candidate;
        }
        string root = MakeName(rules, kind, dice);
        int number = 2;
        while (Used.Contains(root + " " + number))
            number++;
        Used.Add(root + " " + number);
        return root + " " + number;
    }

    /// <summary>One name: syllables, perhaps an ending, tidied and capitalised.</summary>
    public static string MakeName(Culture culture, string kind, Dice dice)
    {
        int count = dice.Int(culture.Length.Fewest, culture.Length.Most);
        var chosen = new List<string>();
        for (int i = 0; i < count; i++)
        {
            // Never the same syllable twice in a row ("Mimimi"), if there is a choice.
            var options = culture.Syllables.Where(s => chosen.Count == 0 || s != chosen[^1]).ToList();
            chosen.Add(dice.Choice(options.Count > 0 ? options : culture.Syllables.ToList()));
        }
        string word = string.Concat(chosen);
        if (culture.Endings.TryGetValue(kind, out var endings) && endings.Count > 0 && dice.Random() < culture.EndingChance)
            word += dice.Choice(endings);
        return Tidy(word);
    }

    /// <summary>Cuts any letter tripled by the joins down to two, and capitalises the first.</summary>
    public static string Tidy(string word)
    {
        var tidied = new System.Text.StringBuilder();
        foreach (char letter in word)
        {
            int n = tidied.Length;
            if (n >= 2 && tidied[n - 1] == letter && tidied[n - 2] == letter)
                continue;
            tidied.Append(letter);
        }
        string done = tidied.ToString();
        return done.Length == 0 ? done : char.ToUpperInvariant(done[0]) + done[1..];
    }
}

/// <summary>
/// Peoples and names: who lives where, and what they call it (game step 63, a port of the generator's
/// north/peoples.py).
///
/// 1. **Homes.** The world's first factions each start at the settlement nearest a homeland of their race (or, without
///    factions, each people at the settlement that fits the homeland it prefers best).
/// 2. **Spreading.** From their homes the factions spread over the land all at once, and every cell goes to whoever
///    reaches it most cheaply: mountains slow them, crossing the sea much more, so borders follow ridges and coasts.
/// 3. **Names.** Every settlement is named by the people living there, and so are the largest rivers (by the people at
///    their mouth), the largest lakes and the highest peak.
/// </summary>
public static class Peoples
{
    /// <summary>What a step costs while spreading: flat land 1, the highest peak 1 + MountainCost, any step onto the sea SeaCost.</summary>
    public const double MountainCost = 4, SeaCost = 6;
    /// <summary>How many rivers and lakes get names: the largest.</summary>
    public const int NamedRivers = 8, NamedLakes = 5;
    /// <summary>River mouths this many cells apart or closer count as one river.</summary>
    public const int MouthSpread = 2;

    /// <summary>Homes, spreading and names. Without `starters` every people starts as one faction at the settlement
    /// that fits its homeland best; with them each starter is a faction of its people at the free settlement nearest its
    /// homeland (one with none left does not start).</summary>
    public static PeopleMap Build(double[,] heights, WaterMap water, Settled settled, double seaLevel, IReadOnlyList<Culture> cultures,
                                  double riverFlow, int minLakeSize, long seed, IReadOnlyList<Starter>? starters = null)
    {
        List<int> homes, peopleOf;
        List<string>? firsts = null;
        if (starters == null)
        {
            homes = ChooseHomes(heights, seaLevel, settled, cultures);
            peopleOf = Enumerable.Range(0, homes.Count).ToList();
        }
        else
        {
            var near = HomesNear(settled.Settlements, starters.Select(s => (s.X, s.Y)).ToList());
            var kept = Enumerable.Range(0, near.Count).Where(i => near[i] >= 0).ToList();
            homes = kept.Select(i => near[i]).ToList();
            firsts = kept.Select(i => starters[i].Key).ToList();
            peopleOf = kept.Select(i => starters[i].People).ToList();
        }
        var cultureOf = Spread(heights, water, seaLevel, settled.Settlements, homes);
        var folk = new PeopleMap { Cultures = cultures, Homes = homes, CultureOf = cultureOf, Namer = new Namer(cultures, seed),
                                   PeopleOf = peopleOf, Firsts = firsts };
        foreach (var settlement in settled.Settlements)
        {
            int faction = cultureOf[settlement.Y, settlement.X];
            settlement.Culture = faction < 0 ? null : faction;
            if (faction >= 0)
                settlement.Name = folk.Namer.Name(folk.PeopleAt(faction), "settlement");
        }
        foreach (var (x, y, flow) in RiverMouths(water, riverFlow).Take(NamedRivers))
            AddPlace(folk, "river", x, y, flow);
        foreach (var lake in water.Lakes.Where(l => l.Count >= minLakeSize).Take(NamedLakes))
        {
            var (x, y) = lake[lake.Count / 2];
            AddPlace(folk, "lake", x, y, lake.Count);
        }
        if (HighestLand(heights, water) is var (px, py))
            AddPlace(folk, "peak", px, py, heights[py, px]);
        return folk;
    }

    static void AddPlace(PeopleMap folk, string kind, int x, int y, double size)
    {
        int culture = folk.PeopleAt(folk.CultureOf[y, x]);
        if (culture >= 0)
            folk.Places.Add(new NamedPlace { Kind = kind, Name = folk.Namer.Name(culture, kind), X = x, Y = y, Culture = culture, Size = size });
    }

    /// <summary>How well a settlement fits a homeland, from 0 to 1.</summary>
    static double HomelandFit(string homeland, double[,] heights, double seaLevel, Settled settled, Settlement settlement)
    {
        int x = settlement.X, y = settlement.Y;
        double height = (heights[y, x] - seaLevel) / (1.0 - seaLevel);
        return homeland switch
        {
            "coast" => settled.Parts["coast"][y, x],
            "rivers" => settled.Parts["fresh_water"][y, x],
            "highlands" => height,
            _ => 1.0 - height,
        };
    }

    /// <summary>For each people in turn, the settlement that suits it best (-1: none), its fit lowered near the homes
    /// already taken (fully counted from a third of the map's width away), so peoples begin apart.</summary>
    public static List<int> ChooseHomes(double[,] heights, double seaLevel, Settled settled, IReadOnlyList<Culture> cultures)
    {
        double spreadOut = Math.Max(heights.GetLength(0), heights.GetLength(1)) / 3.0;
        var homes = new List<int>();
        foreach (var culture in cultures)
        {
            int best = -1;
            double bestScore = -1.0;
            for (int index = 0; index < settled.Settlements.Count; index++)
            {
                if (homes.Contains(index))
                    continue;
                var settlement = settled.Settlements[index];
                double fit = HomelandFit(culture.Homeland, heights, seaLevel, settled, settlement);
                var taken = homes.Where(h => h >= 0).Select(h => settled.Settlements[h]).ToList();
                if (taken.Count > 0)
                {
                    double nearest = taken.Min(t => Math.Sqrt(Sq(settlement.X - t.X) + Sq(settlement.Y - t.Y)));
                    fit *= Math.Min(1.0, nearest / spreadOut);
                }
                if (fit > bestScore)
                    (best, bestScore) = (index, fit);
            }
            homes.Add(best);
        }
        return homes;
    }

    static double Sq(double v) => v * v;

    /// <summary>For each point in turn, the nearest settlement no earlier point has taken (-1 if none is left; ties to
    /// the first settlement).</summary>
    public static List<int> HomesNear(IReadOnlyList<Settlement> settlements, IReadOnlyList<(int X, int Y)> points)
    {
        var taken = new HashSet<int>();
        var homes = new List<int>();
        foreach (var (x, y) in points)
        {
            int home = -1;
            double best = double.PositiveInfinity;
            for (int index = 0; index < settlements.Count; index++)
            {
                if (taken.Contains(index))
                    continue;
                double apart = Math.Sqrt(Sq(settlements[index].X - x) + Sq(settlements[index].Y - y));
                if (apart < best)
                    (home, best) = (index, apart);
            }
            homes.Add(home);
            taken.Add(home);
        }
        return homes;
    }

    /// <summary>Which first faction each cell belongs to (-1: none): whoever reaches it most cheaply.</summary>
    public static int[,] Spread(double[,] heights, WaterMap water, double seaLevel, IReadOnlyList<Settlement> settlements, IReadOnlyList<int> homes)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var cost = new double[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
            cost[r, c] = water.Ocean[r, c] ? SeaCost : 1.0 + MountainCost * Math.Max(0.0, (heights[r, c] - seaLevel) / (1.0 - seaLevel)));
        var peoples = Enumerable.Range(0, homes.Count).Where(i => homes[i] >= 0).ToList();
        var starts = peoples.Select(i => (settlements[homes[i]].X, settlements[homes[i]].Y)).ToList();
        var origin = Grid.CheapestFrom(cost, starts).Origin;
        var held = new int[rows, columns];
        Coasts.Each(rows, columns, (r, c) => held[r, c] = origin[r, c] < 0 ? -1 : peoples[origin[r, c]]);
        return held;
    }

    /// <summary>Land cells where a river of at least `smallestFlow` meets the sea, the largest first, one per river
    /// (mouths within MouthSpread cells of a larger one are the same river): (x, y, flow).</summary>
    public static List<(int X, int Y, double Flow)> RiverMouths(WaterMap water, double smallestFlow)
    {
        int rows = water.Ocean.GetLength(0), columns = water.Ocean.GetLength(1);
        var mouths = new List<(int X, int Y, double Flow)>();
        Coasts.Each(rows, columns, (y, x) =>
        {
            if (water.Ocean[y, x] || Water.Below(water.Steps, y, x) is not var (by, bx))
                return;
            if (water.Ocean[by, bx] && water.Flow![y, x] >= smallestFlow)
                mouths.Add((x, y, water.Flow[y, x]));
        });
        var kept = new List<(int X, int Y, double Flow)>();
        foreach (var mouth in mouths.OrderBy(m => -m.Flow).ThenBy(m => m.Y).ThenBy(m => m.X))
            if (kept.All(k => Math.Max(Math.Abs(mouth.X - k.X), Math.Abs(mouth.Y - k.Y)) > MouthSpread))
                kept.Add(mouth);
        return kept;
    }

    /// <summary>The (x, y) of the highest cell that is not sea (the first on a tie), or null.</summary>
    public static (int X, int Y)? HighestLand(double[,] heights, WaterMap water)
    {
        (int X, int Y)? best = null;
        Coasts.Each(heights.GetLength(0), heights.GetLength(1), (y, x) =>
        {
            if (!water.Ocean[y, x] && (best == null || heights[y, x] > heights[best.Value.Y, best.Value.X]))
                best = (x, y);
        });
        return best;
    }
}
