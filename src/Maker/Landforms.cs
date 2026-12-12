// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>Every cell's landform (a Landforms.Kinds place), and the mesas and canyons (with gorges), the largest first.</summary>
public sealed record LandformMap(int[,] Kind, IReadOnlyList<Feature> Mesas, IReadOnlyList<Feature> Canyons);

/// <summary>
/// Landforms of dry and worn land: mesas, badlands, canyons, gorges and inland cliffs (game step 62, a port of the
/// generator's north/landforms.py). Two steps:
///
/// **Shaping, before the water** (ShapeDryLands). In dry land rock wears in two ways rain would soon smooth away:
/// - **Mesas:** where hard layers of rock lie on soft ones, the land wears into steps, a flat top of hard rock and a
///   steep side where the soft rock below crumbles. The heights of dry uplands are *terraced*: within every MesaStep
///   of height most is flattened and the rest becomes a steep riser.
/// - **Badlands:** soft, dry land cut into countless gullies, here *ridged noise* (1 - |noise|, sharp-crested like a
///   gully network) cut into it.
///
/// **Finding, after the water** (Find): a **canyon** or **gorge** is a river with high ground close on both sides (dry
/// land: canyon; wet: gorge); an **inland cliff** is very steep land away from the coast; a **mesa** a terraced flat top
/// with steep sides all round; **badlands** where the gullies were cut.
/// </summary>
public static class Landforms
{
    public static readonly string[] Kinds = { "none", "canyon", "gorge", "inland cliff", "mesa", "badlands" };
    public const int Canyon = 1, Gorge = 2, InlandCliff = 3, Mesa = 4, Badlands = 5;

    /// <summary>0 where the rain is `dry` + `fade` mm or more, 1 where it is `dry` or less, and in between.</summary>
    static double Dryness(double rain, double dry, double fade) => Math.Clamp((dry + fade - rain) / Math.Max(fade, 1e-9), 0, 1);

    /// <summary>a // b as NumPy works it out (from the remainder, then rounded), so a height on a step's very edge
    /// lands on the same step as in the generator.</summary>
    internal static double FloorDivide(double a, double b)
    {
        double mod = a % b;                          // C#'s % on doubles is C's fmod: exact
        double div = (a - mod) / b;
        if (mod != 0 && (b < 0) != (mod < 0))
            div -= 1.0;
        if (div == 0)
            return 0.0 * (a / b);                    // keeps the sign, as NumPy's copysign
        double floor = Math.Floor(div);
        return div - floor > 0.5 ? floor + 1.0 : floor;
    }

    /// <summary>Terraces dry uplands into mesas and cuts gullies into dry land, in place on `heights`. `rain` is the
    /// yearly rain (mm), the erosion's guess (null: nothing to do). Returns each cell's badland strength, 0 to 1.</summary>
    public static double[,] ShapeDryLands(double[,] heights, double[,]? rain, double seaLevel, double cell, LandformRules rules, long seed)
    {
        int rows = heights.GetLength(0), columns = heights.GetLength(1);
        var badland = new double[rows, columns];
        if (rain == null)
            return badland;
        var xs = Enumerable.Range(0, columns).Select(c => (c + 0.5) * cell).ToArray();
        var ys = Enumerable.Range(0, rows).Select(r => (r + 0.5) * cell).ToArray();
        var gullyNoise = Plates.Noise(xs, ys, rules.BadlandSize, seed + 901, 4);
        var softNoise = Plates.Noise(xs, ys, rules.SoftRockSize, seed + 907, 3);
        double step = rules.MesaStep, flat = 1 - rules.MesaRiser;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                double h = heights[r, c];
                bool land = h > seaLevel;
                // Mesas: terraced steps, blended in with the dryness and with the height above MesaLowest.
                double within = (h % step) / step;
                double rise = Math.Clamp((within - flat) / rules.MesaRiser, 0, 1);
                double terraced = FloorDivide(h, step) * step + step * rise * rise * (3 - 2 * rise);  // flat, then a smooth steep rise
                double heightShare = Math.Clamp((h - rules.MesaLowest) / (rules.MesaStep * 2), 0, 1);
                double mesa = Dryness(rain[r, c], rules.MesaDry, rules.MesaFade) * heightShare * (land ? 1 : 0);
                double shaped = h + (terraced - h) * mesa;
                // Badlands: ridged gullies in dry land below the mesa country, where the rock is soft.
                double gullies = 1 - Math.Abs(gullyNoise[r, c]);
                double soft = Math.Clamp((softNoise[r, c] - (0.5 - rules.SoftRockShare) * 0.6) / 0.1, 0, 1);
                double strength = Dryness(rain[r, c], rules.BadlandDry, rules.MesaFade) * (land ? 1 : 0) * (1 - heightShare) * soft;
                double cut = rules.BadlandDepth * Math.Pow(gullies, 4) * strength;
                heights[r, c] = land ? Math.Max(shaped - cut, seaLevel + 0.001) : shaped;
                badland[r, c] = strength;
            }
        return badland;
    }

    /// <summary>For every cell, the highest height within `reach` cells (a square, cut off at the map's edge).</summary>
    public static double[,] HighestNear(double[,] h, int reach)
    {
        int rows = h.GetLength(0), columns = h.GetLength(1);
        // A square's highest is the highest of each row's highest: along the rows first, then down the columns.
        var across = new double[rows, columns];
        var line = new double[Math.Max(rows, columns)];
        var best = new double[Math.Max(rows, columns)];
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++) line[c] = h[r, c];
            WindowMax(line, columns, reach, best);
            for (int c = 0; c < columns; c++) across[r, c] = best[c];
        }
        var result = new double[rows, columns];
        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++) line[r] = across[r, c];
            WindowMax(line, rows, reach, best);
            for (int r = 0; r < rows; r++) result[r, c] = best[r];
        }
        return result;
    }

    /// <summary>For each place in `values` (the first `n`), the highest within `reach` places either side: a queue of
    /// places whose values fall from front to back, so every value goes in and out once.</summary>
    static void WindowMax(double[] values, int n, int reach, double[] best)
    {
        var queue = new LinkedList<int>();
        int added = 0;
        for (int i = 0; i < n; i++)
        {
            for (; added < n && added <= i + reach; added++)
            {
                while (queue.Count > 0 && values[queue.Last!.Value] <= values[added])
                    queue.RemoveLast();
                queue.AddLast(added);
            }
            while (queue.First!.Value < i - reach)
                queue.RemoveFirst();
            best[i] = values[queue.First.Value];
        }
    }

    /// <summary>Every cell's landform (see the class's notes). `made` is the water, `rainfall` the climate's rain,
    /// `badland` what ShapeDryLands returned.</summary>
    public static LandformMap Find(double[,] h, WaterMap made, double[,] rainfall, double[,] badland, double cell,
                                   double seaLevel, LandformRules rules)
    {
        int rows = h.GetLength(0), columns = h.GetLength(1);
        var lakes = made.LakeCells();
        var sea = made.Ocean;
        var land = new bool[rows, columns];
        Coasts.Each(rows, columns, (r, c) => land[r, c] = !sea[r, c] && !lakes[r, c]);
        var kind = new int[rows, columns];
        const double SmallWorld = 1.0 / 512;                     // Smallest* are counted in cells of this size
        double Area(double cells) => cells * Math.Pow(SmallWorld / cell, 2);
        int Cells(double length) => Math.Max(1, (int)Math.Round(length / cell));

        var steep = Grid.Steepness(h, cell);
        var nearSea = Grid.Grow(sea, 2);
        Coasts.Each(rows, columns, (r, c) =>
        {
            if (land[r, c] && badland[r, c] >= 0.5)
                kind[r, c] = Badlands;
            if (land[r, c] && !nearSea[r, c] && steep[r, c] >= rules.InlandCliffSlope)
                kind[r, c] = InlandCliff;
        });

        // Mesas: flat tops of terraced land with a steep edge close by on every side, as high as all around.
        var terraced = new bool[rows, columns];
        var steepTerraced = new bool[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
        {
            terraced[r, c] = land[r, c] && rainfall[r, c] < rules.MesaDry + rules.MesaFade && h[r, c] > rules.MesaLowest;
            steepTerraced[r, c] = terraced[r, c] && steep[r, c] >= rules.InlandCliffSlope / 2;
        });
        var edge = Grid.Grow(steepTerraced, Cells(0.01));
        var highest = HighestNear(h, Cells(rules.MesaReach));
        var mesa = new bool[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
            mesa[r, c] = terraced[r, c] && steep[r, c] < rules.InlandCliffSlope / 4 && edge[r, c]
                         && h[r, c] >= highest[r, c] - rules.MesaStep * 0.3);
        var mesas = Coasts.Features(mesa, new double[rows, columns], Area(rules.SmallestMesa), deepest: true);
        foreach (var positions in Grid.Areas(mesa))
            if (positions.Count >= Area(rules.SmallestMesa))
                foreach (int p in positions)
                    kind[p / columns, p % columns] = Mesa;

        // Canyons and gorges: rivers with high ground close by.
        int reach = Cells(rules.CanyonReach);
        var near = HighestNear(h, reach);
        var deep = new bool[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
            deep[r, c] = land[r, c] && made.Flow![r, c] >= rules.RiverFlow && near[r, c] - h[r, c] >= rules.CanyonDepth);
        var walls = Grid.Grow(deep, Math.Max(1, reach / 2));
        var canyonCells = new bool[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
        {
            if (!walls[r, c] || !land[r, c])
                return;
            if (kind[r, c] != Mesa)
                kind[r, c] = rainfall[r, c] < rules.CanyonDry ? Canyon : Gorge;
            canyonCells[r, c] = kind[r, c] is Canyon or Gorge;
        });
        var canyons = Coasts.Features(canyonCells, new double[rows, columns], Area(rules.SmallestCanyon), deepest: false);
        return new LandformMap(kind, mesas, canyons);
    }
}
