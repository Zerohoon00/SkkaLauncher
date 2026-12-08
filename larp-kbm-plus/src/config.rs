use crate::win32::*;
use std::path::Path;

pub const VK_WHEEL_UP: i32 = 0x101;
pub const VK_WHEEL_DOWN: i32 = 0x102;

#[derive(Clone, Debug)]
pub struct Config {
    pub enabled: bool,
    pub sensitivity: f32,
    pub aim_sensitivity: f32,
    pub ads_sensitivity: f32,
    pub invert_y: bool,
    pub wheel_invert: bool,
    pub keyboard_driving: bool,
    pub lmb_melee: bool,
    pub flight_mouse: bool,
    pub walk_scale: f32,
    pub stick_drag_range: f32,
    pub map_mouse: bool,
    pub map_drag_sens: f32,
    pub map_drag_invert: bool,
    pub map_wheel_invert: bool,

    // Movement (Left Stick)
    pub move_up: Vec<i32>,
    pub move_down: Vec<i32>,
    pub move_left: Vec<i32>,
    pub move_right: Vec<i32>,

    // Standard pad actions (INI names match Larp 1.2.4 Classic PC)
    pub sprint: Vec<i32>,        // Xbox A
    pub confirm: Vec<i32>,       // Xbox A
    pub jump: Vec<i32>,          // Xbox X
    pub reload: Vec<i32>,        // Xbox B
    pub cancel: Vec<i32>,        // Xbox B
    pub enter_vehicle: Vec<i32>, // Xbox Y
    pub interact: Vec<i32>,      // Xbox Y
    pub weapon_wheel: Vec<i32>,  // Xbox LB
    pub cover: Vec<i32>,         // Xbox RB
    pub crouch: Vec<i32>,        // Xbox LS
    pub look_behind: Vec<i32>,   // Xbox RS
    pub focus: Vec<i32>,         // Xbox LS + RS
    pub view: Vec<i32>,          // Xbox Back/View
    pub map: Vec<i32>,           // Xbox Back/View
    pub menu: Vec<i32>,          // Xbox Start/Menu
    pub pause: Vec<i32>,         // Xbox Start/Menu
    pub aim_key: Vec<i32>,       // Xbox LT (+ RMB)
    pub shoot_key: Vec<i32>,     // Xbox RT (+ LMB)
    pub dpad_up: Vec<i32>,
    pub dpad_down: Vec<i32>,
    pub dpad_left: Vec<i32>,
    pub dpad_right: Vec<i32>,

    // Vehicle driving extras (active in Driver seat when keyboard_driving=1)
    pub handbrake: Vec<i32>,   // Xbox A
    pub horn: Vec<i32>,        // Xbox LS
    pub radio_wheel: Vec<i32>, // Xbox D-pad Left
    pub headlights: Vec<i32>,  // Xbox B

    // On-foot slow walk
    pub walk: Vec<i32>,

    // Mouse -> stick & puzzle drag
    pub right_stick_mouse: Vec<i32>,
    pub left_stick_drag: Vec<i32>,
    pub right_stick_drag: Vec<i32>,

    // Aircraft pilot-seat keys
    pub flight_throttle_up: Vec<i32>,
    pub flight_throttle_down: Vec<i32>,
    pub flight_yaw_left: Vec<i32>,
    pub flight_yaw_right: Vec<i32>,
    pub flight_pitch_down: Vec<i32>,
    pub flight_pitch_up: Vec<i32>,
    pub flight_roll_left: Vec<i32>,
    pub flight_roll_right: Vec<i32>,
    pub flight_fire: Vec<i32>,
    pub flight_gear: Vec<i32>,
}

impl Default for Config {
    fn default() -> Self {
        // Larp 1.2.4 Classic PC defaults + all 5 requested features ready to go
        Self {
            enabled: true,
            sensitivity: 1.0,
            aim_sensitivity: 0.0015,
            ads_sensitivity: 0.7,
            invert_y: false,
            wheel_invert: false,
            keyboard_driving: true,
            lmb_melee: true,
            flight_mouse: false,
            walk_scale: 0.4,
            stick_drag_range: 400.0,
            map_mouse: true,
            map_drag_sens: 1.8,
            map_drag_invert: false,
            map_wheel_invert: false,

            move_up: vec![b'W' as i32],
            move_down: vec![b'S' as i32],
            move_left: vec![b'A' as i32],
            move_right: vec![b'D' as i32],

            sprint: vec![VK_SPACE],
            confirm: vec![VK_RETURN],
            jump: vec![b'B' as i32],
            reload: vec![VK_CONTROL],
            cancel: vec![VK_BACK],
            enter_vehicle: vec![b'F' as i32, b'E' as i32],
            interact: vec![],
            weapon_wheel: vec![VK_TAB],
            cover: vec![b'Q' as i32, VK_MBUTTON],
            crouch: vec![VK_SHIFT],
            look_behind: vec![b'C' as i32],
            focus: vec![VK_CAPITAL],
            view: vec![b'V' as i32, b'M' as i32],
            map: vec![],
            menu: vec![VK_ESCAPE],
            pause: vec![b'P' as i32],
            aim_key: vec![b'Z' as i32],
            shoot_key: vec![b'X' as i32],
            dpad_up: vec![VK_UP, b'T' as i32],
            dpad_down: vec![VK_DOWN],
            dpad_left: vec![VK_LEFT],
            dpad_right: vec![VK_RIGHT],

            handbrake: vec![VK_SPACE],
            horn: vec![b'G' as i32],
            radio_wheel: vec![b'Q' as i32],
            headlights: vec![b'H' as i32],

            walk: vec![b'G' as i32],

            right_stick_mouse: vec![VK_MENU],
            left_stick_drag: vec![VK_XBUTTON1],
            right_stick_drag: vec![b'R' as i32, VK_XBUTTON2],

            flight_throttle_up: vec![VK_ADD],
            flight_throttle_down: vec![VK_SUBTRACT],
            flight_yaw_left: vec![b'Q' as i32, VK_NUMPAD0 + 7],
            flight_yaw_right: vec![b'E' as i32, VK_NUMPAD0 + 9],
            flight_pitch_down: vec![b'W' as i32, VK_NUMPAD0 + 8],
            flight_pitch_up: vec![b'S' as i32, VK_NUMPAD0 + 5],
            flight_roll_left: vec![b'A' as i32, VK_NUMPAD0 + 4],
            flight_roll_right: vec![b'D' as i32, VK_NUMPAD0 + 6],
            flight_fire: vec![VK_SPACE, VK_NUMPAD0],
            flight_gear: vec![b'G' as i32],
        }
    }
}

impl Config {
    pub fn has_any_flight_keys(&self) -> bool {
        !self.flight_throttle_up.is_empty()
            || !self.flight_throttle_down.is_empty()
            || !self.flight_yaw_left.is_empty()
            || !self.flight_yaw_right.is_empty()
            || !self.flight_pitch_down.is_empty()
            || !self.flight_pitch_up.is_empty()
            || !self.flight_roll_left.is_empty()
            || !self.flight_roll_right.is_empty()
            || !self.flight_fire.is_empty()
            || !self.flight_gear.is_empty()
    }

    pub fn is_flight_claimed(&self, vk: i32) -> bool {
        self.flight_throttle_up.contains(&vk)
            || self.flight_throttle_down.contains(&vk)
            || self.flight_yaw_left.contains(&vk)
            || self.flight_yaw_right.contains(&vk)
            || self.flight_pitch_down.contains(&vk)
            || self.flight_pitch_up.contains(&vk)
            || self.flight_roll_left.contains(&vk)
            || self.flight_roll_right.contains(&vk)
            || self.flight_fire.contains(&vk)
            || self.flight_gear.contains(&vk)
    }

    pub fn is_driving_extra_claimed(&self, vk: i32) -> bool {
        self.horn.contains(&vk) || self.radio_wheel.contains(&vk) || self.headlights.contains(&vk)
    }

    pub fn mouse_button_bound_explicitly(&self, vk: i32) -> bool {
        let lists: &[&[i32]] = &[
            &self.sprint,
            &self.confirm,
            &self.jump,
            &self.reload,
            &self.cancel,
            &self.enter_vehicle,
            &self.interact,
            &self.weapon_wheel,
            &self.cover,
            &self.crouch,
            &self.look_behind,
            &self.focus,
            &self.view,
            &self.map,
            &self.menu,
            &self.pause,
            &self.aim_key,
            &self.shoot_key,
            &self.dpad_up,
            &self.dpad_down,
            &self.dpad_left,
            &self.dpad_right,
            &self.handbrake,
            &self.horn,
            &self.radio_wheel,
            &self.headlights,
            &self.left_stick_drag,
            &self.right_stick_drag,
            &self.right_stick_mouse,
        ];
        lists.iter().any(|l| l.contains(&vk))
    }

    pub fn load_from_file(path: &Path) -> Self {
        let mut cfg = Self::default();
        if let Ok(bytes) = std::fs::read(path) {
            let text = decode_ini_bytes(&bytes);
            cfg.apply_ini(&text);
        }
        cfg
    }

    pub fn apply_ini(&mut self, text: &str) {
        for raw_line in text.lines() {
            let line = strip_comment(raw_line).trim();
            if line.is_empty() || line.starts_with('[') {
                continue;
            }
            let Some((k, v)) = line.split_once('=') else {
                continue;
            };
            let key = k.trim().to_ascii_lowercase();
            let val = v.trim();
            match key.as_str() {
                "enabled" => self.enabled = parse_bool(val, self.enabled),
                "sensitivity" => {
                    if let Ok(f) = val.parse::<f32>() {
                        if f.is_finite() {
                            self.sensitivity = f.clamp(0.05, 10.0);
                        }
                    }
                }
                "aim_sensitivity" | "aimsensitivity" => {
                    if let Ok(f) = val.parse::<f32>() {
                        if f.is_finite() {
                            self.aim_sensitivity = f.clamp(0.00005, 0.05);
                        }
                    }
                }
                "ads_sensitivity" => {
                    if let Ok(f) = val.parse::<f32>() {
                        if f.is_finite() {
                            self.ads_sensitivity = f.clamp(0.1, 2.0);
                        }
                    }
                }
                "invert_y" | "inverty" => self.invert_y = parse_bool(val, self.invert_y),
                "wheel_invert" => self.wheel_invert = parse_bool(val, self.wheel_invert),
                "keyboard_driving" => {
                    self.keyboard_driving = parse_bool(val, self.keyboard_driving)
                }
                "lmb_melee" => self.lmb_melee = parse_bool(val, self.lmb_melee),
                "flight_mouse" => self.flight_mouse = parse_bool(val, self.flight_mouse),
                "walk_scale" => {
                    if let Ok(f) = val.parse::<f32>() {
                        if f.is_finite() {
                            self.walk_scale = f.clamp(0.1, 1.0);
                        }
                    }
                }
                "stick_drag_range" => {
                    if let Ok(f) = val.parse::<f32>() {
                        if f.is_finite() {
                            self.stick_drag_range = f.clamp(50.0, 5000.0);
                        }
                    }
                }
                "map_mouse" | "menumouse" | "menu_mouse" => {
                    self.map_mouse = parse_bool(val, self.map_mouse)
                }
                "map_drag_sens" => {
                    if let Ok(f) = val.parse::<f32>() {
                        if f.is_finite() {
                            self.map_drag_sens = f.clamp(0.1, 10.0);
                        }
                    }
                }
                "map_drag_invert" => self.map_drag_invert = parse_bool(val, self.map_drag_invert),
                "map_wheel_invert" => {
                    self.map_wheel_invert = parse_bool(val, self.map_wheel_invert)
                }
                "move_up" | "moveup" => self.move_up = parse_key_list(val),
                "move_down" | "movedown" => self.move_down = parse_key_list(val),
                "move_left" | "moveleft" => self.move_left = parse_key_list(val),
                "move_right" | "moveright" => self.move_right = parse_key_list(val),
                "sprint" | "a" => self.sprint = parse_key_list(val),
                "confirm" => self.confirm = parse_key_list(val),
                "jump" | "x" => self.jump = parse_key_list(val),
                "reload" | "b" => self.reload = parse_key_list(val),
                "cancel" => self.cancel = parse_key_list(val),
                "enter_vehicle" | "y" => self.enter_vehicle = parse_key_list(val),
                "interact" => self.interact = parse_key_list(val),
                "weapon_wheel" | "lb" => self.weapon_wheel = parse_key_list(val),
                "cover" | "rb" => self.cover = parse_key_list(val),
                "crouch" | "ls" => self.crouch = parse_key_list(val),
                "look_behind" | "rs" => self.look_behind = parse_key_list(val),
                "focus" => self.focus = parse_key_list(val),
                "view" => self.view = parse_key_list(val),
                "map" => self.map = parse_key_list(val),
                "menu" => self.menu = parse_key_list(val),
                "pause" => self.pause = parse_key_list(val),
                "aim_key" | "lt" => self.aim_key = parse_key_list(val),
                "shoot_key" | "rt" => self.shoot_key = parse_key_list(val),
                "dpad_up" | "dpadup" => self.dpad_up = parse_key_list(val),
                "dpad_down" | "dpaddown" => self.dpad_down = parse_key_list(val),
                "dpad_left" | "dpadleft" => self.dpad_left = parse_key_list(val),
                "dpad_right" | "dpadright" => self.dpad_right = parse_key_list(val),
                "handbrake" => self.handbrake = parse_key_list(val),
                "horn" => self.horn = parse_key_list(val),
                "radio_wheel" => self.radio_wheel = parse_key_list(val),
                "headlights" => self.headlights = parse_key_list(val),
                "walk" => self.walk = parse_key_list(val),
                "right_stick_mouse" | "rightstickmouse" => {
                    self.right_stick_mouse = parse_key_list(val)
                }
                "left_stick_drag" => self.left_stick_drag = parse_key_list(val),
                "right_stick_drag" => self.right_stick_drag = parse_key_list(val),
                "flight_throttle_up" => self.flight_throttle_up = parse_key_list(val),
                "flight_throttle_down" => self.flight_throttle_down = parse_key_list(val),
                "flight_yaw_left" => self.flight_yaw_left = parse_key_list(val),
                "flight_yaw_right" => self.flight_yaw_right = parse_key_list(val),
                "flight_pitch_down" => self.flight_pitch_down = parse_key_list(val),
                "flight_pitch_up" => self.flight_pitch_up = parse_key_list(val),
                "flight_roll_left" => self.flight_roll_left = parse_key_list(val),
                "flight_roll_right" => self.flight_roll_right = parse_key_list(val),
                "flight_fire" => self.flight_fire = parse_key_list(val),
                "flight_gear" => self.flight_gear = parse_key_list(val),
                _ => {}
            }
        }
    }
}

fn decode_ini_bytes(bytes: &[u8]) -> String {
    if bytes.starts_with(&[0xFF, 0xFE]) {
        let u16s: Vec<u16> = bytes[2..]
            .chunks_exact(2)
            .map(|c| u16::from_le_bytes([c[0], c[1]]))
            .collect();
        String::from_utf16_lossy(&u16s)
    } else if bytes.starts_with(&[0xEF, 0xBB, 0xBF]) {
        String::from_utf8_lossy(&bytes[3..]).into_owned()
    } else {
        String::from_utf8_lossy(bytes).into_owned()
    }
}

fn strip_comment(line: &str) -> &str {
    let mut end = line.len();
    for ch in [';', '#'] {
        if let Some(i) = line.find(ch) {
            if i < end {
                end = i;
            }
        }
    }
    &line[..end]
}

fn parse_bool(s: &str, def: bool) -> bool {
    match s.trim().to_ascii_lowercase().as_str() {
        "1" | "true" | "yes" | "on" => true,
        "0" | "false" | "no" | "off" => false,
        _ => def,
    }
}

pub fn parse_key_list(val: &str) -> Vec<i32> {
    let trimmed = val.trim();
    if trimmed.is_empty() || trimmed.eq_ignore_ascii_case("none") {
        return Vec::new();
    }
    let mut out = Vec::new();
    for tok in trimmed.split(',') {
        if let Some(vk) = parse_key_name(tok.trim()) {
            if !out.contains(&vk) {
                out.push(vk);
            }
        }
    }
    out
}

pub fn parse_key_name(raw: &str) -> Option<i32> {
    let s = raw.trim();
    if s.is_empty() || s.eq_ignore_ascii_case("none") {
        return None;
    }
    if s.len() == 1 {
        let b = s.as_bytes()[0].to_ascii_uppercase();
        if b.is_ascii_uppercase() || b.is_ascii_digit() {
            return Some(b as i32);
        }
    }
    let u = s.to_ascii_uppercase();
    if let Some(hex) = u.strip_prefix("0X") {
        if let Ok(v) = i32::from_str_radix(hex, 16) {
            if (1..=0xFE).contains(&v) {
                return Some(v);
            }
        }
    }
    if let Some(rest) = u.strip_prefix('F') {
        if let Ok(n) = rest.parse::<i32>() {
            if (1..=24).contains(&n) {
                return Some(VK_F1 + n - 1);
            }
        }
    }
    if let Some(rest) = u.strip_prefix("NUMPAD").or_else(|| u.strip_prefix("NUM")) {
        if rest.len() == 1 {
            let b = rest.as_bytes()[0];
            if b.is_ascii_digit() {
                return Some(VK_NUMPAD0 + (b - b'0') as i32);
            }
        }
        match rest {
            "ADD" | "+" | "PLUS" => return Some(VK_ADD),
            "SUBTRACT" | "SUB" | "-" | "MINUS" => return Some(VK_SUBTRACT),
            "MULTIPLY" | "MUL" | "*" => return Some(VK_MULTIPLY),
            "DIVIDE" | "DIV" | "/" => return Some(VK_DIVIDE),
            "DECIMAL" | "DOT" | "." => return Some(VK_DECIMAL),
            _ => {}
        }
    }
    match u.as_str() {
        "SHIFT" => Some(VK_SHIFT),
        "LSHIFT" => Some(VK_LSHIFT),
        "RSHIFT" => Some(VK_RSHIFT),
        "CTRL" | "CONTROL" => Some(VK_CONTROL),
        "LCTRL" | "LCONTROL" => Some(VK_LCONTROL),
        "RCTRL" | "RCONTROL" => Some(VK_RCONTROL),
        "ALT" | "MENU" => Some(VK_MENU),
        "LALT" => Some(VK_LMENU),
        "RALT" => Some(VK_RMENU),
        "SPACE" => Some(VK_SPACE),
        "ENTER" | "RETURN" => Some(VK_RETURN),
        "BACKSPACE" | "BACK" => Some(VK_BACK),
        "TAB" => Some(VK_TAB),
        "ESC" | "ESCAPE" => Some(VK_ESCAPE),
        "CAPSLOCK" | "CAPS" => Some(VK_CAPITAL),
        "UP" => Some(VK_UP),
        "DOWN" => Some(VK_DOWN),
        "LEFT" => Some(VK_LEFT),
        "RIGHT" => Some(VK_RIGHT),
        "INSERT" | "INS" => Some(VK_INSERT),
        "DELETE" | "DEL" => Some(VK_DELETE),
        "HOME" => Some(VK_HOME),
        "END" => Some(VK_END),
        "PAGEUP" | "PGUP" => Some(VK_PRIOR),
        "PAGEDOWN" | "PGDN" => Some(VK_NEXT),
        "MOUSE1" | "LMB" => Some(VK_LBUTTON),
        "MOUSE2" | "RMB" => Some(VK_RBUTTON),
        "MOUSE3" | "MMB" => Some(VK_MBUTTON),
        "MOUSE4" | "XBUTTON1" => Some(VK_XBUTTON1),
        "MOUSE5" | "XBUTTON2" => Some(VK_XBUTTON2),
        "WHEELUP" => Some(VK_WHEEL_UP),
        "WHEELDOWN" => Some(VK_WHEEL_DOWN),
        _ => None,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parses_all_five_features_from_ini() {
        let ini = r#"
            sensitivity = 1.5
            aim_sensitivity = 0.0012
            ads_sensitivity = 0.55
            lmb_melee = 1
            flight_mouse = 1
            keyboard_driving = 1
            horn = G
            radio_wheel = Q
            headlights = H
            left_stick_drag = MOUSE4
            right_stick_drag = R, MOUSE5
            stick_drag_range = 350
            flight_throttle_up = NUMADD
            flight_throttle_down = NUMSUBTRACT
            flight_yaw_left = Q, NUM7
            flight_fire = SPACE, NUM0
            flight_gear = G
            interact = none
        "#;
        let mut cfg = Config::default();
        cfg.apply_ini(ini);
        assert!((cfg.sensitivity - 1.5).abs() < 1e-6);
        assert!((cfg.aim_sensitivity - 0.0012).abs() < 1e-6);
        assert!((cfg.ads_sensitivity - 0.55).abs() < 1e-6);
        assert!(cfg.lmb_melee);
        assert!(cfg.flight_mouse);
        assert_eq!(cfg.horn, vec![b'G' as i32]);
        assert_eq!(cfg.radio_wheel, vec![b'Q' as i32]);
        assert_eq!(cfg.headlights, vec![b'H' as i32]);
        assert_eq!(cfg.left_stick_drag, vec![VK_XBUTTON1]);
        assert_eq!(cfg.right_stick_drag, vec![b'R' as i32, VK_XBUTTON2]);
        assert!((cfg.stick_drag_range - 350.0).abs() < 1e-6);
        assert_eq!(cfg.flight_throttle_up, vec![VK_ADD]);
        assert_eq!(cfg.flight_throttle_down, vec![VK_SUBTRACT]);
        assert_eq!(cfg.flight_yaw_left, vec![b'Q' as i32, VK_NUMPAD0 + 7]);
        assert_eq!(cfg.flight_fire, vec![VK_SPACE, VK_NUMPAD0]);
        assert!(cfg.interact.is_empty());
    }
}
