// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// Where surfaces meet, as drawn (step 35, library Review 50 G1, adopted 3 Dec 2026). Every surface has an edge rank
/// (construction.json "surfaces"). Where a tile's neighbour ranks higher, that neighbour's edge reaches onto the tile:
/// - a side piece ("n", "e", "s", "w") along each side it shares with a tile of that surface;
/// - a corner piece ("ne", "se", "sw", "nw") where only the diagonal neighbour is of that surface: neither of the two
///   sides next to that corner is.
/// Edges are drawn lowest rank first, so the highest lies on top. A surface without a rank (the road) gives and
/// receives none. This only decides what is drawn; the pictures are the UI's.
/// </summary>
public static class GroundEdges
{
    // The four sides and four corners: a piece's name, and the step from the tile to the neighbour it looks at.
    static readonly (string Piece, int Dx, int Dy)[] Sides = { ("n", 0, -1), ("e", 1, 0), ("s", 0, 1), ("w", -1, 0) };
    static readonly (string Piece, int Dx, int Dy)[] Corners = { ("ne", 1, -1), ("se", 1, 1), ("sw", -1, 1), ("nw", -1, -1) };

    /// <summary>The edge pieces drawn on tile (x, y), in the order they are drawn: each higher surface's, lowest rank
    /// first (on a tie, by id), its sides then its corners.</summary>
    public static IEnumerable<(string Surface, string Piece)> At(Ground ground, int x, int y) =>
        At(ground.Width, ground.Height, x, y, (tx, ty) => (ground.SurfaceAt(tx, ty).Id, ground.SurfaceAt(tx, ty).EdgeRank))
            .Select(e => (e.Surface, e.Piece));

    /// <summary>
    /// The same for the ground as it is drawn (step 37): `drawn` gives each tile's drawn surface and its rank, which
    /// may differ from the ground's (snow lying on the land, ice on frozen water). Each piece comes with the step
    /// (`Dx`, `Dy`) to the neighbour it reaches from, so the picture can take that tile's look (its season).
    /// </summary>
    public static IEnumerable<(string Surface, string Piece, int Dx, int Dy)> At(int width, int height, int x, int y,
                                                                                 Func<int, int, (string Id, int? Rank)> drawn)
    {
        bool Inside(int tx, int ty) => tx >= 0 && ty >= 0 && tx < width && ty < height;
        if (drawn(x, y).Rank is not int own)
            yield break;
        // The surfaces around it that rank higher, with a rank.
        var higher = new SortedSet<(int Rank, string Id)>();
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if ((dx, dy) != (0, 0) && Inside(x + dx, y + dy) && drawn(x + dx, y + dy) is (var other, int rank) && rank > own)
                    higher.Add((rank, other));
        foreach (var (_, id) in higher)
        {
            bool Is(int dx, int dy) => Inside(x + dx, y + dy) && drawn(x + dx, y + dy).Id == id;
            foreach (var (piece, dx, dy) in Sides)
                if (Is(dx, dy))
                    yield return (id, piece, dx, dy);
            foreach (var (piece, dx, dy) in Corners)
                if (Is(dx, dy) && !Is(dx, 0) && !Is(0, dy))
                    yield return (id, piece, dx, dy);
        }
    }
}
