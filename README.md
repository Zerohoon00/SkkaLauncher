# SkkaLauncher (2026.12.08.01 + DelusionFix v1.6.0 + OptiScaler XeFG)

GTA VI(Xbox Series 파일)를 최신 **신버전 스까런처 (`2026.12.08.01`)**, **DelusionFix `v1.6.0`**, **OptiScaler `v0.9.5` (Intel XeFG)** 조합으로 세팅·실행하기 위한 소스 및 설정 프리셋 저장소입니다.

## 주요 업데이트 요약 (2026-12-08)

### 1. 신버전 스까런처 (`2026.12.08.01` — CNF 기반 빌드 통합 실행기)
- **통합 실행기 구조로 전환**: `larp.exe`를 내장·덮어쓰지 않고, 원하는 빌드 폴더/ZIP(DelusionFix, dilih, 순정 CNF 등)을 드래그앤드롭 또는 폴더 선택으로 자유롭게 교체 실행
- **F4 치트 개편**: `larp.exe` 패치 없이 어떤 빌드에서도 동작하는 **Menyoo DX12 3.1.0 한글화판** (`bin\dxgi.dll`) 탑재
- **자동 날씨 추가**: 고정된 게임 날씨를 15종 기본 날씨(+희귀 날씨)로 자연스럽게 순환 (스토리 미션 날씨 존중)
- **셰이더 힙 스킵 버그 & 엑스박스 패드 버그 수정 (`12.08.01`)**: `larp.exe nv-profile` 실시간 조회·자동 적용(`1GB/2GB`), 스까 입력 DLL UTF-16 감지 수정, `경로` 탭 프리징 수정, `21:9 와이드 (3440x1440)` 공식 UI, 최근 빌드 4개 원클릭 전환, 안 쓰는 빌드 정리 추가
- **그래픽·편의 옵션 확장**: DLSS 레이 리컨스트럭션(`dlss-rr`) + 프리셋(D/E/F), MVFG(2x~4x), 화면 모드(창/테두리 없는 전체화면), 셰이더 캐시 초기화, 필수 런타임·업스케일러(D3D12 Agility SDK 1.620.2, SDL3, DLSS/DLSS-RR, Streamline, FSR) 자동 다운로드

### 2. DelusionFix `v1.3.4` → `v1.6.0` 대격변
- **v1.4.0**: 5초 주기 `host::sweep` 스터터 제거, 장시간 메모리 누수 수정, 검은 네모 버그 수정, DLSS/FSR 시 중복 게임 TAA 자동 우회
- **v1.5.0 / v1.5.1**: 네모 그림자 셰이더 수정, 오디오 지직거림·화이트스크린 복구, 얼티밋/바이스시티 애드온 인식 복구, 마우스 직결(`native_aim`) 기본화
- **v1.5.2**: 대규모 런타임·셰이더 캐시 개편 (NVIDIA 파이프라인 캐싱 순서 수정, 장시간 프레임 급락 해결 — **클린 셰이더 재빌드 권장**)
- **v1.6.0**: 8GB VRAM 밉 텍스처 제한·압박 시 여분 힙 정리·업로드 취소, AVX2 BCPack 텍스처 디코딩, 오프라인 `larp precompile`, 얕은 물/소프트 섀도우/모션 블러 0 버그 수정, XMA 오디오 분할 프레임 수정, 인트로 스킵 후 컷신 재생 유지, *(RTX 40/50용)* Skodar DLSS-FG 경로 통합

### 3. OptiScaler `v0.9.5` + Intel XeFG (RTX 30 시리즈 운전 잔상 개선)
- RTX 3070 등 30 시리즈에서는 정식 DLSS-G를 쓸 수 없어 내장 FSR FG/MVFG 대신 **OptiScaler로 업스케일러 입력(`FGInput=upscaler`)을 받아 Intel XeFG (`FGOutput=xefg`, 2x)**로 출력하는 구성
- `OptiScaler.dll`을 **`bin\winmm.dll`**로 배치해 스까런처 Menyoo(`bin\dxgi.dll`)와 충돌 없이 공존 (`larp.exe`가 D3D12/DLSS 초기화 직전 `winmm.dll` 자동 로드)
- 내장 프레임 생성(`settings.ini`의 `frame_generation = off`)은 끄고 `upscaler = dlss` + `reflex = boost` 유지
- `presets/OptiScaler.ini`에 RTX 30 시리즈 권장 설정(`Dx12Upscaler=dlss`, `FGInput=upscaler`, `FGOutput=xefg`, `InterpolationCount=1`, `HUDFix=true`, `Dxgi=false`) 포함

---

## 저장소 구조

```text
SkkaLauncher/
├── launcher/              # 신버전 스까런처 C# WinForms 소스 (2026.12.08.01)
├── menyoo-source/         # F4 치트 Menyoo DX12 3.1.0 한글화 Rust 소스
├── presets/               # DelusionFix 1.6.0 + OptiScaler XeFG 권장 설정 프리셋
│   ├── OptiScaler.ini     # RTX 30 시리즈 DLSS + XeFG(2x) + HUDFix 프리셋
│   └── options.ini.example# DelusionFix 1.6.0 8GB 기본 옵션 템플릿
├── larp-src/              # (레거시 아카이브) DelusionFix 1.3.4 한글·F4 패치 Rust 소스
├── .github/workflows/     # DelusionFix 신규 릴리즈 Discord 자동 알림 워크플로우
├── CHANGELOG.md           # 버전별 상세 변경 이력
├── 사용설명서.txt          # 설치·세팅·단축키·FAQ 가이드
└── LICENSE                # GPL-3.0 라이선스
```

---

## 빠른 세팅 (RTX 3070 8GB 기준)

1. **DelusionFix `v1.6.0` (`DelusionFix8GB.zip`)**을 새 폴더에 압축 해제 (1.3.4 이전 버전에서 업그레이드 시 기존 `data\`만 복사하고 `cache\`는 새로 빌드)
2. **신버전 스까런처 (`SkkaLauncher.exe`)** 실행 → DelusionFix 1.6.0 폴더와 게임 폴더(`game_scarlett_master.exe`) 지정
3. **필수 런타임 확인**: `D3D12Core.dll` (Agility SDK 1.620.2), `SDL3.dll`, `dlss` (`nvngx_dlss.dll`, `nvngx_dlssd.dll`), `fsr` (스까런처 `경로` 탭에서 자동 다운로드 가능)
4. **엔비디아 셰이더 힙**: 8GB 카드 `1024 MiB` (`0x40000000`) 적용
5. **(선택) OptiScaler XeFG 적용**:
   - OptiScaler `v0.9.5`의 `OptiScaler.dll` → `bin\winmm.dll`로 복사
   - `libxess_fg.dll`, `libxell.dll`, `libxess.dll`, `fakenvapi.dll`, `fakenvapi.ini`를 `bin\`에 복사
   - `presets/OptiScaler.ini`를 `bin\OptiScaler.ini`로 복사
   - `data\7952987A\settings.ini`에서 `upscaler = dlss`, **`frame_generation = off`**, `reflex = boost` 확인
   - 게임 안에서 `Insert`로 OptiScaler 메뉴, `End`로 XeFG 즉시 켜기/끄기

자세한 사용법과 문제 해결은 [사용설명서.txt](./사용설명서.txt)와 [CHANGELOG.md](./CHANGELOG.md)를 참고하세요.
