using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Skills;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class SkillRulesTests
    {
        readonly SkillBook _book = new SkillBook();

        [Test]
        public void Hatchling_CanShootOrb_NoBreath()
        {
            Assert.AreSame(_book.fireOrb, SkillRules.PickOrb(_book, GrowthStage.Hatchling, true, FoodTrait.Fire));
            Assert.IsNull(SkillRules.PickBreath(_book, GrowthStage.Hatchling, DragonForm.None));
        }

        [Test]
        public void Juvenile_ShootsOrbOfTrait_AndCanBreathe()
        {
            Assert.AreSame(_book.rockOrb, SkillRules.PickOrb(_book, GrowthStage.Juvenile, true, FoodTrait.Earth));
            Assert.AreSame(_book.waterOrb, SkillRules.PickOrb(_book, GrowthStage.Juvenile, true, FoodTrait.Water));
            Assert.AreSame(_book.fireOrb, SkillRules.PickOrb(_book, GrowthStage.Juvenile, true, FoodTrait.Fire));
            Assert.AreSame(_book.seedOrb, SkillRules.PickOrb(_book, GrowthStage.Juvenile, true, FoodTrait.Wind));
            Assert.AreSame(_book.waterJet, SkillRules.PickBreath(_book, GrowthStage.Juvenile, DragonForm.Ember));
        }

        [Test]
        public void Juvenile_WithoutTraits_HasNoSkill()
        {
            Assert.IsNull(SkillRules.PickOrb(_book, GrowthStage.Juvenile, false, FoodTrait.Earth));
        }

        [Test]
        public void Adult_KeepsOrb_AndUsesCommonWaterBreath()
        {
            Assert.AreSame(_book.fireOrb, SkillRules.PickOrb(_book, GrowthStage.Adult, true, FoodTrait.Fire));
            foreach (DragonForm form in System.Enum.GetValues(typeof(DragonForm)))
                Assert.AreSame(_book.waterJet, SkillRules.PickBreath(_book, GrowthStage.Adult, form));
        }

        [Test]
        public void Pick_FromState_NeedsLearnedSkills()
        {
            var s = new DragonState { stage = GrowthStage.Hatchling };
            s.AddTrait(FoodTrait.Water, 30f);
            s.AddTrait(FoodTrait.Fire, 10f);
            Assert.IsNull(SkillRules.PickOrb(_book, s), "볼트 수련 전");
            s.boltLearned = true;
            Assert.AreSame(_book.waterOrb, SkillRules.PickOrb(_book, s), "해츨링도 배우면 쏜다");
            s.breathLearned = true;
            Assert.IsNull(SkillRules.PickBreath(_book, s), "해츨링은 브레스를 못 뿜는다");
            s.stage = GrowthStage.Juvenile;
            SkillLearning.LockElement(s);
            Assert.AreSame(_book.waterJet, SkillRules.PickBreath(_book, s), "드레이크부터 브레스");
            s.stage = GrowthStage.Adult;
            s.form = DragonForm.Tide;
            Assert.AreSame(_book.waterOrb, SkillRules.PickOrb(_book, s));
            Assert.AreSame(_book.waterJet, SkillRules.PickBreath(_book, s));
        }

        [Test]
        public void Charges_UseAndRefill()
        {
            var c = new SkillCharges(2, 1f);
            Assert.IsTrue(c.TryUse());
            Assert.IsTrue(c.TryUse());
            Assert.IsFalse(c.TryUse());
            c.Tick(0.5f);
            Assert.AreEqual(0, c.count);
            Assert.AreEqual(0.5f, c.Progress, 1e-4f);
            c.Tick(0.6f);
            Assert.AreEqual(1, c.count);
            c.Tick(5f);
            Assert.AreEqual(2, c.count);
            Assert.IsTrue(c.Full);
            Assert.AreEqual(1f, c.Progress);
        }

        [Test]
        public void Orb_NeedsChargeAndStamina()
        {
            var s = _book.rockOrb;
            var c = new SkillCharges(s.maxCharges, s.cooldown);
            Assert.IsTrue(SkillRules.CanFireOrb(s, c, s.staminaCost));
            Assert.IsFalse(SkillRules.CanFireOrb(s, c, s.staminaCost - 0.1f));
            c.count = 0;
            Assert.IsFalse(SkillRules.CanFireOrb(s, c, 999f));
        }

        [Test]
        public void Breath_NeedsMinStaminaToStart_ButContinuesUntilEmpty()
        {
            var s = _book.fireBreath;
            Assert.IsFalse(SkillRules.CanBreathe(s, s.minStamina - 1f, false));
            Assert.IsTrue(SkillRules.CanBreathe(s, s.minStamina, false));
            Assert.IsTrue(SkillRules.CanBreathe(s, 1f, true));
            Assert.IsFalse(SkillRules.CanBreathe(s, 0f, true));
            Assert.AreEqual(s.staminaPerSecond * 0.5f, SkillRules.BreathDrain(s, 0.5f, 100f), 1e-4f);
            Assert.AreEqual(3f, SkillRules.BreathDrain(s, 10f, 3f), 1e-4f);
        }

        [Test]
        public void Cone_ContainsFrontNotBehind()
        {
            var a = SkillArea.Of(_book.fireBreath, Vector3.zero, Vector3.forward);
            Assert.IsTrue(a.Contains(new Vector3(0, 0, 10)));
            Assert.IsTrue(a.Contains(new Vector3(2, 0, 10)));
            Assert.IsFalse(a.Contains(new Vector3(10, 0, 3)));
            Assert.IsFalse(a.Contains(new Vector3(0, 0, -5)));
            Assert.IsFalse(a.Contains(new Vector3(0, 0, a.range + 2f)));
        }

        [Test]
        public void Line_IsLongAndThin()
        {
            var a = SkillArea.Of(_book.waterJet, Vector3.zero, Vector3.right);
            Assert.IsTrue(a.Contains(new Vector3(30, 0, 0)));
            Assert.IsTrue(a.Contains(new Vector3(20, 3, 0)));
            Assert.IsFalse(a.Contains(new Vector3(20, 6, 0)));
            Assert.IsFalse(a.Contains(new Vector3(-3, 0, 0)));
        }

        [Test]
        public void Ring_IsSphereAroundDragon_AndBoundsCoverArea()
        {
            var a = SkillArea.Of(_book.roar, new Vector3(5, 5, 5), Vector3.forward);
            Assert.IsTrue(a.Contains(new Vector3(5, 5 - 10, 5)));
            Assert.IsFalse(a.Contains(new Vector3(5, 5, 5 + a.range + 2f)));
            var cone = SkillArea.Of(_book.fireBreath, Vector3.zero, Vector3.forward);
            var far = new Vector3(0, 0, cone.range - 0.1f);
            Assert.IsTrue(cone.Contains(far));
            Assert.LessOrEqual(Vector3.Distance(cone.Center, far), cone.Radius);
        }

        [Test]
        public void Breaths_ReachFartherThanOrbBursts()
        {
            float maxBurst = Mathf.Max(_book.rockOrb.burstRadius, _book.waterOrb.burstRadius, _book.fireOrb.burstRadius, _book.seedOrb.burstRadius);
            foreach (var b in new[] { _book.fireBreath, _book.waterJet, _book.pollenMist, _book.roar, _book.rainbowBreath })
                Assert.Greater(b.range, maxBurst * 4f, b.id);
        }

        [Test]
        public void EnemyHit_MapsEffects()
        {
            var fire = SkillRules.EnemyHit(_book.fireOrb, Vector3.forward);
            Assert.Greater(fire.burn, 0f);
            Assert.AreEqual(0f, fire.stun);
            var water = SkillRules.EnemyHit(_book.waterOrb, Vector3.forward * 3f);
            Assert.IsTrue(water.clearArrows);
            Assert.AreEqual(_book.waterOrb.pushForce, water.push.magnitude, 1e-4f);
            var tick = SkillRules.EnemyHit(_book.fireBreath, Vector3.forward, 0.1f);
            Assert.AreEqual(_book.fireBreath.damage * 0.1f, tick.damage, 1e-4f);
        }

        [Test]
        public void Breaths_NeverPush()
        {
            // R-414: 브레스에 맞아도 밀려나지 않는다 (밀기가 붙은 값이 남아 있어도)
            foreach (var b in new[] { _book.fireBreath, _book.waterJet, _book.pollenMist, _book.roar, _book.rainbowBreath })
            {
                var spec = b.Clone();
                spec.enemyEffects |= SkillEffect.Push;
                spec.pushForce = 30f;
                Assert.AreEqual(Vector3.zero, SkillRules.EnemyHit(spec, Vector3.forward).push, b.id);
            }
        }

        [Test]
        public void PreyHold_OnlyForStoppingEffects()
        {
            Assert.Greater(SkillRules.PreyHold(_book.rockOrb), 0f);
            Assert.Greater(SkillRules.PreyHold(_book.seedOrb), 0f);
            Assert.AreEqual(0f, SkillRules.PreyHold(_book.fireOrb));
            Assert.Greater(SkillRules.PreyHold(_book.pollenMist), _book.pollenMist.effectDuration);
        }

        [Test]
        public void AimTarget_PicksSmallestAngleInsideCone()
        {
            var list = new List<Vector3> { new Vector3(10, 0, 10), new Vector3(1, 0, 20), new Vector3(0, 0, -10), new Vector3(0, 0, 500) };
            Assert.AreEqual(1, SkillRules.PickAimTarget(Vector3.zero, Vector3.forward, list, 100f, 30f));
            Assert.AreEqual(-1, SkillRules.PickAimTarget(Vector3.zero, Vector3.back * -1f, new List<Vector3> { new Vector3(0, 0, -10) }, 100f, 30f));
        }

        [Test]
        public void BreathReach_ShootsOutFast_ThenStopsAtRange()
        {
            Assert.AreEqual(0f, SkillRules.BreathReach(45f, 0f, 160f), 1e-4f);
            Assert.AreEqual(16f, SkillRules.BreathReach(45f, 0.1f, 160f), 1e-3f);
            Assert.AreEqual(45f, SkillRules.BreathReach(45f, 1f, 160f), 1e-4f, "닿는 거리에서 멈춘다");
            Assert.Greater(SkillRules.BreathReach(45f, 0.1f, 160f, 40f), 16f, "앞으로 날고 있으면 더 빨리 뻗는다");
        }

        [Test]
        public void SkillArea_WithRange_OnlyReachesTheFront()
        {
            var spec = new SkillSpec { shape = SkillShape.Cone, range = 40f, width = 30f };
            var full = SkillArea.Of(spec, Vector3.zero, Vector3.forward);
            Assert.IsTrue(full.Contains(new Vector3(0, 0, 30f)));
            Assert.IsFalse(full.WithRange(10f).Contains(new Vector3(0, 0, 30f)), "앞머리가 아직 안 닿은 곳");
            Assert.IsTrue(full.WithRange(10f).Contains(new Vector3(0, 0, 8f)));
            Assert.AreEqual(40f, full.WithRange(999f).range, 1e-4f);
        }

        [Test]
        public void DragonFear_SlowsOnlyInsideThePulse_WhileItLasts()
        {
            float saved = DragonRecipe.Core.DragonFear.SpeedScale;
            try
            {
                DragonRecipe.Core.DragonFear.SpeedScale = 0.8f;
                DragonRecipe.Core.DragonFear.Begin(Vector3.zero, 60f, 10f);
                Assert.AreEqual(0.64f, DragonRecipe.Core.DragonFear.ScaleAt(new Vector3(30f, 5f, 0f), 5f), 1e-4f, "파동 안: 배운 세기를 두 번");
                Assert.AreEqual(1f, DragonRecipe.Core.DragonFear.ScaleAt(new Vector3(100f, 0f, 0f), 5f), 1e-4f, "파동 밖");
                Assert.AreEqual(1f, DragonRecipe.Core.DragonFear.ScaleAt(new Vector3(30f, 0f, 0f), 11f), 1e-4f, "시간이 지나면 풀린다");

                DragonRecipe.Core.DragonFear.SpeedScale = 1f;
                Assert.AreEqual(1f, DragonRecipe.Core.DragonFear.ScaleAt(Vector3.zero, 5f), 1e-4f, "안 배웠으면 효과 없음");
            }
            finally
            {
                DragonRecipe.Core.DragonFear.SpeedScale = saved;
                DragonRecipe.Core.DragonFear.Clear();
            }
        }

        [Test]
        public void OrbSpeed_AlwaysOutrunsTheDragon()
        {
            Assert.AreEqual(36f, SkillRules.OrbSpeed(36f, 0f), 1e-4f);
            // 소닉붐 속도(61 m/s)로 날며 쏴도 구체가 앞질러 나간다
            Assert.Greater(SkillRules.OrbSpeed(36f, 61f), 61f);
            Assert.AreEqual(97f, SkillRules.OrbSpeed(36f, 61f), 1e-4f);
        }

        [Test]
        public void LaunchVelocity_ReachesTargetUnderGravity()
        {
            var from = new Vector3(0, 20, 0);
            var target = new Vector3(0, 0, 30);
            float speed = 40f, g = 10f;
            var v = SkillRules.LaunchVelocity(from, target, speed, g);
            Assert.AreEqual(speed, v.magnitude, 1e-3f);
            // 앞으로 날아가 target 높이에 닿는 순간의 z를 확인
            Vector3 p = from;
            Vector3 vel = v;
            const float dt = 0.002f;
            for (int i = 0; i < 5000 && p.y > target.y; i++)
            {
                vel += Vector3.down * g * dt;
                p += vel * dt;
            }
            Assert.AreEqual(target.z, p.z, 0.5f);
        }

        [Test]
        public void WaterHitRadius_WidensMoreTowardTheEnd()
        {
            float w = 4.4f;
            Assert.AreEqual(SkillRules.WaterRadius(w, 0f), SkillRules.WaterHitRadius(w, 0f), 1e-4f);
            Assert.AreEqual(SkillRules.WaterRadius(w, 1f) * 1.35f, SkillRules.WaterHitRadius(w, 1f), 1e-3f);
            float midGain = SkillRules.WaterHitRadius(w, .5f) / SkillRules.WaterRadius(w, .5f);
            Assert.Greater(midGain, 1f);
            Assert.Less(midGain, 1.35f);
        }

        [Test]
        public void WaterFootprint_StretchesForwardOnShallowHits()
        {
            Vector3 contact = new Vector3(0f, 0f, 50f);
            // 정면으로 닿으면 그대로
            float head = SkillRules.WaterFootprint(contact, Vector3.forward, Vector3.back, 10f, out var c0);
            Assert.AreEqual(10f, head, 1e-4f);
            Assert.AreEqual(contact, c0);
            // 비스듬히(30도) 땅에 꽂히면 앞쪽으로 늘어나고 중심도 앞으로 간다
            Vector3 dir = new Vector3(0f, -Mathf.Sin(30f * Mathf.Deg2Rad), Mathf.Cos(30f * Mathf.Deg2Rad));
            float shallow = SkillRules.WaterFootprint(contact, dir, Vector3.up, 10f, out var c1);
            Assert.AreEqual(20f, shallow, 1e-3f);
            Assert.Greater(c1.z, contact.z);
            Assert.AreEqual(0f, c1.y, 1e-4f);
            // 입 쪽 경계는 원래 단면 경계와 같다
            Assert.AreEqual(contact.z - 10f, c1.z - shallow, 1e-3f);
        }
    }
}
