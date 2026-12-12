// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;
using WardensReckoning.World;
using Xunit;

namespace WardensReckoning.Tests;

/// <summary>Step 44c1: the game makes a local map for any world cell (LocalMaker, content/local_maps.json).</summary>
public class LocalMakerTests
{
    static readonly ExportedWorld World = ExportedWorld.Read(Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7"));
    static LocalRules Rules => TestContent.Shipped.Local;

    // The first cell (row by row) that `wanted` says yes to.
    static (int X, int Y) First(Func<int, int, bool> wanted)
    {
        for (int y = 1; y < World.Size - 1; y++)
            for (int x = 1; x < World.Size - 1; x++)
                if (wanted(x, y))
                    return (x, y);
        throw new InvalidOperationException("no such cell on the test world");
    }

    static bool Dry(int x, int y)
    {
        var water = World.Grid("water");
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (water[x + dx, y + dy] != 0)
                    return false;
        return true;
    }

    [Fact]
    public void The_same_cell_always_gives_the_same_map()
    {
        var (x, y) = First((x, y) => Dry(x, y) && World.Grid("biomes")[x, y] > 0);
        var a = LocalMaker.Make(World, x, y, Rules);
        var b = LocalMaker.Make(World, x, y, Rules);
        Assert.Equal(Rules.Size, a.Size);
        for (int ty = 0; ty < a.Size; ty++)
            for (int tx = 0; tx < a.Size; tx++)
            {
                Assert.Equal(a.SurfaceAt(tx, ty), b.SurfaceAt(tx, ty));
                Assert.Equal(a.ThingAt(tx, ty), b.ThingAt(tx, ty));
            }
        Assert.Equal((x, y), (a.X, a.Y));
    }

    [Fact]
    public void Two_cells_give_different_maps()
    {
        var first = First((x, y) => Dry(x, y) && World.Grid("biomes")[x, y] > 0);
        var second = First((x, y) => (x, y) != first && Dry(x, y) && World.Grid("biomes")[x, y] == World.Grid("biomes")[first.X, first.Y]);
        var a = LocalMaker.Make(World, first.X, first.Y, Rules);
        var b = LocalMaker.Make(World, second.X, second.Y, Rules);
        int differ = 0;
        for (int ty = 0; ty < a.Size; ty++)
            for (int tx = 0; tx < a.Size; tx++)
                if (a.SurfaceAt(tx, ty) != b.SurfaceAt(tx, ty))
                    differ++;
        Assert.True(differ > a.Size * a.Size / 10, differ + " tiles differ");
    }

    [Fact]
    public void Rough_ground_covers_the_biomes_share()
    {
        // A dry cell with no landform, whose biome's own surface is not rough already.
        var names = World.Data["biomes"]!.AsArray();
        var (x, y) = First((x, y) => Dry(x, y) && World.Grid("landforms")[x, y] == 0 && World.Grid("biomes")[x, y] > 0
            && Rules.Ground.TryGetValue(names[World.Grid("biomes")[x, y] - 1]!.ToString(), out var g) && g.Surface != "rough" && g.Rough > 0);
        var map = LocalMaker.Make(World, x, y, Rules);
        double share = Rules.Ground[map.Biome!].Rough;
        int rough = 0;
        for (int ty = 0; ty < map.Size; ty++)
            for (int tx = 0; tx < map.Size; tx++)
                if (map.SurfaceAt(tx, ty) == "rough")
                    rough++;
        Assert.InRange(rough, share * map.Size * map.Size - 1, share * map.Size * map.Size + 1);
        Assert.Null(map.Water);
        Assert.False(map.FreshWater);
    }

    [Fact]
    public void Nothing_stands_in_the_clearing_or_on_water()
    {
        // A river cell: it has water, trees or rocks round it, and a clearing.
        var (x, y) = First((x, y) => World.Grid("water")[x, y] == 3);
        var map = LocalMaker.Make(World, x, y, Rules);
        int things = 0;
        for (int ty = 0; ty < map.Size; ty++)
            for (int tx = 0; tx < map.Size; tx++)
            {
                if (map.ThingAt(tx, ty) == null)
                    continue;
                things++;
                Assert.DoesNotContain("water", map.SurfaceAt(tx, ty));
                double fromMiddle = Math.Sqrt(Math.Pow(tx + 0.5 - map.Size / 2.0, 2) + Math.Pow(ty + 0.5 - map.Size / 2.0, 2));
                Assert.True(fromMiddle > Rules.Clearing, "a " + map.ThingAt(tx, ty) + " in the clearing at " + tx + "," + ty);
            }
        Assert.True(things > 0);
    }

    [Fact]
    public void A_river_cell_has_a_river_across_it()
    {
        var (x, y) = First((x, y) => World.Grid("water")[x, y] == 3);
        var map = LocalMaker.Make(World, x, y, Rules);
        Assert.Equal("river", map.Water);
        Assert.True(map.FreshWater);
        // The band crosses the whole map: fresh water on the top or bottom edge and on the left or right edge, or on
        // two opposite edges.
        bool Edge(Func<int, (int, int)> at) => Enumerable.Range(0, map.Size).Any(i => at(i) is var (tx, ty) && map.SurfaceAt(tx, ty) == "fresh_water");
        int edges = new[] { Edge(i => (i, 0)), Edge(i => (i, map.Size - 1)), Edge(i => (0, i)), Edge(i => (map.Size - 1, i)) }.Count(e => e);
        Assert.True(edges >= 2, "the river touches " + edges + " edges");
    }

    [Fact]
    public void Moved_to_a_side_the_map_reaches_the_sea()
    {
        // A land cell with sea to its right: moved to that side, the map has salt water and a beach.
        var (x, y) = First((x, y) => World.Grid("water")[x, y] == 0 && World.Grid("water")[x + 1, y] == 1);
        var centred = LocalMaker.Make(World, x, y, Rules);
        var moved = LocalMaker.Make(World, x, y, Rules, side: (1, 0), gap: 60);
        Assert.Null(centred.Water);
        Assert.Equal("sea", moved.Water);
        Assert.Contains("salt_water", moved.Surfaces);
        Assert.Contains("sand", moved.Surfaces);
    }

    [Fact]
    public void Fresh_water_has_banks_of_mud_two_to_four_tiles_wide_and_the_sea_none()
    {
        // Step 51b (library Review 62 F6): along a river, every dry tile one or two steps from fresh water is mud, and
        // no mud lies more than four steps away. By the sea there is sand, not mud.
        var (x, y) = First((x, y) => World.Grid("water")[x, y] == 3);
        var map = LocalMaker.Make(World, x, y, Rules);
        int n = map.Size;
        // Steps from fresh water, counted across sides (not corners), as LocalMaker's Near counts them.
        var steps = new int[n, n];
        var queue = new Queue<(int, int)>();
        for (int ty = 0; ty < n; ty++)
            for (int tx = 0; tx < n; tx++)
            {
                steps[tx, ty] = map.SurfaceAt(tx, ty) == "fresh_water" ? 0 : int.MaxValue;
                if (steps[tx, ty] == 0) queue.Enqueue((tx, ty));
            }
        while (queue.Count > 0)
        {
            var (tx, ty) = queue.Dequeue();
            foreach (var (ax, ay) in new[] { (tx + 1, ty), (tx - 1, ty), (tx, ty + 1), (tx, ty - 1) })
                if (ax >= 0 && ay >= 0 && ax < n && ay < n && steps[ax, ay] == int.MaxValue)
                {
                    steps[ax, ay] = steps[tx, ty] + 1;
                    queue.Enqueue((ax, ay));
                }
        }
        int mud = 0;
        for (int ty = 0; ty < n; ty++)
            for (int tx = 0; tx < n; tx++)
            {
                string surface = map.SurfaceAt(tx, ty)!;
                if (surface == "mud") { mud++; Assert.True(steps[tx, ty] <= 4, "mud " + steps[tx, ty] + " steps from water"); }
                else if (steps[tx, ty] is 1 or 2) Assert.Contains(surface, new[] { "salt_water", "sand" });
            }
        Assert.True(mud > 0);

        var (sx, sy) = First((x, y) => World.Grid("water")[x, y] == 0 && World.Grid("water")[x + 1, y] == 1);
        var sea = LocalMaker.Make(World, sx, sy, Rules, side: (1, 0), gap: 60);
        Assert.DoesNotContain("mud", sea.Surfaces);
    }
    [Fact]
    public void A_stream_crosses_a_stream_cell_narrower_than_a_river()
    {
        // Step 64d: a land cell marked as a stream gets a band of fresh water across it, 1.5 to 3 m wide; without the
        // mark, the same cell has none.
        var water = World.Grid("water");
        var (x, y) = First((cx, cy) => cx >= 2 && cy >= 2 && cx < World.Size - 2 && cy < World.Size - 2
                                       && Enumerable.Range(cx - 2, 5).All(ax => Enumerable.Range(cy - 2, 5).All(ay => water[ax, ay] == 0)));
        var streams = new bool[World.Size, World.Size];
        streams[y, x] = true;
        var plain = LocalMaker.Make(World, x, y, Rules);
        var stream = LocalMaker.Make(World, x, y, Rules, streams: streams);
        Assert.False(plain.FreshWater);
        Assert.True(stream.FreshWater);
        Assert.Equal("stream", stream.Water);
        // With nothing wet around, it runs from top to bottom: about as many tiles of water as its width in each of
        // the map's rows (a little more where it winds), far less than a river's 4 to 8.
        double perRow = Enumerable.Range(0, stream.Size * stream.Size)
                                  .Count(i => stream.SurfaceAt(i % stream.Size, i / stream.Size) == "fresh_water") / (double)stream.Size;
        Assert.InRange(perRow, 1.0, 4.0);
    }
}
