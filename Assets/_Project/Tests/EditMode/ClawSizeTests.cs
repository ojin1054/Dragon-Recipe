using DragonRecipe.Care;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Tribes;
using DragonRecipe.Upgrades;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>낚아채기를 돕는 업그레이드: 날개 돌풍(끌어오기)과 그림자 덮치기(확률로 얼어붙음)</summary>
    public class ClawSizeTests
    {
        [Test]
        public void GustAndShadowUpgrades_StackIntoTheBonus()
        {
            var ts = new TribeSettings();
            var s = new DragonState { stage = GrowthStage.Hatchling, tribes = TribeLogic.CreateNew(ts) };
            var none = UpgradeLogic.BonusOf(s, ts);
            Assert.AreEqual(0f, none.gustReach);
            Assert.AreEqual(0f, none.shadowFreeze);

            var gust = UpgradeCatalog.Find("h_claw1");
            Assert.IsNotNull(gust);
            Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(gust, s, ts), "억센 발톱 다음에 배운다");
            s.upgrades.owned.Add("h_carry1");
            Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(gust, s, ts), "해츨링도 배울 수 있다");

            s.upgrades.owned.Add("h_claw1");
            Assert.AreEqual(0.8f, UpgradeLogic.BonusOf(s, ts).gustReach, 1e-4f, "한 레벨");
            s.upgrades.owned.Add("h_claw1");
            s.upgrades.owned.Add("h_claw1");
            Assert.AreEqual(3.6f, UpgradeLogic.BonusOf(s, ts).gustReach, 1e-4f, "끝 레벨 (0.8 + 1.2 + 1.6)");

            s.upgrades.owned.Add("h_claw2");
            Assert.AreEqual(0.1f, UpgradeLogic.BonusOf(s, ts).shadowFreeze, 1e-4f, "한 레벨");
            s.upgrades.owned.Add("h_claw2");
            s.upgrades.owned.Add("h_claw2");
            Assert.AreEqual(0.45f, UpgradeLogic.BonusOf(s, ts).shadowFreeze, 1e-4f, "끝 레벨 (10 + 15 + 20%)");
        }

        [Test]
        public void Gust_ReachesJustBeyondTheClaws_AndPullsToThem()
        {
            var center = new Vector3(0, 5, 0);
            Assert.IsFalse(GustRules.InReach(center, center + Vector3.right * 2f, 1.6f, 0f), "업그레이드가 없으면 돌풍도 없다");
            Assert.IsTrue(GustRules.InReach(center, center + Vector3.right * 2.5f, 1.6f, 1.2f));
            Assert.IsFalse(GustRules.InReach(center, center + Vector3.right * 3f, 1.6f, 1.2f));
            Assert.IsTrue(GustRules.InReach(center, center + Vector3.right * 5f, 1.6f, 3.6f), "끝 레벨");
            Assert.IsFalse(GustRules.InReach(center, center + Vector3.down * 6f, 1.6f, 3.6f), "너무 높이 날면 안 닿는다");

            var off = new Vector3(3, -1, 0);
            Assert.AreEqual(center + off, GustRules.PullPosition(center, off, 0f));
            Assert.AreEqual(center, GustRules.PullPosition(center, off, 1f));
            Assert.Less((GustRules.PullPosition(center, off, 0.5f) - center).magnitude, off.magnitude * 0.5f, "처음에 빠르게 끌려온다");
        }

        [Test]
        public void Shadow_FallsAlongTheSun_AndFreezesByChance()
        {
            var dragon = new Vector3(0, 10, 0);
            // 해가 비스듬하면 그림자가 그만큼 비켜 떨어진다
            var slant = new Vector3(1, -1, 0).normalized;
            var p = ShadowRules.ShadowPoint(dragon, slant, 0f);
            Assert.AreEqual(10f, p.x, 1e-3f);
            Assert.AreEqual(0f, p.y, 1e-3f);
            Assert.AreEqual(new Vector3(0, 0, 0), ShadowRules.ShadowPoint(dragon, Vector3.down, 0f));
            Assert.AreEqual(new Vector3(0, 0, 0), ShadowRules.ShadowPoint(dragon, Vector3.right, 0f), "해가 너무 낮으면 바로 아래");

            Assert.IsTrue(ShadowRules.Covers(p, new Vector3(11, 0, 1), ShadowRules.BaseRadius, 10f));
            Assert.IsFalse(ShadowRules.Covers(p, new Vector3(14, 0, 0), ShadowRules.BaseRadius, 10f));
            Assert.IsFalse(ShadowRules.Covers(p, new Vector3(10, 0, 0), ShadowRules.BaseRadius, ShadowRules.MaxHeight + 1f), "너무 높으면 겁먹지 않는다");

            Assert.IsFalse(ShadowRules.Freezes(0f, 0f), "업그레이드가 없으면 안 얼어붙는다");
            Assert.IsTrue(ShadowRules.Freezes(0.15f, 0.1f));
            Assert.IsFalse(ShadowRules.Freezes(0.15f, 0.2f));
            Assert.IsTrue(ShadowRules.Freezes(0.45f, 0.4f));
        }
    }
}
