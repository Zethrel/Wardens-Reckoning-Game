# Base bodies, trial (not adopted)

From Base Body Trial 01 (`wardens_base_body_trial_01.zip`, sha256
7939095c…b1c7, in the design folder's
`_Temporary_Files_need_review\clothes\base_body_trial_01`, 16 Nov 2026),
copied as they came. Reviewed in that folder's `CLAUDE_REVIEW.md`. Shown in
the asset preview's clothing patch (C), bare and in Human v5's clothes.

Two bald, unclothed human builds, smooth like a mannequin: male (broader
shoulders) and female (narrower shoulders, wider hips). Male and female differ
in build only; hair will come as its own layer. Each is a 32 × 48 picture on
the same canvas as Human v5: feet on row 47, the middle between columns 15
and 16, shoulders on row 19, waist 28, crotch 33, neck rows 16–18.

| File | What it is | sha256 |
|---|---|---|
| `male_body.png` | the body from the neck down, bare feet | 6775fb4198ec0148… |
| `male_head.png` | the bald head | 654fc02fce6ef248… |
| `female_body.png` | the body from the neck down, bare feet | 939e82bd794a3148… |
| `female_head.png` | the bald head (the same picture as the male's) | 654fc02fce6ef248… |
| `skin_mask_male.png` | black and white: white on every skin pixel of body and head together | ba6e22a27b241b84… |
| `skin_mask_female.png` | the same for the female | f0934523f801cf4b… |

Drawn in the order body, trousers, tunic, boots, head. The skin masks (step
A3k) cover body and head together; the preview applies each to the body and to
the head where that picture is solid, and changes only the three skin shades
there (S switches to a darker test skin). The clothes are never recoloured.

**Status:** a test for the maintainer to judge. Nothing here is adopted.
