# Lesson 29b: directed work

Select one colonist and right-click a building under way, a tree marked for
felling or a workshop with an order. They go and do it next, ahead of
everyone else and at any hour. It works under command too: they do the job
and then stand where they finished, still under command.

It is refused, with the reason on the bar, when:

- there is no work there yet: "Nothing to do there yet.";
- they may not do that kind of work in the Work panel;
- they can't reach it;
- they are stopped or collapsed;
- they are carrying goods for another job;
- hunger, thirst or fatigue is at the command limit (85).

This is the library's Review 46, decisions C7, Q1 and Q2.

## The engine: `Direct` and `JobsAt` in `src/Colony/Command.cs`

`JobsAt(x, y)` lists the jobs on a tile:

```csharp
jobs.Values.Where(j => !InHand(j) && j.Kind switch
{
    JobKind.Build => Covers(projects[j.Site!.Value.Value], x, y),
    JobKind.Craft => Ground.TileOf(sites[...].X, sites[...].Y) == (x, y),
    _ => false,
})
```

A `switch` used as an expression (`j.Kind switch { ... }`) picks a value by
case, like Python's `match` written as one expression. `_` is "anything
else".

`Direct` checks the refusals in turn, then hands the job over:

```csharp
var job = open.FirstOrDefault(j => j.Id == w.Job)
          ?? open.FirstOrDefault(j => j.Worker == null)
          ?? open[0];
```

`??` means "if the left side is null, use the right". So it takes their own
job if it is here, otherwise one nobody has, otherwise the first. Whoever had
the job loses it through `Reopen`, which keeps its progress, and chooses
again at their next think.

The colonist gets one new field, `Directed` (`true` or `false`, and saved,
so the save version is now 26). While it is true, `Live` gives them a short
think instead of the usual one (`GetsOnWithDirected`): get on with the job,
nothing for yourself, unless a need has reached 85. `Finish`, `Reopen` and
cancelling set it back to `false`. So a job done, put down or cancelled is
never "directed" any more.

Command and directed work meet in one line:

```csharp
static bool Held(Worker w) => w.Stopped || w.CommandSince != null && !w.Directed;
```

`&&` binds tighter than `||`, as `and` binds tighter than `or` in Python. A
colonist under command is held, unless they are on a job you gave them.

## The screen

`OnRightClick` in `ColonyScreen.Command.cs` first asks: is exactly one
colonist selected, and is there work on this tile? Then it is directed work.
Otherwise it is a move for those under command, as in step 29a.

## Exercise

1. In `Direct`, the refusal for a need uses `AtCommandLimit`. Change
   `"command_limit"` in `content/needs.json` to 60, make a colonist a little
   hungry, and try to send them to work.
2. In `JobsAt`, add `JobKind.Haul => false` above `_ => false` and build. It
   compiles and changes nothing. Why? (Hint: what does `_` already catch?)

Run `dotnet test` after each change.
