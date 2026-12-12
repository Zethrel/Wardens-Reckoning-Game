// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.World;

/// <summary>Small changes to pictures, kept free of Godot so they can be tested.</summary>
public static class Pictures
{
    /// <summary>
    /// A ruin's picture: each colour moves `amount` of the way to its own grey and loses up to half its
    /// light (0: as it was; 1: grey at half the light), as the generator's render.dimmed draws ruins.
    /// `rgba` is red, green, blue and alpha for every pixel, one byte each; a changed copy is returned
    /// and the transparency is kept.
    /// </summary>
    public static byte[] Dimmed(byte[] rgba, double amount)
    {
        var result = (byte[])rgba.Clone();
        if (amount <= 0)
            return result;
        double light = 1.0 - 0.5 * amount;
        for (int i = 0; i + 3 < result.Length; i += 4)
        {
            double grey = 0.299 * rgba[i] + 0.587 * rgba[i + 1] + 0.114 * rgba[i + 2];
            for (int c = 0; c < 3; c++)
                // Math.Round rounds a half to the even number, as Python's round does.
                result[i + c] = (byte)Math.Round((rgba[i + c] + amount * (grey - rgba[i + c])) * light);
        }
        return result;
    }

    /// <summary>
    /// The borders as a picture the size of the map: each land cell in its holder's colour at `alpha`
    /// (0 to 255), everything else clear. `regions` are Borders(year); `land` says which map cells are
    /// land (rivers count, the sea and lakes do not), row after row. The picture is written into `rgba`
    /// (Size * Size * 4 bytes) so the same bytes can be filled again every year.
    /// </summary>
    public static void BordersInto(byte[] rgba, ExportedWorld world, int[]? regions, bool[] land, byte alpha)
    {
        Array.Clear(rgba);
        if (regions == null)
            return;
        int size = world.Size, factor = world.HistoryFactor;
        for (int y = 0; y < size; y++)
        {
            int row = Math.Min(y / factor, world.BorderRows - 1) * world.BorderColumns;
            for (int x = 0; x < size; x++)
            {
                if (!land[y * size + x])
                    continue;
                int holder = regions[row + Math.Min(x / factor, world.BorderColumns - 1)];
                if (holder < 0 || holder >= world.Factions.Count)
                    continue;
                var f = world.Factions[holder];
                int at = (y * size + x) * 4;
                rgba[at] = f.Red;
                rgba[at + 1] = f.Green;
                rgba[at + 2] = f.Blue;
                rgba[at + 3] = alpha;
            }
        }
    }

    /// <summary>Who holds each map cell in a year (step 59d), as the borders picture colours it: the faction's number,
    /// or -1 for water and land no one holds. Written into `holders` (Size * Size), so the same array is reused.</summary>
    public static void HoldersInto(int[] holders, ExportedWorld world, int[]? regions, bool[] land)
    {
        Array.Fill(holders, -1);
        if (regions == null)
            return;
        int size = world.Size, factor = world.HistoryFactor;
        for (int y = 0; y < size; y++)
        {
            int row = Math.Min(y / factor, world.BorderRows - 1) * world.BorderColumns;
            for (int x = 0; x < size; x++)
            {
                if (!land[y * size + x])
                    continue;
                int holder = regions[row + Math.Min(x / factor, world.BorderColumns - 1)];
                if (holder >= 0 && holder < world.Factions.Count)
                    holders[y * size + x] = holder;
            }
        }
    }

    /// <summary>Which map cells are land for the borders: the water grid's 0 (land) and 3 (river).</summary>
    public static bool[] Land(ExportedWorld world)
    {
        var water = world.Grid("water");
        return water.Values.Select(v => v == 0 || v == 3).ToArray();
    }

    // ---- The map pilot (step 59, library Review 65 L2, L5 and L8) ------------------------------------------------

    /// <summary>The broad kinds of land the map pilot tells apart (Review 65 L5 A): what can be known of land from
    /// afar, before anyone has walked it.</summary>
    public enum Broad { Sea, InlandWater, Mountain, Forest, Open, Cold, Dry, Wet }

    /// <summary>The broad kind of a biome, by the generator's biome names (climate_settings.BIOMES).</summary>
    public static Broad BroadOf(string biome) => biome switch
    {
        "glacier" or "ice_field" or "permafrost" or "tundra" => Broad.Cold,
        "bog" or "fen" or "marsh" or "swamp" => Broad.Wet,
        "cold_desert" or "desert" or "desert_scrub" => Broad.Dry,
        "taiga" or "temperate_rainforest" or "temperate_forest" or "rainforest" or "monsoon_forest" => Broad.Forest,
        _ => Broad.Open,        // alpine_meadow, veldt, prairie, meadow, mediterranean, savanna
    };

    /// <summary>How high above the sea, as a share of the way from the sea to the highest peak, land counts as
    /// mountains on the broad map (first value; about the highest twentieth of the land on the test world).</summary>
    public const double MountainHeight = 0.3;

    /// <summary>
    /// The broad colours (Review 65 L7): told apart by how light they are as well as by hue, never by red against
    /// green alone. On land, from dark to light: forest, wet land, open land, mountains (grey), dry land (sand), cold
    /// land (near white), each at least 30 lighter than the one before; the sea dark, lakes and rivers lighter.
    /// </summary>
    public static (byte R, byte G, byte B) BroadColour(Broad kind) => kind switch
    {
        Broad.Sea => (38, 64, 110),
        Broad.InlandWater => (96, 146, 204),
        Broad.Mountain => (168, 163, 158),
        Broad.Forest => (44, 78, 50),
        Broad.Open => (122, 150, 84),
        Broad.Cold => (226, 229, 234),
        Broad.Dry => (220, 196, 138),
        _ => (90, 102, 76),     // wet
    };

    /// <summary>The colour of land not seen (Review 65 L5 B, the maintainer's choice of 12-12-2026: a dark slate
    /// grey-blue, calm and clearly unknown; the pilot's first parchment was too bright).</summary>
    public static readonly (byte R, byte G, byte B) Hidden = (52, 60, 72);

    /// <summary>The broad kind of every map cell, row after row (cell (x, y) at y * Size + x): the sea and salt or
    /// fresh lakes and rivers from the water grid, mountains from the height, the rest from the biome.</summary>
    public static Broad[] BroadMap(ExportedWorld world)
    {
        var water = world.Grid("water").Values;
        var height = world.Grid("height").Values;
        var biomes = world.Grid("biomes").Values;
        var names = (world.Data["biomes"] as System.Text.Json.Nodes.JsonArray)?.Select(b => (string)b!).ToList() ?? new List<string>();
        double sea = world.Data["sea_level"] is { } level ? (double)level : 0.45;
        var result = new Broad[water.Length];
        for (int i = 0; i < water.Length; i++)
        {
            double above = (height[i] / 65535.0 - sea) / (1 - sea);
            result[i] = water[i] switch
            {
                1 => Broad.Sea,
                2 or 3 => Broad.InlandWater,             // lakes (salt ones too: from afar a lake is a lake) and rivers
                _ when above >= MountainHeight => Broad.Mountain,
                _ => BroadOf(biomes[i] > 0 && biomes[i] - 1 < names.Count ? names[biomes[i] - 1] : ""),   // 0 none, else 1 + its place
            };
        }
        return result;
    }

    /// <summary>
    /// The fog over the world map in the pilot (Review 65 L5): every cell the colony has not seen in its broad colour
    /// (`parchment` false) or hidden in dark slate (true), every seen cell clear, so the full map shows through. Written
    /// into `rgba` (Size * Size * 4 bytes), so the same bytes are filled again as the colony sees more.
    /// </summary>
    public static void FogInto(byte[] rgba, int size, Broad[] broad, Func<int, int, bool> seen, bool parchment)
    {
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int at = (y * size + x) * 4;
                if (seen(x, y))
                {
                    rgba[at + 3] = 0;
                    continue;
                }
                var (r, g, b) = parchment ? Hidden : BroadColour(broad[y * size + x]);
                rgba[at] = r;
                rgba[at + 1] = g;
                rgba[at + 2] = b;
                rgba[at + 3] = 255;
            }
    }

    /// <summary>Which of the art desk's sample tiles stands for a cell in the pilot (Review 65 L8): "river" for a
    /// river cell, "forest", "grassland", "cold" or "dry" for land of that broad kind, and null for the rest (the sea,
    /// lakes, mountains, wet land), which keep their colour square.</summary>
    public static string? SampleTile(Broad kind, bool river) => river ? "river" : kind switch
    {
        Broad.Forest => "forest",
        Broad.Open => "grassland",
        Broad.Cold => "cold",
        Broad.Dry => "dry",
        _ => null,
    };

    /// <summary>How steep the relief shading draws slopes (step 59b): the height's change across a cell is multiplied
    /// by this before the light is worked out (first value, judged on the test world: more makes hills bolder).</summary>
    public const double ReliefSteepness = 40;

    /// <summary>
    /// Relief shading (step 59b, the maintainer: "look like an actual map with oceans, mountains, valleys"): how light
    /// each land cell is drawn, lit from the north-west as maps are, from 0.5 (a slope facing away) to 1 (facing the
    /// light); flat land is 0.9. The sea, lakes and every cell `hide` says to keep plain (parchment) stay 1, so they are
    /// drawn as they are. Written into `rgba` (Size * Size * 4 bytes) as grey (the same value in red, green and blue),
    /// for the map to multiply the colours under it by.
    /// </summary>
    public static void ReliefInto(byte[] rgba, ExportedWorld world, Func<int, int, bool>? hide)
    {
        int size = world.Size;
        var height = world.Grid("height").Values;
        var water = world.Grid("water").Values;
        double H(int x, int y) => height[Math.Clamp(y, 0, size - 1) * size + Math.Clamp(x, 0, size - 1)] / 65535.0;
        double flat = 1 / Math.Sqrt(3);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                double light = 1;
                if ((water[i] == 0 || water[i] == 3) && (hide == null || !hide(x, y)))
                {
                    // The slope across the cell, east-west and north-south, and the way the ground faces (its normal).
                    double nx = -ReliefSteepness * (H(x + 1, y) - H(x - 1, y)) / 2;
                    double ny = -ReliefSteepness * (H(x, y + 1) - H(x, y - 1)) / 2;
                    double length = Math.Sqrt(nx * nx + ny * ny + 1);
                    // The light comes from the north-west and above: (-1, -1, 1), made one long.
                    double facing = (-nx - ny + 1) / length / Math.Sqrt(3);
                    light = Math.Clamp(0.9 + 0.6 * (facing - flat), 0.5, 1);
                }
                byte v = (byte)Math.Round(light * 255);
                int at = i * 4;
                rgba[at] = rgba[at + 1] = rgba[at + 2] = v;
                rgba[at + 3] = 255;
            }
    }
}
