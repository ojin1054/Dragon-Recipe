using DragonRecipe.Core;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class GraphicsQualityTests
    {
        // Mobile_RPAsset 값: 해상도 0.8, MSAA 2x, 그림자 50m
        const float Scale = 0.8f, Shadow = 50f;
        const int Msaa = 2;

        [Test]
        public void Medium_KeepsTheAssetValues()
        {
            var t = GraphicsQuality.TierFor(GameOptions.QualityMedium, Scale, Msaa, Shadow);
            Assert.AreEqual(Scale, t.renderScale, 1e-4f);
            Assert.AreEqual(Msaa, t.msaa);
            Assert.AreEqual(Shadow, t.shadowDistance, 1e-4f);
            Assert.AreEqual(60, t.frameRate);
        }

        [Test]
        public void Low_IsCheaper_High_IsSharper()
        {
            var low = GraphicsQuality.TierFor(GameOptions.QualityLow, Scale, Msaa, Shadow);
            var mid = GraphicsQuality.TierFor(GameOptions.QualityMedium, Scale, Msaa, Shadow);
            var high = GraphicsQuality.TierFor(GameOptions.QualityHigh, Scale, Msaa, Shadow);

            Assert.Less(low.renderScale, mid.renderScale);
            Assert.AreEqual(1, low.msaa, "저사양: 안티에일리어싱 끔");
            Assert.AreEqual(0f, low.shadowDistance, "저사양: 그림자 끔");
            Assert.Less(low.frameRate, mid.frameRate);

            Assert.Greater(high.renderScale, mid.renderScale);
            Assert.Greater(high.msaa, mid.msaa);
            Assert.Greater(high.shadowDistance, mid.shadowDistance);
        }
    }
}
