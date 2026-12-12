// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Maker;

/// <summary>Searches that spread over the map from many places at once (the generator's grids.steps_out and
/// grids.cheapest_owners), in the same order, so the same cells go to the same owners.</summary>
public static partial class Grid
{
    /// <summary>
    /// A breadth-first search from every source at once, over the eight neighbours: how many steps each cell is from
    /// the nearest source (-1 if not reached), and which source's owner number it took (-1 without owners). Every source
    /// is 0 steps away, its neighbours 1, theirs 2, and so on up to `limit` (a cell `limit` steps away is reached but
    /// leads nowhere). A cell is taken by whichever cell first in the queue finds it. Only `passable` cells are entered
    /// (all, if not given); a later source on the same cell takes it over.
    /// </summary>
    public static (int[,] Steps, int[,] Owner) StepsOut(IReadOnlyList<(int X, int Y)> sources, int rows, int columns, int limit,
                                                         bool[,]? passable = null, IReadOnlyList<int>? owners = null)
    {
        var steps = new int[rows, columns];
        var owner = new int[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                steps[r, c] = owner[r, c] = -1;
        var queue = new Queue<(int R, int C)>();
        for (int n = 0; n < sources.Count; n++)
        {
            var (x, y) = sources[n];
            if (steps[y, x] < 0)
            {
                steps[y, x] = 0;
                owner[y, x] = owners == null ? -1 : owners[n];
                queue.Enqueue((y, x));
            }
            else if (owners != null)
                owner[y, x] = owners[n];
        }
        while (queue.Count > 0)
        {
            var (r, c) = queue.Dequeue();
            int here = steps[r, c];
            if (here >= limit)
                continue;
            foreach (var (dx, dy) in Neighbours)
            {
                int ar = r + dy, ac = c + dx;
                if (ar < 0 || ac < 0 || ar >= rows || ac >= columns || steps[ar, ac] >= 0 || (passable != null && !passable[ar, ac]))
                    continue;
                steps[ar, ac] = here + 1;
                owner[ar, ac] = owner[r, c];
                queue.Enqueue((ar, ac));
            }
        }
        return (steps, owner);
    }

    /// <summary>
    /// Who reaches each cell most cheaply (Dijkstra's algorithm from every start at once): the start's number in
    /// `starts`, or -1 where none reaches. A step onto a cell costs that cell's `cost`, 1.414 times as much on a
    /// diagonal; ties go to the way that joined the queue first. Only `passable` cells are entered; with `reach`, a cell
    /// further than that from its start as the crow flies is not entered, so each start's land stays in a circle round
    /// it. If two starts share a cell, the later one takes it.
    /// </summary>
    public static int[,] CheapestOwners(double[,] cost, IReadOnlyList<(int X, int Y)> starts, bool[,]? passable = null,
                                        double? reach = null)
    {
        int rows = cost.GetLength(0), columns = cost.GetLength(1);
        var owner = new int[rows, columns];
        var done = new bool[rows, columns];
        var queued = new double[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                owner[r, c] = -1;
                queued[r, c] = double.PositiveInfinity;
            }
        // Each start's cell, and the start that holds it (a later one takes it over); they wait in the order of their
        // start's number.
        var first = new Dictionary<(int R, int C), int>();
        for (int n = 0; n < starts.Count; n++)
            first[(starts[n].Y, starts[n].X)] = n;
        var waiting = new PriorityQueue<(int R, int C, int N), (double Spent, long Order)>();
        long order = 0;
        foreach (var (cell, n) in first.OrderBy(p => p.Value))
        {
            queued[cell.R, cell.C] = 0;
            waiting.Enqueue((cell.R, cell.C, n), (0.0, order++));
        }
        double? limit = reach * reach;
        while (waiting.TryDequeue(out var at, out var priority))
        {
            if (done[at.R, at.C])
                continue;
            done[at.R, at.C] = true;
            owner[at.R, at.C] = at.N;
            var (sx, sy) = starts[at.N];                 // where this start's circle is measured from
            foreach (var (dx, dy) in Neighbours)
            {
                int ar = at.R + dy, ac = at.C + dx;
                if (ar < 0 || ac < 0 || ar >= rows || ac >= columns || done[ar, ac] || (passable != null && !passable[ar, ac]))
                    continue;
                if (limit != null && (double)((ac - sx) * (ac - sx) + (ar - sy) * (ar - sy)) > limit)
                    continue;                            // beyond the circle
                double spent = priority.Spent + cost[ar, ac] * (dx != 0 && dy != 0 ? 1.414 : 1.0);
                if (spent < queued[ar, ac])
                {
                    queued[ar, ac] = spent;
                    waiting.Enqueue((ar, ac, at.N), (spent, order));
                }
                order++;
            }
        }
        return owner;
    }
}

public static partial class Grid
{
    /// <summary>
    /// Dijkstra's algorithm from every cell in `starts` at once: what reaching each cell costs from the nearest start
    /// (NaN where none reaches) and which start that is (its place in `starts`, -1 where none). A step onto a cell costs
    /// that cell's `cost`, 1.414 times as much on a diagonal; ties go to the way that joined the queue first (the
    /// generator's grids.cheapest_from). Came is the cell (y × columns + x) each cheapest way arrived from, -1 at a start.
    /// </summary>
    public static (double[,] Spent, int[,] Origin, int[,] Came) CheapestFrom(double[,] cost, IReadOnlyList<(int X, int Y)> starts)
    {
        int rows = cost.GetLength(0), columns = cost.GetLength(1);
        var spent = new double[rows, columns];
        var origin = new int[rows, columns];
        var came = new int[rows, columns];
        var queued = new double[rows, columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                spent[r, c] = double.NaN;
                origin[r, c] = came[r, c] = -1;
                queued[r, c] = double.PositiveInfinity;
            }
        var waiting = new PriorityQueue<(int R, int C, int N, int From), (double Spent, long Order)>();
        long order = 0;
        for (int n = 0; n < starts.Count; n++)
        {
            waiting.Enqueue((starts[n].Y, starts[n].X, n, -1), (0.0, order++));
            queued[starts[n].Y, starts[n].X] = 0;
        }
        while (waiting.TryDequeue(out var at, out var priority))
        {
            if (!double.IsNaN(spent[at.R, at.C]))
                continue;
            spent[at.R, at.C] = priority.Spent;
            origin[at.R, at.C] = at.N;
            came[at.R, at.C] = at.From;
            foreach (var (dx, dy) in Neighbours)
            {
                int ar = at.R + dy, ac = at.C + dx;
                if (ar < 0 || ac < 0 || ar >= rows || ac >= columns || !double.IsNaN(spent[ar, ac]))
                    continue;
                double reach = priority.Spent + cost[ar, ac] * (dx != 0 && dy != 0 ? 1.414 : 1.0);
                if (reach < queued[ar, ac])
                {
                    queued[ar, ac] = reach;
                    waiting.Enqueue((ar, ac, at.N, at.R * columns + at.C), (reach, order));
                }
                order++;
            }
        }
        return (spent, origin, came);
    }
}
