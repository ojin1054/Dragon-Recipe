using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 지역마다 하나씩 있는 대표 경관 (R-397). 고향 옆 대우림(<see cref="NestGrove"/>)처럼 먼 둥지마다 그 풍토다운 빽빽한 경관이 한 군데 있다.
    ///  · 안개 숲: 키 큰 침엽수가 빼곡한 안개 침엽수림. 군데군데 나무가 빠진 빈터가 있어 그 사이로 날 수 있다
    ///  · 거울 호수: 무리 지어 선 흰 자작나무 숲과 물가처럼 깔린 매끈한 바위·덤불
    ///  · 불꽃 봉우리: 잎이 거의 없는 검게 탄 고목 숲, 현무암 바위밭과 끝이 달아오른 바위 뿔
    ///  · 달빛 고원: 빛나는 큰 수정 기둥이 무리 지어 솟은 수정 숲과 창백한 나무
    ///  · 바위굴: 큰 이끼 바위 사이에 침엽수가 선 바위 숲
    /// 자리는 둥지 폭풍 띠 바로 바깥, 나무 심을 땅이 넉넉한 곳 가운데 둥지 구역에 가장 가까운 곳이다 (언제나 같은 자리).
    /// 순수 계산이라 테스트할 수 있다. 실제 배치는 평지 풍경(<see cref="NestScatterLogic.Fill"/>)이 칸마다 한다.
    /// </summary>
    public static class NestWilds
    {
        public class Wild
        {
            /// <summary>어느 둥지의 경관인지</summary>
            public string siteId;
            public NestBiome biome;
            public Vector3 center;
            /// <summary>경관 반지름 (m). 가장자리는 들쭉날쭉하다</summary>
            public float radius;

            /// <summary>둘레 띠가 끝나는 거리 (m, 가운데부터)</summary>
            public float FringeReach => radius * 1.8f;
        }

        /// <summary>경관 자리를 고를 때 나무 심을 수 있는 땅이 넓이의 이만큼은 되어야 한다</summary>
        public const float MinOpen = 0.7f;
        /// <summary>폭풍 띠 바깥 가장자리에서 경관 가운데까지 가장 먼 거리 (m)</summary>
        public const float MaxFromStorm = 1100f;

        static List<Wild> _all;

        /// <summary>모든 경관 (먼 둥지 순서. 자리를 못 찾은 둥지는 빠진다)</summary>
        public static IReadOnlyList<Wild> All => _all ??= Build();

        public static float RadiusOf(NestBiome biome) => biome switch
        {
            NestBiome.MistForest => 230f,
            NestBiome.MirrorLake => 200f,
            NestBiome.EmberPeak => 220f,
            NestBiome.MoonHighland => 210f,
            _ => 190f
        };

        public static Wild Of(string siteId)
        {
            foreach (var w in All)
                if (w.siteId == siteId) return w;
            return null;
        }

        static List<Wild> Build()
        {
            var list = new List<Wild>();
            foreach (var site in NestCatalog.All)
            {
                if (site.IsHome) continue;
                float r = RadiusOf(site.biome);
                var spot = FindSpot(site, r, list);
                if (spot.HasValue) list.Add(new Wild { siteId = site.id, biome = site.biome, center = spot.Value, radius = r });
            }
            return list;
        }

        /// <summary>폭풍 띠 바깥 고리를 성기게 훑어, 둥지 구역에 가까운 자리부터 <see cref="SpotFree"/>를 만족하는 첫 자리</summary>
        static Vector3? FindSpot(NestSite site, float r, List<Wild> placed)
        {
            float inner = site.StormOuter + r * 0.4f, outer = site.StormOuter + MaxFromStorm;
            var spots = new List<(float d, Vector3 p)>();
            var c = site.areaCenter;
            float span = outer + Mathf.Max(site.areaSize.x, site.areaSize.y);
            for (float x = c.x - span; x <= c.x + span; x += 80f)
            for (float z = c.z - span; z <= c.z + span; z += 80f)
            {
                var p = new Vector3(x, 0f, z);
                float d = site.FlatDistanceToArea(p);
                if (d >= inner && d <= outer) spots.Add((d, p));
            }
            spots.Sort((a, b) => a.d.CompareTo(b.d));
            foreach (var s in spots)
                if (SpotFree(s.p, r, placed))
                    return s.p;
            return null;
        }

        /// <summary>
        /// 이 자리에 경관을 둘 수 있는지: 한가운데가 지형·비워 둘 곳에서 떨어져 있고, 대우림·다른 경관과 겹치지 않으며,
        /// 넓이의 MinOpen 넘게 나무를 심을 수 있다
        /// </summary>
        public static bool SpotFree(Vector3 p, float r, IReadOnlyList<Wild> placed)
        {
            if (!NestPeaks.Clear(p, r * 0.4f, false)) return false;
            foreach (var k in NestPeaks.All)
                if (k.Distance(p) < r * 0.4f) return false;
            if (NestScatterLogic.Blocked(p, r * 0.3f)) return false;
            var g = NestGrove.Center;
            if (Flat(p, g) < NestGrove.FringeReach + r * 1.2f) return false;
            foreach (var w in placed)
                if (Flat(p, w.center) < w.FringeReach + r * 1.2f) return false;
            return NestGrove.OpenShare(p, r) >= MinOpen;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>경관이 얼마나 짙은지 0~1: 가운데는 1, 들쭉날쭉한 가장자리에서 0으로 떨어진다</summary>
        public static float Weight(Wild w, Vector3 p)
        {
            float dx = p.x - w.center.x, dz = p.z - w.center.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz), r = w.radius;
            if (d > r * 1.2f) return 0f;
            float wobble = RockMesh.Noise(new Vector3(Mathf.Atan2(dz, dx) * 1.7f + w.center.x * 0.001f, 5.3f, d * 0.004f)) * r * 0.16f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r * 0.8f, r * 1.02f, d + wobble));
        }

        /// <summary>둘레 띠 0~1: 경관 가장자리 바깥으로 갈수록 옅어지고, 성긴 노이즈를 따라 무리 지어 짙어진다. 안쪽은 0</summary>
        public static float Fringe(Wild w, Vector3 p)
        {
            float dx = p.x - w.center.x, dz = p.z - w.center.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz), r = w.radius;
            if (d > w.FringeReach || d < r * 0.7f) return 0f;
            float fall = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r, w.FringeReach, d));
            float clump = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.15f, 0.35f, RockMesh.Noise(new Vector3(p.x * 0.012f, 9.1f, p.z * 0.012f))));
            return Mathf.Clamp01(fall * (0.25f + 0.75f * clump)) * (1f - Weight(w, p));
        }

        /// <summary>어느 경관이든 가장 짙은 값 (평지 일반 나무가 경관 안에 겹쳐 서지 않게)</summary>
        public static float WeightAt(Vector3 p)
        {
            float best = 0f;
            foreach (var w in All) best = Mathf.Max(best, Weight(w, p));
            return best;
        }
    }
}
