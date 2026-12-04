using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 꼬리·날개가 몸을 한 박자 늦게 따라오는 스프링 나무 (순수 계산 → 테스트 가능).
    /// 점마다 부모가 하나씩 있다 (꼬리는 한 줄, 날개는 손목에서 여러 갈래로 갈라진다).
    /// 부모가 없는 점(0번, 몸에 붙은 곳)은 늘 쉬는 자리에 둔다. 나머지 점은 관성으로 움직이며 쉬는 자리로 끌리고,
    /// 부모와의 거리는 그대로 지킨다. 뿌리에서 멀수록 덜 끌려(느슨해) 채찍처럼 늦게 따라온다.
    /// </summary>
    public class SpringTree
    {
        public readonly Vector3[] points;
        /// <summary>점마다 부모 번호 (뿌리는 -1). 부모는 늘 자기보다 앞 번호</summary>
        public readonly int[] parent;
        readonly Vector3[] _prev;
        readonly float[] _lengths;
        readonly float[] _reach; // 뿌리에서 얼마나 먼지 (0~1)
        /// <summary>늘 쉬는 자리에 두는 점 (부모가 없는 뿌리 말고도 몸에 고정할 점). null이면 뿌리만</summary>
        public bool[] pinned;

        bool Pinned(int i) => parent[i] < 0 || (pinned != null && pinned[i]);

        /// <summary>뿌리 쪽 끌림 (1/s). 클수록 빨리 제자리로</summary>
        public float rootStiffness = 18f;
        /// <summary>가장 먼 끝의 끌림 (1/s)</summary>
        public float tipStiffness = 6f;
        /// <summary>흔들림이 줄어드는 빠르기 (1/s)</summary>
        public float damping = 6f;
        /// <summary>
        /// 휘는 강성 (1/s, 한 줄 사슬만): 쉬는 자리에서 벗어난 만큼을 이웃 점과 고르게 맞춘다.
        /// 뱀처럼 몸 전체가 한 곡선으로 휘고, 이웃 마디끼리 반대로 꺾이는 잔 지그재그가 생기지 않는다. 0 = 없음
        /// </summary>
        public float bendStiffness;
        readonly bool _line;
        Vector3[] _offset;
        /// <summary>한 번에 계산하는 가장 긴 시간 (이보다 길면 나눠서)</summary>
        public const float MaxStep = 1f / 60f;

        public int Count => points.Length;

        public SpringTree(Vector3[] rest, int[] parents)
        {
            if (parents.Length != rest.Length) throw new System.ArgumentException("점과 부모 수가 다름");
            points = (Vector3[])rest.Clone();
            _prev = (Vector3[])rest.Clone();
            parent = (int[])parents.Clone();
            _lengths = new float[rest.Length];
            _reach = new float[rest.Length];
            var depth = new float[rest.Length];
            float max = 0f;
            for (int i = 0; i < rest.Length; i++)
            {
                int p = parent[i];
                if (p >= i) throw new System.ArgumentException("부모는 자기보다 앞 번호여야 함");
                if (p < 0) continue;
                _lengths[i] = Vector3.Distance(rest[p], rest[i]);
                depth[i] = depth[p] + _lengths[i];
                max = Mathf.Max(max, depth[i]);
            }
            _line = true;
            for (int i = 0; i < rest.Length; i++) if (parent[i] != i - 1) _line = false;
            // 첫 마디는 뿌리 끌림, 가장 먼 끝은 끝 끌림
            for (int i = 0; i < rest.Length; i++)
            {
                int p = parent[i];
                float start = p >= 0 ? depth[p] : 0f;
                _reach[i] = max > 1e-6f && p >= 0 ? Mathf.Clamp01(start / max * 1.25f) : 0f;
            }
        }

        public static int[] Line(int count)
        {
            var p = new int[count];
            for (int i = 0; i < count; i++) p[i] = i - 1;
            return p;
        }

        /// <summary>i번째 점의 끌림 (뿌리 → 끝으로 갈수록 약해짐)</summary>
        public float StiffnessAt(int i, float scale = 1f) => Mathf.Lerp(rootStiffness, tipStiffness, _reach[i]) * scale;

        /// <summary>순간이동했을 때 (처음, 다시 날기): 흔들림 없이 쉬는 자리로</summary>
        public void Snap(Vector3[] rest)
        {
            for (int i = 0; i < points.Length; i++) points[i] = _prev[i] = rest[i];
        }

        /// <summary>
        /// dt만큼 움직인다. <paramref name="rest"/>는 지금 몸 자세에서의 쉬는 자리,
        /// <paramref name="stiffnessScale"/>는 끌림 배율 (빠르게 날수록 꼬리가 곧게 펴지게 키운다).
        /// </summary>
        public void Step(Vector3[] rest, float dt, float stiffnessScale = 1f)
        {
            if (dt <= 0f) return;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / MaxStep), 1, 8);
            float h = dt / steps;
            float keep = Mathf.Exp(-damping * h);
            for (int s = 0; s < steps; s++)
            {
                for (int i = 0; i < points.Length; i++)
                {
                    if (Pinned(i))
                    {
                        points[i] = _prev[i] = rest[i];
                        continue;
                    }
                    var p = points[i];
                    var velocity = (p - _prev[i]) * keep;
                    _prev[i] = p;
                    p += velocity;
                    p += (rest[i] - p) * (1f - Mathf.Exp(-StiffnessAt(i, stiffnessScale) * h));
                    points[i] = p;
                }
                KeepLengths();
                if (bendStiffness > 0f && _line && points.Length > 2)
                {
                    Smooth(rest, 1f - Mathf.Exp(-bendStiffness * h));
                    KeepLengths();
                }
            }
        }

        /// <summary>
        /// 쉬는 자리에서 벗어난 양(흔들림)을 이웃과 고르게 편다. 쉬는 모양(물결·휨)은 그대로 두고 흔들림만 매끄럽게.
        /// 옮긴 만큼은 속도로 치지 않는다
        /// </summary>
        void Smooth(Vector3[] rest, float amount)
        {
            int n = points.Length;
            if (_offset == null || _offset.Length != n) _offset = new Vector3[n];
            for (int i = 0; i < n; i++) _offset[i] = points[i] - rest[i];
            for (int i = 1; i < n; i++)
            {
                if (Pinned(i)) continue;
                // 끝 점은 바로 앞 점만큼 (채찍 끝이 따로 놀지 않게)
                var want = i < n - 1 ? (_offset[i - 1] + _offset[i + 1]) * 0.5f : _offset[i - 1];
                var move = (want - _offset[i]) * amount;
                points[i] += move;
                _prev[i] += move;
            }
        }

        /// <summary>부모와의 거리를 지킨다 (뿌리부터 차례로)</summary>
        void KeepLengths()
        {
            for (int i = 0; i < points.Length; i++)
            {
                int pi = parent[i];
                if (Pinned(i)) continue;
                var d = points[i] - points[pi];
                float len = d.magnitude;
                if (len < 1e-6f) continue;
                var fixedPoint = points[pi] + d * (_lengths[i] / len);
                // 길이를 맞추며 옮긴 만큼은 속도로 치지 않는다 (몸이 끌고 간 것)
                _prev[i] += fixedPoint - points[i];
                points[i] = fixedPoint;
            }
        }

        public float LengthOf(int i) => _lengths[i];
    }

    /// <summary>한 줄로 이어진 스프링 사슬 (꼬리)</summary>
    public class SpringChain : SpringTree
    {
        public SpringChain(Vector3[] rest) : base(rest, Line(rest.Length)) { }
    }

    /// <summary>꼬리·날개 메시를 뼈에 붙이는 규칙 (순수 계산)</summary>
    public static class SoftSkin
    {
        /// <summary>
        /// 가중치에 <paramref name="anchorIndex"/> 뼈를 <paramref name="anchor"/>(0~1)만큼 섞는다.
        /// 다른 뼈들은 그만큼 줄이고, 네 칸이 다 차 있으면 가장 작은 것을 내준다
        /// </summary>
        public static BoneWeight WithAnchor(BoneWeight w, int anchorIndex, float anchor)
        {
            anchor = Mathf.Clamp01(anchor);
            if (anchor <= 0f) return w;
            var idx = new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 };
            var wt = new[] { w.weight0, w.weight1, w.weight2, w.weight3 };
            int slot = 0;
            for (int k = 1; k < 4; k++) if (wt[k] < wt[slot]) slot = k;
            wt[slot] = 0f;
            float sum = wt[0] + wt[1] + wt[2] + wt[3];
            for (int k = 0; k < 4; k++) wt[k] = sum > 0f ? wt[k] / sum * (1f - anchor) : 0f;
            idx[slot] = anchorIndex;
            wt[slot] = sum > 0f ? anchor : 1f;
            return new BoneWeight
            {
                boneIndex0 = idx[0], weight0 = wt[0], boneIndex1 = idx[1], weight1 = wt[1],
                boneIndex2 = idx[2], weight2 = wt[2], boneIndex3 = idx[3], weight3 = wt[3],
            };
        }

        /// <summary>
        /// 고르게 늘어선 점들(0번 = 뿌리)을 3차 곡선 하나로 맞춘다 (최소제곱). 뿌리는 거의 그대로 둔다.
        /// 들쭉날쭉한 단면 가운데를 매끄러운 한 곡선으로 바꿔 뼈대가 뱀처럼 이어지게 한다
        /// </summary>
        public static Vector3[] SmoothCurve(Vector3[] pts, float rootWeight = 50f)
        {
            int n = pts.Length;
            var result = (Vector3[])pts.Clone();
            if (n < 5) return result;
            var a = new double[4, 5];
            var rhs = new double[3][];
            for (int axis = 0; axis < 3; axis++) rhs[axis] = new double[4];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)(n - 1), w = i == 0 ? rootWeight : 1.0;
                var b = new[] { 1.0, t, t * t, t * t * t };
                for (int r = 0; r < 4; r++)
                {
                    for (int c = 0; c < 4; c++) a[r, c] += w * b[r] * b[c];
                    for (int axis = 0; axis < 3; axis++) rhs[axis][r] += w * b[r] * pts[i][axis];
                }
            }
            for (int axis = 0; axis < 3; axis++)
            {
                var m = new double[4, 5];
                for (int r = 0; r < 4; r++)
                {
                    for (int c = 0; c < 4; c++) m[r, c] = a[r, c];
                    m[r, 4] = rhs[axis][r];
                }
                // 가우스 소거 (4×4)
                for (int col = 0; col < 4; col++)
                {
                    int piv = col;
                    for (int r = col + 1; r < 4; r++) if (System.Math.Abs(m[r, col]) > System.Math.Abs(m[piv, col])) piv = r;
                    if (System.Math.Abs(m[piv, col]) < 1e-12) return result;
                    for (int c = 0; c < 5; c++) { var tmp = m[col, c]; m[col, c] = m[piv, c]; m[piv, c] = tmp; }
                    for (int r = 0; r < 4; r++)
                    {
                        if (r == col) continue;
                        double f = m[r, col] / m[col, col];
                        for (int c = col; c < 5; c++) m[r, c] -= f * m[col, c];
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    double t = i / (double)(n - 1);
                    double v = m[0, 4] / m[0, 0] + m[1, 4] / m[1, 1] * t + m[2, 4] / m[2, 2] * t * t + m[3, 4] / m[3, 3] * t * t * t;
                    var p = result[i];
                    p[axis] = (float)v;
                    result[i] = p;
                }
            }
            return result;
        }

        /// <summary>
        /// 뿌리에서 s만큼 떨어진 점의 뼈 가중치. 뼈 j는 s = j·L/bones 자리에 있고, 이웃한 두 뼈 사이를 부드럽게 섞는다.
        /// </summary>
        public static void Weights(float s, float length, int bones, out int i0, out float w0, out int i1, out float w1)
        {
            float seg = length / Mathf.Max(1, bones);
            float f = seg > 1e-6f ? Mathf.Max(0f, s) / seg : 0f;
            i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, bones - 1);
            if (i0 >= bones - 1)
            {
                i1 = i0;
                w0 = 1f;
                w1 = 0f;
                return;
            }
            i1 = i0 + 1;
            float frac = Mathf.Clamp01(f - i0);
            w1 = frac * frac * (3f - 2f * frac); // 마디 사이를 부드럽게
            w0 = 1f - w1;
        }

        /// <summary>
        /// 점에서 가장 가까운 마디(선분) 네 개에 거리가 가까울수록 크게 가중치를 준다 (부채처럼 갈라진 날개용).
        /// 두 깃대 사이의 막은 양쪽을 섞어 따라가서, 깃대가 모이면 막도 같이 오므라든다.
        /// <paramref name="soft"/>: 이 거리 안에서는 거의 같은 무게로 섞는다 (경계를 부드럽게).
        /// </summary>
        public static BoneWeight Nearest(Vector2 p, Vector2[] from, Vector2[] to, float soft, float falloff = 4f)
        {
            int n = from.Length;
            var idx = new int[4] { 0, 0, 0, 0 };
            var w = new float[4];
            for (int k = 0; k < n; k++)
            {
                var ab = to[k] - from[k];
                float t = ab.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector2.Dot(p - from[k], ab) / ab.sqrMagnitude) : 0f;
                float d = Vector2.Distance(p, from[k] + ab * t);
                float wk = 1f / Mathf.Pow(d + Mathf.Max(1e-4f, soft), falloff);
                // 큰 순서로 넣는다
                for (int slot = 0; slot < 4; slot++)
                {
                    if (wk <= w[slot]) continue;
                    for (int m = 3; m > slot; m--)
                    {
                        w[m] = w[m - 1];
                        idx[m] = idx[m - 1];
                    }
                    w[slot] = wk;
                    idx[slot] = k;
                    break;
                }
            }
            float sum = w[0] + w[1] + w[2] + w[3];
            if (sum <= 0f) return new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            return new BoneWeight
            {
                boneIndex0 = idx[0], weight0 = w[0] / sum,
                boneIndex1 = idx[1], weight1 = w[1] / sum,
                boneIndex2 = idx[2], weight2 = w[2] / sum,
                boneIndex3 = idx[3], weight3 = w[3] / sum,
            };
        }

        /// <summary>
        /// 길이 방향으로 길쭉한 삼각형을 잘게 나눈다 (상자처럼 꼭짓점이 적은 메시도 휘게).
        /// 변마다 따로 정하므로 이웃한 삼각형이 같은 변을 똑같이 나눠 틈이 생기지 않는다.
        /// <paramref name="axis"/>: 메시 공간에서의 길이 방향 (길이 단위가 들어 있음: dot = 사슬 공간 길이)
        /// </summary>
        public static void Subdivide(System.Collections.Generic.List<Vector3> pos, System.Collections.Generic.List<Vector3> nrm,
            System.Collections.Generic.List<Vector2> uv, System.Collections.Generic.List<int> tris, Vector3 axis, float maxLength, int maxPasses = 6)
        {
            bool hasN = nrm != null && nrm.Count == pos.Count;
            bool hasUv = uv != null && uv.Count == pos.Count;
            for (int pass = 0; pass < maxPasses; pass++)
            {
                var mid = new System.Collections.Generic.Dictionary<long, int>();
                var outTris = new System.Collections.Generic.List<int>(tris.Count * 2);
                bool changed = false;

                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(key, out int m)) return m;
                    m = pos.Count;
                    pos.Add((pos[a] + pos[b]) * 0.5f);
                    if (hasN) nrm.Add((nrm[a] + nrm[b]).normalized);
                    if (hasUv) uv.Add((uv[a] + uv[b]) * 0.5f);
                    mid[key] = m;
                    return m;
                }

                bool Long(int a, int b) => Mathf.Abs(Vector3.Dot(pos[a] - pos[b], axis)) > maxLength;

                for (int t = 0; t < tris.Count; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    bool ab = Long(a, b), bc = Long(b, c), ca = Long(c, a);
                    int n = (ab ? 1 : 0) + (bc ? 1 : 0) + (ca ? 1 : 0);
                    if (n == 0)
                    {
                        outTris.Add(a); outTris.Add(b); outTris.Add(c);
                        continue;
                    }
                    changed = true;
                    if (n == 3)
                    {
                        int mab = Mid(a, b), mbc = Mid(b, c), mca = Mid(c, a);
                        Add(outTris, a, mab, mca); Add(outTris, mab, b, mbc); Add(outTris, mca, mbc, c); Add(outTris, mab, mbc, mca);
                        continue;
                    }
                    // 긴 변이 하나·둘: 돌려서 긴 변이 a-b(, b-c)가 되게 맞춘 뒤 나눈다
                    if (n == 1)
                    {
                        if (bc) { (a, b, c) = (b, c, a); }
                        else if (ca) { (a, b, c) = (c, a, b); }
                        int m = Mid(a, b);
                        Add(outTris, a, m, c); Add(outTris, m, b, c);
                    }
                    else
                    {
                        // 짧은 변이 c-a 자리에 오게 돌린다 → a-b, b-c가 길다
                        if (!ab) { (a, b, c) = (b, c, a); }
                        else if (!bc) { (a, b, c) = (c, a, b); }
                        int mab = Mid(a, b), mbc = Mid(b, c);
                        Add(outTris, a, mab, c); Add(outTris, mab, mbc, c); Add(outTris, mab, b, mbc);
                    }
                }
                tris.Clear();
                tris.AddRange(outTris);
                if (!changed) return;
            }
        }

        static void Add(System.Collections.Generic.List<int> t, int a, int b, int c)
        {
            t.Add(a); t.Add(b); t.Add(c);
        }
    }

    /// <summary>
    /// 새 날개를 본뜬 뼈대 (위에서 본 왼날개):
    /// <code>
    ///            손목(가장 앞)
    ///          ／  |  ＼  ＼
    ///   날개 끝    깃대 깃대  팔 ── 어깨(몸)
    /// </code>
    /// 어깨 → 팔꿈치 → 손목은 앞가장자리를 따라 앞으로 솟고, 손목에서 세 갈래로 갈라진다:
    /// 날개 끝으로 가는 긴 앞가장자리(첫째 깃), 비스듬히 뒤로 가는 깃대, 거의 곧장 뒤로 가는 깃대.
    /// 팔꿈치에서도 뒤로 깃대 하나(둘째 날개깃 자리)가 나간다: 접을 때 팔 뒤쪽 막이 아래팔을 따라 늘어지지 않고 뒤로 눕게.
    /// 날개 뿌리(몸에 붙는 선)를 따라 어깨에서 뒤로 고정 뼈가 하나 있다: 뿌리 쪽 막은 이 뼈를 따라 늘 몸에 붙어 있다.
    /// 앉으면 새처럼 Z자로 접는다: 위팔은 뒤로, 아래팔은 앞으로, 손목 너머 세 갈래는 부채를 오므리듯 모두 뒤로 겹친다.
    /// </summary>
    public static class BirdWing
    {
        /// <summary>점 번호</summary>
        public const int Shoulder = 0, Elbow = 1, Wrist = 2, LeadMid = 3, Tip = 4, OuterMid = 5, OuterEnd = 6, InnerMid = 7, InnerEnd = 8,
            ElbowMid = 9, ElbowEnd = 10, RootBack = 11;
        public const int PointCount = 12;
        public static readonly int[] Parents = { -1, Shoulder, Elbow, Wrist, LeadMid, Wrist, OuterMid, Wrist, InnerMid, Elbow, ElbowMid, Shoulder };

        /// <summary>몸에 고정된 점 (날개 뿌리를 따라 어깨에서 뒤로): 접어도 펴도 움직이지 않아 뿌리 쪽 막이 몸에서 떨어지지 않는다</summary>
        public static bool IsPinned(int i) => i == RootBack;

        /// <summary>
        /// 날개 메시 크기에 맞춘 뼈 자리 (부위 공간).
        /// <paramref name="side"/>: 바깥쪽 x 부호 (왼날개 -1, 오른날개 +1), <paramref name="span"/>: 뿌리에서 날개 끝까지,
        /// <paramref name="front"/>/<paramref name="back"/>: 앞·뒤 가장자리 z, <paramref name="tipZ"/>: 날개 끝의 z, <paramref name="y"/>: 높이.
        /// </summary>
        public static Vector3[] Layout(int side, float span, float front, float back, float tipZ, float y = 0f)
        {
            float c = Mathf.Max(0.05f, front - back);
            Vector3 P(float s, float z) => new Vector3(side * s * span, y, z);
            var p = new Vector3[PointCount];
            p[Shoulder] = new Vector3(0f, y, Mathf.Clamp(0f, back, front));
            p[Elbow] = P(0.2f, Mathf.Lerp(p[Shoulder].z, front, 0.6f));
            p[Wrist] = P(0.4f, front);
            p[LeadMid] = P(0.7f, front - 0.12f * c);
            p[Tip] = P(1f, tipZ);
            p[OuterMid] = P(0.57f, front - 0.5f * c);
            p[OuterEnd] = P(0.72f, back + 0.1f * c);
            p[InnerMid] = P(0.44f, front - 0.5f * c);
            p[InnerEnd] = P(0.47f, back);
            p[ElbowMid] = P(0.22f, front - 0.5f * c);
            p[ElbowEnd] = P(0.25f, back);
            p[RootBack] = new Vector3(0f, y, Mathf.Lerp(p[Shoulder].z, back, 0.9f));
            return p;
        }

        /// <summary>
        /// 비둘기처럼 접은 자세 (왼날개 기준, 부위 공간). 마디마다 (향하는 방향, 막의 뒷가장자리가 향하는 쪽).
        /// 날개를 몸 옆에 세로로 세워 붙인다: 앞가장자리가 위, 막은 아래로 늘어져 옆구리를 덮고, 깃 끝은 꼬리 위로 모인다.
        /// 위팔은 뒤·아래로, 아래팔은 앞으로 (Z자), 손목 너머 세 갈래는 뒤로 가되 부채처럼 조금씩 아래로 벌려 막이 눌리지 않게 한다.
        /// </summary>
        public static void DefaultFold(int i, out Vector3 direction, out Vector3 down)
        {
            down = new Vector3(0f, -1f, 0f);
            switch (i)
            {
                case Elbow: direction = new Vector3(-0.1f, -0.3f, -0.95f); down = new Vector3(0.15f, -1f, 0f); break; // 위팔: 몸에 붙여 뒤·아래로
                case Wrist: direction = new Vector3(-0.05f, 0.05f, 1f); break;                                          // 아래팔: 다시 앞으로 (Z자)
                case LeadMid: direction = new Vector3(0.08f, 0.02f, -1f); break;                                       // 첫째 깃: 맨 위
                case Tip: direction = new Vector3(0.16f, 0.04f, -1f); break;                                           // 끝은 꼬리 위로 모임
                case OuterMid: direction = new Vector3(0.06f, -0.08f, -1f); break;
                case OuterEnd: direction = new Vector3(0.1f, -0.05f, -1f); break;
                case InnerMid: direction = new Vector3(0.04f, -0.15f, -1f); break;
                case InnerEnd: direction = new Vector3(0.06f, -0.1f, -1f); break;
                case ElbowMid: direction = new Vector3(0.02f, -0.2f, -1f); break;                                      // 팔꿈치 깃대: 옆구리를 덮음
                default: direction = new Vector3(0.04f, -0.12f, -1f); break;
            }
        }

        /// <summary>
        /// 날갯짓할 때 마디 하나가 받는 회전 (부위 공간, 접은 자세 위에 더한다). 관절마다 따로 꺾어 이어 붙인다:
        /// 어깨 → 위팔, 팔꿈치 → 아래팔, 손목 → 손(첫째 깃), 손가락 → 날개 끝. 자식 마디는 부모 관절의 꺾임을 물려받는다.
        /// 위팔은 날갯짓 방향으로 앞서 가고 손은 반대쪽으로 늦게 따라와 손목에서 꺾인다:
        /// 내려칠 때(휘기 +)는 팔이 아래·손이 위로 꺾인 역ㅅ자(V), 올릴 때(휘기 −)는 팔이 위·손이 아래로 꺾인 ㅅ자(Λ).
        /// <paramref name="elbowBend"/>/<paramref name="wristBend"/>/<paramref name="tipBend"/>: 그 관절까지 전해진 휘는 각도(도, + = 끝이 위로).
        /// 끝 쪽일수록 늦게 전해 받아 날갯짓이 뿌리에서 끝으로 물결처럼 흘러간다.
        /// <paramref name="flex"/>(0~1): 올릴 때 관절을 접는 정도. 위팔은 뒤로, 아래팔은 앞으로, 손은 뒤로 접혀 날개 폭이 줄어든다
        /// (내려칠 때는 다시 활짝 편다).
        /// </summary>
        public static Quaternion FlapPose(int i, int side, float elbowBend, float wristBend, float tipBend, float flex, float elbowStroke = 0f)
            => FlapPose(i, side, elbowBend, wristBend, tipBend, flex, elbowStroke, FlapMix.One);

        /// <summary>
        /// 마디마다 날갯짓에 참여하는 정도 (0 = 그 관절은 고정, 1 = 기본, 2 = 두 배). 고정한 관절 너머 마디도
        /// 그 관절의 꺾임은 물려받지 않지만, 자기 관절의 꺾임은 그대로 받는다.
        /// </summary>
        public readonly struct FlapMix
        {
            public readonly float upperArm, forearm, hand, finger;
            public FlapMix(float upperArm, float forearm, float hand, float finger)
            {
                this.upperArm = upperArm; this.forearm = forearm; this.hand = hand; this.finger = finger;
            }
            public static FlapMix One => new FlapMix(1f, 1f, 1f, 1f);
        }

        /// <summary><see cref="FlapPose(int,int,float,float,float,float,float)"/>에 마디별 참여(<paramref name="mix"/>)를 곱한 것</summary>
        /// <summary>
        /// 날갯짓 막 뭉개짐 시안 (비교용, 고르면 나머지는 지운다). 0 = 지금,
        /// 1 = 부채 유지(올릴 때 접기를 줄이고 손목 꺾임을 막아 깃대가 늘 펼쳐져 있음),
        /// 2 = 손 통째로 접기(손목 너머 깃대가 한 덩어리로 같이 접혀 깃대끼리 모이지 않음, 손목 꺾임 제한),
        /// 3 = 고르게 휘기(한 관절에서 꺾지 않고 어깨에서 끝까지 활처럼 나눠 휘고, 접기는 관절마다 조금씩)
        /// </summary>
        public static int CrumpleDraft;

        public static Quaternion FlapPose(int i, int side, float elbowBend, float wristBend, float tipBend, float flex, float elbowStroke, FlapMix mix)
        {
            // 어깨 대신 팔꿈치에서 꺾는 날갯짓 (+ = 위로): 팔꿈치 너머 마디가 모두 같이 돈다
            float zx = i == Elbow || i == Shoulder || i == RootBack ? 0f : elbowStroke;
            // 관절마다 꺾는 비율 (위아래, 앞뒤 축 둘레, + = 위로). 위팔은 앞서 가고(−), 손목 너머는 늦게 따라와(+) 손목이 꼭짓점이 된다
            float zs = -0.4f * elbowBend * mix.upperArm, ze = 0.15f * elbowBend * mix.forearm, zw = 1f * wristBend * mix.hand, zh = 0.5f * tipBend * mix.finger;
            // 관절마다 접는 각도 (+ = 뒤로, 위 축 둘레). 위팔 뒤로 → 아래팔 앞으로 → 손 뒤로 (Z자의 일부)
            float ys = 25f * flex * mix.upperArm, ye = -80f * flex * mix.forearm, yw = 130f * flex * mix.hand;
            if (CrumpleDraft == 1)
            {
                // 부채 유지: 접기는 1/3, 손목 꺾임은 ±18°까지
                zs = -0.2f * elbowBend * mix.upperArm;
                zw = Mathf.Clamp(wristBend, -18f, 18f) * mix.hand;
                zh = 0.3f * Mathf.Clamp(tipBend, -18f, 18f) * mix.finger;
                ys *= 0.35f; ye *= 0.35f; yw *= 0.3f;
            }
            else if (CrumpleDraft == 2)
            {
                // 손 통째로: 손목 너머 깃대는 모두 같은 각도로 접히고 휜다 (부채가 오므라들지 않는다)
                zw = Mathf.Clamp(wristBend, -26f, 26f) * mix.hand;
                zh = 0f;
                ys *= 0.7f; ye *= 0.7f; yw *= 0.6f;
                float zh2 = zs + ze + zw, yh = ys + ye + 0.7f * yw;
                switch (i)
                {
                    case InnerMid: case InnerEnd: case OuterMid: case OuterEnd: case LeadMid: case Tip:
                        return Quaternion.AngleAxis(side * (zh2 + zx), Vector3.forward) * Quaternion.AngleAxis(side * yh, Vector3.up);
                }
            }
            else if (CrumpleDraft == 3)
            {
                // 고르게 휘기: 휘는 양을 관절마다 같은 방향으로 나눠 활 모양 (꼭짓점 없이), 접기는 작게 고르게
                zs = 0.12f * elbowBend * mix.upperArm;
                ze = 0.18f * elbowBend * mix.forearm;
                zw = 0.3f * wristBend * mix.hand;
                zh = 0.3f * tipBend * mix.finger;
                ys = 10f * flex * mix.upperArm; ye = -20f * flex * mix.forearm; yw = 30f * flex * mix.hand;
            }
            float z, y;
            switch (i)
            {
                case Elbow: z = zs; y = ys; break;
                case ElbowMid: z = zs + 0.4f * ze; y = ys + 0.35f * ye; break;
                case ElbowEnd: z = zs + 0.6f * ze; y = ys + 0.45f * ye; break;
                case Wrist: z = zs + ze; y = ys + ye; break;
                case InnerMid: z = zs + ze + 0.4f * zw; y = ys + ye + 0.45f * yw; break;
                case InnerEnd: z = zs + ze + 0.55f * zw + 0.35f * zh; y = ys + ye + 0.55f * yw; break;
                case OuterMid: z = zs + ze + 0.8f * zw; y = ys + ye + 0.8f * yw; break;
                case OuterEnd: z = zs + ze + 0.85f * zw + 0.7f * zh; y = ys + ye + 0.85f * yw; break;
                case LeadMid: z = zs + ze + zw; y = ys + ye + yw; break;
                case Tip: z = zs + ze + zw + zh; y = ys + ye + yw; break;
                default: return Quaternion.identity; // 몸에 고정된 뿌리
            }
            // 날개는 바깥(x)으로 뻗어 있다: 위 축 둘레로 앞뒤를 접고, 그다음 앞뒤 축 둘레로 위아래로 휜다
            return Quaternion.AngleAxis(side * (z + zx), Vector3.forward) * Quaternion.AngleAxis(side * y, Vector3.up);
        }

        /// <summary>
        /// 날갯짓 빠르기(도/초, + = 날개가 올라감)에서 휘는 각도(도). 올라갈 때는 끝이 아래로, 내려칠 때는 위로 처진다
        /// (끝이 늦게 따라옴). <paramref name="fullSpeed"/>에서 <paramref name="maxDegrees"/>만큼 다 휜다.
        /// </summary>
        public static float FlapBend(float velocity, float fullSpeed, float maxDegrees)
        {
            if (fullSpeed <= 0f) return 0f;
            return -Mathf.Clamp(velocity / fullSpeed, -1f, 1f) * maxDegrees;
        }

        /// <summary>날개를 올릴 때 관절을 접는 정도 (0~<paramref name="maxFlex"/>). 새처럼 올릴 때 바람을 덜 받게</summary>
        public static float UpstrokeFlex(float velocity, float fullSpeed, float maxFlex)
        {
            if (fullSpeed <= 0f || velocity <= 0f) return 0f;
            return Mathf.Clamp01(velocity / fullSpeed) * maxFlex;
        }

        /// <summary>왼날개 기준 벡터를 오른날개로 (좌우 거울)</summary>
        public static Vector3 Mirror(Vector3 left, int side) => side < 0 ? left : new Vector3(-left.x, left.y, left.z);
    }
}
