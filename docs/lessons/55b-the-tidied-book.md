# Lesson 55b: the tidied book

The world's book had runs of lines that said the same thing of one people after another, in the same year:

```
300  The Rimomen are angered that the Hearthfall Commons dig where the dead lie
300  The Moka are angered that the Hearthfall Commons dig where the dead lie
300  The Lori are angered that the Hearthfall Commons dig where the dead lie
...
```

Library Review 63a decided to show such a run as one line, where the book is shown, and to leave the world's events as
they are (the generator and the game's own history rules keep writing one event for each people, so the tests that
compare the two stay as they are).

## How the lines are matched (`Book.Merge`, `src/World/Book.cs`)

Each entry knows the factions it concerns. `Rest` finds which of them the line is about: the faction whose name the
text begins with ("the Rimomen ..."), and what it says of it ("are angered that the Hearthfall Commons dig where the
dead lie"). Entries with the same year, the same kind (`What`) and the same "what it says" belong together. The key of
the dictionary that collects them is a tuple of all three:

```csharp
var key = (entry.Year, entry.What, rest);
```

A tuple compares by its parts, so two keys are equal when all three parts are, as a Python tuple used as a `dict` key.

A group of one stays as it was. A group of more becomes one entry, in the place of its first, about all their factions,
naming up to three ("the Rimomen, the Moka and the Lori") or the first two and how many others ("the Rimomen, the
Moka and 10 others"). The chronicle's own sentences (`Told`) are never merged.

`Rest` returns a tuple too, `(string Name, string Said)?`, or `null` when the line cannot be merged. `is not var (_, rest)`
in `Merge` both checks that it is not null and takes its second part: the `_` means "the first part, which we do not
need here".

## Exercise

1. In `Book.Merge`, change `names.Count <= 3` to `names.Count <= 1`.
2. Run the tests: `dotnet test`. A test fails: in the test world, two or three peoples are angered at once, and the
   test expects all their names. Read its message.
3. Build and run the game, open a world from the main menu, untick "Only the chronicle", and look at year 300: lines of
   two or more peoples now read "the A, the B and N others". Put it back to `3`.
