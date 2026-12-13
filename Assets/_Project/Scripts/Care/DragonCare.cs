using System;
using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Farm;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Tribes;
using DragonRecipe.Upgrades;
using UnityEngine;

namespace DragonRecipe.Care
{
    /// <summary>비행 한 번이 드래곤에게 남긴 결과 (둥지 / 결과 화면에 아이콘으로 표시)</summary>
    public class FlightCareReport
    {
        public int foodCount;
        /// <summary>잡은 먹이 전부</summary>
        public List<FoodData> foods = new List<FoodData>();
        /// <summary>비행 중에 먹은 먹이</summary>
        public List<FoodData> eaten = new List<FoodData>();
        /// <summary>둥지까지 들고 와 창고에 넣은 먹이</summary>
        public List<FoodData> stored = new List<FoodData>();
        /// <summary>추락하며 떨어뜨린 먹이</summary>
        public List<FoodData> dropped = new List<FoodData>();
        /// <summary>창고가 가득 차 버린 먹이</summary>
        public List<FoodData> overflow = new List<FoodData>();
        /// <summary>처음으로 잡아 도감에 새로 오른 먹이</summary>
        public List<FoodData> newInCodex = new List<FoodData>();
        public int rareCount;

        // 비행 중에 먹은 먹이가 남긴 것
        public float absorbed;
        public float wasted;
        public float xpGained;
        /// <summary>이번 비행에서 사냥·전투·아슬아슬한 비행으로 번 경험치 (xpGained에 들어 있다)</summary>
        public float flightXp;
        public int daringCatches;
        public int nearMisses;
        public int kills;
        /// <summary>둥지 습격대가 창고에서 털어 간 먹이</summary>
        public List<FoodData> raided = new List<FoodData>();
        /// <summary>이번 비행에서 데려와 펫 둥지에 들인 펫</summary>
        public List<Pet> newPets = new List<Pet>();
        public bool injured;
        public bool grew;
        /// <summary>이번 비행으로 볼트·브레스를 배웠다 (R-405)</summary>
        public bool learnedBolt;
        public bool learnedBreath;
        public GrowthStage newStage;
        public DragonForm newForm;
    }

    /// <summary>
    /// 씬을 넘나드는 드래곤 상태 관리 (정적). 각 씬의 부트스트랩이 EnsureLoaded를 호출한다.
    /// </summary>
    public static class DragonCare
    {
        public static GameConfig Config { get; private set; }
        public static DragonState State { get; private set; }
        public static bool IsLoaded => State != null && Config != null;
        public static FlightCareReport LastFlightReport { get; private set; }

        /// <summary>테스트에서 시간을 조작할 때 사용</summary>
        public static Func<DateTime> Clock = () => DateTime.UtcNow;

        public static event Action<GrowthStage> StageChanged;
        /// <summary>둥지에서 창고 먹이를 먹임</summary>
        public static event Action<FeedOutcome> Fed;
        /// <summary>새 알을 부화시킴</summary>
        public static event Action Hatched;
        /// <summary>농장 동물·조합·버프가 바뀜</summary>
        public static event Action FarmChanged;
        /// <summary>끝난 조합을 거둠 (성공 / 실패 연출용)</summary>
        public static event Action<List<CombineResult>> CombinesCollected;
        /// <summary>종족 호감도·제단·전쟁이 바뀜</summary>
        public static event Action TribesChanged;
        /// <summary>업그레이드를 배움</summary>
        public static event Action UpgradesChanged;

        public static void EnsureLoaded(GameConfig config)
        {
            if (config) Config = config;
            if (State != null || Config == null) return;

            if (!SaveSystem.TryLoad(out var s) || s.version <= 0)
                s = DragonState.CreateNew(Config.care, Clock());
            Migrate(s);
            State = s;
            Tick();
            Save();
        }

        /// <summary>예전 저장 파일에 없던 값 채우기</summary>
        static void Migrate(DragonState s)
        {
            s.storage ??= new List<StoredFood>();
            s.pets ??= new PetState();
            NamedLogic.Normalize(s.pets);
            s.named ??= new List<NamedCapture>();
            s.codexFoods ??= new List<CodexFood>();
            s.codexForms ??= new List<DragonForm>();
            s.farm ??= new FarmState();
            s.farm.animals ??= new List<FarmAnimal>();
            s.farm.jobs ??= new List<CombineJob>();
            s.farm.buffs ??= new List<ActiveBuff>();
            s.farm.recipes ??= new List<RecipeRecord>();
            s.farm.garden ??= new List<GardenPlot>();
            s.upgrades ??= new UpgradeState();
            s.upgrades.owned ??= new List<string>();
            UpgradeLogic.MigrateLevels(s.upgrades); // 예전에 한 번 배운 것 = 끝 레벨
            s.nests ??= new DragonRecipe.Nests.NestState();
            s.nests.discovered ??= new List<string>();
            s.nests.hunts ??= new List<DragonRecipe.Nests.NestHunt>();
            if (string.IsNullOrEmpty(s.nests.current)) s.nests.current = DragonRecipe.Nests.NestCatalog.HomeId;
            s.tribes ??= TribeLogic.CreateNew(Config.tribes ?? new TribeSettings());
            TribeLogic.Ensure(s.tribes, Config.tribes ?? new TribeSettings());
            if (s.generation <= 0) s.generation = 1;
            if (s.version < 4) CareLogic.RetagElements(s, ElementOf);
            if (s.version < 5) CareLogic.FoldHeldElements(s, Config.care, ElementOf); // 빛·어둠 보류 (R-375)
            if (s.version < 6) SkillLearning.MigrateOldSave(s); // 이미 쓰던 스킬은 배운 것으로 (R-405)
            if (s.stage == GrowthStage.Adult && s.form == DragonForm.None)
            {
                s.form = SkillLearning.AdultForm(s, Config.care);
                if (!s.codexForms.Contains(s.form)) s.codexForms.Add(s.form);
            }
            s.version = DragonState.CurrentVersion;
        }

        /// <summary>먹이 id의 원소 (모르는 id면 null)</summary>
        static FoodTrait? ElementOf(string id)
        {
            if (Config == null || Config.foods == null) return null;
            foreach (var f in Config.foods)
                if (f && f.id == id) return f.trait;
            return null;
        }

        /// <summary>흐른 시간만큼 허기 반영 (매 프레임 불러도 됨)</summary>
        public static void Tick()
        {
            if (!IsLoaded) return;
            CareLogic.ApplyElapsed(State, Care, Clock());
            // 정기 제물 (종족 1단 업그레이드): 시간이 찬 만큼 제단에 올리고, 창고에 자리가 있으면 옮긴다
            if (UpgradeLogic.TickOfferings(State, TribeSettings, Upgrades, Clock()) > 0)
            {
                CollectOfferings();
                Save();
                TribesChanged?.Invoke();
            }
        }

        public static void Save()
        {
            if (State != null) SaveSystem.Save(State);
        }

        public static DragonStageData CurrentStageData => IsLoaded ? Config.StageData(State.stage) : null;

        public static FoodData FindFood(string id) => Config ? Config.FindFood(id) : null;

        /// <summary>현재 단계 + 굶주림 + 농장 버프를 반영한 비행 수치</summary>
        public static FlightParams CurrentFlightParams()
        {
            var data = CurrentStageData;
            if (data == null) return new FlightParams();
            Tick();
            var p = CareLogic.FlightParamsFor(data.FlightWithStats(CareStats.Base()), State, Config.care); // 능력치(힘·스태미나·체력) → 굶주림 → 버프
            p = FarmBuffs.Apply(p, State.farm.buffs);
            p = FarmBuffs.Apply(p, new[] { PenLessons.Buff(State.farm, Config.combineTable) }); // 우리 동물을 지켜보며 배운 것
            p = FarmBuffs.Apply(p, new[] { Upgrades.AsBuff() }); // 배운 업그레이드
            p = FarmBuffs.Apply(p, TribeLogic.Blessings(State.tribes, TribeSettings));
            // 데리고 나온 펫 (화물·유틸 펫의 효과. 공격 펫은 따로 공격한다)
            p = FarmBuffs.Apply(p, new[] { PetLogic.Buff(PetLogic.Sortie(State.pets, Upgrades.petSlots)) }); // 배고픈 펫은 따라 나오지 않는다
            p.allowHover = Upgrades.hover; // 정지 비행 업그레이드
            p.allowCobra = Upgrades.cobra; // 코브라 기동 업그레이드
            p.turnSlingshot = Upgrades.turnSlingshot; // 선회 탄력
            p.Tricks = Upgrades.tricks.Clone(); // 두 번째 숨·튕겨 오르기·들판 착지 등 (R-347)
            return p;
        }

        /// <summary>
        /// 비행 결과 반영: 비행 중에 먹은 먹이는 바로 배를 채우고, 들고 온 먹이는 창고로,
        /// 떨어뜨린 먹이는 잃는다. 잡은 먹이는 모두 도감에 기록된다.
        /// </summary>
        public static FlightCareReport ApplyFlightResult(FlightResult result)
        {
            if (!IsLoaded || result == null) return null;
            Tick();

            var report = new FlightCareReport { foodCount = result.caught.Count, injured = result.Injured };

            // 성장 관문: 둥지 둘레에서 잡아 온 것을 먼저 센다 (떨어뜨린 것은 빼고)
            foreach (var c in result.caught)
                if (c.food != null && !c.dropped && !string.IsNullOrEmpty(c.nestId))
                    DragonRecipe.Nests.NestLogic.RecordHunt(State.nests, c.nestId);

            foreach (var c in result.caught)
            {
                if (c.food == null) continue;
                report.foods.Add(c.food);
                if (c.rare) report.rareCount++;
                if (State.Codex(c.food.id) == null && !report.newInCodex.Contains(c.food)) report.newInCodex.Add(c.food);
                CareLogic.RecordCatch(State, c.food.id, c.rare);

                if (c.eaten)
                {
                    report.eaten.Add(c.food);
                    var o = CareLogic.Feed(State, Config.care, c.satiety, c.food.trait);
                    CareLogic.BigMeal(State, c.satiety, c.rare, Upgrades.bigMealHours, Upgrades.bigMealRare, Clock()); // 든든한 한 끼
                    report.absorbed += o.absorbed;
                    report.wasted += o.wasted;
                    report.xpGained += o.xpGained;
                    if (o.stageChanged)
                    {
                        report.grew = true;
                        report.newStage = o.newStage;
                        if (o.newForm != DragonForm.None) report.newForm = o.newForm;
                    }
                }
                else if (c.dropped)
                {
                    report.dropped.Add(c.food);
                }
                else if (c.given)
                {
                    // 마을 도움 요청으로 준 먹이 (R-338): 창고에 들어가지 않는다
                }
                else if (CareLogic.Store(State, StoreCare, c.food.id, c.satiety, c.food.trait, c.rare))
                {
                    report.stored.Add(c.food);
                }
                else
                {
                    report.overflow.Add(c.food);
                }
            }

            // 펫: 따라 나갔던 펫은 배가 고파진다. 착지대로 데려온 네임드는 펫 창고에 들인다 (개체 수치는 이때 무작위, 둥지에서 확인)
            State.pets ??= new PetState();
            State.named ??= new List<NamedCapture>();
            NamedLogic.AfterSortie(PetLogic.Sortie(State.pets, Upgrades.petSlots));
            foreach (var species in result.capturedPets)
            {
                var pet = PetLogic.Roll(species, _petRng);
                if (!PetLogic.Add(State.pets, pet, Upgrades.petSlots)) continue;
                report.newPets.Add(pet);
                if (NamedLogic.IsNamed(species)) NamedLogic.RecordCapture(State.named, species, State.totalFlights + 1);
            }

            // 둥지 습격: 비행하는 동안 습격대가 둥지에 닿았으면 창고를 털렸다
            ApplyNestRaid(report);

            // 성장 경험치: 먹어서가 아니라 비행에서 번 만큼 자란다
            var grow = new FeedOutcome { newStage = State.stage };
            report.flightXp = CareLogic.GainXp(State, Config.care, result.xp, ref grow);
            report.xpGained += report.flightXp;
            report.daringCatches = result.daringCatches;
            report.nearMisses = result.nearMisses;
            report.kills = result.kills;
            if (grow.stageChanged)
            {
                report.grew = true;
                report.newStage = grow.newStage;
                if (grow.newForm != DragonForm.None) report.newForm = grow.newForm;
            }

            // 경험치가 문턱에서 기다리고 있었다면, 관문 둥지에서 잡아 온 것만으로 자란다
            grow = new FeedOutcome { newStage = State.stage };
            if (CareLogic.TryGrow(State, Config.care, ref grow))
            {
                report.grew = true;
                report.newStage = grow.newStage;
                if (grow.newForm != DragonForm.None) report.newForm = grow.newForm;
            }

            // 스킬 수련 (R-405): 원소 먹이를 잡아 오면 볼트, 드레이크가 되어 적을 쓰러뜨리면 브레스
            int elementCatches = 0;
            foreach (var c in result.caught)
                if (c.food != null && !c.dropped && FoodElements.IsElement(c.food.trait)) elementCatches++;
            var learned = SkillLearning.AfterFlight(State, Config.care, elementCatches, result.kills);
            report.learnedBolt = learned.learnedBolt;
            report.learnedBreath = learned.learnedBreath;

            // 생명의 둥지: 돌아오면 확률로 낫는다. 이번 비행에서 먹고 자랐으면 꼭 낫는다
            if (result.Injured)
            {
                State.injured = !report.grew && UnityEngine.Random.value >= Upgrades.healChance;
                State.injuredHours = 0f; // 새로 다쳤으면 낫는 시간을 처음부터 센다
            }
            State.totalFlights++;
            DelicacyLogic.AfterFlight(State); // 별미는 비행 한 번 동안 (R-407)
            // 버프는 비행 횟수로 유지된다: 한 번 날고 오면 1씩 줄어든다
            if (State.farm.buffs.Count > 0)
            {
                FarmLogic.CountDownBuffs(State.farm);
                FarmChanged?.Invoke();
            }
            // 종족: 호감도가 조금 돌아가고, 제물이 오고, 전쟁이 진행된다
            LastTribeReport = TribeLogic.AfterFlight(State.tribes, TribeSettings, () => UnityEngine.Random.value);
            CollectOfferings();
            TribesChanged?.Invoke();
            LastFlightReport = report;
            Save();

            if (report.grew) StageChanged?.Invoke(report.newStage);
            return report;
        }

        /// <summary>
        /// 펫에게 창고 먹이 하나를 먹인다 (R-346): 조합 동물이 아닌 것 중 포만도가 가장 낮은 것부터. 창고가 비었거나 배부르면 false
        /// </summary>
        public static bool FeedPet(int petIndex)
        {
            if (!IsLoaded || State.pets == null || petIndex < 0 || petIndex >= State.pets.pets.Count) return false;
            var pet = State.pets.pets[petIndex];
            if (pet.hunger >= NamedLogic.HungerFull - 0.001f) return false;
            int pick = -1;
            for (int i = 0; i < State.storage.Count; i++)
            {
                var f = State.storage[i];
                if (f.hybrid) continue;
                if (pick < 0 || f.satiety < State.storage[pick].satiety) pick = i;
            }
            if (pick < 0 || !NamedLogic.Feed(pet)) return false;
            State.storage.RemoveAt(pick);
            Save();
            return true;
        }

        /// <summary>둥지 펫 창고에서 처음 눌러 펫의 개체 수치를 확인한다 (R-346). 이미 확인했으면 false</summary>
        public static bool RevealPet(int petIndex)
        {
            if (!IsLoaded || State.pets == null || petIndex < 0 || petIndex >= State.pets.pets.Count) return false;
            if (!NamedLogic.Reveal(State.pets.pets[petIndex])) return false;
            Save();
            return true;
        }

        /// <summary>둥지에서 창고 먹이 하나를 먹인다. 배가 꽉 찼으면 false</summary>
        public static bool FeedFromStorage(int index)
        {
            if (!IsLoaded) return false;
            Tick();
            // 바구니의 조합 동물: 우리 동물처럼 먹인다 (성질 비율대로 + 버프)
            if (index >= 0 && index < State.storage.Count && State.storage[index].hybrid)
            {
                if (!FarmReady || !Config.combineTable) return false;
                var a = StorageAnimal(index);
                State.farm.animals.Add(a);
                if (!FarmLogic.Feed(State.farm, Config.farm, Config.combineTable, State, Config.care, a.uid, out var ho))
                {
                    State.farm.animals.Remove(a);
                    return false;
                }
                State.storage.RemoveAt(index);
                Save();
                FarmChanged?.Invoke();
                Fed?.Invoke(ho.feed);
                if (ho.feed.stageChanged) StageChanged?.Invoke(ho.feed.newStage);
                return true;
            }
            var food = index >= 0 && index < State.storage.Count ? State.storage[index] : null;
            if (!CareLogic.FeedFromStorage(State, Config.care, index, out var o)) return false;
            if (food != null) CareLogic.BigMeal(State, food.satiety, food.rare, Upgrades.bigMealHours, Upgrades.bigMealRare, Clock()); // 든든한 한 끼
            if (food != null) DelicacyLogic.Serve(State, food.trait, food.rare, food.hybrid); // 별미: 희귀 동물이면 다음 비행 동안 (R-407)
            Save();
            Fed?.Invoke(o);
            if (o.stageChanged) StageChanged?.Invoke(o.newStage);
            return true;
        }

        // ───────────── 동물 농장 ─────────────

        public static FarmState Farm => State?.farm;
        public static FarmSettings FarmSettings => Config ? Config.farm : null;
        public static CombineTable CombineTable => Config ? Config.combineTable : null;
        static bool FarmReady => IsLoaded && Config.farm != null;

        /// <summary>
        /// [임시] 창고 먹이를 산 채로 우리에 옮긴다. 포획해서 바로 데려오는 기능이 합쳐지면 그쪽으로 바꾼다.
        /// 우리가 가득 차면 false
        /// </summary>
        public static bool MoveStorageToFarm(int index)
        {
            if (!FarmReady || index < 0 || index >= State.storage.Count) return false;
            var f = State.storage[index];
            var moved = FarmLogic.AddAnimal(State.farm, Config.farm, f.id, f.trait, f.satiety, f.rare);
            if (moved == null) return false;
            moved.hybrid = f.hybrid;
            State.storage.RemoveAt(index);
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>우리의 동물을 바구니로 돌려보낸다. 바구니가 가득 차면 false</summary>
        public static bool MoveFarmToStorage(string uid)
        {
            if (!FarmReady) return false;
            var a = FarmLogic.Find(State.farm, uid);
            if (a == null || !CareLogic.Store(State, StoreCare, a.id, a.satiety, a.trait, a.rare, a.hybrid)) return false;
            FarmLogic.RemoveAnimal(State.farm, uid);
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>우리의 동물을 놓아준다 (되돌릴 수 없다)</summary>
        public static bool ReleaseFarmAnimal(string uid)
        {
            if (!FarmReady || FarmLogic.RemoveAnimal(State.farm, uid) == null) return false;
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>바구니의 동물·식물 하나를 놓아준다 (되돌릴 수 없다)</summary>
        public static bool ReleaseFromStorage(int index)
        {
            if (!FarmReady || index < 0 || index >= State.storage.Count) return false;
            State.storage.RemoveAt(index);
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// 진행 중인 조합(jobIndex)에 우리 동물(uid)이나 바구니 먹이(창고 index)를 넣어 시간을 줄인다.
        /// uid가 null이면 index를 쓴다
        /// </summary>
        public static bool BoostCombine(int jobIndex, string uid, int storageIndex)
        {
            if (!FarmReady || jobIndex < 0 || jobIndex >= State.farm.jobs.Count) return false;
            var a = uid != null ? FarmLogic.Find(State.farm, uid) : StorageAnimal(storageIndex);
            if (!FarmLogic.BoostCombine(State.farm, Config.farm, State.farm.jobs[jobIndex], a, Clock())) return false;
            if (uid == null) State.storage.RemoveAt(storageIndex);
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>업그레이드를 반영한 조합 시간 배율</summary>
        public static float CombineTimeScale => IsLoaded ? Upgrades.combineTime : 1f;

        // ───────────── 텃밭 ─────────────

        /// <summary>업그레이드를 반영한 텃밭 자라는 시간 배율</summary>
        public static float GardenGrowScale => IsLoaded ? Upgrades.gardenGrowth : 1f;

        /// <summary>텃밭 칸을 칸 수만큼 채운다 (새 칸은 지금부터 자란다). 둥지에서 자주 불러도 된다</summary>
        public static void TendGarden()
        {
            if (!FarmReady) return;
            if (!GardenLogic.Ensure(State.farm, Config.farm, Clock(), GardenGrowScale)) return;
            Save();
            FarmChanged?.Invoke();
        }

        /// <summary>바구니에 자리가 있는가 (텃밭에서 거둘 수 있나)</summary>
        public static bool StorageHasRoom => IsLoaded && (DevCheats.UnlimitedStorage || State.storage.Count < Care.storageCapacity);

        /// <summary>
        /// 다 자란 텃밭 칸을 거둬 바구니에 넣는다. 도감에는 잡은 것처럼 남는다.
        /// 덜 자랐거나 바구니가 가득 찼으면 false
        /// </summary>
        public static bool HarvestGarden(int index)
        {
            if (!FarmReady || !StorageHasRoom) return false;
            var s = Config.farm;
            float rareChance = s.gardenRareChance + Upgrades.gardenRare;
            if (!GardenLogic.Harvest(State.farm, s, index, Clock(), GardenGrowScale, rareChance, null, out var id, out bool rare))
                return false;
            var food = FindFood(id);
            float satiety = (food ? food.satiety : 5f) * (rare ? s.gardenRareSatiety : 1f);
            CareLogic.Store(State, StoreCare, id, satiety, food ? food.trait : FoodTrait.None, rare);
            CareLogic.RecordCatch(State, id, rare);
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>텃밭 칸(index)에 심을 식물을 바꾼다 (자라던 것은 버리고 새로 자란다)</summary>
        public static bool ReplantGarden(int index, string foodId)
        {
            if (!FarmReady) return false;
            if (!GardenLogic.Replant(State.farm, Config.farm, index, foodId, Clock(), GardenGrowScale)) return false;
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// 자라는 중인 텃밭 칸(index)에 우리 동물(uid)이나 바구니 먹이(창고 index)를 넣어 시간을 줄인다.
        /// uid가 null이면 창고 index를 쓴다
        /// </summary>
        public static bool BoostGarden(int plotIndex, string uid, int storageIndex)
        {
            if (!FarmReady) return false;
            var a = uid != null ? FarmLogic.Find(State.farm, uid) : StorageAnimal(storageIndex);
            if (!GardenLogic.Boost(State.farm, Config.farm, plotIndex, a, Clock())) return false;
            if (uid == null) State.storage.RemoveAt(storageIndex);
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>우리의 동물을 드래곤에게 먹인다. 배가 꽉 찼으면 false</summary>
        public static bool FeedFarmAnimal(string uid)
        {
            if (!FarmReady) return false;
            Tick();
            if (!FarmLogic.Feed(State.farm, Config.farm, Config.combineTable, State, Config.care, uid, out var o)) return false;
            Save();
            FarmChanged?.Invoke();
            Fed?.Invoke(o.feed);
            if (o.feed.stageChanged) StageChanged?.Invoke(o.feed.newStage);
            return true;
        }

        public static CombineBlock CanCombine(string uidA, string uidB, out CombineRecipe recipe)
        {
            recipe = null;
            if (!FarmReady || !Config.combineTable) return CombineBlock.NoRecipe;
            return FarmLogic.CanCombine(State.farm, Config.farm, Config.combineTable, uidA, uidB, out recipe);
        }

        public static bool StartCombine(string uidA, string uidB)
        {
            if (!FarmReady || !Config.combineTable) return false;
            if (FarmLogic.StartCombine(State.farm, Config.farm, Config.combineTable, uidA, uidB, Clock(), null, CombineTimeScale, Upgrades.inspire) == null) return false;
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>바구니(창고) 먹이 하나를 조합 재료로 쓸 동물로. 우리에는 넣지 않는다</summary>
        public static FarmAnimal StorageAnimal(int index)
        {
            if (!IsLoaded || index < 0 || index >= State.storage.Count) return null;
            var f = State.storage[index];
            return FarmLogic.FromStorage(f.id, f.trait, f.satiety, f.rare, f.hybrid);
        }

        /// <summary>
        /// 우리 동물(uid)이나 바구니 먹이(창고 index)를 섞어 조합을 시작한다. uid가 null이면 index를 쓴다.
        /// 바구니 먹이는 우리를 거치지 않고 바로 조합 칸으로 들어간다 (우리가 가득 차도 된다)
        /// </summary>
        public static bool StartCombine(string uidA, int storageA, string uidB, int storageB)
        {
            if (!FarmReady || !Config.combineTable) return false;
            if (uidA == null && uidB == null && storageA == storageB) return false;
            var a = uidA != null ? FarmLogic.Find(State.farm, uidA) : StorageAnimal(storageA);
            var b = uidB != null ? FarmLogic.Find(State.farm, uidB) : StorageAnimal(storageB);
            if (FarmLogic.StartCombine(State.farm, Config.farm, Config.combineTable, a, b, Clock(), null, CombineTimeScale, Upgrades.inspire) == null) return false;
            // 창고에서 뺀다 (뒤쪽 index부터 빼야 앞쪽 index가 안 밀린다)
            var used = new List<int>();
            if (uidA == null) used.Add(storageA);
            if (uidB == null) used.Add(storageB);
            used.Sort();
            for (int i = used.Count - 1; i >= 0; i--) State.storage.RemoveAt(used[i]);
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>만들어 둔 치료약으로 부상을 고친다</summary>
        public static bool UsePotion()
        {
            if (!FarmReady || !FarmLogic.UsePotion(State.farm, State)) return false;
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        /// <summary>끝난 조합을 거둔다 (둥지에서 주기적으로 부름)</summary>
        public static List<CombineResult> CollectCombines()
        {
            if (!FarmReady || !Config.combineTable || State.farm.jobs.Count == 0) return null;
            // 결과는 바구니로 (꽉 찼으면 우리로)
            var results = FarmLogic.CollectReady(State.farm, Config.farm, Config.combineTable, Clock(),
                a => CareLogic.Store(State, DevCheats.UnlimitedStorage ? StoreCare : Config.care, a.id, a.satiety, a.trait, a.rare, a.hybrid));
            if (results.Count == 0) return results;
            Save();
            FarmChanged?.Invoke();
            CombinesCollected?.Invoke(results);
            return results;
        }

        /// <summary>우리 확장. 상점이 생기면 상점에서 값을 치른 뒤 부른다</summary>
        public static bool UpgradePen()
        {
            if (!FarmReady || !FarmLogic.UpgradePen(State.farm, Config.farm)) return false;
            Save();
            FarmChanged?.Invoke();
            return true;
        }

        // ───────────── 업그레이드 ─────────────

        /// <summary>업그레이드를 배울 때마다 오른다 (효과를 캐시한 쪽이 비교)</summary>
        public static int UpgradeVersion { get; private set; }

        static UpgradeBonus _bonus;
        static DragonState _bonusFor;
        static int _bonusKey;
        static CareSettings _care;
        static CareSettings _careSrc;
        static int _careKey;
        static float _careAt;

        static int BonusKey()
        {
            int key = UpgradeVersion;
            foreach (var t in TribeLogic.All) key = key * 8 + (int)TribeLogic.StandingOf(State.tribes, t, TribeSettings);
            return key;
        }

        /// <summary>지금 켜져 있는 업그레이드 효과 (종족과 사이가 틀어지면 그 종족 업그레이드는 빠진다)</summary>
        public static UpgradeBonus Upgrades
        {
            get
            {
                if (!IsLoaded) return _bonus = new UpgradeBonus();
                int key = BonusKey();
                if (_bonus == null || _bonusFor != State || key != _bonusKey)
                {
                    _bonus = UpgradeLogic.BonusOf(State, TribeSettings);
                    _bonusFor = State;
                    _bonusKey = key;
                }
                return _bonus;
            }
        }

        /// <summary>업그레이드(창고 칸, 허기 속도)를 반영한 육성 수치. 창고·허기를 다룰 때는 Config.care 대신 이걸 쓴다</summary>
        public static CareSettings Care
        {
            get
            {
                if (!Config) return null;
                if (State == null) return Config.care;
                var b = Upgrades;
                // 에디터에서 수치를 고쳐도 따라가도록 1초마다 다시 만든다
                if (_care == null || _careSrc != Config.care || _careKey != _bonusKey || Time.realtimeSinceStartup - _careAt > 1f)
                {
                    _care = Config.care.Clone();
                    _care.storageCapacity += b.storageSlots;
                    _care.hungerDecayPerHour *= b.hungerDecay;
                    _careSrc = Config.care;
                    _careKey = _bonusKey;
                    _careAt = Time.realtimeSinceStartup;
                }
                return _care;
            }
        }

        /// <summary>창고에 넣을 때 쓰는 수치. 개발자 치트(창고 무제한)가 켜져 있으면 칸 제한이 없다</summary>
        static CareSettings StoreCare
        {
            get
            {
                var c = Care;
                if (c == null || !DevCheats.UnlimitedStorage) return c;
                if (_unlimitedSrc != c)
                {
                    _unlimited = c.Clone();
                    _unlimited.storageCapacity = int.MaxValue;
                    _unlimitedSrc = c;
                }
                return _unlimited;
            }
        }
        static CareSettings _unlimited, _unlimitedSrc;

        public static UpgradeStatus UpgradeStatusOf(UpgradeNode n)
            => IsLoaded && n != null ? UpgradeLogic.StatusOf(n, State, TribeSettings) : UpgradeStatus.Locked;

        /// <summary>창고 먹이로 값을 치르고 업그레이드를 배운다</summary>
        // ───────────── 둥지 ─────────────

        /// <summary>찾은 둥지가 늘었거나 날아오를 둥지를 바꿈</summary>
        public static event Action NestsChanged;

        public static DragonRecipe.Nests.NestState Nests => State?.nests;

        /// <summary>날아오를 둥지 (고른 둥지, 없으면 고향)</summary>
        public static DragonRecipe.Nests.NestSite CurrentNest => DragonRecipe.Nests.NestLogic.Current(State?.nests);

        /// <summary>비행 중 둥지를 찾음. 처음 찾은 것이면 저장하고 true</summary>
        public static bool DiscoverNest(string id)
        {
            if (!IsLoaded || !DragonRecipe.Nests.NestLogic.Discover(State.nests, id)) return false;
            Save();
            NestsChanged?.Invoke();
            return true;
        }

        /// <summary>둥지 화면에서 날아오를 둥지를 고름 (찾은 둥지만)</summary>
        public static bool SelectNest(string id)
        {
            if (!IsLoaded || !DragonRecipe.Nests.NestLogic.Select(State.nests, id)) return false;
            Save();
            NestsChanged?.Invoke();
            return true;
        }

        public static bool BuyUpgrade(string id)
        {
            if (!IsLoaded) return false;
            var n = UpgradeCatalog.Find(id);
            if (!UpgradeLogic.Buy(n, State, TribeSettings, DevCheats.FreeUpgrades)) return false;
            UpgradeVersion++;
            Save();
            UpgradesChanged?.Invoke();
            FarmChanged?.Invoke(); // 우리 확장 · 조합 슬롯
            return true;
        }

        // ───────────── 종족 ─────────────

        public static TribeState Tribes => State?.tribes;
        public static TribeSettings TribeSettings => Config && Config.tribes != null ? Config.tribes : _defaultTribes ??= new TribeSettings();
        static TribeSettings _defaultTribes;
        /// <summary>마지막 비행 뒤 종족 쪽에서 일어난 일</summary>
        public static TribeReport LastTribeReport { get; private set; }

        /// <summary>
        /// 드래곤이 종족을 공격함 (공격 기능이 부른다). 바로 호감도에 반영되고, 병사들도 즉시 태도를 바꾼다.
        /// 저장은 비행이 끝날 때 한꺼번에.
        /// </summary>
        /// <param name="repScale">호감도 변화 배율 (방어전 침입자는 작게)</param>
        /// <param name="contribution">참전 중 승률 기여 (쓰러뜨린 수)</param>
        public static void ReportTribeAttack(Tribe target, float repScale = 1f, float contribution = 1f)
        {
            if (!IsLoaded) return;
            TribeLogic.RegisterAttack(State.tribes, TribeSettings, target, repScale, contribution);
            TribesChanged?.Invoke();
        }

        static int _nestRaidReached;
        static readonly System.Random _petRng = new System.Random();

        /// <summary>둥지 습격대 한 명이 둥지에 닿음. 비행이 끝날 때 창고에서 먹이가 사라진다</summary>
        public static void ReportNestRaid(Tribe tribe)
        {
            if (IsLoaded) _nestRaidReached++;
        }

        /// <summary>새 비행을 시작할 때: 지난 비행에서 반영하지 못한 습격은 버린다</summary>
        public static void ClearNestRaid() => _nestRaidReached = 0;

        /// <summary>이번 비행에서 둥지에 닿은 습격대 수 (아직 반영 전)</summary>
        public static int PendingNestRaid => _nestRaidReached;

        /// <summary>습격대가 턴 만큼 창고에서 먹이를 뺀다 (오래된 것부터). 사라진 먹이를 into에 담는다</summary>
        static void ApplyNestRaid(FlightCareReport report)
        {
            int loot = TribeLogic.NestRaidLoot(_nestRaidReached, State.storage.Count, TribeSettings);
            _nestRaidReached = 0;
            for (int i = 0; i < loot && State.storage.Count > 0; i++)
            {
                var stolen = State.storage[0];
                State.storage.RemoveAt(0);
                FoodData data = null;
                if (Config != null && Config.foods != null)
                    foreach (var f in Config.foods)
                        if (f && f.id == stolen.id) { data = f; break; }
                if (data) report.raided.Add(data);
            }
        }

        /// <summary>참전한 전쟁에서 공을 세움 (적 탑을 무너뜨림·역습): 승률만 오른다</summary>
        public static void ReportWarGain(float amount)
        {
            if (!IsLoaded) return;
            TribeLogic.RegisterWarGain(State.tribes, amount);
            TribesChanged?.Invoke();
        }

        /// <summary>방어전: 적이 편든 쪽 마을까지 뚫고 들어옴</summary>
        public static void ReportWarBreach()
        {
            if (!IsLoaded) return;
            TribeLogic.RegisterBreach(State.tribes, TribeSettings);
            TribesChanged?.Invoke();
        }

        /// <summary>마을의 도움 요청(봉화)을 마침: 그 종족 호감도가 오른다 (R-338)</summary>
        public static void ReportQuestDone(Tribe tribe, QuestDifficulty difficulty = QuestDifficulty.Easy)
        {
            if (!IsLoaded) return;
            TribeQuests.Complete(State.tribes, TribeSettings, tribe, difficulty);
            TribesChanged?.Invoke();
        }

        /// <summary>희귀 동물을 마을에 선물함 (R-407): 그 종족의 호감도가 오른다. 오른 양을 돌려준다</summary>
        public static float ReportGift(Tribe tribe, FoodTrait trait)
        {
            if (!IsLoaded) return 0f;
            float before = TribeLogic.Reputation(State.tribes, tribe);
            TribeLogic.Add(State.tribes, tribe, TribeGifts.RepFor(tribe, trait, TribeSettings), TribeSettings);
            TribesChanged?.Invoke();
            return TribeLogic.Reputation(State.tribes, tribe) - before;
        }

        /// <summary>종족이 기르는 가축을 낚아챔: 그 종족의 호감도가 떨어진다</summary>
        public static void ReportLivestockTheft(Tribe owner, float loss)
        {
            if (!IsLoaded) return;
            TribeLogic.Add(State.tribes, owner, -Mathf.Max(0f, loss), TribeSettings);
            TribesChanged?.Invoke();
        }

        /// <summary>엘프 땅에서 먹이를 사냥함</summary>
        public static void ReportElfLandHunt()
        {
            if (!IsLoaded) return;
            TribeLogic.RegisterElfLandHunt(State.tribes, TribeSettings);
            TribesChanged?.Invoke();
        }

        /// <summary>제단의 제물을 창고로 옮긴다 (창고에 자리가 있는 만큼). 옮긴 수</summary>
        public static int CollectOfferings()
        {
            if (!IsLoaded || State.tribes.altar.Count == 0) return 0;
            int moved = 0;
            for (int i = 0; i < State.tribes.altar.Count;)
            {
                var o = State.tribes.altar[i];
                var food = FindFood(o.foodId);
                if (!food)
                {
                    State.tribes.altar.RemoveAt(i); // 없는 먹이 id는 버린다
                    continue;
                }
                float satiety = food.satiety * (o.rare ? 2f : 1f) /* 희귀 = 포만도 2배 */;
                if (!CareLogic.Store(State, StoreCare, food.id, satiety, food.trait, o.rare)) break;
                State.tribes.altar.RemoveAt(i);
                moved++;
            }
            if (moved > 0)
            {
                Save();
                TribesChanged?.Invoke();
            }
            return moved;
        }

        /// <summary>전쟁 참여 요청에 답한다: 한쪽 편으로 참전</summary>
        public static bool JoinWar(Tribe side)
        {
            if (!IsLoaded || !TribeLogic.JoinWar(State.tribes, TribeSettings, side)) return false;
            Save();
            TribesChanged?.Invoke();
            return true;
        }

        /// <summary>디버그: 비행 한 번이 끝난 것처럼 종족 쪽만 진행한다 (rand를 주면 승패·제물을 정할 수 있음)</summary>
        public static TribeReport DebugTribeAfterFlight(Func<float> rand = null)
        {
            if (!IsLoaded) return null;
            LastTribeReport = TribeLogic.AfterFlight(State.tribes, TribeSettings, rand ?? (() => UnityEngine.Random.value));
            CollectOfferings();
            Save();
            TribesChanged?.Invoke();
            return LastTribeReport;
        }

        /// <summary>디버그: 종족 상태를 직접 고친 뒤 저장하고 알린다</summary>
        public static void DebugTribesEdited()
        {
            if (!IsLoaded) return;
            Save();
            TribesChanged?.Invoke();
        }

        /// <summary>둥지 앞 사절의 청을 받아들여 그 종족의 수호신(동맹)이 된다</summary>
        public static bool AcceptAlliance(Tribe tribe)
        {
            if (!IsLoaded || !TribeLogic.AcceptAlliance(State.tribes, TribeSettings, tribe)) return false;
            Save();
            TribesChanged?.Invoke();
            return true;
        }

        /// <summary>둥지 앞 사절의 청을 거절한다</summary>
        public static bool DeclineAlliance(Tribe tribe)
        {
            if (!IsLoaded || !TribeLogic.DeclineAlliance(State.tribes, TribeSettings, tribe)) return false;
            Save();
            TribesChanged?.Invoke();
            return true;
        }

        /// <summary>전쟁 참여 요청을 거절한다</summary>
        public static bool DeclineWar()
        {
            if (!IsLoaded || !TribeLogic.DeclineWar(State.tribes, TribeSettings)) return false;
            Save();
            TribesChanged?.Invoke();
            return true;
        }

        /// <summary>성체가 된 뒤 새 알을 부화시킨다 (도감은 이어짐)</summary>
        public static bool HatchNewEgg()
        {
            if (!IsLoaded || State.stage != GrowthStage.Adult) return false;
            State = CareLogic.HatchNewEgg(State, Config.care, Clock());
            LastFlightReport = null;
            Save();
            Hatched?.Invoke();
            FarmChanged?.Invoke();
            StageChanged?.Invoke(State.stage);
            return true;
        }

        /// <summary>저장을 지우고 새 드래곤으로 시작</summary>
        public static void ResetSave()
        {
            SaveSystem.Delete();
            PlayerPrefs.DeleteKey(DevBackupKey); // 초기화한 뒤 "원래 드래곤"으로 옛 드래곤이 돌아오지 않게
            State = Config != null ? DragonState.CreateNew(Config.care, Clock()) : null;
            LastFlightReport = null;
            if (State != null) TribeLogic.Ensure(State.tribes, TribeSettings);
            Save();
        }

        /// <summary>디버그: 시간을 앞당긴 것처럼 허기를 줄인다</summary>
        public static void DebugAdvanceHours(float hours)
        {
            if (!IsLoaded) return;
            Tick();
            State.lastTickUtc -= TimeSpan.FromHours(hours).Ticks;
            Tick();
            FarmLogic.DebugAdvance(State.farm, TimeSpan.FromHours(hours));
            GardenLogic.DebugAdvance(State.farm, TimeSpan.FromHours(hours));
            Save();
        }

        // ───────────── 개발자 모드 ─────────────

        const string DevBackupKey = "DragonRecipe.DevBackup";

        /// <summary>개발자 모드로 드래곤을 바꿔 둔 상태 (원래 드래곤이 백업돼 있음)</summary>
        public static bool DevModeActive => PlayerPrefs.HasKey(DevBackupKey);

        /// <summary>
        /// 개발자 모드: 지금 드래곤을 처음 한 번 백업해 두고, 원하는 성장 단계·주 성질·성체 모습으로 바꾼다.
        /// 포만도는 가득, 부상은 낫는다. 농장·종족·도감은 그대로 둔다.
        /// </summary>
        public static void DevSetDragon(GrowthStage stage, FoodTrait trait, DragonForm form = DragonForm.None)
        {
            if (!IsLoaded) return;
            if (!DevModeActive)
            {
                PlayerPrefs.SetString(DevBackupKey, JsonUtility.ToJson(State));
                PlayerPrefs.Save();
            }
            var c = Config.care;
            State.stage = stage;
            State.growthXp = stage switch
            {
                GrowthStage.Adult => c.xpToAdult,
                GrowthStage.Juvenile => c.xpToJuvenile,
                _ => 0f
            };
            State.traits.Clear();
            if (stage == GrowthStage.Adult && form == DragonForm.Prism)
            {
                // 골고루 먹은 드래곤
                foreach (var t in FoodElements.All) State.AddTrait(t, 25f);
            }
            else if (stage != GrowthStage.Hatchling) // 새끼는 아직 아무것도 안 먹은 상태
            {
                if (stage == GrowthStage.Adult && form != DragonForm.None) trait = FormTrait(form, trait);
                State.AddTrait(trait, 100f);
            }
            State.form = stage == GrowthStage.Adult ? (form == DragonForm.None ? CareLogic.FormFor(State, c) : form) : DragonForm.None;
            // 속성과 스킬: 그 단계에서 이미 배웠을 것을 배운 상태로 둔다 (R-405)
            State.elementLocked = false;
            State.boltLearned = stage >= GrowthStage.Juvenile;
            State.breathLearned = stage == GrowthStage.Adult;
            State.boltProgress = State.breathProgress = 0;
            if (stage == GrowthStage.Adult && SkillLearning.FormElement(State.form, out var formTrait))
            {
                State.element = formTrait;
                State.elementLocked = true;
            }
            else SkillLearning.LockElement(State);
            if (State.form != DragonForm.None && !State.codexForms.Contains(State.form)) State.codexForms.Add(State.form);
            State.hunger = c.maxHunger;
            State.injured = false;
            Save();
            StageChanged?.Invoke(State.stage);
        }

        static FoodTrait FormTrait(DragonForm form, FoodTrait fallback) => form switch
        {
            DragonForm.Hunter => FoodTrait.Earth,
            DragonForm.Tide => FoodTrait.Water,
            DragonForm.Ember => FoodTrait.Fire,
            DragonForm.Grove => FoodTrait.Wind,
            DragonForm.Radiant => FoodTrait.Light,
            DragonForm.Umbra => FoodTrait.Dark,
            _ => fallback
        };

        /// <summary>개발자 모드를 끝내고 백업해 둔 원래 드래곤으로 되돌린다</summary>
        public static void DevRestore()
        {
            if (!DevModeActive || Config == null) return;
            var json = PlayerPrefs.GetString(DevBackupKey);
            PlayerPrefs.DeleteKey(DevBackupKey);
            PlayerPrefs.Save();
            DragonState s = null;
            try { s = JsonUtility.FromJson<DragonState>(json); }
            catch (Exception) { /* 백업이 깨졌으면 지금 드래곤을 그대로 둔다 */ }
            if (s == null) return;
            Migrate(s);
            State = s;
            Tick();
            Save();
            StageChanged?.Invoke(State.stage);
        }

        // 도메인 리로드를 꺼도 Play마다 새로 읽게: Play를 끝낼 때 비운다.
        // (Play를 시작할 때 비우면, 씬 리로드도 꺼 둔 에디터에서는 둥지 씬이 이미 불러 둔 드래곤까지
        //  지워져서 둥지가 새끼 기본 모습·빈 게이지로 보이고, 비행에 들어가서야 다시 읽혔다)
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void HookPlayModeExit()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change == UnityEditor.PlayModeStateChange.EnteredEditMode) ResetStatics();
        }
#endif

        static void ResetStatics()
        {
            State = null;
            Config = null;
            LastFlightReport = null;
            StageChanged = null;
            Fed = null;
            Hatched = null;
            FarmChanged = null;
            CombinesCollected = null;
            TribesChanged = null;
            UpgradesChanged = null;
            UpgradeVersion = 0;
            _bonus = null;
            _bonusFor = null;
            _care = null;
            LastTribeReport = null;
            Clock = () => DateTime.UtcNow;
        }

        /// <summary>테스트용: 메모리 상태만 비운다</summary>
        public static void UnloadForTests() => ResetStatics();
    }
}
