using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 둥지가 들어앉은 굴(고향 절벽 굴, 불꽃 봉우리·달빛 고원의 바위굴)의 안쪽. 실제 석회 동굴을 본떠 만든다.
    ///  · 굴 껍질: 상자 벽 대신 하나로 이어진 매끈한 메시. 단면은 바닥이 평평하고 천장이 둥근 빵 모양이고,
    ///    벽과 바닥이 만나는 곳은 오목하게 휘어 든다. 폭·높이가 깊이에 따라 조금씩 달라지고 입구 쪽 천장이 낮다. 안쪽 끝은 둥글게 막힌다.
    ///  · 흐름돌 휘장: 천장과 벽이 만나는 곳에서 아래로 흘러내린 석회가 벽에서 불룩하게 솟는다 (껍질 메시의 일부라서 벽과 하나로 이어진다).
    ///  · 벽 색: 깊을수록 어둡고, 천장에서 흘러내린 석회 자국이 세로로 지고, 바닥과 만나는 곳은 젖어 짙다. 입구 가까이만 이끼(풍토색)가 낀다.
    ///  · 종유석: 천장의 갈라진 금 두 줄을 따라 무리 지어 매달린다 (늘 수직으로). 밑동은 넓게 퍼져 천장에 녹아든다.
    ///    아래에는 떨어진 물방울이 쌓인 석순이 짝지어 서고, 안쪽 구석에는 둘이 맞붙은 돌기둥이 선다.
    ///  · 무너진 바위: 벽 발치에 큰 바위 하나와 그 둘레로 굴러 나온 잔돌이 반쯤 묻혀 무더기를 이룬다.
    ///  · 바닥: 젖은 진흙과 모래가 얼룩지고, 안쪽 구석에는 석회 테두리를 두른 물웅덩이가 고인다.
    /// 놓는 자리는 모두 굴 껍질 표면(<see cref="Point"/>)에서 잰다: 벽에 박아 넣은 것이 아니라 표면에 붙어 자란 것처럼 보인다.
    /// 드래곤이 달리는 가운데 길과, 따라오는 카메라가 지나는 천장 가운데는 비워 둔다.
    /// 좌표는 둥지 기준: 원점 = 둥지 바닥 가운데, +z = 입구(달려 나가는 쪽).
    /// </summary>
    public static class CaveNook
    {
        /// <summary>굴 모양. 안쪽 반폭·천장 높이·둥지 뒤로 들어간 깊이·입구까지 거리 (m)</summary>
        public class Shape
        {
            public float halfW, height, back, mouth;
            /// <summary>벽과 바닥이 오목하게 만나는 곳의 높이 (m)</summary>
            public float cove = 1.2f;
            /// <summary>벽의 울퉁불퉁한 정도 (m)</summary>
            public float bump = 0.9f;
            public int seed;
            internal Lobe[] lobes;

            public Shape(float halfW, float height, float back, float mouth, int seed)
            {
                this.halfW = halfW; this.height = height; this.back = back; this.mouth = mouth; this.seed = seed;
                cove = Mathf.Clamp(halfW * 0.17f, 0.9f, 1.6f);
            }

            /// <summary>입구에서 안쪽 끝까지 길이</summary>
            public float Length => back + mouth;
        }

        /// <summary>흐름돌 휘장 하나: 벽 높은 곳(a 위)에서 아래(a 아래)로 흘러내린 불룩한 석회</summary>
        internal struct Lobe
        {
            public float z, width, aTop, aBottom, depth, folds;
        }

        /// <summary>굴 색</summary>
        public struct Palette
        {
            /// <summary>벽 바위, 깊은 곳의 어두운 바위, 흘러내린 석회, 젖은 곳, 바닥 흙, 바닥 모래</summary>
            public Color rock, deep, calcite, damp, floor, sediment;
            /// <summary>입구 가까이 낀 것 (이끼·재·서리)</summary>
            public Color accent;
            /// <summary>무너진 바위의 몸통·위쪽 면</summary>
            public Color rubble, rubbleTop;
            /// <summary>종유석 몸통·젖은 끝</summary>
            public Color drip, dripTip;
            /// <summary>물웅덩이</summary>
            public Color pool;
        }

        /// <summary>입구 가까이를 꾸미는 풍토 장식</summary>
        public enum Accent { Moss, Ember, Frost, Plain }

        const int Upper = 34, Lower = 14;
        const float FloorBase = 0.012f;

        static Vector3 Off(Shape s) => new Vector3(s.seed * 0.37f + 3.1f, s.seed * 0.53f + 1.7f, s.seed * 0.29f + 5.3f);

        // ───────── 굴 모양 ─────────

        /// <summary>깊이 z에서 안쪽 반폭</summary>
        static float WidthAt(Shape s, float z) => s.halfW * (1f + 0.07f * RockMesh.Noise(new Vector3(z * 0.13f, 1.7f, s.seed * 0.11f)));

        /// <summary>깊이 z에서 천장 높이: 입구로 갈수록 조금 낮아진다 (실제 동굴처럼 입구가 안보다 좁다)</summary>
        static float HeightAt(Shape s, float z)
        {
            float low = Mathf.Clamp01((z - (s.mouth - 7f)) / 7f);
            low = low * low * (3f - 2f * low);
            return s.height * (1f + 0.05f * RockMesh.Noise(new Vector3(z * 0.11f, 4.3f, s.seed * 0.11f)) - 0.12f * low);
        }

        static Lobe[] LobesOf(Shape s)
        {
            if (s.lobes != null) return s.lobes;
            var rng = new System.Random(s.seed * 31 + 7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var list = new List<Lobe>();
            int n = 0;
            for (float z = -s.back + 4f + R(0f, 2f); z < s.mouth - 4f; z += R(3.2f, 5.5f), n++)
            {
                bool right = (n % 2 == 0) ^ (rng.NextDouble() < 0.25);
                float top = R(0.17f, 0.215f), bottom = R(0.04f, 0.1f);
                list.Add(new Lobe
                {
                    z = z, width = R(0.7f, 1.3f), depth = R(0.3f, 0.6f), folds = R(4f, 7f),
                    aTop = right ? top : 0.5f - top, aBottom = right ? bottom : 0.5f - bottom,
                });
            }
            return s.lobes = list.ToArray();
        }

        /// <summary>흐름돌 휘장이 벽에서 불룩한 정도 (m, 0 = 없음)</summary>
        static float LobeAt(Shape s, float a, float z)
        {
            float sum = 0f;
            foreach (var l in LobesOf(s))
            {
                float dz = (z - l.z) / l.width;
                if (dz * dz > 9f) continue;
                float lo = Mathf.Min(l.aTop, l.aBottom), hi = Mathf.Max(l.aTop, l.aBottom);
                if (a < lo - 0.01f || a > hi + 0.01f) continue;
                // 위(천장 쪽)는 넓고 두툼하고, 아래로 흘러내리며 가늘어진다
                float down = Mathf.Clamp01((a - l.aTop) / (l.aBottom - l.aTop));
                float along = Mathf.Sin(Mathf.Clamp01((a - lo) / (hi - lo)) * Mathf.PI);
                float spread = 1f - 0.45f * down;
                float g = Mathf.Exp(-dz * dz / (spread * spread)) * Mathf.Pow(Mathf.Max(0f, along), 0.6f);
                float fold = 0.75f + 0.25f * Mathf.Sin((z - l.z) * l.folds);
                sum += l.depth * g * fold;
            }
            return sum;
        }

        /// <summary>
        /// 굴 껍질 안쪽 면의 한 점. a = 단면을 한 바퀴 도는 자리 (0 = 오른쪽 벽 발치, 0.25 = 천장 꼭대기, 0.5 = 왼쪽 벽 발치, 0.75 = 바닥 가운데),
        /// z = 깊이 (−back = 안쪽 끝, mouth = 입구). 메시와 장식이 같은 식을 써서 장식이 표면에 꼭 붙는다.
        /// </summary>
        public static Vector3 Point(Shape s, float a, float z) => PointOf(s, a, z, outer: false, thick: 0f);

        static Vector3 PointOf(Shape s, float a, float z, bool outer, float thick)
        {
            var off = Off(s);
            float W = WidthAt(s, z) + thick, H = HeightAt(s, z) + thick, cove = s.cove;
            float th = a * Mathf.PI * 2f;
            float c = Mathf.Cos(th), sn = Mathf.Sin(th);
            float x = W * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.75f);
            Vector3 p;
            if (outer || a <= 0.5f)
            {
                // 둥근 천장 (바깥 껍질은 벽 발치 아래로 이어져 땅에 묻힌다)
                float y = cove + (H - cove) * Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 0.85f);
                p = new Vector3(x, y, z);
                var radial = new Vector3(x / W, (y - cove * 0.5f) / H, 0f).normalized;
                float bump = outer ? s.bump * 1.3f : s.bump;
                float n = RockMesh.Fbm(p * 0.22f + off, 3) * 0.62f - 0.2f + 0.22f * RockMesh.Noise(p * 0.75f + off);
                // 바닥 가까이는 덜 울퉁불퉁하다 (드래곤이 서는 자리에 튀어나오지 않게)
                float keep = Mathf.Clamp01(Mathf.Abs(sn) * 2.5f + 0.25f);
                float lobe = outer ? 0f : LobeAt(s, a, z);
                p += radial * (n * bump * keep - lobe);
            }
            else
            {
                p = new Vector3(x, FloorY(s, x, z, W, off), z);
            }
            // 안쪽 끝은 둥글게 막힌다
            float back = s.back + thick;
            float round = Mathf.Min(back * 0.6f, W);
            float t = Mathf.Clamp01((z + back) / round);
            float f = Mathf.Max(0.04f, Mathf.Sqrt(1f - (1f - t) * (1f - t)));
            if (f < 0.999f)
            {
                var c0 = new Vector3(0f, H * 0.35f, z);
                var q = c0 + (p - c0) * f;
                p = new Vector3(q.x, q.y, z);
            }
            return p;
        }

        /// <summary>바닥 높이: 가운데는 평평하고(달리는 길) 벽 쪽으로 오목하게 휘어 오른다</summary>
        static float FloorY(Shape s, float x, float z, float W, Vector3 off)
        {
            float xf = Mathf.Clamp01(Mathf.Abs(x) / W);
            float y = FloorBase + s.cove * Mathf.Pow(xf, 6f);
            float rough = Mathf.Clamp01((xf - 0.55f) / 0.3f);
            if (rough > 0f) y += 0.14f * rough * RockMesh.Fbm(new Vector3(x * 0.6f, z * 0.6f, 2.2f) + off, 2);
            return y;
        }

        /// <summary>바닥에서 가로 자리 xf(−1 = 왼쪽 벽, 1 = 오른쪽 벽)인 곳의 a</summary>
        public static float FloorA(float xf)
        {
            float c = Mathf.Sign(xf) * Mathf.Pow(Mathf.Abs(Mathf.Clamp(xf, -1f, 1f)), 1f / 0.75f);
            return (Mathf.PI * 2f - Mathf.Acos(c)) / (Mathf.PI * 2f);
        }

        /// <summary>천장·벽에서 가로 자리 xf인 곳의 a (바닥의 같은 xf 바로 위)</summary>
        public static float CeilingA(float xf)
        {
            float c = Mathf.Sign(xf) * Mathf.Pow(Mathf.Abs(Mathf.Clamp(xf, -1f, 1f)), 1f / 0.75f);
            return Mathf.Acos(c) / (Mathf.PI * 2f);
        }

        /// <summary>표면 점 p에서 굴 안쪽을 보는 방향</summary>
        static Vector3 Inward(Shape s, float a, float z)
        {
            const float e = 0.004f;
            var p = Point(s, a, z);
            var da = Point(s, a + e, z) - Point(s, a - e, z);
            var dz = Point(s, a, z + 0.25f) - Point(s, a, z - 0.25f);
            var n = Vector3.Cross(dz, da).normalized;
            var axis = new Vector3(0f, HeightAt(s, z) * 0.4f, z) - p;
            if (Vector3.Dot(n, axis) < 0f) n = -n;
            return n;
        }

        // ───────── 메시 ─────────

        static int AroundCount => Upper + Lower;
        static float AOf(int j) => j <= Upper ? 0.5f * j / Upper : 0.5f + 0.5f * (j - Upper) / Lower;
        static int Rows(Shape s) => Mathf.Clamp(Mathf.CeilToInt(s.Length / 1.05f), 12, 40);

        /// <summary>
        /// 굴 껍질 메시. 색 묶음: 0 = 굴 안쪽(색 지도 <see cref="Texture"/>로 칠한다), 1 = 바깥 바위, 2 = 바깥에서 위를 보는 면.
        /// outerThick > 0이면 바깥 껍질(벽 두께)과 입구 테두리도 붙인다 (들판에 홀로 선 바위굴).
        /// floor = false면 바닥을 빼고 천장·벽만 (부딪히는 판정용: 드래곤이 바닥 메시에 걸리지 않게).
        /// </summary>
        public static Mesh Shell(Shape s, float outerThick = 0f, bool floor = true)
        {
            int rows = Rows(s), around = AroundCount;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var groups = new[] { new List<int>(), new List<int>(), new List<int>() };
            int ringInner = floor ? around : Upper;

            // 안쪽 껍질
            int inner = verts.Count;
            for (int k = 0; k <= rows; k++)
            {
                float z = Mathf.Lerp(-s.back, s.mouth, (float)k / rows);
                for (int j = 0; j <= ringInner; j++)
                {
                    float a = AOf(j);
                    verts.Add(Point(s, a, z));
                    uvs.Add(new Vector2(a, (z + s.back) / s.Length));
                }
            }
            for (int k = 0; k < rows; k++)
            for (int j = 0; j < ringInner; j++)
            {
                int w = ringInner + 1;
                int p00 = inner + k * w + j, p01 = p00 + 1, p10 = p00 + w, p11 = p10 + 1;
                // 안쪽(굴 가운데)을 보게 감는다
                AddFacing(groups[0], verts, p00, p10, p01, s);
                AddFacing(groups[0], verts, p01, p10, p11, s);
            }

            if (outerThick > 0f)
            {
                // 바깥 껍질: 벽 발치 아래(땅 속)까지 이어진다. 입구 쪽 끝은 처마처럼 조금 더 내민다
                const float th0 = -0.045f, th1 = 0.545f;
                int outer = verts.Count;
                var off = Off(s);
                for (int k = 0; k <= rows; k++)
                {
                    float v = (float)k / rows;
                    float z = Mathf.Lerp(-s.back - outerThick, s.mouth, v);
                    for (int j = 0; j <= Upper; j++)
                    {
                        float a = Mathf.Lerp(th0, th1, (float)j / Upper);
                        var p = PointOf(s, a, z, outer: true, thick: outerThick);
                        float lip = Mathf.Max(0f, Mathf.Sin(a * Mathf.PI * 2f)) * 1.6f + RockMesh.Fbm(new Vector3(a * 9f, 3.3f, 0f) + off, 3) * 1.1f;
                        p.z += Mathf.Max(0f, lip + 0.3f) * Mathf.Pow(v, 6f);
                        verts.Add(p);
                        uvs.Add(new Vector2(a, 1f));
                    }
                }
                int ow = Upper + 1;
                for (int k = 0; k < rows; k++)
                for (int j = 0; j < Upper; j++)
                {
                    int p00 = outer + k * ow + j, p01 = p00 + 1, p10 = p00 + ow, p11 = p10 + 1;
                    AddOuter(groups, verts, p00, p10, p01, s, Vector3.zero);
                    AddOuter(groups, verts, p01, p10, p11, s, Vector3.zero);
                }
                // 입구 테두리: 안쪽 마지막 고리(천장 쪽)와 바깥 마지막 고리를 잇는다
                int iw = ringInner + 1;
                for (int j = 0; j < Upper; j++)
                {
                    int i0 = inner + rows * iw + j, i1 = i0 + 1, o0 = outer + rows * ow + j, o1 = o0 + 1;
                    AddOuter(groups, verts, i0, o0, i1, s, Vector3.forward);
                    AddOuter(groups, verts, i1, o0, o1, s, Vector3.forward);
                }
            }
            return Finish("CaveShell", verts, uvs, groups);
        }

        static void AddFacing(List<int> tris, List<Vector3> v, int a, int b, int c, Shape s)
        {
            Vector3 pa = v[a], pb = v[b], pc = v[c];
            var n = Vector3.Cross(pb - pa, pc - pa);
            var mid = (pa + pb + pc) / 3f;
            var axis = new Vector3(0f, s.height * 0.4f, Mathf.Max(mid.z, -s.back + Mathf.Min(s.back * 0.6f, s.halfW))) - mid;
            if (Vector3.Dot(n, axis) < 0f) (b, c) = (c, b);
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        static void AddOuter(List<int>[] groups, List<Vector3> v, int a, int b, int c, Shape s, Vector3 want)
        {
            Vector3 pa = v[a], pb = v[b], pc = v[c];
            var n = Vector3.Cross(pb - pa, pc - pa);
            var mid = (pa + pb + pc) / 3f;
            if (want == Vector3.zero)
                want = mid - new Vector3(0f, s.height * 0.3f, Mathf.Max(mid.z, -s.back + Mathf.Min(s.back * 0.6f, s.halfW)));
            if (Vector3.Dot(n, want) < 0f) { (b, c) = (c, b); n = -n; }
            int g = n.normalized.y > 0.62f ? 2 : 1;
            groups[g].Add(a); groups[g].Add(b); groups[g].Add(c);
        }

        static Mesh Finish(string name, List<Vector3> verts, List<Vector2> uvs, List<int>[] groups)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            if (uvs != null) mesh.SetUVs(0, uvs);
            mesh.subMeshCount = groups.Length;
            for (int g = 0; g < groups.Length; g++) mesh.SetTriangles(groups[g], g);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 절벽 벽에 뚫린 굴 입구 둘레의 바위 테두리 (고향 절벽). 굴 껍질의 입구 가장자리에서 시작해 밖으로 넓게 퍼지며,
        /// 입구 가까이는 벽면 밖으로 불룩 나오고 바깥 끝은 벽면 속으로 잦아든다 → 네모난 구멍 가장자리를 덮고 벽과 하나로 이어진다.
        /// reachW·reachH = 덮어야 하는 구멍의 반폭·높이. 색 묶음 2개: 0 = 바위, 1 = 위를 보는 면(이끼·흙).
        /// </summary>
        public static Mesh Collar(Shape s, float reachW, float reachH)
        {
            const int rings = 7, ext = 4;
            int count = Upper + ext * 2;
            var off = Off(s) + new Vector3(11f, 0f, 0f);
            var verts = new List<Vector3>();
            float outW = reachW * 1.6f, outH = reachH * 1.42f;
            for (int r = 0; r <= rings; r++)
            {
                float t = (float)r / rings;
                for (int j = 0; j <= count; j++)
                {
                    // 안쪽 끝: 굴 입구 가장자리 (양 끝은 벽 발치 아래로 이어진다)
                    int jj = j - ext;
                    Vector3 rim;
                    if (jj < 0 || jj > Upper)
                    {
                        float aEdge = jj < 0 ? 0f : 0.5f;
                        var e = Point(s, aEdge, s.mouth);
                        float down = (jj < 0 ? -jj : jj - Upper) / (float)ext;
                        rim = new Vector3(e.x * (1f + 0.06f * down), Mathf.Lerp(e.y, -1.6f, down), s.mouth);
                    }
                    else rim = Point(s, AOf(jj), s.mouth);
                    // 바깥 끝: 구멍을 넉넉히 덮는 큰 아치
                    float aOut = Mathf.Lerp(-0.06f, 0.56f, (float)j / count);
                    float th = aOut * Mathf.PI * 2f;
                    float c = Mathf.Cos(th), sn = Mathf.Sin(th);
                    var far = new Vector3(outW * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.7f), outH * Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 0.8f), s.mouth);
                    far.y = Mathf.Max(far.y, -2.5f);
                    float tt = Mathf.Pow(t, 1.15f);
                    var p = Vector3.Lerp(rim, far, tt);
                    // 벽면에서 나온 정도: 입구 가까이 불룩, 바깥 끝은 벽면 속으로
                    float n = RockMesh.Fbm(new Vector3(p.x * 0.18f, p.y * 0.18f, 0f) + off, 3);
                    float bulge = (1.1f + 0.9f * n) * Mathf.Pow(Mathf.Sin(Mathf.Min(1f, t * 1.25f) * Mathf.PI * 0.5f + 0.0001f), 0.5f) * (1f - t * t);
                    p.z = s.mouth + bulge - 0.5f * t * t * t;
                    // 가장자리 윤곽이 들쭉날쭉하다
                    var rad = (far - rim);
                    rad.z = 0f;
                    if (rad.sqrMagnitude > 0.001f) p += rad.normalized * (0.8f * n * Mathf.Sin(t * Mathf.PI));
                    verts.Add(p);
                }
            }
            var groups = new[] { new List<int>(), new List<int>() };
            int w = count + 1;
            for (int r = 0; r < rings; r++)
            for (int j = 0; j < count; j++)
            {
                int p00 = r * w + j, p01 = p00 + 1, p10 = p00 + w, p11 = p10 + 1;
                foreach (var tri in new[] { (p00, p10, p01), (p01, p10, p11) })
                {
                    int a = tri.Item1, b = tri.Item2, c = tri.Item3;
                    var n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                    if (n.z < 0f) { (b, c) = (c, b); n = -n; }
                    int g = n.normalized.y > 0.5f ? 1 : 0;
                    groups[g].Add(a); groups[g].Add(b); groups[g].Add(c);
                }
            }
            return Finish("CaveCollar", verts, null, groups);
        }

        // ───────── 색 지도 ─────────

        /// <summary>
        /// 굴 안쪽 면 색 지도 (u = 단면을 도는 자리 a, v = 깊이). 깊을수록 어둡고, 천장에서 흘러내린 석회 자국이 세로로 지며,
        /// 흐름돌 휘장 자리는 밝은 석회색, 벽 발치는 젖어 짙고, 바닥은 진흙·모래가 얼룩진다. 입구 가까이만 풍토색이 낀다.
        /// </summary>
        public static Texture2D Texture(Shape s, Palette p, int w = 128, int h = 64)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false) { name = "CaveWall", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            var off = Off(s);
            for (int j = 0; j < h; j++)
            {
                float v = (j + 0.5f) / h;
                float z = -s.back + v * s.Length;
                float light = Mathf.Lerp(0.42f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Pow(v, 0.8f))); // 안쪽일수록 어둡다
                float mouthNear = Mathf.Clamp01((z - (s.mouth - 6f)) / 5.5f);
                for (int i = 0; i < w; i++)
                {
                    float a = (i + 0.5f) / w;
                    Color col;
                    float hgt;
                    if (a <= 0.5f)
                    {
                        hgt = Mathf.Max(0f, Mathf.Sin(a * Mathf.PI * 2f));
                        col = p.rock;
                        float big = RockMesh.Fbm(new Vector3(a * 9f, z * 0.17f, 3f) + off, 3);
                        col = Color.Lerp(col, p.deep, Mathf.Clamp01(big * 0.9f + 0.25f) * 0.55f);
                        // 천장에서 흘러내린 석회 자국: 깊이 따라 가늘게, 높이 따라 길게
                        float streak = RockMesh.Noise(new Vector3(z * 1.25f, a * 2.6f, 7f) + off) * 0.5f + 0.5f;
                        streak = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((streak - 0.52f) / 0.25f)) * Mathf.Clamp01((hgt - 0.12f) / 0.45f);
                        col = Color.Lerp(col, p.calcite, streak * 0.42f);
                        col = Color.Lerp(col, p.calcite, Mathf.Clamp01(LobeAt(s, a, z) * 1.9f) * 0.8f);
                        col = Color.Lerp(col, p.damp, (1f - Mathf.Clamp01(hgt / 0.2f)) * 0.6f);
                        col *= Mathf.Lerp(1f, 0.8f, hgt * hgt);
                    }
                    else
                    {
                        hgt = 0f;
                        float xf = Mathf.Abs(Mathf.Sign(Mathf.Cos(a * Mathf.PI * 2f)) * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * Mathf.PI * 2f)), 0.75f));
                        float mud = RockMesh.Fbm(new Vector3(a * 14f, z * 0.35f, 9f) + off, 3) * 0.5f + 0.5f;
                        col = Color.Lerp(p.floor, p.sediment, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((mud - 0.4f) / 0.3f)));
                        col = Color.Lerp(col, p.damp, Mathf.Clamp01((xf - 0.6f) / 0.35f) * 0.65f);
                    }
                    // 입구 가까이: 빛이 드는 아래쪽에만 이끼(풍토색)가 얼룩진다
                    float patch = RockMesh.Fbm(new Vector3(a * 18f, z * 0.6f, 13f) + off, 2) * 0.5f + 0.5f;
                    float m = mouthNear * (1f - Mathf.Clamp01(hgt / 0.6f)) * Mathf.Clamp01((patch - 0.3f) / 0.3f);
                    col = Color.Lerp(col, p.accent, m * 0.75f);
                    col *= light * (1f + 0.07f * RockMesh.Noise(new Vector3(a * 70f, z * 3.1f, 1f) + off));
                    col.a = 1f;
                    px[j * w + i] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // ───────── 종유석·석순·돌기둥 ─────────

        static Mesh[] _stalactites, _stalagmites, _columns, _rubble, _vines;

        /// <summary>
        /// 종유석 하나: 밑동이 원점이고 +y로 길이 1만큼 뻗는다 (천장에 달 때는 뒤집는다).
        /// 밑동은 넓게 퍼져 천장에 녹아들고, 몸통에 물결 같은 마디가 지며, 끝은 가늘고 뾰족하다. 매끈한 음영. 색 묶음 2개: 0 = 몸통, 1 = 젖은 끝.
        /// </summary>
        public static Mesh Stalactite(int variant) => (_stalactites ??= new[] { Lathe(101, Kind.Hanging), Lathe(117, Kind.Hanging), Lathe(131, Kind.Hanging), Lathe(149, Kind.Hanging) })[variant & 3];

        /// <summary>석순 하나: 밑동이 원점이고 +y로 높이 1. 아래가 넓게 퍼지고 위는 둥글게 무뎌진다. 쌓인 마디가 층층이 진다</summary>
        public static Mesh Stalagmite(int variant) => (_stalagmites ??= new[] { Lathe(203, Kind.Standing), Lathe(219, Kind.Standing), Lathe(233, Kind.Standing), Lathe(251, Kind.Standing) })[variant & 3];

        /// <summary>돌기둥: 종유석과 석순이 맞붙은 것. 밑동이 원점, 높이 1. 위아래가 넓고 가운데가 잘록하다</summary>
        public static Mesh Column(int variant) => (_columns ??= new[] { Lathe(307, Kind.Column), Lathe(331, Kind.Column) })[variant & 1];

        enum Kind { Hanging, Standing, Column }

        static Mesh Lathe(int seed, Kind kind)
        {
            const int sides = 11;
            int levels = kind == Kind.Column ? 18 : 14;
            var verts = new List<Vector3>();
            var tris0 = new List<int>();
            var tris1 = new List<int>();
            var off = new Vector3(seed * 0.33f, seed * 0.87f, seed * 0.51f);
            float lean = (RockMesh.Noise(off) * 0.5f) * (kind == Kind.Column ? 0.03f : 0.09f);
            float ripple = kind == Kind.Standing ? 0.09f : 0.06f;
            float freq = 22f + 10f * Mathf.Abs(RockMesh.Noise(off * 1.7f));
            for (int l = 0; l <= levels; l++)
            {
                float t = (float)l / levels;
                float r;
                switch (kind)
                {
                    case Kind.Hanging: r = 0.17f * Mathf.Pow(1f - t, 1.35f) + 0.006f; break;
                    case Kind.Standing: r = 0.26f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(t, 2.4f)), 0.55f) * (1f - 0.35f * t); break;
                    default: r = 0.2f * (0.5f + 0.5f * Mathf.Pow(Mathf.Abs(2f * t - 1f), 1.6f)); break;
                }
                // 밑동이 넓게 퍼져 붙은 면에 녹아든다 (돌기둥은 위아래 둘 다)
                float flare = Mathf.Clamp01(1f - t / 0.16f);
                if (kind == Kind.Column) flare = Mathf.Max(flare, Mathf.Clamp01(1f - (1f - t) / 0.16f));
                r *= 1f + 1.5f * flare * flare;
                r *= 1f + ripple * Mathf.Sin(t * freq + seed) * (1f - t * 0.5f);
                if (l == levels && kind != Kind.Column) r = 0f;
                var center = new Vector3(lean * t * t, t, lean * 0.6f * t);
                for (int k = 0; k < sides; k++)
                {
                    float a = (float)k / sides * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float rr = r * (1f + 0.18f * RockMesh.Noise(dir * 1.7f + new Vector3(0f, t * 4f, 0f) + off));
                    verts.Add(center + dir * rr);
                }
            }
            // 밑동 마개 (돌기둥은 양 끝)
            int bottom = verts.Count;
            verts.Add(Vector3.zero);
            int top = verts.Count;
            verts.Add(new Vector3(lean, 1f, lean * 0.6f));
            for (int l = 0; l < levels; l++)
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                int a = l * sides + k, b = l * sides + k1, c = a + sides, d = b + sides;
                float t = (l + 0.5f) / levels;
                var list = (kind == Kind.Hanging && t > 0.72f) || (kind == Kind.Standing && t > 0.8f) ? tris1 : tris0;
                // 바깥을 보게: a → b가 반시계(+각도)이고 c가 위
                list.Add(a); list.Add(c); list.Add(b);
                list.Add(b); list.Add(c); list.Add(d);
            }
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                tris0.Add(bottom); tris0.Add(k); tris0.Add(k1);
                if (kind == Kind.Column)
                {
                    int last = levels * sides;
                    tris0.Add(top); tris0.Add(last + k1); tris0.Add(last + k);
                }
            }
            var mesh = Finish(kind + "Drip", verts, null, new[] { tris0, tris1 });
            FixOutward(mesh, new Vector3(lean * 0.5f, 0.5f, lean * 0.3f));
            return mesh;
        }

        /// <summary>면이 모두 안쪽 점 inside에서 바깥을 보도록 감는 방향을 맞춘다 (대부분 이미 맞으면 그대로)</summary>
        static void FixOutward(Mesh mesh, Vector3 inside)
        {
            var v = mesh.vertices;
            int good = 0, bad = 0;
            for (int g = 0; g < mesh.subMeshCount; g++)
            {
                var t = mesh.GetTriangles(g);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    var mid = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                    var outDir = new Vector3(mid.x - inside.x, 0f, mid.z - inside.z);
                    if (outDir.sqrMagnitude < 1e-6f) continue;
                    if (Vector3.Dot(n, outDir) >= 0f) good++; else bad++;
                }
            }
            if (bad <= good) return;
            for (int g = 0; g < mesh.subMeshCount; g++)
            {
                var t = mesh.GetTriangles(g);
                for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                mesh.SetTriangles(t, g);
            }
            mesh.RecalculateNormals();
        }

        /// <summary>무너진 바위 (각진 덩이). 색 묶음 2개: 0 = 몸통, 1 = 위를 보는 면</summary>
        public static Mesh Rubble(int variant) => (_rubble ??= new[] { RockMesh.Blob(401, 0.34f, 9, 6), RockMesh.Blob(419, 0.4f, 9, 6), RockMesh.Blob(433, 0.3f, 9, 6), RockMesh.Blob(457, 0.36f, 8, 6) })[variant & 3];

        /// <summary>
        /// 늘어진 뿌리·덩굴 하나: 원점에서 아래로 길이 1만큼 휘며 내려온다. 줄기를 따라 작은 잎이 양면으로 달린다.
        /// 색 묶음 2개: 0 = 줄기, 1 = 잎.
        /// </summary>
        public static Mesh Vine(int variant) => (_vines ??= new[] { MakeVine(601), MakeVine(613), MakeVine(631) })[variant % 3];

        static Mesh MakeVine(int seed)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var verts = new List<Vector3>();
            var stem = new List<int>();
            var leaf = new List<int>();
            const int seg = 10, sides = 5;
            var path = new Vector3[seg + 1];
            float sway = R(0.04f, 0.09f), ph = R(0f, 6f);
            for (int i = 0; i <= seg; i++)
            {
                float t = (float)i / seg;
                path[i] = new Vector3(Mathf.Sin(t * 5f + ph) * sway * t, -t, Mathf.Cos(t * 3.7f + ph) * sway * 0.6f * t);
            }
            for (int i = 0; i <= seg; i++)
            {
                float t = (float)i / seg;
                float r = 0.014f * (1f - 0.6f * t);
                for (int k = 0; k < sides; k++)
                {
                    float a = (float)k / sides * Mathf.PI * 2f;
                    verts.Add(path[i] + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                }
            }
            for (int i = 0; i < seg; i++)
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                int a = i * sides + k, b = i * sides + k1, c = a + sides, d = b + sides;
                stem.Add(a); stem.Add(b); stem.Add(c);
                stem.Add(b); stem.Add(d); stem.Add(c);
            }
            // 잎: 줄기 양옆으로 엇갈려 달린 작은 잎 (양면)
            for (int i = 1; i <= seg; i++)
            {
                float t = (float)i / seg;
                float side = i % 2 == 0 ? 1f : -1f;
                float yaw = R(0f, Mathf.PI * 2f);
                var outDir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * side;
                var across = new Vector3(-outDir.z, 0f, outDir.x);
                float len = R(0.06f, 0.1f) * (1.1f - 0.4f * t), wid = len * 0.45f;
                var root = path[i];
                var tip = root + outDir * len + Vector3.down * len * 0.35f;
                var mid = (root + tip) * 0.5f;
                int b0 = verts.Count;
                verts.Add(root); verts.Add(mid + across * wid); verts.Add(tip); verts.Add(mid - across * wid);
                leaf.Add(b0); leaf.Add(b0 + 1); leaf.Add(b0 + 2);
                leaf.Add(b0); leaf.Add(b0 + 2); leaf.Add(b0 + 3);
                leaf.Add(b0); leaf.Add(b0 + 2); leaf.Add(b0 + 1);
                leaf.Add(b0); leaf.Add(b0 + 3); leaf.Add(b0 + 2);
            }
            return Finish("CaveVine", verts, null, new[] { stem, leaf });
        }

        // ───────── 세우기 ─────────

        /// <summary>고향 절벽 굴: 들판 풀빛 이끼가 입구에 끼고, 천장에서 뿌리가 늘어진 석회 굴</summary>
        public static readonly Palette HomePalette = new Palette
        {
            rock = new Color(0.52f, 0.49f, 0.44f), deep = new Color(0.25f, 0.23f, 0.22f), calcite = new Color(0.86f, 0.8f, 0.67f),
            damp = new Color(0.26f, 0.24f, 0.21f), floor = new Color(0.45f, 0.38f, 0.3f), sediment = new Color(0.6f, 0.52f, 0.39f),
            accent = new Color(0.34f, 0.56f, 0.26f), rubble = new Color(0.47f, 0.44f, 0.4f), rubbleTop = new Color(0.58f, 0.55f, 0.48f),
            drip = new Color(0.78f, 0.72f, 0.6f), dripTip = new Color(0.92f, 0.88f, 0.78f), pool = new Color(0.15f, 0.21f, 0.25f),
        };

        static readonly Dictionary<(Material, Color), Material> _tinted = new Dictionary<(Material, Color), Material>();

        /// <summary>바탕 재질에 색만 바꾼 재질 (같은 색은 나눠 쓴다)</summary>
        public static Func<Color, Material> TintOf(Material baseMat) => c =>
        {
            if (_tinted.TryGetValue((baseMat, c), out var m) && m) return m;
            m = new Material(baseMat) { color = c, name = "Cave_" + ColorUtility.ToHtmlStringRGB(c) };
            _tinted[(baseMat, c)] = m;
            return m;
        };

        /// <summary>
        /// 고향 절벽 굴 모양. 껍질이 벽 몸통의 파낸 자리(반폭 holeHalfW, 높이 holeH) 안에 들어가게 잡는다:
        /// 울퉁불퉁 튀어나와도 벽 몸통에 닿지 않는다 (닿으면 상자 벽 면이 굴 안에 비친다). mouth = 둥지에서 벽면까지
        /// </summary>
        public static Shape HomeShape(float holeHalfW, float holeH, float mouth) =>
            new Shape(Mathf.Min(6.8f, (holeHalfW - 0.5f) / 1.08f), Mathf.Min(11.5f, (holeH - 0.6f) / 1.06f), DragonRecipe.Core.CliffWall.CaveBack + 1f, mouth, 4242);

        /// <summary>
        /// 고향 절벽의 둥지 굴 (<see cref="DragonRecipe.Core.CliffWall"/>가 부른다). 벽 몸통에 파낸 네모난 자리 안에 둥근 굴 껍질을 앉히고,
        /// 입구 둘레를 바위 테두리로 덮어 네모난 구멍 가장자리가 보이지 않게 한다. 부딪히는 것은 벽 몸통(상자)이 맡는다.
        /// </summary>
        public static Transform BuildHome(Transform cliffRoot, Vector3 nestFloor, float wallZ, Material wallRock, Material caveRock, float holeHalfW, float holeH)
        {
            var frame = new GameObject("CaveNook").transform;
            frame.SetParent(cliffRoot, false);
            frame.SetPositionAndRotation(nestFloor, Quaternion.identity);
            var baseMat = caveRock ? caveRock : wallRock;
            if (!baseMat) return frame;
            var mat = TintOf(baseMat);
            var s = HomeShape(holeHalfW, holeH, wallZ - nestFloor.z);
            var shell = Build(frame, s, HomePalette, Accent.Moss, mat, clearHalf: 2.6f, clearTop: 9.6f);
            shell.name = "CaveShell";
            var collarTop = mat(Color.Lerp(HomePalette.accent, HomePalette.rock, 0.35f));
            NestBed.Piece(frame, "CaveCollar", Vector3.zero, Quaternion.identity, Vector3.one, Collar(s, holeHalfW, holeH), shadows: true,
                wallRock ? wallRock : mat(HomePalette.rock), collarTop);
            return frame;
        }

        /// <summary>
        /// 굴 껍질과 안쪽 장식을 frame(둥지 바닥 가운데, +z = 입구) 아래에 세운다.
        /// clearHalf = 드래곤이 달리는 가운데 길의 반폭 (장식을 두지 않는다), clearTop = 천장 가운데(|x| 4.5 m 안)에 매달린 것의 가장 낮은 끝 높이
        /// (따라오는 카메라가 지나는 자리). glow = 불꽃 봉우리 달아오른 금에 쓰는 빛나는 재질.
        /// 돌아오는 것: 굴 껍질 오브젝트.
        /// </summary>
        public static GameObject Build(Transform frame, Shape s, Palette p, Accent accent, Func<Color, Material> mat,
            float clearHalf, float clearTop, float outerThick = 0f, Color outside = default, Color outsideTop = default, Material glow = null)
        {
            var tex = Texture(s, p);
            var wallMat = new Material(mat(Color.white)) { name = "CaveWall_" + s.seed, mainTexture = tex };
            var shell = NestBed.Piece(frame, "CaveShell", Vector3.zero, Quaternion.identity, Vector3.one, Shell(s, outerThick), shadows: outerThick > 0f,
                wallMat, mat(outerThick > 0f ? outside : p.rock), mat(outerThick > 0f ? outsideTop : p.rock));
            Dress(frame, s, p, accent, mat, clearHalf, clearTop, glow);
            return shell;
        }

        /// <summary>굴 안쪽 장식 (껍질 표면에 붙여 놓는다)</summary>
        public static void Dress(Transform frame, Shape s, Palette p, Accent accent, Func<Color, Material> mat, float clearHalf, float clearTop, Material glow = null)
        {
            var root = new GameObject("CaveDressing").transform;
            root.SetParent(frame, false);
            var rng = new System.Random(s.seed * 13 + 5);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var drip = mat(p.drip);
            var dripTip = mat(p.dripTip);
            var rubble = mat(p.rubble);
            var rubbleTop = mat(p.rubbleTop);
            float bedClear = NestBed.CaveReach * NestBed.MaxScale + 0.4f; // 다 자란 드래곤의 둥지(가장 크게 자란 깔개·짚·돌)까지 비운다
            bool Blocked(Vector3 at, float r) =>
                Mathf.Abs(at.x) < clearHalf + r || new Vector2(at.x, at.z).magnitude < bedClear + r || at.z > s.mouth - 1.2f - r || at.z < -s.back + 2.5f;

            // ── 종유석: 천장의 갈라진 금 두 줄을 따라 무리 지어 매달린다 ──
            var ceilingDrips = new List<Vector3>();
            for (int crack = 0; crack < 2; crack++)
            {
                float side = crack == 0 ? 1f : -1f;
                float spot = R(0f, 50f);
                for (float z = -s.back + 3f; z < s.mouth - 1.5f; z += R(0.7f, 1.6f))
                {
                    // 금은 천장 위를 구불구불 지난다. 무리 진 곳에만 매달린다
                    float wander = RockMesh.Noise(new Vector3(z * 0.16f, crack * 7.3f, s.seed * 0.1f));
                    float a = 0.25f - side * (0.075f + 0.045f * wander) + R(-0.012f, 0.012f);
                    float cluster = RockMesh.Fbm(new Vector3(z * 0.22f + spot, 2.7f, crack), 2);
                    if (cluster < -0.05f) continue;
                    var at = Point(s, a, z);
                    float roomBelow = at.y - (Mathf.Abs(at.x) < 4.5f ? clearTop : 2.6f);
                    if (roomBelow < 0.25f) continue;
                    float len = Mathf.Lerp(0.3f, 1.2f, (float)(rng.NextDouble() * rng.NextDouble()));
                    if (rng.NextDouble() < 0.16) len = R(1.6f, 3.4f);
                    len = Mathf.Min(len * (0.8f + cluster), roomBelow);
                    if (len < 0.25f) continue;
                    HangDrip(root, at, len, rng, drip, dripTip);
                    ceilingDrips.Add(new Vector3(at.x, at.z, len));
                    // 큰 것 둘레에 잔 종유석
                    if (len > 1.2f)
                        for (int k = 0; k < 3; k++)
                        {
                            float aa = a + R(-0.02f, 0.02f), zz = z + R(-0.7f, 0.7f);
                            var near = Point(s, aa, zz);
                            float l2 = Mathf.Min(len * R(0.2f, 0.45f), near.y - (Mathf.Abs(near.x) < 4.5f ? clearTop : 2.6f));
                            if (l2 > 0.2f) HangDrip(root, near, l2, rng, drip, dripTip);
                        }
                }
            }
            // 벽 높은 곳(휘장 끝)에도 몇 개
            foreach (var l in LobesOf(s))
            {
                float a = Mathf.Lerp(l.aTop, l.aBottom, 0.55f);
                for (int k = 0; k < 3; k++)
                {
                    var at = Point(s, a + R(-0.01f, 0.01f), l.z + R(-l.width, l.width));
                    float len = R(0.25f, 0.7f);
                    if (at.y - len > 2.4f) HangDrip(root, at, len, rng, drip, dripTip);
                }
            }

            // ── 석순: 큰 종유석 밑에 짝지어 선다 (물방울이 떨어져 쌓인 자리) ──
            foreach (var d in ceilingDrips)
            {
                if (d.z < 0.7f || rng.NextDouble() > 0.6) continue;
                float xf = d.x / WidthAt(s, d.y);
                if (Mathf.Abs(xf) > 0.86f) continue;
                var foot = Point(s, FloorA(xf), d.y);
                float hgt = Mathf.Clamp(d.z * R(0.45f, 0.9f), 0.35f, 1.8f);
                if (Blocked(foot, hgt * 0.3f)) continue;
                StandDrip(root, foot, hgt, rng, drip, dripTip);
            }
            // 돌기둥: 안쪽 양 구석에 종유석과 석순이 맞붙어 하나가 된 것
            for (int side = -1; side <= 1; side += 2)
            {
                float z = -s.back + Mathf.Min(s.back * 0.6f, s.halfW) + R(1.5f, 4f);
                float xf = side * R(0.55f, 0.66f);
                var foot = Point(s, FloorA(xf), z);
                var top = Point(s, CeilingA(xf), z);
                if (Mathf.Abs(foot.x) < clearHalf + 1f) continue;
                float hgt = top.y - foot.y + 0.4f;
                float thick = R(0.9f, 1.3f) * Mathf.Clamp(hgt / 9f, 0.7f, 1.2f);
                NestBed.Piece(root, "CaveColumn", foot + Vector3.down * 0.2f, Quaternion.Euler(0f, R(0f, 360f), 0f), new Vector3(thick * 2.2f, hgt, thick * 2.2f),
                    Column(side < 0 ? 0 : 1), shadows: false, drip, dripTip);
                // 기둥 발치에 흘러내린 석회 웅덩이
                Pool(root, foot + new Vector3(-side * R(0.9f, 1.4f), 0f, R(0.6f, 1.4f)), R(0.7f, 1.05f), s.seed + side, p, mat);
            }

            // ── 무너진 바위: 벽 발치에 큰 바위 하나와 굴러 나온 잔돌 무더기 ──
            int piles = Mathf.Clamp(Mathf.RoundToInt(s.Length / 5.5f), 4, 8);
            for (int i = 0; i < piles; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                float z = Mathf.Lerp(-s.back + 3.5f, s.mouth - 2.5f, (i + R(0.1f, 0.9f)) / piles);
                float xf = side * R(0.74f, 0.9f);
                var at = Point(s, FloorA(xf), z);
                float big = R(1.1f, 2.3f) * Mathf.Clamp(s.halfW / 7f, 0.8f, 1.2f);
                if (Blocked(at, big * 0.35f)) continue;
                var wallDir = new Vector3(Mathf.Sign(xf), 0f, 0f);
                // 벽에 기대어 반쯤 묻힌 큰 바위
                var tilt = Quaternion.AngleAxis(side * R(6f, 16f), Vector3.forward) * Quaternion.Euler(R(-8f, 8f), R(0f, 360f), 0f);
                NestBed.Piece(root, "CaveBoulder", at + Vector3.up * (big * 0.16f) + wallDir * (big * 0.12f), tilt,
                    new Vector3(big * R(1.1f, 1.5f), big * R(0.7f, 0.95f), big * R(0.9f, 1.25f)), Rubble(i), shadows: false, rubble, rubbleTop);
                // 굴 가운데 쪽으로 굴러 나온 잔돌 (멀수록 작다)
                int bits = 3 + rng.Next(4);
                for (int k = 0; k < bits; k++)
                {
                    float spread = R(0.6f, 1.6f) * big;
                    var bp = new Vector3(at.x - wallDir.x * R(0.3f, 1f) * spread, 0f, at.z + R(-1f, 1f) * spread);
                    float bxf = bp.x / WidthAt(s, bp.z);
                    var bf = Point(s, FloorA(Mathf.Clamp(bxf, -0.95f, 0.95f)), bp.z);
                    float sz = big * R(0.12f, 0.32f) * (1.2f - spread / (1.6f * big) * 0.5f);
                    if (Blocked(bf, sz * 0.5f)) continue;
                    NestBed.Piece(root, "CaveRubble", bf + Vector3.up * (sz * 0.12f), Quaternion.Euler(R(-20f, 20f), R(0f, 360f), R(-20f, 20f)),
                        new Vector3(sz * R(1f, 1.4f), sz * R(0.55f, 0.85f), sz), Rubble(k + i), shadows: false, rubble, rubbleTop);
                }
            }

            // ── 바닥: 젖은 진흙·모래 얼룩 ──
            for (int i = 0; i < 6; i++)
            {
                float z = Mathf.Lerp(-s.back + 4f, s.mouth - 3f, (i + R(0f, 1f)) / 6f);
                float xf = (i % 2 == 0 ? 1f : -1f) * R(0.3f, 0.55f);
                var at = Point(s, FloorA(xf), z);
                if (new Vector2(at.x, at.z).magnitude < bedClear) continue;
                NestBed.Piece(root, "CaveMud", at + Vector3.up * 0.006f, Quaternion.Euler(0f, R(0f, 360f), 0f), new Vector3(R(0.8f, 1.3f), 1f, R(0.8f, 1.3f)),
                    RockMesh.Patch(R(0.9f, 1.6f), s.seed + 50 + i, 22), shadows: false,
                    mat(Color.Lerp(p.floor, p.damp, 0.55f)), mat(Color.Lerp(p.floor, p.damp, 0.25f)));
            }

            switch (accent)
            {
                case Accent.Moss: DressMoss(root, s, p, mat, rng, clearHalf, clearTop); break;
                case Accent.Ember: DressEmber(root, s, p, mat, rng, glow ? glow : mat(new Color(1f, 0.5f, 0.12f)), clearHalf); break;
                case Accent.Frost: DressFrost(root, s, p, mat, rng, clearHalf, bedClear); break;
            }
        }

        static void HangDrip(Transform root, Vector3 at, float len, System.Random rng, Material body, Material tip)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float thick = Mathf.Clamp(len * R(0.5f, 0.75f), 0.35f, 1.6f);
            // 밑동을 천장 속으로 조금 묻는다: 퍼진 밑동이 천장과 녹아 붙는다. 늘 수직으로 매달린다
            NestBed.Piece(root, "Stalactite", at + Vector3.up * (0.12f + len * 0.06f), Quaternion.Euler(180f + R(-3f, 3f), R(0f, 360f), R(-3f, 3f)),
                new Vector3(thick, len + 0.12f + len * 0.06f, thick), Stalactite(rng.Next(4)), shadows: false, body, tip);
        }

        static void StandDrip(Transform root, Vector3 foot, float hgt, System.Random rng, Material body, Material tip)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float thick = Mathf.Clamp(hgt * R(0.75f, 1.1f), 0.5f, 1.8f);
            NestBed.Piece(root, "Stalagmite", foot + Vector3.down * 0.06f, Quaternion.Euler(R(-3f, 3f), R(0f, 360f), R(-3f, 3f)),
                new Vector3(thick, hgt, thick), Stalagmite(rng.Next(4)), shadows: false, body, tip);
            // 발치에 작은 석순이 하나 더 붙기도 한다
            if (rng.NextDouble() < 0.45)
            {
                float h2 = hgt * R(0.25f, 0.5f);
                var o = new Vector3(R(-1f, 1f), 0f, R(-1f, 1f)).normalized * thick * R(0.3f, 0.45f);
                NestBed.Piece(root, "Stalagmite", foot + o + Vector3.down * 0.04f, Quaternion.Euler(R(-6f, 6f), R(0f, 360f), R(-6f, 6f)),
                    new Vector3(thick * 0.55f, h2, thick * 0.55f), Stalagmite(rng.Next(4)), shadows: false, body, tip);
            }
        }

        /// <summary>석회 테두리를 두른 얕은 물웅덩이</summary>
        static void Pool(Transform root, Vector3 at, float r, int seed, Palette p, Func<Color, Material> mat)
        {
            NestBed.Piece(root, "CavePoolRim", at + Vector3.up * 0.014f, Quaternion.identity, Vector3.one,
                RockMesh.Patch(r * 1.3f, seed + 71, 26), shadows: false, mat(Color.Lerp(p.calcite, p.floor, 0.3f)), mat(Color.Lerp(p.calcite, p.floor, 0.55f)));
            NestBed.Piece(root, "CavePool", at + Vector3.up * 0.022f, Quaternion.identity, Vector3.one,
                RockMesh.Patch(r, seed + 83, 26), shadows: false, mat(p.pool), mat(Color.Lerp(p.pool, p.calcite, 0.35f)));
        }

        /// <summary>입구 가까이 빛이 드는 곳: 벽 발치의 풀 포기와 이끼, 천장에서 늘어진 뿌리</summary>
        static void DressMoss(Transform root, Shape s, Palette p, Func<Color, Material> mat, System.Random rng, float clearHalf, float clearTop)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var tufts = new[] { NestCraftMesh.Tuft(41), NestCraftMesh.Tuft(53, 12), NestCraftMesh.Tuft(67, 7) };
            var dark = mat(Color.Lerp(p.accent, Color.black, 0.25f));
            var light = mat(p.accent);
            for (int i = 0; i < 16; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                float z = s.mouth - Mathf.Pow(R(0f, 1f), 1.6f) * 6f - 0.3f;
                float xf = side * R(0.62f, 0.9f);
                var at = Point(s, FloorA(xf), z);
                if (Mathf.Abs(at.x) < clearHalf + 0.4f) continue;
                float h = R(0.35f, 0.75f) * (0.6f + 0.4f * (z - s.mouth + 6f) / 6f);
                NestBed.Piece(root, "CaveFern", at + Vector3.down * 0.03f, Quaternion.Euler(R(-8f, 8f), R(0f, 360f), side * R(0f, 14f)), new Vector3(h * R(1f, 1.4f), h, h * R(1f, 1.4f)),
                    tufts[i % tufts.Length], shadows: false, dark, light);
            }
            for (int i = 0; i < 6; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                var at = Point(s, FloorA(side * R(0.5f, 0.8f)), s.mouth - R(0.6f, 4.5f));
                if (Mathf.Abs(at.x) < clearHalf) continue;
                NestBed.Piece(root, "CaveMoss", at + Vector3.up * 0.02f, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one,
                    RockMesh.Patch(R(0.6f, 1.1f), s.seed + 90 + i, 18), shadows: false, light, mat(Color.Lerp(p.accent, p.floor, 0.5f)));
            }
            // 천장 입구 쪽에서 늘어진 뿌리·덩굴 (가운데는 짧게: 카메라가 지난다)
            var stem = mat(Color.Lerp(p.accent, new Color(0.3f, 0.22f, 0.14f), 0.55f));
            for (int i = 0; i < 11; i++)
            {
                float xf = Mathf.Lerp(-0.85f, 0.85f, (i + R(0.1f, 0.9f)) / 11f);
                float z = s.mouth - R(0.2f, 2.2f);
                var at = Point(s, CeilingA(xf), z);
                float room = at.y - (Mathf.Abs(at.x) < 4.5f ? clearTop : 2.2f);
                float len = Mathf.Min(R(1.2f, 3.6f), room);
                if (len < 0.5f) continue;
                NestBed.Piece(root, "CaveVine", at + Vector3.up * 0.15f, Quaternion.Euler(0f, R(0f, 360f), 0f), new Vector3(len * 0.9f, len, len * 0.9f),
                    Vine(i), shadows: false, stem, light);
            }
        }

        /// <summary>불꽃 봉우리: 벽과 바닥에 달아오른 금이 표면을 따라 갈라지고, 무너진 바위 틈에 불씨가 남아 있다</summary>
        static void DressEmber(Transform root, Shape s, Palette p, Func<Color, Material> mat, System.Random rng, Material glow, float clearHalf)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Crack(float a, float z, int steps, float width, float dirA, float dirZ, bool onFloor, int depth)
            {
                var pts = new List<Vector3>();
                var ins = new List<Vector3>();
                float ca = a, cz = z;
                for (int i = 0; i <= steps; i++)
                {
                    var pt = Point(s, ca, cz);
                    var inn = Inward(s, ca, cz);
                    pts.Add(pt + inn * 0.035f);
                    ins.Add(inn);
                    ca += dirA + R(-0.008f, 0.008f);
                    cz += dirZ + R(-0.35f, 0.35f);
                    if (onFloor) ca = Mathf.Clamp(ca, 0.53f, 0.97f);
                    if (cz > s.mouth - 0.5f || cz < -s.back + 1f) break;
                    // 갈라져 나간 잔금
                    if (depth == 0 && i > 1 && rng.NextDouble() < 0.18)
                        Crack(ca, cz, 3, width * 0.5f, dirA + R(-0.01f, 0.01f), dirZ * -0.5f + R(-0.3f, 0.3f), onFloor, 1);
                }
                if (pts.Count < 2) return;
                int start = verts.Count;
                for (int i = 0; i < pts.Count; i++)
                {
                    var t = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                    var side = Vector3.Cross(t, ins[i]).normalized;
                    float w = width * Mathf.Sin((i + 0.5f) / pts.Count * Mathf.PI);
                    verts.Add(pts[i] - side * w);
                    verts.Add(pts[i] + side * w);
                }
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    int a0 = start + i * 2;
                    int[] q = { a0, a0 + 2, a0 + 1, a0 + 1, a0 + 2, a0 + 3 };
                    for (int k = 0; k < 6; k += 3)
                    {
                        int x0 = q[k], x1 = q[k + 1], x2 = q[k + 2];
                        var n = Vector3.Cross(verts[x1] - verts[x0], verts[x2] - verts[x0]);
                        if (Vector3.Dot(n, ins[Mathf.Min(i, ins.Count - 1)]) < 0f) (x1, x2) = (x2, x1);
                        tris.Add(x0); tris.Add(x1); tris.Add(x2);
                    }
                }
            }
            // 벽: 발치에서 위로 비스듬히 갈라 오른다
            for (int i = 0; i < 9; i++)
            {
                bool right = i % 2 == 0;
                float a = right ? R(0.01f, 0.07f) : 0.5f - R(0.01f, 0.07f);
                float z = Mathf.Lerp(-s.back + 3f, s.mouth - 2f, (i + R(0f, 1f)) / 9f);
                Crack(a, z, 6 + rng.Next(5), R(0.07f, 0.16f), (right ? 1f : -1f) * R(0.012f, 0.022f), R(-0.4f, 0.4f), false, 0);
            }
            // 바닥: 벽 쪽 가장자리를 따라 (가운데 달리는 길은 비운다)
            for (int i = 0; i < 4; i++)
            {
                float xf = (i % 2 == 0 ? 1f : -1f) * R(0.55f, 0.75f);
                float z = Mathf.Lerp(-s.back + 4f, s.mouth - 4f, (i + R(0f, 1f)) / 4f);
                if (Mathf.Abs(xf * s.halfW) < clearHalf + 0.6f) continue;
                Crack(FloorA(xf), z, 5 + rng.Next(3), R(0.06f, 0.12f), R(-0.004f, 0.004f), R(0.5f, 0.8f), true, 0);
            }
            if (verts.Count > 0)
            {
                var mesh = Finish("EmberCracks", verts, null, new[] { tris });
                NestBed.Piece(root, "EmberCracks", Vector3.zero, Quaternion.identity, Vector3.one, mesh, shadows: false, glow);
            }
            // 무너진 바위 틈의 불씨
            var boulders = new List<Transform>();
            foreach (Transform t in root)
                if (t.name == "CaveBoulder") boulders.Add(t);
            foreach (var t in boulders)
            {
                if (rng.NextDouble() < 0.4) continue;
                for (int k = 0; k < 2; k++)
                {
                    float sz = R(0.18f, 0.36f);
                    var at = t.localPosition + new Vector3(R(-0.9f, 0.9f), -t.localScale.y * 0.3f, R(-0.9f, 0.9f));
                    NestBed.Piece(root, "Ember", at, Quaternion.Euler(R(0f, 360f), R(0f, 360f), 0f), new Vector3(sz * 1.3f, sz * 0.7f, sz),
                        Rubble(k), shadows: false, glow, glow);
                }
            }
        }

        /// <summary>달빛 고원: 벽 발치와 벽의 움푹한 곳에서 수정 무더기가 자라 나온다 (큰 것 하나 둘레로 잔 수정이 부챗살처럼 퍼진다)</summary>
        static void DressFrost(Transform root, Shape s, Palette p, Func<Color, Material> mat, System.Random rng, float clearHalf, float bedClear)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var crystal = RockMesh.Crystal();
            var gem = mat(p.accent);
            var gem2 = mat(Color.Lerp(p.accent, new Color(0.62f, 0.55f, 0.95f), 0.6f));
            void Cluster(float a, float z, float size, int count)
            {
                var at = Point(s, a, z);
                var inward = Inward(s, a, z);
                var grow = (inward * 0.75f + Vector3.up * 0.45f).normalized;
                for (int k = 0; k < count; k++)
                {
                    float sz = k == 0 ? size : size * R(0.3f, 0.65f);
                    var dir = (grow + new Vector3(R(-0.6f, 0.6f), R(-0.2f, 0.4f), R(-0.6f, 0.6f)) * (k == 0 ? 0.25f : 1f)).normalized;
                    if (Vector3.Dot(dir, inward) < 0.15f) dir = (dir + inward).normalized;
                    var basePos = at + (Vector3.Cross(inward, Vector3.forward).normalized * R(-0.3f, 0.3f) + Vector3.forward * R(-0.3f, 0.3f)) * size * 0.5f;
                    // 밑동 4분의 1을 바위 속에 묻는다
                    NestBed.Piece(root, "CaveCrystal", basePos - dir * (sz * 0.22f), Quaternion.FromToRotation(Vector3.up, dir), new Vector3(sz * 0.42f, sz, sz * 0.42f),
                        crystal, shadows: false, k % 3 == 1 ? gem2 : gem);
                }
            }
            for (int i = 0; i < 8; i++)
            {
                bool right = i % 2 == 0;
                float z = Mathf.Lerp(-s.back + 3f, s.mouth - 1.5f, (i + R(0.1f, 0.9f)) / 8f);
                if (i % 3 == 2)
                {
                    // 벽의 움푹한 곳
                    float a = right ? R(0.07f, 0.14f) : 0.5f - R(0.07f, 0.14f);
                    Cluster(a, z, R(1f, 1.8f), 4 + rng.Next(3));
                }
                else
                {
                    float xf = (right ? 1f : -1f) * R(0.8f, 0.92f);
                    var at = Point(s, FloorA(xf), z);
                    if (Mathf.Abs(at.x) < clearHalf + 1f || new Vector2(at.x, at.z).magnitude < bedClear) continue;
                    Cluster(FloorA(xf), z, R(1.2f, 2.4f), 5 + rng.Next(4));
                }
            }
            // 입구 양옆 (밖에서도 보인다)
            Cluster(0.015f, s.mouth - 0.6f, 2.2f, 6);
            Cluster(0.485f, s.mouth - 0.6f, 2f, 6);
            // 바닥에 낀 서리
            for (int i = 0; i < 5; i++)
            {
                float xf = (i % 2 == 0 ? 1f : -1f) * R(0.45f, 0.8f);
                var at = Point(s, FloorA(xf), Mathf.Lerp(-s.back + 3f, s.mouth - 1f, R(0f, 1f)));
                if (Mathf.Abs(at.x) < clearHalf) continue;
                NestBed.Piece(root, "CaveFrost", at + Vector3.up * 0.018f, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one,
                    RockMesh.Patch(R(0.5f, 1f), s.seed + 120 + i, 18), shadows: false, mat(Color.Lerp(p.accent, Color.white, 0.55f)), mat(Color.Lerp(p.accent, p.floor, 0.5f)));
            }
        }
    }
}
