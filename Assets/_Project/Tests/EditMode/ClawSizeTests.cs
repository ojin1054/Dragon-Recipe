using DragonRecipe.Care;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Tribes;
using DragonRecipe.Upgrades;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>큰 발톱 업그레이드: 낚아채는 범위와 발톱 모습이 함께 커진다</summary>
    public class ClawSizeTests
    {
        [Test]
        public void ClawUpgrades_StackIntoTheBonus()
        {
            var ts = new TribeSettings();
            var s = new DragonState { stage = GrowthStage.Hatchling, tribes = TribeLogic.CreateNew(ts) };
            Assert.AreEqual(1f, UpgradeLogic.BonusOf(s, ts).clawSize);

            var claw1 = UpgradeCatalog.Find("h_claw1");
            Assert.IsNotNull(claw1);
            Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(claw1, s, ts), "억센 발톱 다음에 배운다");
            s.upgrades.owned.Add("h_carry1");
            Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(claw1, s, ts), "해츨링도 배울 수 있다");

            s.upgrades.owned.Add("h_claw1");
            Assert.AreEqual(1.07f, UpgradeLogic.BonusOf(s, ts).clawSize, 1e-4f, "한 레벨");
            s.upgrades.owned.Add("h_claw1");
            s.upgrades.owned.Add("h_claw1");
            Assert.AreEqual(Mathf.Pow(1.07f, 3), UpgradeLogic.BonusOf(s, ts).clawSize, 1e-4f, "끝 레벨");
            for (int i = 0; i < 3; i++) s.upgrades.owned.Add("h_claw2");
            Assert.AreEqual(Mathf.Pow(1.07f, 6), UpgradeLogic.BonusOf(s, ts).clawSize, 1e-4f);
        }

        [Test]
        public void SetClawSize_GrowsTheReach_AndTheClawsDownward()
        {
            var root = new GameObject("Dragon");
            try
            {
                var model = new GameObject("Model").transform;
                model.SetParent(root.transform, false);
                var claw = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                claw.name = "ClawL";
                claw.SetParent(model, false);
                claw.localPosition = new Vector3(-0.25f, -0.55f, 0.3f);
                claw.localScale = new Vector3(0.12f, 0.3f, 0.12f);
                float top = claw.localPosition.y + claw.localScale.y * 0.5f;

                var zoneGo = new GameObject("SnatchZone");
                zoneGo.transform.SetParent(root.transform, false);
                var sphere = zoneGo.AddComponent<SphereCollider>();
                sphere.radius = 1.6f;
                var zone = zoneGo.AddComponent<SnatchZone>();

                zone.SetClawSize(1.44f);
                Assert.AreEqual(1.6f * 1.44f, sphere.radius, 1e-4f, "낚아채는 범위가 커져야 함");
                float k = SnatchZone.ClawVisualScale(1.44f, zone.clawVisualExaggeration);
                Assert.Greater(k, 1.44f, "발톱 모습은 눈에 띄게 더 커진다");
                Assert.AreEqual(0.3f * k, claw.localScale.y, 1e-4f);
                Assert.AreEqual(top, claw.localPosition.y + claw.localScale.y * 0.5f, 1e-4f, "몸에 붙은 윗부분은 그대로");

                // 다시 불러도 겹쳐 커지지 않는다 (기본 크기 기준)
                zone.SetClawSize(1.44f);
                Assert.AreEqual(1.6f * 1.44f, sphere.radius, 1e-4f);
                zone.SetClawSize(1f);
                Assert.AreEqual(1.6f, sphere.radius, 1e-4f);
                Assert.AreEqual(0.3f, claw.localScale.y, 1e-4f);
                Assert.AreEqual(-0.55f, claw.localPosition.y, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
