using System.Collections.Generic;
using DragonRecipe.Tribes;
using UnityEngine;

namespace DragonRecipe.Nests
{
    public enum PeakKind
    {
        /// <summary>큰 산: 눈 덮인 봉우리. 드래곤이 높이 날아도 넘기 버거운 높이</summary>
        Mountain,
        /// <summary>바위 봉우리: 좁고 가파른 바위산</summary>
        Butte,
        /// <summary>언덕: 완만한 풀 둔덕</summary>
        Hill,
        /// <summary>산맥: 봉우리가 여럿 이어진 긴 산줄기</summary>
        Range,
        /// <summary>절벽: 한쪽이 깎아지른 암벽인 긴 바위 턱</summary>
        Cliff
    }

    /// <summary>맵에 솟은 지형 하나. 산맥·절벽은 yaw 방향으로 length만큼 길쭉하다 (length = 0이면 둥글다)</summary>
    public struct Peak
    {
        public PeakKind kind;
        public Vector3 pos;
        /// <summary>둥근 지형의 반지름, 길쭉한 지형의 반폭</summary>
        public float radius;
        public float height;
        /// <summary>길쭉한 지형의 전체 길이 (m)</summary>
        public float length;
        /// <summary>길쭉한 지형이 뻗는 방향 (deg, 0 = +z)</summary>
        public float yaw;
        public int seed;

        public bool Long => length > radius * 2f;

        /// <summary>뻗는 방향 (수평 단위 벡터)</summary>
        public Vector3 Along
        {
            get
            {
                float r = yaw * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
            }
        }

        /// <summary>이 지형의 자락 끝에서 p까지의 수평 거리 (m). 자락 안쪽이면 음수</summary>
        public float Distance(Vector3 p)
        {
            float dx = p.x - pos.x, dz = p.z - pos.z;
            if (Long)
            {
                // 길쭉한 지형: 가운데 선분까지의 거리
                var a = Along;
                float half = length * 0.5f - radius;
                float t = Mathf.Clamp(dx * a.x + dz * a.z, -half, half);
                dx -= a.x * t;
                dz -= a.z * t;
            }
            return Mathf.Sqrt(dx * dx + dz * dz) - radius;
        }
    }

    /// <summary>
    /// 맵 전체의 산·산맥·바위 봉우리·절벽·언덕. 자리는 순수 계산으로 정한다 (언제나 같은 자리):
    /// 고향 구역, 둥지 구역과 바람길 돔, 동굴, 종족 마을, 강·바다, 둥지 사이 길목은 비워 두고 그 밖의 들판에 흩는다.
    /// 평지 풍경(NestScatter)과 길목 동물(NestRoutes)은 <see cref="Contains"/>로 이 지형을 피한다.
    /// </summary>
    public static class NestPeaks
    {
        public const int Mountains = 26, Ranges = 8, Buttes = 30, Cliffs = 30, Hills = 90;
        /// <summary>둥지 사이 길목 한가운데에서 산을 이만큼은 띄운다 (m, 산자락 끝부터)</summary>
        public const float RouteClear = 110f;

        static List<Peak> _all;
        public static IReadOnlyList<Peak> All => _all ??= Place();

        /// <summary>이 자리가 산·언덕(자락 끝에서 margin m 밖까지) 위인지</summary>
        public static bool Contains(Vector3 p, float margin = 0f)
        {
            foreach (var k in All)
                if (k.Distance(p) < margin) return true;
            return false;
        }

        static float SegmentDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            float abx = b.x - a.x, abz = b.z - a.z;
            float len2 = abx * abx + abz * abz;
            float t = len2 > 0.001f ? Mathf.Clamp01(((p.x - a.x) * abx + (p.z - a.z) * abz) / len2) : 0f;
            float dx = p.x - (a.x + abx * t), dz = p.z - (a.z + abz * t);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>이 자리(반지름 radius인 원)가 비워 둘 곳에 걸치지 않는지</summary>
        public static bool Clear(Vector3 p, float radius, bool big)
        {
            // 고향: 둥지 절벽 둘레와 먹이 구역
            var home = NestCatalog.Home;
            float pad = radius + (big ? 130f : 30f);
            if (Mathf.Abs(p.x - home.areaCenter.x) < home.areaSize.x * 0.5f + pad && Mathf.Abs(p.z - home.areaCenter.z) < home.areaSize.y * 0.5f + pad) return false;
            if (Mathf.Abs(p.x) < 420f + radius && p.z < 70f + radius && p.z > -200f - radius) return false;
            // 둥지 구역: 바람길 돔 안(돔이 없으면 구역 둘레)과 둥지 바위산 둘레, 동굴
            foreach (var s in NestCatalog.All)
            {
                if (s.IsHome) continue;
                float keep = (s.HasStorm ? NestBarrier.Radius(s) : 330f) + radius + (big ? 60f : 10f);
                if (s.FlatDistanceToArea(p) < keep) return false;
                if (s.FlatDistance(p) < 210f + radius) return false;
            }
            if (NestCave.Near(p, radius + 40f)) return false;
            // 종족 땅, 강·바다
            if (TribeLands.Contains(p, TribeLands.Radius + radius + 30f)) return false;
            if (NestRivers.NearHomeWater(p, radius + 25f)) return false;
            // 둥지 사이 길목: 큰 산은 길을 막지 않게 넉넉히, 언덕은 조금만 띄운다
            var main = NestCatalog.Main;
            for (int i = 0; i + 1 < main.Count; i++)
                if (SegmentDistance(main[i].areaCenter, main[i + 1].areaCenter, p) < radius + (big ? RouteClear : 25f)) return false;
            return true;
        }

        /// <summary>이 지형을 놓아도 되는지: 비워 둘 곳과 이미 놓은 지형을 피한다 (길쭉한 지형은 길이를 따라 여러 점을 본다)</summary>
        public static bool Free(Peak k, IReadOnlyList<Peak> placed)
        {
            bool big = k.kind != PeakKind.Hill;
            int samples = k.Long ? Mathf.Max(3, Mathf.CeilToInt(k.length / Mathf.Max(40f, k.radius))) : 1;
            float half = k.Long ? k.length * 0.5f - k.radius : 0f;
            var along = k.Along;
            for (int i = 0; i < samples; i++)
            {
                float t = samples == 1 ? 0f : Mathf.Lerp(-half, half, i / (samples - 1f));
                var p = k.pos + along * t;
                if (!Clear(p, k.radius, big)) return false;
                if (placed == null) continue;
                foreach (var o in placed)
                {
                    // 산자락끼리는 조금 겹쳐도 산맥처럼 보인다. 언덕은 큰 산에 묻히지 않게 띄운다
                    float overlap = big && o.kind != PeakKind.Hill ? Mathf.Min(k.radius, o.radius) * 0.45f : 0f;
                    if (o.Distance(p) < k.radius - overlap) return false;
                }
            }
            return true;
        }

        static List<Peak> Place()
        {
            var list = new List<Peak>();
            var rng = new System.Random(4711);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Add(PeakKind kind, int count, float rMin, float rMax, float hMin, float hMax, float lenMin, float lenMax, int tries)
            {
                int made = 0;
                for (int t = 0; t < tries && made < count; t++)
                {
                    float radius = R(rMin, rMax);
                    var k = new Peak
                    {
                        kind = kind, radius = radius,
                        pos = new Vector3(R(-3000f, 2400f), 0f, R(-1200f, 7800f)),
                        length = lenMax > 0f ? R(lenMin, lenMax) : 0f, yaw = R(0f, 360f),
                        // 넓을수록 높다 (그래도 조금씩 제각각)
                        height = Mathf.Lerp(hMin, hMax, Mathf.InverseLerp(rMin, rMax, radius)) * R(0.85f, 1.15f),
                        seed = 1000 + list.Count * 37
                    };
                    if (!Free(k, list)) continue;
                    list.Add(k);
                    made++;
                }
            }
            // 큰 것부터 놓는다: 산맥 → 산 → 절벽 → 바위 봉우리 → 언덕
            Add(PeakKind.Range, Ranges, 170f, 250f, 420f, 720f, 1000f, 2000f, 6000);
            Add(PeakKind.Mountain, Mountains, 200f, 430f, 340f, 780f, 0f, 0f, 6000);
            Add(PeakKind.Cliff, Cliffs, 32f, 60f, 34f, 95f, 220f, 620f, 6000);
            Add(PeakKind.Butte, Buttes, 34f, 70f, 60f, 150f, 0f, 0f, 5000);
            Add(PeakKind.Hill, Hills, 36f, 95f, 10f, 30f, 0f, 0f, 8000);
            return list;
        }

        // ───────── 세우기 ─────────

        struct Palette
        {
            public Color grass, rock, cliff, snow;
        }

        static Palette PaletteOf(NestBiome b)
        {
            switch (b)
            {
                case NestBiome.MistForest:
                    return new Palette { grass = new Color(0.2f, 0.38f, 0.22f), rock = new Color(0.4f, 0.44f, 0.39f), cliff = new Color(0.27f, 0.3f, 0.27f), snow = new Color(0.86f, 0.92f, 0.9f) };
                case NestBiome.MirrorLake:
                    return new Palette { grass = new Color(0.44f, 0.64f, 0.42f), rock = new Color(0.66f, 0.68f, 0.7f), cliff = new Color(0.5f, 0.53f, 0.57f), snow = new Color(0.97f, 0.98f, 1f) };
                case NestBiome.EmberPeak:
                    return new Palette { grass = new Color(0.27f, 0.2f, 0.17f), rock = new Color(0.23f, 0.2f, 0.2f), cliff = new Color(0.14f, 0.12f, 0.12f), snow = new Color(0.86f, 0.36f, 0.12f) };
                case NestBiome.MoonHighland:
                    return new Palette { grass = new Color(0.7f, 0.73f, 0.85f), rock = new Color(0.55f, 0.55f, 0.7f), cliff = new Color(0.4f, 0.4f, 0.56f), snow = new Color(0.95f, 0.96f, 1f) };
                default:
                    return new Palette { grass = new Color(0.4f, 0.62f, 0.33f), rock = new Color(0.55f, 0.54f, 0.5f), cliff = new Color(0.38f, 0.37f, 0.36f), snow = new Color(0.96f, 0.97f, 1f) };
            }
        }

        /// <summary>
        /// 산·산맥·절벽·바위 봉우리·언덕을 세운다. tint = 색으로 재질을 받아 오는 함수 (같은 색은 재질을 나눠 쓴다).
        /// 드래곤이 부딪히도록 메시 콜라이더를 단다. 색은 그 자리의 풍토(가까운 둥지)에 맞춘다.
        /// </summary>
        public static Transform Build(Transform parent, System.Func<Color, Material> tint)
        {
            var root = new GameObject("Peaks").transform;
            root.SetParent(parent, false);
            foreach (var k in All)
            {
                var pal = PaletteOf(NestScatterLogic.BiomeAt(k.pos));
                Mesh mesh;
                Material[] mats;
                var rot = Quaternion.identity;
                switch (k.kind)
                {
                    case PeakKind.Mountain:
                        mesh = RockMesh.Mountain(k.radius, k.height, k.seed, segments: 36, rings: 16);
                        mats = new[] { tint(pal.grass), tint(pal.rock), tint(pal.cliff), tint(pal.snow) };
                        break;
                    case PeakKind.Range:
                        mesh = RockMesh.Range(k.length, k.radius * 2f, k.height, k.seed);
                        mats = new[] { tint(pal.grass), tint(pal.rock), tint(pal.cliff), tint(pal.snow) };
                        rot = Quaternion.Euler(0f, k.yaw, 0f); // 메시는 +z로 뻗는다
                        break;
                    case PeakKind.Cliff:
                        mesh = RockMesh.Escarpment(k.length, k.height, k.radius * 2f, k.seed);
                        mats = new[] { tint(pal.grass), tint(pal.rock), tint(pal.cliff), tint(Color.Lerp(pal.rock, pal.grass, 0.35f)) };
                        rot = Quaternion.Euler(0f, k.yaw - 90f, 0f); // 메시는 x로 뻗는다
                        break;
                    case PeakKind.Butte:
                        // 좁고 가파른 바위산: 눈 없이, 자락도 바위
                        mesh = RockMesh.Mountain(k.radius, k.height, k.seed, snowFrom: 2f, segments: 20, rings: 9);
                        mats = new[] { tint(Color.Lerp(pal.grass, pal.rock, 0.5f)), tint(pal.rock), tint(pal.cliff), tint(pal.snow) };
                        break;
                    default:
                        mesh = RockMesh.Hill(k.radius, k.height, k.seed);
                        mats = new[] { tint(pal.grass), tint(Color.Lerp(pal.grass, pal.rock, 0.55f)) };
                        break;
                }
                var go = new GameObject("Peak_" + k.kind, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(new Vector3(k.pos.x, 0f, k.pos.z), rot);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials = mats;
                go.GetComponent<MeshCollider>().sharedMesh = mesh;
            }
            return root;
        }
    }
}
