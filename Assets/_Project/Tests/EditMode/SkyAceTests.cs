using System.Collections.Generic;
using DragonRecipe.Tribes;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>R-403 비행 기병 공중전 기동</summary>
    public class SkyAceTests
    {
        static readonly AceParams A = AceParams.Default;

        class Sim
        {
            public AcePilot pilot;
            public Vector3 pos, fwd;
            public float speed;
            public Vector3 target, targetVel;
            public float time;
            public readonly List<AceMove> moves = new List<AceMove>();
            public int shots;

            public AceCommand Step(float dt, bool targetFlies = true)
            {
                var c = new AceContext { pos = pos, fwd = fwd, speed = speed, target = target, targetVel = targetVel, time = time, groundY = 0f };
                var cmd = SkyAce.Plan(ref pilot, c, A);
                SkyAce.Fly(ref pos, ref fwd, ref speed, cmd, dt, A);
                if (targetFlies) target += targetVel * dt;
                time += dt;
                if (moves.Count == 0 || moves[moves.Count - 1] != pilot.move) moves.Add(pilot.move);
                if (cmd.fire) shots++;
                return cmd;
            }
        }

        static Sim Make(Vector3 pos, Vector3 fwd, Vector3 target, Vector3 targetVel, int role = 0, int side = 1, bool boomer = false)
        {
            var s = new Sim { pos = pos, fwd = fwd.normalized, speed = A.cruiseSpeed, target = target, targetVel = targetVel };
            s.pilot = new AcePilot(role, side, boomer) { move = AceMove.Intercept, until = 0f };
            return s;
        }

        [Test]
        public void TurnRate_PeaksAtCornerSpeed()
        {
            float corner = SkyAce.TurnRate(A.cornerSpeed, A);
            Assert.AreEqual(A.maxTurnRate, corner, 1e-3f);
            Assert.Less(SkyAce.TurnRate(A.cornerSpeed * 0.5f, A), corner, "느리면 양력이 모자라 덜 돈다");
            Assert.Less(SkyAce.TurnRate(A.cornerSpeed * 1.6f, A), corner, "빠르면 몸이 버티는 힘에 막혀 덜 돈다");
        }

        [Test]
        public void Fly_NeverTurnsFasterThanItCan_AndTradesHeightForSpeed()
        {
            Vector3 pos = new Vector3(0, 50, 0), fwd = Vector3.forward;
            float speed = A.cornerSpeed;
            var cmd = new AceCommand { desired = Vector3.back, speed = A.cruiseSpeed, turnScale = 1f };
            const float dt = 0.02f;
            var before = fwd;
            SkyAce.Fly(ref pos, ref fwd, ref speed, cmd, dt, A);
            Assert.LessOrEqual(Vector3.Angle(before, fwd), SkyAce.TurnRate(A.cornerSpeed, A) * dt + 0.01f, "선회 한도");
            Assert.Less(speed, A.cornerSpeed, "급선회는 속도를 잃는다");

            // 내리꽂으면 빨라지고 솟으면 느려진다 (같은 날갯짓)
            Vector3 p1 = new Vector3(0, 100, 0), f1 = new Vector3(0, -1, 1).normalized; float s1 = 25f;
            Vector3 p2 = new Vector3(0, 100, 0), f2 = new Vector3(0, 1, 1).normalized; float s2 = 25f;
            var dive = new AceCommand { desired = f1, speed = 25f, turnScale = 1f };
            var climb = new AceCommand { desired = f2, speed = 25f, turnScale = 1f };
            for (int i = 0; i < 60; i++)
            {
                SkyAce.Fly(ref p1, ref f1, ref s1, dive, dt, A);
                SkyAce.Fly(ref p2, ref f2, ref s2, climb, dt, A);
            }
            Assert.Greater(s1, 25f, "내리꽂으면 빨라진다");
            Assert.Less(s2, 25f, "솟으면 느려진다");
        }

        [Test]
        public void HeadOnPass_OvershootsExtendsThenComesBack()
        {
            // 정면으로 마주 날아오는 드래곤
            var s = Make(new Vector3(0, 40, -200), Vector3.forward, new Vector3(0, 40, 200), new Vector3(0, 0, -20));
            float closest = float.MaxValue, farAfter = 0f;
            bool passed = false;
            bool reengaged = false;
            for (int i = 0; i < 1500; i++)
            {
                s.Step(0.02f);
                float d = (s.target - s.pos).magnitude;
                if (!passed)
                {
                    closest = Mathf.Min(closest, d);
                    if (s.pilot.move == AceMove.Overshoot) passed = true;
                }
                else
                {
                    farAfter = Mathf.Max(farAfter, d);
                    if (s.moves.Contains(AceMove.Reversal) && SkyAce.AntennaAngle(s.pos, s.fwd, s.target) < 30f) { reengaged = true; break; }
                }
            }
            Assert.Contains(AceMove.Intercept, s.moves);
            Assert.Greater(s.shots, 0, "정면으로 스치며 쏜다");
            Assert.IsTrue(passed, "가까이 스쳐 지나간다");
            Assert.Less(closest, A.mergeRange * 1.6f);
            int over = s.moves.IndexOf(AceMove.Overshoot), ext = s.moves.IndexOf(AceMove.Extend), rev = s.moves.IndexOf(AceMove.Reversal);
            Assert.IsTrue(over >= 0 && ext > over && rev > ext, "지나침 → 벌리기 → 재진입 순서: " + string.Join(",", s.moves));
            Assert.Greater(farAfter, 45f, "바로 돌지 않고 거리를 벌린 뒤 돈다");
            Assert.IsTrue(reengaged, "다시 드래곤을 겨눈다");
        }

        [Test]
        public void Boomer_ClimbsAboveThenDivesAndZooms()
        {
            // 같은 높이에서 옆으로 지나가는 드래곤: 붐앤줌 기병은 먼저 솟는다
            var s = Make(new Vector3(-150, 30, 0), Vector3.right, new Vector3(0, 30, 0), new Vector3(0, 0, 15), boomer: true);
            float maxAbove = float.MinValue;
            for (int i = 0; i < 2000; i++)
            {
                s.Step(0.02f);
                maxAbove = Mathf.Max(maxAbove, s.pos.y - s.target.y);
                if (s.moves.Contains(AceMove.Zoom)) break;
            }
            int climb = s.moves.IndexOf(AceMove.BoomClimb), dive = s.moves.IndexOf(AceMove.BoomDive), zoom = s.moves.IndexOf(AceMove.Zoom);
            Assert.IsTrue(climb >= 0 && dive > climb, "솟은 다음 내리꽂는다: " + string.Join(",", s.moves));
            Assert.GreaterOrEqual(maxAbove, A.boomHeight * 0.6f, "드래곤보다 높이 올라간다");
            Assert.Greater(zoom, dive, "내리꽂은 뒤 다시 솟는다");
        }

        [Test]
        public void Wingmen_BracketFromOppositeSides()
        {
            Vector3 target = new Vector3(0, 40, 0), vel = new Vector3(0, 0, 20);
            var left = Make(new Vector3(0, 40, -260), Vector3.forward, target, vel, role: 1, side: -1);
            var right = Make(new Vector3(0, 40, -260), Vector3.forward, target, vel, role: 1, side: 1);
            for (int i = 0; i < 100; i++)
            {
                left.Step(0.02f);
                right.Step(0.02f);
            }
            Assert.AreEqual(AceMove.Bracket, left.pilot.move);
            Assert.AreEqual(AceMove.Bracket, right.pilot.move);
            Assert.Less(left.pos.x, -1f, "왼쪽 윙맨은 왼쪽으로 벌어진다");
            Assert.Greater(right.pos.x, 1f, "오른쪽 윙맨은 오른쪽으로 벌어진다");
        }

        [Test]
        public void BehindTarget_LagsThenGuns_WithoutOvershooting()
        {
            // 드래곤 뒤 90m에서 시작: 꼬리를 잡는다
            var s = Make(new Vector3(30, 40, -90), Vector3.forward, new Vector3(0, 40, 0), new Vector3(0, 0, 18));
            float minRange = float.MaxValue;
            int gunFrames = 0;
            for (int i = 0; i < 600; i++)
            {
                s.Step(0.02f);
                minRange = Mathf.Min(minRange, (s.target - s.pos).magnitude);
                if (s.pilot.move == AceMove.Gun) gunFrames++;
            }
            Assert.Contains(AceMove.LagPursuit, s.moves);
            Assert.Greater(gunFrames, 0, "가까워지면 사격 자세");
            Assert.Greater(s.shots, 0);
            Assert.Greater(minRange, 6f, "꼬리에 부딪치지 않게 속도를 맞춘다");
        }

        [Test]
        public void TailThreat_BreaksThenJinks()
        {
            // 드래곤이 바로 뒤에서 나를 겨누고 쫓아온다
            var s = Make(new Vector3(0, 60, 0), Vector3.forward, new Vector3(-3, 60, -25), new Vector3(0, 0, 30));
            s.pilot.move = AceMove.Gun;
            s.pilot.until = 10f;
            var c = new AceContext { pos = s.pos, fwd = s.fwd, speed = s.speed, target = s.target, targetVel = s.targetVel, time = 0f, groundY = 0f };
            Assert.IsTrue(SkyAce.Threatened(c));
            var cmd = SkyAce.Plan(ref s.pilot, c, A);
            Assert.AreEqual(AceMove.Break, s.pilot.move, "꼬리를 물리면 급선회");
            Assert.Greater(cmd.turnScale, 1.2f);
            Assert.Greater(cmd.desired.x, 0.5f, "상대(왼쪽 뒤) 반대쪽으로 돈다");
            for (int i = 0; i < 150; i++) s.Step(0.02f);
            Assert.Contains(AceMove.Jink, s.moves, "급선회 뒤 좌우로 비튼다");
        }

        [Test]
        public void StaysAboveTheGround()
        {
            // 땅 쪽으로 내리꽂으려 해도 바닥 위로 버틴다
            var s = Make(new Vector3(0, 20, -120), Vector3.forward, new Vector3(0, 2, 0), new Vector3(0, 0, 10));
            float lowest = float.MaxValue;
            for (int i = 0; i < 600; i++)
            {
                s.Step(0.02f);
                lowest = Mathf.Min(lowest, s.pos.y);
            }
            Assert.Greater(lowest, 3f);
        }

        [Test]
        public void Return_HeadsHome()
        {
            var p = new AcePilot(0, 1, false) { move = AceMove.Gun, until = 99f };
            var c = new AceContext { pos = new Vector3(100, 40, 0), fwd = Vector3.right, speed = 24f, target = new Vector3(150, 40, 0), time = 1f, returning = true, home = Vector3.zero };
            var cmd = SkyAce.Plan(ref p, c, A);
            Assert.AreEqual(AceMove.Return, p.move);
            Assert.Less(cmd.desired.x, 0f, "마을 쪽으로");
            Assert.IsFalse(cmd.fire);
        }
    }
}
