using System.Collections.Generic;
using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>한 둥지 구역 안의 마을 또는 부락 하나 (순수 데이터)</summary>
    public readonly struct Settlement
    {
        /// <summary>본 마을 자리 (부락이면 딸린 마을)</summary>
        public readonly VillageSite site;
        /// <summary>부락 번호 (본 마을이면 -1)</summary>
        public readonly int hamlet;
        /// <summary>가운데 (월드, y = 0)</summary>
        public readonly Vector3 center;
        /// <summary>집과 울타리가 차지하는 반지름 (m)</summary>
        public readonly float radius;

        public Settlement(VillageSite site, int hamlet, Vector3 center, float radius)
        {
            this.site = site;
            this.hamlet = hamlet;
            this.center = center;
            this.radius = radius;
        }

        public Tribe Tribe => site.tribe;
        public bool IsHamlet => hamlet >= 0;
        public string Name => IsHamlet ? site.name + "_Hamlet" + hamlet : site.name;
    }

    /// <summary>
    /// 길 하나 (R-403). 같은 종족 마을 ↔ 부락을 잇는 종족 길, 또는 이웃한 두 종족 마을을 잇는 경계 길.
    /// 경계 길은 가운데(borderAt)까지 앞 종족이, 그 너머는 뒤 종족이 닦는다.
    /// </summary>
    public class TribeRoad
    {
        public Tribe tribe;
        /// <summary>경계 길이면 건너편 종족 (아니면 tribe와 같다)</summary>
        public Tribe other;
        public bool border;
        /// <summary>그 구역 Settlements 목록의 번호 (from → to 방향으로 points가 놓인다)</summary>
        public int from, to;
        /// <summary>길 가운데 선 (y = 0, 약 Step 간격)</summary>
        public readonly List<Vector3> points = new List<Vector3>();
        /// <summary>points[i]까지 걸어온 거리</summary>
        public readonly List<float> distances = new List<float>();
        /// <summary>경계 길: 앞 종족이 닦은 데까지의 거리</summary>
        public float borderAt;
        /// <summary>대략의 범위 (빨리 거르기용)</summary>
        public Vector2 min, max;

        public float Length => distances.Count > 0 ? distances[distances.Count - 1] : 0f;

        /// <summary>그 거리에 있는 길 위 자리 (0 = from 끝, Length = to 끝)</summary>
        public Vector3 At(float distance) => At(distance, out _);

        /// <summary>그 거리에 있는 길 위 자리와 길 방향 (from → to)</summary>
        public Vector3 At(float distance, out Vector3 dir)
        {
            dir = Vector3.forward;
            if (points.Count == 0) return Vector3.zero;
            if (points.Count == 1) return points[0];
            distance = Mathf.Clamp(distance, 0f, Length);
            int lo = 0, hi = distances.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (distances[mid] <= distance) lo = mid;
                else hi = mid;
            }
            Vector3 a = points[lo], b = points[hi];
            float seg = distances[hi] - distances[lo];
            dir = seg > 1e-4f ? (b - a) / seg : Vector3.forward;
            float t = seg > 1e-4f ? (distance - distances[lo]) / seg : 0f;
            return Vector3.Lerp(a, b, t);
        }

        /// <summary>그 거리에서 길을 닦은 종족 (경계 길은 가운데에서 바뀐다)</summary>
        public Tribe PavedBy(float distance) => border && distance > borderAt ? other : tribe;

        /// <summary>점에서 길 가운데 선까지의 수평 거리</summary>
        public float DistanceTo(Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < points.Count; i++)
                best = Mathf.Min(best, TribeRoutes.SegmentDistance(points[i], points[i + 1], p));
            return best;
        }
    }

    /// <summary>
    /// 종족 마을의 부락과 길 (R-403, 순수 계산 → 테스트 가능).
    /// - 마을마다 같은 종족 부락이 수도 3 · 마을 2 · 전초기지 1개씩 딸려, 본 마을에서 약 160~210m 떨어져 선다 (R-409).
    ///   폭풍 띠 안쪽, 사냥 구역 밖, 둥지 바위산·물·다른 마을을 피하고, 서로 고르게 벌어지게 고른다.
    /// - 종족 길: 본 마을 광장 가장자리 → 부락. 경계 길: 같은 구역의 다른 종족 마을끼리 (이동 무리·원정 군대가 다닌다).
    /// - 길은 곧지 않고 완만하게 굽는다 (시드 고정이라 같은 구역은 늘 같은 길).
    /// 풍경 비우기(NestScatter·NestWorld), 산 놓기(NestPeaks), 마을 세우기(TribeWorld)가 같이 쓴다.
    /// </summary>
    public static class TribeRoutes
    {
        /// <summary>부락이 차지하는 반지름 (울타리까지 + 여유)</summary>
        public const float HamletRadius = 24f;
        /// <summary>길 가운데 선 점 간격 (m)</summary>
        public const float Step = 3f;
        /// <summary>길 폭의 절반 (m). 풍경은 이보다 RoadClear만큼 더 비켜 놓는다</summary>
        public const float RoadHalfWidth = 2.6f;
        public const float RoadClear = 6f;
        /// <summary>길이 마을 가운데에서 시작하는 거리 (광장 가장자리)</summary>
        public const float PlazaEdge = 10f;

        /// <summary>마을 크기별 부락 수와 본 마을에서 떨어진 거리</summary>
        public static int HamletCount(VillageKind kind) => kind == VillageKind.Capital ? 3 : kind == VillageKind.Village ? 2 : kind == VillageKind.Outpost ? 1 : 0;
        /// <summary>
        /// 부락이 본 마을에서 떨어지고 싶은 거리 (R-409: 성 바로 옆이 아니라 들판 너머로, 112·100·88 → 210·185·160).
        /// 그 거리에 자리가 없으면 HamletMinDistance까지 조금씩 당겨 다시 본다
        /// </summary>
        public static float HamletDistance(VillageKind kind) => kind == VillageKind.Capital ? 210f : kind == VillageKind.Village ? 185f : 160f;
        /// <summary>자리가 없을 때 당겨 올 수 있는 가장 가까운 거리: 본 마을 성벽에서 부락 울타리까지 최소 70m는 벌어진다</summary>
        public static float HamletMinDistance(VillageKind kind) => SettlementRadius(kind) + HamletRadius + 70f;

        /// <summary>마을 크기별 반지름 (TribeWorld가 쓰는 집 고리 기준, 울타리까지)</summary>
        public static float SettlementRadius(VillageKind kind) => kind == VillageKind.Capital ? 64f : kind == VillageKind.Village ? 51f : kind == VillageKind.Outpost ? 39f : 20f;

        static readonly Dictionary<string, List<Settlement>> _settlements = new Dictionary<string, List<Settlement>>();
        static readonly Dictionary<string, List<TribeRoad>> _roads = new Dictionary<string, List<TribeRoad>>();
        static List<TribeRoad> _allRoads;
        static List<Settlement> _allSettlements;

        /// <summary>그 둥지 구역의 마을과 부락 (본 마을 순서대로, 각 본 마을 바로 뒤에 그 부락들)</summary>
        public static List<Settlement> Settlements(string nestId)
        {
            if (_settlements.TryGetValue(nestId ?? "", out var cached)) return cached;
            var list = new List<Settlement>();
            var mains = TribeLands.In(nestId);
            var nest = NestCatalog.Find(nestId);
            var placed = new List<Settlement>();
            foreach (var v in mains)
                placed.Add(new Settlement(v, -1, TribeLands.CenterOf(v), SettlementRadius(v.kind)));
            foreach (var main in new List<Settlement>(placed))
            {
                list.Add(main);
                foreach (var h in PlaceHamlets(main, nest, placed))
                {
                    list.Add(h);
                    placed.Add(h);
                }
            }
            _settlements[nestId ?? ""] = list;
            return list;
        }

        /// <summary>모든 둥지 구역의 마을과 부락</summary>
        public static List<Settlement> AllSettlements
        {
            get
            {
                if (_allSettlements != null) return _allSettlements;
                _allSettlements = new List<Settlement>();
                foreach (var n in NestIds()) _allSettlements.AddRange(Settlements(n));
                return _allSettlements;
            }
        }

        static IEnumerable<string> NestIds()
        {
            var seen = new HashSet<string>();
            foreach (var v in TribeLands.Sites)
                if (seen.Add(v.nestId)) yield return v.nestId;
        }

        /// <summary>
        /// 본 마을 둘레에서 부락 자리를 고른다: 36방향 후보 중 쓸 수 있는 곳에서,
        /// 이미 고른 부락·경계 길 방향과 가장 많이 벌어지는 곳부터 (같은 각이면 사냥 구역 가운데 쪽)
        /// </summary>
        static List<Settlement> PlaceHamlets(Settlement main, NestSite nest, List<Settlement> placed)
        {
            var result = new List<Settlement>();
            int want = HamletCount(main.site.kind);
            if (want <= 0) return result;
            float dist = HamletDistance(main.site.kind);
            var taken = new List<float>();
            // 같은 구역 다른 마을 쪽(경계 길이 나갈 방향)은 비워 둔다
            foreach (var o in placed)
                if (!o.IsHamlet && o.site.name != main.site.name)
                    taken.Add(Mathf.Atan2(o.center.z - main.center.z, o.center.x - main.center.x));
            int fixedTaken = taken.Count;
            Vector3 inward = nest != null ? nest.areaCenter - main.center : Vector3.zero;
            inward.y = 0f;
            float inwardAng = inward.sqrMagnitude > 1f ? Mathf.Atan2(inward.z, inward.x) : 0f;
            const int Candidates = 36;
            float minDist = Mathf.Min(dist, HamletMinDistance(main.site.kind));
            for (int k = 0; k < want; k++)
            {
                float bestScore = float.MinValue, bestAng = 0f;
                Vector3 bestAt = default;
                for (int i = 0; i < Candidates; i++)
                {
                    float ang = i / (float)Candidates * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    // 그 방향에서 놓을 수 있는 가장 먼 자리 (바라는 거리부터 10m씩 당긴다)
                    float d = dist;
                    while (d > minDist && !HamletFree(main.center + dir * d, main, nest, placed, result)) d -= 10f;
                    d = Mathf.Max(d, minDist);
                    var at = main.center + dir * d;
                    if (!HamletFree(at, main, nest, placed, result)) continue;
                    float gap = Mathf.PI;
                    for (int t = 0; t < taken.Count; t++)
                    {
                        float g = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, taken[t] * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                        // 경계 길 방향은 조금 덜 엄하게 (60°만 비켜도 된다)
                        if (t < fixedTaken) g = Mathf.Min(Mathf.PI, g + Mathf.PI * 0.25f);
                        gap = Mathf.Min(gap, g);
                    }
                    float toward = Mathf.Cos(ang - inwardAng); // 사냥 구역 쪽이면 조금 더 좋게
                    // 멀리 놓일수록 좋게 (가까이 당겨진 자리는 다른 방향이 다 막혔을 때만)
                    float score = gap + toward * 0.15f + (d - minDist) / Mathf.Max(1f, dist - minDist) * 0.6f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestAng = ang;
                        bestAt = at;
                    }
                }
                if (bestScore == float.MinValue) break; // 더 놓을 자리가 없다
                taken.Add(bestAng);
                result.Add(new Settlement(main.site, result.Count, bestAt, HamletRadius));
            }
            return result;
        }

        /// <summary>부락을 그 자리에 놓아도 되는지</summary>
        public static bool HamletFree(Vector3 at, Settlement main, NestSite nest, List<Settlement> placed, List<Settlement> mine)
        {
            if (nest != null)
            {
                // 폭풍 띠 안쪽에 울타리까지 들어가게
                if (!nest.IsHome && nest.FlatDistanceToArea(at) + HamletRadius + 8f > nest.stormInner) return false;
                // 사냥 구역(동물이 사는 네모) 밖. 먼 둥지는 마을이 이미 구역 가장자리에 있어 안쪽 3/4만 비운다
                float keep = nest.IsHome ? 0.5f : 0.375f;
                float hx = nest.areaSize.x * keep, hz = nest.areaSize.y * keep;
                if (Mathf.Abs(at.x - nest.areaCenter.x) < hx + 6f && Mathf.Abs(at.z - nest.areaCenter.z) < hz + 6f) return false;
                // 둥지 바위산
                if (nest.FlatDistance(at) < 110f) return false;
                if (nest.IsHome)
                {
                    if (NestRivers.NearHomeWater(at, HamletRadius + 10f)) return false;
                    if (at.z < NestScatterLogic.CliffZ + 60f) return false; // 둥지 절벽 쪽
                }
            }
            foreach (var o in placed)
            {
                // 딸린 본 마을은 제 성벽에서 조금만 떨어지면 되고, 다른 마을은 넉넉히 비킨다
                bool own = !o.IsHamlet && o.site.name == main.site.name;
                float need = own ? o.radius + HamletRadius + 10f
                    : o.IsHamlet ? HamletRadius * 2f + 30f : TribeLands.VillageRadius + HamletRadius + 26f;
                if (Flat(o.center, at) < need) return false;
            }
            foreach (var o in mine)
                if (Flat(o.center, at) < HamletRadius * 2f + 30f) return false;
            return true;
        }

        // ───────── 길 ─────────

        /// <summary>그 둥지 구역의 길: 마을마다 부락으로 가는 종족 길, 그리고 다른 종족 마을끼리의 경계 길</summary>
        public static List<TribeRoad> Roads(string nestId)
        {
            if (_roads.TryGetValue(nestId ?? "", out var cached)) return cached;
            var roads = new List<TribeRoad>();
            var list = Settlements(nestId);
            int seed = 7;
            foreach (char ch in nestId ?? "") seed = seed * 31 + ch;
            for (int i = 0; i < list.Count; i++)
            {
                if (!list[i].IsHamlet) continue;
                int main = MainOf(list, i);
                if (main < 0) continue;
                roads.Add(Build(list, main, i, false, seed + i * 17));
            }
            for (int i = 0; i < list.Count; i++)
            for (int j = i + 1; j < list.Count; j++)
            {
                if (list[i].IsHamlet || list[j].IsHamlet || list[i].Tribe == list[j].Tribe) continue;
                roads.Add(Build(list, i, j, true, seed + i * 101 + j * 13));
            }
            _roads[nestId ?? ""] = roads;
            return roads;
        }

        /// <summary>모든 구역의 길</summary>
        public static List<TribeRoad> AllRoads
        {
            get
            {
                if (_allRoads != null) return _allRoads;
                _allRoads = new List<TribeRoad>();
                foreach (var n in NestIds()) _allRoads.AddRange(Roads(n));
                return _allRoads;
            }
        }

        /// <summary>부락 i가 딸린 본 마을 번호</summary>
        public static int MainOf(List<Settlement> list, int i)
        {
            for (int k = 0; k < list.Count; k++)
                if (!list[k].IsHamlet && list[k].site.name == list[i].site.name) return k;
            return -1;
        }

        static TribeRoad Build(List<Settlement> list, int from, int to, bool border, int seed)
        {
            var a = list[from];
            var b = list[to];
            var road = new TribeRoad { tribe = a.Tribe, other = b.Tribe, border = border, from = from, to = to };
            Vector3 axis = b.center - a.center;
            axis.y = 0f;
            float span = axis.magnitude;
            Vector3 dir = span > 1e-3f ? axis / span : Vector3.forward;
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            // 양 끝: 본 마을은 광장 가장자리, 부락은 가운데 앞까지
            float startOff = a.IsHamlet ? 5f : PlazaEdge;
            float endOff = b.IsHamlet ? 5f : PlazaEdge;
            Vector3 start = a.center + dir * startOff, end = b.center - dir * endOff;
            float len = Mathf.Max(1f, span - startOff - endOff);
            var rng = new System.Random(seed);
            float sway = Mathf.Min(len * 0.12f, 38f) * (rng.NextDouble() < 0.5 ? -1f : 1f);
            float wiggle = Mathf.Min(len * 0.03f, 7f);
            float wigglePhase = (float)rng.NextDouble() * Mathf.PI * 2f;
            float wiggleFreq = 2f + (float)rng.NextDouble() * 1.5f;
            int n = Mathf.Max(2, Mathf.CeilToInt(len / Step));
            for (int k = 0; k <= n; k++)
            {
                float t = k / (float)n;
                // 양 끝은 마을을 똑바로 나서고, 가운데로 갈수록 크게 굽는다
                float bend = Mathf.Sin(t * Mathf.PI);
                float off = sway * bend + wiggle * bend * Mathf.Sin(t * Mathf.PI * wiggleFreq + wigglePhase);
                road.points.Add(Vector3.Lerp(start, end, t) + side * off);
            }
            float sum = 0f;
            road.min = new Vector2(float.MaxValue, float.MaxValue);
            road.max = new Vector2(float.MinValue, float.MinValue);
            for (int k = 0; k < road.points.Count; k++)
            {
                if (k > 0) sum += Flat(road.points[k - 1], road.points[k]);
                road.distances.Add(sum);
                var p = road.points[k];
                road.min = Vector2.Min(road.min, new Vector2(p.x, p.z));
                road.max = Vector2.Max(road.max, new Vector2(p.x, p.z));
            }
            // 경계 길은 두 마을 성벽 사이 한가운데에서 닦는 종족이 바뀐다
            road.borderAt = border ? (sum + (a.radius - startOff) - (b.radius - endOff)) * 0.5f : sum;
            return road;
        }

        /// <summary>이 자리가 어느 마을·부락 안(울타리 + margin)인지</summary>
        public static bool InSettlement(Vector3 p, float margin = 0f)
        {
            foreach (var s in AllSettlements)
            {
                float r = (s.IsHamlet ? HamletRadius : TribeLands.VillageRadius) + margin;
                float dx = p.x - s.center.x, dz = p.z - s.center.z;
                if (dx * dx + dz * dz <= r * r) return true;
            }
            return false;
        }

        /// <summary>이 자리가 종족 길 위나 길가(margin 안)인지</summary>
        public static bool NearRoad(Vector3 p, float margin = 0f)
        {
            float reach = RoadHalfWidth + margin;
            foreach (var r in AllRoads)
            {
                if (p.x < r.min.x - reach || p.x > r.max.x + reach || p.z < r.min.y - reach || p.z > r.max.y + reach) continue;
                for (int i = 0; i + 1 < r.points.Count; i++)
                    if (SegmentDistance(r.points[i], r.points[i + 1], p) <= reach) return true;
            }
            return false;
        }

        /// <summary>마을·부락·길을 다 비워야 하는 자리인지 (평지 풍경용)</summary>
        public static bool Occupied(Vector3 p, float margin = 0f) => InSettlement(p, margin) || NearRoad(p, RoadClear + margin);

        public static float SegmentDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            float abx = b.x - a.x, abz = b.z - a.z;
            float len2 = abx * abx + abz * abz;
            float t = len2 > 1e-6f ? Mathf.Clamp01(((p.x - a.x) * abx + (p.z - a.z) * abz) / len2) : 0f;
            float dx = p.x - (a.x + abx * t), dz = p.z - (a.z + abz * t);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
