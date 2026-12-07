# Changelog

## 2026-12-07 — SkkaLauncher 2026.12.07.05 + DelusionFix v1.6.0 + OptiScaler XeFG

### SkkaLauncher (`launcher/` & `menyoo-source/`)
- 공식 신버전 스까런처 소스 **`2026.12.07.05`** (CNF 기반 빌드 통합 실행기)로 갱신
- **Menyoo DX12 3.1.0 한글화판 (`menyoo-source/`)** 추가 (`bin\dxgi.dll` 기반 F4 트레이너)
- **자동 날씨** 기능 추가 (`날씨·치트` 탭 — 빈도, 비 오는 정도, 희귀 날씨 조절)
- `DLSS 레이 리컨스트럭션(dlss-rr)` + 프리셋(`D/E/F`), `MVFG`, 화면 모드(창/전체화면), `셰이더 캐시 초기화`, 필수 런타임/업스케일러 자동 다운로드 지원

### DelusionFix `v1.3.4` → `v1.6.0` 업그레이드 내역 정리
- **v1.4.0**: 5초 주기 `host::sweep` 스톨 제거, 장시간 메모리 누수/디스크립터 정리, 검은 네모 수정, DLSS/FSR 시 중복 게임 TAA 자동 비활성화
- **v1.5.0**: 네모 그림자 셰이더 수정, 오디오 크래클링 완화, 창 재생성 화이트스크린 복구
- **v1.5.1**: Ultimate Edition / Vice City Pack 애드온 인식 복구, 마우스 1:1 직결(`native_aim`) 기본화
- **v1.5.2**: 대규모 런타임·셰이더 개편 (NVIDIA 파이프라인 캐싱 순서 수정, 장시간 프레임 저하 수정 — 클린 셰이더 캐시 권장)
- **v1.6.0**: 8GB VRAM 밉 텍스처 제한·압박 시 힙 트리밍·업로드 취소, AVX2 BCPack 디코딩, `larp precompile`, 얕은 물/소프트 섀도우/모션 블러 0 버그 수정, XMA 분할 프레임 복구, 인트로 스킵 후 후속 영상 재생, Skodar(RTX 40/50) 통합

### OptiScaler `v0.9.5` + Intel XeFG 프리셋 (`presets/`)
- `presets/OptiScaler.ini` 추가:
  - `Dx12Upscaler=dlss` (RTX 네이티브 DLSS 유지)
  - `Enabled=true`, `FGInput=upscaler`, `FGOutput=xefg`, `InterpolationCount=1` (2x)
  - `HUDFix=true`, `OverlayMenu=true`, `Dxgi=false`, `LogToFile=true`
- `bin\winmm.dll` 배치 방식으로 Menyoo (`bin\dxgi.dll`)와 충돌 방지
- `presets/options.ini.example` 추가 (DelusionFix 1.6.0 8GB 기본 템플릿)

---

## 2026-12-06 — Initial Commit (DelusionFix 1.3.4 한글·F4 업그레이드판)
- DelusionFix 1.3.4 Rust 소스(`larp-src/`)에 한국어 F9/F10 및 F4 메뉴 포팅
- 구버전 스까런처의 `larp.exe` 강제 덮어쓰기 차단 및 DelusionFix 확장 옵션 UI 추가
- `.github/workflows/watch-delusionfix.yml` 시간당 DelusionFix 신규 릴리즈 Discord 알림 추가
