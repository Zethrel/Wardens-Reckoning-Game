# Lesson 32: the founders' quern, the build panel's sections, progress

Three small things from library Review 49, adopted on 3 December 2026:
1. The founders bring a hand quern, so flour can be ground from the first day.
2. The build panel is split into sections.
3. You can see how far along a piece of work is.

## The quern: `content/founding.json`

```json
"workplaces": [ "sawhorse", "quern" ],
```

That one line is the whole change. `Founding.Found` already set up every workplace in this list. Each one goes on
the open tile nearest two steps east of the carts, so the quern stands next to the sawhorse.

Before this, the quern existed only in the tests: the build panel has no workplaces, so a real colony never had
one. Building workplaces comes later, with quarrying, because a quern's millstones should cost stone.

## Progress: `Work.Progress` in `src/Colony/Build.cs`

A job that is being worked counts down `job.Left`: the standard seconds of work still to do. So the share done is:

```csharp
static double Share(int left, int minutes) =>
    Math.Clamp(1 - left / (double)Math.Max(1, minutes * Calendar.TicksPerMinute), 0, 1);
```

- `minutes * Calendar.TicksPerMinute` is all the work it takes, in seconds.
- `left / all` is the share still to do, so `1 -` that is the share done.
- `(double)` makes the division a decimal one. Without it, C# divides two whole numbers as whole numbers, like `//`
  in Python, and you would always get 0 or 1.
- `Math.Clamp(x, 0, 1)` keeps the answer between 0 and 1.
- `Math.Max(1, …)` keeps a zero-minute job from dividing by zero.

There are two `Progress` methods with the same name. C# chooses between them by the type of what you pass in. This
is called *overloading*.
- `Progress(BuildingId id)` covers a building, a taking down or a felling. It returns `(Share, Worked)`, a *tuple*:
  two values in one, like a Python tuple.
- `Progress(Site site)` covers a workplace's batch. It returns `(Share, Worked)?`. The `?` means it may be `null`
  (no job there has begun), like `None` in Python.

`Worked` is true only while someone is working it right now. The map uses that: the bar shows only while the work
goes on. A paused building keeps its `job.Left`, so its share stays where it was. That is what "it keeps its
progress" meant all along.

## Where you see it

- **The inspector** (`src/Colony/Inspect.cs`): "Progress: 40% done" under a project, or "Progress: 40% of the batch
  done" at a workplace. `Inspect.Percent` rounds down, so a job shows 100% only when it is done.
- **The map** (`ColonyView.DrawProgress`): a brass bar in a dark frame, 32 by 5 screen pixels, just under the thing
  being worked, so it never crosses the worker standing at it. It is drawn in the last pass, over the trees' leaves,
  so a felling's bar shows too. To keep the same size at every zoom, the size is
  divided by `pixels` (screen pixels a tile):

```csharp
var size = new Vector2(32, 5) / pixels;
```

## The build panel's sections: `ColonyScreen.Build.cs`

Each tool now says which section it belongs to:

```csharp
sealed record Tool(string What, string Name, Shape Shape, string Section = "Build");
```

`= "Build"` is a *default value*: the pieces and templates don't name a section, so they get "Build". The zones and
orders name theirs. While the panel is filled, a heading label is added wherever the section changes. A label takes
no keyboard focus, so the arrow keys still go through the buttons as one list.

## Exercise

1. In `content/founding.json`, take `"quern"` out of `"workplaces"`. Run `dotnet test`. Which test notices, and
   what does it say? Put it back afterwards.
2. In `ColonyView.DrawProgress`, make the bar 48 pixels wide. How much of it changes at the far zoom, and how much
   close in?
3. Change `Inspect.Percent` to round to the nearest whole percent instead of rounding down (`Math.Round`). Which
   test fails, and why might rounding down be the better choice for a progress line?

Run `dotnet test` after each change.
