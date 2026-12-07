//! MixFox (스까런처): the old keyboard and mouse (`LARP_KEYS=old`: SkkaLauncher's mouse DLL,
//! keys by situation). The mouse DLL's `bindings.ini` read and changed from the F4 panel's KEYS
//! page (`crate::cheats_view`). The file is beside `larp.exe` (`bin\bindings.ini`); the DLL
//! reads it again when it changes, so a key set here works at once. Lines this does not change
//! (comments, other sections) are kept as they are.

use std::path::PathBuf;

/// The controls a key can drive: the file's name and the panel's label.
pub const CONTROLS: [(&str, &str); 24] = [
    ("MoveUp", "앞으로"),
    ("MoveDown", "뒤로"),
    ("MoveLeft", "왼쪽"),
    ("MoveRight", "오른쪽"),
    ("RT", "RT (사격)"),
    ("LT", "LT (조준)"),
    ("A", "A (점프)"),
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

/// The parts the page shows, in its order: name, the part's id (the DLL's: 0 walking, the lines
/// before any `[section]`; 1 driving; 2 aircraft; 3 bicycle; 4 aiming, while walking with the
/// aim key held), the file's header, and where a control it does not name comes from.
pub const SECTIONS: [(&str, usize, &str, &str); 5] = [
    ("걷기", 0, "", ""),
    ("조준", 4, "[조준]", "걷기와 같음"),
    ("차량", 1, "[차량]", "걷기와 같음"),
    ("자전거", 3, "[자전거]", "차량과 같음"),
    ("항공기", 2, "[비행]", "차량과 같음"),
];

fn path() -> Option<PathBuf> {
    Some(std::env::current_exe().ok()?.parent()?.join("bindings.ini"))
}

/// Whether the old keyboard and mouse is the one asked for (`LARP_KEYS=old`) and its file is there.
pub fn active() -> bool {
    std::env::var("LARP_KEYS").is_ok_and(|v| v.trim().eq_ignore_ascii_case("old")) && present()
}

/// Whether the file is there (keyboard play is on).
pub fn present() -> bool {
    path().is_some_and(|p| p.is_file())
}

fn read() -> String {
    path().and_then(|p| std::fs::read_to_string(p).ok()).unwrap_or_default().trim_start_matches('\u{feff}').to_owned()
}

/// Which part a `[header]` line starts: 0 walking (and unknown parts' lines are not ours: 9),
/// 1 driving, 2 flying.
fn part(header: &str) -> usize {
    let h = header.to_lowercase();
    if h.contains("차량") || h.contains("운전") || h.contains("drive") {
        1
    } else if h.contains("비행") || h.contains("항공") || h.contains("fly") || h.contains("air") {
        2
    } else if h.contains("자전거") || h.contains("bicycle") || h.contains("bike") {
        3
    } else if h.contains("조준") || h.contains("aim") {
        4
    } else {
        9
    }
}

/// Each line with its part.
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
    let body = line.split('#').next()?;
    let (name, _) = body.split_once('=')?;
    Some(name.trim())
}

/// The keys of `control` in `section`: `None` when the part does not name it.
pub fn keys(section: usize, control: &str) -> Option<String> {
    let text = read();
    let mut found = None;
    for (at, l) in lines(&text) {
        if at == section && name_of(&l).is_some_and(|n| n.eq_ignore_ascii_case(control)) {
            let body = l.split('#').next().unwrap_or("");
            found = body.split_once('=').map(|(_, v)| v.trim().to_owned());
        }
    }
    found
}

/// Sets `control` in `section` to `value` (`None`: the line is taken out, so driving uses the
/// walking keys again). Whether the file was written.
pub fn set(section: usize, control: &str, value: Option<&str>) -> bool {
    let Some(path) = path() else { return false };
    let text = read();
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
        // After the part's last line, else (driving with no part yet) a new part at the end.
        match out.iter().rposition(|(at, _)| *at == section) {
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
    std::fs::write(path, body).is_ok()
}

/// The file's name for virtual key `vk` (what the DLL reads back); `None` for a key it does
/// not take.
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
        b'0'..=b'9' | b'A'..=b'Z' => char::from(vk).to_string(),
        0x70..=0x87 => format!("F{}", vk - 0x6F),
        _ => format!("0x{vk:02X}"),
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parts() {
        let l = lines("A = Space\n[차량]\nRT = W\n");
        assert_eq!(l[0].0, 0);
        assert_eq!(l[1].0, usize::MAX);
        assert_eq!(l[2].0, 1);
        assert_eq!(name(0x41).as_deref(), Some("A"));
        assert_eq!(name(0x72).as_deref(), Some("F3"));
    }
}
