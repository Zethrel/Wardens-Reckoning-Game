// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// What the colony knows of the world beyond it (step 38, library Review 52, adopted 3 Dec 2026). Unless the game was
/// started with "Show the whole world" (`Whole`, K3), the founders know only the land and a few rumours: no faction,
/// no town. What is discovered later (by scouts, traders, envoys or maps: later steps, each its own review) is added
/// to `Factions` and `Towns`, by their numbers in the world, and shown from then on. Saved with the colony.
///
/// Since step 48 (library Review 59) the player may turn the whole world on and off at any time in the settings:
/// `Whole` changes, and what was discovered stays known either way.
/// </summary>
public sealed class WorldKnowledge
{
    /// <summary>Whether everything is shown, as before Review 52 (on and off in the settings, Review 59).</summary>
    public bool Whole { get; set; }

    /// <summary>The factions the colony knows of, by number. Empty at the start: nothing discovers anything yet.</summary>
    public SortedSet<int> Factions { get; } = new();

    /// <summary>The towns the colony knows of, by number.</summary>
    public SortedSet<int> Towns { get; } = new();

    public WorldKnowledge(bool whole = false) => Whole = whole;

    /// <summary>Whether faction `faction` is to be shown: always with the whole world, else once known.</summary>
    public bool Knows(int faction) => Whole || Factions.Contains(faction);

    /// <summary>Whether town `town` is to be shown.</summary>
    public bool KnowsTown(int town) => Whole || Towns.Contains(town);
}
