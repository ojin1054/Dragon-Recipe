using System.Collections.Generic;
using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class NestWanderTests
    {
        [Test]
        public void RingSpot_StaysInsideTheRing()
        {
            var rng = new System.Random(5);
            var center = new Vector3(100f, 0f, -40f);
            for (int i = 0; i < 500; i++)
            {
                var p = NestWanderLogic.RingSpot(center, Vector3.forward, 200f, 560f, rng);
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(center.x, center.z));
                Assert.GreaterOrEqual(d, 199.9f);
                Assert.LessOrEqual(d, 560.1f);
            }
        }

        [Test]
        public void RingSpot_LeansTowardTheHeading()
        {
            var rng = new System.Random(11);
            int ahead = 0;
            for (int i = 0; i < 2000; i++)
                if (NestWanderLogic.RingSpot(Vector3.zero, Vector3.forward, 200f, 560f, rng).z > 0f) ahead++;
            // 셋 중 둘은 앞쪽 반원, 나머지는 사방 → 앞쪽이 대략 83%
            Assert.Greater(ahead, 1500);
            Assert.Less(ahead, 1900);
        }

        [Test]
        public void Spaced_RejectsSpotsCloseToOthers()
        {
            var others = new List<Vector3> { new Vector3(0f, 0f, 0f), new Vector3(200f, 0f, 0f) };
            Assert.IsFalse(NestWanderLogic.Spaced(new Vector3(50f, 5f, 0f), others, NestWanderLogic.MinGap));
            Assert.IsTrue(NestWanderLogic.Spaced(new Vector3(100f, 0f, 0f), others, NestWanderLogic.MinGap));
        }

        [Test]
        public void FoodsAt_UsesTheNearestNestsAnimals()
        {
            var sites = NestCatalog.All;
            var ember = NestCatalog.Find("ember_peak");
            var w = NestWanderLogic.FoodsAt(ember.areaCenter + new Vector3(30f, 0f, 0f), sites, out bool inside);
            Assert.IsTrue(inside);
            Assert.IsTrue(w.ContainsKey("ember_lizard"));
            Assert.IsFalse(w.ContainsKey("salmon") && w["salmon"] > w["ember_lizard"]);
        }

        [Test]
        public void FoodsAt_BetweenNestsIsOutsideAnyArea()
        {
            var home = NestCatalog.Home;
            var mist = NestCatalog.Find("mist_forest");
            var mid = (home.areaCenter + mist.areaCenter) * 0.5f;
            var w = NestWanderLogic.FoodsAt(mid, NestCatalog.All, out bool inside);
            Assert.IsFalse(inside);
            Assert.Greater(w.Count, 0);
        }
    }
}
