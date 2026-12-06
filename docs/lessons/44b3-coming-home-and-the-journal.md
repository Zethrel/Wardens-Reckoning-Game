# Lesson 44b3: coming home, and the journal

Step 44b3 finishes the first expedition loop (library Review 60 E7): a party comes home by itself, and everything
that happens to it is written in a journal kept with the colony.

## Why turn home? (`Work.WhyHome`, in `src/Colony/Travel.cs`)

On every minute a party walks out, `WhyHome` asks three questions. The first that answers yes turns it home:

1. **Are its days used up?** When it was planned, the colony worked out the days it needs there and back, plus the
   days to spare, and kept them as `PlannedDays`. If the days it has been out *plus the days the way home will take*
   reach that, it must turn now.
2. **Is its food down to the way home?** The rations all of them carry, over what they eat in a day
   (`RationsPerDay` × the number of people), gives the days of food left. If that's no more than the way home plus
   half a day, it turns.
3. **Is its water down to the way home?** The same with water. Rivers and lakes on the way don't count: they might
   not be there going back.

The way home is the cells it has walked, reversed:

```csharp
WayDays(expedition.Way.Take(expedition.At + 1).Reverse().ToList())
```

`Take(n)` keeps the first `n` cells, `Reverse` turns them round, and `WayDays` adds up each step's days.

There's a fourth reason: **its job is done.** When it reaches where it was heading, it looks about and turns home
(`Arrive`). Staying there, on the site's own map, comes with step 44c.

## The journal

Each thing worth remembering goes through one small method:

```csharp
void Log(Expedition expedition, string text)
{
    journal.Add(new JournalEntry(colony.Now.Tick, expedition.Name, text));
    Tell(expedition.Name + " " + text);
}
```

It's written to the journal (kept in the save, version 38) and told on the bar at once. Setting out, every settlement
and faction found, every threat gone round, reaching the destination, turning home and why, being called back, and
being back are all logged.

Expedition names are never used twice (the journal's names count), so "Expedition 2" in the journal is always the
same party.

The Expeditions panel shows the journal newest first, with the date of each entry, in a box that scrolls.

## A thing to notice when playing

Water is heavy: 4 litres a person a day is 4 kg, and a person carries 35 kg. Food and water for one person weigh about
5 kg a day, so a party can carry about a week on its own. A longer trip needs rivers on the way, or (later) pack
animals.

## Exercise

1. In `WhyHome`, change `home + 0.5` to `home + 2` for food. Plan the same expedition again: when does it turn home
   now, and what does the journal say? Put it back.
2. In `content/colony.json`, raise `expedition_carry_kg` to `50`. How much further can a party of two get with
   "Enough for the journey" before Plan refuses it? Put it back.
