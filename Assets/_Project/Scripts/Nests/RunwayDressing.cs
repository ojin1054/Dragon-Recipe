using System.Collections.Generic;
using DragonRecipe.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// [임시 풍경] 출발 도움닫기 길(둥지 → 발판 끝)을 꾸민다. 시안 A '흙길과 이끼'.
    /// 상자·공 대신 다듬은 메시(NestCraftMesh·RockMesh)로 만든다: 가장자리가 물결치는 흙길 띠, 끝이 뾰족한 발톱 홈, 둥글게 닳은 자갈, 휘어진 풀 포기와 꽃잎.
    /// 고향 둥지의 솟은 원판은 감추고 길과 같은 높이로 짚 깔개를 깐다 (달리다 둥지 턱에서 내려서지 않게).
    /// - 자주 달려서 닳은 흙길과 발톱 자국, 길가 자갈
    /// - 도약 구간(JumpZone)은 햇빛 받은 밝은 바위, 완벽 거리(JumpLine)는 이끼 낀 끝자락
    /// - 발판 가장자리 풀 무더기·작은 꽃, 끝자락 이끼 덩이, 고향 절벽이면 동굴 입구에 늘어진 덩굴
    /// 'NestRing'과 'JumpZone'을 함께 가진 곳(고향 'World', 먼 둥지 'NestRegion_*')마다 한 번 붙는다.
    /// 정적 배칭(WorldBatcher, 두 프레임 뒤)보다 먼저 세워서 함께 묶인다. 콜라이더 없음.
    /// </summary>
    public static class RunwayDressing
    {
        public const string RootName = "RunwayDressing";
        const string RegionPrefix = "NestRegion_";

        struct Palette
        {
            public Color dirt, dirtWorn, claw, pebbleA, pebbleB, sunStone, moss, grassA, grassB, flower, vine;
        }

        static readonly Palette Meadow = new Palette
        {
            dirt = new Color(0.42f, 0.33f, 0.25f), dirtWorn = new Color(0.55f, 0.43f, 0.31f), claw = new Color(0.25f, 0.19f, 0.14f),
            pebbleA = new Color(0.42f, 0.37f, 0.32f), pebbleB = new Color(0.52f, 0.47f, 0.41f),
            sunStone = new Color(0.74f, 0.69f, 0.58f), moss = new Color(0.42f, 0.68f, 0.3f),
            grassA = new Color(0.42f, 0.66f, 0.3f), grassB = new Color(0.33f, 0.56f, 0.24f),
            flower = new Color(0.98f, 0.88f, 0.4f), vine = new Color(0.33f, 0.52f, 0.22f),
        };

        static Palette PaletteOf(NestBiome? biome)
        {
            var p = Meadow;
            switch (biome)
            {
                case NestBiome.MistForest:
                    p.moss = new Color(0.25f, 0.48f, 0.26f); p.grassA = new Color(0.2f, 0.42f, 0.22f); p.grassB = new Color(0.15f, 0.34f, 0.18f);
                    p.flower = new Color(0.85f, 0.9f, 1f);
                    break;
                case NestBiome.EmberPeak: // 재 덮인 흙, 그을린 풀, 끝자락은 식지 않은 불씨 바위
                    p.dirt = new Color(0.22f, 0.17f, 0.15f); p.dirtWorn = new Color(0.32f, 0.24f, 0.2f); p.claw = new Color(0.12f, 0.09f, 0.08f);
                    p.pebbleA = new Color(0.18f, 0.15f, 0.14f); p.pebbleB = new Color(0.28f, 0.22f, 0.2f);
                    p.sunStone = new Color(0.46f, 0.36f, 0.3f); p.moss = new Color(0.95f, 0.45f, 0.15f);
                    p.grassA = new Color(0.38f, 0.22f, 0.12f); p.grassB = new Color(0.28f, 0.16f, 0.1f); p.flower = new Color(1f, 0.55f, 0.15f);
                    break;
                case NestBiome.MoonHighland: // 서리 낀 흙, 푸른 이끼
                    p.dirt = new Color(0.56f, 0.56f, 0.66f); p.dirtWorn = new Color(0.68f, 0.68f, 0.78f); p.claw = new Color(0.36f, 0.36f, 0.46f);
                    p.pebbleA = new Color(0.55f, 0.52f, 0.75f); p.pebbleB = new Color(0.66f, 0.64f, 0.84f);
                    p.sunStone = new Color(0.86f, 0.87f, 0.95f); p.moss = new Color(0.55f, 0.72f, 0.98f);
                    p.grassA = new Color(0.62f, 0.72f, 0.95f); p.grassB = new Color(0.5f, 0.6f, 0.86f); p.flower = new Color(0.92f, 0.95f, 1f);
                    break;
            }
            return p;
        }

        static readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>();
        static Material _base;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            _mats.Clear();
            _base = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() => DressAll();

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => DressAll();

        /// <summary>씬의 모든 출발 길을 꾸민다 (이미 꾸민 곳은 건너뛴다)</summary>
        public static void DressAll()
        {
            var worldGo = GameObject.Find(WorldBatcher.RootName);
            if (!worldGo) return;
            NestWorld.EnsureBuilt(); // 먼 둥지 바위산이 먼저 서 있게
            var world = worldGo.transform;
            TryDress(world, null);
            for (int i = 0; i < world.childCount; i++)
            {
                var c = world.GetChild(i);
                if (!c.name.StartsWith(RegionPrefix)) continue;
                var site = NestCatalog.Find(c.name.Substring(RegionPrefix.Length));
                TryDress(c, site != null ? site.biome : (NestBiome?)null);
            }
        }

        static void TryDress(Transform container, NestBiome? biome)
        {
            var ring = container.Find("NestRing");
            var zone = container.Find("JumpZone");
            if (!ring || !zone || container.Find(RootName)) return;
            var line = container.Find("JumpLine");
            var cliff = container.Find(CliffWall.RootName);
            if (!_base)
            {
                var r = ring.GetComponent<Renderer>() ?? zone.GetComponent<Renderer>();
                if (r) _base = r.sharedMaterial;
            }
            if (!_base) return;
            Build(container, ring, zone, line, cliff != null, PaletteOf(biome));
        }

        static Material Mat(Color c)
        {
            if (_mats.TryGetValue(c, out var m) && m) return m;
            m = new Material(_base) { color = c, name = "Runway_" + ColorUtility.ToHtmlStringRGB(c) };
            _mats[c] = m;
            return m;
        }

        static Mesh[] _pebbles;
        static Mesh[] _tufts;
        static Mesh _flower;

        static void Build(Transform container, Transform ring, Transform zone, Transform line, bool homeCliff, Palette pal)
        {
            var root = new GameObject(RootName).transform;
            root.SetParent(container, false);

            // 둥지 원판(고향 'NestRing' 원기둥)은 바닥보다 솟아 있다: 감추고 길과 같은 높이로 짚 깔개를 깐다
            var ringRenderer = ring.GetComponent<Renderer>();
            Vector3 floor = ringRenderer ? ring.position - Vector3.up * 0.15f : ring.position;
            Vector3 fwd = zone.position - ring.position;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            var rot = Quaternion.LookRotation(fwd, Vector3.up);
            float length = NestWorld.RunUpLength;
            float zoneLen = Mathf.Max(0.5f, zone.localScale.z);
            float lineLen = line ? Mathf.Max(0.3f, line.localScale.z) : 0f;
            float zoneStart = length - zoneLen;
            bool grotto = ring.Find(NestBed.GrottoName);
            // 고향 절벽: 동굴 폭 안쪽만, 발판(바깥)은 벽에서 튀어나온 마지막 구간. 바위굴 둥지: 굴 입구까지가 안쪽
            float halfInside = homeCliff ? CliffWall.CaveWidth * 0.5f - 0.6f : grotto ? NestBed.GrottoHalfWidth - 1.5f : 7.5f;
            float halfLedge = homeCliff ? CliffWall.LedgeWidth * 0.5f - 0.4f : 8.5f;
            float outsideFrom = homeCliff ? length - CliffWall.LedgeLength : grotto ? NestBed.GrottoMouth + 0.8f : 0f;
            var rng = new System.Random(container.name.GetHashCode() & 0x7fffffff);
            int seed = container.name.GetHashCode() & 0xfff;

            Vector3 P(float x, float z, float y) => floor + right * x + fwd * z + Vector3.up * y;
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            _pebbles ??= new[] { RockMesh.Blob(301, 0.3f, 9, 6), RockMesh.Blob(317, 0.22f, 9, 6), RockMesh.Blob(331, 0.36f, 9, 6), RockMesh.Blob(347, 0.26f, 9, 6) };
            _tufts ??= new[] { NestCraftMesh.Tuft(11), NestCraftMesh.Tuft(23, 12), NestCraftMesh.Tuft(37, 7) };
            _flower ??= NestCraftMesh.Flower();

            if (ringRenderer)
            {
                // 고향 둥지는 절벽 굴 안: 동굴식 짚 깔개
                ringRenderer.enabled = false;
                var bed = new GameObject("NestBed").transform;
                bed.SetParent(root, false);
                bed.SetPositionAndRotation(floor, rot);
                NestBed.Build(bed, NestBed.Style.Cave, new NestBed.Colors
                {
                    bed = new Color(0.66f, 0.54f, 0.32f), bedEdge = new Color(0.55f, 0.44f, 0.27f),
                    twigA = new Color(0.72f, 0.6f, 0.36f), twigB = new Color(0.58f, 0.46f, 0.27f), twigC = new Color(0.8f, 0.7f, 0.45f),
                    lining = new Color(0.9f, 0.88f, 0.8f), stone = pal.pebbleA, stoneTop = pal.pebbleB,
                }, Mat, seed);
            }

            // ── 도약 구간은 햇빛 받은 바위, 완벽 거리는 이끼 낀 끝자락: 네모 판 대신 가장자리가 들쭉날쭉한 판 ──
            HideBox(zone);
            if (line) HideBox(line);
            Flat(root, "SunStone", P(0f, zoneStart, 0.035f), rot, NestCraftMesh.Ribbon(zoneLen, 3.4f, 0.22f, seed + 1, roundStart: true, roundEnd: false), Mat(pal.sunStone));
            if (line)
                Flat(root, "MossLine", P(0f, length - lineLen, 0.05f), rot, NestCraftMesh.Ribbon(lineLen, 4.3f, 0.3f, seed + 2, roundStart: true, roundEnd: false, rows: 8), Mat(pal.moss));

            // ── 닳은 흙길: 넓고 어두운 바깥 띠 + 가운데 밝게 닳은 띠 (가장자리가 물결치는 띠) ──
            float pathFrom = NestBed.BedRadius * 0.7f, pathTo = zoneStart + 1.2f;
            Flat(root, "Path", P(0f, pathFrom, 0.03f), rot, NestCraftMesh.Ribbon(pathTo - pathFrom, 2.2f, 0.28f, seed + 3), Mat(pal.dirt));
            Flat(root, "PathWorn", P(0f, pathFrom + 0.5f, 0.04f), rot, NestCraftMesh.Ribbon(pathTo - pathFrom - 1.2f, 1.15f, 0.3f, seed + 4), Mat(pal.dirtWorn));
            // 흙길 양옆으로 번진 흙
            for (int i = 0; i < 8; i++)
            {
                float z = R(pathFrom + 1f, pathTo - 3f);
                float side = i % 2 == 0 ? -1f : 1f;
                Flat(root, "PathEdge", P(side * R(1.8f, 2.3f), z, 0.025f), rot * Quaternion.Euler(0f, R(-25f, 25f), 0f),
                    NestCraftMesh.Ribbon(R(1.4f, 2.6f), R(0.35f, 0.6f), 0.35f, seed + 10 + i), Mat(pal.dirt));
            }

            // ── 발톱 자국: 끝이 뾰족한 홈 세 줄씩 ──
            var clawMat = Mat(pal.claw);
            var groove = NestCraftMesh.Ribbon(1f, 0.5f, 0f, 7, rows: 6, cols: 2);
            for (int g = 0; g < 6; g++)
            {
                float z = Mathf.Lerp(pathFrom + 2f, zoneStart - 1.5f, (g + R(0f, 0.6f)) / 6f);
                float x = (g % 2 == 0 ? -0.55f : 0.55f) + R(-0.15f, 0.15f);
                var gr = rot * Quaternion.Euler(0f, R(-14f, 14f), 0f);
                Vector3 side = gr * Vector3.right;
                for (int k = -1; k <= 1; k++)
                {
                    float len = 0.8f - Mathf.Abs(k) * 0.18f;
                    var go = Flat(root, "Claw", P(x, z, 0.052f) + side * (k * 0.2f) - (gr * Vector3.forward) * (len * 0.5f), gr, groove, clawMat);
                    go.transform.localScale = new Vector3(0.14f, 1f, len);
                }
            }

            // ── 길가 자갈: 둥글게 닳은 돌 ──
            for (int i = 0; i < 30; i++)
            {
                float z = R(1f, length - 0.8f);
                float half = z < outsideFrom ? halfInside : halfLedge;
                float x = (rng.NextDouble() < 0.5 ? -1f : 1f) * R(2.4f, half);
                float s = R(0.18f, 0.5f);
                Solid(root, "Pebble", P(x, z, s * 0.15f), Quaternion.Euler(R(-10f, 10f), R(0f, 360f), R(-10f, 10f)),
                    new Vector3(s * R(1f, 1.4f), s * 0.6f, s), _pebbles[i % _pebbles.Length], Mat(i % 3 == 0 ? pal.pebbleB : pal.pebbleA), Mat(pal.moss));
            }

            // ── 발판 가장자리 풀 포기와 작은 꽃 (굴 밖) ──
            float grassFrom = Mathf.Max(outsideFrom + 0.6f, 1f);
            var grassA = Mat(pal.grassA);
            var grassB = Mat(pal.grassB);
            var flowerHeart = Mat(new Color(0.95f, 0.72f, 0.22f));
            for (int i = 0; i < 30; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float z = R(grassFrom, length - 0.6f);
                float x = side * R(3.4f, halfLedge);
                float h = R(0.45f, 0.85f);
                Solid(root, "Grass", P(x, z, 0f), Quaternion.Euler(0f, R(0f, 360f), 0f), new Vector3(h * R(0.9f, 1.3f), h, h * R(0.9f, 1.3f)),
                    _tufts[i % _tufts.Length], grassB, grassA, shadows: false);
                if (i % 3 == 0)
                    Solid(root, "Flower", P(x + R(-0.2f, 0.2f), z + R(-0.2f, 0.2f), h * R(0.55f, 0.8f)), Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)),
                        Vector3.one * R(0.32f, 0.45f), _flower, Mat(pal.flower), flowerHeart, shadows: false);
            }
            // 가장자리 이끼 얼룩
            for (int i = 0; i < 8; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                Flat(root, "MossPatch", P(side * R(halfLedge - 1.4f, halfLedge - 0.4f), R(grassFrom, length - 0.5f), 0.045f), Quaternion.Euler(0f, R(0f, 360f), 0f),
                    RockMesh.Patch(R(0.6f, 1.1f), seed + 40 + i, 18), grassB, Mat(Color.Lerp(pal.grassB, pal.grassA, 0.5f)));
            }

            // ── 끝자락 이끼 덩이 (완벽 거리 자리를 따라) ──
            var mossMat = Mat(pal.moss);
            var mossTop = Mat(Color.Lerp(pal.moss, Color.white, 0.15f));
            for (int i = 0; i < 11; i++)
            {
                float x = Mathf.Lerp(-halfLedge + 0.4f, halfLedge - 0.4f, i / 10f) + R(-0.2f, 0.2f);
                float s = R(0.6f, 1f);
                Solid(root, "MossLip", P(x, length - R(0.1f, 0.35f), 0.02f), Quaternion.Euler(0f, R(0f, 360f), 0f),
                    new Vector3(s, 0.26f, s * 0.6f), _pebbles[i % _pebbles.Length], mossMat, mossTop, shadows: false);
            }

            // ── 동굴 입구에 늘어진 덩굴 (고향 절벽) ──
            if (homeCliff)
            {
                float wallZ = length - CliffWall.LedgeLength;
                float roof = CliffWall.CaveHeight;
                float[] xs = { -4.7f, -3.4f, -1.9f, 2.2f, 3.6f, 4.8f };
                var vineMat = Mat(pal.vine);
                var leafMat = Mat(pal.grassA);
                foreach (float vx in xs)
                {
                    float len = R(1.8f, 4.6f);
                    float x = vx + R(-0.3f, 0.3f);
                    float z = wallZ + R(0.6f, 1.1f);
                    Part(root, PrimitiveType.Cylinder, "Vine", P(x, z, roof - len * 0.5f + 0.4f), rot * Quaternion.Euler(0f, 0f, R(-4f, 4f)),
                        new Vector3(0.09f, len * 0.5f, 0.09f), vineMat);
                    int leaves = Mathf.Max(2, Mathf.RoundToInt(len * 1.2f));
                    for (int k = 0; k < leaves; k++)
                    {
                        float y = roof + 0.3f - len * (k + 0.5f) / leaves;
                        float s = R(0.22f, 0.36f);
                        Part(root, PrimitiveType.Sphere, "Leaf", P(x + R(-0.15f, 0.15f), z - 0.05f, y), Quaternion.Euler(0f, R(0f, 360f), 0f),
                            new Vector3(s, s * 0.7f, s * 0.5f), leafMat);
                    }
                }
            }
        }

        /// <summary>예전 네모 판(도약 구간·완벽 거리)은 자리 표시로만 남기고 감춘다</summary>
        static void HideBox(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            if (r) r.enabled = false;
        }

        /// <summary>바닥에 붙은 납작한 메시 (그림자 없음)</summary>
        static GameObject Flat(Transform root, string name, Vector3 pos, Quaternion rot, Mesh mesh, params Material[] mats)
            => Solid(root, name, pos, rot, Vector3.one, mesh, mats[0], mats.Length > 1 ? mats[1] : mats[0], shadows: false);

        static GameObject Solid(Transform root, string name, Vector3 pos, Quaternion rot, Vector3 scale, Mesh mesh, Material a, Material b, bool shadows = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = mesh.subMeshCount > 1 ? new[] { a, b } : new[] { a };
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static void Part(Transform root, PrimitiveType type, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col) { col.enabled = false; Object.Destroy(col); }
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
