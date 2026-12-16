using System;
using System.Collections.Generic;
using DragonRecipe.Flight;
using DragonRecipe.Food;

namespace DragonRecipe.Care
{
    [Serializable]
    public class TraitAmount
    {
        public FoodTrait trait;
        /// <summary>이 성질의 먹이로 흡수한 포만도 누적 (성체 외형 분기용)</summary>
        public float amount;
    }

    /// <summary>성체 모습. 어떤 성질의 먹이를 많이 먹었는지로 정해진다</summary>
    public enum DragonForm
    {
        /// <summary>아직 성체가 아님</summary>
        None,
        /// <summary>얼음 원소를 많이 먹음: 얼음 결정 같은 뿔과 등 가시 (예전 땅 모습 Hunter, R-428. 저장 값 그대로)</summary>
        Frost,
        /// <summary>물 원소를 많이 먹음: 등지느러미와 물빛 비늘</summary>
        Tide,
        /// <summary>불 원소를 많이 먹음: 불꽃 갈기</summary>
        Ember,
        /// <summary>바람 원소를 많이 먹음: 깃 같은 날개 끝</summary>
        Grove,
        /// <summary>골고루 먹음: 무지갯빛 수정</summary>
        Prism,
        /// <summary>빛 원소를 많이 먹음: 금빛 수정 왕관</summary>
        Radiant,
        /// <summary>어둠 원소를 많이 먹음: 검보랏빛 가시</summary>
        Umbra
    }

    /// <summary>먹이 창고에 보관된 먹이 한 개</summary>
    [Serializable]
    public class StoredFood
    {
        public string id;
        /// <summary>희귀 · 익힘 보너스가 적용된 포만도</summary>
        public float satiety;
        public FoodTrait trait;
        public bool rare;
        /// <summary>조합으로 만든 동물 (id는 조합 동물 id). 먹이면 버프가 붙고, 업그레이드 값으로는 못 낸다</summary>
        public bool hybrid;
    }

    /// <summary>도감: 먹이 한 종류의 기록</summary>
    [Serializable]
    public class CodexFood
    {
        public string id;
        public int caught;
        public int rareCaught;
    }

    /// <summary>
    /// 저장되는 드래곤 상태. JsonUtility로 직렬화하므로 Dictionary 대신 List를 쓴다.
    /// </summary>
    [Serializable]
    public class DragonState
    {
        /// <summary>4: 먹이 성질 → 원소 (창고·농장 먹이의 원소를 먹이 id로 다시 붙임)</summary>
        /// <summary>6: 드레이크 속성 고정·볼트/브레스 수련 (R-405)</summary>
        public const int CurrentVersion = 6;

        public int version = CurrentVersion;
        /// <summary>[안 씀] 예전 저장 데이터와 맞추려고 남겨 둔다. 둥지 제목은 성장 단계 이름만 보여 준다</summary>
        public string dragonName = "새끼 드래곤";
        /// <summary>현재 포만도 (0 = 굶주림)</summary>
        public float hunger;
        /// <summary>누적 성장 경험치</summary>
        public float growthXp;
        public GrowthStage stage = GrowthStage.Hatchling;
        /// <summary>마지막으로 시간 경과를 반영한 시각 (UTC ticks)</summary>
        public long lastTickUtc;
        /// <summary>든든한 한 끼 (업그레이드): 이 시각(UTC ticks)까지는 배가 꺼지지 않는다. 0 = 없음</summary>
        public long fullUntilUtc;
        /// <summary>추락으로 다친 상태. 물약, 성장, 시간 경과(injuryHealHours)로 낫는다</summary>
        public bool injured;
        /// <summary>다친 채로 지난 실제 시간 (시간 단위). 다치지 않았으면 0</summary>
        public float injuredHours;
        public int totalFlights;
        public List<TraitAmount> traits = new List<TraitAmount>();

        /// <summary>드레이크가 되는 순간 정해진 속성 (R-405). 그 뒤로는 무엇을 먹어도 바뀌지 않는다</summary>
        public bool elementLocked;
        public FoodTrait element;

        /// <summary>볼트 수련 (R-405): 해츨링부터. 잡아 온 원소 먹이 수</summary>
        public bool boltLearned;
        public int boltProgress;
        /// <summary>브레스 수련 (R-405): 드레이크부터, 볼트를 배운 뒤. 쓰러뜨린 적 수</summary>
        public bool breathLearned;
        public int breathProgress;

        /// <summary>
        /// 별미 (R-407): 둥지에서 희귀 동물을 먹이면 그 원소의 별미가 다음 비행 한 번 동안 걸린다.
        /// delicacyFlights = 남은 비행 수 (0 = 없음)
        /// </summary>
        public FoodTrait delicacy;
        public int delicacyFlights;

        /// <summary>성체가 되는 순간 정해지는 모습</summary>
        public DragonForm form = DragonForm.None;
        /// <summary>몇 번째로 키우는 드래곤인지 (새 알을 부화시킬 때마다 +1)</summary>
        public int generation = 1;

        /// <summary>둥지로 가져온 먹이</summary>
        public List<StoredFood> storage = new List<StoredFood>();

        // 도감은 새 알을 부화시켜도 이어진다
        public List<CodexFood> codexFoods = new List<CodexFood>();
        public List<DragonForm> codexForms = new List<DragonForm>();

        /// <summary>둥지 동물 농장. 새 알을 부화시켜도 이어진다 (버프만 사라짐)</summary>
        public DragonRecipe.Farm.FarmState farm = new DragonRecipe.Farm.FarmState();

        /// <summary>사람·오크·엘프와의 관계 (호감도, 제단, 전쟁). 새 알을 부화시켜도 이어진다</summary>
        public DragonRecipe.Tribes.TribeState tribes = new DragonRecipe.Tribes.TribeState();

        /// <summary>배운 업그레이드. 새 알은 이전 드래곤이 이어 자라는 것이라 그대로 이어진다</summary>
        public DragonRecipe.Upgrades.UpgradeState upgrades = new DragonRecipe.Upgrades.UpgradeState();

        /// <summary>찾은 둥지와 날아오를 둥지. 새 알을 부화시켜도 이어진다</summary>
        public DragonRecipe.Nests.NestState nests = new DragonRecipe.Nests.NestState();

        /// <summary>펫 둥지 (하늘에서 데려온 펫들). 새 알을 부화시켜도 이어진다</summary>
        public PetState pets = new PetState();

        /// <summary>네임드 몬스터를 데려간 기록 (몇 번 날면 새 개체가 돌아오는지, R-346)</summary>
        public List<NamedCapture> named = new List<NamedCapture>();

        /// <summary>돌 고리 길 도전 기록 (길마다 최고 기록, 하루 한 번 보상). 새 알을 부화시켜도 이어진다</summary>
        public DragonRecipe.Nests.RingTrailState ringTrails = new DragonRecipe.Nests.RingTrailState();

        public static DragonState CreateNew(CareSettings s, DateTime nowUtc) => new DragonState
        {
            hunger = s.startingHunger,
            lastTickUtc = nowUtc.Ticks
        };

        public float GetTrait(FoodTrait t)
        {
            foreach (var x in traits)
                if (x.trait == t) return x.amount;
            return 0f;
        }

        public float TotalTraits
        {
            get
            {
                float sum = 0f;
                foreach (var x in traits) sum += x.amount;
                return sum;
            }
        }

        public void AddTrait(FoodTrait t, float amount)
        {
            foreach (var x in traits)
            {
                if (x.trait != t) continue;
                x.amount += amount;
                return;
            }
            traits.Add(new TraitAmount { trait = t, amount = amount });
        }

        public CodexFood Codex(string foodId)
        {
            foreach (var c in codexFoods)
                if (c.id == foodId) return c;
            return null;
        }

        public bool HasForm(DragonForm f) => codexForms.Contains(f);
    }
}
