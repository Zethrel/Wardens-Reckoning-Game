// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;

namespace WardensReckoning.UI;

/// <summary>
/// The clothing test (step A3i, with the base bodies from A3j): the clothing-layer trial (Clothing Overlay Trial 01,
/// interchange revision 2; `res://assets/prototype-clothing-v0.1/`) and Base Body Trial 01
/// (`res://assets/prototype-bodies-v0.1/`), on their own patch of ground right of the resource board. C goes there and
/// back.
///
/// Each figure is drawn from layers, on top of each other in this order: the body, the trousers, the tunic, the boots,
/// and last the head (with hair and beard), so a beard always hangs over whatever tunic is worn. Each layer is a
/// 32 × 48 picture, drawn 1 × 1.5 tiles with its bottom edge on the feet, so they all line up.
///
/// The figures, left to right:
/// - Human v5, then the two bald base bodies, male and female, in Human v5's clothes: to see whether the builds
///   still read when dressed;
/// - Dwarf v5 and Halfling v7 in their own clothes.
/// For the adopted three, the body is their clothing-free body in underclothes; for the base bodies, the bare
/// mannequin. Each stands five times: bare (no boots), in its own outfit (Human v5's for the base bodies), in the green
/// tunic, in the blue-grey trousers, and in both. An adopted people's own outfit drawn from layers must look exactly
/// like the adopted sprite.
///
/// The rows are grass, dark ground and snow, and last a small wood where the figures stand among trees in different
/// outfits. Nothing here is adopted: this is for the maintainer to judge.
/// </summary>
public partial class AssetPreview
{
    // The figures: (name on screen, body layer, head layer, the folder whose clothes it wears).
    static readonly (string Name, string Body, string Head, string Clothes)[] Dressed =
    {
        ("human v5", "clothing/human_v5/neutral", "clothing/human_v5/head", "human_v5"),
        ("male", "bodies/male_body", "bodies/male_head", "human_v5"),
        ("female", "bodies/female_body", "bodies/female_head", "human_v5"),
        ("dwarf v5", "clothing/dwarf_v5/neutral", "clothing/dwarf_v5/head", "dwarf_v5"),
        ("halfling v7", "clothing/halfling_v7/neutral", "clothing/halfling_v7/head", "halfling_v7"),
    };
    // How each outfit is put together: (name, trousers layer, tunic layer); none for the bare body.
    static readonly (string Name, string? Lower, string? Upper)[] Outfits =
    {
        ("bare", null, null),
        ("own", "runtime_reference_lower", "reference_upper"),
        ("tunic", "runtime_reference_lower", "alternate_upper"),
        ("trousers", "alternate_lower", "reference_upper"),
        ("both", "alternate_lower", "alternate_upper"),
    };
    static readonly string[] ClothingLayers =
        { "neutral", "runtime_reference_lower", "reference_upper", "alternate_upper", "alternate_lower", "boots", "head" };

    const int ClothLeft = BoardLeft + 2 * BoardHalf + 3;        // the clothing patch, right of the resource board
    const int FigureWide = 12;                                  // tiles for one figure's five outfits and a gap
    const int ClothHigh = 19;
    static readonly int ClothWide = FigureWide * Dressed.Length;

    bool clothing;                                               // C: the camera is on the clothing patch
    Vector2? clothingCamera;

    void LoadClothing()
    {
        foreach (var who in new[] { "human_v5", "dwarf_v5", "halfling_v7" })
            foreach (var layer in ClothingLayers)
                LoadAs("clothing/" + who + "/" + layer, "res://assets/prototype-clothing-v0.1/" + who + "/" + layer + ".png");
        foreach (var name in new[] { "male_body", "male_head", "female_body", "female_head" })
            LoadAs("bodies/" + name, "res://assets/prototype-bodies-v0.1/" + name + ".png");
    }

    // C: to the clothing patch and back.
    void ToggleClothing()
    {
        clothing = !clothing;
        if (clothing)
        {
            clothingCamera = camera!.Position;
            camera.Position = new Vector2(ClothLeft + ClothWide / 2f, ClothHigh / 2f);
        }
        else if (clothingCamera is Vector2 back)
            camera!.Position = back;
    }

    string ClothingLine() => "Clothing (C): " + string.Join(", ", Dressed.Select(d => d.Name))
                             + " · bare, own outfit, green tunic, blue-grey trousers, both · grass, dark ground, snow, wood";

    // One figure in one outfit, standing on `feet`: the layers drawn in order, each 1 × 1.5 tiles.
    void DrawDressed(int who, (string Name, string? Lower, string? Upper) outfit, Vector2 feet)
    {
        var (_, body, head, clothes) = Dressed[who];
        var rect = new Rect2(feet.X - 0.5f, feet.Y - 1.5f, 1, 1.5f);
        // The bare body wears nothing, not even boots.
        var layers = outfit.Lower == null
            ? new[] { body, head }
            : new[] { body, "clothing/" + clothes + "/" + outfit.Lower, "clothing/" + clothes + "/" + outfit.Upper,
                      "clothing/" + clothes + "/boots", head };
        foreach (var layer in layers)
            if (Picture(layer) is Texture2D texture)
                DrawTextureRect(texture, rect, false);
        if (anchors)
            Cross(feet);
    }

    void DrawClothing()
    {
        var font = ThemeDB.FallbackFont;
        // The ground: grass, a band of dark ground, a band of snow, then grass for the wood.
        for (int y = 0; y < ClothHigh; y++)
            for (int x = 0; x < ClothWide; x++)
            {
                var tile = new Rect2(ClothLeft + x, y, 1, 1);
                if (y >= 4 && y < 8)
                    DrawRect(tile, ColonyView.ColourOf("mud"));
                else if (y >= 8 && y < 12)
                    DrawRect(tile, ColonyView.ColourOf("snow"));
                else if (Picture("surfaces/grass_0" + Variant(x, y)) is Texture2D grass)
                    DrawTextureRect(grass, tile, false);
                else
                    DrawRect(tile, ColonyView.ColourOf("grass"));
            }
        // Three rows, one for each ground: each figure in its five outfits, two tiles apart, a gap between figures, its
        // name under it.
        foreach (float bottom in new[] { 3f, 7f, 11f })
        {
            var ink = bottom == 11 ? new Color(0.3f, 0.25f, 0.2f) : Colors.White;
            for (int p = 0; p < Dressed.Length; p++)
            {
                for (int o = 0; o < Outfits.Length; o++)
                    DrawDressed(p, Outfits[o], new Vector2(ClothLeft + 1.5f + FigureWide * p + 2 * o, bottom));
                DrawSetTransform(new Vector2(ClothLeft + 1 + FigureWide * p, bottom + 0.35f), 0, new Vector2(1 / 32f, 1 / 32f));
                DrawString(font, Vector2.Zero, Dressed[p].Name + ": bare, own outfit, green tunic, blue-grey trousers, both",
                           HorizontalAlignment.Left, -1, 10, ink);
                DrawSetTransform(Vector2.Zero);
            }
        }
        // The wood: deciduous trees and conifers with the figures around them, everything in the order of its feet.
        int top = 12;
        var standing = new List<(float Feet, Action Draw)>();
        foreach (var (tx, ty, kind) in new[] { (5, 3, 1), (12, 3, 2), (20, 4, 1), (30, 3, 2), (40, 4, 1), (50, 3, 2) })
        {
            var foot = new Vector2(ClothLeft + tx + 0.5f, top + ty + 1);
            standing.Add((foot.Y, () => DrawTree(foot, kind, true)));
        }
        // Behind and beside the trees (a row above their feet), and in front of them (a row below): (x, y, figure, outfit).
        var spots = new (int X, int Y, int Who, int Outfit)[]
        {
            (6, 2, 0, 4), (11, 2, 3, 4), (13, 3, 4, 4), (4, 5, 3, 2), (8, 5, 4, 3), (19, 5, 0, 1), (21, 5, 4, 1), (16, 5, 0, 4),
            (29, 2, 1, 1), (31, 2, 2, 1), (27, 5, 1, 4), (33, 5, 2, 4), (39, 3, 1, 2), (41, 3, 2, 3), (49, 2, 2, 0),
            (51, 5, 1, 0), (45, 5, 1, 1), (46, 5, 2, 1),
        };
        foreach (var s in spots)
        {
            var feet = new Vector2(ClothLeft + s.X + 0.5f, top + s.Y + 1);
            var (who, outfit) = (s.Who, Outfits[s.Outfit]);
            standing.Add((feet.Y, () => DrawDressed(who, outfit, feet)));
        }
        foreach (var (_, draw) in standing.OrderBy(s => s.Feet))
            draw();
    }
}
