//! MixFox (스까런처): the situational keyboard and mouse of SkkaLauncher's input DLL
//! (`bin\xinput1_4.dll`, its `bin\bindings.ini`), read and changed from the menu's key page.
//! The DLL reads the file again when it changes, so a key set here works at once. Lines this does
//! not change (comments, other sections) are kept as they are. Ported from the F1 panel of the
//! earlier SkkaLauncher larp (`keymap_old.rs`).

use std::path::{Path, PathBuf};

/// The controls a key can drive: the file's name and the page's label.
pub const CONTROLS: [(&str, &str); 24] = [
    ("MoveUp", "앞으로"),
    ("MoveDown", "뒤로"),
    ("MoveLeft", "왼쪽"),
    ("MoveRight", "오른쪽"),
    ("RT", "RT (사격·가속)"),
    ("LT", "LT (조준·브레이크)"),
    ("A", "A (점프·확인)"),
    ("B", "B"),
    ("X", "X"),
    ("Y", "Y"),
    ("LB", "LB (무기 선택)"),
    ("RB", "RB"),
    ("LS", "LS (왼쪽 스틱 누르기)"),
    ("RS", "RS (오른쪽 스틱 누르기)"),
    ("Menu", "Menu (일시정지)"),
    ("View", "View"),
    ("DpadUp", "십자키 위"),
    ("DpadDown", "십자키 아래"),
    ("DpadLeft", "십자키 왼쪽"),
    ("DpadRight", "십자키 오른쪽"),
    ("LookUp", "시점 위 (키)"),
    ("LookDown", "시점 아래 (키)"),
    ("LookLeft", "시점 왼쪽 (키)"),
    ("LookRight", "시점 오른쪽 (키)"),
];

/// The parts the page shows: name, the part's id (the DLL's: 0 walking, the lines before any
/// `[section]`; 1 driving; 2 aircraft; 3 bicycle; 4 aiming), the file's header, and where a
/// control it does not name comes from.
pub const SECTIONS: [(&str, usize, &str, &str); 5] = [
    ("걷기", 0, "", ""),
    ("조준", 4, "[조준]", "걷기와 같음"),
    ("차량", 1, "[차량]", "걷기와 같음"),
    ("자전거", 3, "[자전거]", "차량과 같음"),
    ("항공기", 2, "[비행]", "차량과 같음"),
];

/// `bin\bindings.ini`: beside the game's `larp.exe`, the folder above `menyooStuff`.
pub fn path(stuff_dir: &Path) -> PathBuf {
    stuff_dir.parent().unwrap_or(stuff_dir).join("bindings.ini")
}

/// The input DLL is in (SkkaLauncher put it there) and its file is there.
pub fn active(stuff_dir: &Path) -> bool {
    let bin = stuff_dir.parent().unwrap_or(stuff_dir);
    bin.join("xinput1_4.dll").is_file() && path(stuff_dir).is_file()
}

fn read(stuff_dir: &Path) -> String {
    std::fs::read_to_string(path(stuff_dir)).unwrap_or_default().trim_start_matches('\u{feff}').to_owned()
}

/// Which part a `[header]` line starts (9: not one of ours).
fn part(header: &str) -> usize {
    let h = header.to_lowercase();
    if h.contains("자전거") || h.contains("bicycle") || h.contains("bike") || h.contains("cycle") {
        3
    } else if h.contains("비행") || h.contains("항공") || h.contains("fly") || h.contains("air") || h.contains("plane") || h.contains("heli") {
        2
    } else if h.contains("차량") || h.contains("운전") || h.contains("drive") || h.contains("vehicle") || h.contains("car") {
        1
    } else if h.contains("조준") || h.contains("aim") {
        4
    } else {
        9
    }
}

/// Each line with its part (`usize::MAX` for a header).
fn lines(text: &str) -> Vec<(usize, String)> {
    let mut at = 0;
    text.lines()
        .map(|l| {
            if l.trim_start().starts_with('[') {
                at = part(l.trim());
                (usize::MAX, l.to_owned())
            } else {
                (at, l.to_owned())
            }
        })
        .collect()
}

fn name_of(line: &str) -> Option<&str> {
    let body = line.split(['#', ';']).next()?;
    let (name, _) = body.split_once('=')?;
    Some(name.trim())
}

/// The keys of `control` in `section`: `None` when the part does not name it.
pub fn keys(stuff_dir: &Path, section: usize, control: &str) -> Option<String> {
    let text = read(stuff_dir);
    let mut found = None;
    for (at, l) in lines(&text) {
        if at == section && name_of(&l).is_some_and(|n| n.eq_ignore_ascii_case(control)) {
            let body = l.split(['#', ';']).next().unwrap_or("");
            found = body.split_once('=').map(|(_, v)| v.trim().to_owned());
        }
    }
    found
}

/// Sets `control` in `section` to `value` (`None`: the line is taken out, so the part falls back
/// again). Whether the file was written.
pub fn set(stuff_dir: &Path, section: usize, control: &str, value: Option<&str>) -> bool {
    let text = read(stuff_dir);
    let mut out: Vec<(usize, String)> = lines(&text);
    let line = value.map(|v| format!("{control} = {v}"));
    let mine = |(at, l): &(usize, String)| *at == section && name_of(l).is_some_and(|n| n.eq_ignore_ascii_case(control));
    if let Some(i) = out.iter().position(mine) {
        match &line {
            Some(l) => out[i].1 = l.clone(),
            None => {
                out.remove(i);
            }
        }
    } else if let Some(l) = line {
        // After the part's last line, else right under its header when it has one with no lines.
        let header_at = out.iter().position(|(at, h)| *at == usize::MAX && part(h.trim()) == section);
        match out.iter().rposition(|(at, _)| *at == section).or(header_at) {
            Some(i) => out.insert(i + 1, (section, l)),
            None if section == 0 => {
                let first_header = out.iter().position(|(at, _)| *at == usize::MAX).unwrap_or(out.len());
                out.insert(first_header, (0, l));
            }
            None => {
                let header = SECTIONS.iter().find(|s| s.1 == section).map_or("[차량]", |s| s.2);
                out.push((usize::MAX, header.to_owned()));
                out.push((section, l));
            }
        }
    }
    let mut body: String = out.into_iter().map(|(_, l)| l + "\r\n").collect();
    if body.is_empty() {
        body = "\r\n".to_owned();
    }
    std::fs::write(path(stuff_dir), body).is_ok()
}

/// The file's name for virtual key `vk` (what the DLL reads back).
pub fn name(vk: u8) -> Option<String> {
    Some(match vk {
        1 => "Mouse1".into(),
        2 => "Mouse2".into(),
        4 => "Mouse3".into(),
        5 => "Mouse4".into(),
        6 => "Mouse5".into(),
        0x08 => "Backspace".into(),
        0x09 => "Tab".into(),
        0x0D => "Enter".into(),
        0x10 => "Shift".into(),
        0x11 => "Ctrl".into(),
        0x12 => "Alt".into(),
        0x14 => "CapsLock".into(),
        0x1B => "Esc".into(),
        0x20 => "Space".into(),
        0x21 => "PageUp".into(),
        0x22 => "PageDown".into(),
        0x23 => "End".into(),
        0x24 => "Home".into(),
        0x25 => "Left".into(),
        0x26 => "Up".into(),
        0x27 => "Right".into(),
        0x28 => "Down".into(),
        0x2D => "Insert".into(),
        0x2E => "Delete".into(),
        0xA0 => "LShift".into(),
        0xA1 => "RShift".into(),
        0xA2 => "LCtrl".into(),
        0xA3 => "RCtrl".into(),
        b'0'..=b'9' | b'A'..=b'Z' => char::from(vk).to_string(),
        0x70..=0x87 => format!("F{}", vk - 0x6F),
        _ => format!("0x{vk:02X}"),
    })
}

/// `key` added to `old`'s list (`A = Space, Enter`), or alone when `old` is empty.
pub fn with_added(old: Option<String>, key: &str) -> String {
    match old {
        Some(o) if !o.trim().is_empty() => {
            // Commas, or a mistyped `.` / `/` (the input DLL takes those too).
            let mut list: Vec<String> = o.split([',', '.', '/']).map(|k| k.trim().to_owned()).filter(|k| !k.is_empty()).collect();
            if !list.iter().any(|k| k.eq_ignore_ascii_case(key)) {
                list.push(key.to_owned());
            }
            list.join(", ")
        }
        _ => key.to_owned(),
    }
}
