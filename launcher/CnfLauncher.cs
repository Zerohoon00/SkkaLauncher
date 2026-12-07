// 스까런처: larp(DelusionFix 1.3.4 한글·F4판 및 순정 CNF)를 한글로 설정하고 실행하는 런처.
// .NET Framework 4의 C# 컴파일러(C# 5.0)로 빌드: build.ps1.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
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

/// 런처 자신의 설정: %LOCALAPPDATA%\SkkaLauncher\launcher.ini (key=value).
public static class Conf {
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

/// options.ini 읽기/쓰기 (주석과 다른 키를 보존하며 UTF-8 No-BOM 저장).
public static class OptionsIni {
    public static string FileOf(string folder) { return Path.Combine(folder, "options.ini"); }

    public static string Get(string folder, string key, string def) {
        if (string.IsNullOrEmpty(folder)) return def;
        string path = FileOf(folder);
        if (!File.Exists(path)) return def;
        string target = key.ToLowerInvariant();
        string result = null;
        try {
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8)) {
                string t = line.Trim();
                if (t.Length == 0 || t.StartsWith(";") || t.StartsWith("#")) continue;
                int eq = t.IndexOf('=');
                if (eq <= 0) continue;
                string k = t.Substring(0, eq).Trim().ToLowerInvariant();
                if (k != target) continue;
                string v = t.Substring(eq + 1).Trim();
                if (k == "game_dir") {
                    v = v.Trim('"');
                } else {
                    int c = v.IndexOfAny(new[] { ';', '#' });
                    if (c >= 0) v = v.Substring(0, c);
                    v = v.Trim().ToLowerInvariant();
                }
                result = v;
            }
        } catch { }
        return result != null ? result : def;
    }

    public static void Set(string folder, string key, string value) {
        if (string.IsNullOrEmpty(folder)) return;
        string path = FileOf(folder);
        var lines = new List<string>();
        if (File.Exists(path)) {
            lines.AddRange(File.ReadAllLines(path, Encoding.UTF8));
        } else {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("options.ini")) {
                if (s != null) {
                    using (var r = new StreamReader(s, Encoding.UTF8)) {
                        string text = r.ReadToEnd().Replace("\r\n", "\n");
                        lines.AddRange(text.Split('\n'));
                        while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
                    }
                }
            }
        }
        string target = key.ToLowerInvariant();
        int at = -1;
        for (int i = 0; i < lines.Count; i++) {
            string t = lines[i].Trim();
            if (t.Length == 0 || t.StartsWith(";") || t.StartsWith("#")) continue;
            int eq = t.IndexOf('=');
            if (eq > 0 && t.Substring(0, eq).Trim().ToLowerInvariant() == target) at = i;
        }
        string entry = key + " = " + value;
        if (at >= 0) lines[at] = entry;
        else lines.Add(entry);
        Directory.CreateDirectory(folder);
        File.WriteAllText(path, string.Join("\r\n", lines.ToArray()) + "\r\n", new UTF8Encoding(false));
    }
}

public sealed class LarpCaps {
    public bool HasNvProfileHyphen;
    public bool HasNvProfileStock;
    public bool HasLang;
    public bool HasLangKo;
    public bool IsEnhanced { get { return HasNvProfileHyphen || HasLang; } }
}

/// CNF / DelusionFix(larp) 폴더와 실행 파일 기능 감지.
public static class Cnf {
    public const string TitleId = "7952987A";
    public const string GameExe = "game_scarlett_master.exe";

    static string cachedCapsKey;
    static LarpCaps cachedCaps;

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
            foreach (string guess in new[] {
                Path.Combine(home, @"Downloads\PORT\DelusionFix8GB (1)"),
                Path.Combine(home, @"Desktop\larp"),
                Path.Combine(home, @"Downloads\larp"),
                @"C:\larp", @"D:\larp", @"E:\larp"
            })
                if (IsCnf(guess)) return guess;
            return saved;
        }
    }
    public static bool Ok { get { return IsCnf(Folder); } }
    public static string Larp { get { return Path.Combine(Path.Combine(Folder, "bin"), "larp.exe"); } }

    public static LarpCaps Caps {
        get {
            string exe = Ok ? Larp : "";
            if (exe.Length == 0 || !File.Exists(exe)) return new LarpCaps();
            try {
                var fi = new FileInfo(exe);
                string key = exe + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
                if (cachedCaps != null && cachedCapsKey == key) return cachedCaps;
                var err = new StringBuilder();
                var psi = new ProcessStartInfo(exe, "--help") {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    WorkingDirectory = Folder
                };
                string stdout = "";
                using (var p = Process.Start(psi)) {
                    p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                        if (e.Data != null) err.AppendLine(e.Data);
                    };
                    p.BeginErrorReadLine();
                    stdout = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(8000)) { try { p.Kill(); } catch { } }
                }
                string txt = stdout + "\n" + err.ToString();
                var c = new LarpCaps();
                c.HasNvProfileHyphen = txt.Contains("nv-profile");
                c.HasNvProfileStock = !c.HasNvProfileHyphen && txt.Contains("nvprofile");
                c.HasLang = txt.Contains("--lang");
                c.HasLangKo = c.HasLang && (txt.Contains(", ko,") || txt.Contains("en, ko") || txt.Contains("ko, "));
                cachedCapsKey = key;
                cachedCaps = c;
                return c;
            } catch {
                return new LarpCaps();
            }
        }
    }

    public static bool IsEnhanced { get { return Caps.IsEnhanced; } }

    public static string Data { get { string d = Conf.Get("data", ""); return d.Length > 0 ? d : Path.Combine(Folder, "data"); } }
    public static bool DataCustom { get { return Conf.Get("data", "").Length > 0; } }
    public static string TitleData { get { return Path.Combine(Data, TitleId); } }
    public static string Saves { get { return Path.Combine(TitleData, "saves"); } }
    public static string SettingsIni { get { return Path.Combine(TitleData, "settings.ini"); } }
    public static string Logs { get { return Path.Combine(Folder, "logs"); } }
    public static string Backups { get { return Path.Combine(Path.GetDirectoryName(Data.TrimEnd('\\')) ?? Folder, "save-backups"); } }

    public static string GameFolder {
        get {
            string fromOpt = "";
            try { fromOpt = OptionsIni.Get(Folder, "game_dir", ""); } catch { }
            if (fromOpt.Length > 0 && File.Exists(Path.Combine(fromOpt, GameExe))) return fromOpt;
            string fromTxt = "";
            try {
                string f = Path.Combine(Folder, "game-dir.txt");
                if (File.Exists(f)) {
                    string[] l = File.ReadAllLines(f, Encoding.UTF8);
                    if (l.Length > 0) fromTxt = l[0].Trim().Trim('\uFEFF').Trim('"');
                }
            } catch { }
            if (fromTxt.Length > 0 && File.Exists(Path.Combine(fromTxt, GameExe))) return fromTxt;
            return fromOpt.Length > 0 ? fromOpt : fromTxt;
        }
        set {
            OptionsIni.Set(Folder, "game_dir", value);
            File.WriteAllText(Path.Combine(Folder, "game-dir.txt"), value + "\r\n", new UTF8Encoding(false));
        }
    }
    public static bool GameOk { get { string g = GameFolder; return g.Length > 0 && File.Exists(Path.Combine(g, GameExe)); } }

    public static bool Running { get { return Process.GetProcessesByName("larp").Length > 0; } }
    public static string DefaultFolder { get { return Path.Combine(Conf.Dir, "CNF"); } }

    public static string BuildInfo {
        get {
            string info = "";
            try {
                string bt = Path.Combine(Folder, "BUILD.txt");
                if (File.Exists(bt)) {
                    foreach (string line in File.ReadAllLines(bt, Encoding.UTF8)) {
                        string t = line.Trim();
                        if (t.Length > 0) { info = t; break; }
                    }
                }
            } catch { }
            try {
                string exe = Larp;
                if (File.Exists(exe)) {
                    var fi = new FileInfo(exe);
                    string mb = (fi.Length / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture);
                    string fileNote = "bin\\larp.exe (" + fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm") + ", " + mb + " MB)";
                    info = info.Length > 0 ? info + "\n" + fileNote : fileNote;
                }
            } catch { }
            return info;
        }
    }

    public static bool HasDlss { get { return File.Exists(Path.Combine(Path.Combine(Path.Combine(Folder, "bin"), "dlss"), "nvngx_dlss.dll")); } }
    public static bool HasStreamline { get { return File.Exists(Path.Combine(Path.Combine(Path.Combine(Folder, "bin"), "streamline"), "sl.interposer.dll")); } }
    public static bool HasFsr { get { return File.Exists(Path.Combine(Path.Combine(Path.Combine(Folder, "bin"), "fsr"), "amd_fidelityfx_loader_dx12.dll")); } }
    public static bool HasOldAmdExe { get { return File.Exists(Path.Combine(Path.Combine(Folder, "bin"), "larp-amd.exe")); } }
    public static string ConfigureCmd { get { return Path.Combine(Folder, "configure.cmd"); } }
    public static string GpuFixer { get { return Path.Combine(Folder, "LarpGpuFixer.exe"); } }
    public static bool HasGpuFixer { get { return File.Exists(GpuFixer); } }
}

/// DLC / 애드온 라이선스 (LARP_OWNED).
public static class Addons {
    public static string Choice {
        get {
            string c = Conf.Get("licenses", "");
            if (c.Length > 0) return c;
            if (Cnf.Ok) {
                string fromOpt = OptionsIni.Get(Cnf.Folder, "licenses", "all");
                if (fromOpt.Length > 0) return fromOpt;
            }
            return "all";
        }
    }

    public static void SetChoice(string v) {
        Conf.Set("licenses", v);
        if (Cnf.Ok) { try { OptionsIni.Set(Cnf.Folder, "licenses", v); } catch { } }
    }

    public static string EnvValue(string v) {
        string norm = (v ?? "all").Trim().ToLowerInvariant();
        if (norm == "none" || norm.Length == 0) return "";
        if (norm == "all") return "9PN4LLBR8RCH,9PLVSSH8849X";
        var ids = new List<string>();
        foreach (string part in norm.Split(',')) {
            string k = part.Trim();
            string id = k == "ultimate" ? "9PN4LLBR8RCH" : k == "vcp" ? "9PLVSSH8849X" : "";
            if (id.Length > 0 && !ids.Contains(id)) ids.Add(id);
        }
        return string.Join(",", ids.ToArray());
    }
}

public sealed class NvStatus {
    public string State;
    public string Detail;
}

/// NVIDIA 드라이버 셰이더 힙 설정: DelusionFix(nv-profile) 및 순정(nvprofile) 정확 판별 + Profile Inspector 폴백.
public static class Nvidia {
    public const string ZipUrl = "https://github.com/Orbmu2k/nvidiaProfileInspector/releases/download/v3.0.2.3/nvidiaProfileInspector.zip";
    public static readonly string Dir = Path.Combine(Conf.Dir, "nvidiaProfileInspector");
    public static string Exe { get { return Path.Combine(Dir, "nvidiaProfileInspector.exe"); } }
    public const uint SettingId = 0x001ABC0F, Value = 0x40000000;

    public static bool HasCard {
        get { try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\NVIDIA Corporation\Global")) return k != null; } catch { return false; } }
    }

    static int RunReadOnly(string exe, string args, out string output) {
        output = "";
        try {
            var err = new StringBuilder();
            var psi = new ProcessStartInfo(exe, args) {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Cnf.Folder
            };
            using (var p = Process.Start(psi)) {
                p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                    if (e.Data != null) err.AppendLine(e.Data);
                };
                p.BeginErrorReadLine();
                string stdout = p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit(12000)) { try { p.Kill(); } catch { } return -1; }
                output = (stdout + "\n" + err.ToString()).Trim();
                return p.ExitCode;
            }
        } catch {
            return -1;
        }
    }

    static string FirstUsefulLine(string text) {
        if (string.IsNullOrEmpty(text)) return "";
        foreach (string raw in text.Replace("\r\n", "\n").Split('\n')) {
            string t = raw.Trim();
            if (t.Length > 0 && !t.StartsWith("D3D12 runtime:")) return t;
        }
        return text.Trim();
    }

    public static NvStatus Inspect() {
        var st = new NvStatus { State = "unsupported", Detail = "" };
        if (!Cnf.Ok) return st;
        var caps = Cnf.Caps;
        string output;
        if (caps.HasNvProfileHyphen) {
            int code = RunReadOnly(Cnf.Larp, "nv-profile", out output);
            st.Detail = FirstUsefulLine(output);
            string low = output.ToLowerInvariant();
            if (low.Contains("shader heap 1024 mib") || low.Contains("shader heap 2048 mib") || low.Contains("0x40000000") || low.Contains("0x80000000")) {
                st.State = "ok";
                return st;
            }
            if (code == 3 || low.Contains("not an nvidia") || low.Contains("no nvidia") || low.Contains("no nvapi")) {
                st.State = "no_nvidia";
                return st;
            }
            if (code >= 0) {
                st.State = "unset";
                return st;
            }
            return st;
        }
        if (caps.HasNvProfileStock) {
            int code = RunReadOnly(Cnf.Larp, "nvprofile", out output);
            st.Detail = FirstUsefulLine(output);
            string low = output.ToLowerInvariant();
            if (low.Contains("unrecognized") || low.Contains("wasn't recognized")) {
                st.State = "unsupported";
                return st;
            }
            if (code == 0) { st.State = "ok"; return st; }
            if (code == 3) { st.State = "no_nvidia"; return st; }
            if (code == 2 || code == 1) { st.State = "unset"; return st; }
        }
        return st;
    }

    public static int ApplyEnhanced(int mb) {
        var psi = new ProcessStartInfo(Cnf.Larp, "nv-profile --mb " + mb) {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Cnf.Folder
        };
        using (var p = Process.Start(psi)) {
            if (!p.WaitForExit(30000)) return -2;
            return p.ExitCode;
        }
    }

    public static int ApplyBuiltIn() {
        var psi = new ProcessStartInfo(Cnf.Larp, "nvprofile") {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Cnf.Folder
        };
        using (var p = Process.Start(psi)) {
            if (!p.WaitForExit(30000)) return -2;
            return p.ExitCode;
        }
    }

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

    public static int Import(string nip) {
        var psi = new ProcessStartInfo(Exe, "-silentImport \"" + nip + "\"") { UseShellExecute = true, Verb = "runas", WorkingDirectory = Dir };
        using (var p = Process.Start(psi)) {
            if (!p.WaitForExit(60000)) return -2;
            return p.ExitCode;
        }
    }

    public static bool Applied { get { return Conf.Get("nvidia", "") == "1"; } }
}

/// 키보드·마우스: DelusionFix(controls.ini + LARP_CONTROLS)와 순정 CNF(bindings.ini + LARP_MNK_BINDINGS) 자동 대응.
public static class Input {
    public static string Bindings { get { return Path.Combine(Cnf.Folder, "bindings.ini"); } }
    public static string Controls { get { return Path.Combine(Cnf.Folder, "controls.ini"); } }
    public static string ActiveFile { get { return Cnf.IsEnhanced ? Controls : Bindings; } }
    static string OldDll { get { return Path.Combine(Path.Combine(Cnf.Folder, "bin"), "xinput1_4.dll"); } }

    public static bool MouseOn { get { return Conf.Get("mouse", "1") == "1"; } }
    public static bool DirectLook { get { return Conf.Get("look-style", "direct") == "direct"; } }
    public static void SetDirectLook(bool v) { Conf.Set("look-style", v ? "direct" : "larp"); }

    const float BaseAimSens = 0.0015f;
    const float BaseStickSens = 0.135f;

    const string FallbackBindings =
        "# Edit while the game is closed, or save for your next launch.\r\n" +
        "Sensitivity = 0.135\r\n" +
        "NativeAim = 1\r\n" +
        "AimSensitivity = 0.0015\r\n" +
        "InvertY = 0\r\n" +
        "MenuMouse = 1\r\n" +
        "MoveUp = W\r\nMoveDown = S\r\nMoveLeft = A\r\nMoveRight = D\r\n" +
        "Sprint = Shift\r\nSprintMode = click\r\n" +
        "RT = Mouse1\r\nLT = Mouse2\r\nA = Enter\r\nB = R, Backspace\r\nX = Space\r\nY = F\r\n" +
        "LB = Tab\r\nRB = Q\r\nLS = Ctrl\r\nRS = Mouse3\r\nMenu = Esc\r\nView = V\r\n" +
        "DpadUp = Up\r\nDpadDown = Down\r\nDpadLeft = Left\r\nDpadRight = Right\r\n";

    const string FallbackControls =
        "sensitivity = 1.0\r\ninvert_y = 0\r\nwheel_invert = 0\r\nvehicle_auto_center = 1\r\nkeyboard_driving = 0\r\n\r\n" +
        "move_up = W\r\nmove_down = S\r\nmove_left = A\r\nmove_right = D\r\n" +
        "sprint = SHIFT\r\nconfirm = ENTER\r\njump = SPACE\r\nreload = R\r\ncancel = BACKSPACE\r\n" +
        "enter_vehicle = F\r\ninteract = E\r\nweapon_wheel = TAB\r\ncover = Q\r\ncrouch = CTRL\r\n" +
        "look_behind = C\r\nview = V\r\nmenu = ESC\r\npause = P\r\nmap = M\r\naim_key = Z\r\nshoot_key = X\r\n" +
        "dpad_up = UP\r\ndpad_down = DOWN\r\ndpad_left = LEFT\r\ndpad_right = RIGHT\r\n";

    public static void EnsureBindings() {
        if (File.Exists(Bindings)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(Bindings));
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("bindings.ini")) {
            if (s != null) { using (var f = File.Create(Bindings)) s.CopyTo(f); return; }
        }
        File.WriteAllText(Bindings, FallbackBindings, new UTF8Encoding(false));
    }

    public static void EnsureControls() {
        if (File.Exists(Controls)) {
            // DelusionFix 기본 2줄 스텁(enabled = 0)뿐이면 키 배치 목록을 채워 넣되 enabled 값은 유지.
            if (ReadFileValue(Controls, "move_up", "") == "") {
                string prevEnabled = ReadFileValue(Controls, "enabled", "");
                string tmpl = ReadResourceText("controls.example.ini") ?? FallbackControls;
                if (prevEnabled.Length > 0) tmpl = "enabled = " + prevEnabled + "\r\n\r\n" + tmpl;
                File.WriteAllText(Controls, tmpl, new UTF8Encoding(false));
            }
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Controls));
        string text = ReadResourceText("controls.example.ini") ?? FallbackControls;
        File.WriteAllText(Controls, text, new UTF8Encoding(false));
    }

    static string ReadResourceText(string name) {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) {
            if (s == null) return null;
            using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
        }
    }

    public static void DisableOldDll() {
        try {
            if (!File.Exists(OldDll)) return;
            string off = OldDll + ".off";
            if (File.Exists(off)) File.Delete(off);
            File.Move(OldDll, off);
        } catch { }
    }

    static string ReadFileValue(string path, string key, string def) {
        try {
            if (File.Exists(path))
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8)) {
                    string body = line.Split(';', '#')[0];
                    int eq = body.IndexOf('=');
                    if (eq > 0 && body.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                        return body.Substring(eq + 1).Trim();
                }
        } catch { }
        return def;
    }

    static void SetFileValue(string path, string key, string value, bool isControls) {
        if (isControls) EnsureControls(); else EnsureBindings();
        var lines = new List<string>(File.ReadAllLines(path, Encoding.UTF8));
        bool found = false;
        for (int n = 0; n < lines.Count; n++) {
            string body = lines[n].Split(';', '#')[0];
            int eq = body.IndexOf('=');
            if (eq > 0 && body.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) {
                lines[n] = key + " = " + value;
                found = true;
                break;
            }
        }
        if (!found) lines.Insert(0, key + " = " + value);
        File.WriteAllText(path, string.Join("\r\n", lines.ToArray()) + "\r\n", new UTF8Encoding(false));
    }

    static string Value(string key, string def) { return ReadFileValue(Bindings, key, def); }
    static void SetValue(string key, string value) { SetFileValue(Bindings, key, value, false); }

    public static bool NativeAim { get { return Value("NativeAim", "1") != "0"; } }
    public static void SetNativeAim(bool v) { SetValue("NativeAim", v ? "1" : "0"); }

    public static bool MenuMouse { get { return Value("MenuMouse", "1") != "0"; } }
    public static void SetMenuMouse(bool v) { SetValue("MenuMouse", v ? "1" : "0"); }

    public static bool VehicleAutoCenter { get { return ReadFileValue(Controls, "vehicle_auto_center", "1") != "0"; } }
    public static void SetVehicleAutoCenter(bool v) { SetFileValue(Controls, "vehicle_auto_center", v ? "1" : "0", true); }

    public static bool KeyboardDriving { get { return ReadFileValue(Controls, "keyboard_driving", "0") == "1"; } }
    public static void SetKeyboardDriving(bool v) { SetFileValue(Controls, "keyboard_driving", v ? "1" : "0", true); }

    public static bool InvertY {
        get {
            string v = Cnf.IsEnhanced ? ReadFileValue(Controls, "invert_y", "0") : Value("InvertY", "0");
            return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
    }
    public static void SetInvertY(bool v) {
        if (Cnf.IsEnhanced) SetFileValue(Controls, "invert_y", v ? "1" : "0", true);
        else SetValue("InvertY", v ? "1" : "0");
    }

    public static string SprintMode { get { return Value("SprintMode", "click").ToLowerInvariant(); } }
    public static void SetSprintMode(string v) { SetValue("SprintMode", v); }

    /// 감도 배율 (1.0이 기본).
    public static float Sens {
        get {
            float f;
            if (Cnf.IsEnhanced) {
                return float.TryParse(ReadFileValue(Controls, "sensitivity", "1.0"), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f > 0 ? f : 1.0f;
            }
            if (NativeAim) {
                return float.TryParse(Value("AimSensitivity", "0.0015"), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f > 0 ? f / BaseAimSens : 1.0f;
            }
            return float.TryParse(Value("Sensitivity", "0.135"), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f > 0 ? f / BaseStickSens : 1.0f;
        }
    }

    public static void SetSens(float mult) {
        if (Cnf.IsEnhanced) {
            if (mult < 0.1f) mult = 0.1f;
            if (mult > 5.0f) mult = 5.0f;
            SetFileValue(Controls, "sensitivity", mult.ToString("0.##", CultureInfo.InvariantCulture), true);
            return;
        }
        if (NativeAim) {
            float raw = mult * BaseAimSens;
            if (raw < 0.00005f) raw = 0.00005f;
            if (raw > 0.05f) raw = 0.05f;
            SetValue("AimSensitivity", raw.ToString("0.######", CultureInfo.InvariantCulture));
        } else {
            float raw = mult * BaseStickSens;
            if (raw < 0.01f) raw = 0.01f;
            if (raw > 2.0f) raw = 2.0f;
            SetValue("Sensitivity", raw.ToString("0.####", CultureInfo.InvariantCulture));
        }
    }

    public static void SetMouseOn(bool on) {
        Conf.Set("mouse", on ? "1" : "0");
        if (Cnf.IsEnhanced) {
            if (on) EnsureControls();
            if (File.Exists(Controls) && ReadFileValue(Controls, "enabled", "") != "") {
                SetFileValue(Controls, "enabled", on ? "1" : "0", true);
            }
        } else if (on) {
            EnsureBindings();
        }
        DisableOldDll();
    }
}

/// 내장 리소스 관리: 실행 시에는 빠진 파일만 채우고 기존 larp.exe/SDL3.dll/설정을 절대 덮어쓰지 않음.
public static class Bundled {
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

    public static bool ExtractIfMissing(string resName, string destPath) {
        if (File.Exists(destPath)) return false;
        using (var s = Res(resName)) {
            if (s == null) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(destPath));
            using (var f = File.Create(destPath)) s.CopyTo(f);
            return true;
        }
    }

    public static void ExtractOverwrite(string resName, string destPath, bool backup) {
        using (var s = Res(resName)) {
            if (s == null) return;
            if (Same(destPath, s)) return;
            if (backup && File.Exists(destPath)) {
                string bakPath = destPath + ".bak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Copy(destPath, bakPath, true);
            }
            s.Position = 0;
            Directory.CreateDirectory(Path.GetDirectoryName(destPath));
            using (var f = File.Create(destPath)) s.CopyTo(f);
        }
    }

    public static void Runtime(string folder, bool overwriteAll) {
        using (var s = Res("cnf-runtime.zip")) {
            if (s == null) return;
            using (var a = new System.IO.Compression.ZipArchive(s, System.IO.Compression.ZipArchiveMode.Read))
                foreach (var e in a.Entries) {
                    if (e.FullName.EndsWith("/")) continue;
                    string to = Path.Combine(folder, e.FullName.Replace('/', Path.DirectorySeparatorChar));
                    if (!overwriteAll && File.Exists(to)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    using (var src = e.Open()) using (var dst = File.Create(to)) src.CopyTo(dst);
                }
        }
    }

    /// 실행 시 호출: 빠진 파일만 복구하며, 기존 larp.exe / SDL3.dll / options.ini / BUILD.txt를 절대 덮어쓰지 않음.
    public static void EnsureMissing(string folder) {
        string bin = Path.Combine(folder, "bin");
        Directory.CreateDirectory(bin);
        Runtime(folder, false);
        bool wroteLarp = ExtractIfMissing("larp.exe", Path.Combine(bin, "larp.exe"));
        ExtractIfMissing("SDL3.dll", Path.Combine(bin, "SDL3.dll"));
        ExtractIfMissing("options.ini", Path.Combine(folder, "options.ini"));
        if (wroteLarp) ExtractIfMissing("BUILD.txt", Path.Combine(folder, "BUILD.txt"));
        ExtractIfMissing("trainer-lists.txt", Path.Combine(folder, "trainer-lists.txt"));
        ExtractIfMissing("trainer-sites.txt", Path.Combine(folder, "trainer-sites.txt"));
    }

    /// 명시적 초기화: 기존 larp.exe/SDL3.dll 백업 후 내장 신버전으로 교체.
    public static void ResetToBundled(string folder) {
        string bin = Path.Combine(folder, "bin");
        Directory.CreateDirectory(bin);
        Runtime(folder, true);
        ExtractOverwrite("larp.exe", Path.Combine(bin, "larp.exe"), true);
        ExtractOverwrite("SDL3.dll", Path.Combine(bin, "SDL3.dll"), true);
        ExtractOverwrite("BUILD.txt", Path.Combine(folder, "BUILD.txt"), false);
        ExtractOverwrite("trainer-lists.txt", Path.Combine(folder, "trainer-lists.txt"), false);
        ExtractOverwrite("trainer-sites.txt", Path.Combine(folder, "trainer-sites.txt"), false);
        ExtractIfMissing("options.ini", Path.Combine(folder, "options.ini"));
        ExtractIfMissing("bindings.ini", Path.Combine(folder, "bindings.ini"));
        ExtractIfMissing("controls.example.ini", Path.Combine(folder, "controls.ini"));
    }

    public static void Install(string folder) { EnsureMissing(folder); }

    public static void Install(string folder, bool repair) {
        if (repair) ResetToBundled(folder);
        else EnsureMissing(folder);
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
        if (!Regex.IsMatch(text, @"(?m)^\s*resolution\s*=")) {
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
            if (!o.Values.Contains(o.Value)) o.Values.Add(o.Value);
            Options.Add(o);
            comments.Clear();
        }
    }

    static List<string> ParseValues(string list) {
        var all = new List<string>();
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

/// 화면 크기: 16:9 해상도 및 DelusionFix 21:9(3440x1440) 지원.
public static class ScreenSize {
    public sealed class Item { public string Id, Label, Resolution; public bool Header, EnhancedOnly; }

    public static readonly Item[] All = {
        new Item { Header = true, Label = "── 자동 ──" },
        new Item { Id = "default", Label = "게임 기본값", Resolution = "default" },
        new Item { Header = true, Label = "── 16:9 ──" },
        new Item { Id = "3840x2160", Label = "3840x2160 (4K)", Resolution = "3840x2160" },
        new Item { Id = "2560x1440", Label = "2560x1440", Resolution = "2560x1440" },
        new Item { Id = "1920x1080", Label = "1920x1080", Resolution = "1920x1080" },
        new Item { Id = "1664x936", Label = "1664x936", Resolution = "1664x936" },
        new Item { Id = "1280x720", Label = "1280x720", Resolution = "1280x720" },
        new Item { Header = true, Label = "── 21:9 (DelusionFix) ──", EnhancedOnly = true },
        new Item { Id = "3440x1440", Label = "3440x1440 (21:9 와이드)", Resolution = "3440x1440", EnhancedOnly = true },
    };

    public static Item Find(string id) { foreach (var i in All) if (!i.Header && i.Id == id) return i; return null; }

    public static Size Monitor { get { return Screen.PrimaryScreen.Bounds.Size; } }

    public static Item Recommended() {
        Size m = Monitor;
        if (m.Width <= 0 || m.Height <= 0) return Find("default");
        if (Cnf.Ok && Cnf.IsEnhanced && (double)m.Width / m.Height >= 2.1 && m.Width >= 3440) return Find("3440x1440");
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

    public static Item Current() {
        string res = "default";
        try {
            var o = ResolutionOption(new SettingsFile(Cnf.SettingsIni));
            if (o != null) res = o.Value;
        } catch { }
        if (res == "default" && Cnf.Ok) {
            try {
                string optRes = OptionsIni.Get(Cnf.Folder, "resolution", "default");
                if (optRes.Length > 0 && optRes != "default") res = optRes;
            } catch { }
        }
        return Find(res) ?? Find("default");
    }

    public static void Pick(Item item) {
        Conf.Set("aspect", item.Resolution == "3440x1440" ? "21:9" : "16:9");
        Conf.Set("screen-picked", "1");
        var f = new SettingsFile(Cnf.SettingsIni);
        var o = ResolutionOption(f);
        if (o != null && o.Value != item.Resolution) { o.Value = item.Resolution; f.Save(); }
        if (Cnf.Ok) {
            // options.ps1는 16:9 해상도 목록만 허용하므로 3440x1440일 때는 options.ini를 default로 유지
            try { OptionsIni.Set(Cnf.Folder, "resolution", item.Resolution == "3440x1440" ? "default" : item.Resolution); } catch { }
        }
    }

    public static void FirstTime() {
        if (Conf.Get("screen-picked", "0") == "1") return;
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

    public static string SavesIn(string dir) {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
        string[] tries = {
            Path.Combine(Path.Combine(Path.Combine(dir, "data"), Cnf.TitleId), "saves"),
            Path.Combine(Path.Combine(dir, Cnf.TitleId), "saves"),
            Path.Combine(dir, "saves"),
        };
        foreach (string t in tries) if (HasSaves(t)) return t;
        if (HasSaves(dir)) return dir;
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

    public static DateTime Newest(string saves) {
        var t = DateTime.MinValue;
        try { foreach (string f in Directory.GetFiles(saves, "*", SearchOption.AllDirectories)) { var w = File.GetLastWriteTime(f); if (w > t) t = w; } } catch { }
        return t;
    }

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
    readonly Label sub, foot;
    string page = "start";
    SettingsFile settings;

    int P(int v) { return (int)(v * s); }

    public MainForm(string first) {
        s = Ui.Scale(this);
        Text = "스까런처";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg; ForeColor = Theme.Text; Font = Ui.Font(10f);
        ClientSize = new Size(P(1000), P(700));
        MinimumSize = new Size(P(860), P(560));

        var bar = new Panel { Dock = DockStyle.Top, Height = Math.Max(3, P(4)) };
        bar.Paint += delegate(object o, PaintEventArgs e) {
            using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(bar.ClientRectangle, Theme.Pink, Theme.Cyan, 0f)) e.Graphics.FillRectangle(b, bar.ClientRectangle);
        };
        tabs = new Panel { Dock = DockStyle.Left, Width = P(210), BackColor = Theme.Panel };
        var title = new Label { Text = "스까런처", Font = Ui.Bold(18f), ForeColor = Theme.Pink, AutoSize = true, Location = new Point(P(18), P(18)) };
        sub = new Label { Text = "larp", Font = Ui.Bold(11f), ForeColor = Theme.Cyan, AutoSize = true, Location = new Point(P(20), P(56)) };
        tabs.Controls.Add(title); tabs.Controls.Add(sub);
        string[][] names = { new[] { "start", "게임 시작" }, new[] { "graphics", "그래픽 설정" }, new[] { "saves", "세이브" }, new[] { "pad", "패드·최적화" }, new[] { "paths", "경로" } };
        int yPos = P(110);
        foreach (var n in names) {
            string key = n[0];
            var b = Ui.Button(n[1], 180, 44, Theme.Border, s);
            b.Location = new Point(P(15), yPos); b.TextAlign = ContentAlignment.MiddleLeft; b.Padding = new Padding(P(10), 0, 0, 0);
            b.Tag = key; b.Click += delegate { ShowPage(key); };
            tabs.Controls.Add(b); tabButtons.Add(b);
            yPos += P(52);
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
        ShowPage(first ?? (Cnf.Ok && Cnf.GameOk ? "start" : "paths"));
        if (first == null && !Cnf.Ok)
            Shown += delegate { InstallCnf(true); };
    }

    void InstallCnf(bool ask) {
        if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 다시 해 주세요.", "스까런처"); return; }
        if (!Cnf.Ok) {
            string to;
            if (ask) {
                var r = MessageBox.Show(this, "게임을 실행할 larp가 아직 설치되어 있지 않습니다.\n\n기본 위치에 설치할까요?\n" + Cnf.DefaultFolder
                    + "\n\n예: 기본 위치에 설치   아니요: 설치할 폴더 직접 고르기 (약 250MB)", "스까런처", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
                if (r == DialogResult.Cancel) return;
                to = r == DialogResult.Yes ? Cnf.DefaultFolder : FolderPicker.Pick(this, "larp를 설치할 폴더", Cnf.DefaultFolder);
            } else {
                to = FolderPicker.Pick(this, "larp를 설치할 폴더", Cnf.DefaultFolder);
            }
            if (to == null) return;
            Cursor = Cursors.WaitCursor;
            try {
                Directory.CreateDirectory(to);
                Bundled.ResetToBundled(to);
                Conf.Set("cnf", to);
                Cursor = Cursors.Default;
                MessageBox.Show(this, "설치했습니다.\n" + to + (Cnf.GameOk ? "" : "\n\n이제 '경로' 탭에서 게임 폴더(game_scarlett_master.exe가 있는 폴더)를 지정해 주세요."), "스까런처");
            } catch (Exception e) {
                Cursor = Cursors.Default;
                MessageBox.Show(this, "설치하지 못했습니다: " + e.Message, "스까런처");
            }
            ShowPage(Cnf.GameOk ? "start" : "paths");
            return;
        }

        string dir = Cnf.Folder;
        var mode = MessageBox.Show(this,
            "CNF/DelusionFix 폴더를 어떻게 고칠까요?\n\n"
            + "예: 빠진 파일만 복구 (권장 · 현재 larp.exe/SDL3.dll 유지)\n"
            + "아니요: 런처 내장 DelusionFix(한글·F4판)로 초기화 (기존 exe 백업)\n"
            + "취소: 아무것도 하지 않음",
            "스까런처", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (mode == DialogResult.Cancel) return;

        Cursor = Cursors.WaitCursor;
        try {
            if (mode == DialogResult.Yes) {
                Bundled.EnsureMissing(dir);
                if (Cnf.IsEnhanced) Input.EnsureControls(); else Input.EnsureBindings();
                Cursor = Cursors.Default;
                MessageBox.Show(this, "빠진 파일만 복구했습니다.\n(현재 larp.exe · SDL3.dll · 설정은 유지되었습니다)", "스까런처");
            } else {
                Bundled.ResetToBundled(dir);
                Cursor = Cursors.Default;
                MessageBox.Show(this, "런처 내장 버전(DelusionFix 1.3.4 한글·F4판)으로 초기화했습니다.\n(기존 larp.exe · SDL3.dll은 .bak으로 백업되었습니다)", "스까런처");
            }
        } catch (Exception e) {
            Cursor = Cursors.Default;
            MessageBox.Show(this, "고치지 못했습니다: " + e.Message, "스까런처");
        }
        ShowPage(page);
    }

    void RefreshFoot() {
        bool running = Cnf.Running;
        start.Enabled = !running;
        start.Text = running ? "실행 중" : "게임 시작";
        bool enh = Cnf.Ok && Cnf.IsEnhanced;
        sub.Text = enh ? "DelusionFix (한글·F4)" : Cnf.Ok ? "CNF (larp)" : "larp";
        string console = Conf.Get("console", "x") == "s" ? "Series S" : "Series X";
        string fr = Conf.Get("frame", "60");
        string frLabel = (fr == "uncapped" || fr == "0" || fr == "unlimited") ? "무제한" : fr + " fps";
        foot.Text = !Cnf.Ok ? "CNF 폴더를 지정해 주세요 (경로 탭)" : !Cnf.GameOk ? "게임 폴더를 지정해 주세요 (경로 탭)" : console + " · 목표 " + frLabel;
        foot.ForeColor = Cnf.Ok && Cnf.GameOk ? Theme.Muted : Theme.Amber;
    }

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
        else if (name == "pad") PadPage();
        else PathsPage();
        body.Controls.Add(new Label { Location = new Point(0, y + P(20)), Size = new Size(1, 1) });
        body.ResumeLayout();
        RefreshFoot();
    }

    // ---- 게임 시작 ----
    void StartPage() {
        Head("게임 시작");
        if (!Cnf.Ok || !Cnf.GameOk) Note("⚠ " + (!Cnf.Ok ? "CNF 폴더(bin\\larp.exe가 있는 폴더)" : "게임 폴더(" + Cnf.GameExe + "가 있는 폴더)") + "를 먼저 '경로' 탭에서 지정해 주세요.", Theme.Amber);
        if (!Cnf.Ok) Row(new[] { Btn("CNF 설치", 160, Theme.Pink, delegate { InstallCnf(true); }), Btn("경로 탭으로", 140, Theme.Border, delegate { ShowPage("paths"); }) });

        var caps = Cnf.Ok ? Cnf.Caps : new LarpCaps();
        bool enh = caps.IsEnhanced;

        Sub("콘솔");
        Choice(new[] { new[] { "x", "Series X", "200" }, new[] { "s", "Series S", "200" } }, Conf.Get("console", "x"), v => { Conf.Set("console", v); ShowPage("start"); });
        Note(Conf.Get("console", "x") == "s"
            ? "Series S: 게임이 저사양 콘솔로 인식합니다. RTX 3070 등 8~12GB 그래픽카드에 권장합니다."
            : "Series X: 게임이 고사양 콘솔로 인식합니다. 더 선명하고 비디오 메모리를 많이 씁니다.", Theme.Muted);

        Sub("프레임 목표");
        string curFrame = Conf.Get("frame", "60");
        if (curFrame == "0" || curFrame == "unlimited" || curFrame == "1000") curFrame = "uncapped";
        if (enh) {
            Choice(new[] {
                new[] { "30", "30 fps", "105" },
                new[] { "40", "40 fps", "105" },
                new[] { "60", "60 fps", "105" },
                new[] { "120", "120 fps", "110" },
                new[] { "uncapped", "무제한", "115" },
            }, curFrame, v => {
                Conf.Set("frame", v);
                if (Cnf.Ok) { try { OptionsIni.Set(Cnf.Folder, "frame_rate", v); } catch { } }
                ShowPage("start");
            });
        } else {
            Choice(new[] { new[] { "30", "30 fps", "120" }, new[] { "40", "40 fps", "120" }, new[] { "60", "60 fps", "120" } }, curFrame, v => {
                Conf.Set("frame", v);
                if (Cnf.Ok) { try { OptionsIni.Set(Cnf.Folder, "frame_rate", v); } catch { } }
                ShowPage("start");
            });
        }
        Note("게임이 목표로 하는 초당 프레임입니다 (게임 원래 값은 30). 그래픽 설정의 '프레임 상한'보다 우선합니다.", Theme.Muted);

        Sub(enh ? "화면 크기 (해상도)" : "화면 크기 (16:9 해상도)");
        if (Cnf.Ok) ScreenSize.FirstTime();
        var rec = ScreenSize.Recommended();
        var cur = Cnf.Ok ? ScreenSize.Current() : ScreenSize.Find("default");
        var shownSizes = new List<ScreenSize.Item>();
        foreach (var it in ScreenSize.All) {
            if (it.EnhancedOnly && !enh && cur.Id != "3440x1440") continue;
            shownSizes.Add(it);
        }
        var screenBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(P(24), y), Width = P(360), FlatStyle = FlatStyle.Flat, BackColor = Theme.RowHi, ForeColor = Theme.Text, Font = Ui.Font(10.5f), MaxDropDownItems = 14 };
        foreach (var it in shownSizes) screenBox.Items.Add(it.Header ? it.Label : (it == rec ? "★ " + it.Label + " — 내 모니터" : "    " + it.Label));
        int idx = shownSizes.IndexOf(cur);
        if (idx < 0) idx = shownSizes.IndexOf(ScreenSize.Find("default"));
        screenBox.SelectedIndex = Math.Max(0, idx);
        screenBox.MouseWheel += delegate(object sender, MouseEventArgs e) { if (!screenBox.DroppedDown) ((HandledMouseEventArgs)e).Handled = true; };
        bool screenReady = true;
        screenBox.SelectedIndexChanged += delegate {
            if (!screenReady) return;
            var it = shownSizes[screenBox.SelectedIndex];
            if (it.Header) { screenReady = false; screenBox.SelectedIndex = Math.Min(screenBox.SelectedIndex + 1, shownSizes.Count - 1); screenReady = true; it = shownSizes[screenBox.SelectedIndex]; }
            if (!Cnf.Ok) { MessageBox.Show(this, "CNF 폴더를 먼저 '경로' 탭에서 지정해 주세요.", "스까런처"); return; }
            if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 바꿔 주세요 (게임이 설정 파일을 덮어씁니다).", "스까런처"); ShowPage("start"); return; }
            try { ScreenSize.Pick(it); } catch (Exception e) { MessageBox.Show(this, "저장하지 못했습니다: " + e.Message, "스까런처"); }
            ShowPage("start");
        };
        body.Controls.Add(screenBox); y += P(42);
        Size mon = ScreenSize.Monitor;
        Note("내 모니터: " + mon.Width + "x" + mon.Height + " · ★가 모니터에 맞는 크기입니다. 다음 실행부터 LARP_RESOLUTION · settings.ini · options.ini에 적용됩니다.", Theme.Muted);

        if (enh) {
            Sub("셰이더 워밍업 (DelusionFix)");
            string curWarm = Conf.Get("warm", Cnf.Ok ? OptionsIni.Get(Cnf.Folder, "warm", "all") : "all");
            Choice(new[] {
                new[] { "all", "전체 (all · 권장)", "165" },
                new[] { "used", "사용분만 (used)", "155" },
                new[] { "off", "끔 (off)", "115" },
            }, curWarm, v => {
                Conf.Set("warm", v);
                if (Cnf.Ok) { try { OptionsIni.Set(Cnf.Folder, "warm", v); } catch { } }
                ShowPage("start");
            });
            Note("처음 실행 때 파이프라인을 미리 컴파일해 플레이 중 끊김을 줄입니다 (v1.3.4 기본값: all).", Theme.Muted);

            if (caps.HasLang) {
                Sub("게임 내 메뉴 언어 (F9 · F10)");
                string defLang = caps.HasLangKo ? "ko" : "auto";
                Choice(new[] {
                    new[] { "ko", "한국어 (ko)", "150" },
                    new[] { "en", "영어 (en)", "130" },
                    new[] { "auto", "자동 (auto)", "135" },
                }, Conf.Get("lang", defLang), v => { Conf.Set("lang", v); ShowPage("start"); });
                Note("게임 안 F9 성능 패널과 F10 설정 메뉴의 표시 언어입니다 (LARP_LANGUAGE).", Theme.Muted);
            }

            Sub("F4 스까런처 치트");
            Choice(new[] { new[] { "1", "켜기", "120" }, new[] { "0", "끄기", "120" } }, Conf.Get("cheats", "1"), v => { Conf.Set("cheats", v); ShowPage("start"); });
            Note("게임 안에서 F4로 스까런처 메뉴(치트, 비네팅, 키 배치, 게임 종료)를 엽니다. 치트는 처음에 '치트 켜기'를 두 번 눌러야 켜집니다.", Theme.Muted);

            Sub("비네팅 (화면 가장자리 어둡게)");
            Choice(new[] { new[] { "1", "켜기 (기본)", "130" }, new[] { "0", "끄기", "120" } }, Conf.Get("vignette", "1"), v => { Conf.Set("vignette", v); ShowPage("start"); });
            Note("실시간 비네팅 훅(LARP_VIGNETTE)을 쓰므로 꺼도 기존 셰이더 파이프라인 캐시를 다시 만들지 않습니다. 게임 안 F4에서도 바꿀 수 있습니다.", Theme.Muted);
        }

        Sub("DLC / 애드온 라이선스");
        Choice(new[] {
            new[] { "all", "모두 포함 (기본)", "170" },
            new[] { "ultimate", "Ultimate만", "140" },
            new[] { "vcp", "Vice City Pack만", "180" },
            new[] { "none", "없음", "100" },
        }, Addons.Choice, v => { Addons.SetChoice(v); ShowPage("start"); });
        Note("애드온 인증(LARP_OWNED)에 전달됩니다. Ultimate Edition Upgrade / Vice City Pack 포함 여부를 고릅니다.", Theme.Muted);

        Sub("텍스처 스트리밍 예산");
        string budget = Conf.Get("budget", "default");
        Choice(new[] { new[] { "default", "기본 (게임 값)", "160" }, new[] { "4000", "4000 MB", "120" }, new[] { "3000", "3000 MB", "120" }, new[] { "2000", "2000 MB", "120" } }, budget, v => {
            Conf.Set("budget", v);
            if (Cnf.Ok) { try { OptionsIni.Set(Cnf.Folder, "stream_budget", v); } catch { } }
            ShowPage("start");
        });
        Note("비디오 메모리가 모자랄 때 낮추세요 (게임 원래 값: Series X 6236 MB, Series S 3977 MB).", Theme.Muted);

        Sub("기타");
        var intro = new CheckBox { Text = "시작할 때 인트로 영상 보기", Checked = Conf.Get("intro", "0") == "1", AutoSize = true, Location = new Point(P(24), y), ForeColor = Theme.Text, BackColor = Theme.Bg };
        intro.CheckedChanged += delegate { Conf.Set("intro", intro.Checked ? "1" : "0"); };
        body.Controls.Add(intro); y += P(36);

        Note(enh
            ? "DelusionFix 호환 모드: 게임 안에서 F4(스까런처 메뉴: 치트·비네팅·키 배치·종료), F9(성능 패널), F10(설정 메뉴)을 모두 쓸 수 있습니다."
            : "공식 CNF 모드: 게임 안에서 F9(성능 패널), F10(설정 메뉴)을 쓸 수 있습니다.", Theme.Muted);
        Note("그래픽 설정(업스케일러, 프레임 생성, 그림자 등)은 '그래픽 설정' 탭에서 미리 정해 두면 시작할 때 적용됩니다.", Theme.Label);
        var big = Ui.Button(Cnf.Running ? "실행 중" : "게임 시작", 260, 56, Theme.Pink, s);
        big.Font = Ui.Bold(13f); big.Location = new Point(P(24), y); big.Enabled = !Cnf.Running;
        big.Click += delegate { Launch(); };
        body.Controls.Add(big); y += P(70);
    }

    void Launch() {
        if (!Cnf.Ok || !Cnf.GameOk) { ShowPage("paths"); MessageBox.Show(this, "CNF 폴더와 게임 폴더를 먼저 지정해 주세요.", "스까런처"); return; }
        if (Cnf.Running) { MessageBox.Show(this, "이미 실행 중입니다.", "스까런처"); return; }
        if (settings != null && page == "graphics") settings.Save();
        string folder = Cnf.Folder, bin = Path.Combine(folder, "bin");
        try { Bundled.EnsureMissing(folder); } catch (Exception e) { MessageBox.Show(this, "누락 파일을 확인하지 못했습니다: " + e.Message, "스까런처"); return; }
        Input.DisableOldDll();
        Directory.CreateDirectory(Cnf.Logs);
        string log = Path.Combine(Cnf.Logs, "play.log");
        var args = new StringBuilder();
        args.Append("run \"").Append(Path.Combine(Cnf.GameFolder, Cnf.GameExe)).Append("\" --execute");
        if (Conf.Get("console", "x") == "s") args.Append(" --console series-s");
        string budget = Conf.Get("budget", "default");
        if (budget != "default") args.Append(" --stream-budget ").Append(budget);
        args.Append(" --");
        if (Conf.Get("intro", "0") != "1") args.Append(" -skipToIIS");
        string line = "/d /c \"\"" + Cnf.Larp + "\" " + args + " > \"" + log + "\" 2>&1\"";
        var psi = new ProcessStartInfo("cmd.exe", line) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder };

        // 사용자가 직접 설정한 튜닝 환경변수(LARP_PIPELINE_WAIT_MS 등)는 유지하고 런처가 관리하는 변수만 초기화.
        foreach (string managed in new[] {
            "LARP_CACHE_DIR", "LARP_DATA_DIR", "LARP_FRAME_RATE", "LARP_RESOLUTION",
            "LARP_DLSS_PATH", "LARP_FSR_PATH", "LARP_STREAMLINE_DIR", "LARP_OWNED",
            "LARP_MNK_BINDINGS", "LARP_WARM", "LARP_HOME", "LARP_LANGUAGE",
            "LARP_CHEATS_ON", "LARP_VIGNETTE", "LARP_CONTROLS", "LARP_CONTROLS_INI",
            "LARP_MOUSE_CAMERA", "LARP_DUALSENSE", "LARP_DS_TRIGGERS", "LARP_DS_HAPTICS",
            "LARP_PROMPTS"
        }) {
            psi.EnvironmentVariables.Remove(managed);
        }

        string frame = Conf.Get("frame", "60").Trim().ToLowerInvariant();
        if (frame == "uncapped" || frame == "unlimited" || frame == "0") frame = "1000";

        psi.EnvironmentVariables["LARP_CACHE_DIR"] = Path.Combine(folder, "cache");
        psi.EnvironmentVariables["LARP_DATA_DIR"] = Cnf.Data;
        psi.EnvironmentVariables["LARP_FRAME_RATE"] = frame;
        string res = ScreenSize.Current().Resolution;
        if (res != "default") psi.EnvironmentVariables["LARP_RESOLUTION"] = res;
        psi.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(bin, "dlss");
        psi.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(bin, "fsr");
        string streamlineDir = Path.Combine(bin, "streamline");
        if (Directory.Exists(streamlineDir)) psi.EnvironmentVariables["LARP_STREAMLINE_DIR"] = streamlineDir;
        string owned = Addons.EnvValue(Addons.Choice);
        if (owned.Length > 0) psi.EnvironmentVariables["LARP_OWNED"] = owned;
        psi.EnvironmentVariables["LARP_HOME"] = folder;

        var caps = Cnf.Caps;
        if (caps.IsEnhanced) {
            string warm = Conf.Get("warm", OptionsIni.Get(folder, "warm", "all"));
            if (warm.Length > 0 && warm != "all") psi.EnvironmentVariables["LARP_WARM"] = warm;
            if (caps.HasLang) {
                psi.EnvironmentVariables["LARP_LANGUAGE"] = Conf.Get("lang", caps.HasLangKo ? "ko" : "auto");
            }
            psi.EnvironmentVariables["LARP_CHEATS_ON"] = Conf.Get("cheats", "1");
            psi.EnvironmentVariables["LARP_VIGNETTE"] = Conf.Get("vignette", "1");
            psi.EnvironmentVariables["LARP_CONTROLS"] = Input.MouseOn ? "mnk" : "pad";
            if (Input.MouseOn) {
                try { Input.EnsureControls(); } catch { }
                psi.EnvironmentVariables["LARP_CONTROLS_INI"] = Input.Controls;
                if (Input.DirectLook) psi.EnvironmentVariables["LARP_MOUSE_CAMERA"] = "direct";
            }
            psi.EnvironmentVariables["LARP_DUALSENSE"] = Conf.Get("ps", "1");
            psi.EnvironmentVariables["LARP_DS_TRIGGERS"] = Conf.Get("triggers", "1");
            psi.EnvironmentVariables["LARP_DS_HAPTICS"] = Conf.Get("haptics", "1");
            psi.EnvironmentVariables["LARP_PROMPTS"] = Conf.Get("prompts", "auto");
        } else {
            if (Input.MouseOn) {
                try { Input.EnsureBindings(); } catch { }
                psi.EnvironmentVariables["LARP_MNK_BINDINGS"] = Input.Bindings;
            }
        }

        Directory.CreateDirectory(Path.Combine(folder, "cache"));
        Directory.CreateDirectory(Cnf.Data);
        try { Process.Start(psi); } catch (Exception e) { MessageBox.Show(this, "실행하지 못했습니다: " + e.Message, "스까런처"); return; }
        start.Enabled = false; start.Text = "실행 중";
    }

    // ---- 그래픽 설정 ----
    void GraphicsPage() {
        Head("그래픽 설정");
        if (!Cnf.Ok) { Note("CNF 폴더를 먼저 '경로' 탭에서 지정해 주세요.", Theme.Amber); return; }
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
            try {
                settings.Save();
                foreach (var o in settings.Options) {
                    if (o.Key == "resolution") {
                        try { OptionsIni.Set(Cnf.Folder, "resolution", o.Value == "3440x1440" ? "default" : o.Value); } catch { }
                        break;
                    }
                }
                saved.ForeColor = Theme.Mint; saved.Text = "✔ 저장했습니다. 다음 실행부터 적용됩니다.";
            }
            catch (Exception e) { saved.ForeColor = Theme.Coral; saved.Text = "저장하지 못했습니다: " + e.Message; }
        };
        reset.Click += delegate {
            if (MessageBox.Show(this, "모든 그래픽 설정을 '기본 (게임 값)'으로 바꿀까요? (저장을 눌러야 적용됩니다)", "스까런처", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            foreach (var o in settings.Options) o.Value = "default";
            ShowPage("graphics");
        };
        reload.Click += delegate { ShowPage("graphics"); };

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
            row.Controls.Add(l); row.Controls.Add(a); row.Controls.Add(box);
            body.Controls.Add(row);
            new ToolTip().SetToolTip(row, about);
            y += P(60);
        }
    }

    // ---- 세이브 ----
    void SavesPage() {
        Head("세이브 가져오기");
        if (!Cnf.Ok) { Note("CNF 폴더를 먼저 '경로' 탭에서 지정해 주세요.", Theme.Amber); return; }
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
        if (!Cnf.Ok) { Note("CNF 폴더를 먼저 '경로' 탭에서 지정해 주세요.", Theme.Amber); return; }

        var caps = Cnf.Caps;
        bool enh = caps.IsEnhanced;
        bool mo = Input.MouseOn;

        Sub(enh ? "마우스·키보드 (DelusionFix controls.ini)" : "마우스·키보드 (bindings.ini)");
        if (enh) {
            Note(mo
                ? "✔ 켜져 있습니다 (LARP_CONTROLS=mnk → controls.ini · " + (Input.DirectLook ? "1:1 네이티브 카메라" : "스틱 방식") + ")."
                : "꺼져 있습니다 (LARP_CONTROLS=pad · 패드 전용). 켜면 마우스·키보드로 조작합니다.", mo ? Theme.Mint : Theme.Label);
            Row(new[] {
                Btn("켜기", 120, mo ? Theme.Pink : Theme.Border, delegate { SetMouseOn(true); }),
                Btn("끄기", 120, mo ? Theme.Border : Theme.Pink, delegate { SetMouseOn(false); }),
                Btn("키 배치 열기 (controls.ini)", 220, Theme.Border, delegate { OpenBindings(); }),
            });
            if (mo) {
                Note("시점 방식", Theme.Label);
                Choice(new[] {
                    new[] { "direct", "1:1 네이티브 카메라 (권장)", "230" },
                    new[] { "larp", "스틱 방식", "150" },
                }, Input.DirectLook ? "direct" : "larp", v => {
                    if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 바꿔 주세요.", "스까런처"); return; }
                    Input.SetDirectLook(v == "direct");
                    ShowPage("pad");
                });
                AddSensitivityRow();
                var vac = new CheckBox { Text = "운전 중 카메라 자동 중앙 (vehicle_auto_center)", Checked = Input.VehicleAutoCenter, AutoSize = true, ForeColor = Theme.Text, BackColor = Theme.Bg, Location = new Point(P(24), y) };
                vac.CheckedChanged += delegate { try { Input.SetVehicleAutoCenter(vac.Checked); } catch { } };
                body.Controls.Add(vac); y += P(30);
                var kbd = new CheckBox { Text = "키보드 운전 모드 (W/S 가속·브레이크, keyboard_driving)", Checked = Input.KeyboardDriving, AutoSize = true, ForeColor = Theme.Text, BackColor = Theme.Bg, Location = new Point(P(24), y) };
                kbd.CheckedChanged += delegate { try { Input.SetKeyboardDriving(kbd.Checked); } catch { } };
                body.Controls.Add(kbd); y += P(34);
            }
            Note("기본 키(controls.ini): WASD 이동, 마우스 시점, 왼쪽 클릭 사격(RT), 오른쪽 클릭 조준(LT), Shift 달리기, Space 점프(X), R/Backspace 재장전·취소(B), F 차 타기(Y), E 상호작용, Tab 무기 휠(LB), Q 엄폐(RB), Ctrl 웅크리기(LS), C 뒤돌아보기(RS), V 시점, Esc/P/M 메뉴.\n"
                + "게임 안 F4 → 키 배치에서도 바로 바꿀 수 있습니다.", Theme.Muted);
        } else {
            bool nativeAim = Input.NativeAim;
            Note(mo
                ? "✔ 켜져 있습니다 (LARP_MNK_BINDINGS → bindings.ini · " + (nativeAim ? "1:1 네이티브 카메라" : "오른쪽 스틱 방식") + ")."
                : "꺼져 있습니다. 패드 전용으로 실행할 때 끄세요.", mo ? Theme.Mint : Theme.Label);
            Row(new[] {
                Btn("켜기", 120, mo ? Theme.Pink : Theme.Border, delegate { SetMouseOn(true); }),
                Btn("끄기", 120, mo ? Theme.Border : Theme.Pink, delegate { SetMouseOn(false); }),
                Btn("키 배치 열기 (bindings.ini)", 220, Theme.Border, delegate { OpenBindings(); }),
            });
            if (mo) {
                Note("조준 방식", Theme.Label);
                Choice(new[] {
                    new[] { "1", "1:1 네이티브 카메라 (권장)", "230" },
                    new[] { "0", "오른쪽 스틱 방식", "190" },
                }, nativeAim ? "1" : "0", v => {
                    if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 바꿔 주세요.", "스까런처"); return; }
                    try { Input.SetNativeAim(v == "1"); } catch (Exception e) { MessageBox.Show(this, "바꾸지 못했습니다: " + e.Message, "스까런처"); }
                    ShowPage("pad");
                });
                AddSensitivityRow();
                var menuMouse = new CheckBox { Text = "메뉴·지도에서 마우스 커서 사용 (MenuMouse)", Checked = Input.MenuMouse, AutoSize = true, ForeColor = Theme.Text, BackColor = Theme.Bg, Location = new Point(P(24), y) };
                menuMouse.CheckedChanged += delegate { try { Input.SetMenuMouse(menuMouse.Checked); } catch { } };
                body.Controls.Add(menuMouse); y += P(34);
                Note("달리기 방식 (SprintMode)", Theme.Label);
                Choice(new[] {
                    new[] { "click", "클릭 (click)", "140" },
                    new[] { "hold", "누르기 (hold)", "140" },
                    new[] { "tap", "연타 (tap)", "130" },
                    new[] { "holda", "A 누르기 (holda)", "160" },
                }, Input.SprintMode, v => {
                    if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 바꿔 주세요.", "스까런처"); return; }
                    try { Input.SetSprintMode(v); } catch (Exception e) { MessageBox.Show(this, "바꾸지 못했습니다: " + e.Message, "스까런처"); }
                    ShowPage("pad");
                });
            }
            Note("기본 키(bindings.ini): WASD 이동, 마우스 1:1 시점, 왼쪽 클릭 사격(RT), 오른쪽 클릭 조준(LT), Shift 달리기, Space 점프(X), R/Backspace 취소·재장전(B), F 차 타기(Y), Enter 확인(A), Tab 무기 휠(LB), Q 엄폐(RB), Ctrl 웅크리기(LS), 휠 누르기(RS), Esc 메뉴, V 시점, 방향키 십자키.", Theme.Muted);
        }

        Sub("게임패드 (Xbox · DualSense · DualShock 4)");
        if (enh) {
            bool ps = Conf.Get("ps", "1") == "1";
            Note("PS 패드 직접 읽기 (LARP_DUALSENSE)", Theme.Label);
            Choice(new[] { new[] { "1", "켜기", "120" }, new[] { "0", "끄기", "120" } }, ps ? "1" : "0", v => { Conf.Set("ps", v); ShowPage("pad"); });
            Note("USB·블루투스 DualSense·DualShock 4를 직접 읽습니다. Steam 입력이나 DS4Windows를 쓰는 중이면 꺼 주세요 (이중 입력 방지).", Theme.Muted);
            if (ps) {
                Note("듀얼센스 어댑티브 트리거 (LARP_DS_TRIGGERS)", Theme.Label);
                Choice(new[] { new[] { "1", "켜기", "120" }, new[] { "0", "끄기", "120" } }, Conf.Get("triggers", "1"), v => { Conf.Set("triggers", v); ShowPage("pad"); });
                Note("듀얼센스 햅틱 진동 (LARP_DS_HAPTICS)", Theme.Label);
                Choice(new[] { new[] { "1", "켜기", "120" }, new[] { "0", "끄기", "120" } }, Conf.Get("haptics", "1"), v => { Conf.Set("haptics", v); ShowPage("pad"); });
            }
            Note("게임 속 버튼 아이콘 (LARP_PROMPTS)", Theme.Label);
            Choice(new[] {
                new[] { "auto", "자동", "105" },
                new[] { "playstation", "PS (○×□△)", "145" },
                new[] { "xbox", "Xbox (ABXY)", "145" },
                new[] { "keys", "키보드", "110" },
            }, Conf.Get("prompts", "auto"), v => { Conf.Set("prompts", v); ShowPage("pad"); });
        } else {
            Note("Xbox 패드와 DualSense·DualShock 4(USB·블루투스)를 별도 설정 없이 직접 읽습니다. DS4Windows나 Steam 입력을 쓰고 있다면 꺼 주세요.", Theme.Muted);
        }

        Sub("GPU · 업스케일러 라이브러리 도구");
        string libStatus = "DLSS: " + (Cnf.HasDlss ? "✔ 있음" : "없음")
            + "  ·  Streamline (DLSS FG): " + (Cnf.HasStreamline ? "✔ 있음" : "없음")
            + "  ·  FSR: " + (Cnf.HasFsr ? "✔ 있음" : "없음");
        Note(libStatus, Cnf.HasDlss && Cnf.HasFsr ? Theme.Mint : Theme.Label);
        Note("RTX 40·50 카드에서 DLSS 프레임 생성을 쓰려면 bin\\streamline이 필요합니다 (RTX 3070 등 30 시리즈에서는 DLSS 업스케일링 + FSR 프레임 생성을 권장합니다).", Theme.Muted);
        var toolBtns = new List<Button>();
        if (File.Exists(Cnf.ConfigureCmd) && (!Cnf.HasDlss || !Cnf.HasStreamline || !Cnf.HasFsr)) {
            toolBtns.Add(Btn("configure.cmd 실행 (라이브러리 받기)", 280, Theme.Cyan, delegate {
                try { Process.Start(new ProcessStartInfo(Cnf.ConfigureCmd) { WorkingDirectory = Cnf.Folder, UseShellExecute = true }); }
                catch (Exception e) { MessageBox.Show(this, "실행하지 못했습니다: " + e.Message, "스까런처"); }
            }));
        }
        if (Cnf.HasGpuFixer) {
            toolBtns.Add(Btn("LarpGpuFixer.exe 실행 (GPU 점검)", 260, Theme.Border, delegate {
                try { Process.Start(new ProcessStartInfo(Cnf.GpuFixer) { Arguments = "\"" + Cnf.Folder + "\"", WorkingDirectory = Cnf.Folder, UseShellExecute = true }); }
                catch (Exception e) { MessageBox.Show(this, "실행하지 못했습니다: " + e.Message, "스까런처"); }
            }));
        }
        if (toolBtns.Count > 0) Row(toolBtns.ToArray());

        Sub("엔비디아 드라이버 설정 (셰이더 힙)");
        NvStatus nv = Nvidia.Inspect();
        string nvMsg = nv.State == "ok" ? "✔ 적용되어 있습니다 (" + nv.Detail + ")"
            : nv.State == "no_nvidia" ? "엔비디아 그래픽 드라이버가 감지되지 않았습니다."
            : Nvidia.Applied ? "✔ 이전 적용 기록 있음 (" + Conf.Get("nvidia-at", "") + ")."
            : "아직 적용되지 않았습니다.";
        Color nvColor = nv.State == "ok" || Nvidia.Applied ? Theme.Mint : nv.State == "no_nvidia" ? Theme.Muted : Theme.Label;
        Note(nvMsg, nvColor);
        Note("드라이버의 'Larp (shader heap)' 프로필(0x001ABC0F)을 1024~2048 MiB로 높여 장치 손실 충돌을 방지합니다. 8GB 카드(RTX 3070 등)는 1024 MB도 충분합니다.", Theme.Muted);

        var status = new Label { AutoSize = true, ForeColor = Theme.Cyan, Location = new Point(P(24), y + P(50)) };
        if (caps.HasNvProfileHyphen) {
            var b1024 = Btn("1024 MB 적용 (8GB 권장)", 200, Theme.Pink, null);
            var b2048 = Btn("2048 MB 적용 (12GB+)", 190, Theme.Border, null);
            Action<int> runMb = delegate(int mb) {
                b1024.Enabled = false; b2048.Enabled = false;
                status.ForeColor = Theme.Cyan; status.Text = "larp nv-profile --mb " + mb + " 실행 중... (권한 창에서 '예')";
                var work = new System.Threading.Thread(delegate() {
                    try {
                        int code = Nvidia.ApplyEnhanced(mb);
                        if (code == 0) {
                            Conf.Set("nvidia", "1"); Conf.Set("nvidia-at", DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                            BeginInvoke((Action)delegate { ShowPage("pad"); MessageBox.Show(this, mb + " MiB로 적용했습니다.", "스까런처"); });
                        } else {
                            BeginInvoke((Action)delegate { b1024.Enabled = true; b2048.Enabled = true; status.ForeColor = Theme.Amber; status.Text = "적용 실패 (코드 " + code + ")."; });
                        }
                    } catch (System.ComponentModel.Win32Exception) {
                        BeginInvoke((Action)delegate { b1024.Enabled = true; b2048.Enabled = true; status.ForeColor = Theme.Amber; status.Text = "권한 확인 창에서 취소했습니다."; });
                    } catch (Exception e) {
                        BeginInvoke((Action)delegate { b1024.Enabled = true; b2048.Enabled = true; status.ForeColor = Theme.Coral; status.Text = "실패: " + e.Message; });
                    }
                });
                work.IsBackground = true; work.Start();
            };
            b1024.Click += delegate { runMb(1024); };
            b2048.Click += delegate { runMb(2048); };
            Row(new[] { b1024, b2048, Btn("Profile Inspector", 170, Theme.Border, OpenProfileInspector) });
        } else {
            var apply = Btn(nv.State == "ok" ? "다시 적용" : "자동 적용", 160, Theme.Pink, null);
            apply.Click += delegate {
                if (nv.State == "no_nvidia" && !Nvidia.HasCard && MessageBox.Show(this, "엔비디아 드라이버를 찾지 못했습니다. 그래도 진행할까요?", "스까런처", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                apply.Enabled = false;
                Action<string> say = t => BeginInvoke((Action)delegate { status.ForeColor = Theme.Cyan; status.Text = t; });
                var work = new System.Threading.Thread(delegate() {
                    try {
                        if (caps.HasNvProfileStock) {
                            say("larp nvprofile 실행 중... (권한 확인 창에서 '예')");
                            int code = Nvidia.ApplyBuiltIn();
                            if (code == 0) {
                                Conf.Set("nvidia", "1"); Conf.Set("nvidia-at", DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                                BeginInvoke((Action)delegate { ShowPage("pad"); MessageBox.Show(this, "적용했습니다. 다음 게임 실행부터 쓰입니다.", "스까런처"); });
                                return;
                            }
                        }
                        Nvidia.Download(say);
                        string nip = Nvidia.WriteProfile();
                        say("드라이버에 넣는 중... (권한 확인 창에서 '예')");
                        int imp = Nvidia.Import(nip);
                        if (imp == 0) {
                            Conf.Set("nvidia", "1"); Conf.Set("nvidia-at", DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                            BeginInvoke((Action)delegate { ShowPage("pad"); MessageBox.Show(this, "적용했습니다. 다음 게임 실행부터 쓰입니다.", "스까런처"); });
                        } else BeginInvoke((Action)delegate { apply.Enabled = true; status.ForeColor = Theme.Amber; status.Text = "적용하지 못했습니다 (코드 " + imp + ")."; });
                    } catch (System.ComponentModel.Win32Exception) {
                        BeginInvoke((Action)delegate { apply.Enabled = true; status.ForeColor = Theme.Amber; status.Text = "권한 확인 창에서 취소했습니다."; });
                    } catch (Exception e) {
                        BeginInvoke((Action)delegate { apply.Enabled = true; status.ForeColor = Theme.Coral; status.Text = "실패: " + e.Message; });
                    }
                });
                work.IsBackground = true; work.Start();
            };
            Row(new[] { apply, Btn("Profile Inspector 수동 열기", 220, Theme.Border, OpenProfileInspector) });
        }
        body.Controls.Add(status);
        y += P(30);
        Note("같이 하면 좋은 것: 엔비디아 제어판 → 3D 설정 관리 → '셰이더 캐시 크기'를 '무제한'으로 설정하세요.", Theme.Label);
    }

    void AddSensitivityRow() {
        float sens = Input.Sens;
        var sl = new Label { Text = "마우스 감도", AutoSize = true, ForeColor = Theme.Text, Location = new Point(P(24), y + P(8)) };
        var track = new TrackBar { Minimum = 1, Maximum = 50, TickFrequency = 5, Value = Math.Max(1, Math.Min(50, (int)Math.Round(sens * 10))), Location = new Point(P(130), y), Width = P(300), BackColor = Theme.Bg };
        var val = new Label { AutoSize = true, ForeColor = Theme.Cyan, Location = new Point(P(440), y + P(8)) };
        Action show = () => val.Text = (track.Value / 10.0f).ToString("0.0") + "배" + (track.Value == 10 ? " (기본)" : "");
        show();
        track.ValueChanged += delegate { show(); try { Input.SetSens(track.Value / 10.0f); } catch { } };
        var inv = new CheckBox { Text = "위아래 반전 (InvertY)", Checked = Input.InvertY, AutoSize = true, ForeColor = Theme.Text, BackColor = Theme.Bg, Location = new Point(P(540), y + P(6)) };
        inv.CheckedChanged += delegate { try { Input.SetInvertY(inv.Checked); } catch { } };
        body.Controls.Add(sl); body.Controls.Add(track); body.Controls.Add(val); body.Controls.Add(inv);
        y += P(48);
    }

    void OpenProfileInspector(object sender, EventArgs e) {
        try { Nvidia.Download(t => { }); Process.Start(new ProcessStartInfo(Nvidia.Exe) { UseShellExecute = true, Verb = "runas" }); }
        catch (Exception ex) { MessageBox.Show(this, "열지 못했습니다: " + ex.Message, "스까런처"); }
    }

    void OpenBindings() {
        string file = Input.ActiveFile;
        try { if (Cnf.IsEnhanced) Input.EnsureControls(); else Input.EnsureBindings(); }
        catch (Exception e) {
            MessageBox.Show(this, "키 배치 파일을 만들지 못했습니다: " + e.Message + "\n\nCNF 폴더에 쓰기 권한이 없는 곳(Program Files 등)이면 다른 폴더에 설치해 주세요.\n" + file, "스까런처");
            return;
        }
        try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true, Verb = "open" }); return; } catch { }
        try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "notepad.exe"), "\"" + file + "\"") { UseShellExecute = false }); return; } catch { }
        try { Process.Start("explorer.exe", "/select,\"" + file + "\""); }
        catch (Exception e) { MessageBox.Show(this, "열지 못했습니다: " + e.Message + "\n" + file, "스까런처"); }
    }

    void SetMouseOn(bool on) {
        if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 바꿔 주세요.", "스까런처"); return; }
        try { Input.SetMouseOn(on); } catch (Exception e) { MessageBox.Show(this, "바꾸지 못했습니다: " + e.Message, "스까런처"); }
        ShowPage("pad");
    }

    // ---- 경로 ----
    void PathsPage() {
        Head("경로");
        Sub("CNF / DelusionFix 폴더");
        Note(Cnf.Ok ? "✔ " + Cnf.Folder : "⚠ 지정되지 않았거나 bin\\larp.exe가 없습니다." + (Cnf.Folder.Length > 0 ? "\n" + Cnf.Folder : ""), Cnf.Ok ? Theme.Mint : Theme.Amber);
        if (Cnf.Ok) {
            string bi = Cnf.BuildInfo;
            if (bi.Length > 0) Note(bi, Theme.Label);
            var caps = Cnf.Caps;
            string modeDesc = caps.IsEnhanced
                ? "감지된 모드: DelusionFix / Enhanced (" + (caps.HasLangKo ? "한글 오버레이 · " : "") + (caps.HasNvProfileHyphen ? "nv-profile · " : "") + "controls.ini · F4 메뉴)"
                : "감지된 모드: 공식 CNF (bindings.ini · nvprofile)";
            Note(modeDesc, Theme.Cyan);
        }
        Note("larp 압축을 푼 폴더입니다 (bin\\larp.exe, options.ini가 있는 폴더). 셰이더 캐시(cache), 세이브(data), 로그(logs)도 이 폴더에 생깁니다.", Theme.Muted);
        Row(new[] {
            Btn("변경", 120, Theme.Cyan, delegate {
                string at = FolderPicker.Pick(this, "CNF / DelusionFix 폴더 (bin\\larp.exe가 있는 폴더)", Cnf.Folder);
                if (at == null) return;
                if (!Cnf.IsCnf(at) && Cnf.IsCnf(Path.GetDirectoryName(at))) at = Path.GetDirectoryName(at);
                if (!Cnf.IsCnf(at)) { MessageBox.Show(this, "그 폴더에는 bin\\larp.exe가 없습니다.\n" + at, "스까런처"); return; }
                Conf.Set("cnf", at); ShowPage("paths");
            }),
            Btn("폴더 열기", 130, Theme.Border, delegate { if (Cnf.Ok) Process.Start("explorer.exe", "\"" + Cnf.Folder + "\""); }),
            Btn(Cnf.Ok ? "CNF 고치기" : "CNF 설치", 150, Cnf.Ok ? Theme.Border : Theme.Pink, delegate { InstallCnf(false); }),
        });
        Note(Cnf.Ok
            ? "게임을 시작할 때는 빠진 런타임·치트 데이터 파일만 보충하며, 기존 larp.exe · SDL3.dll · 설정 파일은 절대 덮어쓰지 않습니다."
            : "폴더가 없으면 'CNF 설치'를 누르세요. 스까런처에 DelusionFix 1.3.4 한글·F4판이 들어 있습니다.", Cnf.Ok ? Theme.Muted : Theme.Amber);

        if (Cnf.Ok && Cnf.HasOldAmdExe) {
            Note("⚠ 구버전 bin\\larp-amd.exe가 남아 있습니다. 신버전에서는 쓰이지 않으므로 정리하는 것을 권장합니다.", Theme.Amber);
            Row(new[] {
                Btn("구버전 larp-amd.exe 정리", 220, Theme.Border, delegate {
                    if (Cnf.Running) { MessageBox.Show(this, "게임을 끈 뒤 정리해 주세요.", "스까런처"); return; }
                    try {
                        string src = Path.Combine(Path.Combine(Cnf.Folder, "bin"), "larp-amd.exe");
                        string dst = src + ".old";
                        if (File.Exists(dst)) File.Delete(dst);
                        File.Move(src, dst);
                        MessageBox.Show(this, "bin\\larp-amd.exe를 larp-amd.exe.old로 치웠습니다.", "스까런처");
                    } catch (Exception e) {
                        MessageBox.Show(this, "정리하지 못했습니다: " + e.Message, "스까런처");
                    }
                    ShowPage("paths");
                }),
            });
        }

        Sub("게임 폴더");
        Note(Cnf.GameOk ? "✔ " + Cnf.GameFolder : "⚠ " + (Cnf.GameFolder.Length > 0 ? Cnf.GameFolder + " 에 " + Cnf.GameExe + "가 없습니다." : "지정되지 않았습니다."), Cnf.GameOk ? Theme.Mint : Theme.Amber);
        Note(Cnf.GameExe + "가 있는 폴더입니다. options.ini(game_dir)와 game-dir.txt에 함께 저장됩니다.", Theme.Muted);
        Row(new[] {
            Btn("변경", 120, Theme.Cyan, delegate {
                if (!Cnf.Ok) { MessageBox.Show(this, "CNF 폴더를 먼저 지정해 주세요.", "스까런처"); return; }
                string at = FolderPicker.Pick(this, Cnf.GameExe + "가 있는 게임 폴더", Cnf.GameFolder);
                if (at == null) return;
                if (!File.Exists(Path.Combine(at, Cnf.GameExe))) { MessageBox.Show(this, "그 폴더에는 " + Cnf.GameExe + "가 없습니다.\n" + at, "스까런처"); return; }
                Cnf.GameFolder = at; ShowPage("paths");
            }),
            Btn("폴더 열기", 130, Theme.Border, delegate { if (Cnf.GameOk) Process.Start("explorer.exe", "\"" + Cnf.GameFolder + "\""); }),
        });

        Sub("세이브·설정 폴더 (data)");
        Note((Cnf.DataCustom ? "직접 지정: " : "기본 (폴더 안): ") + Cnf.Data, Theme.Mint);
        Note("세이브와 게임 설정(settings.ini)이 들어가는 폴더입니다.", Theme.Muted);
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

    Button Btn(string text, int w, Color c, EventHandler click) { var b = Ui.Button(text, w, 40, c, s); if (click != null) b.Click += click; return b; }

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
    static void Main(string[] args) {
        try { SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        // --page <start|graphics|saves|pad|paths>: that tab first.
        Application.Run(new MainForm(args.Length == 2 && args[0] == "--page" ? args[1] : null));
    }
}

}
