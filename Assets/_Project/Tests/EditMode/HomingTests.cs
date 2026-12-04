using DragonRecipe.Care;
using DragonRecipe.Skills;
using DragonRecipe.Upgrades;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>추적 볼트·네임드 탄 (R-349, R-350): 휘는 힘에 한계가 있어 크게 트는 대상은 빗나간다. 네임드 강함 단계</summary>
    public class HomingTests
    {
        /// <summary>추적탄을 쏴서 대상(움직임 move)에 맞는지 본다. 맞으면 true</summary>
        static bool Fly(float speed, float turn, System.Func<float, Vector3> target, float seconds = 4f)
        {
            var pos = Vector3.zero;
            var vel = Vector3.forward * speed;
            bool tracking = true;
            const float dt = 1f / 60f;
            for (float t = 0f; t < seconds; t += dt)
            {
                var goal = target(t);
                if (tracking && SkillRules.HomingLost(vel, pos, goal, SkillRules.HomingLostAngle)) tracking = false;
                if (tracking) vel = SkillRules.HomingSteer(vel, pos, goal, turn, dt);
                var next = pos + vel * dt;
                if (SkillRules.SegmentDistance(pos, next, goal) < 1.5f) return true;
                pos = next;
            }
            return false;
        }

        [Test]
        public void Steer_KeepsSpeed_AndTurnsAtMostTurnRate()
        {
            var vel = Vector3.forward * 50f;
            var after = SkillRules.HomingSteer(vel, Vector3.zero, new Vector3(100f, 0f, 0f), 60f, 0.5f);
            Assert.AreEqual(50f, after.magnitude, 1e-3f);
            Assert.AreEqual(30f, Vector3.Angle(vel, after), 0.1f);
        }

        [Test]
        public void SlowSteadyTarget_IsHit()
        {
            // 옆으로 천천히 걷는 대상: 처음 겨눈 곳에서 벗어나도 따라가 맞힌다
            Assert.IsTrue(Fly(50f, 70f, t => new Vector3(4f * t, 0f, 60f)));
            Assert.IsFalse(Fly(50f, 0f, t => new Vector3(8f * t, 0f, 60f)), "추적이 없으면 빗나간다");
        }

        [Test]
        public void SharpTurningFastTarget_IsMissed()
        {
            // 빠르게 다가오다 옆으로 확 트는 대상: 휘는 힘이 모자라 지나친다
            System.Func<float, Vector3> juke = t => t < 0.6f ? new Vector3(0f, 0f, 70f - 30f * t) : new Vector3(40f * (t - 0.6f), 0f, 52f);
            Assert.IsFalse(Fly(55f, 45f, juke));
            Assert.IsTrue(Fly(55f, 400f, juke), "휘는 힘이 아주 크면 따라잡는다");
        }

        [Test]
        public void Lost_WhenTargetFallsBehind()
        {
            Assert.IsFalse(SkillRules.HomingLost(Vector3.forward, Vector3.zero, new Vector3(1f, 0f, 5f), 70f));
            Assert.IsTrue(SkillRules.HomingLost(Vector3.forward, Vector3.zero, new Vector3(0f, 0f, -5f), 70f));
        }

        [Test]
        public void HomingUpgrade_TakesLargestTurn()
        {
            var node = UpgradeCatalog.Find("s_homing");
            Assert.IsNotNull(node);
            var s = new DragonState();
            s.upgrades.owned.Add("s_homing");
            Assert.AreEqual(45f, UpgradeLogic.BonusOf(s, new DragonRecipe.Tribes.TribeSettings()).homingTurn, 1e-3f);
            s.upgrades.owned.Add("s_homing");
            s.upgrades.owned.Add("s_homing");
            Assert.AreEqual(100f, UpgradeLogic.BonusOf(s, new DragonRecipe.Tribes.TribeSettings()).homingTurn, 1e-3f, "세 단계 다 배우면 가장 큰 값");
        }

        [Test]
        public void NamedStages_GetStrongerFurtherOut()
        {
            var weak = NamedLogic.Combat(1);
            var strong = NamedLogic.Combat(5);
            Assert.Greater(strong.boost, weak.boost);
            Assert.Greater(strong.shotDamage, weak.shotDamage);
            Assert.Greater(strong.shotTurn, weak.shotTurn);
            Assert.Greater(strong.volley, weak.volley);
            Assert.Less(strong.shotInterval, weak.shotInterval);
            // 드래곤(최고 40 m/s)과 맞먹게 빠르다
            Assert.GreaterOrEqual(weak.boost, 30f);
            int flyers = 0, ground = 0;
            foreach (var sp in NamedLogic.All)
            {
                Assert.That(sp.stage, Is.InRange(1, 5), sp.id);
                if (sp.flyer) flyers++;
                else ground++;
            }
            Assert.Greater(flyers, 0);
            Assert.Greater(ground, 0, "땅에서 싸우는 네임드도 있다");
            Assert.Less(NamedLogic.ForNest("home").stage, NamedLogic.ForNest("moon_highland").stage);
        }

        [Test]
        public void GroundNamed_KitesAround_NeverRunsUnderDragon()
        {
            // 치고 빠지기 (R-359): 드래곤이 허공에 멈춰 있어도 그 밑으로 파고들지 않고 거리를 두고 돈다
            var sp = NamedLogic.ForNest("ember_peak");
            Assert.IsFalse(sp.flyer);
            float keep = NamedLogic.KiteRange(sp);
            Assert.Greater(keep, 30f, "뛰어올라 무는 거리(22m)보다 멀다");
            var foe = Vector3.zero;
            foreach (var start in new[] { new Vector3(3f, 0f, 2f), new Vector3(90f, 0f, -20f), new Vector3(0f, 0f, 30f) })
            {
                var pos = start;
                float closest = float.MaxValue, swept = 0f;
                var lastDir = new Vector3(pos.x, 0f, pos.z).normalized;
                const float dt = 1f / 30f;
                for (float t = 0f; t < 20f; t += dt)
                {
                    pos += NamedLogic.KiteDirection(pos, foe, keep, 1) * 30f * dt;
                    if (t > 4f) closest = Mathf.Min(closest, new Vector3(pos.x, 0f, pos.z).magnitude);
                    var d = new Vector3(pos.x, 0f, pos.z).normalized;
                    swept += Vector3.Angle(lastDir, d);
                    lastDir = d;
                }
                Assert.Greater(closest, keep * 0.75f, start + " 에서 시작해도 밑으로 오지 않는다");
                Assert.Greater(swept, 180f, start + " 제자리에 서지 않고 둘레를 돈다");
            }
            // 바짝 붙어 있으면 거의 똑바로 달아난다
            var flee = NamedLogic.KiteDirection(new Vector3(5f, 0f, 0f), foe, keep, 1);
            Assert.Greater(flee.x, 0.8f);
        }

        [Test]
        public void NestLevelDesign_MatchesDragonSpeedThere()
        {
            // 둥지별 레벨 디자인 (R-353): 그 둥지에 오는 드래곤 최고 속도에 맞춰 빠르다
            foreach (var sp in NamedLogic.All)
            {
                var c = NamedLogic.CombatOf(sp);
                if (sp.flyer)
                {
                    Assert.That(c.boost / sp.foeSpeed, Is.InRange(0.85f, 1.0f), sp.id + " 돌진은 드래곤 최고 속도에 가깝다");
                    Assert.Greater(c.boost, c.cruise, sp.id);
                    Assert.Greater(c.shotSpeed, c.boost + 20f, sp.id + " 탄이 자기보다 빠르다");
                }
                else
                {
                    Assert.That(c.run / sp.foeSpeed, Is.InRange(0.5f, 0.65f), sp.id + " 땅에서 달리는 속도");
                    Assert.Greater(c.shotSpeed, sp.foeSpeed * 0.7f, sp.id + " 탄이 달아나는 드래곤을 따라잡는다");
                }
                Assert.GreaterOrEqual(NamedLogic.LeashFor(sp), NamedLogic.LeashRange, sp.id);
            }
            // 바깥 둥지일수록 빠르다
            var path = new[] { "mist_forest", "mirror_lake", "moon_highland" };
            for (int i = 1; i < path.Length; i++)
                Assert.Greater(NamedLogic.CombatOf(NamedLogic.ForNest(path[i])).boost, NamedLogic.CombatOf(NamedLogic.ForNest(path[i - 1])).boost);
            Assert.Greater(NamedLogic.CombatOf(NamedLogic.ForNest("ember_peak")).run, NamedLogic.CombatOf(NamedLogic.ForNest("home")).run);
            Assert.Greater(NamedLogic.RoamRadius(NamedLogic.ForNest("moon_highland")), NamedLogic.RoamRadius(NamedLogic.ForNest("mist_forest")), "빠른 녀석은 넓게 돈다");
        }
    }
}
