// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;

namespace WardensReckoning.UI;

/// <summary>
/// The player's settings, kept between games in settings.cfg in Godot's user folder
/// (on Windows: %APPDATA%\Godot\app_userdata\Wardens' Reckoning\settings.cfg).
/// </summary>
public static class Settings
{
    const string File = "user://settings.cfg";

    /// <summary>The world.json opened last, offered again in the main menu.</summary>
    public static string LastWorld { get; set; } = "";

    /// <summary>The volume of everything the game plays, 0 to 1 (step 56, library Review 64 H11).</summary>
    public static double MasterVolume { get; set; } = 1;

    /// <summary>The music's volume, 0 to 1 (step 56, H11): the Music bus's. Ambience and work sounds get their own with
    /// those sounds.</summary>
    public static double MusicVolume { get; set; } = 0.5;

    /// <summary>Sets the buses' volumes from MasterVolume and MusicVolume (0 is silent).</summary>
    public static void ApplyVolumes()
    {
        static float Db(double share) => share <= 0 ? -80 : (float)(20 * Math.Log10(share));
        AudioServer.SetBusVolumeDb(0, Db(MasterVolume));
        int music = AudioServer.GetBusIndex("Music");
        if (music >= 0)
            AudioServer.SetBusVolumeDb(music, Db(MusicVolume));
    }

    public static bool Fullscreen { get; set; }

    /// <summary>The window's sizes to choose from (step 46, the maintainer's decision of 6 Dec 2026), smallest first.
    /// Fullscreen uses the screen's own size instead.</summary>
    public static readonly (int Width, int Height)[] WindowSizes = { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) };

    /// <summary>The window's size when not fullscreen (step 46): one of `WindowSizes`. A window larger than the screen
    /// is made to fit it.</summary>
    public static (int Width, int Height) WindowSize { get; set; } = (1280, 720);

    /// <summary>"Show the whole world" (step 38, library Review 52 K3): a new game shows every faction, town and the
    /// whole book from the start, as before Review 52. Off by default: the world is hidden until discovered.</summary>
    public static bool ShowWholeWorld { get; set; }

    /// <summary>The map pilot (step 59, library Review 65 L8): the world map's cells as the art desk's sample tiles
    /// (true) or colour squares with a grid (false), T on the world map; and cells the colony has not seen as
    /// parchment (true) or broad terrain (false), F. Kept so a comparison can be picked up again.</summary>
    public static bool MapPilotTiles { get; set; }
    public static bool MapPilotParchment { get; set; }

    /// <summary>The painted world map (step 59c), V on the map; and its optional grid, G. Painted, without the grid, by
    /// default.</summary>
    public static bool MapPainted { get; set; } = true;
    public static bool MapGrid { get; set; }

    /// <summary>Who holds the land, over the painted map (step 59d): border lines and a faint tint; P on the map.</summary>
    public static bool MapPolitics { get; set; } = true;

    /// <summary>The relief shading on the world map (step 59b), R on the map. On by default.</summary>
    public static bool MapRelief { get; set; } = true;

    /// <summary>How close the world map opens over the colony (step 59b): screen pixels a map cell, 16 to 96.</summary>
    public static int MapOpenZoom { get; set; } = 32;

    /// <summary>How strongly the borders are coloured over the land, from 0 (not at all) to 255 (solid).
    /// The first value is the history atlas's, 105.</summary>
    public static int BorderAlpha { get; set; } = 105;

    /// <summary>How many years run each second while playing.</summary>
    public static double YearsPerSecond { get; set; } = 2;

    /// <summary>How big the text and buttons are drawn, from 0.75 to 2 (1 = as designed; step 18b, FP-11: legible,
    /// scalable text). The maps keep their own zoom.</summary>
    public static double InterfaceSize { get; set; } = 1;

    /// <summary>Canopy fading (step 27b; Forest Visibility specification v1.3, B3): how much the tree crowns in front
    /// of a colonist you're looking at may hide of them together, from 0.1 to 0.9. The first value is the
    /// specification's, 0.45.</summary>
    public static double CanopyOpacity { get; set; } = 0.45;

    /// <summary>Seeing through the trees (B10): every crown's opacity while the bar's Trees button is on or V is
    /// held, from 0.1 to 1. The first value, 0.6, is a first guess; the specification leaves it open.</summary>
    public static double SeeThroughOpacity { get; set; } = 0.6;

    /// <summary>Whether the bar's Trees button was left on (B10: a persistent toggle).</summary>
    public static bool SeeThroughTrees { get; set; }

    /// <summary>The Colonists window (step 47c): whether it is open, and where it stands (its top left corner on the
    /// map's area, in pixels).</summary>
    public static bool ColonistsOpen { get; set; }
    public static (int X, int Y) ColonistsAt { get; set; } = (16, 16);

    /// <summary>"Pause on alerts" (step 41, library Review 55): the game pauses by itself when a new serious or middle
    /// alert appears, at any speed. On by default; off, the game never pauses by itself.</summary>
    public static bool PauseOnAlerts { get; set; } = true;

    /// <summary>"Keep time running on the world map" (step 49, library Review 61 X1): on, the colony and its sites run
    /// on while the world map is open, so a party can be watched on its way; alerts still pause. Off by default: the
    /// world map pauses the game, as before.</summary>
    public static bool KeepTimeOnMap { get; set; }

    /// <summary>Reduced Motion (B5, B17): fades jump instead of gliding.</summary>
    public static bool ReducedMotion { get; set; }

    public static void Load()
    {
        var config = new ConfigFile();
        if (config.Load(File) != Error.Ok)
            return;                             // the first time there is no file yet
        MasterVolume = Math.Clamp(config.GetValue("audio", "master_volume", 1.0).AsDouble(), 0, 1);
        MusicVolume = Math.Clamp(config.GetValue("audio", "music_volume", 0.5).AsDouble(), 0, 1);
        LastWorld = config.GetValue("game", "last_world", "").AsString();
        ShowWholeWorld = config.GetValue("game", "show_whole_world", false).AsBool();
        Fullscreen = config.GetValue("display", "fullscreen", false).AsBool();
        string size = config.GetValue("display", "window_size", "1280x720").AsString();
        WindowSize = WindowSizes.FirstOrDefault(s => s.Width + "x" + s.Height == size, WindowSizes[0]);
        BorderAlpha = Math.Clamp(config.GetValue("map", "border_alpha", 105).AsInt32(), 0, 255);
        MapPilotTiles = config.GetValue("map_pilot", "tiles", false).AsBool();
        MapPilotParchment = config.GetValue("map_pilot", "parchment", false).AsBool();
        MapRelief = config.GetValue("map", "relief", true).AsBool();
        MapPainted = config.GetValue("map", "painted", true).AsBool();
        MapGrid = config.GetValue("map", "grid", false).AsBool();
        MapPolitics = config.GetValue("map", "politics", true).AsBool();
        MapOpenZoom = Math.Clamp(config.GetValue("map", "open_zoom", 32).AsInt32(), 16, 96);
        YearsPerSecond = Math.Clamp(config.GetValue("game", "years_per_second", 2.0).AsDouble(), 0.5, 20);
        InterfaceSize = Math.Clamp(config.GetValue("display", "interface_size", 1.0).AsDouble(), 0.75, 2);
        CanopyOpacity = Math.Clamp(config.GetValue("canopy", "fade_opacity", 0.45).AsDouble(), 0.1, 0.9);
        SeeThroughOpacity = Math.Clamp(config.GetValue("canopy", "see_through_opacity", 0.6).AsDouble(), 0.1, 1);
        SeeThroughTrees = config.GetValue("canopy", "see_through", false).AsBool();
        ColonistsOpen = config.GetValue("colony", "colonists_open", false).AsBool();
        ColonistsAt = (config.GetValue("colony", "colonists_x", 16).AsInt32(), config.GetValue("colony", "colonists_y", 16).AsInt32());
        ReducedMotion = config.GetValue("accessibility", "reduced_motion", false).AsBool();
        PauseOnAlerts = config.GetValue("game", "pause_on_alerts", true).AsBool();
        KeepTimeOnMap = config.GetValue("game", "keep_time_on_map", false).AsBool();
    }

    public static void Save()
    {
        var config = new ConfigFile();
        config.SetValue("audio", "master_volume", MasterVolume);
        config.SetValue("audio", "music_volume", MusicVolume);
        config.SetValue("game", "last_world", LastWorld);
        config.SetValue("game", "show_whole_world", ShowWholeWorld);
        config.SetValue("display", "fullscreen", Fullscreen);
        config.SetValue("display", "window_size", WindowSize.Width + "x" + WindowSize.Height);
        config.SetValue("map", "border_alpha", BorderAlpha);
        config.SetValue("map_pilot", "tiles", MapPilotTiles);
        config.SetValue("map_pilot", "parchment", MapPilotParchment);
        config.SetValue("map", "relief", MapRelief);
        config.SetValue("map", "painted", MapPainted);
        config.SetValue("map", "grid", MapGrid);
        config.SetValue("map", "politics", MapPolitics);
        config.SetValue("map", "open_zoom", MapOpenZoom);
        config.SetValue("game", "years_per_second", YearsPerSecond);
        config.SetValue("display", "interface_size", InterfaceSize);
        config.SetValue("canopy", "fade_opacity", CanopyOpacity);
        config.SetValue("canopy", "see_through_opacity", SeeThroughOpacity);
        config.SetValue("canopy", "see_through", SeeThroughTrees);
        config.SetValue("colony", "colonists_open", ColonistsOpen);
        config.SetValue("colony", "colonists_x", ColonistsAt.X);
        config.SetValue("colony", "colonists_y", ColonistsAt.Y);
        config.SetValue("accessibility", "reduced_motion", ReducedMotion);
        config.SetValue("game", "pause_on_alerts", PauseOnAlerts);
        config.SetValue("game", "keep_time_on_map", KeepTimeOnMap);
        config.Save(File);
    }

    /// <summary>Puts the display settings into effect.</summary>
    public static void Apply()
    {
        ApplyVolumes();
        var mode = Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
        if (DisplayServer.WindowGetMode() != mode)
            DisplayServer.WindowSetMode(mode);
        // The window's size (step 46): the chosen one, made to fit the screen's usable area, and centred on it. The
        // map and the panels take the room they get; Interface size (below) keeps text readable.
        if (Engine.GetMainLoop() is not SceneTree tree)
            return;
        // Not while the game runs inside the Godot editor's Game tab (step 46c): there the editor decides the size,
        // and resizing the game's window only confuses where clicks land.
        if (!Fullscreen && !Engine.IsEmbeddedInEditor())
        {
            var usable = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
            var size = new Vector2I(Math.Min(WindowSize.Width, usable.Size.X), Math.Min(WindowSize.Height, usable.Size.Y));
            if (tree.Root.Size != size)
            {
                // Through the game's own window (its root), so what it draws is resized with it.
                tree.Root.Size = size;
                tree.Root.Position = usable.Position + (usable.Size - size) / 2;
            }
        }
        // The whole window's drawing is scaled: text, buttons, panels.
        tree.Root.ContentScaleFactor = (float)InterfaceSize;
    }
}
