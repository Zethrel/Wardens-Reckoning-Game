# Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
"""Makes port/land/: what the C# world maker's dry lands, lake kinds, deltas, biomes, landforms, coasts and geology must
give (game step 62).

Run from this folder, with the generator's folder (Zethrel/Wardens-Reckoning) as the argument:

    python make_port_land.py D:\\Zethrel-Github-Projects\\Wardens-Reckoning

(A seed, a size and a folder may follow, for trying other worlds.) The game's tests keep two: port/land (seed 19, 160 x
160: mesas, canyons, a delta, an atoll) and port/land-lakes (`python make_port_land.py <generator> 5 128
port/land-lakes`: salt and mineral lakes, salt flats). The generator makes a small world and keeps, as
little-endian doubles row after row, gzipped: the eroded heights and the rain guess, the heights after the dry lands
and their badland strength; the land after the fjords and before the lakes' kinds (silted), its temperature and rain; the flow after the
lakes' kinds and the dried beds and salt flats; the heights after the deltas and the flow on the new coast; and the
biomes, landforms and coasts (each cell's number), the fault lines, the settlements' site scores and who holds
each cell, which first faction holds each cell (before and after
the peoples' extra settlements) and who holds each settlement's land after them. meta.json holds the rest. Given the same
inputs, the C# port must give the same.
"""
import gzip
import json
import sys
from pathlib import Path

sys.path.insert(0, sys.argv[1])
import numpy as np  # noqa: E402
from north import (climate, climate_settings, coast_settings, coasts, deltas, erosion, erosion_settings,  # noqa: E402
                   fjords, geology, geology_settings, lake_settings, landforms, palette, plate_settings, race_settings,
                   races, settlement_settings, settlements, terrain, water, water_style, culture_settings, factions,
                   faction_settings, peoples, region_settings, regions, tastes, trade, trade_settings)

SEED = int(sys.argv[2]) if len(sys.argv) > 2 else 19
SIZE = int(sys.argv[3]) if len(sys.argv) > 3 else 160
folder = Path(sys.argv[4]) if len(sys.argv) > 4 else Path(__file__).parent / "port" / "land"
folder.mkdir(parents=True, exist_ok=True)


def save(name, grid):
    (folder / (name + ".f64.gz")).write_bytes(gzip.compress(np.asarray(grid, dtype="<f8").tobytes(), mtime=0))


def cells(grid_set):
    return sorted([x, y] for x, y in (grid_set or ()))


sea_level = palette.SEA_LEVEL
shape = terrain.shape(SIZE, SIZE, SEED, "small")
h = shape.heights
cell = shape.cell
save("faults", np.asarray(shape.faults, dtype=float))
_worn, rain = erosion.erode(h, sea_level, cell, climate_settings, lake_settings, erosion_settings, SEED)
save("eroded", h)
save("rainguess", rain)
badland = landforms.shape_dry_lands(h, rain, sea_level, cell, erosion_settings, SEED)
save("dried", h)
save("badland", badland)
cut = fjords.carve_fjords(h, sea_level, cell, climate_settings, coast_settings, SEED)
save("fjorded", h)
made = water.shape_water(h, sea_level)
erosion.silt_lakes(h, made, erosion_settings.SILTED_DEPTH)
save("silted", h)
weather = climate.build_climate(h, made, sea_level, climate_settings, SEED)
save("temperature", weather.temperature)
save("rainfall", weather.rainfall)
water.add_flow(made, weather.rainfall, weather.temperature, lake_settings)
reach = lake_settings.MINERAL_REACH / cell
water.balance_lakes(made, h, weather.temperature, lake_settings, shape.volcanoes, reach)
save("balanced_flow", made.flow)
balanced = {"lakes": [[list(c) for c in lake] for lake in made.lakes], "kinds": made.kinds,
            "dried": cells(made.dried), "salt_flats": cells(made.salt_flats)}
built, made = deltas.add_deltas(h, made, weather, cell, sea_level, coast_settings, lake_settings, shape.volcanoes,
                                reach, SEED)
save("deltaed", h)
save("delta_flow", made.flow)
biomes = climate.biome_map(weather, made, climate_settings.BIOMES, h, sea_level, climate_settings, cell)
names = [b["name"] for b in climate_settings.BIOMES]
save("biomes", [[-1 if b is None else names.index(b["name"]) for b in row] for row in biomes])
forms = landforms.find_landforms(h, made, weather.rainfall, badland, cell, sea_level, erosion_settings)
save("landforms", forms.kind)
shores = coasts.shape_coasts(h, made, weather.temperature, shape.volcanoes, cell, sea_level, coast_settings, SEED, cut)
save("coasts", shores.kind)
across = plate_settings.WORLDS["small"]["across"]
rocks = geology.find(h, made, weather.rainfall, biomes, shape, shores, sea_level, climate_settings.PEAK_HEIGHT_METRES,
                     geology_settings, SEED, across ** 2)

homes = races.find_homelands(h, made, weather.rainfall, biomes, shape, shores, sea_level,
                             climate_settings.PEAK_HEIGHT_METRES, geology_settings, race_settings, SEED, across ** 2)
# The settlements, on the map itself: these worlds are no finer than the history's grid (step 63's history fixture is).
settled = settlements.build_settlements(h, made, weather, biomes, sea_level, climate_settings.PEAK_HEIGHT_METRES,
                                        settlement_settings, SEED, across ** 2, water_style.RIVER_BANDS[0][0])
save("scores", settled.scores)
settled_first = [[t.x, t.y, t.score, t.land, t.food, t.capacity, t.population] for t in settled.settlements]
save("owner", [[-1 if o is None else o for o in row] for row in settled.owner])
# The peoples (step 63b): the first factions' starting points are the generator's own dice (the port draws its own),
# so they are kept for the port to start from.
starters = factions.choose_first_factions(homes, len(settled.settlements), culture_settings.CULTURES, faction_settings,
                                          race_settings, SEED)
folk = peoples.build_peoples(h, made, settled, sea_level, culture_settings.CULTURES, water_style.RIVER_BANDS[0][0],
                             water_style.MIN_LAKE_SIZE, SEED, starters)
save("culture_of", [[-1 if c is None else c for c in row] for row in folk.culture_of])
settlement_factions = [t.culture for t in settled.settlements]
# The factions (step 63c): the deposits' places are worked out, their sizes are the generator's dice (kept, as the
# starters are); then each people's extra settlements, the factions, and the route network.
deposits = factions.place_deposits(h, made, sea_level, faction_settings, SEED)
deposit_sizes = [[d.x, d.y, d.metal] for d in deposits]
likes = tastes.Tastes(culture_settings.CULTURES, settlement_settings, trade_settings, biomes, h, made, sea_level, settled,
                      faction_settings)
extras = likes.found_extras(folk, deposits, SEED)
likes.recount(SEED, folk)
powers = factions.build_factions(h, made, settled, folk, sea_level, faction_settings, SEED, deposits)
_kind, travel = trade.travel_costs(made, settled, water_style.RIVER_BANDS[0][0])
routes = trade.build_routes(settled.settlements, travel)
save("culture_of_after", [[-1 if c is None else c for c in row] for row in folk.culture_of])
save("owner_after", [[-1 if o is None else o for o in row] for row in settled.owner])
found_regions = regions.find_regions(h, made, biomes, folk.people_grid(), sea_level, climate_settings.PEAK_HEIGHT_METRES,
                                     region_settings)


def features(found):
    return [[f.x, f.y, f.cells] for f in found]


meta = {
    "seed": SEED, "size": SIZE, "cell": cell, "area": across ** 2,
    "volcanoes": [[v.x, v.y, v.kind, v.origin, v.active] for v in shape.volcanoes],
    "fjords": [[f.x, f.y, [list(c) for c in f.cells]] for f in cut],
    "balanced": balanced,
    "deltas": [[d.x, d.y, d.cells, [[list(c) for c in path] for path in d.channels]] for d in built],
    "delta_water": {"lakes": [[list(c) for c in lake] for lake in made.lakes], "kinds": made.kinds,
                    "channels": cells(made.channels)},
    "mesas": features(forms.mesas), "canyons": features(forms.canyons),
    "bays": features(shores.bays), "capes": features(shores.capes), "harbours": features(shores.harbours),
    "atolls": features(shores.atolls),
    "mines": [[s.x, s.y, s.kind] for s in rocks.mines], "caves": [[s.x, s.y, s.kind] for s in rocks.caves],
    "homelands": [[home.x, home.y, home.kind] for home in homes],
    "settlements": settled_first,
    "starters": [list(s) for s in starters], "homes": folk.homes, "people_of": folk.people_of,
    "settlement_factions": settlement_factions,
    "places": [[p.kind, p.x, p.y, p.culture, p.size] for p in folk.places],
    "regions": [[r.kind, r.cells, r.x, r.y, r.people, r.nearest] for r in found_regions],
    "deposit_sizes": deposit_sizes, "extras": extras,
    "settlements_after": [[t.x, t.y, t.score, t.land, t.food, t.capacity, t.population, t.culture]
                          for t in settled.settlements],
    "factions": [{"name": f.name, "path": f.path, "traits": f.traits, "shares": f.land_shares, "capital": f.capital,
                  "land": f.land, "population": f.population, "supply": f.metal_supply, "need": f.metal_need,
                  "border": {str(k): v for k, v in f.border.items()},
                  "opinions": {str(k): v for k, v in f.opinions.items()}, "people": f.people, "key": f.settings_name}
                 for f in powers.factions],
    "deposits": [[d.x, d.y, d.metal, d.owner] for d in powers.deposits],
    "waiting": [[key, people] for key, people, _start in powers.waiting],
    "routes": [[r.a, r.b, r.cost, [list(c) for c in r.cells]] for r in routes],
}
(folder / "meta.json").write_text(json.dumps(meta), encoding="utf-8")
kinds = {k: made.kinds.count(k) for k in ("fresh", "salt", "mineral")} if made.kinds else {}
print("wrote", folder, "seed", SEED, "size", SIZE, "| lakes", kinds, "salt flats", len(balanced["salt_flats"]),
      "| deltas", len(built), "| landforms", np.bincount(np.asarray(forms.kind).ravel(), minlength=6).tolist(),
      "| coasts", np.bincount(np.asarray(shores.kind).ravel(), minlength=5).tolist(),
      "bays", len(shores.bays), "capes", len(shores.capes), "harbours", len(shores.harbours), "atolls", len(shores.atolls),
      "| mines", len(rocks.mines), "caves", len(rocks.caves), "| homelands", len(homes),
      "| settlements", len(settled.settlements), sum(t.population for t in settled.settlements), "people",
      "| factions", len(folk.homes), "places", len(folk.places), "regions", len(found_regions),
      "| extras", len(extras), "deposits", len(deposits), "routes", len(routes))
