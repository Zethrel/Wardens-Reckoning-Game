// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;
using WardensReckoning.World;

namespace WardensReckoning.Colony;

/// <summary>
/// What a world cell holds, as the colony can tell it (step 51a, library Review 62 F5): what the export already knows
/// of each cell, said in words when a cell is picked for an expedition. Only what the colony has seen (Work.Seen) or
/// knows (the settlements it has found); with the whole world shown, everything. **Ore is never told**: it is an
/// underground discovery (Exploration and Discovery §9).
/// </summary>
public sealed partial class Work
{
    static readonly string[] Landforms = { "", "a canyon", "a gorge", "an inland cliff", "a mesa", "badlands" };
    static readonly string[] Coasts = { "", "a beach", "sea cliffs", "tidal flats", "a reef" };
    static readonly string[] Lakes = { "a lake", "a fresh lake", "a salt lake", "a mineral lake", "a dry salt flat" };

    /// <summary>
    /// What world cell `cell` holds, in a sentence ("A canyon, a river and a road."), for the picking description; "Not
    /// seen yet." for a cell the colony has not seen; null when there is nothing to tell, or no world.
    /// </summary>
    public string? CellHolds((int X, int Y) cell)
    {
        if (WorldMap is not ExportedWorld world || cell.X < 0 || cell.Y < 0 || cell.X >= world.Size || cell.Y >= world.Size)
            return null;
        if (!Seen(cell.X, cell.Y))
            return "Not seen yet.";
        int i = cell.Y * world.Size + cell.X;
        var things = new List<string>();
        string Kind(string grid, string[] words) =>
            world.Data["grids"]?[grid] != null && world.Grid(grid).Values[i] is int v && v > 0 && v < words.Length ? words[v] : "";
        things.Add(Kind("landforms", Landforms));
        int water = world.Grid("water").Values[i];
        if (water == 3)
            things.Add("a river");
        else if (water == 2)
            things.Add(world.Data["grids"]?["lakes"] != null && world.Grid("lakes").Values[i] is int lake && lake < Lakes.Length ? Lakes[lake] : "a lake");
        things.Add(Kind("coasts", Coasts));
        if (TerrainOf(world).Road[i])
            things.Add("a road");
        if (world.Data["volcanoes"] is JsonArray volcanoes)
            foreach (var v in volcanoes)
                if (v is JsonObject o && (int?)o["x"] == cell.X && (int?)o["y"] == cell.Y)
                    things.Add(((bool?)o["active"] == true ? "an active " : "a sleeping ") + ((string?)o["kind"] ?? "volcano").Replace('_', ' '));
        // Settlements: only those the colony knows, as they stand this year.
        int year = colony.World is WardensReckoning.Sim.Game game ? game.Year : world.Years;
        for (int t = 0; t < world.Towns.Count; t++)
            if (world.Towns[t].X == cell.X && world.Towns[t].Y == cell.Y && colony.Knowledge.KnowsTown(t)
                && world.Town(t, year) is TownState state)
                things.Add(state.Ruined ? "the ruins of " + world.Towns[t].Name
                                        : world.Towns[t].Name + ", " + WorldFacts.SizeWord(world.SizeOf(state.People)));
        things.RemoveAll(s => s == "");
        if (things.Count == 0)
            return null;
        string said = things.Count == 1 ? things[0] : string.Join(", ", things.Take(things.Count - 1)) + " and " + things[^1];
        return char.ToUpperInvariant(said[0]) + said[1..] + ".";
    }
}
