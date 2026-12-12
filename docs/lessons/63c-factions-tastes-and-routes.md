# Lesson 63c: factions, tastes and routes

The last part of step 63 turns the peoples into powers:

| New in src/Maker | The generator's | What it gives |
|---|---|---|
| `Factions.ChooseFirst` | `factions.choose_first_factions` | which factions start, and at which homeland |
| `Factions.PlaceDeposits` | `factions.place_deposits` | the metal deposits in high land |
| `Tastes.cs` | `tastes.py` | each people's own site score and food, and its extra settlements at the start |
| `Factions.Build` | `factions.build_factions` | traits shaped by the land, metal, borders, opinions; the factions still waiting |
| `Routes.cs` | `trade.travel_costs`, `trade.build_routes` | the route network between neighbouring settlements |

The values are in `factions.json` (every faction, the paths and what each thinks of the others, metal, the words
for opinions) and two new tables in `settlements.json` (`people_sites`, `people_food`). Each year's markets and trade
already run in the game's history (`src/Sim/Trade.cs`); step 64 joins the maker to it.

## Dictionaries keep their order

Several tables are read into a `Dictionary`, a collection of keys and values. A people's site weights, for example:

```json
"human": {"weights": {"fresh_water": 2, "food": 3, "away_from_others": 1}, "extra": 10}
```

The weighted parts are added in that order (lesson 62: the order of additions can change the last digit), so the
reader keeps them as a list of pairs, `IReadOnlyList<(string Part, double Weight)>`, which can never lose its order.

## A shuffle

`ChooseFirst` puts the factions not always first in a random order. A *shuffle* goes from the last place to the
first, and swaps each with a place picked by the dice from those not yet fixed:

```csharp
for (int i = rest.Count - 1; i > 0; i--)
{
    int j = dice.Int(0, i);
    (rest[i], rest[j]) = (rest[j], rest[i]);
}
```

`(a, b) = (b, a)` swaps two values in one line. Every order is equally likely.

## Opinions

What a faction thinks of another is the sum of five parts, kept between -1 and 1: what its path thinks of theirs, metal
(short of it, a planner hopes to trade and a greedy faction covets), borders (a bold or a timid faction is uneasy
beside a neighbour), belief and race (both nothing yet at the start: the history gives them). Opinions go one way: the
Hearthfall Commons can distrust a neighbour that likes them.

## Routes

`Routes.Build` runs Dijkstra's algorithm from every settlement at once (lesson 63a), and keeps, for every cell, which
cell its cheapest way came from. Where the areas of two settlements meet, the cheapest crossing is their route; its
cells are traced back from the crossing to each settlement, one step at a time.

## The tests

The first factions' order and the deposits' sizes are dice, so the land worlds' test gives the port the generator's
(in `meta.json`), and everything after is compared exactly: the extra settlements and their people, who holds every
cell, each faction's traits, land, people, metal, borders and opinions, the deposits' holders, the factions waiting,
and every route, cell by cell. `MakerFactionsTests` checks what the game's own dice choose by its rules.

## Exercise

1. Open `content/world/factions.json` and find `"land_influences"`. The first rule, `["coast", "planning", 0.1]`,
   makes coastal factions plan ahead a little more. Change `0.1` to `0.5`.
2. In PowerShell, in `D:\Zethrel-Github-Projects\Wardens-Reckoning-game`, run
   `dotnet test --filter "MakerLandTests|MakerFactionsTests"`.
3. `Every_stage_gives_what_the_generator_gives` fails for both worlds: the factions' planning differs from the
   generator's, and with it their opinions (a planner hopes to trade). `The_factions_file_holds_the_generators_first_values`
   fails too. The routes still match: they do not depend on anyone's traits.
4. Put `0.1` back.

Which faction's opinions changed the most, and why? (Look at `MetalPart`: planning only counts for a faction short of
metal.)
