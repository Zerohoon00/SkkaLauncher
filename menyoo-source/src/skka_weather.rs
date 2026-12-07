//! MixFox (스까런처): automatic weather. The game's weather never moves on by itself (it sits on
//! one type, often a special one), so this rolls a new one of the 15 base types now and then and
//! blends to it. Set from SkkaLauncher through `menyooStuff\skka-weather.ini`; off unless it says so.
//!
//! - Story mission running: leaves a weather the mission set (a special type, or one the game put
//!   in itself) alone; otherwise goes to Sunny and holds it. After the mission, waits a while.
//! - A weather the game sets itself, or one picked in the F4 menu, pauses it for a while.
//! - Runs on the game's main thread, once a second.

use std::io::Write as _;
use std::path::PathBuf;
use std::sync::Mutex;
use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};
use std::time::{Instant, SystemTime, UNIX_EPOCH};

use crate::trainer::{self, RvaTable};

// Base weather types (their index in the game's weather list).
const HIGH_PRESSURE: i32 = 0;
const SUNNY: i32 = 1;
const MISTY: i32 = 2;
const FOG: i32 = 3;
const CLOUDS: i32 = 4;
const OVERCAST: i32 = 5;
const OVERCAST_DARK: i32 = 6;
const DRIZZLE: i32 = 7;
const RAIN: i32 = 8;
const THUNDER: i32 = 9;
const THUNDERSTORM: i32 = 10;
const HURRICANE: i32 = 11;
const SHOWER: i32 = 12;
const HAIL: i32 = 13;
const SANDSTORM: i32 = 14;
const BASE_COUNT: i32 = 15;

const NAMES: [&str; 15] = [
    "HighPressure", "Sunny", "Misty", "Fog", "Clouds", "Overcast", "OvercastDark", "Drizzle", "Rain",
    "Thunder", "Thunderstorm", "Hurricane", "Shower", "Hail", "Sandstorm",
];

// Groups: 0 clear, 1 clouds, 2 overcast, 3 rain, 4 thunder, 5 fog.
const GROUP_TYPES: [&[(i32, u32)]; 6] = [
    &[(SUNNY, 60), (HIGH_PRESSURE, 40)],
    &[(CLOUDS, 100)],
    &[(OVERCAST, 70), (OVERCAST_DARK, 30)],
    &[(SHOWER, 40), (DRIZZLE, 30), (RAIN, 30)],
    &[(THUNDERSTORM, 60), (THUNDER, 40)],
    &[(MISTY, 85), (FOG, 15)],
];

/// Chance (percent) of the next group, by the current one.
const NEXT: [[f32; 6]; 6] = [
    // Mostly clear (about 59 % clear, 23 % clouds, 10 % overcast, 6 % rain, 1 % thunder, 1 % fog).
    [76.0, 19.0, 3.0, 0.0, 0.0, 2.0],
    [45.0, 30.0, 15.0, 10.0, 0.0, 0.0],
    [25.0, 30.0, 22.0, 18.0, 5.0, 0.0],
    [10.0, 25.0, 30.0, 25.0, 10.0, 0.0],
    [0.0, 15.0, 35.0, 50.0, 0.0, 0.0],
    [70.0, 25.0, 5.0, 0.0, 0.0, 0.0],
];

fn group_of(t: i32) -> usize {
    match t {
        HIGH_PRESSURE | SUNNY => 0,
        CLOUDS => 1,
        OVERCAST | OVERCAST_DARK | HURRICANE => 2,
        DRIZZLE | RAIN | SHOWER | HAIL => 3,
        THUNDER | THUNDERSTORM => 4,
        MISTY | FOG => 5,
        SANDSTORM => 0,
        _ => 0, // a special type: carry on as if clear
    }
}

fn name(t: i32) -> String {
    usize::try_from(t).ok().and_then(|i| NAMES.get(i)).map_or_else(|| format!("#{t}"), |n| (*n).to_owned())
}

#[derive(Clone, Copy)]
struct Settings {
    enabled: bool,
    /// Real minutes between rolls.
    interval_min: f32,
    /// Rain and thunder weight.
    rain: f32,
    rare: bool,
}

impl Default for Settings {
    fn default() -> Self {
        Self { enabled: false, interval_min: 12.0, rain: 1.0, rare: true }
    }
}

struct Blend {
    from: i32,
    to: i32,
    t: f32,
    len: f32,
}

struct State {
    settings: Settings,
    ini_stamp: Option<SystemTime>,
    last_ini_check: Option<Instant>,
    last_step: Option<Instant>,
    /// Real seconds of running game (clock moving), the timer everything here goes by.
    run: f32,
    clock_seen: Option<(i32, i32)>,
    clock_moved_at: Option<Instant>,
    /// What this last put in (prev, next), to tell when the game changes the weather itself.
    ours: Option<(i32, i32)>,
    blend: Option<Blend>,
    /// The current weather's start (in `run`), and when to roll next.
    held_since: f32,
    next_roll: f32,
    /// Leave the weather alone until then (game or menu picked one, a mission just ended).
    paused_until: f32,
    /// A rare type is on: back to overcast or rain at `next_roll`.
    rare_on: bool,
    mission: bool,
    mission_hash: u32,
    /// The game put a weather in itself during this mission.
    game_set: bool,
    baseline: Option<u32>,
    /// This holds the game's weather lock (free roam), so the game's own slow cycle through its
    /// special types does not take the weather straight back.
    we_locked: bool,
    mission_since: f32,
    started: bool,
    rng: u64,
    log: Option<std::fs::File>,
}

static STATE: Mutex<Option<State>> = Mutex::new(None);
static ENABLED: AtomicBool = AtomicBool::new(true); // until the ini says otherwise
static LAST_STEP_MS: AtomicU64 = AtomicU64::new(0);
static MANUAL: AtomicBool = AtomicBool::new(false);
static T0: Mutex<Option<Instant>> = Mutex::new(None);

fn now_ms() -> u64 {
    let mut g = T0.lock().unwrap_or_else(|e| e.into_inner());
    let t0 = *g.get_or_insert_with(Instant::now);
    u64::try_from(t0.elapsed().as_millis()).unwrap_or(u64::MAX)
}

/// Whether the main thread should call [`step`] this frame (cheap).
pub fn due() -> bool {
    ENABLED.load(Ordering::Relaxed) && now_ms().saturating_sub(LAST_STEP_MS.load(Ordering::Relaxed)) >= 1000
}

/// The F4 menu set a weather: leave it for a while.
pub fn note_manual() {
    MANUAL.store(true, Ordering::Relaxed);
}

fn stuff_dir() -> PathBuf {
    crate::config::resolve_stuff_dir()
}

fn read_settings() -> (Settings, Option<SystemTime>) {
    let path = stuff_dir().join("skka-weather.ini");
    let stamp = std::fs::metadata(&path).and_then(|m| m.modified()).ok();
    let mut s = Settings::default();
    if let Ok(text) = std::fs::read_to_string(&path) {
        for line in text.lines() {
            let Some((k, v)) = line.split(['#', ';']).next().unwrap_or("").split_once('=') else {
                continue;
            };
            let v = v.trim();
            match k.trim().to_ascii_lowercase().as_str() {
                "enabled" => s.enabled = v == "1" || v.eq_ignore_ascii_case("true"),
                "interval_min" => s.interval_min = v.parse::<f32>().unwrap_or(12.0).clamp(2.0, 120.0),
                "rain" => s.rain = v.parse::<f32>().unwrap_or(1.0).clamp(0.0, 3.0),
                "rare" => s.rare = v == "1" || v.eq_ignore_ascii_case("true"),
                _ => {}
            }
        }
    }
    (s, stamp)
}

impl State {
    fn new() -> Self {
        let (settings, ini_stamp) = read_settings();
        let seed = SystemTime::now().duration_since(UNIX_EPOCH).map_or(0x9E37_79B9, |d| d.as_nanos() as u64) | 1;
        let log = std::fs::File::create(stuff_dir().join("skka-weather.log")).ok();
        let mut s = Self {
            settings,
            ini_stamp,
            last_ini_check: Some(Instant::now()),
            last_step: None,
            run: 0.0,
            clock_seen: None,
            clock_moved_at: None,
            ours: None,
            blend: None,
            held_since: 0.0,
            next_roll: 0.0,
            paused_until: 0.0,
            rare_on: false,
            mission: false,
            mission_hash: 0,
            game_set: false,
            baseline: None,
            we_locked: false,
            mission_since: 0.0,
            started: false,
            rng: seed,
            log,
        };
        s.say(&format!(
            "start: enabled={} interval={}min rain=x{} rare={}",
            settings.enabled, settings.interval_min, settings.rain, settings.rare
        ));
        s
    }

    fn say(&mut self, what: &str) {
        if let Some(f) = self.log.as_mut() {
            let _ = writeln!(f, "[{:>7.0}s] {what}", self.run);
        }
    }

    fn rand(&mut self) -> f32 {
        let mut x = self.rng;
        x ^= x << 13;
        x ^= x >> 7;
        x ^= x << 17;
        self.rng = x;
        (x >> 40) as f32 / (1u64 << 24) as f32
    }

    fn pick(&mut self, weights: &[(usize, f32)]) -> usize {
        let total: f32 = weights.iter().map(|w| w.1).sum();
        let mut r = self.rand() * total;
        for &(i, w) in weights {
            if r < w {
                return i;
            }
            r -= w;
        }
        weights.last().map_or(0, |w| w.0)
    }

    fn interval(&self) -> f32 {
        self.settings.interval_min * 60.0
    }

    /// The next weather from `cur` at game hour `hour`, and whether it is a rare one.
    fn roll(&mut self, cur: i32, hour: i32) -> (i32, bool) {
        let g = group_of(cur);
        if self.rare_on {
            self.rare_on = false;
            let to = if self.rand() < 0.5 { OVERCAST } else { RAIN };
            return (to, false);
        }
        if self.settings.rare {
            let r = self.rand() * 100.0;
            if matches!(g, 2 | 4) && r < 1.0 {
                return (HURRICANE, true);
            }
            if matches!(g, 3 | 4) && (1.0..2.0).contains(&r) {
                return (HAIL, true);
            }
            if g == 0 && (10..16).contains(&hour) && (2.0..2.5).contains(&r) {
                return (SANDSTORM, true);
            }
        }
        let mut w: Vec<(usize, f32)> = NEXT[g].iter().copied().enumerate().collect();
        for (i, p) in &mut w {
            if *i == 3 || *i == 4 {
                *p *= self.settings.rain;
            }
            if *i == 5 && (4..8).contains(&hour) {
                *p *= 1.5;
            }
            if (*i == 3 || *i == 4) && (13..19).contains(&hour) {
                *p *= 1.5;
            }
            if *i == 4 && !(4..21).contains(&hour) {
                *p *= 0.5;
            }
        }
        w.retain(|x| x.1 > 0.0);
        if w.is_empty() {
            return (SUNNY, false);
        }
        let ng = self.pick(&w);
        let types: Vec<(usize, f32)> = GROUP_TYPES[ng].iter().map(|&(t, p)| (t as usize, p as f32)).collect();
        (self.pick(&types) as i32, false)
    }
}

fn read_i32(addr: u64) -> Option<i32> {
    trainer::safe_read::<i32>(addr as usize)
}

/// One step, on the game's main thread. `force(prev, next, interp, lock)` sets the weather; `mission`
/// is the game's active-mission hash.
pub fn step(base: u64, rvas: &RvaTable, menu_open: bool, force: &dyn Fn(i32, i32, f32, bool), mission_hash: &dyn Fn() -> u32) {
    LAST_STEP_MS.store(now_ms(), Ordering::Relaxed);
    if base == 0 || rvas.weather_struct == 0 || rvas.fn_force_weather == 0 {
        return;
    }
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let s = guard.get_or_insert_with(State::new);
    let now = Instant::now();

    // The launcher's settings, again when the file changes.
    if s.last_ini_check.is_none_or(|t| now.duration_since(t).as_secs() >= 5) {
        s.last_ini_check = Some(now);
        let stamp = std::fs::metadata(stuff_dir().join("skka-weather.ini")).and_then(|m| m.modified()).ok();
        if stamp != s.ini_stamp {
            let (set, stamp) = read_settings();
            s.settings = set;
            s.ini_stamp = stamp;
            let msg = format!(
                "settings: enabled={} interval={}min rain=x{} rare={}",
                set.enabled, set.interval_min, set.rain, set.rare
            );
            s.say(&msg);
        }
    }
    if !s.settings.enabled {
        // Keep checking the file now and then, nothing else.
        return;
    }

    let dt = s.last_step.map_or(0.0, |t| now.duration_since(t).as_secs_f32().min(5.0));
    s.last_step = Some(now);

    // Game clock: only count time while it moves (not paused, not loading).
    let cb = base + rvas.clock_datetime;
    let clock = if rvas.clock_datetime != 0 {
        match (read_i32(cb + rvas.clock_hour), read_i32(cb + rvas.clock_minute)) {
            (Some(h), Some(m)) if (0..24).contains(&h) && (0..60).contains(&m) => Some((h, m)),
            _ => None,
        }
    } else {
        None
    };
    let Some((hour, minute)) = clock else { return };
    if s.clock_seen != Some((hour, minute)) {
        s.clock_seen = Some((hour, minute));
        s.clock_moved_at = Some(now);
    }
    let running = s.clock_moved_at.is_some_and(|t| now.duration_since(t).as_secs() < 15);
    if !running {
        return;
    }
    s.run += dt;

    let wb = base + rvas.weather_struct;
    let (Some(prev), Some(next)) = (read_i32(wb + rvas.weather_prev_type), read_i32(wb + rvas.weather_next_type)) else {
        return;
    };
    if !(0..256).contains(&prev) || !(0..256).contains(&next) {
        return;
    }
    let locked = trainer::safe_read::<u8>((wb + rvas.weather_force_lock) as usize).unwrap_or(0) != 0;
    let interp = trainer::safe_read::<f32>((wb + rvas.weather_interp) as usize).filter(|x| x.is_finite()).unwrap_or(0.0);
    let release = |s: &mut State| {
        if s.we_locked {
            s.we_locked = false;
            force(prev, next, interp.clamp(0.0, 1.0), false);
        }
    };

    // The game or the menu changed it: leave that be for a while.
    let hold = s.interval() * 1.5;
    if MANUAL.swap(false, Ordering::Relaxed) {
        s.we_locked = false; // the menu set its own lock
        s.blend = None;
        s.ours = None;
        s.paused_until = s.run + hold;
        s.say(&format!("menu set {} -> pause {:.0} min", name(next), hold / 60.0));
        return;
    }
    if let Some((op, on)) = s.ours
        && (prev, next) != (op, on)
        && (prev, next) != (on, on)
    {
        s.blend = None;
        s.ours = None;
        s.paused_until = s.run + hold;
        s.game_set = s.mission;
        release(s);
        s.say(&format!("game set {}->{} -> pause {:.0} min", name(prev), name(next), hold / 60.0));
    }
    if locked && !s.we_locked {
        return; // the menu's weather lock is on
    }

    // Story mission. The game's value is not zero outside missions too (it looks like the story
    // position), so: its value once in the game is free roam; a different one is a mission. A
    // "mission" that lasts over 30 minutes is taken as the new free-roam value (the story moved on).
    let mh = mission_hash();
    if mh != s.mission_hash {
        s.mission_hash = mh;
        s.say(&format!("mission value 0x{mh:08X}"));
    }
    if s.baseline.is_none() && mh != 0 {
        s.baseline = Some(mh);
        s.say(&format!("free-roam value 0x{mh:08X}"));
    }
    let mut mission = s.baseline.is_some_and(|b| mh != 0 && mh != b);
    if mission && s.mission && s.run - s.mission_since > 1800.0 {
        s.baseline = Some(mh);
        mission = false;
        s.say("mission over 30 min: taken as free roam");
    }
    if mission != s.mission {
        s.mission = mission;
        if mission {
            s.mission_since = s.run;
            s.blend = None;
            s.ours = None;
            release(s);
            s.say("mission start");
        } else {
            s.game_set = false;
            s.paused_until = s.paused_until.max(s.run + s.interval());
            s.say(&format!("mission end -> wait {:.0} min", s.interval() / 60.0));
        }
    }

    // A blend under way.
    // Free roam: hold the lock (see `we_locked`); in a mission never.
    let lock = !s.mission;
    if let Some(b) = s.blend.as_mut() {
        b.t += dt;
        let (from, to) = (b.from, b.to);
        if b.t >= b.len {
            s.blend = None;
            force(to, to, 0.0, lock);
            s.ours = Some((to, to));
            s.say(&format!("now {}", name(to)));
        } else {
            let x = (b.t / b.len).clamp(0.0, 1.0);
            force(from, to, x, lock);
            s.ours = Some((from, to));
        }
        s.we_locked = lock;
        return;
    }

    let start = |s: &mut State, to: i32, why: &str| {
        let from = next;
        s.held_since = s.run;
        if from == to {
            return;
        }
        let len = (s.interval() * 0.5).clamp(30.0, 600.0);
        s.say(&format!("{why}: {} -> {} over {:.0}s (game {hour:02}:{minute:02})", name(from), name(to), len));
        s.blend = Some(Blend { from, to, t: 0.0, len });
        force(from, to, 0.0, lock);
        s.we_locked = lock;
        s.ours = Some((from, to));
    };

    if s.mission {
        // The mission's own weather (a special type, or one the game put in): follow it.
        // Otherwise clear skies for the mission.
        if next < BASE_COUNT && !s.game_set && next != SUNNY && next != HIGH_PRESSURE {
            start(s, SUNNY, "mission, clear");
        }
        return;
    }

    if s.run < s.paused_until || menu_open {
        return;
    }

    if !s.started {
        s.started = true;
        // The game only moves slowly between its special types: start with one of ours now.
        let (to, rare) = s.roll(next, hour);
        s.rare_on = rare;
        start(s, to, "first");
        s.next_roll = s.run + s.interval();
        return;
    }

    if s.run >= s.next_roll && s.run - s.held_since >= hold.min(s.interval()) {
        let (to, rare) = s.roll(next, hour);
        s.rare_on = rare;
        let rare_len = match to {
            HURRICANE => s.interval(),
            HAIL | SANDSTORM => s.interval() * 0.5,
            _ => 0.0,
        };
        if to == next {
            if !s.we_locked {
                force(next, next, 0.0, true);
                s.we_locked = true;
                s.ours = Some((next, next));
            }
            s.say(&format!("roll: stay {}", name(next)));
            s.next_roll = s.run + s.interval();
        } else {
            start(s, to, if rare { "rare" } else { "roll" });
            // Hold at least `hold` once there; a rare one ends sooner.
            let blend = s.blend.as_ref().map_or(0.0, |b| b.len);
            s.next_roll = s.run + blend + if rare { rare_len } else { hold };
        }
    }
}
