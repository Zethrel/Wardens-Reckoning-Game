// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// Style I (step A3l; since step A4 the only humans in the preview, and the colony's colonists): the dressed-only
/// trial (revision 3; `res://assets/prototype-style-i-v0.1/`, loaded by StyleIArt), right of the clothing patch's
/// dwarves and halflings, on the same grass, dark ground and snow. Nothing here is adopted.
///
/// Each build (male, female) has its own garments drawn for it: a wrap or a short top, rust or blue trousers, and
/// boots; and its head with copper or ash hair. There is no bare body: only the skin the clothes leave showing
/// (neck, shoulders, arms and hands), drawn first. So each build stands in its eight complete outfits and never bare.
/// The garments are looked up in the same <see cref="Wardrobe"/> as the others, checked only on their own build.
///
/// S switches the skin here too. Style I's skin is drawn in more colours than three, so it is found by position,
/// from each build's `skin_shades.json`, and shifted shade by shade (<see cref="Appearance.Shift"/>), when the
/// pictures are loaded.
/// </summary>
public partial class AssetPreview
{
    static readonly (string Upper, string Lower, string Hair)[] StyleIOutfits =
    {
        ("wrap_upper", "runtime_rust_lower", "copper"), ("wrap_upper", "runtime_blue_lower", "copper"),
        ("short_upper", "runtime_rust_lower", "copper"), ("short_upper", "runtime_blue_lower", "copper"),
        ("wrap_upper", "runtime_rust_lower", "ash"), ("wrap_upper", "runtime_blue_lower", "ash"),
        ("short_upper", "runtime_rust_lower", "ash"), ("short_upper", "runtime_blue_lower", "ash"),
    };
    static int StyleLeft => ClothLeft + ClothWide + 2;             // right of the clothing patch's figures
    static readonly int StyleWide = StyleIArt.Builds.Length * (2 * StyleIOutfits.Length + 2);

    // Style I's pictures, shared with the colony (StyleIArt), in both skins.
    StyleIArt? styleI;

    void LoadStyleI()
    {
        styleI = new StyleIArt(Skins);
        missing.AddRange(styleI.Missing);
        foreach (var build in StyleIArt.Builds)
        {
            string name = "style_i/" + build + "/";
            // Under the preview's own names, so the fit check and the wardrobe find them like any other layer.
            foreach (var garment in StyleIArt.Garments)
            {
                pictures[name + garment] = styleI.Garment(build, garment);
                wardrobe.Add("style_i_" + build + "/" + garment, name + garment, "style_i_" + build);
            }
            foreach (var layer in new[] { "exposed_skin", "head_copper", "head_ash" })
            {
                skinned.Add(name + layer);
                for (int i = 0; i < Skins.Length; i++)
                    pictures[Skinned(name + layer, i)] = styleI.Skinned(build, layer, i);
            }
        }
    }

    // One Style I human in one outfit, standing on `feet`, its garments looked up in the wardrobe.
    void DrawStyleIFigure(string build, (string Upper, string Lower, string Hair) outfit, Vector2 feet)
    {
        string name = "style_i/" + build + "/", wears = "style_i_" + build + "/";
        DrawFitted("style_i_" + build, name + "exposed_skin", name + "head_" + outfit.Hair, wears + outfit.Lower,
                   wears + outfit.Upper, wears + "boots", feet);
    }

    string StyleILine() => "Style I (right of them): male, female, dressed only · wrap or short top, rust or blue trousers, copper then ash hair";

    // The two builds in their eight outfits, on each ground: two tiles apart, a gap between builds, the name under it.
    void DrawStyleI()
    {
        var font = ThemeDB.FallbackFont;
        for (int y = 0; y < ClothHigh; y++)
            for (int x = 0; x < StyleWide; x++)
            {
                var tile = new Rect2(StyleLeft + x, y, 1, 1);
                if (y >= 4 && y < 8)
                    DrawRect(tile, ColonyView.ColourOf("mud"));
                else if (y >= 8 && y < 12)
                    DrawRect(tile, ColonyView.ColourOf("snow"));
                else if (Picture("surfaces/grass_0" + Variant(x, y)) is Texture2D grass)
                    DrawTextureRect(grass, tile, false);
                else
                    DrawRect(tile, ColonyView.ColourOf("grass"));
            }
        int groupWide = 2 * StyleIOutfits.Length + 2;
        foreach (float bottom in new[] { 3f, 7f, 11f })
            for (int b = 0; b < StyleIArt.Builds.Length; b++)
            {
                string build = StyleIArt.Builds[b];
                for (int o = 0; o < StyleIOutfits.Length; o++)
                    DrawStyleIFigure(build, StyleIOutfits[o], new Vector2(StyleLeft + 1.5f + groupWide * b + 2 * o, bottom));
                DrawSetTransform(new Vector2(StyleLeft + 1 + groupWide * b, bottom + 0.35f), 0, new Vector2(1 / 32f, 1 / 32f));
                DrawString(font, Vector2.Zero, "Style I " + build + ": wrap/short × rust/blue, copper, then ash",
                           HorizontalAlignment.Left, -1, 10, bottom == 11 ? new Color(0.3f, 0.25f, 0.2f) : Colors.White);
                DrawSetTransform(Vector2.Zero);
            }
    }
}
