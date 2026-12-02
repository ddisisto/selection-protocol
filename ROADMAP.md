# Roadmap

**Purpose:** Direction, phases, open questions and decisions. The single place to look for "what next and why". Issues are reserved for bugs and discrete units that warrant their own record (see [CONTRIBUTING.md](CONTRIBUTING.md)).

---

## The Problem

Asking a viewer for immediate active engagement is never reasonable. Cheap engagement (TwitchPlaysX) works only with a well-known basis or goal to draw early adopters; lacking that, there has to *be something there* to watch for a while first.

The original design failed this: every event was vote-driven. With no viewers, a round expires, X wins, the camera sits on one bibite. Nothing happens.

**The test:** the stream has to be something *I* want to just watch, for any length of time, without interacting - while seeing directly when others do.

## The Direction

Two pieces, each useful alone:

1. **A perpetual simulation with its own narrative arc.** Based on the official Bibites Battle Royale finale (Leo Caussan), but cyclic instead of ending in a single winner. Seasonal Red Death collapse and fertility-bound rebound; two worlds that periodically conjoin and split. Viewer actions perturb it; they never drive it.
2. **A species-level phylogenetic tree** ([cladoscope](../cladoscope), separate repo) as both the on-stream summary and an independently explorable view - and the control surface where actions and their results land.

## Principles

- **Watch-first.** Every phase must be watchable on auto before interaction is layered on.
- **Species are the characters.** Individuals are transient; the narrative (extinctions, last survivors, comebacks, migrations, rivalries) lives at species level.
- **Thin mod.** The game is due a full rewrite ("Biome", 10-100x faster; announced in the finale video for "late spring"). A mod hooking internals has a shelf life. Keep game-side code to primitives (set setting, load/save, query); keep logic in Python and data in portable formats (saves, event logs) that outlive a game version.
- **Fail-fast**, DRY, server-authoritative - unchanged (see [CLAUDE.md](CLAUDE.md)).

---

## Phases

### Phase 0 - Restore control (done, 2026-12-02)

- [x] BepInEx 5.4.23.6 (linux_x64, Mono) installed in game dir; mod builds unchanged against game 0.6.3.1
- [x] All mod endpoints verified (kill/lay not exercised on a live target)
- [x] Flask server connects to mod
- [x] Tournament archive inspected; `finale_1sec_in.zip` loaded and running
- [x] Save format and programmatic load path identified (see [Reference](#reference))

### Phase 1 - One world, on auto

Goal: the tournament map running perpetually, watchable for an hour unattended.

- [x] World primitives in mod (`mod/WorldApi.cs`): `/world/state`, `/world/save`, `/world/load`, `/scenario/start` (fresh start, templates spawn as defined)
- [x] Settings endpoint: `GET/POST /settings` by key via the game's own `SettingsReferenceParser` (scenario, independent and `Zone(id).x` keys); rejects out-of-range rather than clamping. `/settings/changers/clear`.
- [x] Seasonal Red Death driver (`src/seasons.py`): creep → hold → retreat → rest, keyed to sim time mod period (survives restarts, speed-independent); interpolates on radius; logs JSONL to `logs/`
- [ ] Tune season: watch accelerated runs, settle shape and timings (see Open Questions)
  - Run 1 (2026-12-02; 600/120/120/360 sim-s, fill 0 <-> 0.92): pop 120 -> 976 at fill 0.6, -> ~650 by end of hold (-33%), then 777 -> 1732 during 6 min rest. Collapse to 0.92 is mild; the outer map is void, food is central. Sim slows to ~0.5x by ~1500 bibites. Game was then SIGTERMed by `earlyoom` (RSS 3.8 GB, swap exhausted) - memory, not a crash.
  - Run 2: fill 0.85 <-> 0.98 (food zones are untouched below ~0.66, so the cycle starts where it bites).
- [ ] `/world/state`: per-species counts, pellet count / biomass (needed to read a run and judge rebound source)
- [ ] Verify rebound is fertility-bound: pellets do not spawn beyond `safeRadius`; confirm regrowth after retreat comes from zone fertility, not stored biomass. Adjust start conditions if the map pre-loads biomass.
- [ ] Default camera: fit the safe zone, shrinking with the Red Death (upper bound). Zoom-to-bibite comes later.
- [ ] Data capture: periodic snapshots (save files) and/or an event stream (births, deaths, speciation) sufficient to build the tree.
- [ ] Compute guard: swarm species (e.g. Oyster's Revenge) can blow up population. Collapse cycle is the natural cap; confirm it suffices. Memory is the binding limit (~2 MB/bibite RSS at 1700; 16 GB host).

**Done when:** I leave it running and keep coming back to look.

### Phase 2 / 3 - Tree, then twin worlds (order open)

**Tree (cladoscope integration)**
- Species tree from `speciesID`, `gen` and `speciesData.json` (snapshots first; live event stream later)
- Live growth via `tree.add` + `refresh()`; newest leaf remembered
- On-stream: summarised and zoomed. Standalone: fully explorable at any time.
- Events (collapse, conjunction, mitosis, extinctions, viewer actions) annotated on branches
- Shared view state across overlay and standalone needs a server relay (cladoscope `Memory` is client-side)

**Twin worlds**
- Two game processes, one rendered at a time (OBS scene switch); Python orchestrates both
- Each world has its own Red Death frequency, differing and shifting
- A world at minimum size is ineligible for render until the other catches up
- **Conjunction:** both at minimum → pause, save both, merge saves, load merged world into one process; the other idles
- **Mitosis:** merged `total_pop` crosses threshold → save, split, load each half into its own process
- **Blue World / Green World:** `preventBluePheroProduction` / `preventGreenPheroProduction` per world. Red stays reserved for the Red Death in both.
- Later: differential pheromone cost per world instead of hard disable (needs mod patch)

### Phase 4 - Viewer actions

- Actions as perturbations: `collapse`, `resist`, others TBD
- Existing vote pipeline (bot → SocketIO → vote manager) carries over
- Actions and outcomes visible on the tree
- Naming rights move from individuals to branches ("your species split off in conjunction 14 and is still alive")

### Later

- Zoom-to-bibite camera (individual's size as lower bound); prior camera work (#39-#49) informs this - see Known Issues on lost commits
- Auto-detected narrative milestones (extinction, last member, comeback from 1, biome migration, oasis takeover, rivalry) feeding tree, overlay and chat
- Overlay in HTML vs in-game (#34)
- Server owns the game process lifecycle (#26)

---

## Open Questions

- **Mitosis split rule:** by position (geography persists; species sensing both pheromones gain across cycles) or by species (cleaner, artificial)?
- **Multiplayer "realms":** announced as connecting multiple simulations. If shipped and scriptable, could replace save-merge conjunction. Check current availability.
- **Biome rewrite timing:** how much mod investment before it lands? Keep mod thin regardless.
- **Season shape:** linear, sinusoid, or asymmetric (slow collapse, fast retreat)? "Natural frequencies" per world - fixed ratio, drifting, coupled?
- **Starting state:** tournament `finale_1sec_in.zip` as-is, or regenerate from scenario templates with lower initial pellet load?
- **Mutations:** tournament has `preventMutations=true`. A perpetual run with a meaningful tree needs mutations on.

---

## Decisions

| Date | Decision | Reasoning |
|------|----------|-----------|
| 2026-12-02 | Roadmap over issues for direction | Solo + Claude workflow; 51 issues were mostly discussion and polish, and didn't protect against unpushed work |
| 2026-12-02 | Twin worlds as two processes, conjunction via save merge | Render-one-at-a-time and compute saving come free; discrete, inspectable, fail-fast; saves double as tree data |
| 2026-12-02 | Thin mod, logic in Python | Biome rewrite will break internal hooks |
| 2026-12-02 | Seasons driven from Python at runtime, keyed to sim time | Scenario ramps don't load in this game version; per-world frequencies and viewer actions need runtime control anyway |
| 2026-12-02 | Red reserved for Red Death | Matches tournament (`preventRedPheroProduction=true`); detection is a real selection pressure |

---

## Known Issues

- **Lost camera work:** #42, #47, #50, #51 closed citing commits `993c796`, `eba249b` (`DynamicCameraController.cs`, `Config.cs`) that were never pushed. Recover from another machine or treat as lost.
- Bare `curl -X POST` to the mod gets 411; send `-d ''` (`mod_client` always sends a body).
- Legacy handlers in `ApiHandlers.cs` duplicate the main-thread dispatch that `WorldApi.OnMain` centralises; migrate when next touched.

---

## Reference

### Launching

```bash
# Steam launch options for The Bibites (app 2736860):
./run_bepinex.sh %command%

# Or from shell (Steam must be running):
cd ~/.local/share/Steam/steamapps/common/The\ Bibites && SteamAppId=2736860 ./run_bepinex.sh
```

- Game: 0.6.3.1, Unity 6000.0.44f1, Mono. `~/.steam/steam` → `~/.local/share/Steam`.
- .NET 8 SDK at `~/.dotnet`; ilspycmd 9.1 (newer needs newer SDK).
- Saves: `~/.config/unity3d/The Bibites/The Bibites/Savefiles/`

### Tournament Archive (`Finale_Archive.zip`, gitignored)

- `Battle Royale Tournament - Full Map run.zip` - scenario: settings + 24 templates, randomised spawn
- `finale_1sec_in.zip` - concrete initial state (t=1.57s, 125 bibites)
- `finale_run_final.zip` - original end state (t=21436s, 11 bibites)
- `autosaves/` - 319 saves of a re-run
- `champion/`, `qualified_submissions/` - templates

### Save Format

Zip of UTF-8-BOM JSON (Windows backslash paths, load fine on Linux):
- `settings.bb8settings` - 82 keys: scalars `{"Value":x}`, plus `materials`, `zones` (64), `bibites` spawn rules, `settingsChangers` (timed linear ramps), `zoneGroups`
- `scene.bb8scene` - version, counts, `simulatedTime`
- `bibites/bibite_N.bb8` - transform, genes (`tag`, `speciesID`, `gen`), body, brain
- `eggs/egg_N.bb8`, `pellets.bb8scene`, `pheromones.bb8scene` (R/G/B strength + heading)
- `speciesData.json` - species records, active list, next ID
- `data.bin` - binary stats/logger
- `templates/`

### Load Path

- `ManagementScripts.GameManager.StartGame(path)` - static, reloads Main scene (works from menu)
- `SaveController.Instance.LoadWorld(path)` - in-place in a running sim; preferred for `/load`
- `/world/load` uses `GameManager.StartGame(path)` (full scene reload, same as the game's autosave-reload)
- `PauseAfterLoad` user setting applies (turned off)

### Red Death

`SimulationScripts/Events/RedDeathBloomManager.cs`
- `redDeathFill` (0-1, fraction of map claimed): `safeRadius = shadeEnd * sqrt(1 - fill)`
- Damage in rim: `redDeathBaseDamages` (0.25), ramping by `redDeathDamageVelocity` (0.075) per tick; pellets lose mass
- Red pheromone ring emitted just inside the edge; `Pherosense.cs` injects an outward red signal within sensing distance of `safeRadius`
- `Zone.cs` stops spawning pellets beyond `safeRadius`
- Tournament ramps: 0→0.66 (0-1800s), →0.858 (→7341s), →0.96 (→12345s), →0.99 (→18000s), →1.0 (→36000s)
- All settings on `ScenarioSettings.Instance`, writable at runtime
- **Ramps do not run in 0.6.3.1.** The tournament (0.6.2.1) used old-format `settingsChangers` (Linear, startTime/period). 0.6.3 replaced them with spline changers, and `SerializationHelper.DeserializeScenario` only loads changers from files >= 0.6.3.3 - above the game's own version. Loaded tournament saves keep their Red Death frozen at the saved fill (verified: 60 sim-s, no change). Hence the Python driver.

### Tournament Insights (from finale video)

- Pheromone crosstalk: species using green for internal signalling are confused where others blanket the area in green - the conjunction mechanic exploits this deliberately
- Void as refuge: comebacks (Shrek, Modi, Best 33) mature in empty space and return. Shrinking removes this; seasonal rebound restores it.
- Food arrives in pulses even without seasons; different species benefit each time
- Narrative structure: setup → early chaos → status quo → pressures → narrowing → final N → showdown. Species have names, backstory, eulogies.
