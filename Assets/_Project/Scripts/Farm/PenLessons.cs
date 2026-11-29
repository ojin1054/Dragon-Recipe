using System.Collections.Generic;

namespace DragonRecipe.Farm
{
    /// <summary>
    /// 관찰 배움: 우리에 있는 동물을 드래곤이 지켜보며 그 동물의 몸놀림을 배운다.
    /// 우리에 있는 동안만 버프가 켜지고, 먹이거나 조합에 쓰거나 업그레이드로 내면 꺼진다.
    /// - 같은 종은 한 번만 친다 (여러 마리 둬도 겹치지 않음 → 여러 종을 두는 게 이득)
    /// - 희귀 개체는 효과가 1.5배
    /// - 조합 동물은 먹였을 때 버프의 절반 세기
    /// </summary>
    public static class PenLessons
    {
        /// <summary>희귀 개체의 효과 배율 (1에서 멀어지는 정도)</summary>
        public const float RareScale = 1.5f;
        /// <summary>조합 동물을 우리에 둘 때: 먹였을 때 버프의 이 비율만큼</summary>
        public const float HybridScale = 0.5f;
        /// <summary>FarmBuffs.Apply에 넘기는 버프의 sourceId</summary>
        public const string SourceId = "pen";

        // 동물 id → 배우는 것 (조합 동물 버프보다 약하게)
        static readonly Dictionary<string, (BuffStat stat, float mul)> Table = new Dictionary<string, (BuffStat, float)>
        {
            { "rabbit",       (BuffStat.Agility, 1.05f) },       // 산토끼: 재빠른 방향 전환
            { "sheep",        (BuffStat.MaxStamina, 1.06f) },    // 양: 지치지 않는 끈기
            { "boar",         (BuffStat.DamageTaken, 0.92f) },   // 멧돼지: 들이받아도 멀쩡함
            { "deer",         (BuffStat.Speed, 1.04f) },         // 사슴: 빠른 발
            { "moon_deer",    (BuffStat.Agility, 1.08f) },       // 달사슴: 가벼운 몸놀림
            { "cow",          (BuffStat.MaxHealth, 1.08f) },     // 소: 튼튼한 몸
            { "bison",        (BuffStat.CarryStrength, 1.08f) }, // 들소: 힘
            { "crab",         (BuffStat.CarryStrength, 1.05f) }, // 바위게: 집게 힘
            { "salmon",       (BuffStat.Glide, 1.04f) },         // 연어: 물살 타기
            { "ember_lizard", (BuffStat.StaminaRegen, 1.08f) },  // 불꽃도마뱀: 볕 쬐며 기운 차리기
            { "fire_goat",    (BuffStat.FlapLift, 1.04f) },      // 화염염소: 박차 오르기
            { "mushroom",     (BuffStat.StaminaRegen, 1.06f) },  // 숲버섯: 느긋한 숨
            { "golden_melon", (BuffStat.StaminaCost, 0.94f) },   // 황금멜론: 아껴 쓰는 기운
            { "slime",        (BuffStat.DamageTaken, 0.95f) },   // 슬라임: 말랑해서 덜 아픔
            { "goblin",       (BuffStat.Agility, 1.04f) },       // 고블린: 잽싼 몸놀림
            { "lizardman",    (BuffStat.StaminaRegen, 1.05f) },  // 리자드맨: 볕 쬐며 숨 고르기
            { "wolf",         (BuffStat.Speed, 1.05f) },         // 늑대: 지치지 않는 추격
        };

        /// <summary>동물 하나가 주는 배움 (없으면 빈 목록)</summary>
        public static List<BuffEffect> Of(FarmAnimal a, CombineTable t)
        {
            var list = new List<BuffEffect>();
            if (a == null) return list;
            if (a.hybrid)
            {
                var h = t ? t.Hybrid(a.id) : null;
                if (h == null || h.healsInjury || h.buffs == null) return list;
                foreach (var e in h.buffs) list.Add(Scaled(e.stat, e.multiplier, HybridScale));
                return list;
            }
            if (Table.TryGetValue(a.id, out var v)) list.Add(Scaled(v.stat, v.mul, a.rare ? RareScale : 1f));
            return list;
        }

        /// <summary>
        /// 지금 우리 전체에서 배우는 것 한 묶음. 같은 종은 가장 센 한 마리만 친다.
        /// FarmBuffs.Apply에 그대로 넘길 수 있다 (flightsLeft = 1).
        /// </summary>
        public static ActiveBuff Buff(FarmState f, CombineTable t)
        {
            var buff = new ActiveBuff { sourceId = SourceId, flightsLeft = 1 };
            if (f == null) return buff;
            var best = new Dictionary<string, List<BuffEffect>>();
            foreach (var a in f.animals)
            {
                if (a == null) continue;
                var fx = Of(a, t);
                if (fx.Count == 0) continue;
                if (best.TryGetValue(a.id, out var old) && Strength(old) >= Strength(fx)) continue;
                best[a.id] = fx;
            }
            foreach (var fx in best.Values) buff.effects.AddRange(fx);
            return buff;
        }

        static BuffEffect Scaled(BuffStat stat, float mul, float scale)
            => new BuffEffect { stat = stat, multiplier = 1f + (mul - 1f) * scale };

        static float Strength(List<BuffEffect> fx)
        {
            float s = 0f;
            foreach (var e in fx) s += System.Math.Abs(e.multiplier - 1f);
            return s;
        }
    }
}
