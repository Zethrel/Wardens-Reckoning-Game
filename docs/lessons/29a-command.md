# Lesson 29a: command

Step 29a lets you take colonists under command. It is the design library's
Review 46, adopted on 17 November 2026 (Colonist Daily Life and Needs §14.4).
A colonist under command:

- drops their job and free time, and stands still until you send them
  somewhere;
- does nothing for themselves: no eating, drinking or sleeping, while their
  needs keep rising;
- leaves command by themselves when hunger, thirst or fatigue reaches the
  command limit (85 of 100: 15 % left), sees to it, and goes back to their
  schedule.

On the colony screen:

1. Select colonists. Click one, drag a box round several, or Shift-click to
   add one or take one out.
2. Press Command at the bottom left.
3. Right-click a tile to send them there.
4. Release them with the same button (it then says Release), or press
   Release all on the counter beside it.

## The engine: `src/Colony/Command.cs`

The colonist (`Worker`, in `Work.cs`) has three new fields:

```csharp
public long? CommandSince { get; internal set; }        // the tick, or null
public (double X, double Y)? CommandTo { get; internal set; }
public string? LeftCommand { get; internal set; }       // "hunger", or null
```

`long?` is "a whole number, or nothing". It is like Python's
`Optional[int]`, and `null` is Python's `None`. One field answers two
questions: whether they are under command (`CommandSince != null`), and since
when.

### Taking command

`TakeCommand` returns `null` when it worked, or the reason it didn't, in your
words. With several selected, the screen collects the refusals:

```csharp
var refused = selected.Where(w => w.CommandSince == null)
                      .Select(w => work.TakeCommand(w.Id))
                      .OfType<string>()
                      .ToList();
```

`OfType<string>()` keeps only the real strings, so the `null`s of those taken
drop out. In Python that would be
`[r for r in (take(w) for w in selected) if r is not None]`.

A job not yet carrying goods goes back to the others with its progress kept
(`Reopen`, as Stop already did). Goods in their arms stay there, with the job,
until they are released.

### One check instead of four

Before this step, the engine checked `w.Stopped` wherever a colonist decides
something: whether they may take a job, keep free time, go on with work, or be
asked to talk. A colonist under command must be left out in all those places
too. So the four checks became one small method:

```csharp
static bool Held(Worker w) => w.Stopped || w.CommandSince != null;
```

### Thinking under command

A colonist thinks every few seconds (`Live` in `Life.cs`). Under command, that
think is short (`Commanded`):

1. If a need is at the command limit, command ends. `LeftCommand` remembers
   which need it was, and the think goes on as usual, so they go and see to it.
2. Otherwise they walk on towards `CommandTo`, if they were sent somewhere.
   Once there, `CommandTo` goes back to null and they stand.

Needs grow on the whole minute (`Grow`). If one crosses the limit there, the
colonist is urged to think on the very next tick (`Urge`), so nobody waits
seconds past the limit.

### Sending several at once

`Send` gives each colonist their own tile: the tile you clicked for the first
by number, then the nearest free tiles round it, ring by ring:

```csharp
for (int r = 0; r <= SpreadTiles; r++)
    for (int ty = y - r; ty <= y + r; ty++)
        for (int tx = x - r; tx <= x + r; tx++)
            if (Math.Max(Math.Abs(tx - x), Math.Abs(ty - y)) == r ...)
                yield return (tx, ty);
```

`yield return` makes the method a generator, as in Python. Only tiles you can
walk to from the one clicked count, so nobody ends up inside a ring of walls
next to it. If nobody can reach it, the answer is "Can't reach that." and
nobody moves.

Someone who gets no tile stays as they are, and their tile must not be given
to anyone else. But who gets no tile is only known after the tiles are handed
out. So `Send` hands them out, keeps the tiles of those left over, and hands
them out again, until the same colonists are left over twice in a row. Each
round can only leave more colonists over, never fewer, so it always ends.

### Saving

The save file's version went from 24 to 25. Each colonist has
`"command": { "since": ..., "to": [x, y] }` (or `null`) and `"left_command"`.
Reading refuses what can't be right, for example a colonist both stopped and
under command, or a `since` later than now.

## The screen: `src/UI/ColonyScreen.Command.cs` and `ColonyView.cs`

- **Selection.** `chosen` is a list of colonist ids. The view draws four
  corner brackets round each of them (`DrawBrackets`). A left drag past six
  screen pixels becomes a box. When you let go, `Inspect.WorkersIn` returns
  whoever's feet are inside it. That method has no Godot in it, so it has a
  test of its own.
- **Right click.** The view tells a click from a camera drag by how far the
  mouse moved between press and release (`ClickSlack`, 6 pixels).
- **Clear marking.** Under command, a colonist's name sits on a brass plate
  with a pennant, and a pennant flies over their head. Their name takes two
  lines, so the names stacked above it never cover the pennant. The pennant is
  also drawn pixel by pixel into a 12 × 16 picture (`Pennant()`), the icon on
  their bar button and on the counter.

## Exercise

1. In `content/needs.json`, set `"command_limit"` to 70. Take a hungry
   colonist under command. They now leave command sooner.
2. In `Command.cs`, change `SpreadTiles` from 6 to 0. Select two colonists
   under command and send them to one tile. What does the bar say, and who
   stays put?
3. In `ColonyView.cs`, `DrawPennant` is called with `1` as the size. Try `1.5`
   and see the pennant at 32 and 64 pixels a tile.

After each change, run `dotnet test`. Which tests fail, and why?
