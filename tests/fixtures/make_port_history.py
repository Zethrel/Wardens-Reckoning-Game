# Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
"""Makes port/history/: what the C# world maker's history grid must give (game step 63).

Run from this folder, with the generator's folder (Zethrel/Wardens-Reckoning) as the argument:

    python make_port_history.py D:\\Zethrel-Github-Projects\\Wardens-Reckoning

The generator makes a small world at 256 x 256 (seed 19), twice as fine as the history's grid of 128 regions, and
keeps: the map's heights after the deltas, its fault lines, its places (one byte per cell for each kind, in the order
meta.json lists them) and its volcanoes and homelands; then the history's world worked out from them (heights,
temperature, rain, flow, biomes, lakes and their kinds, the places by region, the homelands by region) and the
settlements on it (site scores, who holds each region, and each settlement). Little-endian doubles (or bytes), row
after row, gzipped. Given the same map, the C# port must give the same history's world.
"""
import gzip
import json
import sys
from pathlib import Path
from types import SimpleNamespace

sys.path.insert(0, sys.argv[1])
import numpy as np  # noqa: E402
from north import (climate, climate_settings, coarse, coast_settings, coasts, deltas, erosion,  # noqa: E402
                   erosion_settings, fjords, geology, geology_settings, history_settings, lake_settings, landforms,
                   palette, plate_settings, race_settings, races, settlement_settings, settlements, terrain, water,
                   water_style)

SEED, SIZE = 19, 256
folder = Path(__file__).parent / "port" / "history"
folder.mkdir(parents=True, exist_ok=True)


def save(name, grid, dtype="<f8"):
    (folder / (name + ".gz")).write_bytes(gzip.compress(np.asarray(grid, dtype=dtype).tobytes(), mtime=0))


sea_level, peak = palette.SEA_LEVEL, climate_settings.PEAK_HEIGHT_METRES
shape = terrain.shape(SIZE, SIZE, SEED, "small")
h, cell = shape.heights, shape.cell
_worn, rain = erosion.erode(h, sea_level, cell, climate_settings, lake_settings, erosion_settings, SEED)
landforms.shape_dry_lands(h, rain, sea_level, cell, erosion_settings, SEED)
cut = fjords.carve_fjords(h, sea_level, cell, climate_settings, coast_settings, SEED)
made = water.shape_water(h, sea_level)
erosion.silt_lakes(h, made, erosion_settings.SILTED_DEPTH)
weather = climate.build_climate(h, made, sea_level, climate_settings, SEED)
water.add_flow(made, weather.rainfall, weather.temperature, lake_settings)
reach = lake_settings.MINERAL_REACH / cell
water.balance_lakes(made, h, weather.temperature, lake_settings, shape.volcanoes, reach)
_built, made = deltas.add_deltas(h, made, weather, cell, sea_level, coast_settings, lake_settings, shape.volcanoes,
                                 reach, SEED)
biomes = climate.biome_map(weather, made, climate_settings.BIOMES, h, sea_level, climate_settings, cell)
shores = coasts.shape_coasts(h, made, weather.temperature, shape.volcanoes, cell, sea_level, coast_settings, SEED, cut)
across = plate_settings.WORLDS["small"]["across"]
homes = races.find_homelands(h, made, weather.rainfall, biomes, shape, shores, sea_level, peak, geology_settings,
                             race_settings, SEED, across ** 2)
where = geology.places(h, made, weather.rainfall, biomes, shape, shores, sea_level, peak, geology_settings)
save("heights", h)
save("faults", np.asarray(shape.faults, dtype=np.uint8), "u1")
kinds = [k for k, grid in where.items() if np.asarray(grid).dtype == bool]
save("places", np.stack([np.asarray(where[k], dtype=np.uint8) for k in kinds]), "u1")

f = coarse.factor(SIZE, across, history_settings.HISTORY_GRID)
small, small_water, small_weather, small_biomes, small_shape, small_homes, pooled, small_reach = coarse.shrink_world(
    f, h, shape, homes, where, sea_level,
    SimpleNamespace(climate=climate_settings, lakes=lake_settings, erosion=erosion_settings), SEED)
save("small_heights", small)
save("small_temperature", small_weather.temperature)
save("small_rainfall", small_weather.rainfall)
save("small_flow", small_water.flow)
names = [b["name"] for b in climate_settings.BIOMES]
save("small_biomes", [[-1 if b is None else names.index(b["name"]) for b in row] for row in small_biomes])
save("small_places", np.stack([np.asarray(pooled[k], dtype=np.uint8) for k in kinds]), "u1")
settled = settlements.build_settlements(small, small_water, small_weather, small_biomes, sea_level, peak,
                                        settlement_settings, SEED, across ** 2, water_style.RIVER_BANDS[0][0])
save("small_scores", settled.scores)
save("small_owner", [[-1 if o is None else o for o in row] for row in settled.owner])
near = coarse.near_places(pooled, max(1, settlements.distance_cells(settlement_settings.MIN_DISTANCE, len(small[0]),
                                                                     len(small)) // 2))
save("small_near", np.stack([np.asarray(near[k], dtype=np.uint8) for k in kinds]), "u1")
meta = {
    "seed": SEED, "size": SIZE, "cell": cell, "area": across ** 2, "factor": f, "places": kinds,
    "volcanoes": [[v.x, v.y, v.kind, v.origin, v.active] for v in shape.volcanoes],
    "homelands": [[home.x, home.y, home.kind] for home in homes],
    "small_homelands": [[home.x, home.y, home.kind] for home in small_homes],
    "small_lakes": [[list(c) for c in lake] for lake in small_water.lakes], "small_kinds": small_water.kinds,
    "small_mineral_reach": small_reach,
    "settlements": [[t.x, t.y, t.score, t.land, t.food, t.capacity, t.population] for t in settled.settlements],
}
(folder / "meta.json").write_text(json.dumps(meta), encoding="utf-8")
print("wrote", folder, "factor", f, "regions", len(small), "| lakes", len(small_water.lakes), small_water.kinds,
      "| settlements", len(settled.settlements), sum(t.population for t in settled.settlements), "people")
