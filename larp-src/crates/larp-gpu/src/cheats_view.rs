//! MixFox (스까런처): the F4 cheats' panel, drawn as the settings menu is (`crate::overlay`, in the
//! middle). Keys: F4 opens and closes it; Up and Down pick a line; Enter does it, opens a page or
//! spawns what a list line names; Left and Right change a number or a choice (on a list, turn its
//! page); Tab marks a vehicle a favourite; Backspace goes back a page (or deletes a letter of the
//! search); Esc clears the search, goes back, or closes; letters, digits, space and minus type
//! into the search of a page with a list. While it is open the title gets no keyboard
//! (`crate::CHEATS_OPEN`, read by `larp_hle`'s GameInput). Ported from MixFox's Darner panel
//! (`darner-gpu/src/host/cheats_view.rs`, from sixmoon 1.2.5's, GPL-3.0-or-later).

use std::sync::Mutex;
use std::sync::atomic::Ordering;
use std::time::{Duration, Instant};

use windows_sys::Win32::UI::Input::KeyboardAndMouse::GetAsyncKeyState;
use windows_sys::Win32::UI::WindowsAndMessaging::{GetForegroundWindow, GetWindowThreadProcessId};

use crate::cheats::{self, Entry, Kind, ROWS};
use crate::overlay::{self, Band, Panel, Row, Span, Tone};

const VK_BACK: u16 = 0x08;
const VK_TAB: u16 = 0x09;
const VK_RETURN: u16 = 0x0D;
const VK_ESCAPE: u16 = 0x1B;
const VK_SPACE: u16 = 0x20;
const VK_LEFT: u16 = 0x25;
const VK_UP: u16 = 0x26;
const VK_RIGHT: u16 = 0x27;
const VK_DOWN: u16 = 0x28;
const VK_F4: u16 = 0x73;
const VK_OEM_MINUS: u16 = 0xBD;

/// The panel's width in columns (a Hangul glyph takes two).
const COLUMNS: u16 = 64;
/// Lines shown at once.
const SHOWN: usize = 13;

fn focused() -> bool {
    let mut process = 0;
    // SAFETY: plain queries; room for the answer.
    unsafe { GetWindowThreadProcessId(GetForegroundWindow(), &mut process) };
    process == std::process::id()
}

/// Which page of the F4 panel shows: its own menu, the cheats, the key page, or a key being
/// waited for (the key page's line).
#[derive(Clone, Copy, PartialEq, Eq)]
enum Mode {
    Menu,
    Cheats,
    KeyParts,
    Keys,
    Capture(usize),
}

struct View {
    at: usize,
    top: usize,
    armed: bool,
    mode: Mode,
    menu_at: usize,
    keys_at: usize,
    keys_top: usize,
    quit_armed: bool,
}

static VIEW: Mutex<View> = Mutex::new(View {
    at: 0,
    top: 0,
    armed: false,
    mode: Mode::Menu,
    menu_at: 0,
    keys_at: 0,
    keys_top: 0,
    quit_armed: false,
});

/// The menu's lines: (what, shown when).
#[derive(Clone, Copy, PartialEq, Eq)]
enum MenuItem {
    Cheats,
    Vignette,
    Keys,
    Quit,
}

fn menu_items() -> Vec<MenuItem> {
    let mut items = Vec::new();
    if cheats::allowed() {
        items.push(MenuItem::Cheats);
    }
    items.push(MenuItem::Vignette);
    if crate::keymap::present() || crate::keymap_old::active() {
        items.push(MenuItem::Keys);
    }
    items.push(MenuItem::Quit);
    items
}

fn open() -> bool {
    crate::CHEATS_OPEN.load(Ordering::Relaxed)
}

/// Starts the panel's thread once (keys every 10 ms, the panel made again on a key and four
/// times a second while open). Called when the overlay first draws.
pub fn start() {
    static START: std::sync::Once = std::sync::Once::new();
    START.call_once(|| {
        let _ = std::thread::Builder::new().name("larp-cheats-keys".into()).spawn(run);
    });
}

fn run() {
    let mut keys = vec![VK_F4, VK_TAB, VK_UP, VK_DOWN, VK_LEFT, VK_RIGHT, VK_RETURN, VK_BACK, VK_ESCAPE, VK_SPACE, VK_OEM_MINUS];
    keys.extend(0x30..=0x39);
    keys.extend(0x41..=0x5A);
    let mut down = vec![false; keys.len()];
    let mut held_since: Vec<Option<Instant>> = vec![None; keys.len()];
    let mut drawn = Instant::now() - Duration::from_secs(1);
    let mut was_open = false;
    let mut capture_down = [false; 256];
    let mut capture_ready = false;
    loop {
        std::thread::sleep(Duration::from_millis(10));
        let focus = focused();
        let is_open = open();
        let mut changed = false;
        for (n, &vk) in keys.iter().enumerate() {
            // SAFETY: a plain query.
            let now = focus && unsafe { GetAsyncKeyState(i32::from(vk)) } < 0;
            let mut press = now && !down[n];
            if now {
                let since = *held_since[n].get_or_insert_with(Instant::now);
                let repeats = matches!(vk, VK_UP | VK_DOWN | VK_LEFT | VK_RIGHT | VK_BACK);
                if is_open && repeats && since.elapsed() > Duration::from_millis(350) {
                    press = true;
                    held_since[n] = Some(Instant::now() - Duration::from_millis(270));
                }
            } else {
                held_since[n] = None;
            }
            down[n] = now;
            let waiting = matches!(VIEW.lock().unwrap_or_else(|e| e.into_inner()).mode, Mode::Capture(_));
            if press && !waiting && (vk == VK_F4 || is_open) {
                VIEW.lock().unwrap_or_else(|e| e.into_inner()).key(vk);
                changed = true;
            }
        }
        {
            let mut view = VIEW.lock().unwrap_or_else(|e| e.into_inner());
            if !cheats::allowed() && view.mode == Mode::Cheats {
                view.mode = Mode::Menu;
            }
            // A key for the key page's line: the first one pressed after the wait began.
            if let Mode::Capture(line) = view.mode {
                if focus {
                    for vk in 1u8..=0xFE {
                        if matches!(vk, 0x03 | 0x07 | 0x0A..=0x0C | 0x15..=0x1A | 0x1C..=0x1F | 0x5B..=0x5F | 0xA0..=0xA5) {
                            continue;
                        }
                        // SAFETY: a plain query.
                        let now = unsafe { GetAsyncKeyState(i32::from(vk)) } < 0;
                        let was = std::mem::replace(&mut capture_down[usize::from(vk)], now);
                        if now && !was && capture_ready {
                            if crate::keymap_old::active() {
                                view.old_captured(line, vk);
                            } else {
                                view.captured(line, vk);
                            }
                            changed = true;
                            break;
                        }
                    }
                    capture_ready = true;
                }
            } else {
                capture_ready = false;
                for vk in 0..256 {
                    // SAFETY: a plain query.
                    capture_down[vk] = unsafe { GetAsyncKeyState(vk as i32) } < 0;
                }
            }
        }
        let now_open = open();
        if now_open && (changed || drawn.elapsed() >= Duration::from_millis(250) || !was_open) {
            let panel = VIEW.lock().unwrap_or_else(|e| e.into_inner()).panel();
            overlay::show(panel);
            drawn = Instant::now();
        } else if !now_open && was_open {
            overlay::hide();
        }
        was_open = now_open;
    }
}

fn span(column: u16, text: impl Into<String>, tone: Tone) -> Span {
    Span { column, text: text.into(), tone }
}

/// Words of `text` in lines of at most `width` columns.
fn wrap(text: &str, width: u16) -> Vec<String> {
    let mut lines = vec![String::new()];
    for word in text.split_whitespace() {
        let line = lines.last_mut().expect("one line at least");
        if !line.is_empty() && overlay::text_width(line) + 1 + overlay::text_width(word) > width {
            lines.push(word.to_owned());
        } else {
            if !line.is_empty() {
                line.push(' ');
            }
            line.push_str(word);
        }
    }
    lines
}

/// `text` cut to `width` columns.
fn fitted(text: &str, width: u16) -> String {
    let mut out = String::new();
    for c in text.chars() {
        let mut next = out.clone();
        next.push(c);
        if overlay::text_width(&next) > width {
            break;
        }
        out = next;
    }
    out
}

impl View {
    fn entries() -> Vec<Entry> {
        cheats::entries(cheats::page())
    }

    fn picked(&self) -> Option<Entry> {
        View::entries().get(self.at).copied()
    }

    fn key(&mut self, vk: u16) {
        if vk == VK_F4 {
            let open = !open();
            crate::CHEATS_OPEN.store(open, Ordering::Relaxed);
            self.armed = false;
            self.quit_armed = false;
            if open {
                self.mode = Mode::Menu;
            }
            tracing::info!(open, "F4 panel");
            return;
        }
        if !open() {
            return;
        }
        match self.mode {
            Mode::Menu => return self.menu_key(vk),
            Mode::KeyParts => return self.old_parts_key(vk),
            Mode::Keys if crate::keymap_old::active() => return self.old_keys_key(vk),
            Mode::Keys => return self.keys_key(vk),
            Mode::Capture(_) => return,
            Mode::Cheats => {}
        }
        let len = View::entries().len();
        let listed = View::entries().first() == Some(&Entry::Search);
        match vk {
            VK_UP => self.at = if self.at == 0 { len.saturating_sub(1) } else { self.at - 1 },
            VK_DOWN => self.at = if self.at + 1 >= len { 0 } else { self.at + 1 },
            VK_RETURN => self.enter(),
            VK_TAB => {
                if let Some(e) = self.picked() {
                    cheats::toggle_favourite(e);
                }
            }
            VK_LEFT | VK_RIGHT => {
                let step: isize = if vk == VK_LEFT { -1 } else { 1 };
                match self.picked() {
                    Some(Entry::Row(i)) if matches!(ROWS[i].kind, Kind::Number { .. } | Kind::Choice { .. } | Kind::Toggle) => {
                        cheats::press(i, step, false);
                    }
                    Some(e) if cheats::in_list(e) => {
                        let first = View::entries().iter().position(|e| cheats::in_list(*e)).unwrap_or(0);
                        let last = len.saturating_sub(1);
                        self.at = if step < 0 { self.at.saturating_sub(SHOWN).max(first) } else { (self.at + SHOWN).min(last) };
                    }
                    Some(Entry::Search) => cheats::search_pick(step),
                    Some(Entry::Favourites) => {
                        cheats::set_favourites_only(step > 0);
                        self.at = 1;
                    }
                    _ => {}
                }
            }
            VK_BACK => {
                if listed && cheats::search_back() {
                    self.at = 0;
                } else if let Some(at) = cheats::back() {
                    self.at = at;
                }
            }
            VK_ESCAPE => {
                if listed && cheats::search_clear() {
                    self.at = 0;
                } else if cheats::page() != cheats::Page::Main {
                    if let Some(at) = cheats::back() {
                        self.at = at;
                    }
                } else {
                    self.mode = Mode::Menu;
                }
            }
            _ if listed => {
                let c = match vk {
                    VK_SPACE => ' ',
                    VK_OEM_MINUS => '-',
                    0x30..=0x39 | 0x41..=0x5A => char::from(vk as u8).to_ascii_lowercase(),
                    _ => return,
                };
                if cheats::search_type(c) {
                    self.at = View::entries().iter().position(|e| cheats::in_list(*e)).unwrap_or(0);
                }
            }
            _ => {}
        }
        if vk != VK_RETURN {
            self.armed = false;
        }
    }

    fn enter(&mut self) {
        let Some(e) = self.picked() else { return };
        match e {
            Entry::Row(i) if ROWS[i].id == "enable" => {
                if std::mem::replace(&mut self.armed, true) {
                    cheats::enable();
                    self.armed = false;
                    self.at = 0;
                }
            }
            Entry::Row(i) => match ROWS[i].kind {
                Kind::Go(page) => {
                    cheats::open(page, self.at);
                    self.at = 0;
                }
                _ => {
                    cheats::press(i, 1, true);
                }
            },
            e => {
                cheats::press_entry(e);
            }
        }
    }

    fn panel(&mut self) -> Panel {
        match self.mode {
            Mode::Menu => return self.menu_panel(),
            Mode::KeyParts => return self.old_parts_panel(),
            Mode::Keys | Mode::Capture(_) if crate::keymap_old::active() => return self.old_keys_panel(),
            Mode::Keys | Mode::Capture(_) => return self.keys_panel(),
            Mode::Cheats => {}
        }
        let entries = View::entries();
        self.at = self.at.min(entries.len().saturating_sub(1));
        if self.at < self.top {
            self.top = self.at;
        } else if self.at >= self.top + SHOWN {
            self.top = self.at + 1 - SHOWN;
        }
        let mut rows = Vec::new();
        let path: Vec<&str> = cheats::path().iter().map(|p| p.title().get(0)).collect();
        let crumbs = path.join(" > ");
        let place = format!("{}/{}", self.at + 1, entries.len().max(1));
        rows.push(Row {
            band: Band::Title,
            spans: vec![span(1, "스까런처", Tone::Heading), span(COLUMNS - 1 - overlay::text_width(&place), place, Tone::Dim)],
        });
        rows.push(Row { band: Band::Plain, spans: vec![span(1, fitted(&crumbs, COLUMNS - 2), Tone::Value)] });
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        for n in self.top..self.top + SHOWN {
            let Some(e) = entries.get(n) else {
                rows.push(Row { band: Band::Plain, spans: Vec::new() });
                continue;
            };
            let picked = n == self.at;
            let (value, on) = cheats::shown_value(*e, 0);
            let value = if matches!(e, Entry::Row(i) if ROWS[*i].id == "enable") && self.armed { "한 번 더".to_owned() } else { value };
            let value_tone = if on {
                Tone::Now
            } else if matches!(e, Entry::Row(i) if ROWS[*i].kind == Kind::Toggle) {
                Tone::Dim
            } else {
                Tone::Value
            };
            let value_w = overlay::text_width(&value);
            let name = fitted(&cheats::name(*e, 0), COLUMNS.saturating_sub(value_w + 6));
            let mut spans = vec![span(2, name, if picked { Tone::Heading } else { Tone::Text })];
            if !value.is_empty() {
                spans.push(span(COLUMNS.saturating_sub(1 + value_w), value, value_tone));
            }
            rows.push(Row { band: if picked { Band::Selected } else { Band::Plain }, spans });
        }
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        let about = match self.picked() {
            Some(Entry::Row(i)) if !cheats::enabled() && ROWS[i].id == "enable" && self.armed => cheats::CONFIRM.get(0).to_owned(),
            Some(e) => cheats::about(e, 0),
            None => String::new(),
        };
        let mut lines = wrap(&about, COLUMNS - 2);
        lines.resize(3, String::new());
        for l in lines.into_iter().take(3) {
            rows.push(Row { band: Band::Plain, spans: vec![span(1, l, Tone::Text)] });
        }
        let note = cheats::note_line(0).map(|n| fitted(&n, COLUMNS - 2)).unwrap_or_default();
        rows.push(Row { band: Band::Plain, spans: vec![span(1, note, Tone::Later)] });
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        let vehicles = matches!(cheats::page(), cheats::Page::Cars | cheats::Page::Boats | cheats::Page::Aircraft);
        let hint = if vehicles {
            "↑↓ 이동  Enter 소환  Tab 즐겨찾기  ←→ 페이지  F4 닫기"
        } else {
            "↑↓ 이동  Enter 실행  ←→ 값  Backspace 뒤로  F4 닫기"
        };
        rows.push(Row { band: Band::Plain, spans: vec![span(1, hint, Tone::Dim)] });
        Panel { columns: COLUMNS, rows }
    }
}

/// The F4 panel's own pages: its menu (cheats, vignette, keys, quit) and the key page.
impl View {
    fn menu_key(&mut self, vk: u16) {
        let items = menu_items();
        let len = items.len();
        self.menu_at = self.menu_at.min(len.saturating_sub(1));
        let item = items[self.menu_at];
        if vk != VK_RETURN {
            self.quit_armed = false;
        }
        match vk {
            VK_UP => self.menu_at = if self.menu_at == 0 { len - 1 } else { self.menu_at - 1 },
            VK_DOWN => self.menu_at = if self.menu_at + 1 >= len { 0 } else { self.menu_at + 1 },
            VK_LEFT | VK_RIGHT if item == MenuItem::Vignette => {
                crate::VIGNETTE_ON.fetch_xor(true, Ordering::Relaxed);
            }
            VK_RETURN => match item {
                MenuItem::Cheats => {
                    self.mode = Mode::Cheats;
                    self.armed = false;
                }
                MenuItem::Vignette => {
                    crate::VIGNETTE_ON.fetch_xor(true, Ordering::Relaxed);
                }
                MenuItem::Keys => {
                    self.mode = if crate::keymap_old::active() { Mode::KeyParts } else { Mode::Keys };
                }
                MenuItem::Quit => {
                    if std::mem::replace(&mut self.quit_armed, true) {
                        tracing::info!("F4 panel: quit game");
                        crate::CHEATS_OPEN.store(false, Ordering::Relaxed);
                        crate::QUIT_ASKED.store(true, Ordering::Relaxed);
                    }
                }
            },
            VK_ESCAPE | VK_BACK => crate::CHEATS_OPEN.store(false, Ordering::Relaxed),
            _ => {}
        }
    }

    fn menu_panel(&mut self) -> Panel {
        let items = menu_items();
        self.menu_at = self.menu_at.min(items.len().saturating_sub(1));
        let mut rows = vec![
            Row { band: Band::Title, spans: vec![span(1, "스까런처", Tone::Heading)] },
            Row { band: Band::Rule, spans: Vec::new() },
        ];
        for (n, item) in items.iter().enumerate() {
            let picked = n == self.menu_at;
            let (name, value, on) = match item {
                MenuItem::Cheats => ("치트", String::new(), false),
                MenuItem::Vignette => {
                    let on = crate::VIGNETTE_ON.load(Ordering::Relaxed);
                    ("비네팅 (화면 가장자리 어둡게)", if on { "켜짐" } else { "꺼짐" }.to_owned(), !on)
                }
                MenuItem::Keys => ("키 배치 (키보드·마우스)", String::new(), false),
                MenuItem::Quit => ("게임 종료", if self.quit_armed { "한 번 더 Enter".to_owned() } else { String::new() }, self.quit_armed),
            };
            let mut spans = vec![span(2, name, if picked { Tone::Heading } else { Tone::Text })];
            if !value.is_empty() {
                let w = overlay::text_width(&value);
                spans.push(span(COLUMNS.saturating_sub(1 + w), value, if on { Tone::Now } else { Tone::Value }));
            }
            rows.push(Row { band: if picked { Band::Selected } else { Band::Plain }, spans });
        }
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        let about = match items.get(self.menu_at) {
            Some(MenuItem::Cheats) => "차량·무기 소환, 수배, 돈 등 치트 목록을 엽니다.",
            Some(MenuItem::Vignette) => "특정 상황에서 화면 가장자리가 어두워지는 효과를 켜고 끕니다 (바로 적용, Enter나 ←→).",
            Some(MenuItem::Keys) if crate::keymap_old::active() => "키보드·마우스 키를 상황별(걷기·조준·차량·자전거·항공기)로 바꿉니다. 바꾼 키는 바로 적용되고, 버튼 아이콘은 다음 실행부터 바뀝니다.",
            Some(MenuItem::Keys) => "키보드 키를 게임 안에서 바꿉니다 (controls.ini). 바꾼 키는 바로 적용되고, 버튼 아이콘은 다음 실행부터 바뀝니다.",
            Some(MenuItem::Quit) => "게임을 끕니다. 저장되지 않은 진행은 사라집니다. Enter를 두 번 누르세요.",
            None => "",
        };
        let mut lines = wrap(about, COLUMNS - 2);
        lines.resize(3, String::new());
        for l in lines.into_iter().take(3) {
            rows.push(Row { band: Band::Plain, spans: vec![span(1, l, Tone::Text)] });
        }
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        rows.push(Row { band: Band::Plain, spans: vec![span(1, "↑↓ 이동  Enter 선택  Esc·F4 닫기", Tone::Dim)] });
        Panel { columns: COLUMNS, rows }
    }

    /// The key page's lines: larp's own key actions (`crate::keymap::CONTROLS`).
    fn keys_len() -> usize {
        crate::keymap::CONTROLS.len()
    }

    fn keys_key(&mut self, vk: u16) {
        let len = View::keys_len();
        let control = crate::keymap::CONTROLS[self.keys_at.min(len - 1)];
        match vk {
            VK_UP => self.keys_at = if self.keys_at == 0 { len - 1 } else { self.keys_at - 1 },
            VK_DOWN => self.keys_at = if self.keys_at + 1 >= len { 0 } else { self.keys_at + 1 },
            VK_RETURN => self.mode = Mode::Capture(self.keys_at),
            // Back to larp's own key for it.
            VK_BACK => {
                let _ = crate::keymap::set(control.0, control.2);
            }
            VK_ESCAPE => self.mode = Mode::Menu,
            _ => {}
        }
    }

    /// The key `vk` pressed for the key page's `line`: Esc cancels; a mouse button is not taken
    /// (the mouse's buttons are fixed); else it is the line's key.
    fn captured(&mut self, line: usize, vk: u8) {
        if vk == 0x1B || vk == 0x73 {
            self.mode = Mode::Keys;
            return;
        }
        let Some(name) = crate::keymap::name(vk) else { return };
        self.mode = Mode::Keys;
        let control = crate::keymap::CONTROLS[line.min(View::keys_len() - 1)].0;
        let ok = crate::keymap::set(control, &name);
        tracing::info!(control, key = %name, ok, "F4 panel: key set");
    }

    fn keys_panel(&mut self) -> Panel {
        let len = View::keys_len();
        self.keys_at = self.keys_at.min(len - 1);
        if self.keys_at < self.keys_top {
            self.keys_top = self.keys_at;
        } else if self.keys_at >= self.keys_top + SHOWN {
            self.keys_top = self.keys_at + 1 - SHOWN;
        }
        let place = format!("{}/{}", self.keys_at + 1, len);
        let mut rows = vec![
            Row {
                band: Band::Title,
                spans: vec![span(1, "스까런처", Tone::Heading), span(COLUMNS - 1 - overlay::text_width(&place), place, Tone::Dim)],
            },
            Row { band: Band::Plain, spans: vec![span(1, "키 배치 (키보드·마우스)", Tone::Value)] },
            Row { band: Band::Rule, spans: Vec::new() },
        ];
        for line in self.keys_top..self.keys_top + SHOWN {
            let Some(&(control, label, default)) = crate::keymap::CONTROLS.get(line) else {
                rows.push(Row { band: Band::Plain, spans: Vec::new() });
                continue;
            };
            let picked = line == self.keys_at;
            let (value, tone) = if self.mode == Mode::Capture(line) {
                ("키를 누르세요 (Esc 취소)".to_owned(), Tone::Now)
            } else {
                let key = crate::keymap::key(control);
                let tone = if key.eq_ignore_ascii_case(default) { Tone::Value } else { Tone::Now };
                (key, tone)
            };
            let value = fitted(&value, 30);
            let w = overlay::text_width(&value);
            rows.push(Row {
                band: if picked { Band::Selected } else { Band::Plain },
                spans: vec![
                    span(2, fitted(label, COLUMNS.saturating_sub(w + 6)), if picked { Tone::Heading } else { Tone::Text }),
                    span(COLUMNS.saturating_sub(1 + w), value, tone),
                ],
            });
        }
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        let about = "Enter 누르고 새 키를 누르면 바로 바뀝니다. Backspace: 원래 키로. 마우스: 왼쪽 사격(RT), 오른쪽 조준(LT), 휠 누르기 RS, 옆 버튼 LB/RB, 휠 무기 넘기기. [ ]로 마우스 감도.";
        let mut lines = wrap(about, COLUMNS - 2);
        lines.resize(3, String::new());
        for l in lines.into_iter().take(3) {
            rows.push(Row { band: Band::Plain, spans: vec![span(1, l, Tone::Text)] });
        }
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        rows.push(Row { band: Band::Plain, spans: vec![span(1, "↑↓ 이동  Enter 키 바꾸기  Backspace 원래대로  Esc 뒤로", Tone::Dim)] });
        Panel { columns: COLUMNS, rows }
    }

    // ---- The old keyboard and mouse's key page (`crate::keymap_old`, `LARP_KEYS=old`) ----

    /// The key page's lines: every control, walking then driving.
    fn old_keys_len() -> usize {
        crate::keymap_old::CONTROLS.len() * crate::keymap_old::SECTIONS.len()
    }

    fn old_keys_key(&mut self, vk: u16) {
        let n = crate::keymap_old::CONTROLS.len();
        let first = self.keys_at / n * n;
        let (section, control) = (crate::keymap_old::SECTIONS[self.keys_at / crate::keymap_old::CONTROLS.len()].1, crate::keymap_old::CONTROLS[self.keys_at % crate::keymap_old::CONTROLS.len()].0);
        match vk {
            VK_UP => self.keys_at = if self.keys_at == first { first + n - 1 } else { self.keys_at - 1 },
            VK_DOWN => self.keys_at = if self.keys_at + 1 >= first + n { first } else { self.keys_at + 1 },
            VK_RETURN => self.mode = Mode::Capture(self.keys_at),
            VK_BACK => {
                // Driving: back to the walking keys; walking: no key.
                let _ = crate::keymap_old::set(section, control, if section == 0 { Some("") } else { None });
            }
            VK_ESCAPE => self.mode = Mode::KeyParts,
            _ => {}
        }
    }

    /// The parts' list: Enter opens a part's keys.
    fn old_parts_key(&mut self, vk: u16) {
        let len = crate::keymap_old::SECTIONS.len();
        let n = crate::keymap_old::CONTROLS.len();
        let at = self.keys_at / n;
        match vk {
            VK_UP => self.keys_at = (if at == 0 { len - 1 } else { at - 1 }) * n,
            VK_DOWN => self.keys_at = (if at + 1 >= len { 0 } else { at + 1 }) * n,
            VK_RETURN | VK_RIGHT => {
                self.keys_at = at * n;
                self.keys_top = self.keys_at;
                self.mode = Mode::Keys;
            }
            VK_ESCAPE | VK_BACK | VK_LEFT => self.mode = Mode::Menu,
            _ => {}
        }
    }

    fn old_parts_panel(&mut self) -> Panel {
        let n = crate::keymap_old::CONTROLS.len();
        let at = (self.keys_at / n).min(crate::keymap_old::SECTIONS.len() - 1);
        let mut rows = vec![
            Row { band: Band::Title, spans: vec![span(1, "스까런처", Tone::Heading)] },
            Row { band: Band::Plain, spans: vec![span(1, "키 배치", Tone::Value)] },
            Row { band: Band::Rule, spans: Vec::new() },
        ];
        for (i, part) in crate::keymap_old::SECTIONS.iter().enumerate() {
            let picked = i == at;
            let set = crate::keymap_old::CONTROLS.iter().filter(|(c, _)| crate::keymap_old::keys(part.1, c).is_some_and(|v| !v.is_empty())).count();
            let value = if part.1 == 0 { format!("{set}개 지정") } else if set == 0 { format!("({})", part.3) } else { format!("{set}개 따로 지정") };
            let w = overlay::text_width(&value);
            rows.push(Row {
                band: if picked { Band::Selected } else { Band::Plain },
                spans: vec![span(2, part.0, if picked { Tone::Heading } else { Tone::Text }), span(COLUMNS.saturating_sub(1 + w), value, Tone::Dim)],
            });
        }
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        let about = match crate::keymap_old::SECTIONS[at].1 {
            0 => "걸어 다닐 때의 키입니다. 다른 상황에서 따로 정하지 않은 버튼도 이 키를 씁니다.",
            4 => "걷다가 조준 키(걷기의 LT)를 누르고 있는 동안의 키입니다. 정하지 않은 버튼은 걷기 키를 씁니다.",
            1 => "자동차·오토바이·보트 운전석에 앉았을 때의 키입니다. 정하지 않은 버튼은 걷기 키를 씁니다.",
            3 => "자전거를 탔을 때의 키입니다. 정하지 않은 버튼은 차량 키, 그다음 걷기 키를 씁니다.",
            _ => "비행기·헬기 조종석에 앉았을 때의 키입니다. 정하지 않은 버튼은 차량 키, 그다음 걷기 키를 씁니다.",
        };
        let mut lines = wrap(about, COLUMNS - 2);
        lines.resize(3, String::new());
        for l in lines.into_iter().take(3) {
            rows.push(Row { band: Band::Plain, spans: vec![span(1, l, Tone::Text)] });
        }
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        rows.push(Row { band: Band::Plain, spans: vec![span(1, "↑↓ 이동  Enter 열기  Esc 뒤로", Tone::Dim)] });
        Panel { columns: COLUMNS, rows }
    }

    /// The key `vk` pressed for the key page's `line`: Esc cancels; else it is the line's key.
    fn old_captured(&mut self, line: usize, vk: u8) {
        self.mode = Mode::Keys;
        if vk == 0x1B || vk == 0x73 {
            return;
        }
        let n = crate::keymap_old::CONTROLS.len();
        let (section, control) = (crate::keymap_old::SECTIONS[line / n].1, crate::keymap_old::CONTROLS[line % n].0);
        if let Some(name) = crate::keymap_old::name(vk) {
            let ok = crate::keymap_old::set(section, control, Some(&name));
            tracing::info!(control, section, key = %name, ok, "F4 panel: key set");
        }
    }

    fn old_keys_panel(&mut self) -> Panel {
        let n = crate::keymap_old::CONTROLS.len();
        let len = View::old_keys_len();
        self.keys_at = self.keys_at.min(len - 1);
        let first = self.keys_at / n * n;
        self.keys_top = self.keys_top.clamp(first, first + n - SHOWN.min(n));
        if self.keys_at < self.keys_top {
            self.keys_top = self.keys_at;
        } else if self.keys_at >= self.keys_top + SHOWN {
            self.keys_top = self.keys_at + 1 - SHOWN;
        }
        let section_now = self.keys_at / n;
        let place = format!("{}/{}", self.keys_at % n + 1, n);
        let mut rows = vec![
            Row {
                band: Band::Title,
                spans: vec![span(1, "스까런처", Tone::Heading), span(COLUMNS - 1 - overlay::text_width(&place), place, Tone::Dim)],
            },
            Row {
                band: Band::Plain,
                spans: vec![span(1, format!("키 배치 > {}", crate::keymap_old::SECTIONS[section_now].0), Tone::Value)],
            },
            Row { band: Band::Rule, spans: Vec::new() },
        ];
        for line in self.keys_top..self.keys_top + SHOWN {
            if line >= first + n {
                rows.push(Row { band: Band::Plain, spans: Vec::new() });
                continue;
            }
            let (part, (control, label)) = (crate::keymap_old::SECTIONS[line / n], crate::keymap_old::CONTROLS[line % n]);
            let section = part.1;
            let picked = line == self.keys_at;
            let waiting = self.mode == Mode::Capture(line);
            let (value, tone) = if waiting {
                ("키를 누르세요 (Esc 취소)".to_owned(), Tone::Now)
            } else {
                match crate::keymap_old::keys(section, control) {
                    Some(v) if v.is_empty() => ("없음".to_owned(), Tone::Dim),
                    Some(v) => (v, Tone::Value),
                    None if section > 0 => (format!("({})", part.3), Tone::Dim),
                    None => ("없음".to_owned(), Tone::Dim),
                }
            };
            let value = fitted(&value, 30);
            let w = overlay::text_width(&value);
            let name = label.to_owned();
            rows.push(Row {
                band: if picked { Band::Selected } else { Band::Plain },
                spans: vec![span(2, fitted(&name, COLUMNS.saturating_sub(w + 6)), if picked { Tone::Heading } else { Tone::Text }), span(COLUMNS.saturating_sub(1 + w), value, tone)],
            });
        }
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        let about = "Enter 누르고 새 키(마우스 버튼도 됨)를 누르면 바로 바뀝니다. Backspace: 걷기는 키 없음, 나머지는 기본(괄호 안)으로. 조준은 걷다가 조준 키를 누르고 있는 동안입니다.";
        let mut lines = wrap(about, COLUMNS - 2);
        lines.resize(3, String::new());
        for l in lines.into_iter().take(3) {
            rows.push(Row { band: Band::Plain, spans: vec![span(1, l, Tone::Text)] });
        }
        rows.push(Row { band: Band::Rule, spans: Vec::new() });
        rows.push(Row { band: Band::Plain, spans: vec![span(1, "↑↓ 이동  Enter 키 바꾸기  Backspace 지우기  Esc 뒤로", Tone::Dim)] });
        Panel { columns: COLUMNS, rows }
    }
}
