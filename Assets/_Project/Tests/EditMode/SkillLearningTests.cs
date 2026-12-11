using DragonRecipe.Care;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    /// <summary>드레이크 속성 고정과 볼트·브레스 수련 (R-405)</summary>
    public class SkillLearningTests
    {
        static CareSettings Settings() => new CareSettings
        {
            feedXpScale = 0f, maxHunger = 100f, startingHunger = 0f,
            xpToJuvenile = 150f, xpToAdult = 450f, formDominance = 0.4f,
            boltQuestGoal = 10, breathQuestGoal = 8
        };

        [Test]
        public void Hatchling_ElementFollowsDiet()
        {
            var s = new DragonState();
            s.AddTrait(FoodTrait.Fire, 20f);
            Assert.IsTrue(SkillLearning.Element(s, out var t));
            Assert.AreEqual(FoodTrait.Fire, t);
            s.AddTrait(FoodTrait.Water, 50f);
            SkillLearning.Element(s, out t);
            Assert.AreEqual(FoodTrait.Water, t, "해츨링 때는 먹은 것을 따라 바뀐다");
            Assert.IsFalse(s.elementLocked);
        }

        [Test]
        public void BecomingDrake_LocksElement_EvenIfDietChanges()
        {
            var c = Settings();
            var s = new DragonState();
            s.AddTrait(FoodTrait.Fire, 30f);
            var o = new FeedOutcome();
            CareLogic.GainXp(s, c, c.xpToJuvenile, ref o);
            Assert.AreEqual(GrowthStage.Juvenile, s.stage);
            Assert.IsTrue(s.elementLocked);
            Assert.AreEqual(FoodTrait.Fire, s.element);

            CareLogic.Feed(s, c, 90f, FoodTrait.Water); // 물을 훨씬 많이 먹어도
            Assert.IsTrue(SkillLearning.Element(s, out var t));
            Assert.AreEqual(FoodTrait.Fire, t, "드레이크 속성은 바뀌지 않는다");

            o = new FeedOutcome();
            CareLogic.GainXp(s, c, c.xpToAdult, ref o);
            Assert.AreEqual(DragonForm.Ember, s.form, "성체 모습도 드레이크 속성을 따른다");
        }

        [Test]
        public void DrakeWithoutElement_LocksOnFirstElementMeal()
        {
            var c = Settings();
            var s = new DragonState { stage = GrowthStage.Juvenile };
            Assert.IsFalse(SkillLearning.Element(s, out _));
            CareLogic.Feed(s, c, 10f, FoodTrait.Wind);
            Assert.IsTrue(s.elementLocked);
            Assert.AreEqual(FoodTrait.Wind, s.element);
        }

        [Test]
        public void BoltQuest_CountsElementCatches_FromHatchling()
        {
            var c = Settings();
            var s = new DragonState();
            var o = SkillLearning.AfterFlight(s, c, 6, 3);
            Assert.IsFalse(o.learnedBolt);
            Assert.AreEqual(6, s.boltProgress);
            Assert.AreEqual(0, s.breathProgress, "해츨링은 브레스 수련을 하지 않는다");
            o = SkillLearning.AfterFlight(s, c, 5, 0);
            Assert.IsTrue(o.learnedBolt);
            Assert.IsTrue(s.boltLearned);
        }

        [Test]
        public void BreathQuest_NeedsDrakeAndBolt()
        {
            var c = Settings();
            var s = new DragonState { stage = GrowthStage.Juvenile };
            SkillLearning.AfterFlight(s, c, 0, 5);
            Assert.AreEqual(0, s.breathProgress, "볼트를 배우기 전에는 세지 않는다");

            s.boltLearned = true;
            SkillLearning.AfterFlight(s, c, 0, 5);
            Assert.AreEqual(5, s.breathProgress);
            var o = SkillLearning.AfterFlight(s, c, 0, 3);
            Assert.IsTrue(o.learnedBreath);
            Assert.IsTrue(s.breathLearned);
        }

        [Test]
        public void SameFlightBoltLearning_DoesNotCountKillsForBreath()
        {
            var c = Settings();
            var s = new DragonState { stage = GrowthStage.Juvenile, boltProgress = 9 };
            var o = SkillLearning.AfterFlight(s, c, 2, 8);
            Assert.IsTrue(o.learnedBolt);
            Assert.IsFalse(o.learnedBreath);
            Assert.AreEqual(0, s.breathProgress);
        }

        [Test]
        public void OldSave_KeepsSkillsItAlreadyUsed()
        {
            var drake = new DragonState { stage = GrowthStage.Juvenile };
            drake.AddTrait(FoodTrait.Earth, 10f);
            SkillLearning.MigrateOldSave(drake);
            Assert.IsTrue(drake.boltLearned);
            Assert.IsFalse(drake.breathLearned);
            Assert.IsTrue(drake.elementLocked);
            Assert.AreEqual(FoodTrait.Earth, drake.element);

            var adult = new DragonState { stage = GrowthStage.Adult, form = DragonForm.Tide };
            adult.AddTrait(FoodTrait.Fire, 10f);
            SkillLearning.MigrateOldSave(adult);
            Assert.IsTrue(adult.boltLearned && adult.breathLearned);
            Assert.AreEqual(FoodTrait.Water, adult.element, "성체는 성체 모습의 원소");

            var hatchling = new DragonState();
            SkillLearning.MigrateOldSave(hatchling);
            Assert.IsFalse(hatchling.boltLearned);
        }
    }
}
