using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>날 때 몸 자세: 고개는 가는 쪽·도는 쪽을 보고, 꼬리는 선회 중심 쪽으로 휜다</summary>
    public class PostureMathTests
    {
        static readonly Vector3 Ahead = new Vector3(0f, 0f, 15f);

        [Test]
        public void Head_LooksIntoTheTurn_AndWhereItIsGoing()
        {
            Assert.AreEqual(Vector2.zero, PostureMath.Look(Ahead, Vector3.zero, Vector3.zero, 0.3f), "곧게 날면 정면");
            // 오른쪽으로 돌면(+y) 오른쪽을 미리 본다, 치고 오르면(-x) 위를 본다
            var right = PostureMath.Look(Ahead, new Vector3(0f, 60f, 0f), Vector3.zero, 0.3f);
            Assert.Greater(right.y, 10f);
            var up = PostureMath.Look(Ahead, new Vector3(-50f, 0f, 0f), Vector3.zero, 0.3f);
            Assert.Less(up.x, -10f);
            // 몸보다 아래로 떨어지며 날면 아래를 본다
            Assert.Greater(PostureMath.Look(new Vector3(0f, -8f, 15f), Vector3.zero, Vector3.zero, 0.3f).x, 15f);
            // 아무리 급하게 돌아도 목이 꺾이지 않는다
            var hard = PostureMath.Look(Ahead, new Vector3(-900f, 900f, 0f), Vector3.zero, 0.3f);
            Assert.AreEqual(PostureMath.LookYawLimit, hard.y, 1e-4f);
            Assert.AreEqual(-PostureMath.LookPitchLimit, hard.x, 1e-4f);
        }

        [Test]
        public void Head_LagsBehind_HardAcceleration_AndStaysLevel_WhenBanking()
        {
            // 날갯짓으로 위로 세게 밀리면 고개가 아래로 눌린다
            Assert.Greater(PostureMath.Look(Ahead, Vector3.zero, new Vector3(0f, 12f, 0f), 0.3f).x, 5f);
            // 오른쪽으로 홱 밀리면 고개는 왼쪽으로 쏠린다
            Assert.Less(PostureMath.Look(Ahead, Vector3.zero, new Vector3(12f, 0f, 0f), 0.3f).y, -5f);
            Assert.AreEqual(-18f, PostureMath.HeadRoll(30f), 1e-4f, "몸이 기운 반대로 고개를 세운다");
            Assert.AreEqual(18f, PostureMath.HeadRoll(330f), 1e-4f, "360도 각도도 같은 뜻");
        }

        [Test]
        public void Tail_CurlsTowardTheTurnCentre()
        {
            // 꼬리 끝(-z)을 돌린 자리로 확인한다
            Vector3 Tip(Vector2 b) => Quaternion.Euler(b.x, b.y, 0f) * Vector3.back;
            Assert.Greater(Tip(PostureMath.TailBend(new Vector3(0f, 60f, 0f), 0.22f)).x, 0.1f, "오른쪽으로 돌면 꼬리 끝도 오른쪽");
            Assert.Less(Tip(PostureMath.TailBend(new Vector3(0f, -60f, 0f), 0.22f)).x, -0.1f, "왼쪽으로 돌면 왼쪽");
            Assert.Greater(Tip(PostureMath.TailBend(new Vector3(-60f, 0f, 0f), 0.22f)).y, 0.1f, "치고 오르면 꼬리 끝도 위");
            Assert.AreEqual(35f, PostureMath.TailBend(new Vector3(0f, -900f, 0f), 0.22f).y, 1e-4f, "너무 많이 휘지 않는다");
        }

        [Test]
        public void NeckBend_KeepsTheRootInPlace_AndCarriesTheHead()
        {
            var baseP = new Vector3(0f, 0.2f, 0.7f);
            var joint = new Vector3(0f, 0.6f, 1.3f);
            var neck = Quaternion.Euler(0f, 20f, 0f);
            var head = Quaternion.Euler(0f, 20f, 0f);
            Assert.AreEqual(baseP, PostureMath.Bend(baseP, baseP, joint, neck, head, false), "목 뿌리는 제자리");
            var tip = new Vector3(0f, 0.7f, 1.8f);
            var bent = PostureMath.Bend(tip, baseP, joint, neck, head, true);
            Assert.Greater(bent.x, 0.1f, "머리가 오른쪽으로 간다");
            Assert.AreEqual((tip - baseP).magnitude, (bent - baseP).magnitude, 0.05f, "목 길이는 거의 그대로");
            // 목과 머리 사이 점은 목만큼만 돈다
            Assert.AreEqual(PostureMath.Bend(joint, baseP, joint, neck, Quaternion.identity, false), PostureMath.Bend(joint, baseP, joint, neck, head, true));
        }

        [Test]
        public void Spring_OvershootsALittle_ThenSettles()
        {
            float x = 0f, v = 0f, peak = 0f;
            for (int i = 0; i < 200; i++)
            {
                PostureMath.Spring(ref x, ref v, 10f, 11f, 0.55f, 1f / 60f);
                peak = Mathf.Max(peak, x);
            }
            Assert.Greater(peak, 10.3f, "살짝 넘친다");
            Assert.Less(peak, 13f, "너무 출렁이지 않는다");
            Assert.AreEqual(10f, x, 0.05f, "자리 잡는다");
            // 큰 프레임 시간에도 터지지 않는다
            x = 0f; v = 0f;
            PostureMath.Spring(ref x, ref v, 10f, 11f, 0.55f, 0.5f);
            Assert.IsTrue(float.IsFinite(x) && Mathf.Abs(x) < 30f);
        }
    }
}
