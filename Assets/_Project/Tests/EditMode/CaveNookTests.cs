using DragonRecipe.Core;
using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>둥지 굴 안쪽 모양 (CaveNook): 벽 몸통 안에 들어가고, 달리는 길은 평평하고, 카메라가 지나는 천장은 넉넉하다</summary>
    public class CaveNookTests
    {
        const float Mouth = 12f;

        static CaveNook.Shape Home => CaveNook.HomeShape(CliffWall.HoleHalfWidth, CliffWall.HoleHeight, Mouth);

        [Test]
        public void HomeShell_StaysInsideTheHoleInTheWall()
        {
            var s = Home;
            for (float z = -s.back; z <= s.mouth; z += 0.5f)
            for (float a = 0f; a <= 1f; a += 0.005f)
            {
                var p = CaveNook.Point(s, a, z);
                Assert.Less(Mathf.Abs(p.x), CliffWall.HoleHalfWidth, $"벽 몸통을 뚫고 나감 (a={a}, z={z}, x={p.x})");
                Assert.Less(p.y, CliffWall.HoleHeight, $"천장이 벽 몸통을 뚫고 나감 (a={a}, z={z}, y={p.y})");
                Assert.GreaterOrEqual(p.y, 0f, $"바닥이 벽 몸통 아래로 내려감 (a={a}, z={z})");
                Assert.Greater(p.z, -CliffWall.CaveBack - CliffWall.HoleMargin, "안쪽 끝이 벽 몸통을 뚫고 나감");
            }
        }

        [Test]
        public void RunningStrip_IsFlat_AndCeilingLeavesRoomForTheCamera()
        {
            foreach (var s in new[] { Home, new CaveNook.Shape(NestBed.GrottoHalfWidth, NestBed.GrottoHeight, NestBed.GrottoBack, NestBed.GrottoMouth, 77) })
            {
                for (float z = -s.back + Mathf.Min(s.back * 0.6f, s.halfW) + 0.5f; z <= s.mouth - 7f; z += 0.5f) // 입구 7 m 안쪽은 천장이 낮아진다: 그때 카메라는 굴 깊숙이 뒤에 있다
                {
                    for (float xf = -0.35f; xf <= 0.35f; xf += 0.05f)
                    {
                        var floor = CaveNook.Point(s, CaveNook.FloorA(xf), z);
                        Assert.Less(floor.y, 0.02f, $"달리는 길 바닥이 솟음 (x={floor.x}, z={z}, y={floor.y})");
                    }
                    // 다 자란 드래곤을 따라오는 카메라: 드래곤 위 약 8.7 m
                    var top = CaveNook.Point(s, 0.25f, z);
                    Assert.Greater(top.y, 9.6f, $"천장 가운데가 너무 낮음 (z={z}, y={top.y})");
                }
                // 안쪽 끝은 막혀 있다
                var end = CaveNook.Point(s, 0.25f, -s.back);
                Assert.Less(end.y, s.height * 0.5f, "안쪽 끝이 둥글게 막히지 않음");
            }
        }

        [Test]
        public void NestBed_GrowsWithTheDragon_UpToMaxScale()
        {
            Assert.AreEqual(1f, NestBed.ScaleFor(1f), 1e-4f, "해츨링 둥지는 그대로");
            Assert.AreEqual(1.4f, NestBed.ScaleFor(1.5f), 1e-4f, "어린 용 둥지");
            Assert.Greater(NestBed.ScaleFor(2.2f), NestBed.ScaleFor(1.5f), "다 자란 용 둥지가 더 크다");
            Assert.LessOrEqual(NestBed.ScaleFor(2.2f), NestBed.MaxScale);
            Assert.AreEqual(NestBed.MaxScale, NestBed.ScaleFor(9f), 1e-4f, "아무리 커도 최대 배율까지");
            Assert.AreEqual(1f, NestBed.ScaleFor(0.5f), 1e-4f, "해츨링보다 작아지지 않는다");
        }

        [Test]
        public void GrownCaveNest_StaysInsideTheCaves()
        {
            float side = NestBed.CaveSideReach * NestBed.MaxScale;
            float back = NestBed.CaveReach * NestBed.MaxScale;
            foreach (var s in new[] { Home, new CaveNook.Shape(NestBed.GrottoHalfWidth, NestBed.GrottoHeight, NestBed.GrottoBack, NestBed.GrottoMouth, 77) })
            {
                Assert.Less(side, s.halfW, "다 자란 둥지의 짚이 굴 벽을 뚫는다");
                Assert.Less(back, s.back - 2.5f, "다 자란 둥지 뒤쪽 돌이 굴 안쪽 끝에 닿는다");
            }
        }
    }
}
