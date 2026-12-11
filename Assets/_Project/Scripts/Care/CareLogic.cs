using System;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Care
{
    public struct FeedOutcome
    {
        /// <summary>실제로 배를 채운 양</summary>
        public float absorbed;
        /// <summary>배가 불러 버려진 양 (먹이 창고는 다음 단계)</summary>
        public float wasted;
        public float xpGained;
        public bool stageChanged;
        public GrowthStage newStage;
        /// <summary>이번에 성체가 됐다면 정해진 모습</summary>
        public DragonForm newForm;
    }

    /// <summary>허기 감소, 먹이기, 성장, 굶주림 패널티 (순수 함수 → 테스트 가능).</summary>
    public static class CareLogic
    {
        public static bool IsStarving(DragonState s) => s.hunger <= 0.001f;

        public static bool IsHungry(DragonState s, CareSettings c)
            => s.hunger < c.maxHunger * c.hungryThreshold;

        /// <summary>마지막 기록 이후 흐른 실제 시간만큼 허기를 줄이고 다친 곳이 낫는다 (offlineCapHours 상한).</summary>
        public static void ApplyElapsed(DragonState s, CareSettings c, DateTime nowUtc)
        {
            long now = nowUtc.Ticks;
            if (s.lastTickUtc <= 0 || now <= s.lastTickUtc)
            {
                // 처음이거나 기기 시계가 뒤로 감 → 감소 없이 기준만 맞춤
                s.lastTickUtc = now;
                return;
            }

            double hours = TimeSpan.FromTicks(now - s.lastTickUtc).TotalHours;
            hours = Math.Min(hours, c.offlineCapHours);
            // 든든한 한 끼: 그 시각까지 지난 시간은 배가 꺼지지 않는다
            double hungerHours = Math.Max(0.0, hours - FullHours(s, s.lastTickUtc, now));
            s.hunger = Mathf.Max(0f, s.hunger - (float)(hungerHours * c.hungerDecayPerHour));
            HealOverTime(s, c, hours);
            s.lastTickUtc = now;
        }

        /// <summary>이 정도 포만도 넘게 주는 먹이는 "큰 먹이" (든든한 한 끼)</summary>
        public const float BigMealSatiety = 18f;

        /// <summary>from~to(UTC ticks) 사이에 든든한 한 끼로 배가 꺼지지 않은 시간</summary>
        public static double FullHours(DragonState s, long from, long to)
        {
            if (s.fullUntilUtc <= from || to <= from) return 0.0;
            return TimeSpan.FromTicks(Math.Min(to, s.fullUntilUtc) - from).TotalHours;
        }

        /// <summary>지금 든든한 한 끼로 배가 꺼지지 않는 중인지</summary>
        public static bool IsFull(DragonState s, DateTime nowUtc) => s.fullUntilUtc > nowUtc.Ticks;

        /// <summary>
        /// 든든한 한 끼 (업그레이드): 큰 먹이(포만도 BigMealSatiety 이상)를 먹으면 hours 동안 배가 꺼지지 않는다.
        /// 희귀 먹이는 rareScale배 오래. 이미 걸려 있으면 더 늦게 끝나는 쪽. 걸었으면 true
        /// </summary>
        public static bool BigMeal(DragonState s, float satiety, bool rare, float hours, float rareScale, DateTime nowUtc)
        {
            if (hours <= 0f || satiety < BigMealSatiety) return false;
            float h = hours * (rare ? Mathf.Max(1f, rareScale) : 1f);
            long until = nowUtc.Ticks + TimeSpan.FromHours(h).Ticks;
            if (until <= s.fullUntilUtc) return false;
            s.fullUntilUtc = until;
            return true;
        }

        /// <summary>다친 채로 injuryHealHours가 지나면 저절로 낫는다. 나았으면 true</summary>
        public static bool HealOverTime(DragonState s, CareSettings c, double hours)
        {
            if (!s.injured)
            {
                s.injuredHours = 0f;
                return false;
            }
            if (c.injuryHealHours <= 0f) return false;
            s.injuredHours += (float)Math.Max(0.0, hours);
            if (s.injuredHours < c.injuryHealHours) return false;
            s.injured = false;
            s.injuredHours = 0f;
            return true;
        }

        public static FeedOutcome Feed(DragonState s, CareSettings c, float satiety, FoodTrait trait)
        {
            var o = new FeedOutcome { newStage = s.stage };
            if (satiety <= 0f) return o;

            bool wasStarving = IsStarving(s);
            float room = Mathf.Max(0f, c.maxHunger - s.hunger);
            o.absorbed = Mathf.Min(room, satiety);
            o.wasted = satiety - o.absorbed;
            s.hunger += o.absorbed;

            // 먹어서 얻는 경험치 (feedXpScale이 0이면 없다). 굶주린 상태였다면 처음 일부는 회복에만 쓰임
            float xp = o.absorbed;
            if (wasStarving) xp = Mathf.Max(0f, xp - c.starvationRecovery);
            xp *= Mathf.Max(0f, c.feedXpScale);
            // 성장 관문: 관문 둥지에서 사냥해 오기 전에는 그 단계 문턱에서 경험치가 멈춘다
            xp = Mathf.Min(xp, Mathf.Max(0f, XpCap(s, c) - s.growthXp));
            o.xpGained = xp;
            s.growthXp += xp;
            if (FoodElements.IsElement(trait))
            {
                s.AddTrait(trait, o.absorbed); // 식물은 원소가 없다
                SkillLearning.LockElement(s); // 원소를 먹기 전에 드레이크가 됐다면 처음 먹은 원소로 속성이 정해진다
            }

            TryGrow(s, c, ref o);
            return o;
        }

        /// <summary>
        /// 비행에서 번 경험치를 더한다 (사냥·전투·아슬아슬한 비행). 성장 관문에 막혀 있으면 문턱까지만 들어간다.
        /// 실제로 들어간 양을 돌려준다. 자랐는지는 o에 담긴다
        /// </summary>
        public static float GainXp(DragonState s, CareSettings c, float xp, ref FeedOutcome o)
        {
            xp = Mathf.Min(Mathf.Max(0f, xp), Mathf.Max(0f, XpCap(s, c) - s.growthXp));
            s.growthXp += xp;
            o.xpGained += xp;
            TryGrow(s, c, ref o);
            return xp;
        }

        static float ThresholdOf(GrowthStage stage, CareSettings c) => stage switch
        {
            GrowthStage.Juvenile => c.xpToJuvenile,
            GrowthStage.Adult => c.xpToAdult,
            _ => 0f
        };

        /// <summary>
        /// 경험치 상한: 아직 관문 사냥을 못 채운 첫 단계의 문턱 (없으면 끝없음).
        /// 고향에서만 배불리 먹여 단계를 건너뛰지 못하게 한다
        /// </summary>
        public static float XpCap(DragonState s, CareSettings c)
        {
            for (var st = s.stage + 1; st <= GrowthStage.Adult; st++)
                if (!DragonRecipe.Nests.NestLogic.CanGrowTo(s.nests, st)) return Mathf.Max(s.growthXp, ThresholdOf(st, c));
            return float.PositiveInfinity;
        }

        /// <summary>경험치는 찼지만 관문 둥지 사냥이 모자라 다음 단계로 못 자라는 중</summary>
        public static bool IsGrowthGated(DragonState s, CareSettings c, out DragonRecipe.Nests.NestSite gate)
        {
            gate = null;
            if (s.stage >= GrowthStage.Adult) return false;
            var next = s.stage + 1;
            if (DragonRecipe.Nests.NestLogic.CanGrowTo(s.nests, next)) return false;
            gate = DragonRecipe.Nests.NestLogic.GateFor(next);
            return gate != null;
        }

        /// <summary>
        /// 경험치와 관문 사냥이 둘 다 찼으면 자란다. 먹이지 않아도(관문 둥지에서 돌아온 순간) 부른다
        /// </summary>
        public static bool TryGrow(DragonState s, CareSettings c, ref FeedOutcome o)
        {
            var target = StageForXp(s.growthXp, c);
            var next = s.stage;
            while (next < target && DragonRecipe.Nests.NestLogic.CanGrowTo(s.nests, next + 1)) next++;
            if (next <= s.stage) return false;

            s.stage = next;
            o.stageChanged = true;
            o.newStage = next;
            s.injured = false; // 자라면서 다친 곳도 낫는다
            SkillLearning.LockElement(s); // 드레이크가 되는 순간 속성이 정해진다 (R-405)
            if (next == GrowthStage.Adult)
            {
                // 성체가 되는 순간, 드레이크 때 정해진 속성으로 모습이 정해진다
                s.form = SkillLearning.AdultForm(s, c);
                if (!s.codexForms.Contains(s.form)) s.codexForms.Add(s.form);
                o.newForm = s.form;
            }
            return true;
        }

        public static bool HasRoom(DragonState s, CareSettings c) => s.hunger < c.maxHunger - 0.5f;

        // ───────────── 성체 모습 ─────────────

        /// <summary>성질별 비율 (0~1). 아무것도 안 먹었으면 0</summary>
        public static float TraitShare(DragonState s, FoodTrait t)
        {
            float total = s.TotalTraits;
            return total > 0f ? s.GetTrait(t) / total : 0f;
        }

        /// <summary>가장 많이 먹은 성질. 아무것도 안 먹었으면 false</summary>
        public static bool DominantTrait(DragonState s, out FoodTrait trait, out float share)
        {
            trait = FoodTrait.Earth;
            share = 0f;
            float total = 0f;
            foreach (var t in FoodElements.All) total += s.GetTrait(t);
            if (total <= 0f) return false;
            foreach (var t in FoodElements.All)
            {
                float sh = s.GetTrait(t) / total;
                if (sh > share)
                {
                    share = sh;
                    trait = t;
                }
            }
            return true;
        }

        public static DragonForm FormFor(DragonState s, CareSettings c)
        {
            if (!DominantTrait(s, out var trait, out float share) || share < c.formDominance) return DragonForm.Prism;
            return FormOf(trait);
        }

        public static DragonForm FormOf(FoodTrait t) => t switch
        {
            FoodTrait.Earth => DragonForm.Hunter,
            FoodTrait.Water => DragonForm.Tide,
            FoodTrait.Fire => DragonForm.Ember,
            FoodTrait.Wind => DragonForm.Grove,
            FoodTrait.Light => DragonForm.Radiant,
            FoodTrait.Dark => DragonForm.Umbra,
            _ => DragonForm.Prism
        };

        /// <summary>
        /// 원소로 바뀐 뒤 처음 불러온 저장: 창고와 농장(일반 동물·조합 중인 재료) 먹이의 원소를 먹이 id로 다시 붙인다.
        /// elementOf가 모르는 id(조합 동물 등)는 그대로 둔다.
        /// </summary>
        public static void RetagElements(DragonState s, Func<string, FoodTrait?> elementOf)
        {
            if (s == null || elementOf == null) return;
            if (s.storage != null)
                foreach (var f in s.storage)
                    if (f != null && !f.hybrid && elementOf(f.id) is FoodTrait t) f.trait = t;
            var farm = s.farm;
            if (farm == null) return;
            if (farm.animals != null)
                foreach (var a in farm.animals) Retag(a, elementOf);
            if (farm.jobs != null)
                foreach (var j in farm.jobs)
                {
                    if (j == null) continue;
                    Retag(j.inputA, elementOf);
                    Retag(j.inputB, elementOf);
                }
        }

        static void Retag(DragonRecipe.Farm.FarmAnimal a, Func<string, FoodTrait?> elementOf)
        {
            if (a != null && !a.hybrid && elementOf(a.id) is FoodTrait t) a.trait = t;
        }

        /// <summary>
        /// 빛·어둠 보류 (R-374): 예전 저장에 남은 빛·어둠을 물·불·땅·바람으로 옮긴다.
        /// 먹이·농장 동물은 먹이 id로 다시 붙이고(먹이 데이터가 이미 넷 중 하나), 조합 동물과 모르는 id는 Fold로 옮긴다.
        /// 먹은 원소 기록도 옮기고, 빛·어둠 성체였으면 다시 정한다
        /// </summary>
        public static void FoldHeldElements(DragonState s, CareSettings c, Func<string, FoodTrait?> elementOf)
        {
            if (s == null) return;
            RetagElements(s, elementOf);
            if (s.storage != null)
                foreach (var f in s.storage) if (f != null) f.trait = FoodElements.Fold(f.trait);
            var farm = s.farm;
            if (farm?.animals != null)
                foreach (var a in farm.animals) if (a != null) a.trait = FoodElements.Fold(a.trait);
            if (farm?.jobs != null)
                foreach (var j in farm.jobs)
                {
                    if (j?.inputA != null) j.inputA.trait = FoodElements.Fold(j.inputA.trait);
                    if (j?.inputB != null) j.inputB.trait = FoodElements.Fold(j.inputB.trait);
                }
            if (s.traits != null)
            {
                for (int i = s.traits.Count - 1; i >= 0; i--)
                {
                    var x = s.traits[i];
                    var to = FoodElements.Fold(x.trait);
                    if (to == x.trait) continue;
                    s.traits.RemoveAt(i);
                    s.AddTrait(to, x.amount);
                }
            }
            if (s.form == DragonForm.Radiant || s.form == DragonForm.Umbra)
            {
                s.form = FormFor(s, c);
                if (s.codexForms != null && !s.codexForms.Contains(s.form)) s.codexForms.Add(s.form);
            }
        }

        // ───────────── 먹이 창고 ─────────────

        /// <summary>창고에 넣는다. 가득 차 있으면 false (버려짐)</summary>
        public static bool Store(DragonState s, CareSettings c, string id, float satiety, FoodTrait trait, bool rare, bool hybrid = false)
        {
            if (s.storage.Count >= c.storageCapacity) return false;
            s.storage.Add(new StoredFood { id = id, satiety = satiety, trait = trait, rare = rare, hybrid = hybrid });
            return true;
        }

        /// <summary>창고에서 꺼내 먹인다. 배가 꽉 찼거나 번호가 틀리면 먹이지 않는다</summary>
        public static bool FeedFromStorage(DragonState s, CareSettings c, int index, out FeedOutcome outcome)
        {
            outcome = new FeedOutcome { newStage = s.stage };
            if (index < 0 || index >= s.storage.Count || !HasRoom(s, c)) return false;
            var f = s.storage[index];
            s.storage.RemoveAt(index);
            outcome = Feed(s, c, f.satiety, f.trait);
            return true;
        }

        // ───────────── 도감 ─────────────

        public static void RecordCatch(DragonState s, string foodId, bool rare)
        {
            if (string.IsNullOrEmpty(foodId)) return;
            var entry = s.Codex(foodId);
            if (entry == null)
            {
                entry = new CodexFood { id = foodId };
                s.codexFoods.Add(entry);
            }
            entry.caught++;
            if (rare) entry.rareCaught++;
        }

        /// <summary>도감에서 성질 아이콘이 보이기 시작하는 포획 수</summary>
        public const int CodexTraitReveal = 3;

        /// <summary>
        /// 성체가 된 뒤 새 알을 부화시킨다. 도감과 비행 횟수, 세대, 농장이 이어진다 (농장 버프는 사라짐).
        /// </summary>
        public static DragonState HatchNewEgg(DragonState old, CareSettings c, DateTime nowUtc)
        {
            var s = DragonState.CreateNew(c, nowUtc);
            s.generation = old.generation + 1;
            s.totalFlights = old.totalFlights;
            s.codexFoods = old.codexFoods;
            s.codexForms = old.codexForms;
            s.farm = old.farm ?? new DragonRecipe.Farm.FarmState();
            DragonRecipe.Farm.FarmLogic.OnNewEgg(s.farm);
            s.tribes = old.tribes ?? new DragonRecipe.Tribes.TribeState(); // 세상은 드래곤을 기억한다
            s.upgrades = old.upgrades ?? new DragonRecipe.Upgrades.UpgradeState(); // 이전 드래곤이 이어 자란다
            s.nests = old.nests ?? new DragonRecipe.Nests.NestState(); // 찾은 둥지도 이어진다
            s.nests.hunts?.Clear(); // 성장 관문 사냥은 새 드래곤이 다시 한다
            s.pets = old.pets ?? new PetState(); // 펫 둥지의 펫도 이어진다
            s.ringTrails = old.ringTrails ?? new DragonRecipe.Nests.RingTrailState(); // 돌 고리 길 기록도 이어진다
            return s;
        }

        public static GrowthStage StageForXp(float xp, CareSettings c)
        {
            if (xp >= c.xpToAdult) return GrowthStage.Adult;
            if (xp >= c.xpToJuvenile) return GrowthStage.Juvenile;
            return GrowthStage.Hatchling;
        }

        /// <summary>현재 단계 안에서의 성장 진행도 (0~1). 성체는 1.</summary>
        public static float StageProgress(DragonState s, CareSettings c)
        {
            switch (s.stage)
            {
                case GrowthStage.Hatchling: return Mathf.Clamp01(s.growthXp / c.xpToJuvenile);
                case GrowthStage.Juvenile:
                    return Mathf.Clamp01((s.growthXp - c.xpToJuvenile) / Mathf.Max(1f, c.xpToAdult - c.xpToJuvenile));
                default: return 1f;
            }
        }

        /// <summary>배고픔으로 줄어드는 스태미나 비율: 배부르면 0, 배가 텅 비면 hungerStaminaLossMax(절반까지). 포만도에 비례한다</summary>
        public static float HungerStaminaLoss(DragonState s, CareSettings c)
        {
            if (s == null || c == null || c.maxHunger <= 0f) return 0f;
            float empty = 1f - Mathf.Clamp01(s.hunger / c.maxHunger);
            return Mathf.Clamp(c.hungerStaminaLossMax, 0f, 0.5f) * empty;
        }

        /// <summary>현재 상태(굶주림)를 반영한 비행 수치. 원본은 건드리지 않는다.</summary>
        public static FlightParams FlightParamsFor(FlightParams stageParams, DragonState s, CareSettings c)
        {
            var p = stageParams.Clone();
            // 배고픈 만큼 지친 채 출발한다 (배가 텅 비면 스태미나 절반)
            p.hungerStaminaLoss = HungerStaminaLoss(s, c);
            if (IsStarving(s)) p.flapLift *= c.starvingFlapLiftMultiplier;
            if (s.injured)
            {
                // 다친 몸: 달리기가 느려 도약이 약하고, 날아도 속도가 안 난다
                p.runTapAccel *= c.injuredRunMultiplier;
                p.runMaxSpeed *= c.injuredRunMultiplier;
                p.launchSpeed *= c.injuredSpeedMultiplier;
                p.launchMaxSpeed *= c.injuredSpeedMultiplier;
                p.maxSpeed *= c.injuredSpeedMultiplier;
                p.flapThrust *= c.injuredSpeedMultiplier;
            }
            return p;
        }

        /// <summary>성체 모습에 따라 더해지는 능력치 (먹어 온 먹이가 몸을 만든다)</summary>
        public static DragonStats FormStatBonus(DragonForm form) => form switch
        {
            // 고기: 힘과 공격력
            DragonForm.Hunter => new DragonStats { strength = 15f, stamina = 0f, health = 10f, attack = 10f },
            // 물고기: 지구력
            DragonForm.Tide => new DragonStats { strength = 0f, stamina = 50f, health = 10f, attack = 0f },
            // 불: 공격력
            DragonForm.Ember => new DragonStats { strength = 5f, stamina = 0f, health = 0f, attack = 12f },
            // 바람: 지구력과 몸놀림
            DragonForm.Grove => new DragonStats { strength = 5f, stamina = 35f, health = 20f, attack = 0f },
            // 빛: 튼튼한 몸
            DragonForm.Radiant => new DragonStats { strength = 5f, stamina = 15f, health = 45f, attack = 2f },
            // 어둠: 힘과 공격력
            DragonForm.Umbra => new DragonStats { strength = 10f, stamina = 5f, health = 5f, attack = 15f },
            // 골고루: 조금씩 다
            DragonForm.Prism => new DragonStats { strength = 6f, stamina = 15f, health = 15f, attack = 4f },
            _ => new DragonStats { strength = 0f, stamina = 0f, health = 0f, attack = 0f },
        };

        /// <summary>이 드래곤의 능력치 = 성장 단계 기본값 + 성체 모습 보너스</summary>
        public static DragonStats StatsFor(DragonStats stageStats, DragonState s)
            => s != null && s.stage == GrowthStage.Adult ? stageStats + FormStatBonus(s.form) : stageStats.Clone();

        public static string StageName(GrowthStage stage) => stage switch
        {
            GrowthStage.Hatchling => "해츨링",
            GrowthStage.Juvenile => "드레이크",
            _ => "드래곤"
        };
    }
}
