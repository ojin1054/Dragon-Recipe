using DragonRecipe.Food;
using DragonRecipe.Hostile;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>
    /// 그리핀이 덤벼들 때: 느리면(소닉붐 속도 아래) 급선회해도 끝까지 따라 돌아 물고,
    /// 빠르면 거의 못 돌아서 헛물고 지나친다. 동물 장애물 원 판정.
    /// </summary>
    public class GriffinChaseTests
    {
        const float Dt = 0.02f;
        const float DragonSpeed = 18f;
        const float HitRadius = 1.5f;

        /// <summary>
        /// 그리핀이 드래곤(18 m/s) 뒤 12 m에서 덤벼든다. 드래곤은 처음부터 초당 turnRate도로 꺾는다
        /// (드래곤 최대 선회는 70°/s). 2초 안에 물었으면 true. 헛물었는지는 recovered로
        /// </summary>
        static bool Run(float turnRate, out bool recovered, out float closest, HostileParams p = null, float dragonSpeed = DragonSpeed)
        {
            p ??= new HostileParams();
            var chase = new HostileRules.GriffinChase();
            Vector3 dragon = new Vector3(0, 20, 12);
            Vector3 heading = Vector3.forward;
            Vector3 griffin = new Vector3(0, 20, 0);
            Vector3 forward = Vector3.forward;
            recovered = false;
            closest = float.MaxValue;
            for (float t = 0f; t < 2f; t += Dt)
            {
                heading = Quaternion.Euler(0f, turnRate * Dt, 0f) * heading;
                Vector3 vel = heading * dragonSpeed;
                var move = HostileRules.PlanChase(ref chase, griffin, forward, dragon, vel, t, p, out var desired, out var speed, out var turn);
                if (move == HostileRules.GriffinMove.Recover) recovered = true;
                float d = Vector3.Distance(griffin, dragon);
                closest = Mathf.Min(closest, d);
                if (move != HostileRules.GriffinMove.Recover && d <= p.biteRange + HitRadius) return true;
                forward = HostileRules.Steer(forward, desired, turn * Dt);
                griffin += forward * speed * Dt;
                dragon += vel * Dt;
            }
            return false;
        }

        [Test]
        public void FlyingStraight_TheLungeBites()
        {
            Assert.IsTrue(Run(0f, out bool recovered, out _), "곧게 날면 물려야 한다");
            Assert.IsFalse(recovered);
            Assert.IsTrue(Run(20f, out _, out _), "살짝 꺾어서는 못 피한다");
        }

        [Test]
        public void SlowDragon_SharpTurn_StillGetsBitten()
        {
            Assert.IsTrue(Run(60f, out _, out float closest), $"느리면 급선회해도 물려야 한다 (가장 가까이 {closest:0.0} m)");
        }

        [Test]
        public void FastDragon_SharpTurn_MakesItMissAndOvershoot()
        {
            // 드래곤만큼 빠른 그리핀 (지금 그리핀은 느려서 빠른 드래곤을 아예 못 따라온다)
            var p = new HostileParams { monsterChaseSpeed = 50f, monsterLungeSpeed = 80f };
            Assert.IsFalse(Run(60f, out bool recovered, out _, p, p.monsterDodgeSpeed + 4f), "소닉붐 속도로 급선회하면 못 물어야 한다");
            Assert.IsTrue(recovered, "헛물고 지나쳐 크게 돌아야 한다");
            Assert.IsTrue(Run(60f, out _, out _, p, p.monsterDodgeSpeed - 3f), "소닉붐 속도 아래면 급선회해도 따라 돌아 물어야 한다");
        }

        static DragonRecipe.Flight.FlightParams Stage(string name)
            => UnityEditor.AssetDatabase.LoadAssetAtPath<DragonRecipe.Flight.DragonStageData>($"Assets/_Project/Data/Stage_{name}.asset").flight;

        static float DiveTop(DragonRecipe.Flight.FlightParams f) => f.maxSpeed + f.diveMaxSpeedBonus;

        [Test]
        public void StageSpeeds_MatchTheDodgeSpeed()
        {
            float dodge = new HostileParams().monsterDodgeSpeed;
            var hatch = Stage("Hatchling");
            var drake = Stage("Juvenile");
            var dragon = Stage("Adult");
            // 해츨링: 속도 버프를 다 모아도(약 x1.45) 내리꽂아서 못 닿는다
            Assert.Less(hatch.maxSpeed * 1.45f + hatch.diveMaxSpeedBonus, dodge, "해츨링이 그리핀을 따돌릴 수 있음");
            // 드레이크: 수평으로는 못 닿고, 거의 끝까지 내리꽂아야 닿는다
            Assert.Less(drake.maxSpeed, dodge);
            Assert.GreaterOrEqual(DiveTop(drake), dodge, "드레이크가 내리꽂아도 소닉붐에 못 닿음");
            Assert.Greater((dodge - drake.maxSpeed) / drake.diveMaxSpeedBonus, 0.7f, "드레이크에게 너무 쉬움");
            // 드래곤: 수평으로 날기만 해도 닿는다 (숙이면 더 빨라진다)
            Assert.Greater(dragon.maxSpeed, dodge, "드래곤은 그냥 날기만 해도 소닉붐에 닿아야 함");
            Assert.Greater(DiveTop(dragon), dragon.maxSpeed);
        }

        [Test]
        public void LungeMissed_WhenTheDragonIsBehind()
        {
            Assert.IsTrue(HostileRules.LungeMissed(Vector3.forward, new Vector3(1, 0, -0.5f)));
            Assert.IsFalse(HostileRules.LungeMissed(Vector3.forward, new Vector3(1, 0, 0.5f)));
        }

        [Test]
        public void ObstacleCircle_BlocksTheWay_ButLetsYouWalkOutFromInside()
        {
            var c = new Vector2(0, 5);
            Assert.IsTrue(PreyObstacles.HitCircle(c, 1f, Vector2.zero, Vector2.up, 0.3f, 4f, out var n));
            Assert.AreEqual(-1f, n.y, 1e-3f, "막은 면은 이쪽을 향한다");
            Assert.IsFalse(PreyObstacles.HitCircle(c, 1f, Vector2.zero, Vector2.up, 0.3f, 2f, out _), "아직 멀다");
            Assert.IsFalse(PreyObstacles.HitCircle(c, 1f, Vector2.zero, Vector2.right, 0.3f, 4f, out _), "옆으로 비켜 감");
            Assert.IsFalse(PreyObstacles.HitCircle(c, 1f, new Vector2(0, 5.2f), Vector2.up, 0.3f, 4f, out _), "안에서는 빠져나갈 수 있다");
        }

        [Test]
        public void Slide_RunsAlongTheWall_AndStopsWhenHeadOn()
        {
            var s = PreyObstacles.Slide(new Vector3(1, 0, 1).normalized, Vector3.back);
            Assert.AreEqual(1f, s.x, 1e-3f);
            Assert.AreEqual(0f, s.z, 1e-3f);
            Assert.AreEqual(Vector3.zero, PreyObstacles.Slide(Vector3.forward, Vector3.back));
        }
    }
}
