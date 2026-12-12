// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>A mine or a cave entrance: its cell, and the resource ("iron", "salt" ...) or the cave ("limestone",
/// "lava_tube", "sea_cave").</summary>
public sealed record Site(int X, int Y, string Kind);

/// <summary>The world's mines, by resource in the order of the rules, the best first; and its cave entrances.</summary>
public sealed record GeologyMap(IReadOnlyList<Site> Mines, IReadOnlyList<Site> Caves);

/// <summary>
/// Mines of many resources, and cave entrances (game step 62, a port of the generator's north/geology.py). Every
/// resource and cave says which places suit it: mountains, fault lines, volcanoes, salt flats and so on. Places makes a
/// grid of true and false for each kind of place; then for each resource every cell of its places is a candidate, each
/// gets a repeatable random number from its position and the seed (the noise's own hash, so the same seed gives the same
/// mines), and the best are taken, kept `spacing` apart, until there are `count` of them (times the world's area).
///
/// Nothing here changes the land: it says where things are.
/// </summary>
public static class Geology
{
    /// <summary>A grid of true and false for every kind of place a resource may need (GeologyRules.Places).</summary>
    public static Dictionary<string, bool[,]> Places(double[,] h, WaterMap made, double[,] rainfall, int[,] biomes,
                                                     BiomeRules biomeRules, double cell, bool[,] faults,
                                                     IReadOnlyList<Volcano> volcanoList, CoastMap shores, double seaLevel,
                                                     double peakMetres, GeologyRules rules)
    {
        int rows = h.GetLength(0), columns = h.GetLength(1);
        var lakes = made.LakeCells();
        var metres = Climate.Metres(h, seaLevel, peakMetres);
        int near = Math.Max(1, (int)Math.Round(rules.Near / cell));
        var volcanoes = new bool[rows, columns];
        foreach (var volcano in volcanoList)
            if (volcano.Kind != "seamount")
                volcanoes[volcano.Y, volcano.X] = true;
        var byFault = Grid.Grow(faults, near);
        var byVolcano = Grid.Grow(volcanoes, near);
        var bySea = Grid.Grow(made.Ocean, 1);
        var wetNames = new HashSet<string> { "bog", "fen", "marsh", "swamp" };
        var places = GeologyRules.Places.ToDictionary(p => p, _ => new bool[rows, columns]);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                bool land = !made.Ocean[r, c] && !lakes[r, c];
                if (!land)
                    continue;
                places["land"][r, c] = true;
                places["mountains"][r, c] = metres[r, c] >= rules.MountainMetres;
                places["hills"][r, c] = metres[r, c] >= rules.HillMetres;
                places["lowland"][r, c] = metres[r, c] < rules.HillMetres;
                places["faults"][r, c] = byFault[r, c];
                places["volcanoes"][r, c] = byVolcano[r, c];
                places["salt_flats"][r, c] = made.SaltFlats?[r, c] ?? false;
                places["dry"][r, c] = rainfall[r, c] < rules.DryRain;
                places["wet_low"][r, c] = biomes[r, c] >= 0 && wetNames.Contains(biomeRules.Biomes[biomes[r, c]].Name);
                places["coast"][r, c] = bySea[r, c];
                places["cliffs"][r, c] = shores.Kind[r, c] == Coasts.Cliff;
            }
        return places;
    }

    /// <summary>Up to `count` cells of `where`, the luckiest first (the noise's hash of the cell and `seed`; ties by
    /// reading order), kept `spacing` world units apart.</summary>
    public static List<(int X, int Y)> Pick(bool[,] where, int count, double spacing, double cell, long seed)
    {
        int rows = where.GetLength(0), columns = where.GetLength(1);
        var candidates = new List<int>();
        for (int i = 0; i < rows * columns; i++)
            if (where[i / columns, i % columns])
                candidates.Add(i);
        if (candidates.Count == 0 || count <= 0)
            return new List<(int, int)>();
        var bestFirst = candidates.OrderBy(i => -Sim.Noise.Lattice(i % columns, i / columns, seed)).ThenBy(i => i);
        return Plates.Spaced(bestFirst, columns, cell, spacing).Take(count).Select(i => (i % columns, i / columns)).ToList();
    }

    /// <summary>The world's mines and cave entrances. `area` is the world's size in square world units.</summary>
    public static GeologyMap Find(double[,] h, WaterMap made, double[,] rainfall, int[,] biomes, BiomeRules biomeRules,
                                  double cell, bool[,] faults, IReadOnlyList<Volcano> volcanoes, CoastMap shores,
                                  double seaLevel, double peakMetres, GeologyRules rules, long seed, double area = 1.0)
    {
        var where = Places(h, made, rainfall, biomes, biomeRules, cell, faults, volcanoes, shores, seaLevel, peakMetres, rules);
        int rows = h.GetLength(0), columns = h.GetLength(1);
        var mines = new List<Site>();
        for (int number = 0; number < rules.Resources.Count; number++)
        {
            var resource = rules.Resources[number];
            var suits = new bool[rows, columns];
            foreach (var place in resource.Where)
                Coasts.Each(rows, columns, (r, c) => suits[r, c] |= where[place][r, c]);
            foreach (var (x, y) in Pick(suits, (int)Math.Round(resource.Count * area), resource.Spacing, cell, seed + 1009 + number * 17))
                mines.Add(new Site(x, y, resource.Name));
        }
        var xs = Enumerable.Range(0, columns).Select(c => (c + 0.5) * cell).ToArray();
        var ys = Enumerable.Range(0, rows).Select(r => (r + 0.5) * cell).ToArray();
        var limestone = Plates.Noise(xs, ys, rules.KarstSize, seed + 1201, 3);
        var cavePlaces = new Dictionary<string, bool[,]>
        {
            ["limestone"] = new bool[rows, columns],
            ["lava_tube"] = where["volcanoes"],
            ["sea_cave"] = where["cliffs"],
        };
        Coasts.Each(rows, columns, (r, c) =>
            cavePlaces["limestone"][r, c] = where["hills"][r, c] && limestone[r, c] > 0.1 && rainfall[r, c] > rules.KarstRain);
        var caves = new List<Site>();
        for (int number = 0; number < rules.Caves.Count; number++)
        {
            var cave = rules.Caves[number];
            foreach (var (x, y) in Pick(cavePlaces[cave.Name], (int)Math.Round(cave.Count * area), cave.Spacing, cell, seed + 1301 + number * 17))
                caves.Add(new Site(x, y, cave.Name));
        }
        return new GeologyMap(mines, caves);
    }
}
