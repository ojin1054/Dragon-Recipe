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
    }
}
