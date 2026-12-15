using DragonRecipe.Hostile;
using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>네임드 거처 자리 (R-402): 둥지에서 멀리, 사냥 구역 밖, 폭풍 안쪽</summary>
    public class NamedLairPlacementTests
    {
        [Test]
        public void FirstPass_FarFromNest_OutsideHuntingArea_InsideStorm()
        {
            foreach (var site in NestCatalog.All)
            {
                int far = 0;
                for (int i = 0; i <= 10; i++)
                for (int j = 0; j <= 10; j++)
                {
                    var p = NamedLair.Candidate(site.areaCenter, site.Forward, 0, i / 10f, j / 10f);
                    float dx = Mathf.Abs(p.x - site.areaCenter.x), dz = Mathf.Abs(p.z - site.areaCenter.z);
                    Assert.IsTrue(dx > site.areaSize.x * 0.5f || dz > site.areaSize.y * 0.5f, $"{site.id}: 사냥 구역 안 ({i},{j})");
                    Assert.LessOrEqual(site.FlatDistanceToArea(p), NestCatalog.StormInner, $"{site.id}: 폭풍 밖");
                    if (site.FlatDistance(p) >= NamedLair.MinFromNest) far++;
                }
                // 첫 부채꼴은 거의 다 둥지에서 400m 넘게 떨어져 있다 (가장자리 몇 점만 걸러진다)
                Assert.Greater(far, 121 * 0.8f, $"{site.id}: 먼 후보가 너무 적다 ({far}/121)");
            }
        }

        [Test]
        public void Candidates_LieAwayFromNestSide()
        {
            foreach (var site in NestCatalog.All)
            {
                var p = NamedLair.Candidate(site.areaCenter, site.Forward, 0, 0.5f, 0.5f);
                // 가운데 후보는 구역 가운데보다 둥지에서 더 멀다 (둥지 반대쪽)
                Assert.Greater(site.FlatDistance(p), site.FlatDistance(site.areaCenter) + 200f, site.id);
            }
        }

        [Test]
        public void Hideouts_HugTheRockFoot_AndBackOntoIt()
        {
            // R-415: 산자락 후보는 자락 끝에서 FootGap만큼 밖, 등지는 쪽이 산
            var round = new Peak { kind = PeakKind.Mountain, pos = new Vector3(500f, 0f, 300f), radius = 80f, height = 200f, seed = 3 };
            var lng = new Peak { kind = PeakKind.Range, pos = new Vector3(-400f, 0f, 900f), radius = 60f, length = 500f, yaw = 30f, height = 150f, seed = 7 };
            foreach (var k in new[] { round, lng })
            {
                var spots = NamedLair.FootSpots(k);
                Assert.GreaterOrEqual(spots.Count, 8);
                foreach (var h in spots)
                {
                    Assert.AreEqual(NamedLair.FootGap, k.Distance(h.point), 0.5f, k.kind.ToString());
                    // 등 뒤로 조금 가면 산에 더 가까워진다
                    Assert.Less(k.Distance(h.point + h.back * 5f), k.Distance(h.point), k.kind.ToString());
                }
            }
            Assert.IsTrue(NamedLair.IsRock(PeakKind.Cliff));
            Assert.IsFalse(NamedLair.IsRock(PeakKind.Hill));
            Assert.IsFalse(NamedLair.IsRock(PeakKind.Arch));
        }

        [Test]
        public void ShoreHideouts_SitJustOutOfTheWater_FacingAwayFromIt()
        {
            var bay = new Vector3(420f, 330f, 170f);
            var c = new Vector3(bay.x, 0f, bay.y);
            foreach (var h in NamedLair.ShoreSpots(bay))
            {
                float d = new Vector2(h.point.x - c.x, h.point.z - c.z).magnitude;
                Assert.Greater(d, bay.z + NamedLair.Radius, "물 밖");
                Assert.Less(d, bay.z + NamedLair.FootGap + 10f, "물가 바로 앞");
                Assert.Greater(Vector3.Dot(h.back, c - h.point), 0f, "물을 등진다");
                Assert.IsTrue(h.shore);
            }
        }
    }
}
