using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>꼬리 사슬의 휘는 강성: 잔 지그재그는 펴지고, 쉬는 모양(물결)은 그대로</summary>
    public class TailBendTests
    {
        static Vector3[] Line(int n, System.Func<int, float> x)
        {
            var p = new Vector3[n];
            for (int i = 0; i < n; i++) p[i] = new Vector3(x(i), 0f, -0.3f * i);
            return p;
        }

        static float Zigzag(SpringChain c, Vector3[] rest)
        {
            float z = 0f;
            for (int i = 1; i < c.Count - 1; i++)
            {
                var o = c.points[i] - rest[i];
                var avg = (c.points[i - 1] - rest[i - 1] + c.points[i + 1] - rest[i + 1]) * 0.5f;
                z += (o - avg).magnitude;
            }
            return z;
        }

        [Test]
        public void BendStiffness_IronsOutShortWiggles()
        {
            var rest = Line(13, i => 0f);
            SpringChain Make(float bend)
            {
                var c = new SpringChain(rest) { rootStiffness = 14f, tipStiffness = 4f, damping = 7f, bendStiffness = bend };
                c.pinned = new bool[13];
                c.pinned[0] = c.pinned[1] = true;
                // 마디마다 좌우로 번갈아 꺾인 지그재그에서 시작
                for (int i = 2; i < 13; i++) c.points[i] = rest[i] + Vector3.right * (i % 2 == 0 ? 0.08f : -0.08f);
                return c;
            }
            var loose = Make(0f);
            var snake = Make(45f);
            for (int k = 0; k < 6; k++)
            {
                loose.Step(rest, 1f / 60f);
                snake.Step(rest, 1f / 60f);
            }
            Assert.Less(Zigzag(snake, rest), Zigzag(loose, rest) * 0.5f, "휘는 강성이 있으면 잔 지그재그가 빨리 펴진다");
        }

        [Test]
        public void BendStiffness_KeepsTheRestCurve()
        {
            // 쉬는 모양이 물결(S자)이어도 그대로 따른다: 흔들림만 고르게 펴고 모양은 건드리지 않는다
            var rest = Line(13, i => Mathf.Sin(i * 0.4f) * 0.3f);
            var c = new SpringChain(rest) { bendStiffness = 45f };
            for (int k = 0; k < 120; k++) c.Step(rest, 1f / 60f);
            for (int i = 0; i < 13; i++) Assert.AreEqual(0f, (c.points[i] - rest[i]).magnitude, 0.02f);
        }

        [Test]
        public void SmoothCurve_RemovesRipples_KeepsTheRootAndTheOverallBend()
        {
            // 위로 휜 꼬리 가운데선에 들쭉날쭉한 잔 물결이 섞여 있다
            var pts = new Vector3[13];
            for (int i = 0; i < 13; i++)
            {
                float t = i / 12f;
                pts[i] = new Vector3((i % 2 == 0 ? 0.04f : -0.04f) * (i > 0 ? 1f : 0f), 0.5f * t * t, 0f);
            }
            var fit = SoftSkin.SmoothCurve(pts);
            Assert.AreEqual(0f, fit[0].magnitude, 0.01f, "뿌리는 그대로");
            Assert.AreEqual(0.5f, fit[12].y, 0.05f, "전체 휨은 그대로");
            int flips = 0;
            for (int i = 2; i < 12; i++)
            {
                float c0 = fit[i].x - 2f * fit[i - 1].x + (i > 1 ? fit[i - 2].x : 0f);
                float c1 = fit[i + 1].x - 2f * fit[i].x + fit[i - 1].x;
                if (Mathf.Abs(c0) > 1e-4f && Mathf.Abs(c1) > 1e-4f && Mathf.Sign(c0) != Mathf.Sign(c1)) flips++;
            }
            Assert.LessOrEqual(flips, 1, "잔 물결이 남음");
        }
    }
}
