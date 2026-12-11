using DragonRecipe.Flight;
using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Care
{
    /// <summary>이번 비행으로 배운 스킬 (R-405)</summary>
    public struct SkillLearnOutcome
    {
        public bool learnedBolt;
        public bool learnedBreath;
    }

    /// <summary>
    /// 드레이크 속성 고정과 볼트·브레스 수련 (R-405, 순수 로직).
    /// - 속성: 해츨링 동안은 가장 많이 먹은 원소를 따라 바뀌고, 드레이크가 되는 순간 정해져 그 뒤로는 바뀌지 않는다.
    ///   성체 모습도 이 속성을 따른다.
    /// - 볼트 수련 (해츨링부터): 원소 먹이(물·불·땅·바람)를 boltQuestGoal마리 잡아 오면 볼트를 배운다.
    /// - 브레스 수련 (드레이크부터, 볼트를 배운 뒤): 적을 breathQuestGoal번 쓰러뜨리면 브레스를 배운다.
    /// 배운 스킬은 그 드래곤의 것이라 새 알을 부화시키면 다시 배운다.
    /// </summary>
    public static class SkillLearning
    {
        /// <summary>드레이크 이상이고 아직 속성이 정해지지 않았으면 지금 가장 많이 먹은 원소로 정한다. 정했으면 true</summary>
        public static bool LockElement(DragonState s)
        {
            if (s == null || s.elementLocked || s.stage < GrowthStage.Juvenile) return false;
            if (!CareLogic.DominantTrait(s, out var trait, out _)) return false; // 아직 원소를 먹지 않았다: 처음 먹는 원소로 정해진다
            s.element = trait;
            s.elementLocked = true;
            return true;
        }

        /// <summary>
        /// 드래곤의 속성 (볼트·드레이크 빛깔·브레스 모습). 드레이크부터는 정해진 속성,
        /// 해츨링은 가장 많이 먹은 원소. 아직 원소를 먹지 않았으면 false
        /// </summary>
        public static bool Element(DragonState s, out FoodTrait trait)
        {
            trait = FoodTrait.Earth;
            if (s == null) return false;
            if (s.elementLocked && s.stage >= GrowthStage.Juvenile)
            {
                trait = s.element;
                return true;
            }
            return CareLogic.DominantTrait(s, out trait, out _);
        }

        /// <summary>브레스 모습을 정하는 형태: 성체는 성체 모습, 드레이크는 정해진 속성의 모습</summary>
        public static DragonForm BreathForm(DragonState s)
        {
            if (s == null) return DragonForm.None;
            if (s.stage == GrowthStage.Adult && s.form != DragonForm.None) return s.form;
            return Element(s, out var t) ? CareLogic.FormOf(t) : DragonForm.Prism;
        }

        /// <summary>성체가 되는 순간의 모습: 드레이크 때 정해진 속성을 그대로 따른다 (정해진 적이 없으면 먹은 것으로)</summary>
        public static DragonForm AdultForm(DragonState s, CareSettings c)
        {
            LockElement(s);
            return s.elementLocked ? CareLogic.FormOf(s.element) : CareLogic.FormFor(s, c);
        }

        /// <summary>볼트 수련을 하는 중인지 (해츨링부터, 아직 안 배움)</summary>
        public static bool BoltQuestOpen(DragonState s) => s != null && !s.boltLearned;

        /// <summary>브레스 수련을 하는 중인지 (드레이크부터, 볼트를 배운 뒤, 아직 안 배움)</summary>
        public static bool BreathQuestOpen(DragonState s) =>
            s != null && s.boltLearned && !s.breathLearned && s.stage >= GrowthStage.Juvenile;

        public static float BoltProgress(DragonState s, CareSettings c) =>
            s == null ? 0f : s.boltLearned ? 1f : Mathf.Clamp01(s.boltProgress / (float)Mathf.Max(1, c.boltQuestGoal));

        public static float BreathProgress(DragonState s, CareSettings c) =>
            s == null ? 0f : s.breathLearned ? 1f : Mathf.Clamp01(s.breathProgress / (float)Mathf.Max(1, c.breathQuestGoal));

        /// <summary>
        /// 비행 한 번의 수련 결과를 센다. elementCatches = 떨어뜨리지 않고 잡은 원소 먹이 수, kills = 쓰러뜨린 적 수.
        /// 한 비행에서 볼트를 배우면, 쓰러뜨린 적은 다음 비행부터 브레스 수련으로 센다
        /// </summary>
        public static SkillLearnOutcome AfterFlight(DragonState s, CareSettings c, int elementCatches, int kills)
        {
            var o = new SkillLearnOutcome();
            if (s == null || c == null) return o;
            if (BreathQuestOpen(s) && kills > 0)
            {
                s.breathProgress += kills;
                if (s.breathProgress >= Mathf.Max(1, c.breathQuestGoal))
                {
                    s.breathLearned = true;
                    o.learnedBreath = true;
                }
            }
            if (BoltQuestOpen(s) && elementCatches > 0)
            {
                s.boltProgress += elementCatches;
                if (s.boltProgress >= Mathf.Max(1, c.boltQuestGoal))
                {
                    s.boltLearned = true;
                    o.learnedBolt = true;
                }
            }
            return o;
        }

        /// <summary>
        /// 수련이 생기기 전 저장 (R-405): 이미 쓰던 스킬은 배운 것으로 둔다 (드레이크 이상 = 볼트, 성체 = 브레스).
        /// 드레이크 이상이면 속성도 지금 것으로 정한다 (성체는 성체 모습의 원소)
        /// </summary>
        public static void MigrateOldSave(DragonState s)
        {
            if (s == null) return;
            if (s.stage >= GrowthStage.Juvenile) s.boltLearned = true;
            if (s.stage == GrowthStage.Adult) s.breathLearned = true;
            if (s.stage == GrowthStage.Adult && FormElement(s.form, out var t))
            {
                s.element = t;
                s.elementLocked = true;
            }
            else LockElement(s);
        }

        /// <summary>성체 모습의 원소 (골고루 먹은 모습은 없음)</summary>
        public static bool FormElement(DragonForm f, out FoodTrait t)
        {
            t = FoodTrait.Earth;
            switch (f)
            {
                case DragonForm.Hunter: t = FoodTrait.Earth; return true;
                case DragonForm.Tide: t = FoodTrait.Water; return true;
                case DragonForm.Ember: t = FoodTrait.Fire; return true;
                case DragonForm.Grove: t = FoodTrait.Wind; return true;
                default: return false;
            }
        }
    }
}
