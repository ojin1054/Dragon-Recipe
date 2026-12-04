using System;
using System.Collections.Generic;
using DragonRecipe.Food;

namespace DragonRecipe.Core
{
    public enum FlightEndReason
    {
        /// <summary>안전하게 착지</summary>
        Landed,
        /// <summary>지면/장애물에 박음</summary>
        Crashed,
        /// <summary>맵 밖으로 추락</summary>
        OutOfBounds
    }

    [Serializable]
    public struct CaughtFood
    {
        public FoodData food;
        /// <summary>희귀 · 익힘 보너스가 적용된 포만도</summary>
        public float satiety;
        /// <summary>희귀 개체 (황금빛)</summary>
        public bool rare;
        /// <summary>몇 번째 연속 사냥이었는지 (1 = 단독)</summary>
        public int combo;
        /// <summary>비행 중에 먹어 버림 → 비행이 끝나면 바로 배를 채운다</summary>
        public bool eaten;
        /// <summary>추락하면서 떨어뜨림 → 잃어버림</summary>
        public bool dropped;
        /// <summary>마을 도움 요청으로 가져다줌 → 창고에 들어가지 않는다 (R-338)</summary>
        public bool given;
        /// <summary>사냥 펫이 대신 잡아 온 먹이 (R-346): 드래곤 발톱에 매달리지 않아 무게·먹기·추락에 상관없이 창고로 간다</summary>
        public bool byPet;
        /// <summary>잡은 자리가 속한 둥지 구역 id (성장 관문 사냥으로 센다). 어느 구역도 아니면 null</summary>
        public string nestId;

        /// <summary>아직 발톱에 매달고 있는지 (끝까지 들고 오면 먹이 창고로)</summary>
        public bool Carried => !eaten && !dropped && !given;
        /// <summary>드래곤 발톱에 매달려 있는지 (사냥 펫이 잡은 것은 아니다)</summary>
        public bool InClaws => Carried && !byPet;
    }

    /// <summary>
    /// 비행 한 번의 결과. 다음 단계(허기/먹이 창고/진화/부상 패널티)가 이 데이터를 받아 처리한다.
    /// </summary>
    [Serializable]
    public class FlightResult
    {
        public float airtime;
        public FlightEndReason reason;
        public List<CaughtFood> caught = new List<CaughtFood>();
        public int perfectFlapCount;
        public float maxSpeed;
        /// <summary>가장 길게 이어 간 연속 사냥</summary>
        public int maxCombo;
        /// <summary>이번 비행에서 번 성장 경험치 (사냥 + 전투 + 아슬아슬한 순간)</summary>
        public float xp;
        /// <summary>아슬아슬하게(빠르게) 낚아챈 횟수</summary>
        public int daringCatches;
        /// <summary>지형지물을 아슬아슬하게 스쳐 지나간 횟수</summary>
        public int nearMisses;
        /// <summary>쓰러뜨린 적 수</summary>
        public int kills;
        /// <summary>둥지 착지대로 데려온 네임드 몬스터 (종 id, R-346). 비행이 끝나면 펫 창고에 들어간다</summary>
        public List<string> capturedPets = new List<string>();

        public bool Injured => reason != FlightEndReason.Landed;

        public float TotalSatiety
        {
            get
            {
                float s = 0f;
                foreach (var c in caught) s += c.satiety;
                return s;
            }
        }

        public int CarriedCount
        {
            get
            {
                int n = 0;
                foreach (var c in caught)
                    if (c.InClaws) n++;
                return n;
            }
        }
    }

    /// <summary>사냥 수치 (FlightSession에서 튜닝)</summary>
    [Serializable]
    public class HuntSettings
    {
        [UnityEngine.Header("연속 사냥")]
        [UnityEngine.Tooltip("이 시간(초) 안에 다음 먹이를 잡으면 연속 사냥")]
        public float comboWindow = 3f;
        [UnityEngine.Tooltip("연속 사냥 한 단계마다 돌려받는 스태미나 (2연속 = 1단계)")]
        public float comboStaminaPerStep = 15f;
        public float comboStaminaMax = 60f;
        [UnityEngine.Tooltip("연속 사냥 한 단계마다 잠깐 붙는 추가 속도 (m/s). 상한 없이 이어 갈수록 계속 커지고, 최고 속도도 그만큼 잠깐 넘을 수 있다")]
        public float comboBoostPerStep = 4f;
        [UnityEngine.Tooltip("추가 속도가 붙어 있는 시간 (초)")]
        public float comboBoostTime = 1.5f;

        [UnityEngine.Header("경험치 (드래곤은 먹어서가 아니라 사냥·전투·아슬아슬한 비행으로 자란다)")]
        [UnityEngine.Tooltip("먹이를 잡으면 포만도 1당 얻는 경험치")]
        public float xpPerSatiety = 1f;
        [UnityEngine.Tooltip("제 최고 속도의 이 비율 이상으로 날며 낚아채면 아슬아슬한 사냥")]
        [UnityEngine.Range(0f, 1f)] public float daringSpeedFraction = 0.75f;
        [UnityEngine.Tooltip("아슬아슬한 사냥의 경험치 배율")]
        public float daringXpMultiplier = 3f;
        [UnityEngine.Tooltip("적 하나를 쓰러뜨리면 얻는 경험치")]
        public float killXp = 15f;
        [UnityEngine.Tooltip("지형지물을 아슬아슬하게 스쳐 지나가면 얻는 경험치 (가장 가깝게 스쳤을 때. 덜 가까우면 절반까지 줄어든다)")]
        public float nearMissXp = 12f;
        [UnityEngine.Tooltip("몸에서 이 거리 안으로 스쳐야 아슬아슬한 것으로 친다 (m)")]
        public float nearMissDistance = 3f;
        [UnityEngine.Tooltip("이 속도 이상으로 스쳐야 한다 (m/s)")]
        public float nearMissMinSpeed = 18f;
        [UnityEngine.Tooltip("아슬아슬한 스침을 다시 쳐 주기까지 (초)")]
        public float nearMissCooldown = 1.2f;
        [UnityEngine.Tooltip("비행 한 번에 스침으로 얻을 수 있는 경험치 상한. 절벽을 오가며 스침만 되풀이해 자라지 못하게 한다 (0 이하 = 상한 없음)")]
        public float nearMissXpPerFlight = 60f;

        [UnityEngine.Header("공중에서 먹기")]
        [UnityEngine.Tooltip("먹는 동안 조종이 굳는 시간 (초)")]
        public float eatFreezeTime = 0.7f;
        [UnityEngine.Tooltip("먹이 포만도 1당 회복하는 스태미나")]
        public float eatStaminaPerSatiety = 1.5f;

        [UnityEngine.Header("추락")]
        [UnityEngine.Tooltip("추락하면 들고 있던 먹이 중 이 비율을 떨어뜨린다 (반올림)")]
        [UnityEngine.Range(0f, 1f)] public float crashDropFraction = 0.5f;

        [UnityEngine.Header("버둥거리는 먹이 (멧돼지 등)")]
        [UnityEngine.Tooltip("매달린 먹이가 버둥거리는 평균 간격 (초)")]
        public float struggleInterval = 0.9f;
        [UnityEngine.Tooltip("버둥거릴 때 몸이 기울어지는 각도 (deg)")]
        public float struggleBank = 16f;
        public float strugglePitch = 5f;
        [UnityEngine.Tooltip("버둥거릴 때마다 줄어드는 스태미나")]
        public float struggleStamina = 3f;
        [UnityEngine.Tooltip("드래곤 힘이 동물 힘의 이 배수를 넘으면 발버둥이 약해지기 시작한다")]
        public float struggleWeakenFrom = 1.5f;
        [UnityEngine.Tooltip("드래곤 힘이 동물 힘의 이 배수 이상이면 발버둥이 아무 효과도 없다 (흔들림·스태미나 손실·걷어차임 없음)")]
        public float struggleImmuneAt = 3.5f;
        [UnityEngine.Tooltip("버둥거리는 동물을 제압하지 못하고 잡으면 걷어차여 받는 피해")]
        public float kickDamage = 12f;

        [UnityEngine.Header("희귀 개체")]
        public float rareSatietyMultiplier = 2f;
        [UnityEngine.Tooltip("희귀 개체의 힘 배율")]
        public float rareWeightMultiplier = 1.3f;

        [UnityEngine.Header("힘 겨루기 (동물 힘의 합 vs 드래곤 힘)")]
        [UnityEngine.Tooltip("동물 힘의 합이 드래곤 힘의 이 배수를 넘으면 더 낚지 못한다")]
        public float maxOverload = 1.5f;
        [UnityEngine.Tooltip("힘이 넘칠 때 몸이 휘청이는 평균 간격 (초). 많이 넘칠수록 잦아진다")]
        public float overloadShakeInterval = 0.45f;
        [UnityEngine.Tooltip("가장 많이 넘쳤을 때 휘청이는 기울기 (deg)")]
        public float overloadShakeBank = 20f;
        public float overloadShakePitch = 8f;
        [UnityEngine.Tooltip("가장 많이 넘쳤을 때 휘청일 때마다 줄어드는 스태미나")]
        public float overloadShakeStamina = 2.5f;
        [UnityEngine.Tooltip("너무 무거워 못 들어 올릴 때 기수가 꺾이는 각도 (deg)")]
        public float refusedDip = 6f;
        [UnityEngine.Tooltip("공격력이 동물 힘 이상이면 버둥거림이 이 배율로 약해진다")]
        public float subduedStruggle = 0.4f;
    }

    /// <summary>사냥 계산 (순수 함수 → 테스트 가능)</summary>
    public static class HuntRules
    {
        /// <summary>
        /// 먹이를 잡아 얻는 경험치. 제 최고 속도에 가깝게 날며 낚아채면(daring) 크게 불어난다.
        /// </summary>
        public static float CatchXp(float satiety, float speed, float topSpeed, HuntSettings h, out bool daring)
        {
            daring = topSpeed > 0f && speed >= topSpeed * h.daringSpeedFraction;
            return UnityEngine.Mathf.Max(0f, satiety) * h.xpPerSatiety * (daring ? UnityEngine.Mathf.Max(1f, h.daringXpMultiplier) : 1f);
        }

        /// <summary>
        /// 지형지물을 스쳐 지나가 얻는 경험치. closest = 스치는 동안 가장 가까웠던 거리 (몸 겉에서, m).
        /// 느리게 지나갔거나 충분히 가깝지 않았으면 0. 가까울수록 많이 (한계 거리에서 절반).
        /// </summary>
        public static float NearMissXp(float closest, float speed, HuntSettings h)
        {
            if (speed < h.nearMissMinSpeed || closest > h.nearMissDistance || h.nearMissDistance <= 0f) return 0f;
            float k = 1f - UnityEngine.Mathf.Clamp01(closest / h.nearMissDistance);
            return h.nearMissXp * UnityEngine.Mathf.Lerp(0.5f, 1f, k);
        }

        /// <summary>연속 사냥으로 돌려받는 스태미나 (단독 사냥은 0)</summary>
        /// <param name="combo">1 = 단독, 2 = 두 번째 연속 …</param>
        public static float ComboStamina(int combo, HuntSettings h)
            => UnityEngine.Mathf.Min(h.comboStaminaMax, h.comboStaminaPerStep * UnityEngine.Mathf.Max(0, combo - 1));

        /// <summary>연속 사냥으로 잠깐 붙는 추가 속도 (단독 사냥은 0, 상한 없음)</summary>
        public static float ComboBoost(int combo, HuntSettings h)
            => h.comboBoostPerStep * UnityEngine.Mathf.Max(0, combo - 1);

        /// <summary>추락할 때 떨어뜨리는 먹이 수 (반올림: 1개 들고 있으면 1개 다 잃음)</summary>
        public static int DropCount(int carried, float fraction)
        {
            if (carried <= 0) return 0;
            int n = UnityEngine.Mathf.FloorToInt(carried * UnityEngine.Mathf.Clamp01(fraction) + 0.5f);
            return UnityEngine.Mathf.Clamp(n, 0, carried);
        }

        /// <summary>동물 한 마리의 힘 (희귀 개체는 더 셈)</summary>
        public static float PreyStrength(FoodData food, bool rare, HuntSettings h)
            => food ? food.strength * (rare ? h.rareWeightMultiplier : 1f) : 0f;

        public static float CarryWeight(CaughtFood c, HuntSettings h) => PreyStrength(c.food, c.rare, h);

        /// <summary>지금 매단 동물들에 이 동물을 더 매달 수 있는지 (힘이 약할수록 적게 낚는다)</summary>
        public static bool CanLift(float payload, float preyStrength, float dragonStrength, HuntSettings h)
            => payload + preyStrength <= UnityEngine.Mathf.Max(0f, dragonStrength) * h.maxOverload + 0.001f;

        /// <summary>
        /// 힘이 얼마나 넘치는지 0~1. 동물 힘의 합이 드래곤 힘 이하면 0, 낚을 수 있는 한계(maxOverload)면 1.
        /// 0보다 크면 비행이 흔들린다.
        /// </summary>
        public static float Overload(float payload, float dragonStrength, HuntSettings h)
        {
            float str = UnityEngine.Mathf.Max(0.01f, dragonStrength);
            if (payload <= str) return 0f;
            return UnityEngine.Mathf.Clamp01((payload / str - 1f) / UnityEngine.Mathf.Max(0.01f, h.maxOverload - 1f));
        }

        /// <summary>
        /// 드래곤의 힘에 따라 동물의 발버둥이 얼마나 먹히는지 (1 = 그대로, 0 = 아무 효과 없음).
        /// 드래곤 힘이 동물 힘의 struggleWeakenFrom배 이하면 그대로, 그보다 셀수록 줄어 struggleImmuneAt배 이상이면 0.
        /// </summary>
        public static float StruggleFactor(float preyStrength, float dragonStrength, HuntSettings h)
        {
            if (preyStrength <= 0f) return 0f;
            if (dragonStrength <= 0f) return 1f;
            float ratio = dragonStrength / preyStrength;
            float from = UnityEngine.Mathf.Max(0.01f, h.struggleWeakenFrom);
            float to = UnityEngine.Mathf.Max(from + 0.01f, h.struggleImmuneAt);
            return 1f - UnityEngine.Mathf.Clamp01((ratio - from) / (to - from));
        }

        /// <summary>공격력이 동물 힘보다 낮으면 버둥거리는 동물에게 걷어차인다</summary>
        public static bool Kicks(float preyStrength, float attack) => attack < preyStrength;

        public static float Payload(IEnumerable<CaughtFood> caught, HuntSettings h)
        {
            float w = 0f;
            foreach (var c in caught)
                if (c.InClaws) w += CarryWeight(c, h);
            return w;
        }
    }

    /// <summary>시스템 간 느슨한 연결용 전역 이벤트.</summary>
    public static class GameEvents
    {
        public static event Action<FlightResult> FlightEnded;
        public static void RaiseFlightEnded(FlightResult r) => FlightEnded?.Invoke(r);
    }
}
