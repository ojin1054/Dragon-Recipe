using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>떠도는 무리 규칙 (순수 계산 → 테스트 가능)</summary>
    public static class NestWanderLogic
    {
        /// <summary>드래곤 둘레에 늘 깔려 있는 무리 수 (업그레이드 배율 전)</summary>
        public const int Herds = 30;
        /// <summary>무리가 놓이는 고리: 드래곤에서 이 거리 사이 (m). 처음 깔 때는 안쪽 고리부터</summary>
        public const float RingMin = 200f, RingMax = 560f, FirstRingMin = 45f;
        /// <summary>드래곤이 이보다 멀어진 무리는 거둬 앞쪽 다른 자리로 옮긴다 (m)</summary>
        public const float Recycle = 680f;
        /// <summary>무리끼리(다른 동물 포함) 적어도 이만큼은 떨어진다: 한곳에 몰리지 않게 (m)</summary>
        public const float MinGap = 70f;
        /// <summary>무리가 머무는 반지름 (m). 길목 무리보다 넓게 퍼져 산다</summary>
        public const float HerdRadius = 20f;
        /// <summary>한 무리 마리 수: 둘레에 흩어진 두세 마리, 가끔 혼자</summary>
        public const int SizeMin = 1, SizeMax = 3;
        /// <summary>둥지 바위산에서 이만큼은 떨어진다 (m)</summary>
        public const float NestClear = 60f;

        /// <summary>
        /// 드래곤(center) 둘레 고리에서 한 자리. 셋 중 둘은 날아가는 쪽(forward) 반원에 놓아 앞에 늘 동물이 보이게 한다
        /// </summary>
        public static Vector3 RingSpot(Vector3 center, Vector3 forward, float min, float max, System.Random rng)
        {
            float baseAngle = forward.sqrMagnitude > 0.01f ? Mathf.Atan2(forward.z, forward.x) : 0f;
            float spread = rng.NextDouble() < 0.66 ? Mathf.PI * 0.5f : Mathf.PI;
            float a = baseAngle + ((float)rng.NextDouble() * 2f - 1f) * spread;
            // 넓이가 고르게 (안쪽에 몰리지 않게) 반지름은 제곱근으로 뽑는다
            float t = (float)rng.NextDouble();
            float r = Mathf.Sqrt(Mathf.Lerp(min * min, max * max, t));
            return new Vector3(center.x + Mathf.Cos(a) * r, 0f, center.z + Mathf.Sin(a) * r);
        }

        /// <summary>이 자리에서 가장 가까운 자리까지 거리가 gap 이상인지 (수평)</summary>
        public static bool Spaced(Vector3 p, IEnumerable<Vector3> others, float gap)
        {
            float g2 = gap * gap;
            foreach (var o in others)
            {
                float dx = p.x - o.x, dz = p.z - o.z;
                if (dx * dx + dz * dz < g2) return false;
            }
            return true;
        }

        /// <summary>
        /// 이 자리에 사는 동물 비율: 가장 가까운 두 둥지의 동물을 가까운 쪽 위주로 섞는다 (고향은 흔한 동물).
        /// 둥지 구역 안이 아니면 가축 전용 동물(야생 비율 0)은 빼도록 wildOnly를 돌려준다
        /// </summary>
        public static Dictionary<string, float> FoodsAt(Vector3 p, IReadOnlyList<NestSite> all, out bool insideArea)
        {
            NestSite a = null, b = null;
            float da = float.MaxValue, db = float.MaxValue;
            insideArea = false;
            foreach (var s in all)
            {
                float d = s.FlatDistanceToArea(p);
                if (d <= s.stormInner) insideArea = true;
                if (d < da) { b = a; db = da; a = s; da = d; }
                else if (d < db) { b = s; db = d; }
            }
            var w = new Dictionary<string, float>();
            void Add(NestSite s, float k)
            {
                if (s == null || k <= 0f) return;
                var foods = s.foods != null && s.foods.Length > 0 ? s.foods : HomeFoods;
                foreach (var f in foods)
                {
                    w.TryGetValue(f.id, out var v);
                    w[f.id] = v + f.weight * k;
                }
            }
            // 거리의 역수로 섞는다: 한 둥지 바로 곁이면 거의 그 둥지 동물만
            float ka = 1f / Mathf.Max(1f, da), kb = b != null ? 1f / Mathf.Max(1f, db) : 0f;
            float sum = ka + kb;
            Add(a, ka / sum);
            Add(b, kb / sum);
            return w;
        }

        static readonly NestFood[] HomeFoods =
        {
            new NestFood("rabbit", 2f), new NestFood("deer", 2f), new NestFood("boar", 1.5f), new NestFood("wolf", 0.6f)
        };
    }

    /// <summary>
    /// 떠도는 무리 (R-401): 둥지 구역·길목과 따로, 드래곤 둘레 수백 m 고리에 두세 마리씩 흩어진 작은 무리를 늘 깔아 둔다.
    /// 드래곤이 멀리 떠나 뒤에 남은 무리는 거둬서 날아가는 쪽 다른 자리로 옮기므로, 맵 어디를 날아도 동물이 드문드문 보인다.
    /// 무리끼리 MinGap 이상 떨어지고, 다른 동물(둥지·길목 무리)과도 그만큼 떨어져 한곳에 몰리지 않는다.
    /// 동물 종은 그 자리에서 가까운 둥지 목록대로 섞는다. NestWorld가 비행 씬에서 붙인다.
    /// </summary>
    public class NestWanderers : MonoBehaviour
    {
        class Herd
        {
            public FoodData food;
            public readonly List<Prey> members = new List<Prey>();
            public Vector3 home;
            public bool placed;
        }

        FlightSession _session;
        readonly List<Herd> _herds = new List<Herd>();
        /// <summary>종이 맞지 않아 쉬게 둔 무리 (다시 그 종이 필요할 때 쓴다)</summary>
        readonly List<Herd> _parked = new List<Herd>();
        readonly List<Vector3> _taken = new List<Vector3>();
        /// <summary>떠도는 무리에 속한 동물 전부 (쉬는 것 포함)</summary>
        readonly HashSet<Prey> _mine = new HashSet<Prey>();
        Dictionary<string, FoodData> _byId;
        readonly System.Random _rng = new System.Random(9091);
        Vector3 _lastDragon, _heading = Vector3.forward;
        float _nextCheck;
        int _cursor;
        bool _ready;

        public int HerdCount => _herds.Count;
        public int ActivePrey
        {
            get
            {
                int n = 0;
                foreach (var h in _herds)
                    foreach (var p in h.members)
                        if (p && p.IsAvailable) n++;
                return n;
            }
        }

        public void Setup(FlightSession session) => _session = session;

        System.Collections.IEnumerator Start()
        {
            // 먹이 생성기·둥지 무리가 다 놓인 뒤에 (그 동물들과 떨어진 자리를 고르게)
            yield return null;
            yield return null;
            yield return null;
            var spawner = _session ? _session.spawner : null;
            if (!spawner || spawner.foods == null) yield break;
            _byId = new Dictionary<string, FoodData>();
            foreach (var f in spawner.foods)
                if (f && HabitatRules.Resolve(f) != Habitat.Water) _byId[f.id] = f;
            int herds = Mathf.Max(1, Mathf.RoundToInt(NestWanderLogic.Herds * Mathf.Max(0.5f, spawner.countScale)));
            for (int i = 0; i < herds; i++) _herds.Add(new Herd());
            if (_session) _session.StateChanged += OnState;
            Scatter(true);
            _ready = true;
        }

        void OnDestroy()
        {
            if (_session) _session.StateChanged -= OnState;
        }

        void OnState(FlightSession.State s)
        {
            if (s == FlightSession.State.Ready && _ready) Scatter(true); // 다시 날 때마다 출발 자리 둘레에 새로 깐다
        }

        Vector3 DragonPos
        {
            get
            {
                var d = _session ? _session.dragon : null;
                return d ? d.transform.position : (_session && _session.nest ? _session.nest.position : transform.position);
            }
        }

        /// <summary>모든 무리를 드래곤 둘레에 다시 깐다 (first = 안쪽 고리부터 채운다)</summary>
        void Scatter(bool first)
        {
            _lastDragon = DragonPos;
            var fwd = _session && _session.dragon ? _session.dragon.transform.forward : Vector3.forward;
            _heading = new Vector3(fwd.x, 0f, fwd.z);
            foreach (var h in _herds) h.placed = false;
            foreach (var h in _herds) Relocate(h, first ? NestWanderLogic.FirstRingMin : NestWanderLogic.RingMin);
        }

        void Update()
        {
            if (!_ready || GamePause.IsPaused || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 0.25f;
            var pos = DragonPos;
            var move = new Vector3(pos.x - _lastDragon.x, 0f, pos.z - _lastDragon.z);
            if (move.sqrMagnitude > 4f) _heading = Vector3.Lerp(_heading, move.normalized, 0.5f);
            _lastDragon = pos;
            // 한 번에 몇 무리만 본다 (레이·거리 계산을 프레임에 나눈다)
            for (int k = 0; k < 4 && _herds.Count > 0; k++)
            {
                _cursor = (_cursor + 1) % _herds.Count;
                var h = _herds[_cursor];
                float dx = h.home.x - pos.x, dz = h.home.z - pos.z;
                if (!h.placed || dx * dx + dz * dz > NestWanderLogic.Recycle * NestWanderLogic.Recycle)
                    Relocate(h, NestWanderLogic.RingMin);
            }
        }

        /// <summary>무리를 드래곤 둘레 고리의 빈 자리로 옮긴다. 자리의 동물 목록에 이 무리 종이 없으면 맞는 종으로 바꾼다</summary>
        void Relocate(Herd h, float ringMin)
        {
            var spawner = _session ? _session.spawner : null;
            if (!spawner) return;
            var pos = DragonPos;
            CollectTaken(h, spawner);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var p = NestWanderLogic.RingSpot(pos, _heading, ringMin, NestWanderLogic.RingMax, _rng);
                if (!NestWanderLogic.Spaced(p, _taken, NestWanderLogic.MinGap)) continue;
                if (!Livable(p, spawner.Habitats, out var ground)) continue;
                var weights = NestWanderLogic.FoodsAt(ground, NestCatalog.All, out bool inside);
                var food = h.food && weights.TryGetValue(h.food.id, out var wHas) && wHas > 0f && _rng.NextDouble() < 0.7
                    ? h.food : Pick(weights, inside);
                if (!food) continue;
                if (food != h.food) Swap(h, food, spawner);
                Fill(h, spawner);
                h.home = ground;
                h.placed = true;
                foreach (var m in h.members) spawner.Rehome(m, ground, NestWanderLogic.HerdRadius);
                return;
            }
            // 자리를 못 찾으면 쉬게 두었다가 다음에 다시 본다
            foreach (var m in h.members) spawner.Hold(m);
            h.placed = false;
        }

        /// <summary>다른 동물·무리가 있는 자리 (이 무리 자신은 뺀다)</summary>
        void CollectTaken(Herd self, PreySpawner spawner)
        {
            _taken.Clear();
            foreach (var h in _herds)
                if (h != self && h.placed) _taken.Add(h.home);
            foreach (var p in spawner.All)
                if (p && p.IsAvailable && !_mine.Contains(p)) _taken.Add(p.transform.position);
        }

        /// <summary>둥지 바위산·물·용암·종족 마을이 아닌 평평한 땅인지 (땅 위 자리를 돌려준다)</summary>
        static bool Livable(Vector3 p, HabitatMap map, out Vector3 ground)
        {
            ground = p;
            foreach (var s in NestCatalog.All)
            {
                float dx = p.x - s.nestFloor.x, dz = p.z - s.nestFloor.z;
                if (dx * dx + dz * dz < NestWanderLogic.NestClear * NestWanderLogic.NestClear) return false;
            }
            if (NestPeaks.Contains(p, NestWanderLogic.HerdRadius)) return false;
            if (NestSea.Contains(p, NestWanderLogic.HerdRadius) || NestRivers.NearHomeWater(p, NestWanderLogic.HerdRadius)) return false;
            if (map != null && (map.InPond(p, 1.4f) || map.InLava(p, 1.5f))) return false;
            if (DragonRecipe.Tribes.TribeLands.Contains(p)) return false;
            if (!Physics.Raycast(new Vector3(p.x, 300f, p.z), Vector3.down, out var hit, 600f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < 0.95f || hit.point.y > 1f || hit.point.y < -0.5f) return false;
            ground = hit.point;
            return true;
        }

        FoodData Pick(Dictionary<string, float> weights, bool inside)
        {
            float total = 0f;
            foreach (var kv in weights)
                if (Usable(kv.Key, inside)) total += kv.Value;
            if (total <= 0f) return null;
            float r = (float)_rng.NextDouble() * total;
            FoodData last = null;
            foreach (var kv in weights)
            {
                if (!Usable(kv.Key, inside)) continue;
                last = _byId[kv.Key];
                r -= kv.Value;
                if (r <= 0f) return last;
            }
            return last;
        }

        /// <summary>쓸 수 있는 동물: 물고기가 아니고, 둥지 구역 밖이면 가축 전용(야생 비율 0)이 아닌 것</summary>
        bool Usable(string id, bool inside) => _byId.TryGetValue(id, out var f) && (inside || f.spawnWeight > 0f);

        /// <summary>무리 종을 바꾼다: 지금 구성원은 쉬게 두고, 그 종으로 쉬던 무리가 있으면 그 구성원을 데려온다</summary>
        void Swap(Herd h, FoodData food, PreySpawner spawner)
        {
            if (h.members.Count > 0)
            {
                foreach (var m in h.members) spawner.Hold(m);
                _parked.Add(new Herd { food = h.food });
                _parked[_parked.Count - 1].members.AddRange(h.members);
                h.members.Clear();
            }
            h.food = food;
            for (int i = 0; i < _parked.Count; i++)
            {
                if (_parked[i].food != food) continue;
                h.members.AddRange(_parked[i].members);
                _parked.RemoveAt(i);
                break;
            }
        }

        /// <summary>무리 마리 수를 정한다 (모자라면 새로 만들고, 남으면 쉬게 둔다)</summary>
        void Fill(Herd h, PreySpawner spawner)
        {
            int want = _rng.Next(NestWanderLogic.SizeMin, NestWanderLogic.SizeMax + 1);
            while (h.members.Count < want)
            {
                var made = spawner.SpawnRoaming(h.food, DragonPos, NestWanderLogic.HerdRadius, spawner.NewHerdId());
                if (!made) break;
                spawner.Hold(made);
                _mine.Add(made);
                h.members.Add(made);
            }
            // 한 무리는 같은 무리 번호를 쓴다 (하나가 잡히면 함께 흩어진다)
            int herdId = spawner.NewHerdId();
            for (int i = 0; i < h.members.Count; i++)
            {
                var m = h.members[i];
                if (!m) continue;
                m.HerdId = herdId;
                if (i >= want) spawner.Hold(m);
            }
            if (h.members.Count > want)
            {
                var extra = new Herd { food = h.food };
                extra.members.AddRange(h.members.GetRange(want, h.members.Count - want));
                h.members.RemoveRange(want, h.members.Count - want);
                _parked.Add(extra);
            }
        }
    }
}
