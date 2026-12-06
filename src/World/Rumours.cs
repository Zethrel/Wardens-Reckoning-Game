// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Text.Json.Nodes;

namespace WardensReckoning.World;

/// <summary>
/// Words for rumours (step 38; since step 44a, library Review 58, the rumours themselves are the founders', in the
/// colony's Founders): where a place lies on the world as a whole, a people in the plural, and the size of a realm.
/// </summary>
public static class Rumours
{
    /// <summary>A faction with at least this many people is "a great realm", with at least `Realm` "a realm", else
    /// "scattered villages".</summary>
    public const int GreatRealm = 20_000, Realm = 2_000;

    /// <summary>Where (x, y) lies on the world as a whole, seen from its middle: "in the north-east", or "in the
    /// heart of the land" near the middle.</summary>
    public static string Where(ExportedWorld world, int x, int y) => Where(world.Size, x, y);

    /// <summary>The same for a world `size` cells wide.</summary>
    public static string Where(int size, int x, int y)
    {
        double dx = x + 0.5 - size / 2.0, dy = y + 0.5 - size / 2.0;     // y grows southwards
        if (Math.Sqrt(dx * dx + dy * dy) < size / 8.0)
            return "in the heart of the land";
        // The angle from east, counted towards the north, in eighths of a turn.
        double angle = Math.Atan2(-dy, dx);
        int eighth = (int)Math.Round(angle / (Math.PI / 4));
        string[] names = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
        return "in the " + names[((eighth % 8) + 8) % 8];
    }

    /// <summary>A race's people, said in the plural: "dwarves", "wood elves"; "strangers" if unknown.</summary>
    public static string Peoples(string? race) => race switch
    {
        null or "" => "strangers",
        "elf" => "elves",
        "dwarf" => "dwarves",
        "elf_wood" => "wood elves",
        "dwarf_deep" => "deep dwarves",
        "dwarf_pirate" => "dwarf pirates",
        "human_nomad" => "human nomads",
        "human_bandit" => "human bandits",
        "orc_raider" => "orc raiders",
        "merfolk" or "lizardfolk" => race,
        "harpy" => "harpies",
        _ => race.Replace('_', ' ') + "s",
    };
}
