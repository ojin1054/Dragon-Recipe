using System.Collections.Generic;
using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>
    /// 네임드 거처(R-402)를 한 덩어리 메시로 쌓는 도구. 바위 덩이·휘는 관(가지·뼈·뿌리·아치)·회전체(기둥·탑·둥지 그릇)를
    /// 노이즈로 다듬어 이어 붙이고, 재질마다 색 묶음(서브메시)을 나눈다. 부품마다 꼭짓점을 따로 두고 법선을 부드럽게 모아
    /// 윤곽이 각지지 않는다. 위를 보는 면은 따로 고른 재질(이끼·풀)로 칠할 수 있다.
    /// 좌표는 거처 가운데(땅) 기준 미터.
    /// </summary>
    public class LairMesh
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<List<int>> _tris = new List<List<int>>();
        readonly List<Material> _mats = new List<Material>();
        readonly Dictionary<Material, int> _slotOf = new Dictionary<Material, int>();

        public int VertexCount => _v.Count;

        int Slot(Material m)
        {
            if (_slotOf.TryGetValue(m, out int s)) return s;
            s = _mats.Count;
            _mats.Add(m);
            _tris.Add(new List<int>());
            return _slotOf[m] = s;
        }

        readonly struct Pending
        {
            public readonly int a, b, c;
            public readonly Material side, top;
            public readonly float topFrom;
            public Pending(int a, int b, int c, Material side, Material top, float topFrom)
            {
                this.a = a; this.b = b; this.c = c; this.side = side; this.top = top; this.topFrom = topFrom;
            }
        }

        readonly List<Pending> _pending = new List<Pending>();

        /// <summary>부품의 삼각형을 모아 둔다 (부품이 끝나면 Commit이 바깥 방향을 맞춰 넣는다)</summary>
        void Tri(int a, int b, int c, Material side, Material top, float topFrom) => _pending.Add(new Pending(a, b, c, side, top, topFrom));

        /// <summary>
        /// 모아 둔 부품 삼각형을 넣는다. 닫힌 부품은 부피 부호로, 열린 판은 outward 쪽을 보게 감는 방향을 맞춘다
        /// (법선 = Cross(b - a, c - a)가 바깥). 그다음 위를 보는 면은 top 재질로 (노이즈로 경계를 흔들어 얼룩지게)
        /// </summary>
        void Commit(Vector3? outward = null)
        {
            float sign = 0f;
            foreach (var t in _pending)
            {
                Vector3 pa = _v[t.a], pb = _v[t.b], pc = _v[t.c];
                sign += outward.HasValue ? Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), outward.Value) : Vector3.Dot(pa, Vector3.Cross(pb, pc));
            }
            bool flip = sign < 0f;
            foreach (var t in _pending)
            {
                int a = t.a, b = flip ? t.c : t.b, c = flip ? t.b : t.c;
                var slot = t.side;
                if (t.top != null)
                {
                    Vector3 pa = _v[a], pb = _v[b], pc = _v[c];
                    var n = Vector3.Cross(pb - pa, pc - pa);
                    if (n.sqrMagnitude > 1e-10f)
                    {
                        float wob = RockMesh.Noise((pa + pb + pc) * (0.35f / 3f)) * 0.25f;
                        if (n.normalized.y > t.topFrom + wob) slot = t.top;
                    }
                }
                var list = _tris[Slot(slot)];
                list.Add(a); list.Add(b); list.Add(c);
            }
            _pending.Clear();
        }

        // ───────── 바위 덩이 ─────────

        /// <summary>
        /// 노이즈로 다듬은 둥근 덩이. radii = 반지름(x, y, z), rough = 울퉁불퉁한 정도, flatY = 이 높이 아래는 눌러 평평하게(땅에 앉게)
        /// </summary>
        public void Lump(Vector3 center, Vector3 radii, Quaternion rot, int seed, float rough, Material side, Material top = null,
            float topFrom = 0.45f, float? flatY = null, float freq = 1.6f, int segments = 0, int rings = 0)
        {
            float big = Mathf.Max(radii.x, Mathf.Max(radii.y, radii.z));
            if (segments <= 0) segments = big > 8f ? 48 : big > 3f ? 34 : 20;
            if (rings <= 0) rings = segments / 2 + 2;
            var off = new Vector3(seed * 0.731f, seed * 1.37f, seed * 0.419f);
            int start = _v.Count;
            // 남북극 꼭짓점 + 위도 고리 (이음매 없이 둘레를 감는다)
            for (int i = 1; i < rings; i++)
            {
                float lat = Mathf.PI * i / rings;
                for (int j = 0; j < segments; j++)
                {
                    float lon = j * Mathf.PI * 2f / segments;
                    var d = new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                    _v.Add(Place(d));
                }
            }
            int north = _v.Count; _v.Add(Place(Vector3.up));
            int south = _v.Count; _v.Add(Place(Vector3.down));

            Vector3 Place(Vector3 d)
            {
                float r = 1f + rough * RockMesh.Fbm(d * freq + off, 4) + rough * 0.3f * RockMesh.Noise(d * freq * 3.1f + off);
                var p = center + rot * Vector3.Scale(d * r, radii);
                if (flatY.HasValue && p.y < flatY.Value) p.y = flatY.Value;
                return p;
            }

            for (int i = 0; i < rings - 2; i++)
                for (int j = 0; j < segments; j++)
                {
                    int jn = (j + 1) % segments;
                    int a = start + i * segments + j, b = start + i * segments + jn;
                    int c = a + segments, e = b + segments;
                    Tri(a, b, c, side, top, topFrom);
                    Tri(b, e, c, side, top, topFrom);
                }
            int last = start + (rings - 2) * segments;
            for (int j = 0; j < segments; j++)
            {
                int jn = (j + 1) % segments;
                Tri(north, start + jn, start + j, side, top, topFrom);
                Tri(south, last + j, last + jn, side, top, topFrom);
            }
            Commit();
        }

        // ───────── 휘는 관 ─────────

        /// <summary>
        /// 경로를 따라 굵기가 바뀌는 매끈한 관 (가지·뿌리·뼈·아치·돌 고리). 둘레 틀은 경로를 따라 비틀림 없이 옮겨 간다.
        /// closed면 경로 끝이 처음과 이어진 고리
        /// </summary>
        public void Sweep(IList<Vector3> path, IList<float> radius, int sides, Material side, Material top = null, float topFrom = 0.5f,
            float rough = 0f, int seed = 0, float freq = 0.6f, bool closed = false)
        {
            int n = path.Count;
            if (n < 2) return;
            var off = new Vector3(seed * 1.17f, seed * 0.53f, seed * 2.03f);
            int start = _v.Count;
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = closed ? path[(i - 1 + n) % n] : path[Mathf.Max(0, i - 1)];
                Vector3 next = closed ? path[(i + 1) % n] : path[Mathf.Min(n - 1, i + 1)];
                var tan = (next - prev).normalized;
                if (i == 0)
                {
                    var helper = Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right;
                    normal = Vector3.Cross(tan, helper).normalized;
                }
                normal = (normal - Vector3.Dot(normal, tan) * tan).normalized;
                var bin = Vector3.Cross(tan, normal);
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    var dir = normal * Mathf.Cos(a) + bin * Mathf.Sin(a);
                    float r = radius[i];
                    var p = path[i] + dir * r;
                    if (rough > 0f) p += dir * (r * rough * RockMesh.Fbm(p * freq + off, 3));
                    _v.Add(p);
                }
            }
            int rows = closed ? n : n - 1;
            for (int i = 0; i < rows; i++)
            {
                int i1 = (i + 1) % n;
                for (int j = 0; j < sides; j++)
                {
                    int jn = (j + 1) % sides;
                    int a = start + i * sides + j, b = start + i * sides + jn, c = start + i1 * sides + j, d = start + i1 * sides + jn;
                    Tri(a, c, b, side, top, topFrom);
                    Tri(b, c, d, side, top, topFrom);
                }
            }
            if (closed)
            {
                Commit();
                return;
            }
            int c0 = _v.Count; _v.Add(path[0] - (path[1] - path[0]).normalized * radius[0] * 0.4f);
            int c1 = _v.Count; _v.Add(path[n - 1] + (path[n - 1] - path[n - 2]).normalized * radius[n - 1] * 0.4f);
            int lastRow = start + (n - 1) * sides;
            for (int j = 0; j < sides; j++)
            {
                int jn = (j + 1) % sides;
                Tri(c0, start + j, start + jn, side, top, topFrom);
                Tri(c1, lastRow + jn, lastRow + j, side, top, topFrom);
            }
            Commit();
        }

        /// <summary>끝이 가늘어지는 관을 두 점 사이 2차 곡선(가운데가 bulge만큼 휜다)으로 놓는다</summary>
        public void Curve(Vector3 from, Vector3 to, Vector3 bulge, float r0, float r1, int sides, Material side, Material top = null,
            int steps = 14, float rough = 0f, int seed = 0, float knobs = 0f)
        {
            var path = new Vector3[steps + 1];
            var rad = new float[steps + 1];
            var mid = (from + to) * 0.5f + bulge;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                path[i] = (1 - u) * (1 - u) * from + 2f * u * (1 - u) * mid + u * u * to;
                rad[i] = Mathf.Lerp(r0, r1, u);
                if (knobs > 0f) // 뼈: 양 끝 마디가 불룩하다
                    rad[i] *= 1f + knobs * (Mathf.Exp(-u * u / 0.006f) + Mathf.Exp(-(1 - u) * (1 - u) / 0.006f));
            }
            Sweep(path, rad, sides, side, top, 0.5f, rough, seed);
        }

        // ───────── 회전체 ─────────

        /// <summary>
        /// (반지름, 높이) 단면을 돌린 몸체 (기둥·탑·그루터기·둥지 그릇). squarish &gt; 0이면 모서리가 둥근 네모 단면.
        /// rough는 둘레로 울퉁불퉁하게, lean은 높이에 따라 옆으로 기우는 정도
        /// </summary>
        public void Lathe(IList<Vector2> profile, Vector3 center, Quaternion rot, int sides, Material side, Material top = null, float topFrom = 0.55f,
            float rough = 0f, int seed = 0, float freq = 0.5f, float squarish = 0f, Vector3 lean = default)
        {
            int n = profile.Count;
            var off = new Vector3(seed * 0.91f, seed * 0.37f, seed * 1.53f);
            int start = _v.Count;
            float pw = 2f / (2f + squarish * 8f);
            for (int i = 0; i < n; i++)
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    if (squarish > 0f)
                    {
                        ca = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), pw);
                        sa = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), pw);
                    }
                    float r = profile[i].x, y = profile[i].y;
                    var p = new Vector3(ca * r, y, sa * r);
                    if (rough > 0f) p += new Vector3(ca, 0f, sa) * (r * rough * RockMesh.Fbm(p * freq + off, 4));
                    p += lean * y;
                    _v.Add(center + rot * p);
                }
            for (int i = 0; i + 1 < n; i++)
                for (int j = 0; j < sides; j++)
                {
                    int jn = (j + 1) % sides;
                    int a = start + i * sides + j, b = start + i * sides + jn, c = a + sides, d = b + sides;
                    Tri(a, c, b, side, top, topFrom);
                    Tri(b, c, d, side, top, topFrom);
                }
            int c0 = _v.Count; _v.Add(center + rot * (new Vector3(0f, profile[0].y, 0f) + lean * profile[0].y));
            int c1 = _v.Count; _v.Add(center + rot * (new Vector3(0f, profile[n - 1].y, 0f) + lean * profile[n - 1].y));
            int lastRow = start + (n - 1) * sides;
            for (int j = 0; j < sides; j++)
            {
                int jn = (j + 1) % sides;
                Tri(c0, start + j, start + jn, side, top, topFrom);
                Tri(c1, lastRow + jn, lastRow + j, side, top, topFrom);
            }
            Commit();
        }

        /// <summary>최근 넣은 꼭짓점들 가운데 높이 y0 위의 것을 옮긴다 (무너진 탑 윗면처럼 들쭉날쭉하게)</summary>
        public void Bend(int fromVertex, System.Func<Vector3, Vector3> f)
        {
            for (int i = fromVertex; i < _v.Count; i++) _v[i] = f(_v[i]);
        }

        // ───────── 자주 쓰는 묶음 ─────────

        /// <summary>
        /// 가지를 엮은 둥지: 안쪽 깔개 그릇 + 테두리를 따라 휘어 감기는 가지들. R = 반지름, height = 테두리 높이
        /// </summary>
        public void TwigNest(Vector3 c, float R, float height, int seed, Material twig, Material twigDark, Material lining, int twigs = 70, float thick = 0.12f)
        {
            var prof = new[]
            {
                new Vector2(R * 0.05f, 0.05f), new Vector2(R * 0.55f, 0.15f), new Vector2(R * 0.85f, height * 0.45f), new Vector2(R * 0.98f, height * 0.8f),
                new Vector2(R * 0.9f, height * 0.88f), new Vector2(R * 0.6f, height * 0.42f), new Vector2(R * 0.05f, height * 0.32f)
            };
            Lathe(prof, c, Quaternion.identity, 40, lining, null, 1f, 0.06f, seed, 1.5f);
            var rng = new System.Random(seed);
            float Rn() => (float)rng.NextDouble();
            var path = new Vector3[12];
            var rad = new float[12];
            for (int k = 0; k < twigs; k++)
            {
                float a0 = Rn() * Mathf.PI * 2f, span = 0.6f + Rn() * 1.2f;
                float rr = R * (0.85f + Rn() * 0.25f), yb = height * (0.15f + Rn() * 0.75f), tilt = (Rn() - 0.5f) * 0.9f;
                float tk = thick * (0.6f + Rn() * 0.8f);
                for (int i = 0; i < path.Length; i++)
                {
                    float u = i / (float)(path.Length - 1);
                    float a = a0 + span * u;
                    float r = rr + Mathf.Sin(u * 3f + k) * 0.12f;
                    path[i] = c + new Vector3(Mathf.Cos(a) * r, yb + tilt * (u - 0.5f) * height + Mathf.Sin(u * Mathf.PI) * 0.15f, Mathf.Sin(a) * r);
                    rad[i] = tk * (1f - 0.6f * Mathf.Abs(u - 0.4f));
                }
                Sweep(path, rad, 6, k % 3 == 0 ? twigDark : twig);
            }
        }

        /// <summary>
        /// 가는 가지가 갈라지는 메마른 나무 (돌이 된 숲): 휘는 줄기, 땅으로 퍼지는 뿌리, 위로 뻗는 가지와 잔가지
        /// </summary>
        public Vector3 DeadTree(Vector3 basePos, float height, float trunkR, float bend, int seed, Material bark, Material barkTop = null, int branches = 5)
        {
            var rng = new System.Random(seed);
            float Rn() => (float)rng.NextDouble();
            const int steps = 16;
            var path = new Vector3[steps + 1];
            var rad = new float[steps + 1];
            float bx = (Rn() - 0.5f) * 2f, bz = (Rn() - 0.5f) * 2f;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                path[i] = basePos + new Vector3(Mathf.Sin(u * 2.2f) * bend * bx, u * height, Mathf.Sin(u * 1.7f) * bend * bz);
                rad[i] = trunkR * (1f - 0.7f * u) * (1f + 0.6f * Mathf.Exp(-u * 14f));
            }
            Sweep(path, rad, 12, bark, barkTop, 0.6f, 0.12f, seed, 0.8f);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + Rn();
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Curve(basePos + Vector3.up * 1.0f, basePos + d * trunkR * 2.6f + Vector3.down * 0.3f, d * trunkR * 0.4f + Vector3.up * 0.4f,
                    trunkR * 0.45f, 0.08f, 8, bark, barkTop, 10);
            }
            for (int k = 0; k < branches; k++)
            {
                float h0 = 0.45f + 0.5f * k / Mathf.Max(1, branches - 1);
                var o = path[Mathf.RoundToInt(h0 * steps)];
                float a = k * 2.4f + Rn();
                var d = new Vector3(Mathf.Cos(a), 0.55f + Rn() * 0.5f, Mathf.Sin(a)).normalized;
                float len = height * (0.3f + Rn() * 0.18f) * (1.1f - h0 * 0.5f);
                var tip = o + d * len;
                Curve(o, tip, Vector3.down * len * 0.08f, trunkR * 0.4f * (1.1f - h0), 0.05f, 7, bark, null, 10);
                for (int j = 0; j < 2; j++)
                {
                    var from = Vector3.Lerp(o, tip, 0.6f);
                    var d2 = (d + new Vector3(Rn() - 0.5f, 0.4f, Rn() - 0.5f)).normalized;
                    Curve(from, from + d2 * len * 0.4f, Vector3.zero, 0.11f, 0.03f, 5, bark, null, 6);
                }
            }
            return path[steps];
        }

        /// <summary>뾰족 아치 창·굴 입구 같은 어두운 판: 아래는 곧고 위는 둥글게(pointed면 두 호가 만나 뾰족하게) 닫힌다. 벽 바깥(+z)을 본다</summary>
        public void Opening(Vector3 c, Quaternion rot, float w, float h, bool pointed, float depth, Material dark)
        {
            var outline = new List<Vector2>();
            float half = w * 0.5f, spring = h - (pointed ? w * 0.95f : half);
            outline.Add(new Vector2(-half, 0f));
            outline.Add(new Vector2(half, 0f));
            const int arcSteps = 14;
            if (pointed)
            {
                // 오른쪽 벽 → 꼭대기: 왼쪽 벽 끝을 중심으로 한 호, 그 반대도 마찬가지
                float rr = w * 1.05f;
                for (int i = 0; i <= arcSteps; i++)
                {
                    float a = Mathf.Lerp(0f, Mathf.Acos((rr - half) / rr), i / (float)arcSteps);
                    outline.Add(new Vector2(half - rr + Mathf.Cos(a) * rr, spring + Mathf.Sin(a) * rr));
                }
                for (int i = arcSteps - 1; i >= 0; i--)
                {
                    float a = Mathf.Lerp(0f, Mathf.Acos((rr - half) / rr), i / (float)arcSteps);
                    outline.Add(new Vector2(-(half - rr + Mathf.Cos(a) * rr), spring + Mathf.Sin(a) * rr));
                }
            }
            else
            {
                for (int i = 0; i <= arcSteps * 2; i++)
                {
                    float a = Mathf.PI * i / (arcSteps * 2);
                    outline.Add(new Vector2(Mathf.Cos(a) * half, spring + Mathf.Sin(a) * half));
                }
            }
            // 앞판(안쪽으로 살짝 오목) + 두께
            int start = _v.Count;
            int n = outline.Count;
            foreach (var p in outline) _v.Add(c + rot * new Vector3(p.x, p.y, 0f));
            foreach (var p in outline) _v.Add(c + rot * new Vector3(p.x * 0.96f, p.y * 0.98f, -depth));
            int mid = _v.Count; _v.Add(c + rot * new Vector3(0f, h * 0.45f, -depth * 0.6f));
            for (int i = 0; i < n; i++)
            {
                int i1 = (i + 1) % n;
                Tri(mid, start + i1, start + i, dark, null, 1f);
                Tri(start + i, start + i1, start + n + i, dark, null, 1f);
                Tri(start + i1, start + n + i1, start + n + i, dark, null, 1f);
            }
            Commit(rot * Vector3.forward);
        }

        /// <summary>쌓은 것을 한 오브젝트로 만든다 (서브메시마다 재질 하나, 콜라이더 없음)</summary>
        public GameObject Finish(string name, Transform parent, bool shadows = true)
        {
            var groups = new List<int>();
            var tris = new List<int>();
            for (int s = 0; s < _tris.Count; s++)
            {
                tris.AddRange(_tris[s]);
                for (int i = 0; i < _tris[s].Count / 3; i++) groups.Add(s);
            }
            var mesh = RockMesh.Shade("Lair_" + name, _v, tris, _tris.Count, groups);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = _mats.ToArray();
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
