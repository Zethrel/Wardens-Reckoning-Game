// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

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
///
/// Step A3k: each garment's picture is looked up for the figure's build in a <see cref="Wardrobe"/>, which knows the
/// builds each picture has been checked on (Human v5's clothes: Human v5 and both base bodies). A garment worn on a
/// build it hasn't been checked on is not drawn; a red mark stands in its place and the panel names the build, slot
/// and garment. At the wood's right end, a check: the female in the dwarf's tunic (a missing fit) and the male with
/// no tunic at all (an empty slot: no warning). S switches the base bodies' skin between their own and a darker test
/// skin, recoloured when the pictures are loaded (<see cref="Appearance.Recolour"/>), through the trial's skin masks;
/// the clothes are never recoloured.
/// </summary>
public partial class AssetPreview
{
    // The figures: (name on screen, build, body layer, head layer, the folder whose clothes it wears). The base bodies'
    // layers are named without their skin: Skinned adds it.
    static readonly (string Name, string Build, string Body, string Head, string Clothes)[] Dressed =
    {
        ("human v5", "human_v5", "clothing/human_v5/neutral", "clothing/human_v5/head", "human_v5"),
        ("male", "male", "bodies/male_body", "bodies/male_head", "human_v5"),
        ("female", "female", "bodies/female_body", "bodies/female_head", "human_v5"),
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
    static readonly int ClothWide = FigureWide * Dressed.Length;

    bool clothing;                                               // C: the camera is on the clothing patch
    Vector2? clothingCamera;
    readonly Wardrobe wardrobe = new();
    static readonly SkinPalette[] Skins = { Appearance.Reference, Appearance.Test };
    int skin;                                                    // S: which of Skins the base bodies wear
    readonly SortedSet<string> missingFits = new();             // the missing fits drawn this frame, for the panel

    void LoadClothing()
    {
        foreach (var who in new[] { "human_v5", "dwarf_v5", "halfling_v7" })
            foreach (var layer in ClothingLayers)
                LoadAs("clothing/" + who + "/" + layer, "res://assets/prototype-clothing-v0.1/" + who + "/" + layer + ".png");
        // Each people's clothes, checked on its own build; Human v5's also on the two base bodies (Base Body Trial 01's
        // review: no gaps in all four outfits).
        foreach (var (who, builds) in new[] { ("human_v5", new[] { "human_v5", "male", "female" }),
                                              ("dwarf_v5", new[] { "dwarf_v5" }), ("halfling_v7", new[] { "halfling_v7" }) })
            foreach (var garment in new[] { "runtime_reference_lower", "reference_upper", "alternate_upper", "alternate_lower", "boots" })
                wardrobe.Add(who + "/" + garment, "clothing/" + who + "/" + garment, builds);
        // The base bodies, once in each skin.
        foreach (var build in new[] { "male", "female" })
        {
            const string folder = "res://assets/prototype-bodies-v0.1/";
            var mask = ReadPixels(folder + "skin_mask_" + build + ".png");
            foreach (var part in new[] { "_body", "_head" })
            {
                var picture = ReadPixels(folder + build + part + ".png");
                for (int i = 0; i < Skins.Length; i++)
                {
                    skinned.Add("bodies/" + build + part);
                    string name = Skinned("bodies/" + build + part, i);
                    if (picture is var (width, height, bytes) && mask is var (_, _, maskBytes) && maskBytes.Length == bytes.Length)
                    {
                        var recoloured = Appearance.Recolour(bytes, maskBytes, Appearance.Reference, Skins[i]);
                        pictures[name] = ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rgba8, recoloured));
                    }
                    else
                    {
                        pictures[name] = null;
                        missing.Add(name);
                    }
                }
            }
        }
    }

    // An imported picture's pixels as RGBA bytes, with its width and height; or null if it can't be read.
    static (int Width, int Height, byte[] Bytes)? ReadPixels(string path)
    {
        if (!ResourceLoader.Exists(path) || GD.Load<Texture2D>(path)?.GetImage() is not Image image)
            return null;
        if (image.IsCompressed())
            image.Decompress();
        image.Convert(Image.Format.Rgba8);
        return (image.GetWidth(), image.GetHeight(), image.GetData());
    }

    // The layers made once in each skin (the base bodies', Style I's skin and heads).
    readonly HashSet<string> skinned = new();

    // A skinned layer in skin `i`: "bodies/male_body" becomes "bodies/male_body@1". Other layers are as they are.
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
                             + " · skin of the base bodies and Style I: " + Skins[skin].Name + " (S)" + "\n" + StyleILine()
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
        // The check at the wood's right end: the female in the dwarf's tunic, which has not been checked on her build (a
        // missing fit: a red mark, and a line in the panel), and the male with his tunic slot left empty (no warning).
        var check = new Vector2(ClothLeft + 56.5f, top + 4);
        standing.Add((check.Y, () => DrawDressed(2, "human_v5/runtime_reference_lower", "dwarf_v5/reference_upper", "human_v5/boots", check)));
        var empty = check + new Vector2(2, 0);
        standing.Add((empty.Y, () => DrawDressed(1, "human_v5/runtime_reference_lower", null, "human_v5/boots", empty)));
        foreach (var (_, draw) in standing.OrderBy(s => s.Feet))
            draw();
        DrawSetTransform(new Vector2(ClothLeft + 55, top + 4.35f), 0, new Vector2(1 / 32f, 1 / 32f));
        DrawString(font, Vector2.Zero, "fit check (see the panel)", HorizontalAlignment.Left, -1, 10, Colors.White);
        DrawSetTransform(Vector2.Zero);
    }
}
