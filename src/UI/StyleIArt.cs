// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// The Style I human pictures (step A4; the dressed-only trial, revision 3, `res://assets/prototype-style-i-v0.1/`),
/// loaded once and shared by the colony (ColonyView) and the asset preview. Not adopted art: a trial in the game.
///
/// Each build (male, female) has its own garments: a wrap or a short top, rust or blue trousers, and boots; and its
/// head with copper or ash hair. A figure is drawn from five 32 × 48 pictures, one over another, in this order: the
/// skin the clothes leave showing (neck, shoulders, arms, hands; there is no bare body), the trousers, the top, the
/// boots, the head. All five go into the same rectangle, so they line up pixel for pixel.
///
/// The skin and the heads are made once for each skin palette asked for, shifted by position from each build's
/// `skin_shades.json` (<see cref="Appearance.Shift"/>), so recolouring costs nothing while drawing. A picture or file
/// that can't be read is listed in <see cref="Missing"/>, and drawing simply leaves it out.
/// </summary>
public sealed class StyleIArt
{
    const string Folder = "res://assets/prototype-style-i-v0.1/";

    /// <summary>The two builds, in the order their folders are named.</summary>
    public static readonly string[] Builds = { "male", "female" };

    /// <summary>A complete outfit: the top, the trousers and the hair (the boots are always the build's own).</summary>
    public readonly record struct Outfit(string Upper, string Lower, string Hair);

    /// <summary>What every colonist wears for now: the wrap, the rust trousers, the boots and copper hair.</summary>
    public static readonly Outfit Starter = new("wrap_upper", "runtime_rust_lower", "copper");

    /// <summary>The garments each build has.</summary>
    public static readonly string[] Garments = { "wrap_upper", "short_upper", "runtime_rust_lower", "runtime_blue_lower", "boots" };

    /// <summary>The skins the skin and heads were made in, by number.</summary>
    public IReadOnlyList<SkinPalette> Skins { get; }

    /// <summary>What could not be loaded, for a "missing" line on screen.</summary>
    public List<string> Missing { get; } = new();

    // "male/wrap_upper", and the skinned ones as "male/exposed_skin@0", "male/head_copper@1" and so on. The back view
    // (step A6) is the same with "back_" in front of the layer: "female/back_wrap_upper", "female/back_exposed_skin@0".
    readonly Dictionary<string, Texture2D?> textures = new();

    /// <summary>Loads both builds; the skin and heads once in each of <paramref name="skins"/> (the first is used when
    /// none is asked for).</summary>
    public StyleIArt(IReadOnlyList<SkinPalette> skins)
    {
        Skins = skins;
        foreach (var build in Builds)
        {
            string at = Folder + build + "/";
            foreach (var garment in Garments)
                textures[build + "/" + garment] = Load(at + garment + ".png", build + "/" + garment);
            SkinShades? shades = null;
            try
            {
                if (Godot.FileAccess.FileExists(at + "skin_shades.json"))
                    shades = SkinShades.Read(Godot.FileAccess.GetFileAsString(at + "skin_shades.json"));
                else
                    Missing.Add(build + "/skin_shades.json");
            }
            catch (Exception error) when (error is FormatException or System.Text.Json.JsonException or InvalidOperationException)
            {
                Missing.Add(build + "/skin_shades.json (" + error.Message + ")");
            }
            foreach (var (layer, part) in new[] { ("exposed_skin", "exposed_skin"), ("head_copper", "head"), ("head_ash", "head") })
            {
                var picture = ReadPixels(at + layer + ".png");
                for (int i = 0; i < skins.Count; i++)
                {
                    string name = build + "/" + layer + "@" + i;
                    if (picture is var (width, height, bytes) && shades != null && shades.Pictures.TryGetValue(part, out var positions))
                        textures[name] = ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rgba8,
                            Appearance.Shift(bytes, width, positions, shades.Source, skins[i])));
                    else
                    {
                        textures[name] = null;
                        Missing.Add(name);
                    }
                }
            }
            LoadBack(build, at);
        }
    }

    // The back view (step A6): optional, so a back not drawn yet is no "missing" line. A back whose skin positions
    // can't be read is left out whole (drawn unrecoloured, it would show the wrong skin).
    void LoadBack(string build, string at)
    {
        if (!Godot.FileAccess.FileExists(at + "back_skin_shades.json"))
            return;
        SkinShades shades;
        try
        {
            shades = SkinShades.Read(Godot.FileAccess.GetFileAsString(at + "back_skin_shades.json"));
        }
        catch (Exception error) when (error is FormatException or System.Text.Json.JsonException or InvalidOperationException)
        {
            Missing.Add(build + "/back_skin_shades.json (" + error.Message + ")");
            return;
        }
        foreach (var garment in Garments)
            if (ResourceLoader.Exists(at + "back_" + garment + ".png"))
                textures[build + "/back_" + garment] = GD.Load<Texture2D>(at + "back_" + garment + ".png");
        foreach (var layer in new[] { "exposed_skin", "head_copper", "head_ash" })
        {
            if (ReadPixels(at + "back_" + layer + ".png") is not var (width, height, bytes)
                || !shades.Pictures.TryGetValue("back_" + layer, out var positions))
                continue;
            for (int i = 0; i < Skins.Count; i++)
                textures[build + "/back_" + layer + "@" + i] = ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false,
                    Image.Format.Rgba8, Appearance.Shift(bytes, width, positions, shades.Source, Skins[i])));
        }
    }

    Texture2D? Load(string path, string name)
    {
        var texture = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        if (texture == null)
            Missing.Add(name);
        return texture;
    }

    /// <summary>An imported picture's pixels as RGBA bytes, with its width and height; or null if it can't be read.</summary>
    public static (int Width, int Height, byte[] Bytes)? ReadPixels(string path)
    {
        if (!ResourceLoader.Exists(path) || GD.Load<Texture2D>(path)?.GetImage() is not Image image)
            return null;
        if (image.IsCompressed())
            image.Decompress();
        image.Convert(Image.Format.Rgba8);
        return (image.GetWidth(), image.GetHeight(), image.GetData());
    }

    /// <summary>A garment of a build ("wrap_upper", "boots", ...), or null.</summary>
    public Texture2D? Garment(string build, string garment) => textures.GetValueOrDefault(build + "/" + garment);

    /// <summary>A build's skin ("exposed_skin") or head ("head_copper", "head_ash") in skin number `skin`, or null.</summary>
    public Texture2D? Skinned(string build, string layer, int skin) => textures.GetValueOrDefault(build + "/" + layer + "@" + skin);

    /// <summary>The five pictures of a figure, in drawing order (any that are missing are null); seen from behind if
    /// `back` (step A6).</summary>
    public Texture2D?[] Layers(string build, Outfit outfit, int skin = 0, bool back = false)
    {
        string b = back ? "back_" : "";
        return new[]
        {
            Skinned(build, b + "exposed_skin", skin), Garment(build, b + outfit.Lower), Garment(build, b + outfit.Upper),
            Garment(build, b + "boots"), Skinned(build, b + "head_" + outfit.Hair, skin),
        };
    }

    /// <summary>Whether a build has all five back pictures of an outfit (step A6).</summary>
    public bool HasBack(string build, Outfit outfit, int skin = 0) => Layers(build, outfit, skin, back: true).All(t => t != null);

    /// <summary>
    /// Draws a figure on `canvas` into `rect` (1 × 1.5 tiles, its bottom edge on the feet), the layers in order, each
    /// tinted by `modulate` (white: as drawn). With `back`, seen from behind, if the build has that outfit's back
    /// (step A6); otherwise from the front.
    /// </summary>
    public void Draw(CanvasItem canvas, string build, Outfit outfit, Rect2 rect, int skin = 0, Color? modulate = null,
                     bool back = false)
    {
        back = back && HasBack(build, outfit, skin);
        foreach (var texture in Layers(build, outfit, skin, back))
            if (texture != null)
                canvas.DrawTextureRect(texture, rect, false, modulate ?? Colors.White);
    }

    /// <summary>Whether every picture of both builds loaded.</summary>
    public bool Complete => Missing.Count == 0;
}
