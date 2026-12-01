using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Food;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// [임시 풍경] 비행 맵의 먼 둥지들. 고향 절벽 앞쪽 멀리 바위산 둥지를 세우고, 둘레를 환경(숲·호수·화산·고원)에 맞게 꾸민다.
    /// - 둥지 화면에서 고른 둥지의 바위산에서 출발하고, 야생 동물·적은 그 둥지 둘레에 나온다 (종족 마을과 가축은 고향 그대로).
    /// - 둥지마다 멀리서도 보이는 랜드마크(고목·돌 아치·화산·떠 있는 수정, NestLandmark)가 서 있고, 가까이 날아가면 찾은 것으로 저장되며 둥지 화로에 불이 붙는다.
    /// - 평지 전체에 나무·바위·덤불이 깔리고(NestScatter), 둥지 사이 길목에는 야생 동물 무리가 산다 (NestRoutes).
    /// 프리미티브로 만든 자리표시용. 비행 씬(FlightSession)이 열릴 때 스스로 붙고, 전쟁 맵에는 붙지 않는다.
    /// 나무·바위·연못은 'World' 아래에 이름 규칙(Tree_ · Rock_ · Spire_ · Pond)대로 세워서 서식지 찾기·물속 풍경·정적 배칭이 그대로 쓴다.
    /// </summary>
    public class NestWorld : MonoBehaviour
    {
        /// <summary>이번 비행 씬에서 출발하는 둥지 (둥지 세계가 없는 씬이면 null)</summary>
        public static NestSite Site { get; private set; }
        public static NestWorld Active { get; private set; }

        /// <summary>둥지에서 도약 지점(바위산 끝)까지 = 고향 절벽과 같은 도움닫기 길이</summary>
        public const float RunUpLength = 28f;
        /// <summary>둥지 오브젝트(드래곤이 서는 자리)가 바닥보다 높은 만큼</summary>
        const float StandHeight = 1.2f;
        /// <summary>땅을 넓힌 한 변 길이 (m). 먼 둥지까지 땅이 이어지게</summary>
        const float GroundSize = 20000f;
        FlightSession _session;
        readonly List<NestLandmark> _landmarks = new List<NestLandmark>();
        public IReadOnlyList<NestLandmark> Landmarks => _landmarks;
        public NestRoutes Routes { get; private set; }
        public NestScatter Scatter { get; private set; }
        readonly Dictionary<Color, Material> _tinted = new Dictionary<Color, Material>();
        Material _base;
        Material _water;
        Material _nest;
        Material _jumpZone;
        Material _jumpLine;

        // ───────── 자동 부착 ─────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            Site = null;
            Active = null;
            HabitatMap.BeforeScan = EnsureBuilt; // 연못·나무를 찾는 쪽이 먼저 불려도 먼 둥지 풍경이 들어 있게
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() => EnsureBuilt();

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureBuilt();

        /// <summary>비행 씬이면 둥지 세계를 한 번 세운다 (여러 번 불러도 한 번)</summary>
        public static void EnsureBuilt()
        {
            if (Active) return;
            if (FindAnyObjectByType<DragonRecipe.Tribes.WarMap>()) return; // 전쟁 맵은 진영 절벽에서만
            var session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            var go = new GameObject("NestWorld");
            Active = go.AddComponent<NestWorld>();
            Active.Setup(session);
        }

        void OnDestroy()
        {
            if (Active != this) return;
            Active = null;
            Site = null;
        }

        // ───────── 세우기 ─────────

        /// <summary>둥지 높이 업그레이드로 지금 출발 둥지가 올라간 높이 (m)</summary>
        public static float Lift { get; private set; }

        /// <summary>둥지 바닥: 출발 둥지는 높이 업그레이드만큼 올라가 있다</summary>
        static Vector3 FloorOf(NestSite site) => site.nestFloor + (site == Site ? Vector3.up * Lift : Vector3.zero);

        /// <summary>
        /// 고향 둥지를 높인다: 절벽 벽을 높인 자리에 다시 세우고(동굴·발판이 그만큼 올라간다),
        /// 둥지 자리·도약 구간 표시·출발 지점을 같이 올린다. 정적 배칭으로 묶이기 전에 한다
        /// </summary>
        void LiftHome(Transform world)
        {
            if (Lift <= 0f || !_session.nest || !_session.launchEdge) return;
            var cliff = world.Find(CliffWall.RootName);
            var ring = world.Find("NestRing");
            if (!cliff || !ring) return;
            Material MatOf(string name)
            {
                var t = cliff.Find(name);
                var r = t ? t.GetComponent<Renderer>() : null;
                return r ? r.sharedMaterial : null;
            }
            var rock = MatOf("WallBelow") ?? _base;
            var cave = MatOf("CaveFloor") ?? rock;
            var up = Vector3.up * Lift;
            var floor = new Vector3(ring.position.x, ring.position.y - 0.15f, ring.position.z) + up;
            float edgeZ = _session.launchEdge.position.z;

            cliff.name = CliffWall.RootName + "_Low";
            cliff.gameObject.SetActive(false);
            Destroy(cliff.gameObject);
            CliffWall.Build(world, floor, edgeZ, rock, cave);

            foreach (var name in new[] { "NestRing", "JumpZone", "JumpLine", RunwayDressing.RootName })
            {
                var t = world.Find(name);
                if (t) t.position += up;
            }
            _session.nest.position += up;
            _session.launchEdge.position += up;
            if (_session.dragon) _session.dragon.transform.position += up;
        }

        /// <summary>강가 모래띠 색</summary>
        static readonly Color RiverBank = new Color(0.8f, 0.74f, 0.55f);

        /// <summary>
        /// 고향 강: 절벽 아래에서 흘러나와 깊은 웅덩이 셋을 지나 동쪽 바다(<see cref="NestSea"/>)로 흘러든다.
        /// 씬에 있던 둥근 연못 둘(Pond · Pond2)은 끄고, 그 자리를 강의 큰 웅덩이로 삼는다 (물 모양과 판정이 하나로 맞는다).
        /// 물길에 서 있던 나무·바위는 물속 풍경을 만들 때 치워진다 (PondUnderwater.ClearObstacles).
        /// </summary>
        void BuildHomeRiver(Transform world)
        {
            var a = world.Find("Pond");
            var b = world.Find("Pond2");
            if (a) a.gameObject.SetActive(false);
            if (b) b.gameObject.SetActive(false);
            // 강과 바다를 한 덩어리로 세운다: 하구가 둥글게 이어지고 겹치는 면이 없다
            NestRivers.BuildWater(world, "home", NestRivers.HomeWater, _water, Tint(RiverBank), 0.03f);
        }

        void Setup(FlightSession session)
        {
            _session = session;
            Site = DragonCare.IsLoaded ? DragonCare.CurrentNest : NestCatalog.Home;
            Lift = DragonCare.IsLoaded ? Mathf.Max(0f, DragonCare.Upgrades.nestLift) : 0f;

            var worldGo = GameObject.Find(WorldBatcher.RootName);
            var world = worldGo ? worldGo.transform : transform;
            GrabMaterials(world);
            WidenGround(world);
            if (Site.IsHome) LiftHome(world);
            BuildHomeRiver(world);

            NestSite previous = NestCatalog.Home;
            foreach (var site in NestCatalog.All)
            {
                if (site.IsHome) continue;
                BuildRegion(site, world);
                if (site.side) continue; // 곁가지 둥지(동굴)는 큰 길의 협곡·랜드마크가 없다
                // 둥지를 잇던 상자 모양 협곡 벽은 없앴다: 절벽·산맥은 들판 곳곳에 자연스럽게 놓인다 (NestPeaks)
                _landmarks.Add(NestLandmark.Build(site, transform, _base));
            }
            // 들판의 산·산맥·절벽·바위 봉우리·언덕, 고향 둥지를 품은 절벽
            NestPeaks.Build(world, Tint);
            BuildHomeCliffs(world);
            Routes = gameObject.AddComponent<NestRoutes>();
            Routes.Setup(session);
            Physics.SyncTransforms(); // 같은 프레임의 먹이 배치 레이가 새 바위산·나무에 걸리게

            if (!Site.IsHome) StartFrom(Site);
            else if (session.spawner) session.spawner.siteRareScale = 1f;
            RefreshLandmarks();
            // 평지 전체의 나무·바위·덤불 (출발 자리가 정해진 뒤에: 드래곤 둘레부터 채운다)
            Scatter = gameObject.AddComponent<NestScatter>();
            Scatter.Setup(session, _base);
            Physics.SyncTransforms();
            gameObject.AddComponent<NestStorm>().Setup(session, _base);
        }

        /// <summary>먼 둥지에서 출발: 바위산 위 둥지·도약 지점을 쓰고, 야생 동물을 그 둘레로 옮긴다</summary>
        void StartFrom(NestSite site)
        {
            var fwd = site.Forward;
            var rot = Quaternion.Euler(0f, site.yaw, 0f);
            var nest = new GameObject("Nest_" + site.id).transform;
            nest.SetParent(transform, false);
            nest.SetPositionAndRotation(FloorOf(site) + Vector3.up * StandHeight, rot);
            var edge = new GameObject("LaunchEdge_" + site.id).transform;
            edge.SetParent(transform, false);
            edge.SetPositionAndRotation(nest.position + fwd * RunUpLength, rot);
            _session.nest = nest;
            _session.launchEdge = edge;
            // 따라오는 카메라가 시작할 때 고향 절벽을 비추지 않게 드래곤을 미리 옮겨 둔다 (Park는 FlightSession.Start에서)
            if (_session.dragon) _session.dragon.transform.SetPositionAndRotation(nest.position, rot);

            var spawner = _session.spawner;
            if (spawner)
            {
                var weights = new Dictionary<string, float>();
                foreach (var f in site.foods) weights[f.id] = f.weight;
                spawner.SetWildArea(site.areaCenter, site.areaSize, site.nestFloor, weights);
                spawner.count = site.preyCount;
                spawner.siteRareScale = site.rareScale;
            }
        }

        void GrabMaterials(Transform world)
        {
            Material Of(string name)
            {
                var t = world.Find(name);
                var r = t ? t.GetComponentInChildren<Renderer>() : null;
                return r ? r.sharedMaterial : null;
            }
            var ground = Of("Ground");
            _base = ground ? ground : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            _water = Of("Pond") ?? Tint(new Color(0.25f, 0.5f, 0.75f));
            _nest = Of("NestRing") ?? Tint(new Color(0.55f, 0.4f, 0.25f));
            _jumpZone = Of("JumpZone") ?? Tint(new Color(1f, 0.85f, 0.3f));
            _jumpLine = Of("JumpLine") ?? Tint(Color.white);
        }

        Material Tint(Color c)
        {
            if (_tinted.TryGetValue(c, out var m)) return m;
            m = new Material(_base) { color = c, name = "Nest_" + ColorUtility.ToHtmlStringRGB(c) };
            _tinted[c] = m;
            return m;
        }

        /// <summary>1km 땅을 넓혀 먼 둥지까지 이어지게 한다 (정적 배칭으로 묶이기 전에)</summary>
        static void WidenGround(Transform world)
        {
            var ground = world.Find("Ground");
            if (!ground) return;
            float scale = GroundSize / 10f; // 기본 Plane = 10m
            var s = ground.localScale;
            if (s.x < scale) ground.localScale = new Vector3(scale, s.y, scale);
        }

        // ───────── 환경 ─────────

        struct Look
        {
            public Color ground, trunk, crown, rock, crag, spireTop;
            public int trees, rocks, ponds, spires;
            public float treeMin, treeMax, crownMin, crownMax, rockMin, rockMax, pondMin, pondMax;
            /// <summary>바위를 가늘고 높게, 비스듬히 (수정)</summary>
            public bool crystal;
        }

        static Look LookOf(NestBiome b)
        {
            switch (b)
            {
                case NestBiome.MistForest:
                    return new Look
                    {
                        ground = new Color(0.2f, 0.36f, 0.2f), trunk = new Color(0.25f, 0.18f, 0.12f), crown = new Color(0.12f, 0.3f, 0.15f),
                        rock = new Color(0.42f, 0.46f, 0.4f), crag = new Color(0.35f, 0.37f, 0.33f),
                        trees = 120, rocks = 15, ponds = 1, spires = 0,
                        treeMin = 8f, treeMax = 14f, crownMin = 4f, crownMax = 7f, rockMin = 2f, rockMax = 5f, pondMin = 40f, pondMax = 55f
                    };
                case NestBiome.MirrorLake:
                    return new Look
                    {
                        ground = new Color(0.42f, 0.6f, 0.42f), trunk = new Color(0.9f, 0.9f, 0.86f), crown = new Color(0.55f, 0.78f, 0.4f),
                        rock = new Color(0.7f, 0.72f, 0.74f), crag = new Color(0.55f, 0.58f, 0.6f),
                        trees = 40, rocks = 20, ponds = 3, spires = 0,
                        treeMin = 6f, treeMax = 10f, crownMin = 3f, crownMax = 4.5f, rockMin = 2f, rockMax = 5f, pondMin = 60f, pondMax = 90f
                    };
                case NestBiome.EmberPeak:
                    return new Look
                    {
                        ground = new Color(0.24f, 0.17f, 0.15f), trunk = new Color(0.1f, 0.08f, 0.08f), crown = new Color(0.45f, 0.18f, 0.08f),
                        rock = new Color(0.2f, 0.18f, 0.18f), crag = new Color(0.16f, 0.13f, 0.13f), spireTop = new Color(1f, 0.45f, 0.1f),
                        trees = 14, rocks = 45, ponds = 0, spires = 8,
                        treeMin = 4f, treeMax = 7f, crownMin = 1.5f, crownMax = 2.5f, rockMin = 3f, rockMax = 9f
                    };
                case NestBiome.RockCave:
                    return new Look
                    {
                        ground = new Color(0.36f, 0.44f, 0.33f), trunk = new Color(0.3f, 0.22f, 0.15f), crown = new Color(0.22f, 0.4f, 0.24f),
                        rock = new Color(0.5f, 0.49f, 0.46f), crag = new Color(0.41f, 0.39f, 0.37f),
                        trees = 55, rocks = 40, ponds = 1, spires = 0,
                        treeMin = 6f, treeMax = 11f, crownMin = 3f, crownMax = 5f, rockMin = 2f, rockMax = 7f, pondMin = 40f, pondMax = 55f
                    };
                default: // MoonHighland
                    return new Look
                    {
                        ground = new Color(0.74f, 0.76f, 0.86f), trunk = new Color(0.85f, 0.86f, 0.92f), crown = new Color(0.62f, 0.72f, 0.95f),
                        rock = new Color(0.6f, 0.55f, 0.9f), crag = new Color(0.5f, 0.5f, 0.62f), spireTop = new Color(0.8f, 0.9f, 1f),
                        trees = 45, rocks = 30, ponds = 2, spires = 4, crystal = true,
                        treeMin = 6f, treeMax = 11f, crownMin = 3f, crownMax = 5f, rockMin = 2f, rockMax = 5f, pondMin = 45f, pondMax = 60f
                    };
            }
        }

        void BuildRegion(NestSite site, Transform world)
        {
            var look = LookOf(site.biome);
            var root = new GameObject("NestRegion_" + site.id).transform;
            root.SetParent(world, false);
            var rng = new System.Random(site.id.GetHashCode() & 0x7fffffff);
            var fwd = site.Forward;
            var right = new Vector3(fwd.z, 0f, -fwd.x);
            var rot = Quaternion.Euler(0f, site.yaw, 0f);
            var floor = FloorOf(site);
            var foot = new Vector3(floor.x, 0f, floor.z);

            int seed = site.id.GetHashCode() & 0xffff;
            bool cave = site.biome == NestBiome.RockCave;

            // 땅 색: 구역과 바위산을 덮는 땅. 네모난 판이 아니라 가장자리가 들쭉날쭉한 얼룩이고, 둘레는 들판 색과 섞인다
            // 동굴 둥지는 굴이 길어서 둥지와 구역이 멀다: 땅 얼룩은 구역(굴 입구 앞 들판)에만 깐다
            var mid = cave ? site.areaCenter : (site.areaCenter + foot) * 0.5f;
            float span = Mathf.Max(site.areaSize.x, site.areaSize.y) + (cave ? 60f : NestCatalog.NestToArea + 160f);
            var meadow = new Color(0.42f, 0.66f, 0.36f);
            MeshPiece(root, "GroundPatch", new Vector3(mid.x, 0.05f, mid.z), rot, Vector3.one, RockMesh.Patch(span * 0.62f, seed),
                collider: false, Tint(look.ground), Tint(Color.Lerp(look.ground, meadow, 0.5f)));

            // 바위산: 위가 평평한(둥지·도움닫기) 길쭉한 바위 봉우리. 아래로 갈수록 층층이 넓어지고, 달려 나가는 끝은 가파르다
            float h = floor.y;
            var cragTop = Color.Lerp(look.crag, look.ground, 0.3f);
            var cragMoss = Color.Lerp(look.crag, look.ground, 0.62f);
            MeshPiece(root, "Crag", foot, rot, Vector3.one, RockMesh.Mesa(9f, -14f, RunUpLength + 1f, h, seed),
                collider: true, Tint(cragTop), Tint(look.crag), Tint(cragMoss));
            // 발치에 굴러 있는 바위들
            _blobs ??= new[] { RockMesh.Blob(11), RockMesh.Blob(23, 0.34f), RockMesh.Blob(37, 0.22f), RockMesh.Blob(51, 0.3f) };
            for (int i = 0; i < 9; i++)
            {
                float a = Range(rng, 0f, Mathf.PI * 2f);
                float sz = Range(rng, 5f, 12f);
                float reach = 14f + h * 0.9f;
                var p = foot + right * (Mathf.Cos(a) * reach) + fwd * (Mathf.Sin(a) * (reach + 6f) + 6f);
                var boulder = MeshPiece(root, "Crag_Boulder", p + Vector3.up * (sz * 0.22f), Quaternion.Euler(Range(rng, -12f, 12f), Range(rng, 0f, 360f), Range(rng, -12f, 12f)),
                    new Vector3(sz * Range(rng, 1f, 1.5f), sz * Range(rng, 0.7f, 1.1f), sz * Range(rng, 0.9f, 1.3f)), _blobs[i % _blobs.Length],
                    collider: false, Tint(look.crag), Tint(cragMoss));
                boulder.AddComponent<SphereCollider>().radius = 0.42f;
            }
            if (cave) BuildCave(root, site, foot, rot, look);

            // 둥지 자리 + 도약 구간 (고향 절벽과 같은 노란 띠 · 흰 선)
            Prim(PrimitiveType.Cylinder, "NestRing", root, floor + Vector3.up * 0.15f, new Vector3(4f, 0.3f, 4f), _nest, collider: false);
            var p0 = DragonCare.IsLoaded ? DragonCare.CurrentFlightParams() : new DragonRecipe.Flight.FlightParams();
            float zone = p0.jumpZoneLength, line = p0.perfectJumpDistance;
            Box(root, "JumpZone", floor, rot, new Vector3(0f, 0.03f, RunUpLength - zone * 0.5f), new Vector3(4f, 0.04f, zone), _jumpZone, collider: false);
            Box(root, "JumpLine", floor, rot, new Vector3(0f, 0.05f, RunUpLength - line * 0.5f), new Vector3(4f, 0.05f, line), _jumpLine, collider: false);

            // 물: 깊은 웅덩이(호수) 몇 군데를 정하고 강으로 잇는다. 강은 구역 양 끝으로 빠져나간다 (호수가 없는 구역은 강도 없다)
            var ponds = new List<(Vector3 c, Vector2 r)>();
            Vector2 half = site.areaSize * 0.5f;
            var lakes = new List<(Vector3 c, float r)>();
            for (int i = 0, tries = 0; i < look.ponds && tries < 60; tries++)
            {
                float r = Mathf.Min(38f, (Range(rng, look.pondMin, look.pondMax) + Range(rng, look.pondMin, look.pondMax) * 0.8f) * 0.25f);
                var c = site.areaCenter + new Vector3(Range(rng, -half.x + r * 2f, half.x - r * 2f), 0f, Range(rng, -half.y + r * 2f, half.y - r * 2f));
                bool clash = (new Vector2(c.x - foot.x, c.z - foot.z)).magnitude < 60f + r || NestCave.Near(c, r + 30f); // 바위산 발치와 동굴은 비운다
                foreach (var o in lakes)
                    if ((new Vector2(c.x - o.c.x, c.z - o.c.z)).magnitude < (r + o.r) * 2.2f) clash = true;
                if (clash) continue;
                lakes.Add((c, r));
                i++;
            }
            if (lakes.Count > 0)
            {
                lakes.Sort((p, q) => p.c.x.CompareTo(q.c.x));
                var nodes = new List<RiverNode> { new RiverNode(site.areaCenter.x - half.x + 6f, lakes[0].c.z + Range(rng, -50f, 50f)) };
                for (int i = 0; i < lakes.Count; i++)
                {
                    if (i > 0)
                    {
                        // 호수 사이에 굽이 하나
                        var bend = (lakes[i - 1].c + lakes[i].c) * 0.5f;
                        nodes.Add(new RiverNode(bend.x + Range(rng, -15f, 15f), bend.z + Range(rng, -25f, 25f)));
                    }
                    nodes.Add(new RiverNode(lakes[i].c.x, lakes[i].c.z, lakes[i].r));
                }
                nodes.Add(new RiverNode(site.areaCenter.x + half.x - 6f, lakes[lakes.Count - 1].c.z + Range(rng, -50f, 50f)));
                bool Skip(Vector3 c, float r) => (new Vector2(c.x - foot.x, c.z - foot.z)).magnitude < 46f + r || NestCave.Near(c, r + 20f); // 바위산 발치와 동굴
                foreach (var d in NestRivers.Build(root, site.id, nodes, _water, Tint(RiverBank), 0.09f, site.id.GetHashCode() & 0xffff, Skip))
                    ponds.Add((d.center, new Vector2(d.radiusX * 2f, d.radiusZ * 2f))); // 나무·바위가 물에 서지 않게
            }
            bool InPond(Vector3 p, float margin)
            {
                foreach (var o in ponds)
                {
                    float dx = (p.x - o.c.x) / (o.r.x * 0.5f + margin), dz = (p.z - o.c.z) / (o.r.y * 0.5f + margin);
                    if (dx * dx + dz * dz < 1f) return true;
                }
                return false;
            }
            Vector3 Spot(float margin)
            {
                for (int t = 0; t < 30; t++)
                {
                    var p = site.areaCenter + new Vector3(Range(rng, -half.x - 40f, half.x + 40f), 0f, Range(rng, -half.y - 40f, half.y + 40f));
                    if (InPond(p, margin)) continue;
                    if ((new Vector2(p.x - foot.x, p.z - foot.z)).magnitude < 45f || NestCave.Near(p, 15f)) continue; // 바위산 둘레와 동굴은 비워 둔다
                    return p;
                }
                return site.areaCenter + new Vector3(half.x + 30f, 0f, 0f);
            }

            // 나무
            var trunkMat = Tint(look.trunk);
            var crownMat = Tint(look.crown);
            for (int i = 0; i < look.trees; i++)
            {
                var p = Spot(4f);
                float th = Range(rng, look.treeMin, look.treeMax);
                var tree = new GameObject($"Tree_{site.id}_{i}").transform;
                tree.SetParent(root, false);
                tree.position = p;
                Prim(PrimitiveType.Cylinder, "Trunk", tree, p + Vector3.up * (th * 0.5f), new Vector3(0.7f, th * 0.5f, 0.7f), trunkMat);
                float crown = Range(rng, look.crownMin, look.crownMax);
                Prim(PrimitiveType.Sphere, "Crown", tree, p + Vector3.up * (th + crown * 0.3f), new Vector3(crown, crown * (look.crystal ? 1.4f : 1f), crown), crownMat);
            }

            // 바위 (고원은 비스듬히 솟은 수정)
            var rockMat = Tint(look.rock);
            for (int i = 0; i < look.rocks; i++)
            {
                var p = Spot(6f);
                float s = Range(rng, look.rockMin, look.rockMax);
                var size = look.crystal
                    ? new Vector3(s * 0.45f, s * Range(rng, 1.6f, 2.6f), s * 0.45f)
                    : new Vector3(s, s * Range(rng, 0.6f, 1.8f), s * Range(rng, 0.7f, 1.3f));
                var rock = Prim(PrimitiveType.Cube, $"Rock_{site.id}_{i}", root, p + Vector3.up * (size.y * 0.4f), size, rockMat);
                float tilt = look.crystal ? 20f : 10f;
                rock.transform.rotation = Quaternion.Euler(Range(rng, -tilt, tilt), Range(rng, 0f, 360f), Range(rng, -tilt, tilt));
            }

            // 높은 기둥 (화산: 꼭대기가 붉게 타는 검은 기둥, 고원: 큰 수정)
            var topMat = look.spires > 0 ? Tint(look.spireTop) : null;
            for (int i = 0; i < look.spires; i++)
            {
                var p = Spot(12f);
                float sh = Range(rng, 30f, 55f);
                float w = look.crystal ? 5f : 8f;
                var spire = Prim(PrimitiveType.Cube, $"Spire_{site.id}_{i}", root, p + Vector3.up * (sh * 0.5f), new Vector3(w, sh, w), rockMat);
                spire.transform.rotation = Quaternion.Euler(look.crystal ? Range(rng, -8f, 8f) : 0f, Range(rng, 0f, 90f), 0f);
                Prim(PrimitiveType.Cube, "SpireTop", root, p + Vector3.up * (sh + 0.6f), new Vector3(w * 0.8f, 1.2f, w * 0.8f), topMat, collider: false)
                    .transform.rotation = spire.transform.rotation;
            }
        }

        // ───────── 동굴 둥지 ─────────

        Mesh[] _blobs;
        Mesh _crystal;
        Material _glow;

        /// <summary>메시 하나를 세운다 (색 묶음마다 재질 하나). collider면 메시 콜라이더를 단다 → 드래곤이 부딪힌다</summary>
        static GameObject MeshPiece(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Mesh mesh, bool collider, params Material[] mats)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = mats;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 고향 절벽: 고향 둥지는 높이 150 m, 폭 1.2 km의 큰 절벽 중턱 굴에 있다. 씬의 절벽은 평평한 상자 벽이라,
        /// 그 앞면을 층층이 턱이 지고 지층이 드러난 자연 암벽으로 덮는다 (둥지 굴 앞 90 m는 비워 드나드는 골짜기로 둔다).
        /// 골짜기 안쪽 벽은 큰 바위 덩이로 덮고, 절벽 뒤로는 눈 덮인 큰 산이 솟는다.
        /// </summary>
        void BuildHomeCliffs(Transform world)
        {
            var cliff = world.Find(DragonRecipe.Core.CliffWall.RootName);
            var below = cliff ? cliff.Find("WallBelow") : null;
            var ring = world.Find("NestRing");
            if (!below || !ring) return;
            var bounds = below.GetComponent<Renderer>().bounds;
            float wallZ = bounds.max.z, cx = ring.position.x, floorY = ring.position.y;
            float halfWall = DragonRecipe.Core.CliffWall.WallHalfWidth, top = DragonRecipe.Core.CliffWall.WallTop + 6f;
            const float gap = 46f, depth = 210f;

            var grass = Tint(new Color(0.4f, 0.62f, 0.33f));
            var rock = Tint(new Color(0.58f, 0.56f, 0.52f));
            var dark = Tint(new Color(0.41f, 0.39f, 0.37f));
            var scree = Tint(new Color(0.5f, 0.52f, 0.44f));
            var root = new GameObject("HomeCliffs").transform;
            root.SetParent(world, false);

            // 양옆 암벽: 둥지 쪽 끝은 높이 그대로 두고(골짜기 벽), 바깥 끝은 들판으로 낮아진다. 꼭대기가 상자 벽 윗모서리를 덮는다
            float len = halfWall - gap + 80f;
            float z0 = wallZ + depth * 0.13f;
            MeshPiece(root, "HomeCliff_W", new Vector3(cx - gap - len * 0.5f, 0f, z0), Quaternion.identity, Vector3.one,
                RockMesh.Escarpment(len, top, depth, 911, 56, taperLeft: true, taperRight: false), collider: true, grass, rock, dark, scree);
            MeshPiece(root, "HomeCliff_E", new Vector3(cx + gap + len * 0.5f, 0f, z0), Quaternion.identity, Vector3.one,
                RockMesh.Escarpment(len, top, depth, 947, 56, taperLeft: false, taperRight: true), collider: true, grass, rock, dark, scree);

            // 골짜기: 암벽이 잘린 끝과 안쪽 상자 벽을 큰 바위 덩이로 덮는다 (둥지 굴 입구와 달려 나가는 길은 비운다)
            var big = new[] { RockMesh.Blob(211, 0.2f, 16, 11), RockMesh.Blob(239, 0.24f, 16, 11), RockMesh.Blob(263, 0.18f, 16, 11) };
            var rng = new System.Random(77);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int n = 0;
            void Rock(float x, float y, float z, float sx, float sy, float sz)
            {
                MeshPiece(root, "HomeCliff_Rock", new Vector3(cx + x, y, wallZ + z), Quaternion.Euler(R(-6f, 6f), R(0f, 360f), R(-6f, 6f)),
                    new Vector3(sx, sy, sz), big[n % big.Length], collider: true, n % 2 == 0 ? rock : dark, grass);
                n++;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                // 골짜기 옆벽 (암벽의 잘린 끝)
                for (int i = 0; i < 4; i++)
                    Rock(side * (gap + 16f + R(-4f, 6f)), top * (0.2f + 0.24f * i), 8f + i * 3f + R(-4f, 4f), 62f, top * 0.42f, 70f - i * 8f);
                // 골짜기 안쪽 벽: 굴 입구 옆과 위
                Rock(side * (gap * 0.74f), floorY * 0.45f, 2f, 44f, floorY * 1.5f, 22f);
                Rock(side * (gap * 0.82f), floorY + 34f, 0f, 50f, 70f, 20f);
                Rock(side * (gap * 0.5f), floorY + 96f, -2f, 60f, 80f, 22f);
            }
            Rock(0f, floorY + 62f, -4f, 64f, 60f, 20f);  // 굴 입구 위 처마
            Rock(0f, top - 6f, -8f, 120f, 46f, 40f);     // 골짜기 꼭대기 마루

            // 뒤를 받치는 산: 고향 둥지는 큰 산자락의 절벽에 있다
            MeshPiece(root, "HomeMountain", new Vector3(cx, 0f, wallZ - 430f), Quaternion.identity, Vector3.one,
                RockMesh.Mountain(520f, 760f, 3301, segments: 40, rings: 18), collider: true,
                grass, rock, dark, Tint(new Color(0.96f, 0.97f, 1f)));
        }

        /// <summary>
        /// 동굴: 둥지가 있는 넓은 방에서 굽이굽이 이어진 긴 통로(약 900 m)가 입구까지 나 있다 (모양은 <see cref="NestCave"/>).
        /// 벽·천장은 큰 바위 덩이를 통로를 따라 촘촘히 겹쳐 쌓고, 그 위를 바위산이 덮는다 → 입구로만 드나든다.
        /// 통로에는 종유석(천장)과 석순(바닥)이 번갈아 길을 막아 피해 날아야 한다. 곳곳의 밝은 수정이 길을 알려 준다.
        /// </summary>
        void BuildCave(Transform root, NestSite site, Vector3 foot, Quaternion rot, Look look)
        {
            var caveRoot = new GameObject("Cave").transform;
            caveRoot.SetParent(root, true);
            // 큰 바위 덩이는 덜 울퉁불퉁하게: 굴 안쪽으로 튀어나와 길을 막지 않게
            var big = new[] { RockMesh.Blob(101, 0.2f, 16, 11), RockMesh.Blob(137, 0.17f, 16, 11), RockMesh.Blob(173, 0.22f, 16, 11) };
            var wall = Tint(look.crag);
            var ledge = Tint(Color.Lerp(look.crag, look.ground, 0.45f));
            var dark = Tint(Color.Lerp(look.crag, Color.black, 0.28f));
            var rng = new System.Random(8123);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int n = 0;
            void Rock(Vector2 at, float y, float yaw, float sx, float sy, float sz, Material body = null)
            {
                MeshPiece(caveRoot, "CaveRock", foot + rot * new Vector3(at.x, y, at.y), rot * Quaternion.Euler(0f, yaw + R(-9f, 9f), 0f),
                    new Vector3(sx, sy, sz), big[n % big.Length], collider: true, body ?? (n % 3 == 0 ? dark : wall), ledge);
                n++;
            }

            float H = NestCave.Height, W = NestCave.HalfWidth, CR = NestCave.ChamberRadius, CH = NestCave.ChamberHeight;
            float total = NestCave.Length;
            // 통로: 따라가며 양쪽 벽, 천장, 그 위를 덮는 산등성이
            const float step = 28f;
            int station = 0;
            for (float d = CR * 0.75f; d <= total + 12f; d += step, station++)
            {
                var c = NestCave.PointAt(d, out var dir);
                var side = new Vector2(dir.y, -dir.x);
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                float wallAt = W + 30f;
                Rock(c - side * wallAt, H * 0.42f, yaw, 64f, H * 1.55f, 50f);
                Rock(c + side * wallAt, H * 0.42f, yaw, 64f, H * 1.55f, 50f);
                Rock(c, H + 22f, yaw, W * 2f + 130f, 56f, 50f);
                if (station % 2 == 0)
                {
                    // 굴을 덮은 산등성이: 어깨와 봉우리
                    Rock(c - side * (wallAt + 62f), 48f, yaw, 170f, 170f, 120f);
                    Rock(c + side * (wallAt + 62f), 48f, yaw, 170f, 170f, 120f);
                    Rock(c, H + 86f + R(-12f, 26f), yaw, W * 2f + 230f, 150f, 130f);
                }
            }
            // 둥지 방: 둥글게 둘러선 벽 (통로 쪽은 열려 있다), 높은 천장과 그 위의 봉우리
            const int ringCount = 16;
            for (int k = 0; k < ringCount; k++)
            {
                float ang = (k + 0.5f) / ringCount * Mathf.PI * 2f;
                var at = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * (CR + 30f);
                if (at.y > 0f && Mathf.Abs(at.x) < W + 26f) continue; // 통로로 이어지는 쪽
                Rock(at, CH * 0.42f, ang * Mathf.Rad2Deg, 70f, CH * 1.5f, 66f);
            }
            Rock(Vector2.zero, CH + 28f, 0f, CR * 2f + 150f, 70f, CR * 2f + 150f, wall);
            Rock(new Vector2(0f, -10f), CH + 120f, 20f, CR * 2f + 240f, 210f, CR * 2f + 240f);
            Rock(new Vector2(-20f, 10f), CH + 250f, 50f, 190f, 200f, 190f, dark);
            // 입구: 양옆에 문기둥처럼 선 큰 바위
            var mouth = NestCave.PointAt(total, out var mouthDir);
            var mouthSide = new Vector2(mouthDir.y, -mouthDir.x);
            float mouthYaw = Mathf.Atan2(mouthDir.x, mouthDir.y) * Mathf.Rad2Deg;
            Rock(mouth - mouthSide * (W + 44f) + mouthDir * 20f, 52f, mouthYaw, 96f, 150f, 86f, dark);
            Rock(mouth + mouthSide * (W + 44f) + mouthDir * 20f, 52f, mouthYaw, 96f, 150f, 86f, dark);

            // 종유석·석순: 통로를 따라 번갈아 길을 막는다 (피해 나는 재미). 부딪힌다
            var spikes = new[] { RockMesh.Spike(3), RockMesh.Spike(8), RockMesh.Spike(15), RockMesh.Spike(22) };
            var stone = Tint(Color.Lerp(look.crag, new Color(0.78f, 0.74f, 0.66f), 0.45f));
            var tip = Tint(new Color(0.88f, 0.85f, 0.76f));
            int si = 0;
            void SpikeAt(Vector2 at, float length, bool hanging, float ceiling)
            {
                var pos = foot + rot * new Vector3(at.x, hanging ? ceiling + 4f : -1f, at.y);
                var q = rot * Quaternion.Euler(hanging ? 180f : 0f, R(0f, 360f), 0f) * Quaternion.Euler(R(-5f, 5f), 0f, R(-5f, 5f));
                MeshPiece(caveRoot, hanging ? "Stalactite" : "Stalagmite", pos, q, new Vector3(length * 0.8f, length + 5f, length * 0.8f),
                    spikes[si++ % spikes.Length], collider: true, stone, tip);
            }
            foreach (var sp in NestCave.Spikes()) SpikeAt(sp.at, sp.length, sp.hanging, H - 6f);
            // 둥지 방 가장자리의 종유석 (둥지에서 통로로 달려 나가는 길은 비워 둔다)
            for (int k = 0; k < 12; k++)
            {
                float ang = (k + R(0f, 0.8f)) / 12f * Mathf.PI * 2f;
                var at = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * R(CR * 0.55f, CR * 0.85f);
                if (at.y > -10f && Mathf.Abs(at.x) < 30f) continue;
                SpikeAt(at, R(16f, 40f), k % 3 != 0, CH - 6f);
            }

            // 밝은 수정: 입구 양옆, 통로 벽 발치(60 m마다 번갈아), 둥지 방. 면마다 명암이 달라 각이 살아난다
            _crystal ??= RockMesh.Crystal();
            if (!_glow) _glow = Tint(new Color(0.62f, 0.97f, 1f));
            void Cluster(Vector2 at, float size)
            {
                for (int i = 0; i < 5; i++)
                {
                    float hgt = size * R(0.6f, 1.4f);
                    var pos = foot + rot * new Vector3(at.x + R(-3f, 3f), 0f, at.y + R(-3f, 3f));
                    MeshPiece(caveRoot, "CaveCrystal", pos, rot * Quaternion.Euler(R(-22f, 22f), R(0f, 360f), R(-22f, 22f)),
                        new Vector3(hgt * 0.5f, hgt, hgt * 0.5f), _crystal, collider: false, _glow);
                }
            }
            Cluster(mouth - mouthSide * (W - 6f) + mouthDir * 14f, 13f);
            Cluster(mouth + mouthSide * (W - 6f) + mouthDir * 14f, 13f);
            int ci = 0;
            for (float d = 110f; d < total - 30f; d += 60f, ci++)
            {
                var c = NestCave.PointAt(d, out var dir);
                var side = new Vector2(dir.y, -dir.x);
                Cluster(c + side * ((ci % 2 == 0 ? 1f : -1f) * (W - 5f)), 7f);
            }
            Cluster(new Vector2(-CR + 14f, -8f), 8f);
            Cluster(new Vector2(CR - 14f, -20f), 8f);
            Cluster(new Vector2(0f, -CR + 12f), 10f);
        }

        // ───────── 랜드마크 · 찾기 ─────────

        void RefreshLandmarks()
        {
            var nests = DragonCare.IsLoaded ? DragonCare.Nests : null;
            foreach (var lm in _landmarks) lm.SetDiscovered(NestLogic.IsDiscovered(nests, lm.Site.id));
        }

        void Update()
        {
            if (!_session || GamePause.IsPaused) return;
            if (_session.Current != FlightSession.State.Flying || !_session.dragon || !DragonCare.IsLoaded) return;
            var near = NestLogic.FindNear(DragonCare.Nests, _session.dragon.transform.position);
            if (near == null || !DragonCare.DiscoverNest(near.id)) return;
            // 찾은 순간: 둥지 둘레로 금빛 고리가 퍼지고 화로에 불이 붙는다
            foreach (var lm in _landmarks)
                if (lm.Site == near) lm.Celebrate();
        }

        // ───────── 도우미 ─────────

        static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        /// <summary>origin(바닥)에서 rot 방향 기준 local 자리에 상자</summary>
        GameObject Box(Transform parent, string name, Vector3 origin, Quaternion rot, Vector3 local, Vector3 size, Material mat, bool collider = true)
        {
            var go = Prim(PrimitiveType.Cube, name, parent, origin + rot * local, size, mat, collider);
            go.transform.rotation = rot;
            return go;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) DestroyImmediate(go.GetComponent<Collider>()); // 즉시: 같은 프레임의 배치 레이에 안 걸리게
            return go;
        }
    }
}
