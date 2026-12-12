// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>
/// Puts what the history made on its regions back on the map's cells (game step 64b, a port of the generator's
/// coarse.FineView), for a map finer than the history's grid: a town stands on the best site among its region's cells;
/// a named river at the map's river mouth nearest its region, a lake on the map's lake; a route runs through the middles
/// of its regions, rounded; and borders follow the regions with their edges bent a little by noise, so they do not show
/// the grid.
/// </summary>
public sealed class FineView
{
    /// <summary>How far a border's edge may bend, in regions, and the size of the bends.</summary>
    public const double Bend = 0.6, BendSize = 3.0;

    readonly int f, rows, columns;
    readonly bool[,] ocean;
    readonly double[,] scores;
    readonly double[,] heights;
    readonly List<(int X, int Y)> rivers, lakes;
    readonly double cell;
    readonly long seed;
    readonly HashSet<(int, int)> taken = new();

    /// <summary>`scores` are the map's own site scores (Settlements.SiteScores on the map), `riverCells` its river mouths
    /// and `lakeCells` its lakes' cells.</summary>
    public FineView(int f, bool[,] ocean, double[,] scores, IEnumerable<(int X, int Y)> riverCells, IEnumerable<(int X, int Y)> lakeCells,
                    double cell, long seed, double[,] heights)
    {
        (this.f, this.ocean, this.cell, this.seed, this.heights) = (f, ocean, cell, seed, heights);
        rows = ocean.GetLength(0);
        columns = ocean.GetLength(1);
        this.scores = new double[rows, columns];
        Coasts.Each(rows, columns, (r, c) => this.scores[r, c] = ocean[r, c] ? -1.0 : scores[r, c]);
        rivers = riverCells.ToList();
        lakes = lakeCells.ToList();
    }

    /// <summary>The map cells of region (x, y): (top, bottom, left, right), the bottom and right left out.</summary>
    (int Top, int Bottom, int Left, int Right) Block(int x, int y) =>
        (y * f, Math.Min(rows, (y + 1) * f), x * f, Math.Min(columns, (x + 1) * f));

    public (int X, int Y) Middle(int x, int y)
    {
        var (top, bottom, left, right) = Block(x, y);
        return (Math.Min(columns - 1, (left + right) / 2), Math.Min(rows - 1, (top + bottom) / 2));
    }

    /// <summary>The map cell a town of region (x, y) stands on: the best site among the region's land not yet taken.</summary>
    public (int X, int Y) Town(int x, int y)
    {
        var (top, bottom, left, right) = Block(x, y);
        double best = double.NegativeInfinity;
        (int X, int Y)? found = null;
        for (int r = top; r < bottom; r++)
            for (int c = left; c < right; c++)
            {
                double score = taken.Contains((c, r)) ? -2.0 : scores[r, c];
                if (score > best)
                    (best, found) = (score, (c, r));
            }
        if (found == null || best < 0)
            return Land(x, y);
        taken.Add(found.Value);
        return found.Value;
    }

    /// <summary>The land cell nearest the middle of region (x, y), within two regions, or the middle itself.</summary>
    public (int X, int Y) Land(int x, int y)
    {
        var (mx, my) = Middle(x, y);
        int reach = 2 * f;
        int top = Math.Max(0, my - reach), bottom = Math.Min(rows, my + reach + 1);
        int left = Math.Max(0, mx - reach), right = Math.Min(columns, mx + reach + 1);
        long best = long.MaxValue;
        (int X, int Y) found = (mx, my);
        for (int r = top; r < bottom; r++)
            for (int c = left; c < right; c++)
                if (!ocean[r, c])
                {
                    long d = (long)(c - mx) * (c - mx) + (long)(r - my) * (r - my);
                    if (d < best)
                        (best, found) = (d, (c, r));
                }
        return found;
    }

    /// <summary>The cell of `cells` nearest the middle of region (x, y), within two regions; else the nearest land.</summary>
    (int X, int Y) NearestOf(int x, int y, List<(int X, int Y)> cells)
    {
        var (mx, my) = Middle(x, y);
        if (cells.Count == 0)
            return Land(x, y);
        var best = cells.OrderBy(c => (long)(c.X - mx) * (c.X - mx) + (long)(c.Y - my) * (c.Y - my)).ThenBy(c => c.Y).ThenBy(c => c.X).First();
        return Math.Sqrt((best.X - mx) * (best.X - mx) + (best.Y - my) * (best.Y - my)) <= 2 * f ? best : Land(x, y);
    }

    /// <summary>Where a named place stands on the map: a river at a river mouth, a lake on a lake, a peak on its region's
    /// highest land, a sea in its region's middle, the rest on land.</summary>
    public (int X, int Y) Place(NamedPlace named)
    {
        switch (named.Kind)
        {
            case "river": return NearestOf(named.X, named.Y, rivers);
            case "lake": return NearestOf(named.X, named.Y, lakes);
            case "sea" or "ocean": return Middle(named.X, named.Y);
            case "peak":
            {
                var (top, bottom, left, right) = Block(named.X, named.Y);
                double best = double.NegativeInfinity;
                (int X, int Y) found = (left, top);
                for (int r = top; r < bottom; r++)
                    for (int c = left; c < right; c++)
                    {
                        double h = ocean[r, c] ? double.NegativeInfinity : heights[r, c];
                        if (h > best)
                            (best, found) = (h, (c, r));
                    }
                return found;
            }
            default: return Land(named.X, named.Y);
        }
    }

    /// <summary>Who holds each map cell of land (-1: no one), from one holder per region, its edges bent by noise: each
    /// land cell looks up the region at its own place moved by smooth noise (Bend regions at most); one whose moved place
    /// falls on no one takes the region it is in, and if that is no one's either, its nearest held land.</summary>
    public int[,] Holders(int[,] held)
    {
        int heldRows = held.GetLength(0), heldColumns = held.GetLength(1);
        var xs = Enumerable.Range(0, columns).Select(c => (c + 0.5) * cell).ToArray();
        var ys = Enumerable.Range(0, rows).Select(r => (r + 0.5) * cell).ToArray();
        double size = BendSize * f * cell;
        var bendX = Plates.Noise(xs, ys, size, seed + 1601, 3);
        var bendY = Plates.Noise(xs, ys, size, seed + 1613, 3);
        var found = new int[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
        {
            double cx = c + 0.5 + Bend * f * bendX[r, c], ry = r + 0.5 + Bend * f * bendY[r, c];
            int regionX = (int)Math.Clamp(Landforms.FloorDivide(cx, f), 0, heldColumns - 1);   // as NumPy divides
            int regionY = (int)Math.Clamp(Landforms.FloorDivide(ry, f), 0, heldRows - 1);
            found[r, c] = held[regionY, regionX];
            if (found[r, c] < 0)
                found[r, c] = held[Math.Min(r / f, heldRows - 1), Math.Min(c / f, heldColumns - 1)];
        });
        for (int round = 0; round < 2 * f; round++)
        {
            var missing = new bool[rows, columns];
            bool any = false;
            Coasts.Each(rows, columns, (r, c) => { missing[r, c] = !ocean[r, c] && found[r, c] < 0; any |= missing[r, c]; });
            if (!any)
                break;
            foreach (var (dy, dx) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
            {
                var moved = new int[rows, columns];
                Coasts.Each(rows, columns, (r, c) =>
                {
                    int fr = r - dy, fc = c - dx;
                    moved[r, c] = fr >= 0 && fc >= 0 && fr < rows && fc < columns ? found[fr, fc] : -1;
                });
                Coasts.Each(rows, columns, (r, c) => { if (missing[r, c] && found[r, c] < 0) found[r, c] = moved[r, c]; });
            }
        }
        Coasts.Each(rows, columns, (r, c) => { if (ocean[r, c]) found[r, c] = -1; });
        return found;
    }

    /// <summary>A route's cells (regions) as map cells: through the middles of its regions, rounded once, drawn as lines.</summary>
    public List<(int X, int Y)> Path(IReadOnlyList<(int X, int Y)> cells)
    {
        var points = cells.Select(c => { var m = Middle(c.X, c.Y); return ((double)m.X, (double)m.Y); }).ToList();
        if (points.Count > 2)
        {
            var rounded = new List<(double, double)> { points[0] };
            for (int i = 0; i + 1 < points.Count; i++)
            {
                var (ax, ay) = points[i];
                var (bx, by) = points[i + 1];
                rounded.Add((0.75 * ax + 0.25 * bx, 0.75 * ay + 0.25 * by));
                rounded.Add((0.25 * ax + 0.75 * bx, 0.25 * ay + 0.75 * by));
            }
            rounded.Add(points[^1]);
            points = rounded;
        }
        var drawn = new List<(int X, int Y)>();
        for (int i = 0; i + 1 < points.Count; i++)
        {
            var (ax, ay) = points[i];
            var (bx, by) = points[i + 1];
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(bx - ax), Math.Abs(by - ay))));
            for (int step = 0; step < steps; step++)
            {
                double share = (double)step / steps;
                var at = ((int)Math.Round(ax + (bx - ax) * share), (int)Math.Round(ay + (by - ay) * share));
                if (drawn.Count == 0 || drawn[^1] != at)
                    drawn.Add(at);
            }
        }
        var last = ((int)Math.Round(points[^1].Item1), (int)Math.Round(points[^1].Item2));
        if (drawn.Count == 0 || drawn[^1] != last)
            drawn.Add(last);
        return drawn.Select(p => (Math.Clamp(p.Item1, 0, columns - 1), Math.Clamp(p.Item2, 0, rows - 1))).ToList();
    }
}
