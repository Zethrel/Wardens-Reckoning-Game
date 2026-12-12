// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.World;
using Xunit;

namespace WardensReckoning.Tests;

/// <summary>Step 59, the map pilot (library Review 65 L5, L5a, L7, L8): the broad map and the fog over unseen cells.</summary>
public class MapPilotTests
{
    static readonly ExportedWorld World = ExportedWorld.Read(Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7"));

    [Fact]
    public void The_broad_map_follows_the_water_and_has_every_land_kind_the_test_world_has()
    {
        var broad = Pictures.BroadMap(World);
        var water = World.Grid("water").Values;
        for (int i = 0; i < water.Length; i++)
        {
            if (water[i] == 1) Assert.Equal(Pictures.Broad.Sea, broad[i]);
            else if (water[i] is 2 or 3) Assert.Equal(Pictures.Broad.InlandWater, broad[i]);
            else Assert.NotEqual(Pictures.Broad.Sea, broad[i]);
        }
        Assert.Contains(Pictures.Broad.Mountain, broad);
        Assert.Contains(Pictures.Broad.Forest, broad);
        Assert.Contains(Pictures.Broad.Open, broad);
    }

    [Fact]
    public void Seen_cells_are_clear_and_unseen_ones_broad_or_parchment()
    {
        int size = World.Size;
        var broad = Pictures.BroadMap(World);
        var rgba = new byte[size * size * 4];
        bool Seen(int x, int y) => x < 10 && y < 10;
        Pictures.FogInto(rgba, size, broad, Seen, parchment: false);
        Assert.Equal(0, rgba[3]);                                           // cell (0, 0): seen, clear
        int far = ((size - 5) * size + size - 5) * 4;          // a cell far from the seen corner
        var (r, g, b) = Pictures.BroadColour(broad[(size - 5) * size + size - 5]);
        Assert.Equal(new byte[] { r, g, b, 255 }, rgba[far..(far + 4)]);
        Pictures.FogInto(rgba, size, broad, Seen, parchment: true);
        Assert.Equal(0, rgba[3]);
        Assert.Equal(new byte[] { Pictures.Hidden.R, Pictures.Hidden.G, Pictures.Hidden.B, 255 }, rgba[far..(far + 4)]);
    }

    [Fact]
    public void No_two_broad_land_colours_are_told_apart_by_hue_alone()
    {
        // Review 65 L7, for red-green colour blindness: every two kinds of land differ in lightness by at least 20 (of
        // 255), so they can be told apart without telling red from green. (The pilot's check, not a proof: the
        // maintainer judges with their own eyes.)
        static double Light((byte R, byte G, byte B) c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
        var land = new[] { Pictures.Broad.Mountain, Pictures.Broad.Forest, Pictures.Broad.Open, Pictures.Broad.Cold,
                           Pictures.Broad.Dry, Pictures.Broad.Wet };
        foreach (var a in land)
            foreach (var b in land.Where(k => k != a))
                Assert.True(Math.Abs(Light(Pictures.BroadColour(a)) - Light(Pictures.BroadColour(b))) >= 20,
                            a + " and " + b + " are too close in lightness");
    }

    [Fact]
    public void The_sample_tiles_stand_for_four_kinds_of_land_and_rivers()
    {
        Assert.Equal("river", Pictures.SampleTile(Pictures.Broad.Forest, river: true));
        Assert.Equal("forest", Pictures.SampleTile(Pictures.Broad.Forest, river: false));
        Assert.Equal("grassland", Pictures.SampleTile(Pictures.Broad.Open, false));
        Assert.Equal("cold", Pictures.SampleTile(Pictures.Broad.Cold, false));
        Assert.Equal("dry", Pictures.SampleTile(Pictures.Broad.Dry, false));
        Assert.Null(Pictures.SampleTile(Pictures.Broad.Sea, false));
        Assert.Null(Pictures.SampleTile(Pictures.Broad.Wet, false));
    }

    [Fact]
    public void Relief_shades_land_only_and_leaves_hidden_cells_plain()
    {
        // Step 59b: slopes lit from the north-west are lighter than those facing away; the sea and lakes, and the
        // cells hidden under parchment, are left as they are (255).
        int size = World.Size;
        var rgba = new byte[size * size * 4];
        Pictures.ReliefInto(rgba, World, hide: null);
        var water = World.Grid("water").Values;
        var shades = new List<byte>();
        for (int i = 0; i < water.Length; i++)
        {
            Assert.Equal(rgba[i * 4], rgba[i * 4 + 1]);                     // grey
            if (water[i] is 1 or 2)
                Assert.Equal(255, rgba[i * 4]);
            else
                shades.Add(rgba[i * 4]);
        }
        Assert.True(shades.Min() < shades.Max(), "the land has light and shade");
        Assert.All(shades, v => Assert.InRange(v, 127, 255));
        Pictures.ReliefInto(rgba, World, hide: (x, y) => true);
        Assert.All(Enumerable.Range(0, size * size), i => Assert.Equal(255, rgba[i * 4]));
    }

    [Fact]
    public void The_broad_kind_is_read_from_the_biome_the_cell_has()
    {
        // The biomes grid holds 0 for none, else 1 + the biome's place in the list (the generator's export-format.md):
        // the broad map reads the right name (step 59c: it was one place off).
        var biomes = World.Grid("biomes").Values;
        var water = World.Grid("water").Values;
        var names = World.Data["biomes"]!.AsArray().Select(b => (string)b!).ToList();
        var broad = Pictures.BroadMap(World);
        for (int i = 0; i < biomes.Length; i++)
            if (water[i] == 0 && biomes[i] > 0 && broad[i] != Pictures.Broad.Mountain)
                Assert.Equal(Pictures.BroadOf(names[biomes[i] - 1]), broad[i]);
    }

    [Fact]
    public void Holders_match_the_borders_picture()
    {
        // Step 59d: the painted map's border lines follow the same holders as the borders picture: a cell is coloured
        // in the picture exactly when it has a holder, in that holder's colour.
        int size = World.Size;
        var land = Pictures.Land(World);
        var regions = World.Borders(World.Years);
        var holders = new int[size * size];
        var rgba = new byte[size * size * 4];
        Pictures.HoldersInto(holders, World, regions, land);
        Pictures.BordersInto(rgba, World, regions, land, 200);
        Assert.Contains(holders, h => h >= 0);
        for (int i = 0; i < holders.Length; i++)
        {
            Assert.Equal(holders[i] >= 0 ? 200 : 0, rgba[i * 4 + 3]);
            if (holders[i] >= 0)
                Assert.Equal(World.Factions[holders[i]].Red, rgba[i * 4]);
        }
    }
}
