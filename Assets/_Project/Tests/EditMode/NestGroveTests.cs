using System.Collections.Generic;
using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>큰 수림(빼곡한 숲과 비행 길)과 나무 줄기 굵기 (R-395)</summary>
    public class NestGroveTests
    {
        [Test]
        public void Grove_SitsOnOpenPlain_AwayFromHomePeaksAndRoutes()
        {
            var c = NestGrove.Center;
            var home = NestCatalog.Home.areaCenter;
            Assert.GreaterOrEqual(new Vector2(c.x - home.x, c.z - home.z).magnitude, NestGrove.MinHomeDistance);
            Assert.IsTrue(NestGrove.SpotFree(c), "기본 자리로 떨어짐: 숲 둘 자리를 못 찾음");
            Assert.IsTrue(NestPeaks.Clear(c, NestGrove.Radius * 0.5f, false), "숲 한가운데가 비워 둘 곳(둥지·마을·물·길목)에 걸침");
            foreach (var k in NestPeaks.All)
                Assert.Greater(k.Distance(c), NestGrove.Radius * 0.5f, $"숲 한가운데에 {k.kind}");
            Assert.GreaterOrEqual(NestGrove.OpenShare(c), NestGrove.MinOpen, "나무 심을 땅이 모자람");
        }

        [Test]
        public void Lanes_CrossTheGrove_FromEdgeToEdge()
        {
            var c = NestGrove.Center;
            Assert.AreEqual(2, NestGrove.Lanes.Count, "큰 길과 샛길");
            foreach (var lane in NestGrove.Lanes)
            {
                // 길 끝은 숲 밖으로 나가 있다 (막다른 길이 없다)
                var end = lane[lane.Count - 1];
                Assert.Greater(new Vector2(end.x - c.x, end.z - c.z).magnitude, NestGrove.Radius, "길 끝이 숲 안에서 막힘");
            }
            var main = NestGrove.Lanes[0];
            Assert.Greater(new Vector2(main[0].x - c.x, main[0].z - c.z).magnitude, NestGrove.Radius, "길 입구가 숲 안에 있음");
            // 큰 길은 곧게 뚫리지 않고 굽는다: 입구에서 출구까지 직선에서 꽤 벗어난 점이 있다
            float most = 0f;
            Vector3 a = main[0], b = main[main.Count - 1];
            foreach (var p in main)
            {
                var ab = (b - a).normalized;
                var ap = p - a;
                most = Mathf.Max(most, (ap - ab * Vector3.Dot(ap, ab)).magnitude);
            }
            Assert.Greater(most, NestGrove.Radius * 0.2f, "길이 곧게 뚫려 있음");
        }

        static List<ScatterItem> FillAround(Vector3 c, float reach)
        {
            float cell = NestScatterLogic.Cell;
            int x0 = Mathf.FloorToInt((c.x - reach) / cell), x1 = Mathf.FloorToInt((c.x + reach) / cell);
            int z0 = Mathf.FloorToInt((c.z - reach) / cell), z1 = Mathf.FloorToInt((c.z + reach) / cell);
            var items = new List<ScatterItem>();
            for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
                NestScatterLogic.Fill(x, z, items);
            return items;
        }

        [Test]
        public void Grove_CoversTheSky_AndKeepsTheLaneOpen()
        {
            var c = NestGrove.Center;
            var items = FillAround(c, NestGrove.Radius * 1.25f);
            var crowns = new List<(Vector2 at, float r, float bottom)>();
            int giants = 0;
            float tallest = 0f;
            foreach (var it in items)
            {
                float lane = NestGrove.LaneDistance(it.pos);
                if (it.kind == ScatterKind.Tree)
                {
                    var s = NestScatterLogic.ShapeOf(it, it.biome);
                    // 줄기를 감싼 캡슐이 길 가운데에서 10 m 안으로 들어오지 않는다
                    Assert.Greater(lane - s.capRadius, 10f, $"나무 줄기가 비행 길을 막음 ({it.pos})");
                    // 길 위를 덮는 잎 덩어리(공)는 땅에서 22 m 넘게 떠 있어 그 아래로 날 수 있다
                    var top = NestScatterLogic.CrownWorld(it, s);
                    if (s.crownRadius > 0f && NestGrove.LaneDistance(top) < s.crownRadius + NestGrove.LaneHalfWidth)
                        Assert.Greater(top.y - s.crownRadius, 22f, $"잎이 비행 길 위로 낮게 내려옴 ({it.pos})");
                    if (it.canopy)
                    {
                        giants++;
                        crowns.Add((new Vector2(top.x, top.z), s.crownScale.x * 0.45f, top.y - s.crownRadius));
                    }
                    if (it.grove) tallest = Mathf.Max(tallest, it.height);
                }
                else if (it.kind == ScatterKind.Rock)
                    Assert.Greater(lane - it.size * 0.7f, 10f, $"바위가 비행 길을 막음 ({it.pos})");
                else if (it.kind == ScatterKind.Log)
                {
                    var end = it.pos + new Vector3(Mathf.Sin(it.yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(it.yaw * Mathf.Deg2Rad)) * it.height;
                    Assert.Greater(Mathf.Min(lane, NestGrove.LaneDistance(end)), NestGrove.LaneHalfWidth + 4f, $"통나무가 비행 길을 막음 ({it.pos})");
                }
            }
            Assert.Greater(tallest, 55f, "숲 위로 솟는 거목이 없음");

            // 하늘이 가려진다: 숲 안쪽(반지름의 70%) 땅에서 올려다보면 거의 어디나 거대 나무 잎이 덮는다
            int covered = 0, samples = 0, laneCovered = 0, laneSamples = 0;
            for (float x = -NestGrove.Radius; x <= NestGrove.Radius; x += 8f)
            for (float z = -NestGrove.Radius; z <= NestGrove.Radius; z += 8f)
            {
                var p = new Vector3(c.x + x, 0f, c.z + z);
                if (x * x + z * z > NestGrove.Radius * NestGrove.Radius * 0.49f || NestScatterLogic.Blocked(p, 10f)) continue;
                bool hit = false;
                foreach (var cr in crowns)
                    if ((cr.at - new Vector2(p.x, p.z)).sqrMagnitude < cr.r * cr.r) { hit = true; break; }
                samples++;
                if (hit) covered++;
                if (NestGrove.LaneDistance(p) < NestGrove.LaneHalfWidth)
                {
                    laneSamples++;
                    if (hit) laneCovered++;
                }
            }
            Assert.Greater(samples, 100);
            Assert.Greater(covered, samples * 0.85f, $"하늘이 트인 곳이 많음 ({covered}/{samples})");
            Assert.Greater(laneCovered, laneSamples * 0.6f, $"비행 길 위가 잎 지붕으로 덮이지 않음 ({laneCovered}/{laneSamples})");
            Assert.Greater(giants, 300, "거대 나무가 적음");
        }

        [Test]
        public void Grove_SpreadsIntoTheSurroundings()
        {
            var c = NestGrove.Center;
            var items = FillAround(c, NestGrove.FringeReach);
            int ringTrees = 0, ringBushes = 0, logs = 0, floor = 0;
            foreach (var it in items)
            {
                float d = new Vector2(it.pos.x - c.x, it.pos.z - c.z).magnitude;
                if (it.kind == ScatterKind.Log) logs++;
                if (it.kind == ScatterKind.Bush && d < NestGrove.Radius * 0.8f) floor++;
                if (d < NestGrove.Radius * 1.15f || d > NestGrove.FringeReach) continue;
                if (it.kind == ScatterKind.Tree && it.grove) ringTrees++;
                if (it.kind == ScatterKind.Bush && it.grove) ringBushes++;
            }
            // 숲 밖 둘레 띠에도 작은 숲 무리와 덤불이 번진다 (숲이 들판에 덩그러니 놓이지 않는다)
            Assert.Greater(ringTrees, 250, "숲 둘레에 나무가 적음");
            Assert.Greater(ringBushes, 150, "숲 둘레에 덤불이 적음");
            // 숲 바닥은 덤불·고사리로 덮이고 쓰러진 통나무가 있다
            Assert.Greater(floor, 600, "숲 바닥 덤불이 적음");
            Assert.Greater(logs, 30, "쓰러진 통나무가 적음");
            Assert.Less(items.Count, 12000, "오브젝트가 너무 많음 (성능)");
        }


        [Test]
        public void TreeTrunks_StayThick_ForTallTrees()
        {
            // 예전 줄기는 밑동 지름 0.76 m에 끝이 뾰족해 키 14 m 나무가 이쑤시개처럼 보였다
            Assert.GreaterOrEqual(FloraMesh.TrunkGirth(5f, 2f), 0.8f);
            Assert.Greater(FloraMesh.TrunkGirth(14f, 6f), 1.5f);
            Assert.Greater(FloraMesh.TrunkGirth(20f, 8f), FloraMesh.TrunkGirth(10f, 5f), "키 큰 나무가 더 굵다");
            // 키 대비 굵기: 지름이 키의 1/12보다 굵다
            foreach (var h in new[] { 6f, 10f, 14f, 20f, 26f })
                Assert.Greater(FloraMesh.TrunkGirth(h, 5f), h / 12f, $"키 {h} m 나무 줄기가 가늘다");
        }
    }
}
