# Lesson 55: the colony's book

Library Review 63 (G2, G3) turned the book into the colony's own record. In a game it now has tabs:

- **Rumours:** what the founders heard, as before.
- **Journal:** every entry of the expeditions' journal, the newest first, each with its date, and a filter to read one
  expedition's alone. "Read the journal" in the Expeditions panel opens it.
- **Places and peoples:** the settlements and ruins the colony has found, and the peoples it has met, each with when
  and by which expedition.
- **World history:** the world's whole book, as on the world viewer, only when "Show the whole world" is on.

## Remembering when (`src/Colony/WorldKnowledge.cs`)

The colony already kept *which* towns and factions it knows (two `SortedSet<int>`). To say *when* and *by whom*, it now
also keeps two dictionaries:

```csharp
public SortedDictionary<int, (long Tick, CaravanId? By)> Found { get; } = new();
```

The value is a **tuple** of two things: the tick it was found and the expedition that found it (`CaravanId?`: the `?`
means it may be `null`, for a town known some other way). `FindTown` adds to both the set and the dictionary, and says
whether the town was new:

```csharp
public bool FindTown(int town, long tick, CaravanId? by)
{
    if (!Towns.Add(town))
        return false;
    Found[town] = (tick, by);
    return true;
}
```

`SortedSet.Add` returns false when the number is there already, so a town seen a second time keeps its first finding.
The party's sight (`Travel.Sight`) calls it. The save keeps both (version 43).

## Making the lines (`src/Colony/ColonyBook.cs`)

The book's lines are made in plain .NET, so the tests can read them. `Journal` reads the journal backwards (the
newest first) with LINQ:

```csharp
colony.Work.Journal
    .Where(e => only == null || e.Of == only)
    .Reverse()
    .Select(e => new JournalLine(colony.Shown(new Moment(e.Tick)), e.Expedition, e.Text, e.Of))
    .ToList();
```

`Where` keeps the entries that match (all of them when `only` is null), `Reverse` turns the list round, and `Select`
turns each entry into a line for the book, the way a Python list comprehension does all three at once.

`Places` sorts the towns found by when they were found, the newest first (`OrderByDescending`), and writes what each
is in the year shown: its size or "ruins", whose it is if the colony knows that people, where it is, and when and by
whom it was found.

## The tabs (`src/UI/BookPanel.cs`)

The book is still one panel. In a game it is given a `ColonyPages` record (the colony, the founders' rumours, and
whether the whole world is shown). Each tab is a button; `ShowTab` shows one tab's controls and hides the others'.
`SetPressedNoSignal` marks the button pressed without "pressing" it again, which would call `ShowTab` once more.

## Exercise

1. In `src/Colony/ColonyBook.cs`, find `.OrderByDescending(t => colony.Knowledge.Found` in `Places` and change
   `OrderByDescending` to `OrderBy`.
2. Run the tests: `dotnet test`. They still pass (the test finds one town).
3. Build and run the game, send a party past a few settlements, and open the book on the world map (B), at Places
   and peoples: the oldest found now comes first. Put it back.
