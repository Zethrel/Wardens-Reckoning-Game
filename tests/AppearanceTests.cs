// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step A3k: recolouring skin through a mask, and finding a garment's picture for a build (the appearance trial in
/// the asset preview). Plain bytes, no Godot.
/// </summary>
public class AppearanceTests
{
    static readonly Rgb Outline = new(48, 32, 25), Eye = new(76, 135, 154);

    // A picture of pixels given as (colour, alpha), and a mask of white (true) or black (false), as RGBA bytes.
    static byte[] Picture(params (Rgb Colour, byte Alpha)[] pixels) =>
        pixels.SelectMany(p => new[] { p.Colour.R, p.Colour.G, p.Colour.B, p.Alpha }).ToArray();

    static byte[] Mask(params bool[] white) =>
        white.SelectMany(w => w ? new byte[] { 255, 255, 255, 255 } : new byte[] { 0, 0, 0, 255 }).ToArray();

    [Fact]
    public void The_three_masked_skin_shades_take_the_new_palettes_shades()
    {
        var from = Appearance.Reference;
        var to = Appearance.Test;
        var picture = Picture((from.Light, 255), (from.Mid, 255), (from.Dark, 255));
        var result = Appearance.Recolour(picture, Mask(true, true, true), from, to);
        Assert.Equal(Picture((to.Light, 255), (to.Mid, 255), (to.Dark, 255)), result);
    }

    [Fact]
    public void Unmasked_pixels_outline_eyes_and_see_through_pixels_are_left_byte_for_byte()
    {
        var from = Appearance.Reference;
        var picture = Picture(
            (from.Light, 255),                // skin, but the mask is black here
            (Outline, 255),                   // the outline, masked white by mistake
            (Eye, 255),                       // an eye, masked white by mistake
            (from.Mid, 0),                    // see-through, with a skin colour left in it
            (new Rgb(1, 2, 3), 0));           // see-through
        var mask = Mask(false, true, true, true, true);
        var result = Appearance.Recolour(picture, mask, from, Appearance.Test);
        Assert.Equal(picture, result);
    }

    [Fact]
    public void Recolouring_keeps_alpha_and_leaves_the_original_alone()
    {
        var from = Appearance.Reference;
        var picture = Picture((from.Mid, 200));
        var copy = (byte[])picture.Clone();
        var result = Appearance.Recolour(picture, Mask(true), from, Appearance.Test);
        Assert.Equal(200, result[3]);
        Assert.Equal(copy, picture);
    }

    [Fact]
    public void Recolouring_to_the_same_palette_changes_nothing()
    {
        var from = Appearance.Reference;
        var picture = Picture((from.Light, 255), (Outline, 255), (from.Dark, 255));
        Assert.Equal(picture, Appearance.Recolour(picture, Mask(true, true, true), from, from));
    }

    [Fact]
    public void A_mask_of_another_size_is_refused()
    {
        var picture = Picture((Appearance.Reference.Light, 255), (Outline, 255));
        Assert.Throws<ArgumentException>(() => Appearance.Recolour(picture, Mask(true), Appearance.Reference, Appearance.Test));
    }

    static Wardrobe Clothes() => new Wardrobe()
        .Add("human_v5/reference_upper", "clothing/human_v5/reference_upper", "human_v5", "male", "female")
        .Add("dwarf_v5/reference_upper", "clothing/dwarf_v5/reference_upper", "dwarf_v5");

    [Fact]
    public void A_shared_picture_resolves_on_every_build_it_was_checked_on()
    {
        foreach (var build in new[] { "human_v5", "male", "female" })
            Assert.Equal(new Fit.Picture("clothing/human_v5/reference_upper"),
                         Clothes().Resolve(build, GarmentSlot.Upper, "human_v5/reference_upper"));
    }

    [Fact]
    public void A_garment_not_checked_on_a_build_is_a_missing_fit_naming_build_slot_and_garment()
    {
        var fit = Clothes().Resolve("female", GarmentSlot.Upper, "dwarf_v5/reference_upper");
        Assert.Equal(new Fit.Missing("female", GarmentSlot.Upper, "dwarf_v5/reference_upper"), fit);
        Assert.Equal("female, upper: dwarf_v5/reference_upper", fit.ToString());
    }

    [Fact]
    public void An_unknown_garment_is_a_missing_fit_too()
    {
        Assert.IsType<Fit.Missing>(Clothes().Resolve("male", GarmentSlot.Lower, "cloak"));
    }

    [Fact]
    public void An_empty_slot_draws_nothing_and_warns_of_nothing()
    {
        Assert.IsType<Fit.Empty>(Clothes().Resolve("male", GarmentSlot.Upper, null));
    }

    // ---- Style I: shifting skin by position (step A3l) --------------------------------------------------------------

    static SkinShades StyleI(string build) => SkinShades.Read(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "assets", "prototype-style-i-v0.1", build, "skin_shades.json")));

    // A picture `width` wide from rows of (colour, alpha).
    static byte[] Row(params (Rgb Colour, byte Alpha)[] pixels) => Picture(pixels);

    [Fact]
    public void Shifting_moves_each_listed_pixel_by_its_shades_difference_and_keeps_its_offset()
    {
        var from = Appearance.Reference;
        var to = Appearance.Test;
        // Three pixels in a row: the dark shade itself, a pixel 10 lighter than the mid shade, and the light shade.
        var near = new Rgb((byte)(from.Mid.R + 10), (byte)(from.Mid.G + 10), (byte)(from.Mid.B + 10));
        var picture = Row((from.Dark, 255), (near, 255), (from.Light, 255));
        var positions = new Dictionary<Shade, IReadOnlyList<(int X, int Y)>>
        {
            [Shade.Dark] = new[] { (0, 0) }, [Shade.Mid] = new[] { (1, 0) }, [Shade.Light] = new[] { (2, 0) },
        };
        var result = Appearance.Shift(picture, 3, positions, from, to);
        var shifted = new Rgb((byte)(to.Mid.R + 10), (byte)(to.Mid.G + 10), (byte)(to.Mid.B + 10));
        Assert.Equal(Row((to.Dark, 255), (shifted, 255), (to.Light, 255)), result);
    }

    [Fact]
    public void Shifting_leaves_unlisted_and_see_through_pixels_and_alpha_alone_and_stops_at_0_and_255()
    {
        var from = Appearance.Reference;
        var dark = new SkinPalette("very dark", new(0, 0, 0), new(0, 0, 0), new(0, 0, 0));
        var picture = Row((Outline, 255), (from.Light, 0), (from.Light, 180), (new Rgb(255, 255, 255), 255));
        var positions = new Dictionary<Shade, IReadOnlyList<(int X, int Y)>>
        {
            [Shade.Light] = new[] { (1, 0), (2, 0), (9, 9) },          // (9, 9) is outside: skipped
        };
        var result = Appearance.Shift(picture, 4, positions, from, dark);
        // The outline and the white pixel aren't listed; the see-through one is skipped; the listed one goes to black.
        Assert.Equal(Row((Outline, 255), (from.Light, 0), (new Rgb(0, 0, 0), 180), (new Rgb(255, 255, 255), 255)), result);
    }

    [Fact]
    public void Shifting_to_the_art_s_own_palette_changes_nothing()
    {
        var shades = StyleI("male");
        var picture = Row((Appearance.Reference.Light, 255), (Outline, 255));
        var all = new Dictionary<Shade, IReadOnlyList<(int X, int Y)>> { [Shade.Light] = new[] { (0, 0), (1, 0) } };
        Assert.Equal(picture, Appearance.Shift(picture, 2, all, shades.Source, shades.Source));
    }

    [Theory]
    [InlineData("male", 99, 12)]
    [InlineData("female", 54, 26)]
    public void Style_I_s_skin_positions_are_read_and_lie_on_a_32_by_48_picture(string build, int skin, int face)
    {
        var shades = StyleI(build);
        // Style I was drawn in Human v5's three skin shades, so the trial's test skin applies to it as it is.
        Assert.Equal((Appearance.Reference.Light, Appearance.Reference.Mid, Appearance.Reference.Dark),
                     (shades.Source.Light, shades.Source.Mid, shades.Source.Dark));
        Assert.Equal(new[] { "exposed_skin", "head" }, shades.Pictures.Keys.OrderBy(k => k));
        Assert.Equal(skin, shades.Pictures["exposed_skin"].Values.Sum(p => p.Count));
        Assert.Equal(face, shades.Pictures["head"].Values.Sum(p => p.Count));
        foreach (var picture in shades.Pictures.Values)
        {
            var all = picture.Values.SelectMany(p => p).ToList();
            Assert.Equal(all.Count, all.Distinct().Count());              // no pixel in two shades
            Assert.All(all, p => Assert.True(p.X is >= 0 and < 32 && p.Y is >= 0 and < 48));
        }
    }

    // ---- After the first relay review (Codex, 16-11-2026): edges of Shift, and strict reading -----------------------

    [Fact]
    public void Shifting_finds_pixels_on_later_rows()
    {
        var from = Appearance.Reference;
        // Two rows of two: only (1, 1), the last pixel, is listed.
        var picture = Row((Outline, 255), (Outline, 255), (Outline, 255), (from.Mid, 255));
        var positions = new Dictionary<Shade, IReadOnlyList<(int X, int Y)>> { [Shade.Mid] = new[] { (1, 1) } };
        var result = Appearance.Shift(picture, 2, positions, from, Appearance.Test);
        Assert.Equal(Row((Outline, 255), (Outline, 255), (Outline, 255), (Appearance.Test.Mid, 255)), result);
    }

    [Fact]
    public void Shifting_clamps_at_0_and_at_255()
    {
        // The source shade is (100, 100, 100), the target (150, 50, 100): a pixel at (230, 30, 7) would go to (280, -20, 7).
        var from = new SkinPalette("from", new(100, 100, 100), new(100, 100, 100), new(100, 100, 100));
        var to = new SkinPalette("to", new(150, 50, 100), new(150, 50, 100), new(150, 50, 100));
        var picture = Row((new Rgb(230, 30, 7), 255));
        var positions = new Dictionary<Shade, IReadOnlyList<(int X, int Y)>> { [Shade.Light] = new[] { (0, 0) } };
        Assert.Equal(Row((new Rgb(255, 0, 7), 255)), Appearance.Shift(picture, 1, positions, from, to));
    }

    [Fact]
    public void Shifting_leaves_the_original_alone_and_refuses_a_wrong_width()
    {
        var picture = Row((Appearance.Reference.Light, 255), (Appearance.Reference.Light, 255));
        var copy = (byte[])picture.Clone();
        var positions = new Dictionary<Shade, IReadOnlyList<(int X, int Y)>> { [Shade.Light] = new[] { (0, 0) } };
        Appearance.Shift(picture, 2, positions, Appearance.Reference, Appearance.Test);
        Assert.Equal(copy, picture);
        Assert.Throws<ArgumentException>(() => Appearance.Shift(picture, 3, positions, Appearance.Reference, Appearance.Test));
        Assert.Throws<ArgumentException>(() => Appearance.Shift(picture, 0, positions, Appearance.Reference, Appearance.Test));
    }

    // A small skin_shades.json: `palette` as the source palette's JSON, `head` as the head's shades.
    static string ShadesFile(string head, string palette = "{\"dark\":\"a96443\",\"mid\":\"d88d5c\",\"light\":\"f1b47d\"}") =>
        "{\"source_skin_palette\":" + palette + ",\"skin_shade_positions\":{\"head\":" + head + "}}";

    const string GoodHead = "{\"dark\":[[1,2]],\"mid\":[[3,4]],\"light\":[]}";

    [Fact]
    public void A_well_formed_file_is_read_whatever_the_case_of_its_shade_names()
    {
        var shades = SkinShades.Read(ShadesFile("{\"Dark\":[[1,2]],\"MID\":[[3,4]],\"light\":[]}"));
        Assert.Equal(new[] { (1, 2) }, shades.Pictures["head"][Shade.Dark]);
        Assert.Equal(new[] { (3, 4) }, shades.Pictures["head"][Shade.Mid]);
        Assert.Empty(shades.Pictures["head"][Shade.Light]);
        Assert.NotNull(SkinShades.Read(ShadesFile(GoodHead)));
    }

    [Theory]
    [InlineData("{\"3\":[[1,2]],\"mid\":[],\"light\":[]}")]                        // a number for a shade
    [InlineData("{\"dark\":[[1,2]],\"Dark\":[],\"mid\":[],\"light\":[]}")]          // a shade named twice
    [InlineData("{\"dark\":[[1,2]],\"mid\":[]}")]                                     // a shade missing
    [InlineData("{\"dark\":[[13,13,99]],\"mid\":[],\"light\":[]}")]                 // three numbers
    [InlineData("{\"dark\":[[13]],\"mid\":[],\"light\":[]}")]                       // one number
    [InlineData("{\"dark\":[[1.5,2]],\"mid\":[],\"light\":[]}")]                    // not a whole number
    [InlineData("{\"dark\":[\"1,2\"],\"mid\":[],\"light\":[]}")]                    // not a list
    public void A_malformed_shade_list_is_refused(string head)
    {
        Assert.Throws<FormatException>(() => SkinShades.Read(ShadesFile(head)));
    }

    [Theory]
    [InlineData("{\"dark\":\"a96443ff\",\"mid\":\"d88d5c\",\"light\":\"f1b47d\"}")]  // eight digits
    [InlineData("{\"dark\":\"a9644\",\"mid\":\"d88d5c\",\"light\":\"f1b47d\"}")]     // five digits
    [InlineData("{\"dark\":\"a9644g\",\"mid\":\"d88d5c\",\"light\":\"f1b47d\"}")]    // not hex
    [InlineData("{\"dark\":\"a96443\",\"mid\":\"d88d5c\"}")]                           // a shade missing
    [InlineData("{\"dark\":\"a96443\",\"dark\":\"000000\",\"mid\":\"d88d5c\",\"light\":\"f1b47d\"}")]  // a shade given twice
    public void A_malformed_palette_is_refused(string palette)
    {
        Assert.Throws<FormatException>(() => SkinShades.Read(ShadesFile(GoodHead, palette)));
    }

    // ---- Step A4: colonists in the colony ---------------------------------------------------------------------------

    [Fact]
    public void A_colonists_build_comes_from_their_number_alone_and_both_builds_occur()
    {
        Assert.Equal("female", Appearance.StarterBuild(new ColonistId(1)));
        Assert.Equal("male", Appearance.StarterBuild(new ColonistId(2)));
        Assert.Equal(Appearance.StarterBuild(new ColonistId(7)), Appearance.StarterBuild(new ColonistId(7)));
        Assert.Equal(2, Enumerable.Range(1, 3).Select(i => Appearance.StarterBuild(new ColonistId(i))).Distinct().Count());
    }

    [Fact]
    public void A_picture_listed_twice_is_refused()
    {
        string twice = "{\"source_skin_palette\":{\"dark\":\"a96443\",\"mid\":\"d88d5c\",\"light\":\"f1b47d\"},"
                       + "\"skin_shade_positions\":{\"head\":" + GoodHead + ",\"head\":" + GoodHead + "}}";
        Assert.Throws<FormatException>(() => SkinShades.Read(twice));
    }
}
