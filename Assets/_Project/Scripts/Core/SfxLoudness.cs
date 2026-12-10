using System.Collections.Generic;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 효과음 파일마다 다른 녹음 크기를 맞춘다 (R-384). MonoBehaviour 없음 → 테스트 가능.
    /// 파일마다 가장 큰 0.3초 구간의 크기(dBFS)를 재 두고, <see cref="Target"/>보다 큰 파일은 거기까지 줄인다.
    /// 작은 파일은 키우지 않는다(소스 볼륨은 1을 넘을 수 없다). 그래서 규칙 클래스의 볼륨(0~1)이
    /// 파일과 상관없이 "들리는 크기"를 뜻하게 된다.
    /// 새 파일을 넣으면 같은 방법으로 재서 <see cref="Measured"/>에 더한다. 없는 파일은 줄이지 않는다.
    /// </summary>
    public static class SfxLoudness
    {
        /// <summary>맞출 크기 (가장 큰 0.3초 구간의 RMS, dBFS)</summary>
        public const float Target = -9f;

        /// <summary>파일 이름(확장자 없음) → 잰 크기. 2026-12-08 Resources/Audio/Dragon 전체를 잼</summary>
        public static readonly Dictionary<string, float> Measured = new Dictionary<string, float>
        {
            { "sfx_body_thud_01", -9.4f },
            { "sfx_body_thud_02", -13.2f },
            { "sfx_chomp_01", -12.4f },
            { "sfx_chomp_02", -11.9f },
            { "sfx_crash_break_01", -8.8f },
            { "sfx_crash_break_02", -8.6f },
            { "sfx_dragon_hurt_adult", -7.9f },
            { "sfx_dragon_hurt_hatchling", -9.0f },
            { "sfx_dragon_hurt_juvenile", -8.9f },
            { "sfx_grab", -11.8f },
            { "sfx_gust", -9.3f },
            { "sfx_magic_hum_charge_full", -9.4f },
            { "sfx_magic_hum_charge_loop", -16.1f },
            { "sfx_magic_hum_charge_start", -8.0f },
            { "sfx_magic_impact_fire", -6.2f },
            { "sfx_magic_impact_rock", -4.3f },
            { "sfx_magic_impact_seed", -10.5f },
            { "sfx_magic_impact_water", -18.3f },
            { "sfx_magic_shot_fire", -8.8f },
            { "sfx_magic_shot_rock", -7.9f },
            { "sfx_magic_shot_seed", -10.4f },
            { "sfx_magic_shot_water", -13.4f },
            { "sfx_purr_loop", -15.8f },
            { "sfx_rest_breath_loop", -11.7f },
            { "sfx_step_heavy", -11.6f },
            { "sfx_step_soft_01", -13.7f },
            { "sfx_step_soft_02", -17.7f },
            { "sfx_water_jet_hit", -14.4f },
            { "sfx_water_jet_loop", -7.7f },
            { "sfx_water_jet_start", -13.0f },
            { "sfx_wind_loop_fast", -7.6f },
            { "sfx_wind_loop_mid", -13.5f },
            { "sfx_wind_loop_slow", -12.6f },
            { "sfx_wing_leather_adult_01", -7.2f },
            { "sfx_wing_leather_adult_02", -15.3f },
            { "sfx_wing_leather_hatchling_01", -9.0f },
            { "sfx_wing_leather_hatchling_02", -6.4f },
            { "sfx_wing_leather_juvenile_01", -5.8f },
            { "sfx_wing_leather_juvenile_02", -9.3f },
        };

        /// <summary>이 파일에 곱할 볼륨 (0~1). <paramref name="clipPath"/>는 Resources 경로여도 된다</summary>
        public static float Trim(string clipPath)
        {
            if (string.IsNullOrEmpty(clipPath)) return 1f;
            int slash = clipPath.LastIndexOf('/');
            string name = slash >= 0 ? clipPath.Substring(slash + 1) : clipPath;
            if (!Measured.TryGetValue(name, out float db) || db <= Target) return 1f;
            return (float)System.Math.Pow(10.0, (Target - db) / 20.0);
        }
    }
}
