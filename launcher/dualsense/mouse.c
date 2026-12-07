// 스까런처 마우스·키보드: larp에서 마우스로 시점(1:1), 키보드·마우스 버튼은 가상 Xbox 패드로.
// 마우스 시점은 다너(Darner)의 mousehook과 같은 방식: 게임의 시점 입력 함수(look_pull, 1.0.2.1의
// +0xE4E3D0)가 돌아올 때 그 결과(LookInputBlock의 Heading/Pitch 라디안)에 마우스 이동량을 더합니다.
// 키 배치는 다너와 같은 bindings.ini 형식 (DLL 옆의 bindings.ini).
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <psapi.h>
#include <xinput.h>
#include <math.h>
#include <stdio.h>
#include <string.h>
#include <stdlib.h>

#pragma comment(lib, "psapi.lib")
#pragma comment(lib, "user32.lib")

// ---- 설정 ----
static WCHAR dir[MAX_PATH];
BOOL MouseOn, DualSenseOn = TRUE;
static float sens = 0.0015f;   // 라디안 / 픽셀 (다너 기본값)
static BOOL invertY;
// 스까런처에서 키보드·마우스를 나눠 고를 때: keys=0이면 키(와 마우스 버튼)는 larp가, look=0이면 시점은 larp가.
static BOOL KeysPart = TRUE, LookPart = TRUE;
static BOOL released;          // F7로 마우스를 풀어 둔 상태
static volatile LONG keysOn;   // 키보드를 패드로 보낼 때 (게임 창이 앞에 있고 F7로 풀지 않았을 때; 메뉴에서도)
static WCHAR iniPath[MAX_PATH];

static float IniFloat(const WCHAR *ini, const WCHAR *key, float def) {
    WCHAR v[64];
    GetPrivateProfileStringW(L"input", key, L"", v, 64, ini);
    if (!v[0]) return def;
    float f = (float)_wtof(v);
    return isfinite(f) && f > 0 ? f : def;
}

void InputConfig(HINSTANCE self) {
    GetModuleFileNameW(self, dir, MAX_PATH);
    WCHAR *slash = wcsrchr(dir, L'\\');
    if (slash) slash[1] = 0;
    WCHAR ini[MAX_PATH];
    lstrcpyW(ini, dir); lstrcatW(ini, L"skka-input.ini");
    lstrcpyW(iniPath, ini);
    DualSenseOn = GetPrivateProfileIntW(L"input", L"dualsense", 0, ini) != 0;
    MouseOn = GetPrivateProfileIntW(L"input", L"mouse", 0, ini) != 0;
    invertY = GetPrivateProfileIntW(L"input", L"invert_y", 0, ini) != 0;
    KeysPart = GetPrivateProfileIntW(L"input", L"keys", 1, ini) != 0;
    LookPart = GetPrivateProfileIntW(L"input", L"look", 1, ini) != 0;
    sens = IniFloat(ini, L"mouse_sens", 0.0015f);
    if (sens < 0.00005f) sens = 0.00005f;
    if (sens > 0.05f) sens = 0.05f;
}

// ---- 키 배치 (bindings.ini) ----
enum { B_A, B_B, B_X, B_Y, B_LB, B_RB, B_LS, B_RS, B_MENU, B_VIEW, B_UP, B_DOWN, B_LEFT, B_RIGHT,
       B_LT, B_RT, M_UP, M_DOWN, M_LEFT, M_RIGHT, L_UP, L_DOWN, L_LEFT, L_RIGHT, B_COUNT };
static const char *bindName[B_COUNT] = { "A", "B", "X", "Y", "LB", "RB", "LS", "RS", "Menu", "View", "DpadUp", "DpadDown", "DpadLeft", "DpadRight",
    "LT", "RT", "MoveUp", "MoveDown", "MoveLeft", "MoveRight", "LookUp", "LookDown", "LookLeft", "LookRight" };
static const WORD bindButton[14] = { XINPUT_GAMEPAD_A, XINPUT_GAMEPAD_B, XINPUT_GAMEPAD_X, XINPUT_GAMEPAD_Y, XINPUT_GAMEPAD_LEFT_SHOULDER,
    XINPUT_GAMEPAD_RIGHT_SHOULDER, XINPUT_GAMEPAD_LEFT_THUMB, XINPUT_GAMEPAD_RIGHT_THUMB, XINPUT_GAMEPAD_START, XINPUT_GAMEPAD_BACK,
    XINPUT_GAMEPAD_DPAD_UP, XINPUT_GAMEPAD_DPAD_DOWN, XINPUT_GAMEPAD_DPAD_LEFT, XINPUT_GAMEPAD_DPAD_RIGHT };
#define KEYS 6
#define WHEEL_UP 0x101
#define WHEEL_DOWN 0x102
/// 상황별 키: 0 걷기, 1 차량(운전석), 2 비행(조종석). 비어 있는 상황은 차량, 그다음 걷기를 씁니다.
static int keys[5][B_COUNT][KEYS];
static BOOL given[5][B_COUNT];

static const char *defaults =
    // IndianStalker/larp-mouse-keyboard 기준 (다너 기본 bindings.ini + 다너의 보조 키).
    "MoveUp = W\nMoveDown = S\nMoveLeft = A\nMoveRight = D\nRT = Mouse1, C\nLT = Mouse2, Z\nA = Shift, Enter\nB = R, Backspace\nX = Space, X\nY = F, Y\nLB = Tab\nRB = Q, E\nLS = Ctrl\nRS = Mouse3, H\nMenu = Esc\nView = V\nDpadUp = Up\nDpadDown = Down\nDpadLeft = Left\nDpadRight = Right\nLookUp = I\nLookDown = K\nLookLeft = J\nLookRight = L\n"
    "[차량]\nRT = W\nLT = S\nMoveUp = LShift\nMoveDown = LCtrl\nRB = Mouse1\nLB = Tab\n"
    "[비행]\nRT = Mouse1, C\nLT = Mouse2, Z\nMoveUp = W\nMoveDown = S\nRB = Q, E\nLB = Tab\n";

static int KeyCode(const char *n) {
    static const struct { const char *name; int vk; } named[] = {
        { "Shift", VK_SHIFT }, { "Ctrl", VK_CONTROL }, { "Control", VK_CONTROL }, { "Alt", VK_MENU }, { "Space", VK_SPACE },
        { "Enter", VK_RETURN }, { "Backspace", VK_BACK }, { "Tab", VK_TAB }, { "Esc", VK_ESCAPE }, { "Escape", VK_ESCAPE },
        { "Up", VK_UP }, { "Down", VK_DOWN }, { "Left", VK_LEFT }, { "Right", VK_RIGHT }, { "Insert", VK_INSERT }, { "Delete", VK_DELETE },
        { "Home", VK_HOME }, { "End", VK_END }, { "PageUp", VK_PRIOR }, { "PageDown", VK_NEXT }, { "CapsLock", VK_CAPITAL },
        { "LShift", VK_LSHIFT }, { "RShift", VK_RSHIFT }, { "LCtrl", VK_LCONTROL }, { "RCtrl", VK_RCONTROL },
        { "Mouse1", 1 }, { "Mouse2", 2 }, { "Mouse3", 4 }, { "Mouse4", 5 }, { "Mouse5", 6 },
        { "WheelUp", WHEEL_UP }, { "WheelDown", WHEEL_DOWN },
    };
    if (!n[0]) return 0;
    if (!n[1] && ((n[0] >= 'A' && n[0] <= 'Z') || (n[0] >= '0' && n[0] <= '9'))) return n[0];
    if (!n[1] && n[0] >= 'a' && n[0] <= 'z') return n[0] - 32;
    if ((n[0] == 'F' || n[0] == 'f') && n[1] >= '1' && n[1] <= '9') { int f = atoi(n + 1); if (f >= 1 && f <= 24) return VK_F1 + f - 1; }
    if (n[0] == '0' && (n[1] == 'x' || n[1] == 'X')) return (int)strtol(n, NULL, 16);
    for (int i = 0; i < sizeof named / sizeof named[0]; i++) if (!_stricmp(n, named[i].name)) return named[i].vk;
    return 0;
}

static void ParseBindings(const char *text) {
    char line[512];
    int sec = 0;
    while (*text) {
        int n = 0;
        while (*text && *text != '\n' && n < 511) line[n++] = *text++;
        if (*text == '\n') text++;
        line[n] = 0;
        char *hash = strchr(line, '#'); if (hash) *hash = 0;
        char *head = line;
        while (*head == ' ' || *head == '\t') head++;
        if (*head == '[') {
            // 영어 이름은 대소문자 구분 없이 ([Vehicle], [DRIVING] 등).
            for (char *c = head; *c; c++) if (*c >= 'A' && *c <= 'Z') *c = (char)(*c - 'A' + 'a');
            if (strstr(head, "자전거") || strstr(head, "bicycle") || strstr(head, "bike") || strstr(head, "cycle")) sec = 3;
            else if (strstr(head, "비행") || strstr(head, "항공") || strstr(head, "fly") || strstr(head, "flight") || strstr(head, "air") || strstr(head, "plane") || strstr(head, "heli")) sec = 2;
            else if (strstr(head, "차량") || strstr(head, "운전") || strstr(head, "drive") || strstr(head, "vehicle") || strstr(head, "car")) sec = 1;
            else if (strstr(head, "조준") || strstr(head, "aim")) sec = 4;
            else sec = 0;
            continue;
        }
        char *eq = strchr(line, '=');
        if (!eq) continue;
        *eq = 0;
        char *name = line, *list = eq + 1;
        while (*name == ' ' || *name == '\t') name++;
        for (char *e = name + strlen(name); e > name && (e[-1] == ' ' || e[-1] == '\t' || e[-1] == '\r'); ) *--e = 0;
        int b = -1;
        for (int i = 0; i < B_COUNT; i++) if (!_stricmp(name, bindName[i])) b = i;
        if (b < 0) continue;
        memset(keys[sec][b], 0, sizeof keys[sec][b]);
        given[sec][b] = TRUE;
        int k = 0;
        // 키 여러 개: 쉼표로 나누지만, 마침표·세미콜론·슬래시를 잘못 찍어도 받아 줌 (키 이름에는 이 기호가 없음).
        for (char *tok = strtok(list, ",.;/"); tok && k < KEYS; tok = strtok(NULL, ",.;/")) {
            while (*tok == ' ' || *tok == '\t') tok++;
            for (char *e = tok + strlen(tok); e > tok && (e[-1] == ' ' || e[-1] == '\t' || e[-1] == '\r'); ) *--e = 0;
            int c = KeyCode(tok);
            if (c) keys[sec][b][k++] = c;
        }
    }
}

/// 이번에 새로 눌렸는지 (지난번에 볼 때는 안 눌려 있었음). GetAsyncKeyState의 "눌렸었음" 비트(& 1)는
/// larp도 매 프레임 모든 키를 읽으며 지워 버려서 쓰지 않습니다.
static BOOL Pressed(int vk) {
    static BYTE was[256];
    BOOL now = (GetAsyncKeyState(vk) & 0x8000) != 0;
    BOOL p = now && !was[vk & 0xFF];
    was[vk & 0xFF] = (BYTE)now;
    return p;
}

static FILETIME bindingsAt; // 마지막으로 읽은 bindings.ini의 수정 시각 (게임 안 F4 키 배치가 고치면 다시 읽음)

static void LoadBindings(void) {
    memset(keys, 0, sizeof keys);
    memset(given, 0, sizeof given);
    char *copy = _strdup(defaults);
    if (copy) { ParseBindings(copy); free(copy); }
    WCHAR path[MAX_PATH];
    lstrcpyW(path, dir); lstrcatW(path, L"bindings.ini");
    HANDLE f = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING, 0, NULL);
    if (f == INVALID_HANDLE_VALUE) return;
    GetFileTime(f, NULL, NULL, &bindingsAt);
    static char buf[16384];
    DWORD got = 0;
    ReadFile(f, buf, sizeof buf - 1, &got, NULL);
    CloseHandle(f);
    buf[got] = 0;
    ParseBindings(buf);
}

// ---- 마우스 상태 ----
static volatile LONG rawDx, rawDy;       // 아직 쓰지 않은 마우스 이동 (픽셀)
static volatile LONG wheelUp, wheelDown;  // 휠 칸 (짧은 누름으로)
static ULONGLONG wheelUntil[2];
static HWND gameWindow;
static float wheelX, wheelY;              // 무기 선택(LB) 중 마우스 방향

static BOOL OurForeground(void) {
    HWND w = GetForegroundWindow();
    DWORD pid = 0;
    if (!w) return FALSE;
    GetWindowThreadProcessId(w, &pid);
    if (pid != GetCurrentProcessId()) return FALSE;
    gameWindow = w;
    return TRUE;
}


static volatile LONG captured;

static BOOL Held(int vk) {
    // 마우스 버튼은 마우스를 잡고 있을 때만 (메뉴에서 클릭이 사격·조준으로 가지 않게).
    if (vk >= 1 && vk <= 6 && vk != 3 && !captured) return FALSE;
    if (vk == WHEEL_UP) return GetTickCount64() < wheelUntil[0];
    if (vk == WHEEL_DOWN) return GetTickCount64() < wheelUntil[1];
    return (GetAsyncKeyState(vk) & 0x8000) != 0;
}

// ---- 지금 어디에 탔나 (다너의 mousehook과 같은 게임 메모리 읽기, 1.0.2.1) ----
static BYTE *title;
#define LOCAL_PLAYER 0x0AB56E38
#define PED_COMP_STRIDE 0x0ABBEECC
#define PED_COMP_MAP 0x0ABBEED8
#define PED_COMP_POOLS 0x0ABBEEE8
#define PED_POOL 0x0ABB6918
#define ENTITY_POOL_PED 0x0ABBE7D8
#define GLOBAL_COMP_REGISTRY 0x0ABBF3B0
#define GLOBAL_COMP_REG_STRIDE 0x238
#define VEH_SEAT_COMP_SLOT_OFF 0x77
#define INVALID_IDX 0x1FFFF
static BOOL Ok(ULONGLONG p) { return p >= 0x10000 && (p >> 47) == 0 && (p & 3) == 0; }
static BOOL Ok16(ULONGLONG p) { return p >= 0x10000 && (p >> 47) == 0 && (p & 1) == 0; }
#define RD(T, a) (*(T *)(ULONG_PTR)(a))

static ULONGLONG EcsSlot(size_t idx, size_t stride, ULONGLONG map, ULONGLONG pools, size_t comp) {
    if (idx == INVALID_IDX || stride < 1 || stride > 512 || comp >= stride || !Ok16(map) || !Ok(pools)) return 0;
    WORD slot = RD(WORD, map + (idx * stride + comp) * 2);
    if (slot == 0xFFFF) return 0;
    ULONGLONG base = RD(ULONGLONG, pools + comp * 16), size = RD(ULONGLONG, pools + comp * 16 + 8);
    if (!Ok(base) || size < 1 || size > 0x40000) return 0;
    ULONGLONG c = base + (ULONGLONG)slot * size;
    return Ok(c) ? c : 0;
}

static ULONGLONG PedComp(DWORD handle, size_t comp) {
    if ((handle & 0x3E0000) != 0x60000) return 0;
    BYTE *b = title;
    return EcsSlot(handle & INVALID_IDX, RD(DWORD, b + PED_COMP_STRIDE), RD(ULONGLONG, b + PED_COMP_MAP), RD(ULONGLONG, b + PED_COMP_POOLS), comp);
}

static ULONGLONG PedFromRef(DWORD ref) {
    DWORD idx = ref & INVALID_IDX;
    if (idx == INVALID_IDX) return 0;
    ULONGLONG pool = RD(ULONGLONG, title + PED_POOL);
    if (!Ok(pool)) pool = RD(ULONGLONG, title + ENTITY_POOL_PED);
    if (!Ok(pool)) return 0;
    ULONGLONG storage = RD(ULONGLONG, pool), size = RD(DWORD, pool + 8), flags = RD(ULONGLONG, pool + 0x28);
    DWORD mask = RD(DWORD, pool + 0x30);
    if (!Ok(storage) || !Ok(flags) || !mask || size < 1 || size > 0x40000) return 0;
    DWORD flag = RD(DWORD, flags + (ULONGLONG)idx * 4);
    if ((flag & mask) != mask || (flag & 0x07FE0000) != (ref & 0xFFFE0000)) return 0;
    ULONGLONG ped = storage + (ULONGLONG)idx * size;
    return Ok(ped) && RD(BYTE, ped + 0x30) == 3 ? ped : 0;
}

/// 0 걷기(또는 조수석·메뉴), 1 운전석, 2 비행기·헬기 조종석.
static int SeatNow(void) {
    if (!title) return 0;
    ULONGLONG player = RD(ULONGLONG, title + LOCAL_PLAYER);
    if (!Ok(player) || RD(BYTE, player + 0x30) != 3) return 0;
    DWORD ph = RD(DWORD, player + 0x9C);
    ULONGLONG veh = 0, c;
    if ((c = PedComp(ph, 0x47)) && (RD(DWORD, c + 0x10) & 0x20)) {
        ULONGLONG v = RD(ULONGLONG, c + 0x898);
        if (Ok(v) && RD(BYTE, v + 0x30) == 2) veh = v;
    }
    if (!veh && (c = PedComp(ph, 0x46)) && (RD(BYTE, c + 0xDB2) & 1)) {
        ULONGLONG v = RD(ULONGLONG, c + 0xDA0);
        if (Ok(v) && RD(BYTE, v + 0x30) == 2) veh = v;
    }
    if (!veh) return 0;
    // 운전석에 앉은 사람이 플레이어인가.
    DWORD vh = RD(DWORD, veh + 0x9C);
    if ((vh & 0x3E0000) != 0x40000) return 0;
    size_t type = (vh >> 17) & 0x1F;
    ULONGLONG reg = (ULONGLONG)(title + GLOBAL_COMP_REGISTRY + type * GLOBAL_COMP_REG_STRIDE);
    BYTE slot = RD(BYTE, reg + VEH_SEAT_COMP_SLOT_OFF);
    if (slot == 0xFF) return 0;
    ULONGLONG seat = EcsSlot(vh & INVALID_IDX, RD(DWORD, reg + 0x14), RD(ULONGLONG, reg + 0x20), RD(ULONGLONG, reg + 0x30), slot);
    if (!seat) return 0;
    BYTE driver = RD(BYTE, seat + 0x40);
    if (driver > 0x0F || PedFromRef(RD(DWORD, seat + 0x40 + 0x44 + driver * 4)) != player) return 0;
    // 비행기(1)·헬기(5)·비행선(6).
    ULONGLONG veh0 = veh & ~0x0FULL, model = RD(ULONGLONG, veh0 + 0x20);
    if (Ok(model) && (RD(BYTE, model + 0x99) & 7) == 5) {
        DWORD kind = RD(DWORD, model + 0x1DC);
        if (kind <= 6 && ((0x62 >> kind) & 1)) return 2;
        if (kind == 8) return 3; // 자전거
    }
    return 1;
}

// ---- 메뉴·지도·일시정지: 마우스를 풀어 줌 (IndianStalker/larp-mouse-keyboard의 mousehook, 다너 것) ----
#define MP_FRONTEND 0x09848C01
#define MP_USER_PAUSE 0x0ABBE2E0
#define MP_MENU_PAUSE 0x0ABBE2E1
#define MP_SYS_PAUSE 0x07446278
#define MP_EXTRA_PAUSE 0x07453ED0
#define MP_MODAL_MGR 0x09E24DF8
#define MP_HUD_MGR 0x0999ABD8
#define MP_HUD_STD_STATE_VFN 0x04DF8430
#define HUD_QUICK_SELECT 0x2C790E9Cu
#define HUD_PAUSE_MENU 0x01C46AD2u
#define HUD_SHOP_MENU 0x4CE02008u

static BOOL HudVisible(ULONGLONG entries, size_t count, DWORD hash) {
    size_t lo = 0, hi = count;
    while (lo < hi) {
        size_t mid = lo + (hi - lo) / 2;
        ULONGLONG e = entries + mid * 16;
        DWORD h = RD(DWORD, e);
        if (h < hash) lo = mid + 1;
        else if (h > hash) hi = mid;
        else {
            ULONGLONG comp = RD(ULONGLONG, e + 8);
            if (!Ok(comp)) return FALSE;
            ULONGLONG vt = RD(ULONGLONG, comp);
            if (!Ok(vt) || RD(ULONGLONG, vt + 0x28) != (ULONGLONG)(title + MP_HUD_STD_STATE_VFN)) return FALSE;
            if (RD(BYTE, comp + 0x3A) != 2 || RD(WORD, comp + 0x38) != 0) return FALSE;
            DWORD vis = RD(DWORD, comp + 0x34);
            return (vis & 2) != 0 || (vis & 1) == 0;
        }
    }
    return FALSE;
}

/// 일시정지 메뉴(지도 포함)·상점·모달 화면·타이틀, 또는 아직 월드 전: 마우스를 풉니다.
static BOOL MenuOrPausedNow(void) {
    if (!title) return FALSE;
    if (RD(BYTE, title + MP_FRONTEND) || RD(BYTE, title + MP_USER_PAUSE) || RD(BYTE, title + MP_MENU_PAUSE) || RD(BYTE, title + MP_SYS_PAUSE)) return TRUE;
    if (!RD(ULONGLONG, title + LOCAL_PLAYER)) return TRUE;
    ULONGLONG mgr = RD(ULONGLONG, title + MP_HUD_MGR);
    if (Ok(mgr)) {
        ULONGLONG entries = RD(ULONGLONG, mgr + 0x20);
        size_t count = RD(WORD, mgr + 0x28);
        if (count >= 1 && count <= 4096 && Ok(entries)) {
            if (HudVisible(entries, count, HUD_PAUSE_MENU) || HudVisible(entries, count, HUD_SHOP_MENU)) return TRUE;
            if (HudVisible(entries, count, HUD_QUICK_SELECT)) return FALSE; // 무기 휠은 마우스로 고름
        }
    }
    if (RD(DWORD, title + MP_EXTRA_PAUSE)) return TRUE;
    ULONGLONG modal = RD(ULONGLONG, title + MP_MODAL_MGR);
    return Ok(modal) && RD(DWORD, modal + 0x14) != 0;
}

static BOOL MenuOrPaused(void) {
    BOOL r = FALSE;
    __try { r = MenuOrPausedNow(); } __except (EXCEPTION_EXECUTE_HANDLER) { r = FALSE; }
    return r;
}

static int seat;
static ULONGLONG seatAt;

/// 지금 자리, 0.1초마다 다시 읽음 (읽다 틀리면 걷기).
static int Seat(void) {
    ULONGLONG now = GetTickCount64();
    if (now - seatAt >= 100) {
        seatAt = now;
        __try { seat = SeatNow(); } __except (EXCEPTION_EXECUTE_HANDLER) { seat = 0; }
    }
    return seat;
}

/// 걷기 배치의 조준(LT) 키를 누르고 있는지: 그동안은 [조준] 배치.
static BOOL Aiming(void) {
    for (int k = 0; k < KEYS && keys[0][B_LT][k]; k++) if (Held(keys[0][B_LT][k])) return TRUE;
    return FALSE;
}

/// 상황: 0 걷기, 1 차량, 2 항공기, 3 자전거, 4 조준(걷기 중 조준 키). 칸에 없는 버튼은
/// 항공기·자전거 → 차량 → 걷기, 조준 → 걷기 순으로 찾습니다.
static BOOL Bound(int b) {
    int sec = Seat();
    if (sec == 0 && Aiming()) sec = 4;
    if (sec == 4 && !given[4][b]) sec = 0;
    if ((sec == 2 || sec == 3) && !given[sec][b]) sec = 1;
    if (sec == 1 && !given[1][b]) sec = 0;
    for (int k = 0; k < KEYS && keys[sec][b][k]; k++) if (Held(keys[sec][b][k])) return TRUE;
    return FALSE;
}

/// 키보드·마우스로 만든 패드 상태 (마우스가 잡혀 있을 때만).
// ---- F4 치트(menyoo) 메뉴가 열려 있는지 ----
// menyoo(bin\dxgi.dll)가 내보내는 MenyooDX12MenuOpen을 찾아 물어봄. 열려 있는 동안과 닫은 뒤 0.4초는
// 키보드·마우스·패드를 게임에 보내지 않음 (DelusionFix는 패드를 SDL3로 따로 읽어서 menyoo가 못 막음).
typedef DWORD (WINAPI *MenuOpenFn)(void);
static MenuOpenFn menuOpen;
static ULONGLONG menuLookedAt, menuClosedAt;
BOOL MenuHold(void) {
    ULONGLONG now = GetTickCount64();
    if (!menuOpen && now - menuLookedAt > 2000) {
        menuLookedAt = now;
        HMODULE mods[512];
        DWORD need = 0;
        if (EnumProcessModules(GetCurrentProcess(), mods, sizeof mods, &need)) {
            DWORD n = need / sizeof(HMODULE);
            if (n > 512) n = 512;
            for (DWORD i = 0; i < n && !menuOpen; i++) menuOpen = (MenuOpenFn)GetProcAddress(mods[i], "MenyooDX12MenuOpen");
        }
    }
    if (!menuOpen) return FALSE;
    if (menuOpen()) { menuClosedAt = now; return TRUE; }
    return menuClosedAt && now - menuClosedAt < 400;
}

BOOL KbmPad(XINPUT_GAMEPAD *g) {
    ZeroMemory(g, sizeof *g);
    if (!MouseOn || !keysOn || !KeysPart) return FALSE;
    WORD w = 0;
    for (int b = 0; b < 14; b++) if (Bound(b)) w |= bindButton[b];
    g->wButtons = w;
    g->bLeftTrigger = Bound(B_LT) ? 255 : 0;
    g->bRightTrigger = Bound(B_RT) ? 255 : 0;
    int lx = (Bound(M_RIGHT) ? 1 : 0) - (Bound(M_LEFT) ? 1 : 0), ly = (Bound(M_UP) ? 1 : 0) - (Bound(M_DOWN) ? 1 : 0);
    g->sThumbLX = (SHORT)(lx * 32767);
    g->sThumbLY = (SHORT)(ly * 32767);
    int rx = (Bound(L_RIGHT) ? 1 : 0) - (Bound(L_LEFT) ? 1 : 0), ry = (Bound(L_UP) ? 1 : 0) - (Bound(L_DOWN) ? 1 : 0);
    g->sThumbRX = (SHORT)(rx * 32767);
    g->sThumbRY = (SHORT)(ry * 32767);
    // 무기 선택(LB 누른 채): 마우스 방향을 오른쪽 스틱으로.
    if (w & XINPUT_GAMEPAD_LEFT_SHOULDER) { // 걷기·차량 모두
        float len = sqrtf(wheelX * wheelX + wheelY * wheelY);
        if (len > 25.0f) {
            g->sThumbRX = (SHORT)(wheelX / len * 32767);
            g->sThumbRY = (SHORT)(-wheelY / len * 32767);
        }
    } else wheelX = wheelY = 0;
    return TRUE;
}

// ---- 게임 시점 훅 ----
#define LOOK_PULL 0x00E4E3D0
#define ENGINE_TIME_MS 0x0ABBEF40
#define UI_FRONTEND_ACTIVE 0x09848C01
#define USER_PAUSE 0x0ABBE2E0
#define MENU_PAUSE 0x0ABBE2E1
#define SYS_PAUSE 0x07446278
#define LOCAL_PLAYER 0x0AB56E38
static const BYTE prologue[8] = { 0x41, 0x57, 0x41, 0x56, 0x56, 0x57, 0x55, 0x53 };
// (title: 게임 이미지 시작, 위에서 선언)
static volatile LONG hooked; // 0 아직, 1 됨, 2 못 함

typedef struct { ULONG_PTR ret, block; } Call;
static __declspec(thread) Call calls[64];
static __declspec(thread) int depth;

static void __stdcall Enter(ULONG_PTR ret, ULONG_PTR block) {
    if (depth < 64) { calls[depth].ret = ret; calls[depth].block = block; }
    depth++;
}

static BOOL PtrOk(ULONG_PTR p) { return p >= 0x10000 && (p >> 47) == 0 && (p & 3) == 0; }

static LONG lastDx, lastDy;
static ULONG_PTR lastBlock;
static ULONGLONG lastUs;

static ULONGLONG NowUs(void) {
    static LARGE_INTEGER f;
    LARGE_INTEGER c;
    if (!f.QuadPart) QueryPerformanceFrequency(&f);
    QueryPerformanceCounter(&c);
    return (ULONGLONG)(c.QuadPart * 1000000.0 / f.QuadPart);
}

static void Apply(ULONG_PTR block) {
    if (!PtrOk(block) || !captured || MenuHold()) { InterlockedExchange(&rawDx, 0); InterlockedExchange(&rawDy, 0); return; }
    BYTE *b = title;
    if (*(b + UI_FRONTEND_ACTIVE) || *(b + USER_PAUSE) || *(b + MENU_PAUSE) || *(b + SYS_PAUSE) || *(ULONGLONG *)(b + LOCAL_PLAYER) == 0) {
        InterlockedExchange(&rawDx, 0); InterlockedExchange(&rawDy, 0);
        return;
    }
    if (Bound(B_LB)) return; // 무기 선택 중 (걷기·차량): 마우스는 선택에 씀
    // 한 프레임에 두 카메라가 차례로 읽으면 같은 이동을 둘 다에 (다너의 BLEND_LATCH).
    LONG dx, dy;
    ULONGLONG now = NowUs();
    if (block != lastBlock && now - lastUs < 4000) { dx = lastDx; dy = lastDy; }
    else {
        dx = InterlockedExchange(&rawDx, 0);
        dy = InterlockedExchange(&rawDy, 0);
        lastDx = dx; lastDy = dy;
    }
    lastBlock = block; lastUs = now;
    if (!dx && !dy) return;
    float zx = *(float *)(block + 0x30), zy = *(float *)(block + 0x34);
    float sx = (isfinite(zx) && zx >= 0.02f && zx <= 2.0f) ? zx : 1.0f;
    float sy = (isfinite(zy) && zy >= 0.02f && zy <= 2.0f) ? zy : 1.0f;
    float dh = -(float)dx * sens * sx;
    float dp = (invertY ? (float)dy : -(float)dy) * sens * sy;
    float *h = (float *)block, *p = (float *)(block + 4);
    *h = isfinite(*h) ? *h + dh : dh;
    *p = isfinite(*p) ? *p + dp : dp;
    *(float *)(block + 0x8c) = 1.0f;
    *(DWORD *)(block + 0x90) = *(DWORD *)(b + ENGINE_TIME_MS);
    *(BYTE *)(block + 0x94) = 1;
}

static ULONG_PTR __stdcall Leave(void) {
    depth--;
    if (depth < 0) { depth = 0; ExitProcess(3); }
    if (depth >= 64) return 0;
    Call c = calls[depth];
    __try { Apply(c.block); } __except (EXCEPTION_EXECUTE_HANDLER) { }
    return c.ret;
}

static BYTE *Near(BYTE *at, SIZE_T size) {
    ULONG_PTR base = (ULONG_PTR)at & ~(ULONG_PTR)0xFFFF;
    for (ULONG_PTR d = 0x100000; d < 0x70000000; d += 0x100000) {
        void *p = VirtualAlloc((void *)(base - d), size, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
        if (p) return (BYTE *)p;
        p = VirtualAlloc((void *)(base + d), size, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
        if (p) return (BYTE *)p;
    }
    return NULL;
}

static void Put(BYTE **p, const void *bytes, int n) { memcpy(*p, bytes, n); *p += n; }
static void PutU64(BYTE **p, ULONGLONG v) { memcpy(*p, &v, 8); *p += 8; }

static void HookAt(BYTE *found);

/// bin\skka-input.log에 한 줄.
static void Log(const char *text) {
    WCHAR path[MAX_PATH];
    lstrcpyW(path, dir); lstrcatW(path, L"skka-input.log");
    HANDLE f = CreateFileW(path, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_ALWAYS, 0, NULL);
    if (f == INVALID_HANDLE_VALUE) return;
    SYSTEMTIME t; GetLocalTime(&t);
    char line[400];
    int n = wsprintfA(line, "%04d-%02d-%02d %02d:%02d:%02d %s\r\n", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond, text);
    DWORD put; WriteFile(f, line, n, &put, NULL); CloseHandle(f);
}

/// 게임 이미지를 찾아 시점 함수에 훅을 겁니다 (처음 맞는 모듈, 바이트가 다르면 손대지 않음).
static void TryHook(void) {
    if (hooked) return;
    HMODULE mods[1024];
    DWORD need = 0;
    if (!EnumProcessModules(GetCurrentProcess(), mods, sizeof mods, &need)) return;
    BYTE *found = NULL, *big = NULL;
    for (DWORD i = 0; i < need / sizeof(HMODULE) && !found; i++) {
        MODULEINFO mi;
        if (!GetModuleInformation(GetCurrentProcess(), mods[i], &mi, sizeof mi)) continue;
        if (mi.SizeOfImage < 0x0AC00000) continue;
        BYTE *at = (BYTE *)mi.lpBaseOfDll + LOOK_PULL;
        if (memcmp(at, prologue, 8) == 0) found = (BYTE *)mi.lpBaseOfDll;
        else if (!big && at[0] == 0xE9) big = (BYTE *)mi.lpBaseOfDll; // 이미 다른 훅(jmp)이 걸린 게임 이미지
    }
    if (!found && big) {
        // 시점 함수에 이미 다른 훅이 있음 (larp 자체 카메라 등): 카메라는 손대지 않고, 자리(차량 키)와 메뉴만 읽음.
        title = big;
        hooked = 2;
        Log("mouse: camera function already hooked; keys and seats only");
        return;
    }
    if (!found) return;
    HookAt(found);
}

/// 이미지 `found`의 시점 함수에 훅.
static void HookAt(BYTE *found) {
    BYTE *fn = found + LOOK_PULL;
    title = found; // 훅을 못 걸어도 자리(차량 키)·메뉴는 읽음
    if (!LookPart) {
        // 시점은 larp가 (다너식 1:1 카메라가 같은 함수에 훅을 걸므로 여기서는 걸지 않음). 자리(차량 등)만 읽음.
        title = found;
        hooked = 1;
        Log("mouse: keys only, no camera hook (larp turns the camera)");
        return;
    }
    BYTE *stub = Near(fn, 4096);
    if (!stub) { hooked = 2; Log("mouse: no memory near the image for the hook"); return; }
    BYTE *p = stub;
    // 들어올 때: rcx(block)와 돌아갈 곳을 적어 두고, 돌아갈 곳을 after로 바꾼 뒤 원래 함수로.
    BYTE *after = stub + 0x200;
    static const BYTE e1[] = { 0x51, 0x52, 0x41, 0x50, 0x41, 0x51,   // push rcx, rdx, r8, r9
                               0x48, 0x83, 0xEC, 0x68,               // sub rsp, 68h
                               0xF3, 0x0F, 0x7F, 0x44, 0x24, 0x20,   // movdqu [rsp+20h], xmm0
                               0xF3, 0x0F, 0x7F, 0x4C, 0x24, 0x30,   // movdqu [rsp+30h], xmm1
                               0xF3, 0x0F, 0x7F, 0x54, 0x24, 0x40,   // movdqu [rsp+40h], xmm2
                               0xF3, 0x0F, 0x7F, 0x5C, 0x24, 0x50,   // movdqu [rsp+50h], xmm3
                               0x48, 0x8B, 0x8C, 0x24, 0x88, 0, 0, 0, // mov rcx, [rsp+88h]  (돌아갈 곳)
                               0x48, 0x8B, 0x94, 0x24, 0x80, 0, 0, 0, // mov rdx, [rsp+80h]  (원래 rcx)
                               0x48, 0xB8 };                         // mov rax, Enter
    Put(&p, e1, sizeof e1); PutU64(&p, (ULONGLONG)Enter);
    static const BYTE e2[] = { 0xFF, 0xD0,                           // call rax
                               0xF3, 0x0F, 0x6F, 0x44, 0x24, 0x20,   // movdqu xmm0, [rsp+20h]
                               0xF3, 0x0F, 0x6F, 0x4C, 0x24, 0x30,   // movdqu xmm1, [rsp+30h]
                               0xF3, 0x0F, 0x6F, 0x54, 0x24, 0x40,   // movdqu xmm2, [rsp+40h]
                               0xF3, 0x0F, 0x6F, 0x5C, 0x24, 0x50,   // movdqu xmm3, [rsp+50h]
                               0x48, 0x83, 0xC4, 0x68,               // add rsp, 68h
                               0x41, 0x59, 0x41, 0x58, 0x5A, 0x59,   // pop r9, r8, rdx, rcx
                               0x48, 0xB8 };                         // mov rax, after
    Put(&p, e2, sizeof e2); PutU64(&p, (ULONGLONG)after);
    static const BYTE e3[] = { 0x48, 0x89, 0x04, 0x24 };             // mov [rsp], rax
    Put(&p, e3, sizeof e3);
    Put(&p, prologue, 8);                                            // 원래 첫 8바이트 (push 6개)
    static const BYTE jmp[] = { 0xFF, 0x25, 0, 0, 0, 0 };            // jmp [rip]
    Put(&p, jmp, sizeof jmp); PutU64(&p, (ULONGLONG)(fn + 8));
    // 돌아올 때: rax·xmm0을 지키며 Leave를 불러 마우스를 더하고, 원래 돌아갈 곳으로.
    p = after;
    static const BYTE a1[] = { 0x50,                                 // push rax
                               0x48, 0x83, 0xEC, 0x38,               // sub rsp, 38h
                               0xF3, 0x0F, 0x7F, 0x44, 0x24, 0x20,   // movdqu [rsp+20h], xmm0
                               0x48, 0xB8 };                         // mov rax, Leave
    Put(&p, a1, sizeof a1); PutU64(&p, (ULONGLONG)Leave);
    static const BYTE a2[] = { 0xFF, 0xD0,                           // call rax
                               0x49, 0x89, 0xC3,                     // mov r11, rax
                               0xF3, 0x0F, 0x6F, 0x44, 0x24, 0x20,   // movdqu xmm0, [rsp+20h]
                               0x48, 0x83, 0xC4, 0x38,               // add rsp, 38h
                               0x58,                                 // pop rax
                               0x41, 0xFF, 0xE3 };                   // jmp r11
    Put(&p, a2, sizeof a2);
    FlushInstructionCache(GetCurrentProcess(), stub, 4096);
    // 함수 첫 8바이트를 한 번에: jmp stub (5바이트) + 3바이트 nop.
    LONGLONG rel = (LONGLONG)(stub - (fn + 5));
    if (rel < INT_MIN || rel > INT_MAX) { hooked = 2; return; }
    BYTE patch[8] = { 0xE9, 0, 0, 0, 0, 0x0F, 0x1F, 0x00 };
    LONG r32 = (LONG)rel;
    memcpy(patch + 1, &r32, 4);
    DWORD old;
    if (!VirtualProtect(fn, 8, PAGE_EXECUTE_READWRITE, &old)) { hooked = 2; return; }
    LONGLONG v;
    memcpy(&v, patch, 8);
    InterlockedExchange64((volatile LONGLONG *)fn, v);
    VirtualProtect(fn, 8, old, &old);
    FlushInstructionCache(GetCurrentProcess(), fn, 8);
    title = found;
    hooked = 1;
    char msg[200];
    wsprintfA(msg, "mouse: camera hook at image %p + 0xE4E3D0", found);
    Log(msg);
}

// ---- 마우스 읽기 (원시 입력) · 커서 잡기 ----
static HCURSOR savedCursor;
static HWND hiddenOn;
static WNDPROC gameProc;
static HWND subclassed;

/// The game window's messages pass here first: while the mouse is ours, its cursor is none
/// (larp sets the arrow on WM_SETCURSOR, so the class cursor alone did not hide it).
static LRESULT CALLBACK GameWnd(HWND w, UINT m, WPARAM wp, LPARAM lp) {
    if (m == WM_SETCURSOR && captured && LOWORD(lp) == HTCLIENT) { SetCursor(NULL); return TRUE; }
    return CallWindowProcW(gameProc, w, m, wp, lp);
}

static void Subclass(HWND w) {
    if (!w || w == subclassed) return;
    if (subclassed && gameProc) SetWindowLongPtrW(subclassed, GWLP_WNDPROC, (LONG_PTR)gameProc);
    gameProc = (WNDPROC)SetWindowLongPtrW(w, GWLP_WNDPROC, (LONG_PTR)GameWnd);
    subclassed = w;
}

static void Capture(BOOL on) {
    if (on == (captured != 0)) return;
    captured = on;
    if (on) {
        RECT r;
        GetClientRect(gameWindow, &r);
        POINT c = { (r.left + r.right) / 2, (r.top + r.bottom) / 2 };
        ClientToScreen(gameWindow, &c);
        RECT one = { c.x, c.y, c.x + 1, c.y + 1 };
        ClipCursor(&one);
        savedCursor = (HCURSOR)SetClassLongPtrW(gameWindow, GCLP_HCURSOR, 0);
        hiddenOn = gameWindow;
        Subclass(gameWindow);
        // A WM_SETCURSOR now, so the arrow goes at once and not at the next move.
        PostMessageW(gameWindow, WM_SETCURSOR, (WPARAM)gameWindow, MAKELPARAM(HTCLIENT, WM_MOUSEMOVE));
    } else {
        ClipCursor(NULL);
        if (hiddenOn) SetClassLongPtrW(hiddenOn, GCLP_HCURSOR, (LONG_PTR)(savedCursor ? savedCursor : LoadCursor(NULL, IDC_ARROW)));
        hiddenOn = NULL;
        InterlockedExchange(&rawDx, 0); InterlockedExchange(&rawDy, 0);
    }
}

static LRESULT CALLBACK Wnd(HWND w, UINT m, WPARAM wp, LPARAM lp) {
    if (m == WM_INPUT) {
        RAWINPUT ri;
        UINT size = sizeof ri;
        if (GetRawInputData((HRAWINPUT)lp, RID_INPUT, &ri, &size, sizeof(RAWINPUTHEADER)) != (UINT)-1 && ri.header.dwType == RIM_TYPEMOUSE && captured) {
            if (!(ri.data.mouse.usFlags & MOUSE_MOVE_ABSOLUTE)) {
                InterlockedExchangeAdd(&rawDx, ri.data.mouse.lLastX);
                InterlockedExchangeAdd(&rawDy, ri.data.mouse.lLastY);
                if (GetAsyncKeyState(VK_TAB) & 0x8000 || Bound(B_LB)) {
                    wheelX += ri.data.mouse.lLastX; wheelY += ri.data.mouse.lLastY;
                    float len = sqrtf(wheelX * wheelX + wheelY * wheelY);
                    if (len > 200.0f) { wheelX = wheelX / len * 200.0f; wheelY = wheelY / len * 200.0f; }
                }
            }
            if (ri.data.mouse.usButtonFlags & RI_MOUSE_WHEEL) {
                SHORT d = (SHORT)ri.data.mouse.usButtonData;
                if (d > 0) wheelUntil[0] = GetTickCount64() + 70; else if (d < 0) wheelUntil[1] = GetTickCount64() + 70;
            }
        }
        return DefWindowProcW(w, m, wp, lp);
    }
    if (m == WM_TIMER) {
        TryHook();
        static ULONGLONG checked;
        if (GetTickCount64() - checked > 500) {
            checked = GetTickCount64();
            WCHAR path[MAX_PATH];
            WIN32_FILE_ATTRIBUTE_DATA at;
            lstrcpyW(path, dir); lstrcatW(path, L"bindings.ini");
            if (GetFileAttributesExW(path, GetFileExInfoStandard, &at) && CompareFileTime(&at.ftLastWriteTime, &bindingsAt) != 0) {
                LoadBindings();
                Log("mouse: bindings.ini read again");
            }
        }
        // F6: 마우스 풀기/잡기 (F7은 larp v1.1.0의 1인칭 전환이라 뺌). 풀어 둔 동안 창 안을 클릭해도 다시 잡음.
        BOOL f7 = Pressed(VK_F6);
        BOOL fg = OurForeground();
        BOOL click = Pressed(VK_LBUTTON);
        if (f7 && fg) released = !released;
        else if (click && fg && released && !MenuOrPaused()) {
            POINT pt; RECT rc;
            if (GetCursorPos(&pt) && ScreenToClient(gameWindow, &pt) && GetClientRect(gameWindow, &rc) && PtInRect(&rc, pt)) released = FALSE;
        }
        // [ ]: 감도 15%씩 (skka-input.ini에 저장, 스까런처에도 보임).
        BOOL down = Pressed(0xDB), up = Pressed(0xDD);
        if (LookPart && fg && !released && (down || up)) {
            sens = up ? sens * 1.15f : sens / 1.15f;
            if (sens < 0.00005f) sens = 0.00005f;
            if (sens > 0.05f) sens = 0.05f;
            WCHAR v[32];
            swprintf(v, 32, L"%.6f", sens);
            WritePrivateProfileStringW(L"input", L"mouse_sens", v, iniPath);
            char msg[64];
            sprintf(msg, "mouse: sensitivity %.6f", sens);
            Log(msg);
        }
        InterlockedExchange(&keysOn, fg && !released);
        // larp의 F10 메뉴(키보드 조작)가 열려도 F7로 마우스를 풀 수 있습니다.
        Capture(LookPart && fg && !released && !MenuOrPaused());
        return 0;
    }
    return DefWindowProcW(w, m, wp, lp);
}

static DWORD WINAPI MouseThread(LPVOID unused) {
    LoadBindings();
    Log("mouse: on");
    WNDCLASSW wc;
    ZeroMemory(&wc, sizeof wc);
    wc.lpfnWndProc = Wnd;
    wc.hInstance = GetModuleHandleW(NULL);
    wc.lpszClassName = L"SkkaInputSink";
    RegisterClassW(&wc);
    HWND w = CreateWindowExW(0, wc.lpszClassName, L"", 0, 0, 0, 0, 0, HWND_MESSAGE, NULL, wc.hInstance, NULL);
    RAWINPUTDEVICE d = { 0x01, 0x02, RIDEV_INPUTSINK, w };
    RegisterRawInputDevices(&d, 1, sizeof d);
    SetTimer(w, 1, 30, NULL);
    MSG m;
    while (GetMessageW(&m, NULL, 0, 0) > 0) { TranslateMessage(&m); DispatchMessageW(&m); }
    return 0;
}

void StartMouse(void) {
    static volatile LONG once;
    if (!MouseOn || InterlockedExchange(&once, 1)) return;
    HANDLE t = CreateThread(NULL, 0, MouseThread, NULL, 0, NULL);
    if (t) CloseHandle(t);
}

void StopMouse(void) { if (captured) Capture(FALSE); }
