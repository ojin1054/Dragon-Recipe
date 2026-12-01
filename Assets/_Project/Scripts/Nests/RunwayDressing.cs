using System.Collections.Generic;
using DragonRecipe.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// [임시 풍경] 출발 도움닫기 길(둥지 → 발판 끝)을 꾸민다. 시안 A '흙길과 이끼'.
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
            var r = ring.GetComponent<Renderer>();
            if (!_base && r) _base = r.sharedMaterial;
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

        static void Build(Transform container, Transform ring, Transform zone, Transform line, bool homeCliff, Palette pal)
        {
            var root = new GameObject(RootName).transform;
            root.SetParent(container, false);

            Vector3 floor = ring.position - Vector3.up * 0.15f;
            Vector3 fwd = zone.position - ring.position;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            var rot = Quaternion.LookRotation(fwd, Vector3.up);
            float length = NestWorld.RunUpLength;
            float zoneLen = Mathf.Max(0.5f, zone.localScale.z);
            float zoneStart = length - zoneLen;
            // 고향 절벽: 동굴 폭 안쪽만, 발판(바깥)은 벽에서 튀어나온 마지막 구간
            float halfInside = homeCliff ? CliffWall.CaveWidth * 0.5f - 0.6f : 7.5f;
            float halfLedge = homeCliff ? CliffWall.LedgeWidth * 0.5f - 0.4f : 8.5f;
            float outsideFrom = homeCliff ? length - CliffWall.LedgeLength : 0f;
            var rng = new System.Random(container.name.GetHashCode() & 0x7fffffff);

            Vector3 P(float x, float z, float y) => floor + right * x + fwd * z + Vector3.up * y;
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // ── 도약 구간은 햇빛 받은 바위, 완벽 거리는 이끼 낀 끝자락 (넓혀서 바닥 결처럼) ──
            Recolor(zone, Mat(pal.sunStone), 7f);
            if (line) Recolor(line, Mat(pal.moss), 9f);

            // ── 닳은 흙길: 넓고 어두운 바깥 띠 + 가운데 밝게 닳은 띠 ──
            float pathFrom = 1.2f, pathTo = zoneStart;
            float pathLen = pathTo - pathFrom, pathMid = (pathFrom + pathTo) * 0.5f;
            Part(root, PrimitiveType.Cube, "Path", P(0f, pathMid, 0.03f), rot, new Vector3(4.2f, 0.02f, pathLen), Mat(pal.dirt));
            Part(root, PrimitiveType.Cube, "PathWorn", P(0f, pathMid - 0.1f, 0.04f), rot, new Vector3(2.4f, 0.02f, pathLen - 0.2f), Mat(pal.dirtWorn));
            // 흙길 가장자리를 들쭉날쭉하게
            for (int i = 0; i < 10; i++)
            {
                float z = R(pathFrom + 1f, pathTo - 1f);
                float side = i % 2 == 0 ? -1f : 1f;
                Part(root, PrimitiveType.Cylinder, "PathEdge", P(side * R(1.9f, 2.3f), z, 0.025f), rot,
                    new Vector3(R(0.8f, 1.5f), 0.01f, R(1.2f, 2.2f)), Mat(pal.dirt));
            }

            // ── 발톱 자국: 세 줄씩 ──
            var clawMat = Mat(pal.claw);
            for (int g = 0; g < 6; g++)
            {
                float z = Mathf.Lerp(pathFrom + 2f, pathTo - 1.5f, (g + R(0f, 0.6f)) / 6f);
                float x = (g % 2 == 0 ? -0.55f : 0.55f) + R(-0.15f, 0.15f);
                var gr = rot * Quaternion.Euler(0f, R(-14f, 14f), 0f);
                Vector3 side = gr * Vector3.right;
                for (int k = -1; k <= 1; k++)
                    Part(root, PrimitiveType.Cube, "Claw", P(x, z, 0.052f) + side * (k * 0.2f), gr, new Vector3(0.07f, 0.01f, 0.75f - Mathf.Abs(k) * 0.15f), clawMat);
            }

            // ── 길가 자갈 ──
            for (int i = 0; i < 26; i++)
            {
                float z = R(1f, length - 0.8f);
                float half = z < outsideFrom ? halfInside : halfLedge;
                float x = (rng.NextDouble() < 0.5 ? -1f : 1f) * R(2.4f, half);
                float s = R(0.15f, 0.42f);
                Part(root, PrimitiveType.Sphere, "Pebble", P(x, z, s * 0.18f), Quaternion.Euler(0f, R(0f, 360f), 0f),
                    new Vector3(s, s * 0.6f, s * R(0.8f, 1.2f)), Mat(i % 3 == 0 ? pal.pebbleB : pal.pebbleA));
            }

            // ── 발판 가장자리 풀 무더기와 작은 꽃 (동굴 밖) ──
            float grassFrom = Mathf.Max(outsideFrom + 0.6f, 1f);
            for (int i = 0; i < 26; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float z = R(grassFrom, length - 0.6f);
                float x = side * R(3.6f, halfLedge);
                var basePos = P(x, z, 0f);
                for (int b = 0; b < 3; b++)
                {
                    float h = R(0.35f, 0.7f);
                    var tilt = rot * Quaternion.Euler(R(-18f, 18f), R(0f, 360f), side * R(5f, 25f));
                    Part(root, PrimitiveType.Cube, "Grass", basePos + tilt * Vector3.up * (h * 0.5f) + right * R(-0.15f, 0.15f), tilt,
                        new Vector3(0.07f, h, 0.07f), Mat(b == 0 ? pal.grassB : pal.grassA));
                }
                if (i % 3 == 0)
                    Part(root, PrimitiveType.Sphere, "Flower", basePos + Vector3.up * R(0.35f, 0.55f) + fwd * R(-0.2f, 0.2f),
                        Quaternion.identity, Vector3.one * 0.13f, Mat(pal.flower));
            }
            // 가장자리 이끼 덩이
            for (int i = 0; i < 8; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float s = R(0.7f, 1.3f);
                Part(root, PrimitiveType.Sphere, "MossPatch", P(side * R(halfLedge - 1.2f, halfLedge), R(grassFrom, length - 0.5f), 0.04f),
                    Quaternion.Euler(0f, R(0f, 360f), 0f), new Vector3(s, 0.16f, s * 0.7f), Mat(pal.grassB));
            }

            // ── 끝자락 이끼 덩이 (완벽 거리 자리를 따라) ──
            var mossMat = Mat(pal.moss);
            for (int i = 0; i < 11; i++)
            {
                float x = Mathf.Lerp(-halfLedge + 0.4f, halfLedge - 0.4f, i / 10f) + R(-0.2f, 0.2f);
                float s = R(0.6f, 1f);
                Part(root, PrimitiveType.Sphere, "MossLip", P(x, length - R(0.1f, 0.35f), 0.06f), Quaternion.Euler(0f, R(0f, 360f), 0f),
                    new Vector3(s, 0.22f, s * 0.6f), mossMat);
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

        static void Recolor(Transform t, Material m, float width)
        {
            var r = t.GetComponent<Renderer>();
            if (r) r.sharedMaterial = m;
            var s = t.localScale;
            if (s.x < width) t.localScale = new Vector3(width, s.y, s.z);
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
