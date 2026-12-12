// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>One place where people live: its cell, how good the site is (0 to 1), the land it farms (cells), the food
/// that land grows, how many people that feeds (its capacity) and how many live there. The peoples and the history
/// fill in the rest.</summary>
public sealed class Settlement
{
    public required int X { get; init; }
    public required int Y { get; init; }
    public required double Score { get; init; }
    public int Land { get; set; }
    public double Food { get; set; }
    public int Capacity { get; set; }
    public int Population { get; set; }
    public bool Ruined { get; set; }
    /// <summary>Its name and the people living there (index into the cultures), from the peoples (step 63b).</summary>
    public string Name { get; set; } = "";
    public int? Culture { get; set; }
}

/// <summary>What the settlements work out: every cell's site score and its parts, the settlements (best site first),
/// and which settlement holds each cell (-1: none).</summary>
public sealed record Settled(double[,] Scores, IReadOnlyDictionary<string, double[,]> Parts, List<Settlement> Settlements,
                             int[,] Owner);

/// <summary>
/// Settlements: where people choose to live, and how many of them there are (game step 63, a port of the generator's
/// north/settlements.py).
///
/// 1. **Score every piece of land** from 0 (no one would live here) to 1 (ideal), from five parts, each 0 to 1,
///    weighted: fresh water near, the food its biome grows, a comfortable temperature, flat land, the coast near.
/// 2. **Choose the sites:** the best-scoring land first, skipping any place too close to one already chosen; a pinch
///    of the seed's luck keeps sites of nearly equal score from lining up in rows.
/// 3. **Share out the land:** every cell goes to the settlement that reaches it most cheaply over the land, within
///    reach (Grid.CheapestOwners), so borders come to rest on ridges and along rivers.
/// 4. **Count the people:** the food a settlement's land grows says how many it can feed; a new one holds 40 to 90 %.
///
/// Everything that depends on distance is measured on a 256 × 256 map and scaled, so the same settings give the same
/// world at any size.
/// </summary>
public static class Settlements
{
    public const int ReferenceSize = 256;
    /// <summary>A river counts as fresh water from this much flow.</summary>
    public const double FreshWaterFlow = 50;
    /// <summary>How far (cells of a 256 map) the fresh water and coast scores reach before falling to 0.</summary>
    public const int FreshWaterReach = 8, CoastReach = 6;
    /// <summary>A slope of this many metres from one cell of a 256 map to the next scores 0 for flat land.</summary>
    public const double SteepestSettledSlope = 250;
    /// <summary>Outside the comfortable temperatures, the climate score falls to 0 over this many degrees.</summary>
    public const double ClimateFalloff = 10;
    /// <summary>The score's parts, in the order they are added up.</summary>
    public static readonly string[] Parts = { "fresh_water", "food", "climate", "flat_land", "coast" };

    /// <summary>Scores the land, places the settlements, shares out the land and counts the people. `area` is the
    /// world's size in square world units; `riverFlow` the flow from which water is a river (for borders along rivers).</summary>
    public static Settled Build(double[,] heights, WaterMap water, double[,] temperature, int[,] biomes, BiomeRules biomeRules,
                                double seaLevel, double peakMetres, SettlementRules rules, long seed, double area, double riverFlow)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var (scores, parts) = SiteScores(heights, water, temperature, biomes, biomeRules, seaLevel, peakMetres, rules);
        var chosen = ChooseSites(scores, rules, seed, area);
        var owner = ShareLand(chosen, water, DistanceCells(rules.MinDistance, columns, rows),
                              BorderCosts(heights, water, seaLevel, rules, riverFlow));
        CountPeople(chosen, owner, parts["food"], rules, seed);
        return new Settled(scores, parts, chosen, owner);
    }

    /// <summary>A distance in cells of a 256 map, as cells of this map (at least 1).</summary>
    public static int DistanceCells(double distance, int columns, int rows) =>
        Math.Max(1, (int)Math.Round(distance * Math.Max(columns, rows) / ReferenceSize));

    /// <summary>The site score of every cell (0 on water), and the five parts it is made of.</summary>
    public static (double[,] Scores, Dictionary<string, double[,]> Parts) SiteScores(
        double[,] heights, WaterMap water, double[,] temperature, int[,] biomes, BiomeRules biomeRules, double seaLevel,
        double peakMetres, SettlementRules rules)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var lake = water.LakeCells();
        // Salt and mineral lakes are no use to drink or to water fields; a delta's channels are river water.
        var drinkable = new bool[rows, columns];
        for (int n = 0; n < water.Lakes.Count; n++)
            if (water.KindOf(n) == "fresh")
                foreach (var (x, y) in water.Lakes[n])
                    drinkable[y, x] = true;
        var fresh = new bool[rows, columns];
        var land = new bool[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
        {
            land[r, c] = !water.Ocean[r, c] && !lake[r, c];
            fresh[r, c] = drinkable[r, c] || (water.Channels?[r, c] ?? false) || (land[r, c] && water.Flow![r, c] >= FreshWaterFlow);
        });
        var food = new double[rows, columns];
        var climate = new double[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
        {
            food[r, c] = biomes[r, c] < 0 ? 0.0 : rules.BiomeFood.GetValueOrDefault(biomeRules.Biomes[biomes[r, c]].Name, rules.DefaultFood);
            climate[r, c] = Comfort(temperature[r, c], rules.ComfortableTemperature);
        });
        var parts = new Dictionary<string, double[,]>
        {
            ["fresh_water"] = Nearness(fresh, FreshWaterReach),
            ["coast"] = Nearness(water.Ocean, CoastReach),
            ["food"] = food,
            ["climate"] = climate,
            ["flat_land"] = Flatness(heights, seaLevel, peakMetres),
        };
        // The weighted average of the parts, added part by part in the order of Parts as Python's sum() adds; 0 on water.
        var weights = Parts.Select(p => rules.SiteWeights.GetValueOrDefault(p, 0)).ToArray();
        double totalWeight = Grid.PythonSum(weights);
        var scores = new double[rows, columns];
        if (totalWeight == 0)
            return (scores, parts);
        Coasts.Each(rows, columns, (r, c) =>
            scores[r, c] = land[r, c] ? Grid.PythonSum(Parts.Select((p, k) => weights[k] * parts[p][r, c])) / totalWeight : 0.0);
        return (scores, parts);
    }

    /// <summary>1 inside the comfortable range, falling to 0 at ClimateFalloff degrees outside it.</summary>
    public static double Comfort(double temperature, (double Low, double High) comfortable)
    {
        if (comfortable.Low <= temperature && temperature <= comfortable.High)
            return 1.0;
        double outside = temperature < comfortable.Low ? comfortable.Low - temperature : temperature - comfortable.High;
        return Math.Max(0.0, 1.0 - outside / ClimateFalloff);
    }

    /// <summary>1 for level ground, falling to 0 at SteepestSettledSlope: the largest climb or drop to one of the four
    /// neighbours, in metres, scaled to a 256 map.</summary>
    public static double[,] Flatness(double[,] heights, double seaLevel, double peakMetres)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        double cellScale = (double)ReferenceSize / Math.Max(rows, columns);
        var metres = Climate.Metres(heights, seaLevel, peakMetres);
        var flat = new double[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
        {
            double steepest = 0;
            foreach (var (dr, dc) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
            {
                int ar = r + dr, ac = c + dc;
                if (ar >= 0 && ac >= 0 && ar < rows && ac < columns)
                    steepest = Math.Max(steepest, Math.Abs(metres[r, c] - metres[ar, ac]));
            }
            flat[r, c] = Math.Max(0.0, 1.0 - steepest / cellScale / SteepestSettledSlope);
        });
        return flat;
    }

    /// <summary>1 on a source cell, falling to 0 at `reach` cells (of a 256 map) away.</summary>
    public static double[,] Nearness(bool[,] sources, int reach)
    {
        int rows = sources.GetLength(0), columns = sources.GetLength(1);
        int reachCells = DistanceCells(reach, columns, rows);
        var points = new List<(int X, int Y)>();
        Coasts.Each(rows, columns, (r, c) => { if (sources[r, c]) points.Add((c, r)); });
        var steps = Grid.StepsOut(points, rows, columns, reachCells).Steps;
        var near = new double[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
            near[r, c] = steps[r, c] < 0 ? 0.0 : Math.Max(0.0, 1.0 - (double)steps[r, c] / reachCells));
        return near;
    }

    /// <summary>The best sites, at least MinDistance apart, best first (ties higher up the map, then further left).</summary>
    public static List<Settlement> ChooseSites(double[,] scores, SettlementRules rules, long seed, double area = 1.0)
    {
        int rows = scores.GetLength(0), columns = scores.GetLength(1);
        int apart = DistanceCells(rules.MinDistance, columns, rows);
        var candidates = new List<(double Ranked, int X, int Y)>();
        Coasts.Each(rows, columns, (r, c) =>
        {
            if (scores[r, c] >= rules.MinSiteScore)    // a tiny nudge from the seed, so equal scores do not favour a corner
                candidates.Add((scores[r, c] + (Sim.Noise.Lattice(c, r, seed + 211) - 0.5) * 0.02, c, r));
        });
        int most = (int)Math.Round(rules.MaxSettlements * area);
        var chosen = new List<Settlement>();
        foreach (var (_, x, y) in candidates.OrderBy(k => -k.Ranked).ThenBy(k => k.Y).ThenBy(k => k.X))
        {
            if (chosen.Count >= most)
                break;
            if (chosen.All(o => Math.Sqrt((x - o.X) * (x - o.X) + (y - o.Y) * (y - o.Y)) >= apart))
                chosen.Add(new Settlement { X = x, Y = y, Score = scores[y, x] });
        }
        return chosen;
    }

    /// <summary>Which settlement each cell of land belongs to (-1: none): the one that reaches it most cheaply over the
    /// land, within `reach` cells as the crow flies; without costs, the nearest by steps. Lakes and the sea belong to
    /// no one.</summary>
    public static int[,] ShareLand(IReadOnlyList<Settlement> settlements, WaterMap water, int reach, double[,]? cost)
    {
        int rows = water.Ocean.GetLength(0), columns = water.Ocean.GetLength(1);
        var lake = water.LakeCells();
        var land = new bool[rows, columns];
        Coasts.Each(rows, columns, (r, c) => land[r, c] = !water.Ocean[r, c] && !lake[r, c]);
        var places = settlements.Select(s => (s.X, s.Y)).ToList();
        if (cost != null)
            return Grid.CheapestOwners(cost, places, land, reach);
        return Grid.StepsOut(places, rows, columns, reach, land, Enumerable.Range(0, settlements.Count).ToList()).Owner;
    }

    /// <summary>What stepping onto each cell costs when the land is shared out (null: count steps): 1, plus
    /// BorderHeightCost times the height above the sea (0 on the shore, 1 at the highest peak), plus BorderRiverCost
    /// where a river runs (a flow of at least `riverFlow`).</summary>
    public static double[,]? BorderCosts(double[,] heights, WaterMap water, double seaLevel, SettlementRules rules, double? riverFlow)
    {
        if (rules.BorderHeightCost == 0 && rules.BorderRiverCost == 0)
            return null;
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var cost = new double[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
        {
            double height = Math.Max(0.0, (heights[r, c] - seaLevel) / (1.0 - seaLevel));
            cost[r, c] = 1.0 + rules.BorderHeightCost * height;
            if (rules.BorderRiverCost != 0 && riverFlow != null && water.Flow != null)
                cost[r, c] += rules.BorderRiverCost * (water.Flow[r, c] >= riverFlow ? 1 : 0);
        });
        return cost;
    }

    /// <summary>Each settlement's land, food, capacity and people: newly founded, between 40 % and 90 % of what its
    /// land can feed (the seed's luck at its cell).</summary>
    public static void CountPeople(List<Settlement> settlements, int[,] owner, double[,] food, SettlementRules rules, long seed)
    {
        CountLand(settlements, owner, food, rules);
        foreach (var settlement in settlements)
        {
            double filled = 0.4 + 0.5 * Sim.Noise.Lattice(settlement.X, settlement.Y, seed + 307);
            settlement.Population = (int)Math.Round(settlement.Capacity * filled);
        }
    }

    /// <summary>Each settlement's land (the cells it farms), the food they grow (added cell by cell in reading order),
    /// and the people that feeds (its capacity). With `water`, cells now under sea or lake are not farmed.</summary>
    public static void CountLand(List<Settlement> settlements, int[,] owner, double[,] food, SettlementRules rules, WaterMap? water = null)
    {
        int rows = owner.GetLength(0), columns = owner.GetLength(1);
        double cellShare = (double)(ReferenceSize * ReferenceSize) / (rows * columns);
        var lake = water?.LakeCells();
        var counts = new int[settlements.Count];
        var sums = new double[settlements.Count];
        Coasts.Each(rows, columns, (r, c) =>
        {
            int held = owner[r, c];
            if (held < 0 || (water != null && (water.Ocean[r, c] || lake![r, c])))
                return;
            counts[held]++;
            sums[held] += food[r, c] * cellShare;
        });
        for (int i = 0; i < settlements.Count; i++)
        {
            settlements[i].Land = counts[i];
            settlements[i].Food = counts[i] > 0 ? sums[i] : 0.0;
            settlements[i].Capacity = (int)Math.Round(settlements[i].Food * rules.PeoplePerFood);
        }
    }
}
