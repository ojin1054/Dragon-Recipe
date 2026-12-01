using System;
using DragonRecipe.Care;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>성장 관문 사냥을 다 채운다 (성장 자체를 보는 테스트용)</summary>
    public static class GrowthGates
    {
        public static void OpenAll(DragonState s)
        {
            foreach (var site in NestCatalog.All)
                if (site.growthGate != null) NestLogic.RecordHunt(s.nests, site.id, site.growthHunts);
        }
    }

    public class NestGrowthTests
    {
        static readonly DateTime T0 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        static CareSettings Settings() => new CareSettings
        {
            feedXpScale = 1f, // 먹어서 자라는 예전 규칙으로 성장 계산을 본다 (게임 기본값은 0: 비행 경험치로만 자란다)
            maxHunger = 100f, startingHunger = 0.5f, xpToJuvenile = 150f, xpToAdult = 450f, starvationRecovery = 20f
        };

        static DragonState Fresh(CareSettings c)
        {
            var s = DragonState.CreateNew(c, T0);
            s.hunger = 0.5f; // 굶주림 아님
            return s;
        }

        static void Hunt(DragonState s, string id, int n) => NestLogic.RecordHunt(s.nests, id, n);

        [Test]
        public void EachGrowthStage_HasItsOwnRemoteNest_ReachableAtTheStageBefore()
        {
            var toJuvenile = NestLogic.GateFor(GrowthStage.Juvenile);
            var toAdult = NestLogic.GateFor(GrowthStage.Adult);
            Assert.IsNotNull(toJuvenile);
            Assert.IsNotNull(toAdult);
            Assert.AreNotEqual(toJuvenile.id, toAdult.id);
            Assert.IsFalse(toJuvenile.IsHome);
            Assert.Less(toJuvenile.tier, toAdult.tier, "어린 단계일수록 가까운 둥지");
            // 해츨링 최고 속도 25, 드레이크 45: 관문 둥지의 폭풍은 그 전 단계가 뚫을 수 있어야 한다
            Assert.Less(toJuvenile.stormWind, 25f);
            Assert.Less(toAdult.stormWind, 45f);
        }

        [Test]
        public void HatchlingFedAtHome_StopsAtTheThreshold()
        {
            var c = Settings();
            var s = Fresh(c);
            for (int i = 0; i < 10; i++)
            {
                s.hunger = 0.5f;
                CareLogic.Feed(s, c, 90f, FoodTrait.Earth);
            }
            Assert.AreEqual(GrowthStage.Hatchling, s.stage, "관문 둥지에서 사냥하기 전에는 자라지 않는다");
            Assert.AreEqual(c.xpToJuvenile, s.growthXp, 0.01f, "경험치는 문턱에서 멈춘다");
            Assert.IsTrue(CareLogic.IsGrowthGated(s, c, out var gate));
            Assert.AreEqual(NestLogic.GateFor(GrowthStage.Juvenile), gate);
        }

        [Test]
        public void HuntingAtTheGateNest_GrowsRightAway_WithoutFeeding()
        {
            var c = Settings();
            var s = Fresh(c);
            s.growthXp = c.xpToJuvenile;
            var gate = NestLogic.GateFor(GrowthStage.Juvenile);
            var o = new FeedOutcome();
            Hunt(s, gate.id, gate.growthHunts - 1);
            Assert.IsFalse(CareLogic.TryGrow(s, c, ref o), "모자라면 그대로");
            Hunt(s, gate.id, 1);
            Assert.IsTrue(CareLogic.TryGrow(s, c, ref o));
            Assert.AreEqual(GrowthStage.Juvenile, s.stage);
            Assert.IsTrue(o.stageChanged);
        }

        [Test]
        public void HuntingElsewhere_DoesNotOpenTheGate()
        {
            var c = Settings();
            var s = Fresh(c);
            s.growthXp = c.xpToJuvenile;
            Hunt(s, NestCatalog.HomeId, 20);
            Hunt(s, NestLogic.GateFor(GrowthStage.Adult).id, 20);
            var o = new FeedOutcome();
            Assert.IsFalse(CareLogic.TryGrow(s, c, ref o));
            Assert.AreEqual(GrowthStage.Hatchling, s.stage);
        }

        [Test]
        public void JuvenileNeedsTheNextNest_EvenAfterTheFirstGate()
        {
            var c = Settings();
            var s = Fresh(c);
            var first = NestLogic.GateFor(GrowthStage.Juvenile);
            Hunt(s, first.id, first.growthHunts);
            for (int i = 0; i < 10; i++)
            {
                s.hunger = 0.5f;
                CareLogic.Feed(s, c, 90f, FoodTrait.Earth);
            }
            Assert.AreEqual(GrowthStage.Juvenile, s.stage);
            Assert.AreEqual(c.xpToAdult, s.growthXp, 0.01f);

            var second = NestLogic.GateFor(GrowthStage.Adult);
            Hunt(s, second.id, second.growthHunts);
            var o = new FeedOutcome();
            Assert.IsTrue(CareLogic.TryGrow(s, c, ref o));
            Assert.AreEqual(GrowthStage.Adult, s.stage);
            Assert.AreNotEqual(DragonForm.None, o.newForm, "성체가 되면 모습이 정해진다");
        }

        [Test]
        public void SiteAt_FindsTheNestArea_AndNothingBetweenNests()
        {
            var forest = NestCatalog.Find("mist_forest");
            Assert.AreEqual(forest, NestLogic.SiteAt(forest.areaCenter + new Vector3(50f, 10f, -40f)));
            Assert.AreEqual(forest, NestLogic.SiteAt(forest.nestFloor), "둥지 바위산도 그 구역");
            var home = NestCatalog.Home;
            var between = Vector3.Lerp(home.areaCenter, forest.areaCenter, 0.5f);
            Assert.IsNull(NestLogic.SiteAt(between));
        }

        [Test]
        public void NewEgg_StartsTheGatesOver_ButKeepsFoundNests()
        {
            var c = Settings();
            var s = Fresh(c);
            GrowthGates.OpenAll(s);
            NestLogic.Discover(s.nests, "mist_forest");
            var egg = CareLogic.HatchNewEgg(s, c, T0);
            Assert.IsTrue(NestLogic.IsDiscovered(egg.nests, "mist_forest"));
            Assert.IsFalse(NestLogic.CanGrowTo(egg.nests, GrowthStage.Juvenile));
        }
    }
}
