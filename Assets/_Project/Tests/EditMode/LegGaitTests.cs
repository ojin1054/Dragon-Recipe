using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>발 애니메이션 계산: 속보 박자, 땅 딛기, 날 때 접기, 헤엄</summary>
    public class LegGaitTests
    {
        [Test]
        public void Run_IsATrot_DiagonalPairsMoveTogether()
        {
            for (float phase = 0f; phase < 6.28f; phase += 0.4f)
            {
                LegGait.Run(phase, true, true, 1f, 1f, out float fl, out _);
                LegGait.Run(phase, true, false, 1f, 1f, out float fr, out _);
                LegGait.Run(phase, false, false, 1f, 1f, out float hr, out _);
                LegGait.Run(phase, false, true, 1f, 1f, out float hl, out _);
                if (Mathf.Abs(fl) > 1f) Assert.Greater(fl * hr, 0f, "앞왼·뒤오른이 함께");
                if (Mathf.Abs(fr) > 1f) Assert.Greater(fr * hl, 0f, "앞오른·뒤왼이 함께");
                if (Mathf.Abs(fl) > 1f) Assert.Less(fl * fr, 0f, "앞발 둘은 번갈아");
                if (Mathf.Abs(hl) > 1f) Assert.Less(hl * hr, 0f, "뒷발 둘은 번갈아");
            }
        }

        [Test]
        public void Run_LiftsTheFootOnlyWhileSwingingForward_AndFasterMeansBiggerStrides()
        {
            // 발이 앞으로 나갈 때(phase 0 근처, 각도가 커지는 중) 들리고, 뒤로 밀 때(phase π 근처) 땅을 딛는다
            LegGait.Run(0f, true, true, 1f, 1f, out _, out float up);
            LegGait.Run(Mathf.PI, true, true, 1f, 1f, out _, out float down);
            Assert.Greater(up, 0.2f);
            Assert.AreEqual(0f, down, 1e-4f);

            LegGait.Run(Mathf.PI / 2f, true, true, 0f, 1f, out float slow, out _);
            LegGait.Run(Mathf.PI / 2f, true, true, 1f, 1f, out float fast, out _);
            Assert.Greater(fast, slow * 2f, "빨리 달릴수록 보폭이 크다");
        }

        [Test]
        public void PlantedFoot_StaysOnTheGround_WhenTheLegSwingsAndTheBodyMoves()
        {
            var footFromPivot = new Vector3(0f, -0.9f, 0f);
            var rest = Quaternion.identity;
            foreach (float swing in new[] { -30f, 0f, 25f })
            foreach (float body in new[] { -0.35f, 0f, 0.15f })
            {
                var rot = Quaternion.Euler(-swing, 0f, 0f);
                float raise = LegGait.Raise(rest, rot, footFromPivot);
                if (swing != 0f) Assert.Greater(raise, 0f, "다리를 돌리면 발끝이 올라간다");
                float lift = LegGait.PlantedLift(0f, body, raise);
                // 발끝 높이 = 몸 + 다리 자리 이동 + 돌려서 올라간 양 = 땅(0)
                Assert.AreEqual(0f, body + lift + raise, 1e-5f);
            }
            // 발이 넓으면 벌렸을 때 바깥 모서리가 가장 낮아진다: 그 모서리를 기준으로 땅에 맞춘다
            var box = new[] { new Vector3(-0.25f, -0.9f, 0f), new Vector3(0.25f, -0.9f, 0f), new Vector3(-0.25f, 0f, 0f), new Vector3(0.25f, 0f, 0f) };
            var splay = Quaternion.Euler(0f, 0f, -20f);
            float edge = LegGait.Raise(rest, splay, box);
            Assert.Less(edge, LegGait.Raise(rest, splay, footFromPivot), "모서리가 가운데보다 더 내려간다");
            float lowest = float.MaxValue;
            foreach (var c in box) lowest = Mathf.Min(lowest, (splay * c).y);
            Assert.AreEqual(-0.9f, lowest - edge, 1e-5f, "보정하면 가장 낮은 모서리가 원래 땅 높이");

            // 웅크려서 몸이 내려가면 다리를 그만큼 올려 발이 땅에 묻히지 않는다
            Assert.AreEqual(0.35f, LegGait.PlantedLift(0f, -0.35f, 0f), 1e-5f);
        }

        [Test]
        public void Glide_FollowsMotion()
        {
            static float Swing(bool front, float speed, float pitch, float bank = 0f, bool left = true)
            {
                LegGait.GlidePose(front, left, 0f, speed, pitch, bank, 0f, out float s, out _, out _);
                return s;
            }
            static float Splay(bool left, float bank)
            {
                LegGait.GlidePose(false, left, 0f, 20f, 0f, bank, 0f, out _, out float s, out _);
                return s;
            }
            Assert.Less(Swing(true, 14f, 0f), -40f, "활공 중 앞발을 접는다");
            Assert.Less(Swing(false, 14f, 0f), -40f, "활공 중 뒷발을 뒤로 둔다");
            Assert.Less(Swing(false, 30f, 0f), Swing(false, 10f, 0f) - 20f, "빠를수록 뒤로 바짝");
            Assert.Less(Swing(false, 20f, -40f), Swing(false, 20f, 0f) - 10f, "내리꽂으면 더 바짝");
            Assert.Greater(Swing(false, 20f, 30f), Swing(false, 20f, 0f), "오를 때는 조금 풀린다");
            Assert.Greater(Splay(true, 40f), Splay(false, 40f) + 15f, "선회하면 한쪽 뒷발이 벌어진다");
            Assert.AreEqual(Splay(true, 40f), Splay(false, -40f), 1e-4f, "반대로 돌면 반대쪽 발");
        }

        [Test]
        public void Flying_TucksFeetBack_LandingReachesForward_Swimming_Paddles()
        {
            Assert.Less(LegGait.Tuck(true, 0f), -40f, "앞발을 접는다");
            Assert.Less(LegGait.Tuck(false, 0f), LegGait.Tuck(true, 0f), "뒷발은 더 뒤로 뻗는다");
            Assert.Less(LegGait.Tuck(false, 1f), LegGait.Tuck(false, 0f), "빠르게 날면 더 바짝");
            Assert.Greater(LegGait.Reach(true), 10f, "내려앉기 전 앞발을 내민다");
            Assert.Less(LegGait.Push(false), LegGait.Push(true), "박찰 때 뒷발이 크게 민다");

            float a = LegGait.Paddle(0.8f, true, true, 0f);
            float b = LegGait.Paddle(0.8f, true, false, 0f);
            Assert.Less(a * b, 0f, "앞발 둘을 번갈아 젓는다");
            Assert.Greater(Mathf.Abs(LegGait.Paddle(1.57f, true, true, 1f)), Mathf.Abs(LegGait.Paddle(1.57f, true, true, 0f)), "세게 찰 때 크게");
        }
    }
}
