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
    /// - 둥지 구역마다 그 둥지의 동물 무리가 늘 산다 (NestFauna). 고른 둥지에서는 야생 동물 구역도 그 둘레로 옮긴다.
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
        public NestFauna Fauna { get; private set; }
        /// <summary>드래곤 둘레 어디서나 드문드문 보이는 떠도는 무리 (R-401)</summary>
        public NestWanderers Wanderers { get; private set; }
        /// <summary>고른 둥지의 야생 동물이 사는 구역을 둥지 구역보다 이만큼 넓힌다</summary>
        public const float WildAreaScale = 1.3f;
        readonly Dictionary<Color, Material> _tinted = new Dictionary<Color, Material>();
        Material _base;
        Material _water;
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
        /// 고향 절벽을 다시 세운다: 씬에 저장된 예전 절벽(상자 굴)을 지금의 굴(<see cref="CaveNook"/>)로 바꾸고,
        /// lift만큼 높인 자리에 세운다(동굴·발판이 그만큼 올라간다). 둥지 자리·도약 구간 표시·출발 지점도 같이 올린다.
        /// 정적 배칭으로 묶이기 전에 한다
        /// </summary>
        void RebuildHomeCliff(Transform world, float lift)
        {
            if (!_session.nest || !_session.launchEdge) return;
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
            var up = Vector3.up * Mathf.Max(0f, lift);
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
            LandscapeArt.DressObstacles(world);
            WidenGround(world);
            RebuildHomeCliff(world, Site.IsHome ? Lift : 0f);
            var homeCave = world.Find(CliffWall.RootName + "/CaveNook");
            if (!homeCave && world.Find("NestRing") is Transform ring)
            {
                homeCave = new GameObject("MineralEntrance").transform;
                homeCave.SetParent(world, false);
                homeCave.position = ring.position - Vector3.up * .15f;
            }
            if (homeCave && _session.launchEdge)
                LandscapeArt.DressMouth(homeCave, CliffWall.WallZ(_session.launchEdge.position.z) - homeCave.position.z, 6.8f, 11.5f);
            BuildHomeRiver(world);
            // 지금 출발하는 둥지는 바로 세운다 (드래곤이 그 위에 선다). 나머지 지형은 여러 프레임에 나눠 세운다:
            // 한 프레임에 다 세우면 몇 초 동안 화면이 멈춰 로딩 화면의 움직임까지 굳는다
            if (!Site.IsHome)
            {
                BuildSite(Site, world);
                MoveLaunchTo(Site);
            }
            UseSiteWild(Site);
            Building = true;
            BuildProgress = 0f;
            StartCoroutine(BuildRest(world));
        }

        /// <summary>
        /// 고른 둥지에서 출발한다: 비행 씬의 둥지 자리(session.nest)와 도약 끝(launchEdge)을 그 둥지 바위산 위로 옮기고 드래곤을 세운다.
        /// 씬이 막 열려 FlightSession·TribeWorld의 Start보다 먼저 불리므로, 그쪽이 이 자리를 "원래 둥지"로 받아 "다시 날기"에도 여기서 출발한다
        /// </summary>
        void MoveLaunchTo(NestSite site)
        {
            if (!_session) return;
            var floor = FloorOf(site);
            var rot = Quaternion.Euler(0f, site.yaw, 0f);
            var nest = new GameObject("LaunchNest_" + site.id).transform;
            nest.SetParent(transform, false);
            nest.SetPositionAndRotation(floor + Vector3.up * StandHeight, rot);
            var edge = new GameObject("LaunchEdge_" + site.id).transform;
            edge.SetParent(transform, false);
            edge.SetPositionAndRotation(floor + site.Forward * RunUpLength, rot);
            _session.nest = nest;
            _session.launchEdge = edge;
            Physics.SyncTransforms(); // 방금 세운 바위산 위에 서도록 (발판 바닥을 레이로 찾는다)
            if (_session.dragon && _session.Current == FlightSession.State.Ready)
                _session.dragon.Park(nest.position, site.yaw, RunUpLength);
            var cam = FindAnyObjectByType<DragonRecipe.CameraRig.FollowCamera>();
            if (cam) cam.Snap();
        }

        /// <summary>
        /// 야생 동물(과 사냥꾼·그리핀)이 사는 구역을 고른 둥지 둘레로 옮긴다: 그 둥지의 동물 목록·수·희귀 배율을 쓴다.
        /// 먹이 생성기의 Start보다 먼저 불려야 한다 (씬이 막 열린 때)
        /// </summary>
        void UseSiteWild(NestSite site)
        {
            var spawner = _session ? _session.spawner : null;
            if (!spawner) return;
            if (site.IsHome)
            {
                spawner.siteRareScale = 1f;
                spawner.count = Mathf.Max(spawner.count, NestSite.WildPrey);
                return;
            }
            var weights = new Dictionary<string, float>();
            foreach (var f in site.foods) weights[f.id] = f.weight;
            // 구역보다 넓게 퍼져 산다 (R-401): 모서리까지 폭풍 띠 안쪽(stormInner)에 든다
            spawner.SetWildArea(site.areaCenter, site.areaSize * WildAreaScale, site.nestFloor, weights);
            spawner.count = site.preyCount;
            spawner.siteRareScale = site.rareScale;
        }

        /// <summary>
        /// 지형을 다 세운 뒤에 붙이는 것들: 둥지 사이 길목 동물(NestRoutes), 둥지 구역마다 사는 동물 무리(NestFauna),
        /// 평지의 나무·바위·덤불(NestScatter), 폭풍 장벽(NestStorm), 찾은 둥지 표시
        /// </summary>
        void AttachLiving()
        {
            Physics.SyncTransforms(); // 먹이·풍경 배치 레이가 방금 세운 산·바위에 걸리게
            // 둥지 착지대 (R-346): 지형을 다 세운 뒤 평지를 찾아 놓는다 (네임드를 데려와 내려앉는 곳)
            NestPads.Clear();
            var pads = new GameObject("LandingPads").transform;
            pads.SetParent(transform, false);
            foreach (var site in NestCatalog.All)
                NestPads.Build(site, pads, Tint, (c, k) => NestLava.Glowing(_base, c, k));
            Physics.SyncTransforms();
            Routes = gameObject.AddComponent<NestRoutes>();
            Routes.Setup(_session);
            Fauna = gameObject.AddComponent<NestFauna>();
            Fauna.Setup(_session);
            Wanderers = gameObject.AddComponent<NestWanderers>();
            Wanderers.Setup(_session);
            RefreshLandmarks();
            Scatter = gameObject.AddComponent<NestScatter>();
            Scatter.Setup(_session, _base);
            Physics.SyncTransforms();
            gameObject.AddComponent<NestStorm>().Setup(_session, _base);
        }

        /// <summary>지형을 아직 세우는 중인지 (로딩 화면이 이게 끝날 때까지 덮고 있다)</summary>
        public static bool Building { get; private set; }
        /// <summary>지형 세우기 진행 0~1</summary>
        public static float BuildProgress { get; private set; } = 1f;
        /// <summary>한 프레임에 지형 세우기에 쓰는 시간 (ms). 넘으면 다음 프레임으로 넘긴다</summary>
        const long FrameBudgetMs = 12;

        void OnDisable()
        {
            if (Active == this) Building = false;
        }

        void BuildSite(NestSite site, Transform world)
        {
            BuildRegion(site, world);
            if (site.side) return; // 곁가지 둥지(동굴)는 큰 길의 랜드마크가 없다
            _landmarks.Add(NestLandmark.Build(site, transform, _base));
        }

        System.Collections.IEnumerator BuildRest(Transform world)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool Due()
            {
                if (clock.ElapsedMilliseconds < FrameBudgetMs) return false;
                clock.Restart();
                return true;
            }
            // 땅 색 지도 (첫 단계는 같은 프레임에 돈다: 땅 판이 정적 배칭으로 묶이기 전에 자리를 재야 한다)
            foreach (float k in PaintGround(world))
            {
                BuildProgress = 0.25f * k;
                if (Due()) yield return null;
            }
            // 다른 둥지 구역
            int done = 0, count = NestCatalog.All.Count;
            foreach (var site in NestCatalog.All)
            {
                done++;
                if (site.IsHome || site == Site) continue;
                BuildSite(site, world);
                BuildProgress = 0.25f + 0.2f * done / count;
                yield return null;
                clock.Restart();
            }
            // 들판의 산·산맥·절벽·바위 봉우리·언덕·아치
            foreach (float k in NestPeaks.BuildSteps(world, Tint, _water))
            {
                BuildProgress = 0.45f + 0.5f * k;
                if (Due()) yield return null;
            }
            yield return null;
            // 고향 둥지를 품은 절벽
            BuildHomeCliffs(world);
            AttachLiving();
            BuildProgress = 1f;
            Building = false;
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
            _jumpZone = Of("JumpZone") ?? Tint(new Color(1f, 0.85f, 0.3f));
            _jumpLine = Of("JumpLine") ?? Tint(Color.white);
        }

        Material _lava, _lavaHot;
        /// <summary>빛나는 용암 재질 (hot = 한가운데의 더 밝은 용암)</summary>
        Material LavaMat(bool hot)
        {
            // 빛이 너무 세면 햇빛과 더해져 누런 흰색으로 날아간다: 바탕은 어둡게, 스스로 내는 빛으로 붉은 주황을 낸다
            if (hot) return _lavaHot ? _lavaHot : (_lavaHot = NestLava.Glowing(_base, new Color(0.85f, 0.36f, 0.04f), 1.05f));
            return _lava ? _lava : (_lava = NestLava.Glowing(_base, new Color(0.55f, 0.1f, 0.02f), 1.35f));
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

        /// <summary>
        /// 땅에 풍토별 색을 입힌다: 큰 땅 판 하나에 색 지도(텍스처)를 씌워, 풍토마다 바닥 빛깔과 무늬가 다르고
        /// 경계는 서서히 섞인다 (<see cref="NestGround"/>). 지도는 둥지들이 있는 지역만 덮고, 그 밖은 가장자리의 들판 색이 이어진다.
        /// </summary>
        IEnumerable<float> PaintGround(Transform world)
        {
            var ground = world.Find("Ground");
            var filter = ground ? ground.GetComponent<MeshFilter>() : null;
            var renderer = ground ? ground.GetComponent<Renderer>() : null;
            if (!filter || !renderer || !filter.sharedMesh) yield break;
            var mesh = filter.sharedMesh;
            var vs = mesh.vertices;
            var uv = mesh.uv;
            if (uv == null || uv.Length != vs.Length || vs.Length < 3) yield break;

            // 땅 판의 UV → 월드 자리 (판이 뒤집혀 있거나 돌아가 있어도 맞게): 세 점으로 풀어 낸다
            int i0 = 0, iu = 0, iv = 0;
            for (int i = 1; i < vs.Length; i++)
            {
                if (uv[i].x + uv[i].y < uv[i0].x + uv[i0].y) i0 = i;
                if (uv[i].x - uv[i].y > uv[iu].x - uv[iu].y) iu = i;
                if (uv[i].y - uv[i].x > uv[iv].y - uv[iv].x) iv = i;
            }
            Vector3 w0 = ground.TransformPoint(vs[i0]), wu = ground.TransformPoint(vs[iu]), wv = ground.TransformPoint(vs[iv]);
            Vector2 t0 = uv[i0], du = uv[iu] - t0, dv = uv[iv] - t0;
            float det = du.x * dv.y - du.y * dv.x;
            if (Mathf.Abs(det) < 1e-6f) yield break;
            // 월드 = origin + u * axisU + v * axisV
            Vector3 eu = wu - w0, ev = wv - w0;
            var axisU = (eu * dv.y - ev * du.y) / det;
            var axisV = (ev * du.x - eu * dv.x) / det;
            var origin = w0 - axisU * t0.x - axisV * t0.y;
            Vector2 UvOf(Vector3 p)
            {
                // 판은 평평하고 축이 서로 수직이다
                var rel = p - origin;
                return new Vector2(Vector3.Dot(rel, axisU) / axisU.sqrMagnitude, Vector3.Dot(rel, axisV) / axisV.sqrMagnitude);
            }

            var area = NestGround.Area;
            Vector2 a = UvOf(new Vector3(area.xMin, 0f, area.yMin)), b = UvOf(new Vector3(area.xMax, 0f, area.yMax));
            Vector2 lo = Vector2.Min(a, b), hi = Vector2.Max(a, b);
            // 판이 90도 돌아가 있으면 지도의 가로·세로가 바뀐다
            bool turned = Mathf.Abs(axisU.z) > Mathf.Abs(axisU.x);
            int w = turned ? NestGround.MapHeight : NestGround.MapWidth, h = turned ? NestGround.MapWidth : NestGround.MapHeight;
            var baseColor = renderer.sharedMaterial.color;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                if ((y & 7) == 0) yield return (float)y / h;
            for (int x = 0; x < w; x++)
            {
                float u = Mathf.Lerp(lo.x, hi.x, (x + 0.5f) / w), v = Mathf.Lerp(lo.y, hi.y, (y + 0.5f) / h);
                var p = origin + axisU * u + axisV * v;
                // 맨 가장자리 줄은 들판 색 그대로: 지도 밖으로 이 색이 이어진다
                bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                pixels[y * w + x] = edge ? (Color32)baseColor : (Color32)NestGround.ColorAt(p, baseColor);
            }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, true) { name = "GroundMap", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);

            var mat = new Material(renderer.sharedMaterial) { name = "Nest_Ground", color = Color.white, mainTexture = tex };
            var scale = new Vector2(1f / Mathf.Max(1e-6f, hi.x - lo.x), 1f / Mathf.Max(1e-6f, hi.y - lo.y));
            mat.mainTextureScale = scale;
            mat.mainTextureOffset = new Vector2(-lo.x * scale.x, -lo.y * scale.y);
            renderer.sharedMaterial = mat;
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
                        trees = 220, rocks = 20, ponds = 1, spires = 0,
                        treeMin = 8f, treeMax = 14f, crownMin = 4f, crownMax = 7f, rockMin = 2f, rockMax = 5f, pondMin = 40f, pondMax = 55f
                    };
                case NestBiome.MirrorLake:
                    return new Look
                    {
                        ground = new Color(0.42f, 0.6f, 0.42f), trunk = new Color(0.9f, 0.9f, 0.86f), crown = new Color(0.55f, 0.78f, 0.4f),
                        rock = new Color(0.7f, 0.72f, 0.74f), crag = new Color(0.55f, 0.58f, 0.6f),
                        trees = 110, rocks = 30, ponds = 3, spires = 0,
                        treeMin = 6f, treeMax = 10f, crownMin = 3f, crownMax = 4.5f, rockMin = 2f, rockMax = 5f, pondMin = 60f, pondMax = 90f
                    };
                case NestBiome.EmberPeak:
                    return new Look
                    {
                        ground = new Color(0.24f, 0.17f, 0.15f), trunk = new Color(0.1f, 0.08f, 0.08f), crown = new Color(0.45f, 0.18f, 0.08f),
                        rock = new Color(0.2f, 0.18f, 0.18f), crag = new Color(0.16f, 0.13f, 0.13f), spireTop = new Color(1f, 0.45f, 0.1f),
                        trees = 45, rocks = 60, ponds = 0, spires = 8,
                        treeMin = 4f, treeMax = 7f, crownMin = 1.5f, crownMax = 2.5f, rockMin = 3f, rockMax = 9f
                    };
                case NestBiome.RockCave:
                    return new Look
                    {
                        ground = new Color(0.36f, 0.44f, 0.33f), trunk = new Color(0.3f, 0.22f, 0.15f), crown = new Color(0.22f, 0.4f, 0.24f),
                        rock = new Color(0.5f, 0.49f, 0.46f), crag = new Color(0.41f, 0.39f, 0.37f),
                        trees = 110, rocks = 50, ponds = 1, spires = 0,
                        treeMin = 6f, treeMax = 11f, crownMin = 3f, crownMax = 5f, rockMin = 2f, rockMax = 7f, pondMin = 40f, pondMax = 55f
                    };
                default: // MoonHighland
                    return new Look
                    {
                        ground = new Color(0.74f, 0.76f, 0.86f), trunk = new Color(0.85f, 0.86f, 0.92f), crown = new Color(0.62f, 0.72f, 0.95f),
                        rock = new Color(0.6f, 0.55f, 0.9f), crag = new Color(0.5f, 0.5f, 0.62f), spireTop = new Color(0.8f, 0.9f, 1f),
                        trees = 110, rocks = 45, ponds = 2, spires = 4, crystal = true,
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
            // 바위굴 둥지(불꽃 봉우리·달빛 고원)는 굴이 뒤로 깊다: 바위산 꼭대기도 그만큼 넓고 길다
            bool grotto = site.biome == NestBiome.EmberPeak || site.biome == NestBiome.MoonHighland;
            MeshPiece(root, "Crag", foot, rot, Vector3.one, grotto ? RockMesh.Mesa(NestBed.GrottoHalfWidth + 3f, -NestBed.GrottoBack - 5f, RunUpLength + 1f, h, seed)
                    : RockMesh.Mesa(9f, -14f, RunUpLength + 1f, h, seed),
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

            // 둥지 자리 + 도약 구간 (고향 절벽과 같은 노란 띠 · 흰 선). 둥지는 풍토마다 새둥지식이나 동굴식
            BuildNest(root, site, floor, rot, look);
            var p0 = DragonCare.IsLoaded ? DragonCare.CurrentFlightParams() : new DragonRecipe.Flight.FlightParams();
            float zone = p0.jumpZoneLength, line = p0.perfectJumpDistance;
            Box(root, "JumpZone", floor, rot, new Vector3(0f, 0.03f, RunUpLength - zone * 0.5f), new Vector3(4f, 0.04f, zone), _jumpZone, collider: false);
            Box(root, "JumpLine", floor, rot, new Vector3(0f, 0.05f, RunUpLength - line * 0.5f), new Vector3(4f, 0.05f, line), _jumpLine, collider: false);

            // 물: 깊은 웅덩이(호수) 몇 군데를 정하고 강으로 잇는다. 강은 구역 양 끝으로 빠져나간다 (호수가 없는 구역은 강도 없다)
            // 불꽃 봉우리는 물 대신 용암 웅덩이와 용암 강 (빠지면 체력이 탄다, NestLava)
            bool lava = site.biome == NestBiome.EmberPeak;
            var ponds = new List<(Vector3 c, Vector2 r)>();
            Vector2 half = site.areaSize * 0.5f;
            var lakes = new List<(Vector3 c, float r)>();
            int lakeCount = lava ? 4 : look.ponds;
            float lakeMin = lava ? 40f : look.pondMin, lakeMax = lava ? 60f : look.pondMax;
            for (int i = 0, tries = 0; i < lakeCount && tries < 60; tries++)
            {
                float r = Mathf.Min(38f, (Range(rng, lakeMin, lakeMax) + Range(rng, lakeMin, lakeMax) * 0.8f) * 0.25f);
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
                var discs = lava
                    ? NestLava.Build(root, site.id, nodes, LavaMat(false), LavaMat(true), Tint(new Color(0.09f, 0.07f, 0.07f)), site.id.GetHashCode() & 0xffff, Skip)
                    : NestRivers.Build(root, site.id, nodes, _water, Tint(RiverBank), 0.09f, site.id.GetHashCode() & 0xffff, Skip);
                foreach (var d in discs)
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
                    if (DragonRecipe.Tribes.TribeRoutes.Occupied(p, margin)) continue; // 종족 마을·부락·길 자리 (R-334, R-403)
                    return p;
                }
                return site.areaCenter + new Vector3(half.x + 30f, 0f, 0f);
            }

            // 나무: 풍토마다 다른 생김새 (FloraMesh)
            var trunkMat = Tint(look.trunk);
            var crownMat = Tint(look.crown);
            var crownMat2 = Tint(Color.Lerp(look.crown, Color.white, 0.12f));
            bool onTop = FloraMesh.CrownOnTop(site.biome);
            for (int i = 0; i < look.trees; i++)
            {
                var p = Spot(4f);
                float th = Range(rng, look.treeMin, look.treeMax);
                float crown = Range(rng, look.crownMin, look.crownMax);
                // 작은·중간·큰 나무 (R-411): 자리마다 정해진 등급만큼 키와 잎을 함께 키운다
                float grow = NestScatterLogic.TierScale(NestScatterLogic.TierAt(p), NestScatterLogic.Hash01(p, 977));
                grow = Mathf.Min(grow, Mathf.Max(1f, NestScatterLogic.TierMaxHeight / th));
                th *= grow;
                crown *= grow;
                var tree = new GameObject($"Tree_{site.id}_{i}").transform;
                tree.SetParent(root, false);
                tree.SetPositionAndRotation(p, Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f));
                MeshPiece(tree, "Trunk", p, tree.rotation, new Vector3(FloraMesh.TrunkGirth(th, crown), th * (onTop ? 1.12f : 1f), FloraMesh.TrunkGirth(th, crown)), FloraMesh.Trunk, collider: false, trunkMat);
                float stretch = look.crystal ? 1.5f : site.biome == NestBiome.EmberPeak ? 1.3f : 1f;
                if (onTop)
                    MeshPiece(tree, "Crown", p + Vector3.up * (th + crown * 0.28f), tree.rotation, new Vector3(crown * 1.2f, crown * 1.2f * stretch, crown * 1.2f),
                        FloraMesh.Crown(site.biome, i), collider: false, i % 2 == 0 ? crownMat : crownMat2);
                else
                    MeshPiece(tree, "Crown", p + Vector3.up * (th * 0.28f), tree.rotation, new Vector3(crown * 0.95f, th * 0.85f + crown * 0.5f, crown * 0.95f),
                        FloraMesh.Crown(site.biome, i), collider: false, i % 2 == 0 ? crownMat : crownMat2);
                var cap = tree.gameObject.AddComponent<CapsuleCollider>();
                cap.center = Vector3.up * ((th + crown * 0.6f) * 0.5f);
                cap.height = th + crown * 0.6f;
                cap.radius = Mathf.Max(0.5f, crown * (onTop ? 0.34f : 0.28f));
            }

            // 바위: 풍토마다 다르다 (닳은 바위 · 깨진 현무암 · 수정 무더기)
            var rockMat = Tint(look.rock);
            for (int i = 0; i < look.rocks; i++)
            {
                var p = Spot(6f);
                float sz = Range(rng, look.rockMin, look.rockMax);
                var size = look.crystal
                    ? new Vector3(sz, sz * Range(rng, 1.6f, 2.6f), sz)
                    : new Vector3(sz, sz * Range(rng, 0.6f, 1.5f), sz * Range(rng, 0.7f, 1.3f)) * 1.25f;
                float tilt = look.crystal ? 14f : 10f;
                var rock = MeshPiece(root, $"Rock_{site.id}_{i}", p + Vector3.up * (size.y * 0.3f),
                    Quaternion.Euler(Range(rng, -tilt, tilt), Range(rng, 0f, 360f), Range(rng, -tilt, tilt)), size, FloraMesh.Rock(site.biome, i), collider: false, rockMat);
                rock.AddComponent<SphereCollider>().radius = 0.44f;
            }

            // 높은 기둥 (화산: 끝이 붉게 타는 삐죽한 검은 바위 뿔, 고원: 빛나는 큰 수정)
            var topMat = look.spires > 0 ? Tint(look.spireTop) : null;
            _spike ??= RockMesh.Spike(19, 9, 7);
            _crystal ??= RockMesh.Crystal();
            for (int i = 0; i < look.spires; i++)
            {
                var p = Spot(12f);
                float sh = Range(rng, 30f, 55f);
                if (look.crystal)
                {
                    // 큰 수정 하나와 곁에 기댄 작은 수정 둘
                    var q = Quaternion.Euler(Range(rng, -8f, 8f), Range(rng, 0f, 360f), Range(rng, -8f, 8f));
                    MeshPiece(root, $"Spire_{site.id}_{i}", p - Vector3.up * 2f, q, new Vector3(sh * 0.42f, sh, sh * 0.42f), _crystal, collider: true, topMat);
                    for (int k = 0; k < 2; k++)
                        MeshPiece(root, "SpireShard", p + new Vector3(Range(rng, -5f, 5f), -1f, Range(rng, -5f, 5f)),
                            q * Quaternion.Euler(Range(rng, 18f, 34f) * (k == 0 ? 1f : -1f), Range(rng, 0f, 360f), 0f),
                            new Vector3(sh * 0.2f, sh * Range(rng, 0.35f, 0.55f), sh * 0.2f), _crystal, collider: false, rockMat);
                }
                else
                {
                    // 삐죽한 현무암 뿔: 끝이 붉게 달아 있다
                    var q = Quaternion.Euler(Range(rng, -7f, 7f), Range(rng, 0f, 360f), Range(rng, -7f, 7f));
                    MeshPiece(root, $"Spire_{site.id}_{i}", p - Vector3.up * 1f, q, new Vector3(sh * 0.75f, sh, sh * 0.75f), _spike, collider: true, rockMat, topMat);
                    MeshPiece(root, "SpireFoot", p + Vector3.up * 2f, q, new Vector3(sh * 0.34f, sh * 0.2f, sh * 0.34f), FloraMesh.Rock(site.biome, i), collider: false, rockMat);
                }
            }
        }

        Mesh _spike;

        // ───────── 둥지: 새둥지식 · 동굴식 ─────────

        /// <summary>
        /// 둥지: 풍토마다 새둥지식이나 동굴식이다 (지붕을 얹지 않는다).
        ///  · 안개 숲: 이끼 낀 짙은 나뭇가지로 엮은 큰 새둥지
        ///  · 거울 호수: 마른 갈대로 엮은 밝은 새둥지, 안쪽은 흰 깃털
        ///  · 불꽃 봉우리: 검은 현무암 바위굴, 벽과 바닥을 따라 달아오른 금 (굴 안은 <see cref="CaveNook"/>: 종유석·석순·무너진 바위)
        ///  · 달빛 고원: 서리 낀 바위굴, 벽 발치와 입구에서 자라 나온 수정 무더기
        ///  · 바위 동굴: 긴 굴이 이미 덮고 있다 → 짚 깔개만
        /// 둥지 바닥은 길과 같은 높이라서 드래곤이 둥지 턱에서 내려서지 않고 평평하게 달려 나간다 (NestBed).
        /// 바위굴은 둥지 뒤 26 m에서 둥글게 막히고 앞 7 m에 입구가 뚫려 있다. 카메라(다 자라면 드래곤 뒤 20 m, 위 8 m)도 굴 안에 들어가도록 깊고 높게 판다.
        /// 굴 벽은 부딪힌다. 새둥지와 깔개는 보기만 한다.
        /// </summary>
        void BuildNest(Transform root, NestSite site, Vector3 floor, Quaternion rot, Look look)
        {
            var nest = new GameObject("NestRing").transform;
            nest.SetParent(root, false);
            nest.SetPositionAndRotation(floor, rot);
            int seed = (site.id.GetHashCode() & 0x7fffffff) % 100000;

            var straw = new NestBed.Colors
            {
                bed = new Color(0.62f, 0.5f, 0.3f), bedEdge = new Color(0.5f, 0.4f, 0.25f),
                twigA = new Color(0.66f, 0.54f, 0.32f), twigB = new Color(0.55f, 0.43f, 0.25f), twigC = new Color(0.74f, 0.63f, 0.4f),
                lining = new Color(0.9f, 0.88f, 0.8f), stone = look.crag, stoneTop = Color.Lerp(look.crag, look.ground, 0.5f),
            };
            switch (site.biome)
            {
                case NestBiome.MistForest:
                    NestBed.Build(nest, NestBed.Style.BirdNest, new NestBed.Colors
                    {
                        bed = new Color(0.36f, 0.3f, 0.2f), bedEdge = new Color(0.3f, 0.33f, 0.2f),
                        twigA = new Color(0.32f, 0.23f, 0.15f), twigB = new Color(0.24f, 0.17f, 0.11f), twigC = new Color(0.3f, 0.36f, 0.2f),
                        lining = new Color(0.25f, 0.45f, 0.24f),
                    }, Tint, seed);
                    break;
                case NestBiome.MirrorLake:
                    NestBed.Build(nest, NestBed.Style.BirdNest, new NestBed.Colors
                    {
                        bed = new Color(0.78f, 0.72f, 0.56f), bedEdge = new Color(0.7f, 0.66f, 0.5f),
                        twigA = new Color(0.8f, 0.72f, 0.5f), twigB = new Color(0.68f, 0.6f, 0.4f), twigC = new Color(0.62f, 0.66f, 0.44f),
                        lining = new Color(0.96f, 0.96f, 0.94f),
                    }, Tint, seed);
                    break;
                case NestBiome.EmberPeak:
                {
                    straw.bed = new Color(0.3f, 0.24f, 0.2f); straw.bedEdge = new Color(0.22f, 0.18f, 0.16f);
                    straw.twigA = new Color(0.36f, 0.27f, 0.2f); straw.twigB = new Color(0.22f, 0.17f, 0.14f); straw.twigC = new Color(0.5f, 0.3f, 0.16f);
                    NestBed.Build(nest, NestBed.Style.Cave, straw, Tint, seed);
                    // 검은 현무암 굴: 재 낀 바닥, 벽과 바닥을 따라 달아오른 금, 무너진 바위 틈의 불씨
                    BuildGrotto(nest, CaveNook.Accent.Ember, new CaveNook.Palette
                    {
                        rock = new Color(0.2f, 0.17f, 0.16f), deep = new Color(0.08f, 0.07f, 0.07f), calcite = new Color(0.42f, 0.36f, 0.32f),
                        damp = new Color(0.12f, 0.1f, 0.09f), floor = new Color(0.24f, 0.2f, 0.18f), sediment = new Color(0.36f, 0.33f, 0.31f),
                        accent = new Color(0.46f, 0.43f, 0.41f), rubble = new Color(0.15f, 0.13f, 0.12f), rubbleTop = new Color(0.3f, 0.27f, 0.25f),
                        drip = new Color(0.27f, 0.23f, 0.21f), dripTip = new Color(0.55f, 0.32f, 0.18f), pool = new Color(0.5f, 0.2f, 0.06f),
                    }, new Color(0.2f, 0.17f, 0.16f), new Color(0.42f, 0.38f, 0.36f), seed);
                    break;
                }
                case NestBiome.MoonHighland:
                {
                    straw.bed = new Color(0.7f, 0.72f, 0.84f); straw.bedEdge = new Color(0.6f, 0.62f, 0.76f);
                    straw.twigA = new Color(0.78f, 0.8f, 0.9f); straw.twigB = new Color(0.62f, 0.64f, 0.8f); straw.twigC = new Color(0.86f, 0.88f, 0.98f);
                    NestBed.Build(nest, NestBed.Style.Cave, straw, Tint, seed);
                    // 서리 낀 바위굴: 벽 발치와 움푹한 곳에서 수정 무더기가 자라 나오고, 바닥에 서리가 낀다
                    BuildGrotto(nest, CaveNook.Accent.Frost, new CaveNook.Palette
                    {
                        rock = new Color(0.42f, 0.42f, 0.56f), deep = new Color(0.16f, 0.16f, 0.26f), calcite = new Color(0.82f, 0.84f, 0.95f),
                        damp = new Color(0.26f, 0.26f, 0.38f), floor = new Color(0.5f, 0.5f, 0.62f), sediment = new Color(0.66f, 0.67f, 0.8f),
                        accent = new Color(0.75f, 0.88f, 1f), rubble = new Color(0.38f, 0.38f, 0.52f), rubbleTop = new Color(0.72f, 0.74f, 0.88f),
                        drip = new Color(0.74f, 0.76f, 0.9f), dripTip = new Color(0.9f, 0.94f, 1f), pool = new Color(0.3f, 0.38f, 0.6f),
                    }, new Color(0.5f, 0.5f, 0.62f), new Color(0.84f, 0.86f, 0.96f), seed);
                    break;
                }
                default: // 바위 동굴: 긴 굴이 덮고 있다
                    NestBed.Build(nest, NestBed.Style.Cave, straw, Tint, seed);
                    break;
            }
        }

        /// <summary>
        /// 둥지를 덮는 바위굴 (<see cref="CaveNook"/>): 둥근 굴 껍질(바깥 벽 두께 2.8 m)과 굴 안 장식. 바깥·위를 보는 면 색.
        /// 굴 벽은 부딪힌다 (바닥은 빼고: 드래곤이 바닥 메시에 걸리지 않게)
        /// </summary>
        Transform BuildGrotto(Transform nest, CaveNook.Accent accent, CaveNook.Palette pal, Color outside, Color top, int seed)
        {
            const float thick = 2.8f;
            var shape = new CaveNook.Shape(NestBed.GrottoHalfWidth, NestBed.GrottoHeight, NestBed.GrottoBack, NestBed.GrottoMouth, seed & 0xfff);
            var go = CaveNook.Build(nest, shape, pal, accent, Tint, clearHalf: 2.6f, clearTop: 9.6f, outerThick: thick, outside: outside, outsideTop: top,
                glow: accent == CaveNook.Accent.Ember ? LavaMat(hot: true) : null);
            go.name = NestBed.GrottoName;
            go.AddComponent<MeshCollider>().sharedMesh = CaveNook.Shell(shape, thick, floor: false);
            LandscapeArt.DressMouth(nest, NestBed.GrottoMouth, NestBed.GrottoHalfWidth, NestBed.GrottoHeight);
            return go.transform;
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
        /// <summary>
        /// 고향 뒤 산의 가운데가 절벽 앞면에서 뒤로 물러난 거리 (m). 산자락(반지름 520 m, 들쭉날쭉하면 더 넓다)이
        /// 절벽 앞면을 넘어 나오면 둥지 굴 입구를 산이 덮어 버린다: 자락이 절벽 안에 다 들어가게 넉넉히 물린다
        /// </summary>
        const float HomeMountainBack = 720f;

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
            var rock = LandscapeArt.Slate(Tint(new Color(0.58f, 0.56f, 0.52f)));
            var dark = Tint(new Color(0.41f, 0.39f, 0.37f));
            var scree = Tint(new Color(0.5f, 0.52f, 0.44f));
            foreach (Transform section in cliff)
                if (section.name.StartsWith("Wall") && section.TryGetComponent<MeshRenderer>(out var surface))
                    surface.sharedMaterial = rock;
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
            MeshPiece(root, "HomeMountain", new Vector3(cx, 0f, wallZ - HomeMountainBack), Quaternion.identity, Vector3.one,
                RockMesh.Mountain(520f, 760f, 3301, segments: 52, rings: 24, smooth: true), collider: true,
                NestPeaks.RampMaterial(Tint, "PeakRamp_Home", new Color(0.4f, 0.62f, 0.33f), new Color(0.58f, 0.56f, 0.52f), new Color(0.41f, 0.39f, 0.37f),
                    new Color(0.96f, 0.97f, 1f), 0.72f, 0.2f));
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

            // 종유석·석순: 통로를 따라 번갈아 길을 막는다 (피해 나는 재미). 부딪힌다.
            // 밑동이 넓게 퍼져 천장·바닥에 녹아들고 몸통에 물결 마디가 진 메시 (CaveNook): 바위에 꽂아 둔 뿔처럼 보이지 않게
            var stone = Tint(Color.Lerp(look.crag, new Color(0.78f, 0.74f, 0.66f), 0.45f));
            var tip = Tint(new Color(0.88f, 0.85f, 0.76f));
            int si = 0;
            void SpikeAt(Vector2 at, float length, bool hanging, float ceiling)
            {
                var pos = foot + rot * new Vector3(at.x, hanging ? ceiling + 4f : -1f, at.y);
                var q = rot * Quaternion.Euler(hanging ? 180f : 0f, R(0f, 360f), 0f) * Quaternion.Euler(R(-5f, 5f), 0f, R(-5f, 5f));
                float girth = length * (hanging ? 0.62f : 0.66f);
                MeshPiece(caveRoot, hanging ? "Stalactite" : "Stalagmite", pos, q, new Vector3(girth, length + 5f, girth),
                    hanging ? CaveNook.Stalactite(si) : CaveNook.Stalagmite(si), collider: true, stone, tip);
                si++;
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

            // 둥지 방 벽 발치: 무너진 큰 바위와 굴러 나온 잔돌 무더기, 석회 테두리 물웅덩이 (달려 나가는 길은 비운다)
            var rubble = Tint(Color.Lerp(look.crag, Color.black, 0.18f));
            var rubbleTop = Tint(Color.Lerp(look.crag, look.ground, 0.35f));
            for (int k = 0; k < 11; k++)
            {
                float ang = (k + R(0.1f, 0.9f)) / 11f * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
                var at = dir * R(CR * 0.8f, CR * 0.92f);
                if (at.y > -12f && Mathf.Abs(at.x) < W + 6f) continue;
                float boulder = R(7f, 13f);
                MeshPiece(caveRoot, "CaveBoulder", foot + rot * new Vector3(at.x, boulder * 0.18f, at.y), rot * Quaternion.Euler(R(-10f, 10f), R(0f, 360f), R(-10f, 10f)),
                    new Vector3(boulder * R(1.1f, 1.5f), boulder * R(0.65f, 0.9f), boulder * R(0.9f, 1.2f)), CaveNook.Rubble(k), collider: false, rubble, rubbleTop);
                for (int b = 0; b < 5; b++)
                {
                    var bp = at - dir * R(0.4f, 1.4f) * boulder + new Vector2(dir.y, -dir.x) * R(-1f, 1f) * boulder;
                    if (bp.y > -12f && Mathf.Abs(bp.x) < W) continue;
                    float sz = boulder * R(0.12f, 0.3f);
                    MeshPiece(caveRoot, "CaveRubble", foot + rot * new Vector3(bp.x, sz * 0.12f, bp.y), rot * Quaternion.Euler(R(-20f, 20f), R(0f, 360f), R(-20f, 20f)),
                        new Vector3(sz * R(1f, 1.4f), sz * R(0.55f, 0.85f), sz), CaveNook.Rubble(b + k), collider: false, rubble, rubbleTop);
                }
            }
            var poolRim = Tint(new Color(0.78f, 0.74f, 0.64f));
            var poolWater = Tint(new Color(0.16f, 0.24f, 0.3f));
            foreach (var at in new[] { new Vector2(-CR * 0.62f, -CR * 0.35f), new Vector2(CR * 0.58f, -CR * 0.5f), new Vector2(-CR * 0.3f, -CR * 0.7f) })
            {
                float r = R(5f, 9f);
                MeshPiece(caveRoot, "CavePoolRim", foot + rot * new Vector3(at.x, 0.04f, at.y), rot, Vector3.one, RockMesh.Patch(r * 1.25f, (int)(r * 97f), 26), collider: false, poolRim, poolRim);
                MeshPiece(caveRoot, "CavePool", foot + rot * new Vector3(at.x, 0.07f, at.y), rot, Vector3.one, RockMesh.Patch(r, (int)(r * 131f), 26), collider: false, poolWater, poolRim);
            }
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
            // 찾은 순간(바람길을 뚫고 안쪽에 들어섬, R-363): 바람길이 걷히고(NestStorm) 화로에 불이 붙는다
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
