using DragonRecipe.Flight;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    /// <summary>지면 가까움 연출 (R-426): 접지 그림자 모습과 날개 바람 흙먼지 세기</summary>
    public class GroundProximityTests
    {
        static GroundProximityFx.ShadowLook Look(float h) => GroundProximityFx.Look(h, 60f, 0.5f, 0.14f, 1.8f);

        [Test]
        public void Shadow_IsSmallDarkAndSharp_NearTheGround()
        {
            var low = Look(0.5f);
            var high = Look(30f);
            Assert.Less(low.scale, high.scale, "가까울수록 작다");
            Assert.Greater(low.alpha, high.alpha, "가까울수록 진하다");
            Assert.Greater(low.inner, high.inner, "가까울수록 가장자리가 또렷하다");
            Assert.AreEqual(0.5f, Look(0f).alpha, 1e-4f, "땅에 닿으면 가장 진하다");
            Assert.AreEqual(1f, Look(-2f).scale, 1e-4f, "땅 아래로 파고들어도 땅에 닿은 모습");
        }

        [Test]
        public void Shadow_FadesOutAtMaxHeight()
        {
            Assert.Greater(Look(40f).alpha, 0.1f, "높이 날아도 한동안 보인다");
            Assert.Less(Look(58f).alpha, Look(50f).alpha);
            Assert.AreEqual(0f, Look(60f).alpha, 1e-4f, "가장 높은 곳에서 사라진다");
            Assert.AreEqual(0f, Look(200f).alpha, 1e-4f);
        }

        [Test]
        public void Dust_NeedsLowAndFast_OrHovering()
        {
            Assert.AreEqual(0f, GroundProximityFx.DustStrength(10f, 30f, 7f, 6f, false), "높으면 없다");
            Assert.AreEqual(0f, GroundProximityFx.DustStrength(1f, 3f, 7f, 6f, false), "느리면 없다");
            Assert.Greater(GroundProximityFx.DustStrength(1f, 0f, 7f, 6f, true), 0.5f, "정지 비행이면 느려도 인다");
            Assert.Greater(GroundProximityFx.DustStrength(0.5f, 30f, 7f, 6f, false), GroundProximityFx.DustStrength(5f, 30f, 7f, 6f, false), "낮을수록 세다");
            Assert.Greater(GroundProximityFx.DustStrength(1f, 36f, 7f, 6f, false), GroundProximityFx.DustStrength(1f, 8f, 7f, 6f, false), "빠를수록 세다");
            Assert.LessOrEqual(GroundProximityFx.DustStrength(0f, 100f, 7f, 6f, true), 1f);
        }
    }
}
