# Lesson 39: faster speeds

From library Review 53 (adopted 4 December 2026): two more speeds, ×10 and ×20, for waiting out a season. A
"skip until something happens" control comes later, with alerts.

## The speeds: `src/Colony/Speed.cs`

```csharp
public enum Speed
{
    Paused = 0,
    X1 = 1, X2 = 2, X3 = 3, X5 = 5,
    X10 = 10,
    X20 = 20,
}
```

An `enum` is a set of named whole numbers, like Python's `enum.IntEnum`. Each speed's number is what it multiplies:
at ×1 a real second runs 24 ticks (24 game seconds), so at ×20 it runs 480. A day lasts 60 real minutes at ×1 and 3
at ×20.

`Pacer.Speeds` lists them in order for the bar's buttons and the keys 1 to 6:

```csharp
public static readonly Speed[] Speeds = { Speed.X1, Speed.X2, Speed.X3, Speed.X5, Speed.X10, Speed.X20 };
```

## The bound: `MostTicksAFrame`

```csharp
public const int MostTicksAFrame = 480;
```

A frame never runs more than a real second at ×20. If the computer stalls (or can't keep up), the ticks it could
not run are dropped, not saved up: the game runs slower rather than freezing to catch up. No tick is skipped inside
the colony; there are just fewer of them per real second.

## How fast it really ran: `Reached` and `Behind`

```csharp
measuredSeconds += seconds;
measuredTicks += whole;
if (measuredSeconds >= 1)
{
    Reached = measuredTicks / (measuredSeconds * Calendar.TicksPerRealSecond);
    measuredSeconds = 0;
    measuredTicks = 0;
}
```

Each frame adds its real time and the ticks it ran. Once a real second has gone by, the ticks over the time, divided
by 24, is the speed reached: 20 when ×20 kept up, 13 when only 13 times the normal speed was managed. Changing the
speed or pausing starts the measure again, so an old speed's figure is never shown for a new one.

```csharp
public bool Behind => Speed != Speed.Paused && Reached > 0 && Reached < (int)Speed * 0.9;
```

`Behind` is true under nine tenths of the chosen speed. `(int)Speed` turns the enum into its number.

**Why the speed can't change what happens:** the simulation only ever sees ticks. At ×20 it runs the same ticks as
at ×1, only more of them each real second. `tests/SpeedTests.cs` runs one colony at different speeds and frame
rates and compares them.

## On screen: `ColonyScreen.ShowReached`

Four times a second, the chosen speed's button says what was reached when the game is behind: `20x (13x)`, with a
line in its tooltip. When it keeps up, it says `20x` as before.

## Measuring it: `-- --speed-bench`

`src/UI/ColonyScreen.SpeedBench.cs` plays the colony at ×5, ×10 and ×20, at the camp and in the densest forest view,
for 10 measured real seconds each, and writes a table to `bench-speed.md`:

| Where | Px a tile | Asked | Reached | Of asked | Frame ms | Slowest frame ms | Frames a second |

## Exercise

1. Set `MostTicksAFrame` to 24 (a real second at ×1) and run `dotnet test`. Which tests fail, and what would happen
   in the game at ×20 on a computer drawing 60 frames a second? Work it out: how many ticks does a frame ask for
   at ×20 and 60 frames a second? Put it back to 480.
2. Change `0.9` in `Behind` to `0.99`. When would the button now show `(19x)`? Is that useful or noise? Put it back.
3. Add a speed `X40 = 40` and put it in `Speeds`. Which test fails, and what else would have to change for it to
   be allowed (hint: the library)? Take it out again.

Run `dotnet test` after each change.
