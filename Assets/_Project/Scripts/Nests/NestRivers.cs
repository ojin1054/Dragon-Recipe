using System.Collections.Generic;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>강이 지나는 점. radius가 물길 폭보다 크면 깊은 웅덩이, 0이면 그냥 지나가는 굽이</summary>
    public struct RiverNode
    {
        public Vector3 pos;
        public float radius;

        public RiverNode(float x, float z, float radius = 0f)
        {
            pos = new Vector3(x, 0f, z);
            this.radius = radius;
        }
    }

    /// <summary>
    /// 강: 깊은 웅덩이 몇 군데를 좁은 물길로 이은 하나의 물.
    /// 1) 지나갈 점(웅덩이·굽이)을 부드러운 곡선으로 잇고, 곡선을 따라 원을 촘촘히 놓는다.
    ///    원의 크기는 웅덩이 가운데에서 가장 크고, 멀어질수록 물길 폭까지 서서히 줄어든다 → 웅덩이가 물길로 자연스럽게 좁아진다.
    /// 2) 그 원들을 합친 윤곽으로 수면·강가 모래띠·깊은 물 얼룩을 한 장씩 만든다 (<see cref="WaterField"/>).
    /// 3) 물 판정용으로 같은 원을 보이지 않는 오브젝트(Pond_River_*)로 남긴다 → 헤엄·물고기·물가 서식지·물속 풍경이 그대로 쓴다.
    ///    깊이는 원이 클수록 깊다 (웅덩이는 깊고 물길은 얕다).
    /// 길과 원을 정하는 부분은 순수 계산이라 테스트할 수 있다.
    /// </summary>
    public static class NestRivers
    {
        /// <summary>강 원판 이름 앞머리. "River"가 들어 있으면 강으로 다룬다</summary>
        public const string Prefix = "Pond_River";
        /// <summary>물길(웅덩이 사이의 좁은 강) 반지름 (m)</summary>
        public const float Channel = 11f;
        /// <summary>물길이 좌우로 굽이치는 폭 (m)</summary>
        public const float Sway = 12f;
        /// <summary>강가 모래띠 폭 (m)</summary>
        public const float BankWidth = 4.5f;
        /// <summary>웅덩이가 물길 폭으로 줄어드는 데 걸리는 거리 = 웅덩이 반지름 × 이 값</summary>
        public const float PoolReach = 1.7f;

        /// <summary>이 이름이 강 원판인지</summary>
        public static bool IsRiver(string name) => name != null && name.StartsWith(Prefix);

        static Vector3 CatmullRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3);
        }

        /// <summary>웅덩이 가운데에서 dist만큼 떨어진 곳의 반지름 (가운데 = radius, 멀어지면 0으로)</summary>
        public static float PoolRadiusAt(float radius, float dist)
        {
            if (radius <= 0f) return 0f;
            float u = Mathf.Clamp01(dist / (radius * PoolReach));
            return radius * (1f - u * u * (3f - 2f * u));
        }

        /// <summary>
        /// 강줄기: 점들을 부드럽게 잇는 곡선 위의 원들 (가운데, 반지름).
        /// 지나갈 점은 정확히 지나고, 점 사이 물길은 좌우로 조금 굽이친다.
        /// </summary>
        public static List<RiverNode> Course(IReadOnlyList<RiverNode> nodes, int seed, float channel = Channel, float sway = Sway)
        {
            var course = new List<RiverNode>();
            if (nodes == null || nodes.Count < 2) return course;
            var rng = new System.Random(seed);
            // 폭이 천천히 바뀌는 물길: 구간마다 목표 폭을 하나씩 뽑아 잇는다
            float width = channel;
            for (int i = 0; i + 1 < nodes.Count; i++)
            {
                Vector3 p0 = nodes[Mathf.Max(0, i - 1)].pos, p1 = nodes[i].pos, p2 = nodes[i + 1].pos, p3 = nodes[Mathf.Min(nodes.Count - 1, i + 2)].pos;
                float len = Vector3.Distance(p1, p2);
                if (len < 0.5f) continue;
                float waves = Mathf.Max(1f, Mathf.Round(len / 70f));
                float sign = rng.Next(2) == 0 ? -1f : 1f;
                float amp = sway * (0.6f + (float)rng.NextDouble() * 0.6f) * Mathf.Clamp01(len / 60f);
                float nextWidth = channel * (0.85f + (float)rng.NextDouble() * 0.4f);

                float dist = 0f; // 이 구간을 따라온 거리
                var last = p1;
                float t = 0f;
                while (true)
                {
                    var c = CatmullRom(p0, p1, p2, p3, t);
                    var ahead = CatmullRom(p0, p1, p2, p3, Mathf.Min(1f, t + 0.01f)) - CatmullRom(p0, p1, p2, p3, Mathf.Max(0f, t - 0.01f));
                    ahead.y = 0f;
                    var side = ahead.sqrMagnitude > 1e-8f ? new Vector3(-ahead.z, 0f, ahead.x).normalized : Vector3.right;
                    // 굽이: 구간 양 끝(웅덩이·굽이 점)에서는 0
                    c += side * (Mathf.Sin(t * Mathf.PI * waves) * amp * Mathf.Sin(t * Mathf.PI) * sign);
                    c.y = 0f;
                    dist += Vector3.Distance(last, c);
                    last = c;

                    float r = Mathf.Lerp(width, nextWidth, t);
                    r = Mathf.Max(r, PoolRadiusAt(nodes[i].radius, dist));
                    r = Mathf.Max(r, PoolRadiusAt(nodes[i + 1].radius, Mathf.Max(0f, len - dist)));
                    if (t > 0f || i == 0) course.Add(new RiverNode { pos = c, radius = r });
                    if (t >= 1f) break;
                    // 원끼리 넉넉히 겹치게: 반지름의 절반씩 나아간다
                    t = Mathf.Min(1f, t + Mathf.Clamp(r * 0.5f, 2.5f, 5f) / len);
                }
                width = nextWidth;
            }
            return course;
        }

        /// <summary>강줄기의 원들을 물 판정용 연못 원판으로 (클수록 깊다)</summary>
        public static List<PondArea> Discs(IReadOnlyList<RiverNode> course)
        {
            var discs = new List<PondArea>(course.Count);
            foreach (var n in course)
                discs.Add(new PondArea
                {
                    center = n.pos, radiusX = n.radius, radiusZ = n.radius, stream = true,
                    depth = WaterRules.RiverDepth(n.radius), wobble = PondArea.RiverWobble, blend = PondArea.RiverBlend
                });
            return discs;
        }

        /// <summary>깊은 물 얼룩: 물가에서 이만큼 들어간 안쪽을 한 겹 더 덮는다 (m). 좁은 물길에는 생기지 않는다</summary>
        public const float DeepInset = 14f;

        /// <summary>고향 강이 지나는 점: 절벽 아래 → 큰 웅덩이 → 작은 웅덩이 → 큰 웅덩이 → 동쪽 바다 하구</summary>
        public static readonly RiverNode[] HomeNodes =
        {
            new RiverNode(-70f, 35f),
            new RiverNode(-60f, 84f),
            new RiverNode(-40f, 140f, 31f),   // 큰 웅덩이 (예전 연못 자리)
            new RiverNode(8f, 192f),
            new RiverNode(30f, 218f, 19f),    // 작은 웅덩이
            new RiverNode(60f, 260f, 33f),    // 큰 웅덩이 (예전 연못 자리)
            new RiverNode(100f, 318f),
            new RiverNode(150f, 362f),
            new RiverNode(205f, 372f),
            new RiverNode(262f, 350f)         // 바다 물가 안쪽: 강 하구
        };
        public const int HomeSeed = 1207;

        static List<PondArea> _homeWater;
        static Material _jadeWater;

        /// <summary>고향 일대의 물 전부: 고향 강 + 바다. 한 덩어리로 그려서 하구가 둥글게 이어진다. 풍경 배치도 이것으로 물을 피한다</summary>
        public static IReadOnlyList<PondArea> HomeWater
        {
            get
            {
                if (_homeWater != null) return _homeWater;
                _homeWater = Discs(Course(HomeNodes, HomeSeed));
                _homeWater.AddRange(NestSea.Discs);
                return _homeWater;
            }
        }

        /// <summary>이 자리가 고향 일대의 물(물가에서 margin m 밖까지)인지</summary>
        public static bool NearHomeWater(Vector3 p, float margin = 0f) => WaterField.Signed(HomeWater, p.x, p.z) < margin;

        /// <summary>
        /// 강을 세운다. skip이 true를 돌려주는 원(바위산 발치 등)은 뺀다. 놓은 원판을 돌려준다.
        /// </summary>
        public static List<PondArea> Build(Transform parent, string id, IReadOnlyList<RiverNode> nodes, Material water, Material bank,
            float y, int seed, System.Func<Vector3, float, bool> skip = null)
        {
            var course = Course(nodes, seed);
            if (skip != null) course.RemoveAll(n => skip(n.pos, n.radius));
            var discs = Discs(course);
            BuildWater(parent, id, discs, water, bank, y);
            return discs;
        }

        /// <summary>
        /// 원판들로 물을 세운다 (강·바다 공통, 한 덩어리로).
        /// - 물 판정: 보이지 않는 원판 Pond_River_* (스케일 = 지름, y 스케일 = 깊이. 바다 원판은 이름에 _sea_).
        /// - 보이는 것: 강가 모래띠 → 수면 → 깊은 곳을 한 겹 더 덮어 짙게 보이는 물. 모두 같은 부드러운 윤곽에서 딴다.
        /// </summary>
        public static void BuildWater(Transform parent, string id, IReadOnlyList<PondArea> discs, Material water, Material bank, float y)
        {
            if (discs == null || discs.Count == 0) return;
            for (int i = 0; i < discs.Count; i++)
            {
                var d = discs[i];
                bool sea = d.wobble >= PondArea.SeaWobble;
                var go = new GameObject($"{Prefix}_{id}{(sea ? "_sea_" : "_")}{i}");
                go.transform.SetParent(parent, true);
                go.transform.position = new Vector3(d.center.x, y, d.center.z);
                go.transform.localScale = new Vector3(d.radiusX * 2f, WaterRules.DepthOf(d), d.radiusZ * 2f);
            }
            const float Cell = 2f;
            if (bank) Show(parent, $"RiverBank_{id}", WaterField.Build($"RiverBank_{id}", discs, Cell, y - 0.012f, grow: BankWidth), bank);
            if (!_jadeWater)
            {
                var shader = Resources.Load<Shader>("Shaders/JadeWater");
                if (shader && shader.isSupported) _jadeWater = new Material(shader) { name = "Jade Water" };
            }
            Show(parent, $"RiverSurface_{id}", WaterField.Build($"RiverSurface_{id}", discs, Cell, y, depthUV: _jadeWater != null),
                _jadeWater ? _jadeWater : water);
        }

        static void Show(Transform parent, string name, Mesh mesh, Material mat)
        {
            if (mesh.vertexCount == 0) return;
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, true);
            go.transform.position = Vector3.zero;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.GetComponent<MeshRenderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    /// <summary>
    /// 바다: 고향 동쪽의 넓고 깊은 물. 큰 원 여럿을 겹쳐 만과 곶이 있는 해안선을 만든다. 고향 강이 여기로 흘러든다.
    /// 자리와 크기는 순수 데이터라 풍경 배치(NestScatter)와 테스트가 같이 쓴다.
    /// </summary>
    public static class NestSea
    {
        /// <summary>바다 한가운데 깊이 (m). 연못·강보다 깊다</summary>
        public const float Depth = 26f;

        /// <summary>바다를 이루는 큰 원들 (x, z, 반지름)</summary>
        public static readonly Vector3[] Bays =
        {
            new Vector3(420f, 330f, 170f),
            new Vector3(540f, 170f, 150f),
            new Vector3(610f, 480f, 210f),
            new Vector3(730f, 300f, 220f),
            new Vector3(820f, 540f, 230f),
            new Vector3(900f, 240f, 200f),
            new Vector3(1020f, 420f, 240f)
        };

        static List<PondArea> _discs;

        /// <summary>바다의 물 판정용 원판</summary>
        public static IReadOnlyList<PondArea> Discs
        {
            get
            {
                if (_discs != null) return _discs;
                _discs = new List<PondArea>();
                foreach (var b in Bays)
                    _discs.Add(new PondArea
                    {
                        center = new Vector3(b.x, 0f, b.y), radiusX = b.z, radiusZ = b.z, stream = true, depth = Depth, wobble = PondArea.SeaWobble, blend = PondArea.SeaBlend
                    });
                return _discs;
            }
        }

        /// <summary>이 자리가 바다(물가에서 margin m 밖까지)인지</summary>
        public static bool Contains(Vector3 p, float margin = 0f) => WaterField.Signed(Discs, p.x, p.z) < margin;
    }
}
