//! MixFox (스까런처): Vignette off (`LARP_VIGNETTE=0`), live switchable.
//!
//! Ported from ReVIctory (`victory-loader/src/postfx.rs`, GPL-3.0-or-later). Every vignette of
//! `game_scarlett_master.exe` 1.0.2.1 (the time cycle's radial one, script and effect layers, the
//! UI's) passes its `0x38`-byte input through `Vignette::PackParams` (`+0x67e270`) to make its
//! shader constants (intensity at `in + 0x30`, colour at `in + 0x34`). While off, a stub points
//! `rdx` (`in`) at an all-zero, 16-byte aligned input: intensity and colour 0, radii clamped by
//! the title to `1e-5` (no NaN). The site's bytes are compared first; another build is left alone.

use std::sync::atomic::{AtomicBool, Ordering::Relaxed};

/// The switch the stub reads (`larp_gpu::VIGNETTE_ON`, given to [`install`]).
static FLAG: std::sync::OnceLock<&'static AtomicBool> = std::sync::OnceLock::new();

#[repr(C, align(16))]
struct Zero([u8; 64]);
static ZERO: Zero = Zero([0; 64]);

const AT: usize = 0x67_e270;
/// push rsi ; push rdi ; push rbx ; sub rsp, 60h ; vmovaps [rsp+50h], xmm9 ; ...
const HEAD: [u8; 16] = [0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x60, 0xc5, 0x78, 0x29, 0x4c, 0x24, 0x50, 0xc5, 0x78, 0x29];
const PROLOGUE: usize = 7;


fn rel(end: usize, to: usize) -> Option<[u8; 4]> {
    Some(i32::try_from(to as i64 - end as i64).ok()?.to_le_bytes())
}

fn stub(stub_at: usize, site: usize, flag: usize) -> Option<Vec<u8>> {
    let mut code = Vec::with_capacity(37);
    code.extend([0x48, 0xb8]); // mov rax, flag
    code.extend((flag as u64).to_le_bytes());
    code.extend([0x80, 0x38, 0x00]); // cmp byte [rax], 0
    code.extend([0x75, 0x0a]); // jne .orig
    code.extend([0x48, 0xba]); // mov rdx, &ZERO
    code.extend((&ZERO as *const Zero as u64).to_le_bytes());
    code.extend(&HEAD[..PROLOGUE]); // .orig: the displaced prologue
    code.push(0xe9); // jmp site + 7
    let end = stub_at + code.len() + 4;
    code.extend(rel(end, site + PROLOGUE)?);
    Some(code)
}

/// Executable memory within reach of a rel32 jump from `at`.
#[cfg(windows)]
fn near(at: usize) -> Option<usize> {
    use windows_sys::Win32::System::Memory::{MEM_COMMIT, MEM_RESERVE, PAGE_EXECUTE_READWRITE, VirtualAlloc};
    let at = at & !0xffff;
    (0x10_0000..0x7000_0000).step_by(0x10_0000).flat_map(|d| [at.checked_sub(d), at.checked_add(d)]).flatten().find_map(|place| {
        // SAFETY: reserves free memory at that address or fails.
        let got = unsafe { VirtualAlloc(place as *const _, 0x1000, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE) } as usize;
        (got != 0).then_some(got)
    })
}

/// Places the hook in the image of `size` bytes at `base`, the vignette starting `on`.
///
/// # Safety
/// The image stays mapped and no thread runs its code yet.
#[cfg(windows)]
pub unsafe fn install(base: usize, size: usize, flag: &'static AtomicBool, on: bool) -> Result<(), &'static str> {
    use windows_sys::Win32::System::Diagnostics::Debug::FlushInstructionCache;
    use windows_sys::Win32::System::Memory::{PAGE_EXECUTE_READWRITE, VirtualProtect};
    use windows_sys::Win32::System::Threading::GetCurrentProcess;
    flag.store(on, Relaxed);
    let _ = FLAG.set(flag);
    if AT + HEAD.len() > size {
        return Err("outside the image");
    }
    let site = base + AT;
    // SAFETY: inside the mapped image (checked above).
    if unsafe { std::slice::from_raw_parts(site as *const u8, HEAD.len()) } != HEAD {
        return Err("another build: left alone");
    }
    let stub_at = near(site).ok_or("no room for code near the title's")?;
    let code = stub(stub_at, site, flag as *const AtomicBool as usize).ok_or("out of reach")?;
    let to_stub = rel(site + 5, stub_at).ok_or("out of reach")?;
    let mut jump = [0x90u8; PROLOGUE];
    jump[0] = 0xe9;
    jump[1..5].copy_from_slice(&to_stub);
    // SAFETY: fresh executable memory, then the verified prologue, which no thread runs yet.
    unsafe {
        std::ptr::copy_nonoverlapping(code.as_ptr(), stub_at as *mut u8, code.len());
        let mut old = 0;
        if VirtualProtect(site as *const _, jump.len(), PAGE_EXECUTE_READWRITE, &mut old) == 0 {
            return Err("Windows would not make it writable");
        }
        std::ptr::copy_nonoverlapping(jump.as_ptr(), site as *mut u8, jump.len());
        VirtualProtect(site as *const _, jump.len(), old, &mut old);
        FlushInstructionCache(GetCurrentProcess(), site as *const _, jump.len());
    }
    Ok(())
}
