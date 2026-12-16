using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 풍토별 땅 빛깔 (순수 계산). 땅은 큰 판 하나라 어디나 같은 색이었는데, 자리마다 그 풍토의 바닥색과 무늬를 돌려준다:
    /// 들판은 밝은 풀과 누런 풀밭, 안개 숲은 짙은 이끼와 젖은 흙, 거울 호수는 연한 풀과 모래톱,
    /// 불꽃 봉우리는 그을린 땅과 재, 붉은 용암 줄기, 달빛 고원은 서리 낀 연보라 땅, 동굴 둘레는 자갈 섞인 돌밭.
    /// 풍토의 경계는 <see cref="NestScatterLogic.BiomeAt"/>와 같은 선이고, 그 선 둘레에서 가까운 풍토들의 색이 모두 서서히 섞인다.
    /// NestWorld가 이 색으로 땅 색 지도(텍스처)를 구워 땅 판에 씌운다.
    /// </summary>
    public static class NestGround
    {
        /// <summary>색 지도가 덮는 지역 (x, z). 둥지와 산이 있는 곳을 다 품는다. 그 밖은 들판 색</summary>
        public static readonly Rect Area = Rect.MinMaxRect(-4800f, -2700f, 3100f, 9100f);
        /// <summary>색 지도의 크기 (픽셀). 한 픽셀이 약 10 m</summary>
        public const int MapWidth = 672, MapHeight = 1024;
        /// <summary>풍토 경계에서 두 색이 섞이는 폭 (m)</summary>
        public const float Blend = 300f;
        /// <summary>풍토의 땅 빛깔은 둥지 구역에서 이만큼(m)까지 온전하고, 그 뒤로 서서히 들판으로 돌아간다 (둥지 간격의 절반을 넉넉히 넘는다)</summary>
        public const float Reach = 1450f, ReachFade = 700f;
        /// <summary>지도 가장자리에서 들판 색으로 돌아가는 폭 (m)</summary>
        public const float EdgeFade = 600f;

        static float N(Vector3 p, float scale, float seed, int octaves = 2) =>
            RockMesh.Fbm(new Vector3(p.x / scale, seed, p.z / scale), octaves) * 0.5f + 0.5f;

        static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t));

        /// <summary>한 풍토의 이 자리 땅 색. meadow = 들판의 바탕색 (씬의 땅 색)</summary>
        public static Color Of(NestBiome biome, Vector3 p, Color meadow)
        {
            float big = N(p, 420f, 1.7f, 3), mid = N(p, 130f, 5.3f), fine = N(p, 42f, 9.1f);
            switch (biome)
            {
                case NestBiome.MistForest:
                {
                    // 짙은 이끼 바닥에 더 어두운 그늘과 젖은 흙이 얼룩진다
                    var c = Mix(new Color(0.16f, 0.3f, 0.19f), new Color(0.25f, 0.41f, 0.23f), Mathf.InverseLerp(0.3f, 0.7f, big));
                    c = Mix(c, new Color(0.26f, 0.25f, 0.17f), Mathf.InverseLerp(0.6f, 0.82f, mid) * 0.8f);
                    return Mix(c, new Color(0.11f, 0.22f, 0.15f), Mathf.InverseLerp(0.58f, 0.8f, fine) * 0.6f);
                }
                case NestBiome.MirrorLake:
                {
                    // 연한 풀밭에 흰 모래톱과 물기 어린 청록 풀
                    var c = Mix(new Color(0.44f, 0.66f, 0.44f), new Color(0.4f, 0.62f, 0.52f), Mathf.InverseLerp(0.3f, 0.7f, big));
                    c = Mix(c, new Color(0.76f, 0.77f, 0.6f), Mathf.InverseLerp(0.6f, 0.78f, mid) * 0.85f);
                    return Mix(c, new Color(0.56f, 0.76f, 0.5f), Mathf.InverseLerp(0.55f, 0.85f, fine) * 0.5f);
                }
                case NestBiome.EmberPeak:
                {
                    // 그을린 땅과 잿빛 재, 그 사이로 붉게 식어 가는 용암 줄기
                    var c = Mix(new Color(0.21f, 0.15f, 0.13f), new Color(0.35f, 0.32f, 0.3f), Mathf.InverseLerp(0.35f, 0.75f, mid));
                    c = Mix(c, new Color(0.13f, 0.1f, 0.1f), Mathf.InverseLerp(0.5f, 0.8f, big) * 0.7f);
                    // 노이즈의 등고선 = 구불구불한 줄기. 군데군데(큰 얼룩 안)에서만 가늘게 드러난다
                    float vein = 1f - Mathf.Abs(N(p, 230f, 13.7f, 2) - 0.5f) * 2f;
                    float field = Mathf.InverseLerp(0.5f, 0.68f, N(p, 700f, 21.3f));
                    return Mix(c, new Color(0.6f, 0.2f, 0.07f), Mathf.InverseLerp(0.94f, 0.992f, vein) * field * 0.75f);
                }
                case NestBiome.MoonHighland:
                {
                    // 연보라 고원에 흰 서리와 푸른 그늘
                    var c = Mix(new Color(0.72f, 0.74f, 0.86f), new Color(0.58f, 0.6f, 0.8f), Mathf.InverseLerp(0.3f, 0.7f, big));
                    c = Mix(c, new Color(0.93f, 0.95f, 1f), Mathf.InverseLerp(0.55f, 0.78f, mid) * 0.9f);
                    return Mix(c, new Color(0.66f, 0.62f, 0.88f), Mathf.InverseLerp(0.62f, 0.86f, fine) * 0.5f);
                }
                case NestBiome.RockCave:
                {
                    // 풀이 듬성한 돌밭: 자갈과 드러난 바위
                    var c = Mix(new Color(0.37f, 0.45f, 0.33f), new Color(0.52f, 0.5f, 0.44f), Mathf.InverseLerp(0.4f, 0.72f, mid));
                    c = Mix(c, new Color(0.29f, 0.36f, 0.27f), Mathf.InverseLerp(0.5f, 0.8f, big) * 0.7f);
                    return Mix(c, new Color(0.6f, 0.58f, 0.53f), Mathf.InverseLerp(0.66f, 0.88f, fine) * 0.55f);
                }
                default:
                {
                    // 들판: 바탕색에 누런 풀밭과 짙은 풀이 넓게 얼룩진다
                    var c = Mix(meadow, Color.Lerp(meadow, new Color(0.62f, 0.72f, 0.3f), 0.5f), Mathf.InverseLerp(0.55f, 0.8f, big));
                    c = Mix(c, Color.Lerp(meadow, new Color(0.24f, 0.5f, 0.24f), 0.55f), Mathf.InverseLerp(0.58f, 0.82f, mid) * 0.8f);
                    return Mix(c, Color.Lerp(meadow, new Color(0.5f, 0.74f, 0.4f), 0.5f), Mathf.InverseLerp(0.6f, 0.85f, fine) * 0.4f);
                }
            }
        }

        /// <summary>
        /// 이 자리에서 가까운 풍토가 얼마나 짙은지 0~1 (땅 색 지도와 같은 기준: 둥지에서 Reach를 넘으면 들판으로 돌아간다).
        /// 풍경(나무·바위·땅 얼룩)이 땅 색과 같은 풍토를 따르게 할 때 쓴다.
        /// </summary>
        public static float Strength(Vector3 p, IReadOnlyList<NestSite> all = null)
        {
            all ??= NestCatalog.All;
            float d1 = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                float wobble = (Mathf.PerlinNoise(p.x / 150f + i * 17.3f, p.z / 150f + i * 5.1f) - 0.5f) * 320f;
                d1 = Mathf.Min(d1, all[i].FlatDistanceToArea(p) + wobble);
            }
            return 1f - Mathf.SmoothStep(0f, 1f, (d1 - Reach) / ReachFade);
        }

        /// <summary>풍토 수 (NestBiome 값 개수보다 넉넉히)</summary>
        const int BiomeSlots = 8;

        /// <summary>
        /// 이 자리에서 풍토마다 얼마나 섞이는지 (가장 가까운 풍토 = 1, 경계에서 멀어질수록 0). weights[(int)biome]에 채우고 합을 돌려준다.
        /// 예전에는 가장 가까운 둥지 둘만 섞어서, 같은 풍토 둥지가 둘째가 되거나 셋째 풍토가 끼어드는 자리에서 색이 선처럼 툭 끊겼다.
        /// 풍토마다 가장 가까운 거리를 따로 재서 모두 섞으면 어디서나 이어진다.
        /// </summary>
        public static float Weights(Vector3 p, float[] weights, out float nearest, IReadOnlyList<NestSite> all = null)
        {
            all ??= NestCatalog.All;
            for (int b = 0; b < weights.Length; b++) weights[b] = float.MaxValue;
            nearest = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                // NestScatterLogic.BiomeAt과 같은 거리 (경계가 반듯하지 않게 흔든다)
                float wobble = (Mathf.PerlinNoise(p.x / 150f + i * 17.3f, p.z / 150f + i * 5.1f) - 0.5f) * 320f;
                float d = all[i].FlatDistanceToArea(p) + wobble;
                int b = (int)all[i].biome;
                if (b < 0 || b >= weights.Length) continue;
                if (d < weights[b]) weights[b] = d;
                if (d < nearest) nearest = d;
            }
            float sum = 0f;
            for (int b = 0; b < weights.Length; b++)
            {
                if (weights[b] == float.MaxValue) { weights[b] = 0f; continue; }
                // 경계(거리가 같은 곳)에서 반반, Blend만큼 더 멀면 0
                weights[b] = 1f - Mathf.SmoothStep(0f, 1f, (weights[b] - nearest) / Blend);
                sum += weights[b];
            }
            if (sum <= 0f) { weights[(int)NestBiome.Meadow] = 1f; sum = 1f; }
            return sum;
        }

        /// <summary>
        /// 경계 근처에서는 섞인 비율대로 풍토 하나를 고른다 (roll 0~1). 풍경(나무·바위·덤불)이 경계에서 한 줄로 바뀌지 않고
        /// 서로 스며들게 할 때 쓴다. 같은 roll이면 언제나 같은 답
        /// </summary>
        public static NestBiome PickBiome(Vector3 p, float roll, IReadOnlyList<NestSite> all = null)
        {
            var w = new float[BiomeSlots];
            float sum = Weights(p, w, out _, all);
            float t = Mathf.Clamp01(roll) * sum;
            int last = (int)NestBiome.Meadow;
            for (int b = 0; b < w.Length; b++)
            {
                if (w[b] <= 0f) continue;
                last = b;
                if (t < w[b]) return (NestBiome)b;
                t -= w[b];
            }
            return (NestBiome)last;
        }

        /// <summary>자리마다 정해진 0~1 값 (같은 자리면 언제나 같다). 경계에서 섞어 고를 때 쓴다</summary>
        public static float Hash01(Vector3 p, int salt = 0)
        {
            unchecked
            {
                uint h = (uint)Mathf.RoundToInt(p.x * 8f) * 73856093u ^ (uint)Mathf.RoundToInt(p.z * 8f) * 19349663u ^ (uint)(salt * 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xffffff) / (float)0x1000000;
            }
        }

        /// <summary>
        /// 이 자리의 땅 색: 가까운 풍토들의 색을 거리에 따라 섞는다 (가장 가까운 풍토가 가장 짙다).
        /// 둥지에서 멀어지면 들판으로, 지도 가장자리로 가면 들판 바탕색으로 돌아간다.
        /// </summary>
        public static Color ColorAt(Vector3 p, Color meadow, IReadOnlyList<NestSite> all = null)
        {
            var w = _colorWeights ??= new float[BiomeSlots];
            float sum = Weights(p, w, out float d1, all);
            var color = new Color(0f, 0f, 0f, 0f);
            for (int b = 0; b < w.Length; b++)
                if (w[b] > 0f) color += Of((NestBiome)b, p, meadow) * (w[b] / sum);
            color.a = 1f;
            // 둥지에서 멀어지면 들판으로 돌아간다 (경계는 들쭉날쭉: d1에 이미 굴곡이 실려 있다)
            float far = Mathf.SmoothStep(0f, 1f, (d1 - Reach) / ReachFade);
            if (far > 0.001f) color = Color.Lerp(color, Of(NestBiome.Meadow, p, meadow), far);
            float edge = Mathf.Min(Mathf.Min(p.x - Area.xMin, Area.xMax - p.x), Mathf.Min(p.z - Area.yMin, Area.yMax - p.z));
            return Color.Lerp(meadow, color, Mathf.SmoothStep(0f, 1f, edge / EdgeFade));
        }

        [System.ThreadStatic] static float[] _colorWeights;
    }
}
