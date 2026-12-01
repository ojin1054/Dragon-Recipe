using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class NestTerrainTests
    {
        static readonly Vector3 From = new Vector3(0f, 0f, 200f), To = new Vector3(-700f, 0f, 1100f);

        [Test]
        public void FartherNests_GetHarderTerrain()
        {
            Assert.Greater(NestTerrain.Bends(4), NestTerrain.Bends(1), "멀수록 더 많이 꺾인다");
            Assert.Greater(NestTerrain.WallHeight(4), NestTerrain.WallHeight(1), "멀수록 절벽이 높다");
            Assert.Less(NestTerrain.HalfWidth(4), NestTerrain.HalfWidth(1), "멀수록 좁다");
            Assert.Greater(NestTerrain.Hills(4), NestTerrain.Hills(1), "멀수록 언덕이 많다");
            Assert.GreaterOrEqual(NestTerrain.HalfWidth(6), 24f, "지나갈 수 없을 만큼 좁아지지는 않는다");
        }

        [Test]
        public void CanyonPath_ZigZags_BetweenTheNests()
        {
            var path = NestTerrain.CanyonPath(From, To, 2);
            Assert.AreEqual(NestTerrain.Bends(2) + 1, path.Count);
            Vector3 dir = (To - From).normalized;
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            Assert.AreEqual(0f, Vector3.Dot(path[0] - From, side), 0.01f, "들어가는 곳은 길 위");
            Assert.AreEqual(0f, Vector3.Dot(path[path.Count - 1] - From, side), 0.01f, "나오는 곳도 길 위");
            for (int i = 1; i < path.Count - 2; i++)
            {
                float a = Vector3.Dot(path[i] - From, side), b = Vector3.Dot(path[i + 1] - From, side);
                Assert.Less(a * b, 0f, "좌우로 번갈아 꺾인다");
                Assert.AreEqual(NestTerrain.Sway(2), Mathf.Abs(a), 0.01f);
            }
            float total = (To - From).magnitude;
            foreach (var p in path)
            {
                float t = Vector3.Dot(p - From, dir) / total;
                Assert.GreaterOrEqual(t, NestTerrain.CanyonFrom - 0.001f);
                Assert.LessOrEqual(t, NestTerrain.CanyonTo + 0.001f);
            }
        }

        [Test]
        public void DistanceToPath_IsZeroOnThePath()
        {
            var path = NestTerrain.CanyonPath(From, To, 1);
            Assert.AreEqual(0f, NestTerrain.DistanceToPath(path, (path[0] + path[1]) * 0.5f), 0.01f);
            Assert.Greater(NestTerrain.DistanceToPath(path, From), 100f, "고향 둘레는 협곡에서 멀다 (평지)");
        }
    }
}
