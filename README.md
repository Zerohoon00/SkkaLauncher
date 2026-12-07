# SkkaLauncher (DelusionFix 1.3.4 한글·F4 업그레이드판)

기존 스까런처를 기반으로 최신 **DelusionFix 1.3.4** 환경에 맞춰 기능을 확장하고, 기존 파일 덮어쓰기 문제를 수정한 호환 업그레이드판 소스 저장소입니다.

## 주요 변경 및 반영 사항

1. **내장 엔진 업그레이드 (DelusionFix 1.3.4 한글·F4판)**
   - 최신 DelusionFix 1.3.4 기반으로 업그레이드하고, 기존 스까런처의 한국어 지원과 F4 메뉴 기능을 포팅
   - 게임 내 `F9` 성능 패널 / `F10` 설정 메뉴 한국어 표시 (맑은 고딕)
   - 게임 내 `F4` 스까런처 메뉴 지원 (치트, 실시간 비네팅 끄기, 키 배치, 종료)
   - 비네팅 끄기를 실시간 훅(`LARP_VIGNETTE`) 방식으로 동작시켜 기존 셰이더 파이프라인 캐시 재생성 방지

2. **기존 파일 덮어쓰기 영구 차단**
   - 실행 시 누락된 파일만 보충하며 기존 `larp.exe`, `SDL3.dll`, `cache`(셰이더 캐시), `data`(세이브/설정)를 덮어쓰지 않음
   - 향후 새 릴리즈(신버전 `larp`, DelusionFix 1.3.5+ 등) 및 순정 CNF 폴더와 번갈아 사용 가능
   - `[CNF 고치기]`를 **누락 파일 복구**와 **내장 DelusionFix 초기화(`.bak` 백업)**로 분리

3. **DelusionFix / 순정 CNF 자동 감지 및 확장 옵션**
   - 셰이더 워밍업(`warm`): 전체(`all`) / 사용분만(`used`) / 끔(`off`)
   - 프레임 목표 확장: 30 / 40 / 60 / 120 fps / 무제한(`uncapped`)
   - 21:9 울트라와이드 해상도(`3440x1440`) 지원
   - 마우스·키보드 `controls.ini` (1:1 네이티브 카메라, 운전 중 카메라 자동 중앙, 키보드 운전 모드) 지원
   - DualSense 어댑티브 트리거 · 햅틱 진동 · 게임 내 버튼 아이콘(PS/Xbox/키보드) 설정
   - 엔비디아 셰이더 힙 프로필 원클릭 적용 (`1024 MB` / `2048 MB`)
   - 사용자 지정 튜닝 환경변수(`LARP_PIPELINE_WAIT_MS` 등) 실행 시 유지

## 폴더 구조

```text
SkkaLauncher/
├── launcher/          # 스까런처 C# WinForms 소스 및 빌드 스크립트 (CnfLauncher.cs, Ko.cs, build.ps1, dualsense/, assets/)
├── larp-src/          # DelusionFix 1.3.4 한글·F4 패치 적용 Rust 소스
├── 사용설명서.txt      # 상세 설치·설정·FAQ 안내서
└── LICENSE            # 라이선스
```

## 빌드 참고

1. `larp-src/`에서 Rust(`cargo build --release`)로 `larp.exe`를 빌드합니다.
2. 빌드된 `larp.exe`, `SDL3.dll`, `cnf-runtime.zip`을 `launcher/assets/`에 배치합니다.
3. `launcher/build.ps1`을 실행하면 `SkkaLauncher.exe` 단일 실행 파일이 생성됩니다.

자세한 사용법과 FAQ는 [사용설명서.txt](./사용설명서.txt)를 참고하세요.
