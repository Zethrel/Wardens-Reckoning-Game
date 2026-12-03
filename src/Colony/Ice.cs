// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// How frozen water is drawn (step 36, library Review 51 W1, adopted 3 Dec 2026). While the colony's water is freezing
/// (Work.Freezing: a cold biome, a freezing month), every fresh water tile is drawn as ice. Ice is only a picture of the
/// water's state: in play the tile stays fresh water, which nobody walks on or builds on.
/// This only decides what is drawn; the pictures are the UI's.
/// </summary>
public static class Ice
{
    /// <summary>The surface whose tiles turn to ice, and the name the ice is drawn by.</summary>
    public const string Freezes = "fresh_water", Drawn = "ice";

    /// <summary>The surface a tile is drawn as: ice for fresh water while freezing, else its own.</summary>
    public static string DrawnAs(string surface, bool freezing) => freezing && surface == Freezes ? Drawn : surface;

    // Where to look for the water beside a water source: the four sides first, then the corners.
    static readonly (int Dx, int Dy)[] Around = { (0, -1), (1, 0), (0, 1), (-1, 0), (1, -1), (1, 1), (-1, 1), (-1, -1) };

    /// <summary>
    /// The tile an ice hole is drawn on, for a water source standing at tile (x, y): the first fresh water tile
    /// beside it (north, east, south, west, then the corners), or the source's own tile if there is none. A source
    /// stands on the bank, where colonists stand to draw; the hole is in the ice beside it (the maintainer,
    /// 3 Dec 2026: "the hole is on the grass itself, and not on the frozen water").
    /// </summary>
    public static (int X, int Y) HoleTile(Ground ground, int x, int y)
    {
        foreach (var (dx, dy) in Around)
            if (ground.Inside(x + dx, y + dy) && ground.SurfaceAt(x + dx, y + dy).Id == Freezes)
                return (x + dx, y + dy);
        return (x, y);
    }
}
