"""
Seasonal Red Death driver.

Drives redDeathFill through a repeating cycle keyed to *simulated* time, so the
season is independent of sim speed and of this process restarting: the phase is
always (sim_time + offset) mod period.

Cycle:  creep (open -> closed) -> hold (closed) -> retreat (closed -> open) -> rest (open)

Interpolation is on the safe radius fraction, not on fill, so the rim moves at a
steady visual pace (safe_radius = edge * sqrt(1 - fill)).

Usage:
    python -m src.seasons --creep 1800 --hold 300 --retreat 300 --rest 600
    python -m src.seasons --start-scenario "<abs path to scenario zip>" ...
"""

import argparse
import json
import math
import time
from dataclasses import dataclass, asdict
from pathlib import Path

from src.mod_client import ModClient, ModError, ModTimeoutError

FILL_KEY = 'redDeathFill'


@dataclass(frozen=True)
class Season:
    creep: float     # sim seconds, open -> closed
    hold: float      # sim seconds at closed
    retreat: float   # sim seconds, closed -> open
    rest: float      # sim seconds at open
    open_fill: float
    closed_fill: float
    offset: float = 0.0

    def __post_init__(self):
        if min(self.creep, self.hold, self.retreat, self.rest) < 0:
            raise ValueError("Phase durations must be >= 0")
        if self.period <= 0:
            raise ValueError("Season period must be > 0")
        if not 0 <= self.open_fill < self.closed_fill < 1:
            raise ValueError(f"Need 0 <= open_fill < closed_fill < 1, got {self.open_fill}, {self.closed_fill}")

    @property
    def period(self) -> float:
        return self.creep + self.hold + self.retreat + self.rest

    def at(self, sim_time: float) -> tuple[str, float]:
        """(phase name, fill) at a given simulated time."""
        t = (sim_time + self.offset) % self.period
        r_open, r_closed = _radius_frac(self.open_fill), _radius_frac(self.closed_fill)

        if t < self.creep:
            return 'creep', _fill(_lerp(r_open, r_closed, _smooth(t / self.creep)))
        t -= self.creep
        if t < self.hold:
            return 'hold', self.closed_fill
        t -= self.hold
        if t < self.retreat:
            return 'retreat', _fill(_lerp(r_closed, r_open, _smooth(t / self.retreat)))
        return 'rest', self.open_fill


def _radius_frac(fill: float) -> float:
    return math.sqrt(1 - fill)


def _fill(radius_frac: float) -> float:
    return 1 - radius_frac ** 2


def _lerp(a: float, b: float, x: float) -> float:
    return a + (b - a) * x


def _smooth(x: float) -> float:
    return x * x * (3 - 2 * x)


def wait_for_sim(mod: ModClient, timeout: float = 120) -> dict:
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        state = mod.world_state()
        if state['scene'] == 'Simulation' and 'simulated_time' in state:
            return state
        time.sleep(1)
    raise TimeoutError(f"Simulation scene not ready after {timeout}s")


def check_preconditions(mod: ModClient, clear_changers: bool) -> None:
    state = mod.world_state()
    changers = [c for c in state['settings_changers'] if FILL_KEY in c['keys']]
    if changers:
        if not clear_changers:
            raise RuntimeError(
                f"{FILL_KEY} is driven by settings changers {[c['name'] for c in changers]}; "
                "rerun with --clear-changers to take ownership")
        print(f"Cleared {mod.clear_settings_changers()} settings changers")
    if not mod.get_settings('enableRedDeath')['enableRedDeath']['value']:
        raise RuntimeError("enableRedDeath is off in this scenario")


def tick(mod: ModClient, season: Season) -> dict:
    """One update: read state, set fill. Returns the log record (None if not in a sim)."""
    state = mod.world_state()
    if state['scene'] != 'Simulation':
        print(f"Scene is {state['scene']}; waiting")
        wait_for_sim(mod)
        return None
    phase, fill = season.at(state['simulated_time'])
    mod.set_setting(FILL_KEY, round(fill, 6))
    return {
        'wall': time.time(), 'sim': state['simulated_time'], 'phase': phase, 'fill': fill,
        'safe_radius': state['safe_radius'], 'bibites': state['bibites'], 'eggs': state['eggs'],
    }


def run(mod: ModClient, season: Season, interval: float, max_stall: float, log_path: Path) -> None:
    print(f"Season period {season.period:.0f} sim-s "
          f"(creep {season.creep:.0f}, hold {season.hold:.0f}, retreat {season.retreat:.0f}, rest {season.rest:.0f}); "
          f"fill {season.open_fill} <-> {season.closed_fill}")
    print(f"Logging to {log_path}")
    last_phase = None
    with log_path.open('a') as log:
        log.write(json.dumps({'event': 'start', 'season': asdict(season), 'wall': time.time()}) + '\n')
        stalled_since = None
        while True:
            try:
                record = tick(mod, season)
            except ModTimeoutError as e:
                # Game main thread stalls briefly (autosave, heavy frames); tolerate, bounded
                stalled_since = stalled_since or time.monotonic()
                stalled = time.monotonic() - stalled_since
                if stalled > max_stall:
                    raise ModError(f"Game unresponsive for {stalled:.0f}s (> --max-stall): {e}")
                print(f"Stall ({stalled:.0f}s): {e}")
                log.write(json.dumps({'event': 'stall', 'wall': time.time(), 'error': str(e)}) + '\n')
                time.sleep(interval)
                continue
            if stalled_since is not None:
                print(f"Recovered after {time.monotonic() - stalled_since:.0f}s stall")
                stalled_since = None
            if record is None:
                continue
            log.write(json.dumps(record) + '\n')
            log.flush()
            if record['phase'] != last_phase:
                print(f"[sim {record['sim']:8.0f}] {record['phase']:8s} fill={record['fill']:.3f} "
                      f"bibites={record['bibites']} eggs={record['eggs']}")
                last_phase = record['phase']
            time.sleep(interval)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('--creep', type=float, required=True, help='sim seconds, open -> closed')
    p.add_argument('--hold', type=float, required=True, help='sim seconds at closed')
    p.add_argument('--retreat', type=float, required=True, help='sim seconds, closed -> open')
    p.add_argument('--rest', type=float, required=True, help='sim seconds at open')
    p.add_argument('--open-fill', type=float, default=0.0)
    p.add_argument('--closed-fill', type=float, default=0.9)
    p.add_argument('--offset', type=float, default=0.0, help='sim seconds added before taking phase')
    p.add_argument('--interval', type=float, default=1.0, help='wall seconds between updates')
    p.add_argument('--max-stall', type=float, default=120.0, help='wall seconds of game unresponsiveness tolerated')
    p.add_argument('--start-scenario', help='absolute path of scenario zip to start fresh first')
    p.add_argument('--clear-changers', action='store_true', help=f'remove changers driving {FILL_KEY}')
    p.add_argument('--log-dir', type=Path, default=Path('logs'))
    args = p.parse_args()

    season = Season(args.creep, args.hold, args.retreat, args.rest,
                    args.open_fill, args.closed_fill, args.offset)
    mod = ModClient()
    if args.start_scenario:
        mod.start_scenario(args.start_scenario)
        time.sleep(3)
    wait_for_sim(mod)
    check_preconditions(mod, args.clear_changers)

    args.log_dir.mkdir(exist_ok=True)
    log_path = args.log_dir / f"seasons-{time.strftime('%Y%m%d-%H%M%S')}.jsonl"
    try:
        run(mod, season, args.interval, args.max_stall, log_path)
    except KeyboardInterrupt:
        print("Stopped")
    except ModError as e:
        raise SystemExit(f"Mod error: {e}")


if __name__ == '__main__':
    main()
