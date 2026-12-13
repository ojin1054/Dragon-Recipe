using System;
using System.Collections.Generic;
using DragonRecipe.Farm;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>종족마다 다른 병사 전투 방식</summary>
    [Serializable]
    public class TribeCombat
    {
        [Tooltip("이 거리 안에 드래곤이 들어오면 쏜다 (적대일 때)")]
        public float range = 55f;
        [Tooltip("시위를 당기는 시간. 길수록 피할 틈이 크다")]
        public float aimTime = 0.7f;
        public float reloadMin = 2f;
        public float reloadMax = 3.5f;
        public float projectileSpeed = 45f;
        public float damage = 6f;
        [Tooltip("조준 오차 (도)")]
        public float spread = 2.5f;
        [Tooltip("병사 수 (중립 기준). 경계 +1, 적대 +3")]
        public int soldiers = 3;
    }

    /// <summary>호감도 단계별로 주는 축복 (비행 수치 배율)</summary>
    [Serializable]
    public class TribeBlessing
    {
        public List<BuffEffect> friendly = new List<BuffEffect>();
        public List<BuffEffect> revered = new List<BuffEffect>();
    }

    [Serializable]
    public class TribeSettings
    {
        [Header("호감도 범위 / 단계")]
        public float minReputation = -100f;
        public float maxReputation = 100f;
        [Tooltip("이 값 이하 = 적대")]
        public float hostileAt = -60f;
        [Tooltip("이 값 이하 = 경계")]
        public float waryAt = -20f;
        [Tooltip("이 값 이상 = 우호")]
        public float friendlyAt = 20f;
        [Tooltip("이 값 이상 = 숭배")]
        public float reveredAt = 60f;

        [Header("처음 호감도 (세 종족 모두 0에서 시작)")]
        public float startHuman = 0f;
        public float startOrc = 0f;
        public float startElf = 0f;

        [Header("공격받았을 때")]
        [Tooltip("사람·오크가 공격받으면 잃는 호감도")]
        public float attackedLoss = 15f;
        [Tooltip("엘프가 공격받으면 잃는 호감도 (크게 적대)")]
        public float elfAttackedLoss = 40f;
        [Tooltip("사람 ↔ 오크: 상대가 공격받으면 오르는 호감도")]
        public float rivalGain = 10f;
        [Tooltip("사람·오크가 공격받으면 엘프가 미약하게 좋아함")]
        public float elfSideGain = 3f;
        [Tooltip("비행 한 번에 공격으로 오를 수 있는 호감도 상한 (종족마다). 상대 병사를 몰아 쓰러뜨려 한 번에 숭배까지 오르지 못하게 한다 (0 이하 = 상한 없음). 전쟁 승리 보상은 따로다")]
        public float attackGainPerFlight = 15f;
        [Tooltip("엘프 땅(마을 둘레)에서 먹이를 사냥하면 엘프가 잃는 호감도")]
        public float elfLandHuntLoss = 2f;

        [Header("마을 도움 요청 (봉화, R-338)")]
        [Tooltip("비행 한 번에 그 구역 마을 하나가 봉화를 올릴 확률 (적대 종족은 청하지 않는다)")]
        [Range(0f, 1f)] public float questChance = 0.6f;
        [Tooltip("도움을 마치면 그 종족이 주는 호감도 (공격 상한과 따로)")]
        public float questRepGain = 10f;
        [Tooltip("도움을 마치면 받는 경험치")]
        public float questXp = 80f;
        [Tooltip("퀘스트 자리를 알리는 땅 위 원의 반지름 (m)")]
        public float questRingRadius = 14f;
        [Tooltip("원 안에서 이 높이(지면 위, m) 아래로 내려오면 도움을 청하는 인물이 나온다")]
        public float questTalkAltitude = 25f;
        [Tooltip("정지 비행으로 이야기를 듣는 시간 (초)")]
        public float questTalkTime = 6.5f;
        [Tooltip("쫓아낼 사냥꾼 수")]
        public int questHunters = 4;
        [Tooltip("사냥꾼 무리가 자리 잡는 거리 (마을 가장자리에서, m)")]
        public float questHunterDistance = 70f;
        [Tooltip("가져다줄 먹이 수")]
        public int questFoodCount = 2;

        [Header("퀘스트 난이도 (R-379)")]
        [Tooltip("난이도 하가 나올 확률")]
        [Range(0f, 1f)] public float questEasyChance = 0.4f;
        [Tooltip("난이도 중이 나올 확률 (나머지는 상)")]
        [Range(0f, 1f)] public float questNormalChance = 0.35f;
        [Tooltip("난이도 중 보상 배율 (호감도·경험치)")]
        public float questNormalReward = 1.6f;
        [Tooltip("난이도 상 보상 배율 (호감도·경험치)")]
        public float questHardReward = 2.5f;
        [Tooltip("난이도 상 사냥꾼 무리에 더 붙는 사냥꾼 수")]
        public int questHardExtraHunters = 3;
        [Tooltip("난이도 상 사냥꾼 무리 거리 배율")]
        public float questHardHunterDistanceScale = 2.5f;
        [Tooltip("난이도 중 물건 찾기: 마을에서 물건이 떨어진 거리 (m)")]
        public float questNearItemDistance = 230f;

        [Header("희귀 동물 선물 (R-407)")]
        [Tooltip("잡은 희귀 동물을 마을 광장에 내려놓으면 오르는 호감도 (공격으로 오르는 상한과 따로)")]
        public float giftRep = 15f;
        [Tooltip("그 종족이 좋아하는 원소의 희귀 동물이면 오르는 호감도")]
        public float giftFavoriteRep = 25f;
        [Tooltip("마을 가운데에서 이 거리(m) 안, questTalkAltitude 아래로 내려오면 선물로 내려놓는다")]
        public float giftRadius = 22f;

        [Header("시간이 지나면")]
        [Tooltip("비행 한 번마다 호감도가 0 쪽으로 돌아가는 양")]
        public float decayPerFlight = 2f;
        [Tooltip("엘프의 적대감은 잘 안 풀린다 (엘프 호감도가 음수일 때 돌아가는 양)")]
        public float elfGrudgeDecay = 0.4f;

        [Header("제물")]
        [Tooltip("우호일 때 비행 한 번마다 제물이 올 확률")]
        [Range(0f, 1f)] public float friendlyOfferingChance = 0.5f;
        [Tooltip("숭배일 때는 매번 오고, 이 확률로 하나 더")]
        [Range(0f, 1f)] public float reveredExtraChance = 0.5f;
        [Range(0f, 1f)] public float reveredRareChance = 0.25f;
        [Tooltip("엘프는 제물보다 축복을 주는 종족이라 제물 확률에 이 배율")]
        [Range(0f, 1f)] public float elfOfferingScale = 0.5f;
        public string humanOffering = "sheep";
        public string orcOffering = "boar";
        public string elfOffering = "golden_melon";
        [Tooltip("창고가 가득 차 제단에 쌓아 둘 수 있는 제물 수")]
        public int altarCapacity = 6;

        [Header("축복")]
        public TribeBlessing humanBlessing = new TribeBlessing
        {
            friendly = new List<BuffEffect>(),
            revered = new List<BuffEffect> { new BuffEffect { stat = BuffStat.DamageTaken, multiplier = 0.85f } }
        };
        public TribeBlessing orcBlessing = new TribeBlessing
        {
            friendly = new List<BuffEffect> { new BuffEffect { stat = BuffStat.CarryStrength, multiplier = 1.15f } },
            revered = new List<BuffEffect>
            {
                new BuffEffect { stat = BuffStat.CarryStrength, multiplier = 1.3f },
                new BuffEffect { stat = BuffStat.MaxHealth, multiplier = 1.15f }
            }
        };
        public TribeBlessing elfBlessing = new TribeBlessing
        {
            friendly = new List<BuffEffect> { new BuffEffect { stat = BuffStat.Glide, multiplier = 1.08f } },
            revered = new List<BuffEffect>
            {
                new BuffEffect { stat = BuffStat.Glide, multiplier = 1.12f },
                new BuffEffect { stat = BuffStat.StaminaRegen, multiplier = 1.25f }
            }
        };

        [Header("전쟁")]
        [Tooltip("전쟁이 없을 때 비행 한 번마다 새 전쟁이 일어날 확률")]
        [Range(0f, 1f)] public float warStartChance = 0.2f;
        [Tooltip("전쟁이 끝나고 다음 전쟁까지 최소 비행 횟수")]
        public int warCooldown = 4;
        [Tooltip("전쟁이 이어지는 비행 횟수")]
        public int warDuration = 3;
        [Tooltip("사람-오크 / 사람-엘프 / 오크-엘프 전쟁이 일어날 비율")]
        public float warWeightHumanOrc = 3f;
        public float warWeightHumanElf = 1f;
        public float warWeightOrcElf = 1f;
        [Tooltip("이 단계 이상인 편만 드래곤에게 참여를 요청한다")]
        public Standing requestFrom = Standing.Friendly;
        [Tooltip("요청을 거절하면 요청한 편이 잃는 호감도")]
        public float declineLoss = 5f;
        [Tooltip("참전하는 순간 적 편이 잃는 호감도")]
        public float joinEnemyLoss = 10f;

        [Header("수호신 동맹")]
        [Tooltip("호감도가 이 아래로 떨어지면 동맹을 거둔다 (숭배 60 → 이 값까지는 버틴다)")]
        public float allianceBreakAt = 40f;
        [Tooltip("청을 거절하면 다시 청하러 오기까지의 비행 횟수")]
        public int pleaRetryFlights = 10;
        [Tooltip("동맹을 맺으면 맞수 종족(사람↔오크)이 잃는 호감도")]
        public float rivalAllianceLoss = 15f;
        [Tooltip("동맹 종족을 공격하면 (배신) 공격 피해에 더해 잃는 호감도")]
        public float betrayalLoss = 30f;
        [Tooltip("배신한 뒤 다시 청하러 오기까지의 비행 횟수")]
        public int betrayalCooldown = 20;
        [Tooltip("동맹 종족이 비행마다 제물을 하나 더 보낼 확률 (엘프는 엘프 제물 배율이 곱해진다)")]
        [Range(0f, 1f)] public float allyExtraOfferingChance = 0.5f;
        [Range(0f, 1f)] public float baseWinChance = 0.5f;
        [Tooltip("참전 중 적 편을 한 번 공격할 때마다 오르는 승률")]
        public float winChancePerAttack = 0.04f;
        [Tooltip("적이 편든 쪽 마을까지 뚫고 들어올 때마다 깎이는 승률")]
        public float breachPenalty = 0.08f;
        [Range(0f, 1f)] public float minWinChance = 0.05f;
        [Range(0f, 1f)] public float maxWinChance = 0.95f;
        [Tooltip("적이 마을까지 뚫고 들어오면 편든 쪽이 잃는 호감도 (지켜 주지 못함)")]
        public float breachRepLoss = 2f;

        [Header("둥지 습격 (적대인 종족이 둥지를 털러 온다)")]
        [Tooltip("적대인 종족이 비행 한 번마다 둥지를 습격하러 올 확률")]
        [Range(0f, 1f)] public float nestRaidChance = 0.6f;
        [Tooltip("이륙 뒤 습격대가 마을을 떠날 때까지 (초)")]
        public float nestRaidDelay = 15f;
        [Tooltip("습격대 인원")]
        public int nestRaidSize = 4;
        [Tooltip("둥지 아래에서 이 반경 안에 닿으면 창고를 턴다")]
        public float nestRaidReach = 12f;
        [Tooltip("습격대 한 명이 둥지에 닿을 때마다 잃는 창고 먹이 수")]
        public int nestRaidLootPerRaider = 1;

        [Header("방어전 (참전 중 비행)")]
        [Tooltip("비행 한 번에 몰려오는 적 무리 수")]
        public int raidWaves = 3;
        [Tooltip("이륙 뒤 첫 무리가 나타날 때까지 (초)")]
        public float raidFirstDelay = 6f;
        public float raidInterval = 25f;
        [Tooltip("첫 무리 병사 수, 무리마다 늘어나는 수")]
        public int raidBaseSize = 3;
        public int raidGrowth = 2;
        [Tooltip("편든 쪽 마을에서 이만큼 떨어진 곳(적 마을 쪽)에서 나타난다")]
        public float raidSpawnDistance = 110f;
        public float raidSpeed = 3.2f;
        [Tooltip("마을 가운데에서 이 반경 안에 들어오면 뚫린 것")]
        public float breachRadius = 14f;
        [Tooltip("방어전 침입자를 쓰러뜨릴 때 호감도 변화 배율 (승률에는 한 명당 그대로 반영)")]
        [Range(0f, 1f)] public float raiderRepScale = 0.25f;
        [Tooltip("비행 한 번 동안 마을이 버티는 횟수 (방어 게이지 칸 수)")]
        public int villageDefense = 5;
        [Tooltip("편든 쪽 병사도 다가오는 적을 쏜다. 재장전 시간 배율 (클수록 덜 돕는다)")]
        public float allyReloadScale = 2.2f;
        [Tooltip("망루 높이 (참전하면 여기서 이륙)")]
        public float watchtowerHeight = 16f;
        [Header("전쟁 맵 (참전 중 비행 전용 전장)")]
        [Tooltip("비행 한 번에 몰려오는 적 무리 수")]
        public int warWaves = 5;
        [Tooltip("이륙 뒤 첫 무리가 출발할 때까지 (초)")]
        public float warFirstDelay = 3f;
        public float warInterval = 16f;
        [Tooltip("첫 무리 병사 수(세 라인 합), 무리마다 늘어나는 수. 적은 드래곤과 편든 종족을 함께 상대하니 많다")]
        public int warBaseSize = 24;
        public int warGrowth = 6;
        [Tooltip("한 라인에서 한 줄에 서는 병사 수 (넘치면 뒷줄로)")]
        public int warRankWidth = 6;
        [Tooltip("한꺼번에 살아 있는 침입자 최대 수 (성능)")]
        public int warMaxRaiders = 90;
        [Tooltip("성채에서 적 진영까지 거리 중 라인 마을이 서는 자리 (0 성채 ~ 1 적 진영)")]
        [Range(0.2f, 0.8f)] public float warLaneVillageAt = 0.4f;
        [Tooltip("적 전진기지가 서는 자리: 적 진영에서 성채 쪽으로 거리 비율 (0 적 진영 ~ 1 성채, R-352)")]
        [Range(0.1f, 0.5f)] public float warEnemyBaseAt = 0.3f;
        [Tooltip("가운데 라인에서 좌우 라인 마을까지 거리")]
        public float warLaneSpread = 300f;
        [Tooltip("라인 마을 하나를 무너뜨리는 데 닿아야 하는 침입자 수")]
        public int warVillageHits = 6;
        [Tooltip("라인 마을마다 서 있는 편든 쪽 병사 수")]
        public int warLaneSoldiers = 4;
        [Tooltip("라인 마을을 점령한 적이 남겨 두는 수비대 수 (드래곤을 쏜다)")]
        public int warOccupyGarrison = 4;
        [Tooltip("편든 쪽이 무리마다 세 라인으로 보내는 병사 수(합), 무리마다 늘어나는 수. 적보다 적다")]
        public int warAllyBaseSize = 9;
        public int warAllyGrowth = 3;
        [Tooltip("한꺼번에 행군하는 편든 쪽 병사 최대 수 (성능)")]
        public int warMaxAllies = 40;
        public float warRaidSpeed = 4.5f;
        [Tooltip("이만큼 진영에 닿아야 한 번 뚫린 것으로 센다 (방어 칸·승률·호감도)")]
        public int warRaidersPerBreach = 5;
        [Tooltip("적 진영 가운데에서 이만큼 앞(편든 쪽으로)에서 출발한다")]
        public float warSpawnAhead = 25f;
        [Tooltip("편든 쪽 병사가 적 진영에 이만큼 닿을 때마다 역습 한 번 (승률이 오른다)")]
        public int warPushesPerGain = 5;
        [Tooltip("역습 한 번이 승률에 주는 몫 (드래곤이 적 편을 한 번 공격한 것의 몇 배)")]
        public float warPushGain = 1f;

        [Header("포탑 (라인·마을을 지키는 탑)")]
        [Tooltip("탑 체력. 병사 한 번 공격 = 1")]
        public float towerHp = 30f;
        [Tooltip("드래곤 스킬 피해가 탑에 들어갈 때의 배율 (병사는 스킬 피해 1에 쓰러진다)")]
        public float towerSkillScale = 4f;
        [Tooltip("탑이 쏘는 거리 (m)")]
        public float towerRange = 42f;
        [Tooltip("탑이 한 번 쏘고 다시 쏘기까지 (s)")]
        public float towerReload = 2.6f;
        [Tooltip("탑이 쏘는 쇠뇌 화살 속도 (m/s)")]
        public float towerBoltSpeed = 60f;
        [Tooltip("탑 화살이 드래곤에 주는 피해")]
        public float towerDamage = 10f;
        [Tooltip("병사가 탑을 치려고 멈추는 거리 (탑 가운데에서, m)")]
        public float towerSiegeRange = 9f;
        [Tooltip("탑을 무너뜨리면 승률에 주는 몫 (드래곤이 적 편을 한 번 공격한 것의 몇 배)")]
        public float towerRazeGain = 2f;
        [Tooltip("전쟁 맵: 탑이 서는 자리 (라인 마을에서 적 진영까지의 비율). 편든 쪽 탑 / 적 쪽 탑")]
        [Range(0f, 1f)] public float warAllyTowerAt = 0.3f;
        [Range(0f, 1f)] public float warEnemyTowerAt = 0.78f;
        [Tooltip("평소 비행 맵: 싸우는 두 마을이 적 마을 쪽에 세우는 탑 수")]
        public int villageWarTowers = 2;

        [Header("전쟁터 진군 (평소 비행 맵)")]
        [Tooltip("두 군대가 전쟁터 가운데에서 이만큼 떨어진 곳에서 출발해 서로를 향해 진군한다 (m)")]
        public float warMarchStart = 45f;
        [Tooltip("진군 속도 (m/s)")]
        public float warMarchSpeed = 2.4f;
        [Tooltip("근접전·화살에 쓰러진 병사가 다시 일어나지 못할 확률 (전사)")]
        [Range(0f, 1f)] public float warFallChance = 0.35f;
        [Tooltip("이기면 편든 쪽이 오르는 호감도")]
        public float winGain = 25f;
        [Tooltip("지면 편든 쪽이 잃는 호감도")]
        public float loseLoss = 10f;
        [Tooltip("이기면 받는 제물 수 (편든 종족의 제물)")]
        public int winOfferings = 3;
        [Range(0f, 1f)] public float winRareChance = 0.5f;
        [Tooltip("이기면 붙는 승전 축복이 유지되는 비행 횟수")]
        public int victoryFlights = 3;
        public List<BuffEffect> victoryBlessing = new List<BuffEffect>
        {
            new BuffEffect { stat = BuffStat.Speed, multiplier = 1.1f },
            new BuffEffect { stat = BuffStat.MaxStamina, multiplier = 1.15f }
        };
        [Tooltip("진 종족은 이 비행 횟수 동안 병력이 줄어든다")]
        public int weakenedFlights = 3;

        [Header("병사")]
        [Tooltip("경계 단계에서 이 반경(마을 둘레) 안에 들어와야 쏜다")]
        public float territoryRadius = 45f;
        public TribeCombat humanCombat = new TribeCombat();
        [Tooltip("오크: 무거운 창. 느리고 아프다")]
        public TribeCombat orcCombat = new TribeCombat
        {
            range = 40f, aimTime = 1f, reloadMin = 3f, reloadMax = 4.5f, projectileSpeed = 32f, damage = 14f, spread = 4f, soldiers = 4
        };
        [Tooltip("엘프: 저격. 멀리서 정확하지만 시위를 오래 당긴다")]
        public TribeCombat elfCombat = new TribeCombat
        {
            range = 85f, aimTime = 1.2f, reloadMin = 3f, reloadMax = 5f, projectileSpeed = 70f, damage = 9f, spread = 0.8f, soldiers = 2
        };

        public TribeCombat Combat(Tribe t) => t switch
        {
            Tribe.Orc => orcCombat,
            Tribe.Elf => elfCombat,
            _ => humanCombat
        };

        public TribeBlessing Blessing(Tribe t) => t switch
        {
            Tribe.Orc => orcBlessing,
            Tribe.Elf => elfBlessing,
            _ => humanBlessing
        };

        public string OfferingFood(Tribe t) => t switch
        {
            Tribe.Orc => orcOffering,
            Tribe.Elf => elfOffering,
            _ => humanOffering
        };

        public float StartReputation(Tribe t) => t switch
        {
            Tribe.Orc => startOrc,
            Tribe.Elf => startElf,
            _ => startHuman
        };
    }
}
