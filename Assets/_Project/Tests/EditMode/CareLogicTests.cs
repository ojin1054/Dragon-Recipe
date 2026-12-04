using System;
using System.IO;
using DragonRecipe.Care;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class CareLogicTests
    {
        static readonly DateTime T0 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        static CareSettings Settings() => new CareSettings
        {
            feedXpScale = 1f, // 먹어서 자라는 예전 규칙으로 성장 계산을 본다 (게임 기본값은 0: 비행 경험치로만 자란다)
            maxHunger = 100f, startingHunger = 50f, hungerDecayPerHour = 20f, offlineCapHours = 8f,
            xpToJuvenile = 150f, xpToAdult = 450f, starvationRecovery = 20f,
            hungerStaminaLossMax = 0.5f, starvingFlapLiftMultiplier = 0.8f
        };

        [Test]
        public void Hunger_DecaysWithRealTime()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0);
            CareLogic.ApplyElapsed(s, c, T0.AddHours(1));
            Assert.AreEqual(30f, s.hunger, 0.01f);
        }

        [Test]
        public void GrowingUp_HealsInjury()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0);
            s.injured = true;
            s.hunger = 0f;
            s.growthXp = c.xpToJuvenile - 5f;
            GrowthGates.OpenAll(s);
            CareLogic.Feed(s, c, 2f, FoodTrait.Earth);
            Assert.IsTrue(s.injured, "자라지 않으면 그대로 다친 채");
            var o = CareLogic.Feed(s, c, 30f, FoodTrait.Earth);
            Assert.IsTrue(o.stageChanged);
            Assert.IsFalse(s.injured, "자라면 다친 곳이 나아야 함");
        }

        [Test]
        public void ByDefault_EatingGivesNoXp_FlightXpDoes()
        {
            var c = new CareSettings();
            var s = DragonState.CreateNew(c, T0);
            s.hunger = 0f;
            var o = CareLogic.Feed(s, c, 60f, FoodTrait.Earth);
            Assert.Greater(o.absorbed, 0f);
            Assert.AreEqual(0f, s.growthXp, 1e-4f, "먹어서는 자라지 않는다");

            GrowthGates.OpenAll(s);
            var grow = new FeedOutcome { newStage = s.stage };
            float gained = CareLogic.GainXp(s, c, c.xpToJuvenile + 5f, ref grow);
            Assert.AreEqual(c.xpToJuvenile + 5f, gained, 1e-3f);
            Assert.IsTrue(grow.stageChanged, "비행에서 번 경험치로 자란다");
            Assert.AreEqual(GrowthStage.Juvenile, s.stage);
        }

        [Test]
        public void FlightXp_IsNotStoppedByAGate()
        {
            var c = new CareSettings();
            var s = DragonState.CreateNew(c, T0);
            var grow = new FeedOutcome { newStage = s.stage };
            float gained = CareLogic.GainXp(s, c, 9999f, ref grow);
            // R-259: 성장 관문 사냥 조건을 없앴다. 경험치는 문턱에서 멈추지 않는다
            Assert.Greater(gained, c.xpToJuvenile, "관문 둥지 사냥 없이도 문턱을 넘어 쌓인다");
        }

        [Test]
        public void Injury_HealsAfterEnoughRealTime()
        {
            var c = Settings();
            c.injuryHealHours = 3f;
            var s = DragonState.CreateNew(c, T0);
            s.injured = true;
            CareLogic.ApplyElapsed(s, c, T0.AddHours(2));
            Assert.IsTrue(s.injured, "아직 시간이 모자람");
            CareLogic.ApplyElapsed(s, c, T0.AddHours(3.5));
            Assert.IsFalse(s.injured, "시간이 차면 나아야 함");
            Assert.AreEqual(0f, s.injuredHours);
        }

        [Test]
        public void Injury_TimerRestartsForNewInjury()
        {
            var c = Settings();
            c.injuryHealHours = 3f;
            var s = DragonState.CreateNew(c, T0);
            s.injured = true;
            CareLogic.ApplyElapsed(s, c, T0.AddHours(2));
            s.injured = false; // 물약으로 나음
            CareLogic.ApplyElapsed(s, c, T0.AddHours(2.5));
            s.injured = true;  // 다시 다침
            CareLogic.ApplyElapsed(s, c, T0.AddHours(4.5));
            Assert.IsTrue(s.injured, "새 부상은 처음부터 다시 센다");
        }

        [Test]
        public void Injury_DoesNotHealByTimeWhenDisabled()
        {
            var c = Settings();
            c.injuryHealHours = 0f;
            var s = DragonState.CreateNew(c, T0);
            s.injured = true;
            CareLogic.ApplyElapsed(s, c, T0.AddHours(8));
            Assert.IsTrue(s.injured);
        }

        [Test]
        public void Hunger_NeverBelowZero()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0);
            CareLogic.ApplyElapsed(s, c, T0.AddHours(5));
            Assert.AreEqual(0f, s.hunger);
            Assert.IsTrue(CareLogic.IsStarving(s));
        }

        [Test]
        public void OfflineDecay_IsCapped()
        {
            var c = Settings();
            c.hungerDecayPerHour = 5f;
            var s = DragonState.CreateNew(c, T0);
            s.hunger = 100f;
            CareLogic.ApplyElapsed(s, c, T0.AddDays(3)); // 72시간 → 8시간만 반영
            Assert.AreEqual(100f - 8f * 5f, s.hunger, 0.01f);
        }

        [Test]
        public void ClockGoingBackwards_DoesNothing()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0);
            CareLogic.ApplyElapsed(s, c, T0.AddHours(-3));
            Assert.AreEqual(50f, s.hunger);
            Assert.AreEqual(T0.AddHours(-3).Ticks, s.lastTickUtc);
        }

        [Test]
        public void Feeding_FillsHunger_AndWastesOverflow()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0); // 50
            var o = CareLogic.Feed(s, c, 70f, FoodTrait.Earth);
            Assert.AreEqual(100f, s.hunger, 0.01f);
            Assert.AreEqual(50f, o.absorbed, 0.01f);
            Assert.AreEqual(20f, o.wasted, 0.01f);
            Assert.AreEqual(50f, s.growthXp, 0.01f, "경험치는 실제로 먹은 양만큼");
        }

        [Test]
        public void Feeding_RecordsTraits()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0);
            CareLogic.Feed(s, c, 10f, FoodTrait.Water);
            CareLogic.Feed(s, c, 5f, FoodTrait.Water);
            CareLogic.Feed(s, c, 8f, FoodTrait.Fire);
            Assert.AreEqual(15f, s.GetTrait(FoodTrait.Water), 0.01f);
            Assert.AreEqual(8f, s.GetTrait(FoodTrait.Fire), 0.01f);
            Assert.AreEqual(0f, s.GetTrait(FoodTrait.Wind));
        }

        [Test]
        public void Starving_FirstPartOfMeal_GivesNoXp()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0);
            s.hunger = 0f;
            var o = CareLogic.Feed(s, c, 30f, FoodTrait.Earth);
            Assert.AreEqual(30f, s.hunger, 0.01f);
            Assert.AreEqual(10f, o.xpGained, 0.01f);
        }

        [Test]
        public void Growth_ChangesStage_AtThresholds()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0);
            s.growthXp = 140f;
            s.hunger = 0.5f; // 굶주림 아님
            GrowthGates.OpenAll(s);
            var o = CareLogic.Feed(s, c, 20f, FoodTrait.Earth);
            Assert.IsTrue(o.stageChanged);
            Assert.AreEqual(GrowthStage.Juvenile, s.stage);

            s.growthXp = 449f;
            s.hunger = 50f;
            CareLogic.Feed(s, c, 5f, FoodTrait.Earth);
            Assert.AreEqual(GrowthStage.Adult, s.stage);
        }

        [Test]
        public void StageProgress_IsWithinStage()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0);
            s.growthXp = 75f;
            Assert.AreEqual(0.5f, CareLogic.StageProgress(s, c), 0.001f);
            s.stage = GrowthStage.Juvenile;
            s.growthXp = 300f;
            Assert.AreEqual(0.5f, CareLogic.StageProgress(s, c), 0.001f);
        }

        [Test]
        public void Starving_WeakensFlight_WithoutTouchingOriginal()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0);
            var original = new FlightParams();
            float stamina = original.maxStamina, lift = original.flapLift;

            s.hunger = c.maxHunger;
            var normal = CareLogic.FlightParamsFor(original, s, c);
            Assert.AreEqual(stamina, normal.maxStamina);
            Assert.AreEqual(0f, normal.hungerStaminaLoss, 1e-4f, "배부르면 줄지 않는다");

            s.hunger = c.maxHunger * 0.5f;
            Assert.AreEqual(0.25f, CareLogic.FlightParamsFor(original, s, c).hungerStaminaLoss, 1e-4f, "반쯤 배고프면 4분의 1");

            s.hunger = 0f;
            var weak = CareLogic.FlightParamsFor(original, s, c);
            Assert.AreEqual(0.5f, weak.hungerStaminaLoss, 1e-4f, "배가 텅 비어도 절반까지만");
            var model = new FlightModel(weak);
            Assert.AreEqual(stamina * 0.5f, model.StaminaCeiling, 0.01f, "스태미나 상한이 절반에서 출발한다");
            Assert.AreEqual(lift * 0.8f, weak.flapLift, 0.01f);
            Assert.AreEqual(stamina, original.maxStamina, "원본 에셋 값이 바뀌면 안 됨");
        }

        [Test]
        public void Injured_RunsAndFliesSlower()
        {
            var c = Settings();
            var s = DragonState.CreateNew(c, T0);
            var original = new FlightParams();

            var healthy = CareLogic.FlightParamsFor(original, s, c);
            Assert.AreEqual(original.runMaxSpeed, healthy.runMaxSpeed, 0.001f);
            Assert.AreEqual(original.maxSpeed, healthy.maxSpeed, 0.001f);

            s.injured = true;
            var hurt = CareLogic.FlightParamsFor(original, s, c);
            Assert.AreEqual(original.runMaxSpeed * c.injuredRunMultiplier, hurt.runMaxSpeed, 0.001f, "다치면 달리기가 느려져야 함");
            Assert.AreEqual(original.runTapAccel * c.injuredRunMultiplier, hurt.runTapAccel, 0.001f);
            Assert.AreEqual(original.maxSpeed * c.injuredSpeedMultiplier, hurt.maxSpeed, 0.001f, "다치면 나는 속도가 줄어야 함");
            Assert.AreEqual(original.launchMaxSpeed * c.injuredSpeedMultiplier, hurt.launchMaxSpeed, 0.001f);
            Assert.Less(hurt.flapThrust, original.flapThrust);
            Assert.Less(c.injuredRunMultiplier, 1f);
            Assert.Less(c.injuredSpeedMultiplier, 1f);
            Assert.AreEqual(new FlightParams().maxSpeed, original.maxSpeed, "원본 값이 바뀌면 안 됨");
        }

        [Test]
        public void Save_RoundTrips()
        {
            string path = Path.Combine(Path.GetTempPath(), $"dragon_save_test_{Guid.NewGuid():N}.json");
            SaveSystem.PathOverride = path;
            try
            {
                var c = Settings();
                var s = DragonState.CreateNew(c, T0);
                s.growthXp = 123f;
                s.stage = GrowthStage.Juvenile;
                s.injured = true;
                s.AddTrait(FoodTrait.Fire, 7f);
                SaveSystem.Save(s);

                Assert.IsTrue(SaveSystem.TryLoad(out var loaded));
                Assert.AreEqual(123f, loaded.growthXp);
                Assert.AreEqual(GrowthStage.Juvenile, loaded.stage);
                Assert.IsTrue(loaded.injured);
                Assert.AreEqual(7f, loaded.GetTrait(FoodTrait.Fire));
                Assert.AreEqual(T0.Ticks, loaded.lastTickUtc);
            }
            finally
            {
                SaveSystem.PathOverride = null;
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
