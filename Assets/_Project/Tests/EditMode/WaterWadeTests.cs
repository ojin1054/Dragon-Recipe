using DragonRecipe.Flight;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class WaterWadeTests
    {
        [Test]
        public void LandAnimals_SlowDown_OnlyInDeepEnoughWater()
        {
            Assert.AreEqual(1f, WaterRules.WadeSpeed(0f), "물 밖");
            Assert.AreEqual(1f, WaterRules.WadeSpeed(0.2f), "얕은 물가는 걸어서");
            Assert.AreEqual(WaterRules.WadeSpeedScale, WaterRules.WadeSpeed(2f), "헤엄칠 깊이면 느려진다");
        }

        [Test]
        public void LandAnimals_SinkGradually_UpToMostOfTheBody()
        {
            Assert.AreEqual(0f, WaterRules.WadeDrop(0.2f, 1f));
            float mid = WaterRules.WadeDrop(WaterRules.WadeDepth * 2f, 1f);
            float deep = WaterRules.WadeDrop(10f, 1f);
            Assert.Greater(mid, 0f);
            Assert.Less(mid, deep, "물가에서 서서히 잠긴다");
            Assert.AreEqual(WaterRules.WadeSink, deep, 1e-4f, "머리와 등은 물 위에 남는다");
        }

        [Test]
        public void Wake_NeedsLowFastFlightOverWater()
        {
            Assert.AreEqual(0f, WaterWakeFx.WakeStrength(1f, 30f, 0f, 5f, 8f), "물이 아니면 없다");
            Assert.AreEqual(0f, WaterWakeFx.WakeStrength(9f, 30f, 5f, 5f, 8f), "높이 날면 없다");
            Assert.AreEqual(0f, WaterWakeFx.WakeStrength(1f, 3f, 5f, 5f, 8f), "느리면 없다");
            float low = WaterWakeFx.WakeStrength(0.5f, 30f, 5f, 5f, 8f);
            float high = WaterWakeFx.WakeStrength(4f, 30f, 5f, 5f, 8f);
            Assert.Greater(low, high, "낮을수록 세다");
            Assert.Greater(WaterWakeFx.WakeStrength(1f, 38f, 5f, 5f, 8f), WaterWakeFx.WakeStrength(1f, 10f, 5f, 5f, 8f), "빠를수록 세다");
        }
    }
}
