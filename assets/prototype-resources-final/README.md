# Resource test pictures, the final set (16-11-2026)

The newest picture of each kind from the resource tests, gathered in one
folder for the asset preview's resource board (`src/UI/AssetPreview.tscn`: K
goes there and back, J switches the size). The game itself does not use them,
and nothing here is adopted.

Where each comes from (the packages are kept with the implementation
planning):
- **From TEST v0.1** (batches 1 to 6): every kind not named below. Batch 1's
  names were swapped in its package (`barrel_small` held the timber); here
  each is named by what it shows.
- **From TEST v0.2** (refinements of batches 2 and 3): stone, grain and flour
  (loose piles, no sacks), vegetables and fruit.
- **From the release candidate (v1.0 RC):** mortar (cleaned of its trowel and
  bucket), and steel ingots (the RC's cooler grade, `steel_ingots_cool`, so
  they can be told from iron).
- **From the release candidate, in layers:** the basket, sack, shelves and
  timber rack as `<container>_base` (the empty container), `_with_<contents>`
  and `_front` (the front piece), drawn in that order at the same place.

**The ground patch removed (28-11-2026):** 94 of the 254 pictures had a pale
grey-blue ground patch under the goods, a shadow drawn for a white
background, which showed on the colony's grass. The art desk made it
transparent (`_Temporary_Files_need_review/Assets/pile_ground_patch/`,
revision 1 with revision 2 over it; the code desk's reviews there). Only
pixels were made transparent: nothing recoloured or moved, and every canvas
keeps its size. Grain, flour and the grey goods are unchanged.

The RC's pictures came with a white outline; these are its `clean` look, with
the outline peeled off. TEST v0.3 (empty containers and contents apart) is left
out: the RC's layers replaced it.

All were made the same way: cleaned of bits of neighbouring crops, shrunk ahead
of time with the colours weighted by how see-through they are, then made fully
see-through or fully solid at half way:
- `compact/`: 32 pixels across a tile, the trees' scale;
- `fine/`: 64 pixels across a tile, drawn at the same size, for twice the
  detail when zoomed in.

A pile's four pictures (small, medium, large, full) share one scale: the widest
is one tile across. A container is one tile across whatever its state.

Known faults, kept as they are:
- some piles are cut flat along the bottom or the top (the small stone, the
  bricks, some ingots, the sacks);
- the flour and the mortar have holes where the cut-out took pale parts;
- the red apples are dark red to brown;
- the contents' sizes and heights in the containers are first guesses.

The earlier sets (TEST v0.1 to v0.3 and the whole RC folder) are in the git
history before step A3j.
