# SkkaLauncher (2026.12.08.01 + KBM-Plus + DelusionFix v1.7.2 + OptiScaler 10 XeMFG 6X)

GTA VI(Xbox Series 파일)를 최신 **스까런처 (`2026.12.08.01` + KBM-Plus 통합판)**, **DelusionFix `v1.7.2`**, **OptiScaler 10 + Universal MFG Unlocker `v1.7.3` (Intel XeMFG 2X~6X + Dynamic MFG · RTX 텐서 코어 CUDA 가속)** 조합으로 세팅·실행하기 위한 소스 및 설정 프리셋 저장소입니다.

## 주요 업데이트 요약 (2026-12-08)

### 1. 키보드·마우스 확장 통합 (`KBM-Plus 1번` / `순정 2번` 원클릭 지원)
스까런처 **[패드·최적화] → 마우스·키보드** 탭에 두 가지 Larp 1.2.4 스타일 키마 모드를 기본 통합했습니다 (`larp-kbm-plus/` Rust 네이티브 64비트 `xinput1_4.dll` 내장, 기존 `스까 상황별 키` / `빌드 기능` / `끄기(패드만)` 모두 유지).

| 모드 | 특징 및 장점 | 참고 사항 |
|---|---|---|
| **KBM-Plus 1번 (5종+지도)** | Larp 1.2.4 추가 키마 **5종 풀기능** (비행기/헬기 전용 키 + `flight_mouse`, 운전 중 `G` 경적·`Q` 라디오·`H` 전조등 분리, 조준 감도 `ads_sensitivity=0.65`, 맨손 좌클릭 펀치 `lmb_melee=1`, 퍼즐 `R`/`Mouse5` 스틱 고정 드래그 + 부드러운 `IJKL`) + **지도 마우스 드래그/휠 줌/클릭** + `controls.ini` 0.5초 실시간 반영 + 실제 엑박 패드 자동 패스스루 | `LARP_CONTROLS=pad` + `LARP_PROMPTS=xbox` 자동 적용 (지도는 중앙 조준점 기준 이동, `F6` 마우스 풀기, `[` `]` 감도) |
| **순정 2번 (Classic+3배)** | 별도 DLL 없이 DelusionFix 공식 키마 + Larp 1.2.4 Classic PC 배치 + 공식 지도 마우스(`MenuMouse=1`) + **정확한 PC 키캡(`F`, `LMB`, `RMB`, `Space`)** + `F10 → Controls` 실시간 키 변경 + **평소 1:1 감도는 유지하면서 퍼즐 `Alt`+마우스 R스틱 감도만 3배** (`sensitivity=3.0`, `aim_sensitivity=0.0005`) | 1번의 추가 기능 5종 미포함 |

- **스까런처 없이 순정 `.cmd`로 1번 방식 쓰기**: `bin\xinput1_4.dll` + `controls.ini` 복사 후 `series-s.cmd`(또는 `series-x.cmd`)에 `set LARP_CONTROLS=pad` (아이콘 정리 시 `set LARP_PROMPTS=xbox`) 추가 후 실행

### 2. DelusionFix `v1.7.2` (8GB 필수 핫픽스 + v1.7.0/1.7.1 통합)
- **8GB 카드 VRAM/프레임 저하 핫픽스 (`v1.7.2`)**: `v1.7.0`~`1.7.1` 메모리 워치가 VRAM 90%만 넘어도 텍스처를 강제 퇴출해 프레임이 떨어지고 10분마다 `"Memory running low"` 경고가 뜨던 버그 수정 (이제 실제 예산 초과 시에만 정리, 3분 연속 초과 시에만 알림)
- **CPU 병목 완화**: 락-프리 메모리 범위 검사 (`Thanos-Larp 5.5.1`), 업로드 복사 병합 (`GIMZZY 4.0.4`), 릴리즈 `codegen-units=1` 최적화
- **8GB VRAM 보강**: 계층형 우선순위(오래된 텍스처 우선 퇴출), ReBAR 미지원 PC 폴백, 8GB 전용 튜닝 스위치
- **자체 동적 날씨 버그 수정 (`larp-weather-fix`)**: 미션 후 날씨 고정 문제 기본 해결 (`LARP_WEATHER_FIX=1`)
- **안정성 & `v1.7.1` AMD 핫픽스**: GPU readback 레이스(`#1774`), D3D12 가드, 종료 시 패드 진동 정지, **AMD 로딩 직후 `0x887A0006` 멈춤 크래시 수정**
- **RTX 40·50**: `Skodar` 자동 선택 + Streamline 백엔드 DLSS 업스케일링 복구

### 3. 스까런처 `2026.12.08.01` (+ KBM-Plus 통합)
- **엔비디아 셰이더 힙 스킵 버그 수정**: `larp.exe nv-profile` 실시간 조회·자동 적용 + **`경로` 탭에 `1GB` / `2GB` / `원래대로(512MB)` 실시간 상태** 추가
- **엑스박스 패드 먹통 버그 수정**: `bin\xinput1_4.dll` UTF-16 감지로 패드 가로채기 해결
- **`21:9 와이드 (3440x1440)` 공식 UI 추가** (`게임 시작` 탭 자동 추천) + 최근 빌드 4개 원클릭 전환 + 안 쓰는 빌드 휴지통 정리 + `경로` 탭 프리징 수정
- **F4 치트**: Menyoo DX12 3.1.0 한글화판 (`bin\dxgi.dll`) + 자동 날씨 + 필수 DLL 자동 다운로드

### 4. OptiScaler 10 + Universal MFG Unlocker `v1.7.3` (`bin\d3d12.dll` + XeMFG 최대 6배)
- 기존 `v0.9.5` (`bin\mods\OptiScaler.asi`)의 2배 락(`Max supported interpolations: 1`)을 해제하기 위해 **OptiScaler 10 (`bin\d3d12.dll`)** + **`bin\OptiScaler\plugins\MFGUnlocker.asi`** (`dashdogy/MFG-Unlocker v1.7.3`) 구조로 업그레이드
- **RTX 20 / 30 / 40 / 50 텐서 코어(CUDA) 가속** 및 AMD 글카에서 **인텔 XeMFG 2X ~ 6X + Dynamic MFG** 해금 (`larp.exe nv-profile` 정상 통과 + F4 Menyoo `bin\dxgi.dll` 무충돌 검증 완료)
- `presets/OptiScaler.ini`에 검증된 기본 프리셋 포함 (`Dx12Upscaler=dlss`, **DLSS Preset K**, `FGInput=Upscaler`, `FGOutput=XeFG`, `InterpolationCount=2` [3X 기본, `Insert` 메뉴에서 2X~6X 실시간 조절], **`XeFGFlipQueue=off`** [스왑체인 `0x80004005` 충돌 방지 필수], `LoadAsiPlugins=true`, `HUDFix=true`, `Dxgi=false`)

---

## 저장소 구조

```text
SkkaLauncher/
├── launcher/              # 스까런처 C# WinForms 소스 (2026.12.08.01 + KBM-Plus 5모드 통합)
├── larp-kbm-plus/         # Rust 64-bit xinput1_4.dll 소스 (비행/운전특수키/ADS감도/맨손펀치/퍼즐드래그/지도마우스)
├── menyoo-source/         # F4 치트 Menyoo DX12 3.1.0 한글화 Rust 소스
├── presets/               # DelusionFix 1.7.2 + OptiScaler XeFG 권장 설정 프리셋
│   ├── OptiScaler.ini     # bin\d3d12.dll용 (OptiScaler 10 + MFGUnlocker, Preset K, XeMFG 3X~6X, XeFGFlipQueue=off)
│   └── options.ini.example# DelusionFix 8GB 기본 옵션 템플릿
├── larp-src/              # (레거시 아카이브) DelusionFix 1.3.4 한글·F4 패치 Rust 소스
├── .github/workflows/     # DelusionFix 신규 릴리즈 Discord 자동 알림 워크플로우
├── CHANGELOG.md           # 버전별 상세 변경 이력
├── 사용설명서.txt          # 설치·세팅·단축키·문제 해결 가이드
└── LICENSE                # GPL-3.0 라이선스
```

자세한 사용법과 문제 해결은 [사용설명서.txt](./사용설명서.txt)와 [CHANGELOG.md](./CHANGELOG.md), 최신 올인원 팩 및 단독 런처/키마 패치는 [Releases](https://github.com/Zerohoon00/SkkaLauncher/releases)를 참고하세요.
