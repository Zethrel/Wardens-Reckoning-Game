# The plan

The game's steps, as decided with the maintainer on 31 October 2026 (the
whole decision is in the generator's docs/roadmap.md, "The game, decided 31
October 2026"), and from step 11 on as decided on 6 November 2026 (below,
"The colony in the generated world"). Each step has its own tests and a lesson
in `docs/lessons/`.

| Step | What | Done |
| --- | --- | --- |
| 1 | Open an export; the map with the sprites; move and zoom; the main menu and the in-game menu | 31 Oct |
| 2 | The years run on: harvest, food, growth, ruin; Next year and Play; saving and loading | 31 Oct |
| 2b | The book of events, and a faction's own history (below) | 1 Nov |
| 3 | Trade | 1 Nov |
| 4 | Rulers, grievance and opinions (with your rules from history_rules.py) | 1 Nov |
| 5 | War and alliance | 1 Nov |
| 6a | Splits, merging and empires (and a rising town founding a faction) | 1 Nov |
| 6b | Feeding by tastes (a town fed by whoever holds it now), and drift | 1 Nov |
| 6c | Migration: colonies founded and ruins resettled | 1 Nov |
| 6d | The lore of the First Death: rulers age by their people's lifespan, and race opinions (lesson 04b; the undead come with the threats in step 9) | 1 Nov |
| 7 | Learning (paths as skills, hybrids) and capitals (offshoot paths not yet: OFFSHOOT_CHANCE is 0) | 1 Nov |
| 8a | Attunement's mark (marking, spreading, fading, rifts, prey, towns given up, blame) and the harvest ritual | 1 Nov |
| 8b | Great rituals in war: the strike, the dead and the mark; the crater does not reshape the land (decided 1 November) | 2 Nov |
| 8c | Offshoot paths: a faction that breaks away founding a path of its own, stances, a path's ritual factor | 2 Nov |
| 9a | The god of death (death sites, hidden metal and finds, beliefs, anger at digging) and her signs | 2 Nov |
| 9b | Named threats: lairs, waking and sleeping, moving, raids, rising; great rituals against a threat | 2 Nov |
| 9c | Happenings (spreading, striking, what lasts), tempers and eras; a faction's fertility in growth (left out until now) | 2 Nov |
| 9d | Chokepoints, part 1: needs, a shortage's effects the year after, embargoes and resentment, stand-ins, smugglers (and the history's contracts, sabotage and debased coin kept and traded by) | 2 Nov |
| 9e | Chokepoints, part 2: new supply contracts, sabotage, labour displacement, secrets, legitimacy, the tech leak, debased coin (every system of the generator's history is now in the game) | 2 Nov |
| 9f | Suspicion (the maintainer's idea): a shortage is blamed on near producers and regular traders, drawn by weight, in the generator and the game | 2 Nov |
| 10 | The chronicle as it happens: each era's most notable game events told in your sentences when the era ends (on the history's grid) | 2 Nov |
| 11 | Record the 6 November decisions: the design library (Reviews 26 to 28), the generator's roadmap, this plan | 6 Nov |
| 12 | The colony's clock and calendar, speed, stable IDs, seeded dice per system, the save and the autosave's timing (FP-01 but its schedule part, FP-07; lesson 12) | 6 Nov |
| 13a | Goods: content files (goods, recipes, everyday numbers) checked at start; inventories, claims, protected reserves and the ledger, every change once (FP-10, FP-05's ledger half; lesson 13a) | 7 Nov |
| 13b | People who carry and grind: workers, workshops and orders, haul and grinding jobs, workshops asking for what they lack, stop, resume and cancel; the save keeps the work (FP-02, FP-05; lesson 13b) | 7 Nov |
| 14a | The colonists' day: hunger, thirst, fatigue; the five schedule blocks (Standard Day); rations, the stand-in spring, bedrolls; urgent needs wait for a delivery in hand, critical ones do not; collapse and care, no death yet (FP-01's schedule part; lesson 14a) | 7 Nov |
| 14b | Who may do which work (kinds of work each colonist may do), why a job waits (for the player, a next step, a developer's trace); a put-down grinding keeps its progress (FP-03, FP-06; lesson 14b) | 7 Nov |
| 15a | Construction on a flat test ground: 1 m tiles and path-finding; walls, doors and floors of timber; construction orders planned before their materials exist, supplied, built and finished; reasons when one waits; pause and cancel (FP-04; lesson 15a). Library Review 32 decided where local terrain comes from: the generator, for founding sites pre-made in its export (step 17) | 7 Nov |
| 15b | Rooms (space closed in by walls and doors counts as indoors), stockpiles and emptying the carts, templates (a small house, turned or mirrored), the founders' arrival (3 founders, 60 timber, 30 rations, 50 wheat, a bedroll each; library Review 33), and the first-day test: the founders build their house and are housed on their first day (lesson 15b) | 7 Nov |
| 15c | Walking speed by what is underfoot (road and floor 100%, grass 80%, rough ground 55%) and by a colonist's legs (100% until body functions); roads (labour only); a well (2 by 2, used from one side, 200 litres a day; the stream stays until step 17); taking pieces down (half the materials back); two workplaces working on their own (library Review 34; lesson 15c) | 7 Nov |
| 16 | Save and reload of the whole loop (saved at every hour of two days and carried on, exactly as if never saved); a checksum and the content's fingerprint in each save (warnings on mismatch); written beside, read back, then moved into place, keeping one backup; the colony session that runs time and the morning autosave, reporting failures without stopping play (FP-08, FP-09; library Review 35; lesson 16) | 7 Nov |
| 17a | In the generator: a scale (a small world is 1,000 km across), and a local map of 256 by 256 m for each of up to 24 founding sites (free land, spaced apart, moved to water beside them, those with fresh water first), with brooks from a flow of 5 (library Review 36; the generator's lesson "Local maps") | 9 Nov |
| 17b | The founding on a local map: the export's founding sites and their maps read and checked (`src/World/LocalMap.cs`); the ground made from one (sand 70%, snow 60%, mud 50%; water cannot be walked or built on; trees and rocks are in the way); the founders arrive at its middle and drink from the bank nearest (the river, the brook, the lake), with 60 L of water in the supplies; rooms closed only by walls and doors, as Review 33 says; saves keep the ground as rows of letters (version 10; lesson 17b) | 9 Nov |
| 18a | The colony screen, to see it (library Review 38): the export's founding sites as numbered diamonds on the world map and in a list; founding a colony at one; its local map drawn in plain tiles with a symbol for each surface, trees and rocks, the carts, bedrolls and the drinking place, the colonists with their names; moving and zooming; pause, play and the speeds; the inspector for a tile or a colonist (`src/Colony/Inspect.cs`); saving and loading the colony, with its own autosaves (lesson 18a) | 9 Nov |
| 18b | The colony screen, to build (Review 38): the build panel (B); walls, doors and roads dragged in lines, floors and stockpiles in boxes, the well and the small house (R turns, F mirrors) with every tile previewed and the reason a tile cannot be used; the arrow keys and Enter as well as the mouse; the tile's commands with their keys (pause, resume, cancel, take down, move a bedroll, empty the carts, remove a stockpile; `src/Colony/Placing.cs`, `Inspect.Commands`); what waits and why (J), the developer's trace (F3); the interface size setting; the FP-11 checklist for the maintainer (lesson 18b) | 9 Nov |
| 19a | Water by its uses (library Review 37): the hygiene need, washing at a wash basin (9 L) or on a bank; the water barrel (100 L) and the wash basin (20 L), filled a 20 L load at a time from the nearest source; a river or lake with plenty, a brook's litres by the month, a well's own; in a cold biome's freezing months, frozen brooks, and an ice hole cut in a river or lake each morning; sources that only give (`src/Colony/Water.cs`); saves version 11 (lesson 19a). Cooking water waits for cooking | 9 Nov |
| 19b | Fouled water (library Review 37): rivers, lakes and brooks foul on their own dice (once in 60 days, 3–10 days), fouled water a good of its own that looks like water, mixing, signs seen at the water and told as news; the marks "boil first" and "do not drink"; boiling 10 L for a timber in 30 minutes; the upset stomach on its own dice (`src/Colony/Sanitation.cs`, `src/Colony/Health.cs`); saves version 12 (lesson 19b) | 10 Nov |
| 20a | The first playable's evidence: every scenario test named by its scenario (FP-01 to FP-10), run by one filter and recorded with its result in `docs/acceptance.md`; FP-07 and FP-08 again on a colony founded on a local map with water, fouling, a mark, boiling and illness (`tests/AcceptanceTests.cs`; lesson 20a) | 10 Nov |
| 20b | FP-12 measured: a profiler (`tools/Profile`) running five named scenarios (idle, hauling, arbitration, save, interrupted) with tick-time percentiles, path-finding counters, memory and save times, in `docs/performance.md`; path-finding found to be the bottleneck when many pieces are planned; the FP-11 checklist in `docs/acceptance.md` (lesson 20b) | 10 Nov |
| 20c | Path-finding about twice as fast with the same ways (a priority queue, and neighbours already done passed over), and at most 512 ways kept (the least lately asked for forgotten); measured again; FP-11 passed by the maintainer, and the PC's measurements, in the records (lesson 20c) | 10 Nov |
| | Library Review 39 (adopted 10 Nov): the first playable accepted on the minute clock; one tick is one game second, real time at ×1, speeds Pause, ×1, ×3, ×10, ×30, ×60 (chosen after a throwaway trial of three clocks) | 10 Nov |
| 21a | The second tick in the colony (library Review 39): a tick is a game second; walking is done every second towards where each colonist is heading, everything else on the whole minutes as before; saves version 13 (ticks in seconds, each colonist's heading); the screen keeps its old pace until 21b (lesson 21a) | 10 Nov |
| 21b | The screen on the second tick: the speeds Pause, ×1 (real time), ×3, ×10, ×30, ×60 on the bar and keys 1 to 5, each named with how long a day takes; the clock with its seconds; colonists drawn walking smoothly between two ticks (lesson 21b) | 10 Nov |
| 21c | Each colonist thinks on their own rhythm, every 2 to 7 seconds (`think_seconds`, drawn once, the first thinks spread out); an order is thought over the next second; work and personal tasks counted in seconds from when they began; loading and unloading 5 seconds each (`pickup_seconds`, `drop_seconds`); a finished job makes the workplaces ask again at once; the colony's own work (needs, asking, supplying) stays on the whole minutes; saves version 14 (lesson 21c) | |
| 21d | Every first-playable scenario again on the second tick (FP-08 saving at any second of the minute), and the performance scenarios measured again, with the slowest tick between the minutes and the time a tick has at each speed (lesson 21d) | |
| 22 | Asking for fewer ways: measured where the ways go (choosing jobs nobody can reach); areas, so a way that cannot exist is never searched for (the maintainer's choice over ranking by straight line or one search per colonist, which stay for later if needed); measured on several variations (lesson 22) | |
| 23a | Skills (design library: Skills, Traits and Knowledge Progression; R21-08): Construction (all building) and Food preparation (grinding, boiling), proficiency 0 to 100 shown as ranks; work goes faster or slower by it (with illness); founders drawn with differing skills; saves version 15 (lesson 23a) | |
| 23b | Learning by practice: each piece, recipe and boiling has a challenge, and work teaches most above the colonist, nothing well past them (easy work cannot make a master); aptitude drawn for founders, hidden until 8 hours of practice; decay after a fortnight without practice, never below half the best; three times as fast back up to one's best; saves version 16 (lesson 23b). With it: tests that a piece left half built is finished by another from where it was | |
| 24a | The hybrid clock (library Review 41): ×1 runs 24 ticks a real second (`Calendar.TicksPerRealSecond`), a day lasts an hour; speeds Pause, ×1, ×2, ×3, ×5 (keys 1 to 4), at most a real second at ×5 in a frame; walking, loading and deciding written in real seconds at ×1 (`walk_m_per_real_second` 1.2, `pickup_real_seconds` and `drop_real_seconds` 5, `think_real_seconds` 2 to 7) and turned into ticks once; each colonist's action deadline kept apart from their decision deadline: a wake-up gets on with the work (a timed step ends on its tick, worked out from the work left at their pace; arriving wakes them the tick after), only a think chooses work; loading carries straight on into carrying; an illness showing or ending and a need turning critical wake them; saves version 17; the speed test (lesson 24a). The tests keep the old pace until 24b | |
| 24b | Balanced for the 60-minute day (measured first: the first-day house stood at 15:54 and the carts were emptied the next morning; the maintainer chose faster building): every piece's work two thirds of before (wall 30 minutes, door 45, floor 10, well 160); the first-day scenarios on the content as shipped (house 14:06, carts emptied that day); tests read work minutes from the content; the FP evidence again; the profiler shows ×5: sustained speed, the simulation's share of a core, slowest tick and frame, beside Review 41's provisional thresholds; runs in the cloud and on the maintainer's PC, all within; the thresholds approved as they stand and binding (the maintainer, 12 November) (lesson 24b) | |
| 23c | Interest (the maintainer, 12 November: job choice only, shown openly): founders draw for each skill whether they enjoy it (30%) or dislike it (15%), on dice of their own; work offered first to those who enjoy it, then to those who do not care, last to those who dislike it: never a refusal, never faster or better; the inspector says "enjoys it" or "dislikes it" on the skill's line; saves version 18 (lesson 23c) | |
| 25a | Free time (library Review 42, Daily Life §11.1): the Recreation and Social needs (slow, never interrupting); free-time activities as content (leisure.json: nature walk, sky gazing, sitting by the water, resting in the sun, practising work they enjoy, wandering about the camp); chosen at a think in Recreation or Flexible Time on dice of their own, by need, interest (founders now also draw broad interests: nature, the sky, company), distance and variety; eased only while at a stop, never on the way; ended cleanly by the end of the block, a need, an order or a collapse, its spot let go, and not offered again for an hour; the inspector says what they are doing, their free-time needs and broad interests; saves version 19 (lesson 25a) | |
| 25b | Talk (library Review 42, R42-C03): talking is a free-time activity in company; the one asked must be free (their free time, nothing urgent, not busy or on their way) and agree on dice of their own (more likely lonely or fond of company); one talk, one topic, one end, up to four, joined by others nearby; leaving leaves it to go on with two, or end; recorded once, kept for the relationships to come; topics from what they have lived (pieces built, someone visibly ill, a collapse, the journey here, their wants, work and interests they enjoy, dusk and dark) and everyday ones, all content; speakers take turns showing it in a bubble; saves version 20 (lesson 25b) | |
| 25c | Between jobs (library Review 43, adopted 13 Nov 2026): in Work hours with no job commitment and no work they may take, a colonist idles near their work area (where they last finished work, or else the nearest store or workplace), easing nothing; after an uninterrupted 30 minutes (reset only by starting work or the end of the Work block) they may take free time within 25 m of it at half its easing; a job added or put down is offered at once to those between jobs through the usual allocation, and only the one who gets it stops; the inspector says "between jobs"; saves version 21 (lesson 25c) | |
| 25d | Gathering places (library Review 42, Daily Life §11.1 "Places and time"; the maintainer's choice: talks only, marked by dragging an area): an area the player marks, as a stockpile is, from the build panel; with one within reach of both, a colonist asking to talk meets the one asked there, the talk beginning once both are there; the one asked agrees more readily (+0.2) and a talk there draws more (×1.5), both content; a talk under way there is joined first; the inspector names it and removes it (G); time of day was already built in 25a (`when`); saves version 22 (lesson 25d) | |
| 26a | The inspector (the maintainer's UI plan, docs/ui-plan.md, phase A, UI-01; the plan kept in this repository, decided 13 Nov 2026): the inspector no longer reserves the right side; a panel over the map, shown when something is picked, compact for a colonist (doing, schedule, the needs not fine, lacking, unwell) with More/Less (M), hidden with × or I keeping what is picked (a tab brings it back), Esc lets go of what is picked (lesson 26a) | |
| 26b | The UI plan's phase B (UI-02): the colonist's card in the inspector, in groups: name, status in a few words (from the colony's own state) and schedule; doing; what needs seeing to (lacking, unwell); needs as bars of how pressing (deficits: a fuller bar a more pressing need, with the number and word); skills and interests, where and carrying behind More; the developer's trace with F3; the inspector in the "Warden's Ledger" look (the maintainer's visual direction: docs/ui-plan.md 5a, src/UI/Ledger.cs) (lesson 26b) | |
| 26c | The UI plan's phase C (UI-03): why a colonist is doing what they do (`Work.WhyDoing`), from the colony's own state, as the player's words, what would help and the developer's trace (FP-06); between jobs told apart: no work, only paused work, a planned building waiting (its own reason: nobody can reach it, materials), work they are not allowed, work out of their reach, the work they may do taken by others; on the card under Doing (ⓘ, its tooltip and More show what would help; F3 the trace); work that waits already had its reason (Waiting, J) (lesson 26c) | |
| 26d | The UI plan's phase D (UI-04, UI-05): the picked colonist and tile marked in brass with a dark edge; the colonist or tile under the mouse lightly marked, with a short tooltip (who and what they are doing; what is notable on a tile), not while building or over the panels; alerts at the map's top right (`Inspect.Alerts`, from the colony's state: collapse, a critical need, unwell, lacking, no food left free, buildings held up, one per reason), most serious first, at most five, each once while its condition holds, new ones marked, × to put one away until it clears, a click goes to it (lesson 26d) | |
| 26e | The UI plan's phase E (UI-06): the founding sites' list and the world map's markers picked together | |
| 27a | The trees drawn as the adopted v3 compact pictures (Vegetation Art Standard v1.1, adopted 14 Nov 2026; `assets/vegetation/` with its manifest: foot, crown line, crown bounds), from 16 screen pixels a tile up; about one tree tile in three a conifer, by a fixed sum of the tile's numbers (`TreeArts.KindAt`; the maintainer's choice: the simulation keeps "tree"); colonists stay drawn on top (depth sorting comes with canopy fading in the colony, later); the triangles kept for further out and if the pictures can't be loaded | |
| 27b | Canopy fading in the colony (the adopted Forest Visibility and Canopy Occlusion specification v1.3; the maintainer's choice: fading and the basic settings, 14 Nov 2026): colonists drawn among the trees by depth, a crown covering whoever is behind it; the crowns in front of the picked colonist and of the one under the mouse fade whole, trunks solid, together hiding no more than the setting (45 %); rings, names and talk above the leaves; fades in real seconds; the bar's Trees button and holding V see through every crown; the settings (fade, see-through, Reduced Motion) are the player's, not the save's. `-- --bench` measures the colony's drawing against the budget (the maintainer: 60 frames a second in the densest forest view) | |
| 27c | The colony's drawing within the budget (60 frames a second): the specks of rough ground, sand and salt water drawn as small squares, not circles (the maintainer's choice, 14 Nov 2026: at 16 px a tile they took about 10 of 11 ms of drawing); the zoom rounded to a thousandth before the thresholds, so a camera at 15.99999 px a tile still shows the tree pictures | |
| 28a | Felling trees (library Review 44, adopted 14 Nov 2026: D1 A, D2 C, D3 A, D4 C): the player marks trees with the build panel's Fell trees (a box; Leave trees standing unmarks a box) or F on a tree's tile (X leaves it standing); a felling is a project like a building, worked from beside the tree by someone allowed the new kind of work "fell" (the new Forestry skill: pace and learning, challenge 20); 30 minutes at the usual pace; felled, the tree is gone (no stump, no regrowth), the tile is open ground and 4 timber lie there, made once in the ledger, then carried to a store; kinds of tree are content (construction.json "trees": yield and minutes); paused it keeps its progress; marked trees show a notch, lying goods a stand-in pile (logs) until Review 45's pictures; the ground picture is painted again after a felling; saves version 23 (lesson 28a) | |
| 28b | Timber into lumber (library Review 44: D5 C, D6 C, D7 A, D8 B): lumber (3 kg, 4 L); the sawhorse, a one-tile workplace, and its recipe, 1 timber into 2 lumber in 20 minutes, by the new Carpentry skill (the 4 kg lost leave the colony's goods); doors 6, floors 2, water barrels 6 and wash basins 4 lumber, with a quarter less work (34, 8, 30, 15 minutes); walls and the well stay timber, and timber the fuel; the founders bring 50 timber, 20 lumber and a sawhorse, set up two steps east of the carts (founding.json "workplaces"); a colonist carries 8 lumber or 2 timber; the inspector shows a workplace's order, what it has at hand and has made, and orders 5 more (O) or stops (S); the first-day house still stands on the first day (lesson 28b) | |
| 29a | Command (library Review 46, adopted 17 Nov 2026; Daily Life §14.4): select colonists by a click, a dragged box or Shift-click; the Command button puts them under command (they drop job and free time and stand; nothing for themselves; work keeps its progress), the same button releases them, Release all on the counter; a right click sends them, spread over free tiles, "Can't reach that." if nobody can; hunger, thirst or fatigue at the command limit (needs.json `command_limit`, 85) ends command with a notice; a brass pennant and name plate, the pennant on their bar button, "Under command (since 08:14)" in the inspector; saved (save version 25) (lesson 29a) | |
| A1 | The asset preview (the maintainer's asset prototype v0.2, 14 Nov 2026): `src/UI/AssetPreview.tscn`, a test bench run on its own, not part of the game: the prototype pictures (`assets/prototype/`, imported by Godot) beside today's shapes, zoom 16/32/40/64 and the wheel's steps, nearest or smooth filtering, pixel snap, anchors, a grid, trees and colonists drawn by where their feet are, a walking colonist; no colony or simulation touched (lesson A1) | |
| A1b | The vegetation prototype v0.3 (14 Nov 2026) in the asset preview as a second tree set, v0.2 kept (`assets/prototype-v0.3/`): T switches the set, V the variant, Y the age; a v0.3 tree's foot at its picture's bottom middle; still nothing of the game touched | |
| A1c | The vegetation prototype v0.4 (14 Nov 2026) in the asset preview as a third tree set (`assets/prototype-v0.4/`): T cycles v0.2, v0.3 and v0.4; the game untouched | |
| A1d | The vegetation prototype v0.5 (14 Nov 2026) in the asset preview as a fourth tree set (`assets/prototype-v0.5/`): T cycles v0.2 to v0.5; the game untouched | |
| A1e | The vegetation prototype v0.6 (14 Nov 2026) in the asset preview as a fifth tree set (`assets/prototype-v0.6/`): T cycles v0.2 to v0.6; the sets from v0.4 on loaded by one loop; the game untouched | |
| A1f | The vegetation prototype v0.7 (14 Nov 2026) in the asset preview as a sixth tree set (`assets/prototype-v0.7/`): T cycles v0.2 to v0.7; only its name added to `Sets`; the game untouched | |
| A1g | The vegetation prototype v0.8 (14 Nov 2026) in the asset preview as a seventh tree set (`assets/prototype-v0.8/`): T cycles v0.2 to v0.8; the game untouched | |
| A1h | The high-detail vegetation experiment v1 (14 Nov 2026) in the asset preview as a separate option (`assets/prototype-hd-v1/`): T goes on past the sets to it, H shows it at full or half size; v0.8 stays the approved baseline; the game untouched | |
| A1i | The high-detail vegetation experiment v2 (14 Nov 2026) in the asset preview (`assets/prototype-hd-v2/`): H switches an experiment between its compact pictures (v2) or half size (v1) and full size; W fills a 120 × 68 test wood (every fourth, every other or every tile) and shows the drawing (CPU) and rendering (CPU, GPU) time a frame; v0.8 stays the approved baseline; the game untouched | |
| A1j | The high-detail vegetation experiment v3 (14 Nov 2026) in the asset preview (`assets/prototype-hd-v3/`): one more entry in `Experiments`; T, H and W as for v2; v0.8 stays the approved baseline; the game untouched | |
| A2 | Canopy fading, prototyped in the asset preview (the adopted Forest Visibility and Canopy Occlusion specification v1.3, Experiments A to C of its §10.2): on the colony's trees (T's last option, where the preview now starts), the crowns in front of a colonist under the mouse or picked (click, Shift-click, Esc) fade whole, trunks solid (crown line); over each one the crowns together hide no more than the cap (45 %, - =; each crown's share, the smallest for a crown in front of several: `Canopy` in src/Colony, with tests); brass corners above the leaves; fades in real seconds (0.15 s down, 0.15 s held, 0.3 s back; R Reduced Motion); manual foliage mode (M, hold N; 9 0); O fading off and on. Not in the game yet | |
| A2b | A benchmark run of the asset preview (`-- --bench [file]`, the maintainer's choice, 14 Nov 2026): v0.8 and the colony's trees, the test wood empty and at each density, fading off and on with the wood's six colonists picked; vsync off, 60 frames to settle and 300 measured; averages of `_Draw` (CPU), rendering (CPU, GPU) and frame time, and the slowest frame, as a Markdown table to the console and a file; then it quits (the Forest Visibility specification v1.3, Stage 4) | |
| A3 | A resource test in the asset preview (the maintainer, 15 Nov 2026): the resource asset library TEST v0.1 (piles and containers: timber, lumber, crate, barrel, stone, rubble, coal, iron ore, copper ore, grain, flour, harvested crops, vegetables, fruit; small, medium, large, full) shrunk ahead of time to 32 and 64 pixels a tile (the first package's names corrected, edge fragments removed), on a board beside the fields, on grass and on dark ground, with a v3 tree and a colonist for scale; K goes there, J switches the size (lesson A3) | |
| A3b | The resource test grows (the maintainer, 15 Nov 2026): batches 4 to 6 (bricks, clay, cut stone, mortar, sand; copper, bronze, iron and steel ingots, tools; sacks, baskets, shelves, timber rack) on the board, 28 kinds in all; the refinements of batches 2 and 3 (TEST v0.2: stone, loose grain and flour, vegetables, fruit) shown in place of v0.1's with L; lesson A3 gains the build and import commands (lesson A3) | |
| A3c | TEST v0.3 on the resource board (the maintainer, 15 Nov 2026): empty containers (basket, sack, shelves, timber rack) and the cleaned-up mortar; the contents apart (grain, flour, timber, lumber, vegetables, fruit, tools); and the contents laid over the containers, without masking, to see what layering would need; U peels off the white outline the package's pictures came with (lesson A3) | |
| A3d | The resource library's release candidate (v1.0 RC) on the board (the maintainer, 15 Nov 2026): its new pictures only (143 of its pictures are the earlier sets'): four sizes of clean mortar, cooler steel, and the containers in three layers (the empty container, the contents, the front piece), with a row without the front to compare; batch 1's names are still swapped in the RC (lesson A3) | |
| A3e | The first pictures of the peoples (Peoples Batch 1, TEST v0.1; the maintainer, 15 Nov 2026): the eight peoples at 48 × 48 and 64 × 64, both drawn 1.5 tiles across so the 64 shows more detail, not a bigger person; with a v3 tree and the prototype colonist for scale, on grass, dark ground and snow, and among trees (Q, Z; lesson A3) | |
| A3f | A 32 × 48 human (the maintainer, 15 Nov 2026) in the people patch: drawn at 32 px a tile like the prototype colonist, left of it on each row (lesson A3) | |
| A3g | Style C's human at 32 × 48 and 48 × 72 (the maintainer, 15 Nov 2026), both 1 × 1.5 tiles, right of the colonist on each row of the people patch (lesson A3) | |
| A3h | The character resolution trial (the maintainer, 15 Nov 2026): style C's human at 32 × 48 and 48 × 72, at most 48 colours, both 1 × 1.5 tiles, after style C's first two in the people patch (lesson A3) | |
| A3i | Clothing layers to judge (the maintainer, 16 Nov 2026): the clothing-layer trial's bodies, own outfits, a green tunic and blue-grey trousers for the human, dwarf and halfling, drawn in layers on grass, dark ground, snow and among trees (C; lesson A3). Not adopted | |
| A3j | The asset preview tidied (the maintainer, 16 Nov 2026): trees v0.8 and the colony's only (T), H, V and Y gone; the resource board shows the newest picture of each kind from one folder (`assets/prototype-resources-final/`), L and U gone; the people patch (Q, Z) gone, the adopted three stay in the clothing patch. Base Body Trial 01's bald male and female in the clothing patch, bare and in Human v5's clothes (C; lesson A3). Not adopted | |
| A3k | The appearance trial (ChatGPT's handoff "Human appearance and garment fitting", sent by the maintainer, 16 Nov 2026): in the clothing patch, each garment's picture looked up for the figure's build (`Wardrobe` in src/Colony, with tests), a missing fit not drawn but marked in red and named in the panel, an empty slot silent; the base bodies' skin recoloured on load through the trial's masks (`Appearance.Recolour`, with tests), S switching to a darker test skin; clothes never recoloured. No colony or save fields (C, S; lesson A3). Not adopted | |
| A3l | Style I in the preview (ChatGPT, relayed by the maintainer, 16 Nov 2026): the dressed-only trial, revision 3 (`assets/prototype-style-i-v0.1/`), male and female in their eight outfits (wrap or short, rust or blue, copper or ash) beside the clothing patch, garments checked only on their own build; their skin shifted by position from `skin_shades.json` (`Appearance.Shift`, `SkinShades.Read`, with tests) beside the base bodies' colour swap; S switches both (C, S; lesson A3). Not adopted | |
| A4 | Style I humans in the colony (the maintainer, 16 Nov 2026, from ChatGPT's handoff): colonists drawn as Style I figures (1 × 1.5 tiles on their feet, depth among trees) from 16 px a tile, circles further out; the build by the colonist's number (odd female, even male), everyone in the starter outfit (wrap, rust trousers, boots, copper hair); a collapsed colonist lies greyed; rings flat round the feet, names over the head; a click on a figure picks it (`Inspect.WorkerUnder`, with tests). One loader for preview and colony (`StyleIArt`). The preview drops Human v5, the bald base bodies and the prototype colonist; dwarf and halfling stay. No simulation or save change. Not adopted (lesson A4) | |
| 26e | The Schedules and Work panels (the maintainer, 16 Nov 2026, after ChatGPT's mockups): Schedules (Alt+S): each colonist's template, the 24 hours as lettered cells with the hour marked; a template editor (paint blocks, Apply/Discard, copy, delete when unused); Standard Day protected, copy to change; colony templates saved (save version 24). Work (Alt+W): allowed/forbidden per colonist and kind of work, row and column switches, immediate. Changes take effect at the next tick, work kept (lesson 26e). After Codex's review: the open template keeps its unsaved changes when clicked, renaming switches on Apply/Discard, only the five blocks and ids written `colony_<n>` are accepted | |
| | Then: personality and convictions (with the first fighting or weapon-making); basic healthcare; the colony joins the world's years; the Wardens' war, peace, path and rituals; the legacy number; losing when the Wardens fall | |

For each step, the generator adds what that system carries from year to year
to the export's `"continue"` (its docs/export-format.md).

## A faction's history (maintainer, 31 October 2026)

One book of every event, and clicking a faction (its row in the list, or one
of its towns on the map) opens the same book with only the entries that name
it, under a card with its path, ruler, belief, government, capital, people
over time and where it came from. One list of events, two ways to read it; the
game's own years add to the same list. Events carry the factions they concern
by number, and the export's events the chronicle's sentence where it tells
them; the game's own events show their plain text until their era ends and the
chronicle tells them (step 10).

## The colony, decided (maintainer, 1 November 2026; its order replaced on 6 November)

The long-run goal is a colony game inside this world (the maintainer's
concept: `docs/concept/Foundation_Game_Concept.md` and
`docs/concept/Prototype_Design.md`): the Wardens' seat played up close, with
colonists, a surface and layered underground, physical logistics and
production chains, while the world simulation of steps 2 to 10 runs the
factions around it (neighbours, caravans, wars, raids), a year at a time.

**First the world game, then the colony.** Steps 5 to 10 and the Wardens are
built as planned; the colony prototype starts on top of them. *(Replaced on 6
November: steps 5 to 10 are built; the colony comes next and the Wardens'
decisions after it. See below.)* Weighed and set
aside: the colony replacing the world game (the world a frozen backdrop), and
the colony first.

What the colony will need that the world does not have yet, to plan for then:

- A **local map** for one region of the world map, generated from
  that region's height, biome, water and geology (by the generator, for
  founding sites pre-made in its export: decided 7 November, step 17), seeded from the world's two
  seeds and the region's place, so the same site always gives the same ground.
- **Underground layers** made from the region's geology (mines, caves, metal,
  volcanoes), as the generator has no strata.
- **Materials** for the colony (ores, elements, products) beside the world's
  abstract goods per 1000 people, with a mapping between them (a generator iron
  mine gives the colony an iron ore deposit).
- **Two clocks**: the colony runs in days and seasons; the world around it a
  year at a time.

## The colony in the generated world (maintainer, 6 November 2026)

The maintainer wrote a design library for the game, outside this repository:
`D:\Zethrel-Github-Projects\._MASTER_Wardens_Reckoning_Design`. Its canonical
documents are listed in its `Canonical_Document_Manifest.md`, and every change
to it goes through its own change control (a review with snapshots, diffs and
hashes, adopted only on the maintainer's word). It now holds the decisions
below (Review 26, Master Architecture "Review 26").

- **Option A: the library is the game, built on what exists.** The generator
  makes the world and its history; this repository's `src/Sim` plays that
  history on as the **regional tier**, for every faction but the player's;
  a new **colony tier** (`src/Colony`, plain .NET like `src/Sim`) runs the
  player's settlement as the library describes: colonists with needs and
  schedules, a 336-day calendar, tiles and underground levels, goods that are
  carried. Godot stays in `src/UI` only. Weighed and set aside: two separate
  games, and starting the colony afresh without the world.
- **The start**: a new Warden settlement. A random assortment of colonists
  arrives at a spot the player chooses in the generated world, with supplies
  they brought to found it. How many, and which supplies, is open.
- **The lore stays**: the Wardens' belief is Death's vision (the generator's
  docs/world.md). The endings stay: endless, the legacy number, lost when the
  Wardens fall.
- **The local terrain** (tiles and underground around the colony) comes from
  the generator (decided 7 November, library Review 32): its export pre-makes
  local maps for a list of founding sites, and the player chooses among them
  (players have no Python when founding). Built at step 17; until then the
  colony stands on the flat test ground of `content/construction.json`.
- **Steps 12 to 16** build the library's first playable: its scenarios FP-01
  to FP-10 (in `Review_25_Final_Baseline/First_Playable_Acceptance_Criteria.md`)
  as tests. A scenario counts only when its test has run and passed. FP-11
  (accessibility) and FP-12 (performance) are checked along the way, by the
  maintainer in Godot's window where a person is needed.
- **The first playable needs no world**: the colony is joined to `src/Sim`'s
  years after step 16. How the two tiers exchange state, and how often, is
  decided then.
- **The Book**: it shows the whole history, which is the world's truth. In the
  library's terms it is a developer's view; the player's own view of the
  history (only what the Wardens know) comes later.

The concept notes in `docs/concept/` are the earlier version of these ideas;
where they differ, the library is the one that holds.
