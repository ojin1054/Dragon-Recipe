using System.Collections.Generic;
using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>지역마다 하나씩 있는 대표 경관 (R-397)</summary>
    public class NestWildsTests
    {
        [Test]
        public void EveryRemoteNest_HasItsOwnLandscape_OnOpenGround()
        {
            foreach (var site in NestCatalog.All)
            {
                if (site.IsHome) continue;
                var w = NestWilds.Of(site.id);
                Assert.IsNotNull(w, $"{site.name}: 경관 자리를 못 찾음");
                Assert.AreEqual(site.biome, w.biome);
                float d = site.FlatDistanceToArea(w.center);
                Assert.GreaterOrEqual(d, site.StormOuter, $"{site.name}: 경관이 폭풍 띠 안쪽");
                Assert.LessOrEqual(d, site.StormOuter + NestWilds.MaxFromStorm, $"{site.name}: 경관이 둥지에서 너무 멂");
                Assert.GreaterOrEqual(NestGrove.OpenShare(w.center, w.radius), NestWilds.MinOpen, $"{site.name}: 나무 심을 땅이 모자람");
                foreach (var k in NestPeaks.All)
                    Assert.Greater(k.Distance(w.center), w.radius * 0.4f, $"{site.name}: 경관 한가운데에 {k.kind}");
            }
            // 대우림·다른 경관과 겹치지 않는다
            var all = NestWilds.All;
            for (int i = 0; i < all.Count; i++)
            {
                Assert.Greater(Flat(all[i].center, NestGrove.Center), NestGrove.FringeReach + all[i].radius);
                for (int j = i + 1; j < all.Count; j++)
                    Assert.Greater(Flat(all[i].center, all[j].center), all[i].FringeReach + all[j].radius);
            }
        }

        [Test]
        public void Landscapes_AreDense_AndLookLikeTheirRegion()
        {
            foreach (var w in NestWilds.All)
            {
                var items = FillAround(w);
                int trees = 0, regionTrees = 0, pillars = 0, rocks = 0, bushes = 0, inner = 0;
                float tallest = 0f;
                foreach (var it in items)
                {
                    Assert.IsFalse(it.kind != ScatterKind.Patch && NestScatterLogic.Blocked(it.pos), "비워 둘 자리에 놓임");
                    if (!it.grove) continue;
                    bool inside = Flat(it.pos, w.center) < w.radius * 0.6f;
                    switch (it.kind)
                    {
                        case ScatterKind.Tree:
                            if (Flat(it.pos, w.center) > w.FringeReach) break;
                            trees++;
                            if (it.biome == w.biome) regionTrees++;
                            if (inside) inner++;
                            tallest = Mathf.Max(tallest, it.height);
                            break;
                        case ScatterKind.Pillar: pillars++; break;
                        case ScatterKind.Rock: rocks++; break;
                        case ScatterKind.Bush: bushes++; break;
                    }
                }
                string name = NestCatalog.Find(w.siteId).name;
                Assert.AreEqual(trees, regionTrees, $"{name}: 다른 풍토 나무가 섞임");
                Assert.Less(items.Count, 9000, $"{name}: 오브젝트가 너무 많음 (성능)");
                Assert.Greater(bushes, 80, $"{name}: 덤불이 적음");
                // 안쪽 넓이 1 km²에 나무 몇 그루인지: 들판(약 700그루)보다 훨씬 빽빽하다
                float innerKm2 = Mathf.PI * Mathf.Pow(w.radius * 0.6f, 2f) / 1e6f;
                float perKm2 = inner / innerKm2;
                switch (w.biome)
                {
                    case NestBiome.MistForest:
                        Assert.Greater(perKm2, 6000f, $"{name}: 침엽수림이 성김 ({perKm2:F0}/km²)");
                        Assert.Greater(tallest, 38f, $"{name}: 솟은 나무가 없음");
                        break;
                    case NestBiome.MirrorLake:
                        Assert.Greater(perKm2, 4000f, $"{name}: 자작나무 숲이 성김 ({perKm2:F0}/km²)");
                        Assert.Greater(rocks, 60, $"{name}: 바위가 적음");
                        break;
                    case NestBiome.EmberPeak:
                        Assert.Greater(perKm2, 2000f, $"{name}: 고목 숲이 성김 ({perKm2:F0}/km²)");
                        Assert.Greater(pillars, 25, $"{name}: 바위 뿔이 적음");
                        Assert.Greater(rocks, 120, $"{name}: 바위밭이 성김");
                        break;
                    case NestBiome.MoonHighland:
                        Assert.Greater(perKm2, 1500f, $"{name}: 나무가 성김 ({perKm2:F0}/km²)");
                        Assert.Greater(pillars, 50, $"{name}: 수정 기둥이 적음");
                        break;
                    default:
                        Assert.Greater(perKm2, 2000f, $"{name}: 나무가 성김 ({perKm2:F0}/km²)");
                        Assert.Greater(rocks, 120, $"{name}: 바위가 적음");
                        break;
                }
            }
        }

        [Test]
        public void MistForest_HasGlades_ToFlyThrough()
        {
            var w = NestWilds.Of("mist_forest");
            var items = FillAround(w);
            var trunks = new List<Vector3>();
            foreach (var it in items)
                if (it.kind == ScatterKind.Tree && it.grove) trunks.Add(it.pos);
            // 경관 안쪽을 10 m 간격으로 훑어, 25 m 안에 줄기가 하나도 없는 빈터 자리가 있다
            int glade = 0, all = 0;
            for (float x = -w.radius * 0.7f; x <= w.radius * 0.7f; x += 10f)
            for (float z = -w.radius * 0.7f; z <= w.radius * 0.7f; z += 10f)
            {
                var p = w.center + new Vector3(x, 0f, z);
                if (Flat(p, w.center) > w.radius * 0.7f || NestScatterLogic.Blocked(p, 4f)) continue;
                all++;
                bool open = true;
                foreach (var t in trunks)
                    if (Flat(t, p) < 12f) { open = false; break; }
                if (open) glade++;
            }
            Assert.Greater(glade, all / 12, "빈터가 없어 숲 사이로 날 곳이 없음");
            Assert.Less(glade, all / 2, "빈터가 너무 많아 숲이 성김");
        }

        [Test]
        public void Plain_TreesStayOutOfLandscapes()
        {
            foreach (var w in NestWilds.All)
                foreach (var it in FillAround(w))
                    if (it.kind == ScatterKind.Tree && !it.grove)
                        Assert.LessOrEqual(NestWilds.Weight(w, it.pos), 0.25f, "들판 나무가 경관 안에 겹쳐 섬");
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        static List<ScatterItem> FillAround(NestWilds.Wild w)
        {
            float cell = NestScatterLogic.Cell, reach = w.FringeReach;
            var c = w.center;
            var items = new List<ScatterItem>();
            for (int x = Mathf.FloorToInt((c.x - reach) / cell); x <= Mathf.FloorToInt((c.x + reach) / cell); x++)
            for (int z = Mathf.FloorToInt((c.z - reach) / cell); z <= Mathf.FloorToInt((c.z + reach) / cell); z++)
                NestScatterLogic.Fill(x, z, items);
            return items;
        }
    }
}
