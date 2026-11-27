// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>Step A5: how figures move on screen (Motion.cs). Looks only, in whole art pixels.</summary>
public class MotionTests
{
    [Fact]
    public void A_walking_figure_bobs_one_pixel_twice_a_step_and_four_times_a_tile()
    {
        var lifts = Enumerable.Range(0, 16).Select(i => Motion.Bob(i / 16.0 + 0.01)).ToList();
        Assert.All(lifts, l => Assert.True(l == 0 || l == Motion.Pixel));
        Assert.Equal(new[] { 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1 },
                     lifts.Select(l => l == 0 ? 0 : 1).ToArray());       // two steps a tile, up between the feet
        Assert.Equal(0, Motion.Bob(0));                                   // standing: feet on the ground
    }

    [Fact]
    public void A_figure_faces_the_way_it_heads_and_keeps_it_walking_straight_up_or_down()
    {
        Assert.True(Motion.FacesLeft(-0.1, false));
        Assert.False(Motion.FacesLeft(0.1, true));
        Assert.True(Motion.FacesLeft(0.03, true));                        // straight down: still facing left
        Assert.False(Motion.FacesLeft(-0.03, false));
    }

    [Fact]
    public void A_working_figure_rocks_one_pixel_each_way()
    {
        double period = 1 / Motion.RocksPerSecond;
        Assert.Equal(-Motion.Pixel, Motion.Rock(0.1 * period));
        Assert.Equal(Motion.Pixel, Motion.Rock(0.6 * period));
        Assert.Equal(-Motion.Pixel, Motion.Rock(3.1 * period));
        Assert.Equal(Motion.Pixel, Motion.Rock(-0.4 * period));           // the same either side of nought
    }

    [Fact]
    public void A_figure_heading_more_north_than_to_a_side_shows_its_back()
    {
        Assert.True(Motion.FacesAway(0, -3, false));                      // straight north
        Assert.True(Motion.FacesAway(1, -2, false));                      // north, a little east
        Assert.False(Motion.FacesAway(3, -2, true));                      // more east than north: the side (front)
        Assert.False(Motion.FacesAway(0, 3, true));                       // south: the front
        Assert.False(Motion.FacesAway(-2, 2, true));                      // a diagonal south-west: the front
        Assert.True(Motion.FacesAway(0.01, -0.01, true));                 // hardly moving: as it was
        Assert.False(Motion.FacesAway(0.01, -0.01, false));
    }
}
