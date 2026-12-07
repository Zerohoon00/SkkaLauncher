// 스까런처 듀얼센스 지원: xinput1_4.dll 대리 DLL.
// larp.exe 옆(bin\)에 xinput1_4.dll로 두면, 연결된 듀얼센스(USB·블루투스)를 1번 Xbox 패드로 보이게 합니다.
// 듀얼센스가 없으면 모든 호출을 Windows의 진짜 xinput1_4.dll로 넘깁니다. 진동도 듀얼센스로 보냅니다.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <setupapi.h>
#include <hidsdi.h>
#include <xinput.h>
#include <string.h>

#pragma comment(lib, "setupapi.lib")
#pragma comment(lib, "hid.lib")

// ---- 진짜 xinput1_4.dll ----
typedef DWORD(WINAPI *GetStateFn)(DWORD, XINPUT_STATE *);
typedef DWORD(WINAPI *SetStateFn)(DWORD, XINPUT_VIBRATION *);
typedef DWORD(WINAPI *GetCapsFn)(DWORD, DWORD, XINPUT_CAPABILITIES *);
typedef void(WINAPI *EnableFn)(BOOL);
typedef DWORD(WINAPI *BatteryFn)(DWORD, BYTE, XINPUT_BATTERY_INFORMATION *);
typedef DWORD(WINAPI *KeystrokeFn)(DWORD, DWORD, PXINPUT_KEYSTROKE);
typedef DWORD(WINAPI *AudioIdsFn)(DWORD, LPWSTR, UINT *, LPWSTR, UINT *);
typedef DWORD(WINAPI *Ord1Fn)(DWORD, void *);
typedef DWORD(WINAPI *Ord2Fn)(DWORD, DWORD, void *);
typedef DWORD(WINAPI *Ord0Fn)(DWORD);

static HMODULE real;
static GetStateFn realGetState, realGetStateEx;
static SetStateFn realSetState;
static GetCapsFn realGetCaps;
static EnableFn realEnable;
static BatteryFn realBattery;
static KeystrokeFn realKeystroke;
static AudioIdsFn realAudioIds;
static Ord2Fn realWaitGuide, realCapsEx;
static Ord0Fn realCancelGuide, realPowerOff;
static Ord1Fn realBaseBus;
static INIT_ONCE realOnce = INIT_ONCE_STATIC_INIT;

static BOOL CALLBACK LoadReal(PINIT_ONCE o, PVOID p, PVOID *c) {
    WCHAR path[MAX_PATH];
    UINT n = GetSystemDirectoryW(path, MAX_PATH);
    if (n == 0 || n > MAX_PATH - 20) return TRUE;
    lstrcatW(path, L"\\xinput1_4.dll");
    real = LoadLibraryW(path);
    if (!real) return TRUE;
    realGetState = (GetStateFn)GetProcAddress(real, "XInputGetState");
    realSetState = (SetStateFn)GetProcAddress(real, "XInputSetState");
    realGetCaps = (GetCapsFn)GetProcAddress(real, "XInputGetCapabilities");
    realEnable = (EnableFn)GetProcAddress(real, "XInputEnable");
    realBattery = (BatteryFn)GetProcAddress(real, "XInputGetBatteryInformation");
    realKeystroke = (KeystrokeFn)GetProcAddress(real, "XInputGetKeystroke");
    realAudioIds = (AudioIdsFn)GetProcAddress(real, "XInputGetAudioDeviceIds");
    realGetStateEx = (GetStateFn)GetProcAddress(real, (LPCSTR)100);
    realWaitGuide = (Ord2Fn)GetProcAddress(real, (LPCSTR)101);
    realCancelGuide = (Ord0Fn)GetProcAddress(real, (LPCSTR)102);
    realPowerOff = (Ord0Fn)GetProcAddress(real, (LPCSTR)103);
    realBaseBus = (Ord1Fn)GetProcAddress(real, (LPCSTR)104);
    realCapsEx = (Ord2Fn)GetProcAddress(real, (LPCSTR)108);
    return TRUE;
}
static void Real(void) { InitOnceExecuteOnce(&realOnce, LoadReal, NULL, NULL); }

// ---- 마우스·키보드 (mouse.c) ----
extern BOOL MouseOn, DualSenseOn;
void InputConfig(HINSTANCE self);
BOOL KbmPad(XINPUT_GAMEPAD *g);
BOOL MenuHold(void);
/// 런처의 '치트 메뉴 열 때 패드 막기' (MIXFOX_CHEAT_PAD_BLOCK=0이면 끔).
static BOOL PadBlock(void) {
    static int v = -1;
    if (v < 0) { char b[8] = {0}; DWORD n = GetEnvironmentVariableA("MIXFOX_CHEAT_PAD_BLOCK", b, sizeof b); v = !(n > 0 && b[0] == '0'); }
    return v;
}
void StartMouse(void);

// ---- 듀얼센스 ----
static CRITICAL_SECTION lock;
static volatile LONG started;
static BOOL connected, bluetooth, ds4;
static XINPUT_GAMEPAD pad;
static DWORD packet;
static HANDLE writer = INVALID_HANDLE_VALUE;
static BYTE btSeq;

static DWORD Crc32(const BYTE *p, size_t n, DWORD crc) {
    crc = ~crc;
    for (size_t i = 0; i < n; i++) {
        crc ^= p[i];
        for (int k = 0; k < 8; k++) crc = (crc >> 1) ^ (0xEDB88320u & (0u - (crc & 1)));
    }
    return ~crc;
}

static SHORT Axis(BYTE v, BOOL invert) {
    int x = ((int)v - 128) * 256;
    if (invert) x = -x - 1;
    if (x > 32767) x = 32767;
    if (x < -32768) x = -32768;
    return (SHORT)x;
}

/// USB 입력 보고서(0x01) 또는 블루투스(0x31)의 본문 `d`(왼쪽 스틱 X부터)를 Xbox 패드 상태로.
static void Decode(const BYTE *d) {
    XINPUT_GAMEPAD g;
    ZeroMemory(&g, sizeof g);
    g.sThumbLX = Axis(d[0], FALSE);
    g.sThumbLY = Axis(d[1], TRUE);
    g.sThumbRX = Axis(d[2], FALSE);
    g.sThumbRY = Axis(d[3], TRUE);
    g.bLeftTrigger = d[4];
    g.bRightTrigger = d[5];
    BYTE b0 = d[7], b1 = d[8], b2 = d[9];
    static const WORD hat[9] = {
        XINPUT_GAMEPAD_DPAD_UP, XINPUT_GAMEPAD_DPAD_UP | XINPUT_GAMEPAD_DPAD_RIGHT, XINPUT_GAMEPAD_DPAD_RIGHT,
        XINPUT_GAMEPAD_DPAD_DOWN | XINPUT_GAMEPAD_DPAD_RIGHT, XINPUT_GAMEPAD_DPAD_DOWN, XINPUT_GAMEPAD_DPAD_DOWN | XINPUT_GAMEPAD_DPAD_LEFT,
        XINPUT_GAMEPAD_DPAD_LEFT, XINPUT_GAMEPAD_DPAD_UP | XINPUT_GAMEPAD_DPAD_LEFT, 0};
    WORD w = hat[(b0 & 0x0F) < 9 ? (b0 & 0x0F) : 8];
    if (b0 & 0x10) w |= XINPUT_GAMEPAD_X;      // □
    if (b0 & 0x20) w |= XINPUT_GAMEPAD_A;      // ×
    if (b0 & 0x40) w |= XINPUT_GAMEPAD_B;      // ○
    if (b0 & 0x80) w |= XINPUT_GAMEPAD_Y;      // △
    if (b1 & 0x01) w |= XINPUT_GAMEPAD_LEFT_SHOULDER;
    if (b1 & 0x02) w |= XINPUT_GAMEPAD_RIGHT_SHOULDER;
    if (b1 & 0x10) w |= XINPUT_GAMEPAD_BACK;   // 만들기(Create)
    if (b1 & 0x20) w |= XINPUT_GAMEPAD_START;  // 옵션
    if (b1 & 0x40) w |= XINPUT_GAMEPAD_LEFT_THUMB;
    if (b1 & 0x80) w |= XINPUT_GAMEPAD_RIGHT_THUMB;
    if (b2 & 0x02) w |= XINPUT_GAMEPAD_BACK;   // 터치패드 누르기 = 지도(Back)
    if (b2 & 0x01) w |= 0x0400;                // PS 버튼 = 가이드 (XInputGetStateEx에서만)
    g.wButtons = w;
    EnterCriticalSection(&lock);
    if (memcmp(&g, &pad, sizeof g) != 0) { pad = g; packet++; }
    LeaveCriticalSection(&lock);
}

/// 소니 패드: 듀얼센스(0CE6, 엣지 0DF2) 또는 듀얼쇼크4(05C4, 09CC, 무선 어댑터 0BA0). `*isDs4`에 어느 쪽인지.
static BOOL IsSonyPad(HANDLE h, BOOL *isDs4) {
    HIDD_ATTRIBUTES a;
    a.Size = sizeof a;
    if (!HidD_GetAttributes(h, &a) || a.VendorID != 0x054C) return FALSE;
    if (a.ProductID == 0x0CE6 || a.ProductID == 0x0DF2) { *isDs4 = FALSE; return TRUE; }
    if (a.ProductID == 0x05C4 || a.ProductID == 0x09CC || a.ProductID == 0x0BA0) { *isDs4 = TRUE; return TRUE; }
    return FALSE;
}

/// 듀얼쇼크4와 블루투스 간이 보고서의 본문(스틱 4, 버튼 3, 트리거 2)을 듀얼센스 순서로 바꿔 Decode.
static void DecodeShort(const BYTE *r) {
    BYTE d[10];
    d[0] = r[0]; d[1] = r[1]; d[2] = r[2]; d[3] = r[3];
    d[4] = r[7]; d[5] = r[8]; d[6] = 0; d[7] = r[4]; d[8] = r[5]; d[9] = r[6];
    Decode(d);
}

/// 연결된 듀얼센스의 장치 경로를 찾음.
static BOOL FindPad(WCHAR *path, DWORD size, BOOL *isDs4) {
    GUID hid;
    HidD_GetHidGuid(&hid);
    HDEVINFO set = SetupDiGetClassDevsW(&hid, NULL, NULL, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
    if (set == INVALID_HANDLE_VALUE) return FALSE;
    BOOL found = FALSE;
    SP_DEVICE_INTERFACE_DATA itf;
    itf.cbSize = sizeof itf;
    for (DWORD i = 0; !found && SetupDiEnumDeviceInterfaces(set, NULL, &hid, i, &itf); i++) {
        BYTE buf[1024];
        SP_DEVICE_INTERFACE_DETAIL_DATA_W *det = (SP_DEVICE_INTERFACE_DETAIL_DATA_W *)buf;
        det->cbSize = sizeof(SP_DEVICE_INTERFACE_DETAIL_DATA_W);
        if (!SetupDiGetDeviceInterfaceDetailW(set, &itf, det, sizeof buf, NULL, NULL)) continue;
        HANDLE h = CreateFileW(det->DevicePath, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING, 0, NULL);
        if (h == INVALID_HANDLE_VALUE) continue;
        if (IsSonyPad(h, isDs4)) { lstrcpynW(path, det->DevicePath, size); found = TRUE; }
        CloseHandle(h);
    }
    SetupDiDestroyDeviceInfoList(set);
    return found;
}

static DWORD WINAPI Reader(LPVOID unused) {
    WCHAR path[1024];
    for (;;) {
        BOOL isDs4 = FALSE;
        if (!FindPad(path, 1024, &isDs4)) { Sleep(1000); continue; }
        HANDLE h = CreateFileW(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING, 0, NULL);
        if (h == INVALID_HANDLE_VALUE) { Sleep(1000); continue; }
        HANDLE w = CreateFileW(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING, 0, NULL);
        // 블루투스에서 전체 보고서로 바꾸려면 기능 보고서를 한 번 읽음 (듀얼센스 0x05 → 0x31, 듀얼쇼크4 0x02 → 0x11).
        BYTE feature[64];
        ZeroMemory(feature, sizeof feature);
        feature[0] = isDs4 ? 0x02 : 0x05;
        HidD_GetFeature(h, feature, isDs4 ? 37 : 41);
        PHIDP_PREPARSED_DATA pre;
        HIDP_CAPS caps;
        USHORT inLen = 64;
        if (HidD_GetPreparsedData(h, &pre)) {
            if (HidP_GetCaps(pre, &caps) == HIDP_STATUS_SUCCESS) inLen = caps.InputReportByteLength;
            HidD_FreePreparsedData(pre);
        }
        EnterCriticalSection(&lock);
        bluetooth = inLen > 64;
        ds4 = isDs4;
        writer = w;
        connected = TRUE;
        packet++;
        LeaveCriticalSection(&lock);
        BYTE r[600];
        for (;;) {
            DWORD got = 0;
            if (!ReadFile(h, r, inLen < sizeof r ? inLen : sizeof r, &got, NULL) || got < 11) break;
            if (isDs4) {
                if (r[0] == 0x01 && got >= 10) DecodeShort(r + 1);
                else if (r[0] == 0x11 && got >= 12) DecodeShort(r + 3);
                continue;
            }
            if (r[0] == 0x01 && got >= 11 && !bluetooth) Decode(r + 1);
            else if (r[0] == 0x31 && got >= 12) Decode(r + 2);
            else if (r[0] == 0x01 && bluetooth) {
                // 블루투스 간이 보고서: 스틱 4, 버튼 3, 트리거 2.
                BYTE d[10];
                d[0] = r[1]; d[1] = r[2]; d[2] = r[3]; d[3] = r[4];
                d[4] = r[8]; d[5] = r[9]; d[6] = 0; d[7] = r[5]; d[8] = r[6]; d[9] = r[7];
                Decode(d);
            }
        }
        EnterCriticalSection(&lock);
        connected = FALSE;
        writer = INVALID_HANDLE_VALUE;
        ZeroMemory(&pad, sizeof pad);
        packet++;
        LeaveCriticalSection(&lock);
        CloseHandle(h);
        if (w != INVALID_HANDLE_VALUE) CloseHandle(w);
        Sleep(500);
    }
    return 0;
}

static void Start(void) {
    StartMouse();
    if (DualSenseOn && InterlockedExchange(&started, 1) == 0) {
        HANDLE t = CreateThread(NULL, 0, Reader, NULL, 0, NULL);
        if (t) CloseHandle(t);
        Sleep(50);
    }
}

static BOOL Pad(DWORD user) { Start(); return user == 0 && ((DualSenseOn && connected) || MouseOn); }

static void Rumble(WORD strong, WORD weak) {
    BYTE out[78];
    ZeroMemory(out, sizeof out);
    EnterCriticalSection(&lock);
    HANDLE w = writer;
    BOOL bt = bluetooth;
    BYTE seq = btSeq = (BYTE)((btSeq + 1) & 0x0F);
    BOOL isDs4 = ds4;
    LeaveCriticalSection(&lock);
    if (w == INVALID_HANDLE_VALUE) return;
    if (isDs4) {
        // 듀얼쇼크4: USB 보고서 0x05 (32바이트), 블루투스 0x11 (78바이트, CRC). 라이트바는 스까 주황.
        DWORD put0 = 0;
        if (bt) {
            out[0] = 0x11; out[1] = 0xC0; out[3] = 0x07;
            out[6] = (BYTE)(weak >> 8); out[7] = (BYTE)(strong >> 8);
            out[8] = 255; out[9] = 138; out[10] = 61;
            BYTE head = 0xA2;
            DWORD crc = Crc32(&head, 1, 0);
            crc = Crc32(out, 74, crc);
            out[74] = (BYTE)crc; out[75] = (BYTE)(crc >> 8); out[76] = (BYTE)(crc >> 16); out[77] = (BYTE)(crc >> 24);
            WriteFile(w, out, 78, &put0, NULL);
        } else {
            out[0] = 0x05; out[1] = 0x07;
            out[4] = (BYTE)(weak >> 8); out[5] = (BYTE)(strong >> 8);
            out[6] = 255; out[7] = 138; out[8] = 61;
            WriteFile(w, out, 32, &put0, NULL);
        }
        return;
    }
    BYTE *p;
    DWORD len;
    if (bt) { out[0] = 0x31; out[1] = (BYTE)(seq << 4); p = out + 2; len = 78; }
    else { out[0] = 0x02; p = out + 1; len = 48; }
    p[0] = 0x03;                    // 진동 호환 모드 + 햅틱 선택
    p[1] = 0x00;
    p[2] = (BYTE)(weak >> 8);       // 오른쪽(약한) 모터
    p[3] = (BYTE)(strong >> 8);     // 왼쪽(강한) 모터
    if (bt) {
        BYTE head = 0xA2;
        DWORD crc = Crc32(&head, 1, 0);
        crc = Crc32(out, 74, crc);
        out[74] = (BYTE)crc; out[75] = (BYTE)(crc >> 8); out[76] = (BYTE)(crc >> 16); out[77] = (BYTE)(crc >> 24);
    }
    DWORD put = 0;
    WriteFile(w, out, len, &put, NULL);
}

// ---- 내보내는 함수 ----
static DWORD Fill(XINPUT_STATE *s, BOOL guide) {
    XINPUT_GAMEPAD g, k;
    EnterCriticalSection(&lock);
    g = pad;
    LeaveCriticalSection(&lock);
    // F4 치트 메뉴가 열려 있으면 키보드·마우스는 게임에 안 보냄. 패드는 런처 설정(치트 메뉴 열 때 패드 막기)에 따라.
    BOOL hold = MenuHold();
    if (hold && PadBlock()) ZeroMemory(&g, sizeof g);
    // 듀얼센스와 키보드·마우스를 합침 (버튼은 둘 다, 트리거·스틱은 더 큰 쪽).
    if (!hold && KbmPad(&k)) {
        g.wButtons |= k.wButtons;
        if (k.bLeftTrigger > g.bLeftTrigger) g.bLeftTrigger = k.bLeftTrigger;
        if (k.bRightTrigger > g.bRightTrigger) g.bRightTrigger = k.bRightTrigger;
        if (k.sThumbLX || k.sThumbLY) { g.sThumbLX = k.sThumbLX; g.sThumbLY = k.sThumbLY; }
        if (k.sThumbRX || k.sThumbRY) { g.sThumbRX = k.sThumbRX; g.sThumbRY = k.sThumbRY; }
    }
    static XINPUT_GAMEPAD last;
    static DWORD number;
    EnterCriticalSection(&lock);
    if (memcmp(&g, &last, sizeof g) != 0) { last = g; number++; }
    s->dwPacketNumber = number + packet;
    s->Gamepad = g;
    LeaveCriticalSection(&lock);
    if (!guide) s->Gamepad.wButtons &= ~0x0400;
    return ERROR_SUCCESS;
}

DWORD WINAPI XInputGetState(DWORD user, XINPUT_STATE *s) {
    if (!s) return ERROR_BAD_ARGUMENTS;
    if (Pad(user)) return Fill(s, FALSE);
    Real();
    return realGetState ? realGetState(user, s) : ERROR_DEVICE_NOT_CONNECTED;
}

DWORD WINAPI XInputGetStateEx(DWORD user, XINPUT_STATE *s) {
    if (!s) return ERROR_BAD_ARGUMENTS;
    if (Pad(user)) return Fill(s, TRUE);
    Real();
    if (realGetStateEx) return realGetStateEx(user, s);
    return realGetState ? realGetState(user, s) : ERROR_DEVICE_NOT_CONNECTED;
}

DWORD WINAPI XInputSetState(DWORD user, XINPUT_VIBRATION *v) {
    if (!v) return ERROR_BAD_ARGUMENTS;
    if (Pad(user)) { Rumble(v->wLeftMotorSpeed, v->wRightMotorSpeed); return ERROR_SUCCESS; }
    Real();
    return realSetState ? realSetState(user, v) : ERROR_DEVICE_NOT_CONNECTED;
}

DWORD WINAPI XInputGetCapabilities(DWORD user, DWORD flags, XINPUT_CAPABILITIES *c) {
    if (!c) return ERROR_BAD_ARGUMENTS;
    if (Pad(user)) {
        ZeroMemory(c, sizeof *c);
        c->Type = XINPUT_DEVTYPE_GAMEPAD;
        c->SubType = XINPUT_DEVSUBTYPE_GAMEPAD;
        c->Gamepad.wButtons = 0xF3FF;
        c->Gamepad.bLeftTrigger = c->Gamepad.bRightTrigger = 0xFF;
        c->Gamepad.sThumbLX = c->Gamepad.sThumbLY = c->Gamepad.sThumbRX = c->Gamepad.sThumbRY = (SHORT)0xFFC0;
        c->Vibration.wLeftMotorSpeed = c->Vibration.wRightMotorSpeed = 0xFFFF;
        return ERROR_SUCCESS;
    }
    Real();
    return realGetCaps ? realGetCaps(user, flags, c) : ERROR_DEVICE_NOT_CONNECTED;
}

void WINAPI XInputEnable(BOOL on) {
    Real();
    if (realEnable) realEnable(on);
}

DWORD WINAPI XInputGetBatteryInformation(DWORD user, BYTE type, XINPUT_BATTERY_INFORMATION *b) {
    if (!b) return ERROR_BAD_ARGUMENTS;
    if (Pad(user)) { b->BatteryType = BATTERY_TYPE_NIMH; b->BatteryLevel = BATTERY_LEVEL_FULL; return ERROR_SUCCESS; }
    Real();
    return realBattery ? realBattery(user, type, b) : ERROR_DEVICE_NOT_CONNECTED;
}

DWORD WINAPI XInputGetKeystroke(DWORD user, DWORD reserved, PXINPUT_KEYSTROKE k) {
    if (Pad(user)) return ERROR_EMPTY;
    Real();
    return realKeystroke ? realKeystroke(user, reserved, k) : ERROR_DEVICE_NOT_CONNECTED;
}

DWORD WINAPI XInputGetAudioDeviceIds(DWORD user, LPWSTR r, UINT *rc, LPWSTR c, UINT *cc) {
    Real();
    return realAudioIds ? realAudioIds(user, r, rc, c, cc) : ERROR_DEVICE_NOT_CONNECTED;
}

DWORD WINAPI XInputWaitForGuideButton(DWORD user, DWORD flags, void *p) { Real(); return realWaitGuide ? realWaitGuide(user, flags, p) : ERROR_DEVICE_NOT_CONNECTED; }
DWORD WINAPI XInputCancelGuideButtonWait(DWORD user) { Real(); return realCancelGuide ? realCancelGuide(user) : ERROR_DEVICE_NOT_CONNECTED; }
DWORD WINAPI XInputPowerOffController(DWORD user) { Real(); return realPowerOff ? realPowerOff(user) : ERROR_DEVICE_NOT_CONNECTED; }
DWORD WINAPI XInputGetBaseBusInformation(DWORD user, void *p) { Real(); return realBaseBus ? realBaseBus(user, p) : ERROR_DEVICE_NOT_CONNECTED; }
DWORD WINAPI XInputGetCapabilitiesEx(DWORD a, DWORD user, DWORD flags, void *p) {
    Real();
    typedef DWORD(WINAPI * Fn)(DWORD, DWORD, DWORD, void *);
    Fn f = (Fn)(real ? GetProcAddress(real, (LPCSTR)108) : NULL);
    return f ? f(a, user, flags, p) : ERROR_DEVICE_NOT_CONNECTED;
}

BOOL WINAPI DllMain(HINSTANCE h, DWORD why, LPVOID r) {
    if (why == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(h);
        InitializeCriticalSection(&lock);
        InputConfig(h);
        StartMouse();
    }
    return TRUE;
}
