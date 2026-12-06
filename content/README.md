# The colony's content

The goods, workshops and recipes the colony knows, and its everyday numbers.
They are read and checked when a colony starts (`src/Colony/Content.cs`): a
mistake stops the game with a message naming the file, the place in it and
what is wrong, before anything runs.

- `goods.json`: each good's `id` (lowercase letters, digits and `_`, used in
  saves: do not rename one a save uses), `name`, `mass_kg` and `volume_l` of
  one unit, and whether it is a `liquid` (step 30a, library Review 45: water
  and fouled water). Goods are counted in whole units; a unit of wheat or
  flour is 1 kg. A liquid is never kept on a stockpile: only in a water barrel
  or a wash basin, or drawn from a source.
  `keeps` (step 31b, library Review 47): for a food that spoils, the days it
  keeps in spring and autumn on `open` ground, in the founders' `carts`
  (covered wagons) and `indoors` (a room closed in by walls); `null` for a
  good that does not spoil. `season_keeps`, at the top: how much longer food
  keeps in each season (`Winter`: 2, twice as long; `Summer`: 0.6667, two
  thirds). Food spends its life once a day, in the morning, and rots away at
  the end of it.
- `recipes.json`: `workshops` (an `id` and a `name`) and `recipes`: the
  `workshop` that works it, `inputs` and `outputs` (good id to whole units),
  and `work_minutes`. A good may not be made, directly or through other
  recipes, from itself.
- `colony.json`: `carry_kg` (what one person carries by hand). The physical
  values are in **real seconds at ×1** (library Review 41, the hybrid clock),
  for a pace that is pleasant to watch, and turned into ticks when the content
  is read (24 ticks a real second; a duration rounded to the nearest whole tick,
  halves away from zero, at least 1 tick if above 0): `walk_m_per_real_second`
  (walking speed on a road; divided by 24 for a tick, not rounded),
  `pickup_real_seconds` and `drop_real_seconds` (time to load and unload; 0 for
  none), `think_real_seconds` (how often a colonist decides what to do next:
  drawn once for each colonist between the two, in whole ticks).
  Expeditions (step 44b1, library Review 60): `expedition_carry_kg` (what one
  person carries on an expedition, 35 to begin with) and `expedition_km_per_day`
  (how far a party walks in a day on open land, 25 to begin with). On the world
  map (step 44b2): `expedition_slower` (each biome's share of that pace; a biome
  not listed is open land), `expedition_river` (the share into a river cell),
  `expedition_climb_m` (each this many metres climbed takes as long again),
  `expedition_sight_cells` (how many cells round a party it sees) and
  `expedition_daylight` (dawn and dusk, the hours it travels by daylight).
- `needs.json`: how the needs grow (`hunger`, `thirst`, `fatigue`, `hygiene`): points an
  hour awake (`per_hour`) and asleep (`asleep_per_hour`), from 0 (none) to 100
  (the limit); the levels at which a colonist eats or drinks at mealtimes
  (`peckish`), wants to see to it (`wants`), stops new work for it (`urgent`)
  and drops what they are doing (`critical`); and how many hours at the limit
  before they collapse (`collapse_hours`; 0: at once; `null`: never, as
  hygiene). `eat` and `drink`: the good, how many points one unit eases, how
  many minutes it takes. `wash`: the litres of water a wash at a wash basin
  uses (on a bank: none), the points of hygiene it eases, its minutes.
  `sleep`: points of fatigue an hour of sleep on a bedroll or on the ground
  eases. `spring_litres_per_day`: what a spring gives each morning (the test
  ground's stream). `water` (step 19a): `load_litres` (a load of water
  carried), `plenty_litres` (what a river or lake holds, topped up every
  hour), `brook_litres_by_month` (a brook's litres a day, January first),
  `freezing_months` and `cold_biomes` (where and when water freezes), and the
  `ice_hole` piece. `command_limit` (step 29a): hunger, thirst or fatigue at
  this level (85: 15 % left) ends command, and the colonist sees to it.
- `sanitation.json` (step 19b): `fouled_good` (the good fouled water is:
  `foul_water` in `goods.json`, shown to the player as water); `fouling`: on
  average once in how many days a river, lake or brook fouls
  (`days_between`), how many days it lasts (`lasts_days`, from and to), the
  share of foulings with a sign (`sign_share`) and the `signs` to choose
  from; `boil`: the `litres` of a batch, the `fuel` good and how many units
  (`fuel_units`), and its `minutes`.
- `health.json` (step 19b): the `upset_stomach`: its `name`, the `chance`
  that a drink of fouled water brings it, the hours before it shows
  (`onset_hours`) and how long it lasts (`lasts_hours`), each from and to; the
  share of work an ill colonist does (`work`), and how many times as fast
  thirst and fatigue grow (`thirst`, `fatigue`).
- `schedules.json`: schedule templates: 24 hours, each one of `sleep`,
  `work`, `meals`, `recreation`, `flexible`; and the `default` template.
- `construction.json`:
  - `stockpiles` (step 30a, library Review 45): `tile_litres`, what one
    stockpile tile holds (1000: a pile a metre high on a one-metre tile). A
    tile holds one good at a time, as many whole units as fit: 66 timber
    (15 L each), 250 lumber, 769 wheat. `tiers` (step 30b): how full a tile
    is for each of its pile pictures, rising shares with the last 1:
    `[0.25, 0.5, 0.75, 1.0]` shows the small pile up to a quarter, then the
    medium, large and full ones.
  - `surfaces`: what the ground may be (road, grass, rough ground, sand,
    snow, mud, fresh and salt water), each with its walking `speed` as a share
    of a road's (1 = 100%, grass 0.8). A speed of 0 cannot be walked or built
    on (water). A local map of the world generator names its surfaces by these
    ids (`fresh_water`, `salt_water` and the rest), so each one it uses must
    be here.
  - `pieces`: what can be built (a wall, a door, a floor, a road, a well, a
    water barrel, a wash basin; the ice hole is the colony's own to plan).
    Each piece states what it is made of (`materials`, good id to whole
    units; a road needs none), how long building it takes (`work_minutes`),
    whether it blocks walking (`blocks`), whether it closes a room in
    (`encloses`: a wall and a door do, a floor does not), its own walking
    `speed` (or `null`: the surface beneath counts), its `size` in tiles
    `[across, down]`, the `access` tile it is built and used from (`[x, y]`
    from its top left tile, or `null` for a one-tile piece worked from beside
    it), the `water_per_day` it gives (a well; 0 for the rest), the
    `holds_litres` of water carried to it (a barrel, a basin; 0 for the
    rest), whether colonists wash at it (`wash_place`), and whether it is the
    work of opening frozen water (`opens_ice`).
  - `trees` (step 28a, library Review 44): the kinds of tree that can be
    felled, each with its `id` (the obstacle's kind on the ground: the local
    maps' trees are `tree`), a `name`, its `yield` (good id to whole units,
    left on the tile where it stood) and the `work_minutes` of felling it at
    the usual pace. Each needs a challenge in `skills.json`; felling is the
    work `fell` (the Forestry skill).
  - `templates`: buildings to plan in one go, drawn as `rows` of letters, one
    per tile, with a `key` saying which piece each letter is (`.` leaves the
    tile as it is).
  - `test_ground`: the ground of a colony founded without a world (the tests,
    trying things out): its `width` and `height` in tiles (a tile is 1 m
    square), its `surface` everywhere, its `patches` of other surfaces (blocks
    of tiles) and its `obstacles` (a `kind` such as rock or tree, on a tile
    `x`, `y`, counted from 0 at the top left).

- `founding.json`: who founds the colony: how many `founders`, the `names`
  they are drawn from (by the colony's dice; at least as many names as
  founders), the `supplies` they bring (good id to whole units), the
  `workplaces` they set up beside the carts (workshops of `recipes.json`:
  the sawhorse, step 28b), the `pieces` they set up beside the carts
  (pieces of `construction.json`: the water barrel, step 30a; the liquids
  among the supplies arrive in them, and must fit), whether
  each brings a bedroll (`bedroll_each`), and for every skill the range
  `[from, to]` a founder's proficiency is drawn from (`skills`, step 23a);
  `interests` (step 23c): the chance, for each founder and each skill, that
  they `enjoys` that work and that they `dislikes` it (each 0 to 1, together
  at most 1); otherwise neither.
- `leisure.json` (step 25a, library Review 42: free time): the free-time
  `needs` (each with a `name`, how fast it rises `per_hour` awake, the level at
  which it `wants` easing and the `words` the inspector says then); the parts
  of the day by hours (`times`, each `[from, to]`, which may run past
  midnight); the broad `interests` (id and the words for it); how far a
  colonist goes for free time (`within_m`), how far apart the stops of a walk
  are (`stroll_m`), how long an interrupted or unavailable activity waits
  before it is offered again (`retry_minutes`), how long a colonist who found
  nothing to do waits before looking again (`look_again_minutes`); and the
  `activities`: each
  with an `id`, a `name`, what the inspector says they are `doing`, its
  `place` (`trees`: beside a tree; `water`: beside water; `open`: open ground
  with nothing beside it; `workplace`: a workshop of a skill they enjoy;
  `camp`: near a store), `when` (parts of the day), how many `stops` and
  `minutes_each`, the points an hour at it eases of each need
  (`eases_per_hour`), the interests it is `drawn_by` (broad interests, or
  `enjoyed_skill`) and what share of work it `teaches` (practice; 0 for the
  rest). Add an activity here and colonists start doing it; no code. The one
  activity with place `company` is talking (step 25b). `talk`: at most `most`
  in one talk; how `willing` a colonist is to be asked (a chance, raised by
  their Social need and an interest in company); how many `recent_hours` back
  the colony's happenings are talked about; how many finished talks are
  `kept`; how long each speaker's bubble shows (`bubble_real_seconds`).
  `topics`: the words for what they talk about: `built` (with `{piece}`),
  `ill` (`{name}`, `{illness}`), `collapsed` (`{name}`), `arrived`, a
  speaker's wants (`hungry`, `thirsty`, `tired`, `unwashed`), work and
  interests they `enjoys` (by skill or broad interest), `dusk`, `dark`, and
  `everyday` topics for when nothing else applies. `between_jobs` (step 25c,
  library Review 43): a colonist in Work hours with no work they may take
  idles near their work area (`idle`: what the inspector says they are
  `doing`, within `within_m` of it, `stops` of `minutes_each`; it eases
  nothing); after `wait_minutes` still without work they may take free time
  within `within_m` of their work area, easing at `eases_share` of the usual
  rate. No activity may have the id `idle`. `gathering` (step 25d): at a
  gathering place the player marks, how much more `willing` the one asked is
  (added to the chance) and how much more a talk there is `drawn` (times its
  weight).
- `skills.json` (step 23a): the `skills`, each with an `id`, a `name` and the
  work it is `used_for`: `build` (all building), `boil` (boiling water) or a
  workshop's id (its recipes); each kind of work uses one skill at most, and
  work that uses none (carrying, care) goes at the usual pace. `ranks`: the
  word shown for a proficiency, each `[the proficiency it starts at, its
  name]`, the first at 0. `speed`: how fast work goes, as points
  `[proficiency, speed]` from 0 to 100 joined by straight lines (1 is the
  usual pace: 0.5 takes twice as long, 1.5 two thirds of the time).
  `standard`: the proficiency of a colonist added without one (the tests'),
  where the speed should be 1. Learning (step 23b): `challenge`, how hard
  each piece, recipe and `boil` is, from 0 to 100 (every one must be
  there); `learning`: `points_per_hour` of proficiency an hour of work
  teaches when the colonist is as good as the work is hard, more when it is
  above them (at most `most` times), nothing once they are `reach` past it;
  `aptitude` `[from, to]` founders' learning speed is drawn from (1 is the
  usual), shown in the inspector as quick (at least `quick`) or slow (at most
  `slow`) after `aptitude_seen_hours` of practice; a skill not practised for
  `decay_after_days` loses `decay_per_day` each morning, never below
  `kept_share` of the best ever reached; below that best, learning goes
  `recovery` times as fast.

Every file has `"version": 1`: the shape of the file, raised when it changes.
Unknown keys are refused, so a misspelt key is caught rather than ignored.
