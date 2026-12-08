// 스까런처: larp(cnf 빌드)를 한글로 설정하고 실행하는 런처.
// 경로(larp 빌드 폴더, 게임 폴더), 그래픽 설정(settings.ini 전부), 세이브 가져오기, Series X/S 선택, 게임 시작.
// .NET Framework 4의 C# 컴파일러로 빌드: build.ps1.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("스까런처")]
[assembly: AssemblyProduct("SkkaLauncher")]
[assembly: AssemblyDescription("스까런처 (larp 한글 실행기)")]

namespace MixFoxCnf {

static class Theme {
    public static readonly Color Bg = Color.FromArgb(18, 22, 28);
    public static readonly Color Panel = Color.FromArgb(24, 30, 38);
    public static readonly Color RowHi = Color.FromArgb(33, 41, 51);
    public static readonly Color Border = Color.FromArgb(52, 64, 78);
    public static readonly Color Pink = Color.FromArgb(255, 138, 61);
    public static readonly Color Cyan = Color.FromArgb(56, 210, 196);
    public static readonly Color Mint = Color.FromArgb(124, 227, 139);
    public static readonly Color Amber = Color.FromArgb(255, 200, 87);
    public static readonly Color Coral = Color.FromArgb(255, 107, 107);
    public static readonly Color Text = Color.FromArgb(237, 239, 242);
    public static readonly Color Label = Color.FromArgb(196, 203, 212);
    public static readonly Color Muted = Color.FromArgb(136, 146, 158);
}

static class Ui {
    public static float Scale(Control c) { using (Graphics g = c.CreateGraphics()) return g.DpiX / 96f; }
    public static Font Font(float pt) { return new Font("Malgun Gothic", pt, FontStyle.Regular, GraphicsUnit.Point); }
    public static Font Bold(float pt) { return new Font("Malgun Gothic", pt, FontStyle.Bold, GraphicsUnit.Point); }
    public static Button Button(string text, int w, int h, Color accent, float s) {
        var b = new Button {
            Text = text, Size = new Size((int)(w * s), (int)(h * s)), FlatStyle = FlatStyle.Flat, BackColor = accent,
            ForeColor = accent == Theme.Border ? Theme.Text : Theme.Bg, Font = Bold(10.5f), Cursor = Cursors.Hand, UseVisualStyleBackColor = false,
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }
}

/// 런처 자신의 설정: %LOCALAPPDATA%\MixFox-CNF\launcher.ini (key=value).
/// 스까런처 순정판(SkkaLauncher-순정.exe, -define:ORIGINAL): 게임은 CNF 원본 larp(bin\larp-cnf-original.exe)로,
/// 키보드·마우스는 예전 방식(xinput DLL, bindings.ini)으로. 설정 파일은 스까런처와 같이 씁니다.
static class Edition {
#if ORIGINAL
    public const bool Original = true;
    public const string Name = "스까런처 순정";
#else
    public const bool Original = false;
    public const string Name = "스까런처";
#endif
}

static class Conf {
    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SkkaLauncher");
    static readonly string File_ = Path.Combine(Dir, "launcher.ini");
    static Dictionary<string, string> values;

    static Dictionary<string, string> All() {
        if (values != null) return values;
        values = new Dictionary<string, string>();
        try {
            if (File.Exists(File_))
                foreach (string line in File.ReadAllLines(File_, Encoding.UTF8)) {
                    int i = line.IndexOf('=');
                    if (i > 0) values[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
        } catch { }
        return values;
    }
    public static string Get(string key, string otherwise) { string v; return All().TryGetValue(key, out v) && v.Length > 0 ? v : otherwise; }
    public static void Set(string key, string value) {
        All()[key] = value;
        Directory.CreateDirectory(Dir);
        var lines = new List<string>();
        foreach (var kv in values) lines.Add(kv.Key + "=" + kv.Value);
        File.WriteAllLines(File_, lines.ToArray(), new UTF8Encoding(false));
    }
}

/// CNF(larp) 폴더와 그 안의 것들.
static class Cnf {
    public const string TitleId = "7952987A";
    public const string GameExe = "game_scarlett_master.exe";

    public static bool IsCnf(string dir) { return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(Path.Combine(dir, "bin"), "larp.exe")); }

    /// 저장된 경로, 없으면 이 런처가 있는 폴더, 그다음 알려진 위치.
    public static string Folder {
        get {
            string saved = Conf.Get("cnf", "");
            if (IsCnf(saved)) return saved;
            string here = Path.GetDirectoryName(Application.ExecutablePath);
            if (IsCnf(here)) return here;
            if (IsCnf(Path.GetDirectoryName(here))) return Path.GetDirectoryName(here);
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (string guess in new[] { Path.Combine(home, @"Desktop\larp"), Path.Combine(home, @"Downloads\larp"), @"C:\larp", @"D:\larp", @"E:\larp" })
                if (IsCnf(guess)) return guess;
            return saved;
        }
    }
    public static bool Ok { get { return IsCnf(Folder); } }
    public static string Larp { get { if (Edition.Original) return Path.Combine(Path.Combine(Folder, "bin"), "larp-cnf-original.exe"); return Path.Combine(Path.Combine(Folder, "bin"), "larp.exe"); } }
    /// 세이브·설정 폴더: 런처에서 바꾼 곳, 아니면 CNF 폴더의 data.
    public static string Data { get { string d = Conf.Get("data", ""); return d.Length > 0 ? d : Path.Combine(Folder, "data"); } }
    public static bool DataCustom { get { return Conf.Get("data", "").Length > 0; } }
    public static string TitleData { get { return Path.Combine(Data, TitleId); } }
    public static string Saves { get { return Path.Combine(TitleData, "saves"); } }
    public static string SettingsIni { get { return Path.Combine(TitleData, "settings.ini"); } }
    public static string Logs { get { return Path.Combine(Folder, "logs"); } }
    public static string Backups { get { return Path.Combine(Path.GetDirectoryName(Data.TrimEnd('\\')) ?? Folder, "save-backups"); } }

    public static string GameFolder {
        get {
            try {
                string f = Path.Combine(Folder, "game-dir.txt");
                if (File.Exists(f)) { string[] l = File.ReadAllLines(f); if (l.Length > 0) return l[0].Trim().Trim('\uFEFF'); }
            } catch { }
            return Conf.Get("game", "");
        }
        set { Conf.Set("game", value); File.WriteAllText(Path.Combine(Folder, "game-dir.txt"), value + "\r\n", new UTF8Encoding(false)); }
    }

    /// 고른 빌드의 이름: BUILD.txt 첫 줄, 없으면 폴더 이름.
    public static string BuildName { get { return Ok ? NameOf(Folder) : ""; } }

    /// 빌드 폴더의 이름: BUILD.txt 첫 줄, 없으면 폴더 이름.
    public static string NameOf(string folder) {
        try {
            string b = Path.Combine(folder, "BUILD.txt");
            if (File.Exists(b)) { string[] l = File.ReadAllLines(b); if (l.Length > 0 && l[0].Trim().Length > 0) { string n = l[0].Trim(); return n.Length > 48 ? n.Substring(0, 48) : n; } }
        } catch { }
        return Path.GetFileName(folder.TrimEnd('\\'));
    }

    /// 버튼에 쓸 짧은 이름 (예: "DelusionFix 1.5.2", "Larp 1.2.3").
    public static string ShortNameOf(string folder) {
        string n = NameOf(folder);
        int paren = n.IndexOf('(');
        if (paren > 0) n = n.Substring(0, paren);
        n = n.Trim();
        if (n.StartsWith("LARP ", StringComparison.OrdinalIgnoreCase)) n = "Larp " + n.Substring(5).Trim();
        n = System.Text.RegularExpressions.Regex.Replace(n, @"\bv(?=\d)", "");
        return n.Length > 22 ? n.Substring(0, 22) : n;
    }

    /// 최근에 쓴 빌드 폴더 (최대 4개, 지금 것 먼저). 지워진 폴더는 뺌.
    public static List<string> Recent {
        get {
            var list = new List<string>();
            if (Ok) list.Add(Folder);
            foreach (string f in Conf.Get("builds", "").Split('|')) {
                if (f.Length == 0 || !File.Exists(Path.Combine(Path.Combine(f, "bin"), "larp.exe"))) continue;
                bool dup = false;
                foreach (string x in list) if (x.Equals(f, StringComparison.OrdinalIgnoreCase)) dup = true;
                if (!dup && list.Count < 4) list.Add(f);
            }
            return list;
        }
    }
    static void Remember(string at) {
        var list = new List<string> { at };
        foreach (string f in Conf.Get("builds", "").Split('|'))
            if (f.Length > 0 && !f.Equals(at, StringComparison.OrdinalIgnoreCase) && list.Count < 4) list.Add(f);
        Conf.Set("builds", string.Join("|", list.ToArray()));
    }

    /// 다른 빌드 폴더로 바꿉니다: 세이브·설정은 지금 쓰던 곳을 그대로 쓰고(따로 정하지 않았으면 지금 빌드의 data),
    /// 게임 폴더도 새 빌드의 game-dir.txt에 적어 둡니다.
    public static void UseBuild(string at) {
        string before = Ok ? Folder : null;
        if (before != null && !before.Equals(at, StringComparison.OrdinalIgnoreCase) && !DataCustom && Directory.Exists(Path.Combine(before, "data")))
            Conf.Set("data", Path.Combine(before, "data"));
        string game = GameFolder;
        if (before != null) Remember(before);
        Remember(at);
        Conf.Set("cnf", at);
        if (game.Length > 0 && !File.Exists(Path.Combine(at, "game-dir.txt"))) { try { GameFolder = game; } catch { } }
    }
    public static bool GameOk { get { string g = GameFolder; return g.Length > 0 && File.Exists(Path.Combine(g, GameExe)); } }

    public static bool Running { get { return Process.GetProcessesByName("larp").Length + Process.GetProcessesByName("larp-amd").Length + Process.GetProcessesByName("larp-cnf-original").Length > 0; } }

    /// CNF(larp) 빌드를 받는 곳.
    /// 스까런처가 CNF를 처음 설치할 때 권하는 곳.
    public static string DefaultFolder { get { return Path.Combine(Conf.Dir, "CNF"); } }
}

/// NVIDIA Profile Inspector로 cnf 프로필(셰이더 힙 1GB)을 드라이버에 넣습니다.
static class Nvidia {
    public const string ZipUrl = "https://github.com/Orbmu2k/nvidiaProfileInspector/releases/download/v3.0.2.3/nvidiaProfileInspector.zip";
    public static readonly string Dir = Path.Combine(Conf.Dir, "nvidiaProfileInspector");
    public static string Exe { get { return Path.Combine(Dir, "nvidiaProfileInspector.exe"); } }
    /// 0x001ABC0F: DX12 셰이더 힙에 잡아 두는 가상 주소 공간 (기본 512MB) → 0x40000000 (1GB).
    public const uint SettingId = 0x001ABC0F, Value = 0x40000000;

    public static bool HasCard {
        get { try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\NVIDIA Corporation\Global")) return k != null; } catch { return false; } }
    }

    /// 없으면 GitHub 공식 배포본을 받아 풉니다.
    public static void Download(Action<string> say) {
        if (File.Exists(Exe)) return;
        Directory.CreateDirectory(Dir);
        string zip = Path.Combine(Dir, "nvidiaProfileInspector.zip");
        say("NVIDIA Profile Inspector 받는 중 (GitHub)...");
        System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072; // TLS 1.2
        using (var w = new System.Net.WebClient()) w.DownloadFile(ZipUrl, zip);
        say("압축 푸는 중...");
        using (var a = System.IO.Compression.ZipFile.OpenRead(zip))
            foreach (var e in a.Entries) {
                if (e.FullName.EndsWith("/")) continue;
                string to = Path.Combine(Dir, Path.GetFileName(e.FullName));
                using (var src = e.Open()) using (var dst = File.Create(to)) src.CopyTo(dst);
            }
        if (!File.Exists(Exe)) throw new Exception("받은 압축에 nvidiaProfileInspector.exe가 없습니다.");
    }

    /// cnf 프로필 파일 (.nip): larp.exe, 게임 exe, victory.exe에 셰이더 힙 1GB.
    public static string WriteProfile() {
        string nip = Path.Combine(Dir, "cnf.nip");
        var x = new StringBuilder();
        x.Append("<?xml version=\"1.0\" encoding=\"utf-16\"?>\r\n");
        x.Append("<ArrayOfProfile xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n");
        x.Append("  <Profile>\r\n    <ProfileName>cnf</ProfileName>\r\n    <Executeables>\r\n");
        foreach (string e in new[] { "larp.exe", Cnf.GameExe, "victory.exe" }) x.Append("      <string>").Append(e).Append("</string>\r\n");
        x.Append("    </Executeables>\r\n    <Settings>\r\n      <ProfileSetting>\r\n");
        x.Append("        <SettingNameInfo>Experimental - The amount of VA space in bytes reserved for the shader heap</SettingNameInfo>\r\n");
        x.Append("        <SettingID>").Append(SettingId).Append("</SettingID>\r\n");
        x.Append("        <SettingValue>").Append(Value).Append("</SettingValue>\r\n");
        x.Append("        <ValueType>Dword</ValueType>\r\n      </ProfileSetting>\r\n    </Settings>\r\n  </Profile>\r\n</ArrayOfProfile>\r\n");
        File.WriteAllText(nip, x.ToString(), Encoding.Unicode);
        return nip;
    }

    /// 관리자 권한으로 조용히 넣기 (Windows 권한 확인 창이 뜹니다). 끝난 뒤 종료 코드.
    public static int Import(string nip) {
        var psi = new ProcessStartInfo(Exe, "-silentImport \"" + nip + "\"") { UseShellExecute = true, Verb = "runas", WorkingDirectory = Dir };
        using (var p = Process.Start(psi)) {
            if (!p.WaitForExit(60000)) return -2;
            return p.ExitCode;
        }
    }

    public static bool Applied { get { return Conf.Get("nvidia", "") == "1"; } }

    // ---- 원래대로: 드라이버 설정에서 셰이더 힙(0x001ABC0F)만 지웁니다 (드라이버 기본값으로) ----
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr QueryFn(uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NoArg();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SessionOut(out IntPtr session);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SessionFn(IntPtr session);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FindProfile(IntPtr session, [MarshalAs(UnmanagedType.LPArray)] ushort[] name, out IntPtr profile);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FindApp(IntPtr session, [MarshalAs(UnmanagedType.LPArray)] ushort[] name, out IntPtr profile, IntPtr app);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int DeleteSetting(IntPtr session, IntPtr profile, uint id);
    [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr NvQuery(uint id);

    static T Fn<T>(uint id) where T : class {
        IntPtr f = NvQuery(id);
        if (f == IntPtr.Zero) throw new Exception("NVAPI 함수 " + id.ToString("X8") + " 없음");
        return (T)(object)Marshal.GetDelegateForFunctionPointer(f, typeof(T));
    }

    static ushort[] Text(string s) { var b = new ushort[2048]; for (int i = 0; i < s.Length && i < 2047; i++) b[i] = s[i]; return b; }

    /// 관리자 권한으로 돌 때 (`--nv-revert`): larp·게임 exe가 든 프로필과 스까런처·larp가 만드는 프로필에서
    /// 셰이더 힙 설정을 지웁니다. 0 성공, 1 실패, 2 관리자 권한 필요.
    public static int RevertNow() {
        try {
            if (Fn<NoArg>(0x0150E828)() != 0) return 1;                     // NvAPI_Initialize
            IntPtr session;
            if (Fn<SessionOut>(0x0694D52E)(out session) != 0) return 1;      // DRS_CreateSession
            try {
                if (Fn<SessionFn>(0x375DBD6B)(session) != 0) return 1;      // DRS_LoadSettings
                var findApp = Fn<FindApp>(0xEEE566B2);                      // DRS_FindApplicationByName
                var findProfile = Fn<FindProfile>(0x7E4A9A0B);              // DRS_FindProfileByName
                var delete = Fn<DeleteSetting>(0xE4A26362);                 // DRS_DeleteProfileSetting
                var profiles = new List<IntPtr>();
                IntPtr app = Marshal.AllocHGlobal(12296);
                try {
                    foreach (string exe in new[] { "larp.exe", Cnf.GameExe, "victory.exe" }) {
                        for (int i = 0; i < 12296; i++) Marshal.WriteByte(app, i, 0);
                        Marshal.WriteInt32(app, 12296 | (1 << 16));          // NVDRS_APPLICATION_VER1
                        IntPtr prof;
                        if (findApp(session, Text(exe), out prof, app) == 0 && prof != IntPtr.Zero && !profiles.Contains(prof)) profiles.Add(prof);
                    }
                } finally { Marshal.FreeHGlobal(app); }
                foreach (string name in new[] { "cnf", "larp", "Larp (shader heap)" }) {
                    IntPtr prof;
                    if (findProfile(session, Text(name), out prof) == 0 && prof != IntPtr.Zero && !profiles.Contains(prof)) profiles.Add(prof);
                }
                foreach (IntPtr prof in profiles) {
                    int r = delete(session, prof, SettingId);
                    if (r == -137) return 2;                                 // INVALID_USER_PRIVILEGE
                }
                int saved = Fn<SessionFn>(0xFCBC7E14)(session);              // DRS_SaveSettings
                if (saved == -137) return 2;
                return saved == 0 ? 0 : 1;
            } finally { try { Fn<SessionFn>(0xDAD9CFF8)(session); } catch { } }  // DRS_DestroySession
        } catch { return 1; }
    }

    /// 이 런처를 관리자 권한으로 한 번 더 띄워 RevertNow를 합니다 (Windows 권한 확인 창).
    public static int Revert() {
        var psi = new ProcessStartInfo(Application.ExecutablePath, "--nv-revert") { UseShellExecute = true, Verb = "runas" };
        using (var p = Process.Start(psi)) { if (!p.WaitForExit(60000)) return -2; return p.ExitCode; }
    }
}

/// 키보드·마우스: larp 자체 기능 (gamingwithhomie판, CNF 폴더의 controls.ini).
static class Input {
    // larp(gamingwithhomie판)의 자체 마우스·키보드 (LARP_CONTROLS=mnk)와 그 키 파일 CNF폴더\controls.ini.
    // 예전 스까런처 마우스 DLL(bin\xinput1_4.dll)은 쓰지 않습니다 (켜져 있으면 .off로 꺼 둠).
    static string Bin { get { return Path.Combine(Cnf.Folder, "bin"); } }
    static string Dll { get { return Path.Combine(Bin, "xinput1_4.dll"); } }
    public static string Bindings { get { return Path.Combine(Cnf.Folder, "controls.ini"); } }

    /// 스까 상황별 키보드·마우스(입력 DLL)를 켰는지: 켤 때만 DLL을 넣고 빌드 자체 키보드·마우스는 끕니다.
    public static bool MouseOn { get { return Conf.Get("skka-input", "0") == "1"; } }
    /// 키보드·마우스 끄기 (패드만): 빌드 자체 키보드·마우스를 LARP_CONTROLS=pad로 끔.
    public static bool KbmOff { get { return Conf.Get("kbm-off", "0") == "1"; } }
    /// KBM 확장 모드: 0=기본, 1=KBM-Plus 1번(5종+지도 DLL), 2=순정 2번(Classic PC + 퍼즐 3배).
    public static int KbmMode { get { int v; return int.TryParse(Conf.Get("kbm-mode", "0"), out v) ? v : 0; } }
    public static bool IsKbmPlus { get { return !MouseOn && !KbmOff && KbmMode == 1; } }
    public static bool IsKbmNative2 { get { return !MouseOn && !KbmOff && KbmMode == 2; } }

    /// 키보드 방식: "larp" (gamingwithhomie판 larp 자체, controls.ini) 또는 "old" (예전 스까런처 xinput DLL, 상황별 키 bindings.ini).
    public static bool OldKeys { get { return true; } }
    /// 마우스(시점) 방식: "larp" (스틱처럼) 또는 "old" (xinput DLL이 카메라를 직접 돌림, 다너식).
    public static bool OldLook { get { return true; } }
    /// 마우스 "direct": larp v1.1.0에 들어온 다너식 1:1 카메라 (LARP_MOUSE_CAMERA=direct, DLL 없이).
    public static bool DirectLook { get { return false; } }
    /// 순정판: CNF 원본엔 키보드·마우스도 PS 패드도 없어서, 둘 중 하나라도 켜면 DLL이 맡습니다.
    public static bool NeedsDll { get { return Edition.Original ? MouseOn || Conf.Get("ps", "1") == "1" : MouseOn && (OldKeys || OldLook); } }
    public static string OldBindings { get { return Path.Combine(Bin, "bindings.ini"); } }
    static string OldIni { get { return Path.Combine(Bin, "skka-input.ini"); } }
    const float OldBaseSens = 0.0015f;
    /// 지금 방식의 키 파일.
    public static string KeyFile { get { return (IsKbmPlus || IsKbmNative2) ? Bindings : (OldKeys ? OldBindings : Bindings); } }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern bool WritePrivateProfileString(string section, string key, string value, string file);
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int GetPrivateProfileString(string section, string key, string def, StringBuilder ret, int size, string file);
    static string OldValue(string key, string def) { var sb = new StringBuilder(64); GetPrivateProfileString("input", key, def, sb, 64, OldIni); return sb.ToString(); }

    /// 예전 방식: DLL이 읽는 skka-input.ini (마우스 켬, 패드는 larp의 SDL이 읽으므로 DLL의 듀얼센스는 끔)와 bindings.ini.
    public static void PrepareOld() {
        Directory.CreateDirectory(Bin);
        string off = Dll + ".off";
        if (!File.Exists(Dll) && File.Exists(off)) { try { File.Move(off, Dll); } catch { } }
        WritePrivateProfileString("input", "mouse", !Edition.Original || MouseOn ? "1" : "0", OldIni);
        WritePrivateProfileString("input", "dualsense", Edition.Original && Conf.Get("ps", "1") == "1" ? "1" : "0", OldIni);
        WritePrivateProfileString("input", "keys", OldKeys ? "1" : "0", OldIni);
        WritePrivateProfileString("input", "look", OldLook ? "1" : "0", OldIni);
        if (OldKeys && !File.Exists(OldBindings)) WriteOldBindings();
    }

    /// 예전 방식의 기본 키 (DLL에 든 기본값과 같음: IndianStalker/larp-mouse-keyboard 기준).
    public static void WriteOldBindings() {
        File.WriteAllText(OldBindings,
            "# 스까런처 마우스·키보드 키 배치 (다너 형식). 버튼 = 키, 키 (여러 개는 쉼표).\r\n" +
            "# 게임 안 F4 치트 → 키 배치에서 상황별(걷기·조준·차량·자전거·항공기)로 바꿀 수 있고, 바로 적용됩니다. [ ]로 감도.\r\n" +
            "# Mouse1 왼쪽, Mouse2 오른쪽, Mouse3 휠 누르기, Mouse4/5 옆 버튼.\r\n" +
            "MoveUp = W\r\nMoveDown = S\r\nMoveLeft = A\r\nMoveRight = D\r\nRT = Mouse1, C\r\nLT = Mouse2, Z\r\nA = Space\r\nB = R, Backspace\r\nX = X\r\nY = F\r\n" +
            "LB = Tab\r\nRB = Q, E\r\nLS = Shift\r\nRS = Mouse3, H\r\nMenu = Esc\r\nView = V\r\nDpadUp = Up\r\nDpadDown = Down\r\nDpadLeft = Left\r\nDpadRight = Right\r\n" +
            "LookUp = I\r\nLookDown = K\r\nLookLeft = J\r\nLookRight = L\r\n\r\n" +
            "[차량]\r\nRT = W\r\nMoveUp = LShift\r\nMoveDown = LCtrl\r\nLB = Tab\r\nB = Space\r\nX = R\r\n\r\n" +
            "[비행]\r\nRT = Mouse1, C\r\nLT = Mouse2, Z\r\nMoveUp = W\r\nMoveDown = S\r\nRB = Q, E\r\nLB = Tab\r\n",
            new UTF8Encoding(false));
    }

    /// 예전 마우스 DLL이 있으면 끔 (larp 자체 기능과 겹치지 않게).
    public static void DisableOldDll() {
        try {
            if (!File.Exists(Dll)) return;
            string off = Dll + ".off";
            if (File.Exists(off)) File.Delete(off);
            File.Move(Dll, off);
        } catch { }
    }

    static string Value(string key, string def) {
        try {
            if (File.Exists(Bindings))
                foreach (string line in File.ReadAllLines(Bindings, Encoding.UTF8)) {
                    string body = line.Split(';', '#')[0];
                    int eq = body.IndexOf('=');
                    if (eq > 0 && body.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return body.Substring(eq + 1).Trim();
                }
        } catch { }
        return def;
    }
    static void SetValue(string key, string value) {
        if (!File.Exists(Bindings)) WriteDefaultBindings();
        var lines = new List<string>(File.ReadAllLines(Bindings, Encoding.UTF8));
        bool found = false;
        for (int n = 0; n < lines.Count; n++) {
            string body = lines[n].Split(';', '#')[0];
            int eq = body.IndexOf('=');
            if (eq > 0 && body.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) { lines[n] = key + " = " + value; found = true; break; }
        }
        if (!found) lines.Insert(0, key + " = " + value);
        File.WriteAllText(Bindings, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
    }

    /// 감도 (larp 배율, 1.0이 기본).
    public static float Sens { get {
        float f;
        if (OldLook) return float.TryParse(OldValue("mouse_sens", "0.0015"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) && f > 0 ? f / OldBaseSens : 1.0f;
        return float.TryParse(Value("sensitivity", "1.0"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) && f > 0 ? f : 1.0f; } }
    public static bool InvertY { get { string v = OldLook ? OldValue("invert_y", "0") : Value("invert_y", "0"); return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase); } }
    public static void SetSens(float v) {
        if (OldLook) { WritePrivateProfileString("input", "mouse_sens", (v * OldBaseSens).ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture), OldIni); return; }
        SetValue("sensitivity", v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)); }
    public static void SetInvertY(bool v) {
        if (OldLook) { WritePrivateProfileString("input", "invert_y", v ? "1" : "0", OldIni); return; }
        SetValue("invert_y", v ? "1" : "0"); }

    public static void Set(bool? dualsense, bool? mouse) {
        bool mo = mouse ?? MouseOn;
        Conf.Set("mouse", mo ? "1" : "0");
        if (mo && !OldKeys && !File.Exists(Bindings)) WriteDefaultBindings();
        if (NeedsDll) PrepareOld(); else DisableOldDll();
    }

    /// larp의 기본 키 그대로 (gamingwithhomie판 docs/controls.example.ini).
    public static void WriteDefaultBindings() {
        File.WriteAllText(Bindings,
            "; 스까런처 키보드·마우스 키 (larp 자체 기능, gamingwithhomie판 controls.ini 형식).\r\n" +
            "; 게임 안 F4 → 키 배치에서도 바꿀 수 있고, 바꾸면 바로 적용됩니다. [ ]로 감도.\r\n" +
            "; 마우스: 왼쪽 = 사격·가속(RT), 오른쪽 = 조준·브레이크(LT), 휠 누르기 = RS, 옆 버튼 4/5 = LB/RB, 휠 = 무기 넘기기.\r\n" +
            "sensitivity = 1.0\r\ninvert_y = 0\r\nwheel_invert = 0\r\nvehicle_auto_center = 1\r\n\r\n" +
            "; 이동 (왼쪽 스틱)\r\nmove_up = W\r\nmove_down = S\r\nmove_left = A\r\nmove_right = D\r\n\r\n" +
            "; 동작\r\nsprint = SHIFT\r\nconfirm = ENTER\r\njump = SPACE\r\nreload = R\r\ncancel = BACKSPACE\r\nenter_vehicle = F\r\ninteract = E\r\n" +
            "weapon_wheel = TAB\r\ncover = Q\r\ncrouch = CTRL\r\nlook_behind = C\r\nview = V\r\nmenu = ESC\r\npause = P\r\nmap = M\r\n\r\n" +
            "; 키보드로 조준·사격 (마우스 오른쪽·왼쪽과 같이)\r\naim_key = Z\r\nshoot_key = X\r\n\r\n" +
            "; 십자키\r\ndpad_up = UP\r\ndpad_down = DOWN\r\ndpad_left = LEFT\r\ndpad_right = RIGHT\r\n",
            new UTF8Encoding(false));
    }
}

/// 그래픽카드: 엔비디아면 larp.exe(스까런처판), 라데온이면 larp-amd.exe(AMD판을 합친 스까런처판).
/// launcher.ini의 gpu = auto(자동 감지) | nvidia | amd.
static class Gpu {
    static string detected;
    /// 설치된 그래픽카드: "nvidia", "amd" 또는 "" (드라이버 등록 정보의 제조사 번호: 10DE 엔비디아, 1002 AMD).
    /// 둘 다 있으면(내장 라데온 + 엔비디아 등) 엔비디아.
    public static string Detected {
        get {
            if (detected != null) return detected;
            bool nv = false, amd = false;
            try {
                using (var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")) {
                    if (cls != null)
                        foreach (string sub in cls.GetSubKeyNames())
                            try {
                                using (var k = cls.OpenSubKey(sub)) {
                                    string id = (k == null ? null : k.GetValue("MatchingDeviceId") as string) ?? "";
                                    id = id.ToLowerInvariant();
                                    if (id.Contains("ven_10de")) nv = true;
                                    if (id.Contains("ven_1002")) amd = true;
                                }
                            } catch { }
                }
            } catch { }
            detected = nv ? "nvidia" : amd ? "amd" : "";
            return detected;
        }
    }
    public static string Choice { get { return Conf.Get("gpu", "auto"); } }
    public static bool Amd { get { string c = Choice; return c == "amd" || (c != "nvidia" && Detected == "amd"); } }
    public static string Name(string g) { return g == "amd" ? "라데온 (AMD)" : g == "nvidia" ? "엔비디아" : "알 수 없음"; }
}

/// 빌드 폴더의 셰이더 캐시: cache\shaders와 cache\pipelines\blobs-* (DelusionFix가 새 버전에서 새로 만들라고 하는 것).
static class ShaderCache {
    static List<string> Dirs(string folder) {
        var dirs = new List<string>();
        string cache = Path.Combine(folder, "cache");
        string sh = Path.Combine(cache, "shaders");
        if (Directory.Exists(sh)) dirs.Add(sh);
        string pl = Path.Combine(cache, "pipelines");
        if (Directory.Exists(pl)) dirs.AddRange(Directory.GetDirectories(pl, "blobs-*"));
        return dirs;
    }
    public static bool HasAny(string folder) { return Dirs(folder).Count > 0; }
    public static long SizeMb(string folder) {
        long n = 0;
        try { foreach (string d in Dirs(folder)) foreach (string f in Directory.GetFiles(d, "*", SearchOption.AllDirectories)) n += new FileInfo(f).Length; } catch { }
        return n / (1024 * 1024);
    }
    /// 지우고, 실패하면 그 이유 (null: 다 지움).
    public static string Reset(string folder) {
        string err = null;
        foreach (string d in Dirs(folder)) { try { Directory.Delete(d, true); } catch (Exception e) { err = e.Message; } }
        return err;
    }
}

/// 엔비디아 셰이더 힙 (드라이버 설정 0x001ABC0F): 빌드의 larp.exe가 가진 `nv-profile`로 읽고 넣음
/// (configure.cmd 4단계와 같음: larp.exe가 실제로 들어 있는 드라이버 프로필에 넣음).
static class ShaderHeap {
    /// 지금 드라이버 값: MB (0 = 설정 없음, 드라이버 기본 512MB), -1 = 모름 (엔비디아가 아니거나 이 빌드에 확인 기능이 없음).
    public static int ReadMb(string larp) {
        try {
            if (!File.Exists(larp)) return -1;
            var i = new ProcessStartInfo(larp, "nv-profile") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(larp) };
            using (var p = Process.Start(i)) {
                var err = p.StandardError.ReadToEndAsync();
                string o = p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } return -1; }
                o += err.Result;
                var m = System.Text.RegularExpressions.Regex.Match(o, @"shader heap (\d+) MiB");
                if (m.Success) return int.Parse(m.Groups[1].Value);
                if (o.Contains("shader heap not set")) return 0;
                return -1;
            }
        } catch { return -1; }
    }

    /// `larp nv-profile --mb N`을 관리자 권한으로 (권한 확인 창). 0 성공, -2 취소, 그 밖은 실패 코드.
    public static int Apply(string larp, int mb) {
        try {
            var i = new ProcessStartInfo(larp, "nv-profile --mb " + mb) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Path.GetDirectoryName(larp) };
            using (var p = Process.Start(i)) { p.WaitForExit(60000); return p.HasExited ? p.ExitCode : -1; }
        } catch (System.ComponentModel.Win32Exception) { return -2; }
    }

    public static int ChosenMb { get { return Conf.Get("heap-mb", "1024") == "2048" ? 2048 : 1024; } }
}

static class Bundled {
    static Stream Res(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

    static bool Same(string path, Stream s) {
        if (!File.Exists(path) || new FileInfo(path).Length != s.Length) return false;
        using (var f = File.OpenRead(path)) {
            var a = new byte[1 << 16]; var b = new byte[1 << 16];
            s.Position = 0;
            while (true) {
                int n = f.Read(a, 0, a.Length), m = s.Read(b, 0, b.Length);
                if (n != m) return false;
                if (n == 0) return true;
                for (int i = 0; i < n; i++) if (a[i] != b[i]) return false;
            }
        }
    }

    /// 부속 파일(DLSS, FSR, 스트림라인, D3D12, 셰이더 교체, VC 런타임)이 다 있는지.
    static bool RuntimeOk(string bin) {
        foreach (string f in new[] { @"dlss\nvngx_dlss.dll", @"fsr\amd_fidelityfx_loader_dx12.dll", @"D3D12\D3D12Core.dll", "msvcp140.dll", "vcruntime140.dll", @"streamline\sl.interposer.dll" })
            if (!File.Exists(Path.Combine(bin, f))) return false;
        return Directory.Exists(Path.Combine(bin, "shader-replace"));
    }

    /// 들어 있는 부속 파일 묶음을 `folder`에 풉니다 (`all`: 있는 파일도 다시).
    static void Runtime(string folder, bool all) {
        using (var s = Res("cnf-runtime.zip")) {
            if (s == null) return;
            using (var a = new System.IO.Compression.ZipArchive(s, System.IO.Compression.ZipArchiveMode.Read))
                foreach (var e in a.Entries) {
                    if (e.FullName.EndsWith("/")) continue;
                    string to = Path.Combine(folder, e.FullName.Replace('/', Path.DirectorySeparatorChar));
                    if (!all && File.Exists(to) && Same(to, e)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    using (var src = e.Open()) using (var dst = File.Create(to)) src.CopyTo(dst);
                }
        }
    }

    public static void Install(string folder) { Install(folder, false); }

    /// menyoo 트레이너 (joeplenty/menyoo-dx12, 스까런처판: F4, 차량 즐겨찾기). dxgi.dll·주소표·이름표는
    /// 늘 새것으로, 설정·즐겨찾기 등 나머지는 없을 때만 넣습니다.
    static void Menyoo(string bin, bool on) {
        string dll = Path.Combine(bin, "dxgi.dll"), off = dll + ".off";
        if (!on) {
            if (File.Exists(dll)) { if (File.Exists(off)) File.Delete(off); File.Move(dll, off); }
            return;
        }
        if (File.Exists(off) && !File.Exists(dll)) File.Delete(off);
        using (var s = Res("menyoo.zip")) {
            if (s == null) return;
            using (var a = new System.IO.Compression.ZipArchive(s, System.IO.Compression.ZipArchiveMode.Read))
                foreach (var e in a.Entries) {
                    if (e.FullName.EndsWith("/")) continue;
                    string to = Path.Combine(bin, e.FullName.Replace('/', Path.DirectorySeparatorChar));
                    bool fresh = e.FullName == "dxgi.dll" || e.Name == "rvas.json" || e.Name == "names.json" || e.Name == "ko-KR.json"
                        // 설정은 스까런처판 모양(예전 F4 메뉴, 한국어)이 아니면 한 번 바꿔 넣음 (그 뒤로는 그대로).
                        || (e.Name == "menyooConfig.ini" && File.Exists(to) && !File.ReadAllText(to).Contains("skka-style 4"));
                    if (File.Exists(to) && (!fresh || Same(to, e))) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    using (var src = e.Open()) using (var dst = File.Create(to)) src.CopyTo(dst);
                }
        }
        // 자동 날씨 설정: menyoo가 읽음 (menyooStuff\skka-weather.ini).
        try {
            string w = Path.Combine(Path.Combine(bin, "menyooStuff"), "skka-weather.ini");
            Directory.CreateDirectory(Path.GetDirectoryName(w));
            string body = "# 스까런처가 쓰는 파일입니다. 런처 '게임 시작' 탭 → 자동 날씨에서 바꾸세요.\r\n"
                + "enabled = " + Conf.Get("weather", "0") + "\r\n"
                + "interval_min = " + Conf.Get("weather-freq", "12") + "\r\n"
                + "rain = " + Conf.Get("weather-rain", "1") + "\r\n"
                + "rare = " + Conf.Get("weather-rare", "1") + "\r\n";
            if (!File.Exists(w) || File.ReadAllText(w) != body) File.WriteAllText(w, body);
        } catch { }
        // 한국어만: 다른 언어 파일(es-ES, fr-FR, pt-BR 등)은 지움.
        string langs = Path.Combine(Path.Combine(bin, "menyooStuff"), "languages");
        if (Directory.Exists(langs))
            foreach (string f in Directory.GetFiles(langs, "*.json"))
                if (!Path.GetFileName(f).Equals("ko-KR.json", StringComparison.OrdinalIgnoreCase)) { try { File.Delete(f); } catch { } }
    }

    static bool Same(string path, System.IO.Compression.ZipArchiveEntry e) {
        if (new FileInfo(path).Length != e.Length) return false;
        using (var a = e.Open()) using (var b = File.OpenRead(path)) {
            var x = new byte[65536]; var y = new byte[65536];
            while (true) {
                int n = 0; while (n < x.Length) { int r = a.Read(x, n, x.Length - n); if (r == 0) break; n += r; }
                int m = b.Read(y, 0, n);
                if (m != n) return false;
                for (int i = 0; i < n; i++) if (x[i] != y[i]) return false;
                if (n < x.Length) return true;
            }
        }
    }

    public static void Install(string folder, bool repair) {
        string bin = Path.Combine(folder, "bin");
        Directory.CreateDirectory(bin);
        // 스까 상황별 키보드·마우스 / KBM-Plus 1번 / 순정 2번 / 끄기 처리.
        string xin = Path.Combine(bin, "xinput1_4.dll");
        string ctrl = Path.Combine(folder, "controls.ini");
        if (Input.MouseOn) {
            using (var s = Res("xinput1_4.dll")) {
                if (s != null && !Same(xin, s)) { s.Position = 0; using (var f = File.Create(xin)) s.CopyTo(f); }
            }
            try { Input.PrepareOld(); } catch { }
        } else if (Input.IsKbmPlus) {
            using (var s = Res("kbm-plus.dll")) {
                if (s != null && !Same(xin, s)) { s.Position = 0; using (var f = File.Create(xin)) s.CopyTo(f); }
            }
            try {
                bool needWrite = !File.Exists(ctrl);
                if (!needWrite) {
                    string cur = File.ReadAllText(ctrl, Encoding.UTF8);
                    if (!cur.Contains("map_mouse") || cur.Contains("KBM Mode 2")) needWrite = true;
                }
                if (needWrite) using (var s = Res("controls-mode1.ini")) if (s != null) { using (var f = File.Create(ctrl)) s.CopyTo(f); }
            } catch { }
        } else {
            // 스까 상황별 키·KBM-Plus를 안 쓰면 입력 DLL을 .off로 끔 (남아 있으면 패드/빌드 키마와 겹칠 수 있음).
            try {
                if (File.Exists(xin)) {
                    byte[] bytes = File.ReadAllBytes(xin);
                    string asc = Encoding.ASCII.GetString(bytes);
                    bool ours = Encoding.Unicode.GetString(bytes).Contains("skka-input.ini")
                        || (bytes.Length > 1 && Encoding.Unicode.GetString(bytes, 1, bytes.Length - 1).Contains("skka-input.ini"))
                        || asc.Contains("skka-input.ini")
                        || asc.Contains("MenyooDX12MenuOpen")
                        || asc.Contains("larp-kbm-plus.log")
                        || asc.Contains("LarpKbmPlusSink");
                    if (ours) {
                        if (File.Exists(xin + ".off")) File.Delete(xin + ".off");
                        File.Move(xin, xin + ".off");
                    }
                }
            } catch { }
            // 혹시 남더라도 키보드 가상 패드는 끄게 (DLL이 읽는 설정).
            try {
                string ini = Path.Combine(bin, "skka-input.ini");
                if (File.Exists(ini)) { string t = File.ReadAllText(ini); if (t.Contains("mouse=1")) File.WriteAllText(ini, t.Replace("mouse=1", "mouse=0")); }
            } catch { }
            if (Input.IsKbmNative2) {
                try {
                    bool needWrite = !File.Exists(ctrl);
                    if (!needWrite) {
                        string cur = File.ReadAllText(ctrl, Encoding.UTF8);
                        if (cur.Contains("KBM Mode 1") || cur.Contains("flight_throttle_up")) needWrite = true;
                    }
                    if (needWrite) using (var s = Res("controls-mode2.ini")) if (s != null) { using (var f = File.Create(ctrl)) s.CopyTo(f); }
                } catch { }
            }
        }
        // F4 치트 = menyoo (bin\\dxgi.dll + bin\\menyooStuff). 끄면 dxgi.dll을 .off로.
        try { Menyoo(bin, Conf.Get("cheats", "1") == "1"); } catch { }
    }
}

/// 빌드에 안 들어 있는 DLSS·스트림라인(DLSS 프레임 생성)·FSR 파일: 빌드의 configure.cmd가 받는 것과 같은 것을
/// NVIDIA·AMD 공식 GitHub에서 받아 SHA-256을 확인하고 bin\dlss, bin\streamline, bin\fsr에 넣습니다 (관리자 권한 필요 없음).
static class Libraries {
    public sealed class Set {
        public string Name, What, Size, Base, Archive, ArchiveSha, Inside;
        public string[][] Files;   // { 파일 이름, SHA-256 (압축 안 파일은 "") }
    }

    public static readonly Set[] Sets = {
        // DelusionFix 1.5부터 배포판에 없는 기본 실행 파일 (configure.cmd가 받던 것).
        new Set { Name = "D3D12", What = "DirectX 12 Agility SDK (게임 실행에 필요)", Size = "약 33MB",
            Archive = "https://api.nuget.org/v3-flatcontainer/microsoft.direct3d.d3d12/1.620.2/microsoft.direct3d.d3d12.1.620.2.nupkg",
            ArchiveSha = "70489669c2bbeaf318b62d72b0ac3e753d521387bfc848c9763791c4e920bfcc", Inside = "build/native/bin/x64/",
            Files = new[] { new[] { "D3D12Core.dll", "" }, new[] { "d3d12SDKLayers.dll", "" } } },
        new Set { Name = ".", What = "SDL3 (패드·듀얼센스 인식)", Size = "약 1MB",
            Archive = "https://github.com/libsdl-org/SDL/releases/download/release-3.4.0/SDL3-3.4.0-win32-x64.zip",
            ArchiveSha = "fdb00563e2a17e7125681da0e8b06afcc7e0ef7ab73b7edcd8f2f7bd0ae73d3e", Inside = "",
            Files = new[] { new[] { "SDL3.dll", "" } } },
        new Set { Name = "dlss", What = "NVIDIA DLSS (RTX 카드 업스케일, 레이 리컨스트럭션)", Size = "약 107MB",
            Base = "https://github.com/NVIDIA/DLSS/raw/9981c6350dc58c0ce21f024fd65e31e851c31689/lib/Windows_x86_64/rel",
            Files = new[] { new[] { "nvngx_dlss.dll", "d00b5b0ab29c3ca101b70c3a5ecb3a01b7ef33766a3383a28a18623083e6123e" },
                // 레이 리컨스트럭션 (DLSS RR, dilih·DelusionFix의 upscaler = dlss-rr)
                new[] { "nvngx_dlssd.dll", "b49435ae346f227feafe7bbe937d88277ea0ee7323975ec06488f377fdb46cee" } } },
        new Set { Name = "streamline", What = "NVIDIA 스트림라인 (DLSS 프레임 생성, RTX 40·50)", Size = "압축 276MB 중 10MB",
            Archive = "https://github.com/NVIDIA-RTX/Streamline/releases/download/v2.14.16/streamline-sdk-v2.14.16.zip",
            ArchiveSha = "32041e51db0cab709a271b72a352281b690c2abbd669a827809401a5dd23956b", Inside = "bin/x64/",
            Files = new[] { new[] { "sl.interposer.dll", "" }, new[] { "sl.common.dll", "" }, new[] { "sl.dlss_g.dll", "" }, new[] { "sl.reflex.dll", "" }, new[] { "sl.pcl.dll", "" }, new[] { "nvngx_dlssg.dll", "" } } },
        new Set { Name = "fsr", What = "AMD FSR (업스케일·프레임 생성, 모든 카드)", Size = "약 84MB",
            Base = "https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/raw/7539ae8b6568ad29ed78a753404351daf3b5cca7/Kits/FidelityFX/signedbin",
            Files = new[] {
                new[] { "amd_fidelityfx_loader_dx12.dll", "e2191d3c0828be45eb8affd4e3ec0378f2293adc345b772a7170edcf3b021ecb" },
                new[] { "amd_fidelityfx_upscaler_dx12.dll", "aad4fccccb29084a655f9a4f9f613bd22c8c03fb4a0f8840148cc6543b4ccace" },
                new[] { "amd_fidelityfx_framegeneration_dx12.dll", "e6843252f58b0341a0d80f6a20bc0d840643ee95bc48c22cac08745344577bb6" } } },
    };

    public static List<string> Missing(string bin, Set s) {
        var m = new List<string>();
        foreach (var f in s.Files) if (!File.Exists(Path.Combine(Path.Combine(bin, s.Name), f[0]))) m.Add(f[0]);
        return m;
    }

    public static List<Set> MissingSets(string bin) {
        var l = new List<Set>();
        foreach (var s in Sets) if (Missing(bin, s).Count > 0) l.Add(s);
        return l;
    }

    static string Sha(string file) {
        using (var h = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(file))
            return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
    }

    static void Fetch(string url, string to, Action<string> say, string label) {
        System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072; // TLS 1.2
        using (var w = new System.Net.WebClient()) {
            var done = new System.Threading.ManualResetEvent(false);
            Exception error = null;
            int last = -1;
            w.DownloadProgressChanged += delegate(object o, System.Net.DownloadProgressChangedEventArgs e) {
                if (e.ProgressPercentage != last) { last = e.ProgressPercentage; say(label + " 받는 중... " + e.ProgressPercentage + "%"); }
            };
            w.DownloadFileCompleted += delegate(object o, System.ComponentModel.AsyncCompletedEventArgs e) { error = e.Error; done.Set(); };
            w.DownloadFileAsync(new Uri(url), to);
            done.WaitOne();
            if (error != null) throw error;
        }
    }

    /// 빠진 파일을 받습니다 (`say`: 진행 상황). 실패하면 예외.
    public static void Download(string bin, Set s, Action<string> say) {
        string dir = Path.Combine(bin, s.Name);
        Directory.CreateDirectory(dir);
        var missing = Missing(bin, s);
        if (missing.Count == 0) return;
        if (s.Archive != null) {
            string part = Path.Combine(dir, "archive.part");
            Fetch(s.Archive, part, say, s.What);
            if (Sha(part) != s.ArchiveSha) { File.Delete(part); throw new Exception(s.What + ": 받은 압축이 원래 파일과 다릅니다 (SHA-256)."); }
            try {
                using (var z = System.IO.Compression.ZipFile.OpenRead(part))
                    foreach (string f in missing) {
                        System.IO.Compression.ZipArchiveEntry entry = null;
                        foreach (var e in z.Entries) if (e.FullName == s.Inside + f) { entry = e; break; }
                        if (entry == null) throw new Exception(s.What + ": 압축 안에 " + f + "가 없습니다.");
                        System.IO.Compression.ZipFileExtensions.ExtractToFile(entry, Path.Combine(dir, f), true);
                    }
            } finally { try { File.Delete(part); } catch { } }
        } else {
            foreach (var f in s.Files) {
                if (!missing.Contains(f[0])) continue;
                string part = Path.Combine(dir, f[0] + ".part");
                Fetch(s.Base + "/" + f[0], part, say, f[0]);
                if (Sha(part) != f[1]) { File.Delete(part); throw new Exception(f[0] + ": 받은 파일이 원래 파일과 다릅니다 (SHA-256)."); }
                string to = Path.Combine(dir, f[0]);
                if (File.Exists(to)) File.Delete(to);
                File.Move(part, to);
            }
        }
    }
}

/// 빌드 폴더의 options.ini (DelusionFix의 configure.cmd가 쓰는 파일): `key = value`, `;`·`#`은 주석.
static class BuildOptions {
    static string File_(string folder) { return Path.Combine(folder, "options.ini"); }
    public static string Get(string folder, string key, string otherwise) {
        try {
            foreach (string raw in File.ReadAllLines(File_(folder), Encoding.UTF8)) {
                string l = raw; int c = l.IndexOfAny(new[] { ';', '#' }); if (c >= 0) l = l.Substring(0, c);
                int eq = l.IndexOf('=');
                if (eq > 0 && l.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return l.Substring(eq + 1).Trim();
            }
        } catch { }
        return otherwise;
    }
    public static void Set(string folder, string key, string value) {
        var lines = new List<string>(File.Exists(File_(folder)) ? File.ReadAllLines(File_(folder), Encoding.UTF8) : new string[0]);
        bool done = false;
        for (int i = 0; i < lines.Count; i++) {
            string l = lines[i]; int eq = l.IndexOf('=');
            if (!l.TrimStart().StartsWith(";") && !l.TrimStart().StartsWith("#") && eq > 0 && l.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) { lines[i] = key + " = " + value; done = true; }
        }
        if (!done) lines.Add(key + " = " + value);
        File.WriteAllLines(File_(folder), lines.ToArray(), new UTF8Encoding(false));
    }
    /// licenses (none, all, ultimate, vcp, 쉼표로 여럿) → LARP_OWNED의 스토어 id.
    public static string OwnedIds(string folder) {
        string v = Get(folder, "licenses", "none").ToLowerInvariant();
        var ids = new List<string>();
        foreach (string n in v == "all" ? new[] { "ultimate", "vcp" } : v.Split(',')) {
            string k = n.Trim();
            if (k == "ultimate" && !ids.Contains("9PN4LLBR8RCH")) ids.Add("9PN4LLBR8RCH");
            if (k == "vcp" && !ids.Contains("9PLVSSH8849X")) ids.Add("9PLVSSH8849X");
        }
        return string.Join(",", ids.ToArray());
    }
}

/// settings.ini: 줄을 그대로 두고 값만 바꿉니다 (larp의 F10 메뉴와 같은 파일).
sealed class SettingsFile {
    public sealed class Option {
        public string Key, Section, English, Value;
        public List<string> Values = new List<string>();
        public int Line;
    }
    public readonly List<string> Lines = new List<string>();
    public readonly List<Option> Options = new List<Option>();
    public readonly string PathName;
    public readonly bool FromTemplate;

    public SettingsFile(string path) {
        PathName = path;
        string text = null;
        if (File.Exists(path)) text = File.ReadAllText(path, Encoding.UTF8);
        else {
            FromTemplate = true;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("settings-template.ini"))
            using (var r = new StreamReader(s, Encoding.UTF8)) text = r.ReadToEnd();
        }
        text = text.Replace("\r\n", "\n");
        // 예전 larp가 만든 settings.ini(와 런처의 틀)에는 해상도 줄이 없어서 [picture] 맨 앞에 넣음 (larp가 읽는 그대로).
        if (!System.Text.RegularExpressions.Regex.IsMatch(text, @"(?m)^\s*resolution\s*=")) {
            int at = text.IndexOf("[picture]\n");
            string block = "\n; Resolution. Output size the title renders at: its window, its back buffers and the targets sized from the output (the render size is a part of it).\n"
                + "; Values: default, 3840x2160, 2560x1440, 1920x1080, 1664x936, 1280x720. Takes effect at the next start: the title makes its window and back buffers at this size once, at start. LARP_RESOLUTION wins over it.\n"
                + "resolution = default\n";
            if (at >= 0) text = text.Insert(at + "[picture]\n".Length, block);
            else text = text + "\n[picture]\n" + block;
        }
        Lines.AddRange(text.Split('\n'));
        string section = "";
        var comments = new List<string>();
        for (int i = 0; i < Lines.Count; i++) {
            string t = Lines[i].Trim();
            if (t.StartsWith("[") && t.EndsWith("]")) { section = t.Substring(1, t.Length - 2); comments.Clear(); continue; }
            if (t.StartsWith(";")) { comments.Add(t.Substring(1).Trim()); continue; }
            if (t.Length == 0) { comments.Clear(); continue; }
            int eq = t.IndexOf('=');
            if (eq <= 0) continue;
            var o = new Option { Key = t.Substring(0, eq).Trim(), Value = t.Substring(eq + 1).Trim(), Section = section, Line = i };
            foreach (string c in comments) {
                if (c.StartsWith("Values:")) o.Values = ParseValues(c.Substring(7));
                else if (o.English == null) o.English = c;
            }
            if (o.Values.Count == 0) o.Values.Add("default");
            // DLSS 레이 리컨스트럭션: 예전 빌드가 만든 설정 파일에는 없어도 고를 수 있게 (dilih·DelusionFix가 앎).
            if (o.Key == "upscaler" && o.Values.Contains("dlss") && !o.Values.Contains("dlss-rr")) o.Values.Insert(o.Values.IndexOf("dlss") + 1, "dlss-rr");
            // MVFG: DelusionFix 자체 프레임 생성 (모든 그래픽카드, 2~4배). 예전 설정 파일에는 없어도 고를 수 있게.
            if (o.Key == "frame_generator" && o.Values.Contains("fsr") && !o.Values.Contains("mvfg")) o.Values.Insert(o.Values.IndexOf("fsr") + 1, "mvfg");
            if (!o.Values.Contains(o.Value)) o.Values.Add(o.Value);
            Options.Add(o);
            comments.Clear();
        }
    }

    /// "default, 0 to 30." → default, 0, 1, ..., 30.
    static List<string> ParseValues(string list) {
        var all = new List<string>();
        // "default, a, b. Takes effect at once. ..." → 값 목록은 첫 ". " 앞까지 (0.25 같은 소수는 그대로).
        string only = list.Trim();
        int stop = only.IndexOf(". ");
        if (stop >= 0) only = only.Substring(0, stop);
        foreach (string raw in only.TrimEnd('.').Split(',')) {
            string v = raw.Trim();
            if (v.Length == 0) continue;
            int to = v.IndexOf(" to ");
            int a, b;
            if (to > 0 && int.TryParse(v.Substring(0, to), out a) && int.TryParse(v.Substring(to + 4), out b) && b >= a && b - a <= 100) {
                for (int n = a; n <= b; n++) all.Add(n.ToString());
            } else all.Add(v);
        }
        return all;
    }

    public void Save() {
        foreach (var o in Options) {
            string line = Lines[o.Line];
            int eq = line.IndexOf('=');
            Lines[o.Line] = line.Substring(0, eq).TrimEnd() + " = " + o.Value;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(PathName));
        File.WriteAllText(PathName, string.Join("\r\n", Lines.ToArray()), new UTF8Encoding(false));
    }
}

/// 화면 크기: 게임 해상도(16:9 다섯 가지, settings.ini의 resolution = F10 메뉴와 같은 값)와
/// 스까런처의 넓은 화면(LARP_ASPECT, 1440줄)을 목록 하나로.
static class ScreenSize {
    public sealed class Item { public string Id, Label, Aspect, Resolution; public bool Header; }

    public static readonly Item[] All = {
        new Item { Header = true, Label = "── 자동 ──" },
        new Item { Id = "default", Label = "게임 기본값", Aspect = "16:9", Resolution = "default" },
        new Item { Header = true, Label = "── 16:9 ──" },
        new Item { Id = "3840x2160", Label = "3840x2160 (4K)", Aspect = "16:9", Resolution = "3840x2160" },
        new Item { Id = "2560x1440", Label = "2560x1440", Aspect = "16:9", Resolution = "2560x1440" },
        new Item { Id = "1920x1080", Label = "1920x1080", Aspect = "16:9", Resolution = "1920x1080" },
        new Item { Id = "1664x936", Label = "1664x936", Aspect = "16:9", Resolution = "1664x936" },
        new Item { Id = "1280x720", Label = "1280x720", Aspect = "16:9", Resolution = "1280x720" },
        new Item { Header = true, Label = "── 21:9 와이드 ──" },
        // 빌드의 진짜 와이드 출력 (LARP_RESOLUTION=3440x1440; DelusionFix·Larp 원본 1.2.3). F10 해상도는 기본값으로 둠.
        new Item { Id = "3440x1440", Label = "3440x1440 (21:9 와이드)", Aspect = "21:9", Resolution = "default" },
    };

    public static Item Find(string id) { foreach (var i in All) if (!i.Header && i.Id == id) return i; return null; }

    /// 모니터(주 화면)의 실제 크기.
    public static Size Monitor { get { return Screen.PrimaryScreen.Bounds.Size; } }

    /// 모니터에 맞는 항목.
    public static Item Recommended() {
        Size m = Monitor;
        if (m.Width <= 0 || m.Height <= 0) return Find("default");
        double r = (double)m.Width / m.Height;
        if (r > 2.2) return Find("3440x1440");   // 21:9 모니터
        foreach (string id in new[] { "3840x2160", "2560x1440", "1920x1080", "1664x936", "1280x720" }) {
            var i = Find(id);
            if (int.Parse(id.Split('x')[1]) <= m.Height) return i;
        }
        return Find("1280x720");
    }

    static SettingsFile.Option ResolutionOption(SettingsFile f) {
        foreach (var o in f.Options) if (o.Key == "resolution") return o;
        return null;
    }

    /// 지금 고른 항목: 넓은 화면이면 그 비율, 아니면 settings.ini의 해상도.
    public static Item Current() {
        if (Conf.Get("aspect", "16:9") == "21:9") return Find("3440x1440");
        string res = "default";
        try { var o = ResolutionOption(new SettingsFile(Cnf.SettingsIni)); if (o != null) res = o.Value; } catch { }
        return Find(res) ?? Find("default");
    }

    public static void Pick(Item item) {
        Conf.Set("aspect", item.Aspect);
        Conf.Set("screen-picked", "1");
        var f = new SettingsFile(Cnf.SettingsIni);
        var o = ResolutionOption(f);
        if (o != null && o.Value != item.Resolution) { o.Value = item.Resolution; f.Save(); }
    }

    /// 처음 한 번: 아무것도 정한 적 없으면 모니터에 맞는 항목으로.
    public static void FirstTime() {
        if (Conf.Get("screen-picked", "0") == "1") return;
        if (Conf.Get("aspect", "") != "") { Conf.Set("screen-picked", "1"); return; }
        try {
            var cur = Current();
            if (cur.Id == "default") Pick(Recommended()); else Conf.Set("screen-picked", "1");
        } catch { }
    }
}

/// 세이브를 가져올 수 있는 곳들.
static class SaveSources {
    public sealed class Source { public string Name, Data; }

    public static List<Source> Known() {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var list = new List<Source>();
        // 스까폭스: 설치할 때 고른 데이터 폴더.
        string mixfox = Path.Combine(local, "darner-fox");
        try {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\MixFox")) {
                string h = k == null ? null : k.GetValue("Home") as string;
                if (!string.IsNullOrEmpty(h)) mixfox = h;
            }
        } catch { }
        list.Add(new Source { Name = "스까폭스 (MixFox)", Data = Path.Combine(mixfox, "data") });
        list.Add(new Source { Name = "다너 (Darner)", Data = Path.Combine(Path.Combine(local, "darner"), "data") });
        list.Add(new Source { Name = "폭스하운드 · ALFRED · VIctory", Data = Path.Combine(Path.Combine(local, "victory"), "data") });
        list.Add(new Source { Name = "리빅토리 (ReVIctory)", Data = Path.Combine(Path.Combine(local, "revictory"), "data") });
        list.Add(new Source { Name = "DeguVI", Data = Path.Combine(Path.Combine(local, "DeguVI"), "data") });
        list.Add(new Source { Name = "Leonida", Data = Path.Combine(Path.Combine(Path.Combine(local, "Leonida"), "d3d12"), "data") });
        return list;
    }

    /// 어떤 폴더를 골라도 그 안의 세이브 폴더(7952987A\saves)를 찾습니다.
    public static string SavesIn(string dir) {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
        string[] tries = {
            Path.Combine(Path.Combine(Path.Combine(dir, "data"), Cnf.TitleId), "saves"),
            Path.Combine(Path.Combine(dir, Cnf.TitleId), "saves"),
            Path.Combine(dir, "saves"),
        };
        foreach (string t in tries) if (HasSaves(t)) return t;
        if (HasSaves(dir)) return dir;
        // 사용자 폴더(0009...)나 그 안의 세이브 폴더를 골랐을 때: 위로 올라가며 saves를 찾음.
        string up = dir;
        for (int i = 0; i < 3 && up != null; i++) {
            up = Path.GetDirectoryName(up);
            if (up != null && Path.GetFileName(up).Equals("saves", StringComparison.OrdinalIgnoreCase) && HasSaves(up)) return up;
        }
        return null;
    }

    static bool HasSaves(string saves) {
        if (!Directory.Exists(saves)) return false;
        foreach (string user in Directory.GetDirectories(saves))
            if (Directory.GetFileSystemEntries(user).Length > 0) return true;
        return false;
    }

    /// 세이브 폴더의 마지막 저장 시각.
    public static DateTime Newest(string saves) {
        var t = DateTime.MinValue;
        try { foreach (string f in Directory.GetFiles(saves, "*", SearchOption.AllDirectories)) { var w = File.GetLastWriteTime(f); if (w > t) t = w; } } catch { }
        return t;
    }

    /// `from`의 세이브를 CNF로: 지금 CNF 세이브는 save-backups\날짜시각 으로 옮겨 두고 복사.
    public static string Import(string from) {
        string to = Cnf.Saves;
        string backup = null;
        if (Directory.Exists(to) && Directory.GetFileSystemEntries(to).Length > 0) {
            Directory.CreateDirectory(Cnf.Backups);
            backup = Path.Combine(Cnf.Backups, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.Move(to, backup);
        }
        Copy(from, to);
        return backup;
    }

    static void Copy(string from, string to) {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (string d in Directory.GetDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
    }
}

/// 주소창과 아래 "폴더" 칸에 경로를 직접 입력(붙여넣기)할 수 있는 Windows 폴더 선택창.
static class FolderPicker {
    [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class FileOpenDialogCom { }

    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileDialog {
        [PreserveSig] int Show(IntPtr parent);
        void SetFileTypes(uint count, IntPtr types);
        void SetFileTypeIndex(uint index);
        void GetFileTypeIndex(out uint index);
        void Advise(IntPtr events, out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(uint options);
        void GetOptions(out uint options);
        void SetDefaultFolder(IShellItem item);
        void SetFolder(IShellItem item);
        void GetFolder(out IShellItem item);
        void GetCurrentSelection(out IShellItem item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void GetResult(out IShellItem item);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem item);
        void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        void GetAttributes(uint mask, out uint attrs);
        void Compare(IShellItem other, uint hint, out int order);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, out IShellItem item);

    public static string Pick(IWin32Window owner, string title, string start) {
        try {
            var d = (IFileDialog)new FileOpenDialogCom();
            try {
                uint o; d.GetOptions(out o);
                d.SetOptions(o | 0x20 | 0x40 | 0x8 | 0x800);
                d.SetTitle(title + "  (아래 \"폴더\" 칸이나 위 주소창에 경로를 직접 입력해도 됩니다)");
                d.SetFileNameLabel("폴더(경로 입력):");
                d.SetOkButtonLabel("이 폴더 선택");
                string at = start;
                while (!string.IsNullOrEmpty(at) && !Directory.Exists(at)) at = Path.GetDirectoryName(at);
                if (!string.IsNullOrEmpty(at)) {
                    Guid g = typeof(IShellItem).GUID; IShellItem item;
                    SHCreateItemFromParsingName(at, IntPtr.Zero, ref g, out item);
                    d.SetFolder(item);
                }
                int hr = d.Show(owner == null ? IntPtr.Zero : owner.Handle);
                if (hr == unchecked((int)0x800704C7)) return null;
                if (hr != 0) Marshal.ThrowExceptionForHR(hr);
                IShellItem result; d.GetResult(out result);
                string path; result.GetDisplayName(0x80058000, out path);
                return path;
            } finally { Marshal.ReleaseComObject(d); }
        } catch (Exception) {
            using (var d = new FolderBrowserDialog { Description = title }) {
                if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) d.SelectedPath = start;
                return d.ShowDialog(owner) == DialogResult.OK ? d.SelectedPath : null;
            }
        }
    }
}

sealed class MainForm : Form {
    readonly float s;
    readonly Panel tabs, body;
    readonly List<Button> tabButtons = new List<Button>();
    readonly Button start;
    readonly Label foot;
    Label sub;
    string page = "start";
    SettingsFile settings;

    int P(int v) { return (int)(v * s); }

    public MainForm(string first) {
        s = Ui.Scale(this);
        Text = Edition.Name;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg; ForeColor = Theme.Text; Font = Ui.Font(10f);
        ClientSize = new Size(P(1000), P(700));
        MinimumSize = new Size(P(860), P(620));

        var bar = new Panel { Dock = DockStyle.Top, Height = Math.Max(3, P(4)) };
        bar.Paint += delegate(object o, PaintEventArgs e) {
            using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(bar.ClientRectangle, Theme.Pink, Theme.Cyan, 0f)) e.Graphics.FillRectangle(b, bar.ClientRectangle);
        };
        tabs = new Panel { Dock = DockStyle.Left, Width = P(210), BackColor = Theme.Panel };
        var title = new Label { Text = Edition.Name, Font = Ui.Bold(18f), ForeColor = Theme.Pink, AutoSize = true, Location = new Point(P(18), P(18)) };
        var tagline = new Label { Text = "CNF 기반 빌드 통합 실행기", Font = Ui.Bold(10.5f), ForeColor = Theme.Cyan, AutoSize = true, Location = new Point(P(20), P(54)) };
        sub = new Label { Text = "", Font = Ui.Font(8.5f), ForeColor = Theme.Muted, AutoSize = false, Size = new Size(P(190), P(34)), Location = new Point(P(20), P(78)) };
        tabs.Controls.Add(title); tabs.Controls.Add(tagline); tabs.Controls.Add(sub);
        string[][] names = { new[] { "start", "게임 시작" }, new[] { "graphics", "그래픽 설정" }, new[] { "cheat", "날씨·치트" }, new[] { "saves", "세이브" }, new[] { "pad", "패드·최적화" }, new[] { "etc", "기타 옵션" }, new[] { "paths", "경로" } };
        int y = P(118);
        foreach (var n in names) {
            string key = n[0];
            var b = Ui.Button(n[1], 180, 40, Theme.Border, s);
            b.Location = new Point(P(15), y); b.TextAlign = ContentAlignment.MiddleLeft; b.Padding = new Padding(P(10), 0, 0, 0);
            b.Tag = key; b.Click += delegate { ShowPage(key); };
            tabs.Controls.Add(b); tabButtons.Add(b);
            y += P(46);
        }
        start = Ui.Button("게임 시작", 180, 56, Theme.Pink, s);
        start.Font = Ui.Bold(13f);
        start.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        start.Location = new Point(P(15), tabs.Height - P(130));
        start.Click += delegate { Launch(); };
        tabs.Controls.Add(start);
        foot = new Label { AutoSize = false, Size = new Size(P(190), P(56)), Location = new Point(P(12), tabs.Height - P(66)), Anchor = AnchorStyles.Left | AnchorStyles.Bottom, ForeColor = Theme.Muted, Font = Ui.Font(8.5f) };
        tabs.Controls.Add(foot);
        tabs.Resize += delegate { start.Top = tabs.Height - P(130); foot.Top = tabs.Height - P(66); };

        body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg, Padding = new Padding(P(24), P(14), P(24), P(20)) };
        Controls.Add(body); Controls.Add(tabs); Controls.Add(bar);
        var timer = new Timer { Interval = 2000 };
        timer.Tick += delegate { RefreshFoot(); };
        timer.Start();
        // 빌드 폴더, 그 안의 파일(larp.exe, 빌드의 런처 exe, series-x.cmd 등), 빌드 zip을 창에 끌어다 놓으면 그 빌드로.
        AllowDrop = true;
        DragEnter += delegate(object o, DragEventArgs e) { e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; };
        DragDrop += delegate(object o, DragEventArgs e) {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0) BeginInvoke((Action)delegate { DroppedBuild(files[0]); });
        };
        HookDrop(this);
        ShowPage(first ?? (Cnf.Ok && Cnf.GameOk ? "start" : "paths"));
        if (first == null && !Cnf.Ok)
            Shown += delegate { PickBuild(); };
    }

    /// 끌어다 놓기는 창 안의 모든 칸에서 받습니다 (칸마다 따로 켜야 함).
    void HookDrop(Control c) {
        foreach (Control k in c.Controls) {
            k.AllowDrop = true;
            k.DragEnter += delegate(object o, DragEventArgs e) { e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; };
            k.DragDrop += delegate(object o, DragEventArgs e) {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) BeginInvoke((Action)delegate { DroppedBuild(files[0]); });
            };
            HookDrop(k);
        }
    }

    /// `dir`이나 그 위(세 단계), 그 안(두 단계)에서 bin\larp.exe가 있는 빌드 폴더를 찾습니다.
    static string FindBuild(string dir) {
        string up = dir;
        for (int i = 0; i < 4 && !string.IsNullOrEmpty(up); i++, up = Path.GetDirectoryName(up))
            if (Cnf.IsCnf(up)) return up;
        try {
            foreach (string a in Directory.GetDirectories(dir)) {
                if (Cnf.IsCnf(a)) return a;
                foreach (string b in Directory.GetDirectories(a)) if (Cnf.IsCnf(b)) return b;
            }
        } catch { }
        return null;
    }

    /// 끌어다 놓은 것으로 빌드를 정합니다: 폴더·파일이면 그 빌드 폴더, zip이면 런처 폴더의 builds에 풀어서.
    void DroppedBuild(string path) {
        string found = null;
        try {
            if (Directory.Exists(path)) found = FindBuild(path);
            else if (File.Exists(path) && path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) {
                found = UnpackBuild(path);
                if (found == null) return;
            } else if (File.Exists(path)) found = FindBuild(Path.GetDirectoryName(path));
        } catch (Exception e) { Cursor = Cursors.Default; MessageBox.Show(this, "열지 못했습니다: " + e.Message, "스까런처"); return; }
        if (found == null) { MessageBox.Show(this, "larp 빌드를 찾지 못했습니다 (bin\\larp.exe가 있어야 합니다).\n" + path, "스까런처"); return; }
        Cnf.UseBuild(found);
        RefreshFoot();
        ShowPage(Cnf.GameOk ? "start" : "paths");
        MessageBox.Show(this, "이 빌드로 실행합니다.\n" + Cnf.BuildName + "\n" + found
            + (Cnf.Running ? "\n\n지금 켜진 게임에는 적용되지 않고 다음 실행부터 적용됩니다." : "")
            + (File.Exists(Path.Combine(Path.Combine(found, "bin"), "dlss\\nvngx_dlss.dll")) ? "" : "\n\n이 빌드에는 DLSS 등 부속 파일이 아직 없습니다. '게임 시작'을 누르면 스까런처가 받을지 묻습니다 ('경로' 탭에서도 받을 수 있습니다)."), "스까런처");
    }

    /// 빌드 zip을 풀 곳을 묻고 풀어서 그 빌드 폴더를 돌려줍니다 (취소: null).
    string UnpackBuild(string zip) {
        string name = Path.GetFileNameWithoutExtension(zip);
        string suggested = Path.Combine(Path.Combine(Conf.Dir, "builds"), name);
        var r = MessageBox.Show(this, "이 빌드 압축을 어디에 풀까요?" + "\n" + Path.GetFileName(zip) + "\n\n"
            + "예: 기본 위치에 풀기" + "\n" + suggested + "\n\n" + "아니요: 풀 폴더 직접 고르기", "스까런처", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return null;
        string to = suggested;
        if (r == DialogResult.No) {
            string parent = FolderPicker.Pick(this, "빌드를 풀 폴더 (그 안에 '" + name + "' 폴더로 풉니다)", Path.GetDirectoryName(zip));
            if (parent == null) return null;
            to = Path.Combine(parent, name);
        }
        string there = Directory.Exists(to) ? FindBuild(to) : null;
        if (there != null) {
            string old = there;
            string oldName = "";
            try { string b = Path.Combine(old, "BUILD.txt"); if (File.Exists(b)) oldName = File.ReadAllLines(b)[0].Trim(); } catch { }
            var o = MessageBox.Show(this, "풀 곳에 이미 빌드가 있습니다." + "\n" + to + (oldName.Length > 0 ? "\n(지금 들어 있는 것: " + oldName + ")" : "") + "\n\n"
                + "새 압축으로 덮어쓸까요?" + "\n\n"
                + "예: 덮어쓰기 (세이브, 셰이더 캐시, 받아 둔 DLSS 등 부속 파일, 빌드의 키 파일 bindings.ini와 options.ini는 그대로 둡니다)" + "\n"
                + "아니요: 덮어쓰지 않고 지금 있는 빌드를 그대로 쓰기", "스까런처", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (o == DialogResult.Cancel) return null;
            if (o == DialogResult.No) return there;
            if (Cnf.Running && Cnf.Ok && Cnf.Folder.Equals(there, StringComparison.OrdinalIgnoreCase)) {
                MessageBox.Show(this, "이 빌드로 게임이 켜져 있어서 덮어쓸 수 없습니다. 게임을 끈 뒤 다시 해 주세요.", "스까런처");
                return null;
            }
        }
        Cursor = Cursors.WaitCursor;
        try {
            Directory.CreateDirectory(to);
            string root = Path.GetFullPath(to).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using (var a = System.IO.Compression.ZipFile.OpenRead(zip)) {
                // 덮어쓸 때: 버전마다 다른 교체 셰이더는 예전 것이 섞이지 않게 지우고 새로 풂.
                foreach (var e in a.Entries) {
                    string ename = e.FullName.Replace('\\', '/');   // 압축에 따라 역슬래시로 적힌 경로도 있음
                    int at = ename.IndexOf("bin/shader-replace/", StringComparison.OrdinalIgnoreCase);
                    if (at < 0) continue;
                    string dir = Path.GetFullPath(Path.Combine(to, ename.Substring(0, at + "bin/shader-replace".Length).Replace('/', Path.DirectorySeparatorChar)));
                    if (dir.StartsWith(root, StringComparison.OrdinalIgnoreCase) && Directory.Exists(dir)) Directory.Delete(dir, true);
                    break;
                }
                foreach (var e in a.Entries) {
                    string full = e.FullName.Replace('\\', '/');
                    string dest = Path.GetFullPath(Path.Combine(to, full.Replace('/', Path.DirectorySeparatorChar)));
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;   // 압축 밖으로 나가는 경로는 무시
                    if (full.EndsWith("/")) { Directory.CreateDirectory(dest); continue; }
                    // 사용자가 고쳐 쓰는 빌드 설정 파일은 이미 있으면 그대로.
                    bool keep = e.Name.Equals("options.ini", StringComparison.OrdinalIgnoreCase) || e.Name.Equals("bindings.ini", StringComparison.OrdinalIgnoreCase) || e.Name.Equals("game-dir.txt", StringComparison.OrdinalIgnoreCase);
                    if (keep && File.Exists(dest)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    System.IO.Compression.ZipFileExtensions.ExtractToFile(e, dest, true);
                }
            }
        } finally { Cursor = Cursors.Default; }
        string found = FindBuild(to);
        if (found == null) MessageBox.Show(this, "풀었지만 larp 빌드를 찾지 못했습니다 (bin\\larp.exe가 있어야 합니다).\n" + to, "스까런처");
        return found;
    }

    /// 빌드 zip 파일을 골라 풀고 그 빌드로.
    void PickBuildZip() {
        var d = new OpenFileDialog { Title = "larp 빌드 zip 고르기", Filter = "빌드 압축 (*.zip)|*.zip", CheckFileExists = true };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        string found;
        try { found = UnpackBuild(d.FileName); } catch (Exception e) { MessageBox.Show(this, "풀지 못했습니다: " + e.Message, "스까런처"); return; }
        if (found == null) return;
        Cnf.UseBuild(found);
        RefreshFoot();
        ShowPage(Cnf.GameOk ? "start" : "paths");
        MessageBox.Show(this, "이 빌드로 실행합니다." + "\n" + Cnf.BuildName + "\n" + found + (Cnf.Running ? "\n\n지금 켜진 게임에는 적용되지 않고 다음 실행부터 적용됩니다." : ""), "스까런처");
    }

    /// 실행할 larp 빌드 폴더를 고릅니다 (CNF 원본, dilih, DelusionFix 등 받은 빌드의 압축을 푼 폴더).
    void PickBuild() {
        if (!Cnf.Ok) MessageBox.Show(this, "실행할 larp 빌드 폴더를 골라 주세요.\n\nCNF 원본, dilih, DelusionFix처럼 받은 빌드의 압축을 푼 폴더입니다 (bin" + "\\" + "larp.exe가 있는 폴더).\n"
            + "스까런처는 그 빌드로 게임을 켜고, F4 치트만 넣어 줍니다.\n빌드 폴더나 zip을 이 창에 끌어다 놓아도 됩니다.", "스까런처");
        string at = FolderPicker.Pick(this, "larp 빌드 폴더 (bin" + "\\" + "larp.exe가 있는 폴더)", Cnf.Ok ? Cnf.Folder : "");
        if (at == null) return;
        if (!Cnf.IsCnf(at) && Cnf.IsCnf(Path.GetDirectoryName(at))) at = Path.GetDirectoryName(at);
        if (!Cnf.IsCnf(at)) { MessageBox.Show(this, "그 폴더에는 bin" + "\\" + "larp.exe가 없습니다.\n" + at, "스까런처"); return; }
        Cnf.UseBuild(at);
        RefreshFoot();
        ShowPage(Cnf.GameOk ? "start" : "paths");
        if (Cnf.Running) MessageBox.Show(this, "빌드를 바꿨습니다. 지금 켜진 게임에는 적용되지 않고 다음 실행부터 적용됩니다.", "스까런처");
    }

    void RefreshFoot() {
        bool running = Cnf.Running;
        start.Enabled = !running;
        start.Text = running ? "실행 중" : "게임 시작";
        string console = Conf.Get("console", "x") == "s" ? "Series S" : "Series X";
        sub.Text = Cnf.Ok ? Cnf.BuildName : "빌드를 골라 주세요";
        foot.Text = !Cnf.Ok ? "빌드 폴더를 골라 주세요 (경로 탭)" : !Cnf.GameOk ? "게임 폴더를 지정해 주세요 (경로 탭)" : console + "로 실행 · 프레임 목표 " + Conf.Get("frame", "60");
        foot.ForeColor = Cnf.Ok && Cnf.GameOk ? Theme.Muted : Theme.Amber;
    }

    // ---- 화면 만들기 도우미 ----
    int y;
    int W { get { return body.ClientSize.Width - P(48) - SystemInformation.VerticalScrollBarWidth; } }

    Label Head(string text) {
        var l = new Label { Text = text, Font = Ui.Bold(14f), ForeColor = Theme.Text, AutoSize = true, Location = new Point(P(24), y) };
        body.Controls.Add(l); y += l.PreferredHeight + P(8); return l;
    }
    Label Sub(string text) {
        var l = new Label { Text = text, Font = Ui.Bold(11f), ForeColor = Theme.Cyan, AutoSize = true, Location = new Point(P(24), y) };
        body.Controls.Add(l); y += l.PreferredHeight + P(6); return l;
    }
    Label Note(string text, Color c) {
        var l = new Label { Text = text, Font = Ui.Font(9.5f), ForeColor = c, AutoSize = true, MaximumSize = new Size(W, 0), Location = new Point(P(24), y) };
        body.Controls.Add(l); y += l.PreferredHeight + P(10); return l;
    }
    /// 여러 버튼 중 하나를 고르는 줄.
    void Choice(string[][] options, string current, Action<string> picked) {
        int x = P(24);
        foreach (var o in options) {
            string v = o[0];
            var b = Ui.Button(o[1], o.Length > 2 ? int.Parse(o[2]) : 150, 40, v == current ? Theme.Pink : Theme.Border, s);
            b.Location = new Point(x, y);
            b.Click += delegate { picked(v); };
            body.Controls.Add(b);
            x += b.Width + P(10);
        }
        y += P(52);
    }

    void ShowPage(string name) {
        page = name;
        foreach (var b in tabButtons) { bool on = (string)b.Tag == name; b.BackColor = on ? Theme.Cyan : Theme.Border; b.ForeColor = on ? Theme.Bg : Theme.Text; }
        body.SuspendLayout();
        body.AutoScrollPosition = new Point(0, 0);
        foreach (Control c in body.Controls) c.Dispose();
        body.Controls.Clear();
        y = P(18);
        if (name == "start") StartPage();
        else if (name == "graphics") GraphicsPage();
        else if (name == "saves") SavesPage();
        else if (name == "cheat") CheatPage();
        else if (name == "etc") EtcPage();
        else if (name == "pad") PadPage();
        else PathsPage();
        body.Controls.Add(new Label { Location = new Point(0, y + P(20)), Size = new Size(1, 1) });
        body.ResumeLayout();
        HookDrop(body);
        RefreshFoot();
    }

    // ---- 게임 시작 ----
    void StartPage() {
        Head("게임 시작");
        if (!Cnf.Ok || !Cnf.GameOk) Note("⚠ " + (!Cnf.Ok ? "larp 빌드 폴더(bin\\larp.exe가 있는 폴더)" : "게임 폴더(" + Cnf.GameExe + "가 있는 폴더)") + "를 먼저 '경로' 탭에서 지정해 주세요.", Theme.Amber);
        if (!Cnf.Ok) Row(new[] { Btn("빌드 폴더 고르기", 180, Theme.Pink, delegate { PickBuild(); }), Btn("빌드 zip 풀기", 160, Theme.Cyan, delegate { PickBuildZip(); }), Btn("경로 탭으로", 140, Theme.Border, delegate { ShowPage("paths"); }) });
        if (Cnf.Ok) {
            Sub("빌드");
            Note("✔ " + Cnf.BuildName + "\n" + Cnf.Folder + "\n이 빌드의 larp로 게임을 켭니다. 게임 안 F10 메뉴, 키보드·마우스, 넓은 화면 같은 기능은 빌드마다 다릅니다.", Theme.Mint);
            Row(new[] { Btn("다른 빌드 폴더 고르기", 200, Theme.Cyan, delegate { PickBuild(); }), Btn("빌드 zip 풀기", 160, Theme.Border, delegate { PickBuildZip(); }) });
            // 최근에 쓴 빌드 (Larp·DelusionFix 등을 같이 설치한 분이 바로 바꾸기).
            var recent = Cnf.Recent;
            if (recent.Count >= 2) {
                Sub("빌드 바로 바꾸기");
                var buttons = new List<Button>();
                var tips = new ToolTip();
                foreach (string f in recent) {
                    string at = f;
                    bool isCur = at.Equals(Cnf.Folder, StringComparison.OrdinalIgnoreCase);
                    string label = Cnf.ShortNameOf(at);
                    // 같은 이름의 빌드가 둘 이상이면 폴더 이름을 붙여서 구분.
                    int same = 0;
                    foreach (string g in recent) if (Cnf.ShortNameOf(g) == label) same++;
                    if (same > 1) {
                        string leaf = Path.GetFileName(at.TrimEnd('\\'));
                        if (leaf.Equals("Larp", StringComparison.OrdinalIgnoreCase) || leaf.Equals("bin", StringComparison.OrdinalIgnoreCase))
                            leaf = Path.GetFileName(Path.GetDirectoryName(at.TrimEnd('\\')) ?? leaf);
                        if (leaf.Length > 26) leaf = leaf.Substring(0, 26) + "…";
                        label += " (" + leaf + ")";
                    }
                    var btn = Btn((isCur ? "✔ " : "") + label, 360, isCur ? Theme.Pink : Theme.Border, delegate {
                        if (at.Equals(Cnf.Folder, StringComparison.OrdinalIgnoreCase)) return;
                        Cnf.UseBuild(at);
                        RefreshFoot();
                        ShowPage("start");
                        if (Cnf.Running) MessageBox.Show(this, "빌드를 바꿨습니다. 지금 켜진 게임에는 적용되지 않고 다음 실행부터 적용됩니다.", "스까런처");
                    });
                    tips.SetToolTip(btn, Cnf.NameOf(at) + "\n" + at);
                    buttons.Add(btn);
                }
                // 한 줄에 2개씩.
                for (int k = 0; k < buttons.Count; k += 2) Row(buttons.GetRange(k, Math.Min(2, buttons.Count - k)).ToArray());
                Note("최근에 쓴 빌드입니다 (최대 4개). 누르면 그 빌드로 바뀌고, 세이브와 게임 폴더는 그대로 이어서 씁니다. 셰이더 캐시는 빌드마다 따로라서 처음 켜는 빌드는 셰이더를 다시 만듭니다.", Theme.Muted);
            }
        }

        if (Edition.Original) {
            Sub("순정 실행");
            Note("CNF를 처음 받은 그대로의 larp(bin\\larp-cnf-original.exe)로 게임을 켭니다. 소리 수정, 버그 수정, F10 한글 메뉴, 넓은 화면, 다너식·larp 방식 조작, Shift+F4 메뉴 같은 스까런처판 기능은 없습니다.\n"
                + "키보드·마우스와 PS 패드는 예전 방식(xinput DLL, bin\\bindings.ini)으로 그대로 됩니다. 스까런처와 설정·키 배치·세이브를 같이 씁니다.", Theme.Muted);
        }
        Sub("콘솔");
        Choice(new[] { new[] { "x", "Series X", "200" }, new[] { "s", "Series S", "200" } }, Conf.Get("console", "x"), v => { Conf.Set("console", v); ShowPage("start"); });
        Note(Conf.Get("console", "x") == "s"
            ? "Series S: 게임이 저사양 콘솔로 인식합니다. 해상도·품질이 낮아지는 대신 가볍습니다."
            : "Series X: 게임이 고사양 콘솔로 인식합니다. 더 선명하고 무겁습니다.", Theme.Muted);

        Sub("프레임 목표");
        Choice(new[] { new[] { "30", "30 fps", "120" }, new[] { "40", "40 fps", "120" }, new[] { "60", "60 fps", "120" } }, Conf.Get("frame", "60"), v => { Conf.Set("frame", v); ShowPage("start"); });
        Note("게임이 목표로 하는 초당 프레임입니다 (게임 원래 값은 30). 그래픽 설정의 '프레임 상한'보다 우선합니다.", Theme.Muted);

        Sub("화면 크기");
        if (Cnf.Ok) ScreenSize.FirstTime();
        var rec = ScreenSize.Recommended();
        var cur = Cnf.Ok ? ScreenSize.Current() : ScreenSize.Find("default");
        var screenBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(P(24), y), Width = P(360), FlatStyle = FlatStyle.Flat, BackColor = Theme.RowHi, ForeColor = Theme.Text, Font = Ui.Font(10.5f), MaxDropDownItems = 16 };
        foreach (var it in ScreenSize.All) screenBox.Items.Add(it.Header ? it.Label : (it == rec ? "★ " + it.Label + " — 내 모니터" : "    " + it.Label));
        screenBox.SelectedIndex = Array.IndexOf(ScreenSize.All, cur);
        screenBox.MouseWheel += delegate(object sender, MouseEventArgs e) { if (!screenBox.DroppedDown) ((HandledMouseEventArgs)e).Handled = true; };
        bool screenReady = true;
        screenBox.SelectedIndexChanged += delegate {
            if (!screenReady) return;
            var it = ScreenSize.All[screenBox.SelectedIndex];
            if (it.Header) { screenReady = false; screenBox.SelectedIndex = Math.Min(screenBox.SelectedIndex + 1, ScreenSize.All.Length - 1); screenReady = true; it = ScreenSize.All[screenBox.SelectedIndex]; }
            if (!Cnf.Ok) { MessageBox.Show(this, "빌드 폴더를 먼저 '경로' 탭에서 골라 주세요.", "스까런처"); return; }
            if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 바꿔 주세요 (게임이 설정 파일을 덮어씁니다).", "스까런처"); ShowPage("start"); return; }
            try { ScreenSize.Pick(it); } catch (Exception e) { MessageBox.Show(this, "저장하지 못했습니다: " + e.Message, "스까런처"); }
            ShowPage("start");
        };
        body.Controls.Add(screenBox); y += P(42);
        Size mon = ScreenSize.Monitor;
        Note("내 모니터: " + mon.Width + "x" + mon.Height + " · ★가 모니터에 맞는 크기입니다. 다음 실행부터 적용됩니다.\n"
            + (cur.Aspect != "16:9"
                ? "21:9 와이드(3440x1440)는 DelusionFix·Larp 원본 1.2.3처럼 지원하는 빌드에서만 됩니다. 3440x1440이 아닌 21:9 모니터는 늘이거나 줄여서 보여 줍니다. 32:9·16:10은 지원하지 않습니다."
                : "16:9 해상도는 게임 안 F10 메뉴의 '해상도'와 같은 값이라, 어느 쪽에서 바꿔도 서로 맞습니다."), Theme.Muted);

        Sub("화면 모드");
        Choice(new[] { new[] { "auto", "게임 설정 따르기", "170" }, new[] { "windowed", "창 모드", "120" }, new[] { "borderless", "전체 화면", "130" } }, Conf.Get("display", "auto"), v => { Conf.Set("display", v); ShowPage("start"); });
        Note("전체 화면은 테두리 없는 전체 화면입니다 (Alt+Tab이 빠름). '게임 설정 따르기'는 게임 안 F10 메뉴에서 고른 대로 켭니다. DelusionFix처럼 지원하는 빌드에서만 됩니다. 다음 실행부터 적용됩니다.", Theme.Muted);

        if (!Edition.Original) {
        if (Cnf.Ok && File.Exists(Path.Combine(Cnf.Folder, "options.ini"))) {
            Sub("추가 콘텐츠 (DelusionFix)");
            string lic = BuildOptions.Get(Cnf.Folder, "licenses", "none");
            Choice(new[] { new[] { "none", "없음", "110" }, new[] { "ultimate", "얼티밋 에디션", "150" }, new[] { "vcp", "바이스 시티 팩", "150" }, new[] { "all", "둘 다", "110" } },
                lic == "ultimate,vcp" || lic == "vcp,ultimate" ? "all" : lic, v => { try { BuildOptions.Set(Cnf.Folder, "licenses", v); } catch (Exception e) { MessageBox.Show(this, "저장하지 못했습니다: " + e.Message, "스까런처"); } ShowPage("start"); });
            Note("내 Xbox 계정에 가진 추가 콘텐츠를 고르세요. 빌드의 configure.cmd에서 고르는 것과 같은 설정(빌드 폴더 options.ini)입니다. 다음 실행부터 적용되고, 세이브는 그대로 씁니다.", Theme.Muted);
        }

        }

        Note("그래픽 설정(업스케일러, 프레임 생성, 그림자 등)은 '그래픽 설정' 탭에서 미리 정해 두면 시작할 때 적용됩니다. 게임 안 F9·F10 메뉴는 고른 빌드의 것입니다 (영어일 수 있습니다).", Theme.Label);
        Note("처음 실행할 때는 파이프라인을 만드느라 타이틀 화면과 첫 로딩에서 한참(10~30분) 기다립니다. 다음부터는 바로 시작됩니다.", Theme.Muted);
        var big = Ui.Button(Cnf.Running ? "실행 중" : "게임 시작", 260, 56, Theme.Pink, s);
        big.Font = Ui.Bold(13f); big.Location = new Point(P(24), y); big.Enabled = !Cnf.Running;
        big.Click += delegate { Launch(); };
        body.Controls.Add(big); y += P(70);
    }

    // ---- 날씨·치트 ----
    void CheatPage() {
        Head("날씨·치트");
        Sub("F4 치트");
        Note("⚠ 주의: 치트를 쓰면 게임이 꺼지거나(크래시), 오류가 나거나, 스토리 진행이 막히는 버그가 생길 수 있습니다. 쓰기 전에 '세이브' 탭에서 세이브를 백업해 두고, 미션 중에는 되도록 쓰지 마세요. 문제가 생기면 F4 치트를 끄고 백업한 세이브로 되돌리세요.", Theme.Coral);
        Choice(new[] { new[] { "1", "켜기", "120" }, new[] { "0", "끄기", "120" } }, Conf.Get("cheats", "1"), v => { Conf.Set("cheats", v); ShowPage("cheat"); });
        Note("치트는 menyoo 트레이너입니다: 게임 안에서 F4로 엽니다 (방향키 이동, Enter 선택, Backspace 뒤로). 차량 소환의 '즐겨찾기 편집'을 켜고 Enter로 ★ 즐겨찾기를 넣고 뺄 수 있습니다. 끄면 menyoo(bin\\dxgi.dll)를 뺍니다. 세이브에 영향을 줄 수 있으니 세이브를 백업해 두세요.", Theme.Muted);

        Sub("치트 메뉴 열 때 패드 막기");
        Choice(new[] { new[] { "1", "켜기", "120" }, new[] { "0", "끄기", "120" } }, Conf.Get("cheat-pad-block", "1"), v => { Conf.Set("cheat-pad-block", v); ShowPage("cheat"); });
        Note("켜기(기본): F4 메뉴가 열려 있는 동안 패드 입력도 게임에 보내지 않습니다 (메뉴를 패드로 움직일 때 캐릭터가 같이 안 움직임)." + "\n"
            + "끄기: 치트가 패드 신호를 건드리지 않습니다. F4·F10을 쓰고 난 뒤 패드가 안 먹는 분은 끄기로 해 보세요. 키보드·마우스는 끄기여도 메뉴가 열려 있는 동안 막습니다. 다음 실행부터 적용됩니다.", Theme.Muted);

        Sub("자동 날씨");
        Choice(new[] { new[] { "1", "켜기", "120" }, new[] { "0", "끄기", "120" } }, Conf.Get("weather", "0"), v => { Conf.Set("weather", v); ShowPage("cheat"); });
        Note("게임 날씨가 한 가지로 멈춰 있는 문제를 풀려고, 기본 날씨 15가지(맑음·구름·흐림·비·뇌우·안개 등) 중에서 가끔 바꿔 줍니다 (서서히 바뀜). F4 치트가 켜져 있어야 됩니다. 스토리 미션 중에는 미션 날씨를 따르고, 미션 날씨가 없으면 맑음으로 둡니다. F4에서 날씨를 직접 바꾸면 한동안 쉽니다. 이상하면 끄면 됩니다.", Theme.Muted);
        if (Conf.Get("weather", "0") == "1") {
            Sub("날씨 바뀌는 빈도");
            Choice(new[] { new[] { "24", "드물게 (24분)", "150" }, new[] { "12", "보통 (12분)", "140" }, new[] { "6", "자주 (6분)", "130" } }, Conf.Get("weather-freq", "12"), v => { Conf.Set("weather-freq", v); ShowPage("cheat"); });
            Sub("비 오는 정도");
            Choice(new[] { new[] { "0.5", "적게", "110" }, new[] { "1", "보통", "110" }, new[] { "1.5", "많이", "110" } }, Conf.Get("weather-rain", "1"), v => { Conf.Set("weather-rain", v); ShowPage("cheat"); });
            Sub("희귀 날씨 (허리케인·우박·모래폭풍, 아주 드물게)");
            Choice(new[] { new[] { "1", "켜기", "120" }, new[] { "0", "끄기", "120" } }, Conf.Get("weather-rare", "1"), v => { Conf.Set("weather-rare", v); ShowPage("cheat"); });
            Note("시간은 현실 기준입니다 (게임 1시간 = 현실 6분). 다음 실행부터 적용됩니다.", Theme.Muted);
        }
    }

    // ---- 기타 옵션 ----
    void EtcPage() {
        Head("기타 옵션");
        if (!Edition.Original) {
        Sub("비네팅 (화면 가장자리 어둡게)");
        Choice(new[] { new[] { "1", "켜기", "120" }, new[] { "0", "끄기", "120" } }, Conf.Get("vignette", "1"), v => { Conf.Set("vignette", v); ShowPage("etc"); });
        Note("특정 상황에서 화면 가장자리가 어두워지는 효과입니다. 끄기는 dilih·DelusionFix처럼 지원하는 빌드에서만 됩니다. 다음 실행부터 적용됩니다.", Theme.Muted);
        }

        Sub("텍스처 스트리밍 예산");
        string budget = Conf.Get("budget", "default");
        Choice(new[] { new[] { "default", "기본 (게임 값)", "160" }, new[] { "4000", "4000 MB", "120" }, new[] { "3000", "3000 MB", "120" }, new[] { "2000", "2000 MB", "120" } }, budget, v => { Conf.Set("budget", v); ShowPage("etc"); });
        Note("비디오 메모리가 모자랄 때 낮추세요 (게임 원래 값: Series X 6236 MB, Series S 3977 MB). 너무 낮으면 텍스처가 흐려졌다 선명해졌다 합니다.", Theme.Muted);

        Sub("기타");
        var intro = new CheckBox { Text = "시작할 때 인트로 영상 보기", Checked = Conf.Get("intro", "0") == "1", AutoSize = true, Location = new Point(P(24), y), ForeColor = Theme.Text, BackColor = Theme.Bg };
        intro.CheckedChanged += delegate { Conf.Set("intro", intro.Checked ? "1" : "0"); };
        body.Controls.Add(intro); y += P(36);

    }

    /// 게임 시작 때: 엔비디아 셰이더 힙이 512MB(기본)면 튕길 수 있다고 알리고, 올릴지 물음 (빌드 종류 상관없이).
    void HeapCheck() {
        int mb = ShaderHeap.ReadMb(Cnf.Larp);
        if (mb < 0 || mb >= 1024) return;   // 모름(엔비디아 아님 등) 또는 이미 넉넉함
        int want = ShaderHeap.ChosenMb;
        string now = mb == 0 ? "512MB(드라이버 기본값)" : mb + "MB";
        if (MessageBox.Show(this, "엔비디아 셰이더 힙이 지금 " + now + "입니다.\n이대로면 게임이 튕길 수 있습니다 (GPU 장치 손실, 0x887A0005).\n\n"
                + "셰이더 힙을 " + (want / 1024) + "GB로 올릴까요?\n(Windows 권한 확인 창이 뜨면 '예'를 눌러 주세요. 1GB/2GB는 '경로' 탭에서 고를 수 있습니다.)",
                "스까런처", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        int code = ShaderHeap.Apply(Cnf.Larp, want);
        if (code == -2) return;
        if (ShaderHeap.ReadMb(Cnf.Larp) < 1024) MessageBox.Show(this, "셰이더 힙을 넣지 못했습니다 (코드 " + code + "). 그대로 게임을 켭니다.", "스까런처");
    }

    // larp-dilih 1.1: 엔비디아 카드는 처음 '게임 시작' 때 한 번 larp의 드라이버 프로필(더 큰 셰이더 힙)을 넣습니다.
    // `larp nvprofile`: 0 넣음, 1 실패, 2 관리자 권한 필요, 3 할 일 없음(엔비디아 아님).
    void HeapOnce() {
        if (Conf.Get("heap-checked", "") == "1" || !File.Exists(Cnf.Larp)) return;
        int code = RunNvprofile(Cnf.Larp, false);
        if (code == 2 && MessageBox.Show(this, "엔비디아 그래픽카드는 larp의 드라이버 설정(더 큰 셰이더 힙)을 넣어 두면 더 안정적입니다.\n"
                + "처음 한 번만 관리자 권한이 필요합니다. Windows가 물어보면 '예'를 눌러 주세요. 지금 넣을까요?",
                "스까런처", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            code = RunNvprofile(Cnf.Larp, true);
        if (code == 0 || code == 2 || code == 3) Conf.Set("heap-checked", "1");
    }

    /// 고른 빌드의 larp에 `nvprofile`이 있는지 (dilih, DelusionFix에는 있고 CNF 원본에는 없음).
    static bool SupportsNvprofile() {
        try { return File.Exists(Cnf.Larp) && Encoding.ASCII.GetString(File.ReadAllBytes(Cnf.Larp)).Contains("Put NVIDIA's shader heap setting"); } catch { return false; }
    }

    static int RunNvprofile(string larp, bool elevated) {
        try {
            var i = new ProcessStartInfo(larp, "nvprofile") { UseShellExecute = elevated, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
            if (elevated) i.Verb = "runas";
            using (var p = Process.Start(i)) { p.WaitForExit(60000); return p.HasExited ? p.ExitCode : -1; }
        } catch (System.ComponentModel.Win32Exception) { return -1; }
    }

    bool fetching;

    /// 빠진 DLSS·스트림라인·FSR을 받습니다 (뒤에서, 왼쪽 아래에 진행 표시). 끝나면 `then`.
    void FetchLibraries(List<Libraries.Set> sets, Action then) {
        if (fetching || sets.Count == 0) return;
        fetching = true;
        string bin = Path.Combine(Cnf.Folder, "bin");
        Action<string> say = s => { try { BeginInvoke((Action)delegate { foot.Text = s; foot.ForeColor = Theme.Cyan; }); } catch { } };
        var work = new System.Threading.Thread(delegate() {
            string failed = null;
            foreach (var s in sets) {
                try { Libraries.Download(bin, s, say); }
                catch (Exception e) { failed = (failed == null ? "" : failed + "\n") + s.What + ": " + e.Message; }
            }
            BeginInvoke((Action)delegate {
                fetching = false;
                RefreshFoot();
                if (page == "paths") ShowPage("paths");
                if (failed != null) MessageBox.Show(this, "일부 파일을 받지 못했습니다. 게임은 그것 없이도 켜집니다." + "\n\n" + failed, "스까런처");
                if (then != null) then();
            });
        });
        work.IsBackground = true; work.Start();
    }

    void Launch() {
        if (fetching) { MessageBox.Show(this, "부속 파일을 받는 중입니다. 끝나면 다시 눌러 주세요.", "스까런처"); return; }
        if (Cnf.Ok && Conf.Get("libs-skip|" + Cnf.Folder, "") != "1") {
            var miss = Libraries.MissingSets(Path.Combine(Cnf.Folder, "bin"));
            if (miss.Count > 0) {
                string list = "";
                foreach (var s in miss) list += "\n- " + s.What + " (" + s.Size + ")";
                var r = MessageBox.Show(this, "이 빌드에 아래 부속 파일이 없습니다 (빌드의 configure.cmd가 받는 파일):" + list + "\n\n"
                    + "지금 NVIDIA·AMD 공식 GitHub에서 받을까요? 관리자 권한은 필요 없습니다. 없으면 DLSS·프레임 생성 없이 켜집니다." + "\n\n"
                    + "예: 받고 나서 게임 시작   아니요: 그냥 시작 (이 빌드는 다시 묻지 않음)", "스까런처", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.Yes) { FetchLibraries(miss, delegate { Launch(); }); return; }
                Conf.Set("libs-skip|" + Cnf.Folder, "1");
            }
        }
        if (!Cnf.Ok || !Cnf.GameOk) { ShowPage("paths"); MessageBox.Show(this, "빌드 폴더와 게임 폴더를 먼저 지정해 주세요.", "스까런처"); return; }
        if (Cnf.Running) { MessageBox.Show(this, "이미 실행 중입니다.", "스까런처"); return; }
        if (settings != null && page == "graphics") settings.Save();
        string folder = Cnf.Folder, bin = Path.Combine(folder, "bin");
        Directory.CreateDirectory(Cnf.Logs);
        string log = Path.Combine(Cnf.Logs, "play.log");
        var args = new StringBuilder();
        args.Append("run \"").Append(Path.Combine(Cnf.GameFolder, Cnf.GameExe)).Append("\" --execute");
        if (Conf.Get("console", "x") == "s") args.Append(" --console series-s");
        string budget = Conf.Get("budget", "default");
        if (budget != "default") args.Append(" --stream-budget ").Append(budget);
        args.Append(" --");
        if (Conf.Get("intro", "0") != "1") args.Append(" -skipToIIS");
        string line = "/d /c \"\"" + Cnf.Larp + "\" " + args + " > \"" + log + "\" 2> \"" + log + ".err\"\"";
        var psi = new ProcessStartInfo("cmd.exe", line) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder };
        var drop = new List<string>();
        foreach (System.Collections.DictionaryEntry e in psi.EnvironmentVariables) if (((string)e.Key).StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)) drop.Add((string)e.Key);
        foreach (string k in drop) psi.EnvironmentVariables.Remove(k);
        psi.EnvironmentVariables["LARP_CACHE_DIR"] = Path.Combine(folder, "cache");
        psi.EnvironmentVariables["LARP_DATA_DIR"] = Cnf.Data;
        psi.EnvironmentVariables["LARP_FRAME_RATE"] = Conf.Get("frame", "60");
        psi.EnvironmentVariables["LARP_HOME"] = folder;
        // 21:9 와이드: 빌드의 진짜 와이드 출력 (3440x1440만 지원; 세이브·캐시 위치는 그대로).
        if (Conf.Get("aspect", "16:9") == "21:9") psi.EnvironmentVariables["LARP_RESOLUTION"] = "3440x1440";
        // 빌드의 실행 스크립트(series-x.cmd)가 넘기는 것과 같이: DLSS·FSR 폴더, 빌드 폴더의 키보드·마우스 키 파일.
        if (Directory.Exists(Path.Combine(bin, "dlss"))) psi.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(bin, "dlss");
        if (Directory.Exists(Path.Combine(bin, "fsr"))) psi.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(bin, "fsr");
        if (Input.MouseOn) {
            // 스까 상황별 키보드·마우스: 빌드 자체 키보드·마우스는 끔 (둘이 겹치면 키가 두 번 들어가고 시점이 두 번 돔).
            psi.EnvironmentVariables["LARP_CONTROLS"] = "pad";
            psi.EnvironmentVariables["LARP_KEYS"] = "old";
            psi.EnvironmentVariables["LARP_KEY_PROMPTS"] = Input.OldBindings;
        } else if (Input.IsKbmPlus) {
            // KBM-Plus 1번 방식: 빌드 자체 키마는 끄고 내장 KBM-Plus xinput1_4.dll(5종 기능 + 지도 마우스) 활성화.
            psi.EnvironmentVariables["LARP_CONTROLS"] = "pad";
            psi.EnvironmentVariables["LARP_KBM_PLUS"] = "1";
            psi.EnvironmentVariables["LARP_PROMPTS"] = "xbox";
        } else if (Input.KbmOff) {
            // 키보드·마우스 끄기 (패드만): 빌드 자체 키보드·마우스를 끔. F9·F10 메뉴와 F4 치트는 키보드 그대로.
            psi.EnvironmentVariables["LARP_CONTROLS"] = "pad";
        } else if (File.Exists(Path.Combine(folder, "bindings.ini"))) psi.EnvironmentVariables["LARP_MNK_BINDINGS"] = Path.Combine(folder, "bindings.ini");
        // 치트는 menyoo(F4, bin\\dxgi.dll): 열려 있는 동안 menyoo가 게임 입력을 막습니다.
        // 비네팅 끄기: dilih·DelusionFix가 아는 설정 (모르는 빌드는 무시).
        if (Conf.Get("vignette", "1") == "0") psi.EnvironmentVariables["LARP_NO_VIGNETTE"] = "1";
        // 치트 메뉴 열 때 패드 막기 끄기: menyoo와 스까 입력 DLL이 패드 신호를 건드리지 않음.
        if (Conf.Get("cheat-pad-block", "1") == "0") psi.EnvironmentVariables["MIXFOX_CHEAT_PAD_BLOCK"] = "0";
        // 화면 모드: 창 모드 / 테두리 없는 전체 화면 (DelusionFix가 아는 설정; 'auto'는 F10 메뉴 설정 그대로).
        string display = Conf.Get("display", "auto");
        if (display == "windowed" || display == "borderless") psi.EnvironmentVariables["LARP_DISPLAY_MODE"] = display;
        // 추가 콘텐츠: 빌드의 options.ini licenses (series-x.cmd가 넘기는 것과 같이).
        string owned = BuildOptions.OwnedIds(folder);
        if (owned.Length > 0) psi.EnvironmentVariables["LARP_OWNED"] = owned;
        if (Conf.Get("rr-preset", "default") != "default") psi.EnvironmentVariables["LARP_DLSS_RR_PRESET"] = Conf.Get("rr-preset", "default");
        // 어댑티브 트리거·버튼 모양은 빌드의 F10 메뉴 설정을 그대로 따름 (런처가 덮어쓰지 않음).
        try { Bundled.Install(folder); } catch (Exception e) { MessageBox.Show(this, "스까런처 파일을 넣지 못했습니다: " + e.Message, "스까런처"); return; }
        HeapCheck();
        Directory.CreateDirectory(Path.Combine(folder, "cache"));
        Directory.CreateDirectory(Cnf.Data);
        try { Process.Start(psi); } catch (Exception e) { MessageBox.Show(this, "실행하지 못했습니다: " + e.Message, "스까런처"); return; }
        start.Enabled = false; start.Text = "실행 중";
    }

    // ---- 그래픽 설정 ----
    void GraphicsPage() {
        Head("그래픽 설정");
        if (!Cnf.Ok) { Note("빌드 폴더를 먼저 '경로' 탭에서 골라 주세요.", Theme.Amber); return; }
        settings = new SettingsFile(Cnf.SettingsIni);
        Note("게임 안 F10 메뉴와 같은 설정 파일(settings.ini)입니다. 여기서 바꾸고 '저장'하면 다음 실행부터 적용됩니다. '기본 (게임 값)'은 게임 원래 값 그대로라는 뜻입니다."
            + (settings.FromTemplate ? "\n아직 한 번도 실행하지 않아 설정 파일이 없습니다. 저장하면 새로 만듭니다." : ""), Theme.Label);
        int x0 = P(24);
        var save = Ui.Button("저장", 120, 40, Theme.Pink, s); save.Location = new Point(x0, y);
        var reset = Ui.Button("모두 기본값", 140, 40, Theme.Border, s); reset.Location = new Point(x0 + save.Width + P(10), y);
        var reload = Ui.Button("되돌리기", 120, 40, Theme.Border, s); reload.Location = new Point(reset.Right + P(10), y);
        var saved = new Label { AutoSize = true, ForeColor = Theme.Mint, Location = new Point(reload.Right + P(16), y + P(10)) };
        body.Controls.Add(save); body.Controls.Add(reset); body.Controls.Add(reload); body.Controls.Add(saved);
        y += P(56);
        save.Click += delegate {
            if (Cnf.Running) { saved.ForeColor = Theme.Amber; saved.Text = "게임 실행 중: 게임을 끈 뒤 저장하세요 (게임이 덮어씁니다)."; return; }
            try { settings.Save(); saved.ForeColor = Theme.Mint; saved.Text = "✔ 저장했습니다. 다음 실행부터 적용됩니다."; }
            catch (Exception e) { saved.ForeColor = Theme.Coral; saved.Text = "저장하지 못했습니다: " + e.Message; }
        };
        reset.Click += delegate {
            if (MessageBox.Show(this, "모든 그래픽 설정을 '기본 (게임 값)'으로 바꿀까요? (저장을 눌러야 적용됩니다)", "스까런처", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            foreach (var o in settings.Options) o.Value = "default";
            int keep = body.VerticalScroll.Value; ShowPage("graphics");
        };
        reload.Click += delegate { ShowPage("graphics"); };

        Sub("DLSS 레이 리컨스트럭션 모델 (dilih·DelusionFix)");
        Choice(new[] { new[] { "default", "기본", "120" }, new[] { "d", "프리셋 D", "130" }, new[] { "e", "프리셋 E", "130" }, new[] { "f", "프리셋 F", "130" } }, Conf.Get("rr-preset", "default"), v => { Conf.Set("rr-preset", v); ShowPage("graphics"); });
        Note("아래 '업스케일러'를 'DLSS 레이 리컨스트럭션'으로 골랐을 때 쓰는 AI 모델입니다. 다음 실행부터 적용됩니다. RR 파일(nvngx_dlssd.dll)이 없으면 '경로' 탭에서 받으세요.", Theme.Muted);

        string section = null;
        int labelW = P(300), comboX = P(24) + labelW + P(16), comboW = P(220);
        foreach (var o in settings.Options) {
            if (o.Section != section) { section = o.Section; y += P(6); Sub(Ko.Section(section)); }
            string[] ko;
            bool known = Ko.Names.TryGetValue(o.Key, out ko);
            string name = known ? ko[0] : (o.English ?? o.Key);
            string about = known ? ko[1] : (o.English ?? "");
            if (!known) { int dot = name.IndexOf(". "); if (dot > 0) name = name.Substring(0, dot); }
            var row = new Panel { Location = new Point(P(24), y), Size = new Size(Math.Max(W, P(560)), P(54)), BackColor = Theme.Panel };
            var l = new Label { Text = name, Font = Ui.Bold(10f), ForeColor = Theme.Text, AutoSize = false, Size = new Size(labelW, P(24)), Location = new Point(P(10), P(6)) };
            var a = new Label { Text = about, Font = Ui.Font(8.5f), ForeColor = Theme.Muted, AutoSize = false, Size = new Size(row.Width - P(20), P(20)), Location = new Point(P(10), P(30)), AutoEllipsis = true };
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(comboX - P(24), P(4)), Width = comboW, FlatStyle = FlatStyle.Flat, BackColor = Theme.RowHi, ForeColor = Theme.Text, Font = Ui.Font(10f) };
            foreach (string v in o.Values) box.Items.Add(Ko.Value(v));
            box.SelectedIndex = Math.Max(0, o.Values.IndexOf(o.Value));
            var opt = o;
            box.SelectedIndexChanged += delegate { opt.Value = opt.Values[box.SelectedIndex]; saved.Text = ""; };
            box.MouseWheel += delegate(object sender, MouseEventArgs e) { if (!box.DroppedDown) ((HandledMouseEventArgs)e).Handled = true; };
            if (o.Key == "frame_rate") { box.Enabled = false; a.Text = "게임 시작 탭의 '프레임 목표'로 정합니다."; }
            if (o.Key == "upscaler") a.Text = "DLSS·FSR 또는 DLSS 레이 리컨스트럭션(레이트레이싱 노이즈까지 AI로 정리, RTX 전용, dilih·DelusionFix만). 끔이면 게임 자체 방식.";
            if (o.Key == "frame_generator") a.Text = "DLSS: RTX 40(2배)·50(4배까지). FSR: 모든 카드 2배. MVFG: DelusionFix 자체, 모든 카드 2~4배 (RTX 30·40에서 3·4배를 쓰려면 이것). 업스케일러가 켜져 있어야 합니다.";
            if (o.Key == "resolution" && Conf.Get("aspect", "16:9") != "16:9") { box.Enabled = false; a.Text = "넓은 화면(" + Conf.Get("aspect", "16:9") + ")을 쓰는 중입니다. 게임 시작 탭의 '화면 크기'에서 바꾸세요."; }
            row.Controls.Add(l); row.Controls.Add(a); row.Controls.Add(box);
            body.Controls.Add(row);
            new ToolTip().SetToolTip(row, about);
            y += P(60);
        }
    }

    // ---- 세이브 ----
    void SavesPage() {
        Head("세이브 가져오기");
        if (!Cnf.Ok) { Note("빌드 폴더를 먼저 '경로' 탭에서 골라 주세요.", Theme.Amber); return; }
        string mine = SaveSources.SavesIn(Cnf.Data);
        Note("지금 CNF 세이브: " + (mine != null ? "있음 (마지막 저장 " + SaveSources.Newest(mine).ToString("yyyy-MM-dd HH:mm") + ")" : "없음 (처음부터 시작)") + "\n위치: " + Cnf.Saves, Theme.Label);
        Note("가져오면 지금 CNF 세이브는 지우지 않고 '" + Cnf.Backups + "'에 날짜별로 옮겨 둡니다. 원래 프로그램의 세이브는 복사만 하고 건드리지 않습니다.", Theme.Muted);

        Sub("다른 프로그램에서 가져오기");
        foreach (var src in SaveSources.Known()) {
            string saves = SaveSources.SavesIn(src.Data);
            var row = new Panel { Location = new Point(P(24), y), Size = new Size(Math.Max(W, P(560)), P(58)), BackColor = Theme.Panel };
            row.Controls.Add(new Label { Text = src.Name, Font = Ui.Bold(10.5f), ForeColor = saves != null ? Theme.Text : Theme.Muted, AutoSize = true, Location = new Point(P(10), P(7)) });
            row.Controls.Add(new Label {
                Text = saves != null ? "마지막 저장 " + SaveSources.Newest(saves).ToString("yyyy-MM-dd HH:mm") + " · " + src.Data : "세이브 없음 · " + src.Data,
                Font = Ui.Font(8.5f), ForeColor = Theme.Muted, AutoSize = false, AutoEllipsis = true, Size = new Size(row.Width - P(180), P(20)), Location = new Point(P(10), P(32)),
            });
            var b = Ui.Button("가져오기", 130, 38, saves != null ? Theme.Cyan : Theme.Border, s);
            b.Enabled = saves != null; b.Location = new Point(row.Width - P(146), P(10)); b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            string name = src.Name;
            b.Click += delegate { Import(saves, name); };
            row.Controls.Add(b);
            body.Controls.Add(row);
            y += P(64);
        }

        y += P(8);
        Sub("직접 골라서 가져오기");
        Note("다른 곳에 있는 세이브는 폴더를 직접 고르세요. data 폴더, 7952987A 폴더, saves 폴더 중 어느 것을 골라도 안에서 세이브를 찾습니다.", Theme.Muted);
        var manual = Ui.Button("폴더 지정해서 가져오기", 240, 42, Theme.Cyan, s);
        manual.Location = new Point(P(24), y);
        manual.Click += delegate {
            string at = FolderPicker.Pick(this, "가져올 세이브가 있는 폴더 (data, 7952987A 또는 saves)", Conf.Get("lastsave", ""));
            if (at == null) return;
            Conf.Set("lastsave", at);
            string saves = SaveSources.SavesIn(at);
            if (saves == null) { MessageBox.Show(this, "그 폴더에서 세이브를 찾지 못했습니다.\n" + at + "\n\n세이브는 보통 ...\\data\\7952987A\\saves 안에 있습니다.", "스까런처"); return; }
            Import(saves, at);
        };
        var open = Ui.Button("백업 폴더 열기", 160, 42, Theme.Border, s);
        open.Location = new Point(manual.Right + P(10), y);
        open.Click += delegate { Directory.CreateDirectory(Cnf.Backups); Process.Start("explorer.exe", "\"" + Cnf.Backups + "\""); };
        body.Controls.Add(manual); body.Controls.Add(open);
        y += P(56);
    }

    void Import(string saves, string from) {
        if (Cnf.Running) { MessageBox.Show(this, "게임이 실행 중입니다. 게임을 끈 뒤 가져오세요.", "스까런처"); return; }
        if (string.Equals(Path.GetFullPath(saves).TrimEnd('\\'), Path.GetFullPath(Cnf.Saves).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) {
            MessageBox.Show(this, "지금 CNF가 쓰는 세이브와 같은 폴더입니다.", "스까런처"); return;
        }
        if (MessageBox.Show(this, from + "의 세이브를 CNF로 가져올까요?\n\n마지막 저장: " + SaveSources.Newest(saves).ToString("yyyy-MM-dd HH:mm")
            + "\n지금 CNF 세이브는 백업 폴더로 옮겨 둡니다.", "스까런처", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        try {
            string backup = SaveSources.Import(saves);
            MessageBox.Show(this, "가져왔습니다." + (backup != null ? "\n이전 CNF 세이브: " + backup : ""), "스까런처");
        } catch (Exception e) {
            MessageBox.Show(this, "가져오지 못했습니다: " + e.Message, "스까런처");
        }
        ShowPage("saves");
    }

    // ---- 패드·최적화 ----
    void PadPage() {
        Head("패드·최적화");
        if (!Cnf.Ok) { Note("빌드 폴더를 먼저 '경로' 탭에서 골라 주세요.", Theme.Amber); return; }

        Sub("마우스·키보드");
        bool mo = Input.MouseOn, kbOff = !mo && Input.KbmOff, kp1 = Input.IsKbmPlus, kn2 = Input.IsKbmNative2;
        string curMode = mo ? "1" : kbOff ? "2" : kp1 ? "3" : kn2 ? "4" : "0";
        string status = mo ? "✔ 스까 상황별 키보드·마우스를 씁니다 (빌드 자체 키보드·마우스는 꺼 둠)."
            : kp1 ? "✔ KBM-Plus 1번 방식 (5종 풀기능 + 지도 마우스 + 부드러운 IJKL) 활성화됨."
            : kn2 ? "✔ 순정 2번 방식 (Classic PC 배치 + 공식 지도 마우스 + 퍼즐 R스틱 3배) 활성화됨."
            : kbOff ? "✔ 키보드·마우스를 끕니다 (패드만)."
            : "빌드 자체 키보드·마우스를 씁니다 (기본).";
        Note(status, (mo || kbOff || kp1 || kn2) ? Theme.Mint : Theme.Label);
        Action<string> pickMode = v => {
            if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 바꿔 주세요.", "스까런처"); return; }
            Conf.Set("skka-input", v == "1" ? "1" : "0");
            Conf.Set("kbm-off", v == "2" ? "1" : "0");
            Conf.Set("kbm-mode", v == "3" ? "1" : v == "4" ? "2" : "0");
            try { if (Cnf.Ok) Bundled.Install(Cnf.Folder); } catch { }
            ShowPage("pad");
        };
        Choice(new[] { new[] { "0", "빌드 기능 쓰기", "170" }, new[] { "1", "스까 상황별 키 쓰기", "190" }, new[] { "2", "끄기 (패드만)", "150" } }, curMode, pickMode);
        Choice(new[] { new[] { "3", "KBM-Plus 1번 (5종+지도)", "240" }, new[] { "4", "순정 2번 (Classic+3배)", "230" } }, curMode, pickMode);
        Note("• KBM-Plus 1번: 비행기/헬기 전용 키, 운전 중 G(경적)/Q(라디오)/H(전조등) 분리, 조준 감도(0.65), 맨손 좌클릭 펀치, 퍼즐 R/Mouse5 스틱 고정 + 부드러운 IJKL, 지도 마우스 드래그/휠 줌 지원. (Xbox 아이콘 자동 적용, F6 마우스 풀기, [ ] 감도, controls.ini 실시간 반영)" + "\n"
            + "• 순정 2번: 별도 DLL 없이 DelusionFix 공식 키마 + Larp 1.2.4 Classic PC 배치 + 공식 지도 마우스(MenuMouse) + 정확한 PC 키캡(F/LMB/RMB) + 퍼즐 Alt+마우스 R스틱 감도 3배 적용." + "\n"
            + "• 빌드 기능 / 스까 상황별 키 / 끄기(패드만): 기존 스까런처 방식 그대로 사용. (전환 시 DLL 자동 설치·해제)", Theme.Muted);
        if (kp1 || kn2) {
            Row(new[] {
                Btn("controls.ini 열기", 180, Theme.Border, delegate { OpenBindings(); }),
                Btn("기본값으로 복원", 160, Theme.Border, delegate {
                    if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 복원해 주세요.", "스까런처"); return; }
                    try {
                        string res = kp1 ? "controls-mode1.ini" : "controls-mode2.ini";
                        using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(res))
                            if (s != null) using (var f = File.Create(Input.Bindings)) s.CopyTo(f);
                        MessageBox.Show(this, "controls.ini를 " + (kp1 ? "1번(KBM-Plus)" : "2번(순정 3배)") + " 기본값으로 복원했습니다.", "스까런처");
                    } catch (Exception ex) { MessageBox.Show(this, "복원 실패: " + ex.Message, "스까런처"); }
                })
            });
        }
        if (mo) {
            Row(new[] { Btn("키 배치 파일 열기", 180, Theme.Border, delegate { OpenBindings(); }) });
            float sens = Input.Sens;
            var sl = new Label { Text = "마우스 감도", AutoSize = true, ForeColor = Theme.Text, Location = new Point(P(24), y + P(8)) };
            var track = new TrackBar { Minimum = 1, Maximum = 50, TickFrequency = 5, Value = Math.Max(1, Math.Min(50, (int)Math.Round(sens * 10))), Location = new Point(P(130), y), Width = P(320), BackColor = Theme.Bg };
            var val = new Label { AutoSize = true, ForeColor = Theme.Cyan, Location = new Point(P(460), y + P(8)) };
            Action show = () => val.Text = (track.Value / 10.0f).ToString("0.0") + "배" + (track.Value == 10 ? " (기본)" : "");
            show();
            track.ValueChanged += delegate { show(); try { Input.SetSens(track.Value / 10.0f); } catch { } };
            var inv = new CheckBox { Text = "위아래 반전", Checked = Input.InvertY, AutoSize = true, ForeColor = Theme.Text, BackColor = Theme.Bg, Location = new Point(P(620), y + P(6)) };
            inv.CheckedChanged += delegate { try { Input.SetInvertY(inv.Checked); } catch { } };
            body.Controls.Add(sl); body.Controls.Add(track); body.Controls.Add(val); body.Controls.Add(inv);
            y += P(56);
        }

        Sub("PS 컨트롤러 (듀얼센스 · 듀얼쇼크4)");
        Note("패드는 고른 빌드가 직접 읽습니다. Larp 원본·dilih·DelusionFix는 듀얼센스·듀얼쇼크4를 바로 인식합니다 (USB·블루투스, 이때 Steam 입력·DS4Windows는 끄세요)." + "\n"
            + "듀얼센스 어댑티브 트리거, 게임 속 버튼 모양(PS·Xbox·키보드)은 게임 안 F10 메뉴의 패드 항목에서 바꿉니다.", Theme.Muted);

    }

    /// 키 배치 파일 열기: 없으면 만들고, .ini에 연결된 편집기로 → 안 되면 메모장(전체 경로) → 안 되면 폴더.
    /// (Windows 11의 새 메모장은 "notepad.exe"로 바로 부르면 "Access is denied"가 나는 PC가 있음)
    void OpenBindings() {
        string file = Input.KeyFile;
        try { if (!File.Exists(file)) { if (Input.OldKeys) Input.WriteOldBindings(); else Input.WriteDefaultBindings(); } }
        catch (Exception e) {
            MessageBox.Show(this, "키 배치 파일을 만들지 못했습니다: " + e.Message + "\n\nCNF 폴더에 쓰기 권한이 없는 곳(Program Files 등)이면 다른 폴더에 설치해 주세요.\n" + file, "스까런처");
            return;
        }
        try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true, Verb = "open" }); return; } catch { }
        try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "notepad.exe"), "\"" + file + "\"") { UseShellExecute = false }); return; } catch { }
        try { Process.Start("explorer.exe", "/select,\"" + file + "\""); }
        catch (Exception e) { MessageBox.Show(this, "열지 못했습니다: " + e.Message + "\n" + file, "스까런처"); }
    }

    void SetInput(bool? dualsense, bool? mouse) {
        if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 바꿔 주세요.", "스까런처"); return; }
        try { Input.Set(dualsense, mouse); } catch (Exception e) { MessageBox.Show(this, "바꾸지 못했습니다: " + e.Message, "스까런처"); }
        ShowPage("pad");
    }

    // ---- 경로 ----
    void PathsPage() {
        Head("경로");
        Sub("larp 빌드 폴더");
        Note(Cnf.Ok ? "✔ " + Cnf.BuildName + "\n" + Cnf.Folder : "⚠ 지정되지 않았거나 bin\\larp.exe가 없습니다." + (Cnf.Folder.Length > 0 ? "\n" + Cnf.Folder : ""), Cnf.Ok ? Theme.Mint : Theme.Amber);
        Note("CNF 원본, dilih, DelusionFix처럼 받은 빌드의 압축을 푼 폴더입니다 (bin\\larp.exe가 있는 폴더). 버전 상관없이 고르면 됩니다. 셰이더 캐시(cache)와 로그(logs)는 빌드 폴더마다 따로 생기고, 세이브는 처음 쓰던 곳을 계속 씁니다.", Theme.Muted);
        Row(new[] {
            Btn("다른 빌드 폴더 고르기", 200, Theme.Cyan, delegate { PickBuild(); }),
            Btn("빌드 zip 풀기", 160, Theme.Border, delegate { PickBuildZip(); }),
            Btn("폴더 열기", 130, Theme.Border, delegate { if (Cnf.Ok) Process.Start("explorer.exe", "\"" + Cnf.Folder + "\""); }),
        });

        if (Cnf.Ok) {
            Sub("부속 파일 (DirectX 12 · SDL3 · DLSS · 스트림라인 · FSR)");
            string lbin = Path.Combine(Cnf.Folder, "bin");
            var miss = Libraries.MissingSets(lbin);
            string state = "";
            foreach (var s in Libraries.Sets) state += (Libraries.Missing(lbin, s).Count == 0 ? "✔ " : "✖ ") + s.What + "\n";
            Note(state.TrimEnd(), miss.Count == 0 ? Theme.Mint : Theme.Amber);
            Note("빌드의 configure.cmd가 받는 파일을 스까런처가 대신 받습니다 (NVIDIA·AMD 공식 GitHub, SHA-256 확인, 관리자 권한 필요 없음). DLSS 프레임 생성은 스트림라인이 있어야 됩니다. 클라우드 PC처럼 cmd 파일을 못 돌리는 곳에서 쓰세요.", Theme.Muted);
            if (miss.Count > 0) Row(new[] { Btn(fetching ? "받는 중..." : "빠진 파일 받기", 180, Theme.Pink, delegate { Conf.Set("libs-skip|" + Cnf.Folder, ""); FetchLibraries(Libraries.MissingSets(lbin), null); }) });
        }

        if (Cnf.Ok) {
            Sub("엔비디아 셰이더 힙 (튕김 방지)");
            var heapState = new Label { AutoSize = true, ForeColor = Theme.Label, Location = new Point(P(24), y), Text = "지금 드라이버 상태를 확인하는 중..." };
            body.Controls.Add(heapState); y += P(30);
            // 버튼을 누르면 그 값으로 바로 넣음 (권한 확인 창). 주황색은 지금 드라이버에 실제로 들어 있는 값.
            Action<int> setHeap = want => {
                if (want == 0) {
                    if (MessageBox.Show(this, "엔비디아 드라이버의 셰이더 힙 설정을 지워서 드라이버 기본값(512MB)으로 되돌릴까요?\n\n512MB면 게임이 튕길 수 있습니다. 다른 드라이버 설정은 그대로입니다. Windows 권한 확인 창이 뜨면 '예'를 눌러 주세요.", "스까런처", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    int rc;
                    try { rc = Nvidia.Revert(); } catch (System.ComponentModel.Win32Exception) { MessageBox.Show(this, "권한 확인 창에서 취소했습니다.", "스까런처"); return; }
                    Conf.Set("nvidia", ""); Conf.Set("heap-checked", "");
                    ShowPage("paths");
                    MessageBox.Show(this, rc == 0 ? "512MB(드라이버 기본값)로 되돌렸습니다. 다음 게임 실행부터 적용됩니다." : "되돌리지 못했습니다 (코드 " + rc + ").", "스까런처");
                    return;
                }
                Conf.Set("heap-mb", want.ToString());
                int code = ShaderHeap.Apply(Cnf.Larp, want);
                if (code == -2) { MessageBox.Show(this, "권한 확인 창에서 취소했습니다.", "스까런처"); return; }
                int now = ShaderHeap.ReadMb(Cnf.Larp);
                ShowPage("paths");
                MessageBox.Show(this, now >= 1024 ? "셰이더 힙을 " + now.ToString("N0") + "MB로 넣었습니다. 다음 게임 실행부터 적용됩니다." : "넣지 못했습니다 (코드 " + code + "). 엔비디아 그래픽카드인지, 빌드가 이 기능을 지원하는지 확인해 주세요.", "스까런처");
            };
            var b1 = Btn("1GB", 140, Theme.Border, delegate { setHeap(1024); });
            var b2 = Btn("2GB", 140, Theme.Border, delegate { setHeap(2048); });
            var b0 = Btn("원래대로 (512MB)", 180, Theme.Border, delegate { setHeap(0); });
            Row(new[] { b1, b2, b0 });
            Action<Button, bool> mark = (b, on) => { b.BackColor = on ? Theme.Pink : Theme.Border; b.ForeColor = on ? Theme.Bg : Theme.Text; };
            string larpNow = Cnf.Larp;
            var read = new System.Threading.Thread(delegate() {
                int mb = ShaderHeap.ReadMb(larpNow);
                try {
                    BeginInvoke((Action)delegate {
                        if (heapState.IsDisposed) return;
                        if (mb >= 1024) { heapState.Text = "✔ 지금 " + mb.ToString("N0") + "MB로 들어가 있습니다."; heapState.ForeColor = Theme.Mint; }
                        else if (mb > 0) { heapState.Text = "⚠ 지금 " + mb + "MB입니다. 1GB 이상으로 올리세요."; heapState.ForeColor = Theme.Amber; }
                        else if (mb == 0) { heapState.Text = "✖ 지금 512MB(드라이버 기본값)입니다. 게임이 튕길 수 있습니다 (0x887A0005). 1GB나 2GB를 누르세요."; heapState.ForeColor = Theme.Coral; }
                        else { heapState.Text = "확인할 수 없습니다 (엔비디아 그래픽카드가 아니거나, 이 빌드의 larp.exe에 확인 기능이 없음)."; heapState.ForeColor = Theme.Muted; }
                        mark(b1, mb == 1024); mark(b2, mb == 2048); mark(b0, mb == 0);
                    });
                } catch { }
            });
            read.IsBackground = true; read.Start();
            Note("엔비디아 드라이버가 이 게임(larp.exe)의 셰이더에 쓰는 그래픽카드 메모리 한도입니다. 기본 512MB면 'GPU 장치 손실(0x887A0005)'로 튕길 수 있어서, 빌드의 configure.cmd도 이 값을 올립니다. "
                + "버튼을 누르면 바로 넣습니다 (Windows 권한 확인 창). 주황색이 지금 들어 있는 값입니다. 늘린 만큼 그래픽카드 메모리(VRAM)를 쓸 수 있게 되니, 그래픽카드 메모리가 8GB 이하면 1GB를 권합니다. larp.exe에만 적용되고 다른 게임에는 영향이 없습니다. 다음 실행부터 적용됩니다.", Theme.Muted);
        }

        if (Cnf.Ok) {
            Sub("셰이더 캐시");
            // 용량은 '초기화'를 누를 때만 셈 (캐시 파일이 많아서 탭을 열 때 세면 멈춤).
            Note("이 빌드 폴더의 셰이더 캐시: " + (ShaderCache.HasAny(Cnf.Folder) ? "있음 (용량은 초기화를 누르면 보여 줍니다)" : "없음") + " (cache\\shaders, cache\\pipelines\\blobs-*)", Theme.Label);
            Note("빌드를 새 버전으로 덮어썼을 때 쓰세요 (DelusionFix 1.5.2처럼 개발자가 셰이더 캐시를 새로 만들라고 권장할 때). 세이브와 설정(data), 나머지 캐시는 그대로 둡니다. 초기화한 뒤 첫 실행은 셰이더를 다시 만드느라 오래 걸리고, 다 만들 때까지 타이틀에서 키보드·패드가 안 먹습니다. 엔비디아 드라이버 셰이더 캐시와는 다른 것입니다.", Theme.Muted);
            Row(new[] { Btn("셰이더 캐시 초기화", 200, Theme.Border, delegate { ResetShaderCache(); }) });
        }

        Sub("빌드 정리 (안 쓰는 빌드 지우기)");
        Note("예전에 받거나 '빌드 zip 풀기'로 풀어 둔 빌드 중 안 쓰는 것을 골라서 지웁니다 (휴지통으로). 지금 쓰는 빌드와 세이브가 들어 있는 폴더는 목록에 나오지 않습니다.", Theme.Muted);
        Row(new[] { Btn("안 쓰는 빌드 고르기", 200, Theme.Border, delegate { CleanBuilds(); }) });

        Sub("게임 폴더");
        Note(Cnf.GameOk ? "✔ " + Cnf.GameFolder : "⚠ " + (Cnf.GameFolder.Length > 0 ? Cnf.GameFolder + " 에 " + Cnf.GameExe + "가 없습니다." : "지정되지 않았습니다."), Cnf.GameOk ? Theme.Mint : Theme.Amber);
        Note(Cnf.GameExe + "가 있는 폴더입니다. 빌드 폴더의 game-dir.txt에도 적어 둡니다 (configure.cmd와 같은 파일).", Theme.Muted);
        Row(new[] {
            Btn("변경", 120, Theme.Cyan, delegate {
                if (!Cnf.Ok) { MessageBox.Show(this, "빌드 폴더를 먼저 골라 주세요.", "스까런처"); return; }
                string at = FolderPicker.Pick(this, Cnf.GameExe + "가 있는 게임 폴더", Cnf.GameFolder);
                if (at == null) return;
                if (!File.Exists(Path.Combine(at, Cnf.GameExe))) { MessageBox.Show(this, "그 폴더에는 " + Cnf.GameExe + "가 없습니다.\n" + at, "스까런처"); return; }
                Cnf.GameFolder = at; ShowPage("paths");
            }),
            Btn("폴더 열기", 130, Theme.Border, delegate { if (Cnf.GameOk) Process.Start("explorer.exe", "\"" + Cnf.GameFolder + "\""); }),
        });

        Sub("세이브·설정 폴더 (data)");
        Note((Cnf.DataCustom ? "직접 지정: " : "기본 (빌드 폴더 안): ") + Cnf.Data, Theme.Mint);
        Note("세이브와 게임 설정(settings.ini)이 들어가는 폴더입니다. 바꾸면 지금 폴더의 내용을 새 폴더로 옮길지 묻습니다. CNF를 새 버전으로 바꿔도 세이브가 그대로 남게 다른 곳에 두면 편합니다.", Theme.Muted);
        Row(new[] {
            Btn("변경", 120, Theme.Cyan, delegate { MoveData(FolderPicker.Pick(this, "세이브·설정을 둘 폴더", Cnf.Data)); }),
            Btn("기본으로", 130, Theme.Border, delegate { if (Cnf.Ok) MoveData(Path.Combine(Cnf.Folder, "data")); }),
            Btn("폴더 열기", 130, Theme.Border, delegate { Directory.CreateDirectory(Cnf.Data); Process.Start("explorer.exe", "\"" + Cnf.Data + "\""); }),
        });

        Sub("기록");
        Row(new[] {
            Btn("실행 로그 열기 (play.log)", 230, Theme.Border, delegate {
                string log = Path.Combine(Cnf.Logs, "play.log");
                if (File.Exists(log)) Process.Start("notepad.exe", "\"" + log + "\""); else MessageBox.Show(this, "아직 로그가 없습니다.", "스까런처");
            }),
            Btn("런처 설정 폴더 열기", 200, Theme.Border, delegate { Directory.CreateDirectory(Conf.Dir); Process.Start("explorer.exe", "\"" + Conf.Dir + "\""); }),
        });
    }

    /// 안 쓰는 빌드 폴더를 골라 휴지통으로 (지금 빌드, 세이브 폴더가 든 곳은 빼고).
    void CleanBuilds() {
        if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 정리해 주세요.", "스까런처"); return; }
        string cur = Cnf.Ok ? Path.GetFullPath(Cnf.Folder).TrimEnd('\\') : "";
        string data = Path.GetFullPath(Cnf.Data).TrimEnd('\\');
        Func<string, string, bool> inside = (child, parent) => child.Equals(parent, StringComparison.OrdinalIgnoreCase) || child.StartsWith(parent + "\\", StringComparison.OrdinalIgnoreCase);
        // 지울 곳: 스까런처가 풀어 둔 곳(builds\<zip 이름>)은 그 폴더 통째로, 그 밖은 빌드 폴더.
        var targets = new List<string>();
        Action<string> add = t => {
            try {
                t = Path.GetFullPath(t).TrimEnd('\\');
                if (!Directory.Exists(t)) return;
                foreach (string x in targets) if (x.Equals(t, StringComparison.OrdinalIgnoreCase)) return;
                targets.Add(t);
            } catch { }
        };
        string mine = Path.Combine(Conf.Dir, "builds");
        if (Directory.Exists(mine)) foreach (string d in Directory.GetDirectories(mine)) add(d);
        foreach (string f in Conf.Get("builds", "").Split('|')) {
            if (f.Length == 0) continue;
            string t = f;
            try { if (inside(Path.GetFullPath(f), Path.GetFullPath(mine))) continue; } catch { }
            add(t);
        }
        var items = new List<string[]>();   // { 폴더, 보이는 글 }
        foreach (string t in targets) {
            if (cur.Length > 0 && (inside(cur, t) || inside(t, cur))) continue;   // 지금 쓰는 빌드
            if (inside(data, t)) continue;                                        // 세이브가 든 곳
            string build = t;
            if (!File.Exists(Path.Combine(Path.Combine(t, "bin"), "larp.exe")))
                foreach (string sub in Directory.GetDirectories(t))
                    if (File.Exists(Path.Combine(Path.Combine(sub, "bin"), "larp.exe"))) { build = sub; break; }
            long mb = 0;
            try { foreach (string fl in Directory.GetFiles(t, "*", SearchOption.AllDirectories)) mb += new FileInfo(fl).Length; } catch { }
            mb /= 1024 * 1024;
            bool saves = Directory.Exists(Path.Combine(Path.Combine(build, "data"), Cnf.TitleId));
            items.Add(new[] { t, Cnf.NameOf(build) + "  ·  " + mb.ToString("N0") + " MB" + (saves ? "  ·  ⚠ 안에 세이브(data) 있음" : "") + "\n      " + t });
        }
        if (items.Count == 0) { MessageBox.Show(this, "지울 수 있는 빌드가 없습니다 (지금 쓰는 빌드는 지우지 않습니다).", "스까런처"); return; }

        var dlg = new Form { Text = "안 쓰는 빌드 지우기", StartPosition = FormStartPosition.CenterParent, Size = new Size(P(760), P(460)), BackColor = Theme.Bg, ForeColor = Theme.Text, Font = Ui.Font(10f), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var head = new Label { Text = "지울 빌드를 체크하세요. 지금 쓰는 빌드(" + (Cnf.Ok ? Cnf.BuildName : "-") + ")는 목록에 없습니다.", AutoSize = false, Size = new Size(P(720), P(40)), Location = new Point(P(14), P(10)), ForeColor = Theme.Label };
        var list = new CheckedListBox { Location = new Point(P(14), P(54)), Size = new Size(P(716), P(300)), BackColor = Theme.Panel, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, CheckOnClick = true, HorizontalScrollbar = true };
        foreach (var it in items) list.Items.Add(it[1].Replace("\n      ", "   |   "));
        var go = Ui.Button("선택한 빌드 휴지통으로", 240, 40, Theme.Pink, s);
        go.Location = new Point(P(14), P(366));
        var cancel = Ui.Button("닫기", 120, 40, Theme.Border, s);
        cancel.Location = new Point(P(270), P(366));
        cancel.Click += delegate { dlg.Close(); };
        go.Click += delegate {
            var pick = new List<string>();
            foreach (int k in list.CheckedIndices) pick.Add(items[k][0]);
            if (pick.Count == 0) { MessageBox.Show(dlg, "지울 빌드를 체크해 주세요.", "스까런처"); return; }
            if (MessageBox.Show(dlg, pick.Count + "개 빌드 폴더를 휴지통으로 옮길까요?\n\n" + string.Join("\n", pick.ToArray()) + "\n\n휴지통에서 되살릴 수 있습니다 (휴지통이 없는 드라이브는 바로 지워집니다).", "빌드 지우기", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string err = "";
            Cursor = Cursors.WaitCursor;
            foreach (string t in pick) {
                try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(t, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); }
                catch (Exception e) { err += "\n" + t + ": " + e.Message; }
            }
            Cursor = Cursors.Default;
            MessageBox.Show(dlg, err.Length == 0 ? "휴지통으로 옮겼습니다." : "일부를 지우지 못했습니다:" + err, "스까런처");
            dlg.Close();
        };
        dlg.Controls.Add(head); dlg.Controls.Add(list); dlg.Controls.Add(go); dlg.Controls.Add(cancel);
        dlg.ShowDialog(this);
        ShowPage("paths");
    }

    /// 빌드 폴더의 셰이더 캐시(cache\shaders, cache\pipelines\blobs-*)를 지움 (DelusionFix 안내와 같이).
    void ResetShaderCache() {
        if (!Cnf.Ok) return;
        if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 초기화해 주세요.", "스까런처"); return; }
        long mb = ShaderCache.SizeMb(Cnf.Folder);
        if (mb <= 0) { MessageBox.Show(this, "지울 셰이더 캐시가 없습니다.", "스까런처"); return; }
        if (MessageBox.Show(this, "이 빌드의 셰이더 캐시 " + mb.ToString("N0") + " MB를 지울까요?\n\n" + Cnf.Folder + "\n\n세이브와 설정은 그대로 남습니다. 다음 실행은 셰이더를 다시 만드느라 오래 걸리고, 다 만들 때까지 타이틀에서 입력이 안 먹습니다.", "셰이더 캐시 초기화", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Cursor = Cursors.WaitCursor;
        string err = ShaderCache.Reset(Cnf.Folder);
        Cursor = Cursors.Default;
        MessageBox.Show(this, err == null ? "셰이더 캐시를 지웠습니다. 다음 실행 때 새로 만듭니다." : "일부를 지우지 못했습니다: " + err, "스까런처");
        ShowPage("paths");
    }

    Button Btn(string text, int w, Color c, EventHandler click) { var b = Ui.Button(text, w, 40, c, s); if (click != null) b.Click += click; return b; }

    /// 세이브·설정 폴더를 `to`로: 지금 폴더에 내용이 있으면 옮길지 묻습니다.
    void MoveData(string to) {
        if (to == null) return;
        if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 바꿔 주세요.", "스까런처"); return; }
        string from = Cnf.Data;
        string full = Path.GetFullPath(to).TrimEnd('\\');
        if (string.Equals(full, Path.GetFullPath(from).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
        bool isDefault = Cnf.Ok && string.Equals(full, Path.GetFullPath(Path.Combine(Cnf.Folder, "data")).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        bool has = Directory.Exists(from) && Directory.GetFileSystemEntries(from).Length > 0;
        if (has) {
            if (Directory.Exists(to) && Directory.GetFileSystemEntries(to).Length > 0) {
                var r = MessageBox.Show(this, "새 폴더에 이미 파일이 있습니다.\n" + to + "\n\n지금 세이브를 옮기지 않고, 새 폴더의 세이브를 그대로 쓸까요?\n(아니요: 취소)", "스까런처", MessageBoxButtons.YesNo);
                if (r != DialogResult.Yes) return;
            } else {
                var r = MessageBox.Show(this, "지금 세이브·설정을 새 폴더로 옮길까요?\n" + from + "\n→ " + to + "\n\n예: 옮기기   아니요: 옮기지 않고 새 폴더 쓰기 (처음부터)", "스까런처", MessageBoxButtons.YesNoCancel);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.Yes) {
                    try {
                        Directory.CreateDirectory(Path.GetDirectoryName(full));
                        if (Directory.Exists(to)) Directory.Delete(to);
                        if (string.Equals(Path.GetPathRoot(from), Path.GetPathRoot(full), StringComparison.OrdinalIgnoreCase)) Directory.Move(from, to);
                        else { CopyDir(from, to); Directory.Move(from, from.TrimEnd('\\') + ".moved-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); }
                    } catch (Exception e) { MessageBox.Show(this, "옮기지 못했습니다: " + e.Message, "스까런처"); return; }
                }
            }
        }
        Conf.Set("data", isDefault ? "" : full);
        ShowPage("paths");
    }

    static void CopyDir(string from, string to) {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (string d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }
    void Row(Button[] buttons) {
        int x = P(24);
        foreach (var b in buttons) { b.Location = new Point(x, y); body.Controls.Add(b); x += b.Width + P(10); }
        y += P(56);
    }
}

static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread]
    static int Main(string[] args) {
        if (args.Length == 1 && args[0] == "--nv-revert") return Nvidia.RevertNow();
        try { SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        // --page <start|graphics|saves|paths>: that tab first.
        Application.Run(new MainForm(args.Length == 2 && args[0] == "--page" ? args[1] : null));
        return 0;
    }
}

}
