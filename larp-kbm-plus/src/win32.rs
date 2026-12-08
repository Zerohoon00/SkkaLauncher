#![allow(non_snake_case, non_camel_case_types, dead_code)]

use std::ffi::c_void;

pub type BOOL = i32;
pub type BYTE = u8;
pub type WORD = u16;
pub type DWORD = u32;
pub type SHORT = i16;
pub type LONG = i32;
pub type UINT = u32;
pub type ULONG = u32;
pub type USHORT = u16;
pub type WPARAM = usize;
pub type LPARAM = isize;
pub type LRESULT = isize;
pub type HANDLE = *mut c_void;
pub type HINSTANCE = *mut c_void;
pub type HMODULE = *mut c_void;
pub type HWND = *mut c_void;
pub type HCURSOR = *mut c_void;
pub type HICON = *mut c_void;
pub type HBRUSH = *mut c_void;
pub type HMENU = *mut c_void;
pub type ATOM = u16;

pub const TRUE: BOOL = 1;
pub const FALSE: BOOL = 0;

pub const ERROR_SUCCESS: DWORD = 0;
pub const ERROR_BAD_ARGUMENTS: DWORD = 160;
pub const ERROR_DEVICE_NOT_CONNECTED: DWORD = 1167;
pub const ERROR_EMPTY: DWORD = 4306;

pub const DLL_PROCESS_ATTACH: DWORD = 1;
pub const DLL_PROCESS_DETACH: DWORD = 0;

pub const XINPUT_DEVTYPE_GAMEPAD: BYTE = 0x01;
pub const XINPUT_DEVSUBTYPE_GAMEPAD: BYTE = 0x01;
pub const BATTERY_TYPE_NIMH: BYTE = 0x03;
pub const BATTERY_LEVEL_FULL: BYTE = 0x03;

pub const XINPUT_GAMEPAD_DPAD_UP: WORD = 0x0001;
pub const XINPUT_GAMEPAD_DPAD_DOWN: WORD = 0x0002;
pub const XINPUT_GAMEPAD_DPAD_LEFT: WORD = 0x0004;
pub const XINPUT_GAMEPAD_DPAD_RIGHT: WORD = 0x0008;
pub const XINPUT_GAMEPAD_START: WORD = 0x0010;
pub const XINPUT_GAMEPAD_BACK: WORD = 0x0020;
pub const XINPUT_GAMEPAD_LEFT_THUMB: WORD = 0x0040;
pub const XINPUT_GAMEPAD_RIGHT_THUMB: WORD = 0x0080;
pub const XINPUT_GAMEPAD_LEFT_SHOULDER: WORD = 0x0100;
pub const XINPUT_GAMEPAD_RIGHT_SHOULDER: WORD = 0x0200;
pub const XINPUT_GAMEPAD_GUIDE: WORD = 0x0400;
pub const XINPUT_GAMEPAD_A: WORD = 0x1000;
pub const XINPUT_GAMEPAD_B: WORD = 0x2000;
pub const XINPUT_GAMEPAD_X: WORD = 0x4000;
pub const XINPUT_GAMEPAD_Y: WORD = 0x8000;

pub const MEM_COMMIT: DWORD = 0x0000_1000;
pub const MEM_RESERVE: DWORD = 0x0000_2000;
pub const PAGE_EXECUTE_READWRITE: DWORD = 0x40;

pub const WM_SETCURSOR: UINT = 0x0020;
pub const WM_INPUT: UINT = 0x00FF;
pub const WM_TIMER: UINT = 0x0113;
pub const WM_MOUSEMOVE: UINT = 0x0200;
pub const HTCLIENT: u16 = 1;

pub const GWLP_WNDPROC: i32 = -4;
pub const GCLP_HCURSOR: i32 = -12;
pub const HWND_MESSAGE: HWND = (-3isize) as HWND;

pub const RID_INPUT: UINT = 0x1000_0003;
pub const RIM_TYPEMOUSE: DWORD = 0;
pub const RIDEV_INPUTSINK: DWORD = 0x0000_0100;
pub const MOUSE_MOVE_ABSOLUTE: USHORT = 0x0001;
pub const RI_MOUSE_WHEEL: USHORT = 0x0400;

pub const IDC_ARROW: *const u16 = 32512 as *const u16;

pub const VK_LBUTTON: i32 = 0x01;
pub const VK_RBUTTON: i32 = 0x02;
pub const VK_MBUTTON: i32 = 0x04;
pub const VK_XBUTTON1: i32 = 0x05;
pub const VK_XBUTTON2: i32 = 0x06;
pub const VK_BACK: i32 = 0x08;
pub const VK_TAB: i32 = 0x09;
pub const VK_RETURN: i32 = 0x0D;
pub const VK_SHIFT: i32 = 0x10;
pub const VK_CONTROL: i32 = 0x11;
pub const VK_MENU: i32 = 0x12;
pub const VK_CAPITAL: i32 = 0x14;
pub const VK_ESCAPE: i32 = 0x1B;
pub const VK_SPACE: i32 = 0x20;
pub const VK_PRIOR: i32 = 0x21;
pub const VK_NEXT: i32 = 0x22;
pub const VK_END: i32 = 0x23;
pub const VK_HOME: i32 = 0x24;
pub const VK_LEFT: i32 = 0x25;
pub const VK_UP: i32 = 0x26;
pub const VK_RIGHT: i32 = 0x27;
pub const VK_DOWN: i32 = 0x28;
pub const VK_INSERT: i32 = 0x2D;
pub const VK_DELETE: i32 = 0x2E;
pub const VK_NUMPAD0: i32 = 0x60;
pub const VK_MULTIPLY: i32 = 0x6A;
pub const VK_ADD: i32 = 0x6B;
pub const VK_SUBTRACT: i32 = 0x6D;
pub const VK_DECIMAL: i32 = 0x6E;
pub const VK_DIVIDE: i32 = 0x6F;
pub const VK_F1: i32 = 0x70;
pub const VK_F6: i32 = 0x75;
pub const VK_LSHIFT: i32 = 0xA0;
pub const VK_RSHIFT: i32 = 0xA1;
pub const VK_LCONTROL: i32 = 0xA2;
pub const VK_RCONTROL: i32 = 0xA3;
pub const VK_LMENU: i32 = 0xA4;
pub const VK_RMENU: i32 = 0xA5;
pub const VK_OEM_4: i32 = 0xDB; // [
pub const VK_OEM_6: i32 = 0xDD; // ]

#[repr(C)]
#[derive(Clone, Copy, Default, PartialEq, Eq)]
pub struct XINPUT_GAMEPAD {
    pub wButtons: WORD,
    pub bLeftTrigger: BYTE,
    pub bRightTrigger: BYTE,
    pub sThumbLX: SHORT,
    pub sThumbLY: SHORT,
    pub sThumbRX: SHORT,
    pub sThumbRY: SHORT,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct XINPUT_STATE {
    pub dwPacketNumber: DWORD,
    pub Gamepad: XINPUT_GAMEPAD,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct XINPUT_VIBRATION {
    pub wLeftMotorSpeed: WORD,
    pub wRightMotorSpeed: WORD,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct XINPUT_CAPABILITIES {
    pub Type: BYTE,
    pub SubType: BYTE,
    pub Flags: WORD,
    pub Gamepad: XINPUT_GAMEPAD,
    pub Vibration: XINPUT_VIBRATION,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct XINPUT_BATTERY_INFORMATION {
    pub BatteryType: BYTE,
    pub BatteryLevel: BYTE,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct POINT {
    pub x: LONG,
    pub y: LONG,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct RECT {
    pub left: LONG,
    pub top: LONG,
    pub right: LONG,
    pub bottom: LONG,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct MODULEINFO {
    pub lpBaseOfDll: *mut c_void,
    pub SizeOfImage: DWORD,
    pub EntryPoint: *mut c_void,
}

#[repr(C)]
#[derive(Clone, Copy)]
pub struct MSG {
    pub hwnd: HWND,
    pub message: UINT,
    pub wParam: WPARAM,
    pub lParam: LPARAM,
    pub time: DWORD,
    pub pt: POINT,
}

pub type WNDPROC = unsafe extern "system" fn(HWND, UINT, WPARAM, LPARAM) -> LRESULT;

#[repr(C)]
pub struct WNDCLASSW {
    pub style: UINT,
    pub lpfnWndProc: Option<WNDPROC>,
    pub cbClsExtra: i32,
    pub cbWndExtra: i32,
    pub hInstance: HINSTANCE,
    pub hIcon: HICON,
    pub hCursor: HCURSOR,
    pub hbrBackground: HBRUSH,
    pub lpszMenuName: *const u16,
    pub lpszClassName: *const u16,
}

#[repr(C)]
#[derive(Clone, Copy)]
pub struct RAWINPUTDEVICE {
    pub usUsagePage: USHORT,
    pub usUsage: USHORT,
    pub dwFlags: DWORD,
    pub hwndTarget: HWND,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct RAWINPUTHEADER {
    pub dwType: DWORD,
    pub dwSize: DWORD,
    pub hDevice: HANDLE,
    pub wParam: WPARAM,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct RAWMOUSE {
    pub usFlags: USHORT,
    pub _pad: USHORT, // 4-byte alignment padding for Win32 union { ULONG ulButtons; struct { USHORT usButtonFlags; USHORT usButtonData; }; }
    pub usButtonFlags: USHORT,
    pub usButtonData: USHORT,
    pub ulRawButtons: ULONG,
    pub lLastX: LONG,
    pub lLastY: LONG,
    pub ulExtraInformation: ULONG,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct RAWINPUT_MOUSE {
    pub header: RAWINPUTHEADER,
    pub mouse: RAWMOUSE,
}

#[link(name = "kernel32")]
extern "system" {
    pub fn DisableThreadLibraryCalls(hLibModule: HMODULE) -> BOOL;
    pub fn GetModuleFileNameW(hModule: HMODULE, lpFilename: *mut u16, nSize: DWORD) -> DWORD;
    pub fn GetModuleHandleW(lpModuleName: *const u16) -> HMODULE;
    pub fn GetSystemDirectoryW(lpBuffer: *mut u16, uSize: UINT) -> UINT;
    pub fn LoadLibraryW(lpLibFileName: *const u16) -> HMODULE;
    pub fn GetProcAddress(hModule: HMODULE, lpProcName: *const u8) -> *mut c_void;
    pub fn GetCurrentProcess() -> HANDLE;
    pub fn GetCurrentProcessId() -> DWORD;
    pub fn GetTickCount64() -> u64;
    pub fn QueryPerformanceFrequency(lpFrequency: *mut i64) -> BOOL;
    pub fn QueryPerformanceCounter(lpPerformanceCount: *mut i64) -> BOOL;
    pub fn ReadProcessMemory(
        hProcess: HANDLE,
        lpBaseAddress: *const c_void,
        lpBuffer: *mut c_void,
        nSize: usize,
        lpNumberOfBytesRead: *mut usize,
    ) -> BOOL;
    pub fn VirtualAlloc(
        lpAddress: *mut c_void,
        dwSize: usize,
        flAllocationType: DWORD,
        flProtect: DWORD,
    ) -> *mut c_void;
    pub fn VirtualProtect(
        lpAddress: *mut c_void,
        dwSize: usize,
        flNewProtect: DWORD,
        lpflOldProtect: *mut DWORD,
    ) -> BOOL;
    pub fn FlushInstructionCache(
        hProcess: HANDLE,
        lpBaseAddress: *const c_void,
        dwSize: usize,
    ) -> BOOL;
    pub fn GetEnvironmentVariableA(
        lpName: *const u8,
        lpBuffer: *mut u8,
        nSize: DWORD,
    ) -> DWORD;
    pub fn ExitProcess(uExitCode: UINT) -> !;
}

#[link(name = "psapi")]
extern "system" {
    pub fn EnumProcessModules(
        hProcess: HANDLE,
        lphModule: *mut HMODULE,
        cb: DWORD,
        lpcbNeeded: *mut DWORD,
    ) -> BOOL;
    pub fn GetModuleInformation(
        hProcess: HANDLE,
        hModule: HMODULE,
        lpmodinfo: *mut MODULEINFO,
        cb: DWORD,
    ) -> BOOL;
}

#[link(name = "user32")]
extern "system" {
    pub fn GetAsyncKeyState(vKey: i32) -> SHORT;
    pub fn GetForegroundWindow() -> HWND;
    pub fn GetWindowThreadProcessId(hWnd: HWND, lpdwProcessId: *mut DWORD) -> DWORD;
    pub fn GetClientRect(hWnd: HWND, lpRect: *mut RECT) -> BOOL;
    pub fn ClientToScreen(hWnd: HWND, lpPoint: *mut POINT) -> BOOL;
    pub fn ScreenToClient(hWnd: HWND, lpPoint: *mut POINT) -> BOOL;
    pub fn GetCursorPos(lpPoint: *mut POINT) -> BOOL;
    pub fn PtInRect(lprc: *const RECT, pt: POINT) -> BOOL;
    pub fn ClipCursor(lpRect: *const RECT) -> BOOL;
    pub fn SetCursor(hCursor: HCURSOR) -> HCURSOR;
    pub fn LoadCursorW(hInstance: HINSTANCE, lpCursorName: *const u16) -> HCURSOR;
    pub fn SetClassLongPtrW(hWnd: HWND, nIndex: i32, dwNewLong: isize) -> usize;
    pub fn SetWindowLongPtrW(hWnd: HWND, nIndex: i32, dwNewLong: isize) -> isize;
    pub fn CallWindowProcW(
        lpPrevWndFunc: WNDPROC,
        hWnd: HWND,
        Msg: UINT,
        wParam: WPARAM,
        lParam: LPARAM,
    ) -> LRESULT;
    pub fn PostMessageW(hWnd: HWND, Msg: UINT, wParam: WPARAM, lParam: LPARAM) -> BOOL;
    pub fn DefWindowProcW(hWnd: HWND, Msg: UINT, wParam: WPARAM, lParam: LPARAM) -> LRESULT;
    pub fn RegisterClassW(lpWndClass: *const WNDCLASSW) -> ATOM;
    pub fn CreateWindowExW(
        dwExStyle: DWORD,
        lpClassName: *const u16,
        lpWindowName: *const u16,
        dwStyle: DWORD,
        X: i32,
        Y: i32,
        nWidth: i32,
        nHeight: i32,
        hWndParent: HWND,
        hMenu: HMENU,
        hInstance: HINSTANCE,
        lpParam: *mut c_void,
    ) -> HWND;
    pub fn RegisterRawInputDevices(
        pRawInputDevices: *const RAWINPUTDEVICE,
        uiNumDevices: UINT,
        cbSize: UINT,
    ) -> BOOL;
    pub fn GetRawInputData(
        hRawInput: HANDLE,
        uiCommand: UINT,
        pData: *mut c_void,
        pcbSize: *mut UINT,
        cbSizeHeader: UINT,
    ) -> UINT;
    pub fn SetTimer(
        hWnd: HWND,
        nIDEvent: usize,
        uElapse: UINT,
        lpTimerFunc: Option<unsafe extern "system" fn(HWND, UINT, usize, DWORD)>,
    ) -> usize;
    pub fn GetMessageW(
        lpMsg: *mut MSG,
        hWnd: HWND,
        wMsgFilterMin: UINT,
        wMsgFilterMax: UINT,
    ) -> BOOL;
    pub fn TranslateMessage(lpMsg: *const MSG) -> BOOL;
    pub fn DispatchMessageW(lpMsg: *const MSG) -> LRESULT;
}

/// Crash-proof memory read via kernel-validated ReadProcessMemory on current process.
#[inline]
pub fn safe_read<T: Copy + Default>(addr: usize) -> Option<T> {
    if addr < 0x10000 || (addr >> 47) != 0 {
        return None;
    }
    let mut val = T::default();
    let mut read = 0usize;
    let ok = unsafe {
        ReadProcessMemory(
            GetCurrentProcess(),
            addr as *const c_void,
            (&mut val as *mut T) as *mut c_void,
            std::mem::size_of::<T>(),
            &mut read,
        )
    };
    if ok != 0 && read == std::mem::size_of::<T>() {
        Some(val)
    } else {
        None
    }
}

pub fn ptr_ok(p: u64) -> bool {
    p >= 0x10000 && (p >> 47) == 0 && (p & 3) == 0
}

pub fn ptr_ok16(p: u64) -> bool {
    p >= 0x10000 && (p >> 47) == 0 && (p & 1) == 0
}

pub fn env_var_eq(name_nul: &[u8], expected_lower: &str) -> bool {
    let mut buf = [0u8; 64];
    let n = unsafe { GetEnvironmentVariableA(name_nul.as_ptr(), buf.as_mut_ptr(), buf.len() as DWORD) };
    if n == 0 || (n as usize) >= buf.len() {
        return false;
    }
    if let Ok(s) = std::str::from_utf8(&buf[..n as usize]) {
        s.trim().eq_ignore_ascii_case(expected_lower)
    } else {
        false
    }
}

pub fn now_us() -> u64 {
    static FREQ: std::sync::atomic::AtomicI64 = std::sync::atomic::AtomicI64::new(0);
    let mut f = FREQ.load(std::sync::atomic::Ordering::Relaxed);
    if f == 0 {
        let mut q = 0i64;
        unsafe { QueryPerformanceFrequency(&mut q) };
        f = q.max(1);
        FREQ.store(f, std::sync::atomic::Ordering::Relaxed);
    }
    let mut c = 0i64;
    unsafe { QueryPerformanceCounter(&mut c) };
    ((c as u128 * 1_000_000u128) / (f as u128)) as u64
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn rawmouse_matches_win32_abi_layout() {
        assert_eq!(std::mem::size_of::<RAWMOUSE>(), 24);
        assert_eq!(std::mem::offset_of!(RAWMOUSE, usFlags), 0);
        assert_eq!(std::mem::offset_of!(RAWMOUSE, usButtonFlags), 4);
        assert_eq!(std::mem::offset_of!(RAWMOUSE, usButtonData), 6);
        assert_eq!(std::mem::offset_of!(RAWMOUSE, ulRawButtons), 8);
        assert_eq!(std::mem::offset_of!(RAWMOUSE, lLastX), 12);
        assert_eq!(std::mem::offset_of!(RAWMOUSE, lLastY), 16);
        assert_eq!(std::mem::offset_of!(RAWMOUSE, ulExtraInformation), 20);
        assert_eq!(std::mem::size_of::<RAWINPUTHEADER>(), 24);
    }
}
