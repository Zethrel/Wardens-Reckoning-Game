# Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
"""Makes port/start/: the generator's world at year 0, as its export writes it (game step 64a).

Run from this folder, with the generator's folder (Zethrel/Wardens-Reckoning) as the argument:

    python make_port_start.py D:\\Zethrel-Github-Projects\\Wardens-Reckoning

The generator makes seed 19 (history seed 5) at 128 x 128 (or the size given after the generator's folder: 256 makes
port/start-256, a map twice as fine as the history's grid, keeping only the towns, mines, places, routes and the
factions and farms grids, as 16-bit numbers row after row) and exports it with its history stopped before year 1: what
run_years sets up before the first year (rulers, beliefs, natures, the mark's patches ...) is there, and nothing of
any year. world.json.gz is that export's world.json (without the names kept for a game, which are the generator's
dice); given.json holds what the generator's dice made, which the port is given to compare the rest: the land's shape
(heights.f64.gz and faults.u1.gz, row after row, and the cell's width and the volcanoes in given.json), the first
factions as (key, people, x, y), the deposits' sizes, and the export's "years" (1, though no year ran).
"""
import gzip
import json
import shutil
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, sys.argv[1])
import worldgen  # noqa: E402
import numpy as np  # noqa: E402
from north import factions, history, terrain  # noqa: E402

SEED, HISTORY, SIZE = 19, 5, int(sys.argv[2]) if len(sys.argv) > 2 else 128
folder = Path(__file__).parent / "port" / ("start" if SIZE == 128 else "start-%d" % SIZE)
folder.mkdir(parents=True, exist_ok=True)
given = {}

shape_world = terrain.shape
def shape(*args, **kwargs):
    shaped = shape_world(*args, **kwargs)
    (folder / "heights.f64.gz").write_bytes(gzip.compress(np.asarray(shaped.heights, dtype="<f8").tobytes(), mtime=0))
    (folder / "faults.u1.gz").write_bytes(gzip.compress(np.asarray(shaped.faults, dtype="u1").tobytes(), mtime=0))
    given["cell"] = shaped.cell
    given["volcanoes"] = [[v.x, v.y, v.kind, v.origin, v.active] for v in shaped.volcanoes]
    return shaped
terrain.shape = shape
worldgen.terrain.shape = shape

first = factions.choose_first_factions
def choose(*args, **kwargs):
    given["starters"] = [list(s) for s in first(*args, **kwargs)]
    return [tuple(s) for s in given["starters"]]
factions.choose_first_factions = choose
worldgen.factions.choose_first_factions = choose

place = factions.place_deposits
def deposits(*args, **kwargs):
    placed = place(*args, **kwargs)
    given["deposit_sizes"] = [d.metal for d in placed]
    return placed
factions.place_deposits = deposits
worldgen.factions.place_deposits = deposits

run = history.run_years
def no_years(settled, biomes, powers, traded, rules, settings, years, *rest, **kwargs):
    return run(settled, biomes, powers, traded, rules, settings, 0, *rest, **kwargs)
history.run_years = no_years

out = Path(tempfile.mkdtemp())
try:
    worldgen.main(["--seed", str(SEED), "--history", str(HISTORY), "--size", str(SIZE), "--years", "1", "--export",
                   "--out", str(out)])
    exported = out / ("world-%d" % SEED) / ("h%d" % HISTORY) / "export"
    data = json.loads((exported / "world.json").read_text("utf-8"))
    from north import world_file  # noqa: E402
    holders = {name: world_file.read_grid(exported / (name + ".png")) for name in ("factions", "farms")}
finally:
    shutil.rmtree(out)
given["years"] = data["years"]
del data["continue"]["names"]
if SIZE != 128:
    # A finer map than the history's grid: only what is put back on the map's cells is compared (the towns, mines,
    # places and routes, and who holds and farms each cell), so the rest is left out.
    data = {key: data[key] for key in ("settlements", "mines", "places", "routes", "history_factor")}
    for name in ("factions", "farms"):
        (folder / (name + ".u2.gz")).write_bytes(gzip.compress(np.asarray(holders[name], dtype="<u2").tobytes(), mtime=0))
(folder / "world.json.gz").write_bytes(gzip.compress(json.dumps(data, sort_keys=True).encode("utf-8"), mtime=0))
(folder / "given.json").write_text(json.dumps(given), encoding="utf-8")
print("wrote", folder, len(data["settlements"]), "settlements,", len(data["routes"]), "routes")
