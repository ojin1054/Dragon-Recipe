using System;
using System.Collections.Generic;
using DragonRecipe.Flight;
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
        public void PickKind_FallsBackToFood_WithoutHunters()
        {
            Assert.AreEqual(TribeQuestKind.DriveOffHunters, TribeQuests.PickKind(0.1f, true));
            Assert.AreEqual(TribeQuestKind.BringFood, TribeQuests.PickKind(0.9f, true));
            Assert.AreEqual(TribeQuestKind.BringFood, TribeQuests.PickKind(0.1f, false));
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

        [Test]
        public void Goal_MatchesKind()
        {
            var s = Settings();
            Assert.AreEqual(s.questHunters, TribeQuests.Goal(TribeQuestKind.DriveOffHunters, s));
            Assert.AreEqual(s.questFoodCount, TribeQuests.Goal(TribeQuestKind.BringFood, s));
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
        public void QuestText_TellsWhatEachTribeAsks()
        {
            // R-362: 이야기 카드와 진행 칸에 퀘스트 내용이 글로 나온다. 목표 수가 들어가고, 종족마다 말이 다르다
            foreach (TribeQuestKind kind in System.Enum.GetValues(typeof(TribeQuestKind)))
            {
                StringAssert.Contains("4", TribeQuests.Title(kind, 4));
                var seen = new System.Collections.Generic.HashSet<string>();
                foreach (Tribe t in System.Enum.GetValues(typeof(Tribe)))
                {
                    var plea = TribeQuests.Plea(t, kind, 4);
                    StringAssert.Contains("4", plea, t + " " + kind);
                    Assert.IsTrue(seen.Add(plea), "종족마다 말투가 다르다");
                }
            }
            StringAssert.Contains("사냥꾼", TribeQuests.Title(TribeQuestKind.DriveOffHunters, 3));
            StringAssert.Contains("먹이", TribeQuests.Title(TribeQuestKind.BringFood, 3));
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
    }
}
