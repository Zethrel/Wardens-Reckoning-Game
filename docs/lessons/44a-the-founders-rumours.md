# Lesson 44a: the founders and their rumours

From library Review 58 (adopted 6 December 2026). The founders are no longer three names from a list. Each comes
from a real settlement somewhere in the world, is named as their people name their own, and brings one or two rumours
heard before setting out. Rumours can be right, out of date, wrong in one detail, or a tall tale the founder believed.
The game knows which; the player doesn't, until expeditions (a later step) go and look.

## When the founders are drawn: once per game

`Main.OpenWorld` chooses the colony's seed when the world opens and gives it to the map screen as `FoundingSeed`.
The map screen draws the founders from it the first time they are needed:

```csharp
public IReadOnlyList<Founder>? FoundingParty =>
    party ??= main?.Content is WardensReckoning.Colony.Content content ? Founders.Draw(world, game, FoundingSeed, content) : null;
```

`??=` means "if it's null, work it out and keep it", like Python's `if self.party is None: self.party = ...`. So every
founding site shows the same founders, and the same seed always gives the same ones.

## Who they are: `Founders.Draw` in `src/Colony/Founders.cs`

For each founder:

1. **A home**: a living settlement, chosen with a chance by its size (`Weighted(homes, h => h.People, dice)`): a
   city of 5,000 is fifty times likelier than a hamlet of 100.
2. **A people and a name**: the people of whoever holds that home ("dwarves"), and a name from the world's own list
   of names for that people (the same lists the history names rulers from). No name is used twice.
3. **One or two rumours** (`per_founder` in rumours.json), each heard up to `learned_years` before they left.

The dice are `new Dice(seed, "colony founders' past")`: dice of their own. Drawing founders never changes what any
other system rolls.

## What they heard: `WorldFacts.LeadsAt` in `src/Colony/WorldFacts.cs`

A *lead* is anything in the world a rumour can be about, as it stood in one year: every settlement (by its size:
city, town, village, settlement, hamlet), every realm and its seat, recent wars, famines and the like, every ruin
(sacked, plague, haunted, with treasure...), every threat and lair. A lead remembers where it is and what it was in
that year. That's what makes a rumour *stale* later: the founder heard about a town in year 295, and by the time
anyone goes to look it may have grown, or fallen.

Which lead a founder heard is chosen with weights:

```csharp
double near = 1 / (1 + d / rules.Near);
return near * (l.Faction != null && l.Faction == realm ? 3 : 1) * rules.Weights.GetValueOrDefault(l.Kind, 1);
```

Close to home weighs more, their own realm three times as much, and each kind has its own weight in rumours.json.

## How true: accurate, garbled, invented

```csharp
string truth = roll < rules.Founders.Accurate ? "accurate"
             : roll < rules.Founders.Accurate + rules.Founders.Garbled ? "garbled" : "invented";
```

With the first values (0.7, 0.2, 0.1): 70% accurate, 20% garbled, 10% invented. A *garbled* rumour has exactly one
detail off: the size one step (`a village` for `a sizeable town`), the people, or the direction one step round the
compass (`Turn`). An *invented* one is a tall tale at a made-up place, pointing at nothing in the records.

All of this is kept in the rumour's `Provenance`, which the player never sees (the developer's trace, F3, shows it).

## What the player reads: claim and words

A rumour keeps its **claim**, each detail on its own (`Claim`: kind, place, size, people, age, certainty...), and
its **words**, made from the claim with rumours.json's templates:

```json
"town": "{size} of {people} lies {where}",
"home": "{name}, where I come from, is {size} of {people}, {where}"
```

`{where}` needs a colony to see it from, so the words are made when the colony is founded (`Founders.Place`): "far
to the north-east". Before that, the map's book of rumours sees them from the middle of the world ("in the north of
the world"). A founder talking of their own home town names it (R6); no other settlement is named.

## Where it shows

- The **founding offer**: each founder's past and what they heard, seen from that site.
- The **book** (Rumours, B, in the hidden world): the same, seen from the middle of the world.
- The **inspector**: a founder's past and what they told, under More (U).
- The **save** (version 35): the pasts and the rumours, with their claims and provenance.

## Exercise

1. In `content/rumours.json`, set `"founders": { "accurate": 0.2, "garbled": 0.3, "invented": 0.5 }`. Build, open
   world 7 and look at a founding site: are the rumours wilder? Then run `dotnet test tests --filter Founders`:
   which test fails, and why? Put the values back.
2. Change the `"town"` template to `"they speak of {size} of {people} {where}"`. Read the founding offer again.
3. Set `"per_founder": [ 2, 2 ]`: every founder brings two. Does the offer still fit on the screen? (It scrolls
   after 300 pixels.)
