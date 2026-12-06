// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 47e (the art desk's proposal): the build panel lists its pieces in groups. A piece that holds something
/// (water, food) is a container; every other piece is a building.
/// </summary>
public class BuildGroupsTests
{
    [Fact]
    public void The_pieces_that_hold_something_are_the_containers()
    {
        var content = TestContent.Shipped;
        var containers = content.Pieces.Where(p => p.Value.IsContainer).Select(p => p.Key).OrderBy(k => k).ToList();
        Assert.Equal(new[] { "crate", "wash_basin", "water_barrel" }, containers);
        Assert.False(content.Pieces["wall"].IsContainer);
        Assert.False(content.Pieces["well"].IsContainer);
    }
}
