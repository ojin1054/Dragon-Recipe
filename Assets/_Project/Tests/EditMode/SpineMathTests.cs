using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>몸통 뼈: 선회 중심 쪽으로 C자로 휘고, 가운데는 제자리, 마디 사이는 부드럽게 섞인다</summary>
    public class SpineMathTests
    {
        [Test]
        public void TurningRight_BendsBothEndsTowardTheTurnCentre()
        {
            var bend = SpineMath.Bend(new Vector3(0f, 80f, 0f), Vector3.zero, 0.16f);
            Assert.Greater(bend.y, 5f);
            // 가슴 앞 끝(+z)과 엉덩이 끝(-z)이 모두 오른쪽(+x)으로
            var chestTip = SpineMath.Front(bend) * (SpineMath.Front(bend) * Vector3.forward);
            var hipTip = SpineMath.Rear(bend) * (SpineMath.Rear(bend) * Vector3.back);
            Assert.Greater(chestTip.x, 0.05f, "가슴이 도는 쪽으로");
            Assert.Greater(hipTip.x, 0.05f, "엉덩이 끝도 선회 중심 쪽으로");

            // 치고 오르면 앞뒤 끝이 모두 위로 (활처럼)
            var up = SpineMath.Bend(new Vector3(-80f, 0f, 0f), Vector3.zero, 0.16f);
            Assert.Greater((SpineMath.Front(up) * Vector3.forward).y, 0.05f);
            Assert.Greater((SpineMath.Rear(up) * Vector3.back).y, 0.05f);
            // 날갯짓으로 위로 세게 밀리면 앞뒤 끝이 처진다
            var flap = SpineMath.Bend(Vector3.zero, new Vector3(0f, 12f, 0f), 0.16f);
            Assert.Less((SpineMath.Front(flap) * Vector3.forward).y, -0.02f);
            // 아무리 급해도 꺾이지 않는다
            Assert.AreEqual(SpineMath.BendLimit, SpineMath.Bend(new Vector3(0f, 900f, 0f), Vector3.zero, 0.16f).y, 1e-4f);
        }

        [Test]
        public void Weights_BlendNeighbours_AndCoverTheWholeBody()
        {
            float prev = -1f;
            for (float z = -1.2f; z <= 1.2f; z += 0.05f)
            {
                SpineMath.Weights(z, -1.2f, 1.2f, out int i0, out float w0, out int i1, out float w1);
                Assert.AreEqual(1f, w0 + w1, 1e-4f);
                Assert.LessOrEqual(Mathf.Abs(i1 - i0), 1, "이웃한 마디끼리만 섞는다");
                float idx = i0 * w0 + i1 * w1; // 앞으로 갈수록 앞쪽 마디
                Assert.GreaterOrEqual(idx, prev - 1e-4f);
                prev = idx;
            }
            SpineMath.Weights(-1.2f, -1.2f, 1.2f, out int a, out _, out _, out _);
            SpineMath.Weights(1.2f, -1.2f, 1.2f, out int b0, out float bw0, out int b1, out float bw1);
            Assert.AreEqual(0, a, "엉덩이 끝은 엉덩이 끝 마디");
            Assert.AreEqual(3, bw0 >= bw1 ? b0 : b1, "가슴 앞 끝은 가슴 앞 끝 마디");
        }
    }
}
