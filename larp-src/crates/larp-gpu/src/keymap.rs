//! MixFox (스까런처): larp's own mouse and keyboard keys (gamingwithhomie's `controls.ini`, read
//! by `larp_hle`'s `gameinput::mouse`, again whenever it changes) read and changed from the F4
//! panel's KEYS page (`crate::cheats_view`). The file is `LARP_CONTROLS_INI`, else the CNF
//! folder's `controls.ini`. Lines this does not change (comments, the others) are kept.

use std::path::PathBuf;

/// The actions a key can do: the file's name, the panel's label, and the key larp uses when the
/// file names none. Mouse buttons are fixed (left RT, right LT, middle RS, side LB/RB, wheel
/// d-pad left/right) and are not listed.
pub const CONTROLS: [(&str, &str, &str); 25] = [
    ("move_up", "앞으로", "W"),
    ("move_down", "뒤로", "S"),
    ("move_left", "왼쪽", "A"),
    ("move_right", "오른쪽", "D"),
    ("sprint", "달리기 (A)", "SHIFT"),
    ("confirm", "확인 (A)", "ENTER"),
    ("jump", "점프 (X)", "SPACE"),
    ("reload", "장전 (B)", "R"),
    ("cancel", "취소·뒤로 (B)", "BACKSPACE"),
    ("enter_vehicle", "차 타기·내리기 (Y)", "F"),
    ("interact", "상호작용 (십자키 오른쪽)", "E"),
    ("weapon_wheel", "무기 휠 (LB)", "TAB"),
    ("cover", "엄폐 (RB)", "Q"),
    ("crouch", "웅크리기 (LS)", "CTRL"),
    ("look_behind", "뒤돌아보기 (RS)", "C"),
    ("view", "시점 바꾸기 (View)", "V"),
    ("menu", "일시정지 (Menu)", "ESC"),
    ("pause", "일시정지 2 (Menu)", "P"),
    ("map", "지도 (Menu)", "M"),
    ("aim_key", "조준 키 (LT, 마우스 오른쪽과 같이)", "Z"),
    ("shoot_key", "사격 키 (RT, 마우스 왼쪽과 같이)", "X"),
    ("dpad_up", "십자키 위", "UP"),
    ("dpad_down", "십자키 아래", "DOWN"),
    ("dpad_left", "십자키 왼쪽", "LEFT"),
    ("dpad_right", "십자키 오른쪽", "RIGHT"),
];

fn path() -> Option<PathBuf> {
    if let Some(p) = std::env::var_os("LARP_CONTROLS_INI").filter(|p| !p.is_empty()) {
        return Some(PathBuf::from(p));
    }
    Some(std::env::current_exe().ok()?.parent()?.parent()?.join("controls.ini"))
}

/// Whether larp's own mouse and keyboard is on (`LARP_CONTROLS=mnk`, as the launcher sets it).
pub fn present() -> bool {
    std::env::var("LARP_CONTROLS").is_ok_and(|v| v.trim().eq_ignore_ascii_case("mnk")) || path().is_some_and(|p| p.is_file())
}

fn read() -> String {
    path().and_then(|p| std::fs::read_to_string(p).ok()).unwrap_or_default().trim_start_matches('\u{feff}').to_owned()
}

fn name_of(line: &str) -> Option<String> {
    let body = line.split([';', '#']).next()?;
    let (name, _) = body.split_once('=')?;
    Some(name.trim().to_ascii_lowercase())
}

/// The key of `control`: the file's, else larp's default.
pub fn key(control: &str) -> String {
    for l in read().lines() {
        if name_of(l).as_deref() == Some(control) {
            let body = l.split([';', '#']).next().unwrap_or("");
            if let Some((_, v)) = body.split_once('=') {
                return v.trim().to_owned();
            }
        }
    }
    CONTROLS.iter().find(|c| c.0 == control).map_or(String::new(), |c| c.2.to_owned())
}

/// Sets `control` to `value`; whether the file was written.
pub fn set(control: &str, value: &str) -> bool {
    let Some(path) = path() else { return false };
    let text = read();
    let mut found = false;
    let mut out: Vec<String> = text
        .lines()
        .map(|l| {
            if !found && name_of(l).as_deref() == Some(control) {
                found = true;
                format!("{control} = {value}")
            } else {
                l.to_owned()
            }
        })
        .collect();
    if !found {
        out.push(format!("{control} = {value}"));
    }
    std::fs::write(path, out.join("\r\n") + "\r\n").is_ok()
}

/// The file's name for virtual key `vk` (as larp reads it back); `None` for a mouse button.
pub fn name(vk: u8) -> Option<String> {
    Some(match vk {
        1..=6 => return None,
        0x08 => "BACKSPACE".into(),
        0x09 => "TAB".into(),
        0x0D => "ENTER".into(),
        0x10 => "SHIFT".into(),
        0x11 => "CTRL".into(),
        0x12 => "ALT".into(),
        0x14 => "CAPSLOCK".into(),
        0x1B => "ESC".into(),
        0x20 => "SPACE".into(),
        0x21 => "PAGEUP".into(),
        0x22 => "PAGEDOWN".into(),
        0x23 => "END".into(),
        0x24 => "HOME".into(),
        0x25 => "LEFT".into(),
        0x26 => "UP".into(),
        0x27 => "RIGHT".into(),
        0x28 => "DOWN".into(),
        0x2D => "INSERT".into(),
        0x2E => "DELETE".into(),
        b'0'..=b'9' | b'A'..=b'Z' => char::from(vk).to_string(),
        0x60..=0x69 => format!("NUM{}", vk - 0x60),
        0x70..=0x7B => format!("F{}", vk - 0x6F),
        _ => format!("0x{vk:02X}"),
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn names() {
        assert_eq!(name(0x41).as_deref(), Some("A"));
        assert_eq!(name(0x72).as_deref(), Some("F3"));
        assert_eq!(name(1), None);
        assert_eq!(name_of("Jump = SPACE ; x").as_deref(), Some("jump"));
    }
}
