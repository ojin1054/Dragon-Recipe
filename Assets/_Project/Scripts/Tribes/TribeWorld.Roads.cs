using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 마을·부락·길과 길 위의 사람들 (R-403).
    /// - 마을마다 같은 종족 부락(TribeRoutes)이 딸리고, 종족 길로 이어진다. 같은 구역의 다른 종족 마을끼리는 경계 길로 이어진다.
    /// - 이동 무리: 짐을 진 주민과 호위 병사가 마을 ↔ 부락(평화로운 이웃이면 경계 길로 이웃 마을까지)을 오간다.
    /// - 원정 군대: 깃발을 든 병사들이 경계 길을 따라 다른 종족 마을로 쳐들어가고, 그 마을은 병영에서 수비대를 내보내 맞붙는다.
    ///   싸움이 끝나면 남은 원정군은 돌아가고 수비대는 문으로 들어간다.
    /// - 길 위의 사람을 치면 그 종족이 경보를 울리고, 비행 기병(TribeSkyRiders)이 가까운 마을에서 날아오른다.
    /// </summary>
    public partial class TribeWorld
    {
        [Header("길·이동 무리·원정 군대 (R-403)")]
        [Tooltip("이동 무리가 길을 나서는 간격 (s, 이 사이에서)")]
        public float caravanEveryMin = 22f, caravanEveryMax = 40f;
        [Tooltip("한꺼번에 길 위에 있는 이동 무리 수")]
        public int maxCaravans = 3;
        [Tooltip("이동 무리 걸음 (m/s)")]
        public float caravanSpeed = 1.5f;
        [Tooltip("원정 군대가 나서는 간격 (s, 이 사이에서). 처음 한 번은 비행을 시작하고 armyFirst초 뒤")]
        public float armyEveryMin = 75f, armyEveryMax = 120f, armyFirst = 28f;
        [Tooltip("원정 군대 인원 (이 사이에서)")]
        public int armyMin = 10, armyMax = 16;
        [Tooltip("원정 군대 행군 걸음 (m/s)")]
        public float marchSpeed = 2.4f;
        [Tooltip("마을 앞 싸움이 이어지는 시간 (s)")]
        public float skirmishTime = 40f;
        [Tooltip("비행 기병이 날아오르는 거리: 공격받은 자리가 그 종족 마을·부락에서 이 안이면 (m)")]
        public float skyReach = 380f;
        [Tooltip("비행 기병 수 (수도 · 마을 · 전초기지)")]
        public int ridersCapital = 6, ridersVillage = 4, ridersOutpost = 3;

        readonly List<Village> _hamlets = new List<Village>();
        /// <summary>지금 구역 Settlements 번호 → 세운 마을</summary>
        readonly Dictionary<int, Village> _bySettlement = new Dictionary<int, Village>();
        Transform _roadsRoot;
        TribeSkyRiders _sky;

        /// <summary>지금 구역의 길 (마을 위치에 맞춘 가운데 선)</summary>
        class RoadPath
        {
            public TribeRoad data;
            public readonly List<Vector3> pts = new List<Vector3>();
            public readonly List<float> dist = new List<float>();
            public Village a, b;
            public float Length => dist.Count > 0 ? dist[dist.Count - 1] : 0f;

            public Vector3 At(float d, out Vector3 dir)
            {
                dir = Vector3.forward;
                if (pts.Count < 2) return pts.Count == 1 ? pts[0] : Vector3.zero;
                d = Mathf.Clamp(d, 0f, Length);
                int lo = 0, hi = dist.Count - 1;
                while (hi - lo > 1)
                {
                    int mid = (lo + hi) / 2;
                    if (dist[mid] <= d) lo = mid;
                    else hi = mid;
                }
                float seg = dist[hi] - dist[lo];
                var v = pts[hi] - pts[lo];
                v.y = 0f;
                dir = v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
                return Vector3.Lerp(pts[lo], pts[hi], seg > 1e-4f ? (d - dist[lo]) / seg : 0f);
            }
        }

        readonly List<RoadPath> _roadPaths = new List<RoadPath>();
        /// <summary>마을을 세우는 동안: 그 마을에서 길이 성벽을 지나는 각 (성문을 낸다)과 이 구역 모든 길 (집이 비켜 선다)</summary>
        readonly List<float> _buildRoadAngles = new List<float>();
        readonly List<List<Vector3>> _buildRoadPolys = new List<List<Vector3>>();
        Vector3 _buildCenter;

        enum BandState { Marching, Fighting, Returning, Arriving }

        /// <summary>길 위의 무리 하나 (이동 무리 또는 원정 군대)</summary>
        class Band
        {
            public bool army;
            public Tribe tribe;
            public RoadPath road;
            /// <summary>+1 = from → to, -1 = 거꾸로</summary>
            public int dir = 1;
            /// <summary>맨 앞 사람의 길 위 거리</summary>
            public float pos;
            public float speed;
            public BandState state;
            public float stateUntil;
            public Village target;
            public readonly List<TribeMember> members = new List<TribeMember>();
            public readonly List<TribeMember> defenders = new List<TribeMember>();
            /// <summary>드래곤에게 공격받아 화가 난 동안 (병사가 드래곤을 쏜다)</summary>
            public float angryUntil = -1f;
            public float startPos;
        }

        readonly List<Band> _bands = new List<Band>();
        float _nextCaravan, _nextArmy;

        /// <summary>본 마을과 부락 모두</summary>
        IEnumerable<Village> AllVillages()
        {
            foreach (var v in _villages)
                if (v != null) yield return v;
            foreach (var h in _hamlets)
                if (h != null) yield return h;
        }

        /// <summary>주민이 사는 마을 (부락 사람이면 그 부락)</summary>
        Village VillageOf(TribeMember m) => m.hamlet >= 0 && m.hamlet < _hamlets.Count ? _hamlets[m.hamlet] : _villages[(int)m.Tribe];

        // ───────── 세우기 ─────────

        /// <summary>
        /// 이 구역의 마을·부락·길을 세운다. 마을이 물을 피해 옮겨지면 딸린 부락과 길 끝도 같이 옮긴다
        /// </summary>
        void BuildSettlements(string nestId)
        {
            var list = TribeRoutes.Settlements(nestId);
            var roads = TribeRoutes.Roads(nestId);
            var centers = new Vector3[list.Count];
            var built = new bool[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                float clear = (s.IsHamlet ? HamletRingMax + 6f : VillageRadiusOf(s.site.kind)) + 8f;
                Vector3 want = s.center;
                if (s.IsHamlet)
                {
                    int main = TribeRoutes.MainOf(list, i);
                    if (main >= 0) want += centers[main] - list[main].center;
                }
                centers[i] = DryNear(want, clear);
            }
            // 길: 양 끝 마을이 옮겨진 만큼 길도 휘어 따라간다
            var polys = new List<List<Vector3>>();
            foreach (var r in roads)
            {
                var da = centers[r.from] - list[r.from].center;
                var db = centers[r.to] - list[r.to].center;
                var pts = new List<Vector3>(r.points.Count);
                for (int k = 0; k < r.points.Count; k++)
                {
                    float t = r.Length > 0f ? r.distances[k] / r.Length : 0f;
                    var p = r.points[k] + Vector3.Lerp(da, db, t);
                    p.y = 0f;
                    pts.Add(p);
                }
                polys.Add(pts);
            }
            _buildRoadPolys.Clear();
            _buildRoadPolys.AddRange(polys);

            // 마을과 부락
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (!s.IsHamlet && _villages[(int)s.Tribe] != null) continue; // 한 구역에 한 종족 마을 하나
                if (s.IsHamlet && !built[TribeRoutes.MainOf(list, i)]) continue;
                _buildRoadAngles.Clear();
                float wall = s.IsHamlet ? HamletRingMax + 6f : VillageRadiusOf(s.site.kind);
                for (int r = 0; r < roads.Count; r++)
                {
                    if (roads[r].from != i && roads[r].to != i) continue;
                    if (CrossingAngle(polys[r], centers[i], wall, out float ang)) _buildRoadAngles.Add(ang);
                }
                Village v = s.IsHamlet
                    ? BuildVillage(s.Tribe, centers[i], register: false, name: "Village_" + s.Name, kind: VillageKind.Hamlet)
                    : BuildVillage(s.Tribe, centers[i], name: "Village_" + s.site.name, kind: s.site.kind);
                v.settlement = i;
                if (s.IsHamlet)
                {
                    v.hamlet = _hamlets.Count;
                    _hamlets.Add(v);
                }
                _bySettlement[i] = v;
                built[i] = true;
            }
            _buildRoadAngles.Clear();

            // 길 바닥과 길가 표지
            _roadsRoot = new GameObject("Roads").transform;
            _roadsRoot.SetParent(transform, false);
            for (int r = 0; r < roads.Count; r++)
            {
                if (!_bySettlement.TryGetValue(roads[r].from, out var va) || !_bySettlement.TryGetValue(roads[r].to, out var vb)) continue;
                var path = new RoadPath { data = roads[r], a = va, b = vb };
                float sum = 0f;
                for (int k = 0; k < polys[r].Count; k++)
                {
                    var p = polys[r][k];
                    p.y = RoadGround(p);
                    if (k > 0) sum += Vector2.Distance(new Vector2(path.pts[k - 1].x, path.pts[k - 1].z), new Vector2(p.x, p.z));
                    path.pts.Add(p);
                    path.dist.Add(sum);
                }
                float borderAt = roads[r].border ? roads[r].borderAt * (sum / Mathf.Max(1f, roads[r].Length)) : sum;
                var root = new GameObject($"Road_{roads[r].tribe}{(roads[r].border ? "_" + roads[r].other : "")}_{r}").transform;
                root.SetParent(_roadsRoot, false);
                TribeRoadMesh.Build(root, "Paving", path.pts, roads[r], borderAt, RoadGround, p => InWater(p, 0.5f), 31 + r * 7);
                DressRoad(root, path, borderAt);
                _roadPaths.Add(path);
            }
            _buildRoadPolys.Clear();

            if (!_sky)
            {
                _sky = gameObject.AddComponent<TribeSkyRiders>();
                _sky.world = this;
                _sky.session = session;
            }
        }

        /// <summary>길이 그 마을 성벽(반지름 wall)을 지나는 각 (마을 가운데 기준, 라디안)</summary>
        static bool CrossingAngle(List<Vector3> pts, Vector3 center, float wall, out float angle)
        {
            angle = 0f;
            if (pts.Count < 2) return false;
            // 마을 쪽 끝을 찾는다
            bool fromStart = FlatLen(pts[0] - center) < FlatLen(pts[pts.Count - 1] - center);
            for (int k = 0; k < pts.Count; k++)
            {
                var p = pts[fromStart ? k : pts.Count - 1 - k];
                var d = p - center;
                d.y = 0f;
                if (d.magnitude >= wall)
                {
                    angle = Mathf.Atan2(d.z, d.x);
                    return true;
                }
            }
            return false;
        }

        static float FlatLen(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>지금 세우는 마을에서 이 자리(로컬)가 길 위인지. 집·나무·일터가 비켜 선다</summary>
        bool OnRoad(Vector3 local, float pad)
        {
            var p = _buildCenter + local;
            float reach = TribeRoutes.RoadHalfWidth + pad;
            foreach (var poly in _buildRoadPolys)
                for (int k = 0; k + 1 < poly.Count; k++)
                    if (TribeRoutes.SegmentDistance(poly[k], poly[k + 1], p) <= reach) return true;
            return false;
        }

        /// <summary>
        /// 성채·병영을 세울 방향: 길이 나가는 방향과 가장 많이 벌어지는 쪽 (병영은 맞은편이니 둘 다 본다).
        /// 길이 없으면 처음 고른 그대로
        /// </summary>
        float PickCivicAngle(float wanted)
        {
            if (_buildRoadAngles.Count == 0) return wanted;
            float best = wanted, bestGap = -1f;
            for (int i = 0; i < 24; i++)
            {
                float a = wanted + i / 24f * Mathf.PI * 2f;
                float gap = float.MaxValue;
                foreach (float r in _buildRoadAngles)
                {
                    gap = Mathf.Min(gap, Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, r * Mathf.Rad2Deg)));
                    gap = Mathf.Min(gap, Mathf.Abs(Mathf.DeltaAngle((a + Mathf.PI) * Mathf.Rad2Deg, r * Mathf.Rad2Deg)));
                }
                if (gap > bestGap + 0.5f) { bestGap = gap; best = a; }
            }
            return best;
        }

        /// <summary>길 바닥 높이: 그 자리에서 가장 낮은 면 (나무·바위 위가 아니라 땅)</summary>
        static float RoadGround(Vector3 p)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, 120f, p.z), Vector3.down, 260f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
                if (h.normal.y > 0.35f && h.point.y < best) best = h.point.y;
            return best < float.MaxValue ? best : 0f;
        }

        /// <summary>길가 표지: 사람 이정표 · 오크 해골 말뚝 · 엘프 등불. 경계 길 한가운데에는 두 종족 경계석</summary>
        void DressRoad(Transform root, RoadPath path, float borderAt)
        {
            var road = path.data;
            float len = path.Length;
            float hw = TribeRoutes.RoadHalfWidth;
            int k = 0;
            for (float d = 14f; d < len - 10f; k++)
            {
                var tribe = road.border && d > borderAt ? road.other : road.tribe;
                float spacing = tribe == Tribe.Human ? 42f : tribe == Tribe.Orc ? 36f : 26f;
                var p = path.At(d, out var dir);
                d += spacing;
                if (road.border && Mathf.Abs(d - spacing - borderAt) < 18f) continue;
                if (InsideAnyVillage(p, 2f)) continue;
                var side = new Vector3(dir.z, 0f, -dir.x) * (k % 2 == 0 ? 1f : -1f);
                var at = p + side * (hw + 1.5f);
                if (InWater(at, 1f)) continue;
                at.y = RoadGround(at);
                string model = tribe == Tribe.Human ? "RoadMilestone" : tribe == Tribe.Orc ? "OrcRoadTotem" : "ElfLantern";
                var t = DragonRecipe.Nests.LandscapeArt.Place(model, root, Vector3.zero, Quaternion.LookRotation(-side), Vector3.one);
                if (t) t.position = at;
            }
            if (road.border)
            {
                var p = path.At(borderAt, out var dir);
                var side = new Vector3(dir.z, 0f, -dir.x);
                for (int s = -1; s <= 1; s += 2)
                {
                    var at = p + side * (s * (hw + 1.8f));
                    if (InWater(at, 1f)) continue;
                    at.y = RoadGround(at);
                    var tribe = s < 0 ? road.tribe : road.other;
                    var t = DragonRecipe.Nests.LandscapeArt.Place("BorderStone" + tribe, root, Vector3.zero, Quaternion.LookRotation(s < 0 ? -dir : dir), Vector3.one);
                    if (t) t.position = at;
                }
            }
        }

        bool InsideAnyVillage(Vector3 p, float pad)
        {
            foreach (var v in AllVillages())
            {
                var d = p - v.center;
                d.y = 0f;
                if (d.magnitude < v.EdgeToward(d) + pad) return true; // 굽은 테두리 (R-412)
            }
            return false;
        }

        // ───────── 길 위의 무리 ─────────

        /// <summary>새 비행: 무리를 비우고 시계를 다시 맞춘다 (주민·병사는 Populate가 지운다)</summary>
        void ResetBands()
        {
            _bands.Clear();
            _nextCaravan = Time.time + Random.Range(5f, 12f);
            _nextArmy = Time.time + armyFirst + Random.Range(0f, 12f);
            if (_sky) _sky.Clear();
            // 처음부터 길 위에 한 무리쯤은 걷고 있다
            if (!_warMap && _roadPaths.Count > 0) StartCaravan(true);
        }

        void UpdateBands(float dt, TribeState st)
        {
            if (_warMap || _roadPaths.Count == 0) return;
            int caravans = 0;
            foreach (var b in _bands)
                if (!b.army) caravans++;
            if (Time.time >= _nextCaravan)
            {
                _nextCaravan = Time.time + Random.Range(caravanEveryMin, caravanEveryMax);
                if (caravans < maxCaravans) StartCaravan(false);
            }
            if (Time.time >= _nextArmy)
            {
                _nextArmy = Time.time + Random.Range(armyEveryMin, armyEveryMax);
                bool marching = false;
                foreach (var b in _bands)
                    if (b.army) marching = true;
                if (!marching) StartArmy(st);
            }
            for (int i = _bands.Count - 1; i >= 0; i--)
            {
                var b = _bands[i];
                if (StepBand(b, dt)) continue;
                foreach (var m in b.members)
                    if (m) m.retired = true;
                foreach (var m in b.defenders)
                    if (m) m.retired = true;
                _bands.RemoveAt(i);
            }
        }

        /// <summary>이동 무리: 마을 ↔ 부락 (서로 전쟁 중이 아닌 이웃이면 경계 길로 이웃 마을까지)</summary>
        void StartCaravan(bool midway)
        {
            var st = State;
            var options = new List<RoadPath>();
            foreach (var r in _roadPaths)
            {
                if (r.data.border && st != null && st.war.Active && IsWarPair(st, r.data.tribe, r.data.other)) continue;
                options.Add(r);
            }
            if (options.Count == 0) return;
            var road = options[Random.Range(0, options.Count)];
            int dir = Random.value < 0.5f ? 1 : -1;
            var from = dir > 0 ? road.a : road.b;
            var b = new Band { army = false, tribe = from.tribe, road = road, dir = dir, speed = caravanSpeed * Random.Range(0.9f, 1.15f), target = dir > 0 ? road.b : road.a };
            b.pos = dir > 0 ? 0f : road.Length;
            if (midway) b.pos = road.Length * Random.Range(0.25f, 0.75f);
            b.startPos = b.pos;
            int n = Random.Range(3, 7);
            for (int i = 0; i < n; i++)
            {
                bool escort = i == 0 || (n >= 5 && i == n - 1);
                var at = road.At(b.pos - dir * i * 2.2f, out _);
                var m = Spawn(from, at, escort, false);
                if (!m) continue;
                m.traveler = true;
                m.bandLag = i * 2.2f;
                m.bandSide = (i % 2 == 0 ? 1f : -1f) * Random.Range(0.4f, 1.1f);
                if (!escort)
                {
                    EquipTool(m, m.Tribe == Tribe.Elf && i % 2 == 0 ? Job.Tend : Job.Carry);
                    if (m.tool) m.tool.gameObject.SetActive(true);
                }
                b.members.Add(m);
            }
            if (b.members.Count > 0) _bands.Add(b);
        }

        static bool IsWarPair(TribeState st, Tribe a, Tribe b) =>
            st.war.Active && ((st.war.sideA == a && st.war.sideB == b) || (st.war.sideA == b && st.war.sideB == a));

        /// <summary>원정 군대: 경계 길을 따라 다른 종족 마을로. 전쟁 중이면 그 두 종족이, 아니면 아무 이웃이 나선다</summary>
        void StartArmy(TribeState st)
        {
            var options = new List<RoadPath>();
            foreach (var r in _roadPaths)
                if (r.data.border) options.Add(r);
            if (options.Count == 0) return;
            RoadPath road = null;
            if (st != null && st.war.Active)
                foreach (var r in options)
                    if (IsWarPair(st, r.data.tribe, r.data.other)) { road = r; break; }
            road ??= options[Random.Range(0, options.Count)];
            int dir = Random.value < 0.5f ? 1 : -1;
            var from = dir > 0 ? road.a : road.b;
            var target = dir > 0 ? road.b : road.a;
            var b = new Band { army = true, tribe = from.tribe, road = road, dir = dir, speed = marchSpeed, target = target };
            // 이미 행군 중인 데서 보인다 (자기 땅 쪽 15~40%)
            float frac = Random.Range(0.15f, 0.4f);
            b.pos = dir > 0 ? road.Length * frac : road.Length * (1f - frac);
            b.startPos = dir > 0 ? 0f : road.Length;
            int n = Random.Range(armyMin, armyMax + 1);
            for (int i = 0; i < n; i++)
            {
                // 세 줄 종대: 앞줄 근접 병사, 뒤쪽 궁수·창 던지기
                int line = i / 3, col = i % 3;
                var at = road.At(b.pos - dir * line * 2.4f, out var fwd);
                var side = new Vector3(fwd.z, 0f, -fwd.x);
                var m = Spawn(from, at + side * ((col - 1) * 1.8f), true, false);
                if (!m) continue;
                m.traveler = true;
                m.army = true;
                m.melee = i < n * 0.6f;
                m.bandLag = line * 2.4f;
                m.bandSide = (col - 1) * 1.8f;
                if (i == 1) CarryBanner(m);
                b.members.Add(m);
            }
            if (b.members.Count > 0) _bands.Add(b);
        }

        /// <summary>원정 군대 깃발 (종족 색 깃발을 든 병사)</summary>
        void CarryBanner(TribeMember m)
        {
            var t = DragonRecipe.Nests.LandscapeArt.Place("WarBanner" + m.Tribe, m.transform, new Vector3(-0.32f, 0f, -0.1f), Quaternion.identity, Vector3.one);
            if (t) t.name = "Banner";
        }

        /// <summary>무리 한 프레임. 끝났으면 false</summary>
        bool StepBand(Band b, float dt)
        {
            int alive = 0;
            float maxLagGap = 0f;
            int stragglers = 0;
            foreach (var m in b.members)
            {
                if (!m || m.IsDown) continue;
                alive++;
                if (Time.time < m.fleeUntil) stragglers++;
                var goal = b.road.At(b.pos - b.dir * m.bandLag, out _);
                var d = goal - m.transform.position;
                d.y = 0f;
                maxLagGap = Mathf.Max(maxLagGap, d.magnitude);
            }
            if (alive == 0 && b.state != BandState.Fighting) return false;
            switch (b.state)
            {
                case BandState.Marching:
                {
                    // 흩어진 사람이 많으면 기다린다
                    bool wait = stragglers * 2 > alive || maxLagGap > 9f;
                    if (!wait) b.pos += b.dir * b.speed * dt;
                    float end = b.dir > 0 ? b.road.Length : 0f;
                    var lead = b.road.At(b.pos, out _);
                    var toTarget = lead - b.target.center;
                    toTarget.y = 0f;
                    if (b.army && toTarget.magnitude <= b.target.radius + 16f)
                    {
                        BeginSkirmish(b);
                        return true;
                    }
                    if ((b.dir > 0 && b.pos >= end) || (b.dir < 0 && b.pos <= end))
                    {
                        b.state = BandState.Arriving;
                        b.stateUntil = Time.time + 9f;
                    }
                    return true;
                }
                case BandState.Fighting:
                {
                    int foes = 0;
                    foreach (var m in b.defenders)
                        if (m && !m.IsDown) foes++;
                    if (Time.time >= b.stateUntil || alive == 0 || foes == 0)
                    {
                        // 싸움이 끝났다: 원정군은 돌아가고, 수비대는 문으로
                        b.state = BandState.Returning;
                        b.dir = -b.dir;
                        b.speed = marchSpeed * 1.1f;
                        b.stateUntil = Time.time + b.road.Length / Mathf.Max(0.5f, b.speed) + 30f;
                        foreach (var m in b.defenders)
                            if (m) m.skirmishing = false;
                        foreach (var m in b.members)
                            if (m) m.skirmishing = false;
                        if (alive == 0) b.stateUntil = Time.time + 12f;
                    }
                    return true;
                }
                case BandState.Returning:
                {
                    if (alive > 0) b.pos += b.dir * b.speed * dt;
                    // 수비대가 다 들어가고 원정군이 제 마을까지 돌아갔으면 끝
                    b.pos = Mathf.Clamp(b.pos, 0f, b.road.Length);
                    bool home = (b.dir > 0 && b.pos >= b.road.Length - 0.5f) || (b.dir < 0 && b.pos <= 0.5f);
                    bool defendersIn = true;
                    foreach (var m in b.defenders)
                        if (m && !m.retired && !m.IsDown) defendersIn = false;
                    return !(home && defendersIn) && Time.time < b.stateUntil;
                }
                default: // Arriving: 마을 안으로 걸어 들어가 사라진다
                {
                    bool anyOut = false;
                    foreach (var m in b.members)
                    {
                        if (!m || m.IsDown) continue;
                        var d = m.transform.position - b.target.center;
                        d.y = 0f;
                        if (d.magnitude > 5f) anyOut = true;
                    }
                    return anyOut && Time.time < b.stateUntil;
                }
            }
        }

        /// <summary>원정군이 마을 앞에 닿음: 그 마을 병영·성채 문에서 수비대가 나와 맞붙는다</summary>
        void BeginSkirmish(Band b)
        {
            b.state = BandState.Fighting;
            b.stateUntil = Time.time + skirmishTime;
            var v = b.target;
            int alive = 0;
            foreach (var m in b.members)
                if (m && !m.IsDown) { alive++; m.skirmishing = true; }
            int count = Mathf.Clamp(Mathf.RoundToInt(alive * 0.85f), 4, 14);
            var doors = v.life != null && v.life.doors.Count > 0 ? v.life.doors : null;
            for (int i = 0; i < count; i++)
            {
                Vector3 door = doors != null ? doors[i % doors.Count] : v.center;
                var m = Spawn(v, door + Random.insideUnitSphere * 1.2f, true, false);
                if (!m) continue;
                m.defender = true;
                m.skirmishing = true;
                m.melee = i % 3 != 2;
                m.home = door;
                b.defenders.Add(m);
            }
            v.flash = 1f;
        }

        /// <summary>
        /// 길 위의 사람 (이동 무리·원정군·수비대) 한 프레임. UpdateMember가 쓰러짐·기절을 먼저 처리한 뒤 부른다
        /// </summary>
        void UpdateTraveler(TribeMember m, float dt, Vector3 pos, bool flying, Vector3 target, Vector3 targetVel)
        {
            var tr = m.transform;
            Band band = null;
            foreach (var b in _bands)
                if (b.members.Contains(m) || b.defenders.Contains(m)) { band = b; break; }
            Vector3 move = Vector3.zero, face = new Vector3(tr.forward.x, 0f, tr.forward.z);
            float speed = 0f, hop = 0f;
            if (band == null)
            {
                // 무리가 끝났는데 남은 사람: 그 자리에서 사라진다
                m.retired = true;
                return;
            }
            var st = State;
            Vector3 toDragon = target - pos;
            float flat = new Vector2(toDragon.x, toDragon.z).magnitude;
            var aggression = st != null ? TribeLogic.AggressionOf(st, m.Tribe, Settings) : Aggression.None;
            bool angry = Time.time < band.angryUntil || Alarmed(_villages[(int)m.Tribe]);
            bool brave = m.IsSoldier && (m.army || m.defender || aggression == Aggression.Full || angry);

            // 낮게 덮치면 흩어진다 (짐꾼·주민). 병사는 버틴다
            if (flying && !brave && flat <= frightRadius * 1.3f && toDragon.y <= frightRadius && Time.time >= m.fleeUntil)
            {
                var away = pos - target;
                away.y = 0f;
                m.fleeDir = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right;
                m.fleeUntil = Time.time + fleeTime;
                m.aim = 0f;
            }

            bool shootDragon = flying && m.IsSoldier && !m.melee && (angry || CanShoot(m, aggression, toDragon))
                               && toDragon.sqrMagnitude <= Settings.Combat(m.Tribe).range * Settings.Combat(m.Tribe).range;
            if (Time.time < m.fleeUntil)
            {
                move = m.fleeDir;
                speed = fleeSpeed;
                face = move;
            }
            else if (m.skirmishing && band.state == BandState.Fighting)
            {
                Skirmish(m, band, dt, pos, ref move, ref speed, ref face, ref hop);
            }
            else if (shootDragon)
            {
                face = new Vector3(toDragon.x, 0f, toDragon.z);
                m.aimOffset = toDragon;
                AimAndFire(m, dt, target, targetVel, true, reloadScale: 1.3f);
            }
            else if (m.defender)
            {
                // 싸움이 끝난 수비대: 문으로 돌아가 들어간다
                var to = m.home - pos;
                to.y = 0f;
                if (to.magnitude < 1.2f) { m.retired = true; return; }
                move = to.normalized;
                speed = walkSpeed * 1.6f;
                face = move;
                hop = Mathf.Abs(Mathf.Sin(Time.time * 7f + m.phase)) * 0.08f;
            }
            else
            {
                // 길을 따라 제 자리 (맨 앞에서 bandLag만큼 뒤, 옆으로 bandSide)
                Vector3 goal;
                if (band.state == BandState.Arriving) goal = band.target.center + new Vector3(m.bandSide, 0f, m.bandLag * 0.3f);
                else
                {
                    var p = band.road.At(band.pos - band.dir * m.bandLag, out var dir);
                    dir *= band.dir;
                    goal = p + new Vector3(dir.z, 0f, -dir.x) * m.bandSide;
                }
                var to = goal - pos;
                to.y = 0f;
                float d = to.magnitude;
                if (d > 0.35f)
                {
                    move = to / d;
                    // 뒤처지면 서두른다
                    speed = Mathf.Min(band.speed * (1f + Mathf.Clamp01((d - 0.5f) / 4f)) + (d > 6f ? 1.5f : 0f), fleeSpeed);
                    face = move;
                    hop = Mathf.Abs(Mathf.Sin(Time.time * (band.army ? 8f : 6f) + m.phase)) * (band.army ? 0.1f : 0.06f);
                }
                m.aim = 0f;
                if (m.tool && !m.carrier) m.tool.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 6f + m.phase) * 6f, 0f, 0f);
            }

            if (Time.time < m.lungeUntil) hop = 0.3f;
            if (speed > 0f)
            {
                var next = pos + move * (speed * DragonFear.ScaleAt(pos) * dt);
                // 길은 여울을 건너지만, 흩어져 달아날 때는 물로 뛰어들지 않는다
                if (Time.time >= m.fleeUntil || !InWater(next, 0.8f) || InWater(pos, 0.8f)) pos = next;
                m.groundY = Mathf.Lerp(m.groundY, GroundHeight(pos, m.groundY + 1f), 8f * dt);
            }
            var rot = face.sqrMagnitude > 0.001f ? Quaternion.Slerp(Quaternion.Euler(0f, tr.eulerAngles.y, 0f), Quaternion.LookRotation(face), 7f * dt) : tr.rotation;
            SetPose(m, pos, rot, hop);
            AnimateWeapon(m, dt);
        }

        /// <summary>마을 앞 싸움: 가장 가까운 적(원정군 ↔ 수비대)에게 달려들어 치거나, 멈춰 쏜다</summary>
        void Skirmish(TribeMember m, Band band, float dt, Vector3 pos, ref Vector3 move, ref float speed, ref Vector3 face, ref float hop)
        {
            if (m.aim > 0f && m.melee) m.aim -= dt;
            var foes = m.defender ? band.members : band.defenders;
            TribeMember foe = m.foe && !m.foe.IsDown && foes.Contains(m.foe) ? m.foe : null;
            if (!foe || Time.time >= m.nextFoeSearch)
            {
                foe = null;
                float best = float.MaxValue;
                foreach (var o in foes)
                {
                    if (!o || o.IsDown) continue;
                    float d2 = (o.transform.position - pos).sqrMagnitude * (o.melee ? 1f : 1.8f);
                    if (d2 < best) { best = d2; foe = o; }
                }
                m.foe = foe;
                m.nextFoeSearch = Time.time + MeleeRetarget * Random.Range(0.7f, 1.3f);
            }
            if (!foe) return;
            Vector3 to = foe.transform.position - pos;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 dir = dist > 0.01f ? to / dist : Vector3.forward;
            face = dir;
            if (m.melee)
            {
                m.aimOffset = dir * 2f + Vector3.up * 0.3f;
                if (dist > meleeReach)
                {
                    move = dir;
                    speed = meleeSpeed;
                    hop = Mathf.Abs(Mathf.Sin(Time.time * 11f + m.phase)) * 0.18f;
                }
                else if (Time.time >= m.nextStrike)
                {
                    m.nextStrike = Time.time + Random.Range(0.7f, 1.2f);
                    m.lungeUntil = Time.time + 0.2f;
                    m.aim = 0.3f;
                    Knockback(foe, dir * Random.Range(3.5f, 6f));
                    if (Random.value < meleeDownChance) Fell(foe);
                    DragonRecipe.Skills.SkillFx.Burst(foe.transform.position + Vector3.up * 1.2f, new Color(1f, 0.95f, 0.8f), 0.7f);
                }
            }
            else
            {
                // 궁수: 알맞은 거리까지 가서 멈춰 쏜다
                if (dist > 22f && m.aim <= 0f)
                {
                    move = dir;
                    speed = meleeSpeed * 0.8f;
                }
                else
                {
                    m.aimOffset = to + Vector3.up * 1.5f;
                    AimAndFire(m, dt, foe.transform.position + Vector3.up, Vector3.zero, false, foeTribe: foe.Tribe);
                }
            }
        }

        /// <summary>길 위의 사람이 드래곤에게 맞음: 그 무리가 화를 낸다 (병사가 드래곤을 쏜다)</summary>
        void AngerBandOf(TribeMember m)
        {
            if (!m || !m.traveler && !m.defender) return;
            foreach (var b in _bands)
                if (b.members.Contains(m) || b.defenders.Contains(m)) b.angryUntil = Time.time + alarmTime;
        }

        // ───────── 비행 기병 ─────────

        /// <summary>
        /// 그 종족이 공격받음: 공격받은 자리에서 가장 가까운 그 종족 마을·부락이 skyReach 안이면 비행 기병이 날아오른다.
        /// 기병은 늘 본 마을의 성채·병영 문 위에서 뜨고, 경보가 끝나면 본 마을로 돌아간다
        /// </summary>
        void ScrambleRiders(Tribe tribe, Vector3 at)
        {
            if (_warMap || !_sky) return;
            var main = _villages[(int)tribe];
            if (main == null) return;
            float best = float.MaxValue;
            foreach (var v in AllVillages())
            {
                if (v.tribe != tribe) continue;
                var d = at - v.center;
                d.y = 0f;
                best = Mathf.Min(best, d.magnitude - v.radius);
            }
            if (best > skyReach) return;
            int count = main.kind == VillageKind.Capital ? ridersCapital : main.kind == VillageKind.Village ? ridersVillage : ridersOutpost;
            var launch = new List<Vector3>();
            if (main.life != null)
                foreach (var door in main.life.doors) launch.Add(door + Vector3.up * 4f);
            if (launch.Count == 0) launch.Add(main.center + Vector3.up * 4f);
            _sky.Scramble(tribe, launch, main.center, count, alarmTime);
        }

        /// <summary>비행 기병이 떨어짐: 그 종족이 싫어하고(가볍게) 경보가 이어진다</summary>
        internal void OnRiderDowned(Tribe tribe, Vector3 at)
        {
            DragonCare.ReportTribeAttack(tribe, 0.5f);
            RaiseAlarm(tribe, at);
        }
    }
}
