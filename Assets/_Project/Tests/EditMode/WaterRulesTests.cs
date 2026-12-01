using System.Collections.Generic;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class WaterRulesTests
    {
        static List<PondArea> Ponds() => new List<PondArea>
        {
            new PondArea { center = Vector3.zero, radiusX = 20f, radiusZ = 10f }
        };

        [Test]
        public void Pond_IsDeepestInTheMiddle_AndShallowAtTheEdge()
        {
            var ponds = Ponds();
            Assert.AreEqual(WaterRules.MaxDepth, WaterRules.DepthAt(ponds, Vector3.zero), 1e-4f);
            float mid = WaterRules.DepthAt(ponds, new Vector3(10, 0, 0));
            float edge = WaterRules.DepthAt(ponds, new Vector3(19.9f, 0, 0));
            Assert.Greater(mid, edge);
            Assert.Greater(edge, 0f);
            Assert.AreEqual(0f, WaterRules.DepthAt(ponds, new Vector3(25, 0, 0)));
            Assert.AreEqual(0f, WaterRules.DepthAt(ponds, new Vector3(0, 0, 11)), "타원의 짧은 쪽 밖");
            Assert.AreEqual(0f, WaterRules.DepthAt(null, Vector3.zero));
        }

        [Test]
        public void ShallowEdge_CountsAsGround()
        {
            var ponds = Ponds();
            Assert.IsTrue(WaterRules.CanDive(WaterRules.DepthAt(ponds, Vector3.zero)));
            Assert.IsFalse(WaterRules.CanDive(WaterRules.DepthAt(ponds, new Vector3(19.9f, 0, 0))));
        }

        [Test]
        public void Wet_OnlyWhenBodyDipsBelowSurfaceOverDeepWater()
        {
            Assert.IsTrue(WaterRules.IsWet(3f, 0.3f, 0.6f));
            Assert.IsFalse(WaterRules.IsWet(3f, 2f, 0.6f), "수면 위를 나는 중");
            Assert.IsFalse(WaterRules.IsWet(0f, -1f, 0.6f), "연못 밖");
        }

        [Test]
        public void Swimming_HeadsWhereTheNosePoints_AndGoesDeep()
        {
            var m = new FlightModel(new FlightParams());
            m.Reset(Vector3.zero, 0f, 30f);
            m.Submerged = true;
            m.SurfaceGap = 5f;
            m.Pitch = -50f;
            for (int i = 0; i < 100; i++) m.Step(0.02f, Vector2.zero);
            Assert.AreEqual(WaterRules.SwimSpeed, m.Speed, 0.5f, "물의 저항으로 헤엄 속도까지 느려짐");
            Assert.Less(m.Position.y, -8f, "기수를 숙이면 깊이 들어간다");
            Assert.AreEqual(-50f, m.Pitch, 1e-3f, "물속에서는 실속으로 기수가 떨어지지 않는다");
        }

        [Test]
        public void Swimming_FloatsUp_AndRestsJustBelowTheSurface()
        {
            var m = new FlightModel(new FlightParams());
            m.Reset(new Vector3(0, -5, 0), 0f, WaterRules.SwimSpeed);
            m.Submerged = true;
            m.SurfaceGap = 5f;
            for (int i = 0; i < 200; i++) m.Step(0.02f, Vector2.zero);
            Assert.AreEqual(WaterRules.Buoyancy, m.VerticalSpeed, 1e-3f, "가만히 있으면 떠오른다");

            m.SurfaceGap = WaterRules.FloatDepth;
            for (int i = 0; i < 100; i++) m.Step(0.02f, Vector2.zero);
            Assert.AreEqual(0f, m.VerticalSpeed, 1e-3f, "수면 바로 아래에서는 둥둥 뜬다");
        }

        [Test]
        public void Underwater_StaminaKeepsDraining_AndNeverRegens()
        {
            var m = new FlightModel(new FlightParams());
            m.Reset(new Vector3(0, -5, 0), 0f, WaterRules.SwimSpeed);
            m.Submerged = true;
            m.SurfaceGap = 5f;
            float before = m.Stamina;
            for (int i = 0; i < 100; i++) m.Step(0.02f, Vector2.zero);
            Assert.AreEqual(before - WaterRules.StaminaDrain * 2f, m.Stamina, 0.05f, "물속에서는 초당 일정하게 닳는다");
            for (int i = 0; i < 5000; i++) m.Step(0.02f, Vector2.zero);
            Assert.AreEqual(0f, m.Stamina, 1e-4f, "0 아래로는 안 내려간다");
        }

        [Test]
        public void Flap_UnderwaterKicksUp_ThenWaterSlowsIt()
        {
            var m = new FlightModel(new FlightParams());
            m.Reset(new Vector3(0, -5, 0), 0f, WaterRules.SwimSpeed);
            m.Submerged = true;
            m.SurfaceGap = 5f;
            m.TryFlap();
            float kick = m.VerticalSpeed;
            Assert.Greater(kick, WaterRules.Buoyancy);
            m.Step(0.1f, Vector2.zero);
            Assert.Less(m.VerticalSpeed, kick);
        }

        [Test]
        public void ExitWater_NoseUp_LeapsOut()
        {
            var p = new FlightParams();
            var m = new FlightModel(p);
            m.Reset(Vector3.zero, 0f, 4f);
            m.Pitch = 60f;
            m.ExitWater(WaterRules.ExitHop);
            Assert.Greater(m.VerticalSpeed, 5f);
            Assert.GreaterOrEqual(m.Speed, p.stallSpeed);

            var flat = new FlightModel(p);
            flat.Reset(Vector3.zero, 0f, 20f);
            flat.ExitWater(WaterRules.ExitHop);
            Assert.AreEqual(0f, flat.VerticalSpeed, 1e-4f, "수평으로 나오면 튀어 오르지 않는다");
        }

        [Test]
        public void Camera_StaysInsideThePond_BetweenFloorAndSurface()
        {
            var ponds = Ponds();
            var dragon = new Vector3(15f, -2f, 0f);
            var cam = WaterRules.KeepInWater(ponds, dragon, new Vector3(30f, 2f, 0f));
            Assert.Less(WaterRules.Distance2(ponds[0], cam), 1f, "연못 밖(땅속)으로 빠지지 않음");
            Assert.Less(cam.y, 0f, "수면 아래");
            Assert.Greater(cam.y, -WaterRules.DepthAt(ponds, cam), "바닥 위");

            var deep = WaterRules.KeepInWater(ponds, Vector3.down * 8f, new Vector3(0f, -40f, 0f));
            Assert.AreEqual(-WaterRules.MaxDepth + 0.8f, deep.y, 1e-3f);

            var outside = new Vector3(100f, 5f, 0f);
            Assert.AreEqual(outside, WaterRules.KeepInWater(ponds, new Vector3(100f, 0f, 0f), outside), "드래곤이 연못 밖이면 그대로");
        }

        [Test]
        public void Breath_RunsOutUnderwater_ThenHurts_AndRefillsAtTheSurface()
        {
            float breath = WaterRules.BreathSeconds;
            Assert.IsFalse(WaterRules.HeadUnder(true, WaterRules.FloatDepth), "수면에 떠 있으면 머리를 내밀고 숨을 쉰다");
            Assert.IsTrue(WaterRules.HeadUnder(true, 3f));
            Assert.IsFalse(WaterRules.HeadUnder(false, 3f));

            for (int i = 0; i < 50 * 5; i++) breath = WaterRules.StepBreath(breath, true, 0.02f);
            Assert.AreEqual(WaterRules.BreathSeconds - 5f, breath, 1e-3f);
            Assert.AreEqual(0f, WaterRules.DrownDamage(breath, 100f, 1f), "숨이 남아 있으면 다치지 않는다");

            for (int i = 0; i < 50 * 6; i++) breath = WaterRules.StepBreath(breath, true, 0.02f);
            Assert.AreEqual(0f, breath);
            Assert.AreEqual(100f * WaterRules.DrownDamageFraction, WaterRules.DrownDamage(breath, 100f, 1f), 1e-3f);

            for (int i = 0; i < 50 * 5; i++) breath = WaterRules.StepBreath(breath, false, 0.02f);
            Assert.AreEqual(WaterRules.BreathSeconds, breath, 1e-3f, "물 밖에서는 금방 다시 찬다");
        }

        [Test]
        public void OutOfStaminaInWater_SinksToTheBed()
        {
            Assert.IsTrue(WaterRules.Exhausted(true, 0f), "물에서 스태미나가 다하면 가라앉는다");
            Assert.IsFalse(WaterRules.Exhausted(true, 3f));
            Assert.IsFalse(WaterRules.Exhausted(false, 0f), "물 밖에서는 아니다");
            float y = -1f;
            for (int i = 0; i < 50; i++) y = WaterRules.SinkY(y, 14f, 0.02f);
            Assert.AreEqual(-1f - WaterRules.SinkSpeed, y, 0.01f, "1초에 SinkSpeed만큼 내려간다");
            for (int i = 0; i < 1000; i++) y = WaterRules.SinkY(y, 14f, 0.02f);
            Assert.AreEqual(-13.5f, y, 1e-3f, "강바닥 조금 위에서 멈춘다");
            Assert.AreEqual(-2.5f, WaterRules.SinkY(-2.5f, 3f, 0.02f), 1e-3f, "얕은 물길에서는 바닥까지만");
        }

        [Test]
        public void EnterWater_BreaksTheDive()
        {
            var m = new FlightModel(new FlightParams());
            m.Speed = 30f;
            m.VerticalSpeed = -10f;
            m.EnterWater(WaterRules.EntrySpeedKeep);
            Assert.AreEqual(30f * WaterRules.EntrySpeedKeep, m.Speed, 1e-3f);
            Assert.AreEqual(-5f, m.VerticalSpeed, 1e-3f);
        }
    }
}
