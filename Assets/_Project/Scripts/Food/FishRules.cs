using UnityEngine;

namespace DragonRecipe.Food
{
    /// <summary>
    /// 연못 물고기가 하늘에서도 보이게 하는 규칙 (MonoBehaviour 없음 → 테스트 가능).
    /// - 평소에는 수면 바로 아래에서 헤엄쳐 등지느러미가 물 위로 나온다.
    /// - 가끔 물 위로 튀어 올랐다 떨어진다.
    /// - 지나간 자리에 물결이 퍼진다.
    /// </summary>
    public static class FishRules
    {
        /// <summary>평소 헤엄칠 때 몸 윗면이 수면 아래로 들어가는 깊이 (m)</summary>
        public const float CruiseGap = 0.08f;
        /// <summary>수면 가까이에서 출렁이는 폭 (m). 지느러미가 물에 잠기지 않을 만큼만</summary>
        public const float CruiseBob = 0.05f;
        /// <summary>등지느러미 (45도로 세운 얇은 상자) 한 변. 몸 윗면에서 대각선 절반만큼 솟는다</summary>
        public const float FinSize = 0.42f;
        public const float FinThickness = 0.06f;
        /// <summary>깊이 들어가 헤엄칠 확률 (방향을 틀 때마다)</summary>
        public const float DeepChance = 0.2f;

        public const float JumpHeight = 1.6f;
        public const float JumpDuration = 0.9f;
        public const float JumpSpeed = 4f;
        public const float JumpDelayMin = 5f;
        public const float JumpDelayMax = 12f;

        public const float RippleInterval = 1.1f;
        public const float FleeRippleInterval = 0.3f;

        /// <summary>강 원판 하나가 품는 물고기 수 = 반지름 × 이 값 (좁은 물길은 40 m쯤에 한 마리, 넓은 웅덩이는 더 촘촘히)</summary>
        public const float StreamFishPerRadius = 0.011f;

        /// <summary>
        /// 강에 살 물고기 수: 강을 이루는 원판들의 반지름으로 정한다 (원판은 물길을 따라 고르게 놓여 있으므로 강 길이·폭에 비례한다).
        /// 강이 있으면 적어도 한 마리.
        /// </summary>
        public static int StreamFish(System.Collections.Generic.IReadOnlyList<float> radii)
        {
            if (radii == null || radii.Count == 0) return 0;
            float sum = 0f;
            for (int i = 0; i < radii.Count; i++) sum += Mathf.Max(0f, radii[i]);
            return Mathf.Max(1, Mathf.RoundToInt(sum * StreamFishPerRadius));
        }

        /// <summary>
        /// 후보 자리 가운데 다른 물고기와 가장 멀리 떨어진 자리의 번호 → 물고기가 한곳에 몰리지 않고 강 전체에 퍼진다.
        /// nearest[i] = 후보 i에서 가장 가까운 물고기까지의 거리
        /// </summary>
        public static int LoneliestIndex(System.Collections.Generic.IReadOnlyList<float> nearest)
        {
            int best = 0;
            for (int i = 1; i < nearest.Count; i++)
                if (nearest[i] > nearest[best]) best = i;
            return best;
        }

        /// <summary>몸 윗면에서 지느러미 끝까지 높이 (몸 배율 1 기준)</summary>
        public static float FinRise => FinSize * 0.70710678f;

        /// <summary>평소 헤엄칠 때 수면에서 몸 중심까지 깊이</summary>
        public static float CruiseBelow(float halfHeight) => halfHeight + CruiseGap;

        /// <summary>평소 헤엄칠 때 지느러미 끝이 수면 위로 나온 높이 (가장 낮게 출렁일 때)</summary>
        public static float FinAboveSurface(float scale) => FinRise * scale - CruiseGap - CruiseBob;

        /// <summary>뛰어오른 높이 (0 → 꼭대기 → 0). u = 지난 시간 / 뛰는 시간</summary>
        public static float JumpLift(float u, float height = JumpHeight)
        {
            u = Mathf.Clamp01(u);
            return 4f * height * u * (1f - u);
        }

        /// <summary>뛰는 동안 기수 각도 (deg, + = 위). 올라갈 땐 들고 내려올 땐 숙인다</summary>
        public static float JumpPitch(float u, float height = JumpHeight, float duration = JumpDuration, float speed = JumpSpeed)
        {
            float vy = 4f * height * (1f - 2f * Mathf.Clamp01(u)) / Mathf.Max(0.01f, duration);
            return Mathf.Atan2(vy, Mathf.Max(0.01f, speed)) * Mathf.Rad2Deg;
        }

        /// <summary>가장 적은 칸 (같으면 앞쪽). 비었으면 -1</summary>
        public static int FewestIndex(int[] counts)
        {
            if (counts == null || counts.Length == 0) return -1;
            int best = 0;
            for (int i = 1; i < counts.Length; i++)
                if (counts[i] < counts[best]) best = i;
            return best;
        }

        /// <summary>연못마다 perPond 마리를 채우려면 더 만들어야 하는 수</summary>
        public static int MissingFish(int existing, int ponds, int perPond) =>
            Mathf.Max(0, ponds * Mathf.Max(0, perPond) - Mathf.Max(0, existing));
    }
}
