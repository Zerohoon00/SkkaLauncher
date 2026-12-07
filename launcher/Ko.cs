// 스까런처: larp(cnf) settings.ini 항목의 한글 이름과 설명, 값의 한글 표시.
using System.Collections.Generic;

namespace MixFoxCnf {

static class Ko {
    /// 키 → { 이름, 설명 }. 없는 키(새 버전에서 생긴 항목)는 파일의 영어 설명을 그대로 보여 줍니다.
    public static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]> {
        // [picture] 효과가 확인된 설정
        { "resolution", new[] { "해상도", "게임이 그리는 출력 크기 (16:9). 게임 시작 탭의 '화면 크기'·F10 메뉴와 같은 값이고, 다음 실행부터 적용됩니다." } },
        { "frame_rate", new[] { "프레임 상한", "게임이 목표로 하는 초당 프레임. (게임 시작 탭의 '프레임 목표'가 우선합니다)" } },
        { "upscaler", new[] { "업스케일러", "화면을 키우는 방식: 엔비디아 DLSS 또는 AMD FSR. 끔이면 게임 자체 방식(출력의 2/3로 렌더링)." } },
        { "upscaler_mode", new[] { "업스케일 모드", "DLSS·FSR 렌더링 크기: 품질 0.667, 균형 0.58, 성능 0.5, 울트라 성능 0.333배." } },
        { "upscaler_sharpening", new[] { "업스케일 선명도", "업스케일된 화면의 선명하게 하기 강도 (FSR은 FSR 자체, DLSS는 NIS)." } },
        { "frame_generation", new[] { "프레임 생성", "게임 프레임 사이에 그림을 끼워 넣음 (2배~4배, FSR은 2배까지). DLSS나 FSR 업스케일이 필요." } },
        { "frame_generator", new[] { "프레임 생성 방식", "끼워 넣는 프레임을 만드는 쪽: 엔비디아 DLSS 또는 AMD FSR." } },
        { "reflex", new[] { "엔비디아 Reflex", "입력 지연 줄이기. 부스트는 그래픽카드 클럭도 최대로 유지. 엔비디아 전용." } },
        { "texture_detail", new[] { "텍스처 디테일", "텍스처를 1~2단계 낮춤. 한 단계마다 가까운 텍스처의 비디오 메모리를 약 3/4 절약. 비디오 메모리가 부족할 때." } },
        { "scaling_mode", new[] { "렌더링 배율 (게임 자체)", "게임 자체 렌더링 크기(출력 대비). DLSS·FSR을 쓰면 그쪽 크기가 대신 쓰입니다." } },
        { "taa", new[] { "TAA 안티에일리어싱", "게임의 TAA. 0이면 끔, 1이 게임 기본값." } },
        { "motion_blur", new[] { "모션 블러", "게임의 모션 블러." } },
        { "motion_blur_limit", new[] { "모션 블러 최대 길이", "블러가 늘어나는 최대 길이 (게임 기본 16)." } },
        { "motion_blur_scale", new[] { "모션 블러 강도", "블러 길이에 곱하는 배율 (게임 기본 1)." } },
        { "gamma", new[] { "감마 (밝기)", "화면 감마. 게임 기본 15 (감마 2.4)." } },
        { "sync_interval", new[] { "수직 동기 간격", "프레임당 모니터 갱신 횟수. 프레임 상한이 0일 때만 프레임을 정합니다." } },
        // [untested] 효과가 아직 확인되지 않은 설정
        { "desired_fps", new[] { "희망 프레임", "게임이 프레임 상한과 따로 들고 있는 값. 읽는 곳을 못 찾음." } },
        { "directional_shadow_quality", new[] { "태양 그림자 품질", "햇빛 그림자의 품질." } },
        { "global_illumination_quality", new[] { "전역 조명(GI) 품질", "간접광(빛 반사) 품질." } },
        { "graphics_quality_preset", new[] { "그래픽 프리셋 번호", "게임의 그래픽 프리셋 번호. 읽는 곳을 못 찾음." } },
        { "lighting_quality", new[] { "조명 품질", "조명 품질." } },
        { "local_shadow_quality", new[] { "주변 광원 그림자 품질", "가로등·차 라이트 같은 주변 광원의 그림자 품질." } },
        { "mirror_quality", new[] { "거울 반사 품질", "거울 반사 품질." } },
        { "particle_quality", new[] { "파티클 품질", "연기·불꽃·먼지 같은 입자 효과 품질." } },
        { "reflection_quality", new[] { "반사 품질", "반사 품질." } },
        { "subsurface_scatter_quality", new[] { "피부 투과광 품질", "피부 등 빛이 살짝 스며드는 표현(SSS) 품질." } },
        { "tessellation", new[] { "테셀레이션", "표면을 잘게 나눠 입체감을 주는 정도." } },
        { "texture_quality", new[] { "텍스처 품질", "텍스처 품질. 읽는 곳을 못 찾음." } },
        { "volumetrics_quality", new[] { "볼류메트릭 품질", "안개·빛줄기 같은 공간 효과 품질." } },
        { "water_quality", new[] { "물 품질", "물 품질." } },
        { "async_compute_enabled", new[] { "비동기 컴퓨트", "게임이 비동기 컴퓨트 큐를 쓰게 함." } },
        { "alpha_transmission", new[] { "얇은 표면 투과광", "나뭇잎·천을 통과하는 빛 품질." } },
        { "bvh_quality", new[] { "레이트레이싱 구조 품질", "레이트레이싱용 구조(BVH) 품질." } },
        { "damage_models_enabled", new[] { "파손 모델", "차량·물체의 파손 표현." } },
        { "decal_quality", new[] { "데칼 품질", "총알 자국·얼룩 같은 데칼 품질." } },
        { "decoration_resolution_shift", new[] { "장식 텍스처 해상도 낮춤", "장식용 텍스처 해상도를 2의 거듭제곱 단위로 낮춤 (0 = 원래대로)." } },
        { "deepsurface_quality", new[] { "변형 지면 품질", "밟으면 파이는 눈·진흙·모래 표현 품질." } },
        { "directional_screen_space_shadow_quality", new[] { "태양 화면공간 그림자", "햇빛의 화면공간(작은 디테일) 그림자 품질." } },
        { "fur_display_quality", new[] { "털 표현 품질", "동물 털 품질." } },
        { "grass_lod", new[] { "풀 디테일 거리", "풀이 자세히 보이는 거리 배율." } },
        { "hair_gpu_memory_budget", new[] { "머리카락 메모리 예산", "머리카락이 쓰는 비디오 메모리 예산." } },
        { "hair_simulation_quality", new[] { "머리카락 물리 품질", "머리카락 움직임 시뮬레이션 품질." } },
        { "lod_scale", new[] { "물체 디테일 거리", "물체가 자세히 보이는 거리 배율." } },
        { "tex_lod_scale_global", new[] { "텍스처 거리 (전체)", "모든 텍스처가 자세히 보이는 거리 배율." } },
        { "tex_lod_scale_mat_high", new[] { "텍스처 거리 (고급 재질)", "고디테일 재질 텍스처의 거리 배율." } },
        { "tex_lod_scale_mat_med", new[] { "텍스처 거리 (중간 재질)", "중간 디테일 재질 텍스처의 거리 배율." } },
        { "tex_lod_scale_mat_low", new[] { "텍스처 거리 (저급 재질)", "저디테일 재질 텍스처의 거리 배율." } },
        { "tex_lod_scale_buildings", new[] { "텍스처 거리 (건물)", "건물 텍스처의 거리 배율." } },
        { "tex_lod_scale_objects", new[] { "텍스처 거리 (물체)", "물체 텍스처의 거리 배율." } },
        { "tex_lod_scale_hd", new[] { "텍스처 거리 (HD 모델)", "고디테일 모델 텍스처의 거리 배율." } },
        { "tex_lod_scale_orphan_hd", new[] { "텍스처 거리 (단독 HD)", "부모가 없는 고디테일 모델 텍스처의 거리 배율." } },
        { "tex_lod_scale_lod", new[] { "텍스처 거리 (원거리)", "멀리 있는 모델 텍스처의 거리 배율." } },
        { "tex_lod_scale_slod1", new[] { "텍스처 거리 (먼 거리 1)", "아주 먼 모델 1단계 텍스처의 거리 배율." } },
        { "tex_lod_scale_slod2", new[] { "텍스처 거리 (먼 거리 2)", "아주 먼 모델 2단계 텍스처의 거리 배율." } },
        { "tex_lod_scale_slod3", new[] { "텍스처 거리 (먼 거리 3)", "아주 먼 모델 3단계 텍스처의 거리 배율." } },
        { "tex_lod_scale_slod4", new[] { "텍스처 거리 (먼 거리 4)", "아주 먼 모델 4단계 텍스처의 거리 배율." } },
        { "small_cull_threshold", new[] { "작은 물체 생략 크기", "이보다 작은 물체는 그리지 않음. 클수록 가볍지만 작은 물체가 사라짐." } },
        { "max_tex_upgrades_per_frame", new[] { "프레임당 텍스처 갱신 수", "스트리밍이 한 프레임에 올리는 텍스처 디테일 최대 개수." } },
        { "texture_streaming_quality", new[] { "텍스처 스트리밍 품질", "텍스처를 불러오는 스트리밍 품질." } },
        { "lens_flares_screen_res_div_exponent", new[] { "렌즈 플레어 해상도 낮춤", "렌즈 플레어 해상도를 화면의 2의 거듭제곱 분의 1로 낮춤." } },
        { "ped_max_texture_quality", new[] { "사람 텍스처 상한", "사람 텍스처의 최고 품질." } },
        { "ped_prop_max_texture_quality", new[] { "사람 소품 텍스처 상한", "사람 소품(모자·안경 등) 텍스처의 최고 품질." } },
        { "pom_quality", new[] { "시차 차폐(POM) 품질", "벽돌·돌길 등 표면 입체감(POM) 품질." } },
        { "rt_directional_shadows", new[] { "레이트레이싱 태양 그림자", "레이트레이싱 햇빛 그림자." } },
        { "rt_local_shadows", new[] { "레이트레이싱 주변 그림자", "레이트레이싱 주변 광원 그림자." } },
        { "rt_lod_light_shadows", new[] { "레이트레이싱 원거리 광원", "레이트레이싱 먼 광원 그림자." } },
        { "rt_dynamic_shadows", new[] { "레이트레이싱 움직이는 그림자", "움직이는 물체의 레이트레이싱 그림자." } },
        { "shadow_alpha_shadow_quality", new[] { "반투명 그림자 품질", "반투명 표면의 그림자 품질." } },
        { "shadow_alpha_tinted_shadows", new[] { "색 있는 반투명 그림자", "유리 등 색이 들어간 그림자." } },
        { "shadow_grass_shadows", new[] { "풀 그림자", "풀 그림자 품질." } },
        { "shadow_long_shadows", new[] { "긴 그림자", "해 질 녘 등의 긴 그림자." } },
        { "shadow_particle_shadows", new[] { "파티클 그림자", "연기 등 입자 효과의 그림자." } },
        { "shadow_soft_shadows", new[] { "부드러운 그림자", "그림자 가장자리를 부드럽게." } },
        { "sharpen_intensity", new[] { "선명도 강도 (고급)", "고급 설정의 두 번째 선명도. 읽는 곳을 못 찾음." } },
        { "ssro_sample_count", new[] { "화면공간 샘플 수", "화면공간 반사·차폐 샘플 수. 많을수록 깨끗하고 무거움." } },
        { "transfer_queues_enabled", new[] { "전송 큐", "게임이 전송(복사) 큐를 쓰게 함." } },
        { "tree_quality", new[] { "나무 품질", "나무 품질." } },
        { "tree_tessellation_enabled", new[] { "나무 테셀레이션", "나무 표면 테셀레이션." } },
        { "imposter_quality", new[] { "원거리 대체 모델 품질", "멀리 있는 물체를 대신하는 평면 그림(임포스터) 품질." } },
        { "vehicle_lod_bias", new[] { "차량 디테일 보정", "차량 디테일 단계 보정 (음수일수록 자세히)." } },
        { "vehicle_max_texture_quality", new[] { "차량 텍스처 상한", "차량 텍스처의 최고 품질." } },
        { "vehicle_hd_count", new[] { "고디테일 차량 수", "한 번에 고디테일로 보여 주는 차량 수." } },
        { "volumetrics_lighting_quality", new[] { "볼류메트릭 조명 품질", "안개·빛줄기의 조명 품질." } },
        { "volumetrics_raymarch_resolution_unclamped", new[] { "볼류메트릭 최대 해상도", "볼류메트릭 효과를 해상도 제한 없이 계산. 무거움." } },
        { "water_lighting_quality", new[] { "물 조명 품질", "물의 조명 품질." } },
        { "water_reflection_res_x", new[] { "물 반사 가로 해상도", "물 반사의 가로 해상도." } },
        { "water_reflection_res_y", new[] { "물 반사 세로 해상도", "물 반사의 세로 해상도." } },
        { "water_reflection_ssr", new[] { "물 화면공간 반사", "물 위의 화면공간 반사(SSR)." } },
        { "water_simulation_quality", new[] { "물 시뮬레이션 품질", "물 움직임 시뮬레이션 품질." } },
        { "water_surface_wave_sim_quality", new[] { "물결 시뮬레이션 품질", "수면 물결 시뮬레이션 품질." } },
        { "water_tessellation_quality", new[] { "물 테셀레이션", "수면 테셀레이션 품질." } },
        { "weapon_max_texture_quality", new[] { "무기 텍스처 상한", "무기 텍스처의 최고 품질." } },
        { "world_height_shadow_quality", new[] { "지형 높이 그림자 품질", "지형 높이맵 그림자 품질." } },
        { "map_msaa", new[] { "지도 안티에일리어싱", "지도 화면의 MSAA." } },
        { "vrs_enabled", new[] { "가변 셰이딩(VRS)", "화면 일부를 낮은 밀도로 칠해 가볍게 함." } },
        { "timecycle_quality", new[] { "시간대 효과 품질", "시간대(낮·밤) 효과 품질." } },
        { "manual_mip_bias", new[] { "텍스처 선명도 보정", "텍스처 단계 보정 (음수면 더 선명, 양수면 더 흐림)." } },
        // DelusionFix / Enhanced 확장 항목
        { "language", new[] { "언어", "게임 안 F9/F10 메뉴 표시 언어 (ko = 한국어, auto = 자동)." } },
        { "hud_placement", new[] { "HUD 위치", "와이드 화면에서 HUD가 배치되는 위치." } },
        { "hud_scale", new[] { "HUD 크기", "게임 HUD 표시 크기." } },
        { "exposure", new[] { "노출 (EV)", "실시간 화면 밝기 보정 (-2.0 ~ +2.0 EV). 재시작 없이 즉시 적용." } },
        { "nvapi_cvv", new[] { "NVAPI CPU-가시 VRAM (CVV)", "Resizable BAR 환경에서 GPU_UPLOAD 대신 쓰는 선택형 설정 (기본 끔, 다음 실행 적용)." } },
        { "first_person", new[] { "1인칭 시점", "도보·운전 중 1인칭 시점 (게임 안 F7로도 전환)." } },
    };

    /// 값의 한글 표시. 숫자나 모르는 값은 그대로.
    public static string Value(string v) {
        switch (v) {
            case "default": return "기본 (게임 값)";
            case "auto": return "자동";
            case "native": return "네이티브";
            case "off": return "끔";
            case "on": return "켬";
            case "low": return "낮음";
            case "medium": return "중간";
            case "high": return "높음";
            case "ultra": return "최고";
            case "ultra quality": return "울트라 품질";
            case "quality": return "품질";
            case "balanced": return "균형";
            case "performance": return "성능";
            case "ultra performance": return "울트라 성능";
            case "dlss": return "DLSS (엔비디아)";
            case "fsr": return "FSR (AMD)";
            case "mvfg": return "MVFG (자체 생성)";
            case "dittosr": return "DittoSR";
            case "ko": return "한국어 (ko)";
            case "boost": return "켬 + 부스트";
            case "full": return "원본";
            case "1 level down": return "1단계 낮춤";
            case "2 levels down": return "2단계 낮춤";
            default: return v;
        }
    }

    /// 섹션 이름.
    public static string Section(string s) {
        if (s == "picture") return "화면 (효과가 확인된 설정)";
        if (s == "untested") return "그래픽 세부 설정 (효과 미확인: 바꿔도 변화가 없을 수 있음)";
        return s;
    }
}

}
