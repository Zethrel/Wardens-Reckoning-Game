// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 35, library Review 50 G1 (adopted 3 Dec 2026): where surfaces meet, the higher-ranked one's edge reaches onto
/// the lower: a side piece along each shared side, a corner piece only where just the diagonal is that surface; the
/// lowest rank first; the road gives and receives none.
/// </summary>
public class GroundEdgeTests
{
    static readonly Content Real = TestContent.Real;

    // A ground from rows of letters: g grass, s sand, w fresh water, m mud, r road.
    static Ground Map(params string[] rows)
    {
        var ground = new Ground(rows[0].Length, rows.Length, Real.Surfaces["grass"]);
        var code = new Dictionary<char, string> { ['g'] = "grass", ['s'] = "sand", ['w'] = "fresh_water", ['m'] = "mud", ['r'] = "road" };
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                ground.SetSurface(x, y, Real.Surfaces[code[rows[y][x]]]);
        return ground;
    }

    [Fact]
    public void The_first_ranks_put_grass_over_rough_over_snow_over_mud_over_sand_over_water()
    {
        var rank = new[] { "grass", "rough", "snow", "mud", "sand", "fresh_water" }.Select(id => Real.Surfaces[id].EdgeRank!.Value).ToList();
        Assert.Equal(rank.OrderByDescending(r => r), rank);
        Assert.Equal(Real.Surfaces["fresh_water"].EdgeRank, Real.Surfaces["salt_water"].EdgeRank);
        Assert.Null(Real.Surfaces["road"].EdgeRank);
    }

    [Fact]
    public void A_one_tile_pond_in_grass_gets_four_grass_sides_and_no_corners()
    {
        var ground = Map("ggg", "gwg", "ggg");
        Assert.Equal(new[] { ("grass", "n"), ("grass", "e"), ("grass", "s"), ("grass", "w") }, GroundEdges.At(ground, 1, 1));
        Assert.Empty(GroundEdges.At(ground, 0, 0));                 // grass has nothing higher round it
    }

    [Fact]
    public void A_corner_piece_comes_only_where_just_the_diagonal_is_higher()
    {
        var ground = Map("wwg", "www", "www");
        Assert.Equal(new[] { ("grass", "ne") }, GroundEdges.At(ground, 1, 1));
        Assert.Equal(new[] { ("grass", "n") }, GroundEdges.At(ground, 2, 1));
        Assert.Equal(new[] { ("grass", "e") }, GroundEdges.At(ground, 1, 0));
    }

    [Fact]
    public void Lower_ranks_are_drawn_first_so_the_highest_lies_on_top()
    {
        var ground = Map("gs", "ww");
        // The water tile at (0, 1): sand (rank 1) to its north-east, grass (rank 5) to its north.
        Assert.Equal(new[] { ("sand", "ne"), ("grass", "n") }, GroundEdges.At(ground, 0, 1));
    }

    [Fact]
    public void The_road_gives_and_receives_no_edge()
    {
        var ground = Map("grg", "rrr", "grg");
        Assert.Empty(GroundEdges.At(ground, 1, 1));
        Assert.Empty(GroundEdges.At(ground, 0, 0));
        var mud = Map("gm", "mm");
        Assert.Equal(new[] { ("grass", "n") }, GroundEdges.At(mud, 0, 1));
    }

    [Fact]
    public void The_map_edge_is_no_neighbour()
    {
        var ground = Map("w");
        Assert.Empty(GroundEdges.At(ground, 0, 0));
    }
}
