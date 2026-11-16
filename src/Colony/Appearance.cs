// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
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
