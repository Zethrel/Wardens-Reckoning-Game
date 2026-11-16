// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;

namespace WardensReckoning.UI;

/// <summary>
/// The resource test (steps A3 to A3d, tidied in A3j): the newest test picture of each kind of pile, and the containers
/// in layers, on a board to the right of the fields (`res://assets/prototype-resources-final/`, its README says where
/// each comes from). K goes there and back. Nothing here is adopted.
///
/// Each kind has four pictures, small, medium, large and full, for how full its tile is (library Review 45, D3). Each
/// stands on its own tile, its bottom edge on the tile's bottom edge, as goods will lie on a stockpile tile. The board
/// shows every kind twice: on grass (left) and on dark ground (right), since the pictures' edges were cut out of a
/// light background. A tree and a colonist stand at its top for scale.
///
/// Under the kinds, one row of containers drawn in three layers, as the game would: the empty container, then the
/// contents, then the container's front piece over them.
///
/// J switches between the two sizes made from each picture:
/// - compact: 32 pixels across a tile, as the trees are (the Vegetation Art Standard's scale);
/// - fine: 64 pixels across a tile, drawn at the same size, to see what twice the detail would give when zoomed in.
/// </summary>
public partial class AssetPreview
{
    // The kinds, in the board's order, two to a row: wood and storage, stone and ore, food, building materials, metals
    // and tools, more storage.
    static readonly string[] ResourceKinds =
    {
        "timber", "lumber", "crate", "barrel", "stone", "rubble", "coal", "iron_ore", "copper_ore", "grain", "flour",
        "harvested_crops", "vegetables", "fruit", "bricks", "clay", "cut_stone", "mortar", "sand", "copper_ingots",
        "bronze_ingots", "iron_ingots", "steel_ingots", "tools", "sacks", "baskets", "shelves", "timber_rack",
    };
    static readonly string[] ResourceStates = { "small", "medium", "large", "full" };
    // The containers drawn in layers, as (container, contents).
    static readonly (string Container, string Contents)[] Layered =
    {
        ("basket", "fruit"), ("basket", "vegetables"), ("sack", "grain"), ("sack", "flour"), ("shelves", "tools"),
        ("timber_rack", "timber"), ("timber_rack", "lumber"),
    };
    const string ResourceFolder = "res://assets/prototype-resources-final/";
    const int BoardLeft = 2 * Wide + Gap + 3;             // the board's left edge, in tiles, right of the two fields
    const int BoardRow = 2;                               // tiles from one kind's row to the next
    const int BoardHalf = 10;                             // tiles across one half: grass, then dark ground

    bool board;                                           // K: the camera is on the board
    bool fine;                                            // J: the 64-pixel pictures instead of the 32-pixel ones
    Vector2? fieldCamera;                                 // where the camera was before going to the board

    void LoadResources()
    {
        var names = ResourceKinds.SelectMany(k => ResourceStates.Select(s => k + "_" + s))
            .Concat(Layered.SelectMany(l => new[] { l.Container + "_base", l.Container + "_with_" + l.Contents, l.Container + "_front" }))
            .Distinct();
        foreach (var size in new[] { "compact", "fine" })
            foreach (var name in names)
                LoadAs(size + "/" + name, ResourceFolder + size + "/" + name + ".png");
    }

    // K: to the board and back.
    void ToggleBoard()
    {
        board = !board;
        if (board)
        {
            fieldCamera = camera!.Position;
            camera.Position = new Vector2(BoardLeft + BoardHalf, ResourceKinds.Length / 2 * BoardRow / 2f + 3);
        }
        else if (fieldCamera is Vector2 back)
            camera!.Position = back;
    }

    string ResourceLine() =>
        "Resources (K): " + (fine ? "fine, 64 px a tile" : "compact, 32 px a tile") + " (J) · left on grass, right on dark ground · "
        + "each row small, medium, large, full · last row: containers in three layers";

    // One picture on the board, standing on `bottom` with its middle at `middle`, at the size J chose.
    void DrawResource(string name, float middle, float bottom)
    {
        if (Picture((fine ? "fine/" : "compact/") + name) is not Texture2D texture)
            return;
        float pixels = fine ? 64 : 32;
        float wide = texture.GetWidth() / pixels, tall = texture.GetHeight() / pixels;
        DrawTextureRect(texture, new Rect2(middle - wide / 2, bottom - tall, wide, tall), false);
    }

    // A name under a row, drawn small: 1/32 of a tile a font pixel, 10 pixels high; light on grass, pale on dark ground.
    void BoardLabel(string text, float left, float bottom, bool onGrass)
    {
        DrawSetTransform(new Vector2(left, bottom + 0.4f), 0, new Vector2(1 / 32f, 1 / 32f));
        DrawString(ThemeDB.FallbackFont, Vector2.Zero, text, HorizontalAlignment.Left, -1, 10,
                   onGrass ? Colors.White : new Color(0.9f, 0.85f, 0.7f));
        DrawSetTransform(Vector2.Zero);
    }

    // The board: two halves of ground, each kind's four pictures on both, the layered containers, a tree and a
    // colonist for scale, and names.
    void DrawBoard()
    {
        int rows = (ResourceKinds.Length + 1) / 2;
        int high = rows * BoardRow + 6 + BoardRow;
        for (int y = 0; y < high; y++)
            for (int x = 0; x < 2 * BoardHalf; x++)
            {
                var tile = new Rect2(BoardLeft + x, y, 1, 1);
                if (x < BoardHalf && Picture("surfaces/grass_0" + Variant(x, y)) is Texture2D grass)
                    DrawTextureRect(grass, tile, false);
                else
                    DrawRect(tile, x < BoardHalf ? ColonyView.ColourOf("grass") : ColonyView.ColourOf("mud"));
            }
        for (int i = 0; i < ResourceKinds.Length; i++)
        {
            int row = i / 2, column = i % 2;
            float bottom = 4 + row * BoardRow + 1;          // the tiles' bottom edge in this row, below the tree
            foreach (int half in new[] { 0, BoardHalf })
            {
                float left = BoardLeft + half + column * 5;
                for (int s = 0; s < ResourceStates.Length; s++)
                    DrawResource(ResourceKinds[i] + "_" + ResourceStates[s], left + 1 + s + 0.5f, bottom);
                BoardLabel(ResourceKinds[i].Replace('_', ' '), left + 1, bottom, half == 0);
            }
        }
        // The containers in layers, under the kinds: one a tile, side by side.
        float under = 4 + rows * BoardRow + 1;
        foreach (int half in new[] { 0, BoardHalf })
        {
            float left = BoardLeft + half + 1;
            for (int k = 0; k < Layered.Length; k++)
            {
                var (container, contents) = Layered[k];
                foreach (var layer in new[] { container + "_base", container + "_with_" + contents, container + "_front" })
                    DrawResource(layer, left + k + 0.5f, under);
            }
            BoardLabel("containers in three layers: container, contents, front", left, under, half == 0);
        }
        // For scale: a deciduous tree and a colonist at the board's top, on each half.
        foreach (int half in new[] { 0, BoardHalf })
        {
            DrawColonist(new Vector2(BoardLeft + half + 7.5f, 2.6f), true);
            DrawTree(new Vector2(BoardLeft + half + 8.5f, 3), 1, true);
        }
    }
}
