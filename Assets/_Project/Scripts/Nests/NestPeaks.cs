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
        Cliff,
        /// <summary>화구호 산: 끝이 뭉툭하게 잘리고 꼭대기 화구에 호수가 고인 넓은 산 (백두산 천지 같은)</summary>
        Caldera,
        /// <summary>연봉: 산 여럿이 고개로 이어져 산맥을 이루는 산줄기 (뾰족한 봉우리와 화구호 봉우리가 섞인다)</summary>
        Chain,
        /// <summary>바위 아치: 둥근 구멍이 뚫린 바위 고리. 드래곤이 아슬아슬하게 빠져나갈 수 있다 (height = 구멍 반지름)</summary>
        Arch,
        /// <summary>돌 고리 길: 동그란 돌 고리 여럿이 굽은 길을 따라 줄지어 선다. 고리를 차례로 빠져나가며 날 수 있다 (height = 구멍 반지름, radius = 길이 휘는 폭)</summary>
        RingTrail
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
        public const int Mountains = 18, Calderas = 8, Chains = 6, Ranges = 4, Buttes = 30, Cliffs = 30, Hills = 90, Arches = 18, RingTrails = 7;
        /// <summary>둥지 사이 길목 한가운데에서 산을 이만큼은 띄운다 (m, 산자락 끝부터)</summary>
        public const float RouteClear = 110f;

        /// <summary>바위 아치의 구멍 아래 끝이 땅에서 뜬 높이 (m)</summary>
        public const float ArchClearance = 2.5f;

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
            if (TribeRoutes.NearRoad(p, radius + 25f)) return false; // 종족 길 (R-403)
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
            bool big = k.kind != PeakKind.Hill && k.kind != PeakKind.Arch && k.kind != PeakKind.RingTrail;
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
                    if (kind == PeakKind.RingTrail && !TrailClear(k, list)) continue;
                    list.Add(k);
                    made++;
                }
            }
            // 큰 것부터 놓는다: 연봉 → 산맥 → 화구호 산 → 산 → 절벽 → 바위 봉우리 → 언덕
            Add(PeakKind.Chain, Chains, 360f, 480f, 430f, 700f, 1800f, 3000f, 12000);
            Add(PeakKind.Range, Ranges, 170f, 250f, 420f, 720f, 1000f, 2000f, 6000);
            Add(PeakKind.Caldera, Calderas, 280f, 440f, 300f, 520f, 0f, 0f, 6000);
            Add(PeakKind.Mountain, Mountains, 300f, 540f, 340f, 780f, 0f, 0f, 9000);
            Add(PeakKind.Cliff, Cliffs, 32f, 60f, 34f, 95f, 220f, 620f, 6000);
            Add(PeakKind.Butte, Buttes, 55f, 100f, 60f, 150f, 0f, 0f, 6000);
            // 바위 아치: 구멍 반지름 7~10 m (radius = 발치까지의 자리). 길목 가까이에도 선다
            Add(PeakKind.Arch, Arches, 15f, 21f, 7f, 10f, 0f, 0f, 6000);
            // 산자락 둔덕: 큰 산·화구호 산의 발치에 언덕을 둘러, 평지에 산만 덜렁 솟아 보이지 않게 한다
            int bigCount = list.Count;
            for (int i = 0; i < bigCount; i++)
            {
                var m = list[i];
                if (m.kind != PeakKind.Mountain && m.kind != PeakKind.Caldera) continue;
                int n = 3 + rng.Next(3);
                float a0 = R(0f, 360f);
                for (int j = 0; j < n; j++)
                {
                    float a = (a0 + j * 360f / n + R(-25f, 25f)) * Mathf.Deg2Rad;
                    float radius = R(80f, 150f);
                    var pos = m.pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (m.radius * R(0.78f, 0.98f));
                    if (!Clear(pos, radius, false)) continue;
                    list.Add(new Peak { kind = PeakKind.Hill, pos = pos, radius = radius, height = R(24f, 62f), seed = 1000 + list.Count * 37 });
                }
            }
            Add(PeakKind.Hill, Hills, 36f, 95f, 10f, 30f, 0f, 0f, 8000);
            // 돌 고리 길: 맨 나중에 놓아 앞의 지형 자리는 그대로 둔다. 구멍 반지름 8~10.5 m, 길이 470~780 m (고리 사이가 넉넉하게)
            Add(PeakKind.RingTrail, RingTrails, 70f, 95f, 8f, 10.5f, 470f, 780f, 20000);
            return list;
        }

        /// <summary>
        /// 지형 메시가 실제로 퍼지는 범위: 기준 반지름(radius)의 몇 배까지 땅을 덮는지.
        /// 산은 능선 쪽 자락이 들쭉날쭉 뻗고, 산맥은 능선이 좌우로 휘며, 절벽은 뒤쪽 비탈이 기준선 뒤로 길게 내려간다.
        /// </summary>
        public static float Reach(PeakKind kind)
        {
            switch (kind)
            {
                case PeakKind.Mountain: case PeakKind.Butte: return 1.35f;
                case PeakKind.Caldera: return 1.28f;
                case PeakKind.Chain: return 1.1f;
                case PeakKind.Range: return 2f;
                case PeakKind.Cliff: return 2.85f;
                case PeakKind.Hill: return 1.25f;
                default: return 1.1f;
            }
        }

        /// <summary>고리 둘레로 비워 두는 거리 (m, 고리 바깥 테두리부터): 다가가며 고리가 산자락에 가리지 않게</summary>
        public const float TrailRingClear = 14f;

        /// <summary>
        /// 고리 길의 고리 하나하나가 다른 지형(실제로 퍼지는 자락까지)과 비워 둘 곳에서 떨어져 있는지.
        /// 길 전체를 굵은 막대로 보는 <see cref="Free"/>만으로는 큰 산의 들쭉날쭉한 자락이나 절벽 뒤 비탈이 고리를 덮을 수 있다.
        /// </summary>
        public static bool TrailClear(Peak k, IReadOnlyList<Peak> placed)
        {
            foreach (var r in RingsOf(k))
            {
                var p = TrailToWorld(k, r.at);
                float outer = r.hole * 1.72f;
                if (!Clear(p, outer + TrailRingClear, false)) return false;
                foreach (var o in placed)
                {
                    if (o.kind == PeakKind.RingTrail && o.pos == k.pos) continue;
                    if (o.Distance(p) < o.radius * (Reach(o.kind) - 1f) + outer + TrailRingClear) return false;
                }
            }
            return true;
        }

        /// <summary>고리 길 기준 좌표(+z로 뻗는다)를 월드 좌표로 (길의 yaw만큼 돌리고 자리로 옮긴다)</summary>
        public static Vector3 TrailToWorld(Peak k, Vector3 local)
        {
            float a = k.yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector3(k.pos.x + local.x * c + local.z * s, k.pos.y + local.y, k.pos.z - local.x * s + local.z * c);
        }

        /// <summary>돌 고리 하나: 고리 길 기준 좌표(+z로 뻗는다)의 땅 위 자리, 길을 따라 돌린 각도(deg), 구멍 반지름</summary>
        public struct TrailRing
        {
            public Vector3 at;
            /// <summary>고리가 바위 기둥에 얹혀 땅에서 올라간 높이 (m). 길을 따라 물결치듯 오르내린다. 0이면 받침돌에 바로 선다</summary>
            public float lift;
            public float yaw;
            public float hole;
            /// <summary>옆으로 살짝 기운 각도 (deg): 손으로 세운 듯 고리마다 조금씩 다르다</summary>
            public float roll;
            public int seed;

            /// <summary>고리 가운데의 높이 (땅에서, m): 받침 높이 + 구멍 반지름 + 구멍 아래 띄운 높이</summary>
            public float CenterHeight => lift + hole + ArchClearance;
        }

        /// <summary>이보다 높이 올라간 고리는 바위 기둥 위에 얹는다 (낮으면 받침돌로 충분하다)</summary>
        public const float PillarFrom = 4f;
        /// <summary>고리 높낮이 물결의 폭 (m, 가장 낮은 고리와 가장 높은 고리의 차이 범위)</summary>
        public const float LiftMin = 16f, LiftMax = 32f;
        /// <summary>이웃한 고리 사이 간격 범위 (m): 한 고리를 빠져나와 자세를 고쳐 잡을 만큼 떨어져 있다</summary>
        public const float SpacingMin = 72f, SpacingMax = 92f;

        /// <summary>고리 가운데의 월드 자리 (BuildTrail과 RingTrailEvent가 같은 값을 쓴다)</summary>
        public static Vector3 RingCenter(Peak k, TrailRing r) => TrailToWorld(k, r.at) + Vector3.up * r.CenterHeight;

        /// <summary>
        /// 돌 고리 길의 고리들 (언제나 같은 모양). 길은 완만한 활이나 S자로 굽고, 고리는 그 길을 따라 고르게 늘어서며
        /// 저마다 길이 뻗는 방향을 본다: 한 고리를 빠져나가면 다음 고리가 조금 꺾인 쪽에 보인다.
        /// </summary>
        public static List<TrailRing> RingsOf(Peak k)
        {
            var list = new List<TrailRing>();
            var rng = new System.Random(k.seed * 17 + 3);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // 휘는 폭: 고리가 길 폭(radius) 밖으로 나가지 않게
            // 짧은 길은 덜 휜다: 고리 사이에서 너무 급하게 꺾이지 않게
            float amp = Mathf.Min(Mathf.Max(20f, k.radius - k.height * 1.9f), k.length * 0.12f);
            float waves = R(0.45f, 0.95f); // 0.5쯤 = 한쪽으로 휜 활, 0.9쯤 = S자
            float phase = R(0f, Mathf.PI * 2f);
            float spacing = R(SpacingMin, SpacingMax);
            float span = k.length * 0.5f - k.height * 1.5f;
            int count = Mathf.Max(6, Mathf.RoundToInt(span * 2f / spacing) + 1);
            // 높낮이: 길을 따라 천천히 오르내리는 물결 (반 번~한 번 남짓), 고리마다 조금씩 어긋난다
            float liftAmp = R(LiftMin, LiftMax);
            float liftWaves = R(0.6f, 1.25f);
            float liftPhase = R(0f, Mathf.PI * 2f);
            // 양 끝으로 갈수록 휘는 폭을 줄여(fade) 길이 가운데 선 가까이에서 시작하고 끝난다
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : (float)i / (count - 1); // 0 ~ 1
                float z = Mathf.Lerp(-span, span, t);
                float fade = Mathf.Sin(Mathf.Lerp(0.18f, 0.82f, t) * Mathf.PI);
                float a = phase + t * Mathf.PI * 2f * waves;
                float x = amp * Mathf.Sin(a) * fade;
                // 길이 뻗는 방향 (dx/dz)
                float dfade = Mathf.Cos(Mathf.Lerp(0.18f, 0.82f, t) * Mathf.PI) * Mathf.PI * 0.64f;
                float dxdt = amp * (Mathf.Cos(a) * Mathf.PI * 2f * waves * fade + Mathf.Sin(a) * dfade);
                float dzdt = span * 2f;
                float lift = liftAmp * (0.5f - 0.5f * Mathf.Cos(liftPhase + t * Mathf.PI * 2f * liftWaves)) + R(-2f, 2f);
                list.Add(new TrailRing
                {
                    at = new Vector3(x, 0f, z),
                    lift = Mathf.Max(0f, lift),
                    yaw = Mathf.Atan2(dxdt, dzdt) * Mathf.Rad2Deg,
                    hole = k.height * R(0.92f, 1.08f),
                    roll = (Hash01(k.seed + i * 11) - 0.5f) * 8f,
                    seed = k.seed + i * 11
                });
            }
            return list;
        }

        /// <summary>
        /// 연봉을 이루는 봉우리들 (산줄기 기준 좌표: +z로 뻗는다). 언제나 같은 모양.
        /// 봉우리는 줄기를 따라 자락이 겹치게 늘어서고 좌우로 조금씩 어긋난다. 넷 중 하나쯤은 화구호가 있는 뭉툭한 봉우리다.
        /// </summary>
        public static List<RockMesh.ChainPeak> ChainPeaksOf(Peak k)
        {
            var list = new List<RockMesh.ChainPeak>();
            var rng = new System.Random(k.seed * 31 + 7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float half = k.length * 0.5f;
            float z = -half;
            bool lake = false;
            while (true)
            {
                float radius = k.radius * R(0.6f, 0.8f);
                if (list.Count == 0) z += radius;
                if (z + radius > half) break;
                // 가운데로 갈수록 높다
                float mid = 1f - Mathf.Abs(z) / Mathf.Max(1f, half);
                bool caldera = radius > k.radius * 0.68f && rng.NextDouble() < (lake ? 0.15 : 0.4);
                lake |= caldera;
                list.Add(new RockMesh.ChainPeak
                {
                    at = new Vector2(R(-0.2f, 0.2f) * k.radius, z), radius = radius,
                    height = k.height * (0.55f + 0.45f * mid) * R(0.82f, 1f) * (caldera ? 0.8f : 1f),
                    caldera = caldera, seed = k.seed + list.Count * 13
                });
                // 다음 봉우리: 자락이 넉넉히 겹치는 거리
                z += radius * R(1.05f, 1.35f);
            }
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
        /// <summary>산비탈 색 지도 재질: 가파르면 암벽, 완만하면 바위, 낮고 평평하면 풀, 높고 완만하면 눈으로 서서히 바뀐다</summary>
        public static Material RampMaterial(System.Func<Color, Material> tint, string name, Color grass, Color rock, Color cliff, Color snow, float snowFrom, float grassTo)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(RockMesh.RampPixels(grass, rock, cliff, snow, snowFrom, grassTo, size));
            tex.Apply(false, true);
            return new Material(tint(Color.white)) { name = name, mainTexture = tex };
        }

        public static Transform Build(Transform parent, System.Func<Color, Material> tint, Material water = null)
        {
            foreach (var _ in BuildSteps(parent, tint, water)) { }
            return parent.Find("Peaks");
        }

        /// <summary>지형을 하나씩 세우며 진행(0~1)을 돌려준다: 부르는 쪽이 여러 프레임에 나눠 돌릴 수 있다</summary>
        public static IEnumerable<float> BuildSteps(Transform parent, System.Func<Color, Material> tint, Material water = null)
        {
            if (!water) water = tint(new Color(0.25f, 0.5f, 0.75f));
            // 매끈한 산(화구호 산·연봉)은 색 지도 하나로 칠한다: 풍토와 눈·풀 높이가 같으면 재질을 나눠 쓴다
            var ramps = new Dictionary<(NestBiome, float, float), Material>();
            Material Ramp(NestBiome biome, Palette pal, float snowFrom, float grassTo)
            {
                if (ramps.TryGetValue((biome, snowFrom, grassTo), out var m)) return m;
                m = RampMaterial(tint, "PeakRamp_" + biome, pal.grass, pal.rock, pal.cliff, pal.snow, snowFrom, grassTo);
                ramps[(biome, snowFrom, grassTo)] = m;
                return m;
            }
            // 화구호: 화구 그릇에 고인 물. 물가보다 넉넉한 원반을 깔아 가장자리는 바위 속에 묻힌다 (물가 선이 화구 모양을 따른다)
            void Lake(Transform under, Vector3 local, float radius, float height)
            {
                var go = new GameObject("CraterLake", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(under, false);
                go.transform.localPosition = local + Vector3.up * (height * RockMesh.CraterLake);
                go.GetComponent<MeshFilter>().sharedMesh = RockMesh.Disc(RockMesh.CraterLakeRadius(radius) * 1.25f);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = water;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var root = new GameObject("Peaks").transform;
            root.SetParent(parent, false);
            int built = 0;
            foreach (var k in All)
            {
                var biome = NestScatterLogic.BiomeAt(k.pos);
                var pal = PaletteOf(biome);
                Mesh mesh;
                Material[] mats;
                var rot = Quaternion.identity;
                List<RockMesh.ChainPeak> chain = null;
                switch (k.kind)
                {
                    case PeakKind.Caldera:
                        mesh = RockMesh.Caldera(k.radius, k.height, k.seed);
                        mats = new[] { Ramp(biome, pal, 0.72f, 0.2f) };
                        break;
                    case PeakKind.Chain:
                        chain = ChainPeaksOf(k);
                        mesh = RockMesh.Chain(chain, k.seed);
                        mats = new[] { Ramp(biome, pal, 0.62f, 0.13f) };
                        rot = Quaternion.Euler(0f, k.yaw, 0f); // 메시는 +z로 뻗는다
                        break;
                    case PeakKind.Mountain:
                        mesh = RockMesh.Mountain(k.radius, k.height, k.seed, snowFrom: .62f, segments: 40, rings: 18);
                        mats = new[] { tint(pal.grass), tint(Color.Lerp(pal.rock, new Color(.46f, .53f, .59f), .38f)),
                            tint(pal.cliff), tint(pal.snow) };
                        break;
                    case PeakKind.Range:
                        mesh = RockMesh.Range(k.length, k.radius * 2f, k.height, k.seed, along: 72, across: 22, smooth: true);
                        mats = new[] { Ramp(biome, pal, 0.62f, 0.14f) };
                        rot = Quaternion.Euler(0f, k.yaw, 0f); // 메시는 +z로 뻗는다
                        break;
                    case PeakKind.Cliff:
                        mesh = RockMesh.Escarpment(k.length, k.height, k.radius * 2f, k.seed);
                        var slate = LandscapeArt.Slate(tint(pal.rock));
                        mats = new[] { tint(pal.grass), slate, slate, tint(Color.Lerp(pal.rock, pal.grass, 0.35f)) };
                        rot = Quaternion.Euler(0f, k.yaw - 90f, 0f); // 메시는 x로 뻗는다
                        break;
                    case PeakKind.Butte:
                        // 좁고 가파른 바위산: 눈 없이, 자락도 바위
                        mesh = RockMesh.Mountain(k.radius, k.height, k.seed, snowFrom: 2f, segments: 28, rings: 12, smooth: true);
                        pal.grass = Color.Lerp(pal.grass, pal.rock, 0.5f);
                        mats = new[] { Ramp(biome, pal, 2f, 0.18f) };
                        break;
                    case PeakKind.Arch:
                        mesh = RockMesh.Arch(k.height, k.height * 0.5f, k.height * 1.15f, k.seed);
                        mats = new[] { tint(pal.rock), tint(Color.Lerp(pal.rock, pal.grass, 0.6f)) };
                        rot = Quaternion.Euler(0f, k.yaw, 0f);
                        break;
                    case PeakKind.RingTrail:
                        BuildTrail(root, k, new[] { tint(Color.Lerp(pal.rock, Color.white, 0.12f)), tint(Color.Lerp(pal.rock, pal.grass, 0.55f)) },
                            new[] { tint(pal.cliff), tint(Color.Lerp(pal.rock, pal.grass, 0.4f)) });
                        yield return ++built / (float)All.Count;
                        continue;
                    default:
                        mesh = RockMesh.Hill(k.radius, k.height, k.seed, 28, 10, smooth: true);
                        mats = new[] { Ramp(biome, pal, 2f, 2f) };
                        break;
                }
                var go = new GameObject(k.kind + "Peak", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                go.transform.SetParent(root, false);
                // 아치는 구멍 아래가 땅에서 조금 떠 있게 세운다 (발치는 땅에 묻힌다)
                float lift = k.kind == PeakKind.Arch ? k.height + ArchClearance : 0f;
                go.transform.SetPositionAndRotation(new Vector3(k.pos.x, lift, k.pos.z), rot);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials = mats;
                go.GetComponent<MeshCollider>().sharedMesh = mesh;
                if (k.kind == PeakKind.Hill)
                {
                    // Place the flowers on actual surface vertices so every seeded hill fits.
                    var points = mesh.vertices;
                    for (int j = 0; j < 3; j++)
                    {
                        int index = 1 + (k.seed + j * 73) % (points.Length - 1);
                        var scale = Mathf.Clamp(k.radius * .053f, 1.2f, 4.2f);
                        LandscapeArt.Place("MeadowBloom", go.transform, points[index], Quaternion.Euler(0, index, 0), Vector3.one * scale);
                    }
                }
                if (k.kind == PeakKind.Caldera) Lake(go.transform, Vector3.zero, k.radius, k.height);
                if (chain != null)
                    foreach (var c in chain)
                        if (c.caldera) Lake(go.transform, new Vector3(c.at.x, 0f, c.at.y), c.radius, c.height);
                yield return ++built / (float)All.Count;
            }
        }

        /// <summary>돌 고리 길 하나를 세운다: 동그란 돌 고리마다 땅에 묻힌 받침돌을 두고, 고리 아래 끝은 땅에서 조금 띄운다</summary>
        static void BuildTrail(Transform root, Peak k, Material[] ringMats, Material[] footMats)
        {
            var trail = new GameObject("RingTrailPeak").transform;
            trail.SetParent(root, false);
            trail.SetPositionAndRotation(new Vector3(k.pos.x, 0f, k.pos.z), Quaternion.Euler(0f, k.yaw, 0f));
            var foot = RockMesh.Blob(k.seed + 5, 0.22f, 14, 9);
            foreach (var r in RingsOf(k))
            {
                // 고리: 어디나 같은 굵기의 둥근 돌 고리 (구멍이 동그랗게 남는다). 조금씩 기울어 손으로 세운 듯하다
                var ring = new GameObject("TrailRing", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                ring.transform.SetParent(trail, false);
                float thick = r.hole * 0.36f;
                ring.transform.localPosition = r.at + Vector3.up * r.CenterHeight;
                ring.transform.localRotation = Quaternion.Euler(0f, r.yaw, r.roll);
                var mesh = RockMesh.Arch(r.hole, thick, r.hole * 0.7f, r.seed, even: true, around: 44, tube: 12);
                ring.GetComponent<MeshFilter>().sharedMesh = mesh;
                ring.GetComponent<MeshRenderer>().sharedMaterials = ringMats;
                ring.GetComponent<MeshCollider>().sharedMesh = mesh;
                bool raised = r.lift > PillarFrom;
                if (raised)
                {
                    // 바위 기둥: 밑동이 넓게 퍼져 땅에 묻히고, 위는 고리 아래 테를 받쳐 안는다
                    var pillar = new GameObject("TrailRingPillar", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                    pillar.transform.SetParent(trail, false);
                    pillar.transform.localPosition = r.at;
                    pillar.transform.localRotation = Quaternion.Euler(0f, r.yaw + (Hash01(r.seed + 3) - 0.5f) * 40f, 0f);
                    var column = RockMesh.Pillar(r.lift + ArchClearance - thick * 0.75f, thick * 1.05f, r.seed + 7);
                    pillar.GetComponent<MeshFilter>().sharedMesh = column;
                    pillar.GetComponent<MeshRenderer>().sharedMaterials = footMats;
                    pillar.GetComponent<MeshCollider>().sharedMesh = column;
                }
                // 받침돌: 고리(또는 기둥) 발치를 땅에 묻는 납작한 바위 (땅 위에 덜렁 얹혀 보이지 않게)
                var rock = new GameObject("TrailRingFoot", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                rock.transform.SetParent(trail, false);
                rock.transform.localPosition = r.at + Vector3.up * (-r.hole * 0.04f);
                rock.transform.localRotation = Quaternion.Euler(0f, r.yaw + 90f + (Hash01(r.seed + 1) - 0.5f) * 20f, 0f);
                rock.transform.localScale = raised ? new Vector3(r.hole * 1.25f, r.hole * 0.3f, r.hole * 1.25f)
                                                   : new Vector3(r.hole * 0.95f, r.hole * 0.42f, r.hole * 1.5f);
                rock.GetComponent<MeshFilter>().sharedMesh = foot;
                rock.GetComponent<MeshRenderer>().sharedMaterials = footMats;
                rock.GetComponent<MeshCollider>().sharedMesh = foot;
            }
        }

        static float Hash01(int s)
        {
            unchecked
            {
                uint h = (uint)s * 2654435761u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }
    }
}
