using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>달리며 퍼덕이는 날개 모양 (R-372): 0에서 시작해 먼저 들고, 내려치기가 더 빠르고, 꺾이는 곳 없이 이어진다</summary>
    public class RunWingStrokeTests
    {
        [Test]
        public void StartsAtRest_AndLiftsFirst()
        {
            Assert.AreEqual(0f, DragonVisual.RunStroke(0f), 1e-5f, "박자 0에서는 가운데 (앉아 있던 자리에서 이어서)");
            Assert.Less(DragonVisual.RunStroke(0.3f), 0f, "처음에는 날개를 들어 올린다");
        }

        [Test]
        public void IsPeriodic_AndStaysInRange()
        {
            for (float t = 0f; t < 20f; t += 0.07f)
            {
                float v = DragonVisual.RunStroke(t);
                Assert.LessOrEqual(Mathf.Abs(v), 1.0001f);
                Assert.AreEqual(v, DragonVisual.RunStroke(t + 2f * Mathf.PI), 1e-4f);
            }
        }

        [Test]
        public void Downstroke_IsFasterThanUpstroke()
        {
            // 한 박자를 잘게 나눠 내려치는 구간(값이 커짐)과 들어 올리는 구간(값이 작아짐)의 길이를 잰다
            const int N = 2000;
            int down = 0;
            float prev = DragonVisual.RunStroke(0f);
            for (int i = 1; i <= N; i++)
            {
                float v = DragonVisual.RunStroke(2f * Mathf.PI * i / N);
                if (v > prev) down++;
                prev = v;
            }
            Assert.Less(down, N / 2 - N / 20, "내려치기가 한 박자의 절반보다 확실히 짧다");
        }

        [Test]
        public void HasNoKinks()
        {
            // 이웃한 기울기 차이가 작다 = 꺾이는 곳이 없다
            const float h = 0.01f;
            for (float t = 0f; t < 2f * Mathf.PI; t += h)
            {
                float a = DragonVisual.RunStroke(t + h) - DragonVisual.RunStroke(t);
                float b = DragonVisual.RunStroke(t + 2f * h) - DragonVisual.RunStroke(t + h);
                Assert.Less(Mathf.Abs(b - a), 0.002f, $"t = {t}");
            }
        }
    }
}
