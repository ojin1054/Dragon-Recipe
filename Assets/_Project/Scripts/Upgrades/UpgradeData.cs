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
        PetNest,
        /// <summary>두 쌍의 날개: 뒷날개 한 쌍이 돋아난다 (모습). 빨라지는 수치는 FlightStat 효과로 함께 붙는다</summary>
        ExtraWings,
        /// <summary>칼날 꼬리깃: 꼬리 끝에 칼날 지느러미가 돋는다 (모습, 선회 줄 마지막)</summary>
        BladeFin,
        /// <summary>회오리 날개끝: 날개 끝에 띠 깃이 돋는다 (모습, 회전 줄 마지막)</summary>
        SpiralTips,
        /// <summary>야생 동물 크기 배율. 먹이 양(포만도)도 같은 배율로 커진다 (힘·무게는 그대로)</summary>
        PreySize,
        /// <summary>코브라 기동을 쓸 수 있다 (기수를 빠르게 두 번 당기면 몸을 세워 급제동)</summary>
        Cobra,
        /// <summary>선회 탄력: 크게 돌고 몸을 펴면 붙는 추가 속도 (m/s, 레벨마다 더한다)</summary>
        TurnSlingshot,

        // ── 같은 능력을 다른 방식으로 올리는 기술 (R-347). 줄의 첫 노드가 수치를 올리고, 다음 노드가 이것들을 연다 ──

        /// <summary>두 번째 숨: 스태미나가 바닥나면 최대치의 value만큼 다시 차오른다 (더한다)</summary>
        SecondWind,
        /// <summary>두 번째 숨을 비행마다 몇 번 (더한다)</summary>
        SecondWindCount,
        /// <summary>튕겨 오르기: 땅에 세게 부딪히면 다치지 않고 튕겨 오른다. value = 다시 튕길 수 있기까지 초 (가장 짧은 것)</summary>
        GroundBounce,
        /// <summary>튕겨 오를 때 남는 속도 비율 (가장 큰 것)</summary>
        BounceKeep,
        /// <summary>하이 G 턴 중 추가 기수 회전 배율</summary>
        HighGPitchBonus,
        /// <summary>하이 G 턴의 추가 감속을 줄인다</summary>
        HighGHandling,
        /// <summary>리듬 날갯짓: 완벽한 날갯짓을 value번 이으면 다음 날갯짓은 스태미나를 쓰지 않는다 (가장 적은 것)</summary>
        RhythmFlap,
        /// <summary>리듬으로 얻은 공짜 날갯짓의 힘 배율</summary>
        RhythmPower,
        /// <summary>들판 착지: 땅에 내려앉아도 비행이 이어지고, 달려서 다시 날 수 있는 횟수 (더한다)</summary>
        Reflight,
        /// <summary>땅에 서 있는 동안 1초마다 풀리는 피로 (스태미나 단위, 더한다)</summary>
        GroundRest,
        /// <summary>완벽한 도약이면 최대 스태미나의 value만큼 넘치게 찬다 (더한다)</summary>
        LaunchOverflow,
        /// <summary>완벽한 도약이면 잠깐 붙는 속도 (m/s, 더한다)</summary>
        LaunchBoost,
        /// <summary>외골수 사냥: 적게 들고 있을 때 드는 힘 + value 비율 (더한다)</summary>
        SoloCarry,
        /// <summary>외골수 보너스가 이어지는 마리 수 + value (기본 1마리)</summary>
        SoloCarryCount,
        /// <summary>활공 은신: 날갯짓 없이 활공하는 동안 인기척 배율 (곱한다)</summary>
        GlideStealth,
        /// <summary>급강하 위압: 높은 데서 내리꽂으면 주변 동물이 value초 굳는다 (더한다)</summary>
        DiveFear,
        /// <summary>급강하 위압 범위 (m, 더한다)</summary>
        DiveFearRadius,
        /// <summary>든든한 한 끼: 큰 먹이를 먹으면 value시간 배가 꺼지지 않는다 (더한다)</summary>
        BigMeal,
        /// <summary>든든한 한 끼: 희귀 먹이면 시간 배율</summary>
        BigMealRare,
        /// <summary>무르익는 들판: 비행 1분마다 들판 동물이 value 비율만큼 늘어난다 (더한다)</summary>
        RipenField,
        /// <summary>무르익는 들판의 상한 (비율, 더한다)</summary>
        RipenCap,
        /// <summary>모아 쏘기: 구체를 다 모으면 폭발이 1 + value배 (더한다)</summary>
        ChargeShot,
        /// <summary>모아 쏘기에 걸리는 시간 배율</summary>
        ChargeTime,
        /// <summary>약점 공격: 기절·잠·화상 걸린 적에게 피해 + value 비율 (더한다)</summary>
        WeakPoint,
        /// <summary>영감: 조합을 시작하면 value 확률로 바로 끝난다 (더한다)</summary>
        Inspire,
        /// <summary>추적 볼트 (R-350): 구체가 겨눈 대상을 초당 value도까지 휘며 따라간다 (가장 큰 것)</summary>
        HomingBolt
    }

    [Serializable]
    public class UpgradeEffect
    {
        public UpgradeEffectKind kind;
        public BuffStat stat;
        public float value = 1f;
        /// <summary>이 효과가 붙는 레벨 (0부터). -1 = 레벨마다 똑같이 붙는다</summary>
        public int level = -1;

        /// <summary>레벨 lv(0부터)을 배웠을 때 이 효과가 붙는가</summary>
        public bool AppliesAt(int lv) => level < 0 || level == lv;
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

        /// <summary>값 (흔한 먹이만 낸다. 희귀 먹이는 값으로 쓰지 않는다, R-407)</summary>
        public List<UpgradeCost> costs = new List<UpgradeCost>();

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

        /// <summary>
        /// 레벨마다 다른 효과를 주는 노드의 레벨별 설명 (0부터). 없으면 desc를 쓴다.
        /// 뒤 레벨일수록 주 효과가 커지고, 2레벨부터는 다른 방식의 효과가 하나씩 붙는다 (R-288)
        /// </summary>
        public string[] levelDesc;

        public List<UpgradeEffect> effects = new List<UpgradeEffect>();

        /// <summary>레벨 lv(0부터)의 설명</summary>
        public string DescAt(int lv)
        {
            if (levelDesc == null || levelDesc.Length == 0) return desc;
            return levelDesc[Mathf.Clamp(lv, 0, levelDesc.Length - 1)];
        }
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
        /// </summary>
        public const float CostRisePerUpgrade = 0.05f;

        /// <summary>
        /// 스킬 가지는 따로 더 가파르다 (R-407): 스킬 가지에서 이미 배운 레벨 하나마다 스킬 가지 값이 이만큼 오른다.
        /// 위의 CostRisePerUpgrade와 곱해서 겹친다
        /// </summary>
        public const float SkillCostRisePerLevel = 0.2f;

        /// <summary>스킬 가지는 성장 단계마다 이 레벨까지만 배울 수 있다 (해츨링 · 드레이크 · 드래곤, R-407)</summary>
        public static readonly int[] SkillLevelCapByStage = { 1, 2, 3 };

        /// <summary>
        /// 여러 번 배우는 업그레이드의 레벨별 값 배율: 첫 레벨 = LevelCostBase, 한 레벨 오를 때마다 + LevelCostStep.
        /// (3레벨이면 0.6 · 0.8 · 1.0 = 한 번에 배우던 값의 2.4배. 첫 레벨이 먹이 하나로 끝나지 않게 0.4에서 올렸다).
        /// 배울수록 비싸지는 값(CostRisePerUpgrade)은 노드 수로 센다 (레벨은 세지 않는다)
        /// </summary>
        public const float LevelCostBase = 0.6f, LevelCostStep = 0.2f;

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
            N("f_glide", "넓은 비막", "활공 양력 · 천천히 가라앉기 · 실속 버티기", UpgradeBranch.Flight, "wind", -560, 0)
                .Steps("활공 양력 +6%", "활공 양력 +7%, 가라앉는 속도 -8%", "활공 양력 +8%, 실속 속도 -10%")
                .Cost(Water, 2).StatLv(BuffStat.Glide, 1.06f, 1.07f, 1.08f).StatAt(1, BuffStat.Sink, 0.92f).StatAt(2, BuffStat.Stall, 0.9f),
            N("f_stamina1", "단련된 폐", "최대 스태미나 · 회복 대기 · 날갯짓 박자", UpgradeBranch.Flight, "stamina", -680, 1, "f_glide")
                .Steps("최대 스태미나 +7%", "최대 스태미나 +8%, 회복 대기 -20%", "최대 스태미나 +9%, 날갯짓 박자 폭 +20%")
                .Cost(Earth, 2).StatLv(BuffStat.MaxStamina, 1.07f, 1.08f, 1.09f).StatAt(1, BuffStat.RegenDelay, 0.8f).StatAt(2, BuffStat.Rhythm, 1.2f),
            N("f_speed", "질풍의 날개", "최고 속도 · 날갯짓 가속 · 내리꽂기 가속", UpgradeBranch.Flight, "wing", -440, 1, "f_glide")
                .Steps("최고 속도 +6%", "최고 속도 +7%, 날갯짓 가속 +10%", "최고 속도 +8%, 내리꽂기 가속 +15%")
                .Cost(Fire, 2).StatLv(BuffStat.Speed, 1.06f, 1.07f, 1.08f).StatAt(1, BuffStat.Thrust, 1.1f).StatAt(2, BuffStat.Dive, 1.15f),
            N("f_stamina2", "무한의 폐", "두 번째 숨 · 차오르는 양 · 횟수", UpgradeBranch.Flight, "stamina", -740, 2, "f_stamina1")
                .Steps("두 번째 숨: 스태미나가 바닥나면 한 번 30% 다시 차오른다", "두 번째 숨으로 차오르는 양 +10%p", "두 번째 숨을 비행마다 두 번")
                .Cost(Earth, 3).Cost(Wind, 1).FxAt(0, UpgradeEffectKind.SecondWind, 0.3f).FxAt(0, UpgradeEffectKind.SecondWindCount, 1f)
                .FxAt(1, UpgradeEffectKind.SecondWind, 0.1f).FxAt(2, UpgradeEffectKind.SecondWindCount, 1f),
            N("f_regen", "되살아나는 숨", "스태미나 회복 · 회복 대기 · 최대 스태미나", UpgradeBranch.Flight, "sprout", -620, 2, "f_stamina1")
                .Steps("스태미나 회복 +9%", "스태미나 회복 +11%, 회복 대기 -15%", "스태미나 회복 +13%, 최대 스태미나 +5%")
                .Cost(Wind, 3).StatLv(BuffStat.StaminaRegen, 1.09f, 1.11f, 1.13f).StatAt(1, BuffStat.RegenDelay, 0.85f).StatAt(2, BuffStat.MaxStamina, 1.05f),
            // 선회 줄은 같은 수치를 다시 올리지 않는다: 선회는 첫 레벨에 한 번, 뒤 레벨과 다음 칸은 새 기술(선회 탄력 · 코브라 기동)을 연다
            N("f_agility", "채찍 꼬리", "선회 · 선회 탄력 · 최대 기울기", UpgradeBranch.Flight, "target", -440, 2, "f_speed")
                .Steps("선회 +12%", "선회 탄력: 크게 돌고 몸을 펴면 속도 +3 m/s", "선회 탄력 +2 m/s, 최대 기울기 +10%")
                .Cost(Water, 3).StatAt(0, BuffStat.Agility, 1.12f).FxAt(1, UpgradeEffectKind.TurnSlingshot, 3f)
                .FxAt(2, UpgradeEffectKind.TurnSlingshot, 2f).StatAt(2, BuffStat.Bank, 1.1f),
            N("f_tough", "강철 비늘", "땅에 닿을 때 피해 · 안전 착지 · 최대 체력", UpgradeBranch.Flight, "bandage", -680, 3, "f_stamina2")
                .Steps("땅에 닿을 때 피해 -8%", "땅에 닿을 때 피해 -10%, 안전 착지 +10%", "땅에 닿을 때 피해 -12%, 최대 체력 +5%")
                .Cost(Earth, 3).Cost(Fire, 2).StatLv(BuffStat.DamageTaken, 0.92f, 0.9f, 0.88f).StatAt(1, BuffStat.Landing, 1.1f).StatAt(2, BuffStat.MaxHealth, 1.05f),
            N("f_health", "용의 심장", "최대 체력 · 받는 피해 · 스태미나 회복", UpgradeBranch.Flight, "heart", -440, 3, "f_agility")
                .Steps("최대 체력 +8%", "최대 체력 +10%, 땅에 닿을 때 피해 -4%", "최대 체력 +12%, 스태미나 회복 +6%")
                .Cost(Earth, 6).StatLv(BuffStat.MaxHealth, 1.08f, 1.1f, 1.12f).StatAt(1, BuffStat.DamageTaken, 0.96f).StatAt(2, BuffStat.StaminaRegen, 1.06f),
            N("f_agility2", "코브라 기동", "코브라 기동 · 기동 소모 · 기동 뒤 속도", UpgradeBranch.Flight, "target", 0, 0, "f_agility")
                .Steps("코브라 기동: 제동하며 기수를 끝까지 당기면 몸을 세워 급제동", "코브라 기동 스태미나 -30%, 기수 반응 +10%", "코브라 기동 뒤 남는 속도 +30%")
                .Cost(Water, 3).Cost(Fire, 1).FxAt(0, UpgradeEffectKind.Cobra, 1f)
                .StatAt(1, BuffStat.CobraCost, 0.7f).StatAt(1, BuffStat.Pitch, 1.1f).StatAt(2, BuffStat.CobraKeep, 1.3f),
            // 출발: 달리기(출발 속도)와 웅크리기(뛰어오르는 높이)
            N("f_run1", "굳건한 뒷다리", "출발 속도 · 달리기 최고 속도 · 도약 높이", UpgradeBranch.Flight, "wing", 0, 0, "f_glide")
                .Steps("달리기 가속·출발 속도 +7%", "달리기 가속·출발 속도 +8%, 달리기 최고 속도 +10%", "달리기 가속·출발 속도 +9%, 도약 높이 +15%")
                .Cost(Fire, 2).Cost(Earth, 1).StatLv(BuffStat.Run, 1.07f, 1.08f, 1.09f).StatAt(1, BuffStat.RunTop, 1.1f).StatAt(2, BuffStat.Rise, 1.15f),
            N("f_run2", "맹렬한 돌진", "들판 착지 · 땅에서 쉬기 · 다시 날기 횟수", UpgradeBranch.Flight, "wing", 0, 0, "f_run1")
                .Steps("들판 착지: 땅에 내려앉아도 비행이 이어지고, 달려서 한 번 다시 날아오른다", "땅에 서 있는 동안 피로가 풀린다", "다시 날기 비행마다 두 번")
                .Cost(Fire, 5).Cost(Earth, 2).FxAt(0, UpgradeEffectKind.Reflight, 1f).FxAt(1, UpgradeEffectKind.GroundRest, 4f).FxAt(2, UpgradeEffectKind.Reflight, 1f),
            N("f_crouch1", "웅크린 맹수", "웅크리기 · 완벽한 도약 거리 · 도약 높이", UpgradeBranch.Flight, "wind", 0, 0, "f_glide")
                .Steps("웅크리기 7% 빠르게, 도약 각도 +7%", "웅크리기·도약 각도 8%, 완벽한 도약 거리 +15%", "웅크리기·도약 각도 9%, 도약 높이 +12%")
                .Cost(Earth, 2).Cost(Wind, 1).StatLv(BuffStat.Crouch, 1.07f, 1.08f, 1.09f).StatAt(1, BuffStat.JumpZone, 1.15f).StatAt(2, BuffStat.Rise, 1.12f),
            N("f_crouch2", "천공 도약", "넘치는 스태미나 · 완벽한 도약 거리 · 넘치는 양", UpgradeBranch.Flight, "wind", 0, 0, "f_crouch1")
                .Steps("완벽한 도약이면 스태미나가 20% 넘치게 차고 잠깐 빨라진다", "완벽한 도약 거리 +25%", "넘치는 스태미나 +20%p")
                .Cost(Earth, 5).Cost(Wind, 2).FxAt(0, UpgradeEffectKind.LaunchOverflow, 0.2f).FxAt(0, UpgradeEffectKind.LaunchBoost, 3f)
                .StatAt(1, BuffStat.JumpZone, 1.25f).FxAt(2, UpgradeEffectKind.LaunchOverflow, 0.2f),
            // 회전(배럴 롤, 예전 이름 구르기): 처음엔 느리게 돌고, 배우면 빨라진다
            N("f_roll1", "소용돌이 날개", "회전 · 최대 기울기 · 기수 반응", UpgradeBranch.Flight, "wind", 0, 0, "f_agility")
                .Steps("회전 속도 +11%", "회전 속도 +13%, 최대 기울기 +8%", "회전 속도 +15%, 기수 반응 +10%")
                .Cost(Wind, 2).Cost(Water, 1).StatLv(BuffStat.Roll, 1.11f, 1.13f, 1.15f).StatAt(1, BuffStat.Bank, 1.08f).StatAt(2, BuffStat.Pitch, 1.1f),
            N("f_roll2", "용오름", "하이 G 턴 · 급선회 강화 · 속도 보존", UpgradeBranch.Flight, "wind", 0, 0, "f_roll1")
                .Steps("하이 G 턴: 속도를 써서 기수를 2배 빠르게 돌린다", "하이 G 턴 기수 회전 2.5배", "하이 G 턴 추가 감속 40% 감소")
                .Cost(Wind, 5).Cost(Water, 2).FxAt(0, UpgradeEffectKind.HighGPitchBonus, 1f).FxAt(1, UpgradeEffectKind.HighGPitchBonus, 0.5f).FxAt(2, UpgradeEffectKind.HighGHandling, 1f),
            // 줄 끝에서 몸이 바뀐다 (R-326): 선회 줄(채찍 꼬리 → 폭풍 선회) 끝은 칼날 꼬리깃, 회전 줄(소용돌이 날개 → 용오름) 끝은 회오리 날개끝
            N("f_finblade", "칼날 꼬리깃", "꼬리 끝에 칼날 지느러미가 돋는다: 선회 +10%, 최대 기울기 +12%", UpgradeBranch.Flight, "target", 0, 0, "f_agility2")
                .Stage(GrowthStage.Juvenile).Cost(Water, 8).Cost(Wind, 3)
                .Stat(BuffStat.Agility, 1.1f).Stat(BuffStat.Bank, 1.12f).Fx(UpgradeEffectKind.BladeFin, 1f),
            N("f_spiral", "회오리 날개끝", "날개 끝에 회오리 띠 깃이 돋는다: 회전 속도 +15%, 날갯짓 가속 +6%", UpgradeBranch.Flight, "wind", 0, 0, "f_roll2")
                .Stage(GrowthStage.Juvenile).Cost(Wind, 8).Cost(Water, 3)
                .Stat(BuffStat.Roll, 1.15f).Stat(BuffStat.Thrust, 1.06f).Fx(UpgradeEffectKind.SpiralTips, 1f),
            // 정지 비행: 날갯짓을 꾹 누르면 스태미나를 쓰며 제자리에 떠서 둘러보고 공격한다
            N("f_hover", "벌새의 날개", "꾹 누르는 날갯짓으로 공중에 멈춰 선다", UpgradeBranch.Flight, "wing", 0, 0, "f_stamina2")
                .Stage(GrowthStage.Juvenile).Cost(Wind, 6).Cost(Earth, 3).Fx(UpgradeEffectKind.Hover, 1f),
            N("f_tough2", "흑요석 비늘", "튕겨 오르기 · 다시 튕기는 시간 · 남는 속도", UpgradeBranch.Flight, "bandage", 0, 0, "f_tough")
                .Steps("튕겨 오르기: 땅에 세게 부딪히면 다치지 않고 튕겨 오른다 (20초마다)", "튕겨 오르기 12초마다", "튕겨 오를 때 속도를 잃지 않는다")
                .Cost(Earth, 3).Cost(Fire, 3).FxAt(0, UpgradeEffectKind.GroundBounce, 20f).FxAt(1, UpgradeEffectKind.GroundBounce, 12f).FxAt(2, UpgradeEffectKind.BounceKeep, 1f),
            // 지치지 않는 날개: 공중 피로 · 배고픔 피로 · 먹어서 풀리는 피로 (레벨마다 다른 피로를 줄인다)
            N("f_endure", "지치지 않는 날개", "공중 피로 · 배고픔 피로 · 먹어서 풀리는 피로", UpgradeBranch.Flight, "stamina", 0, 0, "f_regen")
                .Steps("공중에서 쌓이는 피로 -20%", "배고파서 줄어드는 스태미나 -30%", "공중에서 먹으면 피로가 30% 더 풀린다")
                .Cost(Wind, 3).Cost(Earth, 2).StatAt(0, BuffStat.Fatigue, 0.8f).StatAt(1, BuffStat.HungerFatigue, 0.7f).StatAt(2, BuffStat.EatRecovery, 1.3f),
            N("f_thrift1", "깃털 날갯짓", "날갯짓 소모 · 날갯짓 박자 · 날갯짓 상승력", UpgradeBranch.Flight, "stamina", 0, 0, "f_regen")
                .Steps("날갯짓 스태미나 소모 -6%", "날갯짓 스태미나 소모 -7%, 날갯짓 박자 폭 +10%", "날갯짓 스태미나 소모 -8%, 날갯짓 상승력 +5%")
                .Cost(Wind, 2).Cost(Water, 2).StatLv(BuffStat.StaminaCost, 0.94f, 0.93f, 0.92f).StatAt(1, BuffStat.Rhythm, 1.1f).StatAt(2, BuffStat.FlapLift, 1.05f),
            N("f_thrift2", "바람의 호흡", "리듬 날갯짓 · 짧은 리듬 · 공짜 날갯짓 힘", UpgradeBranch.Flight, "stamina", 0, 0, "f_thrift1")
                .Steps("리듬 날갯짓: 완벽한 날갯짓을 3번 이으면 다음 날갯짓은 스태미나를 쓰지 않는다", "완벽한 날갯짓 2번만 이어도 된다", "공짜 날갯짓의 힘 +30%")
                .Cost(Wind, 3).Cost(Water, 2).FxAt(0, UpgradeEffectKind.RhythmFlap, 3f).FxAt(1, UpgradeEffectKind.RhythmFlap, 2f).FxAt(2, UpgradeEffectKind.RhythmPower, 1.3f),
            // 바람 고리: 비행 맵 동서남북과 한가운데에 지나가면 빨라지는 고리가 생긴다
            N("f_rings1", "바람의 문", "속도를 올려 주는 바람 고리가 하나 생긴다", UpgradeBranch.Flight, "wind", 0, 0, "f_speed")
                .Cost(Fire, 3).Cost(Water, 2).Fx(UpgradeEffectKind.SpeedRings, 12f),
            N("f_rings2", "폭풍의 문", "바람 고리가 하나씩 더 생기고, 더 세게 밀어 준다", UpgradeBranch.Flight, "wing", 0, 0, "f_rings1")
                .Steps("바람 고리 +1, 고리 가속 +1 m/s", "바람 고리 +1, 고리 가속 +2 m/s", "바람 고리 +1, 고리 가속 +3 m/s")
                .Cost(Fire, 5).Cost(Wind, 2).FxLv(UpgradeEffectKind.SpeedRings, 1f, 2f, 3f),
            // 두 쌍의 날개: 속도 줄(질풍의 날개 → 바람의 문 → 폭풍의 문)의 마지막. 둘째 날개 한 쌍이 돋아 앞날개와 엇갈려 친다
            N("f_wings2", "두 쌍의 날개", "뒷날개 한 쌍이 돋아난다: 최고 속도 +12%, 날갯짓 가속 +15%", UpgradeBranch.Flight, "wing", 0, 0, "f_rings2")
                .Stage(GrowthStage.Juvenile).Cost(Fire, 8).Cost(Wind, 3)
                .Stat(BuffStat.Speed, 1.12f).Stat(BuffStat.Thrust, 1.15f).Fx(UpgradeEffectKind.ExtraWings, 1f),

            // ───────── 스킬 ─────────
            N("s_cooldown", "불씨 응축", "구체 재충전 · 폭발 범위 · 스킬 피해", UpgradeBranch.Skill, "clock", -120, 0)
                .Steps("구체가 7% 빨리 찬다", "구체가 9% 빨리 찬다, 구체 폭발 범위 +5%", "구체가 11% 빨리 찬다, 스킬 피해 +6%")
                .Stage(GrowthStage.Hatchling).Cost(Fire, 4).FxLv(UpgradeEffectKind.OrbCooldown, 0.93f, 0.91f, 0.89f).FxAt(1, UpgradeEffectKind.OrbBurst, 1.05f).FxAt(2, UpgradeEffectKind.SkillDamage, 1.06f),
            N("s_charge", "세 번째 용옥", "구체 충전 +1", UpgradeBranch.Skill, "sparkle", -200, 1, "s_cooldown")
                .Stage(GrowthStage.Hatchling).Cost(Fire, 4).Cost(Earth, 4).Fx(UpgradeEffectKind.OrbCharges, 1f),
            N("s_burst", "작열 폭발", "구체 폭발 범위 · 재충전 · 효과 지속", UpgradeBranch.Skill, "boom", -40, 1, "s_cooldown")
                .Steps("구체 폭발 범위 +7%", "구체 폭발 범위 +10%, 구체가 5% 빨리 찬다", "구체 폭발 범위 +13%, 기절·잠·화상 8% 오래")
                .Stage(GrowthStage.Hatchling).Cost(Water, 4).Cost(Wind, 4).FxLv(UpgradeEffectKind.OrbBurst, 1.07f, 1.1f, 1.13f).FxAt(1, UpgradeEffectKind.OrbCooldown, 0.95f).FxAt(2, UpgradeEffectKind.SkillDuration, 1.08f),
            // 폭발 크기 전용: 맞히는 범위와 폭발 연출이 함께 커진다 (세 단계를 다 배우면 약 1.5배)
            N("s_blast", "거대 폭발", "모아 쏘기 · 최대 크기 · 모으는 시간", UpgradeBranch.Skill, "boom", -120, 2, "s_burst")
                .Steps("모아 쏘기: 구체를 누르고 있다가 떼면 최대 1.4배로 터진다", "모아 쏘기 최대 크기 +0.3배", "모으는 시간 -40%")
                .Stage(GrowthStage.Hatchling).Cost(Fire, 6).Cost(Earth, 4).FxAt(0, UpgradeEffectKind.ChargeShot, 0.4f).FxAt(1, UpgradeEffectKind.ChargeShot, 0.3f).FxAt(2, UpgradeEffectKind.ChargeTime, 0.6f),
            // 추적 볼트: 겨눈 대상을 따라 휘지만 휘는 힘에 한계가 있어 빠르게 방향을 트는 대상은 빗나간다
            N("s_homing", "추적 볼트", "추적 · 재충전 · 스킬 피해", UpgradeBranch.Skill, "target", -120, 3, "s_blast")
                .Steps("추적 볼트: 구체가 겨눈 대상을 따라 휜다 (초당 45도)", "휘는 힘 초당 70도, 구체가 5% 빨리 찬다", "휘는 힘 초당 100도, 스킬 피해 +6%")
                .Stage(GrowthStage.Hatchling).Cost(Wind, 6).Cost(Fire, 4).FxLv(UpgradeEffectKind.HomingBolt, 45f, 70f, 100f)
                .FxAt(1, UpgradeEffectKind.OrbCooldown, 0.95f).FxAt(2, UpgradeEffectKind.SkillDamage, 1.06f),
            N("s_breath_range", "천리 숨결", "브레스 거리 · 브레스 소모 · 스킬 피해", UpgradeBranch.Skill, "flame", -200, 2, "s_charge")
                .Steps("브레스 거리 +6%", "브레스 거리 +8%, 브레스 스태미나 소모 -5%", "브레스 거리 +10%, 스킬 피해 +6%")
                .Stage(GrowthStage.Juvenile).Cost(Fire, 6).Cost(Water, 4).FxLv(UpgradeEffectKind.BreathRange, 1.06f, 1.08f, 1.1f).FxAt(1, UpgradeEffectKind.BreathCost, 0.95f).FxAt(2, UpgradeEffectKind.SkillDamage, 1.06f),
            N("s_breath_cost", "고요한 숨결", "브레스 소모 · 브레스 거리 · 효과 지속", UpgradeBranch.Skill, "wind", -40, 2, "s_burst")
                .Steps("브레스 스태미나 소모 -7%", "브레스 스태미나 소모 -9%, 브레스 거리 +5%", "브레스 스태미나 소모 -11%, 기절·잠·화상 8% 오래")
                .Stage(GrowthStage.Juvenile).Cost(Wind, 6).Cost(Water, 4).FxLv(UpgradeEffectKind.BreathCost, 0.93f, 0.91f, 0.89f).FxAt(1, UpgradeEffectKind.BreathRange, 1.05f).FxAt(2, UpgradeEffectKind.SkillDuration, 1.08f),
            // 갈림길: 둘 중 하나만
            N("s_power", "파멸의 분노", "약점 공격 · 배율 · 배율", UpgradeBranch.Skill, "claw", -200, 3, "s_breath_range")
                .Steps("약점 공격: 기절·잠·화상에 걸린 적에게 피해 +30%", "약점 피해 +15%p", "약점 피해 +15%p")
                .Stage(GrowthStage.Adult).Exclusive(SkillFinalGroup).Cost(Fire, 8).FxAt(0, UpgradeEffectKind.WeakPoint, 0.3f).FxAt(1, UpgradeEffectKind.WeakPoint, 0.15f).FxAt(2, UpgradeEffectKind.WeakPoint, 0.15f),
            N("s_control", "저주의 낙인", "효과 지속 · 폭발 범위 · 브레스 소모", UpgradeBranch.Skill, "star", -40, 3, "s_breath_cost")
                .Steps("기절·잠·화상이 9% 오래 간다", "기절·잠·화상 12% 오래, 구체 폭발 범위 +6%", "기절·잠·화상 15% 오래, 브레스 스태미나 소모 -8%")
                .Stage(GrowthStage.Adult).Exclusive(SkillFinalGroup).Cost(Wind, 8).FxLv(UpgradeEffectKind.SkillDuration, 1.09f, 1.12f, 1.15f).FxAt(1, UpgradeEffectKind.OrbBurst, 1.06f).FxAt(2, UpgradeEffectKind.BreathCost, 0.92f),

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
                .Cost(Fire, 6).Cost(Water, 4).Fx(UpgradeEffectKind.CombineSlots, 1f),
            N("n_combine_fast1", "연금술사의 손", "조합 시간 · 텃밭 자람 · 황금빛 열매", UpgradeBranch.Nest, "clock", 320, 3, "n_combine")
                .Steps("조합이 8% 빨리 끝난다", "조합이 10% 빨리 끝난다, 텃밭 식물 5% 빨리 자람", "조합이 12% 빨리 끝난다, 황금빛 열매 +3%p")
                .Cost(Fire, 2).Cost(Wind, 2).FxLv(UpgradeEffectKind.CombineTime, 0.92f, 0.9f, 0.88f).FxAt(1, UpgradeEffectKind.GardenGrowth, 0.95f).FxAt(2, UpgradeEffectKind.GardenRare, 0.03f),
            N("n_combine_fast2", "대연금술사의 손", "영감 · 확률 · 확률", UpgradeBranch.Nest, "clock", 320, 4, "n_combine_fast1")
                .Steps("영감: 조합을 시작하면 10% 확률로 바로 끝난다", "영감 확률 +5%p", "영감 확률 +5%p")
                .Cost(Fire, 5).Cost(Wind, 3).FxAt(0, UpgradeEffectKind.Inspire, 0.1f).FxAt(1, UpgradeEffectKind.Inspire, 0.05f).FxAt(2, UpgradeEffectKind.Inspire, 0.05f),
            // 펫 둥지: 하늘 동물을 공격해 기절시킨 뒤 낚아채면 데려온다. 칸 수만큼 기르고, 한 마리를 데리고 난다
            N("n_pet", "펫 둥지", "기절시킨 하늘 동물을 한 마리 더 데려와 기른다", UpgradeBranch.Nest, "egg", 200, 3, "n_pen1")
                .Levels(3).Cost(Wind, 3).Cost(Earth, 2).Fx(UpgradeEffectKind.PetNest, 1f),
            // 둥지 높이: 날아오르는 둥지(고향 절벽의 동굴, 먼 둥지의 바위산)가 그만큼 높아진다
            N("n_height", "하늘 둥지", "둥지가 높아진다", UpgradeBranch.Nest, "wing", 400, 2, "n_storage1")
                .Steps("둥지가 6m 높아진다", "둥지가 8m 더 높아진다", "둥지가 10m 더 높아진다")
                .Cost(Earth, 3).Cost(Wind, 2).FxLv(UpgradeEffectKind.NestHeight, 6f, 8f, 10f),
            N("n_hunger", "강철 위장", "든든한 한 끼 · 지속 시간 · 희귀 먹이", UpgradeBranch.Nest, "meat", 400, 2, "n_storage2")
                .Steps("든든한 한 끼: 큰 먹이를 먹으면 1시간 동안 배가 꺼지지 않는다", "든든한 한 끼 +1시간", "희귀 먹이면 두 배 오래")
                .Cost(Earth, 2).Cost(Water, 2).FxAt(0, UpgradeEffectKind.BigMeal, 1f).FxAt(1, UpgradeEffectKind.BigMeal, 1f).FxAt(2, UpgradeEffectKind.BigMealRare, 2f),
            N("n_pen3", "끝없는 목장", "우리가 한 단계 넓어진다", UpgradeBranch.Nest, "fence", 140, 3, "n_pen2")
                .Cost(Earth, 4).Cost(Wind, 3).Fx(UpgradeEffectKind.PenLevel, 1f),
            N("n_heal", "생명의 둥지", "다쳐도 둥지에 돌아오면 확률로 낫는다", UpgradeBranch.Nest, "leaf", 400, 3, "n_hunger")
                .Steps("다쳐도 둥지에 돌아오면 20% 확률로 낫는다", "낫는 확률 +30%p (모두 50%)", "낫는 확률 +40%p (모두 90%)")
                .Cost(Wind, 6).FxLv(UpgradeEffectKind.HealOnReturn, 0.2f, 0.3f, 0.4f),
            N("n_garden1", "비밀 텃밭", "텃밭이 한 칸 늘어난다", UpgradeBranch.Nest, "sprout", 540, 1, "n_storage1")
                .Cost(Earth, 2).Cost(Water, 1).Fx(UpgradeEffectKind.GardenPlots, 1f),
            N("n_garden2", "잿빛 거름", "텃밭 자람 · 조합 시간 · 황금빛 열매", UpgradeBranch.Nest, "leaf", 540, 2, "n_garden1")
                .Steps("텃밭 식물이 9% 빨리 자란다", "텃밭 식물 11% 빨리 자람, 조합 5% 빨리 끝남", "텃밭 식물 13% 빨리 자람, 황금빛 열매 +5%p")
                .Cost(Earth, 3).Cost(Water, 2).FxLv(UpgradeEffectKind.GardenGrowth, 0.91f, 0.89f, 0.87f).FxAt(1, UpgradeEffectKind.CombineTime, 0.95f).FxAt(2, UpgradeEffectKind.GardenRare, 0.05f),
            N("n_garden3", "황금 정원", "텃밭이 한 칸 늘고 황금빛 열매가 더 자주 열린다", UpgradeBranch.Nest, "sprout", 540, 3, "n_garden2")
                .Cost(Earth, 6).Cost(Water, 3).Fx(UpgradeEffectKind.GardenPlots, 1f).Fx(UpgradeEffectKind.GardenRare, 0.1f),

            // ───────── 먹이 ─────────
            N("h_carry1", "억센 발톱", "드는 힘 · 날개 돌풍 · 짐 무게", UpgradeBranch.Hunt, "claw", 0, 0)
                .Steps("드는 힘 +6%", "드는 힘 +7%, 돌풍이 0.4 m 더 끌어온다", "드는 힘 +8%, 들고 날 때 짐 무게 -10%")
                .Cost(Earth, 2).StatLv(BuffStat.CarryStrength, 1.06f, 1.07f, 1.08f).FxAt(1, UpgradeEffectKind.SnatchGust, 0.4f).StatAt(2, BuffStat.Payload, 0.9f),
            N("h_quiet1", "소리 없는 날개", "인기척 · 들판의 동물 · 희귀 동물", UpgradeBranch.Hunt, "target", 0, 0, "h_carry1")
                .Steps("드래곤의 인기척 -6%", "드래곤의 인기척 -7%, 들판의 동물 +3%", "드래곤의 인기척 -8%, 희귀 동물 6% 더 자주")
                .Cost(Wind, 2).FxLv(UpgradeEffectKind.PreyAwareness, 0.94f, 0.93f, 0.92f).FxAt(1, UpgradeEffectKind.PreyCount, 1.03f).FxAt(2, UpgradeEffectKind.PreyRare, 1.06f),
            N("h_carry2", "강철 다리", "외골수 사냥 · 보너스 · 보너스", UpgradeBranch.Hunt, "strength", 0, 0, "h_carry1")
                .Steps("외골수 사냥: 한 마리만 들고 있으면 드는 힘 +25%", "외골수 보너스 +10%p", "외골수 보너스 +10%p")
                .Cost(Earth, 3).FxAt(0, UpgradeEffectKind.SoloCarry, 0.25f).FxAt(1, UpgradeEffectKind.SoloCarry, 0.1f).FxAt(2, UpgradeEffectKind.SoloCarry, 0.1f),
            N("h_belly", "느긋한 소화", "허기 · 최대 스태미나 · 스태미나 회복", UpgradeBranch.Hunt, "meat", 0, 0, "h_carry1")
                .Steps("배가 6% 천천히 꺼진다", "배가 7% 천천히 꺼진다, 최대 스태미나 +3%", "배가 8% 천천히 꺼진다, 스태미나 회복 +5%")
                .Cost(Water, 2).FxLv(UpgradeEffectKind.HungerDecay, 0.94f, 0.93f, 0.92f).StatAt(1, BuffStat.MaxStamina, 1.03f).StatAt(2, BuffStat.StaminaRegen, 1.05f),
            N("h_quiet2", "안개 장막", "활공 은신 · 은신 깊이 · 그림자 덮치기", UpgradeBranch.Hunt, "wind", 0, 0, "h_quiet1")
                .Steps("활공 은신: 날갯짓 없이 활공하는 동안 인기척 -30%", "활공 은신 -45%", "그림자에 덮인 동물이 5% 확률로 얼어붙음")
                .Cost(Wind, 3).Cost(Water, 1).FxAt(0, UpgradeEffectKind.GlideStealth, 0.7f).FxAt(1, UpgradeEffectKind.GlideStealth, 0.79f).FxAt(2, UpgradeEffectKind.ShadowFreeze, 0.05f),
            N("h_lift", "천둥 날갯짓", "날갯짓 상승력 · 오르는 속도 · 날갯짓 가속", UpgradeBranch.Hunt, "wing", 0, 0, "h_carry2")
                .Steps("날갯짓 상승력 +6%", "날갯짓 상승력 +7%, 오르는 속도 한계 +10%", "날갯짓 상승력 +8%, 날갯짓 가속 +8%")
                .Cost(Earth, 3).Cost(Fire, 1).StatLv(BuffStat.FlapLift, 1.06f, 1.07f, 1.08f).StatAt(1, BuffStat.Climb, 1.1f).StatAt(2, BuffStat.Thrust, 1.08f),
            // 날개 돌풍: 살짝 비켜 간 동물도 돌풍으로 발 아래까지 끌어와 낚아챈다 (몸은 그대로, 흙먼지가 빨려 드는 연출)
            N("h_claw1", "날개 돌풍", "낚아챌 때 돌풍이 더 먼 동물까지 끌어온다", UpgradeBranch.Hunt, "wind", 0, 0, "h_carry1")
                .Steps("돌풍이 0.8 m 더 먼 동물까지 끌어온다", "돌풍 +1.2 m, 드는 힘 +3%", "돌풍 +1.6 m, 드래곤의 인기척 -4%")
                .Cost(Earth, 2).Cost(Fire, 1).FxLv(UpgradeEffectKind.SnatchGust, 0.8f, 1.2f, 1.6f).StatAt(1, BuffStat.CarryStrength, 1.03f).FxAt(2, UpgradeEffectKind.PreyAwareness, 0.96f),
            // 그림자 덮치기: 그림자가 덮는 순간 확률로 얼어붙는다
            N("h_claw2", "그림자 덮치기", "드래곤 그림자에 덮인 동물이 확률로 얼어붙는다", UpgradeBranch.Hunt, "target", 0, 0, "h_claw1")
                .Steps("그림자에 덮인 동물이 10% 확률로 얼어붙는다", "얼어붙는 확률 +15%p, 드래곤의 인기척 -3%", "얼어붙는 확률 +20%p, 돌풍 +0.6 m")
                .Cost(Earth, 5).Cost(Fire, 2).FxLv(UpgradeEffectKind.ShadowFreeze, 0.1f, 0.15f, 0.2f).FxAt(1, UpgradeEffectKind.PreyAwareness, 0.97f).FxAt(2, UpgradeEffectKind.SnatchGust, 0.6f),
            N("h_carry3", "거인의 악력", "두 마리까지 · 외골수 보너스 · 짐 무게", UpgradeBranch.Hunt, "claw", 0, 0, "h_carry2")
                .Steps("외골수 보너스가 두 마리까지 이어진다", "외골수 보너스 +10%p", "들고 날 때 짐 무게 -15%")
                .Cost(Earth, 6).FxAt(0, UpgradeEffectKind.SoloCarryCount, 1f).FxAt(1, UpgradeEffectKind.SoloCarry, 0.1f).StatAt(2, BuffStat.Payload, 0.85f),
            // 드래곤 피어: 동물과 유닛(주민·병사·사냥꾼·그리핀)이 겁에 질려 느려진다
            N("h_fear1", "위압의 포효", "동물·유닛 움직임 · 효과 지속 · 스킬 피해", UpgradeBranch.Hunt, "boom", 0, 0, "h_quiet1")
                .Steps("동물·유닛의 움직임 -6%", "동물·유닛의 움직임 -7%, 기절·잠·화상 5% 오래", "동물·유닛의 움직임 -8%, 스킬 피해 +5%")
                .Cost(Fire, 2).Cost(Earth, 2).FxLv(UpgradeEffectKind.Fear, 0.94f, 0.93f, 0.92f).FxAt(1, UpgradeEffectKind.SkillDuration, 1.05f).FxAt(2, UpgradeEffectKind.SkillDamage, 1.05f),
            N("h_fear2", "드래곤 피어", "급강하 위압 · 범위 · 굳는 시간", UpgradeBranch.Hunt, "boom", 0, 0, "h_fear1")
                .Steps("급강하 위압: 높은 데서 내리꽂으면 주변 동물이 1.5초 굳는다", "위압 범위 +6 m", "굳는 시간 +1초")
                .Cost(Fire, 5).Cost(Earth, 2).FxAt(0, UpgradeEffectKind.DiveFear, 1.5f).FxAt(0, UpgradeEffectKind.DiveFearRadius, 14f)
                .FxAt(1, UpgradeEffectKind.DiveFearRadius, 6f).FxAt(2, UpgradeEffectKind.DiveFear, 1f),
            // 천리안: 둥지에서 동물을 지정해 두면 비행 중 멀리서도 빛기둥과 동물 표시로 보인다 (화면 밖이면 가장자리 화살표)
            N("h_eye1", "용의 눈", "둥지에서 지정한 동물 1종이 멀리서도 보인다", UpgradeBranch.Hunt, "target", 0, 0, "h_quiet1")
                .Cost(Wind, 2).Cost(Water, 2).Fx(UpgradeEffectKind.Clairvoyance, 1f),
            N("h_eye2", "군주룡의 눈", "지정할 수 있는 동물 +1종", UpgradeBranch.Hunt, "target", 0, 0, "h_eye1")
                .Cost(Wind, 3).Cost(Water, 2).Fx(UpgradeEffectKind.Clairvoyance, 1f),
            N("h_eye3", "제왕룡의 눈", "지정할 수 있는 동물 +1종", UpgradeBranch.Hunt, "target", 0, 0, "h_eye2")
                .Cost(Wind, 5).Cost(Water, 3).Fx(UpgradeEffectKind.Clairvoyance, 1f),
            N("h_eye_rare", "탐욕의 눈", "희귀 동물도 멀리서 보인다", UpgradeBranch.Hunt, "star", 0, 0, "h_eye1")
                .Cost(Fire, 4).Cost(Wind, 2).Fx(UpgradeEffectKind.SeeRare, 1f),
            N("h_eye_raid", "파수의 눈", "쳐들어온 침입자도 멀리서 보인다", UpgradeBranch.Hunt, "boom", 0, 0, "h_eye1")
                .Cost(Earth, 2).Cost(Fire, 2).Fx(UpgradeEffectKind.SeeRaiders, 1f),
            // 들판: 비행 맵에 동물이 더 많이, 희귀 동물이 더 자주 나온다
            N("h_herd1", "넓은 사냥터", "들판의 동물 · 희귀 동물 · 인기척", UpgradeBranch.Hunt, "sprout", 0, 0, "h_carry1")
                .Steps("들판의 동물 +6%", "들판의 동물 +8%, 희귀 동물 5% 더 자주", "들판의 동물 +10%, 드래곤의 인기척 -3%")
                .Cost(Earth, 2).Cost(Water, 1).FxLv(UpgradeEffectKind.PreyCount, 1.06f, 1.08f, 1.1f).FxAt(1, UpgradeEffectKind.PreyRare, 1.05f).FxAt(2, UpgradeEffectKind.PreyAwareness, 0.97f),
            N("h_herd2", "풍요의 사냥터", "무르익는 들판 · 느는 속도 · 상한", UpgradeBranch.Hunt, "sprout", 0, 0, "h_herd1")
                .Steps("무르익는 들판: 비행 1분마다 들판의 동물 +5% (최대 +25%)", "1분마다 +3%p 더", "최대 +25%p 더")
                .Cost(Earth, 3).Cost(Water, 2).FxAt(0, UpgradeEffectKind.RipenField, 0.05f).FxAt(0, UpgradeEffectKind.RipenCap, 0.25f)
                .FxAt(1, UpgradeEffectKind.RipenField, 0.03f).FxAt(2, UpgradeEffectKind.RipenCap, 0.25f),
            // 살찐 사냥감: 들판의 동물이 크게 자라 잡으면 배가 더 부르다 (힘·무게는 그대로)
            N("h_bigprey", "살찐 사냥감", "동물 크기 · 큰 무리 · 짐 무게", UpgradeBranch.Hunt, "sprout", 0, 0, "h_herd1")
                .Steps("동물이 100% 크게 자란다 (먹이 양 +100%)", "들판의 동물 +6%", "동물이 50% 더 크게 자란다, 매단 먹이 무게 -10%")
                .Cost(Earth, 5).Cost(Water, 2).FxAt(0, UpgradeEffectKind.PreySize, 2f).FxAt(1, UpgradeEffectKind.PreyCount, 1.06f)
                .FxAt(2, UpgradeEffectKind.PreySize, 1.5f).StatAt(2, BuffStat.Payload, 0.9f),
            N("h_rare", "황금 사냥터", "희귀 동물 · 들판의 동물 · 황금빛 열매", UpgradeBranch.Hunt, "star", 0, 0, "h_herd1")
                .Steps("희귀 동물이 11% 더 자주 나온다", "희귀 동물 15% 더 자주, 들판의 동물 +4%", "희귀 동물 19% 더 자주, 황금빛 열매 +5%p")
                .Cost(Fire, 4).Cost(Water, 2).FxLv(UpgradeEffectKind.PreyRare, 1.11f, 1.15f, 1.19f).FxAt(1, UpgradeEffectKind.PreyCount, 1.04f).FxAt(2, UpgradeEffectKind.GardenRare, 0.05f),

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
            T("th_t3", "사람의 갑옷", "드래곤이 갑옷을 입는다. 땅에 닿을 때 피해 -20%, 최대 체력 +10%", Tribe.Human, "bandage", "th_c2").Tier(3).Cost(Earth, 6).Cost(Fire, 3)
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
            T("to_t3", "오크의 완력", "드는 힘 +30%, 날갯짓 상승력 +10%", Tribe.Orc, "claw", "to_c2").Tier(3).Cost(Earth, 6).Cost(Fire, 3)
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
            T("te_t3", "바람 타기", "활공 양력 +15%, 속도 +8%", Tribe.Elf, "wind", "te_c2").Tier(3).Cost(Wind, 6).Cost(Water, 3)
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

        /// <summary>
        /// 레벨마다 다른 효과를 주는 노드: 레벨별 설명을 적는다 (설명 수 = 끝 레벨).
        /// 효과는 StatLv/FxLv(레벨마다 커지는 주 효과)와 StatAt/FxAt(그 레벨에만 붙는 효과)로 단다
        /// </summary>
        static UpgradeNode Steps(this UpgradeNode n, params string[] perLevel)
        {
            n.levelDesc = perLevel;
            n.maxLevel = Mathf.Max(1, perLevel.Length);
            return n;
        }

        /// <summary>레벨마다 커지는 주 효과 (비행 수치 배율, 레벨 0부터 차례로)</summary>
        static UpgradeNode StatLv(this UpgradeNode n, BuffStat stat, params float[] perLevel)
        {
            for (int i = 0; i < perLevel.Length; i++) n.StatAt(i, stat, perLevel[i]);
            return n;
        }

        /// <summary>그 레벨(0부터)에만 붙는 비행 수치 배율</summary>
        static UpgradeNode StatAt(this UpgradeNode n, int level, BuffStat stat, float mult)
        {
            n.effects.Add(new UpgradeEffect { kind = UpgradeEffectKind.FlightStat, stat = stat, value = mult, level = level });
            return n;
        }

        /// <summary>레벨마다 커지는 주 효과 (레벨 0부터 차례로)</summary>
        static UpgradeNode FxLv(this UpgradeNode n, UpgradeEffectKind kind, params float[] perLevel)
        {
            for (int i = 0; i < perLevel.Length; i++) n.FxAt(i, kind, perLevel[i]);
            return n;
        }

        /// <summary>그 레벨(0부터)에만 붙는 효과</summary>
        static UpgradeNode FxAt(this UpgradeNode n, int level, UpgradeEffectKind kind, float value)
        {
            n.effects.Add(new UpgradeEffect { kind = kind, value = value, level = level });
            return n;
        }
    }
}
