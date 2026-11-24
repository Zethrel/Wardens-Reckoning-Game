# Lesson 29c: squads

A squad is a name and a list of colonists. You make it in the Squads panel
(Alt+Q, or Squads on the bar). Squads are the library's Review 46,
decision C8. You decided these on 24 November 2026:

- A colonist is in one squad at most. Adding someone who is in another squad
  moves them over, and the panel says so ("Freya moved from Foragers to North
  watch.").
- A squad is only a roster. Being added, removed or deleted never changes
  anyone's command; only the squad's Command and Release buttons do.
- Select selects the squad's members on the map. A right click then moves
  those of them under command, as in step 29a.

## The engine: `src/Colony/Squads.cs`

```csharp
public sealed class Squad
{
    internal readonly SortedSet<long> members = new();
    public int Number { get; }
    public string Name { get; internal set; }
    public IReadOnlyList<ColonistId> Members => members.Select(m => new ColonistId(m)).ToList();
}
```

A `SortedSet` is a set that keeps its contents in order, like a Python `set`
you always read with `sorted(...)`. Members come out in the order of their
numbers, so the save writes them in the same order every time. The same
colony then always gives the same save text.

`internal` means "only inside the engine". The screen can read `Members`, but
only `Work`'s methods can change a squad, and each of them checks the change
first:

- `AddSquad`, `RenameSquad`: the name is trimmed, not empty, at most 32
  letters, and not another squad's name in any case (as with schedule
  templates).
- `AddToSquad` returns the squad the colonist came from, or `null`. The screen
  uses that to write "moved from Foragers".
- `CommandSquad` calls `TakeCommand` (step 29a) for each member not yet under
  command, and returns the refusals ("Bram is too hungry to take orders.").

## Saving

Save version 27 adds `"squads"`: for each squad its number, name and
members. Reading refuses anything the game itself would never write: a number
twice, a name with spaces round it or taken twice, a member who isn't a
colonist, or a colonist in two squads. It reads squads after the colonists,
because the members must exist first.

## The panel: `src/UI/ColonyScreen.Squads.cs`

It is another of the management panels, so it uses their helpers (`Head`,
`Words`, `Status`). Every button calls one of `Work`'s methods through `Try`:

```csharp
void Try(Func<string> change)
{
    try { Status(change()); }
    catch (ArgumentException e) { Status(e.Message, true); }
}
```

`Func<string>` is "a function that takes nothing and returns a string", like
a Python `lambda: ...`. If `Work` refuses, it throws an `ArgumentException`
with the reason in your words, and `Try` shows it in the warning colour
instead.

One more fix came with this step. Alt with a letter used to run the picked
tile's command for that letter as well. With a workshop picked, Alt+S both
opened Schedules and stopped its order (S). Keys with Alt now only open the
panels.

## Exercise

1. Change `SquadNameLength` in `Squads.cs` from 32 to 10, then try a long
   name. Which test fails, and why?
2. In `CommandSquad`, remove `.Where(id => workers[id.Value].CommandSince == null)`.
   Does anything change when everyone is already under command? (Hint: what
   does `TakeCommand` do for someone already under command?)

Run `dotnet test` after each change.
