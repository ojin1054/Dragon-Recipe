using System;
using System.Collections.Generic;
using DragonRecipe.Farm;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Tribes;
using UnityEngine;

namespace DragonRecipe.Upgrades
{
    /// <summary>업그레이드 트리의 큰 가지</summary>
    public enum UpgradeBranch
    {
        Flight,
        Skill,
        Nest,
        Tribe,
        /// <summary>먹이: 사냥 · 드는 힘</summary>
        Hunt
    }

    public enum UpgradeEffectKind
    {
        /// <summary>비행 수치 배율 (stat, value)</summary>
        FlightStat,
        /// <summary>구체 충전 수 + value</summary>
        OrbCharges,
        /// <summary>구체 재충전 시간 배율</summary>
        OrbCooldown,
        /// <summary>구체 폭발 반경 배율</summary>
        OrbBurst,
        /// <summary>브레스 거리 배율</summary>
        BreathRange,
        /// <summary>브레스 스태미나 소모 배율</summary>
        BreathCost,
        /// <summary>구체·브레스 피해 배율</summary>
        SkillDamage,
        /// <summary>구체·브레스 효과 지속 시간 배율</summary>
        SkillDuration,
        /// <summary>먹이 창고 칸 + value</summary>
        StorageSlots,
        /// <summary>우리 한 단계 확장 (살 때 한 번 적용)</summary>
        PenLevel,
        /// <summary>조합 슬롯 + value</summary>
        CombineSlots,
        /// <summary>허기가 줄어드는 속도 배율</summary>
        HungerDecay,
        /// <summary>드래곤의 인기척: 동물이 드래곤을 알아채는 거리 배율</summary>
        PreyAwareness,
        /// <summary>다쳐도 둥지에 돌아오면 value 확률로 낫는다 (레벨마다 더함)</summary>
        HealOnReturn,
        /// <summary>그 종족이 value 시간마다 제물을 하나 바친다 (노드의 tribe)</summary>
        TimedOffering,
        /// <summary>그 종족의 제물 주기 배율 (노드의 tribe)</summary>
        OfferingInterval,
        /// <summary>드래곤 피어: 동물·유닛의 움직임 속도 배율</summary>
        Fear,
        /// <summary>바람 고리: 배울 때마다(레벨마다) 비행 맵에 속도 고리가 하나씩 더 생긴다 (북 · 동 · 서 · 남 순서). value = 고리를 지날 때 붙는 추가 속도 (m/s, 더한다)</summary>
        SpeedRings,
        /// <summary>천리안: 둥지에서 지정할 수 있는 동물 수 (value만큼 늘어난다). 지정한 동물은 비행 중 멀리서도 보인다</summary>
        Clairvoyance,
        /// <summary>천리안: 희귀 동물도 표시한다</summary>
        SeeRare,
        /// <summary>천리안: 쳐들어온 침입자도 표시한다</summary>
        SeeRaiders,
        /// <summary>텃밭 칸 + value (살 때 한 번 적용)</summary>
        GardenPlots,
        /// <summary>텃밭 식물이 자라는 시간 배율</summary>
        GardenGrowth,
        /// <summary>텃밭에서 희귀 식물이 열릴 확률 + value</summary>
        GardenRare,
        /// <summary>조합에 걸리는 시간 배율</summary>
        CombineTime,
        /// <summary>날개 돌풍: 낚아챌 때 이만큼(m) 더 먼 동물까지 발 아래로 끌어온다 (여러 개면 더한다)</summary>
        SnatchGust,
        /// <summary>그림자 덮치기: 드래곤 그림자가 덮은 동물이 얼어붙을 확률 + value</summary>
        ShadowFreeze,
        /// <summary>비행 맵에 나오는 야생 동물 수 배율</summary>
        PreyCount,
        /// <summary>야생 동물이 희귀로 나올 확률 배율</summary>
        PreyRare,
        /// <summary>정지 비행: 날갯짓을 꾹 누르면 제자리에 떠 있는다</summary>
        Hover,
        /// <summary>둥지 높이 + value (m, 레벨마다 더한다). 더 높은 데서 날아오른다</summary>
        NestHeight,
        /// <summary>펫 둥지 칸 + value. 기절시킨 하늘 동물을 데려와 기른다</summary>
        PetNest
    }

    [Serializable]
    public class UpgradeEffect
    {
        public UpgradeEffectKind kind;
        public BuffStat stat;
        public float value = 1f;
    }

    /// <summary>값: 창고에서 이 성질의 먹이를 count개 낸다</summary>
    [Serializable]
    public class UpgradeCost
    {
        public FoodTrait trait;
        public int count;
    }

    /// <summary>트리의 업그레이드 하나</summary>
    [Serializable]
    public class UpgradeNode
    {
        public string id;
        public string name;
        public string desc;
        public UpgradeBranch branch;
        /// <summary>UIIconSet의 필드 이름</summary>
        public string icon = "star";
        /// <summary>쓰지 않음: 화면 자리는 UpgradeLayout이 트리 모양에서 계산한다</summary>
        public Vector2 pos;
        /// <summary>종족 줄기의 단계 (1~3). 0이면 보통 노드</summary>
        public int tier;

        /// <summary>먼저 배워야 하는 업그레이드 (모두)</summary>
        public string[] requires = Array.Empty<string>();
        /// <summary>같은 묶음에서는 하나만 배울 수 있다 (갈림길)</summary>
        public string exclusiveGroup;

        public List<UpgradeCost> costs = new List<UpgradeCost>();
        /// <summary>성질과 상관없이 희귀 먹이를 이만큼 더 낸다</summary>
        public int rareCost;

        /// <summary>이 성장 단계부터 배울 수 있다</summary>
        public GrowthStage minStage = GrowthStage.Hatchling;
        /// <summary>종족 호감도를 채워야 배울 수 있고, 사이가 틀어지면(경계 이하) 잠든다</summary>
        public bool tribeGate;
        public Tribe tribe;
        /// <summary>배우는 데 필요한 그 종족의 호감도 (종족 줄기는 깊이에 따라 자동으로 정해진다)</summary>
        public float minReputation;

        /// <summary>
        /// 몇 번까지 배울 수 있는지 (1 = 한 번). 효과는 레벨마다 한 번씩 더 붙는다 (desc는 한 레벨의 효과).
        /// 첫 레벨을 배우면 다음 노드가 열린다
        /// </summary>
        public int maxLevel = 1;

        public List<UpgradeEffect> effects = new List<UpgradeEffect>();
    }

    /// <summary>배운 업그레이드 (DragonState에 저장. 새 알을 부화시켜도 이어진다)</summary>
    [Serializable]
    public class UpgradeState
    {
        public List<string> owned = new List<string>();
        /// <summary>종족별로 다음 정기 제물을 세기 시작한 시각 (UTC ticks, 0 = 아직 안 셈). Tribe 순서</summary>
        public List<long> offeringSince = new List<long>();
        /// <summary>천리안으로 지정한 먹이 id (오래된 것부터). 지정 칸보다 많으면 최근 것만 쓴다</summary>
        public List<string> watched = new List<string>();
        /// <summary>
        /// 여러 번 배우는 업그레이드가 생기기 전 저장이면 false. 불러올 때 예전에 배운 것을 끝 레벨로 올려 준다
        /// (예전 한 번의 효과 = 지금 끝 레벨의 효과)
        /// </summary>
        public bool levelsMigrated;

        /// <summary>배운 적이 있다 (레벨 1 이상)</summary>
        public bool Has(string id) => owned.Contains(id);

        /// <summary>몇 레벨까지 배웠는지 (owned에 같은 id가 레벨 수만큼 들어 있다)</summary>
        public int Level(string id)
        {
            int n = 0;
            foreach (var o in owned)
                if (o == id) n++;
            return n;
        }
    }

    /// <summary>업그레이드 트리 전체. 수치는 여기서 고친다</summary>
    public static class UpgradeCatalog
    {
        public const string SkillFinalGroup = "skill_final";

        /// <summary>
        /// 배울수록 비싸진다: 강해지는 업그레이드(수집 업그레이드가 아닌 것)를 하나 배울 때마다
        /// 다음 강해지는 업그레이드의 성질 값이 이만큼 오른다. 수집 업그레이드는 값이 오르지 않고, 배워도 다음 값을 올리지 않는다.
        /// 희귀 값은 오르지 않는다.
        /// </summary>
        public const float CostRisePerUpgrade = 0.08f;

        /// <summary>
        /// 여러 번 배우는 업그레이드의 레벨별 값 배율: 첫 레벨 = LevelCostBase, 한 레벨 오를 때마다 + LevelCostStep.
        /// (3레벨이면 0.4 · 0.6 · 0.8 = 한 번에 배우던 값의 1.8배). 희귀 값은 첫 레벨에만 낸다.
        /// 배울수록 비싸지는 값(CostRisePerUpgrade)은 노드 수로 센다 (레벨은 세지 않는다)
        /// </summary>
        public const float LevelCostBase = 0.4f, LevelCostStep = 0.2f;

        static List<UpgradeNode> _all;
        public static IReadOnlyList<UpgradeNode> All => _all ??= WithTribeReputation(Build());

        /// <summary>
        /// 종족 줄기의 필요 호감도: 줄기 첫 칸부터의 깊이별. 세 종족 모두 같다 (시작 호감도도 모두 0).
        /// 줄기 a1 · a2 · 1단 · b1 · b2 · 2단 · c1 · c2 · 3단 = 10 · 15 · 20(우호) · 30 · 35 · 40 · 50 · 55 · 60(숭배).
        /// 곁가지는 갈라져 나온 칸 바로 다음 깊이를 따른다.
        /// </summary>
        public static readonly float[] TribeReputationByDepth = { 10f, 15f, 20f, 30f, 35f, 40f, 50f, 55f, 60f };

        static List<UpgradeNode> WithTribeReputation(List<UpgradeNode> all)
        {
            var byId = new Dictionary<string, UpgradeNode>();
            foreach (var n in all) byId[n.id] = n;
            foreach (var n in all)
            {
                if (!n.tribeGate || n.branch != UpgradeBranch.Tribe) continue;
                int depth = 0;
                for (var cur = n; cur.requires.Length > 0 && byId.TryGetValue(cur.requires[0], out var parent) && parent.branch == UpgradeBranch.Tribe; cur = parent)
                    depth++;
                n.minReputation = TribeReputationByDepth[Mathf.Min(depth, TribeReputationByDepth.Length - 1)];
            }
            return all;
        }

        public static UpgradeNode Find(string id)
        {
            foreach (var n in All)
                if (n.id == id) return n;
            return null;
        }

        const FoodTrait Earth = FoodTrait.Earth, Water = FoodTrait.Water, Fire = FoodTrait.Fire, Wind = FoodTrait.Wind;

        static List<UpgradeNode> Build() => new List<UpgradeNode>
        {
            // ───────── 비행 ─────────
            N("f_glide", "넓은 비막", "활공 양력 +4%", UpgradeBranch.Flight, "wind", -560, 0)
                .Levels(3).Cost(Water, 2).Stat(BuffStat.Glide, 1.04f),
            N("f_stamina1", "단련된 폐", "최대 스태미나 +5%", UpgradeBranch.Flight, "stamina", -680, 1, "f_glide")
                .Levels(3).Cost(Earth, 2).Stat(BuffStat.MaxStamina, 1.05f),
            N("f_speed", "질풍의 날개", "속도 +4%", UpgradeBranch.Flight, "wing", -440, 1, "f_glide")
                .Levels(3).Cost(Fire, 2).Stat(BuffStat.Speed, 1.04f),
            N("f_stamina2", "무한의 폐", "최대 스태미나 +5%", UpgradeBranch.Flight, "stamina", -740, 2, "f_stamina1")
                .Levels(3).Cost(Earth, 3).Cost(Wind, 1).Stat(BuffStat.MaxStamina, 1.05f),
            N("f_regen", "되살아나는 숨", "스태미나 회복 +8%", UpgradeBranch.Flight, "sprout", -620, 2, "f_stamina1")
                .Levels(3).Cost(Wind, 3).Stat(BuffStat.StaminaRegen, 1.08f),
            N("f_agility", "채찍 꼬리", "선회 +5%", UpgradeBranch.Flight, "target", -440, 2, "f_speed")
                .Levels(3).Cost(Water, 3).Stat(BuffStat.Agility, 1.05f),
            N("f_tough", "강철 비늘", "땅에 닿을 때 피해 -7%", UpgradeBranch.Flight, "bandage", -680, 3, "f_stamina2")
                .Levels(3).Cost(Earth, 3).Cost(Fire, 2).Stat(BuffStat.DamageTaken, 0.93f),
            N("f_health", "용의 심장", "최대 체력 +7%", UpgradeBranch.Flight, "heart", -440, 3, "f_agility")
                .Levels(3).Cost(Earth, 4).Rare(1).Stat(BuffStat.MaxHealth, 1.07f),
            N("f_agility2", "폭풍 선회", "선회 +5%", UpgradeBranch.Flight, "target", 0, 0, "f_agility")
                .Levels(3).Cost(Water, 3).Cost(Fire, 1).Stat(BuffStat.Agility, 1.05f),
            // 출발: 달리기(출발 속도)와 웅크리기(뛰어오르는 높이)
            N("f_run1", "굳건한 뒷다리", "달리기 가속·출발 속도 +5%", UpgradeBranch.Flight, "wing", 0, 0, "f_glide")
                .Levels(3).Cost(Fire, 2).Cost(Earth, 1).Stat(BuffStat.Run, 1.05f),
            N("f_run2", "맹렬한 돌진", "달리기 가속·출발 속도 +5%", UpgradeBranch.Flight, "wing", 0, 0, "f_run1")
                .Levels(3).Cost(Fire, 3).Cost(Earth, 2).Rare(1).Stat(BuffStat.Run, 1.05f),
            N("f_crouch1", "웅크린 맹수", "웅크리기 5% 빠르게, 도약 각도 +5%", UpgradeBranch.Flight, "wind", 0, 0, "f_glide")
                .Levels(3).Cost(Earth, 2).Cost(Wind, 1).Stat(BuffStat.Crouch, 1.05f),
            N("f_crouch2", "천공 도약", "웅크리기 5% 빠르게, 도약 각도 +5%", UpgradeBranch.Flight, "wind", 0, 0, "f_crouch1")
                .Levels(3).Cost(Earth, 3).Cost(Wind, 2).Rare(1).Stat(BuffStat.Crouch, 1.05f),
            // 옆으로 구르기(배럴 롤): 처음엔 느리게 돌고, 배우면 빨라진다
            N("f_roll1", "소용돌이 날개", "옆으로 구르는 속도 +10%", UpgradeBranch.Flight, "wind", 0, 0, "f_agility")
                .Levels(3).Cost(Wind, 2).Cost(Water, 1).Stat(BuffStat.Roll, 1.1f),
            N("f_roll2", "용오름", "옆으로 구르는 속도 +10%", UpgradeBranch.Flight, "wind", 0, 0, "f_roll1")
                .Levels(3).Cost(Wind, 3).Cost(Water, 2).Rare(1).Stat(BuffStat.Roll, 1.1f),
            // 정지 비행: 날갯짓을 꾹 누르면 스태미나를 쓰며 제자리에 떠서 둘러보고 공격한다
            N("f_hover", "벌새의 날개", "꾹 누르는 날갯짓으로 공중에 멈춰 선다", UpgradeBranch.Flight, "wing", 0, 0, "f_stamina2")
                .Stage(GrowthStage.Juvenile).Cost(Wind, 4).Cost(Earth, 3).Rare(1).Fx(UpgradeEffectKind.Hover, 1f),
            N("f_tough2", "흑요석 비늘", "땅에 닿을 때 피해 -7%", UpgradeBranch.Flight, "bandage", 0, 0, "f_tough")
                .Levels(3).Cost(Earth, 3).Cost(Fire, 3).Stat(BuffStat.DamageTaken, 0.93f),
            N("f_thrift1", "깃털 날갯짓", "날갯짓 스태미나 소모 -4%", UpgradeBranch.Flight, "stamina", 0, 0, "f_regen")
                .Levels(3).Cost(Wind, 2).Cost(Water, 2).Stat(BuffStat.StaminaCost, 0.96f),
            N("f_thrift2", "바람의 호흡", "날갯짓 스태미나 소모 -4%", UpgradeBranch.Flight, "stamina", 0, 0, "f_thrift1")
                .Levels(3).Cost(Wind, 3).Cost(Water, 2).Stat(BuffStat.StaminaCost, 0.96f),
            // 바람 고리: 비행 맵 동서남북과 한가운데에 지나가면 빨라지는 고리가 생긴다
            N("f_rings1", "바람의 문", "속도를 올려 주는 바람 고리가 하나 생긴다", UpgradeBranch.Flight, "wind", 0, 0, "f_speed")
                .Cost(Fire, 3).Cost(Water, 2).Fx(UpgradeEffectKind.SpeedRings, 12f),
            N("f_rings2", "폭풍의 문", "바람 고리가 하나 더 생기고, 더 세게 밀어 준다 (+2 m/s)", UpgradeBranch.Flight, "wing", 0, 0, "f_rings1")
                .Levels(3).Cost(Fire, 3).Cost(Wind, 2).Rare(1).Fx(UpgradeEffectKind.SpeedRings, 2f),

            // ───────── 스킬 ─────────
            N("s_cooldown", "불씨 응축", "구체가 9% 빨리 찬다", UpgradeBranch.Skill, "clock", -120, 0)
                .Levels(3).Stage(GrowthStage.Juvenile).Cost(Fire, 2).Fx(UpgradeEffectKind.OrbCooldown, 0.91f),
            N("s_charge", "세 번째 용옥", "구체 충전 +1", UpgradeBranch.Skill, "sparkle", -200, 1, "s_cooldown")
                .Stage(GrowthStage.Juvenile).Cost(Fire, 2).Cost(Earth, 2).Fx(UpgradeEffectKind.OrbCharges, 1f),
            N("s_burst", "작열 폭발", "구체 폭발 범위 +10%", UpgradeBranch.Skill, "boom", -40, 1, "s_cooldown")
                .Levels(3).Stage(GrowthStage.Juvenile).Cost(Water, 2).Cost(Wind, 2).Fx(UpgradeEffectKind.OrbBurst, 1.1f),
            N("s_breath_range", "천리 숨결", "브레스 거리 +8%", UpgradeBranch.Skill, "flame", -200, 2, "s_charge")
                .Levels(3).Stage(GrowthStage.Adult).Cost(Fire, 3).Cost(Water, 2).Fx(UpgradeEffectKind.BreathRange, 1.08f),
            N("s_breath_cost", "고요한 숨결", "브레스 스태미나 소모 -9%", UpgradeBranch.Skill, "wind", -40, 2, "s_burst")
                .Levels(3).Stage(GrowthStage.Adult).Cost(Wind, 3).Cost(Water, 2).Fx(UpgradeEffectKind.BreathCost, 0.91f),
            // 갈림길: 둘 중 하나만
            N("s_power", "파멸의 분노", "스킬 피해 +12%", UpgradeBranch.Skill, "claw", -200, 3, "s_breath_range")
                .Levels(3).Stage(GrowthStage.Adult).Exclusive(SkillFinalGroup).Cost(Fire, 3).Rare(1).Fx(UpgradeEffectKind.SkillDamage, 1.12f),
            N("s_control", "저주의 낙인", "기절·잠·화상이 12% 오래 간다", UpgradeBranch.Skill, "star", -40, 3, "s_breath_cost")
                .Levels(3).Stage(GrowthStage.Adult).Exclusive(SkillFinalGroup).Cost(Wind, 3).Rare(1).Fx(UpgradeEffectKind.SkillDuration, 1.12f),

            // ───────── 둥지 ─────────
            N("n_storage1", "용의 보물고", "먹이 창고 +4칸", UpgradeBranch.Nest, "basket", 300, 0)
                .Cost(Wind, 2).Fx(UpgradeEffectKind.StorageSlots, 4f),
            N("n_pen1", "가축 우리", "우리가 한 단계 넓어진다", UpgradeBranch.Nest, "fence", 200, 1, "n_storage1")
                .Cost(Earth, 2).Cost(Wind, 1).Fx(UpgradeEffectKind.PenLevel, 1f),
            N("n_storage2", "거대한 보물고", "먹이 창고 +4칸", UpgradeBranch.Nest, "basket", 400, 1, "n_storage1")
                .Cost(Wind, 2).Cost(Water, 2).Fx(UpgradeEffectKind.StorageSlots, 4f),
            N("n_pen2", "용골 울타리", "우리가 한 단계 넓어진다", UpgradeBranch.Nest, "fence", 140, 2, "n_pen1")
                .Cost(Earth, 3).Cost(Wind, 2).Fx(UpgradeEffectKind.PenLevel, 1f),
            N("n_combine", "두 번째 연금솥", "조합을 하나 더 돌린다", UpgradeBranch.Nest, "potion", 260, 2, "n_pen1")
                .Cost(Fire, 2).Cost(Water, 2).Fx(UpgradeEffectKind.CombineSlots, 1f),
            N("n_combine2", "세 번째 연금솥", "조합을 하나 더 돌린다", UpgradeBranch.Nest, "potion", 260, 3, "n_combine")
                .Cost(Fire, 3).Cost(Water, 3).Fx(UpgradeEffectKind.CombineSlots, 1f),
            N("n_combine3", "네 번째 연금솥", "조합을 하나 더 돌린다", UpgradeBranch.Nest, "potion", 260, 4, "n_combine2")
                .Cost(Fire, 4).Cost(Water, 4).Rare(1).Fx(UpgradeEffectKind.CombineSlots, 1f),
            N("n_combine_fast1", "연금술사의 손", "조합이 7% 빨리 끝난다", UpgradeBranch.Nest, "clock", 320, 3, "n_combine")
                .Levels(3).Cost(Fire, 2).Cost(Wind, 2).Fx(UpgradeEffectKind.CombineTime, 0.93f),
            N("n_combine_fast2", "대연금술사의 손", "조합이 9% 더 빨리 끝난다", UpgradeBranch.Nest, "clock", 320, 4, "n_combine_fast1")
                .Levels(3).Cost(Fire, 3).Cost(Wind, 3).Rare(1).Fx(UpgradeEffectKind.CombineTime, 0.91f),
            // 펫 둥지: 하늘 동물을 공격해 기절시킨 뒤 낚아채면 데려온다. 칸 수만큼 기르고, 한 마리를 데리고 난다
            N("n_pet", "펫 둥지", "기절시킨 하늘 동물을 한 마리 더 데려와 기른다", UpgradeBranch.Nest, "egg", 200, 3, "n_pen1")
                .Levels(3).Cost(Wind, 3).Cost(Earth, 2).Fx(UpgradeEffectKind.PetNest, 1f),
            // 둥지 높이: 날아오르는 둥지(고향 절벽의 동굴, 먼 둥지의 바위산)가 그만큼 높아진다
            N("n_height", "하늘 둥지", "둥지가 8m 높아진다", UpgradeBranch.Nest, "wing", 400, 2, "n_storage1")
                .Levels(3).Cost(Earth, 3).Cost(Wind, 2).Fx(UpgradeEffectKind.NestHeight, 8f),
            N("n_hunger", "강철 위장", "배가 7% 천천히 꺼진다", UpgradeBranch.Nest, "meat", 400, 2, "n_storage2")
                .Levels(3).Cost(Earth, 2).Cost(Water, 2).Fx(UpgradeEffectKind.HungerDecay, 0.93f),
            N("n_pen3", "끝없는 목장", "우리가 한 단계 넓어진다", UpgradeBranch.Nest, "fence", 140, 3, "n_pen2")
                .Cost(Earth, 4).Cost(Wind, 3).Fx(UpgradeEffectKind.PenLevel, 1f),
            N("n_heal", "생명의 둥지", "다쳐도 둥지에 돌아오면 30% 확률로 낫는다", UpgradeBranch.Nest, "leaf", 400, 3, "n_hunger")
                .Levels(3).Cost(Wind, 4).Rare(1).Fx(UpgradeEffectKind.HealOnReturn, 0.3f),
            N("n_garden1", "비밀 텃밭", "텃밭이 한 칸 늘어난다", UpgradeBranch.Nest, "sprout", 540, 1, "n_storage1")
                .Cost(Earth, 2).Cost(Water, 1).Fx(UpgradeEffectKind.GardenPlots, 1f),
            N("n_garden2", "잿빛 거름", "텃밭 식물이 11% 빨리 자란다", UpgradeBranch.Nest, "leaf", 540, 2, "n_garden1")
                .Levels(3).Cost(Earth, 3).Cost(Water, 2).Fx(UpgradeEffectKind.GardenGrowth, 0.89f),
            N("n_garden3", "황금 정원", "텃밭이 한 칸 늘고 황금빛 열매가 더 자주 열린다", UpgradeBranch.Nest, "sprout", 540, 3, "n_garden2")
                .Cost(Earth, 4).Cost(Water, 3).Rare(1).Fx(UpgradeEffectKind.GardenPlots, 1f).Fx(UpgradeEffectKind.GardenRare, 0.1f),

            // ───────── 먹이 ─────────
            N("h_carry1", "억센 발톱", "드는 힘 +4%", UpgradeBranch.Hunt, "claw", 0, 0)
                .Levels(3).Cost(Earth, 2).Stat(BuffStat.CarryStrength, 1.04f),
            N("h_quiet1", "소리 없는 날개", "드래곤의 인기척 -4%", UpgradeBranch.Hunt, "target", 0, 0, "h_carry1")
                .Levels(3).Cost(Wind, 2).Fx(UpgradeEffectKind.PreyAwareness, 0.96f),
            N("h_carry2", "강철 다리", "드는 힘 +4%", UpgradeBranch.Hunt, "strength", 0, 0, "h_carry1")
                .Levels(3).Cost(Earth, 3).Stat(BuffStat.CarryStrength, 1.04f),
            N("h_belly", "느긋한 소화", "배가 4% 천천히 꺼진다", UpgradeBranch.Hunt, "meat", 0, 0, "h_carry1")
                .Levels(3).Cost(Water, 2).Fx(UpgradeEffectKind.HungerDecay, 0.96f),
            N("h_quiet2", "안개 장막", "드래곤의 인기척 -4%", UpgradeBranch.Hunt, "wind", 0, 0, "h_quiet1")
                .Levels(3).Cost(Wind, 3).Cost(Water, 1).Fx(UpgradeEffectKind.PreyAwareness, 0.96f),
            N("h_lift", "천둥 날갯짓", "날갯짓 상승력 +4%", UpgradeBranch.Hunt, "wing", 0, 0, "h_carry2")
                .Levels(3).Cost(Earth, 3).Cost(Fire, 1).Stat(BuffStat.FlapLift, 1.04f),
            // 날개 돌풍: 살짝 비켜 간 동물도 돌풍으로 발 아래까지 끌어와 낚아챈다 (몸은 그대로, 흙먼지가 빨려 드는 연출)
            N("h_claw1", "날개 돌풍", "낚아챌 때 돌풍이 1.2 m 더 먼 동물까지 끌어온다", UpgradeBranch.Hunt, "wind", 0, 0, "h_carry1")
                .Levels(3).Cost(Earth, 2).Cost(Fire, 1).Fx(UpgradeEffectKind.SnatchGust, 1.2f),
            // 그림자 덮치기: 그림자가 덮는 순간 확률로 얼어붙는다
            N("h_claw2", "그림자 덮치기", "드래곤 그림자에 덮인 동물이 15% 확률로 얼어붙는다", UpgradeBranch.Hunt, "target", 0, 0, "h_claw1")
                .Levels(3).Cost(Earth, 3).Cost(Fire, 2).Rare(1).Fx(UpgradeEffectKind.ShadowFreeze, 0.15f),
            N("h_carry3", "거인의 악력", "드는 힘 +5%", UpgradeBranch.Hunt, "claw", 0, 0, "h_carry2")
                .Levels(3).Cost(Earth, 4).Rare(1).Stat(BuffStat.CarryStrength, 1.05f),
            // 드래곤 피어: 동물과 유닛(주민·병사·사냥꾼·그리핀)이 겁에 질려 느려진다
            N("h_fear1", "위압의 포효", "동물·유닛의 움직임 -4%", UpgradeBranch.Hunt, "boom", 0, 0, "h_quiet1")
                .Levels(3).Cost(Fire, 2).Cost(Earth, 2).Fx(UpgradeEffectKind.Fear, 0.96f),
            N("h_fear2", "드래곤 피어", "동물·유닛의 움직임 -4%", UpgradeBranch.Hunt, "boom", 0, 0, "h_fear1")
                .Levels(3).Cost(Fire, 3).Cost(Earth, 2).Rare(1).Fx(UpgradeEffectKind.Fear, 0.96f),
            // 천리안: 둥지에서 동물을 지정해 두면 비행 중 멀리서도 빛기둥과 동물 표시로 보인다 (화면 밖이면 가장자리 화살표)
            N("h_eye1", "용의 눈", "둥지에서 지정한 동물 1종이 멀리서도 보인다", UpgradeBranch.Hunt, "target", 0, 0, "h_quiet1")
                .Cost(Wind, 2).Cost(Water, 2).Fx(UpgradeEffectKind.Clairvoyance, 1f),
            N("h_eye2", "군주룡의 눈", "지정할 수 있는 동물 +1종", UpgradeBranch.Hunt, "target", 0, 0, "h_eye1")
                .Cost(Wind, 3).Cost(Water, 2).Fx(UpgradeEffectKind.Clairvoyance, 1f),
            N("h_eye3", "제왕룡의 눈", "지정할 수 있는 동물 +1종", UpgradeBranch.Hunt, "target", 0, 0, "h_eye2")
                .Cost(Wind, 3).Cost(Water, 3).Rare(1).Fx(UpgradeEffectKind.Clairvoyance, 1f),
            N("h_eye_rare", "탐욕의 눈", "희귀 동물도 멀리서 보인다", UpgradeBranch.Hunt, "star", 0, 0, "h_eye1")
                .Cost(Fire, 2).Cost(Wind, 2).Rare(1).Fx(UpgradeEffectKind.SeeRare, 1f),
            N("h_eye_raid", "파수의 눈", "쳐들어온 침입자도 멀리서 보인다", UpgradeBranch.Hunt, "boom", 0, 0, "h_eye1")
                .Cost(Earth, 2).Cost(Fire, 2).Fx(UpgradeEffectKind.SeeRaiders, 1f),
            // 들판: 비행 맵에 동물이 더 많이, 희귀 동물이 더 자주 나온다
            N("h_herd1", "넓은 사냥터", "들판의 동물 +8%", UpgradeBranch.Hunt, "sprout", 0, 0, "h_carry1")
                .Levels(3).Cost(Earth, 2).Cost(Water, 1).Fx(UpgradeEffectKind.PreyCount, 1.08f),
            N("h_herd2", "풍요의 사냥터", "들판의 동물 +8%", UpgradeBranch.Hunt, "sprout", 0, 0, "h_herd1")
                .Levels(3).Cost(Earth, 3).Cost(Water, 2).Fx(UpgradeEffectKind.PreyCount, 1.08f),
            N("h_rare", "황금 사냥터", "희귀 동물이 15% 더 자주 나온다", UpgradeBranch.Hunt, "star", 0, 0, "h_herd1")
                .Levels(3).Cost(Fire, 2).Cost(Water, 2).Rare(1).Fx(UpgradeEffectKind.PreyRare, 1.15f),

            // ───────── 종족 ─────────
            // 종족마다 줄기 하나: 스킬 · 스킬 · 1단(제물) · 스킬 · 스킬 · 2단(시설) · 스킬 · 스킬 · 3단(드래곤 스킬), 사이사이 곁가지.
            // 줄기는 공통 트리에서 갈라져 나온다: 공통 가지의 첫 칸을 배우고 그 종족 호감도가 뚫리면,
            // 거기서 종족 줄기와 공통 가지가 나뉜다 (엘프 = 넓은 비막, 사람 = 용의 보물고, 오크 = 억센 발톱).
            // 모든 종족 노드는 필요 호감도를 채워야 배운다. 줄기를 따라 깊어질수록 높아진다 (TribeReputationByDepth).
            // 세 종족은 같은 자리의 값(먹이 수)과 효과 크기를 맞추고, 다루는 능력치는 서로 겹치지 않는다:
            //   사람 = 버티기·살림 (받는 피해, 최대 체력, 창고, 허기)
            //   오크 = 힘·지구력 (드는 힘, 날갯짓 상승력, 최대 스태미나, 날갯짓 소모)
            //   엘프 = 바람·은신 (활공, 스태미나 회복, 인기척, 속도)
            // 제물: 사람은 고르게, 오크는 드물지만 배부르게, 엘프는 자주 오지만 가볍게.

            // 사람: 갑옷 · 곳간
            T("th_a1", "덧댄 가죽", "땅에 닿을 때 피해 -5%", Tribe.Human, "bandage", "n_storage1").Cost(Earth, 1).Stat(BuffStat.DamageTaken, 0.95f),
            T("th_a2", "곡식 자루", "먹이 창고 +2칸", Tribe.Human, "basket", "th_a1").Cost(Wind, 2).Fx(UpgradeEffectKind.StorageSlots, 2f),
            T("th_s1", "건초 더미", "배가 5% 천천히 꺼진다", Tribe.Human, "sprout", "th_a1").Cost(Wind, 2).Fx(UpgradeEffectKind.HungerDecay, 0.95f),
            T("th_t1", "사람의 제물", "사람들이 5시간마다 양을 바친다", Tribe.Human, "meat", "th_a2").Tier(1).Cost(Earth, 2).Cost(Wind, 1).Fx(UpgradeEffectKind.TimedOffering, 5f),
            T("th_b1", "넉넉한 제물", "사람의 제물이 25% 자주 온다", Tribe.Human, "clock", "th_t1").Cost(Earth, 2).Cost(Wind, 1).Fx(UpgradeEffectKind.OfferingInterval, 0.75f),
            T("th_s2", "큰 광주리", "먹이 창고 +3칸", Tribe.Human, "basket", "th_t1").Cost(Wind, 2).Cost(Earth, 1).Fx(UpgradeEffectKind.StorageSlots, 3f),
            T("th_b2", "대장장이의 손길", "땅에 닿을 때 피해 -8%", Tribe.Human, "bandage", "th_b1").Cost(Earth, 2).Cost(Fire, 2).Stat(BuffStat.DamageTaken, 0.92f),
            T("th_t2", "곡물 창고", "사람들이 지어 준 곳간. 먹이 창고 +6칸, 배가 10% 천천히 꺼진다", Tribe.Human, "basket", "th_b2").Tier(2).Cost(Earth, 3).Cost(Wind, 3)
                .Fx(UpgradeEffectKind.StorageSlots, 6f).Fx(UpgradeEffectKind.HungerDecay, 0.9f),
            T("th_c1", "쇠 덧판", "땅에 닿을 때 피해 -10%", Tribe.Human, "bandage", "th_t2").Cost(Earth, 2).Cost(Fire, 3).Stat(BuffStat.DamageTaken, 0.9f),
            T("th_s3", "지하 저장고", "먹이 창고 +4칸", Tribe.Human, "basket", "th_t2").Cost(Wind, 3).Cost(Earth, 1).Fx(UpgradeEffectKind.StorageSlots, 4f),
            T("th_s4", "소금 절임", "배가 8% 천천히 꺼진다", Tribe.Human, "meat", "th_t2").Cost(Earth, 2).Cost(Wind, 2).Fx(UpgradeEffectKind.HungerDecay, 0.92f),
            T("th_c2", "튼튼한 대들보", "최대 체력 +10%", Tribe.Human, "heart", "th_c1").Cost(Earth, 3).Cost(Wind, 2).Stat(BuffStat.MaxHealth, 1.1f),
            T("th_t3", "사람의 갑옷", "드래곤이 갑옷을 입는다. 땅에 닿을 때 피해 -20%, 최대 체력 +10%", Tribe.Human, "bandage", "th_c2").Tier(3).Cost(Earth, 4).Cost(Fire, 3).Rare(1)
                .Stat(BuffStat.DamageTaken, 0.8f).Stat(BuffStat.MaxHealth, 1.1f),

            // 오크: 힘 · 훈련장
            T("to_a1", "거친 발톱", "드는 힘 +5%", Tribe.Orc, "claw", "h_carry1").Cost(Earth, 1).Stat(BuffStat.CarryStrength, 1.05f),
            T("to_a2", "두꺼운 목", "드는 힘 +5%", Tribe.Orc, "strength", "to_a1").Cost(Earth, 2).Stat(BuffStat.CarryStrength, 1.05f),
            T("to_s1", "질긴 힘줄", "최대 스태미나 +5%", Tribe.Orc, "stamina", "to_a1").Cost(Earth, 2).Stat(BuffStat.MaxStamina, 1.05f),
            T("to_t1", "오크의 제물", "오크들이 6시간마다 멧돼지를 바친다", Tribe.Orc, "meat", "to_a2").Tier(1).Cost(Earth, 2).Cost(Fire, 1).Fx(UpgradeEffectKind.TimedOffering, 6f),
            T("to_b1", "넉넉한 제물", "오크의 제물이 25% 자주 온다", Tribe.Orc, "clock", "to_t1").Cost(Earth, 2).Cost(Fire, 1).Fx(UpgradeEffectKind.OfferingInterval, 0.75f),
            T("to_s2", "통나무 끌기", "날갯짓 상승력 +8%", Tribe.Orc, "wing", "to_t1").Cost(Earth, 2).Cost(Fire, 1).Stat(BuffStat.FlapLift, 1.08f),
            T("to_b2", "바위 들기", "드는 힘 +8%", Tribe.Orc, "strength", "to_b1").Cost(Earth, 3).Cost(Fire, 1).Stat(BuffStat.CarryStrength, 1.08f),
            T("to_t2", "훈련장", "오크들이 지어 준 훈련장. 드는 힘 +15%, 최대 스태미나 +10%", Tribe.Orc, "strength", "to_b2").Tier(2).Cost(Earth, 4).Cost(Fire, 2)
                .Stat(BuffStat.CarryStrength, 1.15f).Stat(BuffStat.MaxStamina, 1.1f),
            T("to_c1", "무거운 날개", "날갯짓 상승력 +10%", Tribe.Orc, "wing", "to_t2").Cost(Earth, 3).Cost(Fire, 2).Stat(BuffStat.FlapLift, 1.1f),
            T("to_s3", "모래 주머니", "최대 스태미나 +8%", Tribe.Orc, "stamina", "to_t2").Cost(Earth, 3).Cost(Fire, 1).Stat(BuffStat.MaxStamina, 1.08f),
            T("to_s4", "굳은살", "날갯짓 스태미나 소모 -8%", Tribe.Orc, "stamina", "to_t2").Cost(Earth, 2).Cost(Fire, 2).Stat(BuffStat.StaminaCost, 0.92f),
            T("to_c2", "굳은 어깨", "드는 힘 +10%", Tribe.Orc, "strength", "to_c1").Cost(Earth, 3).Cost(Fire, 2).Stat(BuffStat.CarryStrength, 1.1f),
            T("to_t3", "오크의 완력", "드는 힘 +30%, 날갯짓 상승력 +10%", Tribe.Orc, "claw", "to_c2").Tier(3).Cost(Earth, 4).Cost(Fire, 3).Rare(1)
                .Stat(BuffStat.CarryStrength, 1.3f).Stat(BuffStat.FlapLift, 1.1f),

            // 엘프: 바람 · 샘
            T("te_a1", "가벼운 깃", "활공 양력 +5%", Tribe.Elf, "wing", "f_glide").Cost(Wind, 1).Stat(BuffStat.Glide, 1.05f),
            T("te_a2", "숲의 발걸음", "드래곤의 인기척 -5%", Tribe.Elf, "leaf", "te_a1").Cost(Wind, 2).Fx(UpgradeEffectKind.PreyAwareness, 0.95f),
            T("te_s1", "이슬 한 모금", "스태미나 회복 +5%", Tribe.Elf, "sprout", "te_a1").Cost(Wind, 2).Stat(BuffStat.StaminaRegen, 1.05f),
            T("te_t1", "엘프의 제물", "엘프들이 4시간마다 황금 멜론을 바친다", Tribe.Elf, "leaf", "te_a2").Tier(1).Cost(Wind, 2).Cost(Water, 1).Fx(UpgradeEffectKind.TimedOffering, 4f),
            T("te_b1", "넉넉한 제물", "엘프의 제물이 25% 자주 온다", Tribe.Elf, "clock", "te_t1").Cost(Wind, 2).Cost(Water, 1).Fx(UpgradeEffectKind.OfferingInterval, 0.75f),
            T("te_s2", "고요한 날개", "드래곤의 인기척 -8%", Tribe.Elf, "target", "te_t1").Cost(Wind, 2).Cost(Water, 1).Fx(UpgradeEffectKind.PreyAwareness, 0.92f),
            T("te_b2", "바람 읽기", "활공 양력 +8%", Tribe.Elf, "wind", "te_b1").Cost(Wind, 2).Cost(Water, 2).Stat(BuffStat.Glide, 1.08f),
            T("te_t2", "치유의 샘", "엘프들이 틔워 준 샘. 스태미나 회복 +15%, 드래곤의 인기척 -10%", Tribe.Elf, "potion", "te_b2").Tier(2).Cost(Wind, 4).Cost(Water, 2)
                .Stat(BuffStat.StaminaRegen, 1.15f).Fx(UpgradeEffectKind.PreyAwareness, 0.9f),
            T("te_c1", "긴 활공", "활공 양력 +10%", Tribe.Elf, "wind", "te_t2").Cost(Wind, 2).Cost(Water, 3).Stat(BuffStat.Glide, 1.1f),
            T("te_s3", "맑은 숨", "스태미나 회복 +8%", Tribe.Elf, "sprout", "te_t2").Cost(Wind, 3).Cost(Water, 1).Stat(BuffStat.StaminaRegen, 1.08f),
            T("te_s4", "그림자 날개", "드래곤의 인기척 -8%", Tribe.Elf, "target", "te_t2").Cost(Wind, 2).Cost(Water, 2).Fx(UpgradeEffectKind.PreyAwareness, 0.92f),
            T("te_c2", "매끈한 비늘", "속도 +6%", Tribe.Elf, "wing", "te_c1").Cost(Wind, 2).Cost(Water, 3).Stat(BuffStat.Speed, 1.06f),
            T("te_t3", "바람 타기", "활공 양력 +15%, 속도 +8%", Tribe.Elf, "wind", "te_c2").Tier(3).Cost(Wind, 4).Cost(Water, 3).Rare(1)
                .Stat(BuffStat.Glide, 1.15f).Stat(BuffStat.Speed, 1.08f),
        };

        static UpgradeNode N(string id, string name, string desc, UpgradeBranch branch, string icon, float x, int row, params string[] requires)
            => new UpgradeNode { id = id, name = name, desc = desc, branch = branch, icon = icon, pos = new Vector2(x, row), requires = requires };

        /// <summary>종족 줄기의 노드. 필요 호감도는 줄기 깊이로 정해지고(WithTribeReputation), 사이가 틀어지면 잠든다</summary>
        static UpgradeNode T(string id, string name, string desc, Tribe tribe, string icon, params string[] requires)
            => new UpgradeNode
            {
                id = id, name = name, desc = desc, branch = UpgradeBranch.Tribe, icon = icon, requires = requires,
                tribeGate = true, tribe = tribe
            };

        /// <summary>종족 단계 (1~3). 화면에서 조금 크게 그리고 "1단" 같은 표시가 붙는다</summary>
        static UpgradeNode Tier(this UpgradeNode n, int tier)
        {
            n.tier = tier;
            return n;
        }

        /// <summary>여러 번 배울 수 있다 (max 레벨). desc와 효과 값은 한 레벨 몫</summary>
        static UpgradeNode Levels(this UpgradeNode n, int max)
        {
            n.maxLevel = Mathf.Max(1, max);
            return n;
        }

        static UpgradeNode Cost(this UpgradeNode n, FoodTrait t, int count)
        {
            n.costs.Add(new UpgradeCost { trait = t, count = count });
            return n;
        }

        static UpgradeNode Rare(this UpgradeNode n, int count)
        {
            n.rareCost = count;
            return n;
        }

        static UpgradeNode Stage(this UpgradeNode n, GrowthStage stage)
        {
            n.minStage = stage;
            return n;
        }

        static UpgradeNode Gate(this UpgradeNode n, Tribe tribe, float minReputation)
        {
            n.tribeGate = true;
            n.tribe = tribe;
            n.minReputation = minReputation;
            return n;
        }

        static UpgradeNode Exclusive(this UpgradeNode n, string group)
        {
            n.exclusiveGroup = group;
            return n;
        }

        static UpgradeNode Stat(this UpgradeNode n, BuffStat stat, float mult)
        {
            n.effects.Add(new UpgradeEffect { kind = UpgradeEffectKind.FlightStat, stat = stat, value = mult });
            return n;
        }

        static UpgradeNode Fx(this UpgradeNode n, UpgradeEffectKind kind, float value)
        {
            n.effects.Add(new UpgradeEffect { kind = kind, value = value });
            return n;
        }
    }
}
