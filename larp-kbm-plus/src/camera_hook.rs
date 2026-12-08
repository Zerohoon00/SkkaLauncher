use crate::game_mem::{self, ENGINE_TIME_MS_RVA, LOOK_PULL_RVA};
use crate::kbm;
use crate::win32::*;
use std::cell::RefCell;
use std::ffi::c_void;
use std::sync::atomic::{AtomicI32, AtomicI64, AtomicU32, AtomicU64, AtomicUsize, Ordering};

const PROLOGUE: [u8; 8] = [0x41, 0x57, 0x41, 0x56, 0x56, 0x57, 0x55, 0x53];

static HOOKED: AtomicI32 = AtomicI32::new(0); // 0=pending, 1=installed, 2=skipped/already-hooked
static LAST_DX: AtomicI32 = AtomicI32::new(0);
static LAST_DY: AtomicI32 = AtomicI32::new(0);
static LAST_BLOCK: AtomicUsize = AtomicUsize::new(0);
static LAST_US: AtomicU64 = AtomicU64::new(0);

#[derive(Clone, Copy, Default)]
struct CallFrame {
    ret: usize,
    block: usize,
}

thread_local! {
    static CALL_STACK: RefCell<([CallFrame; 64], usize)> =
        const { RefCell::new(([CallFrame { ret: 0, block: 0 }; 64], 0)) };
}

pub fn is_camera_hook_live() -> bool {
    HOOKED.load(Ordering::Acquire) == 1
}

unsafe extern "system" fn hook_enter(ret: usize, block: usize) {
    CALL_STACK.with(|st| {
        let mut s = st.borrow_mut();
        let d = s.1;
        if d < 64 {
            s.0[d] = CallFrame { ret, block };
        }
        s.1 = d + 1;
    });
}

fn apply_camera(block: usize) {
    if !ptr_ok(block as u64) || !kbm::is_captured() || game_mem::menyoo_menu_hold() {
        kbm::take_camera_deltas();
        return;
    }
    let title = game_mem::title_base();
    if !game_mem::in_gameplay_basic(title) {
        kbm::take_camera_deltas();
        return;
    }
    // Pause direct camera while weapon wheel, stick drag, Alt R-stick, or flight_mouse owns the mouse
    if kbm::mouse_owned_by_pad() {
        kbm::take_camera_deltas();
        return;
    }

    let now = now_us();
    let prev_block = LAST_BLOCK.load(Ordering::Relaxed);
    let prev_us = LAST_US.load(Ordering::Relaxed);
    let (dx, dy) = if block != prev_block && now.saturating_sub(prev_us) < 4000 {
        (
            LAST_DX.load(Ordering::Relaxed),
            LAST_DY.load(Ordering::Relaxed),
        )
    } else {
        let (x, y) = kbm::take_camera_deltas();
        LAST_DX.store(x, Ordering::Relaxed);
        LAST_DY.store(y, Ordering::Relaxed);
        (x, y)
    };
    LAST_BLOCK.store(block, Ordering::Relaxed);
    LAST_US.store(now, Ordering::Relaxed);

    if dx == 0 && dy == 0 {
        return;
    }

    let (sens, invert_y) = kbm::effective_camera_params();
    unsafe {
        let zx = *((block + 0x30) as *const f32);
        let zy = *((block + 0x34) as *const f32);
        let sx = if zx.is_finite() && (0.02..=2.0).contains(&zx) {
            zx
        } else {
            1.0
        };
        let sy = if zy.is_finite() && (0.02..=2.0).contains(&zy) {
            zy
        } else {
            1.0
        };
        let dh = -(dx as f32) * sens * sx;
        let dp = (if invert_y { dy as f32 } else { -(dy as f32) }) * sens * sy;

        let h_ptr = block as *mut f32;
        let p_ptr = (block + 4) as *mut f32;
        let h = *h_ptr;
        let p = *p_ptr;
        *h_ptr = if h.is_finite() { h + dh } else { dh };
        *p_ptr = if p.is_finite() { p + dp } else { dp };
        *((block + 0x8C) as *mut f32) = 1.0;
        if let Some(ems) = safe_read::<u32>(title + ENGINE_TIME_MS_RVA) {
            *((block + 0x90) as *mut u32) = ems;
        }
        *((block + 0x94) as *mut u8) = 1;
    }
}

unsafe extern "system" fn hook_leave() -> usize {
    let frame = CALL_STACK.with(|st| {
        let mut s = st.borrow_mut();
        if s.1 == 0 {
            ExitProcess(3);
        }
        s.1 -= 1;
        if s.1 < 64 {
            Some(s.0[s.1])
        } else {
            None
        }
    });
    match frame {
        Some(c) => {
            apply_camera(c.block);
            c.ret
        }
        None => 0,
    }
}

fn alloc_near(at: usize, size: usize) -> Option<*mut u8> {
    let base = at & !0xFFFFusize;
    let mut d = 0x10_0000usize;
    while d < 0x7000_0000usize {
        if let Some(lo) = base.checked_sub(d) {
            let p = unsafe {
                VirtualAlloc(
                    lo as *mut c_void,
                    size,
                    MEM_COMMIT | MEM_RESERVE,
                    PAGE_EXECUTE_READWRITE,
                )
            };
            if !p.is_null() {
                return Some(p as *mut u8);
            }
        }
        if let Some(hi) = base.checked_add(d) {
            let p = unsafe {
                VirtualAlloc(
                    hi as *mut c_void,
                    size,
                    MEM_COMMIT | MEM_RESERVE,
                    PAGE_EXECUTE_READWRITE,
                )
            };
            if !p.is_null() {
                return Some(p as *mut u8);
            }
        }
        d += 0x10_0000;
    }
    None
}

unsafe fn put_bytes(cursor: &mut *mut u8, bytes: &[u8]) {
    std::ptr::copy_nonoverlapping(bytes.as_ptr(), *cursor, bytes.len());
    *cursor = cursor.add(bytes.len());
}

unsafe fn put_u64(cursor: &mut *mut u8, v: u64) {
    put_bytes(cursor, &v.to_le_bytes());
}

/// Scans process modules for GTA VI 1.0.2.1 and installs the Darner +0xE4E3D0 camera hook.
pub fn try_install_hook() {
    if HOOKED.load(Ordering::Acquire) != 0 {
        return;
    }
    let mut mods: [HMODULE; 1024] = [std::ptr::null_mut(); 1024];
    let mut need: DWORD = 0;
    if unsafe {
        EnumProcessModules(
            GetCurrentProcess(),
            mods.as_mut_ptr(),
            std::mem::size_of_val(&mods) as DWORD,
            &mut need,
        )
    } == 0
    {
        return;
    }
    let count = ((need as usize) / std::mem::size_of::<HMODULE>()).min(mods.len());
    let mut found: usize = 0;
    let mut already_jmp: usize = 0;

    for &m in &mods[..count] {
        let mut mi = MODULEINFO::default();
        if unsafe {
            GetModuleInformation(
                GetCurrentProcess(),
                m,
                &mut mi,
                std::mem::size_of::<MODULEINFO>() as DWORD,
            )
        } == 0
        {
            continue;
        }
        if (mi.SizeOfImage as usize) < 0x0AC0_0000 {
            continue;
        }
        let base = mi.lpBaseOfDll as usize;
        let at = base + LOOK_PULL_RVA;
        if let Some(first8) = safe_read::<[u8; 8]>(at) {
            if first8 == PROLOGUE {
                found = base;
                break;
            } else if already_jmp == 0 && first8[0] == 0xE9 {
                already_jmp = base;
            }
        }
    }

    if found == 0 && already_jmp != 0 {
        game_mem::set_title_base(already_jmp);
        HOOKED.store(2, Ordering::Release);
        kbm::log_line("camera hook: already hooked by another layer; seats/keys/drag active");
        return;
    }
    if found == 0 {
        return;
    }

    game_mem::set_title_base(found);
    let fn_addr = found + LOOK_PULL_RVA;
    let Some(stub) = alloc_near(fn_addr, 4096) else {
        HOOKED.store(2, Ordering::Release);
        kbm::log_line("camera hook: alloc_near failed");
        return;
    };

    unsafe {
        let after = stub.add(0x200);
        let mut p = stub;
        // Entry stub: save rcx/rdx/r8/r9 + xmm0..3, call hook_enter(ret, block),
        // replace [rsp] with `after`, run original 8-byte prologue, jump to fn+8.
        let e1: &[u8] = &[
            0x51, 0x52, 0x41, 0x50, 0x41, 0x51, // push rcx, rdx, r8, r9
            0x48, 0x83, 0xEC, 0x68, // sub rsp, 0x68
            0xF3, 0x0F, 0x7F, 0x44, 0x24, 0x20, // movdqu [rsp+0x20], xmm0
            0xF3, 0x0F, 0x7F, 0x4C, 0x24, 0x30, // movdqu [rsp+0x30], xmm1
            0xF3, 0x0F, 0x7F, 0x54, 0x24, 0x40, // movdqu [rsp+0x40], xmm2
            0xF3, 0x0F, 0x7F, 0x5C, 0x24, 0x50, // movdqu [rsp+0x50], xmm3
            0x48, 0x8B, 0x8C, 0x24, 0x88, 0, 0, 0, // mov rcx, [rsp+0x88] (ret)
            0x48, 0x8B, 0x94, 0x24, 0x80, 0, 0, 0, // mov rdx, [rsp+0x80] (block)
            0x48, 0xB8, // mov rax, imm64
        ];
        put_bytes(&mut p, e1);
        put_u64(&mut p, hook_enter as *const () as usize as u64);

        let e2: &[u8] = &[
            0xFF, 0xD0, // call rax
            0xF3, 0x0F, 0x6F, 0x44, 0x24, 0x20, // movdqu xmm0, [rsp+0x20]
            0xF3, 0x0F, 0x6F, 0x4C, 0x24, 0x30, // movdqu xmm1, [rsp+0x30]
            0xF3, 0x0F, 0x6F, 0x54, 0x24, 0x40, // movdqu xmm2, [rsp+0x40]
            0xF3, 0x0F, 0x6F, 0x5C, 0x24, 0x50, // movdqu xmm3, [rsp+0x50]
            0x48, 0x83, 0xC4, 0x68, // add rsp, 0x68
            0x41, 0x59, 0x41, 0x58, 0x5A, 0x59, // pop r9, r8, rdx, rcx
            0x48, 0xB8, // mov rax, after
        ];
        put_bytes(&mut p, e2);
        put_u64(&mut p, after as usize as u64);

        put_bytes(&mut p, &[0x48, 0x89, 0x04, 0x24]); // mov [rsp], rax
        put_bytes(&mut p, &PROLOGUE);
        put_bytes(&mut p, &[0xFF, 0x25, 0, 0, 0, 0]); // jmp [rip+0]
        put_u64(&mut p, (fn_addr + 8) as u64);

        // Return stub: preserve rax + xmm0, call hook_leave(), jump to original ret.
        p = after;
        let a1: &[u8] = &[
            0x50, // push rax
            0x48, 0x83, 0xEC, 0x38, // sub rsp, 0x38
            0xF3, 0x0F, 0x7F, 0x44, 0x24, 0x20, // movdqu [rsp+0x20], xmm0
            0x48, 0xB8, // mov rax, hook_leave
        ];
        put_bytes(&mut p, a1);
        put_u64(&mut p, hook_leave as *const () as usize as u64);

        let a2: &[u8] = &[
            0xFF, 0xD0, // call rax
            0x49, 0x89, 0xC3, // mov r11, rax
            0xF3, 0x0F, 0x6F, 0x44, 0x24, 0x20, // movdqu xmm0, [rsp+0x20]
            0x48, 0x83, 0xC4, 0x38, // add rsp, 0x38
            0x58, // pop rax
            0x41, 0xFF, 0xE3, // jmp r11
        ];
        put_bytes(&mut p, a2);

        FlushInstructionCache(GetCurrentProcess(), stub as *const c_void, 4096);

        let rel = (stub as isize) - ((fn_addr + 5) as isize);
        if rel < i32::MIN as isize || rel > i32::MAX as isize {
            HOOKED.store(2, Ordering::Release);
            kbm::log_line("camera hook: rel32 out of range");
            return;
        }
        let mut patch = [0xE9u8, 0, 0, 0, 0, 0x0F, 0x1F, 0x00];
        patch[1..5].copy_from_slice(&(rel as i32).to_le_bytes());

        let mut old: DWORD = 0;
        if VirtualProtect(
            fn_addr as *mut c_void,
            8,
            PAGE_EXECUTE_READWRITE,
            &mut old,
        ) == 0
        {
            HOOKED.store(2, Ordering::Release);
            return;
        }
        let v = i64::from_le_bytes(patch);
        let atomic_target = &*(fn_addr as *const AtomicI64);
        atomic_target.swap(v, Ordering::SeqCst);
        let mut tmp: DWORD = 0;
        VirtualProtect(fn_addr as *mut c_void, 8, old, &mut tmp);
        FlushInstructionCache(GetCurrentProcess(), fn_addr as *const c_void, 8);
    }

    HOOKED.store(1, Ordering::Release);
    kbm::log_line(&format!(
        "camera hook: installed at image 0x{:X} + 0x{:X}",
        found, LOOK_PULL_RVA
    ));
    let _ = AtomicU32::new(0); // suppress unused import warning if any
}
