// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// Style I (step A3l): the dressed-only trial (revision 3; `res://assets/prototype-style-i-v0.1/`), right of the
/// clothing patch's figures, on the same grass, dark ground and snow. Nothing here is adopted.
///
/// Each build (male, female) has its own garments drawn for it: a wrap or a short top, rust or blue trousers, and
/// boots; and its head with copper or ash hair. There is no bare body: only the skin the clothes leave showing
/// (neck, shoulders, arms and hands), drawn first. So each build stands in its eight complete outfits and never bare.
/// The garments are looked up in the same <see cref="Wardrobe"/> as the others, checked only on their own build.
///
/// S switches the skin here too. Style I's skin is drawn in more colours than three, so it is found by position,
/// from each build's `skin_shades.json`, and shifted shade by shade (<see cref="Appearance.Shift"/>), when the
/// pictures are loaded; the base bodies keep the colour swap through their masks.
/// </summary>
public partial class AssetPreview
{
    static readonly string[] StyleIBuilds = { "male", "female" };
    static readonly (string Upper, string Lower, string Hair)[] StyleIOutfits =
    {
        ("wrap_upper", "runtime_rust_lower", "copper"), ("wrap_upper", "runtime_blue_lower", "copper"),
        ("short_upper", "runtime_rust_lower", "copper"), ("short_upper", "runtime_blue_lower", "copper"),
        ("wrap_upper", "runtime_rust_lower", "ash"), ("wrap_upper", "runtime_blue_lower", "ash"),
        ("short_upper", "runtime_rust_lower", "ash"), ("short_upper", "runtime_blue_lower", "ash"),
    };
    static int StyleLeft => ClothLeft + ClothWide + 2;             // right of the clothing patch's figures
    static readonly int StyleWide = StyleIBuilds.Length * (2 * StyleIOutfits.Length + 2);

    void LoadStyleI()
    {
        const string folder = "res://assets/prototype-style-i-v0.1/";
        foreach (var build in StyleIBuilds)
        {
            string at = folder + build + "/", name = "style_i/" + build + "/";
            foreach (var garment in new[] { "wrap_upper", "short_upper", "runtime_rust_lower", "runtime_blue_lower", "boots" })
            {
                LoadAs(name + garment, at + garment + ".png");
                wardrobe.Add("style_i_" + build + "/" + garment, name + garment, "style_i_" + build);
            }
            // The skin and the heads, once in each skin, shifted by position.
            // A broken file is reported in the panel's "Missing" line; the skin is then left out, not drawn wrong.
            SkinShades? shades = null;
            try
            {
                if (Godot.FileAccess.FileExists(at + "skin_shades.json"))
                    shades = SkinShades.Read(Godot.FileAccess.GetFileAsString(at + "skin_shades.json"));
            }
            catch (Exception error) when (error is FormatException or System.Text.Json.JsonException or InvalidOperationException)
            {
                missing.Add(name + "skin_shades.json (" + error.Message + ")");
            }
            foreach (var (layer, part) in new[] { ("exposed_skin", "exposed_skin"), ("head_copper", "head"), ("head_ash", "head") })
            {
                skinned.Add(name + layer);
                var picture = ReadPixels(at + layer + ".png");
                for (int i = 0; i < Skins.Length; i++)
                {
                    string skinnedName = Skinned(name + layer, i);
                    if (picture is var (width, height, bytes) && shades != null && shades.Pictures.TryGetValue(part, out var positions))
                    {
                        var shifted = Appearance.Shift(bytes, width, positions, shades.Source, Skins[i]);
                        pictures[skinnedName] = ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rgba8, shifted));
                    }
                    else
                    {
                        pictures[skinnedName] = null;
                        missing.Add(skinnedName);
                    }
                }
            }
        }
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
            for (int b = 0; b < StyleIBuilds.Length; b++)
            {
                string build = StyleIBuilds[b], name = "style_i/" + build + "/", wears = "style_i_" + build + "/";
                for (int o = 0; o < StyleIOutfits.Length; o++)
                {
                    var (upper, lower, hair) = StyleIOutfits[o];
                    DrawFitted("style_i_" + build, name + "exposed_skin", name + "head_" + hair, wears + lower, wears + upper,
                               wears + "boots", new Vector2(StyleLeft + 1.5f + groupWide * b + 2 * o, bottom));
                }
                DrawSetTransform(new Vector2(StyleLeft + 1 + groupWide * b, bottom + 0.35f), 0, new Vector2(1 / 32f, 1 / 32f));
                DrawString(font, Vector2.Zero, "Style I " + build + ": wrap/short × rust/blue, copper, then ash",
                           HorizontalAlignment.Left, -1, 10, bottom == 11 ? new Color(0.3f, 0.25f, 0.2f) : Colors.White);
                DrawSetTransform(Vector2.Zero);
            }
    }
}
