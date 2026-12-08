# SkkaLauncher (2026.12.08.01 + DelusionFix v1.7.2 + OptiScaler XeFG)

GTA VI(Xbox Series 파일)를 최신 **스까런처 (`2026.12.08.01`)**, **DelusionFix `v1.7.2`**, **OptiScaler `v0.9.5` (Intel XeFG · `.asi` 모드)** 조합으로 세팅·실행하기 위한 소스 및 설정 프리셋 저장소입니다.

## 주요 업데이트 요약 (2026-12-08)

### 1. DelusionFix `v1.7.2` (8GB 필수 핫픽스 + v1.7.0/1.7.1 통합)
- **8GB 카드 VRAM/프레임 저하 핫픽스 (`v1.7.2`)**: `v1.7.0`~`1.7.1` 메모리 워치가 VRAM 90%만 넘어도 텍스처를 강제 퇴출해 프레임이 떨어지고 10분마다 `"Memory running low"` 경고가 뜨던 버그 수정 (이제 실제 예산 초과 시에만 정리, 3분 연속 초과 시에만 알림)
- **CPU 병목 완화**: 락-프리 메모리 범위 검사 (`Thanos-Larp 5.5.1`), 업로드 복사 병합 (`GIMZZY 4.0.4`), 릴리즈 `codegen-units=1` 최적화
- **8GB VRAM 보강**: 계층형 우선순위(오래된 텍스처 우선 퇴출), ReBAR 미지원 PC 폴백, 8GB 전용 튜닝 스위치
- **자체 동적 날씨 버그 수정 (`larp-weather-fix`)**: 미션 후 날씨 고정 문제 기본 해결 (`LARP_WEATHER_FIX=1`)
- **안정성 & `v1.7.1` AMD 핫픽스**: GPU readback 레이스(`#1774`), D3D12 가드, 종료 시 패드 진동 정지, **AMD 로딩 직후 `0x887A0006` 멈춤 크래시 수정**
- **RTX 40·50**: `Skodar` 자동 선택 + Streamline 백엔드 DLSS 업스케일링 복구

### 2. 스까런처 `2026.12.08.01`
- **엔비디아 셰이더 힙 스킵 버그 수정**: `larp.exe nv-profile` 실시간 조회·자동 적용 + **`경로` 탭에 `1GB` / `2GB` / `원래대로(512MB)` 실시간 상태** 추가
- **엑스박스 패드 먹통 버그 수정**: `bin\xinput1_4.dll` UTF-16 감지로 패드 가로채기 해결
- **`21:9 와이드 (3440x1440)` 공식 UI 추가** (`게임 시작` 탭 자동 추천) + 최근 빌드 4개 원클릭 전환 + 안 쓰는 빌드 휴지통 정리 + `경로` 탭 프리징 수정
- **F4 치트**: Menyoo DX12 3.1.0 한글화판 (`bin\dxgi.dll`) + 자동 날씨 + 필수 DLL 자동 다운로드

### 3. OptiScaler `v0.9.5` + Intel XeFG (`bin\mods\OptiScaler.asi` 전환)
- 기존 `bin\winmm.dll` 방식에서 `larp.exe nv-profile` 호출 시 발생하던 스택 오버플로우 충돌을 해결하기 위해, **`bin\mods\OptiScaler.asi` + `OptiDllPath=..`** 공식 ASI 모드로 전환
- `larp.exe`가 실제 게임 실행(`run --execute`) 시에만 OptiScaler를 로드하므로 **`nv-profile` 정상 통과 + F4 Menyoo(`bin\dxgi.dll`) 무충돌**
- `presets/OptiScaler.ini`에 RTX 20·30 권장 프리셋 포함 (`Dx12Upscaler=dlss`, **DLSS Preset K**, **Depth-Aware RCAS 0.5**, `FGInput=upscaler`, `FGOutput=xefg`, `HUDFix=true`, `Dxgi=false`)

---

## 저장소 구조

```text
SkkaLauncher/
├── launcher/              # 스까런처 C# WinForms 소스 (2026.12.08.01)
├── menyoo-source/         # F4 치트 Menyoo DX12 3.1.0 한글화 Rust 소스
├── presets/               # DelusionFix 1.7.2 + OptiScaler XeFG 권장 설정 프리셋
│   ├── OptiScaler.ini     # bin\mods\OptiScaler.asi용 (OptiDllPath=.., Preset K, RCAS 0.5, XeFG 2x)
│   └── options.ini.example# DelusionFix 8GB 기본 옵션 템플릿
├── larp-src/              # (레거시 아카이브) DelusionFix 1.3.4 한글·F4 패치 Rust 소스
├── .github/workflows/     # DelusionFix 신규 릴리즈 Discord 자동 알림 워크플로우
├── CHANGELOG.md           # 버전별 상세 변경 이력
├── 사용설명서.txt          # 설치·세팅·단축키·문제 해결 가이드
└── LICENSE                # GPL-3.0 라이선스
```

자세한 사용법과 문제 해결은 [사용설명서.txt](./사용설명서.txt)와 [CHANGELOG.md](./CHANGELOG.md), 최신 올인원 팩은 [Releases](https://github.com/Zerohoon00/SkkaLauncher/releases)를 참고하세요.
