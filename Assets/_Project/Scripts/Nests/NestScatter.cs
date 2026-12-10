using System.Collections.Generic;
using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Nests
{
    public enum ScatterKind
    {
        Tree,
        Rock,
        Bush,
        /// <summary>땅에 깔리는 둥근 풀밭 얼룩 (색만 조금 다르다)</summary>
        Patch
    }

    public struct ScatterItem
    {
        public ScatterKind kind;
        public NestBiome biome;
        public Vector3 pos;
        /// <summary>나무: 수관 지름 / 바위·덤불: 크기 / 얼룩: 지름</summary>
        public float size;
        /// <summary>나무: 줄기 높이 / 바위: 높이 배율</summary>
        public float height;
        public float yaw;
        /// <summary>색 변형 (0 또는 1)</summary>
        public int variant;
        /// <summary>큰 수림(<see cref="NestGrove"/>)의 나무: 둥지 풍토와 상관없이 정한 생김새(biome)를 그대로 쓴다</summary>
        public bool grove;
    }

    /// <summary>
    /// 평지 풍경 규칙 (순수 계산 → 테스트 가능).
    /// 땅을 칸으로 나누고 칸마다 좌표로 정해지는 나무·바위·덤불·풀밭 얼룩을 놓는다.
    /// 숲 무늬(펄린 노이즈)를 따라 빽빽한 숲과 트인 풀밭이 자연스럽게 번갈아 나오고,
    /// 가까운 둥지의 환경에 따라 나무 생김새와 땅 색이 서서히 바뀐다.
    /// </summary>
    public static class NestScatterLogic
    {
        /// <summary>한 칸의 변 (m)</summary>
        public const float Cell = 64f;
        /// <summary>고향 맵(씬 빌더가 나무를 심은 구역)은 건드리지 않는다: 구역보다 이만큼 넓게</summary>
        public const float HomeMargin = 25f;
        /// <summary>절벽 벽 뒤쪽(이 z보다 뒤)은 비운다</summary>
        public const float CliffZ = 14f;

        struct Rng
        {
            uint _s;

            public Rng(int cx, int cz)
            {
                _s = (uint)(cx * 73856093) ^ (uint)(cz * 19349663) ^ 0x9E3779B9u;
                if (_s == 0) _s = 1;
                Next();
                Next();
            }

            public float Next()
            {
                _s ^= _s << 13;
                _s ^= _s >> 17;
                _s ^= _s << 5;
                return (_s & 0xFFFFFF) / (float)0x1000000;
            }

            public float Range(float a, float b) => a + Next() * (b - a);
        }

        /// <summary>숲 무늬 0~1: 높을수록 나무가 빽빽하다</summary>
        public static float ForestAt(Vector3 p)
        {
            float big = Mathf.PerlinNoise(p.x / 260f + 531.7f, p.z / 260f + 212.3f);
            float small = Mathf.PerlinNoise(p.x / 70f + 91.1f, p.z / 70f + 47.9f);
            return Mathf.Clamp01(big * 0.75f + small * 0.25f);
        }

        /// <summary>이 자리의 환경: 가장 가까운 둥지를 따르되, 경계가 반듯하지 않게 흔든다</summary>
        public static NestBiome BiomeAt(Vector3 p, IReadOnlyList<NestSite> all = null)
        {
            all ??= NestCatalog.All;
            var best = NestBiome.Meadow;
            float bestD = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                var s = all[i];
                float wobble = (Mathf.PerlinNoise(p.x / 150f + i * 17.3f, p.z / 150f + i * 5.1f) - 0.5f) * 320f;
                float d = s.FlatDistanceToArea(p) + wobble;
                if (d < bestD)
                {
                    bestD = d;
                    best = s.biome;
                }
            }
            return best;
        }

        /// <summary>가까운 먼 둥지의 환경이 얼마나 짙은지 0~1 (둥지 구역에 가까울수록 1). 땅 얼룩 색을 서서히 바꾼다</summary>
        public static float BiomeDepth(Vector3 p, IReadOnlyList<NestSite> all = null)
        {
            float best = 0f;
            foreach (var s in all ?? NestCatalog.All)
            {
                if (s.IsHome) continue;
                best = Mathf.Max(best, 1f - Mathf.InverseLerp(250f, 800f, s.FlatDistanceToArea(p)));
            }
            return best;
        }

        /// <summary>
        /// 풍경을 놓지 않는 자리: 고향 맵, 절벽 뒤, 바다, 먼 둥지 구역(거기는 NestWorld가 꾸민다), 둥지 바위산과 랜드마크 둘레
        /// </summary>
        public static bool Blocked(Vector3 p, float margin = 0f, IReadOnlyList<NestSite> all = null)
        {
            if (p.z < CliffZ + margin) return true;
            if (NestRivers.NearHomeWater(p, Mathf.Max(0f, margin) + 8f)) return true; // 고향 강·바다와 그 물가
            if (NestPeaks.Contains(p, Mathf.Max(0f, margin))) return true; // 산·산맥·절벽·바위 봉우리·언덕 위
            if (NestCave.Near(p, Mathf.Max(0f, margin) + 10f)) return true; // 동굴을 덮은 바위
            if (DragonRecipe.Tribes.TribeLands.Contains(p, DragonRecipe.Tribes.TribeLands.VillageRadius + Mathf.Max(0f, margin))) return true; // 종족 마을
            foreach (var s in all ?? NestCatalog.All)
            {
                float hx = s.areaSize.x * 0.5f, hz = s.areaSize.y * 0.5f;
                float pad = (s.IsHome ? HomeMargin : 45f) + margin; // 먼 둥지 구역은 가장자리 40 m 밖까지 나무가 있다
                if (Mathf.Abs(p.x - s.areaCenter.x) < hx + pad && Mathf.Abs(p.z - s.areaCenter.z) < hz + pad) return true;
                if (s.IsHome) continue;
                if (s.FlatDistance(p) < 55f + margin) return true; // 둥지 바위산
                var lm = NestLandmark.GroundSpot(s, 90f);
                float dx = p.x - lm.x, dz = p.z - lm.z;
                if (dx * dx + dz * dz < (85f + margin) * (85f + margin)) return true;
            }
            return false;
        }

        /// <summary>칸 하나의 풍경을 into에 더한다 (같은 칸은 언제나 같은 풍경)</summary>
        public static void Fill(int cx, int cz, List<ScatterItem> into, float density = 1f, IReadOnlyList<NestSite> all = null)
        {
            all ??= NestCatalog.All;
            var rng = new Rng(cx, cz);
            var origin = new Vector3(cx * Cell, 0f, cz * Cell);
            Vector3 Spot() => origin + new Vector3(rng.Next() * Cell, 0f, rng.Next() * Cell);

            // 풀밭 얼룩: 구역 가장자리까지 깔려서 둥지 땅 색과 이어진다
            for (int i = 0; i < 2; i++)
            {
                var p = Spot();
                float size = rng.Range(22f, 58f);
                int variant = rng.Next() < 0.5f ? 0 : 1;
                float roll = rng.Next();
                // 풀밭 얼룩은 넓적해서 물에 걸치면 물 위에 초록 막처럼 뜬다: 제 크기만큼 물에서 떨어뜨린다
                if (roll > 0.7f || Blocked(p, -20f, all) || NestRivers.NearHomeWater(p, size * 0.6f + NestRivers.BankWidth + 2f)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Patch, biome = BiomeAt(p, all), pos = p, size = size, variant = variant, yaw = rng.Next() * 360f });
            }

            // 나무: 숲 무늬가 짙은 곳에 몰려 선다
            for (int i = 0; i < 7; i++)
            {
                var p = Spot();
                float roll = rng.Next(), h = rng.Next(), c = rng.Next(), yaw = rng.Next() * 360f;
                int variant = rng.Next() < 0.35f ? 1 : 0;
                float chance = (0.04f + 0.9f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.68f, ForestAt(p)))) * density;
                if (roll > chance || Blocked(p, 4f, all)) continue;
                if (NestGrove.Weight(p) > 0.25f || NestGrove.InLane(p, 4f)) continue; // 큰 수림 안은 아래 격자가 심는다
                var biome = BiomeAt(p, all);
                var item = new ScatterItem { kind = ScatterKind.Tree, biome = biome, pos = p, yaw = yaw, variant = variant };
                switch (biome)
                {
                    case NestBiome.MistForest:
                        item.height = Mathf.Lerp(8f, 14f, h);
                        item.size = Mathf.Lerp(4f, 7f, c);
                        break;
                    case NestBiome.EmberPeak:
                        item.height = Mathf.Lerp(4f, 7f, h);
                        item.size = Mathf.Lerp(1.5f, 2.8f, c);
                        break;
                    default:
                        item.height = Mathf.Lerp(5f, 11f, h);
                        item.size = Mathf.Lerp(3.2f, 6f, c);
                        break;
                }
                into.Add(item);
            }

            // 바위: 불꽃 봉우리 쪽은 돌밭
            for (int i = 0; i < 4; i++)
            {
                var p = Spot();
                float roll = rng.Next(), s = rng.Next(), hh = rng.Next(), yaw = rng.Next() * 360f;
                var biome = BiomeAt(p, all);
                float chance = (biome == NestBiome.EmberPeak ? 0.55f : i < 2 ? 0.22f : 0f) * density;
                if (roll > chance || Blocked(p, 5f, all) || NestGrove.InLane(p, 6f)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Rock, biome = biome, pos = p, size = Mathf.Lerp(1.6f, 5.5f, s * s), height = Mathf.Lerp(0.6f, 1.6f, hh), yaw = yaw });
            }

            // 덤불: 숲 가장자리와 풀밭에 흩어진다
            for (int i = 0; i < 5; i++)
            {
                var p = Spot();
                float roll = rng.Next(), s = rng.Next(), yaw = rng.Next() * 360f;
                int variant = rng.Next() < 0.5f ? 0 : 1;
                float chance = (0.25f + 0.4f * ForestAt(p)) * density;
                if (roll > chance || Blocked(p, 2f, all)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Bush, biome = BiomeAt(p, all), pos = p, size = Mathf.Lerp(1.2f, 2.8f, s), yaw = yaw, variant = variant });
            }

            FillGrove(cx, cz, into, density, all);
        }

        /// <summary>
        /// 큰 수림의 나무: 칸 안에 촘촘한 격자(조금씩 흔든 자리)로 키 큰 나무를 심는다. 비행 길에는 줄기를 세우지 않고,
        /// 길가 나무는 더 높이 자라 양쪽에 숲 벽이 선다. 활엽수 사이사이 침엽수 무리가 섞인다.
        /// </summary>
        static void FillGrove(int cx, int cz, List<ScatterItem> into, float density, IReadOnlyList<NestSite> all)
        {
            var c = NestGrove.Center;
            float reach = NestGrove.Radius * 1.2f;
            float nx = Mathf.Clamp(c.x, cx * Cell, (cx + 1) * Cell) - c.x, nz = Mathf.Clamp(c.z, cz * Cell, (cz + 1) * Cell) - c.z;
            if (nx * nx + nz * nz > reach * reach) return;

            // 숲 바닥: 그늘진 짙은 얼룩을 더 깐다
            var floor = new Rng(cx - 2203, cz + 6007);
            for (int k = 0; k < 3; k++)
            {
                var p = new Vector3((cx + floor.Next()) * Cell, 0f, (cz + floor.Next()) * Cell);
                float size = floor.Range(26f, 48f), yaw = floor.Next() * 360f;
                if (NestGrove.Weight(p) < 0.5f || Blocked(p, -20f, all) || NestRivers.NearHomeWater(p, size * 0.6f + NestRivers.BankWidth + 2f)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Patch, grove = true, biome = NestBiome.MistForest, pos = p, size = size, variant = 0, yaw = yaw });
            }

            // 격자 점은 맵 전체에 한 벌: 밑자리가 이 칸 안에 있는 점만 이 칸이 심는다 (흔들려 칸 밖으로 나가도 겹치거나 빠지지 않게).
            // 줄마다 반 칸씩 엇갈린 벌집 격자라 위에서 봐도 나무가 줄지어 서 보이지 않는다
            float step = NestGrove.Spacing, row = step * 0.866f;
            float x0 = cx * Cell, x1 = x0 + Cell, z0 = cz * Cell, z1 = z0 + Cell;
            int j0 = Mathf.CeilToInt(z0 / row), j1 = Mathf.CeilToInt(z1 / row);
            for (int j = j0; j < j1; j++)
            {
                float shift = (j & 1) * 0.5f;
                int i0 = Mathf.CeilToInt(x0 / step - shift), i1 = Mathf.CeilToInt(x1 / step - shift);
                for (int i = i0; i < i1; i++)
                {
                    var rng = new Rng(i + 7919, j - 3571);
                    float jx = rng.Range(-0.36f, 0.36f), jz = rng.Range(-0.36f, 0.36f);
                    float roll = rng.Next(), h = rng.Next(), s = rng.Next(), yaw = rng.Next() * 360f;
                    var p = new Vector3((i + shift + jx) * step, 0f, (j + jz) * row);
                    float w = NestGrove.Weight(p);
                    if (w <= 0f || roll > (0.15f + 0.85f * w) * density) continue;
                    float lane = NestGrove.LaneDistance(p);
                    if (lane < NestGrove.LaneHalfWidth + 2f || Blocked(p, 4f, all)) continue;
                    // 침엽수 무리: 성긴 노이즈가 높은 곳
                    bool conifer = RockMesh.Noise(new Vector3(p.x * 0.012f, 7.7f, p.z * 0.012f)) > 0.18f;
                    float wall = 1f + 0.25f * (1f - Mathf.InverseLerp(NestGrove.LaneHalfWidth + 2f, NestGrove.LaneHalfWidth + 16f, lane));
                    var item = new ScatterItem
                    {
                        kind = ScatterKind.Tree, grove = true, pos = p, yaw = yaw, variant = yaw < 140f ? 1 : 0,
                        biome = conifer ? NestBiome.MistForest : NestBiome.Meadow
                    };
                    // 가장자리는 낮고 안쪽으로 갈수록 높다
                    float tall = Mathf.Lerp(0.7f, 1f, w) * wall;
                    if (conifer)
                    {
                        item.height = Mathf.Lerp(15f, 24f, h) * tall;
                        item.size = Mathf.Lerp(4.5f, 6.5f, s);
                    }
                    else
                    {
                        item.height = Mathf.Lerp(12f, 19f, h) * tall;
                        item.size = Mathf.Lerp(7f, 10f, s);
                    }
                    into.Add(item);
                }
            }
        }
    }

    /// <summary>
    /// [임시 풍경] 평지 전체에 나무·바위·덤불·풀밭 얼룩을 깐다. 맵이 넓어서(4km) 한꺼번에 세우지 않고,
    /// 드래곤 둘레 칸만 채우고 멀어진 칸의 오브젝트를 되돌려 쓴다 (안개 끝 600 m 너머는 어차피 안 보인다).
    /// 고향 맵과 먼 둥지 구역은 이미 꾸며져 있어서 건드리지 않는다. NestWorld가 비행 씬에서 붙인다.
    /// 나무와 바위는 부딪힌다 (고향 맵의 나무와 같다). 덤불과 얼룩은 콜라이더가 없다.
    /// </summary>
    public class NestScatter : MonoBehaviour
    {
        /// <summary>드래곤에서 이 거리 안의 칸을 채운다 (안개 끝과 비슷하게)</summary>
        public float radius = 620f;
        /// <summary>한 프레임에 새로 채우는 칸 수 (끊김 방지)</summary>
        public int cellsPerFrame = 6;
        /// <summary>나무·바위·덤불 수 배율</summary>
        public float density = 1f;

        public int ActiveCells => _cells.Count;
        public int ActiveItems { get; private set; }

        class Piece
        {
            public ScatterKind kind;
            public Transform root;
            public Renderer a, b; // 나무: 줄기 · 수관 / 나머지: a만
            public MeshFilter aMesh, bMesh;
            public CapsuleCollider capsule;
        }

        struct Palette
        {
            public Material trunk, crown, crown2, rock, bush, bush2, patch, patch2;
        }

        FlightSession _session;
        Material _base;
        Color _ground;
        readonly Dictionary<long, List<Piece>> _cells = new Dictionary<long, List<Piece>>();
        readonly Dictionary<ScatterKind, Stack<Piece>> _pool = new Dictionary<ScatterKind, Stack<Piece>>();
        readonly Dictionary<int, Palette> _palettes = new Dictionary<int, Palette>();
        readonly List<ScatterItem> _items = new List<ScatterItem>();
        readonly List<(int x, int z)> _pending = new List<(int, int)>();
        readonly List<long> _drop = new List<long>();
        int _lastX = int.MinValue, _lastZ = int.MinValue;
        Camera _cam;

        public void Setup(FlightSession session, Material baseMat)
        {
            _session = session;
            _base = baseMat;
            _ground = baseMat ? baseMat.color : new Color(0.45f, 0.7f, 0.4f);
            if (Application.isMobilePlatform)
            {
                radius = 480f;
                density = 0.8f;
            }
            Refresh(Focus(), fillAll: true);
        }

        Vector3 Focus()
        {
            if (_session && _session.dragon) return _session.dragon.transform.position;
            if (!_cam) _cam = Camera.main;
            return _cam ? _cam.transform.position : Vector3.zero;
        }

        void Update() => Refresh(Focus(), fillAll: false);

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        /// <summary>드래곤 둘레 칸을 맞춘다: 멀어진 칸은 거두고, 새로 들어온 칸은 가까운 것부터 채운다</summary>
        public void Refresh(Vector3 focus, bool fillAll)
        {
            float cell = NestScatterLogic.Cell;
            int cx = Mathf.FloorToInt(focus.x / cell), cz = Mathf.FloorToInt(focus.z / cell);
            if (cx != _lastX || cz != _lastZ)
            {
                _lastX = cx;
                _lastZ = cz;
                int r = Mathf.CeilToInt(radius / cell);
                float keep = (radius + cell * 1.5f) / cell;

                _drop.Clear();
                foreach (var kv in _cells)
                {
                    int x = (int)(kv.Key >> 32), z = (int)(kv.Key & 0xFFFFFFFF);
                    float dx = x - cx, dz = z - cz;
                    if (dx * dx + dz * dz > keep * keep) _drop.Add(kv.Key);
                }
                foreach (var k in _drop) Release(k);

                _pending.Clear();
                for (int x = cx - r; x <= cx + r; x++)
                for (int z = cz - r; z <= cz + r; z++)
                {
                    float dx = x - cx, dz = z - cz;
                    if (dx * dx + dz * dz > r * r || _cells.ContainsKey(Key(x, z))) continue;
                    _pending.Add((x, z));
                }
                // 먼 것부터 뒤에서 꺼내 쓰도록 가까운 칸을 끝에 둔다
                _pending.Sort((p, q) =>
                {
                    int dp = (p.x - cx) * (p.x - cx) + (p.z - cz) * (p.z - cz), dq = (q.x - cx) * (q.x - cx) + (q.z - cz) * (q.z - cz);
                    return dq.CompareTo(dp);
                });
            }

            int budget = fillAll ? int.MaxValue : cellsPerFrame;
            while (budget-- > 0 && _pending.Count > 0)
            {
                var c = _pending[_pending.Count - 1];
                _pending.RemoveAt(_pending.Count - 1);
                if (!_cells.ContainsKey(Key(c.x, c.z))) Build(c.x, c.z);
            }
        }

        void Release(long key)
        {
            foreach (var p in _cells[key])
            {
                p.root.gameObject.SetActive(false);
                if (!_pool.TryGetValue(p.kind, out var stack)) _pool[p.kind] = stack = new Stack<Piece>();
                stack.Push(p);
                ActiveItems--;
            }
            _cells.Remove(key);
        }

        void Build(int cx, int cz)
        {
            _items.Clear();
            NestScatterLogic.Fill(cx, cz, _items, density);
            var list = new List<Piece>(_items.Count);
            foreach (var item in _items) list.Add(Place(item));
            _cells[Key(cx, cz)] = list;
            ActiveItems += list.Count;
        }

        Piece Place(ScatterItem it)
        {
            var piece = Take(it.kind);
            // 땅 색 지도와 같은 풍토를 따른다: 둥지에서 멀어 들판으로 돌아간 곳은 나무·바위도 들판 것
            float strength = NestGround.Strength(it.pos);
            var biome = strength < 0.45f && !it.grove ? NestBiome.Meadow : it.biome;
            var pal = PaletteOf(biome, strength);
            var t = piece.root;
            switch (it.kind)
            {
                case ScatterKind.Tree:
                {
                    t.SetPositionAndRotation(it.pos, Quaternion.Euler(0f, it.yaw, 0f));
                    t.localScale = Vector3.one;
                    bool top = FloraMesh.CrownOnTop(biome);
                    var trunk = piece.a.transform;
                    trunk.localPosition = Vector3.zero;
                    float girth = FloraMesh.TrunkGirth(it.height, it.size);
                    trunk.localScale = new Vector3(girth, it.height * (top ? 1.12f : 1f), girth);
                    var crown = piece.b.transform;
                    piece.bMesh.sharedMesh = FloraMesh.Crown(biome, it.variant);
                    if (top)
                    {
                        float stretch = biome == NestBiome.MoonHighland ? 1.5f : biome == NestBiome.EmberPeak ? 1.3f : 1f;
                        crown.localPosition = Vector3.up * (it.height + it.size * 0.28f);
                        crown.localScale = new Vector3(it.size * 1.2f, it.size * 1.2f * stretch, it.size * 1.2f);
                    }
                    else
                    {
                        // 침엽수: 줄기 아래쪽부터 꼭대기 위까지 감싼다
                        crown.localPosition = Vector3.up * (it.height * 0.28f);
                        crown.localScale = new Vector3(it.size * 0.95f, it.height * 0.85f + it.size * 0.5f, it.size * 0.95f);
                    }
                    var cap = piece.capsule;
                    cap.center = Vector3.up * ((it.height + it.size * 0.6f) * 0.5f);
                    cap.height = it.height + it.size * 0.6f;
                    cap.radius = Mathf.Max(0.5f, it.size * (top ? 0.34f : 0.28f));
                    piece.a.sharedMaterial = pal.trunk;
                    piece.b.sharedMaterial = it.variant == 0 ? pal.crown : pal.crown2;
                    break;
                }
                case ScatterKind.Rock:
                {
                    var size = new Vector3(it.size, it.size * it.height, it.size * 0.85f) * 1.25f;
                    piece.aMesh.sharedMesh = FloraMesh.Rock(biome, Mathf.RoundToInt(it.yaw) & 3);
                    t.SetPositionAndRotation(it.pos + Vector3.up * (size.y * 0.3f), Quaternion.Euler(it.yaw % 17f - 8f, it.yaw, it.yaw % 13f - 6f));
                    t.localScale = size;
                    piece.a.sharedMaterial = pal.rock;
                    break;
                }
                case ScatterKind.Bush:
                    piece.aMesh.sharedMesh = FloraMesh.Bush(it.variant);
                    t.SetPositionAndRotation(it.pos + Vector3.up * (it.size * 0.25f), Quaternion.Euler(0f, it.yaw, 0f));
                    t.localScale = new Vector3(it.size * 1.3f, it.size * 0.8f, it.size);
                    piece.a.sharedMaterial = it.variant == 0 ? pal.bush : pal.bush2;
                    break;
                default: // 땅 얼룩: 겹쳐도 깜빡이지 않게 높이를 조금씩 달리한다
                    piece.aMesh.sharedMesh = FloraMesh.Patch(Mathf.RoundToInt(it.yaw) & 3);
                    t.SetPositionAndRotation(new Vector3(it.pos.x, 0.012f + (it.yaw / 360f) * 0.02f, it.pos.z), Quaternion.Euler(0f, it.yaw, 0f));
                    t.localScale = new Vector3(it.size * 1.25f, 1f, it.size * 0.95f);
                    piece.a.sharedMaterial = it.variant == 0 ? pal.patch : pal.patch2;
                    break;
            }
            t.gameObject.SetActive(true);
            return piece;
        }

        Piece Take(ScatterKind kind)
        {
            if (_pool.TryGetValue(kind, out var stack) && stack.Count > 0) return stack.Pop();
            var piece = new Piece { kind = kind };
            switch (kind)
            {
                case ScatterKind.Tree:
                    piece.root = new GameObject("ScatterTree").transform;
                    piece.root.SetParent(transform, false);
                    piece.a = Part(piece.root, "Trunk", shadow: true, out piece.aMesh);
                    piece.aMesh.sharedMesh = FloraMesh.Trunk;
                    piece.b = Part(piece.root, "Crown", shadow: true, out piece.bMesh);
                    piece.capsule = piece.root.gameObject.AddComponent<CapsuleCollider>();
                    break;
                case ScatterKind.Rock:
                    piece.a = Part(transform, "ScatterRock", shadow: true, out piece.aMesh);
                    piece.root = piece.a.transform;
                    piece.root.gameObject.AddComponent<SphereCollider>().radius = 0.44f;
                    break;
                case ScatterKind.Bush:
                    piece.a = Part(transform, "ScatterBush", shadow: false, out piece.aMesh);
                    piece.root = piece.a.transform;
                    break;
                default:
                    piece.a = Part(transform, "ScatterPatch", shadow: false, out piece.aMesh);
                    piece.root = piece.a.transform;
                    break;
            }
            return piece;
        }

        static Renderer Part(Transform parent, string name, bool shadow, out MeshFilter filter)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            filter = go.GetComponent<MeshFilter>();
            var r = go.GetComponent<Renderer>();
            if (!shadow) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        // ───────── 색 ─────────

        struct Look
        {
            public Color ground, trunk, crown, crown2, rock, bush;
        }

        static Look LookOf(NestBiome b) => b switch
        {
            NestBiome.MistForest => new Look
            {
                ground = new Color(0.2f, 0.36f, 0.2f), trunk = new Color(0.25f, 0.18f, 0.12f), crown = new Color(0.12f, 0.3f, 0.15f),
                crown2 = new Color(0.16f, 0.36f, 0.2f), rock = new Color(0.42f, 0.46f, 0.4f), bush = new Color(0.14f, 0.33f, 0.17f)
            },
            NestBiome.MirrorLake => new Look
            {
                ground = new Color(0.42f, 0.6f, 0.42f), trunk = new Color(0.9f, 0.9f, 0.86f), crown = new Color(0.55f, 0.78f, 0.4f),
                crown2 = new Color(0.66f, 0.82f, 0.45f), rock = new Color(0.7f, 0.72f, 0.74f), bush = new Color(0.45f, 0.7f, 0.42f)
            },
            NestBiome.EmberPeak => new Look
            {
                ground = new Color(0.24f, 0.17f, 0.15f), trunk = new Color(0.1f, 0.08f, 0.08f), crown = new Color(0.45f, 0.18f, 0.08f),
                crown2 = new Color(0.55f, 0.26f, 0.1f), rock = new Color(0.2f, 0.18f, 0.18f), bush = new Color(0.36f, 0.2f, 0.12f)
            },
            NestBiome.MoonHighland => new Look
            {
                ground = new Color(0.74f, 0.76f, 0.86f), trunk = new Color(0.85f, 0.86f, 0.92f), crown = new Color(0.62f, 0.72f, 0.95f),
                crown2 = new Color(0.72f, 0.7f, 0.95f), rock = new Color(0.6f, 0.55f, 0.9f), bush = new Color(0.66f, 0.74f, 0.92f)
            },
            _ => new Look
            {
                ground = new Color(0.36f, 0.6f, 0.32f), trunk = new Color(0.36f, 0.26f, 0.17f), crown = new Color(0.22f, 0.48f, 0.2f),
                crown2 = new Color(0.3f, 0.55f, 0.22f), rock = new Color(0.5f, 0.5f, 0.47f), bush = new Color(0.2f, 0.45f, 0.2f)
            }
        };

        /// <summary>환경별 머티리얼. 땅 얼룩은 둥지에 가까울수록(depth) 그 둥지의 땅 색을 닮는다 (네 단계)</summary>
        Palette PaletteOf(NestBiome biome, float depth)
        {
            int step = 0;
            int key = (int)biome * 4 + step;
            if (_palettes.TryGetValue(key, out var pal)) return pal;
            var look = LookOf(biome);
            // 땅 얼룩은 그 자리 땅 색(색 지도)보다 조금 짙거나 옅은 빛: 점처럼 튀지 않고 풀밭의 결처럼 보인다
            var baseGround = biome == NestBiome.Meadow ? _ground : NestGround.Of(biome, new Vector3(key * 37f, 0f, key * 53f), _ground);
            var dark = Color.Lerp(baseGround, Color.Lerp(look.ground, Color.black, 0.15f), biome == NestBiome.Meadow ? 0.12f : 0.45f);
            var light = Color.Lerp(baseGround, Color.Lerp(look.ground, Color.white, 0.2f), biome == NestBiome.Meadow ? 0.1f : 0.4f);
            if (biome == NestBiome.Meadow)
            {
                dark = Color.Lerp(_ground, new Color(0.26f, 0.5f, 0.24f), 0.3f);
                light = Color.Lerp(_ground, new Color(0.6f, 0.74f, 0.36f), 0.28f);
            }
            dark.a = light.a = 1f;
            pal = new Palette
            {
                trunk = Mat(look.trunk), crown = Mat(look.crown), crown2 = Mat(look.crown2), rock = Mat(look.rock),
                bush = Mat(look.bush), bush2 = Mat(Color.Lerp(look.bush, look.crown2, 0.6f)), patch = Mat(dark), patch2 = Mat(light)
            };
            _palettes[key] = pal;
            return pal;
        }

        readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>();

        Material Mat(Color c)
        {
            if (_mats.TryGetValue(c, out var m)) return m;
            m = _base ? new Material(_base) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.color = c;
            m.name = "Scatter_" + ColorUtility.ToHtmlStringRGB(c);
            _mats[c] = m;
            return m;
        }
    }
}
