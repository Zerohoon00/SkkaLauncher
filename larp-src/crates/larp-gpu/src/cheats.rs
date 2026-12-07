//! The F4 cheats panel's pages and rows, what each is set to, what was asked for and what came of
//! it. From sixmoon 1.2.5 (srmoon, GPL-3.0-or-later), Korean only in MixFox; its achievements and
//! the saves' marks are left out (MixFox has none), and so are the rows that patch the title's
//! mission scripts (skip mission, skip checkpoint on fail).
//!
//! The tab is GHST Trainer's menu (yrndeen/ghst-trainer, GPL-3.0-or-later: its menu crate's
//! `src/tree.rs`), page for page: Player, Character, Weapons, Vehicle, Teleport and World, with their
//! sub-pages. Its rows that GHST itself dims in this game (vehicle colours, neon, wheels: no
//! native sets them) and its menu settings and hotkeys are left out.
//!
//! The panel starts locked: one row, "치트 켜기", pressed twice. `LARP_CHEATS=god,ammo,...`
//! turns toggles on from the start.
//!
//! The cheats themselves are done by the title's own code on its thread (`larp_hle::cheats`):
//! this module is only what the panel and that runner share. The vehicles, weapons and characters
//! listed come from `trainer-lists.txt` beside the settings (`%LOCALAPPDATA%\darner-fox`), never
//! from here (game names stay out of the repository): MixFox's cheats installer puts it there with
//! the engine's `trainer-sites.txt` (both made by `darner get-cheat-data`); without it those pages
//! say so.

use std::collections::VecDeque;
use std::path::PathBuf;
use std::sync::atomic::{AtomicBool, AtomicU32, Ordering};
use std::sync::{Mutex, OnceLock};
use std::time::Instant;

/// A text of the cheats' menu (MixFox: Korean only). `get` keeps the menu's language argument.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Tx(pub &'static str);

impl Tx {
    pub fn get(&self, _lang: usize) -> &'static str {
        self.0
    }
}

/// A page of the tab.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Page {
    Main,
    Player,
    Attributes,
    Money,
    Weapons,
    Character,
    Vehicle,
    VehicleMore,
    Cars,
    Boats,
    Aircraft,
    Teleport,
    World,
    Weather,
    Time,
    Info,
}

impl Page {
    pub fn title(self) -> Tx {
        match self {
            Page::Main => Tx("치트"),
            Page::Player => Tx("플레이어"),
            Page::Attributes => Tx("능력치"),
            Page::Money => Tx("돈"),
            Page::Weapons => Tx("무기"),
            Page::Character => Tx("캐릭터"),
            Page::Vehicle => Tx("차량"),
            Page::VehicleMore => Tx("차량 추가 기능"),
            Page::Cars => Tx("자동차·바이크"),
            Page::Boats => Tx("보트"),
            Page::Aircraft => Tx("비행기·헬리콥터"),
            Page::Teleport => Tx("순간이동"),
            Page::World => Tx("월드"),
            Page::Weather => Tx("날씨"),
            Page::Time => Tx("시간"),
            Page::Info => Tx("정보"),
        }
    }
}

/// What a row is.
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Kind {
    /// Switched on and off; kept on by the runner while on.
    Toggle,
    /// Done once.
    Action,
    /// A number changed with Left and Right, given to the game at each change (and on Enter).
    Number { min: f32, max: f32, step: f32, default: f32, unit: &'static str },
    /// One of a few, changed with Left and Right, given to the game at each change.
    Choice { labels: &'static [Tx], default: usize },
    /// Opens a page.
    Go(Page),
}

/// A row of the tab.
#[derive(Clone, Copy, Debug)]
pub struct Row {
    /// Its name in `LARP_CHEATS` and the runner's.
    pub id: &'static str,
    pub page: Page,
    pub kind: Kind,
    pub name: Tx,
    pub about: Tx,
}

const fn toggle(id: &'static str, page: Page, name: Tx, about: Tx) -> Row {
    Row { id, page, kind: Kind::Toggle, name, about }
}
const fn action(id: &'static str, page: Page, name: Tx, about: Tx) -> Row {
    Row { id, page, kind: Kind::Action, name, about }
}
const fn go(id: &'static str, page: Page, to: Page, name: Tx, about: Tx) -> Row {
    Row { id, page, kind: Kind::Go(to), name, about }
}
#[allow(clippy::too_many_arguments)]
const fn num(id: &'static str, page: Page, min: f32, max: f32, step: f32, default: f32, unit: &'static str, name: Tx, about: Tx) -> Row {
    Row { id, page, kind: Kind::Number { min, max, step, default, unit }, name, about }
}
const fn choice(id: &'static str, page: Page, labels: &'static [Tx], default: usize, name: Tx, about: Tx) -> Row {
    Row { id, page, kind: Kind::Choice { labels, default }, name, about }
}

pub const RELATIONSHIP: [Tx; 5] = [
    Tx("스토리대로 두기"),
    Tx("1단계 / 4"),
    Tx("2단계 / 4"),
    Tx("3단계 / 4"),
    Tx("4단계 / 4"),
];
/// MixFox: who Lucia is (`lucia_as`).
pub const LUCIA_AS: [Tx; 3] = [Tx("루시아 그대로"), Tx("맨디"), Tx("비키")];
pub const CRIMINAL: [Tx; 5] = [
    Tx("스토리대로 두기"),
    Tx("사이코"),
    Tx("폭력적"),
    Tx("노련함"),
    Tx("프로"),
];
pub const GRAVITY: [Tx; 4] = [
    Tx("보통"),
    Tx("낮음"),
    Tx("아주 낮음"),
    Tx("없음"),
];
pub const LIGHTS: [Tx; 3] = [
    Tx("보통"),
    Tx("항상 켜짐"),
    Tx("꺼짐"),
];
pub const GIVE_TO: [Tx; 2] = [Tx("손에 바로"), Tx("바닥에 떨굼")];
pub const MONEY: [Tx; 4] = [
    Tx("$10,000"),
    Tx("$100,000"),
    Tx("$1,000,000"),
    Tx("$10,000,000"),
];
/// What each of [`MONEY`] adds.
pub const MONEY_AMOUNTS: [i64; 4] = [10_000, 100_000, 1_000_000, 10_000_000];
pub const WEATHER: [Tx; 19] = [
    Tx("맑음"),
    Tx("갬"),
    Tx("옅은 안개"),
    Tx("안개"),
    Tx("구름"),
    Tx("흐림"),
    Tx("잔뜩 흐림"),
    Tx("이슬비"),
    Tx("소나기"),
    Tx("비"),
    Tx("천둥"),
    Tx("뇌우"),
    Tx("허리케인"),
    Tx("우박"),
    Tx("모래폭풍"),
    Tx("아주 맑음"),
    Tx("짙은 안개"),
    Tx("스모그"),
    Tx("강풍"),
];
/// The weather types of [`WEATHER`] by the title's hash of their names (GHST's `WEATHERS`, after
/// VIper's `WEATHER_NAMES`); the last four are the earlier games' and may not be in this one.
pub const WEATHER_HASHES: [u32; 19] = [
    0x614A_1F91, 0x36A8_3D84, 0x5974_E8E5, 0xD61B_DE01, 0x30FD_AF5C, 0xBB89_8D2D, 0x19D4_F1D9, 0x995C_7F44, 0xE726_79D5, 0x54A6_9840,
    0xB677_829F, 0x7C1C_4A13, 0x320D_0951, 0x75A9_E268, 0xB17F_6111, 0x97AA_0A79, 0xAE73_7644, 0x10DC_F4B5, 0x7877_710D,
];

use Page::*;

/// Every row, page by page. The ids of the first version's cheats are kept (the launcher's
/// `LARP_CHEATS` names them).
pub const ROWS: &[Row] = &[
    // ---- the tab's first page ----
    action("enable", Main, Tx("치트 켜기"), Tx("이 메뉴의 모든 치트를 켭니다. 치트를 쓰고 저장하면 그 세이브에 영향이 남을 수 있으니, 세이브를 미리 백업해 두세요. 두 번 눌러야 켜집니다.")),
    go("go_player", Main, Player, Tx("플레이어"), Tx("체력, 방어구, 수배 단계, 능력, 돈.")),
    go("go_character", Main, Character, Tx("캐릭터 (작동 불가)"), Tx("이 게임 버전에서는 캐릭터 변경이 작동하지 않습니다 (게임이 모델 변경을 거부함).")),
    go("go_weapons", Main, Weapons, Tx("무기"), Tx("게임 속 아무 무기나 얻습니다.")),
    go("go_vehicle", Main, Vehicle, Tx("차량"), Tx("타고 있는 차량 조작, 자동차·보트·비행기 소환.")),
    go("go_teleport", Main, Teleport, Tx("순간이동"), Tx("지도에 찍은 지점으로 이동, 위치 저장과 되돌아가기.")),
    go("go_world", Main, World, Tx("월드"), Tx("시간, 날씨, 교통, 사람.")),
    // ---- Player ----
    action("heal", Player, Tx("회복"), Tx("체력과 캐릭터 게이지를 한 번 채웁니다.")),
    toggle("god", Player, Tx("무적"), Tx("어떤 피해도 받지 않습니다.")),
    toggle("ammo", Player, Tx("무한 탄약"), Tx("재장전이 필요 없습니다.")),
    toggle("stamina", Player, Tx("무한 스태미나"), Tx("지치지 않고 달리고 헤엄칩니다.")),
    toggle("fast_run", Player, Tx("빨리 달리기"), Tx("걸어 다닐 때 더 빨리 달립니다.")),
    toggle("proof_bullet", Player, Tx("방탄"), Tx("총에 맞아도 다치지 않습니다.")),
    toggle("proof_fire", Player, Tx("방화"), Tx("불에 다치지 않습니다.")),
    toggle("proof_explosion", Player, Tx("방폭"), Tx("폭발에 다치지 않습니다.")),
    toggle("proof_fall", Player, Tx("낙하 피해 없음"), Tx("떨어져도 다치지 않습니다.")),
    toggle("no_ragdoll", Player, Tx("넘어지지 않음"), Tx("맞거나 밀려도 쓰러지거나 축 늘어지지 않습니다.")),
    toggle("vitals", Player, Tx("게이지 항상 가득"), Tx("전투 집중, 스태미나, 체력 등 모든 게이지를 늘 가득 채워 둡니다.")),
    action("armour", Player, Tx("체력·방어구 채우기"), Tx("체력, 스태미나, 방어구를 한 번 최대로 채웁니다.")),
    num("wanted", Player, 0.0, 6.0, 1.0, 0.0, "", Tx("수배 단계"), Tx("별 0~6개를 고르면 바로 적용됩니다.")),
    action("clear_wanted", Player, Tx("수배 해제"), Tx("지금 수배 별과 경찰 신고 기록을 없앱니다.")),
    action("clear_reports", Player, Tx("경찰 신고 취소"), Tx("목격자가 경찰에 한 신고만 취소합니다. 별은 그대로입니다.")),
    action("wanted_up", Player, Tx("별 하나 추가"), Tx("수배 단계를 별 하나 올립니다.")),
    toggle("never_wanted", Player, Tx("수배 안 됨"), Tx("경찰이 쫓아오지 않습니다. 별이 계속 0입니다.")),
    toggle("invisible", Player, Tx("투명"), Tx("아무도 나를 보지 못합니다 (화면에서도 사라집니다).")),
    toggle("police_ignore", Player, Tx("경찰이 무시"), Tx("무엇을 해도 경찰이 반응하지 않습니다.")),
    toggle("everyone_ignore", Player, Tx("모두가 무시"), Tx("무엇을 해도 아무도 반응하지 않습니다.")),
    toggle("super_jump", Player, Tx("슈퍼 점프"), Tx("점프하면 높고 멀리 날아갑니다.")),
    toggle("noclip", Player, Tx("노클립 (벽 통과 비행)"), Tx("W·S로 앞뒤, Space 위로, Ctrl 아래로, Shift 빠르게.")),
    toggle("freeze", Player, Tx("제자리 고정"), Tx("아무것도 나를 움직이지 못합니다.")),
    toggle("breath", Player, Tx("물속 무한 호흡"), Tx("물속에 얼마든지 있을 수 있습니다.")),
    toggle("explosive", Player, Tx("폭발탄"), Tx("쏜 곳이 폭발합니다.")),
    toggle("one_shot", Player, Tx("한 방에 쓰러뜨리기"), Tx("쏜 사람이 바로 쓰러집니다.")),
    choice("relationship", Player, &RELATIONSHIP, 0, Tx("관계"), Tx("제이슨과 루시아의 관계(1~4)를 고정하거나 스토리대로 둡니다.")),
    choice("criminal", Player, &CRIMINAL, 0, Tx("범죄자 성향"), Tx("제이슨과 루시아의 범죄자 성향을 고정하거나 스토리대로 둡니다.")),
    go("go_attributes", Player, Attributes, Tx("능력치"), Tx("루시아와 제이슨의 체력, 스태미나, 근접전, 집중 등급.")),
    go("go_money", Player, Money, Tx("돈"), Tx("돈 추가 (세이브를 먼저 백업하세요).")),
    // ---- Player > Attributes ----
    num("attr_lucia_health", Attributes, 0.0, 100.0, 5.0, 100.0, "", Tx("루시아: 체력"), Tx("등급 0~100. Enter를 누르면 보이는 값이 적용됩니다.")),
    num("attr_lucia_stamina", Attributes, 0.0, 100.0, 5.0, 100.0, "", Tx("루시아: 스태미나"), Tx("등급 0~100. Enter를 누르면 보이는 값이 적용됩니다.")),
    num("attr_lucia_melee", Attributes, 0.0, 100.0, 5.0, 100.0, "", Tx("루시아: 근접전"), Tx("등급 0~100. Enter를 누르면 보이는 값이 적용됩니다.")),
    num("attr_lucia_focus", Attributes, 0.0, 100.0, 5.0, 100.0, "", Tx("루시아: 집중"), Tx("등급 0~100. Enter를 누르면 보이는 값이 적용됩니다.")),
    num("attr_jason_health", Attributes, 0.0, 100.0, 5.0, 100.0, "", Tx("제이슨: 체력"), Tx("등급 0~100. Enter를 누르면 보이는 값이 적용됩니다.")),
    num("attr_jason_stamina", Attributes, 0.0, 100.0, 5.0, 100.0, "", Tx("제이슨: 스태미나"), Tx("등급 0~100. Enter를 누르면 보이는 값이 적용됩니다.")),
    num("attr_jason_melee", Attributes, 0.0, 100.0, 5.0, 100.0, "", Tx("제이슨: 근접전"), Tx("등급 0~100. Enter를 누르면 보이는 값이 적용됩니다.")),
    num("attr_jason_focus", Attributes, 0.0, 100.0, 5.0, 100.0, "", Tx("제이슨: 집중"), Tx("등급 0~100. Enter를 누르면 보이는 값이 적용됩니다.")),
    // ---- Player > Money ----
    choice("money_amount", Money, &MONEY, 0, Tx("금액"), Tx("아래 항목들이 더할 금액입니다.")),
    action("money_add", Money, Tx("돈 추가"), Tx("게임 자체 보상 방식으로 현금 한도 $20,000까지 더합니다. 스토리 모드에서만.")),
    action("money_set", Money, Tx("현금 $20,000 넘게 설정"), Tx("세이브를 꼭 먼저 백업하세요. 현금 값을 직접 씁니다 (최대 $2,000,000). 게임이 되돌릴 수 있고, 아직 인게임에서 확인되지 않았습니다.")),
    // ---- Weapons (the weapon list follows) ----
    choice("give_to", Weapons, &GIVE_TO, 0, Tx("받는 방법"), Tx("손에 바로: 무기가 인벤토리에 들어갑니다. 바닥에 떨굼: 발밑에 떨어져서 주우면 됩니다.")),
    action("weapons_kit", Weapons, Tx("무기 세트"), Tx("권총, 소총, 산탄총, 기관단총과 탄약.")),
    action("weapons_basic", Weapons, Tx("세트: 기본"), Tx("게임 자체의 기본 무기 세트.")),
    action("weapons_gunslinger", Weapons, Tx("세트: 건슬링어"), Tx("게임 자체의 건슬링어 무기 세트.")),
    action("weapons_heavy", Weapons, Tx("세트: 중화기"), Tx("게임 자체의 중화기 세트.")),
    action("weapons_stealth", Weapons, Tx("세트: 잠입"), Tx("게임 자체의 잠입 무기 세트.")),
    action("weapon_suppressed", Weapons, Tx("소음기 무기"), Tx("미션에서 게임이 주는 소음기 권총입니다. 치트 데이터가 있어야 합니다 (스까폭스 치트 설치 프로그램에 들어 있음).")),
    // ---- Character (the people follow) ----
    choice("lucia_as", Character, &LUCIA_AS, 0, Tx("루시아 → 맨디·비키"), Tx("루시아를 맨디나 비키 모델로 바꿉니다. 바꾼 뒤 세이브를 불러오거나 제이슨으로 바꿨다 돌아오면 적용됩니다. 세이브를 꼭 백업하세요 (비키는 버그가 있을 수 있음).")),
    action("ped_yourself", Character, Tx("원래 캐릭터로 (작동 불가)"), Tx("이 게임 버전에서는 캐릭터 변경이 작동하지 않습니다 (게임이 모델 변경을 거부함).")),
    // ---- Vehicle ----
    action("repair", Vehicle, Tx("수리·세차"), Tx("타고 있는 차량을 고치고 깨끗하게 합니다.")),
    action("flip", Vehicle, Tx("바로 세우기"), Tx("뒤집힌 차량을 같은 방향 그대로 바로 세웁니다.")),
    action("boost", Vehicle, Tx("부스트"), Tx("차량을 앞으로 세게 밀어 줍니다.")),
    toggle("vehicle_god", Vehicle, Tx("차량 무적"), Tx("타고 있는 차량이 부서지거나 타이어가 터지지 않습니다.")),
    toggle("engine_off", Vehicle, Tx("엔진 끄기"), Tx("엔진을 끄고 꺼진 채로 둡니다. 이걸 끄면 다시 시동이 걸립니다.")),
    toggle("power", Vehicle, Tx("출력 강화"), Tx("차량의 최고 속도와 힘을 높입니다.")),
    go("go_vehicle_more", Vehicle, VehicleMore, Tx("차량 추가 기능"), Tx("NOS, 저거너트, 문, 라이트, 타이어 등.")),
    go("go_cars", Vehicle, Cars, Tx("자동차·바이크 소환"), Tx("목록에서 고르면 앞에 나타납니다.")),
    go("go_boats", Vehicle, Boats, Tx("보트 소환"), Tx("가까운 물 위(40m 안)에 나타납니다. 땅에서는 안 됩니다.")),
    go("go_aircraft", Vehicle, Aircraft, Tx("비행기·헬리콥터 소환"), Tx("앞에 나타납니다.")),
    // ---- Vehicle > More ----
    action("veh_fix_tyres", VehicleMore, Tx("타이어 수리"), Tx("터진 타이어를 모두 고칩니다.")),
    toggle("veh_tyres", VehicleMore, Tx("방탄 타이어"), Tx("타이어가 터지지 않습니다.")),
    toggle("veh_autorepair", VehicleMore, Tx("자동 수리"), Tx("타고 있는 차량을 계속 고쳐 둡니다.")),
    toggle("veh_invisible", VehicleMore, Tx("투명 차량"), Tx("타고 있는 차량이 아무에게도 보이지 않습니다.")),
    toggle("veh_seatbelt", VehicleMore, Tx("안전벨트"), Tx("바이크에서 떨어지거나 앞유리 밖으로 튕겨 나가지 않습니다.")),
    action("veh_doors_open", VehicleMore, Tx("문 열기"), Tx("모든 문을 엽니다.")),
    action("veh_doors_shut", VehicleMore, Tx("문 닫기"), Tx("모든 문을 닫습니다.")),
    action("veh_lock", VehicleMore, Tx("잠그기"), Tx("차량을 잠급니다.")),
    action("veh_unlock", VehicleMore, Tx("잠금 해제"), Tx("차량 잠금을 풉니다.")),
    choice("veh_lights", VehicleMore, &LIGHTS, 0, Tx("라이트"), Tx("보통, 항상 켜짐, 꺼짐.")),
    action("veh_windows_down", VehicleMore, Tx("창문 내리기"), Tx("모든 창문을 내립니다.")),
    action("veh_windows_up", VehicleMore, Tx("창문 올리기"), Tx("모든 창문을 올립니다.")),
    action("veh_jump", VehicleMore, Tx("차량 점프"), Tx("차량을 위로 튀어 오르게 합니다.")),
    action("veh_stop", VehicleMore, Tx("즉시 정지"), Tx("차량을 그 자리에 바로 멈춥니다.")),
    num("veh_power", VehicleMore, 1.0, 50.0, 1.0, 1.0, "x", Tx("출력 배율"), Tx("차량 원래 출력의 몇 배인지 (1배가 순정).")),
    num("veh_speed_limit", VehicleMore, 0.0, 100.0, 5.0, 0.0, " m/s", Tx("최고 속도 제한"), Tx("차량 속도 상한. 0이면 제한 없음.")),
    num("veh_dirt", VehicleMore, 0.0, 15.0, 1.0, 0.0, "", Tx("더러움"), Tx("차량이 얼마나 더러운지 (0 깨끗, 15 아주 더러움).")),
    action("veh_enter_nearest", VehicleMore, Tx("가장 가까운 차 타기"), Tx("가장 가까운 차량(50m 안)의 운전석에 앉힙니다.")),
    action("veh_explode", VehicleMore, Tx("차량 폭파"), Tx("타고 있는 차량을 폭파합니다 (먼저 내리세요).")),
    toggle("nos", VehicleMore, Tx("NOS (왼쪽 Shift)"), Tx("켜 두면 차 안에서 왼쪽 Shift를 누르는 동안 가속합니다.")),
    num("nos_strength", VehicleMore, 1.0, 10.0, 1.0, 5.0, "", Tx("NOS 세기"), Tx("NOS가 미는 힘.")),
    toggle("juggernaut", VehicleMore, Tx("저거너트"), Tx("내 차량은 피해를 받지 않고, 부딪히는 차들을 밀어냅니다 (8m 안).")),
    num("juggernaut_strength", VehicleMore, 1.0, 10.0, 1.0, 5.0, "", Tx("저거너트 세기"), Tx("다른 차를 얼마나 세게 밀어낼지.")),
    toggle("nitrous", VehicleMore, Tx("게임 자체 니트로"), Tx("게임의 니트로 부품을 차량에 달고 늘 가득 채웁니다. 아직 인게임에서 확인되지 않았습니다.")),
    // ---- Teleport ----
    action("waypoint", Teleport, Tx("지도 표시 지점으로"), Tx("지도에 찍은 지점으로 나(또는 차량)를 옮깁니다.")),
    action("save_pos1", Teleport, Tx("위치 1 저장"), Tx("지금 위치를 기억합니다.")),
    action("load_pos1", Teleport, Tx("위치 1로 이동"), Tx("저장한 위치로 돌아갑니다.")),
    action("save_pos2", Teleport, Tx("위치 2 저장"), Tx("지금 위치를 기억합니다.")),
    action("load_pos2", Teleport, Tx("위치 2로 이동"), Tx("저장한 위치로 돌아갑니다.")),
    action("save_pos3", Teleport, Tx("위치 3 저장"), Tx("지금 위치를 기억합니다.")),
    action("load_pos3", Teleport, Tx("위치 3으로 이동"), Tx("저장한 위치로 돌아갑니다.")),
    action("forward", Teleport, Tx("앞으로 10m"), Tx("나(또는 차량)를 10m 앞으로 옮깁니다.")),
    action("forward50", Teleport, Tx("앞으로 50m"), Tx("앞으로 크게 이동합니다 (타고 있으면 차량도 함께).")),
    action("up10", Teleport, Tx("위로 10m"), Tx("바로 위로.")),
    action("down10", Teleport, Tx("아래로 10m"), Tx("바로 아래로.")),
    action("tp_nearest_vehicle", Teleport, Tx("가장 가까운 차량으로"), Tx("가장 가까운 차량(50m 안)의 운전석에 앉힙니다.")),
    action("go_other", Teleport, Tx("다른 주인공에게 가기"), Tx("지금 조작하지 않는 쪽(제이슨 또는 루시아) 옆으로 갑니다.")),
    action("bring_other", Teleport, Tx("다른 주인공 데려오기"), Tx("다른 주인공이 내 옆으로 옵니다.")),
    // ---- World ----
    action("morning", World, Tx("아침 (8:00)"), Tx("게임 시간을 아침 8시로 맞춥니다.")),
    action("noon", World, Tx("정오"), Tx("게임 시간을 정오로 맞춥니다.")),
    action("evening", World, Tx("저녁 (19:00)"), Tx("게임 시간을 저녁 7시로 맞춥니다.")),
    action("night", World, Tx("자정"), Tx("게임 시간을 자정으로 맞춥니다.")),
    action("sunrise", World, Tx("해돋이 (6:00)"), Tx("게임 시간을 새벽 6시로 맞춥니다.")),
    toggle("freeze_time", World, Tx("시간 멈춤"), Tx("게임 시간이 흐르지 않습니다.")),
    go("go_weather", World, Weather, Tx("날씨"), Tx("날씨를 고릅니다.")),
    go("go_time", World, Time, Tx("시간대"), Tx("원하는 시각, 한 시간 앞뒤로, PC 시계에 맞추기.")),
    toggle("slow", World, Tx("슬로모션"), Tx("게임 전체가 느려집니다.")),
    action("clear_area", World, Tx("주변 정리"), Tx("주변의 차량과 사람을 없앱니다.")),
    action("skip_cutscene", World, Tx("컷신 건너뛰기"), Tx("지금 나오는 컷신을 건너뜁니다.")),
    action("companion", World, Tx("동료 소환"), Tx("앞에 사람이 나를 보고 나타납니다.")),
    action("prop", World, Tx("소품 소환"), Tx("앞 바닥에 소품이 나타납니다.")),
    action("look", World, Tx("앞에 있는 건 뭐지?"), Tx("바로 앞에 무엇이 얼마나 떨어져 있는지 알려 줍니다.")),
    num("traffic", World, 0.0, 2.0, 0.25, 1.0, "x", Tx("교통량"), Tx("차량 수 (1배가 게임 기본).")),
    num("peds", World, 0.0, 2.0, 0.25, 1.0, "x", Tx("보행자 수"), Tx("거리의 사람 수 (1배가 게임 기본).")),
    toggle("empty_streets", World, Tx("텅 빈 거리"), Tx("켜 두는 동안 차도 사람도 없습니다.")),
    toggle("no_cops", World, Tx("순찰 경찰 없음"), Tx("순찰 경찰차가 다니지 않습니다.")),
    toggle("no_trains", World, Tx("기차 없음"), Tx("기차가 다니지 않습니다.")),
    toggle("no_boats", World, Tx("보트 없음"), Tx("보트가 다니지 않습니다.")),
    toggle("peds_flee", World, Tx("모두 도망"), Tx("모든 사람이 나를 피해 도망칩니다.")),
    choice("gravity", World, &GRAVITY, 0, Tx("중력"), Tx("모든 것의 중력을 약하게 합니다.")),
    num("rain", World, 0.0, 1.0, 0.25, 0.0, "", Tx("비"), Tx("비가 얼마나 세게 오는지.")),
    num("wind", World, 0.0, 12.0, 1.0, 0.0, " m/s", Tx("바람"), Tx("바람 세기.")),
    action("clear_effects", World, Tx("화면 효과 지우기"), Tx("화면 필터를 없앱니다.")),
    action("stop_shake", World, Tx("카메라 흔들림 끄기"), Tx("카메라를 안정시킵니다.")),
    action("next_radio", World, Tx("라디오 다음 곡"), Tx("지금 노래를 건너뜁니다.")),
    go("go_info", World, Info, Tx("정보"), Tx("위치, 속도, 체력, 수배 단계, 초당 프레임.")),
    // ---- World > Weather ----
    choice("weather", Weather, &WEATHER, 0, Tx("날씨"), Tx("날씨를 고릅니다. '자연'을 고를 때까지 유지됩니다.")),
    action("weather_natural", Weather, Tx("자연"), Tx("날씨가 다시 원래 흐름대로 바뀝니다.")),
    toggle("weather_freeze", Weather, Tx("날씨 고정"), Tx("날씨가 바뀌지 않습니다.")),
    // ---- World > Time ----
    num("hour", Time, 0.0, 23.0, 1.0, 12.0, ":00", Tx("시각"), Tx("하루 중 시각을 맞춥니다. 로딩 화면에서는 안 됩니다.")),
    action("hour_fwd", Time, Tx("한 시간 뒤로"), Tx("한 시간 앞당깁니다.")),
    action("hour_back", Time, Tx("한 시간 전으로"), Tx("한 시간 되돌립니다.")),
    toggle("clock_sync", Time, Tx("PC 시계에 맞추기"), Tx("게임 시간이 PC 시계를 따라갑니다.")),
    // ---- World > Info ----
    action("info_position", Info, Tx("위치"), Tx("지금 위치 (아래 줄에 표시).")),
    action("info_speed", Info, Tx("속도"), Tx("나(또는 차량)의 속도.")),
    action("info_health", Info, Tx("체력"), Tx("현재 체력 / 최대 체력.")),
    action("info_wanted", Info, Tx("수배 단계"), Tx("현재 수배 별 / 최대.")),
    action("info_fps", Info, Tx("초당 프레임"), Tx("게임이 1초에 몇 번 갱신되는지.")),
];

/// The place of row `id` in [`ROWS`].
pub fn index(id: &str) -> Option<usize> {
    ROWS.iter().position(|r| r.id == id)
}

// ------------------------------------------------------------------------------ the lists ----

/// What a vehicle of the list is (its page).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Class {
    Car,
    Boat,
    Air,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Vehicle {
    pub class: Class,
    /// The model's name, which the spawn takes.
    pub model: String,
    /// The name the game shows.
    pub name: String,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Weapon {
    /// The item's hash.
    pub hash: u32,
    pub group: String,
    pub name: String,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Ped {
    /// The model's hash.
    pub hash: u64,
    pub name: String,
}

/// One of the game's loadouts that carries a suppressed weapon.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Loadout {
    /// The loadout's hash (joaat of its name).
    pub hash: u32,
    pub name: String,
}

#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct Lists {
    pub vehicles: Vec<Vehicle>,
    pub weapons: Vec<Weapon>,
    pub loadouts: Vec<Loadout>,
    pub peds: Vec<Ped>,
}

const LISTS_FILE: &str = "trainer-lists.txt";

/// `car|boat|air <tab> model <tab> name`, `weapon <tab> hash <tab> group <tab> name`,
/// `loadout <tab> hash <tab> name`, `ped <tab> hash <tab> name` lines; `#` lines and anything else
/// are skipped.
fn parse_lists(text: &str) -> Lists {
    let mut out = Lists::default();
    for line in text.lines() {
        let f: Vec<&str> = line.split('\t').map(str::trim).collect();
        match f.as_slice() {
            [kind @ ("car" | "boat" | "air"), model, name] if !model.is_empty() => out.vehicles.push(Vehicle {
                class: match *kind {
                    "boat" => Class::Boat,
                    "air" => Class::Air,
                    _ => Class::Car,
                },
                model: model.to_ascii_lowercase(),
                name: (*name).to_owned(),
            }),
            ["weapon", hash, group, name] => {
                if let Ok(hash) = u32::from_str_radix(hash.trim_start_matches("0x"), 16) {
                    out.weapons.push(Weapon { hash, group: (*group).to_owned(), name: (*name).to_owned() });
                }
            }
            ["loadout", hash, name] => {
                if let Ok(hash) = u32::from_str_radix(hash.trim_start_matches("0x"), 16) {
                    out.loadouts.push(Loadout { hash, name: (*name).to_owned() });
                }
            }
            // (MixFox: the cutscene-only characters, `cs_...`, are left out: the game keeps the
            // player's model for them.)
            ["ped", _, name] if name.contains("(cs_") => {}
            ["ped", hash, name] => {
                if let Ok(hash) = u64::from_str_radix(hash.trim_start_matches("0x"), 16) {
                    out.peds.push(Ped { hash, name: (*name).to_owned() });
                }
            }
            _ => {}
        }
    }
    out
}

fn home() -> Option<PathBuf> {
    if let Some(h) = std::env::var_os("LARP_HOME").filter(|v| !v.is_empty()) {
        return Some(PathBuf::from(h));
    }
    if let Ok(exe) = std::env::current_exe()
        && let Some(root) = exe.parent().and_then(|p| p.parent())
        && root.join(LISTS_FILE).is_file()
    {
        return Some(root.to_path_buf());
    }
    std::env::var_os("LOCALAPPDATA").filter(|v| !v.is_empty()).map(|l| PathBuf::from(l).join("larp"))
}

/// The vehicles, weapons and characters of this PC's `trainer-lists.txt` (empty without one, and
/// looked for again at the next call).
pub fn lists() -> &'static Lists {
    static LISTS: OnceLock<Lists> = OnceLock::new();
    static EMPTY: Lists = Lists { vehicles: Vec::new(), weapons: Vec::new(), loadouts: Vec::new(), peds: Vec::new() };
    if let Some(l) = LISTS.get() {
        return l;
    }
    let Some(path) = home().map(|h| h.join(LISTS_FILE)) else { return &EMPTY };
    let Ok(text) = std::fs::read_to_string(&path) else { return &EMPTY };
    LISTS.get_or_init(|| {
        let lists = parse_lists(&text);
        tracing::info!(path = %path.display(), vehicles = lists.vehicles.len(), weapons = lists.weapons.len(), characters = lists.peds.len(), "cheats: lists read");
        lists
    })
}

// ------------------------------------------------------------------------- what is shown ----

/// A line of a page: a row, or one of the lists' entries (by its place in [`lists`]).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Entry {
    Row(usize),
    Vehicle(usize),
    Weapon(usize),
    Ped(usize),
    /// The page lists what `trainer-lists.txt` holds, and this PC has none.
    NoList,
    /// The search of a page with a list: what is typed keeps the list to the names holding it.
    Search,
    /// Nothing of the list holds what is typed.
    NoMatch,
    /// MixFox: "즐겨찾기만 보기" on the vehicles' pages (Tab on a vehicle marks it).
    Favourites,
}

/// The lines of `page`: its rows, then its list. The first page holds only "Turn cheats on"
/// until cheats are on, and everything else once they are.
pub fn entries(page: Page) -> Vec<Entry> {
    let on = enabled();
    let mut out: Vec<Entry> = ROWS
        .iter()
        .enumerate()
        .filter(|(_, r)| r.page == page && (page != Main || (r.id == "enable") != on))
        .map(|(i, _)| Entry::Row(i))
        .collect();
    let l = lists();
    let listed = matches!(page, Weapons | Character | Cars | Boats | Aircraft);
    let typed = search();
    let holds = |name: &str, model: &str| typed.is_empty() || folded(name).contains(&typed) || folded(model).contains(&typed);
    let before = out.len();
    match page {
        Weapons => out.extend(l.weapons.iter().enumerate().filter(|(_, w)| holds(&w.name, &w.group)).map(|(i, _)| Entry::Weapon(i))),
        Character => out.extend(l.peds.iter().enumerate().filter(|(_, p)| holds(&p.name, "")).map(|(i, _)| Entry::Ped(i))),
        Cars | Boats | Aircraft => {
            let class = match page {
                Cars => Class::Car,
                Boats => Class::Boat,
                _ => Class::Air,
            };
            let only = favourites_only();
            out.extend(
                l.vehicles
                    .iter()
                    .enumerate()
                    .filter(|(_, v)| v.class == class && holds(&v.name, &v.model) && (!only || is_favourite(&v.model)))
                    .map(|(i, _)| Entry::Vehicle(i)),
            );
        }
        _ => {}
    }
    let has_list = match page {
        Weapons => !l.weapons.is_empty(),
        Character => !l.peds.is_empty(),
        Cars | Boats | Aircraft => !l.vehicles.is_empty(),
        _ => false,
    };
    if listed && !has_list {
        out.push(Entry::NoList);
    } else if listed {
        if out.len() == before {
            out.push(Entry::NoMatch);
        }
        // The search first: the line a page with a list opens on; on the vehicles' pages the
        // favourites' switch under it.
        if matches!(page, Cars | Boats | Aircraft) {
            out.insert(0, Entry::Favourites);
        }
        out.insert(0, Entry::Search);
    }
    out
}

// ------------------------------------------------------------------- favourites (MixFox) ----

const FAVOURITES_FILE: &str = "cheat-favorites.txt";
static FAVOURITES: Mutex<Option<std::collections::BTreeSet<String>>> = Mutex::new(None);
static FAVOURITES_ONLY: AtomicBool = AtomicBool::new(false);

fn favourites() -> std::sync::MutexGuard<'static, Option<std::collections::BTreeSet<String>>> {
    let mut f = lock(&FAVOURITES);
    if f.is_none() {
        let read = home().and_then(|h| std::fs::read_to_string(h.join(FAVOURITES_FILE)).ok()).unwrap_or_default();
        *f = Some(read.lines().map(str::trim).filter(|l| !l.is_empty() && !l.starts_with('#')).map(str::to_ascii_lowercase).collect());
    }
    f
}

/// Whether vehicle model `model` is a favourite.
pub fn is_favourite(model: &str) -> bool {
    favourites().as_ref().is_some_and(|f| f.contains(&model.to_ascii_lowercase()))
}

/// Tab on a line: a vehicle put into the favourites or taken out (and the file written).
/// Whether the line was a vehicle.
pub fn toggle_favourite(e: Entry) -> bool {
    let Entry::Vehicle(i) = e else { return false };
    let Some(v) = lists().vehicles.get(i) else { return false };
    let model = v.model.to_ascii_lowercase();
    let mut f = favourites();
    let set = f.get_or_insert_with(Default::default);
    if !set.remove(&model) {
        set.insert(model);
    }
    if let Some(h) = home() {
        let mut text = String::from("# MixFox: the F4 cheats' favourite vehicles, one model a line.\n");
        for m in set.iter() {
            text.push_str(m);
            text.push('\n');
        }
        let _ = std::fs::create_dir_all(&h);
        let _ = std::fs::write(h.join(FAVOURITES_FILE), text);
    }
    true
}

/// Whether the vehicles' pages show only the favourites.
pub fn favourites_only() -> bool {
    FAVOURITES_ONLY.load(Ordering::Relaxed)
}

pub fn set_favourites_only(on: bool) {
    FAVOURITES_ONLY.store(on, Ordering::Relaxed);
}

/// `text` as the search compares it: lower case, without accents.
fn folded(text: &str) -> String {
    text.chars()
        .flat_map(char::to_lowercase)
        .map(|c| match c {
            'á' | 'à' | 'â' | 'ã' | 'ä' => 'a',
            'é' | 'è' | 'ê' | 'ë' => 'e',
            'í' | 'ì' | 'î' | 'ï' => 'i',
            'ó' | 'ò' | 'ô' | 'õ' | 'ö' => 'o',
            'ú' | 'ù' | 'û' | 'ü' => 'u',
            'ç' => 'c',
            'ñ' => 'n',
            c => c,
        })
        .collect()
}

/// What is typed in the search of the page shown (folded), and the letter a pad adds next.
static SEARCH: Mutex<(String, usize)> = Mutex::new((String::new(), 0));
/// The letters a pad picks from, with ◄ ►, for the search.
pub const LETTERS: &[char] = &['a', 'b', 'c', 'd', 'e', 'f', 'g', 'h', 'i', 'j', 'k', 'l', 'm', 'n', 'o', 'p', 'q', 'r', 's', 't', 'u', 'v', 'w', 'x', 'y', 'z', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ', '-'];
/// The most a search holds.
const SEARCH_MOST: usize = 24;

/// What is typed in the search of the page shown.
pub fn search() -> String {
    lock(&SEARCH).0.clone()
}

/// `c` typed into the search (a letter, a digit, a space or a dash; anything else is not).
pub fn search_type(c: char) -> bool {
    let c = folded(&c.to_string()).chars().next().unwrap_or(c);
    let mut s = lock(&SEARCH);
    if !LETTERS.contains(&c) || s.0.chars().count() >= SEARCH_MOST || (c == ' ' && s.0.is_empty()) {
        return false;
    }
    s.0.push(c);
    true
}

/// The pad's letter added to the search.
pub fn search_type_picked() -> bool {
    let at = lock(&SEARCH).1;
    search_type(LETTERS[at % LETTERS.len()])
}

/// The search's last letter taken away (`false`: it was empty).
pub fn search_back() -> bool {
    lock(&SEARCH).0.pop().is_some()
}

/// The search emptied (`false`: it was).
pub fn search_clear() -> bool {
    let mut s = lock(&SEARCH);
    let had = !s.0.is_empty();
    s.0.clear();
    had
}

/// The pad's letter moved by `step`.
pub fn search_pick(step: isize) {
    let mut s = lock(&SEARCH);
    s.1 = (s.1 as isize + step).rem_euclid(LETTERS.len() as isize) as usize;
}

/// The pad's letter.
pub fn search_picked() -> char {
    LETTERS[lock(&SEARCH).1 % LETTERS.len()]
}

/// Whether an entry is one of a long list's (Left and Right turn its page instead of changing it).
pub fn in_list(e: Entry) -> bool {
    matches!(e, Entry::Vehicle(_) | Entry::Weapon(_) | Entry::Ped(_))
}

/// The page shown, and the pages under it with the line picked on each.
static NAV: Mutex<(Page, Vec<(Page, usize)>)> = Mutex::new((Page::Main, Vec::new()));

/// The page the tab shows.
pub fn page() -> Page {
    lock(&NAV).0
}

/// The pages from the first to the one shown.
pub fn path() -> Vec<Page> {
    let nav = lock(&NAV);
    nav.1.iter().map(|(p, _)| *p).chain(std::iter::once(nav.0)).collect()
}

/// Opens `to` from the page shown, where line `at` was picked.
pub fn open(to: Page, at: usize) {
    search_clear();
    let mut nav = lock(&NAV);
    let from = nav.0;
    nav.1.push((from, at));
    nav.0 = to;
}

/// Back one page: the line to pick there, or `None` on the first page.
pub fn back() -> Option<usize> {
    search_clear();
    let mut nav = lock(&NAV);
    let (to, at) = nav.1.pop()?;
    nav.0 = to;
    Some(at)
}

/// Back to the first page.
pub fn home_page() {
    search_clear();
    *lock(&NAV) = (Page::Main, Vec::new());
}

// ------------------------------------------------------------------------ values and asks ----

const COUNT: usize = ROWS.len();
static VALUE: [AtomicU32; COUNT] = [const { AtomicU32::new(0) }; COUNT];
static SET: [AtomicBool; COUNT] = [const { AtomicBool::new(false) }; COUNT];
static ENABLED: AtomicBool = AtomicBool::new(false);

/// What the runner is asked to do once.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Ask {
    /// An action done, or a number or choice given (by its row).
    Row(usize),
    Vehicle(usize),
    Weapon(usize),
    Ped(usize),
}

static ASKED: Mutex<VecDeque<Ask>> = Mutex::new(VecDeque::new());
/// Anything for the runner to do: cheats on, and something switched or asked for (a cheap look).
static BUSY: AtomicBool = AtomicBool::new(false);

fn lock<T>(m: &Mutex<T>) -> std::sync::MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}

fn default_of(row: &Row) -> f32 {
    match row.kind {
        Kind::Number { default, .. } => default,
        Kind::Choice { default, .. } => default as f32,
        _ => 0.0,
    }
}

/// Row `i`'s value: 1 or 0 for a toggle, the number, or the choice's place.
pub fn value(i: usize) -> f32 {
    from_start();
    match ROWS.get(i) {
        Some(_) if SET[i].load(Ordering::Relaxed) => f32::from_bits(VALUE[i].load(Ordering::Relaxed)),
        Some(row) => default_of(row),
        None => 0.0,
    }
}

fn store(i: usize, v: f32) {
    VALUE[i].store(v.to_bits(), Ordering::Relaxed);
    SET[i].store(true, Ordering::Relaxed);
}

/// Whether toggle `id` is on (and cheats are).
pub fn on(id: &str) -> bool {
    enabled() && index(id).is_some_and(|i| value(i) != 0.0)
}

/// The value of number or choice `id`.
pub fn number(id: &str) -> f32 {
    index(id).map_or(0.0, value)
}

/// Whether the cheats may be used at all (F1 and the launcher's "F4 치트": `LARP_CHEATS_ON=0` turns
/// them off; read at each look, as F1 changes it while the game runs).
pub fn allowed() -> bool {
    std::env::var_os("LARP_CHEATS_ON").is_none_or(|v| v != "0")
}

/// Whether the tab's cheats are on in this run (and allowed now).
pub fn enabled() -> bool {
    from_start();
    ENABLED.load(Ordering::Relaxed) && allowed()
}

/// "치트 켜기": the cheats work from now on, for the rest of the run.
pub fn enable() {
    if !ENABLED.swap(true, Ordering::Relaxed) {
        used();
        BUSY.store(true, Ordering::Relaxed);
        tracing::info!("cheats turned on in the menu");
    }
}

/// Enter (`step` 1), Right (1) or Left (-1) on row `i`: a toggle switched, an action asked for, a
/// number or choice moved (and given). Whether something changed. Pages are opened by the menu.
pub fn press(i: usize, step: isize, enter: bool) -> bool {
    from_start();
    let Some(row) = ROWS.get(i) else { return false };
    if row.id == "enable" {
        if step > 0 {
            enable();
        }
        return step > 0;
    }
    if !enabled() {
        return false;
    }
    match row.kind {
        Kind::Toggle => {
            let now = value(i) == 0.0;
            store(i, if now { 1.0 } else { 0.0 });
            tracing::info!(cheat = row.id, on = now, "cheat switched");
        }
        Kind::Action if step > 0 => {
            lock(&ASKED).push_back(Ask::Row(i));
            tracing::info!(cheat = row.id, "cheat asked for");
        }
        Kind::Number { min, max, step: by, .. } => {
            let was = value(i);
            let v = if enter { was } else { (was + by * step as f32).clamp(min, max) };
            store(i, v);
            lock(&ASKED).push_back(Ask::Row(i));
            tracing::info!(cheat = row.id, value = v, "cheat number given");
        }
        Kind::Choice { labels, .. } => {
            let n = labels.len().max(1) as isize;
            let v = (value(i) as isize + if step == 0 { 1 } else { step }).rem_euclid(n);
            store(i, v as f32);
            lock(&ASKED).push_back(Ask::Row(i));
            tracing::info!(cheat = row.id, choice = v, "cheat choice given");
        }
        _ => return false,
    }
    BUSY.store(true, Ordering::Relaxed);
    true
}

/// Enter on an entry of a list: that vehicle spawned, weapon given, character played.
pub fn press_entry(e: Entry) -> bool {
    if !enabled() {
        return false;
    }
    let ask = match e {
        Entry::Row(i) => return press(i, 1, true),
        Entry::Vehicle(i) => Ask::Vehicle(i),
        Entry::Weapon(i) => Ask::Weapon(i),
        Entry::Ped(i) => {
            note(Some(Subject::Ped(i)), Note::NotHere);
            return false;
        }
        Entry::NoList => {
            note(None, Note::NoList);
            return false;
        }
        Entry::Search => return search_type_picked(),
        Entry::NoMatch => return false,
        Entry::Favourites => {
            set_favourites_only(!favourites_only());
            return true;
        }
    };
    tracing::info!(?ask, "cheat asked for");
    lock(&ASKED).push_back(ask);
    BUSY.store(true, Ordering::Relaxed);
    true
}

/// Whether the runner has anything to do (cheats on and something switched or asked for).
pub fn busy() -> bool {
    from_start();
    BUSY.load(Ordering::Relaxed) && ENABLED.load(Ordering::Relaxed) && allowed()
}

/// What was asked for since the last call.
pub fn take_asked() -> Vec<Ask> {
    lock(&ASKED).drain(..).collect()
}

/// `LARP_CHEATS=god,ammo,...`: the toggles the launcher turns on at the start (cheats are on
/// then).
fn from_start() {
    static ONCE: std::sync::Once = std::sync::Once::new();
    ONCE.call_once(|| {
        let asked = std::env::var("LARP_CHEATS").unwrap_or_default();
        for id in asked.split([',', ' ', ';']).map(str::trim).filter(|s| !s.is_empty()) {
            // MixFox: `row=value` sets a choice or number row (`lucia_as=1`).
            if let Some((id, v)) = id.split_once('=') {
                let row = ROWS.iter().position(|r| r.id.eq_ignore_ascii_case(id.trim()) && matches!(r.kind, Kind::Choice { .. } | Kind::Number { .. }));
                match (row, v.trim().parse::<f32>()) {
                    (Some(i), Ok(v)) => {
                        store(i, v);
                        ENABLED.store(true, Ordering::Relaxed);
                        used();
                        BUSY.store(true, Ordering::Relaxed);
                        tracing::info!(cheat = ROWS[i].id, value = v, "cheat set from the start (LARP_CHEATS)");
                    }
                    _ => tracing::warn!(id, "LARP_CHEATS: no such choice or number, or not a number"),
                }
                continue;
            }
            match ROWS.iter().position(|r| r.id.eq_ignore_ascii_case(id) && r.kind == Kind::Toggle) {
                Some(i) => {
                    store(i, 1.0);
                    ENABLED.store(true, Ordering::Relaxed);
                    used();
                    BUSY.store(true, Ordering::Relaxed);
                    tracing::info!(cheat = ROWS[i].id, "cheat on from the start (LARP_CHEATS)");
                }
                None => tracing::warn!(id, "LARP_CHEATS: no such toggle"),
            }
        }
        #[cfg(feature = "diagnostics")]
        {
            let script = std::env::var("LARP_CHEATS_AT").unwrap_or_default();
            let mut at = lock(&SCRIPT);
            for entry in script.split([',', ';']).map(str::trim).filter(|s| !s.is_empty()) {
                let parsed = entry.split_once(':').and_then(|(secs, id)| Some((secs.trim().parse::<f32>().ok()?, index(id.trim())?)));
                match parsed {
                    Some(p) => at.push(p),
                    None => tracing::warn!(entry, "LARP_CHEATS_AT: not <seconds>:<cheat>"),
                }
            }
            if !at.is_empty() {
                ENABLED.store(true, Ordering::Relaxed);
                used();
                BUSY.store(true, Ordering::Relaxed);
                tracing::info!(script = ?*at, "cheats scripted (LARP_CHEATS_AT)");
            }
        }
    });
}

/// Diagnostics builds: `LARP_CHEATS_AT=40:night,60:heal` presses those rows that many seconds
/// after the game first has a player (an unattended test of the Cheats tab).
#[cfg(feature = "diagnostics")]
static SCRIPT: Mutex<Vec<(f32, usize)>> = Mutex::new(Vec::new());

/// Whether presses are scripted and some are still to come (diagnostics builds only).
pub fn scripted() -> bool {
    from_start();
    #[cfg(feature = "diagnostics")]
    return !lock(&SCRIPT).is_empty();
    #[cfg(not(feature = "diagnostics"))]
    false
}

/// The scripted presses due `secs` after the player first appeared: toggles are switched, the
/// rest asked for (taken with [`take_asked`]).
pub fn scripted_due(secs: f32) {
    #[cfg(feature = "diagnostics")]
    {
        let due: Vec<usize> = {
            let mut at = lock(&SCRIPT);
            let (due, rest): (Vec<_>, Vec<_>) = at.drain(..).partition(|(t, _)| *t <= secs);
            *at = rest;
            due.into_iter().map(|(_, c)| c).collect()
        };
        for i in due {
            tracing::info!(cheat = ROWS[i].id, secs, "cheat pressed by the script");
            press(i, 1, true);
        }
    }
    #[cfg(not(feature = "diagnostics"))]
    let _ = secs;
}

// ------------------------------------------------------------------------------- notes ----

/// What a note is about.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Subject {
    Row(usize),
    Vehicle(usize),
    Weapon(usize),
    Ped(usize),
}

impl From<Ask> for Subject {
    fn from(a: Ask) -> Subject {
        match a {
            Ask::Row(i) => Subject::Row(i),
            Ask::Vehicle(i) => Subject::Vehicle(i),
            Ask::Weapon(i) => Subject::Weapon(i),
            Ask::Ped(i) => Subject::Ped(i),
        }
    }
}

/// What came of a cheat (the menu says it in the player's language).
#[derive(Clone, Debug, PartialEq)]
pub enum Note {
    /// Done (an action) or switched (a toggle), on the title's side.
    Done,
    /// The title's code is being looked at (the first time, a second or so).
    Preparing,
    /// The game has no player now (a loading screen, a menu): asked again when it has.
    NoPlayer,
    /// It needs a vehicle and the player is in none.
    NoVehicle,
    /// It needs the player on foot.
    OnFoot,
    /// This build of the game has not what it calls.
    NotHere,
    /// This PC has no `trainer-lists.txt`.
    NoList,
    /// Started, finished over the next moments (a model loading, the ground under a teleport).
    Working,
    NoWaypoint,
    NothingSaved,
    NoOther,
    /// The game said no, or it did not take (why, as the log has it).
    Failed(String),
    Position([f32; 3]),
    /// Metres a second.
    Speed(f32),
    Health(i32, i32),
    Wanted(i32, i32),
    Fps(f32),
    /// What is ahead: nothing, the world, or an entity of that model; and how far.
    Look(Option<Option<u64>>, f32),
}

static NOTE: Mutex<Option<(Option<Subject>, Note, Instant)>> = Mutex::new(None);

/// What came of `what` (`None`: of all of them), for the menu's line.
pub fn note(what: Option<Subject>, n: Note) {
    tracing::info!(what = ?what, note = ?n, "cheats");
    *lock(&NOTE) = Some((what, n, Instant::now()));
}

/// The last note, while it is fresh (8 s).
pub fn last_note() -> Option<(Option<Subject>, Note)> {
    lock(&NOTE).as_ref().filter(|(_, _, at)| at.elapsed().as_secs() < 8).map(|(c, n, _)| (*c, n.clone()))
}

pub const ON_TEXT: Tx = Tx("켜짐");
pub const OFF_TEXT: Tx = Tx("꺼짐");
pub const DO_TEXT: Tx = Tx("실행");
pub const OPEN_TEXT: Tx = Tx("열기");
pub const WARNING: Tx = Tx("먼저 첫 페이지의 '치트 켜기'를 두 번 누르세요.");
/// Said after the first press on "Turn cheats on".
pub const CONFIRM: Tx = Tx("한 번 더 누르면 치트가 켜집니다. 세이브를 백업해 두셨나요?");
pub const NO_LIST: Tx = Tx("이 PC에 치트 데이터가 없습니다. 스까폭스 치트 설치 프로그램을 다시 실행하세요.");

/// The name of what a note is about.
pub fn subject_name(s: Subject, lang: usize) -> String {
    let l = lists();
    match s {
        Subject::Row(i) => ROWS.get(i).map_or_else(String::new, |r| r.name.get(lang).to_owned()),
        Subject::Vehicle(i) => l.vehicles.get(i).map_or_else(String::new, |v| v.name.clone()),
        Subject::Weapon(i) => l.weapons.get(i).map_or_else(String::new, |w| w.name.clone()),
        Subject::Ped(i) => l.peds.get(i).map_or_else(String::new, |p| p.name.clone()),
    }
}

/// The last note as the menu's line, in language `lang`.
pub fn note_line(lang: usize) -> Option<String> {
    let (what, n) = last_note()?;
    let name = what.map(|s| subject_name(s, lang)).unwrap_or_default();
    let t = |t: Tx| t.get(lang).replace("{name}", &name);
    Some(match n {
        Note::Done => t(Tx("완료: {name}.")),
        Note::Preparing => t(Tx("치트 준비 중 (처음 한 번만, 1초쯤)...")),
        Note::NoPlayer => t(Tx("지금은 캐릭터가 없습니다 (로딩 화면이나 메뉴). 캐릭터가 생기면 다시 시도합니다.")),
        Note::NoVehicle => t(Tx("{name}: 먼저 차량에 타세요.")),
        Note::OnFoot => t(Tx("{name}: 먼저 차량에서 내리세요.")),
        Note::NotHere => t(Tx("{name}: 이 게임 버전에서는 안 됩니다.")),
        Note::NoList => NO_LIST.get(lang).to_owned(),
        Note::Working => t(Tx("{name}: 불러오는 중...")),
        Note::NoWaypoint => t(Tx("먼저 지도에 지점을 찍으세요.")),
        Note::NothingSaved => t(Tx("아직 저장한 위치가 없습니다.")),
        Note::NoOther => t(Tx("지금은 다른 주인공이 근처에 없습니다.")),
        Note::Failed(why) => format!("{} ({why})", t(Tx("{name}: 실패했습니다"))),
        Note::Position(p) => format!("X {:.1}   Y {:.1}   Z {:.1}", p[0], p[1], p[2]),
        Note::Speed(s) => format!("{:.0} km/h ({s:.1} m/s)", s * 3.6),
        Note::Health(hp, most) => format!("{} {hp} / {most}", Tx("체력").get(lang)),
        Note::Wanted(w, most) => format!("{} {w} / {most}", Tx("별").get(lang)),
        Note::Fps(f) => format!("{f:.0} {}", Tx("회/초 갱신").get(lang)),
        Note::Look(None, _) => Tx("앞에 아무것도 없습니다.").get(lang).to_owned(),
        Note::Look(Some(None), d) => format!("{} {d:.1} m", Tx("땅이나 건물, 거리").get(lang)),
        Note::Look(Some(Some(model)), d) => {
            let who = lists().peds.iter().find(|p| p.hash == model).map_or_else(|| format!("{model:#x}"), |p| p.name.clone());
            format!("{} {who}, {d:.1} m", Tx("앞에 있는 것:").get(lang))
        }
    })
}

/// What an entry says about itself, in language `lang`.
pub fn about(e: Entry, lang: usize) -> String {
    let l = lists();
    match e {
        Entry::Row(i) => ROWS.get(i).map_or_else(String::new, |r| r.about.get(lang).to_owned()),
        Entry::Vehicle(i) => {
            let Some(v) = l.vehicles.get(i) else { return String::new() };
            let t = match v.class {
                Class::Boat => Tx("{name}({model})을(를) 가까운 물 위(40m 안)에 소환합니다. ◄ ►로 페이지를 넘깁니다."),
                _ => Tx("{name}({model})을(를) 앞에 소환합니다. ◄ ►로 페이지를 넘깁니다."),
            };
            t.get(lang).replace("{name}", &v.name).replace("{model}", &v.model)
        }
        Entry::Weapon(i) => {
            let Some(w) = l.weapons.get(i) else { return String::new() };
            Tx("{group}: {name}, 탄약 포함. ◄ ►로 페이지를 넘깁니다.").get(lang).replace("{group}", &w.group).replace("{name}", &w.name)
        }
        Entry::Ped(i) => {
            let Some(p) = l.peds.get(i) else { return String::new() };
            Tx("작동 불가: 이 게임 버전에서는 캐릭터 변경이 작동하지 않습니다 (게임이 모델 변경을 거부함). ◄ ►로 페이지를 넘깁니다.").get(lang).replace("{name}", &p.name)
        }
        Entry::NoList => NO_LIST.get(lang).to_owned(),
        Entry::Search => Tx("키보드로 이름을 입력해 찾습니다. Backspace 지우기, Esc 전체 지우기. 패드: ◄ ► 글자 고르기, A 넣기, X 지우기.")
        .get(lang)
        .to_owned(),
        Entry::Favourites => Tx("켜면 즐겨찾기한 탈것만 보입니다. 목록에서 탈것을 고르고 Tab을 누르면 즐겨찾기에 넣거나 뺍니다 (★).").get(lang).to_owned(),
        Entry::NoMatch => Tx("그런 이름이 없습니다. 글자를 지우거나(Backspace·X) 전체를 지우세요(Esc).").get(lang).to_owned(),
    }
}

/// What an entry is called, in language `lang`.
pub fn name(e: Entry, lang: usize) -> String {
    match e {
        Entry::Row(i) => subject_name(Subject::Row(i), lang),
        Entry::Vehicle(i) => {
            let name = subject_name(Subject::Vehicle(i), lang);
            match lists().vehicles.get(i) {
                Some(v) if is_favourite(&v.model) => format!("★ {name}"),
                _ => name,
            }
        }
        Entry::Weapon(i) => subject_name(Subject::Weapon(i), lang),
        Entry::Ped(i) => subject_name(Subject::Ped(i), lang),
        Entry::NoList => Tx("(목록 없음)").get(lang).to_owned(),
        Entry::Search => format!("{} {}_", Tx("검색:").get(lang), search().to_uppercase()),
        Entry::NoMatch if favourites_only() => Tx("(즐겨찾기 없음: 끄고 탈것에서 Tab)").get(lang).to_owned(),
        Entry::NoMatch => Tx("(찾은 것 없음)").get(lang).to_owned(),
        Entry::Favourites => Tx("즐겨찾기만 보기").get(lang).to_owned(),
    }
}

/// What the right of an entry's line shows: its state or value, and whether it is "on".
pub fn shown_value(e: Entry, lang: usize) -> (String, bool) {
    match e {
        Entry::Search => return (format!("‹ {} ›", match search_picked() { ' ' => '␣', c => c.to_ascii_uppercase() }), false),
        Entry::NoMatch | Entry::NoList => return (String::new(), false),
        Entry::Favourites => {
            return if favourites_only() { (ON_TEXT.get(lang).to_owned(), true) } else { (OFF_TEXT.get(lang).to_owned(), false) };
        }
        _ => {}
    }
    let Entry::Row(i) = e else { return (DO_TEXT.get(lang).to_owned(), false) };
    let Some(row) = ROWS.get(i) else { return (String::new(), false) };
    let v = value(i);
    match row.kind {
        Kind::Toggle if v != 0.0 => (ON_TEXT.get(lang).to_owned(), true),
        Kind::Toggle => (OFF_TEXT.get(lang).to_owned(), false),
        Kind::Action => (DO_TEXT.get(lang).to_owned(), false),
        Kind::Go(_) => (OPEN_TEXT.get(lang).to_owned(), false),
        Kind::Number { step, unit, .. } => {
            let digits = if step < 1.0 { 2 } else { 0 };
            (format!("‹ {v:.digits$}{unit} ›"), false)
        }
        Kind::Choice { labels, .. } => (format!("‹ {} ›", labels.get(v as usize).map_or("", |t| t.get(lang))), false),
    }
}

// ---------------------------------------------------------------------------- cheats used ----

static USED: AtomicBool = AtomicBool::new(false);

/// Cheats were turned on in this run (said once in the log).
fn used() {
    if !USED.swap(true, Ordering::Relaxed) {
        tracing::info!("cheats are on in this run");
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_row_has_its_own_id_and_every_page_is_reached() {
        let mut ids: Vec<&str> = ROWS.iter().map(|r| r.id).collect();
        ids.sort_unstable();
        let before = ids.len();
        ids.dedup();
        assert_eq!(ids.len(), before, "two rows share an id");
        // The first version's toggles keep their ids (the launcher's LARP_CHEATS names them).
        for id in ["god", "ammo", "vitals", "never_wanted", "no_ragdoll", "fast_run", "invisible", "police_ignore", "everyone_ignore", "breath", "vehicle_god", "slow", "empty_streets"] {
            assert_eq!(index(id).map(|i| ROWS[i].kind), Some(Kind::Toggle), "{id}");
        }
        for page in [Player, Attributes, Money, Weapons, Character, Vehicle, VehicleMore, Cars, Boats, Aircraft, Teleport, World, Weather, Time, Info] {
            assert!(ROWS.iter().any(|r| r.kind == Kind::Go(page)), "{page:?} is not opened from anywhere");
        }
        for r in ROWS {
            for t in [r.name, r.about] {
                assert!(!t.0.is_empty(), "{}", r.id);
            }
            if let Kind::Number { min, max, step, default, .. } = r.kind {
                assert!(min < max && step > 0.0 && (min..=max).contains(&default), "{}", r.id);
            }
            if let Kind::Choice { labels, default } = r.kind {
                assert!(default < labels.len(), "{}", r.id);
            }
        }
        assert_eq!(WEATHER.len(), WEATHER_HASHES.len());
    }

    #[test]
    fn the_lists_read_back_and_bad_lines_are_skipped() {
        let l = parse_lists("# x\ncar\tbuffalo\tBuffalo\nboat\tdinghy\tDinghy\nair\tjet\tJet\nweapon\t63701876\tPistol\tDuke\nweapon\tzz\tPistol\tBad\nped\tFBF1DAE41545B75D\tJason\nnonsense\n");
        assert_eq!(l.vehicles.len(), 3);
        assert_eq!(l.vehicles[1].class, Class::Boat);
        assert_eq!(l.weapons, vec![Weapon { hash: 0x6370_1876, group: "Pistol".into(), name: "Duke".into() }]);
        assert_eq!(l.peds[0].hash, 0xFBF1_DAE4_1545_B75D);
    }

    #[test]
    fn the_tab_is_locked_until_cheats_are_turned_on_and_then_numbers_move_within_their_range() {
        // (One test: the switch is the process's.)
        let first = entries(Main);
        if !enabled() {
            assert_eq!(first, vec![Entry::Row(index("enable").unwrap())]);
            let god = index("god").unwrap();
            assert!(!press(god, 1, true), "nothing works while locked");
            assert!(!on("god"));
            press(index("enable").unwrap(), 1, true);
        }
        assert!(enabled());
        assert!(!entries(Main).contains(&Entry::Row(index("enable").unwrap())));
        let wanted = index("wanted").unwrap();
        for _ in 0..10 {
            press(wanted, 1, false);
        }
        assert_eq!(value(wanted), 6.0);
        press(wanted, -1, false);
        assert_eq!(value(wanted), 5.0);
        let gravity = index("gravity").unwrap();
        press(gravity, -1, false);
        assert_eq!(value(gravity), 3.0, "a choice wraps");
        let god = index("god").unwrap();
        press(god, 1, true);
        assert!(on("god"));
        press(god, -1, false);
        assert!(!on("god"));
        take_asked();
        // Pages open and close in order.
        home_page();
        open(Player, 3);
        open(Attributes, 7);
        assert_eq!(path(), vec![Main, Player, Attributes]);
        assert_eq!(back(), Some(7));
        assert_eq!(back(), Some(3));
        assert_eq!(back(), None);
    }

    #[test]
    fn the_search_takes_letters_and_digits_without_accents_or_case() {
        search_clear();
        assert_eq!(folded("Ônibus Çé"), "onibus ce");
        assert!(!search_type(' '), "no space first");
        for c in ['B', 'á', '1', ' ', '-'] {
            assert!(search_type(c), "{c}");
        }
        assert!(!search_type('!'));
        assert_eq!(search(), "ba1 -");
        assert!(search_back());
        assert_eq!(search(), "ba1 ");
        search_pick(-1);
        assert_eq!(search_picked(), '-');
        assert!(search_type_picked());
        assert_eq!(search(), "ba1 -");
        for _ in 0..40 {
            search_type('z');
        }
        assert_eq!(search().chars().count(), SEARCH_MOST);
        assert!(search_clear());
        assert!(!search_clear());
        assert!(!search_back());
        search_pick(1);
    }

    #[test]
    fn a_new_page_starts_with_an_empty_search() {
        home_page();
        search_type('x');
        open(Weapons, 2);
        assert_eq!(search(), "");
        search_type('y');
        assert_eq!(back(), Some(2));
        assert_eq!(search(), "");
    }
}
