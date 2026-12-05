# Lesson 43b: arriving at a chosen moment (a test switch)

A world year runs at the colony's new year (lesson 42), but a new year is hours away at any speed. To see one, the
founders can arrive at another moment of their first year:

```
-- --world <world> --found 1 --arrive 12,28,23,50
```

`--arrive <month>,<day>,<hour>,<minute>`: here the 28th of Hearthren (month 12) at 23:50, ten game minutes before the
new year. Nothing is skipped: the colony is simply founded then, and every tick after it runs as usual.

## How it's read: `Main.cs`

```csharp
arrival = arguments[arrive + 1].Split(',').Select(int.Parse).ToArray() is [var month, var day, var hour, var minute]
    ? new Moment(Calendar.TickOf(1, month, day, hour, minute))
    : throw new FormatException("four numbers are needed");
```

- `Split(',')` cuts "12,28,23,50" into four strings; `Select(int.Parse)` turns each into a number, like Python's
  `[int(p) for p in text.split(",")]`.
- `is [var month, var day, var hour, var minute]` is a *list pattern*: it matches only an array of exactly four,
  and names them. Python's `match parts: case [month, day, hour, minute]:` works the same way.
- `Calendar.TickOf` refuses an impossible date (month 13, day 29). The `catch` around it prints why and ignores the
  switch, so the game founds the colony at its usual 08:00 instead of crashing.

`FoundColony` takes it as `Moment? arrival = null`: when it's null, `arrival ?? Founding.Start(season)` uses the
season's first morning, as before. `??` means "this, or if it's null, that".

## Careful with --run

On the world map, `--run <n>` runs *years*; on a colony it runs *minutes*. Given once, both read it: the world first
runs n years, and then the colony runs n minutes. So check a new year by playing, not with `--run`.

## Exercise

Found with `--arrive 12,28,23,59` and play at 1x: the year changes 60 game seconds later, which is 2.5 real seconds.
Then try `--arrive 2,30,8,0`. What does the console say, and when do the founders arrive?
