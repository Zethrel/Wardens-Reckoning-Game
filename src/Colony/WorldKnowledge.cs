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

    /// <summary>When each town was found, and by which expedition (null: not by one), for the book's Places and peoples
    /// (step 55, library Review 63 G2). Every town here is also in `Towns`.</summary>
    public SortedDictionary<int, (long Tick, CaravanId? By)> Found { get; } = new();

    /// <summary>When each faction was met, and by which expedition, as `Found` for towns. Every faction here is also in
    /// `Factions`.</summary>
    public SortedDictionary<int, (long Tick, CaravanId? By)> Met { get; } = new();

    /// <summary>The world cells the colony has seen (step 51a, library Review 62 F5), by number (y × width + x): those a
    /// party passed within sight of. What a cell holds is told only once it is seen, unless the whole world is shown;
    /// the cells round the colony itself count as seen without being listed (Work.Seen).</summary>
    public SortedSet<int> Seen { get; } = new();

    public WorldKnowledge(bool whole = false) => Whole = whole;

    /// <summary>The colony learns of town `town` at `tick` (by expedition `by`): true if it did not know it.</summary>
    public bool FindTown(int town, long tick, CaravanId? by)
    {
        if (!Towns.Add(town))
            return false;
        Found[town] = (tick, by);
        return true;
    }

    /// <summary>The colony meets faction `faction` at `tick` (by expedition `by`): true if it did not know it.</summary>
    public bool Meet(int faction, long tick, CaravanId? by)
    {
        if (!Factions.Add(faction))
            return false;
        Met[faction] = (tick, by);
        return true;
    }

    /// <summary>Whether faction `faction` is to be shown: always with the whole world, else once known.</summary>
    public bool Knows(int faction) => Whole || Factions.Contains(faction);

    /// <summary>Whether town `town` is to be shown.</summary>
    public bool KnowsTown(int town) => Whole || Towns.Contains(town);
}
