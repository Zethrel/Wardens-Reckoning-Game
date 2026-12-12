# Lesson 64c: an empty world fills again

The library's Review 65 K12 says a world keeps at least some people alive. One of the seven reference worlds (seed 7)
emptied between years 150 and 200; now it does not. The third part of step 64 adds two things to every year of a world
the game made:

| New | What it does |
|---|---|
| `src/Sim/EmptyWorld.cs` | newcomers to an emptying world, and the floor |
| `content/world/empty_world.json` | their first values |
| `content/world/chronicle.json` | two new kinds of entry, `newcomers_came` and `held_on`, with their sentences |

## Newcomers

`EmptyWorld.Newcomers` runs after the year's migrations. It asks three things:

1. **Is the world emptying?** `Emptiness` compares the people alive now with a share (`empty_share`, a quarter) of the
   people at the start. At or above that line it is 0; with no one left it is 1.
2. **Has a band come lately?** No, if the book holds a `newcomers_came` entry fewer than `quiet_years` ago.
3. **Do the dice say yes?** The chance is `most_chance x emptiness`, so it grows as the world empties.

Then a band settles the best ruin (by the site score the migrations use) and the ruins nearest to it, `1 + emptiness x
most_towns` of them, the extra ones rounded down. So `most_towns` counts the ruins *beyond the first*: with 3, a band
settles up to three more, four in all, and four only when no one at all is left (half empty gives 1 + 1 = 2). Fewer
come if fewer ruins lie within `reach`. They are a new faction of a people the world has known. If a faction of that people is still
waiting to start, it rises, as in a split; otherwise a faction like its kin, with a name of its own. The book says
whether they came **by sea** (the ruin is near the coast) or **over the border**.

## The floor

The floor is the last safety net, for a world that empties faster than newcomers can come:

- `Spared`: in the town loop, a town about to fall into ruin is spared if the world would then hold fewer people than
  `floor`.
- `Floor`: at the year's end, if the world is below the floor and lost people this year, the towns that stood all year
  get their losses back, largest first, until the world is at the floor again. The book says they **held on**.

## Optional settings: `is not { } rules`

A world the generator made has no `empty_world.json`, so `GameSettings.EmptyWorld` is `null`. Every part starts with:

```csharp
if (game.Settings.EmptyWorld is not { } rules)
    return null;
```

`is { } rules` means "is not null, and call it `rules`"; `is not` turns it round. So a generator's world plays out
exactly as the generator's, and the tests that compare the two still pass. `{ Floor: > 0 }` goes further: "not null,
and its `Floor` is above 0". That is how `floor: 0` turns the floor off.

## The tests

`EmptyWorldTests` makes a small world at year 0 with changed rules (a copy of `content/world`), empties it by hand,
and checks: no newcomers to a full world; the band settles the best ruin and `1 + emptiness x 3` ruins; fewer when the
world is less empty; none within the quiet years; about half the years with a band when `most_chance` is 0.5; a town
is spared and gets its losses back below the floor, and never more than it lost; the sentences fill. The last test
runs seed 7 for 300 years and checks someone lives in it every year.

## Exercise

1. In `content/world/empty_world.json`, change `"quiet_years": 10` to `0`.
2. In PowerShell, in `D:\Zethrel-Github-Projects\Wardens-Reckoning-game`, run
   `dotnet test --filter EmptyWorldTests`. They still pass: the quiet-years test sets its own value.
3. Change `"empty_share": 0.25` to `0.0`. `The_reference_world_that_died_out_lives_on` now fails: with the line at 0,
   no newcomers ever come, and only the floor keeps the world alive (the test asks for newcomers too).
4. Put both values back.
