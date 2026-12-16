using DragonRecipe.Flight;
using DragonRecipe.Skills;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 드래곤 효과음 고르기 (R-357). MonoBehaviour 없음 → 테스트 가능.
    /// 날갯짓은 단계마다 두 테이크: 1번은 평소 비행 날갯짓, 2번은 빠르게 연달아 칠 때와 이륙.
    /// 같은 소리가 기계적으로 들리지 않게 피치를 조금씩 흔든다(<paramref name="jitter"/>: -1~1).
    /// </summary>
    public static class DragonSfxRules
    {
        public const string Folder = "Audio/Dragon/";
        /// <summary>피치 흔들림 폭 (±)</summary>
        public const float PitchJitter = 0.05f;

        public static string StageName(GrowthStage stage) => stage switch
        {
            GrowthStage.Juvenile => "juvenile",
            GrowthStage.Adult => "adult",
            _ => "hatchling",
        };

        static string Wing(GrowthStage stage, int take) => $"{Folder}sfx_wing_leather_{StageName(stage)}_0{take}";

        /// <summary>
        /// 빠른 날갯짓: 앞 날갯짓에서 박자(이상 간격 - 허용 폭)보다 일찍 다시 쳤다.
        /// 박자에 맞추거나 느긋하게 치면 평소 날갯짓이다.
        /// </summary>
        public static bool IsQuickFlap(float sinceLastFlap, FlightParams p)
            => p != null && sinceLastFlap < p.idealFlapInterval - p.perfectWindow;

        /// <param name="quick"><see cref="IsQuickFlap"/> 결과</param>
        public static SfxCue Flap(GrowthStage stage, FlapOutcome outcome, bool quick, float jitter)
        {
            float p = 1f + jitter * PitchJitter;
            // 기력 없는 날갯짓: 평소 소리를 낮고 힘없이
            if (outcome == FlapOutcome.Failed) return new SfxCue(Wing(stage, 1), 0.4f, 0.82f * p);
            if (quick) return new SfxCue(Wing(stage, 2), 0.85f, p);
            return new SfxCue(Wing(stage, 1), outcome == FlapOutcome.Perfect ? 0.85f : 0.75f, p);
        }

        /// <summary>정지 비행 중 짧은 날갯짓: 평소 소리를 작고 빠르게</summary>
        public static SfxCue HoverBeat(GrowthStage stage, float jitter)
            => new SfxCue(Wing(stage, 1), 0.45f, 1.15f + jitter * PitchJitter);

        /// <summary>뛰어오르는 소리(이륙 날갯짓·돌풍) 전체 크기 배율 (R-401: 너무 커서 30%로)</summary>
        public const float LaunchVolume = 0.3f;

        /// <summary>이륙 첫 날갯짓: 힘찬 소리. 잘 뛸수록 크게</summary>
        public static SfxCue Launch(GrowthStage stage, LaunchGrade grade, float jitter)
        {
            float p = 1f + jitter * PitchJitter;
            return grade switch
            {
                LaunchGrade.Perfect => new SfxCue(Wing(stage, 2), 1f * LaunchVolume, 0.95f * p),
                LaunchGrade.Good => new SfxCue(Wing(stage, 2), 0.85f * LaunchVolume, p),
                LaunchGrade.Weak => new SfxCue(Wing(stage, 2), 0.6f * LaunchVolume, 1.05f * p),
                _ => new SfxCue(Wing(stage, 1), 0.45f * LaunchVolume, 0.9f * p), // Stumble
            };
        }

        public static string ElementName(BoltElement e) => e switch
        {
            BoltElement.Water => "water",
            BoltElement.Ice => "rock", // 얼음 구슬 소리는 아직 없어 바위 소리를 쓴다 (R-428)
            BoltElement.Poison => "seed", // 독 구슬 소리는 아직 없어 씨앗 소리를 쓴다 (R-428)
            _ => "fire",
        };

        /// <summary>구슬 발사. 모아 쏜 구슬(<paramref name="charge"/> 0~1)은 크고 낮게</summary>
        public static SfxCue OrbShot(BoltElement e, float charge, float jitter)
            => new SfxCue($"{Folder}sfx_magic_shot_{ElementName(e)}", 0.8f + 0.2f * charge,
                (1f - 0.15f * charge) * (1f + jitter * PitchJitter));

        public static SfxCue OrbImpact(BoltElement e, float jitter)
            => new SfxCue($"{Folder}sfx_magic_impact_{ElementName(e)}", 0.9f, 1f + jitter * PitchJitter);

        // ───────── 볼트 기 모으기 ─────────

        public static SfxCue ChargeStart => new SfxCue(Folder + "sfx_magic_hum_charge_start", 0.8f);
        public const string ChargeLoopClip = Folder + "sfx_magic_hum_charge_loop";
        /// <summary>다 모은 순간 (묵직한 소리, R-357에서 B를 0.8초로 다듬음)</summary>
        public static SfxCue ChargeFull => new SfxCue(Folder + "sfx_magic_hum_charge_full", 1f);

        /// <summary>모으는 소리: 모을수록 커지고 높아진다</summary>
        public static SfxCue ChargeLoop(float charge01)
        {
            float c = charge01 < 0f ? 0f : charge01 > 1f ? 1f : charge01;
            return new SfxCue(ChargeLoopClip, 0.25f + 0.75f * c, 0.9f + 0.25f * c);
        }

        // ───────── 브레스 ─────────
        // 뿜는 소리는 속성마다 따로 만든다(쿠오오옹). 지금은 성체 브레스가 모두 물줄기라 물만 있다.

        public static SfxCue BreathStart => new SfxCue(Folder + "sfx_water_jet_start", 0.9f);
        public const string BreathLoopClip = Folder + "sfx_water_jet_loop";
        public const string BreathHitClip = Folder + "sfx_water_jet_hit";
        public const float BreathLoopVolume = 0.85f;

        /// <summary>물줄기가 맞는 곳 소리 크기: 멀리서 약하게 닿으면 작다 (<paramref name="strength"/> 0~1)</summary>
        public static float BreathHitVolume(float strength) => 0.3f + 0.5f * (strength < 0f ? 0f : strength > 1f ? 1f : strength);

        // ───────── 속도별 바람 ─────────

        public const string WindSlowClip = Folder + "sfx_wind_loop_slow";
        public const string WindMidClip = Folder + "sfx_wind_loop_mid";
        public const string WindFastClip = Folder + "sfx_wind_loop_fast";
        /// <summary>바람이 들리기 시작하는 속도와 가장 센 속도 (m/s)</summary>
        public const float WindQuietSpeed = 4f, WindSlowSpeed = 12f, WindTopSpeed = 70f;

        /// <summary>
        /// 속도별 바람 세 소리(느림·중간·빠름)의 크기. 속도가 오를수록 느림 → 중간 → 빠름으로 넘어가며 섞이고,
        /// 전체도 커진다. 거의 멈춰 있으면 조용하다. 새끼(최고 30 m/s)는 느림·중간, 성체 급강하는 빠름까지 들린다.
        /// </summary>
        public static (float slow, float mid, float fast) WindMix(float speed)
        {
            float v = Clamp01((speed - WindSlowSpeed) / (WindTopSpeed - WindSlowSpeed));
            float fadeIn = Clamp01((speed - WindQuietSpeed) / (WindSlowSpeed - WindQuietSpeed));
            float all = (0.25f + 0.65f * v) * fadeIn;
            float slow = Clamp01(1f - v * 2f);
            float mid = Clamp01(1f - System.Math.Abs(v - 0.5f) * 2f);
            float fast = Clamp01(v * 2f - 1f);
            return (slow * all, mid * all, fast * all);
        }

        /// <summary>쾅 뒤 바람이 작게 머무는 시간과 다시 올라오는 시간 (초), 줄였을 때 크기 (R-384)</summary>
        public const float WindDuckHold = 0.35f, WindDuckRelease = 0.5f, WindDuckLevel = 0.2f;

        /// <summary>쾅이 난 지 <paramref name="sinceSlam"/>초: 바람에 곱할 크기. 잠깐 작게 있다가 다시 올라온다</summary>
        public static float WindDuck(float sinceSlam)
        {
            if (sinceSlam < 0f || float.IsNaN(sinceSlam)) return 1f;
            if (sinceSlam <= WindDuckHold) return WindDuckLevel;
            float t = Clamp01((sinceSlam - WindDuckHold) / WindDuckRelease);
            return WindDuckLevel + (1f - WindDuckLevel) * t;
        }

        // ───────── 부딪힘 (R-371) ─────────
        // 테이크 두 개를 번갈아 쓴다. 단계가 작을수록 높고 가볍게, 클수록 낮고 묵직하게

        /// <summary>성장 단계별 몸 소리 높이</summary>
        public static float BodyPitch(GrowthStage stage) => stage switch
        {
            GrowthStage.Juvenile => 1.08f,
            GrowthStage.Adult => 0.92f,
            _ => 1.25f,
        };

        /// <summary>땅 스침이 이보다 약하면 소리를 내지 않는다 (0~1)</summary>
        public const float GroundHitMinStrength = 0.03f;

        /// <summary>나무·바위 벽에 박거나 추락해 비행이 끝남: 쾅 하고 부서지는 소리</summary>
        public static SfxCue Crash(GrowthStage stage, int take, float jitter)
            => new SfxCue($"{Folder}sfx_crash_break_0{Take(take)}", stage == GrowthStage.Hatchling ? 0.85f : 1f,
                BodyPitch(stage) * (1f + jitter * PitchJitter));

        /// <summary>최대 체력의 이만큼을 한 번에 잃으면 가장 센 충격으로 친다 (R-384)</summary>
        public const float FullImpactHealthFraction = 0.2f;
        /// <summary>충격(0~1)이 이 이상이면 쿵 위에 쾅을 얹는다 (최대 체력의 10% 이상 피해)</summary>
        public const float SlamMinImpact = 0.5f;

        /// <summary>
        /// 땅 충격 세기 (0~1): 닿는 각도(<paramref name="angleStrength"/>)와 받은 피해 중 센 쪽.
        /// 각도만 보면 얕게 빠르게 긁혀 크게 다쳐도 소리가 작아서 피해도 함께 본다 (R-384)
        /// </summary>
        public static float GroundImpact(float angleStrength, float damage, float maxHealth)
        {
            float byDamage = maxHealth > 0f ? damage / (maxHealth * FullImpactHealthFraction) : 0f;
            return Clamp01(System.Math.Max(Clamp01(angleStrength), byDamage));
        }

        /// <summary>
        /// 땅에 세게 박힘 (쓰러지지는 않음): 쿵 위에 얹는 쾅. 충격이 <see cref="SlamMinImpact"/>보다 약하면 없음.
        /// 쓰러지면 <see cref="Crash"/>가 대신 난다
        /// </summary>
        public static SfxCue GroundSlam(GrowthStage stage, float impact, int take, float jitter)
        {
            float s = Clamp01(impact);
            if (s < SlamMinImpact) return SfxCue.None;
            float k = (s - SlamMinImpact) / (1f - SlamMinImpact);
            return new SfxCue($"{Folder}sfx_crash_break_0{Take(take)}", 0.6f + 0.4f * k,
                BodyPitch(stage) * 1.05f * (1f + jitter * PitchJitter));
        }

        /// <summary>날다가 땅에 부딪힘: 쿵. 세게 닿을수록 크고 조금 낮게 (<paramref name="strength"/> 0~1, <see cref="GroundImpact"/>)</summary>
        public static SfxCue GroundHit(GrowthStage stage, float strength, int take, float jitter)
        {
            float s = Clamp01(strength);
            if (s < GroundHitMinStrength) return SfxCue.None;
            return new SfxCue($"{Folder}sfx_body_thud_0{Take(take)}", 0.35f + 0.65f * s,
                BodyPitch(stage) * (1.06f - 0.12f * s) * (1f + jitter * PitchJitter));
        }

        static int Take(int take) => (take & 1) + 1;

        // ───────── 1차 드래곤 소리 (R-374) ─────────
        // 사용자가 시안에서 고른 테이크: 돌풍 2, 발소리 1, 피격 새끼 1·청소년 2·성체 1, 낚아채기 1, 먹기 둘, 숨 둘

        static float Jit(float jitter) => 1f + jitter * PitchJitter;

        /// <summary>이륙 돌풍: 날갯짓 소리 위에 얹는다. 잘 뛸수록 크게, 비틀거리면 작게</summary>
        public static SfxCue LaunchGust(GrowthStage stage, LaunchGrade grade, float jitter)
        {
            float v = grade switch
            {
                LaunchGrade.Perfect => 1f,
                LaunchGrade.Good => 0.8f,
                LaunchGrade.Weak => 0.55f,
                _ => 0.3f,
            };
            return new SfxCue(Folder + "sfx_gust", v * LaunchVolume, BodyPitch(stage) * Jit(jitter));
        }

        /// <summary>두 번째 숨: 스태미나가 다시 차오르며 날개를 힘차게 한 번</summary>
        public static SfxCue SecondWindGust(GrowthStage stage, float jitter)
            => new SfxCue(Folder + "sfx_gust", 0.75f, 1.08f * BodyPitch(stage) * Jit(jitter));

        /// <summary>
        /// 네 발 달리기 한 바퀴 (m, 몸 크기 1 기준, R-401). 한 바퀴에 발이 둘씩 짝지어 두 번 닿는다:
        /// 뒷발 둘 "타닥" → 반 바퀴 뒤 앞발 둘 "타닥" (말·개가 달리는 따그닥 리듬)
        /// </summary>
        public const float GallopLength = 4.4f;

        /// <summary>한 바퀴에 닿는 발 수</summary>
        public const int GallopBeats = 4;

        /// <summary>짝지은 두 발 사이 (초). 빨리 달릴수록 바짝 붙는다</summary>
        public static float PairGap(float run01) => 0.09f - 0.03f * Clamp01(run01);

        /// <summary>발마다 크기: 짝의 첫 발이 크고 뒤따르는 발은 작다, 앞발은 뒷발보다 조금 가볍다</summary>
        static readonly float[] BeatVolume = { 1f, 0.72f, 0.88f, 0.64f };

        /// <summary>
        /// 발소리: 푹신한 두 테이크를 번갈아 (R-396). 빨리 달릴수록 조금 크다 (<paramref name="run01"/> 0~1).
        /// <paramref name="beat"/>는 한 바퀴 안에서 몇 번째 발인지 (0·1 뒷발, 2·3 앞발)
        /// </summary>
        public static SfxCue Footstep(GrowthStage stage, float run01, int take, float jitter, int beat = 0)
        {
            int b = ((beat % GallopBeats) + GallopBeats) % GallopBeats;
            float pitch = BodyPitch(stage) * Jit(jitter * 1.6f) * (b >= 2 ? 1.04f : 1f);
            return new SfxCue($"{Folder}sfx_step_soft_0{Take(take)}", (0.45f + 0.35f * Clamp01(run01)) * BeatVolume[b], pitch);
        }

        /// <summary>웅크리기 시작: 발톱이 땅을 파고드는 작은 발소리</summary>
        public static SfxCue Crouch(GrowthStage stage, float jitter)
            => new SfxCue(Folder + "sfx_step_heavy", 0.35f, 0.85f * BodyPitch(stage) * Jit(jitter));

        // 쓰러지는 울음(sfx_dragon_hurt_*)은 쓰지 않는다 (R-394). 다칠 때도, 죽을 때도 울지 않는다.

        /// <summary>먹이 낚아채기: 연속 사냥일수록 조금씩 높아진다 (<paramref name="combo"/> 1 = 단독)</summary>
        public static SfxCue Grab(GrowthStage stage, int combo, float jitter)
        {
            int c = combo < 1 ? 1 : combo > 6 ? 6 : combo;
            return new SfxCue(Folder + "sfx_grab", 0.85f, BodyPitch(stage) * (1f + 0.04f * (c - 1)) * Jit(jitter));
        }

        /// <summary>너무 무거워 못 들어 올림: 낚아채기 소리를 낮고 힘없이</summary>
        public static SfxCue GrabRefused(GrowthStage stage, float jitter)
            => new SfxCue(Folder + "sfx_grab", 0.6f, 0.78f * BodyPitch(stage) * Jit(jitter));

        /// <summary>먹기(삼키기): 사용자가 고른 한 소리만 쓴다 (R-408, 예전 2번 테이크)</summary>
        public static SfxCue Chomp(GrowthStage stage, float jitter)
            => new SfxCue(Folder + "sfx_chomp", 0.9f, BodyPitch(stage) * Jit(jitter));

        /// <summary>둥지에서 쉬는 숨 (반복). 쓰다듬으면 그르릉으로 넘어간다</summary>
        public const string RestBreathClip = Folder + "sfx_rest_breath_loop";
        /// <summary>쓰다듬을 때 그르릉 (반복)</summary>
        public const string PurrClip = Folder + "sfx_purr_loop";

        /// <summary>
        /// 둥지 숨 두 소리의 크기: 쓰다듬는 정도(<paramref name="joy"/> 0~1)만큼 그르릉이 커진다.
        /// 쉬는 숨은 사용자가 빼서(R-381) 늘 0이다. 다시 쓰려면 rest를 0.35 × (1 − joy)로 되돌린다
        /// </summary>
        public static (float rest, float purr) NestBreath(float joy)
        {
            float j = Clamp01(joy);
            return (0f, 0.8f * j);
        }

        static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
    }
}
