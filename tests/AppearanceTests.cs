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
}
