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
    /// - 아직 못 찾은 둥지 위에는 빛기둥이 서 있고, 가까이 날아가면 찾은 것으로 저장되며 기둥이 금빛으로 바뀐다.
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
        const float GroundSize = 10000f;
        /// <summary>폭풍 구름 벽 위로 솟아 멀리서도 보이게</summary>
        const float BeaconHeight = 320f;

        static readonly Color BeaconIdle = new Color(0.75f, 0.9f, 1f);
        static readonly Color BeaconFound = new Color(1f, 0.78f, 0.3f);

        class Beacon
        {
            public NestSite site;
            public Renderer pillar;
            public Transform ring;
            public float flash; // 찾은 순간 1 → 0
        }

        FlightSession _session;
        readonly List<Beacon> _beacons = new List<Beacon>();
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

        void Setup(FlightSession session)
        {
            _session = session;
            Site = DragonCare.IsLoaded ? DragonCare.CurrentNest : NestCatalog.Home;

            var worldGo = GameObject.Find(WorldBatcher.RootName);
            var world = worldGo ? worldGo.transform : transform;
            GrabMaterials(world);
            WidenGround(world);

            foreach (var site in NestCatalog.All)
            {
                if (site.IsHome) continue;
                BuildRegion(site, world);
                MakeBeacon(site);
            }
            Physics.SyncTransforms(); // 같은 프레임의 먹이 배치 레이가 새 바위산·나무에 걸리게

            if (!Site.IsHome) StartFrom(Site);
            else if (session.spawner) session.spawner.siteRareScale = 1f;
            RefreshBeacons();
            gameObject.AddComponent<NestStorm>().Setup(session, _base);
        }

        /// <summary>먼 둥지에서 출발: 바위산 위 둥지·도약 지점을 쓰고, 야생 동물을 그 둘레로 옮긴다</summary>
        void StartFrom(NestSite site)
        {
            var fwd = site.Forward;
            var rot = Quaternion.Euler(0f, site.yaw, 0f);
            var nest = new GameObject("Nest_" + site.id).transform;
            nest.SetParent(transform, false);
            nest.SetPositionAndRotation(site.nestFloor + Vector3.up * StandHeight, rot);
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
            var floor = site.nestFloor;
            var foot = new Vector3(floor.x, 0f, floor.z);

            // 땅 색: 구역과 바위산을 덮는 판 (Plane이라 물속에서 올려다보면 보이지 않는다)
            var mid = (site.areaCenter + foot) * 0.5f;
            float span = Mathf.Max(site.areaSize.x, site.areaSize.y) + NestCatalog.NestToArea + 160f;
            var patch = Prim(PrimitiveType.Plane, "GroundPatch", root, new Vector3(mid.x, 0.05f, mid.z), new Vector3(span / 10f, 1f, span / 10f),
                Tint(look.ground), collider: false);
            patch.transform.rotation = rot;

            // 바위산: 위가 평평한 기둥 (둥지에서 앞으로 도움닫기 길이만큼 + 끝) + 넓은 아랫단
            float h = floor.y;
            Box(root, "Crag_Top", foot, rot, new Vector3(0f, h * 0.5f, (RunUpLength - 14f) * 0.5f), new Vector3(18f, h, RunUpLength + 14f), Tint(look.crag));
            Box(root, "Crag_Base", foot, rot, new Vector3(0f, h * 0.3f, -4f), new Vector3(34f, h * 0.6f, 44f), Tint(look.crag));
            for (int i = 0; i < 8; i++)
            {
                float a = Range(rng, 0f, Mathf.PI * 2f);
                float s = Range(rng, 6f, 11f);
                var p = foot + right * (Mathf.Cos(a) * 19f) + fwd * (Mathf.Sin(a) * 24f - 4f);
                var lump = Prim(PrimitiveType.Sphere, "Crag_Lump", root, p + Vector3.up * (s * 0.3f), new Vector3(s * 1.3f, s, s * 1.1f), Tint(look.crag));
                lump.transform.rotation = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);
            }
            // 둥지 자리 + 도약 구간 (고향 절벽과 같은 노란 띠 · 흰 선)
            Prim(PrimitiveType.Cylinder, "NestRing", root, floor + Vector3.up * 0.15f, new Vector3(4f, 0.3f, 4f), _nest, collider: false);
            var p0 = DragonCare.IsLoaded ? DragonCare.CurrentFlightParams() : new DragonRecipe.Flight.FlightParams();
            float zone = p0.jumpZoneLength, line = p0.perfectJumpDistance;
            Box(root, "JumpZone", floor, rot, new Vector3(0f, 0.03f, RunUpLength - zone * 0.5f), new Vector3(4f, 0.04f, zone), _jumpZone, collider: false);
            Box(root, "JumpLine", floor, rot, new Vector3(0f, 0.05f, RunUpLength - line * 0.5f), new Vector3(4f, 0.05f, line), _jumpLine, collider: false);

            // 연못 (콜라이더 없음. 드래곤이 들어가 헤엄칠 수 있다)
            var ponds = new List<(Vector3 c, Vector2 r)>();
            Vector2 half = site.areaSize * 0.5f;
            for (int i = 0, tries = 0; i < look.ponds && tries < 60; tries++)
            {
                var size = new Vector2(Range(rng, look.pondMin, look.pondMax), Range(rng, look.pondMin, look.pondMax) * 0.8f);
                var c = site.areaCenter + new Vector3(Range(rng, -half.x + size.x, half.x - size.x), 0f, Range(rng, -half.y + size.y, half.y - size.y));
                bool clash = false;
                foreach (var o in ponds)
                    if ((new Vector2(c.x - o.c.x, c.z - o.c.z)).magnitude < (Mathf.Max(size.x, size.y) + Mathf.Max(o.r.x, o.r.y)) * 0.6f) clash = true;
                if (clash) continue;
                ponds.Add((c, size));
                Prim(PrimitiveType.Cylinder, $"Pond_{site.id}_{i}", root, new Vector3(c.x, 0.07f, c.z), new Vector3(size.x, 0.02f, size.y), _water, collider: false);
                i++;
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
                    if ((new Vector2(p.x - foot.x, p.z - foot.z)).magnitude < 45f) continue; // 바위산 둘레는 비워 둔다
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

        // ───────── 빛기둥 · 찾기 ─────────

        void MakeBeacon(NestSite site)
        {
            var root = new GameObject("Beacon_" + site.id).transform;
            root.SetParent(transform, false);
            root.position = site.nestFloor;
            // 정적 배칭에서 빠지고(World 밖), 색을 바꿀 수 있게 기둥마다 머티리얼을 따로 둔다
            var pillarMat = new Material(_base) { color = BeaconIdle };
            var pillar = Prim(PrimitiveType.Cylinder, "Pillar", root, site.nestFloor + Vector3.up * (BeaconHeight * 0.5f + 3f),
                new Vector3(1.6f, BeaconHeight * 0.5f, 1.6f), pillarMat, collider: false).GetComponent<Renderer>();
            pillar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var ring = Prim(PrimitiveType.Cylinder, "Ring", root, site.nestFloor + Vector3.up * 2f, new Vector3(6f, 0.05f, 6f), pillarMat, collider: false).transform;
            ring.gameObject.SetActive(false);
            _beacons.Add(new Beacon { site = site, pillar = pillar, ring = ring });
        }

        void RefreshBeacons()
        {
            var nests = DragonCare.IsLoaded ? DragonCare.Nests : null;
            foreach (var b in _beacons)
            {
                bool found = NestLogic.IsDiscovered(nests, b.site.id);
                if (b.flash <= 0f) b.pillar.sharedMaterial.color = found ? BeaconFound : BeaconIdle;
                // 찾은 둥지는 기둥을 가늘게 (멀리서도 어디인지는 보이게)
                var s = b.pillar.transform.localScale;
                float w = found ? 0.8f : 1.6f;
                b.pillar.transform.localScale = new Vector3(w, s.y, w);
            }
        }

        void Update()
        {
            if (!_session || GamePause.IsPaused) return;

            // 찾은 순간: 기둥이 하얗게 번쩍였다가 금빛으로, 둥지 둘레로 고리가 퍼진다
            foreach (var b in _beacons)
            {
                if (b.flash <= 0f) continue;
                b.flash = Mathf.Max(0f, b.flash - Time.deltaTime * 0.6f);
                float t = 1f - b.flash;
                b.pillar.sharedMaterial.color = Color.Lerp(Color.white, BeaconFound, t);
                b.ring.gameObject.SetActive(b.flash > 0f);
                float r = Mathf.Lerp(6f, 90f, t);
                b.ring.localScale = new Vector3(r, 0.05f, r);
                if (b.flash <= 0f) RefreshBeacons();
            }

            if (_session.Current != FlightSession.State.Flying || !_session.dragon || !DragonCare.IsLoaded) return;
            var near = NestLogic.FindNear(DragonCare.Nests, _session.dragon.transform.position);
            if (near == null || !DragonCare.DiscoverNest(near.id)) return;
            foreach (var b in _beacons)
                if (b.site == near) b.flash = 1f;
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
