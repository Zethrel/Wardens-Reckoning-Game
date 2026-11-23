# Lesson A5: motion in code

Colonists used to glide. Now they move a little, with no new art: the same
pictures, drawn a pixel higher, mirrored or a pixel to the side. This is the
maintainer's option 2 (20 November 2026). Drawn frames, such as a real walk
or a swing of the axe, would need the art desk and are left for later.

- **Walking:** a figure bobs, one art pixel up between its feet touching
  down, two steps a tile.
- **Facing:** the pictures face you. Walking left, a figure is drawn
  mirrored, and it keeps facing that way when it stops.
- **Working:** at a job's work, or eating, drinking or washing, a figure
  rocks one art pixel to each side, a little faster than once a second.
  Paused, everyone holds still.

## Why whole pixels

Style I figures are 32 × 48 art pixels drawn on 1 × 1.5 tiles, so one art
pixel is 1/32 of a tile. Move a figure by half a pixel and the picture has to
be resampled: it blurs, or shimmers from frame to frame. So `Motion.cs` only
ever answers 0 or one pixel, which keeps the pixel art crisp.

## The rules: `src/Colony/Motion.cs`

They are three small functions with no Godot in them, so they have their own
tests (`tests/MotionTests.cs`):

```csharp
public static double Bob(double travelled)
{
    int quarter = (int)Math.Floor(travelled * StepsPerTile * 4) % 4;
    return quarter % 2 == 1 ? Pixel : 0;
}
```

`travelled` is how far the figure has walked, in tiles. Each step is split
into four quarters, and the figure is lifted in the 2nd and 4th. `%` is the
remainder, as in Python, and `a ? b : c` is Python's `b if a else c`.

The bob counts distance, not time. A figure walking slowly bobs slowly, and
one standing still doesn't bob at all.

Whether a figure is walking at all, and which way it faces, comes from the
simulation: the colonist's `Heading`, where they are going. The first version
guessed both from how far the figure moved since the last frame. The review
desk pointed out that this depends on the screen: on a fast monitor the
frames come so quickly that a slow walker barely moves between two of them,
and would flicker between walking and standing. Asking the simulation gives
the same answer at any frame rate.

## Drawing: `ColonyView.DrawColonistBody`

The view remembers, for each figure, where it drew it last frame, how far it
has walked, and which way it faces:

```csharp
readonly Dictionary<long, (Vector2 Last, double Travelled, bool Left)> motion = new();
```

A dictionary of tuples, like Python's `dict[int, tuple[...]]`. Each frame it
works out how far the figure moved, then draws it through a transform:

```csharp
DrawSetTransform(at + new Vector2(sway, -lift), 0, new Vector2(left ? -1 : 1, 1));
```

A transform moves everything drawn after it. The scale of `-1` across
mirrors the figure round its feet. Up is negative y on screen, hence
`-lift`.

The view forgets all of this when another colony is loaded (`motionOf`),
because the new colonists may have the same numbers. A move of more than a
tile between two frames (`Motion.Jump`) counts as a jump, not a walk. Paused,
nothing is added, so each figure holds its pose.

The rock keeps time with `Moving`, the real seconds the game has been running
(the screen adds each frame's time only when the game isn't paused). That's
why a paused colony holds still.

## Exercise

1. In `Motion.cs`, set `StepsPerTile` to 1. The colonists now take long
   strides. Which test fails, and why?
2. Set `RocksPerSecond` to 3. Does a fast rock read as hard work, or as
   nervous?
3. Make the bob two pixels: `return quarter % 2 == 1 ? 2 * Pixel : 0;`. Look
   at 32 and 64 pixels a tile. Is it too bouncy?

Run `dotnet test` after each change.
