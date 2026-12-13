using DragonRecipe.Care;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Skills;
using DragonRecipe.Tribes;
using DragonRecipe.Upgrades;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>R-407: 스킬 값 2배 · 스킬 가지 곡선 · 성장 단계 상한 · 별미 · 종족 선물</summary>
    public class SkillCostTests
    {
        readonly TribeSettings _ts = new TribeSettings();

        DragonState NewState(GrowthStage stage = GrowthStage.Adult)
        {
            var s = new DragonState { stage = stage };
            s.tribes = TribeLogic.CreateNew(_ts);
            return s;
        }

        static UpgradeNode Node(string id) => UpgradeCatalog.Find(id);

        static void Stock(DragonState s, FoodTrait t, int count, bool rare = false)
        {
            for (int i = 0; i < count; i++)
                s.storage.Add(new StoredFood { id = "x", trait = t, satiety = 10f, rare = rare });
        }

        [Test]
        public void SkillCosts_AreDoubled()
        {
            Assert.AreEqual(4, Node("s_cooldown").costs[0].count, "불 2 → 4");
            Assert.AreEqual(2, UpgradeLogic.CostNow(Node("s_cooldown"), Node("s_cooldown").costs[0], NewState()), "첫 레벨 0.6배 → 2");
        }

        [Test]
        public void SkillCurve_RisesPerSkillLevel_OnlyForSkillBranch()
        {
            var s = NewState();
            var bolt = Node("s_burst");
            var glide = Node("f_glide");
            float before = UpgradeLogic.CostScale(bolt, s.upgrades);
            Assert.AreEqual(1f, before, 1e-5f);
            // 스킬 가지 2레벨을 배우면: 전체 +5%(노드 하나) x 스킬 +40%(레벨 둘)
            s.upgrades.owned.Add("s_cooldown");
            s.upgrades.owned.Add("s_cooldown");
            Assert.AreEqual(1.05f * 1.4f, UpgradeLogic.CostScale(bolt, s.upgrades), 1e-4f);
            Assert.AreEqual(1.05f, UpgradeLogic.CostScale(glide, s.upgrades), 1e-4f, "비행 가지는 스킬 곡선을 받지 않는다");
        }

        [Test]
        public void SkillLevels_AreCappedByStage()
        {
            var s = NewState(GrowthStage.Hatchling);
            var n = Node("s_cooldown");
            Stock(s, FoodTrait.Fire, 200);
            Assert.IsTrue(UpgradeLogic.Buy(n, s, _ts));
            Assert.IsTrue(UpgradeLogic.IsStageCapped(n, s), "해츨링은 1레벨까지");
            Assert.IsFalse(UpgradeLogic.Buy(n, s, _ts));
            s.stage = GrowthStage.Juvenile;
            Assert.IsTrue(UpgradeLogic.Buy(n, s, _ts));
            Assert.IsTrue(UpgradeLogic.IsStageCapped(n, s), "드레이크는 2레벨까지");
            Assert.IsFalse(UpgradeLogic.Buy(n, s, _ts));
            s.stage = GrowthStage.Adult;
            Assert.IsTrue(UpgradeLogic.Buy(n, s, _ts));
            Assert.AreEqual(3, s.upgrades.Level("s_cooldown"));
            Assert.IsFalse(UpgradeLogic.IsStageCapped(n, s), "끝 레벨은 막힌 것이 아니다");
        }

        [Test]
        public void StageCap_DoesNotTouchOtherBranches()
        {
            var s = NewState(GrowthStage.Hatchling);
            var n = Node("f_glide");
            Assert.AreEqual(n.maxLevel, UpgradeLogic.LevelCap(n, GrowthStage.Hatchling));
        }

        [Test]
        public void Delicacy_OnlyFromRareElementFood_AndLastsOneFlight()
        {
            var s = NewState();
            Assert.IsFalse(DelicacyLogic.Serve(s, FoodTrait.Fire, rare: false));
            Assert.IsFalse(DelicacyLogic.Serve(s, FoodTrait.None, rare: true));
            Assert.IsFalse(DelicacyLogic.Serve(s, FoodTrait.Light, rare: true), "보류된 원소는 별미가 아니다");
            Assert.IsTrue(DelicacyLogic.Serve(s, FoodTrait.Water, rare: true));
            Assert.IsTrue(DelicacyLogic.Serve(s, FoodTrait.Fire, rare: true), "새로 먹이면 덮어쓴다");
            Assert.IsTrue(DelicacyLogic.Active(s, out var t));
            Assert.AreEqual(FoodTrait.Fire, t);
            Assert.IsTrue(DelicacyLogic.TripleBolt(s));
            DelicacyLogic.AfterFlight(s);
            Assert.IsFalse(DelicacyLogic.Active(s, out _));
            DelicacyLogic.AfterFlight(s);
            Assert.AreEqual(0, s.delicacyFlights);
        }

        [Test]
        public void Delicacy_ChangesSkills_WithoutTouchingTheOriginal()
        {
            var book = new SkillBook();
            var orb = book.fireOrb;
            var s = NewState();

            DelicacyLogic.Serve(s, FoodTrait.Wind, true);
            var wind = DelicacyLogic.Apply(orb, s);
            Assert.AreEqual(orb.maxCharges + 1, wind.maxCharges);
            Assert.AreEqual(orb.cooldown * DelicacyLogic.WindCooldown, wind.cooldown, 1e-4f);

            DelicacyLogic.Serve(s, FoodTrait.Earth, true);
            var earth = DelicacyLogic.Apply(orb, s);
            Assert.AreEqual(orb.burstRadius * DelicacyLogic.EarthBurst, earth.burstRadius, 1e-4f);
            Assert.IsTrue((earth.enemyEffects & SkillEffect.Push) != 0);

            DelicacyLogic.Serve(s, FoodTrait.Water, true);
            var water = DelicacyLogic.Apply(orb, s);
            Assert.AreEqual(orb.staminaCost * DelicacyLogic.WaterStamina, water.staminaCost, 1e-4f);
            var breath = book.Breath(DragonForm.Tide);
            var wb = DelicacyLogic.Apply(breath, s);
            Assert.AreEqual(breath.staminaPerSecond * DelicacyLogic.WaterStamina, wb.staminaPerSecond, 1e-4f);
            Assert.AreEqual(breath.range * DelicacyLogic.WaterBreathRange, wb.range, 1e-3f);
            Assert.AreEqual(1.5f, DelicacyLogic.EarthBurst, 1e-5f, "땅 별미는 범위 150%");

            DelicacyLogic.Serve(s, FoodTrait.Fire, true);
            Assert.AreSame(orb, DelicacyLogic.Apply(orb, s), "불은 갈래만 늘고 수치는 그대로");
            Assert.AreEqual(orb.damage * DelicacyLogic.SideBoltDamage, DelicacyLogic.SideBolt(orb).damage, 1e-4f);

            // 원본은 그대로
            Assert.AreEqual(new SkillBook().fireOrb.maxCharges, orb.maxCharges);
            Assert.AreEqual(new SkillBook().fireOrb.burstRadius, orb.burstRadius, 1e-5f);
        }

        [Test]
        public void SideBolts_SpreadLevelToBothSides()
        {
            var v = new Vector3(0f, -2f, 30f);
            var l = DelicacyLogic.SideVelocity(v, -1f);
            var r = DelicacyLogic.SideVelocity(v, 1f);
            Assert.AreEqual(v.magnitude, l.magnitude, 1e-3f);
            Assert.AreEqual(v.y, l.y, 1e-4f, "수평으로만 돈다");
            Assert.AreEqual(-l.x, r.x, 1e-3f);
            Assert.AreEqual(DelicacyLogic.SideBoltAngle, Vector3.Angle(new Vector3(v.x, 0f, v.z), new Vector3(r.x, 0f, r.z)), 1e-2f);
        }

        [Test]
        public void TribeGifts_FavoriteElementGivesMore()
        {
            Assert.AreEqual(_ts.giftFavoriteRep, TribeGifts.RepFor(Tribe.Orc, FoodTrait.Fire, _ts));
            Assert.AreEqual(_ts.giftRep, TribeGifts.RepFor(Tribe.Orc, FoodTrait.Water, _ts));
            Assert.AreEqual(FoodTrait.Earth, TribeGifts.Favorite(Tribe.Human));
            Assert.AreEqual(FoodTrait.Wind, TribeGifts.Favorite(Tribe.Elf));
            Assert.IsFalse(TribeGifts.Accepts(Standing.Hostile));
            Assert.IsTrue(TribeGifts.Accepts(Standing.Wary));
        }

        [Test]
        public void TribeGifts_NeedLowPassOverSquare()
        {
            var center = new Vector3(100f, 0f, 50f);
            Assert.IsTrue(TribeGifts.InSquare(center + new Vector3(10f, 12f, 0f), 12f, center, _ts));
            Assert.IsFalse(TribeGifts.InSquare(center + new Vector3(10f, 60f, 0f), 60f, center, _ts), "너무 높다");
            Assert.IsFalse(TribeGifts.InSquare(center + new Vector3(40f, 10f, 0f), 10f, center, _ts), "광장 밖");
        }
    }
}
