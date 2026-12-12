// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>A race's homeland: the cell it is on, and the race.</summary>
public sealed record Homeland(int X, int Y, string Kind);

/// <summary>
/// The races' homelands (game step 63, a port of the generator's north/races.py). For every race with homelands: a cell
/// suits it when its biome is one of the race's biomes (a race of the sea has none, and lives in the sea) and, if the
/// race lists places, it is one of them too (mountains, cliffs, the coast ...: the places the mines use, plus "sea",
/// shallow sea near land). Among the cells that suit it, the luckiest are taken, kept the race's spacing apart, as for
/// mines. Sub-races and threats get no homelands: sub-races live in their race's, and the history gives threats lairs.
/// </summary>
public static class Races
{
    /// <summary>The homelands of every race that has them, race by race in the order of the rules.</summary>
    public static List<Homeland> FindHomelands(double[,] h, WaterMap made, double[,] rainfall, int[,] biomes, BiomeRules biomeRules,
                                               double cell, bool[,] faults, IReadOnlyList<Volcano> volcanoes, CoastMap shores,
                                               double seaLevel, double peakMetres, GeologyRules geologyRules, RaceRules rules,
                                               long seed, double area = 1.0)
    {
        int rows = h.GetLength(0), columns = h.GetLength(1);
        var where = Geology.Places(h, made, rainfall, biomes, biomeRules, cell, faults, volcanoes, shores, seaLevel, peakMetres, geologyRules);
        var nearLand = Grid.Grow(where["land"], Math.Max(1, (int)Math.Round(rules.SeaReach / cell)));
        var sea = new bool[rows, columns];
        Coasts.Each(rows, columns, (r, c) => sea[r, c] = made.Ocean[r, c] && nearLand[r, c]);
        where["sea"] = sea;
        var inWorld = new HashSet<string>();
        foreach (int b in biomes)
            if (b >= 0)
                inWorld.Add(biomeRules.Biomes[b].Name);
        var found = new List<Homeland>();
        for (int number = 0; number < rules.Races.Count; number++)
        {
            var race = rules.Races[number];
            if (race.Of != null || race.Homelands == 0)
                continue;
            var present = race.Biomes.Where(inWorld.Contains).ToHashSet();
            if (race.Biomes.Count > 0 && present.Count == 0)
                continue;                                  // none of its biomes is in this world
            var good = new bool[rows, columns];
            Coasts.Each(rows, columns, (r, c) =>
            {
                bool biomeFits = race.Biomes.Count == 0 || (biomes[r, c] >= 0 && present.Contains(biomeRules.Biomes[biomes[r, c]].Name));
                bool placeFits = race.Places == null || race.Places.Any(place => where[place][r, c]);
                good[r, c] = biomeFits && placeFits;
            });
            foreach (var (x, y) in Geology.Pick(good, (int)Math.Round(race.Homelands * area), race.Spacing, cell, seed + 1409 + number * 17))
                found.Add(new Homeland(x, y, race.Name));
        }
        return found;
    }
}
