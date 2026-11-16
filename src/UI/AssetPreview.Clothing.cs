// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// The clothing test (step A3i; since step A4 for the dwarf and halfling only, humans being Style I): the clothing-layer
/// trial (Clothing Overlay Trial 01, interchange revision 2; `res://assets/prototype-clothing-v0.1/`), on its own patch
/// of ground right of the resource board, with Style I's humans right of it (AssetPreview.StyleI.cs). C goes there
/// and back.
///
/// The adopted Dwarf v5 and Halfling v7 are drawn from layers, on top of each other in this order: the clothing-free
/// body (in underclothes), the trousers, the tunic, the boots, and last the head and beard, so a beard always hangs
/// over whatever tunic is worn. Each layer is a 32 × 48 picture, drawn 1 × 1.5 tiles with its bottom edge on the feet,
/// so they all line up. Each stands five times: bare (no boots), in its own outfit, in the green tunic, in the
/// blue-grey trousers, and in both. Its own outfit drawn from layers must look exactly like the adopted sprite.
///
/// The rows are grass, dark ground and snow, and last a small wood where dwarves, halflings and Style I's humans
/// stand among trees. Nothing here is adopted: this is for the maintainer to judge.
///
/// Each garment's picture is looked up for the figure's build in a <see cref="Wardrobe"/> (step A3k), which knows the
/// builds each picture has been checked on (each people's clothes: its own build only). A garment worn on a build it
/// hasn't been checked on is not drawn; a red mark stands in its place and the panel names the build, slot and garment.
/// At the wood's right end, a check: Style I's female in the dwarf's tunic (a missing fit), and a dwarf with no tunic
/// at all (an empty slot: no warning).
/// </summary>
public partial class AssetPreview
{
    // The figures: (name on screen, build, body layer, head layer, the folder whose clothes it wears).
    static readonly (string Name, string Build, string Body, string Head, string Clothes)[] Dressed =
    {
        ("dwarf v5", "dwarf_v5", "clothing/dwarf_v5/neutral", "clothing/dwarf_v5/head", "dwarf_v5"),
        ("halfling v7", "halfling_v7", "clothing/halfling_v7/neutral", "clothing/halfling_v7/head", "halfling_v7"),
    };
    // How each outfit is put together: (name, trousers, tunic), each a garment of the figure's clothes folder; none for
    // the bare body.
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
    static readonly int ClothWide = FigureWide * Dressed.Length + 6;   // and room for the wood's fit check

    bool clothing;                                               // C: the camera is on the clothing patch
    Vector2? clothingCamera;
    readonly Wardrobe wardrobe = new();
    static readonly SkinPalette[] Skins = { Appearance.Reference, Appearance.Test };
    int skin;                                                    // S: which of Skins Style I's humans wear
    readonly SortedSet<string> missingFits = new();             // the missing fits drawn this frame, for the panel

    void LoadClothing()
    {
        foreach (var who in new[] { "dwarf_v5", "halfling_v7" })
        {
            foreach (var layer in ClothingLayers)
                LoadAs("clothing/" + who + "/" + layer, "res://assets/prototype-clothing-v0.1/" + who + "/" + layer + ".png");
            // Each people's clothes, checked on its own build only.
            foreach (var garment in new[] { "runtime_reference_lower", "reference_upper", "alternate_upper", "alternate_lower", "boots" })
                wardrobe.Add(who + "/" + garment, "clothing/" + who + "/" + garment, who);
        }
    }

    // The layers made once in each skin (Style I's skin and heads).
    readonly HashSet<string> skinned = new();

    // A skinned layer in skin `i`: "style_i/male/exposed_skin" becomes "style_i/male/exposed_skin@1". Other layers are
    // as they are.
    string Skinned(string layer, int i) => skinned.Contains(layer) ? layer + "@" + i : layer;

    // C: to the clothing patch and back.
    void ToggleClothing()
    {
        clothing = !clothing;
        if (clothing)
        {
            clothingCamera = camera!.Position;
            camera.Position = new Vector2(ClothLeft + (ClothWide + 2 + StyleWide) / 2f, ClothHigh / 2f);
        }
        else if (clothingCamera is Vector2 back)
            camera!.Position = back;
    }

    string ClothingLine() => "Clothing (C): " + string.Join(", ", Dressed.Select(d => d.Name))
                             + " · bare, own outfit, green tunic, blue-grey trousers, both · grass, dark ground, snow, wood"
                             + " · Style I's skin: " + Skins[skin].Name + " (S)" + "\n" + StyleILine()
                             + (missingFits.Count > 0 ? "\nMissing fit, not drawn (red mark): " + string.Join("; ", missingFits) : "");

    // One figure in one outfit, standing on `feet`: the layers drawn in order, each 1 × 1.5 tiles. The bare body
    // wears nothing, not even boots.
    void DrawDressed(int who, (string Name, string? Lower, string? Upper) outfit, Vector2 feet) =>
        DrawDressed(who, outfit.Lower == null ? null : Dressed[who].Clothes + "/" + outfit.Lower,
                    outfit.Upper == null ? null : Dressed[who].Clothes + "/" + outfit.Upper,
                    outfit.Lower == null ? null : Dressed[who].Clothes + "/boots", feet);

    // One figure wearing the given garments (null: that slot left empty), each looked up for its build.
    void DrawDressed(int who, string? lower, string? upper, string? boots, Vector2 feet) =>
        DrawFitted(Dressed[who].Build, Dressed[who].Body, Dressed[who].Head, lower, upper, boots, feet);

    // A figure of `build`: its body layer, the garments looked up for the build, its head layer, in that order.
    void DrawFitted(string build, string body, string head, string? lower, string? upper, string? boots, Vector2 feet)
    {
        var rect = new Rect2(feet.X - 0.5f, feet.Y - 1.5f, 1, 1.5f);
        bool warned = false;
        void Layer(string name)
        {
            if (Picture(Skinned(name, skin)) is Texture2D texture)
                DrawTextureRect(texture, rect, false);
        }
        Layer(body);
        foreach (var (slot, garment) in new[] { (GarmentSlot.Lower, lower), (GarmentSlot.Upper, upper), (GarmentSlot.Feet, boots) })
            switch (wardrobe.Resolve(build, slot, garment))
            {
                case Fit.Picture picture:
                    Layer(picture.Name);
                    break;
                case Fit.Missing fit:
                    missingFits.Add(fit.ToString());
                    warned = true;
                    break;
            }
        Layer(head);
        if (warned)
            DrawRect(rect, new Color(0.9f, 0.1f, 0.1f), false, 2 / camera!.Zoom.X);
        if (anchors)
            Cross(feet);
    }

    void DrawClothing()
    {
        missingFits.Clear();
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
        foreach (var (tx, ty, kind) in new[] { (5, 3, 1), (12, 3, 2), (20, 4, 1) })
        {
            var foot = new Vector2(ClothLeft + tx + 0.5f, top + ty + 1);
            standing.Add((foot.Y, () => DrawTree(foot, kind, true)));
        }
        // Behind and beside the trees (a row above their feet), and in front of them (a row below): dwarves and
        // halflings (x, y, figure, outfit), and Style I's humans (x, y, build, outfit).
        var spots = new (int X, int Y, int Who, int Outfit)[]
        {
            (11, 2, 0, 4), (13, 3, 1, 4), (4, 5, 0, 2), (8, 5, 1, 3), (21, 5, 1, 1),
        };
        foreach (var s in spots)
        {
            var feet = new Vector2(ClothLeft + s.X + 0.5f, top + s.Y + 1);
            var (who, outfit) = (s.Who, Outfits[s.Outfit]);
            standing.Add((feet.Y, () => DrawDressed(who, outfit, feet)));
        }
        var humans = new (int X, int Y, int Build, int Outfit)[] { (6, 2, 0, 0), (19, 5, 1, 0), (16, 5, 0, 3), (14, 6, 1, 5) };
        foreach (var h in humans)
        {
            var feet = new Vector2(ClothLeft + h.X + 0.5f, top + h.Y + 1);
            var (build, outfit) = (StyleIArt.Builds[h.Build], StyleIOutfits[h.Outfit]);
            standing.Add((feet.Y, () => DrawStyleIFigure(build, outfit, feet)));
        }
        // The check at the wood's right end: Style I's female in the dwarf's tunic, which has not been checked on her
        // build (a missing fit: a red mark, and a line in the panel), and a dwarf with the tunic slot left empty (no
        // warning: he shows his underclothes).
        var check = new Vector2(ClothLeft + FigureWide * Dressed.Length + 1.5f, top + 4);
        standing.Add((check.Y, () => DrawFitted("style_i_female", "style_i/female/exposed_skin", "style_i/female/head_copper",
            "style_i_female/runtime_rust_lower", "dwarf_v5/reference_upper", "style_i_female/boots", check)));
        var empty = check + new Vector2(2, 0);
        standing.Add((empty.Y, () => DrawFitted("dwarf_v5", "clothing/dwarf_v5/neutral", "clothing/dwarf_v5/head",
            "dwarf_v5/runtime_reference_lower", null, "dwarf_v5/boots", empty)));
        foreach (var (_, draw) in standing.OrderBy(s => s.Feet))
            draw();
        DrawSetTransform(new Vector2(ClothLeft + FigureWide * Dressed.Length + 1, top + 4.35f), 0, new Vector2(1 / 32f, 1 / 32f));
        DrawString(font, Vector2.Zero, "fit check (see the panel)", HorizontalAlignment.Left, -1, 10, Colors.White);
        DrawSetTransform(Vector2.Zero);
    }
}
