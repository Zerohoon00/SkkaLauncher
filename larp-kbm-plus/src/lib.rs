#![allow(non_snake_case)]

mod camera_hook;
mod config;
mod game_mem;
mod kbm;
mod win32;

use std::ffi::c_void;
use std::sync::atomic::{AtomicBool, AtomicU32, Ordering};
use std::sync::{Mutex, OnceLock};
use win32::*;

type GetStateFn = unsafe extern "system" fn(DWORD, *mut XINPUT_STATE) -> DWORD;
type SetStateFn = unsafe extern "system" fn(DWORD, *mut XINPUT_VIBRATION) -> DWORD;
type GetCapsFn = unsafe extern "system" fn(DWORD, DWORD, *mut XINPUT_CAPABILITIES) -> DWORD;
type EnableFn = unsafe extern "system" fn(BOOL);
type BatteryFn = unsafe extern "system" fn(DWORD, BYTE, *mut XINPUT_BATTERY_INFORMATION) -> DWORD;
type KeystrokeFn = unsafe extern "system" fn(DWORD, DWORD, *mut c_void) -> DWORD;
type AudioIdsFn =
    unsafe extern "system" fn(DWORD, *mut u16, *mut UINT, *mut u16, *mut UINT) -> DWORD;
type Ord1Fn = unsafe extern "system" fn(DWORD, *mut c_void) -> DWORD;
type Ord2Fn = unsafe extern "system" fn(DWORD, DWORD, *mut c_void) -> DWORD;
type Ord0Fn = unsafe extern "system" fn(DWORD) -> DWORD;
type CapsExFn = unsafe extern "system" fn(DWORD, DWORD, DWORD, *mut c_void) -> DWORD;

struct RealXInput {
    get_state: Option<GetStateFn>,
    get_state_ex: Option<GetStateFn>,
    set_state: Option<SetStateFn>,
    get_caps: Option<GetCapsFn>,
    enable: Option<EnableFn>,
    battery: Option<BatteryFn>,
    keystroke: Option<KeystrokeFn>,
    audio_ids: Option<AudioIdsFn>,
    wait_guide: Option<Ord2Fn>,
    cancel_guide: Option<Ord0Fn>,
    power_off: Option<Ord0Fn>,
    base_bus: Option<Ord1Fn>,
    caps_ex: Option<CapsExFn>,
}

unsafe impl Send for RealXInput {}
unsafe impl Sync for RealXInput {}

static REAL_XINPUT: OnceLock<RealXInput> = OnceLock::new();
static KBM_PLUS_ACTIVE: AtomicBool = AtomicBool::new(false);
static LAST_GP: OnceLock<Mutex<XINPUT_GAMEPAD>> = OnceLock::new();
static PKT_NUM: AtomicU32 = AtomicU32::new(1);

fn real() -> &'static RealXInput {
    REAL_XINPUT.get_or_init(|| unsafe {
        let mut sys = [0u16; 300];
        let n = GetSystemDirectoryW(sys.as_mut_ptr(), 260) as usize;
        if n == 0 || n > 260 {
            return RealXInput {
                get_state: None,
                get_state_ex: None,
                set_state: None,
                get_caps: None,
                enable: None,
                battery: None,
                keystroke: None,
                audio_ids: None,
                wait_guide: None,
                cancel_guide: None,
                power_off: None,
                base_bus: None,
                caps_ex: None,
            };
        }
        let suffix: Vec<u16> = "\\xinput1_4.dll\0".encode_utf16().collect();
        sys[n..n + suffix.len()].copy_from_slice(&suffix);
        let h = LoadLibraryW(sys.as_ptr());
        if h.is_null() {
            return RealXInput {
                get_state: None,
                get_state_ex: None,
                set_state: None,
                get_caps: None,
                enable: None,
                battery: None,
                keystroke: None,
                audio_ids: None,
                wait_guide: None,
                cancel_guide: None,
                power_off: None,
                base_bus: None,
                caps_ex: None,
            };
        }
        macro_rules! proc {
            ($name:expr, $ty:ty) => {{
                let p = GetProcAddress(h, $name);
                if p.is_null() { None } else { Some(std::mem::transmute::<*mut c_void, $ty>(p)) }
            }};
        }
        RealXInput {
            get_state: proc!(b"XInputGetState\0".as_ptr(), GetStateFn),
            set_state: proc!(b"XInputSetState\0".as_ptr(), SetStateFn),
            get_caps: proc!(b"XInputGetCapabilities\0".as_ptr(), GetCapsFn),
            enable: proc!(b"XInputEnable\0".as_ptr(), EnableFn),
            battery: proc!(b"XInputGetBatteryInformation\0".as_ptr(), BatteryFn),
            keystroke: proc!(b"XInputGetKeystroke\0".as_ptr(), KeystrokeFn),
            audio_ids: proc!(b"XInputGetAudioDeviceIds\0".as_ptr(), AudioIdsFn),
            get_state_ex: proc!(100usize as *const u8, GetStateFn),
            wait_guide: proc!(101usize as *const u8, Ord2Fn),
            cancel_guide: proc!(102usize as *const u8, Ord0Fn),
            power_off: proc!(103usize as *const u8, Ord0Fn),
            base_bus: proc!(104usize as *const u8, Ord1Fn),
            caps_ex: proc!(108usize as *const u8, CapsExFn),
        }
    })
}

fn should_activate_kbm_plus() -> bool {
    // Activate when built-in larp KB+M is disabled (LARP_CONTROLS=pad) or explicitly opted in (LARP_KBM_PLUS=1).
    // If built-in larp KB+M is active, stay 100% passive passthrough so there is NEVER any double-input conflict!
    env_var_eq(b"LARP_CONTROLS\0", "pad") || env_var_eq(b"LARP_KBM_PLUS\0", "1")
}

fn merge_gamepad(base: &mut XINPUT_GAMEPAD, k: &XINPUT_GAMEPAD) {
    base.wButtons |= k.wButtons;
    if k.bLeftTrigger > base.bLeftTrigger {
        base.bLeftTrigger = k.bLeftTrigger;
    }
    if k.bRightTrigger > base.bRightTrigger {
        base.bRightTrigger = k.bRightTrigger;
    }
    if k.sThumbLX != 0 || k.sThumbLY != 0 {
        base.sThumbLX = k.sThumbLX;
        base.sThumbLY = k.sThumbLY;
    }
    if k.sThumbRX != 0 || k.sThumbRY != 0 {
        base.sThumbRX = k.sThumbRX;
        base.sThumbRY = k.sThumbRY;
    }
}

fn get_state_impl(user: DWORD, state: *mut XINPUT_STATE, guide: bool) -> DWORD {
    if state.is_null() {
        return ERROR_BAD_ARGUMENTS;
    }
    let r = real();
    let real_fn = if guide {
        r.get_state_ex.or(r.get_state)
    } else {
        r.get_state
    };

    if user != 0 || !KBM_PLUS_ACTIVE.load(Ordering::Acquire) {
        return match real_fn {
            Some(f) => unsafe { f(user, state) },
            None => ERROR_DEVICE_NOT_CONNECTED,
        };
    }

    kbm::start_thread();

    // Always read real Xbox controller on slot 0 first so physical Xbox pads keep working seamlessly!
    let mut real_state = XINPUT_STATE::default();
    let real_ok = match real_fn {
        Some(f) => unsafe { f(user, &mut real_state) == ERROR_SUCCESS },
        None => false,
    };

    let mut gp = if real_ok {
        real_state.Gamepad
    } else {
        XINPUT_GAMEPAD::default()
    };

    if let Some(k) = kbm::poll_kbm_gamepad() {
        merge_gamepad(&mut gp, &k);
    }

    if !guide {
        gp.wButtons &= !XINPUT_GAMEPAD_GUIDE;
    }

    let pkt = {
        let last = LAST_GP.get_or_init(|| Mutex::new(XINPUT_GAMEPAD::default()));
        if let Ok(mut g) = last.lock() {
            if *g != gp {
                *g = gp;
                PKT_NUM.fetch_add(1, Ordering::AcqRel).wrapping_add(1)
            } else {
                PKT_NUM.load(Ordering::Acquire)
            }
        } else {
            PKT_NUM.load(Ordering::Acquire)
        }
    };

    unsafe {
        (*state).dwPacketNumber = pkt.wrapping_add(real_state.dwPacketNumber);
        (*state).Gamepad = gp;
    }
    ERROR_SUCCESS
}

#[no_mangle]
pub unsafe extern "system" fn XInputGetState(user: DWORD, state: *mut XINPUT_STATE) -> DWORD {
    get_state_impl(user, state, false)
}

#[no_mangle]
pub unsafe extern "system" fn XInputGetStateEx(user: DWORD, state: *mut XINPUT_STATE) -> DWORD {
    get_state_impl(user, state, true)
}

#[no_mangle]
pub unsafe extern "system" fn XInputSetState(user: DWORD, vib: *mut XINPUT_VIBRATION) -> DWORD {
    if vib.is_null() {
        return ERROR_BAD_ARGUMENTS;
    }
    if let Some(f) = real().set_state {
        let res = f(user, vib);
        if res == ERROR_SUCCESS {
            return ERROR_SUCCESS;
        }
    }
    if user == 0 && KBM_PLUS_ACTIVE.load(Ordering::Acquire) {
        return ERROR_SUCCESS;
    }
    ERROR_DEVICE_NOT_CONNECTED
}

#[no_mangle]
pub unsafe extern "system" fn XInputGetCapabilities(
    user: DWORD,
    flags: DWORD,
    caps: *mut XINPUT_CAPABILITIES,
) -> DWORD {
    if caps.is_null() {
        return ERROR_BAD_ARGUMENTS;
    }
    if let Some(f) = real().get_caps {
        let res = f(user, flags, caps);
        if res == ERROR_SUCCESS {
            return ERROR_SUCCESS;
        }
    }
    if user == 0 && KBM_PLUS_ACTIVE.load(Ordering::Acquire) {
        kbm::start_thread();
        *caps = XINPUT_CAPABILITIES {
            Type: XINPUT_DEVTYPE_GAMEPAD,
            SubType: XINPUT_DEVSUBTYPE_GAMEPAD,
            Flags: 0,
            Gamepad: XINPUT_GAMEPAD {
                wButtons: 0xF3FF,
                bLeftTrigger: 0xFF,
                bRightTrigger: 0xFF,
                sThumbLX: -64,
                sThumbLY: -64,
                sThumbRX: -64,
                sThumbRY: -64,
            },
            Vibration: XINPUT_VIBRATION {
                wLeftMotorSpeed: 0xFFFF,
                wRightMotorSpeed: 0xFFFF,
            },
        };
        return ERROR_SUCCESS;
    }
    ERROR_DEVICE_NOT_CONNECTED
}

#[no_mangle]
pub unsafe extern "system" fn XInputEnable(enable: BOOL) {
    if let Some(f) = real().enable {
        f(enable);
    }
}

#[no_mangle]
pub unsafe extern "system" fn XInputGetBatteryInformation(
    user: DWORD,
    dev_type: BYTE,
    info: *mut XINPUT_BATTERY_INFORMATION,
) -> DWORD {
    if info.is_null() {
        return ERROR_BAD_ARGUMENTS;
    }
    if let Some(f) = real().battery {
        let res = f(user, dev_type, info);
        if res == ERROR_SUCCESS {
            return ERROR_SUCCESS;
        }
    }
    if user == 0 && KBM_PLUS_ACTIVE.load(Ordering::Acquire) {
        (*info).BatteryType = BATTERY_TYPE_NIMH;
        (*info).BatteryLevel = BATTERY_LEVEL_FULL;
        return ERROR_SUCCESS;
    }
    ERROR_DEVICE_NOT_CONNECTED
}

#[no_mangle]
pub unsafe extern "system" fn XInputGetKeystroke(
    user: DWORD,
    reserved: DWORD,
    ks: *mut c_void,
) -> DWORD {
    if let Some(f) = real().keystroke {
        let res = f(user, reserved, ks);
        if res != ERROR_DEVICE_NOT_CONNECTED {
            return res;
        }
    }
    if user == 0 && KBM_PLUS_ACTIVE.load(Ordering::Acquire) {
        return ERROR_EMPTY;
    }
    ERROR_DEVICE_NOT_CONNECTED
}

#[no_mangle]
pub unsafe extern "system" fn XInputGetAudioDeviceIds(
    user: DWORD,
    render_id: *mut u16,
    render_cnt: *mut UINT,
    capture_id: *mut u16,
    capture_cnt: *mut UINT,
) -> DWORD {
    match real().audio_ids {
        Some(f) => f(user, render_id, render_cnt, capture_id, capture_cnt),
        None => ERROR_DEVICE_NOT_CONNECTED,
    }
}

#[no_mangle]
pub unsafe extern "system" fn XInputWaitForGuideButton(
    user: DWORD,
    flags: DWORD,
    p: *mut c_void,
) -> DWORD {
    match real().wait_guide {
        Some(f) => f(user, flags, p),
        None => ERROR_DEVICE_NOT_CONNECTED,
    }
}

#[no_mangle]
pub unsafe extern "system" fn XInputCancelGuideButtonWait(user: DWORD) -> DWORD {
    match real().cancel_guide {
        Some(f) => f(user),
        None => ERROR_DEVICE_NOT_CONNECTED,
    }
}

#[no_mangle]
pub unsafe extern "system" fn XInputPowerOffController(user: DWORD) -> DWORD {
    match real().power_off {
        Some(f) => f(user),
        None => ERROR_DEVICE_NOT_CONNECTED,
    }
}

#[no_mangle]
pub unsafe extern "system" fn XInputGetBaseBusInformation(user: DWORD, p: *mut c_void) -> DWORD {
    match real().base_bus {
        Some(f) => f(user, p),
        None => ERROR_DEVICE_NOT_CONNECTED,
    }
}

#[no_mangle]
pub unsafe extern "system" fn XInputGetCapabilitiesEx(
    a: DWORD,
    user: DWORD,
    flags: DWORD,
    p: *mut c_void,
) -> DWORD {
    match real().caps_ex {
        Some(f) => f(a, user, flags, p),
        None => ERROR_DEVICE_NOT_CONNECTED,
    }
}

#[no_mangle]
pub unsafe extern "system" fn DllMain(
    hinst: HINSTANCE,
    reason: DWORD,
    _reserved: *mut c_void,
) -> BOOL {
    if reason == DLL_PROCESS_ATTACH {
        DisableThreadLibraryCalls(hinst);
        kbm::init_paths(hinst);
        if should_activate_kbm_plus() {
            KBM_PLUS_ACTIVE.store(true, Ordering::Release);
        }
    }
    TRUE
}
