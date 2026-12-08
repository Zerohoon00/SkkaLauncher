use crate::camera_hook;
use crate::config::{Config, VK_WHEEL_DOWN, VK_WHEEL_UP};
use crate::game_mem::{self, Seat};
use crate::win32::*;
use std::ffi::c_void;
use std::fs::OpenOptions;
use std::io::Write;
use std::path::PathBuf;
use std::sync::atomic::{AtomicBool, AtomicI32, AtomicIsize, AtomicU64, AtomicUsize, Ordering};
use std::sync::{Mutex, OnceLock};
use std::time::SystemTime;

static ROOT_DIR: OnceLock<PathBuf> = OnceLock::new();
static BIN_DIR: OnceLock<PathBuf> = OnceLock::new();
static CONFIG: OnceLock<Mutex<Config>> = OnceLock::new();
static CONFIG_MTIME: OnceLock<Mutex<Option<SystemTime>>> = OnceLock::new();
static DRAG_STATE: OnceLock<Mutex<DragState>> = OnceLock::new();
static STICK_SMOOTH: OnceLock<Mutex<(f32, f32)>> = OnceLock::new();
static WHEEL_XY: OnceLock<Mutex<(f32, f32)>> = OnceLock::new();
static MENU_MOUSE: OnceLock<Mutex<MenuMouseState>> = OnceLock::new();
static IJKL_RAMP: OnceLock<Mutex<IjklRamp>> = OnceLock::new();

static STARTED: AtomicBool = AtomicBool::new(false);
static CAPTURED: AtomicBool = AtomicBool::new(false);
static KEYS_ON: AtomicBool = AtomicBool::new(false);
static RELEASED: AtomicBool = AtomicBool::new(false);
static MENU_MOUSE_ACTIVE: AtomicBool = AtomicBool::new(false);
static MOUSE_ON_PAD: AtomicBool = AtomicBool::new(false);
static ARMED_AIMING: AtomicBool = AtomicBool::new(false);
static WEAPON_WHEEL_HELD: AtomicBool = AtomicBool::new(false);

static CAM_DX: AtomicI32 = AtomicI32::new(0);
static CAM_DY: AtomicI32 = AtomicI32::new(0);
static PAD_DX: AtomicI32 = AtomicI32::new(0);
static PAD_DY: AtomicI32 = AtomicI32::new(0);
static MENU_DX: AtomicI32 = AtomicI32::new(0);
static MENU_DY: AtomicI32 = AtomicI32::new(0);
static WHEEL_UP_UNTIL: AtomicU64 = AtomicU64::new(0);
static WHEEL_DOWN_UNTIL: AtomicU64 = AtomicU64::new(0);
static MENU_WHEEL_UP_UNTIL: AtomicU64 = AtomicU64::new(0);
static MENU_WHEEL_DOWN_UNTIL: AtomicU64 = AtomicU64::new(0);

static GAME_HWND: AtomicUsize = AtomicUsize::new(0);
static HIDDEN_HWND: AtomicUsize = AtomicUsize::new(0);
static SUBCLASSED_HWND: AtomicUsize = AtomicUsize::new(0);
static SAVED_CURSOR: AtomicUsize = AtomicUsize::new(0);
static ORIG_WNDPROC: AtomicIsize = AtomicIsize::new(0);

#[derive(Default, Clone, Copy)]
struct DragAxis {
    x: f32,
    y: f32,
}

#[derive(Default)]
struct DragState {
    left: DragAxis,
    right: DragAxis,
}

#[derive(Default)]
struct MenuMouseState {
    lmb_down: bool,
    lmb_drag_x: i32,
    lmb_drag_y: i32,
    lmb_dragged: bool,
    mmb_down: bool,
    mmb_drag_x: i32,
    mmb_drag_y: i32,
    mmb_dragged: bool,
    rmb_was_down: bool,
    x1_was_down: bool,
    x2_was_down: bool,
    pan_x: f32,
    pan_y: f32,
    pan_last_ms: u64,
    pulse_a_until: u64,
    pulse_b_until: u64,
    pulse_x_until: u64,
    pulse_lb_until: u64,
    pulse_rb_until: u64,
    logged_once: bool,
}

#[derive(Default)]
struct IjklRamp {
    x: f32,
    y: f32,
    last_ms: u64,
}

impl IjklRamp {
    fn step(&mut self, target_x: f32, target_y: f32, now_ms: u64) -> (f32, f32) {
        let dt_ms = if self.last_ms == 0 {
            16
        } else {
            now_ms.saturating_sub(self.last_ms).clamp(1, 100)
        };
        self.last_ms = now_ms;
        let dt = dt_ms as f32 / 1000.0;
        let approach = |cur: f32, tgt: f32| -> f32 {
            let rate = if tgt == 0.0 { 10.0 } else { 6.2 }; // ~160ms ramp up, ~100ms release
            let diff = tgt - cur;
            let step = rate * dt;
            if diff.abs() <= step {
                tgt
            } else {
                cur + diff.signum() * step
            }
        };
        self.x = approach(self.x, target_x);
        self.y = approach(self.y, target_y);
        normalize_unit_circle(self.x, self.y)
    }
}

impl MenuMouseState {
    fn reset(&mut self) {
        *self = Self::default();
    }

    fn update(
        &mut self,
        now_ms: u64,
        in_client: bool,
        lmb: bool,
        mmb: bool,
        rmb: bool,
        x1: bool,
        x2: bool,
        mdx: i32,
        mdy: i32,
        sens: f32,
        invert_drag: bool,
    ) -> (WORD, f32, f32) {
        // LMB: drag > 4px pans map; short click pulses A (waypoint / confirm)
        if lmb && !self.lmb_down && in_client {
            self.lmb_down = true;
            self.lmb_drag_x = 0;
            self.lmb_drag_y = 0;
            self.lmb_dragged = false;
        } else if lmb && self.lmb_down {
            self.lmb_drag_x += mdx;
            self.lmb_drag_y += mdy;
            if self.lmb_drag_x * self.lmb_drag_x + self.lmb_drag_y * self.lmb_drag_y >= 16 {
                self.lmb_dragged = true;
            }
        } else if !lmb && self.lmb_down {
            if !self.lmb_dragged {
                self.pulse_a_until = now_ms + 110;
            }
            self.lmb_down = false;
            self.lmb_dragged = false;
        }

        // MMB: drag > 4px pans map; short click pulses X
        if mmb && !self.mmb_down && in_client {
            self.mmb_down = true;
            self.mmb_drag_x = 0;
            self.mmb_drag_y = 0;
            self.mmb_dragged = false;
        } else if mmb && self.mmb_down {
            self.mmb_drag_x += mdx;
            self.mmb_drag_y += mdy;
            if self.mmb_drag_x * self.mmb_drag_x + self.mmb_drag_y * self.mmb_drag_y >= 16 {
                self.mmb_dragged = true;
            }
        } else if !mmb && self.mmb_down {
            if !self.mmb_dragged {
                self.pulse_x_until = now_ms + 110;
            }
            self.mmb_down = false;
            self.mmb_dragged = false;
        }

        // RMB press -> B (back)
        if rmb && !self.rmb_was_down && in_client {
            self.pulse_b_until = now_ms + 110;
        }
        self.rmb_was_down = rmb;

        // Side buttons -> LB / RB (switch pause menu tabs)
        if x1 && !self.x1_was_down && in_client {
            self.pulse_lb_until = now_ms + 110;
        }
        self.x1_was_down = x1;
        if x2 && !self.x2_was_down && in_client {
            self.pulse_rb_until = now_ms + 110;
        }
        self.x2_was_down = x2;

        // Time-based smooth pan stick while dragging (poll-rate independent, clears 24% Xbox deadzone!)
        let dt_ms = if self.pan_last_ms == 0 {
            16
        } else {
            now_ms.saturating_sub(self.pan_last_ms).min(120)
        };
        self.pan_last_ms = now_ms;

        let dragging = (self.lmb_down && self.lmb_dragged) || (self.mmb_down && self.mmb_dragged);
        if dragging {
            if !self.logged_once {
                self.logged_once = true;
                log_line("map_mouse: active drag detected");
            }
            // Decay over ~95ms real time (independent of whether XInput is polled at 60Hz or 1000Hz)
            if dt_ms > 0 {
                let decay = (-((dt_ms as f32) / 95.0)).exp();
                self.pan_x *= decay;
                self.pan_y *= decay;
            }
            if mdx != 0 || mdy != 0 {
                let sign = if invert_drag { 1.0 } else { -1.0 };
                let add_x = (mdx as f32) * sign * 0.045 * sens;
                let add_y = -(mdy as f32) * sign * 0.045 * sens;
                self.pan_x = (self.pan_x + add_x).clamp(-1.0, 1.0);
                self.pan_y = (self.pan_y + add_y).clamp(-1.0, 1.0);
            }
            if self.pan_x.abs() < 0.02 && self.pan_y.abs() < 0.02 {
                self.pan_x = 0.0;
                self.pan_y = 0.0;
            }
        } else {
            self.pan_x = 0.0;
            self.pan_y = 0.0;
        }

        let mut btns: WORD = 0;
        if now_ms < self.pulse_a_until {
            btns |= XINPUT_GAMEPAD_A;
        }
        if now_ms < self.pulse_b_until {
            btns |= XINPUT_GAMEPAD_B;
        }
        if now_ms < self.pulse_x_until {
            btns |= XINPUT_GAMEPAD_X;
        }
        if now_ms < self.pulse_lb_until {
            btns |= XINPUT_GAMEPAD_LEFT_SHOULDER;
        }
        if now_ms < self.pulse_rb_until {
            btns |= XINPUT_GAMEPAD_RIGHT_SHOULDER;
        }
        // Boost non-zero drag output above GTA VI's 24% Left-Stick deadzone (map [0.05..1.0] -> [0.36..1.0])
        let (mut px, mut py) = normalize_unit_circle(self.pan_x, self.pan_y);
        let mag = (px * px + py * py).sqrt();
        if mag >= 0.05 {
            let boosted = 0.36 + (mag.min(1.0) * 0.64);
            px = px / mag * boosted;
            py = py / mag * boosted;
        } else {
            px = 0.0;
            py = 0.0;
        }
        (btns, px, py)
    }
}

pub fn init_paths(hinst: HINSTANCE) {
    let mut buf = [0u16; 512];
    let n = unsafe { GetModuleFileNameW(hinst, buf.as_mut_ptr(), buf.len() as DWORD) } as usize;
    let bin = if n > 0 && n < buf.len() {
        let s = String::from_utf16_lossy(&buf[..n]);
        PathBuf::from(s)
            .parent()
            .map(PathBuf::from)
            .unwrap_or_else(|| PathBuf::from("."))
    } else {
        PathBuf::from(".")
    };
    let root = bin.parent().map(PathBuf::from).unwrap_or_else(|| bin.clone());
    let _ = BIN_DIR.set(bin);
    let _ = ROOT_DIR.set(root);
    let _ = CONFIG.set(Mutex::new(Config::default()));
    let _ = CONFIG_MTIME.set(Mutex::new(None));
    let _ = DRAG_STATE.set(Mutex::new(DragState::default()));
    let _ = STICK_SMOOTH.set(Mutex::new((0.0, 0.0)));
    let _ = WHEEL_XY.set(Mutex::new((0.0, 0.0)));
    let _ = MENU_MOUSE.set(Mutex::new(MenuMouseState::default()));
    let _ = IJKL_RAMP.set(Mutex::new(IjklRamp::default()));
}

fn config_path() -> PathBuf {
    let root = ROOT_DIR.get().cloned().unwrap_or_else(|| PathBuf::from("."));
    let p = root.join("controls.ini");
    if p.exists() {
        return p;
    }
    let bin = BIN_DIR.get().cloned().unwrap_or_else(|| PathBuf::from("."));
    let p2 = bin.join("controls.ini");
    if p2.exists() {
        return p2;
    }
    p
}

pub fn log_line(msg: &str) {
    let bin = BIN_DIR.get().cloned().unwrap_or_else(|| PathBuf::from("."));
    let path = bin.join("larp-kbm-plus.log");
    if let Ok(mut f) = OpenOptions::new().create(true).append(true).open(path) {
        let _ = writeln!(f, "[kbm-plus] {}", msg);
    }
}

fn reload_config(force: bool) {
    let path = config_path();
    let mtime = std::fs::metadata(&path).ok().and_then(|m| m.modified().ok());
    if !force {
        if let Some(m) = CONFIG_MTIME.get() {
            if let Ok(guard) = m.lock() {
                if *guard == mtime {
                    return;
                }
            }
        }
    }
    if let Some(m) = CONFIG_MTIME.get() {
        if let Ok(mut guard) = m.lock() {
            *guard = mtime;
        }
    }
    let cfg = Config::load_from_file(&path);
    log_line(&format!(
        "config loaded from {} (sens={:.2}, aim_sens={:.6}, ads={:.2}, lmb_melee={}, flight_mouse={}, kbd_drive={})",
        path.display(),
        cfg.sensitivity,
        cfg.aim_sensitivity,
        cfg.ads_sensitivity,
        cfg.lmb_melee,
        cfg.flight_mouse,
        cfg.keyboard_driving
    ));
    if let Some(c) = CONFIG.get() {
        if let Ok(mut guard) = c.lock() {
            *guard = cfg;
        }
    }
}

pub fn is_captured() -> bool {
    CAPTURED.load(Ordering::Acquire)
}

pub fn mouse_owned_by_pad() -> bool {
    MOUSE_ON_PAD.load(Ordering::Acquire) || WEAPON_WHEEL_HELD.load(Ordering::Acquire)
}

pub fn take_camera_deltas() -> (i32, i32) {
    (
        CAM_DX.swap(0, Ordering::AcqRel),
        CAM_DY.swap(0, Ordering::AcqRel),
    )
}

pub fn effective_camera_params() -> (f32, bool) {
    let cfg = CONFIG
        .get()
        .and_then(|m| m.lock().ok())
        .map(|g| (g.aim_sensitivity, g.sensitivity, g.ads_sensitivity, g.invert_y))
        .unwrap_or((0.0015, 1.0, 1.0, false));
    let ads_mult = if ARMED_AIMING.load(Ordering::Acquire) {
        cfg.2
    } else {
        1.0
    };
    (cfg.0 * cfg.1 * ads_mult, cfg.3)
}

pub fn start_thread() {
    if STARTED.swap(true, Ordering::AcqRel) {
        return;
    }
    reload_config(true);
    log_line("starting kbm-plus raw input thread");
    std::thread::spawn(|| {
        run_message_loop();
    });
}

fn our_foreground() -> bool {
    unsafe {
        let w = GetForegroundWindow();
        if w.is_null() {
            return false;
        }
        let mut pid: DWORD = 0;
        GetWindowThreadProcessId(w, &mut pid);
        if pid != GetCurrentProcessId() {
            return false;
        }
        GAME_HWND.store(w as usize, Ordering::Release);
        true
    }
}

fn cursor_in_game_client() -> bool {
    let gw = GAME_HWND.load(Ordering::Acquire) as HWND;
    if gw.is_null() {
        return false;
    }
    unsafe {
        let mut pt = POINT::default();
        let mut rc = RECT::default();
        GetCursorPos(&mut pt) != 0
            && ScreenToClient(gw, &mut pt) != 0
            && GetClientRect(gw, &mut rc) != 0
            && PtInRect(&rc, pt) != 0
    }
}

unsafe extern "system" fn game_wnd_proc(
    hwnd: HWND,
    msg: UINT,
    wp: WPARAM,
    lp: LPARAM,
) -> LRESULT {
    if msg == WM_SETCURSOR && is_captured() && (lp as u32 & 0xFFFF) as u16 == HTCLIENT {
        SetCursor(std::ptr::null_mut());
        return 1;
    }
    let orig = ORIG_WNDPROC.load(Ordering::Acquire);
    if orig != 0 {
        let f: WNDPROC = std::mem::transmute(orig);
        CallWindowProcW(f, hwnd, msg, wp, lp)
    } else {
        DefWindowProcW(hwnd, msg, wp, lp)
    }
}

fn subclass_game_window(w: HWND) {
    if w.is_null() {
        return;
    }
    let prev = SUBCLASSED_HWND.load(Ordering::Acquire) as HWND;
    if prev == w {
        return;
    }
    unsafe {
        let old_proc = ORIG_WNDPROC.load(Ordering::Acquire);
        if !prev.is_null() && old_proc != 0 {
            SetWindowLongPtrW(prev, GWLP_WNDPROC, old_proc);
        }
        let replaced = SetWindowLongPtrW(w, GWLP_WNDPROC, game_wnd_proc as *const () as usize as isize);
        ORIG_WNDPROC.store(replaced, Ordering::Release);
        SUBCLASSED_HWND.store(w as usize, Ordering::Release);
    }
}

fn set_capture(on: bool) {
    if on == CAPTURED.load(Ordering::Acquire) {
        return;
    }
    CAPTURED.store(on, Ordering::Release);
    let gw = GAME_HWND.load(Ordering::Acquire) as HWND;
    unsafe {
        if on && !gw.is_null() {
            let mut r = RECT::default();
            GetClientRect(gw, &mut r);
            let mut c = POINT {
                x: (r.left + r.right) / 2,
                y: (r.top + r.bottom) / 2,
            };
            ClientToScreen(gw, &mut c);
            let one = RECT {
                left: c.x,
                top: c.y,
                right: c.x + 1,
                bottom: c.y + 1,
            };
            ClipCursor(&one);
            let prev_cur = SetClassLongPtrW(gw, GCLP_HCURSOR, 0);
            SAVED_CURSOR.store(prev_cur, Ordering::Release);
            HIDDEN_HWND.store(gw as usize, Ordering::Release);
            subclass_game_window(gw);
            PostMessageW(
                gw,
                WM_SETCURSOR,
                gw as usize,
                ((WM_MOUSEMOVE as usize) << 16 | (HTCLIENT as usize)) as isize,
            );
        } else {
            ClipCursor(std::ptr::null());
            let hw = HIDDEN_HWND.swap(0, Ordering::AcqRel) as HWND;
            if !hw.is_null() {
                let saved = SAVED_CURSOR.load(Ordering::Acquire);
                let cur = if saved != 0 {
                    saved as isize
                } else {
                    LoadCursorW(std::ptr::null_mut(), IDC_ARROW) as isize
                };
                SetClassLongPtrW(hw, GCLP_HCURSOR, cur);
            }
            CAM_DX.store(0, Ordering::Relaxed);
            CAM_DY.store(0, Ordering::Relaxed);
            PAD_DX.store(0, Ordering::Relaxed);
            PAD_DY.store(0, Ordering::Relaxed);
        }
    }
}

fn pressed_edge(vk: i32) -> bool {
    static WAS: OnceLock<Mutex<[bool; 256]>> = OnceLock::new();
    let arr = WAS.get_or_init(|| Mutex::new([false; 256]));
    let now = (unsafe { GetAsyncKeyState(vk) } as u16 & 0x8000) != 0;
    let idx = (vk as usize) & 0xFF;
    if let Ok(mut g) = arr.lock() {
        let p = now && !g[idx];
        g[idx] = now;
        p
    } else {
        false
    }
}

unsafe extern "system" fn sink_wnd_proc(
    hwnd: HWND,
    msg: UINT,
    wp: WPARAM,
    lp: LPARAM,
) -> LRESULT {
    if msg == WM_INPUT {
        let mut ri = RAWINPUT_MOUSE::default();
        let mut size = std::mem::size_of::<RAWINPUT_MOUSE>() as UINT;
        let got = GetRawInputData(
            lp as HANDLE,
            RID_INPUT,
            (&mut ri as *mut RAWINPUT_MOUSE) as *mut c_void,
            &mut size,
            std::mem::size_of::<RAWINPUTHEADER>() as UINT,
        );
        if got != u32::MAX && ri.header.dwType == RIM_TYPEMOUSE {
            if is_captured() {
                if (ri.mouse.usFlags & MOUSE_MOVE_ABSOLUTE) == 0 {
                    let dx = ri.mouse.lLastX;
                    let dy = ri.mouse.lLastY;
                    CAM_DX.fetch_add(dx, Ordering::AcqRel);
                    CAM_DY.fetch_add(dy, Ordering::AcqRel);
                    PAD_DX.fetch_add(dx, Ordering::AcqRel);
                    PAD_DY.fetch_add(dy, Ordering::AcqRel);

                    if WEAPON_WHEEL_HELD.load(Ordering::Acquire) {
                        if let Some(m) = WHEEL_XY.get() {
                            if let Ok(mut wxy) = m.lock() {
                                wxy.0 += dx as f32;
                                wxy.1 += dy as f32;
                                let len = (wxy.0 * wxy.0 + wxy.1 * wxy.1).sqrt();
                                if len > 200.0 {
                                    wxy.0 = wxy.0 / len * 200.0;
                                    wxy.1 = wxy.1 / len * 200.0;
                                }
                            }
                        }
                    }
                }
                if (ri.mouse.usButtonFlags & RI_MOUSE_WHEEL) != 0 {
                    let delta = ri.mouse.usButtonData as i16;
                    let until = GetTickCount64() + 70;
                    if delta > 0 {
                        WHEEL_UP_UNTIL.store(until, Ordering::Release);
                    } else if delta < 0 {
                        WHEEL_DOWN_UNTIL.store(until, Ordering::Release);
                    }
                }
            } else if MENU_MOUSE_ACTIVE.load(Ordering::Acquire) {
                if (ri.mouse.usFlags & MOUSE_MOVE_ABSOLUTE) == 0 {
                    MENU_DX.fetch_add(ri.mouse.lLastX, Ordering::AcqRel);
                    MENU_DY.fetch_add(ri.mouse.lLastY, Ordering::AcqRel);
                }
                if (ri.mouse.usButtonFlags & RI_MOUSE_WHEEL) != 0 {
                    let delta = ri.mouse.usButtonData as i16;
                    let until = GetTickCount64() + 180;
                    if delta > 0 {
                        MENU_WHEEL_UP_UNTIL.store(until, Ordering::Release);
                    } else if delta < 0 {
                        MENU_WHEEL_DOWN_UNTIL.store(until, Ordering::Release);
                    }
                }
            }
        }
        return DefWindowProcW(hwnd, msg, wp, lp);
    }

    if msg == WM_TIMER {
        static LAST_CFG_CHECK: AtomicU64 = AtomicU64::new(0);
        camera_hook::try_install_hook();

        let now = GetTickCount64();
        if now.wrapping_sub(LAST_CFG_CHECK.load(Ordering::Relaxed)) > 500 {
            LAST_CFG_CHECK.store(now, Ordering::Relaxed);
            reload_config(false);
        }

        let fg = our_foreground();
        let f6 = pressed_edge(VK_F6);
        let click = pressed_edge(VK_LBUTTON);
        let menu = game_mem::menu_or_paused() || game_mem::menyoo_menu_hold();

        if f6 && fg {
            let next = !RELEASED.load(Ordering::Acquire);
            RELEASED.store(next, Ordering::Release);
        } else if click && fg && RELEASED.load(Ordering::Acquire) && !menu {
            let gw = GAME_HWND.load(Ordering::Acquire) as HWND;
            if !gw.is_null() {
                let mut pt = POINT::default();
                let mut rc = RECT::default();
                if GetCursorPos(&mut pt) != 0
                    && ScreenToClient(gw, &mut pt) != 0
                    && GetClientRect(gw, &mut rc) != 0
                    && PtInRect(&rc, pt) != 0
                {
                    RELEASED.store(false, Ordering::Release);
                }
            }
        }

        // [ / ] live sensitivity adjustment (+/- 15%)
        let s_down = pressed_edge(VK_OEM_4);
        let s_up = pressed_edge(VK_OEM_6);
        if fg && !RELEASED.load(Ordering::Acquire) && (s_down || s_up) {
            if let Some(m) = CONFIG.get() {
                if let Ok(mut cfg) = m.lock() {
                    let next = if s_up {
                        cfg.sensitivity * 1.15
                    } else {
                        cfg.sensitivity / 1.15
                    };
                    cfg.sensitivity = next.clamp(0.05, 10.0);
                    log_line(&format!("live sensitivity = {:.3}", cfg.sensitivity));
                }
            }
        }

        let (enabled, map_mouse_on) = CONFIG
            .get()
            .and_then(|m| m.lock().ok())
            .map(|c| (c.enabled, c.map_mouse))
            .unwrap_or((true, true));

        let menyoo = game_mem::menyoo_menu_hold();
        let rel = RELEASED.load(Ordering::Acquire);
        KEYS_ON.store(enabled && fg && !rel, Ordering::Release);
        MENU_MOUSE_ACTIVE.store(
            enabled && map_mouse_on && fg && !rel && menu && !menyoo,
            Ordering::Release,
        );
        set_capture(enabled && fg && !rel && !menu);
        return 0;
    }

    DefWindowProcW(hwnd, msg, wp, lp)
}

fn run_message_loop() {
    let class_name: Vec<u16> = "LarpKbmPlusSink\0".encode_utf16().collect();
    unsafe {
        let hinst = GetModuleHandleW(std::ptr::null());
        let wc = WNDCLASSW {
            style: 0,
            lpfnWndProc: Some(sink_wnd_proc),
            cbClsExtra: 0,
            cbWndExtra: 0,
            hInstance: hinst,
            hIcon: std::ptr::null_mut(),
            hCursor: std::ptr::null_mut(),
            hbrBackground: std::ptr::null_mut(),
            lpszMenuName: std::ptr::null(),
            lpszClassName: class_name.as_ptr(),
        };
        RegisterClassW(&wc);
        let hwnd = CreateWindowExW(
            0,
            class_name.as_ptr(),
            class_name.as_ptr(),
            0,
            0,
            0,
            0,
            0,
            HWND_MESSAGE,
            std::ptr::null_mut(),
            hinst,
            std::ptr::null_mut(),
        );
        let rid = RAWINPUTDEVICE {
            usUsagePage: 0x01,
            usUsage: 0x02,
            dwFlags: RIDEV_INPUTSINK,
            hwndTarget: hwnd,
        };
        RegisterRawInputDevices(
            &rid,
            1,
            std::mem::size_of::<RAWINPUTDEVICE>() as UINT,
        );
        SetTimer(hwnd, 1, 25, None);
        let mut msg = std::mem::zeroed::<MSG>();
        while GetMessageW(&mut msg, std::ptr::null_mut(), 0, 0) > 0 {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
    }
}

fn vk_held(vk: i32, captured: bool) -> bool {
    if vk == 0 {
        return false;
    }
    // Mouse buttons only fire while mouse is captured (prevents menu clicks from shooting)
    if matches!(vk, VK_LBUTTON | VK_RBUTTON | VK_MBUTTON | VK_XBUTTON1 | VK_XBUTTON2) && !captured {
        return false;
    }
    if vk == VK_WHEEL_UP {
        return unsafe { GetTickCount64() } < WHEEL_UP_UNTIL.load(Ordering::Acquire);
    }
    if vk == VK_WHEEL_DOWN {
        return unsafe { GetTickCount64() } < WHEEL_DOWN_UNTIL.load(Ordering::Acquire);
    }
    (unsafe { GetAsyncKeyState(vk) } as u16 & 0x8000) != 0
}

fn any_held(vks: &[i32], captured: bool) -> bool {
    vks.iter().any(|&vk| vk_held(vk, captured))
}

fn any_held_filtered(vks: &[i32], captured: bool, suppress: impl Fn(i32) -> bool) -> bool {
    vks.iter().any(|&vk| !suppress(vk) && vk_held(vk, captured))
}

pub fn normalize_unit_circle(x: f32, y: f32) -> (f32, f32) {
    let len = (x * x + y * y).sqrt();
    if len > 1.0 {
        (x / len, y / len)
    } else {
        (x, y)
    }
}

fn advance_drag(
    axis: &mut DragAxis,
    held: bool,
    dx: f32,
    dy: f32,
    range: f32,
    invert_y: bool,
) -> Option<(f32, f32)> {
    if !held {
        axis.x = 0.0;
        axis.y = 0.0;
        return None;
    }
    let inv_r = 1.0 / range.max(50.0);
    axis.x += dx * inv_r;
    axis.y += (if invert_y { dy } else { -dy }) * inv_r;
    let (nx, ny) = normalize_unit_circle(axis.x, axis.y);
    axis.x = nx;
    axis.y = ny;
    Some((nx, ny))
}

fn smooth_mouse_stick(dx: f32, dy: f32, sens: f32, invert_y: bool) -> (f32, f32) {
    let target_x = (dx * 0.032 * sens).clamp(-1.0, 1.0);
    let raw_y = if invert_y { dy } else { -dy };
    let target_y = (raw_y * 0.032 * sens).clamp(-1.0, 1.0);
    if let Some(m) = STICK_SMOOTH.get() {
        if let Ok(mut st) = m.lock() {
            st.0 = st.0 * 0.45 + target_x * 0.55;
            st.1 = st.1 * 0.45 + target_y * 0.55;
            if st.0.abs() < 0.005 {
                st.0 = 0.0;
            }
            if st.1.abs() < 0.005 {
                st.1 = 0.0;
            }
            return normalize_unit_circle(st.0, st.1);
        }
    }
    normalize_unit_circle(target_x, target_y)
}

fn stronger(a: f32, b: f32) -> f32 {
    if b.abs() > a.abs() {
        b
    } else {
        a
    }
}

fn to_stick_i16(v: f32) -> SHORT {
    let clamped = v.clamp(-1.0, 1.0);
    if clamped >= 0.0 {
        (clamped * 32767.0) as SHORT
    } else {
        (clamped * 32768.0) as SHORT
    }
}

/// Builds the full KBM-Plus virtual Xbox gamepad state (all 5 Larp 1.2.4 features included).
pub fn poll_kbm_gamepad() -> Option<XINPUT_GAMEPAD> {
    if !KEYS_ON.load(Ordering::Acquire) || game_mem::menyoo_menu_hold() {
        MOUSE_ON_PAD.store(false, Ordering::Release);
        WEAPON_WHEEL_HELD.store(false, Ordering::Release);
        ARMED_AIMING.store(false, Ordering::Release);
        return None;
    }

    let cfg = CONFIG
        .get()
        .and_then(|m| m.lock().ok())
        .map(|g| g.clone())
        .unwrap_or_default();

    if !cfg.enabled {
        return None;
    }

    let captured = is_captured();
    let menu_open = game_mem::menu_or_paused();
    let seat = if menu_open {
        Seat::OnFoot
    } else {
        game_mem::seat_now()
    };

    let flying = seat == Seat::AircraftPilot && cfg.has_any_flight_keys();
    let driving = !flying && cfg.keyboard_driving && matches!(seat, Seat::Driver | Seat::Bicycle);
    let on_foot = !flying && !driving && !menu_open;

    let alt_collision = vk_held(VK_RETURN, true) || vk_held(VK_TAB, true);
    let rs_mouse_held = captured && !menu_open && !alt_collision && any_held(&cfg.right_stick_mouse, captured);
    let drag_ok = captured && !menu_open;
    let left_drag_held = drag_ok && any_held(&cfg.left_stick_drag, captured);
    let right_drag_held = drag_ok && any_held(&cfg.right_stick_drag, captured);
    let flight_mouse = flying && cfg.flight_mouse && captured && !menu_open;

    let mouse_on_pad = rs_mouse_held || left_drag_held || right_drag_held || flight_mouse;
    let prev_mouse_on_pad = MOUSE_ON_PAD.swap(mouse_on_pad, Ordering::AcqRel);
    if mouse_on_pad && !prev_mouse_on_pad {
        // Clear any stale pre-hold mouse delta when entering drag/stick/flight mode
        PAD_DX.store(0, Ordering::Relaxed);
        PAD_DY.store(0, Ordering::Relaxed);
    }

    // Suppress normal bindings on keys currently claimed by flight, driving extras, or active stick drag
    let suppress_normal = |vk: i32| -> bool {
        if flying && cfg.is_flight_claimed(vk) {
            return true;
        }
        if driving && cfg.is_driving_extra_claimed(vk) {
            return true;
        }
        if left_drag_held && cfg.left_stick_drag.contains(&vk) {
            return true;
        }
        if right_drag_held && cfg.right_stick_drag.contains(&vk) {
            return true;
        }
        false
    };

    let mut buttons: WORD = 0;
    let mut lt: BYTE = 0;
    let mut rt: BYTE = 0;
    let mut lx: f32;
    let mut ly: f32;

    // 1. Standard face/bumper/menu buttons (filtered by active situational claims)
    if any_held_filtered(&cfg.sprint, captured, suppress_normal)
        || any_held_filtered(&cfg.confirm, captured, suppress_normal)
    {
        buttons |= XINPUT_GAMEPAD_A;
    }
    if any_held_filtered(&cfg.jump, captured, suppress_normal) {
        buttons |= XINPUT_GAMEPAD_X;
    }
    if any_held_filtered(&cfg.reload, captured, suppress_normal)
        || any_held_filtered(&cfg.cancel, captured, suppress_normal)
    {
        buttons |= XINPUT_GAMEPAD_B;
    }
    if any_held_filtered(&cfg.enter_vehicle, captured, suppress_normal)
        || any_held_filtered(&cfg.interact, captured, suppress_normal)
    {
        buttons |= XINPUT_GAMEPAD_Y;
    }
    let wheel_open = any_held_filtered(&cfg.weapon_wheel, captured, suppress_normal);
    if wheel_open {
        buttons |= XINPUT_GAMEPAD_LEFT_SHOULDER;
    }
    WEAPON_WHEEL_HELD.store(wheel_open && captured, Ordering::Release);

    if any_held_filtered(&cfg.cover, captured, suppress_normal) {
        buttons |= XINPUT_GAMEPAD_RIGHT_SHOULDER;
    }
    if any_held_filtered(&cfg.crouch, captured, suppress_normal) {
        buttons |= XINPUT_GAMEPAD_LEFT_THUMB;
    }
    if any_held_filtered(&cfg.look_behind, captured, suppress_normal) {
        buttons |= XINPUT_GAMEPAD_RIGHT_THUMB;
    }
    if any_held_filtered(&cfg.focus, captured, suppress_normal) {
        buttons |= XINPUT_GAMEPAD_LEFT_THUMB | XINPUT_GAMEPAD_RIGHT_THUMB;
    }
    if any_held_filtered(&cfg.view, captured, suppress_normal)
        || any_held_filtered(&cfg.map, captured, suppress_normal)
    {
        buttons |= XINPUT_GAMEPAD_BACK;
    }
    if any_held_filtered(&cfg.menu, captured, suppress_normal)
        || any_held_filtered(&cfg.pause, captured, suppress_normal)
    {
        buttons |= XINPUT_GAMEPAD_START;
    }
    if any_held_filtered(&cfg.dpad_up, captured, suppress_normal) {
        buttons |= XINPUT_GAMEPAD_DPAD_UP;
    }
    if any_held_filtered(&cfg.dpad_down, captured, suppress_normal) {
        buttons |= XINPUT_GAMEPAD_DPAD_DOWN;
    }
    if any_held_filtered(&cfg.dpad_left, captured, suppress_normal) {
        buttons |= XINPUT_GAMEPAD_DPAD_LEFT;
    }
    if any_held_filtered(&cfg.dpad_right, captured, suppress_normal) {
        buttons |= XINPUT_GAMEPAD_DPAD_RIGHT;
    }

    // Mouse scroll wheel -> D-pad Left/Right weapon cycling (Larp 1.2.4 style)
    let w_up = vk_held(VK_WHEEL_UP, captured);
    let w_dn = vk_held(VK_WHEEL_DOWN, captured);
    if w_up {
        buttons |= if cfg.wheel_invert {
            XINPUT_GAMEPAD_DPAD_RIGHT
        } else {
            XINPUT_GAMEPAD_DPAD_LEFT
        };
    }
    if w_dn {
        buttons |= if cfg.wheel_invert {
            XINPUT_GAMEPAD_DPAD_LEFT
        } else {
            XINPUT_GAMEPAD_DPAD_RIGHT
        };
    }

    let lmb_held = vk_held(VK_LBUTTON, captured);
    let rmb_held = vk_held(VK_RBUTTON, captured);
    let lmb_free = !cfg.mouse_button_bound_explicitly(VK_LBUTTON);
    let rmb_free = !cfg.mouse_button_bound_explicitly(VK_RBUTTON);

    // 2. Situational Mode: Aircraft Pilot vs Vehicle Driver vs On-Foot
    if flying {
        // Feature 1: Pilot-seat flight keys (Classic PC / Larp 1.2.4)
        let up = any_held(&cfg.flight_pitch_down, captured);
        let dn = any_held(&cfg.flight_pitch_up, captured);
        let lf = any_held(&cfg.flight_roll_left, captured);
        let rt_k = any_held(&cfg.flight_roll_right, captured);
        lx = (rt_k as i32 - lf as i32) as f32;
        ly = (up as i32 - dn as i32) as f32;
        let (nlx, nly) = normalize_unit_circle(lx, ly);
        lx = nlx;
        ly = nly;

        if any_held(&cfg.flight_yaw_left, captured) {
            buttons |= XINPUT_GAMEPAD_X;
        }
        if any_held(&cfg.flight_yaw_right, captured) {
            buttons |= XINPUT_GAMEPAD_B;
        }
        if any_held(&cfg.flight_fire, captured) {
            buttons |= XINPUT_GAMEPAD_RIGHT_SHOULDER;
        }
        if any_held(&cfg.flight_gear, captured) {
            buttons |= XINPUT_GAMEPAD_LEFT_THUMB;
        }
        if any_held(&cfg.flight_throttle_up, captured) || (lmb_free && lmb_held) {
            rt = 255;
        }
        if any_held(&cfg.flight_throttle_down, captured) || (rmb_free && rmb_held) {
            lt = 255;
        }
    } else if driving {
        // Feature 2: Keyboard driving + separate horn / radio_wheel / headlights
        let steer_l = any_held(&cfg.move_left, captured);
        let steer_r = any_held(&cfg.move_right, captured);
        let lean_f = any_held(&cfg.crouch, captured);
        let lean_b = any_held(&cfg.reload, captured);
        lx = (steer_r as i32 - steer_l as i32) as f32;
        ly = (lean_f as i32 - lean_b as i32) as f32;
        // Clear crouch/reload face-button leak while leaning on keyboard driving
        if lean_f && !cfg.horn.contains(&VK_SHIFT) {
            buttons &= !XINPUT_GAMEPAD_LEFT_THUMB;
        }
        if lean_b && !cfg.headlights.contains(&VK_CONTROL) {
            buttons &= !XINPUT_GAMEPAD_B;
        }
        let (nlx, nly) = normalize_unit_circle(lx, ly);
        lx = nlx;
        ly = nly;

        if any_held(&cfg.move_up, captured) || any_held(&cfg.shoot_key, captured) {
            rt = 255;
        }
        if any_held(&cfg.move_down, captured) || any_held(&cfg.aim_key, captured) {
            lt = 255;
        }
        if any_held(&cfg.handbrake, captured) {
            buttons |= XINPUT_GAMEPAD_A;
        }
        // Drive-by aim / fire on RMB / LMB
        if lmb_free && lmb_held {
            buttons |= XINPUT_GAMEPAD_RIGHT_SHOULDER;
        }
        if rmb_free && rmb_held {
            buttons |= XINPUT_GAMEPAD_LEFT_SHOULDER;
        }
        // Dedicated driving extras (G = horn, Q = radio/vehicle menu, H = headlights)
        if any_held(&cfg.horn, captured) {
            buttons |= XINPUT_GAMEPAD_LEFT_THUMB;
        }
        if any_held(&cfg.radio_wheel, captured) {
            buttons |= XINPUT_GAMEPAD_DPAD_LEFT;
        }
        if any_held(&cfg.headlights, captured) {
            buttons |= XINPUT_GAMEPAD_B;
        }
    } else {
        // On-foot movement & triggers
        let mv_u = any_held_filtered(&cfg.move_up, captured, suppress_normal);
        let mv_d = any_held_filtered(&cfg.move_down, captured, suppress_normal);
        let mv_l = any_held_filtered(&cfg.move_left, captured, suppress_normal);
        let mv_r = any_held_filtered(&cfg.move_right, captured, suppress_normal);
        let (mut nlx, mut nly) =
            normalize_unit_circle((mv_r as i32 - mv_l as i32) as f32, (mv_u as i32 - mv_d as i32) as f32);
        if on_foot && any_held_filtered(&cfg.walk, captured, suppress_normal) {
            nlx *= cfg.walk_scale;
            nly *= cfg.walk_scale;
        }
        lx = nlx;
        ly = nly;

        if any_held_filtered(&cfg.shoot_key, captured, suppress_normal) || (lmb_free && lmb_held) {
            rt = 255;
        }
        if any_held_filtered(&cfg.aim_key, captured, suppress_normal) || (rmb_free && rmb_held) {
            lt = 255;
        }
    }

    // 3. Features 3 & 4: Weapon-aware unarmed LMB melee + armed ADS sensitivity
    let weapon_needed = cfg.lmb_melee || (cfg.ads_sensitivity - 1.0).abs() > 1e-4;
    let unarmed = if weapon_needed && on_foot {
        game_mem::is_unarmed_now()
    } else {
        None
    };

    if cfg.lmb_melee && on_foot && !wheel_open && lmb_held && unarmed == Some(true) {
        buttons |= XINPUT_GAMEPAD_X;
    }
    let armed_aiming = on_foot && !wheel_open && unarmed == Some(false) && lt > 128;
    ARMED_AIMING.store(armed_aiming, Ordering::Release);

    // 4. Feature 5: Puzzle Stick Drag (left_stick_drag / right_stick_drag) + Flight Mouse + Weapon Wheel + Fallback R-stick
    let dx = PAD_DX.swap(0, Ordering::AcqRel) as f32;
    let dy = PAD_DY.swap(0, Ordering::AcqRel) as f32;

    let (left_drag, right_drag) = DRAG_STATE
        .get()
        .and_then(|m| m.lock().ok())
        .map(|mut d| {
            let l = advance_drag(&mut d.left, left_drag_held, dx, dy, cfg.stick_drag_range, cfg.invert_y);
            let r = advance_drag(&mut d.right, right_drag_held, dx, dy, cfg.stick_drag_range, cfg.invert_y);
            (l, r)
        })
        .unwrap_or((None, None));

    if let Some((dlx, dly)) = left_drag {
        lx = dlx;
        ly = dly;
    }

    let (mut rx, mut ry) = if let Some((drx, dry)) = right_drag {
        (drx, dry)
    } else if left_drag.is_some() {
        (0.0, 0.0)
    } else if wheel_open && captured {
        WHEEL_XY
            .get()
            .and_then(|m| m.lock().ok())
            .map(|wxy| {
                let len = (wxy.0 * wxy.0 + wxy.1 * wxy.1).sqrt();
                if len > 25.0 {
                    (wxy.0 / len, -wxy.1 / len)
                } else {
                    (0.0, 0.0)
                }
            })
            .unwrap_or((0.0, 0.0))
    } else if flight_mouse {
        let (mx, my) = smooth_mouse_stick(dx, dy, cfg.sensitivity, cfg.invert_y);
        lx = stronger(lx, mx);
        ly = stronger(ly, my);
        (0.0, 0.0)
    } else if rs_mouse_held || !camera_hook::is_camera_hook_live() {
        smooth_mouse_stick(dx, dy, cfg.sensitivity, cfg.invert_y)
    } else {
        (0.0, 0.0)
    };

    if !wheel_open {
        if let Some(m) = WHEEL_XY.get() {
            if let Ok(mut wxy) = m.lock() {
                *wxy = (0.0, 0.0);
            }
        }
    }

    // Map / Pause Menu Mouse (left/middle drag -> Left Stick pan, wheel -> RT/LT zoom, clicks -> A/B/X, side -> LB/RB)
    if menu_open && cfg.map_mouse && MENU_MOUSE_ACTIVE.load(Ordering::Acquire) {
        let now_ms = unsafe { GetTickCount64() };
        let mdx = MENU_DX.swap(0, Ordering::AcqRel);
        let mdy = MENU_DY.swap(0, Ordering::AcqRel);
        let in_client = cursor_in_game_client();
        let raw_down = |vk: i32| (unsafe { GetAsyncKeyState(vk) } as u16 & 0x8000) != 0;
        let (mbtns, plx, ply) = MENU_MOUSE
            .get()
            .and_then(|m| m.lock().ok())
            .map(|mut st| {
                st.update(
                    now_ms,
                    in_client,
                    raw_down(VK_LBUTTON),
                    raw_down(VK_MBUTTON),
                    raw_down(VK_RBUTTON),
                    raw_down(VK_XBUTTON1),
                    raw_down(VK_XBUTTON2),
                    mdx,
                    mdy,
                    cfg.map_drag_sens,
                    cfg.map_drag_invert,
                )
            })
            .unwrap_or((0, 0.0, 0.0));
        buttons |= mbtns;
        if plx != 0.0 || ply != 0.0 {
            lx = stronger(lx, plx);
            ly = stronger(ly, ply);
        }
        if now_ms < MENU_WHEEL_UP_UNTIL.load(Ordering::Acquire) {
            if cfg.map_wheel_invert {
                lt = 255;
            } else {
                rt = 255;
            }
        }
        if now_ms < MENU_WHEEL_DOWN_UNTIL.load(Ordering::Acquire) {
            if cfg.map_wheel_invert {
                rt = 255;
            } else {
                lt = 255;
            }
        }
    } else {
        MENU_DX.store(0, Ordering::Relaxed);
        MENU_DY.store(0, Ordering::Relaxed);
        if let Some(m) = MENU_MOUSE.get() {
            if let Ok(mut st) = m.lock() {
                st.reset();
            }
        }
    }

    // Keyboard right-stick fallback (I/J/K/L with smooth analog ramp so minigames don't jerk 0<->100%)
    if rx == 0.0 && ry == 0.0 && !menu_open {
        let kx = (vk_held(b'L' as i32, captured) as i32 - vk_held(b'J' as i32, captured) as i32) as f32;
        let ky = (vk_held(b'I' as i32, captured) as i32 - vk_held(b'K' as i32, captured) as i32) as f32;
        let now_ms = unsafe { GetTickCount64() };
        let (nrx, nry) = IJKL_RAMP
            .get()
            .and_then(|m| m.lock().ok())
            .map(|mut r| r.step(kx, ky, now_ms))
            .unwrap_or_else(|| normalize_unit_circle(kx, ky));
        rx = nrx;
        ry = nry;
    }

    Some(XINPUT_GAMEPAD {
        wButtons: buttons,
        bLeftTrigger: lt,
        bRightTrigger: rt,
        sThumbLX: to_stick_i16(lx),
        sThumbLY: to_stick_i16(ly),
        sThumbRX: to_stick_i16(rx),
        sThumbRY: to_stick_i16(ry),
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn puzzle_drag_holds_position_and_clamps_unit_circle() {
        let mut axis = DragAxis::default();
        // Move right 200 counts with range 400 -> (0.5, 0.0)
        let p1 = advance_drag(&mut axis, true, 200.0, 0.0, 400.0, false).unwrap();
        assert!((p1.0 - 0.5).abs() < 1e-5 && p1.1.abs() < 1e-5);
        // Stop moving mouse while still holding -> stays at (0.5, 0.0)!
        let p2 = advance_drag(&mut axis, true, 0.0, 0.0, 400.0, false).unwrap();
        assert!((p2.0 - 0.5).abs() < 1e-5 && p2.1.abs() < 1e-5);
        // Push past unit circle -> clamped to radius 1.0
        let p3 = advance_drag(&mut axis, true, 600.0, -800.0, 400.0, false).unwrap();
        let len = (p3.0 * p3.0 + p3.1 * p3.1).sqrt();
        assert!((len - 1.0).abs() < 1e-5);
        // Release -> recenters to None
        assert!(advance_drag(&mut axis, false, 0.0, 0.0, 400.0, false).is_none());
        assert_eq!(axis.x, 0.0);
        assert_eq!(axis.y, 0.0);
    }

    #[test]
    fn map_mouse_click_vs_drag_and_pan() {
        let mut mm = MenuMouseState::default();
        // Short click (< 4px) -> releases into A pulse
        let (b1, x1, y1) = mm.update(100, true, true, false, false, false, false, 1, 1, 1.8, false);
        assert_eq!(b1, 0);
        assert_eq!((x1, y1), (0.0, 0.0));
        let (b2, _, _) = mm.update(120, true, false, false, false, false, false, 0, 0, 1.8, false);
        assert_ne!(b2 & XINPUT_GAMEPAD_A, 0);

        // Drag (>= 4px) -> produces smooth pan stick that survives 1000Hz polling (zero decay wipeout!)
        let mut mm2 = MenuMouseState::default();
        mm2.update(200, true, true, false, false, false, false, 0, 0, 1.8, false);
        let (b3, px, py) = mm2.update(216, true, true, false, false, false, false, -10, 8, 1.8, false);
        assert_eq!(b3, 0);
        assert!(px > 0.35 && py > 0.30); // clears 24% deadzone immediately!
        // Simulate 10 rapid 2ms polls with mdx=0, mdy=0 (20ms later) -> STILL well above 24% deadzone!
        let mut last_px = px;
        for step in 1..=10 {
            let (_, spx, _) = mm2.update(216 + step * 2, true, true, false, false, false, false, 0, 0, 1.8, false);
            last_px = spx;
        }
        assert!(last_px > 0.35, "expected poll-rate-independent pan > 0.35, got {last_px}");
        let (b4, _, _) = mm2.update(260, true, false, false, false, false, false, 0, 0, 1.8, false);
        assert_eq!(b4 & XINPUT_GAMEPAD_A, 0);
    }

    #[test]
    fn ijkl_ramps_smoothly_instead_of_snapping() {
        let mut r = IjklRamp::default();
        let (x1, _) = r.step(1.0, 0.0, 1000);
        assert!(x1 > 0.05 && x1 < 0.25);
        let (x2, _) = r.step(1.0, 0.0, 1080);
        assert!(x2 > x1 && x2 < 0.8);
        let (x3, _) = r.step(1.0, 0.0, 1200);
        assert!((x3 - 1.0).abs() < 1e-4);
    }
}
