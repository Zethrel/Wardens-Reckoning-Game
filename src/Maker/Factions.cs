// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Sim;

namespace WardensReckoning.Maker;

/// <summary>A metal deposit: its cell, how much metal is left, the faction holding its land (-1: none), its name, and
/// how much it held when found.</summary>
public sealed class Deposit
{
    public required int X { get; init; }
    public required int Y { get; init; }
    public required double Metal { get; set; }
    public int Owner { get; set; } = -1;
    public string Name { get; set; } = "";
    public double First { get; init; }
}

/// <summary>One faction: a people as a power. The history (step 64) moves all of this.</summary>
public sealed class Faction
{
    public required int Index { get; init; }
    public required string Name { get; set; }
    public required (int R, int G, int B) Colour { get; init; }
    public required string Path { get; set; }
    /// <summary>Planning, risk and greed (and any of the four extra traits), 0 to 1, after the land's influence.</summary>
    public required Dictionary<string, double> Traits { get; set; }
    public int Capital { get; set; } = -1;
    public int Land { get; set; }
    public int Population { get; set; }
    /// <summary>How much of its land is coast, rivers, highlands and lowlands, 0 to 1.</summary>
    public Dictionary<string, double> LandShares { get; set; } = new();
    public double MetalSupply { get; set; }
    public double MetalNeed { get; set; }
    /// <summary>Other faction → border cells shared with it.</summary>
    public Dictionary<int, int> Border { get; } = new();
    /// <summary>Other faction → what this one thinks of it, -1 to 1.</summary>
    public Dictionary<int, double> Opinions { get; } = new();
    public string Belief { get; set; } = "unknowing";
    public required int People { get; init; }
    public string? SettingsName { get; init; }
    public string? Lineage { get; init; }
    /// <summary>Its race, once the history gives it one (race opinions count from then on).</summary>
    public string? Race { get; set; }

    /// <summary>Supply divided by need: above 1 is plenty, below 1 too little.</summary>
    public double MetalBalance() =>
        MetalNeed == 0 ? (MetalSupply > 0 ? double.PositiveInfinity : 1.0) : MetalSupply / MetalNeed;
}

/// <summary>What the factions work out: the factions, the metal deposits, the land cells on a border, and the factions
/// that did not start (key, people, rules), which may rise later.</summary>
public sealed record Powers(List<Faction> Factions, List<Deposit> Deposits, bool[,] BorderCells,
                            List<(string Key, int People, FactionStart Start)> Waiting);

/// <summary>
/// Factions: who rules what, what they want, and how they see each other (game step 63, a port of the generator's
/// north/factions.py, its start).
///
/// 1. **The first factions** start at homelands of their races, one for every TownsPerFaction settlements.
/// 2. **Traits:** each starts with its path and traits; the land then changes them ("highlands make people more
///    cautious"), in proportion to how much of its land is of that kind.
/// 3. **Metal:** the few metal deposits lie in high ground; each belongs to whoever holds its land, a fiftieth of what
///    is left dug out each year. A faction's need depends on its people and its path.
/// 4. **Borders:** two factions share a border wherever their lands touch.
/// 5. **Opinions:** every faction's opinion of every other, -1 to 1, from what its path thinks of theirs, metal (a
///    faction short of it sees a partner or something to take), borders (a bold faction sees a rival, a cautious one
///    feels watched), belief and race. Opinions go one way.
/// </summary>
public static class Factions
{
    public const double DigPerYear = 1.0 / 50;
    /// <summary>Deposits are at least this many cells of a 256 map apart.</summary>
    public const int DepositSpacing = 20;
    /// <summary>Land counts as highland from halfway between the sea and the highest peak.</summary>
    public const double Highland = 0.5;
    public const double TradeHope = 0.4, Coveting = 0.4, BorderRivalry = 0.5, Envy = 0.4;
    public static readonly string[] Homelands = { "coast", "rivers", "highlands", "lowlands" };

    /// <summary>The race a race or sub-race belongs to.</summary>
    public static string RaceOf(string race, RaceRules races) => races.Races.FirstOrDefault(r => r.Name == race)?.Of ?? race;

    /// <summary>
    /// Which factions start, and where, in the order they settle: one for every TownsPerFaction settlements (at least
    /// Fewest), of those whose people is in the world and has a homeland. AlwaysFirst come first, then the rest in an
    /// order the game's dice draw. Each takes the homeland of its race the fewest chosen factions have taken yet (the
    /// first such on a tie), so factions of one race spread over its homelands before they share one.
    /// </summary>
    public static List<Starter> ChooseFirst(IReadOnlyList<Homeland> homelands, int settlementCount, IReadOnlyList<Culture> cultures,
                                            FactionRules rules, RaceRules races, long seed)
    {
        var peopleNames = cultures.Select(c => c.Name).ToList();
        var lands = new Dictionary<string, List<Homeland>>();
        foreach (var homeland in homelands)
        {
            if (!lands.TryGetValue(homeland.Kind, out var list))
                lands[homeland.Kind] = list = new List<Homeland>();
            list.Add(homeland);
        }
        bool CanStart(FactionStart f)
        {
            string race = RaceOf(f.Race, races);
            return peopleNames.Contains(race) && lands.ContainsKey(race);
        }
        var first = rules.AlwaysFirst.Select(rules.Find).Where(f => f != null && CanStart(f)).Select(f => f!).ToList();
        var rest = rules.Factions.Where(f => !first.Contains(f) && CanStart(f)).OrderBy(f => f.Key, StringComparer.Ordinal).ToList();
        var dice = new Dice(seed, "first factions");
        for (int i = rest.Count - 1; i > 0; i--)                 // a shuffle: each place takes one of those not yet placed
        {
            int j = dice.Int(0, i);
            (rest[i], rest[j]) = (rest[j], rest[i]);
        }
        int wanted = Math.Max(rules.Fewest, (int)Math.Round(settlementCount / rules.TownsPerFaction));
        var taken = new Dictionary<(int, int), int>();
        var chosen = new List<Starter>();
        foreach (var f in first.Concat(rest).Take(wanted))
        {
            string race = RaceOf(f.Race, races);
            var homeland = lands[race].MinBy(l => taken.GetValueOrDefault((l.X, l.Y)))!;
            taken[(homeland.X, homeland.Y)] = taken.GetValueOrDefault((homeland.X, homeland.Y)) + 1;
            chosen.Add(new Starter(f.Key, peopleNames.IndexOf(race), homeland.X, homeland.Y));
        }
        return chosen;
    }

    /// <summary>The world's metal deposits: in high land, spread apart, the best first (a cell's height plus a vein of
    /// noise; ties higher up the map, then further left). Their sizes are the game's dice, or `sizes` if given (the
    /// tests give the generator's).</summary>
    public static List<Deposit> PlaceDeposits(double[,] heights, WaterMap water, double seaLevel, FactionRules rules, long seed,
                                              IReadOnlyList<double>? sizes = null)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        double scale = Math.Max(rows, columns) / 256.0;
        int spacing = Math.Max(1, (int)Math.Round(DepositSpacing * scale));
        var veins = Sim.Noise.FractalAxes(Enumerable.Range(0, columns).Select(c => c / (24 * scale)).ToArray(),
                                          Enumerable.Range(0, rows).Select(r => r / (24 * scale)).ToArray(), seed + 401, 3);
        var candidates = new List<(double Score, int X, int Y)>();
        Coasts.Each(rows, columns, (y, x) =>
        {
            if (!water.Ocean[y, x])
                candidates.Add(((heights[y, x] - seaLevel) / (1.0 - seaLevel) + 0.6 * veins[y, x], x, y));
        });
        var dice = new Dice(seed, "deposits");
        var deposits = new List<Deposit>();
        foreach (var (_, x, y) in candidates.OrderBy(c => -c.Score).ThenBy(c => c.Y).ThenBy(c => c.X))
        {
            if (deposits.Count >= rules.MetalDeposits)
                break;
            if (deposits.All(d => Math.Max(Math.Abs(x - d.X), Math.Abs(y - d.Y)) >= spacing))
            {
                double metal = sizes != null ? sizes[deposits.Count] : dice.Uniform(rules.DepositSize.Low, rules.DepositSize.High);
                deposits.Add(new Deposit { X = x, Y = y, Metal = metal, First = metal });
            }
        }
        return deposits;
    }

    /// <summary>The factions, their traits, metal, borders and opinions, on the land the peoples hold.</summary>
    public static Powers Build(double[,] heights, WaterMap water, Settled settled, PeopleMap folk, double seaLevel,
                               FactionRules rules, RaceRules races, List<Deposit> deposits)
    {
        var factions = MakeFactions(folk, rules);
        var shares = LandShares(heights, water, settled, folk.CultureOf, seaLevel, factions.Count);
        foreach (var faction in factions)
        {
            faction.LandShares = shares[faction.Index];
            faction.Traits = InfluencedTraits(faction.Traits, faction.LandShares, rules.LandInfluences);
        }
        foreach (var settlement in settled.Settlements)
            if (settlement.Culture is int held)
                factions[held].Population += settlement.Population;
        foreach (var faction in factions)
        {
            faction.Capital = folk.Homes[faction.Index];
            faction.Land = folk.CultureOf.Cast<int>().Count(owner => owner == faction.Index);
        }
        foreach (var deposit in deposits)
        {
            deposit.Owner = folk.CultureOf[deposit.Y, deposit.X];
            if (deposit.Owner >= 0)
            {
                deposit.Name = folk.Namer.Name(factions[deposit.Owner].People, "mine");
                factions[deposit.Owner].MetalSupply += deposit.Metal * DigPerYear;
            }
        }
        foreach (var faction in factions)
            faction.MetalNeed = faction.Population / 1000.0 * rules.MetalNeed[faction.Path];
        var borderCells = CountBorders(water, folk.CultureOf, factions);
        foreach (var faction in factions)
            foreach (var other in factions.Where(o => o.Index != faction.Index))
                faction.Opinions[other.Index] = Opinion(faction, other, rules);
        return new Powers(factions, deposits, borderCells, WaitingFactions(folk, rules, races));
    }

    /// <summary>A name without a leading "The ", which the history adds itself ("the Vernier Guild").</summary>
    public static string WithoutArticle(string name) => name.StartsWith("The ", StringComparison.Ordinal) ? name[4..] : name;

    /// <summary>The first factions, with their names, paths and starting traits: the factions ChooseFirst chose, or
    /// (without them) one per people.</summary>
    static List<Faction> MakeFactions(PeopleMap folk, FactionRules rules)
    {
        var factions = new List<Faction>();
        if (folk.Firsts != null)
        {
            for (int index = 0; index < folk.Firsts.Count; index++)
            {
                var start = rules.Find(folk.Firsts[index])!;
                factions.Add(new Faction { Index = index, Name = WithoutArticle(start.Name), Colour = start.Colour, Path = start.Path,
                                           Traits = start.Traits.ToDictionary(t => t.Trait, t => t.Value), People = folk.PeopleOf[index],
                                           SettingsName = start.Key, Lineage = start.Key });
            }
            return factions;
        }
        for (int index = 0; index < folk.Cultures.Count; index++)
        {
            var culture = folk.Cultures[index];
            var start = rules.Find(culture.Name) ?? rules.DefaultFaction;
            factions.Add(new Faction { Index = index, Name = WithoutArticle(start.Name.Length > 0 ? start.Name : culture.Name),
                                       Colour = culture.Colour, Path = start.Path,
                                       Traits = start.Traits.ToDictionary(t => t.Trait, t => t.Value), People = index,
                                       SettingsName = culture.Name, Lineage = culture.Name });
        }
        return factions;
    }

    /// <summary>The factions that did not start, in their order: only with first factions chosen, and only those whose
    /// people is in the world. They may rise later.</summary>
    static List<(string, int, FactionStart)> WaitingFactions(PeopleMap folk, FactionRules rules, RaceRules races)
    {
        if (folk.Firsts == null)
            return new();
        var names = folk.Cultures.Select(c => c.Name).ToList();
        return rules.Factions.Where(f => !folk.Firsts.Contains(f.Key) && names.Contains(RaceOf(f.Race, races)))
                    .Select(f => (f.Key, names.IndexOf(RaceOf(f.Race, races)), f)).ToList();
    }

    /// <summary>Each faction's shares of coast, rivers, highlands and lowlands: coast and rivers are land within reach of
    /// the sea or fresh water (their site scores above 0), highlands from Highland, the rest lowland. A cell can be coast
    /// and lowland at once, so the shares need not add up to 1.</summary>
    public static List<Dictionary<string, double>> LandShares(double[,] heights, WaterMap water, Settled settled, int[,] cultureOf,
                                                             double seaLevel, int count)
    {
        var totals = Enumerable.Range(0, count).Select(_ => Homelands.ToDictionary(k => k, _ => 0)).ToList();
        var land = new int[count];
        Coasts.Each(heights.GetLength(0), heights.GetLength(1), (y, x) =>
        {
            int owner = cultureOf[y, x];
            if (water.Ocean[y, x] || owner < 0)
                return;
            land[owner]++;
            if (settled.Parts["coast"][y, x] > 0)
                totals[owner]["coast"]++;
            if (settled.Parts["fresh_water"][y, x] > 0)
                totals[owner]["rivers"]++;
            totals[owner][(heights[y, x] - seaLevel) / (1.0 - seaLevel) >= Highland ? "highlands" : "lowlands"]++;
        });
        return Enumerable.Range(0, count).Select(i =>
            Homelands.ToDictionary(k => k, k => land[i] > 0 ? (double)totals[i][k] / land[i] : 0.0)).ToList();
    }

    /// <summary>The traits after the land's influence, each kept within 0 and 1.</summary>
    public static Dictionary<string, double> InfluencedTraits(Dictionary<string, double> traits, Dictionary<string, double> shares,
                                                             IReadOnlyList<(string Kind, string Trait, double Change)> influences)
    {
        var changed = new Dictionary<string, double>(traits);
        foreach (var (kind, trait, change) in influences)
            changed[trait] += change * shares.GetValueOrDefault(kind, 0.0);
        return changed.ToDictionary(p => p.Key, p => Math.Min(1.0, Math.Max(0.0, p.Value)));
    }

    /// <summary>Counts, for each faction, the border cells it shares with each other one (a land cell is on a border if
    /// one of its four straight neighbours is land held by another faction); returns a grid marking those cells.</summary>
    public static bool[,] CountBorders(WaterMap water, int[,] cultureOf, List<Faction> factions)
    {
        int rows = cultureOf.GetLength(0), columns = cultureOf.GetLength(1);
        var onBorder = new bool[rows, columns];
        Coasts.Each(rows, columns, (y, x) =>
        {
            int owner = cultureOf[y, x];
            if (owner < 0 || water.Ocean[y, x])
                return;
            var touching = new SortedSet<int>();
            foreach (var (nx, ny) in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) })
                if (nx >= 0 && nx < columns && ny >= 0 && ny < rows && !water.Ocean[ny, nx])
                {
                    int other = cultureOf[ny, nx];
                    if (other >= 0 && other != owner)
                        touching.Add(other);
                }
            foreach (int other in touching)
                factions[owner].Border[other] = factions[owner].Border.GetValueOrDefault(other) + 1;
            onBorder[y, x] = touching.Count > 0;
        });
        return onBorder;
    }

    /// <summary>What `faction` thinks of `other`, -1 to 1. `memory` is what has happened between them (the history keeps
    /// it); `coveted` how much `faction` covets what `other` has, 0 to 1 (a greedy faction thinks less of a neighbour
    /// better off).</summary>
    public static double Opinion(Faction faction, Faction other, FactionRules rules, double memory = 0.0, double coveted = 0.0)
    {
        double envy = Envy * faction.Traits["greed"] * coveted;
        return Math.Min(1.0, Math.Max(-1.0, PathPart(faction, other, rules) + MetalPart(faction, other) + BorderPart(faction, other)
                                            + memory - envy + BeliefPart(faction, other, rules) + RacePart(faction, other, rules)));
    }

    /// <summary>What a path thinks of another, from the path opinions (PathOpinionDefault if not listed).</summary>
    public static double PathPart(Faction faction, Faction other, FactionRules rules) =>
        rules.PathOpinions.TryGetValue(faction.Path, out var row) && row.TryGetValue(other.Path, out var value) ? value : rules.PathOpinionDefault;

    /// <summary>A faction short of metal, facing one with metal to spare: a planner who is not greedy hopes to trade, a
    /// greedy faction covets. The shortage counts in full with none at all, the spare metal with twice what it needs.</summary>
    public static double MetalPart(Faction faction, Faction other)
    {
        double shortage = Math.Max(0.0, 1.0 - faction.MetalBalance());
        double spare = Math.Min(1.0, Math.Max(0.0, other.MetalBalance() - 1.0));
        double pressure = shortage * spare;
        double hope = TradeHope * faction.Traits["planning"] * (1.0 - faction.Traits["greed"]);
        double want = Coveting * faction.Traits["greed"];
        return pressure * (hope - want);
    }

    /// <summary>Sharing a border: a bold faction sees a rival, a cautious one feels watched (strongest at either extreme
    /// of risk).</summary>
    public static double BorderPart(Faction faction, Faction other)
    {
        int total = faction.Border.Values.Sum();
        if (total == 0)
            return 0.0;
        double shared = (double)faction.Border.GetValueOrDefault(other.Index) / total;
        double unease = Math.Abs(faction.Traits["risk"] - 0.5) * 2;
        return -BorderRivalry * shared * unease;
    }

    /// <summary>What a faction's belief about the god of death thinks of the other's; 0 if the table does not say.</summary>
    public static double BeliefPart(Faction faction, Faction other, FactionRules rules) =>
        rules.BeliefOpinions.TryGetValue(faction.Belief, out var row) ? row.GetValueOrDefault(other.Belief, 0.0) : 0.0;

    /// <summary>What a faction's race thinks of the other's: the first the table gives of its race's row, then the race
    /// it is a kind of, then "*"; in that row the other's race, then its race's race, then "*". 0 without races.</summary>
    public static double RacePart(Faction faction, Faction other, FactionRules rules, RaceRules? races = null)
    {
        if (rules.RaceOpinions.Count == 0 || faction.Race == null || other.Race == null)
            return 0.0;
        IEnumerable<string> Keys(string race)
        {
            yield return race;
            string? of = races?.Races.FirstOrDefault(r => r.Name == race)?.Of;
            if (of != null)
                yield return of;
            yield return "*";
        }
        foreach (var row in Keys(faction.Race))
            if (rules.RaceOpinions.TryGetValue(row, out var table))
                foreach (var column in Keys(other.Race))
                    if (table.TryGetValue(column, out var value))
                        return value;
        return 0.0;
    }

    /// <summary>The word for an opinion: the last relation whose lowest value it reaches.</summary>
    public static string RelationWord(double value, IReadOnlyList<(double Lowest, string Word)> relations)
    {
        string word = relations[0].Word;
        foreach (var (lowest, name) in relations)
            if (value >= lowest)
                word = name;
        return word;
    }
}
