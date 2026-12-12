// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>Attunement's patches at the start of the history: their size (cells of the history's grid), how many across
/// and down, the patches with land, where each patch's river runs on to, and each settlement's patches with how many of
/// its cells lie in each (in the order its cells are met, reading the map).</summary>
public sealed record MarkPatches(int Size, int Columns, int Rows, HashSet<(int Column, int Row)> Land,
                                 Dictionary<(int Column, int Row), (int Column, int Row)> Downstream,
                                 List<List<((int Column, int Row) Patch, int Cells)>> Lands);

/// <summary>
/// Attunement's mark is kept on patches of land a few cells wide (game step 64a, a port of the generator's
/// attunement.build_marks; the mark itself, year by year, is the game's history, src/Sim/Attunement.cs).
/// </summary>
public static class Attunement
{
    /// <summary>A patch is this many cells wide on a map 256 cells wide.</summary>
    public const int Patch = 4;

    static (int, int) PatchOf(int x, int y, int size) => (x / size, y / size);

    /// <summary>The patches of this map: which hold land, where their rivers run, and every settlement's land.</summary>
    public static MarkPatches Build(int places, int[,] owner, WaterMap water, double riverFlow)
    {
        int rows = owner.GetLength(0), columns = owner.GetLength(1);
        int size = Math.Max(1, (int)Math.Round(Patch * Math.Max(rows, columns) / 256.0, MidpointRounding.ToEven));
        var land = new HashSet<(int, int)>();
        Coasts.Each(rows, columns, (y, x) => { if (!water.Ocean[y, x]) land.Add(PatchOf(x, y, size)); });
        var lands = Enumerable.Range(0, places).Select(_ => new List<((int, int) Patch, int Cells)>()).ToList();
        Coasts.Each(rows, columns, (y, x) =>
        {
            int index = owner[y, x];
            if (index < 0)
                return;
            var patch = PatchOf(x, y, size);
            var list = lands[index];
            int at = list.FindIndex(p => p.Patch == patch);
            if (at < 0)
                list.Add((patch, 1));
            else
                list[at] = (patch, list[at].Cells + 1);
        });
        return new MarkPatches(size, (columns + size - 1) / size, (rows + size - 1) / size, land, Rivers(water, size, riverFlow), lands);
    }

    /// <summary>For every patch with a river, the patch its river runs on to: the cell with the most water in the patch
    /// is followed downhill until it leaves the patch; into the sea or off the map, it carries nothing on.</summary>
    static Dictionary<(int, int), (int, int)> Rivers(WaterMap water, int size, double riverFlow)
    {
        int rows = water.Ocean.GetLength(0), columns = water.Ocean.GetLength(1);
        var biggest = new Dictionary<(int, int), (double Flow, int X, int Y)>();
        Coasts.Each(rows, columns, (y, x) =>
        {
            double flow = water.Flow![y, x];
            if (flow < riverFlow || water.Ocean[y, x])
                return;
            var patch = PatchOf(x, y, size);
            if (!biggest.TryGetValue(patch, out var best) || flow > best.Flow)
                biggest[patch] = (flow, x, y);
        });
        var downstream = new Dictionary<(int, int), (int, int)>();
        foreach (var (patch, (_, sx, sy)) in biggest)
        {
            int x = sx, y = sy;
            while (PatchOf(x, y, size) == patch && Water.Below(water.Steps, y, x) is var (by, bx))
                (x, y) = (bx, by);
            if (PatchOf(x, y, size) != patch && !water.Ocean[y, x])
                downstream[patch] = PatchOf(x, y, size);
        }
        return downstream;
    }
}
