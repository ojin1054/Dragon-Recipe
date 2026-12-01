using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>
    /// 둥지 몬스터의 몸 조각 메시. 상자·공 대신 매끈하게 이어지는 몸통(단면을 이어 붙인 관), 끝이 가늘어지는 다리·꼬리·뿔,
    /// 가장자리가 물결치는 막 날개, 깃 끝이 갈라진 깃털 날개, 길쭉한 곤충 날개를 만든다.
    /// 모양이 같은 것은 한 번만 만들어 나눠 쓴다. 모든 메시는 +z가 앞이다.
    /// </summary>
    public static class BeastMesh
    {
        /// <summary>관의 한 단면: z 자리, 가운데 높이 y, 가로·세로 반지름</summary>
        public readonly struct Ring
        {
            public readonly float z, y, rx, ry;
            public Ring(float z, float y, float rx, float ry)
            {
                this.z = z;
                this.y = y;
                this.rx = rx;
                this.ry = ry;
            }
        }

        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (Cache.TryGetValue(key, out var m) && m) return m;
            m = make();
            m.name = "Beast_" + key;
            Cache[key] = m;
            return m;
        }

        /// <summary>
        /// 단면들을 z 순서로 이어 붙인 매끈한 관. 양 끝은 한 점으로 오므린다 (첫·끝 단면에서 조금 더 나가서).
        /// 이음매 없이 둘레를 한 바퀴 돌리므로 그림자 면이 부드럽다
        /// </summary>
        public static Mesh Loft(string key, IList<Ring> rings, int sides = 14) => Cached(key, () =>
        {
            int n = rings.Count;
            var v = new List<Vector3>(n * sides + 2);
            var t = new List<int>(n * sides * 6 + sides * 6);
            for (int i = 0; i < n; i++)
            {
                var r = rings[i];
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    v.Add(new Vector3(Mathf.Cos(a) * r.rx, r.y + Mathf.Sin(a) * r.ry, r.z));
                }
            }
            var first = rings[0];
            var last = rings[n - 1];
            float capIn = Mathf.Min(first.rx, first.ry) * 0.55f;
            float capOut = Mathf.Min(last.rx, last.ry) * 0.55f;
            int p0 = v.Count;
            v.Add(new Vector3(0f, first.y, first.z - capIn));
            int p1 = v.Count;
            v.Add(new Vector3(0f, last.y, last.z + capOut));
            for (int i = 0; i + 1 < n; i++)
                for (int j = 0; j < sides; j++)
                {
                    int jn = (j + 1) % sides;
                    int a = i * sides + j, b = i * sides + jn, c = (i + 1) * sides + j, d = (i + 1) * sides + jn;
                    t.Add(a); t.Add(b); t.Add(c);
                    t.Add(b); t.Add(d); t.Add(c);
                }
            int lastRow = (n - 1) * sides;
            for (int j = 0; j < sides; j++)
            {
                int jn = (j + 1) % sides;
                t.Add(p0); t.Add(jn); t.Add(j);
                t.Add(p1); t.Add(lastRow + j); t.Add(lastRow + jn);
            }
            var mesh = new Mesh();
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        });

        /// <summary>
        /// 알 모양 몸통 (길이 2, 가운데 굵기 1). front가 클수록 앞쪽이 통통하고 뒤가 가늘다.
        /// sag &gt; 0이면 배가 아래로 처진다
        /// </summary>
        public static Mesh Egg(float front = 0f, float sag = 0f)
        {
            string key = $"Egg_{front:0.00}_{sag:0.00}";
            if (Cache.TryGetValue(key, out var hit) && hit) return hit;
            var rings = new List<Ring>();
            const int Steps = 11;
            for (int i = 0; i <= Steps; i++)
            {
                float u = i / (float)Steps;           // 0 = 뒤, 1 = 앞
                float z = Mathf.Lerp(-1f, 1f, u);
                float r = Mathf.Sqrt(Mathf.Max(0.0004f, 1f - z * z));
                r *= 1f + front * z * 0.35f;           // 앞으로 갈수록 굵게 (또는 가늘게)
                float y = -sag * Mathf.Sin(u * Mathf.PI) * 0.18f;
                rings.Add(new Ring(z, y, r * 0.5f, r * 0.5f * (1f + sag * 0.1f)));
            }
            return Loft(key, rings, 16);
        }

        /// <summary>
        /// 끝이 가늘어지며 휘는 뿔·꼬리·다리 (길이 1, 밑동 굵기 base, 끝 굵기 tip). bend: 끝이 위(+)로 휘는 정도
        /// </summary>
        public static Mesh Taper(float baseR, float tipR, float bend, int steps = 8)
        {
            string key = $"Taper_{baseR:0.000}_{tipR:0.000}_{bend:0.00}_{steps}";
            if (Cache.TryGetValue(key, out var hit) && hit) return hit;
            var rings = new List<Ring>();
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                // 밑동은 살짝 부풀었다 가늘어진다
                float r = Mathf.Lerp(baseR, tipR, u * u * (3f - 2f * u)) * (1f + 0.18f * Mathf.Sin(u * Mathf.PI));
                rings.Add(new Ring(u, bend * u * u, r, r));
            }
            return Loft(key, rings, 10);
        }

        /// <summary>
        /// 몸통이 휘어지는 긴 관 (뱀·도롱뇽·잠자리 배): 길이 1을 따라 굵기 profile, 높이 curve를 고른다
        /// </summary>
        public static Mesh Tube(string key, System.Func<float, float> radius, System.Func<float, float> height, float flatten = 1f, int steps = 18)
        {
            if (Cache.TryGetValue(key, out var hit) && hit) return hit;
            var rings = new List<Ring>();
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float r = Mathf.Max(0.004f, radius(u));
                rings.Add(new Ring(u, height(u), r, r * flatten));
            }
            return Loft(key, rings, 14);
        }

        // ───────── 날개 ─────────

        /// <summary>
        /// 테두리(x = 바깥쪽, z = 앞) 안을 채운 얇은 날개 판. 위아래 두 면이 따로 있어 어느 쪽에서도 보인다.
        /// 바깥으로 갈수록 살짝 위로 휘고(camber), 날개 뿌리(x = 0)가 몸에 붙는다. side = +1 오른쪽, -1 왼쪽
        /// </summary>
        static Mesh Sheet(string key, IList<Vector2> outline, Vector2 center, float camber, float thick)
        {
            return Cached(key, () =>
            {
                int n = outline.Count;
                float span = 0.001f;
                foreach (var o in outline) span = Mathf.Max(span, Mathf.Abs(o.x));
                Vector3 P(Vector2 q, float side)
                {
                    float k = Mathf.Abs(q.x) / span;
                    return new Vector3(q.x, Mathf.Sin(k * Mathf.PI * 0.9f) * camber * span + side * thick * (1f - k * 0.7f), q.y);
                }
                var v = new List<Vector3>();
                var t = new List<int>();
                // 윗면: 가운데 + 테두리
                v.Add(P(center, 1f));
                for (int i = 0; i < n; i++) v.Add(P(outline[i], 1f));
                // 아랫면
                v.Add(P(center, -1f));
                for (int i = 0; i < n; i++) v.Add(P(outline[i], -1f));
                int top = 0, bot = n + 1;
                // 테두리 순서(시계/반시계)에 상관없이 윗면이 위를 보게 맞춘다
                var a0 = P(outline[0], 1f) - P(center, 1f);
                var a1 = P(outline[1], 1f) - P(center, 1f);
                bool flip = Vector3.Cross(a0, a1).y < 0f;
                for (int i = 0; i < n; i++)
                {
                    int i0 = 1 + i, i1 = 1 + (i + 1) % n;
                    if (!flip) { t.Add(top); t.Add(i0); t.Add(i1); }
                    else { t.Add(top); t.Add(i1); t.Add(i0); }
                    if (!flip) { t.Add(bot); t.Add(bot + i1); t.Add(bot + i0); }
                    else { t.Add(bot); t.Add(bot + i0); t.Add(bot + i1); }
                    // 가장자리 두께
                    int u0 = top + i0, u1 = top + i1, d0 = bot + i0, d1 = bot + i1;
                    if (!flip) { t.Add(u0); t.Add(d0); t.Add(u1); t.Add(u1); t.Add(d0); t.Add(d1); }
                    else { t.Add(u0); t.Add(u1); t.Add(d0); t.Add(u1); t.Add(d1); t.Add(d0); }
                }
                var mesh = new Mesh();
                mesh.SetVertices(v);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        /// <summary>
        /// 박쥐 막 날개 (오른쪽, 길이 span): 손가락 뼈 끝마다 뾰족하고 그 사이 막이 안쪽으로 둥글게 파인다
        /// </summary>
        public static Mesh BatWing(float span, float chord)
        {
            var o = new List<Vector2>();
            // 앞전: 뿌리 → 손목 → 날개 끝 (앞으로 살짝 굽는다)
            o.Add(new Vector2(0f, chord * 0.3f));
            o.Add(new Vector2(span * 0.22f, chord * 0.42f));
            o.Add(new Vector2(span * 0.45f, chord * 0.48f));
            o.Add(new Vector2(span * 0.72f, chord * 0.3f));
            o.Add(new Vector2(span, chord * 0.05f));
            // 뒷전: 손가락 끝 사이로 둥글게 파인 막
            Vector2[] tips =
            {
                new Vector2(span, chord * 0.05f), new Vector2(span * 0.78f, -chord * 0.55f),
                new Vector2(span * 0.5f, -chord * 0.8f), new Vector2(span * 0.18f, -chord * 0.72f), new Vector2(0f, -chord * 0.55f)
            };
            for (int i = 0; i + 1 < tips.Length; i++)
            {
                var a = tips[i];
                var b = tips[i + 1];
                for (int k = 1; k <= 4; k++)
                {
                    float u = k / 5f;
                    var mid = Vector2.Lerp(a, b, u);
                    // 막이 뿌리 쪽으로 오목하게 파인다
                    var inward = (new Vector2(span * 0.35f, -chord * 0.1f) - mid).normalized;
                    o.Add(mid + inward * (Mathf.Sin(u * Mathf.PI) * (b - a).magnitude * 0.18f));
                }
                o.Add(b);
            }
            return Sheet($"BatWing_{span:0.00}_{chord:0.00}", o, new Vector2(span * 0.3f, -chord * 0.05f), 0.06f, 0.025f);
        }

        /// <summary>
        /// 깃털 날개 (오른쪽): 둥근 앞전과, 끝이 하나하나 갈라진 칼깃이 늘어선 뒷전
        /// </summary>
        public static Mesh FeatherWing(float span, float chord, int feathers = 9)
        {
            var o = new List<Vector2>();
            int lead = 10;
            for (int i = 0; i <= lead; i++)
            {
                float u = i / (float)lead;
                // 앞전: 뿌리에서 둥글게 부풀어 끝으로 모인다
                o.Add(new Vector2(span * u, chord * (0.35f + 0.25f * Mathf.Sin(u * Mathf.PI * 0.85f)) * (1f - u * 0.55f)));
            }
            // 날개 끝을 돌아 뒷전으로: 깃마다 끝이 둥글고 사이가 살짝 파인다
            for (int f = 0; f < feathers; f++)
            {
                float u0 = 1f - f / (float)feathers, u1 = 1f - (f + 1f) / feathers;
                float len = Mathf.Lerp(0.55f, 0.9f, Mathf.Sin((1f - (u0 + u1) * 0.5f) * Mathf.PI * 0.8f));
                var tip = new Vector2(span * Mathf.Lerp(u0, u1, 0.35f) + span * 0.04f, -chord * len);
                var notch = new Vector2(span * u1, -chord * len * 0.72f);
                o.Add(tip);
                o.Add(notch);
            }
            o.Add(new Vector2(0f, -chord * 0.45f));
            return Sheet($"Feather_{span:0.00}_{chord:0.00}_{feathers}", o, new Vector2(span * 0.35f, 0f), 0.08f, 0.03f);
        }

        /// <summary>곤충 날개 (오른쪽): 뿌리가 좁고 끝이 둥근 길쭉한 잎 모양</summary>
        public static Mesh InsectWing(float span, float chord)
        {
            var o = new List<Vector2>();
            const int Steps = 22;
            for (int i = 0; i < Steps; i++)
            {
                float a = i * Mathf.PI * 2f / Steps;
                float x = (1f - Mathf.Cos(a)) * 0.5f;           // 0 → 1 → 0
                float w = Mathf.Sin(a) * chord * 0.5f * Mathf.Lerp(0.35f, 1f, Mathf.Sqrt(x));
                o.Add(new Vector2(x * span, w - chord * 0.08f * x));
            }
            return Sheet($"Insect_{span:0.00}_{chord:0.00}", o, new Vector2(span * 0.45f, -chord * 0.04f), 0.03f, 0.012f);
        }

        /// <summary>등지느러미·볏 (세로로 선 판): 앞이 높고 뒤로 물결치며 낮아진다. 길이 1, 높이 h</summary>
        public static Mesh Fin(float h, int waves = 4)
        {
            var o = new List<Vector2>();
            const int Steps = 24;
            o.Add(new Vector2(0f, 0f));
            for (int i = 0; i <= Steps; i++)
            {
                float u = i / (float)Steps;
                float top = h * (1f - u * 0.6f) * (0.75f + 0.25f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * waves)));
                o.Add(new Vector2(top, u));
            }
            o.Add(new Vector2(0f, 1f));
            // x = 높이 방향: 쓸 때 z축으로 90도 돌려 세운다
            return Sheet($"Fin_{h:0.00}_{waves}", o, new Vector2(h * 0.3f, 0.5f), 0f, 0.02f);
        }
    }
}
