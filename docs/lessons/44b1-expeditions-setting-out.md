# Lesson 44b1: expeditions, setting out

Step 44b1 is the first part of expeditions (library Review 60, adopted 6 December 2026): from planning a party to
watching it walk off the edge of the map. The trip on the world map comes in 44b2, the way home in 44b3.

## The meeting place (`src/Colony/Expeditions.cs`)

A meeting place is a zone, as a gathering place is (lesson 25d): a record with a number, a name and an area.

```csharp
public sealed record MeetingPlace(BuildingId Id, string Name, Area Area);
```

`Work` keeps them in a `SortedDictionary<long, MeetingPlace>`, sorted by number, so they always come out in the same
order. That matters here: the same save and the same orders must always play out the same, and a plain `Dictionary`
doesn't promise any order.

## An expedition, stage by stage

An `Expedition` holds who goes, where on the world map, what they take, and where it is now, its **stage**:

```csharp
public enum ExpeditionStage { Packing, Gathering, Leaving, Away, Back }
```

An `enum` is a list of named values; an expedition is always at exactly one of them. Each whole minute
`MoveExpeditionsOn` looks at every expedition and moves it on if it can (`Pack`, a `switch` on the stage):

- **Packing:** `Bring` (the same method that brings materials to a building) asks for hauls from the stores to the
  expedition's packs at the meeting place. Whoever is free carries them, members too. When it's all there: Gathering.
- **Gathering:** the members drop what they're doing and walk to the meeting place (`Departing`, called from each
  colonist's think in `Life.cs`). When all are there, `Shoulder` shares the packs out and they're Leaving.
- **Leaving:** they walk to `EdgeTile`, the tile on the edge facing where they head. When all are there, `Depart` takes
  each out of the colony's work, and the expedition is Away.

### Which edge?

```csharp
int dx = destination.X - sx, dy = destination.Y - sy;
return Math.Abs(dx) >= Math.Abs(dy) ? (dx > 0 ? "east" : "west") : (dy > 0 ? "south" : "north");
```

`sx, sy` is the colony's cell on the world map. Whichever step is bigger, across or down, decides the side. On the
world map `y` grows downwards, so a bigger `y` is south.

### Sharing the packs

`Shoulder` hands the goods out one unit at a time, always to whoever carries least by weight so far. Nobody gets more
than `expedition_carry_kg` (35 kg, in `content/colony.json`). Planning already refused a load the party can't carry.

## Away from the colony

A colonist away is moved out of `workers` into a dictionary of their own, `away`. Nothing in the colony looks there:
they don't think, walk or eat. Their whole state (needs, skills, what they carry) is kept as it was. Until 44b2 they
simply wait, as if time stood still for them.

The save (now version 36) lists them with the other colonists, marked `"away": true`, so all the checks a colonist's
save gets still apply to them.

## Calling back

`CallBack` puts a party away back on the map at the edge tile it left by. Then, at the **Back** stage, they walk to the
meeting place, put down what they carry, and are free again. Whatever was packed goes back to the stores; anything no
store has room for (water with no barrel, say) is put down as a loose pile, carried on when there's room.

## The panel (`src/UI/ColonyScreen.Expeditions.cs`)

Alt+E, or the bar's Colony menu. "Pick on the world map" opens the world map in picking mode (`MapView.PickingCell`):
a left click gives the cell, and the map closes. "Enough for the journey" fills in the rations and water from the
estimate: the days there and back on open land (`Work.DaysFor`), plus the days to spare, times the people going,
times what one person eats and drinks in a day (`RationsPerDay`, `WaterPerDay`, worked out from `needs.json`).

## Exercise

1. In `content/colony.json`, change `expedition_carry_kg` to `10`. Plan an expedition of one with "Enough for the
   journey": what does the weight line say, and what does Plan answer? Put it back.
2. In `Work.EdgeFor`, the `>=` decides ties (a destination exactly as far east as south). Change it to `>` and say
   which edge a tie leaves by now.
