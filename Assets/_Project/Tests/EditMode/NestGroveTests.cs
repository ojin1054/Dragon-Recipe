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

        [Test]
        public void Grove_IsDense_AndKeepsTheLaneOpen()
        {
            var c = NestGrove.Center;
            float cell = NestScatterLogic.Cell, reach = NestGrove.Radius * 1.2f;
            int x0 = Mathf.FloorToInt((c.x - reach) / cell), x1 = Mathf.FloorToInt((c.x + reach) / cell);
            int z0 = Mathf.FloorToInt((c.z - reach) / cell), z1 = Mathf.FloorToInt((c.z + reach) / cell);
            var items = new List<ScatterItem>();
            for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
                NestScatterLogic.Fill(x, z, items);

            int core = 0;
            float coreR = NestGrove.Radius * 0.6f;
            foreach (var it in items)
            {
                if (it.kind != ScatterKind.Tree && it.kind != ScatterKind.Rock) continue;
                float lane = NestGrove.LaneDistance(it.pos);
                // 부딪히는 몸(나무: 캡슐, 바위: 공)이 길 가운데에서 10 m 안으로 들어오지 않는다
                float body = it.kind == ScatterKind.Tree ? Mathf.Max(0.5f, it.size * 0.34f) : it.size * 0.7f;
                Assert.Greater(lane - body, 10f, $"{it.kind}가 비행 길을 막음 ({it.pos})");
                if (it.kind == ScatterKind.Tree && it.grove && new Vector2(it.pos.x - c.x, it.pos.z - c.z).magnitude < coreR) core++;
            }
            // 숲 안쪽은 격자 한 칸에 거의 한 그루씩 (길이 지나는 몫을 빼도 절반 넘게)
            float slots = Mathf.PI * coreR * coreR / (NestGrove.Spacing * NestGrove.Spacing);
            Assert.Greater(core, slots * 0.5f, "숲이 빼곡하지 않음");
            Assert.Less(items.Count, 6000, "나무가 너무 많음 (성능)");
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
