//! Lucia as another character (Mandy, Vicky): the title's model store says, for Lucia's name,
//! the other character's model, so every Lucia the title makes from then on (a loaded save, a
//! switch to her) is that character.
//!
//! After VI-Patch's "Mandy / Vicky replaces Lucia" (ZiZc3/VI-Patch, for the PS5 build): only how
//! it is done, the store's shape and the names' hashes; nothing of its code. On this build the
//! store is found from two places of the title's code (`place.model_*` in the data file):
//!
//! - the lookup of a model by its name's hash: `count` buckets of 0x58 bytes from `buckets`, each
//!   with its number of names (+0xC), the names (+0x10, eight bytes each) and the models (+0x20,
//!   four bytes each: the model's index in the low 22 bits);
//! - the model by index: a bit per index in `valid` (set: there is a model), and the model's
//!   object at `infos` + index x `stride`, whose name's hash is at +0x60.
//!
//! What it does, once the other character's model is loaded (asked for while it is not): Lucia's
//! entry is given the other's model, and the other's object is given Lucia's name (so the title's
//! own checks of "is this Lucia" hold). Both are put back as they were for "Lucia".

use super::mem;

/// Lucia's model (its name's hash).
pub(super) const LUCIA: u64 = 0x6B13_B6B4_3F95_9856;
/// Mandy's.
pub(super) const MANDY: u64 = 0x9546_0BFD_B390_7738;
/// Vicky's (`cs_vicki`).
pub(super) const VICKY: u64 = 0x6307_3D1E_E4A0_783A;

const NONE: u32 = 0x3F_FFFF;

/// The title's model store, as found.
#[derive(Clone, Copy, Debug)]
pub(super) struct Store {
    pub(super) count: usize,
    pub(super) buckets: usize,
    pub(super) valid: usize,
    pub(super) infos: usize,
    pub(super) stride: usize,
}

/// What was changed, to put it back.
#[derive(Clone, Copy, Debug)]
pub(super) struct Changed {
    /// The character Lucia is now.
    pub(super) model: u64,
    /// Lucia's entry: where, and what it held.
    slot: usize,
    slot_was: u32,
    /// The other's object: where its name is, and the name it had.
    name_at: usize,
    name_was: u64,
}

impl Store {
    /// Whether the title has made its store (its size is not 0).
    pub(super) fn ready(&self) -> bool {
        mem::read_u32(self.count).is_some_and(|c| c > 0)
    }

    /// Where `hash`'s model entry is (four bytes), if the store has the name.
    fn slot(&self, hash: u64) -> Option<usize> {
        let count = u64::from(mem::read_u32(self.count)?);
        if count == 0 {
            return None;
        }
        let bucket = self.buckets + (hash % count) as usize * 0x58;
        let names = mem::read_u32(bucket + 0xC)? as usize;
        let keys = mem::read_ptr(bucket + 0x10)?;
        let values = mem::read_ptr(bucket + 0x20)?;
        if names == 0 || names > 1 << 20 || !mem::plausible(keys) || values == 0 {
            return None;
        }
        let all = mem::read_vec(keys, names * 8)?;
        let i = all.chunks_exact(8).position(|k| u64::from_le_bytes(k.try_into().unwrap_or_default()) == hash)?;
        Some(values + i * 4)
    }

    /// The object of the model at index `index`, when there is one.
    fn info(&self, index: u32) -> Option<usize> {
        let index = index & NONE;
        if index == NONE {
            return None;
        }
        let bits = mem::read_ptr(self.valid)?;
        let byte = mem::read_u8(bits + (index >> 3) as usize)?;
        if byte & (1 << (index & 7)) == 0 {
            return None;
        }
        let infos = mem::read_ptr(self.infos)?;
        let stride = mem::read_u32(self.stride)? as usize;
        let info = mem::read_ptr(infos + index as usize * stride)?;
        mem::plausible(info).then_some(info)
    }

    /// Makes Lucia `model`. `Ok(None)`: not yet (its model is not in the store yet).
    pub(super) fn swap(&self, model: u64) -> Result<Option<Changed>, String> {
        // Not in the store yet (it fills while the title loads): later.
        let Some(lucia) = self.slot(LUCIA) else { return Ok(None) };
        let Some(other) = self.slot(model) else { return Ok(None) };
        let value = mem::read_u32(other).ok_or("the model store does not read")?;
        let Some(info) = self.info(value) else { return Ok(None) };
        let slot_was = mem::read_u32(lucia).ok_or("the model store does not read")?;
        let name_at = info + 0x60;
        let name_was = mem::read_u64(name_at).ok_or("the model's object does not read")?;
        if name_was != model {
            return Err(format!("the model's object names {name_was:#x}, not {model:#x}"));
        }
        if !mem::write(name_at, &LUCIA.to_le_bytes()) || !mem::write(lucia, &value.to_le_bytes()) {
            return Err("the model store was not written".into());
        }
        Ok(Some(Changed { model, slot: lucia, slot_was, name_at, name_was }))
    }

    /// `c` again after the title moved its arrays: Lucia's entry, wherever it is now, given the
    /// other's model again (the other's object still has Lucia's name). False when it cannot be.
    pub(super) fn again(&self, c: &mut Changed) -> bool {
        let (Some(lucia), Some(other)) = (self.slot(LUCIA), self.slot(c.model)) else { return false };
        let Some(value) = mem::read_u32(other) else { return false };
        let Some(info) = self.info(value) else { return false };
        if info + 0x60 != c.name_at || mem::read_u64(c.name_at) != Some(LUCIA) {
            return false;
        }
        if mem::read_u32(lucia) != Some(value) && !mem::write(lucia, &value.to_le_bytes()) {
            return false;
        }
        c.slot = lucia;
        true
    }

    /// Whether `c` still holds (the title may have made its store again: a new session).
    pub(super) fn holds(&self, c: &Changed) -> bool {
        self.slot(LUCIA) == Some(c.slot) && mem::read_u64(c.name_at) == Some(LUCIA)
    }
}

/// Puts back what `c` changed.
pub(super) fn undo(c: &Changed) -> bool {
    let a = mem::read_u64(c.name_at) != Some(LUCIA) || mem::write(c.name_at, &c.name_was.to_le_bytes());
    let b = mem::write(c.slot, &c.slot_was.to_le_bytes());
    a && b
}
