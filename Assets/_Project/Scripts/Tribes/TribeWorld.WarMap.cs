using System.Collections.Generic;
using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 전쟁 맵(WarMap이 있는 씬)일 때의 배치.
    /// - 두 종족 모두 방어기지(성채) 하나와 전진기지 셋을 가진다 (R-352). 세 갈래(왼쪽·가운데·오른쪽) 라인마다 편든 쪽 전진기지(라인 마을)와 적 전진기지가 마주 선다.
    /// - 편든 쪽: 절벽 아래 성채 하나 + 성채에서 적 진영 쪽으로 세 갈래 라인, 라인마다 마을 하나.
    /// - 적: 반대편 끝 성채 하나 + 라인마다 전진기지 하나 (수비대가 지키며 드래곤을 쏜다). 적 무리는 제 전진기지에서 나온다.
    ///   편든 쪽 병사가 적 전진기지를 쳐서 빼앗으면 승률이 오르고, 적은 그 전진기지를 먼저 되찾으러 온다.
    /// - 적 무리는 세 라인으로 나뉘어 내려온다. 먼저 그 라인의 마을을 치고, 마을이 무너지면 적이 점령한다.
    ///   점령한 마을에는 적 수비대가 서고, 그 라인의 다음 무리는 거기서 나와 곧장 성채로 간다.
    ///   적은 드래곤과 편든 종족을 함께 상대하니 수가 훨씬 많고, 드래곤이 멀면 마을 병사·주민을 쏜다.
    /// - 마을이 무너지면 한 번 뚫린 것(방어 칸·승률·호감도), 성채는 warRaidersPerBreach명이 닿을 때마다 한 번 뚫린다.
    /// </summary>
    public partial class TribeWorld
    {
        WarMap _warMap;
        int _reachedSinceBreach;

        /// <summary>라인 하나: 적 출발점 → 마을 → 성채 문</summary>
        class Lane
        {
            public Village village;
            public Transform root;
            public Transform flagPole;
            public Vector3 start;
            public Vector3 gate;
            public int hits;
            public bool fallen;
            /// <summary>점령된 마을에 닿은 편든 쪽 병사 수 (warVillageHits가 되면 되찾는다)</summary>
            public int retake;
            /// <summary>라인 마을 앞 편든 쪽 탑, 적 진영 앞 적 탑 (비행마다 새로 선다)</summary>
            public WarTower allyTower, enemyTower;
            /// <summary>그 라인의 적 전진기지 (R-352). 편든 쪽이 빼앗으면 enemyFallen</summary>
            public Village enemyBase;
            public bool enemyFallen;
            /// <summary>적 전진기지에 닿은 편든 쪽 병사 수 / 빼앗긴 기지에 닿은 적 병사 수 (warVillageHits가 되면 넘어간다)</summary>
            public int enemyHits, enemyRetake;
        }

        readonly List<Lane> _lanes = new List<Lane>();
        Transform _fortressRoot, _enemyFortressRoot;

        /// <summary>지금 전쟁 맵에서 날고 있는지</summary>
        public bool OnWarMap => _warMap;
        /// <summary>전쟁 맵: 아직 버티는 라인 마을 수</summary>
        public int LaneVillagesStanding
        {
            get
            {
                int n = 0;
                foreach (var l in _lanes)
                    if (!l.fallen) n++;
                return n;
            }
        }
        public int LaneCount => _lanes.Count;

        void BuildWarCamps()
        {
            var war = State.war;
            Tribe ally = war.joined;
            Tribe enemy = war.Enemy(ally);
            BuildVillage(ally, _warMap.allyCamp);
            BuildVillage(enemy, _warMap.enemyCamp);
            BuildFortress(ally, _villages[(int)ally], _warMap.enemyCamp, ref _fortressRoot);
            BuildFortress(enemy, _villages[(int)enemy], _warMap.allyCamp, ref _enemyFortressRoot);
            BuildLanes(ally);
            _warMap.Paint(ally, enemy);
            foreach (var v in _villages)
                if (v != null) v.shownRep = TribeLogic.Reputation(State, v.tribe);
            Populate();
        }

        // ───────── 성채 · 라인 만들기 ─────────

        /// <summary>진영(방어기지) 둘레의 돌 성벽과 망루. 맞은편 진영(toward) 쪽 세 라인이 들어오는 자리는 문으로 비워 둔다</summary>
        void BuildFortress(Tribe ally, Village a, Vector3 toward, ref Transform root)
        {
            if (root) Destroy(root.gameObject);
            if (a == null) return;
            root = new GameObject($"Fortress_{ally}").transform;
            root.SetParent(transform, false);
            root.position = a.center;
            var _fortressRoot = root;

            var stone = new Color(0.55f, 0.55f, 0.58f);
            var dark = new Color(0.4f, 0.4f, 0.43f);
            const float radius = 30f;
            const int segments = 28;
            Vector3 toEnemy = FlatDir(a.center, toward);
            for (int i = 0; i < segments; i++)
            {
                float ang = (i + 0.5f) / segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                // 문: 적 쪽 세 방향 (가운데, 좌우 40도)
                float off = Vector3.SignedAngle(toEnemy, dir, Vector3.up);
                if (Mathf.Abs(off) < 7f || Mathf.Abs(Mathf.Abs(off) - 40f) < 7f) continue;
                var wall = Part(PrimitiveType.Cube, "Wall", _fortressRoot, dir * radius + Vector3.up * 2.5f,
                    new Vector3(radius * 2f * Mathf.PI / segments + 0.4f, 5f, 1.6f), stone);
                wall.transform.localRotation = Quaternion.LookRotation(dir);
                // 성가퀴
                var crenel = Part(PrimitiveType.Cube, "Crenel", _fortressRoot, dir * radius + Vector3.up * 5.6f,
                    new Vector3(1.2f, 1.2f, 1.7f), dark);
                crenel.transform.localRotation = Quaternion.LookRotation(dir);
            }
            // 둘레 망루 네 개
            for (int i = 0; i < 4; i++)
            {
                float ang = (i * 90f + 45f) * Mathf.Deg2Rad;
                var at = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * radius;
                Part(PrimitiveType.Cylinder, "Tower", _fortressRoot, at + Vector3.up * 4.5f, new Vector3(4f, 4.5f, 4f), stone);
                Part(PrimitiveType.Cylinder, "TowerTop", _fortressRoot, at + Vector3.up * 9.4f, new Vector3(4.8f, 0.4f, 4.8f), dark);
                Part(PrimitiveType.Cube, "TowerFlag", _fortressRoot, at + Vector3.up * 11.5f, new Vector3(1.6f, 1f, 0.06f), TribeLook.Skin(ally));
            }
        }

        /// <summary>성채에서 적 진영 쪽으로 세 갈래 라인과 라인마다 편든 쪽 마을</summary>
        void BuildLanes(Tribe ally)
        {
            foreach (var l in _lanes)
                if (l.root) Destroy(l.root.gameObject);
            _lanes.Clear();
            var a = _villages[(int)ally];
            if (a == null) return;

            var s = Settings;
            Vector3 fwd = FlatDir(a.center, _warMap.enemyCamp);
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            float length = Vector3.Distance(Flat(a.center), Flat(_warMap.enemyCamp));
            for (int i = -1; i <= 1; i++)
            {
                Vector3 villageAt = a.center + fwd * (length * s.warLaneVillageAt) + side * (i * s.warLaneSpread);
                Vector3 start = _warMap.enemyCamp - fwd * s.warSpawnAhead + side * (i * s.warLaneSpread * 0.6f);
                Vector3 gate = a.center + Quaternion.AngleAxis(i * 40f, Vector3.up) * fwd * 32f;
                var v = BuildVillage(ally, villageAt, register: false, name: $"LaneVillage_{i + 1}");
                var lane = new Lane { village = v, start = start, gate = gate };
                lane.root = v.root;
                lane.flagPole = lane.root ? lane.root.Find("FlagPivot") : null;
                if (v.flag) Tint(v.flag, TribeLook.Skin(ally));

                // 적 전진기지: 적 성채에서 같은 라인을 따라 나온 자리 (편든 쪽 마을과 마주 본다)
                Tribe enemy = State.war.Enemy(ally);
                Vector3 baseAt = _warMap.enemyCamp - fwd * (length * s.warEnemyBaseAt) + side * (i * s.warLaneSpread * 0.8f);
                lane.enemyBase = BuildVillage(enemy, baseAt, register: false, name: $"EnemyBase_{i + 1}");
                if (lane.enemyBase.flag) Tint(lane.enemyBase.flag, TribeLook.Skin(enemy));
                _lanes.Add(lane);

                // 길: 적 출발점 → 적 전진기지 → 마을 → 성채 문 (짓밟힌 흙, 콜라이더 없음)
                Road(lane.root, start, lane.enemyBase.center, 14f);
                Road(lane.root, lane.enemyBase.center, v.center, 14f);
                Road(lane.root, v.center, gate, 12f);
            }
        }

        void Road(Transform parent, Vector3 from, Vector3 to, float width)
        {
            Vector3 d = Flat(to) - Flat(from);
            if (d.sqrMagnitude < 1f) return;
            var road = Part(PrimitiveType.Cube, "LaneRoad", null, Vector3.zero, new Vector3(width, 0.04f, d.magnitude), new Color(0.45f, 0.36f, 0.24f));
            road.transform.SetParent(parent ? parent : transform, true);
            road.transform.SetPositionAndRotation(new Vector3((from.x + to.x) * 0.5f, 0.03f, (from.z + to.z) * 0.5f), Quaternion.LookRotation(d));
            road.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>다시 날 때: 라인 마을을 되살리고 병사·주민을 세운다 (Populate가 부른다)</summary>
        void PopulateLanes()
        {
            var s = Settings;
            foreach (var l in _lanes)
            {
                l.hits = 0;
                l.retake = 0;
                l.fallen = false;
                var v = l.village;
                if (v.flag) Tint(v.flag, TribeLook.Skin(v.tribe)); // 점령됐던 마을도 다시 편든 쪽으로
                for (int i = 0; i < 3; i++) Spawn(v, Around(v.center, 9f), false, false);
                for (int i = 0; i < s.warLaneSoldiers; i++) Spawn(v, Around(v.center, 12f), true, false);

                // 적 전진기지: 되살리고 수비대를 세운다 (드래곤과 편든 쪽 병사를 쏜다)
                l.enemyFallen = false;
                l.enemyHits = 0;
                l.enemyRetake = 0;
                var b = l.enemyBase;
                if (b != null)
                {
                    if (b.flag) Tint(b.flag, TribeLook.Skin(b.tribe));
                    for (int i = 0; i < 2; i++) Spawn(b, Around(b.center, 9f), false, false);
                    GarrisonBase(b, b.tribe, s.warLaneSoldiers);
                }

                // 라인 탑: 길 옆에 편든 쪽 탑(마을 앞)과 적 탑(적 전진기지 앞)이 서로를 바라본다
                var st = State;
                if (st == null || st.war.status != WarStatus.Joined) continue;
                Vector3 far = b != null ? b.center : l.start;
                Vector3 dir = FlatDir(v.center, far);
                Vector3 side = Vector3.Cross(Vector3.up, dir) * 6f;
                l.allyTower = BuildTower(v.tribe, Vector3.Lerp(v.center, far, s.warAllyTowerAt) + side, dir);
                l.enemyTower = BuildTower(st.war.Enemy(v.tribe), Vector3.Lerp(v.center, far, s.warEnemyTowerAt) + side, -dir);
            }
        }

        // ───────── 적 무리 ─────────

        /// <summary>무리 하나를 세 라인에 나눠 보낸다. 살아 있는 침입자가 너무 많으면 그만큼 덜 보낸다</summary>
        void SpawnWarWave(Tribe ally, Tribe enemy, int wave)
        {
            var e = _villages[(int)enemy];
            if (e == null || _lanes.Count == 0) return;
            var s = Settings;

            int total = Mathf.Min(TribeLogic.WarRaidSize(wave, s), Mathf.Max(0, s.warMaxRaiders - RaidersAlive));
            int width = Mathf.Max(1, s.warRankWidth);
            for (int li = 0; li < _lanes.Count; li++)
            {
                var lane = _lanes[li];
                int n = total / _lanes.Count + (li < total % _lanes.Count ? 1 : 0);
                // 점령한 마을이 있으면 거기서 곧장 성채 문으로. 제 전진기지를 빼앗겼으면 먼저 되찾으러 간다
                Vector3 from = LaneSpawn(lane);
                bool retake = lane.enemyFallen && lane.enemyBase != null;
                Vector3 target = retake ? lane.enemyBase.center : lane.fallen ? lane.gate : lane.village.center;
                Vector3 dir = FlatDir(from, target);
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                for (int i = 0; i < n; i++)
                {
                    int row = i / width;
                    int inRow = Mathf.Min(width, n - row * width);
                    float lateral = ((i % width) - (inRow - 1) * 0.5f) * 2.4f + Random.Range(-0.5f, 0.5f);
                    float back = row * 2.8f + Random.Range(0f, 0.8f);
                    var m = Spawn(e, from + side * lateral - dir * back, true, false);
                    if (!m) continue;
                    MakeRaider(m, target + side * (lateral * 0.4f));
                    m.lane = li;
                    m.baseRetake = retake;
                    m.pastVillage = !retake && lane.fallen;
                }
            }
        }

        /// <summary>
        /// 라인 침입자가 목표에 닿음. 마을이 버티면 마을을 치고 사라진다(true).
        /// 마을이 이미 무너졌으면 성채 문으로 방향을 돌린다(true). 성채에 닿은 거면 false (뚫림 처리)
        /// </summary>
        bool LaneArrive(TribeMember m)
        {
            if (m.lane < 0 || m.lane >= _lanes.Count) return false;
            if (m.baseRetake)
            {
                // 빼앗긴 제 전진기지에 닿음: 쳐서 되찾는다 (이미 되찾았으면 편든 쪽 마을로 향한다)
                var l = _lanes[m.lane];
                if (l.enemyFallen)
                {
                    m.pendingVanish = true;
                    if (++l.enemyRetake >= Mathf.Max(1, Settings.warVillageHits)) RetakeEnemyBase(l);
                }
                else ToVillage(m, l);
                return true;
            }
            if (m.pastVillage) return false;
            var lane = _lanes[m.lane];
            if (lane.fallen)
            {
                ToGate(m, lane);
                return true;
            }
            m.pendingVanish = true;
            if (++lane.hits >= Mathf.Max(1, Settings.warVillageHits)) FallVillage(lane);
            return true;
        }

        /// <summary>길을 가는 동안 마을이 무너졌으면 곧장 성채 문으로</summary>
        void LaneRetarget(TribeMember m)
        {
            if (m.lane < 0 || m.lane >= _lanes.Count) return;
            var lane = _lanes[m.lane];
            if (m.baseRetake)
            {
                if (!lane.enemyFallen) ToVillage(m, lane); // 다른 병사들이 먼저 되찾았다
                return;
            }
            if (m.pastVillage) return;
            if (lane.fallen) ToGate(m, lane);
        }

        /// <summary>되찾기를 마친 적 병사: 편든 쪽 마을로 (마을이 무너졌으면 성채 문으로)</summary>
        void ToVillage(TribeMember m, Lane lane)
        {
            m.baseRetake = false;
            if (lane.fallen)
            {
                ToGate(m, lane);
                return;
            }
            Vector3 side = Vector3.Cross(Vector3.up, FlatDir(lane.enemyBase.center, lane.village.center));
            m.home = lane.village.center + side * Random.Range(-3f, 3f);
        }

        /// <summary>전진기지 수비대: 기지에 남아 쳐들어오는 상대와 드래곤을 쏜다</summary>
        void GarrisonBase(Village b, Tribe tribe, int count)
        {
            var who = _villages[(int)tribe];
            for (int i = 0; i < count; i++)
            {
                var g = Spawn(who ?? b, Around(b.center, 10f), true, false);
                if (!g) continue;
                g.villageCenter = b.center;
                g.home = g.transform.position;
                // 적 수비대는 garrison (편든 쪽 병사·탑이 노린다). 편든 쪽이 빼앗은 기지의 수비대는 보통 병사처럼 지킨다
                var st = State;
                g.garrison = st != null && st.war.status == WarStatus.Joined && tribe != st.war.joined;
            }
        }

        /// <summary>
        /// 편든 쪽이 적 전진기지를 빼앗음: 적 수비대가 쓰러지고, 깃발이 편든 쪽 색으로 바뀌고, 편든 쪽 수비대가 선다.
        /// 승률이 오르고, 그 라인의 적 무리는 이 기지를 먼저 되찾으러 온다
        /// </summary>
        void CaptureEnemyBase(Lane lane)
        {
            var b = lane.enemyBase;
            if (lane.enemyFallen || b == null) return;
            lane.enemyFallen = true;
            lane.enemyHits = 0;
            lane.enemyRetake = 0;
            foreach (var m in _members)
            {
                if (!m || m.villageCenter != b.center || m.IsRaider) continue;
                KnockDown(m);
                m.downUntil = float.MaxValue;
                m.garrison = false;
            }
            var st = State;
            if (st == null || st.war.status != WarStatus.Joined) return;
            if (b.flag) Tint(b.flag, TribeLook.Skin(st.war.joined));
            GarrisonBase(b, st.war.joined, Settings.warOccupyGarrison);
            DragonRecipe.Care.DragonCare.ReportWarGain(Settings.warPushGain);
            var e = _villages[(int)b.tribe];
            if (e != null) e.flash = 1f;
        }

        /// <summary>적이 빼앗긴 전진기지를 되찾음: 편든 쪽 수비대가 쓰러지고 적 수비대가 다시 선다</summary>
        void RetakeEnemyBase(Lane lane)
        {
            var b = lane.enemyBase;
            if (!lane.enemyFallen || b == null) return;
            lane.enemyFallen = false;
            lane.enemyHits = 0;
            lane.enemyRetake = 0;
            if (b.flag) Tint(b.flag, TribeLook.Skin(b.tribe));
            foreach (var m in _members)
            {
                if (!m || m.villageCenter != b.center || m.IsRaider || m.Tribe == b.tribe) continue;
                KnockDown(m);
                m.downUntil = float.MaxValue;
            }
            GarrisonBase(b, b.tribe, Settings.warOccupyGarrison);
        }

        void ToGate(TribeMember m, Lane lane)
        {
            m.pastVillage = true;
            Vector3 side = Vector3.Cross(Vector3.up, FlatDir(lane.village.center, lane.gate));
            m.home = lane.gate + side * Random.Range(-3f, 3f);
        }

        /// <summary>
        /// 라인 마을이 무너짐: 적 종족이 점령한다. 주민·병사가 쓰러지고, 깃발이 적 색으로 바뀌고,
        /// 적 수비대가 서서 드래곤을 쏜다. 그 라인의 다음 무리는 이 마을에서 나온다. 한 번 뚫린 것으로 센다
        /// </summary>
        void FallVillage(Lane lane)
        {
            if (lane.fallen) return;
            lane.fallen = true;
            foreach (var m in _members)
            {
                if (!m || m.IsRaider || m.villageCenter != lane.village.center) continue;
                KnockDown(m);
                m.downUntil = float.MaxValue; // 이번 비행 동안은 일어나지 않는다
            }
            var st = State;
            if (st == null || st.war.status != WarStatus.Joined) return;
            Tribe enemy = st.war.Enemy(st.war.joined);
            if (lane.village.flag) Tint(lane.village.flag, TribeLook.Skin(enemy));

            // 점령 수비대: 마을에 남아 드래곤을 쏜다 (참전한 드래곤은 적 편이 단계와 상관없이 쏜다)
            var e = _villages[(int)enemy];
            if (e != null)
            {
                for (int i = 0; i < Settings.warOccupyGarrison; i++)
                {
                    var g = Spawn(e, Around(lane.village.center, 10f), true, false);
                    if (!g) continue;
                    g.villageCenter = lane.village.center;
                    g.garrison = true;
                }
            }
            Breach(st.war.joined);
        }

        // ───────── 편든 쪽 무리 ─────────

        /// <summary>
        /// 편든 쪽도 무리마다 성채 문에서 세 라인으로 병사를 보낸다 (적보다 적다).
        /// 자기 마을이면 가서 지키고, 점령된 마을이면 쳐서 되찾는다
        /// </summary>
        void SpawnAllyWave(Tribe ally, int wave)
        {
            var a = _villages[(int)ally];
            if (a == null || _lanes.Count == 0) return;
            var s = Settings;
            int alive = 0;
            foreach (var m in _members)
                if (m && m.marcher && !m.IsDown) alive++;
            int total = Mathf.Min(s.warAllyBaseSize + wave * s.warAllyGrowth, Mathf.Max(0, s.warMaxAllies - alive));
            for (int li = 0; li < _lanes.Count; li++)
            {
                var lane = _lanes[li];
                int n = total / _lanes.Count + (li < total % _lanes.Count ? 1 : 0);
                Vector3 dir = FlatDir(lane.gate, lane.village.center);
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                for (int i = 0; i < n; i++)
                {
                    float lateral = (i - (n - 1) * 0.5f) * 2.4f + Random.Range(-0.4f, 0.4f);
                    var m = Spawn(a, lane.gate + side * lateral - dir * Random.Range(0f, 3f), true, false);
                    if (!m) continue;
                    m.marcher = true;
                    m.lane = li;
                    m.home = lane.village.center + side * (lateral * 0.4f);
                }
            }
        }

        /// <summary>
        /// 행군하는 편든 쪽 병사: 라인 마을로 간 뒤(점령됐으면 되찾고) 적 진영으로 쳐들어간다.
        /// 침입자·수비대가 사거리 안이면 쏘고, 적 탑 앞에 닿으면 무너질 때까지 친다
        /// </summary>
        void UpdateMarcher(TribeMember m, float dt, Vector3 pos)
        {
            var st = State;
            if (m.pendingVanish || st == null || st.war.status != WarStatus.Joined)
            {
                SetPose(m, pos, m.transform.rotation, 0f);
                return;
            }
            Vector3 to = m.home - pos;
            to.y = 0f;
            if (to.magnitude <= Settings.breachRadius)
            {
                MarcherArrive(m, pos);
                return;
            }
            Vector3 face = to;
            float speedScale = 1f;
            if (TryDefend(m, dt, pos, out var aim) && m.aim > 0f)
            {
                face = aim;
                speedScale = 0.35f;
            }
            else if (SiegeTarget(m, pos) is WarTower tower)
            {
                // 적 탑 앞: 멈춰서 친다
                face = Siege(m, dt, pos, tower);
                speedScale = 0f;
            }
            pos += to.normalized * RaidSpeed * speedScale * DragonFear.ScaleAt(pos) * dt;
            float bob = Mathf.Abs(Mathf.Sin(Time.time * 7f + m.phase)) * 0.12f;
            var rot = face.sqrMagnitude > 0.001f ? Quaternion.Slerp(m.transform.rotation, Quaternion.LookRotation(face), 6f * dt) : m.transform.rotation;
            SetPose(m, pos, rot, bob);
            AnimateWeapon(m, dt);
        }

        /// <summary>
        /// 행군 목표에 닿음. 라인 마을: 점령돼 있으면 치고 사라진다(되찾기), 아니면 지나서 적 진영으로 향한다.
        /// 적 진영: 쳐들어가 사라진다 (역습, warPushesPerGain명마다 승률이 오른다)
        /// </summary>
        void MarcherArrive(TribeMember m, Vector3 pos)
        {
            if (m.lane < 0 || m.lane >= _lanes.Count)
            {
                m.marcher = false;
                return;
            }
            var lane = _lanes[m.lane];
            if (m.pastBase || (m.pastVillage && lane.enemyBase == null))
            {
                // 적 성채에 닿음 (역습)
                m.pendingVanish = true;
                var st = State;
                if (st != null && st.war.status == WarStatus.Joined) PushReached(st.war.Enemy(st.war.joined));
                return;
            }
            if (m.pastVillage)
            {
                // 적 전진기지에 닿음: 버티면 치고 사라진다 (warVillageHits명이면 빼앗는다), 이미 빼앗았으면 지나서 적 성채로
                if (!lane.enemyFallen)
                {
                    m.pendingVanish = true;
                    if (++lane.enemyHits >= Mathf.Max(1, Settings.warVillageHits)) CaptureEnemyBase(lane);
                    return;
                }
                m.pastBase = true;
                Vector3 toCamp = Vector3.Cross(Vector3.up, FlatDir(lane.enemyBase.center, lane.start));
                m.home = lane.start + toCamp * Random.Range(-4f, 4f);
                return;
            }
            if (lane.fallen)
            {
                m.pendingVanish = true;
                if (++lane.retake >= Mathf.Max(1, Settings.warVillageHits)) RetakeVillage(lane);
                return;
            }
            // 마을을 지나 적 전진기지로 (가는 길의 적 탑부터 부순다). 빼앗은 기지면 곧장 적 진영으로
            m.pastVillage = true;
            Vector3 next = lane.enemyBase != null && !lane.enemyFallen ? lane.enemyBase.center : lane.start;
            if (lane.enemyBase != null && lane.enemyFallen) m.pastBase = true;
            Vector3 side = Vector3.Cross(Vector3.up, FlatDir(lane.village.center, next));
            m.home = next + side * Random.Range(-4f, 4f);
        }

        /// <summary>점령된 라인 마을을 되찾음: 깃발이 편든 쪽 색으로 돌아오고, 수비대가 쓰러지고, 적 무리는 다시 적 진영에서 나온다</summary>
        void RetakeVillage(Lane lane)
        {
            if (!lane.fallen) return;
            lane.fallen = false;
            lane.hits = 0;
            lane.retake = 0;
            if (lane.village.flag) Tint(lane.village.flag, TribeLook.Skin(lane.village.tribe));
            foreach (var m in _members)
            {
                if (!m || !m.garrison || m.villageCenter != lane.village.center) continue;
                KnockDown(m);
                m.downUntil = float.MaxValue;
                m.garrison = false;
            }
            // 성채로 가던 그 라인의 침입자는 그대로 성채로, 새로 오는 무리는 다시 마을부터
        }

        /// <summary>그 라인의 적 무리가 나오는 자리: 점령한 마을(성채 쪽 끝), 아니면 적 진영 앞</summary>
        Vector3 LaneSpawn(Lane lane)
        {
            if (lane.fallen) return lane.village.center + FlatDir(lane.village.center, lane.gate) * 10f;
            // 제 전진기지가 서 있으면 거기서 나온다 (빼앗겼으면 성채 앞에서 나와 되찾으러 간다)
            if (lane.enemyBase != null && !lane.enemyFallen) return lane.enemyBase.center + FlatDir(lane.enemyBase.center, lane.village.center) * 10f;
            return lane.start;
        }

        /// <summary>침입자가 성채에 닿음. 전쟁 맵은 군대가 크니 여러 명이 닿아야 한 번 뚫린 것으로 센다</summary>
        void RaiderReached(Tribe ally)
        {
            if (_warMap && ++_reachedSinceBreach < Mathf.Max(1, Settings.warRaidersPerBreach)) return;
            _reachedSinceBreach = 0;
            Breach(ally);
        }

        /// <summary>병사를 침입자로: 목표 지점으로 행군하며 드래곤을 쏜다. 멀리서도 보이게 횃불을 든다</summary>
        void MakeRaider(TribeMember m, Vector3 target)
        {
            m.IsRaider = true;
            m.home = target;
            m.reload = Random.Range(1f, 3f);
            var torch = Part(PrimitiveType.Cube, "Torch", m.transform, new Vector3(-0.35f, 2.3f, 0.1f), new Vector3(0.22f, 0.35f, 0.22f), new Color(1f, 0.55f, 0.1f));
            torch.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>침입자가 드래곤 대신 쏠 편든 쪽 주민·병사 (사거리 안 가장 가까운). 없으면 null</summary>
        TribeMember NearestAlly(Vector3 pos, Tribe ally, float range)
        {
            TribeMember best = null;
            float bestD = range * range;
            foreach (var o in _members)
            {
                if (!o || o.IsRaider || o.IsDown || o.Tribe != ally) continue;
                float d = (o.transform.position - pos).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = o;
                }
            }
            return best;
        }

        /// <summary>적 화살이 편든 쪽 주민·병사에 맞았는지. 맞으면 쓰러뜨린다</summary>
        bool HitAlly(Vector3 from, Vector3 to, Tribe ally)
        {
            foreach (var o in _members)
            {
                if (!o || o.IsRaider || o.IsDown || o.Tribe != ally) continue;
                if (DragonRecipe.Hostile.HostileRules.SegmentDistance(from, to, o.transform.position + Vector3.up * 1f) > 0.9f) continue;
                KnockDown(o);
                return true;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static Vector3 FlatDir(Vector3 from, Vector3 to)
        {
            Vector3 d = Flat(to) - Flat(from);
            return d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward;
        }
    }
}
