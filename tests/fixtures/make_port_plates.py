# Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
"""Makes port/plates.json: what the C# world maker's plates must give (game step 60, library Review 65 K3).

Run from this folder, with the generator's folder (Zethrel/Wardens-Reckoning) as the argument:

    python make_port_plates.py D:\\Zethrel-Github-Projects\\Wardens-Reckoning

The generator shapes a small world (seed 7, 64 x 64) without hotspots, and the file keeps its plates and its
heights. The C# port, given the same plates, must give the same heights: the dice differ between the two (so the
same seed makes other plates), but everything after the plates is the same sums.
"""
import json
import sys
from pathlib import Path

sys.path.insert(0, sys.argv[1])
from north import palette, plate_settings, plates  # noqa: E402


class Rules:
    pass


rules = Rules()
for key in dir(plate_settings):
    if key.isupper():
        setattr(rules, key, getattr(plate_settings, key))
rules.HOTSPOTS = 0

shape = plates.shape_world(64, 64, 7, "small", rules, 6, 0.5, palette.SEA_LEVEL)
out = {
    "seed": 7, "size": 64, "world": "small",
    "plates": [[p.x, p.y, p.dx, p.dy, p.lean, p.room] for p in shape.plates],
    "heights": [[repr(v) for v in row] for row in shape.heights],
    "volcanoes": [[v.x, v.y, v.kind, v.origin, v.active] for v in shape.volcanoes],
}
folder = Path(__file__).parent / "port"
folder.mkdir(exist_ok=True)
(folder / "plates.json").write_text(json.dumps(out), encoding="utf-8")
print("wrote", folder / "plates.json", len(shape.volcanoes), "volcanoes")
