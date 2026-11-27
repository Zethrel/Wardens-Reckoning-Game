# Lesson A6: the back view

Colonists walking north now show their back. The art desk drew the back of
the Style I female in her starter outfit, and you approved it on 27 November
2026. The five pictures sit beside the front ones in
`assets/prototype-style-i-v0.1/female/`, named `back_*.png`, with their skin
positions in `back_skin_shades.json`. The male build and the other outfits
have no back yet, so they keep showing their front, as before.

## Which way a figure faces: `Motion.FacesAway`

```csharp
public static bool FacesAway(double dx, double dy, bool wasAway)
{
    if (Math.Abs(dx) < Still && Math.Abs(dy) < Still)
        return wasAway;
    return -dy > Math.Abs(dx);
}
```

`dx` and `dy` are how far the colonist's target is from where they stand.
On the screen, y grows downwards, so north is a negative `dy` and `-dy` is
how far north the target lies. A figure shows its back when it heads more
north than to either side. Heading south it shows the front; heading mostly
east or west it shows the front, mirrored when going west, as since step A5.
Almost standing still, it keeps the way it faced.

## Loading the back: `StyleIArt.LoadBack`

The back is optional. A build without `back_skin_shades.json` simply has no
back, and that is not a "missing" picture. The back's skin is recoloured by
position exactly like the front's (`Appearance.Shift`), from its own
position file.

`HasBack` checks that all five back pictures of an outfit are there, and
`Draw(..., back: true)` draws the back only then:

```csharp
back = back && HasBack(build, outfit, skin);
```

So a back with a picture missing never shows a figure with a hole in it; the
front is drawn instead.

## Drawing it: `ColonyView`

The view's memory for each figure (step A5) gained one more value, `Away`,
worked out from the colonist's `Heading` like the left/right facing. It is
passed to `Draw` as `back: away`. Bob, mirror and rock work on the back as
on the front.

## Exercise

1. In `FacesAway`, change `-dy > Math.Abs(dx)` to `-dy > 2 * Math.Abs(dx)`.
   Now a colonist must head almost straight north to turn their back. Which
   test fails, and how does a diagonal walk north-east look in the game?
2. Rename `back_wrap_upper.png` for a moment and start the game. Walking
   north, what does the female colonist show now, and why? (Rename it back
   afterwards.)

Run `dotnet test` after each change.
