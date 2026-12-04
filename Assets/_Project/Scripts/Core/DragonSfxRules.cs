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

        /// <summary>이륙 첫 날갯짓: 힘찬 소리. 잘 뛸수록 크게</summary>
        public static SfxCue Launch(GrowthStage stage, LaunchGrade grade, float jitter)
        {
            float p = 1f + jitter * PitchJitter;
            return grade switch
            {
                LaunchGrade.Perfect => new SfxCue(Wing(stage, 2), 1f, 0.95f * p),
                LaunchGrade.Good => new SfxCue(Wing(stage, 2), 0.85f, p),
                LaunchGrade.Weak => new SfxCue(Wing(stage, 2), 0.6f, 1.05f * p),
                _ => new SfxCue(Wing(stage, 1), 0.45f, 0.9f * p), // Stumble
            };
        }

        public static string ElementName(BoltElement e) => e switch
        {
            BoltElement.Water => "water",
            BoltElement.Rock => "rock",
            BoltElement.Seed => "seed",
            _ => "fire",
        };

        /// <summary>구슬 발사. 모아 쏜 구슬(<paramref name="charge"/> 0~1)은 크고 낮게</summary>
        public static SfxCue OrbShot(BoltElement e, float charge, float jitter)
            => new SfxCue($"{Folder}sfx_magic_shot_{ElementName(e)}", 0.8f + 0.2f * charge,
                (1f - 0.15f * charge) * (1f + jitter * PitchJitter));

        public static SfxCue OrbImpact(BoltElement e, float jitter)
            => new SfxCue($"{Folder}sfx_magic_impact_{ElementName(e)}", 0.9f, 1f + jitter * PitchJitter);
    }
}
