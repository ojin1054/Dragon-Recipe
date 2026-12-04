using System;
using DragonRecipe.Care;
using DragonRecipe.Farm;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Upgrades;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class GardenLogicTests
    {
        static readonly DateTime T0 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        static FarmSettings TwoPlants()
        {
            var s = new FarmSettings { gardenPlots = 2 };
            s.gardenPlants.Clear();
            s.gardenPlants.Add(new GardenPlant { foodId = "mushroom", growMinutes = 20f });
            s.gardenPlants.Add(new GardenPlant { foodId = "golden_melon", growMinutes = 40f });
            return s;
        }

        static FarmAnimal Common() => FarmLogic.FromStorage("rabbit", FoodTrait.Wind, 6f, false);

        [Test]
        public void Ensure_FillsEveryPlot_WithPlantsInTurn_AndStartsGrowingNow()
        {
            var s = TwoPlants();
            var f = new FarmState();
            Assert.IsTrue(GardenLogic.Ensure(f, s, T0, 1f));
            Assert.AreEqual(2, f.garden.Count);
            Assert.AreEqual("mushroom", f.garden[0].foodId);
            Assert.AreEqual("golden_melon", f.garden[1].foodId);
            Assert.AreEqual(T0.AddMinutes(20).Ticks, f.garden[0].readyUtcTicks);
            Assert.AreEqual(T0.AddMinutes(40).Ticks, f.garden[1].readyUtcTicks);
            // 다시 불러도 그대로
            Assert.IsFalse(GardenLogic.Ensure(f, s, T0.AddMinutes(5), 1f));
            Assert.AreEqual(T0.AddMinutes(20).Ticks, f.garden[0].readyUtcTicks);
        }

        [Test]
        public void Replant_ChangesThePlant_StartsOver_AndKeepsItAfterHarvest()
        {
            var s = TwoPlants();
            var f = new FarmState();
            GardenLogic.Ensure(f, s, T0, 1f);
            Assert.IsFalse(GardenLogic.Replant(f, s, 0, "mushroom", T0, 1f), "같은 식물이면 그대로");
            Assert.IsFalse(GardenLogic.Replant(f, s, 0, "unknown", T0, 1f), "설정에 없는 식물은 못 심는다");
            Assert.IsTrue(GardenLogic.Replant(f, s, 0, "golden_melon", T0.AddMinutes(10), 1f));
            Assert.AreEqual("golden_melon", f.garden[0].foodId);
            Assert.AreEqual(T0.AddMinutes(50).Ticks, f.garden[0].readyUtcTicks, "지금부터 처음부터 자란다");
            Assert.IsTrue(GardenLogic.Harvest(f, s, 0, T0.AddMinutes(50), 1f, 0f, () => 1f, out var id, out _));
            Assert.AreEqual("golden_melon", id);
            Assert.AreEqual("golden_melon", f.garden[0].foodId, "거둔 뒤에도 고른 식물이 다시 자란다");
            Assert.IsFalse(GardenLogic.Replant(f, s, 1, "mushroom", T0.AddMinutes(41), 1f), "다 자란 칸은 먼저 거둔다");
        }

        [Test]
        public void Harvest_OnlyWhenGrown_ThenTheSamePlantGrowsAgain()
        {
            var s = TwoPlants();
            var f = new FarmState();
            GardenLogic.Ensure(f, s, T0, 1f);

            Assert.IsFalse(GardenLogic.Harvest(f, s, 0, T0.AddMinutes(19), 1f, 0f, null, out _, out _));
            var now = T0.AddMinutes(20);
            Assert.IsTrue(GardenLogic.Harvest(f, s, 0, now, 1f, 0f, null, out var id, out bool rare));
            Assert.AreEqual("mushroom", id);
            Assert.IsFalse(rare);
            Assert.AreEqual("mushroom", f.garden[0].foodId);
            Assert.AreEqual(now.Ticks, f.garden[0].startUtcTicks);
            Assert.AreEqual(now.AddMinutes(20).Ticks, f.garden[0].readyUtcTicks);
            Assert.IsFalse(GardenLogic.AnyReady(f, s, now));
        }

        [Test]
        public void Harvest_RareByChance()
        {
            var s = TwoPlants();
            var f = new FarmState();
            GardenLogic.Ensure(f, s, T0, 1f);
            var now = T0.AddHours(1);
            Assert.IsTrue(GardenLogic.Harvest(f, s, 1, now, 1f, 0.1f, () => 0.05f, out _, out bool rare));
            Assert.IsTrue(rare);
            GardenLogic.DebugAdvance(f, TimeSpan.FromHours(1));
            Assert.IsTrue(GardenLogic.Harvest(f, s, 1, now, 1f, 0.1f, () => 0.5f, out _, out rare));
            Assert.IsFalse(rare);
        }

        [Test]
        public void Boost_PuttingAnAnimalIn_CutsTheTime_LikeACombine()
        {
            var s = TwoPlants();
            var f = new FarmState();
            GardenLogic.Ensure(f, s, T0, 1f);
            var pen = FarmLogic.AddAnimal(f, s, "rabbit", FoodTrait.Wind, 6f, false);

            Assert.IsTrue(GardenLogic.Boost(f, s, 1, pen, T0));
            Assert.AreEqual(T0.AddMinutes(40 - s.boostMinutesCommon).Ticks, f.garden[1].readyUtcTicks);
            Assert.AreEqual(0, f.animals.Count, "우리 동물은 빠진다");

            // 남은 시간보다 많이 줄여도 지금보다 앞당겨지지는 않는다
            var hybrid = Common();
            hybrid.hybrid = true;
            Assert.IsTrue(GardenLogic.Boost(f, s, 0, hybrid, T0));
            Assert.AreEqual(T0.Ticks, f.garden[0].readyUtcTicks);
            // 다 자란 칸에는 넣을 수 없다
            Assert.IsFalse(GardenLogic.Boost(f, s, 0, Common(), T0));
        }

        [Test]
        public void Upgrades_AddPlots_AndGrowFaster()
        {
            var s = TwoPlants();
            var f = new FarmState { bonusGardenPlots = 1 };
            GardenLogic.Ensure(f, s, T0, 0.7f);
            Assert.AreEqual(3, f.garden.Count);
            Assert.AreEqual("mushroom", f.garden[2].foodId, "세 번째 칸은 다시 첫 식물");
            Assert.AreEqual(T0.AddMinutes(14).Ticks, f.garden[0].readyUtcTicks);
        }

        [Test]
        public void UpgradeNodes_GardenEffects_AreApplied()
        {
            var ts = new Tribes.TribeSettings();
            var st = new DragonState { stage = GrowthStage.Adult, tribes = Tribes.TribeLogic.CreateNew(ts) };
            for (int i = 0; i < 3; i++) st.upgrades.owned.Add("n_garden2"); // 3레벨
            st.upgrades.owned.Add("n_garden3");
            var b = UpgradeLogic.BonusOf(st, ts);
            Assert.AreEqual(0.91f * 0.89f * 0.87f, b.gardenGrowth, 1e-4f, "레벨마다 9 · 11 · 13%");
            Assert.AreEqual(0.1f + 0.05f, b.gardenRare, 1e-4f, "황금 정원 + 잿빛 거름 3레벨");
        }

        [Test]
        public void CombineUpgrades_MoreSlots_AndFasterCombines()
        {
            var ts = new Tribes.TribeSettings();
            var st = new DragonState { stage = GrowthStage.Adult, tribes = Tribes.TribeLogic.CreateNew(ts) };
            foreach (var id in new[] { "n_combine_fast1", "n_combine_fast2" })
                for (int i = 0; i < 3; i++) st.upgrades.owned.Add(id); // 각 3레벨
            var b = UpgradeLogic.BonusOf(st, ts);
            float t = 0.92f * 0.9f * 0.88f;
            Assert.AreEqual(t, b.combineTime, 1e-4f, "레벨마다 커진다: 8 · 10 · 12% (대연금술사의 손은 영감, R-347)");
            Assert.AreEqual(0.2f, b.inspire, 1e-4f, "영감 10% + 5%p + 5%p");
            var recipe = new CombineRecipe { durationMinutes = 30f };
            Assert.AreEqual(30f * t, FarmLogic.CombineMinutes(recipe, b.combineTime), 1e-2f);

            // 세 번째 · 네 번째 조합터: 살 때 조합 칸이 하나씩 는다 (두 번째 조합터 다음으로 이어짐)
            Assert.AreEqual("n_combine", UpgradeCatalog.Find("n_combine2").requires[0]);
            Assert.AreEqual("n_combine2", UpgradeCatalog.Find("n_combine3").requires[0]);
            foreach (var id in new[] { "n_combine2", "n_combine3" })
            {
                var fx = UpgradeCatalog.Find(id).effects;
                Assert.AreEqual(UpgradeEffectKind.CombineSlots, fx[0].kind, id);
            }
        }

        [Test]
        public void RemovedPlant_IsResownWithThatPlotsPlant()
        {
            var s = TwoPlants();
            var f = new FarmState();
            f.garden.Add(new GardenPlot { foodId = "old_weed", startUtcTicks = T0.Ticks, readyUtcTicks = T0.Ticks });
            Assert.IsTrue(GardenLogic.Ensure(f, s, T0, 1f));
            Assert.AreEqual("mushroom", f.garden[0].foodId);
            Assert.AreEqual(2, f.garden.Count);
        }
    }
}
