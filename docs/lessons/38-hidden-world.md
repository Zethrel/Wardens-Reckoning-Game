# Lesson 38: what the founders know

From library Review 52 (adopted 3 December 2026): the world is made as before, from the same two seeds, but a new
game no longer shows its peoples. The founders see the land and the founding sites, and hear a few rumours. Who lives
where is for later steps to discover. "Show the whole world" in the main menu brings everything back.

## The rumours: `src/World/Rumours.cs`

```csharp
public sealed record Rumour(string Kind, int Index, string Text);
```

A `record` is a small class that holds values and compares by them, like a Python `@dataclass(frozen=True)`. Each
rumour knows what it is about (`"faction"`, `"ruin"` or `"threat"` and its number in the world), so a later step
can tell when it has been discovered.

`Rumours.Of(world)` gathers every candidate in the world's last year:

- every faction alive, by its race and where its capital stands: *"Travellers speak of a great realm of dwarves in
  the north-east."*;
- every town in ruins that no one holds, by the race of those who built it;
- every threat risen and not yet ended.

```csharp
string size = people >= GreatRealm ? "a great realm" : people >= Realm ? "a realm" : "scattered villages";
```

`a ? b : c ? d : e` reads left to right, as Python's `b if a else (d if c else e)`.

Then it picks two to four of them by a hash of the history seed, a people first. The same world always gives the
same rumours. A rumour never says a distance, a border, a town's or a faction's name, or a site: the tests check
that no name and no number is in one.

### Directions: `Where`

```csharp
double angle = Math.Atan2(-dy, dx);
int eighth = (int)Math.Round(angle / (Math.PI / 4));
```

`Math.Atan2` gives the angle of a point seen from the middle of the world, from -π to π (`math.atan2` in Python).
Dividing by a quarter of π and rounding gives which eighth of a turn it is in: east, north-east, north and on. The
map's y grows southwards, so `-dy` turns it the way a compass reads. Near the middle it's "in the heart of the
land".

## Hidden on screen: `MapScreen`, `MapView`, `BookPanel`

- `MapView.Hidden`: no borders, no towns, and clicking where a town would be does nothing. The terrain and the
  founding sites stay.
- `MapScreen` without the whole world: the year bar, Play and Next year are hidden, the factions' list too, and the
  Book button becomes **Rumours**. The founding offer lists the rumours.
- `BookPanel` given `rumours`: the book holds only those, marked as rumours.

## Kept with the game

- `Game.WholeWorld` (a regional game, `SaveFile`): saved as `"whole_world"`. A save from before has none and reads
  as `true`, since it was played with everything shown.
- `Colony.Knowledge` (`src/Colony/WorldKnowledge.cs`): `Whole`, and the `Factions` and `Towns` the colony knows,
  empty at the start. The colony save is now version 33.

```csharp
public bool Knows(int faction) => Whole || Factions.Contains(faction);
```

`||` is Python's `or`.

## Exercise

1. Change `Rumours.Fewest` and `Most` to 4 and 6. Open world 7: how many rumours now? Which test fails? Put them back.
2. Lower `GreatRealm` to 5000. Which of world 7's rumours change? Why does the order of the rumours not change?
3. In `Rumours.Of`, take out the line that adds the first faction rumour before the rest
   (`if (ordered.FirstOrDefault(...) is Rumour first)`). Which test fails, and why might a world then start with
   only threats?

Run `dotnet test` after each change.
