using System;
using System.Collections.Generic;
using DragonRecipe.Flight;
using DragonRecipe.Nests;
using DragonRecipe.Tribes;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>마을 도움 요청 (R-338): 누가 청하는지, 원 안에 낮게 들어왔는지, 보상, 연출용 정지 비행</summary>
    public class TribeQuestTests
    {
        static TribeSettings Settings() => new TribeSettings
        {
            startHuman = 0f, startOrc = 0f, startElf = 0f,
            warStartChance = 0f
        };

        static Func<float> Seq(params float[] values)
        {
            int i = 0;
            return () => values[Mathf.Min(i++, values.Length - 1)];
        }

        [Test]
        public void PickAsker_OnlyVillagesHere_AndNeverHostile()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            st.Get(Tribe.Orc).reputation = -80f; // 적대
            var here = new List<Tribe> { Tribe.Human, Tribe.Orc };

            // 두 번째 값이 무엇이든 적대인 오크는 고르지 않는다
            Assert.IsTrue(TribeQuests.PickAsker(st, s, here, Seq(0f, 0.99f), out var asker));
            Assert.AreEqual(Tribe.Human, asker);

            st.Get(Tribe.Human).reputation = -90f;
            Assert.IsFalse(TribeQuests.PickAsker(st, s, here, Seq(0f, 0f), out _), "모두 적대면 아무도 청하지 않는다");
            Assert.IsFalse(TribeQuests.PickAsker(st, s, new List<Tribe>(), Seq(0f, 0f), out _), "마을이 없는 구역");
        }

        [Test]
        public void PickAsker_RespectsChance()
        {
            var s = Settings();
            s.questChance = 0.6f;
            var st = TribeLogic.CreateNew(s);
            var here = new List<Tribe> { Tribe.Elf };
            Assert.IsFalse(TribeQuests.PickAsker(st, s, here, Seq(0.7f, 0f), out _));
            Assert.IsTrue(TribeQuests.PickAsker(st, s, here, Seq(0.5f, 0f), out var t));
            Assert.AreEqual(Tribe.Elf, t);
        }

        [Test]
        public void WaryTribes_StillAsk_SoRelationsCanBeMended()
        {
            Assert.IsTrue(TribeQuests.WillAsk(Standing.Wary));
            Assert.IsTrue(TribeQuests.WillAsk(Standing.Neutral));
            Assert.IsFalse(TribeQuests.WillAsk(Standing.Hostile));
        }

        [Test]
        public void InReach_NeedsInsideTheRing_AndLow()
        {
            var s = Settings();
            var spot = new Vector3(100f, 0f, 50f);
            Assert.IsTrue(TribeQuests.InReach(spot + new Vector3(5f, 12f, 5f), 12f, spot, s));
            Assert.IsFalse(TribeQuests.InReach(spot + new Vector3(s.questRingRadius + 1f, 10f, 0f), 10f, spot, s), "원 밖");
            Assert.IsFalse(TribeQuests.InReach(spot + new Vector3(0f, 40f, 0f), 40f, spot, s), "너무 높다");
        }

        [Test]
        public void Complete_RaisesReputation_BeyondTheAttackCap()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            for (int i = 0; i < 6; i++) TribeLogic.RegisterAttack(st, s, Tribe.Orc); // 사람 호감이 이번 비행 상한까지
            float before = TribeLogic.Reputation(st, Tribe.Human);
            TribeQuests.Complete(st, s, Tribe.Human);
            Assert.AreEqual(before + s.questRepGain, TribeLogic.Reputation(st, Tribe.Human), 1e-3f);
        }

        // ───────── 연출용 정지 비행 ─────────

        [Test]
        public void ScriptHover_WorksWithoutUpgrade_AndCostsNoStamina()
        {
            var m = new FlightModel(new FlightParams());
            m.Reset(new Vector3(0f, 30f, 0f), 0f, 20f);
            float stamina = m.Stamina, fatigue = m.Fatigue;
            m.ScriptHover = true;
            for (int i = 0; i < 200; i++) m.Step(0.02f, Vector2.zero);
            Assert.IsTrue(m.Hovering, "업그레이드가 없어도 떠 있다");
            Assert.Less(m.Speed, 2f, "제자리에 멈춘다");
            Assert.GreaterOrEqual(m.Stamina, stamina - 1e-3f, "스태미나가 닳지 않는다");
            Assert.AreEqual(fatigue, m.Fatigue, 1e-3f, "피로도 쌓이지 않는다");

            m.ScriptHover = false;
            m.Step(0.02f, Vector2.zero);
            Assert.IsFalse(m.Hovering, "풀면 다시 날아간다");
            Assert.GreaterOrEqual(m.Speed, m.Params.stallSpeed, "실속하지 않는 속도로");
        }

        [Test]
        public void ScriptHover_SettlesToTheGivenHeight()
        {
            var m = new FlightModel(new FlightParams());
            m.Reset(new Vector3(0f, 30f, 0f), 0f, 10f);
            m.ScriptHover = true;
            m.ScriptHoverHeight = 12f;
            for (int i = 0; i < 400; i++) m.Step(0.02f, Vector2.zero);
            Assert.AreEqual(12f, m.Position.y, 1f);
        }

        // ───────── 난이도 · 먼 퀘스트 · 성격 (R-379) ─────────

        static List<NestSite> Sites() => new List<NestSite>
        {
            new NestSite { id = "home", name = "고향 절벽", tier = 0, foods = new[] { new NestFood("rabbit", 1f) } },
            new NestSite { id = "near", name = "안개 숲", tier = 1, foods = new[] { new NestFood("rabbit", 1f), new NestFood("lumen_hare", 1f) } },
            new NestSite { id = "far", name = "달빛 고원", tier = 4, foods = new[] { new NestFood("moon_deer", 1f) } },
        };

        static readonly List<string> Home = new List<string> { "rabbit", "sheep" };

        static TribeQuestPlan Plan(GrowthStage stage, bool hunters, params float[] rolls)
            => TribeQuests.Plan(Settings(), Tribe.Human, Standing.Neutral, stage, hunters, Home, Sites(), id => id + "_name", Seq(rolls));

        [Test]
        public void Difficulty_SplitsIntoEasyNormalHard()
        {
            var s = Settings();
            Assert.AreEqual(QuestDifficulty.Easy, TribeQuests.PickDifficulty(0.1f, s));
            Assert.AreEqual(QuestDifficulty.Normal, TribeQuests.PickDifficulty(0.5f, s));
            Assert.AreEqual(QuestDifficulty.Hard, TribeQuests.PickDifficulty(0.9f, s));
            Assert.Less(TribeQuests.RepGain(QuestDifficulty.Easy, s), TribeQuests.RepGain(QuestDifficulty.Normal, s));
            Assert.Less(TribeQuests.Xp(QuestDifficulty.Normal, s), TribeQuests.Xp(QuestDifficulty.Hard, s));
            Assert.Greater(TribeQuests.Goal(TribeQuestKind.DriveOffHunters, QuestDifficulty.Hard, s), TribeQuests.Goal(TribeQuestKind.DriveOffHunters, QuestDifficulty.Normal, s));
            Assert.Greater(TribeQuests.HunterDistance(QuestDifficulty.Hard, s), TribeQuests.HunterDistance(QuestDifficulty.Normal, s));
        }

        [Test]
        public void Complete_GivesMoreForHarderQuests()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            float before = TribeLogic.Reputation(st, Tribe.Elf);
            TribeQuests.Complete(st, s, Tribe.Elf, QuestDifficulty.Hard);
            Assert.AreEqual(before + s.questRepGain * s.questHardReward, TribeLogic.Reputation(st, Tribe.Elf), 1e-3f);
        }

        [Test]
        public void Easy_StaysAtHome()
        {
            // 굴림: 난이도, 성격, 종류, 고르기
            var food = Plan(GrowthStage.Adult, true, 0.1f, 0f, 0.9f, 0f);
            Assert.AreEqual(QuestDifficulty.Easy, food.difficulty);
            Assert.AreEqual(TribeQuestKind.BringFood, food.kind);
            Assert.IsFalse(food.Far);

            var animal = Plan(GrowthStage.Adult, true, 0.1f, 0f, 0.1f, 0.6f);
            Assert.AreEqual(TribeQuestKind.BringAnimal, animal.kind);
            Assert.AreEqual("sheep", animal.animalId, "고향 동물");
            Assert.AreEqual("sheep_name", animal.animalName);
            Assert.AreEqual(1, animal.goal);
            Assert.IsFalse(animal.Far);
        }

        [Test]
        public void Normal_FetchesAnItemAtTheEdgeOfHome()
        {
            var p = Plan(GrowthStage.Adult, true, 0.5f, 0f, 0f, 0f, 0.99f);
            Assert.AreEqual(QuestDifficulty.Normal, p.difficulty);
            Assert.AreEqual(TribeQuestKind.FetchItem, p.kind);
            Assert.IsFalse(p.Far);
            Assert.AreEqual(TribeQuests.ItemName(Tribe.Human, TribeQuests.ItemCount - 1), p.itemName);
        }

        [Test]
        public void Hard_SendsTheDragonToAFarRegion()
        {
            var item = Plan(GrowthStage.Adult, true, 0.9f, 0f, 0f, 0.99f, 0f);
            Assert.AreEqual(QuestDifficulty.Hard, item.difficulty);
            Assert.AreEqual(TribeQuestKind.FetchItem, item.kind);
            Assert.IsTrue(item.Far);
            Assert.AreEqual("far", item.regionId);
            StringAssert.Contains("달빛 고원", TribeQuests.Title(item));

            var animal = Plan(GrowthStage.Adult, true, 0.9f, 0f, 0.4f, 0.99f);
            Assert.AreEqual(TribeQuestKind.BringAnimal, animal.kind);
            Assert.AreEqual("moon_deer", animal.animalId, "고향에 없는 동물만");
            Assert.AreEqual("far", animal.regionId);
        }

        [Test]
        public void Hard_OnlyGoesWhereTheDragonCanReach()
        {
            // 해츨링은 등급 1 구역까지만 (달빛 고원은 못 간다)
            for (float r = 0f; r < 1f; r += 0.1f)
            {
                var p = Plan(GrowthStage.Hatchling, false, 0.9f, 0f, r, r, r);
                Assert.AreEqual(QuestDifficulty.Hard, p.difficulty);
                Assert.AreEqual("near", p.regionId);
                if (p.kind == TribeQuestKind.BringAnimal) Assert.AreEqual("lumen_hare", p.animalId, "토끼는 고향에도 있다");
            }
        }

        [Test]
        public void Hard_FallsBackToNormal_WhenNothingFarIsReachable()
        {
            var p = TribeQuests.Plan(Settings(), Tribe.Orc, Standing.Neutral, GrowthStage.Adult, false, Home,
                new List<NestSite> { Sites()[0] }, null, Seq(0.9f, 0f, 0f, 0f, 0f));
            Assert.AreEqual(QuestDifficulty.Normal, p.difficulty);
        }

        [Test]
        public void Temper_LeansOnTribeAndStanding()
        {
            int Count(Tribe t, Standing st, NpcTemper want)
            {
                int n = 0;
                for (int i = 0; i < 100; i++)
                    if (TribeQuests.PickTemper(t, st, (i + 0.5f) / 100f) == want) n++;
                return n;
            }
            Assert.Greater(Count(Tribe.Orc, Standing.Neutral, NpcTemper.Gruff), Count(Tribe.Human, Standing.Neutral, NpcTemper.Gruff));
            Assert.Greater(Count(Tribe.Elf, Standing.Neutral, NpcTemper.Arrogant), Count(Tribe.Human, Standing.Neutral, NpcTemper.Arrogant));
            Assert.Greater(Count(Tribe.Human, Standing.Wary, NpcTemper.Fearful), Count(Tribe.Human, Standing.Friendly, NpcTemper.Fearful));
            foreach (NpcTemper t in System.Enum.GetValues(typeof(NpcTemper)))
                Assert.Greater(Count(Tribe.Human, Standing.Neutral, t), 0, $"{t}도 나온다");
        }

        [Test]
        public void QuestText_ChangesWithTemper_AndNamesTheGoal()
        {
            var p = new TribeQuestPlan
            {
                tribe = Tribe.Human, kind = TribeQuestKind.FetchItem, difficulty = QuestDifficulty.Hard,
                goal = 1, regionId = "far", regionName = "달빛 고원", item = 0, itemName = "마을 종"
            };
            var seen = new HashSet<string>();
            foreach (NpcTemper t in System.Enum.GetValues(typeof(NpcTemper)))
            {
                p.temper = t;
                var plea = TribeQuests.Plea(p);
                StringAssert.Contains("달빛 고원", plea, t.ToString());
                StringAssert.Contains("마을 종을", plea, "받침에 맞춘 조사");
                Assert.IsTrue(seen.Add(plea), "성격마다 말투가 다르다");
                StringAssert.Contains(TribeQuests.TemperName(t), TribeQuests.Speaker(p, "인간"));
                StringAssert.Contains("난이도 상", TribeQuests.Speaker(p, "인간"));
            }
            p.temper = NpcTemper.Fearful;
            StringAssert.Contains("드래곤님", TribeQuests.Plea(p));
            p.temper = NpcTemper.Arrogant;
            StringAssert.Contains("도마뱀", TribeQuests.Plea(p));

            foreach (TribeQuestKind k in System.Enum.GetValues(typeof(TribeQuestKind)))
            {
                var q = new TribeQuestPlan { tribe = Tribe.Orc, kind = k, goal = 4, animalName = "늑대", itemName = "전쟁 북" };
                Assert.IsNotEmpty(TribeQuests.Title(q));
                Assert.IsNotEmpty(TribeQuests.Plea(q));
            }
            Assert.AreEqual("양털 꾸러미를", TribeQuests.Josa("양털 꾸러미", "을", "를"));
            Assert.AreEqual("전쟁 북을", TribeQuests.Josa("전쟁 북", "을", "를"));
        }

        [Test]
        public void Complete_RaisesReputation_AtEveryDifficulty()
        {
            var s = Settings();
            foreach (QuestDifficulty d in System.Enum.GetValues(typeof(QuestDifficulty)))
            {
                var st = TribeLogic.CreateNew(s);
                float before = TribeLogic.Reputation(st, Tribe.Orc);
                TribeQuests.Complete(st, s, Tribe.Orc, d);
                Assert.AreEqual(before + TribeQuests.RepGain(d, s), TribeLogic.Reputation(st, Tribe.Orc), 1e-3f, d.ToString());
            }
        }

        [Test]
        public void LightBeams_AreFaint_SoYouCanSeeThrough()
        {
            // R-379: 모든 빛기둥은 옅은 반투명
            Assert.LessOrEqual(DragonRecipe.UI.ClairvoyanceMarks.BeamOpacity, 0.3f);
            Assert.Greater(DragonRecipe.UI.ClairvoyanceMarks.BeamOpacity, 0.05f);
        }
    }
}
