# Style I, dressed-only trial (not adopted)

From the Style I dressed-only trial, revision 3 (`style_i_dressed_trial_rev3.zip`,
sha256 d52934e0…3fff, in the design folder's
`_Temporary_Files_need_review\clothes\style_i_dressed_trial_rev3`, 16 Nov 2026),
copied as they came. Reviewed in that folder's `CLAUDE_REVIEW.md`. Shown in the
asset preview right of the clothing patch's figures (C), and since step A4 the
colony's colonists (in the starter outfit: wrap, rust trousers, boots, copper
hair; the build by the colonist's number).

Two builds, `male/` and `female/`, each with its own drawn garments. Each picture is
32 × 48, feet on row 47, drawn in this order:

| Layer | What it is |
|---|---|
| `exposed_skin` | the skin the clothes leave showing: neck, shoulders, arms, hands. There is no bare body |
| `runtime_rust_lower`, `runtime_blue_lower` | the trousers, rust or blue |
| `wrap_upper`, `short_upper` | the top, a long wrap or a short one |
| `boots` | the boots |
| `head_copper`, `head_ash` | the head, with copper or ash hair (and the male's beard) |

`skin_shades.json` lists, for `exposed_skin` and the heads, the position of every skin
pixel under its shade (dark, mid, light), with the palette the art was drawn in
(`source_skin_palette`, Human v5's three skin shades). The preview shifts each listed
pixel by its shade's difference (`Appearance.Shift`); S switches to the darker test
skin. The package's `demo_skin_palette` is kept in the file but not used: the preview
uses one test skin for everything.

Only complete outfits are supported: a top, trousers and boots. A garment that
uncovers more than these do needs skin drawn for the new opening.

## The back view (step A6)

`female/back_*.png` are the same five layers seen from behind, and `female/back_skin_shades.json` holds their skin
positions (the head has none). They come from the Style I female back view trial, revision 3
(`style_i_back_view_trial_rev3.zip`, sha256 75ea86f0…3621, in `clothes\style_i_back_view_trial\revision_3`,
27 Nov 2026), copied as they came. The maintainer approved them for the game on 27 Nov 2026.

They are drawn in the same order as the front. There is a back for the female's starter outfit only (wrap, rust
trousers, boots, copper hair). A figure walking north in an outfit or build without a back keeps showing its front.

**Status:** a trial, in the game but not adopted.
