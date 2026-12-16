using System.Collections.Generic;
using DragonRecipe.Food;
using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>먼 둥지 랜드마크와 둥지 사이 길목</summary>
    public class NestLandmarkTests
    {
        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made)
                if (go) Object.DestroyImmediate(go);
            _made.Clear();
        }

        [Test]
        public void EveryRemoteNest_HasALandmark_RisingAboveTheStormClouds()
        {
            var shader = Shader.Find("DragonRecipe/LandmarkHaze");
            Assert.IsNotNull(shader, "랜드마크 셰이더가 Resources에 있어야 함");
            var biomes = new HashSet<NestBiome>();
            foreach (var site in NestCatalog.Main)
            {
                if (site.IsHome) continue;
                var lm = NestLandmark.Build(site, null, null);
                _made.Add(lm.gameObject);
                biomes.Add(site.biome);

                // 폭풍 구름 벽(꼭대기 15 + 90 + tier·30, 구름 반 높이까지) 위로 피어오른다
                float cloudTop = 15f + 90f + site.tier * 30f + 40f;
                Assert.Greater(lm.PlumeTop, cloudTop, $"{site.name}: 피어오르는 기둥이 폭풍 구름에 가림");

                // 둥지 바위산(도움닫기 앞쪽)과 겹치지 않게 뒤쪽에 선다
                var at = lm.transform.position;
                Assert.Less(Vector3.Dot(at - site.nestFloor, site.Forward), -50f, $"{site.name}: 랜드마크가 둥지 뒤에 있지 않음");

                // 콜라이더가 있는 부분이 도움닫기 길(둥지 ~ 앞 28 m)을 막지 않는다
                foreach (var col in lm.GetComponentsInChildren<Collider>())
                {
                    var b = col.bounds;
                    for (float d = 0f; d <= NestWorld.RunUpLength; d += 2f)
                        Assert.IsFalse(b.Contains(site.nestFloor + site.Forward * d + Vector3.up * 1.5f), $"{site.name}: {col.name}이 도움닫기 길을 막음");
                }

                // 찾기 전엔 화로가 꺼져 있고, 찾으면 켜진다
                Assert.IsNotEmpty(lm.Flames);
                foreach (var f in lm.Flames) Assert.IsFalse(f.gameObject.activeSelf);
                lm.Celebrate();
                Assert.IsTrue(lm.Discovered);
                foreach (var f in lm.Flames) Assert.IsTrue(f.gameObject.activeSelf, "찾으면 화로에 불이 붙어야 함");
            }
            Assert.AreEqual(4, biomes.Count, "둥지마다 생김새가 달라야 함");
        }

        [Test]
        public void Routes_LinkEveryNest_OutsideAreasAndStorms()
        {
            var stops = NestRouteLogic.Stops();
            var order = new List<NestSite>(NestCatalog.Main);
            order.Sort((a, b) => a.tier.CompareTo(b.tier));
            for (int i = 0; i + 1 < order.Count; i++)
            {
                int n = 0;
                foreach (var s in stops)
                    if (s.from == order[i] && s.to == order[i + 1]) n++;
                Assert.GreaterOrEqual(n, 2, $"{order[i].name} → {order[i + 1].name} 길목에 동물 자리가 너무 적음");
            }
            foreach (var s in stops)
            {
                Assert.IsTrue(NestRouteLogic.IsFree(s.position, null, NestRouteLogic.Margin), "길목 자리가 둥지 구역·폭풍 띠에 너무 가까움");
                Assert.AreEqual(NestRoutes.HerdRadius * PreySpawner.RoamLeash, NestRouteLogic.Margin, 0.01f);
                Assert.IsNull(NestLogic.StormAt(s.position, out _), "길목 자리가 폭풍 띠 안에 있음");
                Assert.That(s.t, Is.InRange(0f, 1f));
            }
            Assert.AreEqual(stops.Count, NestRouteLogic.Stops().Count, "길목은 매번 같은 자리 (시드 고정)");
        }

        [Test]
        public void RouteFoods_BlendTheTwoNests_TowardTheNearerOne()
        {
            var mist = NestCatalog.Find("mist_forest");
            var lake = NestCatalog.Find("mirror_lake");
            var nearMist = NestRouteLogic.FoodsAt(new RouteStop { from = mist, to = lake, t = 0.1f });
            var nearLake = NestRouteLogic.FoodsAt(new RouteStop { from = mist, to = lake, t = 0.9f });
            Assert.IsTrue(nearMist.ContainsKey("rabbit") && nearMist.ContainsKey("lizardman"), "두 둥지의 동물이 섞여야 함");
            Assert.Greater(nearMist["rabbit"], nearLake["rabbit"], "안개 숲 가까이엔 토끼가 더 많아야 함");
            Assert.Greater(nearLake["lizardman"], nearMist["lizardman"]);

            // 고향 쪽은 흔한 동물로 친다
            var home = NestRouteLogic.FoodsAt(new RouteStop { from = NestCatalog.Home, to = mist, t = 0f });
            Assert.IsTrue(home.ContainsKey("rabbit") && home.ContainsKey("deer"));
        }

        [Test]
        public void Scatter_CoversThePlain_ButLeavesHomeAndNestAreasAlone()
        {
            var items = new List<ScatterItem>();
            // 고향 구역 한가운데 칸, 둥지 구역 한가운데 칸: 풍경 없음
            foreach (var site in NestCatalog.Main)
            {
                items.Clear();
                NestScatterLogic.Fill(Mathf.FloorToInt(site.areaCenter.x / NestScatterLogic.Cell), Mathf.FloorToInt(site.areaCenter.z / NestScatterLogic.Cell), items);
                Assert.IsEmpty(items, $"{site.name} 구역 안에 풍경이 놓임");
                if (site.IsHome) continue;
                Assert.IsTrue(NestScatterLogic.Blocked(new Vector3(site.nestFloor.x, 0f, site.nestFloor.z)), "둥지 바위산 자리");
                Assert.IsTrue(NestScatterLogic.Blocked(NestLandmark.GroundSpot(site)), "랜드마크 자리");
            }

            // 고향과 안개 숲 사이 평지 (가로 1.2 km x 세로 0.45 km): 빈 칸이 거의 없고, 숲과 트인 곳이 섞인다
            int cells = 0, empty = 0, trees = 0, densest = 0;
            for (int cx = -14; cx <= 4; cx++)
            for (int cz = 8; cz <= 14; cz++)
            {
                items.Clear();
                NestScatterLogic.Fill(cx, cz, items);
                cells++;
                if (items.Count == 0) empty++;
                int t = 0;
                foreach (var it in items)
                {
                    Assert.IsFalse(it.kind != ScatterKind.Patch && NestScatterLogic.Blocked(it.pos), "비워 둘 자리에 놓임");
                    if (it.kind == ScatterKind.Tree && !it.grove) t++; // 큰 수림(일부러 빼곡한 숲)은 NestGroveTests가 따로 본다
                }
                trees += t;
                densest = Mathf.Max(densest, t);
            }
            Assert.Less(empty, cells / 10, "텅 빈 칸이 너무 많음");
            Assert.Greater(trees, cells, "나무가 너무 적음");
            Assert.Less(trees, cells * 5, "나무가 너무 많음 (성능)");
            Assert.GreaterOrEqual(densest, 5, "빽빽한 숲이 없음");

            // 같은 칸은 언제나 같은 풍경
            var a = new List<ScatterItem>();
            var b = new List<ScatterItem>();
            NestScatterLogic.Fill(-5, 12, a);
            NestScatterLogic.Fill(-5, 12, b);
            Assert.AreEqual(a.Count, b.Count);
            for (int k = 0; k < a.Count; k++) Assert.AreEqual(a[k].pos, b[k].pos);

            // 둥지에 가까우면 그 둥지의 환경을 따른다
            var ember = NestCatalog.Find("ember_peak");
            Assert.AreEqual(NestBiome.EmberPeak, NestScatterLogic.BiomeAt(ember.areaCenter + new Vector3(260f, 0f, 0f)));
            Assert.AreEqual(NestBiome.Meadow, NestScatterLogic.BiomeAt(new Vector3(260f, 0f, 200f)));
        }

        [Test]
        public void GroundColor_BlendsAcrossBiomeBorders_WithoutLines()
        {
            // 풍토가 섞이는 비율이 2 m 옆에서 툭 바뀌지 않는다 (R-428). 예전처럼 가장 가까운 둘만 섞으면
            // 셋째 풍토가 끼어드는 자리에서 비율이 반쯤 한꺼번에 뛰어 땅에 선이 생겼다
            var area = NestGround.Area;
            var w = new float[8];
            var prev = new float[8];
            float worst = 0f;
            const float step = 2f;
            for (float z = area.yMin + 300f; z < area.yMax - 300f; z += 200f)
            {
                float sum = NestGround.Weights(new Vector3(area.xMin + 300f, 0f, z), prev, out _);
                for (int k = 0; k < 8; k++) prev[k] /= sum;
                for (float x = area.xMin + 300f + step; x < area.xMax - 300f; x += step)
                {
                    sum = NestGround.Weights(new Vector3(x, 0f, z), w, out _);
                    for (int k = 0; k < 8; k++)
                    {
                        w[k] /= sum;
                        worst = Mathf.Max(worst, Mathf.Abs(w[k] - prev[k]));
                        prev[k] = w[k];
                    }
                }
            }
            Assert.Less(worst, 0.25f, "풍토 경계에서 섞이는 비율이 끊김");

            // 경계 둘레의 풍경은 이웃 풍토와 섞이지만, 둥지 가까이는 그 둥지 풍토 그대로
            var ember = NestCatalog.Find("ember_peak");
            for (int i = 0; i < 20; i++)
                Assert.AreEqual(NestBiome.EmberPeak, NestScatterLogic.BlendedBiomeAt(ember.areaCenter + new Vector3(200f + i * 3.1f, 0f, i * 7.3f)));
        }
    }
}
