using System;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>성벽·방책·숲 테두리의 생김새 (R-412)</summary>
    public enum WallStyle
    {
        /// <summary>사람 돌 성벽: 모서리(능보)가 튀어나온 각진 다각형. 곧은 벽이 모서리에서 꺾인다</summary>
        Bastion,
        /// <summary>오크 통나무 방책: 땅을 따라 구불구불, 군데군데 들쭉날쭉</summary>
        Palisade,
        /// <summary>엘프 숲 테두리: 크게 굽이치는 느슨한 숲 가장자리</summary>
        Grove
    }

    /// <summary>마을 테두리 한 바퀴: 고른 각도마다의 반지름과 (각진 성벽이면) 모서리 각</summary>
    public sealed class WallOutline
    {
        /// <summary>i번째 점은 각 i / n · 2π (라디안, x축에서 z축 쪽으로)에 있다</summary>
        public float[] radii;
        /// <summary>각진 성벽의 모서리 각 (라디안). 둥근 테두리는 비어 있다</summary>
        public float[] corners = Array.Empty<float>();

        public int Count => radii.Length;

        /// <summary>그 각에서 테두리까지의 거리 (점 사이는 곧게 잇는다)</summary>
        public float RadiusAt(float angle)
        {
            int n = radii.Length;
            float u = Mathf.Repeat(angle / (Mathf.PI * 2f), 1f) * n;
            int i = Mathf.FloorToInt(u) % n;
            return Mathf.Lerp(radii[i], radii[(i + 1) % n], u - Mathf.Floor(u));
        }

        /// <summary>i번째 점 (마을 가운데 기준, y = 0)</summary>
        public Vector3 Point(int i)
        {
            int n = radii.Length;
            i = ((i % n) + n) % n;
            float a = i / (float)n * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(a) * radii[i], 0f, Mathf.Sin(a) * radii[i]);
        }

        public float Min
        {
            get
            {
                float m = float.MaxValue;
                foreach (var r in radii) m = Mathf.Min(m, r);
                return m;
            }
        }

        public float Max
        {
            get
            {
                float m = 0f;
                foreach (var r in radii) m = Mathf.Max(m, r);
                return m;
            }
        }
    }

    /// <summary>
    /// 마을 테두리 정하기 (R-412, 순수 계산). 예전에는 모든 성벽·방책이 같은 반지름의 동그라미였다.
    /// - 종족마다 생김새가 다르다 (WallStyle), 마을 이름 씨앗마다 모서리 수·튀어나온 쪽·굽이가 달라 같은 모양이 없다.
    /// - 땅을 따른다: cost(각, 반지름)가 큰 자리(물, 마을보다 높거나 낮은 땅)를 피해 테두리를 안팎으로 옮긴다.
    ///   각진 성벽은 모서리만 옮겨 벽이 곧게 남는다.
    /// - 테두리는 늘 [minR, maxR] 안: 안쪽 집 고리를 넘지 않고, 풍경을 비운 마을 자리(TribeLands.VillageRadius) 밖으로 나가지 않는다.
    /// </summary>
    public static class TribeWallPlan
    {
        /// <summary>땅이 막힌 자리의 값 (물 등). 이보다 크거나 같으면 그 반지름은 고르지 않는다</summary>
        public const float Blocked = 1e5f;

        public static WallOutline Plan(int seed, WallStyle style, float minR, float maxR, int samples, Func<float, float, float> cost = null)
        {
            samples = Mathf.Max(8, samples);
            if (maxR < minR) maxR = minR;
            var rng = new System.Random(seed);
            var outline = new WallOutline { radii = new float[samples] };
            if (style == WallStyle.Bastion) PlanBastion(outline, rng, minR, maxR, cost);
            else PlanWavy(outline, rng, style, minR, maxR, cost);
            for (int i = 0; i < samples; i++) outline.radii[i] = Mathf.Clamp(outline.radii[i], minR, maxR);
            return outline;
        }

        /// <summary>그 자리에 가장 맞는 반지름: 바라는 모양(want)에 가깝고 땅값(cost)이 낮은 곳</summary>
        static float Fit(float ang, float want, float minR, float maxR, Func<float, float, float> cost, float shapeWeight)
        {
            if (cost == null) return Mathf.Clamp(want, minR, maxR);
            float best = Mathf.Clamp(want, minR, maxR), bestScore = float.MaxValue;
            float step = Mathf.Max(0.75f, (maxR - minR) / 14f);
            for (float r = minR; r <= maxR + 0.01f; r += step)
            {
                float c = cost(ang, r);
                if (c >= Blocked) continue;
                float d = (r - want) / Mathf.Max(1f, maxR - minR);
                float score = d * d * shapeWeight + c;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = r;
                }
            }
            return best;
        }

        /// <summary>
        /// 각진 성벽: 모서리 5~8개를 고르게 (조금씩 흔들어) 두고, 한쪽으로 길쭉하게 늘인 뒤 땅에 맞춰 모서리만 옮긴다.
        /// 모서리 사이는 곧은 벽 (극좌표 직선)
        /// </summary>
        static void PlanBastion(WallOutline o, System.Random rng, float minR, float maxR, Func<float, float, float> cost)
        {
            float R01() => (float)rng.NextDouble();
            int n = o.radii.Length;
            // 큰 마을일수록 모서리가 많다 (작은 부락은 5개)
            int k = Mathf.Clamp(Mathf.RoundToInt(maxR / 11f) + rng.Next(0, 2), 5, 8);
            float step = Mathf.PI * 2f / k;
            float spin = R01() * step;
            float stretch = Mathf.Lerp(0.05f, 0.14f, R01()), stretchAng = R01() * Mathf.PI;
            // 모서리는 테두리 점 위에 놓는다: 벽탑이 정확히 모서리에 서고, 모서리 반지름이 그대로 남는다
            float sample = Mathf.PI * 2f / n;
            var angs = new float[k];
            var rads = new float[k];
            for (int c = 0; c < k; c++)
                angs[c] = Mathf.Round((spin + c * step + (R01() - 0.5f) * step * 0.25f) / sample) * sample;
            for (int c = 0; c < k; c++)
            {
                // 곧은 벽 가운데가 minR 아래로 꺼지지 않게: 양옆 벽 사이각에 맞춰 모서리를 바깥에 둔다
                float gapPrev = Mathf.DeltaAngle(angs[(c + k - 1) % k] * Mathf.Rad2Deg, angs[c] * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                float gapNext = Mathf.DeltaAngle(angs[c] * Mathf.Rad2Deg, angs[(c + 1) % k] * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                float gap = Mathf.Max(Mathf.Abs(gapPrev), Mathf.Abs(gapNext));
                float cornerMin = Mathf.Min(maxR, minR / Mathf.Cos(Mathf.Min(gap * 0.5f, 1.2f)));
                float want = Mathf.Lerp(cornerMin, maxR, 0.35f + 0.65f * R01()) * (1f + stretch * Mathf.Cos(2f * (angs[c] - stretchAng)));
                rads[c] = Fit(angs[c], want, cornerMin, maxR, cost, 2.5f);
            }
            o.corners = angs;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                // a를 감싸는 두 모서리
                int c1 = k - 1;
                for (int c = 0; c < k; c++)
                    if (Mathf.DeltaAngle(angs[c] * Mathf.Rad2Deg, a * Mathf.Rad2Deg) >= 0f && Mathf.DeltaAngle(angs[(c + 1) % k] * Mathf.Rad2Deg, a * Mathf.Rad2Deg) < 0f)
                    {
                        c1 = c;
                        break;
                    }
                int c2 = (c1 + 1) % k;
                o.radii[i] = OnLine(angs[c1], rads[c1], angs[c2], rads[c2], a);
            }
        }

        /// <summary>두 점 (각, 반지름)을 잇는 곧은 선이 각 a에서 가운데와 떨어진 거리</summary>
        static float OnLine(float a1, float r1, float a2, float r2, float a)
        {
            var p1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r1;
            var p2 = new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * r2;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var e = p2 - p1;
            float den = d.x * e.y - d.y * e.x;
            if (Mathf.Abs(den) < 1e-5f) return (r1 + r2) * 0.5f;
            float t = (p1.x * e.y - p1.y * e.x) / den;
            return t > 0f ? t : (r1 + r2) * 0.5f;
        }

        /// <summary>
        /// 구불구불한 테두리: 낮은 굽이 몇 겹을 겹친 모양에 맞추되 땅값이 낮은 반지름으로 옮기고, 이웃과 고르게 다듬는다.
        /// 방책은 군데군데 통나무가 들쭉날쭉하고, 숲 테두리는 크게 굽이친다
        /// </summary>
        static void PlanWavy(WallOutline o, System.Random rng, WallStyle style, float minR, float maxR, Func<float, float, float> cost)
        {
            float R01() => (float)rng.NextDouble();
            int n = o.radii.Length;
            bool grove = style == WallStyle.Grove;
            float mid = (minR + maxR) * 0.5f, half = (maxR - minR) * 0.5f;
            // 낮은 굽이(2~3개의 큰 혹)가 두드러져 동그라미로 읽히지 않게
            var amp = grove ? new[] { 0.7f, 1f, 0.55f, 0.2f } : new[] { 0.55f, 0.9f, 0.4f, 0.15f };
            var phase = new float[amp.Length];
            for (int h = 0; h < amp.Length; h++) phase[h] = R01() * Mathf.PI * 2f;
            var want = new float[n];
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f, w = 0f;
                for (int h = 0; h < amp.Length; h++) w += amp[h] * Mathf.Cos((h + 1) * a + phase[h]);
                want[i] = mid + half * Mathf.Clamp(w * 1.1f, -1f, 1f);
            }
            for (int i = 0; i < n; i++) o.radii[i] = Fit(i / (float)n * Mathf.PI * 2f, want[i], minR, maxR, cost, 1.5f);
            // 이웃과 고르게 (땅 때문에 한 점만 홱 꺾이지 않게)
            var tmp = new float[n];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < n; i++) tmp[i] = (o.radii[(i + n - 1) % n] + o.radii[i] * 2f + o.radii[(i + 1) % n]) * 0.25f;
                Array.Copy(tmp, o.radii, n);
            }
            if (!grove)
                for (int i = 0; i < n; i++)
                    if (R01() < 0.3f) o.radii[i] += (R01() - 0.5f) * Mathf.Min(2.4f, half); // 방책 통나무가 들쭉날쭉
        }
    }
}
