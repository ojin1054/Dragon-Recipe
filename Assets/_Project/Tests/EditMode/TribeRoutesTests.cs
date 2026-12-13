using System.Collections.Generic;
using DragonRecipe.Nests;
using DragonRecipe.Tribes;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>R-403 부락·길 배치</summary>
    public class TribeRoutesTests
    {
        static IEnumerable<string> Nests()
        {
            var seen = new HashSet<string>();
            foreach (var v in TribeLands.Sites)
                if (seen.Add(v.nestId)) yield return v.nestId;
        }

        [Test]
        public void EveryVillageGetsItsHamlets()
        {
            foreach (var nest in Nests())
            {
                var list = TribeRoutes.Settlements(nest);
                foreach (var main in list)
                {
                    if (main.IsHamlet) continue;
                    int n = 0;
                    foreach (var h in list)
                        if (h.IsHamlet && h.site.name == main.site.name) n++;
                    Assert.AreEqual(TribeRoutes.HamletCount(main.site.kind), n, $"{main.site.name}: 크기에 맞는 부락 수");
                }
            }
        }

        [Test]
        public void HamletsStandWellAwayFromTheirVillage()
        {
            // R-409: 부락이 성(본 마을) 바로 옆에 붙지 않는다. 성벽에서 부락 울타리까지 70m 넘게 벌어지고, 대부분은 바라는 거리 가까이에 선다
            int total = 0, far = 0;
            foreach (var nest in Nests())
            {
                var list = TribeRoutes.Settlements(nest);
                foreach (var h in list)
                {
                    if (!h.IsHamlet) continue;
                    var main = list.Find(m => !m.IsHamlet && m.site.name == h.site.name);
                    float d = new Vector2(h.center.x - main.center.x, h.center.z - main.center.z).magnitude;
                    Assert.GreaterOrEqual(d + 0.01f, TribeRoutes.HamletMinDistance(main.site.kind), $"{h.Name}: 성에서 너무 가깝다 ({d:0}m)");
                    Assert.Greater(d - main.radius - TribeRoutes.HamletRadius, 69f, $"{h.Name}: 성벽과 부락 사이 들판");
                    total++;
                    if (d >= TribeRoutes.HamletDistance(main.site.kind) - 30f) far++;
                }
            }
            Assert.Greater(total, 0);
            Assert.GreaterOrEqual(far, total / 2, "부락 절반 이상은 바라는 거리 가까이에 선다");
        }

        [Test]
        public void HamletsStayClearOfStormNestAndEachOther()
        {
            foreach (var nest in Nests())
            {
                var site = NestCatalog.Find(nest);
                var list = TribeRoutes.Settlements(nest);
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i];
                    if (!s.IsHamlet) continue;
                    if (!site.IsHome && site.HasStorm)
                        Assert.Less(site.FlatDistanceToArea(s.center) + TribeRoutes.HamletRadius, site.stormInner, $"{s.Name}: 폭풍 띠 안쪽");
                    Assert.GreaterOrEqual(site.FlatDistance(s.center), 110f, $"{s.Name}: 둥지 바위산에서 떨어진다");
                    if (site.IsHome) Assert.IsFalse(NestRivers.NearHomeWater(s.center, TribeRoutes.HamletRadius), $"{s.Name}: 물가가 아니다");
                    for (int j = 0; j < list.Count; j++)
                    {
                        if (i == j) continue;
                        bool own = !list[j].IsHamlet && list[j].site.name == s.site.name;
                        float need = list[j].IsHamlet ? TribeRoutes.HamletRadius * 2f
                            : (own ? TribeRoutes.SettlementRadius(list[j].site.kind) : TribeLands.VillageRadius) + TribeRoutes.HamletRadius;
                        Assert.Greater(Vector3.Distance(s.center, list[j].center), need, $"{s.Name} · {list[j].Name}: 겹치지 않는다");
                    }
                    Assert.IsTrue(TribeRoutes.InSettlement(s.center), "부락 자리는 풍경을 비운다");
                    Assert.IsTrue(TribeRoutes.Occupied(s.center), "부락 자리에는 평지 풍경이 없다 (NestScatterLogic.Blocked가 쓴다)");
                }
            }
        }

        [Test]
        public void RoadsJoinHamletsAndNeighbouringTribes()
        {
            foreach (var nest in Nests())
            {
                var list = TribeRoutes.Settlements(nest);
                var roads = TribeRoutes.Roads(nest);
                int hamlets = 0, mains = 0;
                foreach (var s in list)
                    if (s.IsHamlet) hamlets++;
                    else mains++;
                int spokes = 0, borders = 0;
                foreach (var r in roads)
                {
                    if (r.border)
                    {
                        borders++;
                        Assert.AreNotEqual(r.tribe, r.other, "경계 길은 두 종족 사이");
                        Assert.Greater(r.borderAt, r.Length * 0.25f);
                        Assert.Less(r.borderAt, r.Length * 0.75f, "경계는 길 가운데쯤");
                        Assert.AreEqual(r.tribe, r.PavedBy(1f));
                        Assert.AreEqual(r.other, r.PavedBy(r.Length - 1f), "경계 너머는 건너편 종족이 닦는다");
                    }
                    else
                    {
                        spokes++;
                        Assert.AreEqual(list[r.from].Tribe, list[r.to].Tribe, "종족 길은 같은 종족끼리");
                        Assert.IsTrue(list[r.to].IsHamlet);
                    }
                    // 양 끝이 마을 가까이에서 시작하고 끝난다
                    Assert.Less(Flat(r.points[0], list[r.from].center), 12f);
                    Assert.Less(Flat(r.points[r.points.Count - 1], list[r.to].center), 12f);
                    // 점 간격이 고르고, 길은 완만하게 굽는다 (한 번에 꺾이지 않는다)
                    for (int k = 1; k < r.points.Count; k++)
                        Assert.LessOrEqual(Flat(r.points[k - 1], r.points[k]), TribeRoutes.Step * 1.6f);
                    for (int k = 2; k < r.points.Count; k++)
                    {
                        var a = r.points[k - 1] - r.points[k - 2];
                        var b = r.points[k] - r.points[k - 1];
                        Assert.Less(Vector3.Angle(a, b), 12f, "길이 꺾이지 않는다");
                    }
                    // 길 위는 풍경을 비운다
                    var mid = r.At(r.Length * 0.5f);
                    Assert.IsTrue(TribeRoutes.NearRoad(mid));
                    Assert.IsTrue(TribeRoutes.Occupied(mid), "길 위에는 평지 풍경이 없다 (NestScatterLogic.Blocked가 쓴다)");
                }
                Assert.AreEqual(hamlets, spokes, "부락마다 본 마을로 가는 길 하나");
                Assert.AreEqual(mains * (mains - 1) / 2, borders, "같은 구역 다른 종족 마을끼리 경계 길");
            }
            Assert.IsFalse(TribeRoutes.NearRoad(new Vector3(0f, 0f, 200f), 2f), "고향 사냥 구역 한가운데에는 길이 없다");
        }

        [Test]
        public void RoadAt_WalksAlongThePolyline()
        {
            var r = TribeRoutes.Roads(NestCatalog.HomeId)[0];
            Assert.AreEqual(r.points[0], r.At(0f));
            Assert.AreEqual(r.points[r.points.Count - 1], r.At(r.Length + 50f));
            var half = r.At(r.Length * 0.5f, out var dir);
            Assert.AreEqual(1f, dir.magnitude, 1e-3f);
            Assert.Less(r.DistanceTo(half), 0.01f);
        }

        [Test]
        public void VillagesFitInsideTheStormAfterGrowing()
        {
            foreach (var v in TribeLands.Sites)
            {
                var nest = NestCatalog.Find(v.nestId);
                if (nest.IsHome || !nest.HasStorm) continue;
                Assert.Less(nest.FlatDistanceToArea(TribeLands.CenterOf(v)) + TribeRoutes.SettlementRadius(VillageKind.Capital) + 4f, nest.stormInner,
                    $"{v.name}: 넓어진 수도도 폭풍 띠 안쪽에 들어간다");
            }
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
