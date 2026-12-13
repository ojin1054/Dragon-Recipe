using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Farm;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Skills;
using DragonRecipe.Tribes;
using UnityEngine;

namespace DragonRecipe.Upgrades
{
    public enum UpgradeStatus
    {
        /// <summary>앞 단계를 아직 안 배움</summary>
        Locked,
        /// <summary>앞 단계는 배웠지만 성장 단계·종족 호감도가 모자람</summary>
        Gated,
        /// <summary>갈림길에서 다른 쪽을 골랐음</summary>
        Excluded,
        /// <summary>값만 치르면 배울 수 있음</summary>
        Available,
        /// <summary>배웠고 효과가 켜져 있음</summary>
        Owned,
        /// <summary>배웠지만 그 종족과 사이가 틀어져 효과가 잠듦</summary>
        Dormant
    }

    /// <summary>배운 업그레이드를 모두 더한 효과</summary>
    public class UpgradeBonus
    {
        public readonly List<BuffEffect> flight = new List<BuffEffect>();
        public int orbCharges;
        public float orbCooldown = 1f;
        public float orbBurst = 1f;
        public float breathRange = 1f;
        public float breathCost = 1f;
        public float skillDamage = 1f;
        public float skillDuration = 1f;
        public int storageSlots;
        public int combineSlots;
        public float hungerDecay = 1f;
        /// <summary>드래곤의 인기척 (동물이 알아채는 거리 배율)</summary>
        public float preyAwareness = 1f;
        /// <summary>드래곤 피어: 동물·유닛의 움직임 속도 배율</summary>
        public float fearSpeed = 1f;
        /// <summary>속도 고리를 지날 때 붙는 추가 속도 (m/s). 0이면 고리가 없다</summary>
        public float ringBoost;
        /// <summary>세워지는 바람 고리 수: 바람 고리 업그레이드를 배운 횟수(레벨 합)만큼, 많아야 네 개 (동서남북)</summary>
        public int ringCount;
        /// <summary>천리안: 둥지에서 지정할 수 있는 동물 수 (0 = 천리안 없음)</summary>
        public int watchSlots;
        /// <summary>천리안: 희귀 동물 표시</summary>
        public bool seeRare;
        /// <summary>천리안: 침입자 표시</summary>
        public bool seeRaiders;
        /// <summary>다친 채 돌아왔을 때 낫는 확률 (생명의 둥지, 레벨마다 더함)</summary>
        public float healChance;
        /// <summary>텃밭 식물이 자라는 시간 배율</summary>
        public float gardenGrowth = 1f;
        /// <summary>텃밭 희귀 확률에 더하는 값</summary>
        public float gardenRare;
        /// <summary>조합 시간 배율</summary>
        public float combineTime = 1f;
        /// <summary>날개 돌풍이 끌어오는 거리 (m, 0 = 없음)</summary>
        public float gustReach;
        /// <summary>그림자 덮치기: 그림자가 덮은 동물이 얼어붙을 확률 0~1</summary>
        public float shadowFreeze;
        /// <summary>비행 맵 야생 동물 수 배율</summary>
        public float preyCount = 1f;
        /// <summary>야생 동물이 희귀로 나올 확률 배율</summary>
        public float preyRare = 1f;
        /// <summary>두 쌍의 날개: 뒷날개 한 쌍이 보인다</summary>
        public bool extraWings;
        /// <summary>칼날 꼬리깃: 꼬리 끝 칼날 지느러미가 보인다</summary>
        public bool bladeFin;
        /// <summary>회오리 날개끝: 날개 끝 띠 깃이 보인다</summary>
        public bool spiralTips;
        /// <summary>정지 비행을 배웠다</summary>
        public bool hover;
        /// <summary>야생 동물 크기 배율 (먹이 양도 같은 배율)</summary>
        public float preySize = 1f;
        /// <summary>코브라 기동을 배웠다</summary>
        public bool cobra;
        /// <summary>선회 탄력 추가 속도 (m/s)</summary>
        public float turnSlingshot;
        /// <summary>둥지가 높아진 만큼 (m)</summary>
        public float nestLift;
        /// <summary>펫 둥지 칸 수 (0 = 펫을 못 기른다)</summary>
        public int petSlots;
        /// <summary>비행 기술 (두 번째 숨·튕겨 오르기·하이 G 턴·리듬 날갯짓·들판 착지·넘치는 스태미나·외골수 사냥, R-347)</summary>
        public readonly FlightTricks tricks = new FlightTricks();
        /// <summary>활공 은신: 날갯짓 없이 활공하는 동안 인기척 배율 (1 = 없음)</summary>
        public float glideStealth = 1f;
        /// <summary>급강하 위압: 굳는 시간 (초, 0 = 없음)과 범위 (m)</summary>
        public float diveFear, diveFearRadius;
        /// <summary>든든한 한 끼: 큰 먹이를 먹으면 배가 꺼지지 않는 시간 (시간, 0 = 없음)과 희귀 먹이 배율</summary>
        public float bigMealHours, bigMealRare = 1f;
        /// <summary>무르익는 들판: 비행 1분마다 늘어나는 들판 동물 비율과 상한</summary>
        public float ripenPerMinute, ripenCap;
        /// <summary>모아 쏘기: 다 모았을 때 더 커지는 폭발 비율 (0 = 없음)과 모으는 시간 배율</summary>
        public float chargeShot, chargeTime = 1f;
        /// <summary>약점 공격: 기절·잠·화상 걸린 적에게 더 주는 피해 비율</summary>
        public float weakPoint;
        /// <summary>영감: 조합이 바로 끝날 확률</summary>
        public float inspire;
        /// <summary>추적 볼트: 구체가 겨눈 대상을 따라 휘는 힘 (도/초, 0 = 곧게 날아간다)</summary>
        public float homingTurn;
        /// <summary>종족별 정기 제물 주기 (시간, 0 = 없음). Tribe 순서</summary>
        public readonly float[] offeringHours = new float[3];

        /// <summary>비행 수치에 얹는 버프 한 묶음 (FarmBuffs.Apply에 넘긴다)</summary>
        public ActiveBuff AsBuff() => new ActiveBuff { sourceId = "upgrades", effects = flight, flightsLeft = 1 };

        /// <summary>스킬 수치에 반영한 사본. 바뀌는 게 없으면 원본 그대로</summary>
        public SkillSpec Apply(SkillSpec s)
        {
            if (s == null) return null;
            bool orb = s.kind == SkillKind.Orb;
            bool any = skillDamage != 1f || skillDuration != 1f ||
                       (orb ? orbCharges != 0 || orbCooldown != 1f || orbBurst != 1f : breathRange != 1f || breathCost != 1f);
            if (!any) return s;
            var c = s.Clone();
            c.damage *= skillDamage;
            c.effectDuration *= skillDuration;
            if (orb)
            {
                c.maxCharges = Mathf.Max(1, c.maxCharges + orbCharges);
                c.cooldown *= orbCooldown;
                c.burstRadius *= orbBurst;
            }
            else
            {
                c.range *= breathRange;
                c.staminaPerSecond *= breathCost;
            }
            return c;
        }
    }

    /// <summary>업그레이드 규칙 (순수 함수 → 테스트 가능)</summary>
    public static class UpgradeLogic
    {
        public static UpgradeStatus StatusOf(UpgradeNode n, DragonState s, TribeSettings ts, IReadOnlyList<UpgradeNode> all = null)
        {
            var up = s.upgrades;
            if (up.Has(n.id)) return IsDormant(n, s, ts) ? UpgradeStatus.Dormant : UpgradeStatus.Owned;

            if (!string.IsNullOrEmpty(n.exclusiveGroup))
                foreach (var other in all ?? UpgradeCatalog.All)
                    if (other != n && other.exclusiveGroup == n.exclusiveGroup && up.Has(other.id)) return UpgradeStatus.Excluded;

            foreach (var req in n.requires)
                if (!up.Has(req)) return UpgradeStatus.Locked;

            if (s.stage < n.minStage) return UpgradeStatus.Gated;
            if (n.tribeGate && TribeLogic.Reputation(s.tribes, n.tribe) < n.minReputation) return UpgradeStatus.Gated;
            return UpgradeStatus.Available;
        }

        /// <summary>종족 업그레이드는 그 종족이 경계·적대가 되면 잠든다 (다시 사이가 풀리면 깨어남)</summary>
        public static bool IsDormant(UpgradeNode n, DragonState s, TribeSettings ts)
            => n.tribeGate && TribeLogic.StandingOf(s.tribes, n.tribe, ts) < Standing.Neutral;

        /// <summary>값으로 낼 수 있는 이 성질의 먹이 수 (흔한 먹이만. 희귀·조합 먹이는 값으로 쓰지 않는다, R-407)</summary>
        public static int CountTrait(List<StoredFood> storage, FoodTrait t)
        {
            int n = 0;
            foreach (var f in storage)
                if (Payable(f, t)) n++;
            return n;
        }

        /// <summary>이 먹이를 성질 t의 값으로 낼 수 있는가</summary>
        public static bool Payable(StoredFood f, FoodTrait t) => f != null && !f.hybrid && !f.rare && f.trait == t;

        // ───────── 배울수록 비싸진다 ─────────

        /// <summary>
        /// 수집 업그레이드: 먹이를 더 쉽게 모으게 해 주는 것 (드는 힘·짐 무게, 발톱, 인기척, 천리안, 들판, 창고, 우리, 텃밭, 조합, 제물).
        /// 효과가 모두 수집 쪽이어야 한다. 값이 오르지 않고, 배워도 다음 값을 올리지 않는다.
        /// </summary>
        public static bool IsCollection(UpgradeNode n)
        {
            if (n == null || n.effects.Count == 0) return false;
            foreach (var e in n.effects)
                if (!IsCollectionEffect(e)) return false;
            return true;
        }

        static bool IsCollectionEffect(UpgradeEffect e)
        {
            switch (e.kind)
            {
                case UpgradeEffectKind.FlightStat: return e.stat == BuffStat.CarryStrength || e.stat == BuffStat.Payload;
                case UpgradeEffectKind.StorageSlots:
                case UpgradeEffectKind.PenLevel:
                case UpgradeEffectKind.CombineSlots:
                case UpgradeEffectKind.CombineTime:
                case UpgradeEffectKind.GardenPlots:
                case UpgradeEffectKind.GardenGrowth:
                case UpgradeEffectKind.GardenRare:
                case UpgradeEffectKind.PreyAwareness:
                case UpgradeEffectKind.SnatchGust:
                case UpgradeEffectKind.ShadowFreeze:
                case UpgradeEffectKind.Clairvoyance:
                case UpgradeEffectKind.SeeRare:
                case UpgradeEffectKind.TimedOffering:
                case UpgradeEffectKind.OfferingInterval:
                case UpgradeEffectKind.PreyCount:
                case UpgradeEffectKind.PreyRare:
                case UpgradeEffectKind.SoloCarry:
                case UpgradeEffectKind.SoloCarryCount:
                case UpgradeEffectKind.GlideStealth:
                case UpgradeEffectKind.RipenField:
                case UpgradeEffectKind.RipenCap:
                case UpgradeEffectKind.Inspire:
                    return true;
                default: return false;
            }
        }

        /// <summary>지금까지 배운 강해지는 업그레이드(수집 업그레이드가 아닌 것) 수</summary>
        public static int PricedOwnedCount(UpgradeState u, IReadOnlyList<UpgradeNode> all = null)
        {
            if (u == null) return 0;
            int count = 0;
            foreach (var n in all ?? UpgradeCatalog.All)
                if (u.Has(n.id) && !IsCollection(n)) count++;
            return count;
        }

        /// <summary>스킬 가지에서 배운 레벨 합</summary>
        public static int SkillLevelsOwned(UpgradeState u, IReadOnlyList<UpgradeNode> all = null)
        {
            if (u == null) return 0;
            int count = 0;
            foreach (var n in all ?? UpgradeCatalog.All)
                if (n.branch == UpgradeBranch.Skill) count += u.Level(n.id);
            return count;
        }

        /// <summary>
        /// 이 업그레이드의 성질 값 배율 (수집 업그레이드는 늘 1).
        /// 스킬 가지는 스킬 가지에서 배운 레벨마다 SkillCostRisePerLevel이 더 곱해진다 (R-407)
        /// </summary>
        public static float CostScale(UpgradeNode n, UpgradeState u, IReadOnlyList<UpgradeNode> all = null)
        {
            if (IsCollection(n)) return 1f;
            float scale = 1f + UpgradeCatalog.CostRisePerUpgrade * PricedOwnedCount(u, all);
            if (n != null && n.branch == UpgradeBranch.Skill)
                scale *= 1f + UpgradeCatalog.SkillCostRisePerLevel * SkillLevelsOwned(u, all);
            return scale;
        }

        /// <summary>배율을 얹은 성질 값 (반올림, 원래 값보다 작아지지 않음)</summary>
        public static int ScaledCount(int count, float scale) => Mathf.Max(count, Mathf.RoundToInt(count * scale));

        // ───────── 여러 번 배우기 ─────────

        /// <summary>배운 레벨 (0 = 안 배움)</summary>
        public static int LevelOf(UpgradeNode n, UpgradeState u) => n == null || u == null ? 0 : u.Level(n.id);

        /// <summary>끝 레벨까지 배웠다</summary>
        public static bool IsMaxed(UpgradeNode n, UpgradeState u) => LevelOf(n, u) >= Mathf.Max(1, n.maxLevel);

        /// <summary>
        /// 지금 성장 단계에서 올릴 수 있는 레벨 상한. 스킬 가지만 단계마다 막힌다 (해츨링 1 · 드레이크 2 · 드래곤 3, R-407)
        /// </summary>
        public static int LevelCap(UpgradeNode n, GrowthStage stage)
        {
            int max = Mathf.Max(1, n.maxLevel);
            if (n.branch != UpgradeBranch.Skill) return max;
            var caps = UpgradeCatalog.SkillLevelCapByStage;
            return Mathf.Min(max, caps[Mathf.Clamp((int)stage, 0, caps.Length - 1)]);
        }

        /// <summary>배웠고 끝 레벨은 아닌데, 성장 단계 상한에 막혀 지금은 더 못 올린다</summary>
        public static bool IsStageCapped(UpgradeNode n, DragonState s)
            => n != null && s.upgrades.Has(n.id) && !IsMaxed(n, s.upgrades) && LevelOf(n, s.upgrades) >= LevelCap(n, s.stage);

        /// <summary>이미 배웠고 레벨을 더 올릴 수 있다 (잠든 종족 업그레이드, 성장 단계 상한에 막힌 스킬은 못 올림)</summary>
        public static bool CanLevelUp(UpgradeNode n, DragonState s, TribeSettings ts)
            => n != null && s.upgrades.Has(n.id) && !IsMaxed(n, s.upgrades) && !IsDormant(n, s, ts) && !IsStageCapped(n, s);

        /// <summary>지금 (값만 치르면) 배우거나 레벨을 올릴 수 있다</summary>
        public static bool IsOpen(UpgradeNode n, DragonState s, TribeSettings ts)
            => n != null && (StatusOf(n, s, ts) == UpgradeStatus.Available || CanLevelUp(n, s, ts));

        /// <summary>레벨 level(0부터)을 배울 때의 성질 값 배율. 한 번만 배우는 노드는 늘 1</summary>
        public static float LevelCostScale(UpgradeNode n, int level)
            => n == null || n.maxLevel <= 1 ? 1f : UpgradeCatalog.LevelCostBase + UpgradeCatalog.LevelCostStep * Mathf.Max(0, level);

        /// <summary>레벨 배율을 얹은 성질 값 (최소 1)</summary>
        public static int LevelCount(UpgradeNode n, int count, int level)
            => n == null || n.maxLevel <= 1 ? count : Mathf.Max(1, Mathf.RoundToInt(count * LevelCostScale(n, level)));

        /// <summary>
        /// 예전 저장(한 번만 배우던 때)을 옮긴다: 배운 노드를 끝 레벨로 올려 예전 효과를 그대로 지닌다. 옮겼으면 true
        /// </summary>
        public static bool MigrateLevels(UpgradeState u, IReadOnlyList<UpgradeNode> all = null)
        {
            if (u == null || u.levelsMigrated) return false;
            u.owned ??= new List<string>();
            foreach (var n in all ?? UpgradeCatalog.All)
            {
                if (n.maxLevel <= 1 || !u.Has(n.id)) continue;
                for (int l = u.Level(n.id); l < n.maxLevel; l++) u.owned.Add(n.id);
            }
            u.levelsMigrated = true;
            return true;
        }

        /// <summary>지금 내야 하는 이 성질 값의 수 (다음 레벨 값)</summary>
        public static int CostNow(UpgradeNode n, UpgradeCost c, DragonState s)
            => ScaledCount(LevelCount(n, c.count, LevelOf(n, s?.upgrades)), CostScale(n, s?.upgrades));

        /// <summary>
        /// 값으로 낼 창고 칸 번호들. 못 내면 null.
        /// 흔한 먹이만 낸다 (포만도 낮은 것 먼저). 희귀 먹이는 모자라도 대신 내지 않는다 (R-407).
        /// costScale = 성질 값 배율 (CostScale). level = 배우려는 레벨 (0부터)
        /// </summary>
        public static List<int> PickPayment(UpgradeNode n, List<StoredFood> storage, float costScale = 1f, int level = 0)
        {
            var picked = new List<int>();
            foreach (var cost in n.costs)
            {
                int need = ScaledCount(LevelCount(n, cost.count, level), costScale);
                for (int k = 0; k < need; k++)
                {
                    int best = -1;
                    for (int i = 0; i < storage.Count; i++)
                    {
                        var f = storage[i];
                        if (!Payable(f, cost.trait) || picked.Contains(i)) continue;
                        if (best < 0 || f.satiety < storage[best].satiety) best = i;
                    }
                    if (best < 0) return null;
                    picked.Add(best);
                }
            }
            return picked;
        }

        public static bool CanAfford(UpgradeNode n, List<StoredFood> storage, float costScale = 1f, int level = 0) => PickPayment(n, storage, costScale, level) != null;

        /// <summary>지금 값(배울수록 오른 값, 다음 레벨 값)을 낼 수 있는가</summary>
        public static bool CanAfford(UpgradeNode n, DragonState s) => CanAfford(n, s.storage, CostScale(n, s.upgrades), LevelOf(n, s.upgrades));

        public static bool CanBuy(UpgradeNode n, DragonState s, TribeSettings ts)
            => IsOpen(n, s, ts) && CanAfford(n, s);

        /// <summary>값을 치르고 배운다(또는 레벨을 올린다). 우리 확장·조합 슬롯은 이때 농장에 바로 반영. free = 값 없이 (개발자 치트)</summary>
        public static bool Buy(UpgradeNode n, DragonState s, TribeSettings ts, bool free = false)
        {
            if (!IsOpen(n, s, ts)) return false;
            if (!free)
            {
                var pay = PickPayment(n, s.storage, CostScale(n, s.upgrades), LevelOf(n, s.upgrades));
                if (pay == null) return false;
                pay.Sort();
                for (int i = pay.Count - 1; i >= 0; i--) s.storage.RemoveAt(pay[i]);
            }
            int level = s.upgrades.Level(n.id); // 이번에 배우는 레벨 (0부터)
            s.upgrades.owned.Add(n.id);
            foreach (var e in n.effects)
            {
                if (!e.AppliesAt(level)) continue;
                if (e.kind == UpgradeEffectKind.PenLevel) s.farm.penUpgradeLevel += Mathf.RoundToInt(e.value);
                else if (e.kind == UpgradeEffectKind.CombineSlots) s.farm.bonusCombineSlots += Mathf.RoundToInt(e.value);
                else if (e.kind == UpgradeEffectKind.GardenPlots) s.farm.bonusGardenPlots += Mathf.RoundToInt(e.value);
            }
            return true;
        }

        /// <summary>지금 켜져 있는 업그레이드를 모두 더한다 (잠든 종족 업그레이드는 빠짐)</summary>
        public static UpgradeBonus BonusOf(DragonState s, TribeSettings ts, IReadOnlyList<UpgradeNode> all = null)
        {
            var b = new UpgradeBonus();
            if (s == null || s.upgrades == null) return b;
            var interval = new[] { 1f, 1f, 1f };
            foreach (var n in all ?? UpgradeCatalog.All)
            {
                if (!s.upgrades.Has(n.id) || IsDormant(n, s, ts)) continue;
                int levels = Mathf.Clamp(s.upgrades.Level(n.id), 1, Mathf.Max(1, n.maxLevel));
                for (int lv = 0; lv < levels; lv++)
                foreach (var e in n.effects)
                {
                    if (!e.AppliesAt(lv)) continue; // 그 레벨에만 붙는 효과 (R-288)
                    switch (e.kind)
                    {
                        case UpgradeEffectKind.FlightStat: b.flight.Add(new BuffEffect { stat = e.stat, multiplier = e.value }); break;
                        case UpgradeEffectKind.OrbCharges: b.orbCharges += Mathf.RoundToInt(e.value); break;
                        case UpgradeEffectKind.OrbCooldown: b.orbCooldown *= e.value; break;
                        case UpgradeEffectKind.OrbBurst: b.orbBurst *= e.value; break;
                        case UpgradeEffectKind.BreathRange: b.breathRange *= e.value; break;
                        case UpgradeEffectKind.BreathCost: b.breathCost *= e.value; break;
                        case UpgradeEffectKind.SkillDamage: b.skillDamage *= e.value; break;
                        case UpgradeEffectKind.SkillDuration: b.skillDuration *= e.value; break;
                        case UpgradeEffectKind.StorageSlots: b.storageSlots += Mathf.RoundToInt(e.value); break;
                        case UpgradeEffectKind.HungerDecay: b.hungerDecay *= e.value; break;
                        case UpgradeEffectKind.PreyAwareness: b.preyAwareness *= e.value; break;
                        case UpgradeEffectKind.Fear: b.fearSpeed *= e.value; break;
                        case UpgradeEffectKind.SpeedRings: b.ringBoost += e.value; b.ringCount++; break;
                        case UpgradeEffectKind.HealOnReturn: b.healChance += e.value; break;
                        case UpgradeEffectKind.GardenGrowth: b.gardenGrowth *= e.value; break;
                        case UpgradeEffectKind.GardenRare: b.gardenRare += e.value; break;
                        case UpgradeEffectKind.CombineTime: b.combineTime *= e.value; break;
                        case UpgradeEffectKind.SnatchGust: b.gustReach += e.value; break;
                        case UpgradeEffectKind.ShadowFreeze: b.shadowFreeze = Mathf.Clamp01(b.shadowFreeze + e.value); break;
                        case UpgradeEffectKind.PreyCount: b.preyCount *= e.value; break;
                        case UpgradeEffectKind.PreyRare: b.preyRare *= e.value; break;
                        case UpgradeEffectKind.Hover: b.hover = true; break;
                        case UpgradeEffectKind.PreySize: b.preySize *= e.value; break;
                        case UpgradeEffectKind.Cobra: b.cobra = true; break;
                        case UpgradeEffectKind.TurnSlingshot: b.turnSlingshot += e.value; break;
                        case UpgradeEffectKind.SecondWind: b.tricks.secondWind += e.value; break;
                        case UpgradeEffectKind.SecondWindCount: b.tricks.secondWindCount += Mathf.RoundToInt(e.value); break;
                        case UpgradeEffectKind.GroundBounce: b.tricks.bounceCooldown = b.tricks.bounceCooldown > 0f ? Mathf.Min(b.tricks.bounceCooldown, e.value) : e.value; break;
                        case UpgradeEffectKind.BounceKeep: b.tricks.bounceKeep = Mathf.Max(b.tricks.bounceKeep, e.value); break;
                        case UpgradeEffectKind.HighGPitchBonus: b.tricks.highGPitchBonus += e.value; break;
                        case UpgradeEffectKind.HighGHandling: b.tricks.highGHandling = true; break;
                        case UpgradeEffectKind.RhythmFlap:
                            int chain = Mathf.Max(1, Mathf.RoundToInt(e.value));
                            b.tricks.rhythmChain = b.tricks.rhythmChain > 0 ? Mathf.Min(b.tricks.rhythmChain, chain) : chain;
                            break;
                        case UpgradeEffectKind.RhythmPower: b.tricks.rhythmPower *= e.value; break;
                        case UpgradeEffectKind.Reflight: b.tricks.reflights += Mathf.RoundToInt(e.value); break;
                        case UpgradeEffectKind.GroundRest: b.tricks.groundRest += e.value; break;
                        case UpgradeEffectKind.LaunchOverflow: b.tricks.launchOverflow += e.value; break;
                        case UpgradeEffectKind.LaunchBoost: b.tricks.launchBoost += e.value; break;
                        case UpgradeEffectKind.SoloCarry: b.tricks.soloCarry += e.value; break;
                        case UpgradeEffectKind.SoloCarryCount: b.tricks.soloCarryCount += Mathf.RoundToInt(e.value); break;
                        case UpgradeEffectKind.GlideStealth: b.glideStealth *= e.value; break;
                        case UpgradeEffectKind.DiveFear: b.diveFear += e.value; break;
                        case UpgradeEffectKind.DiveFearRadius: b.diveFearRadius += e.value; break;
                        case UpgradeEffectKind.BigMeal: b.bigMealHours += e.value; break;
                        case UpgradeEffectKind.BigMealRare: b.bigMealRare *= e.value; break;
                        case UpgradeEffectKind.RipenField: b.ripenPerMinute += e.value; break;
                        case UpgradeEffectKind.RipenCap: b.ripenCap += e.value; break;
                        case UpgradeEffectKind.ChargeShot: b.chargeShot += e.value; break;
                        case UpgradeEffectKind.ChargeTime: b.chargeTime *= e.value; break;
                        case UpgradeEffectKind.WeakPoint: b.weakPoint += e.value; break;
                        case UpgradeEffectKind.Inspire: b.inspire = Mathf.Clamp01(b.inspire + e.value); break;
                        case UpgradeEffectKind.HomingBolt: b.homingTurn = Mathf.Max(b.homingTurn, e.value); break;
                        case UpgradeEffectKind.ExtraWings: b.extraWings = true; break;
                        case UpgradeEffectKind.BladeFin: b.bladeFin = true; break;
                        case UpgradeEffectKind.SpiralTips: b.spiralTips = true; break;
                        case UpgradeEffectKind.NestHeight: b.nestLift += e.value; break;
                        case UpgradeEffectKind.PetNest: b.petSlots += Mathf.RoundToInt(e.value); break;
                        case UpgradeEffectKind.Clairvoyance: b.watchSlots += Mathf.RoundToInt(e.value); break;
                        case UpgradeEffectKind.SeeRare: b.seeRare = true; break;
                        case UpgradeEffectKind.SeeRaiders: b.seeRaiders = true; break;
                        case UpgradeEffectKind.TimedOffering: b.offeringHours[(int)n.tribe] = e.value; break;
                        case UpgradeEffectKind.OfferingInterval: interval[(int)n.tribe] *= e.value; break;
                        // PenLevel, CombineSlots: 살 때 농장 상태에 이미 반영됨
                    }
                }
            }
            for (int i = 0; i < interval.Length; i++) b.offeringHours[i] *= interval[i];
            return b;
        }

        /// <summary>
        /// 정기 제물: 주기가 지난 만큼 그 종족의 제물을 제단에 올린다 (게임을 꺼 둔 동안도 쌓임). 올린 개수를 돌려준다.
        /// 제단이 가득 차면 거기서 멈추고, 자리가 날 때부터 다시 센다.
        /// </summary>
        /// <summary>
        /// 천리안 지정을 켜고 끈다. 이미 지정한 동물이면 풀고, 칸이 다 찼으면 가장 오래된 지정을 밀어낸다.
        /// 돌려주는 값 = 이제 지정되어 있는지
        /// </summary>
        public static bool ToggleWatch(UpgradeState u, string foodId, int slots)
        {
            if (u == null || string.IsNullOrEmpty(foodId)) return false;
            u.watched ??= new List<string>();
            if (u.watched.Remove(foodId)) return false;
            if (slots <= 0) return false;
            while (u.watched.Count >= slots) u.watched.RemoveAt(0);
            u.watched.Add(foodId);
            return true;
        }

        /// <summary>slot번째 칸(펫말)에 지정된 먹이 id (없으면 빈 문자열)</summary>
        public static string WatchAt(UpgradeState u, int slot)
        {
            if (u?.watched == null || slot < 0 || slot >= u.watched.Count) return "";
            return u.watched[slot] ?? "";
        }

        /// <summary>
        /// slot번째 칸(펫말)에 목표 동물을 정한다. foodId가 비었거나 이미 그 칸의 동물이면 그 칸을 비운다.
        /// 같은 동물이 다른 칸에 있었으면 그 칸은 비워진다 (한 동물은 한 칸에만). 이제 그 칸에 지정되어 있으면 true
        /// </summary>
        public static bool SetWatch(UpgradeState u, int slot, string foodId, int slots)
        {
            if (u == null || slot < 0 || slot >= slots) return false;
            u.watched ??= new List<string>();
            while (u.watched.Count < slots) u.watched.Add("");
            foodId ??= "";
            if (foodId.Length == 0 || u.watched[slot] == foodId)
            {
                u.watched[slot] = "";
                return false;
            }
            for (int i = 0; i < u.watched.Count; i++)
                if (u.watched[i] == foodId) u.watched[i] = "";
            u.watched[slot] = foodId;
            return true;
        }

        /// <summary>목표 동물로 고를 수 있는지: 한 번이라도 잡아 도감에 모은 동물만 (R-361)</summary>
        public static bool CanWatch(DragonState s, string foodId)
            => s != null && !string.IsNullOrEmpty(foodId) && (s.Codex(foodId)?.caught ?? 0) > 0;

        /// <summary>
        /// 아직 잡아 본 적 없는 동물이 펫말에 걸려 있으면 비운다 (R-361 전에 고른 것).
        /// 칸 자리는 그대로 두고 빈 문자열로. 하나라도 비웠으면 true
        /// </summary>
        public static bool DropUnseenWatches(DragonState s)
        {
            var w = s?.upgrades?.watched;
            if (w == null) return false;
            bool changed = false;
            for (int i = 0; i < w.Count; i++)
                if (!string.IsNullOrEmpty(w[i]) && !CanWatch(s, w[i])) { w[i] = ""; changed = true; }
            return changed;
        }

        /// <summary>지금 천리안으로 보이는 동물인지 (칸이 줄었으면 최근에 지정한 것부터 칸 수만큼)</summary>
        public static bool IsWatched(UpgradeState u, string foodId, int slots)
        {
            if (u?.watched == null || slots <= 0 || string.IsNullOrEmpty(foodId)) return false;
            int i = u.watched.LastIndexOf(foodId);
            return i >= 0 && i >= u.watched.Count - slots;
        }

        public static int TickOfferings(DragonState s, TribeSettings ts, UpgradeBonus bonus, System.DateTime nowUtc)
        {
            if (s == null || s.upgrades == null || s.tribes == null || bonus == null) return 0;
            var since = s.upgrades.offeringSince ??= new List<long>();
            while (since.Count < bonus.offeringHours.Length) since.Add(0);
            s.tribes.altar ??= new List<Offering>();
            int added = 0;
            for (int i = 0; i < bonus.offeringHours.Length; i++)
            {
                float hours = bonus.offeringHours[i];
                if (hours <= 0f)
                {
                    since[i] = 0; // 꺼져 있는 동안은 세지 않는다 (다시 켜지면 그때부터)
                    continue;
                }
                if (since[i] <= 0 || since[i] > nowUtc.Ticks)
                {
                    since[i] = nowUtc.Ticks;
                    continue;
                }
                long step = System.TimeSpan.FromHours(hours).Ticks;
                if (step <= 0) continue;
                while (nowUtc.Ticks - since[i] >= step)
                {
                    if (s.tribes.altar.Count >= ts.altarCapacity)
                    {
                        since[i] = nowUtc.Ticks;
                        break;
                    }
                    var t = (Tribe)i;
                    s.tribes.altar.Add(new Offering { from = t, foodId = ts.OfferingFood(t), rare = false });
                    since[i] += step;
                    added++;
                }
            }
            return added;
        }

        /// <summary>지금 바로 배울 수 있는 업그레이드 수 (여는 버튼의 알림 점)</summary>
        public static int BuyableCount(DragonState s, TribeSettings ts, bool free = false)
        {
            int n = 0;
            foreach (var node in UpgradeCatalog.All)
                if (free ? IsOpen(node, s, ts) : CanBuy(node, s, ts)) n++;
            return n;
        }
    }
}
