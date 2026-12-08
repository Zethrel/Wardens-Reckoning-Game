// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.World;

namespace WardensReckoning.UI;

/// <summary>
/// The settlements' pictures on the world map (step 49b), drawn like the markers: at their own size on screen, one
/// picture pixel to one screen pixel, never stretched, in the markers' three sizes (16, 32 or 64 pixels, chosen by
/// the zoom: MapMarkers.BucketFor). Until now a settlement's 32-pixel picture was stretched to 10 map cells, so
/// zoomed in it grew many times bigger than your own colony's marker.
///
/// **Where the pictures come from.** The art desk is redrawing the settlements at all three sizes, a few sets at a
/// time (adopted by the maintainer on 8 December 2026: the pilot, the humans and the Hearthfall Commons). Those are in
/// `assets/settlements/&lt;size&gt;/`, in the same folders as the export's own (`races/human/city.png` and so on).
/// For a set not redrawn yet, the export's 32-pixel picture is used, made 16 or 64 pixels by repeating or
/// dropping pixels ("nearest": no blur).
///
/// A ruin is drawn dimmed, as the generator draws it (Pictures.Dimmed, by the world's `RuinDim`); the art is drawn
/// undimmed for that.
///
/// Each picture is centred on its settlement's cell (anchor `[size/2, size/2]`, the art desk's manifest).
/// </summary>
public static class MapSettlements
{
    // Every picture asked for, by file, size and dimming, loaded once and kept (null: there is none).
    static readonly Dictionary<string, Texture2D?> pictures = new();

    /// <summary>The picture for `town` at `size` pixels, or null when its people have none (the map then draws a
    /// dot). The files are tried in MapYear.SpriteFiles' order (a capital's faction set first, then its race's), and
    /// for each, the game's own art before the export's picture.</summary>
    public static Texture2D? Picture(ExportedWorld world, TownDrawing town, int size)
    {
        double dim = town.Ruined ? world.RuinDim : 0;
        foreach (var file in MapYear.SpriteFiles(world, town))
        {
            string inSet = MapYear.InSet(file);         // "races/human/city.png"
            if (Load("res://assets/settlements/" + size + "/" + inSet, size, dim, own: true) is Texture2D art)
                return art;
            if (Load(world.PathOf(file), size, dim, own: false) is Texture2D exported)
                return exported;
        }
        return null;
    }

    // Loads a picture once: `own` is the game's art (in the project, res://), otherwise a file of the export. It is
    // made `size` pixels square if it is not, and dimmed by `dim` (0: not at all).
    static Texture2D? Load(string path, int size, double dim, bool own)
    {
        string key = path + "@" + size + (dim > 0 ? "#dim" : "");
        if (pictures.TryGetValue(key, out var kept))
            return kept;
        Image? image = null;
        if (own)
        {
            if (ResourceLoader.Exists(path))
                image = GD.Load<Texture2D>(path).GetImage();
        }
        else if (File.Exists(path))
            image = Image.LoadFromFile(path);
        Texture2D? texture = null;
        if (image != null)
        {
            image.Convert(Image.Format.Rgba8);
            if (image.GetWidth() != size || image.GetHeight() != size)
                image.Resize(size, size, Image.Interpolation.Nearest);
            if (dim > 0)
                image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, Pictures.Dimmed(image.GetData(), dim));
            texture = ImageTexture.CreateFromImage(image);
        }
        pictures[key] = texture;
        return texture;
    }

    /// <summary>Draws `picture` (`size` pixels) centred on screen point `at`, on whole pixels.</summary>
    public static void Draw(CanvasItem layer, Texture2D picture, int size, Vector2 at)
    {
        var corner = new Vector2(Mathf.Round(at.X), Mathf.Round(at.Y)) - new Vector2(size / 2, size / 2);
        layer.DrawTexture(picture, corner);
    }

    /// <summary>How wide, in screen pixels, a settlement can be clicked: its picture, at least 24 pixels (the art
    /// desk's smallest target for a click, as for the markers).</summary>
    public static float ClickSide(int size) => Math.Max(size, 24);
}
