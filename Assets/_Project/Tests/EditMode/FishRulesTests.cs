using DragonRecipe.Food;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class FishRulesTests
    {
        [Test]
        public void Cruising_FinStaysAboveSurface_BodyStaysBelow()
        {
            Assert.Greater(FishRules.FinAboveSurface(1f), 0.1f, "가장 낮게 출렁여도 등지느러미가 물 위로 나와야 함");
            float half = 0.35f * 0.5f;
            // 몸 윗면 = 수면 - (중심 깊이 - 절반) : 가장 높이 출렁여도 수면 아래
            Assert.Less(-(FishRules.CruiseBelow(half) - half) + FishRules.CruiseBob, 0.001f);
        }

        [Test]
        public void Jump_LeavesAndReturnsToCruiseDepth_PeaksInTheMiddle()
        {
            Assert.AreEqual(0f, FishRules.JumpLift(0f), 1e-5f);
            Assert.AreEqual(0f, FishRules.JumpLift(1f), 1e-5f);
            Assert.AreEqual(FishRules.JumpHeight, FishRules.JumpLift(0.5f), 1e-5f);
            Assert.Greater(FishRules.JumpPitch(0.1f), 20f, "오를 땐 머리를 든다");
            Assert.Less(FishRules.JumpPitch(0.9f), -20f, "떨어질 땐 머리를 숙인다");
            Assert.AreEqual(0f, FishRules.JumpPitch(0.5f), 1e-3f);
        }

        [Test]
        public void FewestPond_IsChosen()
        {
            Assert.AreEqual(1, FishRules.FewestIndex(new[] { 3, 0, 2 }));
            Assert.AreEqual(0, FishRules.FewestIndex(new[] { 1, 1 }), "같으면 앞쪽");
            Assert.AreEqual(-1, FishRules.FewestIndex(new int[0]));
        }

        [Test]
        public void MissingFish_FillsEveryPond()
        {
            Assert.AreEqual(4, FishRules.MissingFish(2, 2, 3));
            Assert.AreEqual(0, FishRules.MissingFish(7, 2, 3), "이미 넉넉하면 더 만들지 않음");
            Assert.AreEqual(0, FishRules.MissingFish(0, 0, 3), "연못이 없으면 0");
        }

        [Test]
        public void SampleInPond_StaysInsideThatPond()
        {
            var pond = new PondArea { center = new Vector3(40f, 0f, -20f), radiusX = 12f, radiusZ = 6f };
            for (int i = 0; i < 200; i++)
                Assert.IsTrue(pond.Contains(HabitatMap.SampleInPond(pond), 0.9f));
        }
    }
}
