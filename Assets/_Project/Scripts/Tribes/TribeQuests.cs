using System;
using System.Collections.Generic;
using DragonRecipe.Flight;
using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>마을이 드래곤에게 청하는 도움</summary>
    public enum TribeQuestKind
    {
        /// <summary>마을 밖에 진을 친 사냥꾼 무리를 쫓아낸다 (낮게 덮쳐 흩어 버리거나 쓰러뜨린다)</summary>
        DriveOffHunters,
        /// <summary>잡은 먹이(아무 동물)를 마을에 가져다준다</summary>
        BringFood,
        /// <summary>정해진 동물을 잡아 마을에 가져다준다 (R-379). 어려우면 먼 지역에만 사는 동물</summary>
        BringAnimal,
        /// <summary>어느 지역에 떨어진 물건을 찾아 가져온다 (R-379)</summary>
        FetchItem
    }

    /// <summary>퀘스트 난이도 (R-379): 하 · 중 · 상</summary>
    public enum QuestDifficulty
    {
        Easy,
        Normal,
        Hard
    }

    /// <summary>도움을 청하는 사람의 성격 (R-379). 말투와 몸짓이 달라진다</summary>
    public enum NpcTemper
    {
        /// <summary>공손하다: 높임말, 고개 숙여 인사</summary>
        Polite,
        /// <summary>드래곤을 무서워한다: 말을 더듬고 멀찍이 떨며 선다</summary>
        Fearful,
        /// <summary>거만하다: 드래곤을 아랫사람 대하듯 한다. 가슴을 펴고 꼼짝 않는다</summary>
        Arrogant,
        /// <summary>퉁명스럽다: 짧게 툭툭 말한다. 발을 구른다</summary>
        Gruff,
        /// <summary>쾌활하다: 드래곤을 반긴다. 펄쩍펄쩍 뛴다</summary>
        Cheerful
    }

    /// <summary>퀘스트 진행 단계</summary>
    public enum TribeQuestStage
    {
        None,
        /// <summary>봉화가 오르고 원이 자리를 알린다. 드래곤이 원 안으로 낮게 내려오길 기다린다</summary>
        Beacon,
        /// <summary>정지 비행으로 청하는 사람의 이야기를 듣는 중</summary>
        Talk,
        /// <summary>도움을 하는 중</summary>
        Active,
        /// <summary>마쳤다 (보상을 받음)</summary>
        Done
    }

    /// <summary>한 번의 도움 요청 내용 (R-379). 계획은 순수 로직이라 테스트할 수 있다</summary>
    public class TribeQuestPlan
    {
        public Tribe tribe;
        public TribeQuestKind kind;
        public QuestDifficulty difficulty;
        public NpcTemper temper;
        public int goal = 1;
        /// <summary>잡아 올 동물 (BringAnimal)</summary>
        public string animalId, animalName;
        /// <summary>물건이나 동물이 있는 먼 지역 (상 난이도). 고향 안이면 null</summary>
        public string regionId, regionName;
        public Vector3 regionCenter;
        public Vector2 regionSize;
        /// <summary>찾아올 물건 (FetchItem)</summary>
        public int item;
        public string itemName;

        public bool Far => !string.IsNullOrEmpty(regionId);
    }

    /// <summary>
    /// 마을 도움 요청 규칙 (R-338, R-379, 순수 로직). 비행마다 그 구역 마을 하나가 봉화를 올리고,
    /// 드래곤이 원 안으로 낮게 내려오면 정지 비행으로 이야기를 듣고 도움을 맡는다.
    /// 마치면 그 종족 호감도와 경험치를 받는다(난이도가 높을수록 많이). 공격으로 오르는 호감도 상한과는 따로다.
    /// </summary>
    public static class TribeQuests
    {
        /// <summary>그 단계의 종족이 도움을 청하는지 (적대는 청하지 않는다)</summary>
        public static bool WillAsk(Standing s) => s != Standing.Hostile;

        /// <summary>
        /// 이번 비행에 도움을 청할 종족을 고른다. 그 구역에 마을이 있는 종족(present) 가운데 적대가 아닌 쪽.
        /// 확률(questChance)에 걸리지 않거나 청할 종족이 없으면 false
        /// </summary>
        public static bool PickAsker(TribeState state, TribeSettings s, IList<Tribe> present, Func<float> rand, out Tribe asker)
        {
            asker = Tribe.Human;
            if (state == null || present == null || present.Count == 0) return false;
            if (rand() >= s.questChance) return false;
            var willing = new List<Tribe>();
            foreach (var t in present)
                if (WillAsk(TribeLogic.StandingOf(state, t, s))) willing.Add(t);
            if (willing.Count == 0) return false;
            int i = Mathf.Min(willing.Count - 1, Mathf.FloorToInt(rand() * willing.Count));
            asker = willing[i];
            return true;
        }

        // ───────────── 계획 ─────────────

        /// <summary>난이도 고르기: 하 40% · 중 35% · 상 25% (questHardChance 등으로 조정)</summary>
        public static QuestDifficulty PickDifficulty(float roll, TribeSettings s)
        {
            if (roll < s.questEasyChance) return QuestDifficulty.Easy;
            if (roll < s.questEasyChance + s.questNormalChance) return QuestDifficulty.Normal;
            return QuestDifficulty.Hard;
        }

        /// <summary>
        /// 그 성장 단계로 다녀올 수 있는 가장 먼 둥지 등급. 폭풍 장벽을 뚫을 수 있는 곳까지만 보낸다
        /// (해츨링: 안개 숲·바위굴 / 유체: + 거울 호수 / 성체: 전부)
        /// </summary>
        public static int ReachTier(GrowthStage stage) => stage switch
        {
            GrowthStage.Hatchling => 1,
            GrowthStage.Juvenile => 2,
            _ => 4
        };

        /// <summary>
        /// 도움 내용을 정한다.
        /// - 하: 먹이 아무거나 몇 마리, 또는 고향에 사는 동물 한 마리
        /// - 중: 사냥꾼 쫓아내기, 고향 들판 끝에 떨어진 물건 찾아오기, 고향 동물 두 마리
        /// - 상: 먼 지역(다른 둥지 구역)에 떨어진 물건 찾아오기, 먼 지역에만 사는 동물 잡아 오기, 큰 사냥꾼 무리
        /// 먼 지역은 다녀올 수 있는 곳(ReachTier)만. 할 수 있는 게 없으면 한 단계 쉬운 쪽으로 내린다
        /// </summary>
        /// <param name="homeAnimals">고향 구역에 사는 동물 id</param>
        /// <param name="sites">둥지 구역들 (첫째가 고향)</param>
        /// <param name="nameOf">먹이 id → 이름</param>
        public static TribeQuestPlan Plan(TribeSettings s, Tribe tribe, Standing standing, GrowthStage stage, bool huntersAvailable,
            IList<string> homeAnimals, IReadOnlyList<NestSite> sites, Func<string, string> nameOf, Func<float> rand)
        {
            var p = new TribeQuestPlan { tribe = tribe };
            p.difficulty = PickDifficulty(rand(), s);
            p.temper = PickTemper(tribe, standing, rand());
            float kindRoll = rand();
            float pick = rand();

            var farSites = new List<NestSite>();
            if (sites != null)
                foreach (var site in sites)
                    if (site != null && site.tier > 0 && site.tier <= ReachTier(stage)) farSites.Add(site);

            bool hasHome = homeAnimals != null && homeAnimals.Count > 0;
            if (p.difficulty == QuestDifficulty.Hard)
            {
                var options = new List<TribeQuestKind>();
                if (farSites.Count > 0) { options.Add(TribeQuestKind.FetchItem); options.Add(TribeQuestKind.BringAnimal); }
                if (huntersAvailable) options.Add(TribeQuestKind.DriveOffHunters);
                if (options.Count == 0) p.difficulty = QuestDifficulty.Normal;
                else
                {
                    p.kind = options[Index(kindRoll, options.Count)];
                    if (p.kind == TribeQuestKind.BringAnimal && !PickFarAnimal(p, farSites, homeAnimals, nameOf, pick))
                        p.kind = TribeQuestKind.FetchItem;
                    if (p.kind == TribeQuestKind.FetchItem && !p.Far) SetRegion(p, farSites[Index(pick, farSites.Count)]);
                }
            }
            if (p.difficulty == QuestDifficulty.Normal)
            {
                var options = new List<TribeQuestKind> { TribeQuestKind.FetchItem };
                if (huntersAvailable) options.Add(TribeQuestKind.DriveOffHunters);
                if (hasHome) options.Add(TribeQuestKind.BringAnimal);
                p.kind = options[Index(kindRoll, options.Count)];
            }
            if (p.difficulty == QuestDifficulty.Easy)
                p.kind = hasHome && kindRoll < 0.5f ? TribeQuestKind.BringAnimal : TribeQuestKind.BringFood;

            if (p.kind == TribeQuestKind.BringAnimal && !p.Far)
            {
                p.animalId = homeAnimals[Index(pick, homeAnimals.Count)];
                p.animalName = Name(nameOf, p.animalId);
            }
            if (p.kind == TribeQuestKind.FetchItem)
            {
                p.item = Index(rand(), ItemCount);
                p.itemName = ItemName(tribe, p.item);
            }
            p.goal = Goal(p.kind, p.difficulty, s);
            return p;
        }

        static bool PickFarAnimal(TribeQuestPlan p, List<NestSite> farSites, IList<string> homeAnimals, Func<string, string> nameOf, float pick)
        {
            // 고향에는 없고 먼 지역에만 사는 동물
            var choices = new List<(NestSite site, string id)>();
            foreach (var site in farSites)
                foreach (var f in site.foods)
                    if (!string.IsNullOrEmpty(f.id) && (homeAnimals == null || !homeAnimals.Contains(f.id))) choices.Add((site, f.id));
            if (choices.Count == 0) return false;
            var c = choices[Index(pick, choices.Count)];
            SetRegion(p, c.site);
            p.animalId = c.id;
            p.animalName = Name(nameOf, c.id);
            return true;
        }

        static void SetRegion(TribeQuestPlan p, NestSite site)
        {
            p.regionId = site.id;
            p.regionName = site.name;
            p.regionCenter = site.areaCenter;
            p.regionSize = site.areaSize;
        }

        static string Name(Func<string, string> nameOf, string id)
        {
            var n = nameOf?.Invoke(id);
            return string.IsNullOrEmpty(n) ? id : n;
        }

        static int Index(float roll, int count) => Mathf.Clamp(Mathf.FloorToInt(roll * count), 0, count - 1);

        /// <summary>
        /// 성격 고르기. 종족마다 잘 나오는 성격이 있고(인간: 공손 · 겁, 오크: 퉁명 · 거만, 엘프: 거만 · 공손),
        /// 사이가 서먹하거나(경계) 덤덤하면 드래곤을 무서워하는 사람이 더 자주 나선다
        /// </summary>
        public static NpcTemper PickTemper(Tribe tribe, Standing standing, float roll)
        {
            // 공손 · 겁 · 거만 · 퉁명 · 쾌활
            float[] w = tribe switch
            {
                Tribe.Orc => new[] { 0.5f, 0.6f, 1.4f, 2f, 1f },
                Tribe.Elf => new[] { 1.4f, 0.8f, 2f, 0.6f, 0.7f },
                _ => new[] { 1.8f, 1.5f, 0.6f, 0.8f, 1.2f }
            };
            if (standing == Standing.Wary) w[1] += 2f;
            else if (standing == Standing.Neutral) w[1] += 0.8f;
            else if (standing >= Standing.Friendly) { w[4] += 1f; w[1] *= 0.5f; }
            float total = 0f;
            foreach (var x in w) total += x;
            float r = Mathf.Clamp01(roll) * total;
            for (int i = 0; i < w.Length; i++)
            {
                if (r < w[i]) return (NpcTemper)i;
                r -= w[i];
            }
            return NpcTemper.Cheerful;
        }

        /// <summary>도움의 목표 수 (사냥꾼 수 / 먹이 수 / 동물 수 / 물건 1개)</summary>
        public static int Goal(TribeQuestKind kind, QuestDifficulty d, TribeSettings s)
        {
            switch (kind)
            {
                case TribeQuestKind.DriveOffHunters:
                    return Mathf.Max(1, s.questHunters + (d == QuestDifficulty.Hard ? s.questHardExtraHunters : 0));
                case TribeQuestKind.BringFood:
                    return Mathf.Max(1, s.questFoodCount);
                case TribeQuestKind.BringAnimal:
                    return d == QuestDifficulty.Normal ? 2 : 1;
                default:
                    return 1;
            }
        }

        /// <summary>사냥꾼 무리가 마을에서 떨어진 거리 (상이면 더 멀리)</summary>
        public static float HunterDistance(QuestDifficulty d, TribeSettings s)
            => s.questHunterDistance * (d == QuestDifficulty.Hard ? s.questHardHunterDistanceScale : 1f);

        /// <summary>보상 배율: 하 1 · 중 questNormalReward · 상 questHardReward</summary>
        public static float RewardScale(QuestDifficulty d, TribeSettings s) => d switch
        {
            QuestDifficulty.Hard => s.questHardReward,
            QuestDifficulty.Normal => s.questNormalReward,
            _ => 1f
        };

        public static float RepGain(QuestDifficulty d, TribeSettings s) => s.questRepGain * RewardScale(d, s);
        public static float Xp(QuestDifficulty d, TribeSettings s) => s.questXp * RewardScale(d, s);

        /// <summary>원 안(수평 거리 ≤ 반지름)으로 낮게(지면 위 ≤ questTalkAltitude) 들어왔는지</summary>
        public static bool InReach(Vector3 dragon, float altitude, Vector3 spot, TribeSettings s)
        {
            float dx = dragon.x - spot.x, dz = dragon.z - spot.z;
            return dx * dx + dz * dz <= s.questRingRadius * s.questRingRadius && altitude <= s.questTalkAltitude;
        }

        // ───────────── 글 ─────────────

        public static string DifficultyName(QuestDifficulty d) => d switch
        {
            QuestDifficulty.Hard => "상",
            QuestDifficulty.Normal => "중",
            _ => "하"
        };

        public static string TemperName(NpcTemper t) => t switch
        {
            NpcTemper.Fearful => "겁먹은",
            NpcTemper.Arrogant => "거만한",
            NpcTemper.Gruff => "퉁명스러운",
            NpcTemper.Cheerful => "쾌활한",
            _ => "공손한"
        };

        /// <summary>청하는 사람의 신분 (종족마다)</summary>
        public static string Role(Tribe tribe, NpcTemper t) => tribe switch
        {
            Tribe.Orc => t == NpcTemper.Arrogant ? "족장" : "전사",
            Tribe.Elf => t == NpcTemper.Arrogant ? "장로" : "파수꾼",
            _ => t == NpcTemper.Arrogant ? "영주" : t == NpcTemper.Cheerful ? "꼬마" : "농부"
        };

        /// <summary>찾아올 물건 종류 수 (종족마다 같은 수)</summary>
        public const int ItemCount = 3;

        public static string ItemName(Tribe tribe, int item)
        {
            string[] names = tribe switch
            {
                Tribe.Orc => new[] { "전쟁 북", "조상의 뼈 토템", "훈제 고기 통" },
                Tribe.Elf => new[] { "달빛 수정", "고대 두루마리", "씨앗 항아리" },
                _ => new[] { "마을 종", "약초 바구니", "양털 꾸러미" }
            };
            return names[Mathf.Clamp(item, 0, names.Length - 1)];
        }

        /// <summary>
        /// 도움 제목 (R-362): 진행 칸에 늘 보이는 짧은 할 일. 조작법은 말하지 않는다
        /// </summary>
        public static string Title(TribeQuestPlan p)
        {
            switch (p.kind)
            {
                case TribeQuestKind.DriveOffHunters: return $"사냥꾼 {p.goal}명 쫓아내기";
                case TribeQuestKind.BringAnimal: return $"{p.animalName} {p.goal}마리 잡아 오기";
                case TribeQuestKind.FetchItem: return p.Far ? $"{p.regionName}에서 {p.itemName} 찾아오기" : $"{p.itemName} 찾아오기";
                default: return $"먹이 {p.goal}마리 가져다주기";
            }
        }

        /// <summary>카드 위쪽 줄: 누가 청하는지와 난이도</summary>
        public static string Speaker(TribeQuestPlan p, string tribeName)
            => $"{tribeName} 마을 · {TemperName(p.temper)} {Role(p.tribe, p.temper)} · 난이도 {DifficultyName(p.difficulty)}";

        /// <summary>
        /// 청하는 사람의 말 (R-362, R-379): 이야기 카드에 뜨는 퀘스트 내용. 성격마다 말투가 다르고 종족마다 입버릇이 붙는다.
        /// 무엇을 왜 청하는지만 말하고, 어떻게 조작하라는 말은 하지 않는다
        /// </summary>
        public static string Plea(TribeQuestPlan p)
        {
            string what = What(p);
            string line;
            switch (p.temper)
            {
                case NpcTemper.Fearful:
                    line = $"ㄷ, 드래곤님…! 자, 잡아먹지 말아 주세요… 저, 저기… {Why(p, 0)} {what} 주실 수… 있을까요…?";
                    break;
                case NpcTemper.Arrogant:
                    line = p.tribe == Tribe.Elf
                        ? $"날개 달린 짐승이여, 네게 영광을 허락하마. {Why(p, 2)} {what} 다오. 실망시키지 말고."
                        : $"흥, 거기 도마뱀. {Why(p, 2)} 당장 {what} 줘라. 이 몸이 특별히 맡기는 일이다.";
                    break;
                case NpcTemper.Gruff:
                    line = $"어이, 용. {Why(p, 1)} {what} 줘. 길게 말 안 한다.";
                    break;
                case NpcTemper.Cheerful:
                    line = $"우와, 드래곤이다! 반가워요! {Why(p, 0)} {what} 주면 마을 잔치 열게요!";
                    break;
                default:
                    line = $"드래곤님, 와 주셔서 고맙습니다. {Why(p, 0)} 부디 {what} 주시겠어요?";
                    break;
            }
            if (p.tribe == Tribe.Orc && (p.temper == NpcTemper.Gruff || p.temper == NpcTemper.Arrogant)) line = "크르릉! " + line;
            return line;
        }

        /// <summary>무엇을 해 달라는지 (뒤에 "주세요 / 다오" 등이 붙는 꼴)</summary>
        static string What(TribeQuestPlan p)
        {
            switch (p.kind)
            {
                case TribeQuestKind.DriveOffHunters: return $"사냥꾼 {p.goal}명을 쫓아내";
                case TribeQuestKind.BringAnimal:
                    return p.Far ? $"{p.regionName}에 사는 {p.animalName} {p.goal}마리를 잡아다" : $"{p.animalName} {p.goal}마리를 잡아다";
                case TribeQuestKind.FetchItem:
                    return p.Far ? $"{p.regionName}에서 {Josa(p.itemName, "을", "를")} 찾아다" : $"들판 끝에서 {Josa(p.itemName, "을", "를")} 찾아다";
                default: return $"먹이 {p.goal}마리를 가져다";
            }
        }

        /// <summary>왜 청하는지 (짧은 사연). register 0 = 존댓말(-요), 1 = 반말(-어), 2 = 하대(-다)</summary>
        static string Why(TribeQuestPlan p, int register)
        {
            string[] v;
            switch (p.kind)
            {
                case TribeQuestKind.DriveOffHunters:
                    v = p.difficulty == QuestDifficulty.Hard
                        ? new[] { "멀리 큰 사냥꾼 무리가 진을 쳤어요.", "멀리 큰 사냥꾼 무리가 진을 쳤어.", "멀리 큰 사냥꾼 무리가 진을 쳤다." }
                        : new[] { "마을 밖에 사냥꾼들이 진을 쳤어요.", "마을 밖에 사냥꾼들이 진을 쳤어.", "마을 밖에 사냥꾼들이 진을 쳤다." };
                    break;
                case TribeQuestKind.BringAnimal:
                    v = new[] { $"잔치에 {p.animalName} 고기가 꼭 필요해요.", $"잔치에 {p.animalName} 고기가 꼭 필요해.", $"잔치에 {p.animalName} 고기가 꼭 필요하다." };
                    break;
                case TribeQuestKind.FetchItem:
                    v = p.Far
                        ? new[] { $"짐을 나르다 {p.regionName}에 {Josa(p.itemName, "을", "를")} 떨어뜨렸어요.", $"짐을 나르다 {p.regionName}에 {Josa(p.itemName, "을", "를")} 떨어뜨렸어.", $"하인 놈이 {p.regionName}에 {Josa(p.itemName, "을", "를")} 떨어뜨렸다." }
                        : new[] { $"바람에 {Josa(p.itemName, "이", "가")} 날아가 버렸어요.", $"바람에 {Josa(p.itemName, "이", "가")} 날아가 버렸어.", $"바람에 {Josa(p.itemName, "이", "가")} 날아가 버렸다." };
                    break;
                default:
                    v = new[] { "곳간이 텅 비었어요.", "곳간이 텅 비었어.", "곳간이 텅 비었다." };
                    break;
            }
            return v[Mathf.Clamp(register, 0, 2)];
        }

        /// <summary>받침에 맞춘 조사 (을/를, 이/가)</summary>
        public static string Josa(string word, string withFinal, string withoutFinal)
        {
            if (string.IsNullOrEmpty(word)) return word;
            char c = word[word.Length - 1];
            bool final = c >= 0xAC00 && c <= 0xD7A3 && (c - 0xAC00) % 28 != 0;
            return word + (final ? withFinal : withoutFinal);
        }

        /// <summary>도움을 마침: 그 종족 호감도가 오른다 (공격 상한과 따로, 난이도만큼)</summary>
        public static void Complete(TribeState state, TribeSettings s, Tribe tribe, QuestDifficulty d = QuestDifficulty.Easy)
            => TribeLogic.Add(state, tribe, RepGain(d, s), s);
    }
}
