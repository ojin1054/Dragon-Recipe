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

        /// <summary>왼날개 기준 벡터를 오른날개로 (좌우 거울)</summary>
        public static Vector3 Mirror(Vector3 left, int side) => side < 0 ? left : new Vector3(-left.x, left.y, left.z);
    }
}
