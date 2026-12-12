// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.Colony;
using WardensReckoning.World;

namespace WardensReckoning.Maker;

/// <summary>Where a colony can be founded (content/world/founding.json; the generator's local_settings.py): how many
/// sites at most, the flow that makes a stream, and how near a site's map is moved to a fresh lake or the sea.</summary>
public sealed record SiteRules(int Sites, double StreamFlow, double LakeGap, double SeaGap)
{
    public static SiteRules Read(string folder)
    {
        var o = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "founding.json")))!.AsObject();
        return new((int)o["sites"]!, (double)o["stream_flow"]!, (double)o["lake_gap"]!, (double)o["sea_gap"]!);
    }
}

/// <summary>
/// What a world the game made gets once its history is over (game step 64d, library Review 65; the end of the
/// generator's worldgen.py). The world folder then holds, as the maintainer chose (12 December 2026, option B):
///
/// - **world.json and the grids at year 0** (WorldFile), as before;
/// - **the history as a game save** (HistoryFile, Sim's SaveFile): the state after the last year, and every year since
///   year 0, so the world map and the book show them;
/// - **the regions' names** (NameRegions): lands, seas, ranges and biome regions, found on the map before the history
///   (MadeWorld.Regions) and named after it, with dice of their own, never with a name the world has used; added to
///   world.json's "places";
/// - **the founding sites** (FoundingSites): the best free land after the history, far enough apart, each with its
///   site map (LocalMaker), in world.json's "founding_sites" and the folder's local/site-NN.json, as an export has
///   them.
///
/// The map's labels are not placed yet (the maintainer, 12 December 2026: with the world map's names, later).
/// </summary>
public static class AfterHistory
{
    /// <summary>The file in a made world's folder that holds its history (a game save).</summary>
    public const string HistoryFile = "history.save.json";

    /// <summary>The 8 cells around one, in the generator's order (local.AROUND).</summary>
    static readonly (int Dx, int Dy)[] Around = { (-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1) };
    /// <summary>The 4 straight neighbours, in the generator's order (local.to_water).</summary>
    static readonly (int Dx, int Dy)[] Straight = { (0, -1), (1, 0), (0, 1), (-1, 0) };

    /// <summary>
    /// Finishes a made world after its history: names its regions, chooses its founding sites and makes their maps
    /// (when `local` is given; the site maps need the colony's local_maps.json), adds both to world.json (on disk and
    /// in `game`'s world), and writes the history as a save. `folder` is where WorldFile wrote the world.
    /// </summary>
    public static void Finish(MadeWorld made, Sim.Game game, string folder, LocalRules? local = null, SiteRules? founding = null)
    {
        string path = Path.Combine(folder, "world.json");
        var data = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        var named = NameRegions(made, game);
        foreach (var target in new[] { data, game.World.Data })
        {
            var places = target["places"]!.AsArray();
            foreach (var place in named)
                places.Add(new JsonObject
                {
                    ["kind"] = place.Kind, ["name"] = place.Name, ["x"] = place.X, ["y"] = place.Y, ["culture"] = place.Culture,
                    ["size"] = place.Size, ["since"] = place.Since, ["gone"] = null, ["note"] = place.Note,
                });
        }
        if (local != null)
        {
            var rules = founding ?? SiteRules.Read(made.Rules.Folder);
            var entries = new JsonArray();
            Directory.CreateDirectory(Path.Combine(folder, "local"));
            foreach (var (number, score, map) in SiteMaps(made, game, rules, local))
            {
                string file = string.Format("local/site-{0:00}.json", number);
                File.WriteAllText(Path.Combine(folder, file), map.ToJson(number, score).ToJsonString());
                entries.Add(new JsonObject
                {
                    ["site"] = number, ["x"] = map.X, ["y"] = map.Y, ["score"] = score, ["file"] = file, ["biome"] = map.Biome,
                    ["fresh_water"] = map.FreshWater, ["water"] = map.Water,
                });
            }
            data["founding_sites"] = entries;
            game.World.Data["founding_sites"] = entries.DeepClone();
        }
        File.WriteAllText(path, data.ToJsonString());
        Sim.SaveFile.Write(Path.Combine(folder, HistoryFile), game);
    }

    /// <summary>
    /// The regions named after the history (worldgen.py: a namer of the regions' own, with the history's names taken),
    /// as named places. Each region is named by its people in their style; a region no people can name stays unnamed
    /// and is left out. The names are new: none any settlement, faction or place of the world has had. Names the
    /// regions in `made` (once: the same world gives the same names).
    /// </summary>
    public static List<NamedPlace> NameRegions(MadeWorld made, Sim.Game game)
    {
        if (made.Regions.Any(r => r.Name != null))
            return Regions.NamedPlaces(made.Regions);
        var namer = new Namer(made.Rules.Cultures.Cultures, made.Seed, "region names");
        namer.Used.UnionWith(made.Folk.Namer.Used);
        namer.Used.UnionWith(game.UsedNames);
        namer.Used.UnionWith(game.World.Towns.Select(t => t.Name));
        namer.Used.UnionWith(game.Factions.Select(f => f.Name));
        return Regions.NamedPlaces(Regions.Name(made.Regions, namer));
    }

    /// <summary>
    /// The best free land to found a colony on after the history, at most `rules.Sites`, best first, on the history's
    /// grid: the free land its migrations would settle (Sim's Migration.FreeSites: good enough, farmed by no one, far
    /// enough from every settlement and ruin), keeping only sites as far from each other as settlements must be, so
    /// the player chooses between places, not between neighbours. local.founding_sites.
    /// </summary>
    public static List<(double Score, int X, int Y)> FoundingSites(Sim.Game game, SiteRules rules)
    {
        int spacing = Sim.Migration.DistanceCells(game, game.Settings.MinDistance);
        var chosen = new List<(double Score, int X, int Y)>();
        foreach (var site in Sim.Migration.FreeSites(game))
        {
            if (chosen.All(c => Sim.Migration.Hypot(site.X - c.X, site.Y - c.Y) >= spacing))
            {
                chosen.Add(site);
                if (chosen.Count == rules.Sites)
                    break;
            }
        }
        return chosen;
    }

    /// <summary>
    /// Where a site's map goes, to have water on it (local.to_water): on a river or a stream in its cell or one of the 8
    /// around (that cell, centred); else beside a fresh lake or the sea a straight step away (its own cell, moved
    /// towards that side until its middle is LakeGap or SeaGap metres from the edge); else its own cell, centred.
    /// Returns the cell, the side (or null), the gap and what water is there ("river", "stream", "lake", "sea" or null).
    /// </summary>
    public static ((int X, int Y) Cell, (int Dx, int Dy)? Side, double Gap, string? Water) ToWater(
        int[,] water, int[,] lakes, double[,]? flow, int size, (int X, int Y) cell, SiteRules rules)
    {
        string? Running(int x, int y)
        {
            if (water[y, x] == 3)
                return "river";
            if (flow != null && water[y, x] == 0 && flow[y, x] >= rules.StreamFlow)
                return "stream";
            return null;
        }
        var (cx, cy) = cell;
        foreach (string wanted in new[] { "river", "stream" })
        {
            if (Running(cx, cy) == wanted)
                return (cell, null, 0, wanted);
            foreach (var (dx, dy) in Around)
            {
                int x = cx + dx, y = cy + dy;
                if (x >= 0 && x < size && y >= 0 && y < size && Running(x, y) == wanted)
                    return ((x, y), null, 0, wanted);
            }
        }
        foreach (var (wanted, gap, what) in new[] { (2, rules.LakeGap, "lake"), (1, rules.SeaGap, "sea") })
            foreach (var (dx, dy) in Straight)
            {
                int x = cx + dx, y = cy + dy;
                if (x >= 0 && x < size && y >= 0 && y < size && water[y, x] == wanted && (wanted != 2 || lakes[y, x] == 1))
                    return (cell, (dx, dy), gap, what);
            }
        return (cell, null, 0, null);
    }

    /// <summary>
    /// Every founding site's map (local.export_list): each site taken to its map cell (the middle of its region on a
    /// finer map), moved to water (ToWater), its map made (LocalMaker); then the sites with fresh water first, each group
    /// still best first, numbered from 1.
    /// </summary>
    public static List<(int Number, double Score, LocalMap Map)> SiteMaps(MadeWorld made, Sim.Game game, SiteRules rules,
                                                                           LocalRules local)
    {
        var world = game.World;
        int size = world.Size, k = Math.Max(1, size / game.Grid.Columns);
        var water = Values(world.Grid("water"), size);
        var lakes = Values(world.Grid("lakes"), size);
        // The streams: land cells whose flow reaches StreamFlow (the world's water knows its flow only while it is made).
        var flow = made.Water.Flow;
        var streams = new bool[size, size];
        if (flow != null)
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    streams[y, x] = water[y, x] == 0 && flow[y, x] >= rules.StreamFlow;
        var maps = new List<(double Score, LocalMap Map)>();
        foreach (var (score, hx, hy) in FoundingSites(game, rules))
        {
            var (cell, side, gap, what) = ToWater(water, lakes, made.Water.Flow, size, (hx * k + k / 2, hy * k + k / 2), rules);
            var map = LocalMaker.Make(world, cell.X, cell.Y, local, side, gap, streams);
            maps.Add((score, LocalMap.Made(map.Size, Tiles(map, true).Select(t => t!).ToArray(), Tiles(map, false), cell.X, cell.Y, map.Biome,
                                           map.FreshWater, what, map.MetresPerCell)));
        }
        return maps.Select((m, i) => (m, i)).OrderBy(p => p.m.Map.FreshWater ? 0 : 1).ThenBy(p => p.i)
                   .Select((p, n) => (n + 1, p.m.Score, p.m.Map)).ToList();
    }

    /// <summary>A world grid as [y, x] numbers.</summary>
    static int[,] Values(World.Grid grid, int size)
    {
        var values = new int[size, size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                values[y, x] = grid[x, y];
        return values;
    }

    /// <summary>A map's surfaces (or things), row by row.</summary>
    static string?[] Tiles(LocalMap map, bool surfaces) =>
        Enumerable.Range(0, map.Size * map.Size)
                  .Select(i => surfaces ? map.SurfaceAt(i % map.Size, i / map.Size) : map.ThingAt(i % map.Size, i / map.Size))
                  .ToArray();
}
