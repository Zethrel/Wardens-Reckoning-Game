// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>A route between two neighbouring settlements (a, the lower index, and b): the cells it crosses from a to
/// b, and what the journey costs.</summary>
public sealed record Route(int A, int B, IReadOnlyList<(int X, int Y)> Cells, double Cost);

/// <summary>
/// The route network (game step 63, a port of the generator's north/trade.py, its routes; the markets and trade of
/// each year are the history's, step 64). Every cell has a kind of ground and a cost to cross: a road over land (dearer
/// on steep land), cheaper along a river, across a lake or by sea. From every settlement at once the cheapest ways
/// spread out (Dijkstra's algorithm); where the areas of two settlements meet, the cheapest crossing is their route.
/// </summary>
public static class Routes
{
    public const double LandCost = 1.0, SteepCost = 3.0, RiverCost = 0.5, LakeCost = 0.7, SeaCost = 0.6;
    public static readonly string[] Kinds = { "road", "river", "lake", "sea" };

    /// <summary>For every cell, its kind of ground (a place in Kinds) and what crossing it costs.</summary>
    public static (int[,] Kind, double[,] Cost) TravelCosts(WaterMap water, Settled settled, double riverFlow)
    {
        int rows = water.Ocean.GetLength(0), columns = water.Ocean.GetLength(1);
        var lakes = water.LakeCells();
        var kind = new int[rows, columns];
        var cost = new double[rows, columns];
        Coasts.Each(rows, columns, (r, c) =>
        {
            kind[r, c] = water.Ocean[r, c] ? 3 : lakes[r, c] ? 2 : water.Flow![r, c] >= riverFlow ? 1 : 0;
            cost[r, c] = kind[r, c] switch
            {
                3 => SeaCost,
                2 => LakeCost,
                1 => RiverCost,
                _ => LandCost + SteepCost * (1.0 - settled.Parts["flat_land"][r, c]),
            };
        });
        return (kind, cost);
    }

    /// <summary>Routes between every pair of settlements whose areas meet, by pair (the lower index first). Looking at
    /// every cell and its neighbours to the right and below, the cheapest crossing of each pair wins, and on a tie the
    /// first met reading the map (a cell's right neighbour before the one below).</summary>
    public static List<Route> Build(IReadOnlyList<Settlement> places, double[,] cost)
    {
        int rows = cost.GetLength(0), columns = cost.GetLength(1);
        var (spent, origin, came) = Grid.CheapestFrom(cost, places.Select(p => (p.X, p.Y)).ToList());
        var found = new List<(int Low, int High, double Total, long Scan)>();
        for (int k = 0; k < 2; k++)
        {
            int dx = k == 0 ? 1 : 0, dy = k == 0 ? 0 : 1;
            for (int y = 0; y < rows - dy; y++)
                for (int x = 0; x < columns - dx; x++)
                {
                    int a = origin[y, x], b = origin[y + dy, x + dx];
                    if (a < 0 || b < 0 || a == b)
                        continue;
                    found.Add((Math.Min(a, b), Math.Max(a, b), spent[y, x] + cost[y + dy, x + dx] + spent[y + dy, x + dx],
                               ((long)y * columns + x) * 2 + k));
                }
        }
        var routes = new List<Route>();
        foreach (var best in found.OrderBy(f => f.Low).ThenBy(f => f.High).ThenBy(f => f.Total).ThenBy(f => f.Scan)
                                  .GroupBy(f => (f.Low, f.High)).Select(g => g.First()))
        {
            long where = best.Scan;
            int x = (int)(where / 2 % columns), y = (int)(where / 2 / columns);
            (int X, int Y) here = (x, y), there = where % 2 == 0 ? (x + 1, y) : (x, y + 1);
            if (origin[here.Y, here.X] != best.Low)
                (here, there) = (there, here);
            var cells = Trace(came, here, columns);
            cells.Reverse();
            cells.AddRange(Trace(came, there, columns));
            routes.Add(new Route(best.Low, best.High, cells, best.Total));
        }
        return routes;
    }

    /// <summary>The cells from `cell` back to the settlement its cheapest way started at.</summary>
    static List<(int X, int Y)> Trace(int[,] came, (int X, int Y) cell, int columns)
    {
        var path = new List<(int X, int Y)>();
        int at = cell.Y * columns + cell.X;
        while (at >= 0)
        {
            path.Add((at % columns, at / columns));
            at = came[at / columns, at % columns];
        }
        return path;
    }
}
