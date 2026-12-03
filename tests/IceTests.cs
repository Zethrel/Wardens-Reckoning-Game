// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 36, library Review 51 W1 (adopted 3 Dec 2026): while the water is freezing, fresh water is drawn as ice and
/// nothing else changes; the ice hole is drawn on the frozen water beside its source, not on the bank.
/// </summary>
public class IceTests
{
    static readonly Content Real = TestContent.Real;

    // A ground from rows of letters: g grass, w fresh water, o salt water (the sea).
    static Ground Map(params string[] rows)
    {
        var ground = new Ground(rows[0].Length, rows.Length, Real.Surfaces["grass"]);
        var code = new Dictionary<char, string> { ['g'] = "grass", ['w'] = "fresh_water", ['o'] = "salt_water" };
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                ground.SetSurface(x, y, Real.Surfaces[code[rows[y][x]]]);
        return ground;
    }

    [Fact]
    public void Only_fresh_water_is_drawn_as_ice_and_only_while_freezing()
    {
        Assert.Equal("ice", Ice.DrawnAs("fresh_water", freezing: true));
        Assert.Equal("fresh_water", Ice.DrawnAs("fresh_water", freezing: false));
        Assert.Equal("salt_water", Ice.DrawnAs("salt_water", freezing: true));      // the sea does not freeze
        Assert.Equal("grass", Ice.DrawnAs("grass", freezing: true));
    }

    [Fact]
    public void The_hole_is_in_the_water_beside_the_bank()
    {
        var ground = Map("gww",
                         "gww",
                         "gww");
        Assert.Equal((1, 1), Ice.HoleTile(ground, 0, 1));                       // east of the bank
    }

    [Fact]
    public void The_sides_come_before_the_corners_and_north_first()
    {
        var corner = Map("ggw",
                         "ggg",
                         "ggg");
        Assert.Equal((2, 0), Ice.HoleTile(corner, 1, 1));                       // only the north-east corner is water
        var sides = Map("gwg",
                        "ggw",
                        "gwg");
        Assert.Equal((1, 0), Ice.HoleTile(sides, 1, 1));                        // north, east and south: north first
    }

    [Fact]
    public void Salt_water_and_the_map_edge_are_passed_over()
    {
        var ground = Map("oog",
                         "gww");
        Assert.Equal((1, 1), Ice.HoleTile(ground, 0, 0));                       // the sea east is not ice; south-east is
        Assert.Equal((0, 1), Ice.HoleTile(Map("gg", "wg"), 1, 0));             // at the map's corner: south-west
    }

    [Fact]
    public void A_source_with_no_fresh_water_beside_it_keeps_the_hole_on_its_own_tile()
    {
        Assert.Equal((1, 1), Ice.HoleTile(Map("ggg", "ggg", "ggg"), 1, 1));
        Assert.Equal((0, 0), Ice.HoleTile(Map("og", "gg"), 0, 0));
    }
}
