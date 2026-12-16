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
        Patch,
        /// <summary>쓰러진 통나무 (height = 길이, size = 굵기)</summary>
        Log,
        /// <summary>높이 솟은 바위 뿔이나 수정 기둥 (height = 높이, size = 밑동 너비). 불꽃 봉우리·달빛 고원 경관에 선다</summary>
        Pillar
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
        /// <summary>하늘을 덮는 거대 나무: 잎 덩어리가 우산처럼 넓고 납작하다 (<see cref="NestScatterLogic.ShapeOf"/>)</summary>
        public bool canopy;
        /// <summary>잎 덩어리가 줄기 꼭대기에서 앞(+z, yaw 쪽)으로 뻗어 나간 거리 (m). 길가 거대 나무가 길 위로 잎을 드리운다</summary>
        public float lean;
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

        /// <summary>
        /// 풍경 하나의 환경: 경계에서 멀면 <see cref="BiomeAt"/>과 같고, 경계 둘레에서는 땅 색이 섞이는 비율대로 이웃 환경도 고른다.
        /// 나무·바위·덤불이 경계에서 한 줄로 딱 바뀌지 않고 서로 스며든다 (자리가 같으면 언제나 같은 답)
        /// </summary>
        public static NestBiome BlendedBiomeAt(Vector3 p, IReadOnlyList<NestSite> all = null) =>
            NestGround.PickBiome(p, NestGround.Hash01(p, 17), all);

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
            if (DragonRecipe.Tribes.TribeRoutes.Occupied(p, Mathf.Max(0f, margin))) return true; // 종족 마을·부락·길 (R-403)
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
                into.Add(new ScatterItem { kind = ScatterKind.Patch, biome = BlendedBiomeAt(p, all), pos = p, size = size, variant = variant, yaw = rng.Next() * 360f });
            }

            // 나무: 숲 무늬가 짙은 곳에 몰려 선다
            for (int i = 0; i < 10; i++)
            {
                var p = Spot();
                float roll = rng.Next(), h = rng.Next(), c = rng.Next(), yaw = rng.Next() * 360f;
                int variant = rng.Next() < 0.35f ? 1 : 0;
                float chance = (0.04f + 0.9f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.68f, ForestAt(p)))) * density;
                if (roll > chance || Blocked(p, 4f, all)) continue;
                if (NestGrove.Weight(p) > 0.25f || NestGrove.InLane(p, 4f) || NestWilds.WeightAt(p) > 0.25f) continue; // 큰 수림·지역 경관 안은 아래 격자가 심는다
                var biome = BlendedBiomeAt(p, all);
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
                ApplyTier(ref item, all); // 작은·중간·큰 나무 (R-411)
                into.Add(item);
            }

            // 바위: 불꽃 봉우리 쪽은 돌밭
            for (int i = 0; i < 4; i++)
            {
                var p = Spot();
                float roll = rng.Next(), s = rng.Next(), hh = rng.Next(), yaw = rng.Next() * 360f;
                var biome = BlendedBiomeAt(p, all);
                float chance = (biome == NestBiome.EmberPeak ? 0.55f : i < 2 ? 0.22f : 0f) * density;
                if (roll > chance || Blocked(p, 5f, all) || NestGrove.InLane(p, 6f)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Rock, biome = biome, pos = p, size = Mathf.Lerp(1.6f, 5.5f, s * s), height = Mathf.Lerp(0.6f, 1.6f, hh), yaw = yaw });
            }

            // 덤불: 숲 가장자리와 풀밭에 흩어진다
            for (int i = 0; i < 7; i++)
            {
                var p = Spot();
                float roll = rng.Next(), s = rng.Next(), yaw = rng.Next() * 360f;
                int variant = rng.Next() < 0.5f ? 0 : 1;
                float chance = (0.25f + 0.4f * ForestAt(p)) * density;
                if (roll > chance || Blocked(p, 2f, all)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Bush, biome = BlendedBiomeAt(p, all), pos = p, size = Mathf.Lerp(1.2f, 2.8f, s), yaw = yaw, variant = variant });
            }

            FillGrove(cx, cz, into, density, all);
            foreach (var wild in NestWilds.All) FillWild(wild, cx, cz, into, density, all);
        }

        /// <summary>지역 경관 하나를 채우는 재료 (풍토마다 다르다)</summary>
        struct WildRecipe
        {
            public NestBiome tree;
            public float spacing, chance, minH, maxH, minS, maxS;
            /// <summary>솟는 큰 나무 확률과 키</summary>
            public float emergent, emergentMinH, emergentMaxH;
            /// <summary>0보다 크면: 노이즈가 이 값을 넘는 곳은 큰 나무가 빠진 빈터 (그 사이로 날 수 있다)</summary>
            public float glade;
            /// <summary>나무가 노이즈를 따라 무리 지어 선다</summary>
            public bool clump;
            public float fringeSpacing, fringeChance;
            public float pillarSpacing, pillarChance, pillarMinH, pillarMaxH, pillarMinS, pillarMaxS;
            public int rocks;
            public float rockChance, rockMinS, rockMaxS, rockMinH, rockMaxH;
            public int bushes;
            public float bushChance, bushMinS, bushMaxS;
            public int logs, patchVariant;
        }

        static WildRecipe RecipeOf(NestBiome biome) => biome switch
        {
            // 안개 침엽수림: 키 큰 침엽수가 8.5 m 간격으로 빼곡하고, 빈터가 군데군데 뚫려 있다
            NestBiome.MistForest => new WildRecipe
            {
                tree = NestBiome.MistForest, spacing = 8.5f, chance = 0.92f, minH = 18f, maxH = 32f, minS = 4.5f, maxS = 7f,
                emergent = 0.05f, emergentMinH = 40f, emergentMaxH = 48f, glade = 0.3f,
                fringeSpacing = 12f, fringeChance = 0.5f,
                rocks = 4, rockChance = 0.5f, rockMinS = 2f, rockMaxS = 6f, rockMinH = 0.6f, rockMaxH = 1.4f,
                bushes = 26, bushChance = 0.8f, bushMinS = 2f, bushMaxS = 3.6f, logs = 2
            },
            // 흰 자작나무 숲: 가늘고 흰 나무가 무리 지어 서고, 사이에 매끈한 바위와 밝은 덤불이 깔린다
            NestBiome.MirrorLake => new WildRecipe
            {
                tree = NestBiome.MirrorLake, spacing = 8f, chance = 0.95f, minH = 11f, maxH = 20f, minS = 3f, maxS = 4.5f,
                emergent = 0.04f, emergentMinH = 22f, emergentMaxH = 26f, clump = true,
                fringeSpacing = 12f, fringeChance = 0.45f,
                rocks = 10, rockChance = 0.45f, rockMinS = 1.5f, rockMaxS = 6f, rockMinH = 0.4f, rockMaxH = 0.9f,
                bushes = 22, bushChance = 0.7f, bushMinS = 1.4f, bushMaxS = 3f, logs = 1, patchVariant = 1
            },
            // 타 버린 고목 숲: 잎이 거의 없는 검은 고목, 현무암 바위밭, 끝이 달아오른 바위 뿔
            NestBiome.EmberPeak => new WildRecipe
            {
                tree = NestBiome.EmberPeak, spacing = 11f, chance = 0.7f, minH = 9f, maxH = 18f, minS = 1f, maxS = 1.8f,
                emergent = 0.06f, emergentMinH = 22f, emergentMaxH = 28f, clump = true,
                fringeSpacing = 14f, fringeChance = 0.4f,
                pillarSpacing = 26f, pillarChance = 0.45f, pillarMinH = 14f, pillarMaxH = 34f, pillarMinS = 5f, pillarMaxS = 10f,
                rocks = 9, rockChance = 0.65f, rockMinS = 3f, rockMaxS = 9f, rockMinH = 0.8f, rockMaxH = 2f,
                bushes = 8, bushChance = 0.4f, bushMinS = 1f, bushMaxS = 2f, logs = 3
            },
            // 수정 숲: 빛나는 큰 수정 기둥이 무리 지어 솟고, 사이에 창백한 나무와 수정 무더기
            NestBiome.MoonHighland => new WildRecipe
            {
                tree = NestBiome.MoonHighland, spacing = 12f, chance = 0.55f, minH = 10f, maxH = 19f, minS = 3.5f, maxS = 5.5f,
                clump = true, fringeSpacing = 14f, fringeChance = 0.4f,
                pillarSpacing = 18f, pillarChance = 0.6f, pillarMinH = 10f, pillarMaxH = 28f, pillarMinS = 3f, pillarMaxS = 7f,
                rocks = 7, rockChance = 0.5f, rockMinS = 2f, rockMaxS = 5f, rockMinH = 0.8f, rockMaxH = 1.6f,
                bushes = 16, bushChance = 0.6f, bushMinS = 1.4f, bushMaxS = 2.6f, patchVariant = 1
            },
            // 이끼 바위 숲: 큰 바위 사이에 침엽수
            _ => new WildRecipe
            {
                tree = NestBiome.RockCave, spacing = 10f, chance = 0.6f, minH = 10f, maxH = 20f, minS = 3.5f, maxS = 5.5f,
                fringeSpacing = 13f, fringeChance = 0.45f,
                rocks = 10, rockChance = 0.7f, rockMinS = 4f, rockMaxS = 10f, rockMinH = 0.8f, rockMaxH = 1.6f,
                bushes = 20, bushChance = 0.7f, bushMinS = 2f, bushMaxS = 3.4f, logs = 2
            }
        };

        /// <summary>
        /// 지역 경관(<see cref="NestWilds"/>) 하나를 칸 하나만큼 채운다: 풍토다운 나무(빽빽한 격자), 바위 뿔·수정 기둥, 바위, 덤불, 통나무, 땅 얼룩,
        /// 그리고 들판 쪽으로 옅어지는 둘레 띠 나무
        /// </summary>
        static void FillWild(NestWilds.Wild wild, int cx, int cz, List<ScatterItem> into, float density, IReadOnlyList<NestSite> all)
        {
            var c = wild.center;
            float reach = wild.FringeReach;
            float nx = Mathf.Clamp(c.x, cx * Cell, (cx + 1) * Cell) - c.x, nz = Mathf.Clamp(c.z, cz * Cell, (cz + 1) * Cell) - c.z;
            if (nx * nx + nz * nz > reach * reach) return;
            var r = RecipeOf(wild.biome);
            int salt = (int)wild.biome * 7717;
            var nodes = new List<(Vector3 p, int i, int j)>();

            // 풍토다운 나무: 경관 안은 빽빽한 격자
            HexNodes(cx, cz, r.spacing, nodes);
            foreach (var n in nodes)
            {
                var rng = new Rng(n.i + 3301 + salt, n.j - 911);
                var p = n.p + new Vector3(rng.Range(-0.32f, 0.32f), 0f, rng.Range(-0.32f, 0.32f)) * r.spacing;
                float roll = rng.Next(), h = rng.Next(), s = rng.Next(), yaw = rng.Next() * 360f, big = rng.Next();
                float w = NestWilds.Weight(wild, p);
                if (w <= 0f) continue;
                float chance = (0.15f + 0.85f * w) * r.chance;
                if (r.clump) chance *= Mathf.Lerp(0.25f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.2f, 0.25f, RockMesh.Noise(new Vector3(p.x * 0.02f, 2.9f + salt * 0.001f, p.z * 0.02f)))));
                if (roll > chance * density) continue;
                if (r.glade > 0f && RockMesh.Noise(new Vector3(p.x * 0.016f, 6.2f, p.z * 0.016f)) > r.glade) continue;
                if (Blocked(p, 4f, all)) continue;
                float tall = Mathf.Lerp(0.7f, 1f, w);
                bool emergent = big < r.emergent && w > 0.5f;
                var tree = new ScatterItem
                {
                    kind = ScatterKind.Tree, grove = true, biome = r.tree, pos = p, yaw = yaw, variant = yaw < 160f ? 1 : 0,
                    height = (emergent ? Mathf.Lerp(r.emergentMinH, r.emergentMaxH, h) : Mathf.Lerp(r.minH, r.maxH, h)) * tall,
                    size = Mathf.Lerp(r.minS, r.maxS, s) * (emergent ? 1.3f : 1f)
                };
                if (!emergent) ApplyTier(ref tree, all); // 작은·중간·큰 나무 (R-411). 솟은 거목은 이미 크다
                into.Add(tree);
            }

            // 둘레 띠: 작은 무리로 들판 쪽에 번진다
            nodes.Clear();
            HexNodes(cx, cz, r.fringeSpacing, nodes);
            foreach (var n in nodes)
            {
                var rng = new Rng(n.i - 5501 + salt, n.j + 1777);
                var p = n.p + new Vector3(rng.Range(-0.36f, 0.36f), 0f, rng.Range(-0.36f, 0.36f)) * r.fringeSpacing;
                float roll = rng.Next(), h = rng.Next(), s = rng.Next(), yaw = rng.Next() * 360f;
                float f = NestWilds.Fringe(wild, p);
                if (roll > f * r.fringeChance * density || Blocked(p, 4f, all)) continue;
                float big = Mathf.Lerp(0.6f, 1f, f);
                var tree = new ScatterItem
                {
                    kind = ScatterKind.Tree, grove = true, biome = r.tree, pos = p, yaw = yaw, variant = yaw < 180f ? 1 : 0,
                    height = Mathf.Lerp(r.minH, r.maxH, h) * big, size = Mathf.Lerp(r.minS, r.maxS, s) * Mathf.Lerp(0.8f, 1f, f)
                };
                ApplyTier(ref tree, all);
                into.Add(tree);
            }

            // 바위 뿔·수정 기둥
            if (r.pillarSpacing > 0f)
            {
                nodes.Clear();
                HexNodes(cx, cz, r.pillarSpacing, nodes);
                foreach (var n in nodes)
                {
                    var rng = new Rng(n.i + 9091 + salt, n.j + 2203);
                    var p = n.p + new Vector3(rng.Range(-0.35f, 0.35f), 0f, rng.Range(-0.35f, 0.35f)) * r.pillarSpacing;
                    float roll = rng.Next(), h = rng.Next(), s = rng.Next(), yaw = rng.Next() * 360f;
                    float w = NestWilds.Weight(wild, p), f = NestWilds.Fringe(wild, p);
                    float clump = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.25f, 0.3f, RockMesh.Noise(new Vector3(p.x * 0.014f, 8.4f, p.z * 0.014f))));
                    if (roll > (w * 0.9f + f * 0.3f) * clump * r.pillarChance * density) continue;
                    float width = Mathf.Lerp(r.pillarMinS, r.pillarMaxS, s);
                    if (Blocked(p, width + 4f, all)) continue;
                    into.Add(new ScatterItem
                    {
                        kind = ScatterKind.Pillar, grove = true, biome = wild.biome, pos = p, yaw = yaw,
                        height = Mathf.Lerp(r.pillarMinH, r.pillarMaxH, h * h) * Mathf.Lerp(0.6f, 1f, w), size = width
                    });
                }
            }

            // 땅: 얼룩, 바위, 덤불, 통나무
            var floor = new Rng(cx + 4409 + salt, cz - 7103);
            for (int k = 0; k < 3; k++)
            {
                var p = new Vector3((cx + floor.Next()) * Cell, 0f, (cz + floor.Next()) * Cell);
                float size = floor.Range(26f, 46f), yaw = floor.Next() * 360f;
                if (NestWilds.Weight(wild, p) + NestWilds.Fringe(wild, p) * 0.6f < 0.45f || Blocked(p, -20f, all) || NestRivers.NearHomeWater(p, size * 0.6f + NestRivers.BankWidth + 2f)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Patch, grove = true, biome = wild.biome, pos = p, size = size, variant = r.patchVariant, yaw = yaw });
            }
            for (int k = 0; k < r.rocks; k++)
            {
                var p = new Vector3((cx + floor.Next()) * Cell, 0f, (cz + floor.Next()) * Cell);
                float roll = floor.Next(), s = floor.Next(), hh = floor.Next(), yaw = floor.Next() * 360f;
                float w = NestWilds.Weight(wild, p), f = NestWilds.Fringe(wild, p);
                float size = Mathf.Lerp(r.rockMinS, r.rockMaxS, s * s);
                if (roll > (w * 0.9f + f * 0.4f) * r.rockChance * density || Blocked(p, 5f, all)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Rock, grove = true, biome = wild.biome, pos = p, size = size, height = Mathf.Lerp(r.rockMinH, r.rockMaxH, hh), yaw = yaw });
            }
            for (int k = 0; k < r.bushes; k++)
            {
                var p = new Vector3((cx + floor.Next()) * Cell, 0f, (cz + floor.Next()) * Cell);
                float roll = floor.Next(), s = floor.Next(), yaw = floor.Next() * 360f;
                float w = NestWilds.Weight(wild, p), f = NestWilds.Fringe(wild, p);
                if (roll > (w * 0.9f + f * 0.45f) * r.bushChance * density || Blocked(p, 2f, all)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Bush, grove = true, biome = wild.biome, pos = p, yaw = yaw, size = Mathf.Lerp(r.bushMinS, r.bushMaxS, s), variant = yaw < 180f ? 1 : 0 });
            }
            for (int k = 0; k < r.logs; k++)
            {
                var p = new Vector3((cx + floor.Next()) * Cell, 0f, (cz + floor.Next()) * Cell);
                float roll = floor.Next(), s = floor.Next(), yaw = floor.Next() * 360f;
                if (roll > NestWilds.Weight(wild, p) * 0.5f * density) continue;
                float len = Mathf.Lerp(7f, 18f, s);
                var dir = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
                if (Blocked(p, 3f, all) || Blocked(p + dir * len, 3f, all)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Log, grove = true, biome = r.tree, pos = p, yaw = yaw, height = len, size = Mathf.Lerp(1f, 2f, s) });
            }
        }

        /// <summary>
        /// 큰 수림(<see cref="NestGrove"/>)을 칸 하나만큼 채운다. 층이 넷이다:
        /// ① 하늘을 덮는 거대 나무: 키 34~52 m, 우산처럼 넓게 퍼진 잎 덩어리(지름 25~38 m)가 서로 겹쳐 숲 위가 닫힌다. 군데군데 60~75 m 거목이 위로 솟는다.
        /// ② 그 아래 중간층 나무 (키 8~17 m), ③ 땅을 덮는 덤불·고사리 덤불, 쓰러진 통나무, 이끼 낀 바위, 짙은 숲 바닥,
        /// ④ 숲 밖으로 번지는 둘레 띠: 작은 숲 무리와 덤불·바위가 들판 쪽으로 옅어지며 이어져 숲이 덩그러니 놓이지 않는다.
        /// 비행 길에는 줄기·통나무·바위를 두지 않고, 길 위는 거대 나무 잎이 덮어 잎 지붕 아래 굴처럼 된다 (잎 아래 22 m 넘게 트임).
        /// </summary>
        static void FillGrove(int cx, int cz, List<ScatterItem> into, float density, IReadOnlyList<NestSite> all)
        {
            var c = NestGrove.Center;
            float reach = NestGrove.FringeReach;
            float nx = Mathf.Clamp(c.x, cx * Cell, (cx + 1) * Cell) - c.x, nz = Mathf.Clamp(c.z, cz * Cell, (cz + 1) * Cell) - c.z;
            if (nx * nx + nz * nz > reach * reach) return;
            var nodes = new List<(Vector3 p, int i, int j)>();
            float half = NestGrove.LaneHalfWidth;

            // ① 하늘을 덮는 거대 나무
            HexNodes(cx, cz, NestGrove.CanopySpacing, nodes);
            foreach (var n in nodes)
            {
                var rng = new Rng(n.i + 7919, n.j - 3571);
                var p = n.p + new Vector3(rng.Range(-0.3f, 0.3f), 0f, rng.Range(-0.3f, 0.3f)) * NestGrove.CanopySpacing;
                float roll = rng.Next(), h = rng.Next(), s = rng.Next(), yaw = rng.Next() * 360f, giant = rng.Next();
                float w = NestGrove.Weight(p);
                if (w <= 0f || roll > (0.2f + 0.8f * w) * density) continue;
                float lane = NestGrove.LaneDistance(p);
                if (lane < half + 2f || Blocked(p, 4f, all)) continue;
                float tall = Mathf.Lerp(0.72f, 1f, w);
                // 침엽수: 잎 지붕 위로 뾰족 솟는 첨탑. 잎이 줄기 아래쪽까지 내려와 길에서 떨어진 곳에만, 무리 지어 드문드문
                bool conifer = lane > half + 14f && RockMesh.Noise(new Vector3(p.x * 0.012f, 7.7f, p.z * 0.012f)) > 0.3f && giant > 0.45f;
                var item = new ScatterItem { kind = ScatterKind.Tree, grove = true, pos = p, yaw = yaw, variant = yaw < 140f ? 1 : 0 };
                if (conifer)
                {
                    item.biome = NestBiome.MistForest;
                    item.height = Mathf.Lerp(50f, 66f, h) * tall;
                    item.size = Mathf.Lerp(9f, 12f, s);
                }
                else
                {
                    item.biome = NestBiome.Meadow;
                    item.canopy = true;
                    bool emergent = giant < 0.035f && w > 0.6f; // 숲 지붕 위로 솟는 거목
                    item.height = (emergent ? Mathf.Lerp(60f, 75f, h) : Mathf.Lerp(34f, 52f, h)) * tall;
                    item.size = emergent ? Mathf.Lerp(30f, 36f, s) : Mathf.Lerp(19f, 28f, s);
                    if (lane < half + 24f)
                    {
                        // 길가 나무는 길 쪽으로 가지를 뻗어 길 위를 잎 지붕으로 덮는다 (길은 잎 아래 굴이 된다)
                        var toward = NestGrove.NearestLanePoint(p) - p;
                        item.yaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
                        item.lean = Mathf.Clamp(lane - 5f, 0f, 11f);
                    }
                }
                into.Add(item);
            }

            // ② 중간층 나무: 잎 지붕 아래, 거대 나무 줄기 사이
            nodes.Clear();
            HexNodes(cx, cz, NestGrove.UnderSpacing, nodes);
            foreach (var n in nodes)
            {
                var rng = new Rng(n.i - 1213, n.j + 4421);
                var p = n.p + new Vector3(rng.Range(-0.36f, 0.36f), 0f, rng.Range(-0.36f, 0.36f)) * NestGrove.UnderSpacing;
                float roll = rng.Next(), h = rng.Next(), s = rng.Next(), yaw = rng.Next() * 360f, kind = rng.Next();
                float w = NestGrove.Weight(p), f = NestGrove.Fringe(p);
                // 숲 안은 중간층, 둘레 띠는 작은 숲 무리
                float chance = (w * 0.42f + f * 0.55f) * density;
                if (roll > chance) continue;
                if (NestGrove.LaneDistance(p) < half + (w > 0.3f ? 10f : 8f) || Blocked(p, 4f, all)) continue;
                bool conifer = kind < (w > 0.3f ? 0.3f : 0.4f);
                var item = new ScatterItem
                {
                    kind = ScatterKind.Tree, grove = true, pos = p, yaw = yaw, variant = yaw < 180f ? 1 : 0,
                    biome = conifer ? NestBiome.MistForest : NestBiome.Meadow
                };
                if (w > 0.3f)
                {
                    item.height = Mathf.Lerp(8f, 17f, h);
                    item.size = conifer ? Mathf.Lerp(3.5f, 5.5f, s) : Mathf.Lerp(4.5f, 7.5f, s);
                }
                else
                {
                    // 둘레 띠 나무: 숲에 가까울수록 크다
                    float big = Mathf.Lerp(0.75f, 1.35f, f);
                    item.height = Mathf.Lerp(9f, 18f, h) * big;
                    item.size = (conifer ? Mathf.Lerp(4f, 6.5f, s) : Mathf.Lerp(5f, 9f, s)) * big;
                }
                into.Add(item);
            }

            // ③ 땅: 숲 바닥 얼룩, 덤불·고사리, 쓰러진 통나무, 이끼 바위
            var floor = new Rng(cx - 2203, cz + 6007);
            for (int k = 0; k < 4; k++)
            {
                var p = new Vector3((cx + floor.Next()) * Cell, 0f, (cz + floor.Next()) * Cell);
                float size = floor.Range(26f, 48f), yaw = floor.Next() * 360f;
                if (NestGrove.Weight(p) + NestGrove.Fringe(p) * 0.6f < 0.45f || Blocked(p, -20f, all) || NestRivers.NearHomeWater(p, size * 0.6f + NestRivers.BankWidth + 2f)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Patch, grove = true, biome = NestBiome.MistForest, pos = p, size = size, variant = 0, yaw = yaw });
            }
            for (int k = 0; k < 34; k++)
            {
                var p = new Vector3((cx + floor.Next()) * Cell, 0f, (cz + floor.Next()) * Cell);
                float roll = floor.Next(), s = floor.Next(), yaw = floor.Next() * 360f;
                float w = NestGrove.Weight(p), f = NestGrove.Fringe(p);
                if (roll > (w * 0.85f + f * 0.4f) * density || Blocked(p, 2f, all)) continue;
                bool fern = s < 0.45f;
                into.Add(new ScatterItem
                {
                    kind = ScatterKind.Bush, grove = true, biome = fern ? NestBiome.MistForest : NestBiome.Meadow, pos = p, yaw = yaw,
                    size = fern ? Mathf.Lerp(2f, 3.6f, s / 0.45f) : Mathf.Lerp(2.8f, 5.2f, (s - 0.45f) / 0.55f), variant = yaw < 180f ? 1 : 0
                });
            }
            for (int k = 0; k < 3; k++)
            {
                var p = new Vector3((cx + floor.Next()) * Cell, 0f, (cz + floor.Next()) * Cell);
                float roll = floor.Next(), s = floor.Next(), yaw = floor.Next() * 360f;
                float w = NestGrove.Weight(p);
                if (roll > (w * 0.55f + NestGrove.Fringe(p) * 0.15f) * density) continue;
                // 쓰러진 통나무: 길이 8~22 m (길 둘레와 막힌 자리는 끝까지 비킨다)
                float len = Mathf.Lerp(8f, 22f, s);
                var dir = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
                if (NestGrove.LaneDistance(p) < half + 6f || NestGrove.LaneDistance(p + dir * len) < half + 6f || Blocked(p, 3f, all) || Blocked(p + dir * len, 3f, all)) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Log, grove = true, biome = NestBiome.MistForest, pos = p, yaw = yaw, height = len, size = Mathf.Lerp(1.2f, 2.4f, s) });
            }
            for (int k = 0; k < 4; k++)
            {
                var p = new Vector3((cx + floor.Next()) * Cell, 0f, (cz + floor.Next()) * Cell);
                float roll = floor.Next(), s = floor.Next(), hh = floor.Next(), yaw = floor.Next() * 360f;
                float w = NestGrove.Weight(p), f = NestGrove.Fringe(p);
                float size = Mathf.Lerp(2f, 6.5f, s * s);
                if (roll > (w * 0.6f + f * 0.45f) * density || Blocked(p, 5f, all) || NestGrove.LaneDistance(p) < half + 6f + size) continue;
                into.Add(new ScatterItem { kind = ScatterKind.Rock, grove = true, biome = NestBiome.MistForest, pos = p, size = size, height = Mathf.Lerp(0.6f, 1.4f, hh), yaw = yaw });
            }
        }

        /// <summary>
        /// 줄마다 반 칸씩 엇갈린 벌집 격자에서 밑자리가 이 칸 안에 있는 점들. 격자는 맵 전체에 한 벌이라
        /// 점을 흔들어 칸 밖으로 나가도 이웃 칸과 겹치거나 빠지지 않고, 위에서 봐도 나무가 줄지어 서 보이지 않는다
        /// </summary>
        static void HexNodes(int cx, int cz, float step, List<(Vector3 p, int i, int j)> into)
        {
            float row = step * 0.866f;
            float x0 = cx * Cell, x1 = x0 + Cell, z0 = cz * Cell, z1 = z0 + Cell;
            int j0 = Mathf.CeilToInt(z0 / row), j1 = Mathf.CeilToInt(z1 / row);
            for (int j = j0; j < j1; j++)
            {
                float shift = (j & 1) * 0.5f;
                int i0 = Mathf.CeilToInt(x0 / step - shift), i1 = Mathf.CeilToInt(x1 / step - shift);
                for (int i = i0; i < i1; i++)
                    into.Add((new Vector3((i + shift) * step, 0f, j * row), i, j));
            }
        }

        // ───────── 나무 크기 등급 (R-411) ─────────

        /// <summary>나무 크기 등급: 작은 나무 · 중간 나무 · 큰 나무</summary>
        public enum TreeTier { Small, Medium, Large }

        /// <summary>등급별 비율 (작은 42% · 중간 38% · 큰 20%)</summary>
        public const float SmallShare = 0.42f, MediumShare = 0.38f;
        /// <summary>등급이 키워 줄 수 있는 가장 큰 키 (m): 원래 큰 숲 나무가 하늘을 다 막지 않게</summary>
        public const float TierMaxHeight = 58f;
        /// <summary>큰·중간 나무가 둘레에 더 비워 둘 거리 (m). 자리가 좁으면 한 등급 작아진다</summary>
        public const float LargeRoom = 14f, MediumRoom = 8f;

        /// <summary>자리마다 늘 같은 0~1 값 (salt로 다른 값을 뽑는다). 난수 흐름을 건드리지 않아 다른 풍경 자리는 그대로다</summary>
        public static float Hash01(Vector3 p, int salt)
        {
            unchecked
            {
                uint h = (uint)Mathf.FloorToInt(p.x * 8f) * 73856093u ^ (uint)Mathf.FloorToInt(p.z * 8f) * 19349663u ^ (uint)salt * 83492791u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                return (h & 0xffffff) / (float)0x1000000;
            }
        }

        /// <summary>그 자리 나무의 등급 (자리마다 늘 같다)</summary>
        public static TreeTier TierAt(Vector3 p)
        {
            float r = Hash01(p, 409);
            return r < SmallShare ? TreeTier.Small : r < SmallShare + MediumShare ? TreeTier.Medium : TreeTier.Large;
        }

        /// <summary>등급별 크기 배율: 작은 1.0~1.2 · 중간 1.6~1.95 · 큰 2.5~3.0 (v = 0~1, 등급 안의 차이)</summary>
        public static float TierScale(TreeTier tier, float v) => tier switch
        {
            TreeTier.Small => Mathf.Lerp(1f, 1.2f, v),
            TreeTier.Medium => Mathf.Lerp(1.6f, 1.95f, v),
            _ => Mathf.Lerp(2.5f, 3f, v)
        };

        /// <summary>
        /// 나무에 크기 등급을 입힌다 (키·잎 크기를 같은 배율로). 큰 나무는 둘레가 넉넉해야 서고, 좁으면 한 등급씩 작아진다.
        /// 키는 TierMaxHeight를 넘지 않는다 (이미 그보다 큰 나무는 그대로)
        /// </summary>
        public static void ApplyTier(ref ScatterItem item, IReadOnlyList<NestSite> all)
        {
            var tier = TierAt(item.pos);
            if (tier == TreeTier.Large && Blocked(item.pos, LargeRoom, all)) tier = TreeTier.Medium;
            if (tier == TreeTier.Medium && Blocked(item.pos, MediumRoom, all)) tier = TreeTier.Small;
            Grow(ref item, tier);
        }

        /// <summary>그 등급만큼 키와 잎을 같은 배율로 키운다 (순수 계산). 키는 TierMaxHeight까지만</summary>
        public static void Grow(ref ScatterItem item, TreeTier tier)
        {
            float k = TierScale(tier, Hash01(item.pos, 977));
            if (item.height * k > TierMaxHeight) k = Mathf.Max(1f, TierMaxHeight / Mathf.Max(0.01f, item.height));
            item.height *= k;
            item.size *= k;
        }

        /// <summary>나무 하나의 생김새와 부딪히는 몸 (NestScatter가 그대로 세운다, 테스트가 같은 값을 본다)</summary>
        public struct TreeShape
        {
            public bool top;
            public float girth, trunkHeight;
            public Vector3 crownPos, crownScale;
            /// <summary>줄기(또는 침엽수 전체)를 감싸는 캡슐</summary>
            public Vector3 capCenter;
            public float capHeight, capRadius;
            /// <summary>잎 덩어리 공 (침엽수는 없음: crownRadius = 0)</summary>
            public float crownRadius;
        }

        /// <summary>잎 덩어리 가운데의 월드 자리</summary>
        public static Vector3 CrownWorld(ScatterItem it, TreeShape s)
        {
            // y축으로 yaw만큼 돌린다 (Quaternion.Euler(0, yaw, 0) * crownPos 와 같다)
            float r = it.yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), sn = Mathf.Sin(r);
            var l = s.crownPos;
            return it.pos + new Vector3(l.x * c + l.z * sn, l.y, -l.x * sn + l.z * c);
        }

        public static TreeShape ShapeOf(ScatterItem it, NestBiome biome)
        {
            var s = new TreeShape { top = FloraMesh.CrownOnTop(biome) };
            s.girth = FloraMesh.TrunkGirth(it.height, it.size);
            s.trunkHeight = it.height * (s.top ? 1.12f : 1f);
            if (it.canopy)
            {
                // 하늘을 덮는 우산 모양 잎: 넓고 납작하게
                s.crownPos = Vector3.up * (it.height + it.size * 0.12f) + Vector3.forward * it.lean;
                s.crownScale = new Vector3(it.size * 1.5f, it.size * 0.62f, it.size * 1.5f);
                s.crownRadius = it.size * 0.4f;
            }
            else if (s.top)
            {
                float stretch = biome == NestBiome.MoonHighland ? 1.5f : biome == NestBiome.EmberPeak ? 1.3f : 1f;
                s.crownPos = Vector3.up * (it.height + it.size * 0.28f);
                s.crownScale = new Vector3(it.size * 1.2f, it.size * 1.2f * stretch, it.size * 1.2f);
                s.crownRadius = it.size * 0.55f;
            }
            else
            {
                // 침엽수: 줄기 아래쪽부터 꼭대기 위까지 감싼다
                s.crownPos = Vector3.up * (it.height * 0.28f);
                s.crownScale = new Vector3(it.size * 0.95f, it.height * 0.85f + it.size * 0.5f, it.size * 0.95f);
            }
            if (s.top)
            {
                // 줄기만 감싸는 캡슐 + 잎 덩어리 공: 잎 아래로 날아 지나갈 수 있다
                s.capRadius = Mathf.Max(0.5f, s.girth * 0.45f);
                s.capHeight = it.height;
                s.capCenter = Vector3.up * (it.height * 0.5f);
            }
            else
            {
                s.capHeight = it.height + it.size * 0.6f;
                s.capCenter = Vector3.up * (s.capHeight * 0.5f);
                s.capRadius = Mathf.Max(0.5f, it.size * 0.28f);
            }
            return s;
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
            public SphereCollider sphere; // 나무 잎 덩어리
        }

        struct Palette
        {
            public Material trunk, crown, crown2, rock, bush, bush2, patch, patch2;
            /// <summary>바위 뿔(바위 · 달아오른 끝) / 수정 기둥</summary>
            public Material[] spireMats, crystalMats;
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
            // 들판으로 돌아가는 선도 한 줄이 아니라 0.3~0.6 사이에서 자리마다 다르게 넘어간다
            float cut = Mathf.Lerp(0.3f, 0.6f, NestGround.Hash01(it.pos, 29));
            var biome = strength < cut && !it.grove ? NestBiome.Meadow : it.biome;
            var pal = PaletteOf(biome, strength);
            var t = piece.root;
            switch (it.kind)
            {
                case ScatterKind.Tree:
                {
                    t.SetPositionAndRotation(it.pos, Quaternion.Euler(0f, it.yaw, 0f));
                    t.localScale = Vector3.one;
                    var shape = NestScatterLogic.ShapeOf(it, biome);
                    var trunk = piece.a.transform;
                    trunk.localPosition = Vector3.zero;
                    trunk.localScale = new Vector3(shape.girth, shape.trunkHeight, shape.girth);
                    var crown = piece.b.transform;
                    piece.bMesh.sharedMesh = FloraMesh.Crown(biome, it.variant);
                    crown.localPosition = shape.crownPos;
                    crown.localScale = shape.crownScale;
                    var cap = piece.capsule;
                    cap.center = shape.capCenter;
                    cap.height = shape.capHeight;
                    cap.radius = shape.capRadius;
                    piece.sphere.enabled = shape.crownRadius > 0f;
                    piece.sphere.center = shape.crownPos;
                    piece.sphere.radius = Mathf.Max(0.5f, shape.crownRadius);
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
                case ScatterKind.Log:
                {
                    // 줄기 메시를 눕힌다: 밑동(뿌리 날개)이 it.pos, yaw 쪽으로 길이만큼 뻗는다. 땅에 반쯤 묻혀 이끼가 낀 듯 짙다
                    float g = it.size;
                    t.SetPositionAndRotation(it.pos + Vector3.up * (g * 0.32f), Quaternion.Euler(0f, it.yaw, 0f) * Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, it.yaw * 3f, 0f));
                    t.localScale = new Vector3(g, it.height, g);
                    piece.a.sharedMaterial = pal.trunk;
                    break;
                }
                case ScatterKind.Pillar:
                {
                    // 달빛 고원: 빛나는 수정 기둥 / 그 밖: 끝이 달아오른 현무암 뿔. 밑동은 땅에 조금 묻는다
                    bool crystal = biome == NestBiome.MoonHighland;
                    piece.aMesh.sharedMesh = crystal ? FloraMesh.CrystalSpire : FloraMesh.Spire;
                    t.SetPositionAndRotation(it.pos - Vector3.up * 1.5f, Quaternion.Euler(it.yaw % 11f - 5f, it.yaw, it.yaw % 7f - 3f));
                    t.localScale = new Vector3(it.size / 0.44f, it.height, it.size / 0.44f); // 메시 밑동 지름이 0.44
                    piece.a.sharedMaterials = crystal ? pal.crystalMats : pal.spireMats;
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
                    piece.sphere = piece.root.gameObject.AddComponent<SphereCollider>();
                    break;
                case ScatterKind.Log:
                {
                    piece.a = Part(transform, "ScatterLog", shadow: true, out piece.aMesh);
                    piece.aMesh.sharedMesh = FloraMesh.Trunk;
                    piece.root = piece.a.transform;
                    var cap = piece.root.gameObject.AddComponent<CapsuleCollider>();
                    cap.direction = 1;
                    cap.center = Vector3.up * 0.5f;
                    cap.height = 1f;
                    cap.radius = 0.42f;
                    break;
                }
                case ScatterKind.Rock:
                    piece.a = Part(transform, "ScatterRock", shadow: true, out piece.aMesh);
                    piece.root = piece.a.transform;
                    piece.root.gameObject.AddComponent<SphereCollider>().radius = 0.44f;
                    break;
                case ScatterKind.Pillar:
                {
                    piece.a = Part(transform, "ScatterPillar", shadow: true, out piece.aMesh);
                    piece.root = piece.a.transform;
                    var cap = piece.root.gameObject.AddComponent<CapsuleCollider>();
                    cap.direction = 1;
                    cap.center = Vector3.up * 0.36f;
                    cap.height = 0.72f;
                    cap.radius = 0.15f;
                    break;
                }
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
            public Color ground, trunk, crown, crown2, rock, bush, glow;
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
                crown2 = new Color(0.55f, 0.26f, 0.1f), rock = new Color(0.2f, 0.18f, 0.18f), bush = new Color(0.36f, 0.2f, 0.12f),
                glow = new Color(1f, 0.45f, 0.1f)
            },
            NestBiome.MoonHighland => new Look
            {
                ground = new Color(0.74f, 0.76f, 0.86f), trunk = new Color(0.85f, 0.86f, 0.92f), crown = new Color(0.62f, 0.72f, 0.95f),
                crown2 = new Color(0.72f, 0.7f, 0.95f), rock = new Color(0.6f, 0.55f, 0.9f), bush = new Color(0.66f, 0.74f, 0.92f),
                glow = new Color(0.8f, 0.9f, 1f)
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
            var glow = look.glow.a > 0f ? Mat(look.glow) : pal.rock;
            pal.spireMats = new[] { pal.rock, glow };
            pal.crystalMats = new[] { glow };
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
            m.enableInstancing = true; // 큰 수림처럼 같은 나무·덤불이 수천 개 서는 곳에서 한 번에 그린다
            _mats[c] = m;
            return m;
        }
    }
}
