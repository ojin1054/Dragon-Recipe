using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 큰 수림: 나무가 빼곡히 들어찬 넓은 숲 한 곳 (R-395). 순수 계산이라 테스트할 수 있다.
    /// 나무 사이가 좁아 숲 위로 넘거나, 숲을 꿰뚫는 굽은 비행 길(나무가 없는 골)을 따라 낮게 날아 빠져나간다.
    /// 길은 큰 길목 쪽 가장자리에서 들어와 숲을 구불구불 가로질러 반대편으로 나가고, 가운데쯤에서 옆으로 갈라지는 샛길이 하나 있다.
    /// 맵에 산·언덕이 빼곡해서 모두 비켜 가는 빈 땅은 없다: 숲은 둘레의 언덕·바위·물을 끼고 그 사이를 채운다 (나무는 그런 자리를 비켜 선다).
    /// 자리는 고향에서 가까운 곳 가운데 나무 심을 땅이 넉넉하고, 비행 길이 산·절벽에 막히지 않는 곳으로 정한다 (언제나 같은 자리).
    /// 나무는 평지 풍경(<see cref="NestScatterLogic.Fill"/>)이 칸마다 촘촘한 격자로 심는다.
    /// </summary>
    public static class NestGrove
    {
        /// <summary>숲 반지름 (m). 가장자리는 들쭉날쭉하게 이만큼 안팎에서 끝난다</summary>
        public const float Radius = 260f;
        /// <summary>하늘을 덮는 거대 나무 사이 간격 (m, 벌집 격자 한 칸). 잎 덩어리 지름(25~38 m)보다 좁아 잎이 겹쳐 닫힌다</summary>
        public const float CanopySpacing = 17f;
        /// <summary>중간층 나무 격자 간격 (m)</summary>
        public const float UnderSpacing = 11f;
        /// <summary>비행 길 반폭 (m): 길 가운데 선에서 이 거리 안에는 줄기를 세우지 않는다</summary>
        public const float LaneHalfWidth = 14f;
        /// <summary>고향 구역 가운데에서 이만큼은 떨어진 곳에 둔다 (고향 맵 바로 옆을 덮지 않게)</summary>
        public const float MinHomeDistance = 600f;

        static bool _placed;
        static Vector3 _center;
        static List<List<Vector3>> _lanes;

        /// <summary>숲 가운데</summary>
        public static Vector3 Center
        {
            get
            {
                Ensure();
                return _center;
            }
        }

        /// <summary>비행 길들: 첫째가 숲을 가로지르는 큰 길, 둘째가 샛길 (점을 이은 꺾은선)</summary>
        public static IReadOnlyList<List<Vector3>> Lanes
        {
            get
            {
                Ensure();
                return _lanes;
            }
        }

        static void Ensure()
        {
            if (_placed) return;
            _placed = true;
            _center = FindSpot();
            _lanes = BuildLanes(_center);
        }

        /// <summary>숲 자리를 고를 때 나무 심을 수 있는 땅이 숲 넓이의 이만큼은 되어야 한다</summary>
        public const float MinOpen = 0.78f;

        /// <summary>
        /// 숲 자리 고르기: 맵을 성기게 훑어, 고향에서 가까운 자리부터 <see cref="SpotFree"/>를 만족하는 첫 자리
        /// (MinHomeDistance보다는 먼 곳)
        /// </summary>
        static Vector3 FindSpot()
        {
            var home = NestCatalog.Home.areaCenter;
            var spots = new List<(float d, Vector3 p)>();
            for (float x = -2800f; x <= 2200f; x += 100f)
            for (float z = -1000f; z <= 7600f; z += 100f)
            {
                var p = new Vector3(x, 0f, z);
                float d = (new Vector2(p.x - home.x, p.z - home.z)).magnitude;
                if (d >= MinHomeDistance) spots.Add((d, p));
            }
            spots.Sort((a, b) => a.d.CompareTo(b.d));
            foreach (var s in spots)
                if (SpotFree(s.p)) return s.p;
            return new Vector3(1600f, 0f, 1200f);
        }

        /// <summary>
        /// 이 자리에 숲을 둘 수 있는지: 숲 한가운데는 비워 둘 곳(둥지·마을·물·길목)과 지형에서 떨어져 있고,
        /// 숲 넓이의 MinOpen 넘게 나무를 심을 수 있으며, 비행 길(언덕은 넘어가도 된다)이 산·절벽·바위에 막히지 않는다.
        /// </summary>
        public static bool SpotFree(Vector3 p)
        {
            // 싼 검사부터: 숲 한가운데
            if (!NestPeaks.Clear(p, Radius * 0.5f, false)) return false;
            foreach (var k in NestPeaks.All)
                if (k.Distance(p) < Radius * 0.5f) return false;
            // 비행 길: 언덕 말고는 길(과 그 양옆)을 덮는 지형이 없다
            foreach (var lane in BuildLanes(p))
                for (int i = 0; i + 1 < lane.Count; i++)
                    for (float t = 0f; t < 1f; t += 0.25f)
                    {
                        var q = Vector3.Lerp(lane[i], lane[i + 1], t);
                        foreach (var k in NestPeaks.All)
                            if (k.kind != PeakKind.Hill && k.Distance(q) < k.radius * (NestPeaks.Reach(k.kind) - 1f) + LaneHalfWidth + 12f) return false;
                    }
            return OpenShare(p) >= MinOpen;
        }

        /// <summary>숲 넓이 가운데 나무를 심을 수 있는 땅(<see cref="NestScatterLogic.Blocked"/>가 아닌 곳)의 몫 0~1</summary>
        public static float OpenShare(Vector3 p) => OpenShare(p, Radius);

        /// <summary>반지름 radius 원 안에서 나무를 심을 수 있는 땅의 몫 0~1 (지역 경관 <see cref="NestWilds"/>도 쓴다)</summary>
        public static float OpenShare(Vector3 p, float radius)
        {
            int open = 0, all = 0;
            for (int ring = 1; ring <= 5; ring++)
            {
                float rr = radius * (ring - 0.5f) / 5f;
                int n = ring * 8;
                for (int i = 0; i < n; i++)
                {
                    float a = (i + 0.5f * ring) / n * Mathf.PI * 2f;
                    var q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rr;
                    all++; // 고리마다 점 수가 반지름에 비례해서 점 하나가 같은 넓이를 맡는다
                    if (!NestScatterLogic.Blocked(q, 4f)) open++;
                }
            }
            return all > 0 ? (float)open / all : 0f;
        }

        /// <summary>큰 길목에서 가장 가까운 점 (숲 길 입구를 그쪽으로 낸다)</summary>
        static Vector3 NearestRoutePoint(Vector3 c)
        {
            var main = NestCatalog.Main;
            var best = c + Vector3.forward * 1000f;
            float bestD = float.MaxValue;
            for (int i = 0; i + 1 < main.Count; i++)
            {
                Vector3 a = main[i].areaCenter, b = main[i + 1].areaCenter;
                var ab = new Vector3(b.x - a.x, 0f, b.z - a.z);
                float t = ab.sqrMagnitude > 1f ? Mathf.Clamp01(Vector3.Dot(new Vector3(c.x - a.x, 0f, c.z - a.z), ab) / ab.sqrMagnitude) : 0f;
                var q = new Vector3(a.x + ab.x * t, 0f, a.z + ab.z * t);
                float d = (q - new Vector3(c.x, 0f, c.z)).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = q;
                }
            }
            return best;
        }

        static List<List<Vector3>> BuildLanes(Vector3 c)
        {
            var toRoute = NearestRoutePoint(c) - c;
            toRoute.y = 0f;
            var inward = toRoute.sqrMagnitude > 1f ? -toRoute.normalized : Vector3.forward; // 입구에서 숲 안쪽으로
            var side = new Vector3(inward.z, 0f, -inward.x);
            float phase = (Mathf.Abs(c.x * 0.013f + c.z * 0.007f) % 1f) * Mathf.PI * 2f;

            // 큰 길: 입구(길목 쪽 가장자리 밖)에서 반대편 가장자리 밖까지 S자로 굽는다
            var main = new List<Vector3>();
            const int n = 14;
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n;
                float along = Mathf.Lerp(-Radius * 1.18f, Radius * 1.18f, t);
                // 숲 안에서만 크게 굽고 가장자리 밖은 곧게 뻗어 입구가 바깥에서 보인다
                float inside = Mathf.Sin(t * Mathf.PI);
                float sway = Radius * 0.34f * inside * Mathf.Sin(t * Mathf.PI * 2.2f + phase);
                main.Add(c + inward * along + side * sway);
            }

            // 샛길: 큰 길 가운데쯤에서 옆으로 갈라져 숲 밖으로 나간다
            var fork = new List<Vector3>();
            var from = main[n / 2];
            float dir = Vector3.Dot(from - c, side) > 0f ? -1f : 1f; // 큰 길이 치우친 반대쪽으로
            var outward = (side * dir + inward * 0.35f).normalized;
            var bendSide = new Vector3(outward.z, 0f, -outward.x);
            const int m = 7;
            float reach = Radius * 1.2f + (new Vector2(from.x - c.x, from.z - c.z)).magnitude; // 갈라진 자리가 가운데에서 비켜 있어도 숲 밖까지
            for (int i = 0; i <= m; i++)
            {
                float t = (float)i / m;
                fork.Add(from + outward * (reach * t) + bendSide * (Radius * 0.16f * Mathf.Sin(t * Mathf.PI)));
            }
            return new List<List<Vector3>> { main, fork };
        }

        /// <summary>숲이 얼마나 짙은지 0~1: 가운데는 1, 들쭉날쭉한 가장자리에서 0으로 떨어진다</summary>
        public static float Weight(Vector3 p)
        {
            var c = Center;
            float dx = p.x - c.x, dz = p.z - c.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d > Radius * 1.2f) return 0f;
            float wobble = RockMesh.Noise(new Vector3(Mathf.Atan2(dz, dx) * 1.7f, 3.1f, d * 0.004f)) * Radius * 0.14f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Radius * 0.84f, Radius * 1.02f, d + wobble));
        }

        /// <summary>숲 둘레 띠가 끝나는 거리 (m, 가운데부터): 숲이 들판에 덩그러니 놓이지 않게 이만큼까지 작은 숲 무리가 번진다</summary>
        public const float FringeReach = Radius * 2.1f;

        /// <summary>
        /// 숲 둘레 띠 0~1: 숲 가장자리 바깥으로 갈수록 옅어지고, 성긴 노이즈를 따라 무리 지어 짙어진다 (작은 숲·덤불 무리가 들판으로 번진 모습).
        /// 숲 안쪽(<see cref="Weight"/>가 짙은 곳)은 0
        /// </summary>
        public static float Fringe(Vector3 p)
        {
            var c = Center;
            float dx = p.x - c.x, dz = p.z - c.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d > FringeReach || d < Radius * 0.7f) return 0f;
            float fall = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Radius * 1.0f, FringeReach, d));
            float clump = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.15f, 0.35f, RockMesh.Noise(new Vector3(p.x * 0.011f, 4.3f, p.z * 0.011f))));
            return Mathf.Clamp01(fall * (0.25f + 0.75f * clump)) * (1f - Weight(p));
        }

        /// <summary>이 자리에서 가장 가까운 비행 길 가운데 선까지의 수평 거리 (m)</summary>
        public static float LaneDistance(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (var lane in Lanes)
                for (int i = 0; i + 1 < lane.Count; i++)
                    best = Mathf.Min(best, Segment(lane[i], lane[i + 1], p));
            return best;
        }

        /// <summary>비행 길 가운데 선에서 이 자리와 가장 가까운 점</summary>
        public static Vector3 NearestLanePoint(Vector3 p)
        {
            float best = float.MaxValue;
            var at = p;
            foreach (var lane in Lanes)
                for (int i = 0; i + 1 < lane.Count; i++)
                {
                    Vector3 a = lane[i], b = lane[i + 1];
                    float abx = b.x - a.x, abz = b.z - a.z, len2 = abx * abx + abz * abz;
                    float t = len2 > 0.001f ? Mathf.Clamp01(((p.x - a.x) * abx + (p.z - a.z) * abz) / len2) : 0f;
                    var q = new Vector3(a.x + abx * t, 0f, a.z + abz * t);
                    float d = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z);
                    if (d < best)
                    {
                        best = d;
                        at = q;
                    }
                }
            return at;
        }

        /// <summary>이 자리가 비행 길(가운데 선에서 LaneHalfWidth + margin 안)에 걸치는지</summary>
        public static bool InLane(Vector3 p, float margin = 0f)
        {
            var c = Center;
            float dx = p.x - c.x, dz = p.z - c.z, far = Radius * 1.35f + margin;
            if (dx * dx + dz * dz > far * far) return false;
            return LaneDistance(p) < LaneHalfWidth + margin;
        }

        static float Segment(Vector3 a, Vector3 b, Vector3 p)
        {
            float abx = b.x - a.x, abz = b.z - a.z;
            float len2 = abx * abx + abz * abz;
            float t = len2 > 0.001f ? Mathf.Clamp01(((p.x - a.x) * abx + (p.z - a.z) * abz) / len2) : 0f;
            float ex = p.x - (a.x + abx * t), ez = p.z - (a.z + abz * t);
            return Mathf.Sqrt(ex * ex + ez * ez);
        }
    }
}
