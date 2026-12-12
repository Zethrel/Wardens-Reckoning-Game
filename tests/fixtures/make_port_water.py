# Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
"""Makes port/water/: what the C# world maker's erosion, fjords, water and climate must give (game step 61).

Run from this folder, with the generator's folder (Zethrel/Wardens-Reckoning) as the argument:

    python make_port_water.py D:\\Zethrel-Github-Projects\\Wardens-Reckoning

The generator makes a small world's land (seed 23, 96 x 96) and keeps its heights before and after each stage, as
little-endian doubles, row after row, gzipped: shape (the plates' heights), eroded, dried (after the dry lands'
shapes, step 62's work, the fjords' input), fjorded, silted; and the climate and flow on the silted land. meta.json
holds the cell's width, the fjords and the lakes. Given the same heights, the C# port must give the same.
"""
import gzip
import json
import sys
from pathlib import Path

sys.path.insert(0, sys.argv[1])
import numpy as np  # noqa: E402
from north import (climate, climate_settings, coast_settings, erosion, erosion_settings, fjords, lake_settings,  # noqa: E402
                   landforms, palette, terrain, water)

SEED, SIZE = 23, 96
folder = Path(__file__).parent / "port" / "water"
folder.mkdir(parents=True, exist_ok=True)


def save(name, grid):
    (folder / (name + ".f64.gz")).write_bytes(gzip.compress(np.asarray(grid, dtype="<f8").tobytes(), mtime=0))


shape = terrain.shape(SIZE, SIZE, SEED, "small")
h = shape.heights
save("shape", h)
_worn, rain = erosion.erode(h, palette.SEA_LEVEL, shape.cell, climate_settings, lake_settings, erosion_settings, SEED)
save("eroded", h)
save("rainguess", rain)
landforms.shape_dry_lands(h, rain, palette.SEA_LEVEL, shape.cell, erosion_settings, SEED)
save("dried", h)
cut = fjords.carve_fjords(h, palette.SEA_LEVEL, shape.cell, climate_settings, coast_settings, SEED)
save("fjorded", h)
made = water.shape_water(h, palette.SEA_LEVEL)
silted = erosion.silt_lakes(h, made, erosion_settings.SILTED_DEPTH)
save("silted", h)
weather = climate.build_climate(h, made, palette.SEA_LEVEL, climate_settings, SEED)
save("temperature", weather.temperature)
save("rainfall", weather.rainfall)
water.add_flow(made, weather.rainfall, weather.temperature, lake_settings)
save("flow", made.flow)
meta = {"seed": SEED, "size": SIZE, "cell": shape.cell, "silted": silted,
        "fjords": [[f.x, f.y, [list(c) for c in f.cells]] for f in cut],
        "lakes": [[list(c) for c in lake] for lake in made.lakes],
        "ocean": int(np.sum(made.ocean))}
(folder / "meta.json").write_text(json.dumps(meta), encoding="utf-8")
print("wrote", folder, len(cut), "fjords,", len(made.lakes), "lakes,", silted, "silted")
