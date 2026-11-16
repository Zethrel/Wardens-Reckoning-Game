// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json;

namespace WardensReckoning.Colony;

/// <summary>A colour as red, green and blue, each 0 to 255.</summary>
public readonly record struct Rgb(byte R, byte G, byte B);

/// <summary>
/// A skin palette: the three shades a body is drawn in, light, middle and dark. Recolouring swaps one palette's
/// shades for another's, shade for shade.
/// </summary>
public sealed record SkinPalette(string Name, Rgb Light, Rgb Mid, Rgb Dark)
{
    /// <summary>The three shades in order, light first.</summary>
    public Rgb[] Shades => new[] { Light, Mid, Dark };

    /// <summary>One of the three shades.</summary>
    public Rgb Of(Shade shade) => shade switch { Shade.Light => Light, Shade.Mid => Mid, _ => Dark };
}

/// <summary>Which of a skin palette's three shades a pixel belongs to.</summary>
public enum Shade { Dark, Mid, Light }

/// <summary>
/// A picture's skin pixels by position (Style I, step A3l): for each shade, the (x, y) of every pixel drawn in it.
/// Style I's skin uses more colours than three, so its pixels can't be found by colour; the artist listed them
/// instead, in a `skin_shades.json` beside the pictures, one list for each picture that carries skin.
/// </summary>
public sealed record SkinShades(SkinPalette Source, IReadOnlyDictionary<string, IReadOnlyDictionary<Shade, IReadOnlyList<(int X, int Y)>>> Pictures)
{
    /// <summary>
    /// Reads a `skin_shades.json` (its text): `source_skin_palette` (the three shades the art was drawn in, as six hex
    /// digits like "a96443") and `skin_shade_positions`: for each picture, for each of the three shades, a list of
    /// [x, y].
    ///
    /// It is strict, so a mistake in the file stops the preview with a message instead of quietly colouring the wrong
    /// pixels: each picture and each shade must be named exactly once (dark, mid or light, in any case), each colour exactly six
    /// hex digits, and each position exactly two whole numbers. Anything else throws a <see cref="FormatException"/>
    /// naming the picture and shade.
    /// </summary>
    public static SkinShades Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var source = Required(root, "source_skin_palette", "the file");
        var palette = new SkinPalette("source", Hex(source, "light"), Hex(source, "mid"), Hex(source, "dark"));
        var pictures = new Dictionary<string, IReadOnlyDictionary<Shade, IReadOnlyList<(int X, int Y)>>>();
        foreach (var picture in Required(root, "skin_shade_positions", "the file").EnumerateObject())
        {
            var shades = new Dictionary<Shade, IReadOnlyList<(int X, int Y)>>();
            foreach (var entry in picture.Value.EnumerateObject())
            {
                string where = picture.Name + ", " + entry.Name;
                // Only the three names: Enum.Parse would also take "3" or "Dark, Mid".
                Shade shade = entry.Name.ToLowerInvariant() switch
                {
                    "dark" => Shade.Dark,
                    "mid" => Shade.Mid,
                    "light" => Shade.Light,
                    _ => throw new FormatException(where + ": a shade must be dark, mid or light."),
                };
                if (shades.ContainsKey(shade))
                    throw new FormatException(where + ": the shade is named twice.");
                var positions = new List<(int X, int Y)>();
                foreach (var p in entry.Value.EnumerateArray())
                {
                    if (p.ValueKind != JsonValueKind.Array || p.GetArrayLength() != 2
                        || !p[0].TryGetInt32(out int x) || !p[1].TryGetInt32(out int y))
                        throw new FormatException(where + ": each position must be [x, y], two whole numbers.");
                    positions.Add((x, y));
                }
                shades[shade] = positions;
            }
            if (shades.Count != 3)
                throw new FormatException(picture.Name + ": all three shades (dark, mid, light) must be listed.");
            if (pictures.ContainsKey(picture.Name))
                throw new FormatException(picture.Name + ": the picture is listed twice.");
            pictures[picture.Name] = shades;
        }
        return new SkinShades(palette, pictures);
    }

    // A property that must be there exactly once (JSON allows a name twice; the second would quietly win).
    static JsonElement Required(JsonElement element, string name, string where)
    {
        int count = element.EnumerateObject().Count(p => p.Name == name);
        if (count == 0)
            throw new FormatException(where + ": \"" + name + "\" is missing.");
        if (count > 1)
            throw new FormatException(where + ": \"" + name + "\" is given twice.");
        return element.GetProperty(name);
    }

    // "a96443" as a colour: two hex digits each for red, green and blue, and nothing more.
    static Rgb Hex(JsonElement palette, string shade)
    {
        string hex = Required(palette, shade, "source_skin_palette").GetString() ?? "";
        if (hex.Length != 6 || !hex.All(Uri.IsHexDigit))
            throw new FormatException("source_skin_palette, " + shade + ": \"" + hex + "\" is not six hex digits.");
        return new Rgb(Convert.ToByte(hex[..2], 16), Convert.ToByte(hex[2..4], 16), Convert.ToByte(hex[4..6], 16));
    }
}

/// <summary>A body part's place in the outfit: trousers, tunic or boots.</summary>
public enum GarmentSlot { Lower, Upper, Feet }

/// <summary>
/// What a garment looks like on a build: <see cref="Picture"/> to draw; nothing at all (<see cref="Empty"/>: the slot
/// was left empty on purpose); or <see cref="Missing"/>: a garment is worn, but no picture of it has been checked on
/// this build, so nothing is drawn and a warning is shown instead.
/// </summary>
public abstract record Fit
{
    public sealed record Picture(string Name) : Fit;
    public sealed record Empty : Fit;
    public sealed record Missing(string Build, GarmentSlot Slot, string Garment) : Fit
    {
        public override string ToString() => Build + ", " + Slot.ToString().ToLowerInvariant() + ": " + Garment;
    }
}

/// <summary>
/// How the people look (the appearance trial, step A3k; prototype only, nothing of the colony or its saves uses it):
/// recolouring skin, and finding which picture of a garment to draw on a build.
///
/// A build is a body shape ("male", "female", "human_v5", ...): chosen apart from anything in the simulation. A
/// garment is one piece of clothing; its picture is the drawing of it. One picture can be shared by several builds,
/// but only by the builds it has been checked on: drawing a picture made for one build on another could leave gaps
/// or hang over the edges without anyone noticing, so <see cref="Wardrobe"/> refuses and reports it instead.
/// </summary>
public static class Appearance
{
    /// <summary>
    /// Which Style I build a colonist is drawn as (step A4), until colonists have an appearance of their own: by their
    /// number alone, odd numbers "female" and even numbers "male". A colonist's number never changes and is saved, so
    /// each keeps the same look after a reload, and a colony of two or more has both. Only how they look: nothing in
    /// the simulation reads it.
    /// </summary>
    public static string StarterBuild(ColonistId id) => id.Value % 2 == 0 ? "male" : "female";

    /// <summary>The trial bodies' own skin: the adopted Human v5's three skin shades.</summary>
    public static readonly SkinPalette Reference = new("reference", new(241, 180, 125), new(216, 141, 92), new(169, 100, 67));

    /// <summary>A darker test skin, to see recolouring work. A first value; not an adopted colour.</summary>
    public static readonly SkinPalette Test = new("darker test", new(176, 118, 78), new(141, 89, 58), new(101, 62, 42));

    /// <summary>
    /// A copy of a picture with its skin recoloured from <paramref name="from"/> to <paramref name="to"/>.
    ///
    /// Both pictures are RGBA bytes, four to a pixel (red, green, blue, alpha), the same width and height. A pixel
    /// changes only if all three hold: the picture is solid there (alpha above 0), the mask is white there (its red
    /// at 128 or more; the mask is black and white), and its colour is one of <paramref name="from"/>'s three shades.
    /// It then takes the same shade of <paramref name="to"/> (light for light, and so on), keeping its alpha. Every
    /// other byte is copied as it is, so the outline, the eyes and the see-through pixels never change.
    /// </summary>
    public static byte[] Recolour(byte[] rgba, byte[] mask, SkinPalette from, SkinPalette to)
    {
        if (rgba.Length != mask.Length || rgba.Length % 4 != 0)
            throw new ArgumentException("The picture and its mask must be RGBA of the same size.");
        var source = from.Shades;
        var target = to.Shades;
        var result = (byte[])rgba.Clone();
        for (int i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i + 3] == 0 || mask[i] < 128)
                continue;
            var colour = new Rgb(rgba[i], rgba[i + 1], rgba[i + 2]);
            int shade = Array.IndexOf(source, colour);
            if (shade < 0)
                continue;
            (result[i], result[i + 1], result[i + 2]) = (target[shade].R, target[shade].G, target[shade].B);
        }
        return result;
    }

    /// <summary>
    /// A copy of a picture `width` pixels wide with its skin shifted from <paramref name="from"/> to
    /// <paramref name="to"/>, by position (Style I, step A3l): each pixel listed under a shade moves by that shade's
    /// difference, channel by channel, kept within 0 to 255:
    ///
    ///     new = original + to's shade − from's shade
    ///
    /// So a pixel a little lighter than its shade stays a little lighter: the shading inside a shade is kept (unless
    /// a channel hits 0 or 255). Alpha and every pixel not listed are copied as they are. Shifting to the same palette
    /// gives the picture back unchanged. A position outside the picture, or on a see-through pixel, is skipped.
    /// </summary>
    public static byte[] Shift(byte[] rgba, int width, IReadOnlyDictionary<Shade, IReadOnlyList<(int X, int Y)>> positions,
                               SkinPalette from, SkinPalette to)
    {
        if (width <= 0 || rgba.Length % (4 * width) != 0)
            throw new ArgumentException("The picture must be RGBA rows of the given width.");
        int height = rgba.Length / (4 * width);
        var result = (byte[])rgba.Clone();
        foreach (var (shade, pixels) in positions)
        {
            Rgb a = from.Of(shade), b = to.Of(shade);
            foreach (var (x, y) in pixels)
            {
                if (x < 0 || y < 0 || x >= width || y >= height)
                    continue;
                int i = 4 * (y * width + x);
                if (rgba[i + 3] == 0)
                    continue;
                result[i] = (byte)Math.Clamp(rgba[i] + b.R - a.R, 0, 255);
                result[i + 1] = (byte)Math.Clamp(rgba[i + 1] + b.G - a.G, 0, 255);
                result[i + 2] = (byte)Math.Clamp(rgba[i + 2] + b.B - a.B, 0, 255);
            }
        }
        return result;
    }
}

/// <summary>
/// The garments' pictures, and the builds each has been checked on. Shared pictures only, for now: when the first
/// garment drawn for one build alone exists, per-build pictures are added here (a decision for the maintainer).
/// </summary>
public sealed class Wardrobe
{
    readonly Dictionary<string, (string Picture, HashSet<string> Builds)> garments = new();

    /// <summary>Adds a garment: its name, its picture, and the builds that picture has been checked on.</summary>
    public Wardrobe Add(string garment, string picture, params string[] builds)
    {
        garments[garment] = (picture, new HashSet<string>(builds));
        return this;
    }

    /// <summary>
    /// What to draw for <paramref name="garment"/> in <paramref name="slot"/> on <paramref name="build"/>: nothing
    /// for an empty slot (null); its picture if it has been checked on this build; else a missing fit.
    /// </summary>
    public Fit Resolve(string build, GarmentSlot slot, string? garment)
    {
        if (garment == null)
            return new Fit.Empty();
        if (garments.TryGetValue(garment, out var g) && g.Builds.Contains(build))
            return new Fit.Picture(g.Picture);
        return new Fit.Missing(build, slot, garment);
    }
}
