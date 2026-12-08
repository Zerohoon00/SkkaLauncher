# Changelog

## 2026-12-08 (v1.7.2 + OptiScaler 10 XeMFG 6X) — Universal MFG Unlocker v1.7.3 통합

### OptiScaler 10 + Universal MFG Unlocker `v1.7.3`
- **2배 락 해제 → 최대 6배 XeMFG + Dynamic MFG**: `dashdogy/OptiScaler` (OptiScaler 10, `bin\d3d12.dll`) + `dashdogy/MFG-Unlocker v1.7.3` (`bin\OptiScaler\plugins\MFGUnlocker.asi`) 통합으로 RTX 20·30·40·50 텐서 코어(CUDA) 가속 멀티 프레임 생성(2X~6X) 지원
- **핵심 충돌 해결**: `bin\d3d12.dll` 프록시 모드로 `LoadAsiPlugins` (`InitializeASI`) 정상 실행 + `larp.exe nv-profile` 무충돌 통과, `[XeFG] XeFGFlipQueue = off` 적용으로 DelusionFix/Menyoo `CreateSwapChainForHwnd (0x80004005)` 실패 해결
- 배포팩 최신화: `SkkaLauncher-1208-DelusionFix-1.7.2-OptiScaler-XeFG_2026.12.08.zip` 및 `OptiScaler-10-XeMFG-6x-Addon_2026.12.08.zip` (기본 3X, `Insert` 메뉴에서 2X~6X 실시간 조절)

---

## 2026-12-08 (v1.7.2 + KBM-Plus) — Larp 1.2.4 키마 5종 + 지도 마우스 + 스까런처 원클릭 통합

### KBM-Plus (`larp-kbm-plus/` Rust 64-bit `xinput1_4.dll`)
- **비행기/헬기 전용 키 (`flight_*`, `flight_mouse`)**: 조종석 탑승 시 Classic PC 항공기 키 자동 전환
- **운전 중 특수키 분리 (`horn`, `radio_wheel`, `headlights`)**: 운전석에서 `G` 경적 / `Q` 라디오·차량 메뉴 / `H` 전조등 분리 (도보 `G` 천천히 걷기 `walk_scale=0.4`)
- **조준 시 별도 감도 (`ads_sensitivity`)**: 도보 중 총기 장착 + 우클릭 조준 시 1:1 마우스 감도 배율 적용
- **맨손 좌클릭 펀치 (`lmb_melee`)**: 도보 중 맨손(`0xA2719263`) 상태에서 좌클릭 시 근접 공격(`X`) 동시 입력
- **퍼즐 스틱 고정 드래그 + 부드러운 `IJKL`**: `Mouse4`(L스틱) / `R`·`Mouse5`(R스틱) 누른 채 마우스 이동 시 멈춰도 스틱 각도 고정, `IJKL` 부드러운 아날로그 가속
- **지도·메뉴 마우스 (`map_mouse=1`)**: 시간 기반 감쇠 + 36% 데드존 부스트 드래그 이동, `RAWMOUSE` 2바이트 패딩 수정으로 마우스 휠 확대/축소 및 인게임 휠 무기 교체 정상 작동, 클릭 `A`/`B`/`X` 및 옆버튼 탭 전환
- **안전 설계**: `ReadProcessMemory` 기반 크래시 방지 메모리 읽기, 실제 엑박 패드 자동 패스스루, `LARP_CONTROLS=pad` / `LARP_KBM_PLUS=1` 시에만 활성화

### 스까런처 통합 (`launcher/CnfLauncher.cs`)
- **[패드·최적화] → 마우스·키보드** 탭에 **`KBM-Plus 1번 (5종+지도)`** / **`순정 2번 (Classic+3배)`** 원클릭 버튼 추가
- 모드 전환 시 `bin\xinput1_4.dll` 및 `controls.ini` 자동 설치·해제 + `controls.ini 열기` / `기본값으로 복원` 버튼 추가
- AllInOne 및 OptiScaler-XeFG 1.7.2 배포팩의 `SkkaLauncher.exe`를 통합판으로 교체

---

## 2026-12-08 (v1.7.2) — DelusionFix v1.7.2 (8GB 카드 필수 핫픽스)

### DelusionFix `v1.7.1` → `v1.7.2`
- **8GB 카드 `"Memory running low"` & 프레임 저하 수정**: `v1.7.0`~`1.7.1`에서 VRAM 90% 초과 시 텍스처를 강제 퇴출하던 메모리 워치 기준을 **실제 예산 초과(>100%)**로 수정하고, 경고도 3분 연속 초과(또는 커밋 92% 초과) 시에만 표시하도록 개선
- `v1.7.1`과 셰이더 캐시 100% 호환 (`v1.7.0` 이하에서는 첫 실행 시 1회 재컴파일)

---

## 2026-12-08 (v1.7.1) — DelusionFix v1.7.1 + OptiScaler.asi 충돌 해결 + 배포팩 최신화

### DelusionFix `v1.6.0` → `v1.7.1`
- **CPU 병목 완화**: 락-프리 메모리 범위 검사(`Thanos-Larp 5.5.1`), 업로드 복사 병합(`GIMZZY 4.0.4`), `codegen-units=1` 릴리즈 최적화
- **8GB VRAM 강화**: 메모리 워치, 계층형 상주 우선순위(오래된 텍스처 우선 퇴출), ReBAR 미지원 폴백, 추가 8GB 튜닝 스위치
- **동적 날씨 자체 수정**: `larp-weather-fix` 기본 탑재 (미션 후 날씨 고정 해결)
- **안정성 & AMD 핫픽스 (`v1.7.1`)**: GPU readback 레이스(`#1774`), D3D12 가드, 종료 시 패드 진동 정지, AMD 로딩 직후 `0x887A0006` 크래시 수정 (16비트 wave sum 셰이더 번역)
- **RTX 40·50**: `Skodar` 자동 선택 및 Streamline 백엔드 DLSS 업스케일링 복구

### OptiScaler `v0.9.5` 구조 개선 (`bin\winmm.dll` → `bin\mods\OptiScaler.asi`)
- `bin\winmm.dll` 배치 시 `SkkaLauncher 12.08.01`의 `larp.exe nv-profile` 호출과 충돌(스택 오버플로우)하는 문제 발견 및 해결
- `bin\mods\OptiScaler.asi` + `OptiDllPath=..` 방식으로 전환하여 `nv-profile` 정상 통과 및 게임 본 실행 시에만 깔끔하게 로드되도록 수정

---

## 2026-12-08 (12.08.01) — SkkaLauncher 2026.12.08.01 (셰이더 힙·패드 버그 수정 + 21:9 UI) + XeFG 올인원 팩

### SkkaLauncher (`2026.12.08.01`)
- **치명적 버그 수정 (엔비디아 셰이더 힙 스킵)**: `larp.exe nv-profile`을 직접 실행해 실제 드라이버 셰이더 힙(MiB)을 읽고, 512MB 기본값이면 실행 전 경고 후 `nv-profile --mb 1024|2048` 자동 적용 (`경로` 탭에 실시간 상태·`1GB`/`2GB`/`원래대로 512MB` 버튼 추가)
- **엑스박스 패드 먹통 버그 수정**: `bin\xinput1_4.dll` 비활성화 시 UTF-16 문자열 감지 추가로 패드 입력 가로채기 해결
- **`21:9 와이드 (3440x1440)` 공식 지원**: `게임 시작` 탭 `화면 크기`에 추가 및 21:9 모니터 자동 추천 (`LARP_RESOLUTION=3440x1440`)
- **편의성 개선**: 최근 빌드 4개 `빌드 바로 바꾸기`, `안 쓰는 빌드 지우기`(휴지통 안전 삭제), `경로` 탭 캐시 용량 계산 프리징 수정, 듀얼센스 트리거·버튼 표시는 게임 안 F10 설정 존중

### OptiScaler XeFG 프리셋 (`presets/OptiScaler.ini`)
- **DLSS 프리셋 `K`** (`RenderPresetOverride=true`, `RenderPresetForAll=11`) 및 **Depth-Aware RCAS (`0.5`)** 기본 활성화로 흐림 현상 개선
- 기존 스까런처 사용자 대상 빌드 폴더 변경 필수 안내 추가

---

## 2026-12-07 — SkkaLauncher 2026.12.07.05 + DelusionFix v1.6.0 + OptiScaler XeFG
- 공식 신버전 스까런처 소스 **`2026.12.07.05`** (통합 실행기 + Menyoo DX12 3.1.0 한글화 + 자동 날씨) 반영
- DelusionFix `v1.3.4` → `v1.6.0` 업그레이드 및 OptiScaler `v0.9.5` XeFG 프리셋 추가

## 2026-12-06 — Initial Commit (DelusionFix 1.3.4 한글·F4 업그레이드판)
- DelusionFix 1.3.4 Rust 소스(`larp-src/`)에 한국어 F9/F10 및 F4 메뉴 포팅 및 `.github` Discord 릴리즈 알림 추가
