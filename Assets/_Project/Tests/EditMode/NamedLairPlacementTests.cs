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
    }
}
