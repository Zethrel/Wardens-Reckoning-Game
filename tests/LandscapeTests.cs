// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.World;
using Xunit;

namespace WardensReckoning.Tests;

/// <summary>Step 59c, the painted world map (Landscape): drawn from the world's data, true to it, and always the same.</summary>
public class LandscapeTests
{
    static readonly ExportedWorld World = ExportedWorld.Read(Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7"));

    [Fact]
    public void Every_cell_middle_is_painted_as_water_or_land_as_the_world_has_it()
    {
        // The coast may curve between cell middles, but never moves a cell's middle across it: the cell the player
        // picks is what it looks like at its middle.
        var water = World.Grid("water").Values;
        for (int y = 0; y < World.Size; y++)
            for (int x = 0; x < World.Size; x++)
                Assert.Equal(water[y * World.Size + x] is 1 or 2, Landscape.IsWater(World, x + 0.5, y + 0.5));
    }

    [Fact]
    public void The_same_world_is_always_painted_the_same()
    {
        // Painted on several cores at once, in whatever order: the same picture every time (its own noise, from the
        // world's seed, never the game's dice).
        var first = Landscape.Paint(World, 4);
        var second = Landscape.Paint(World, 4);
        Assert.Equal(first, second);
        Assert.Equal(World.Size * 4 * World.Size * 4 * 4, first.Length);
    }

    [Fact]
    public void Rivers_run_through_the_middle_of_their_cells()
    {
        int scale = 8, side = World.Size * scale;
        var bytes = Landscape.Paint(World, scale);
        var water = World.Grid("water").Values;
        var (r, g, b) = Landscape.RiverColour;
        int rivers = 0;
        for (int i = 0; i < water.Length; i++)
        {
            if (water[i] != 3)
                continue;
            // Each river cell is joined to the river cells or the water beside it by lines from its middle, so the pixel
            // at its middle is the river's colour (within the softened edge: the pixel is a little off the middle).
            int px = (i % World.Size) * scale + scale / 2, py = (i / World.Size) * scale + scale / 2;
            int at = (py * side + px) * 4;
            if (Math.Abs(bytes[at] - r) <= 45 && Math.Abs(bytes[at + 1] - g) <= 45 && Math.Abs(bytes[at + 2] - b) <= 45)
                rivers++;
        }
                Assert.True(rivers == water.Count(w => w == 3), rivers + " of " + water.Count(w => w == 3) + " river cells drawn at their middle");
    }

    [Fact]
    public void Painting_changes_nothing_in_the_world()
    {
        var before = World.Grid("water").Values.ToArray();
        var heights = World.Grid("height").Values.ToArray();
        Landscape.Paint(World, 2);
        Assert.Equal(before, World.Grid("water").Values);
        Assert.Equal(heights, World.Grid("height").Values);
    }
}
