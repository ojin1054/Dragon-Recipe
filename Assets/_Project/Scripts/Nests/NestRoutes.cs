using System.Collections;
using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>둥지 사이 길목의 한 자리: 작은 숲·바위와 야생 동물 무리가 산다</summary>
    public struct RouteStop
    {
        public Vector3 position;
        /// <summary>떠나온 둥지 쪽 (가까운 순서가 아님: 고향 쪽이 from)</summary>
        public NestSite from, to;
        /// <summary>from(0) → to(1) 사이 어디쯤인지</summary>
        public float t;
    }

    /// <summary>길목 규칙 (순수 계산 → 테스트 가능)</summary>
    public static class NestRouteLogic
    {
        /// <summary>고향 먹이 구역을 비켜 가는 거리 (구역 가운데부터)</summary>
        public const float HomeClear = 240f;
        /// <summary>폭풍 띠 바깥으로 더 띄우는 거리</summary>
        public const float StormClear = 40f;
        /// <summary>길목 자리 사이 거리</summary>
        public const float Spacing = 110f;
        /// <summary>길 옆으로 흩어지는 폭</summary>
        public const float Lateral = 45f;

        /// <summary>이 둥지 구역을 비켜 가는 거리 (구역 가운데부터)</summary>
        public static float ClearRadius(NestSite s) => s.IsHome ? HomeClear : (s.HasStorm ? s.StormOuter : s.stormInner) + StormClear;

        /// <summary>
        /// 둥지를 멀기 순서(tier)대로 이은 길목마다 Spacing 간격으로 자리를 놓는다.
        /// 구역 안·폭풍 띠 안에는 놓지 않는다 (거기는 둥지 구역의 동물이 산다)
        /// </summary>
        public static List<RouteStop> Stops(IReadOnlyList<NestSite> all = null, int seed = 1234)
        {
            // 큰 길의 둥지만 멀기 순서로 잇는다 (곁가지 둥지로 가는 길목은 없다)
            var order = new List<NestSite>();
            foreach (var s in all ?? NestCatalog.All)
                if (!s.side) order.Add(s);
            all ??= NestCatalog.All;
            order.Sort((a, b) => a.tier.CompareTo(b.tier));
            var rng = new System.Random(seed);
            var stops = new List<RouteStop>();
            for (int i = 0; i + 1 < order.Count; i++)
            {
                var a = order[i];
                var b = order[i + 1];
                var from = new Vector3(a.areaCenter.x, 0f, a.areaCenter.z);
                var to = new Vector3(b.areaCenter.x, 0f, b.areaCenter.z);
                var dir = to - from;
                float len = dir.magnitude;
                if (len < 1f) continue;
                dir /= len;
                var side = new Vector3(dir.z, 0f, -dir.x);
                // 구역·폭풍에서 Margin만큼 띄운 구간에 고르게 (짧은 길목에도 두 자리는 놓이게)
                float start = ClearRadius(a) + Margin, end = len - ClearRadius(b) - Margin;
                if (end < start) continue;
                int count = Mathf.Max(2, Mathf.FloorToInt((end - start) / Spacing) + 1);
                for (int k = 0; k < count; k++)
                {
                    float d = Mathf.Lerp(start, end, k / (count - 1f));
                    float lateral = ((float)rng.NextDouble() * 2f - 1f) * Lateral;
                    var p = from + dir * d + side * lateral;
                    if (!IsFree(p, all, Margin)) p = from + dir * d; // 옆으로 비켜서 구역에 닿으면 길 한가운데에
                    if (!IsFree(p, all, Margin)) continue;
                    stops.Add(new RouteStop { position = p, from = a, to = b, t = Mathf.InverseLerp(0f, len, d) });
                }
            }
            return stops;
        }

        /// <summary>길목 자리를 구역·폭풍에서 더 띄우는 거리: 무리가 도망쳐 벗어날 수 있는 만큼 (반지름 x 목줄)</summary>
        public const float Margin = 14f * PreySpawner.RoamLeash;

        /// <summary>어느 둥지 구역에도, 폭풍 띠에도 들지 않는 자리인지 (margin만큼 더 떨어져서)</summary>
        public static bool IsFree(Vector3 p, IReadOnlyList<NestSite> all = null, float margin = 0f)
        {
            foreach (var s in all ?? NestCatalog.All)
                if (s.FlatDistanceToArea(p) < ClearRadius(s) + margin - 1f) return false;
            return true;
        }

        /// <summary>
        /// 이 자리에 사는 동물 비율: 두 둥지의 동물을 가까운 쪽 위주로 섞는다.
        /// 고향은 동물 목록이 없어서 흔한 동물(토끼·사슴·멧돼지)로 친다
        /// </summary>
        public static Dictionary<string, float> FoodsAt(RouteStop stop)
        {
            var w = new Dictionary<string, float>();
            void Add(NestSite s, float k)
            {
                if (k <= 0f) return;
                var foods = s.foods != null && s.foods.Length > 0 ? s.foods : HomeFoods;
                foreach (var f in foods)
                {
                    w.TryGetValue(f.id, out var v);
                    w[f.id] = v + f.weight * k;
                }
            }
            Add(stop.from, 1f - stop.t);
            Add(stop.to, stop.t);
            return w;
        }

        static readonly NestFood[] HomeFoods =
        {
            new NestFood("rabbit", 2f), new NestFood("deer", 2f), new NestFood("boar", 1.5f)
        };
    }

    /// <summary>
    /// 둥지 사이 길목의 야생 동물 무리. 길목 자리마다 한 무리가 산다 (나무·바위 같은 풍경은 NestScatter가 평지 전체에 깐다).
    /// 길목 동물은 둥지 구역의 동물 수와 따로 세고, 잡히면 같은 자리에 다시 나온다. 드래곤이 멀면 쉰다.
    /// NestWorld가 비행 씬에서 붙인다.
    /// </summary>
    public class NestRoutes : MonoBehaviour
    {
        /// <summary>한 자리의 무리 수 (길 양옆으로 흩어져 산다)</summary>
        public const int HerdsPerStop = 2;
        /// <summary>둘째 무리부터 자리에서 이만큼까지 떨어져 산다 (m)</summary>
        public const float HerdSpread = 55f;
        /// <summary>무리가 머무는 반지름</summary>
        public const float HerdRadius = 14f; // NestRouteLogic.Margin과 맞춘다

        FlightSession _session;
        readonly List<RouteStop> _stops = new List<RouteStop>();

        public IReadOnlyList<RouteStop> Stops => _stops;
        public int SpawnedPrey { get; private set; }

        /// <summary>길목 자리를 정한다. 동물은 먹이가 놓인 다음에 넣는다</summary>
        public void Setup(FlightSession session)
        {
            _session = session;
            _stops.AddRange(NestRouteLogic.Stops());
        }

        IEnumerator Start()
        {
            // 먹이 생성기가 제 야생 동물을 다 놓은 뒤에 (길목 동물이 그 수에 섞이지 않게)
            yield return null;
            yield return null;
            SpawnHerds();
        }

        void SpawnHerds()
        {
            var spawner = _session ? _session.spawner : null;
            if (!spawner || spawner.foods == null) return;
            var byId = new Dictionary<string, FoodData>();
            foreach (var f in spawner.foods)
                // 길목엔 연못이 없다. 가축 전용 동물(소·들소·달사슴)은 제 둥지(달빛 고원 등)에서만 야생으로 나온다
                if (f && f.spawnWeight > 0f && HabitatRules.Resolve(f) != Habitat.Water) byId[f.id] = f;
            var rng = new System.Random(777);
            foreach (var stop in _stops)
            {
                var weights = NestRouteLogic.FoodsAt(stop);
                for (int h = 0; h < HerdsPerStop; h++)
                {
                    var food = Pick(weights, byId, rng);
                    if (!food) continue;
                    int size = Mathf.Clamp(rng.Next(food.herdMin, Mathf.Max(food.herdMin, food.herdMax) + 1), 3, 5);
                    // 첫 무리는 자리 한가운데, 나머지는 둘레로 흩어진다 (구역·폭풍·고향 물에 닿으면 가운데로)
                    var at = stop.position;
                    if (h > 0)
                    {
                        float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = HerdSpread * (0.5f + 0.5f * (float)rng.NextDouble());
                        var off = stop.position + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        if (NestRouteLogic.IsFree(off, null, NestRouteLogic.Margin * 0.5f) && !NestRivers.NearHomeWater(off, HerdRadius)
                            && !NestPeaks.Contains(off, HerdRadius)) at = off;
                    }
                    int herd = spawner.NewHerdId();
                    for (int k = 0; k < size; k++)
                        if (spawner.SpawnRoaming(food, at, HerdRadius, herd)) SpawnedPrey++;
                }
            }
        }

        static FoodData Pick(Dictionary<string, float> weights, Dictionary<string, FoodData> byId, System.Random rng)
        {
            float total = 0f;
            foreach (var kv in weights)
                if (byId.ContainsKey(kv.Key)) total += kv.Value;
            if (total <= 0f) return null;
            float r = (float)rng.NextDouble() * total;
            FoodData last = null;
            foreach (var kv in weights)
            {
                if (!byId.TryGetValue(kv.Key, out var f)) continue;
                last = f;
                r -= kv.Value;
                if (r <= 0f) return f;
            }
            return last;
        }
    }
}
