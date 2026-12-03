// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;

namespace WardensReckoning.UI;

/// <summary>
/// The pile pictures for goods lying on the ground (step 30b, library Review 45 D2 and D3): the resource test's final
/// set (`res://assets/prototype-resources-final/`, its README says where each comes from). They are trial art, not
/// adopted: the maintainer judges them in the game.
///
/// Each good with pictures has four, one for each tier of how full a tile is: `small`, `medium`, `large`, `full`
/// (the content's "tiers" say at what share each begins). Each comes in two sizes for the same place on the ground:
/// `compact/` (32 pixels a tile, the trees' scale) and `fine/` (64 pixels a tile, twice the detail when zoomed in).
/// A picture's width in tiles is its width in pixels divided by its size's pixels a tile, so the full pile of the
/// widest good is one tile across.
///
/// A good without pictures (the travel ration, for now) is drawn as before, as a stand-in (ColonyView.DrawPile).
/// </summary>
public sealed class PileArt
{
    const string Folder = "res://assets/prototype-resources-final/";

    /// <summary>Which pictures each good uses (good id: picture name). Wheat is drawn as the grain pile.</summary>
    public static readonly IReadOnlyDictionary<string, string> Pictures = new Dictionary<string, string>
    {
        ["timber"] = "timber",
        ["lumber"] = "lumber",
        ["wheat"] = "grain",
        ["flour"] = "flour",
    };

    /// <summary>The tiers' names, smallest first (a picture is named "timber_small" and so on).</summary>
    public static readonly string[] Tiers = { "small", "medium", "large", "full" };

    // (good, tier 1 to 4, fine): the picture.
    readonly Dictionary<(string, int, bool), Texture2D> loaded = new();

    /// <summary>The pictures that could not be read ("compact/timber_small"); those piles are drawn as stand-ins.</summary>
    public List<string> Missing { get; } = new();

    /// <summary>The containers with pictures (step 30c): piece id, picture name. Four each: empty ("small"), then
    /// fuller and fuller.</summary>
    public static readonly IReadOnlyDictionary<string, string> Containers = new Dictionary<string, string>
    {
        ["water_barrel"] = "barrel",
        ["crate"] = "crate",
    };

    /// <summary>Art batch 1 (approved 3 Dec 2026, `res://assets/batch-1/`): four rocks, a crate of food and a barrel
    /// of water at three levels each, by name, in both sizes.</summary>
    public static readonly string[] Batch1 =
    {
        "rock_01", "rock_02", "rock_03", "rock_04",
        "crate_food_medium", "crate_food_large", "crate_food_full",
        "barrel_water_medium", "barrel_water_large", "barrel_water_full",
    };

    /// <summary>Art batch 2 (approved 3 Dec 2026, `res://assets/batch-2/`): the everyday pieces, by name, in both
    /// sizes. A pair (idle and working, open and frozen, empty and with water) shares its canvas.</summary>
    public static readonly string[] Batch2 =
    {
        "bedroll", "well", "wash_basin_empty", "wash_basin_water", "ice_hole", "quern", "quern_working",
        "sawhorse", "sawhorse_working", "spring", "spring_frozen", "shore_place", "shore_place_frozen",
    };

    /// <summary>Art batch 3 (approved 3 Dec 2026, `res://assets/batch-3/`): log walls by their neighbours
    /// (`wall_00` to `wall_15`, a mask: north 1, east 2, south 4, west 8), doors in an east–west or a north–south wall,
    /// open or closed, and four plank floor tiles. A wall or door is 1 tile wide and 1.5 tall: its own tile is the
    /// bottom of the picture, its top raised half a tile above it.</summary>
    public static readonly string[] Batch3 =
        Enumerable.Range(0, 16).Select(m => "wall_" + m.ToString("00", System.Globalization.CultureInfo.InvariantCulture))
                  .Concat(new[] { "door_ew_closed", "door_ew_open", "door_ns_closed", "door_ns_open", "floor_1", "floor_2", "floor_3", "floor_4" })
                  .ToArray();

    // Batch 1's, 2's and 3's pictures, by name and size (no name is in two).
    readonly Dictionary<(string Name, bool Fine), Texture2D> batch1 = new();

    /// <summary>
    /// A picture of art batch 1, 2 or 3 by name, fine or compact (the other size if one is missing), with its size in tiles;
    /// or null if there is none. Each stands on the middle of its canvas's bottom edge: a rock is one tile wide, up
    /// to 1.25 tall; the crate of food is the empty crate's size with room above it for a heap.
    /// </summary>
    public (Texture2D Picture, Vector2 Size)? OfBatch1(string name, bool fine)
    {
        if (!batch1.TryGetValue((name, fine), out var picture) && !batch1.TryGetValue((name, !fine), out picture))
            return null;
        bool isFine = batch1.ContainsKey((name, fine)) ? fine : !fine;
        float perTile = isFine ? 64f : 32f;
        return (picture, new Vector2(picture.GetWidth() / perTile, picture.GetHeight() / perTile));
    }

    // The cart's pictures, by state and size.
    readonly Dictionary<(string State, bool Fine), Texture2D> carts = new();

    /// <summary>The cart's states, each a picture `cart_<state>.png` in both sizes.</summary>
    public static readonly string[] CartStates = { "covered", "open_empty", "open_loaded" };

    public PileArt()
    {
        foreach (var (folder, name) in Batch1.Select(n => ("batch-1", n)).Concat(Batch2.Select(n => ("batch-2", n)))
                                             .Concat(Batch3.Select(n => ("batch-3", n))))
            foreach (bool fine in new[] { false, true })
            {
                string file = "res://assets/" + folder + "/" + (fine ? "fine/" : "compact/") + name + ".png";
                if (ResourceLoader.Exists(file) && GD.Load<Texture2D>(file) is Texture2D picture)
                    batch1[(name, fine)] = picture;
                else
                    Missing.Add(file);
            }
        foreach (string state in CartStates)
            foreach (bool fine in new[] { false, true })
            {
                string file = "res://assets/cart/" + (fine ? "fine/" : "compact/") + "cart_" + state + ".png";
                if (ResourceLoader.Exists(file) && GD.Load<Texture2D>(file) is Texture2D picture)
                    carts[(state, fine)] = picture;
                else
                    Missing.Add(file);
            }
        foreach (var (piece, name) in Containers)
            for (int tier = 1; tier <= Tiers.Length; tier++)
                foreach (bool fine in new[] { false, true })
                {
                    string file = (fine ? "fine/" : "compact/") + name + "_" + Tiers[tier - 1] + ".png";
                    if (ResourceLoader.Exists(Folder + file) && GD.Load<Texture2D>(Folder + file) is Texture2D picture)
                        loaded[("piece:" + piece, tier, fine)] = picture;
                    else
                        Missing.Add(file);
                }
        foreach (var (good, name) in Pictures)
            for (int tier = 1; tier <= Tiers.Length; tier++)
                foreach (bool fine in new[] { false, true })
                {
                    string file = (fine ? "fine/" : "compact/") + name + "_" + Tiers[tier - 1] + ".png";
                    if (ResourceLoader.Exists(Folder + file) && GD.Load<Texture2D>(Folder + file) is Texture2D picture)
                        loaded[(good, tier, fine)] = picture;
                    else
                        Missing.Add(file);
                }
    }

    /// <summary>A container's picture (step 30c): `shown` 1 (empty) to 4 (full) of piece `piece`, with its size in
    /// tiles; or null if there is none.</summary>
    public (Texture2D Picture, Vector2 Size)? OfContainer(string piece, int shown, bool fine) =>
        Of("piece:" + piece, shown, Tiers.Length, fine);

    /// <summary>
    /// The founders' cart (approved 3 Dec 2026, `res://assets/cart/`): "covered" (as the founders arrive),
    /// "open_empty" or "open_loaded" (for trading, once animals draw carts), fine or compact, with its size in tiles
    /// (2.5 by 2, the pole pointing east); or null if there is none. All three share the same wheels and pole, and
    /// stand on the middle of the canvas's bottom edge.
    /// </summary>
    public (Texture2D Picture, Vector2 Size)? OfCart(string state, bool fine)
    {
        if (!carts.TryGetValue((state, fine), out var picture) && !carts.TryGetValue((state, !fine), out picture))
            return null;
        bool isFine = carts.ContainsKey((state, fine)) ? fine : !fine;
        float perTile = isFine ? 64f : 32f;
        return (picture, new Vector2(picture.GetWidth() / perTile, picture.GetHeight() / perTile));
    }

    /// <summary>
    /// The picture for `tier` (1 to 4; a content with other tiers is fitted to these four) of `good`, fine or compact,
    /// with the size it is drawn at in tiles; or null if there is none.
    /// </summary>
    public (Texture2D Picture, Vector2 Size)? Of(string good, int tier, int tiers, bool fine)
    {
        if (tier < 1)
            return null;
        // Four pictures for any number of tiers: the last tier is always the full one.
        int shown = tiers <= 1 ? Tiers.Length : 1 + (int)Math.Round((tier - 1) * (Tiers.Length - 1) / (double)(tiers - 1));
        if (!loaded.TryGetValue((good, shown, fine), out var picture)
            && !loaded.TryGetValue((good, shown, !fine), out picture))
            return null;
        bool isFine = loaded.TryGetValue((good, shown, fine), out _) ? fine : !fine;
        float perTile = isFine ? 64f : 32f;
        return (picture, new Vector2(picture.GetWidth() / perTile, picture.GetHeight() / perTile));
    }
}
