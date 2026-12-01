using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 둥지와 출발 길에 쓰는 다듬은 메시: 나뭇가지를 엮은 새둥지, 가장자리가 들쭉날쭉한 길 띠, 풀 포기, 작은 꽃.
    /// 상자·공을 늘어놓는 대신 곡선을 따라 깎은 메시라서 윤곽이 각지지 않는다. 같은 seed면 언제나 같은 모양이다.
    /// 좌표는 모두 둥지 기준: 원점 = 둥지 바닥 가운데, +z = 달려 나가는 쪽.
    /// </summary>
    public static class NestCraftMesh
    {
        static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        static Mesh Finish(string name, List<Vector3> verts, List<int>[] groups, List<Vector3> normals = null)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.subMeshCount = groups.Length;
            for (int g = 0; g < groups.Length; g++) mesh.SetTriangles(groups[g], g);
            if (normals != null) mesh.SetNormals(normals);
            else mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>곡선 path를 따라 굵기 radius인 관을 붙인다 (양 끝은 막는다). 바깥을 보게 감는다</summary>
        static void Tube(List<Vector3> verts, List<int> tris, IList<Vector3> path, IList<float> radius, int sides)
        {
            int start = verts.Count, n = path.Count;
            for (int i = 0; i < n; i++)
            {
                var t = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                var side = Vector3.Cross(t, Vector3.up);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(t, Vector3.right);
                side.Normalize();
                var up = Vector3.Cross(side, t);
                for (int s = 0; s < sides; s++)
                {
                    float a = (float)s / sides * Mathf.PI * 2f;
                    verts.Add(path[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius[i]);
                }
            }
            for (int i = 0; i < n - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                int a = start + i * sides + s, b = start + i * sides + s1, c = a + sides, d = b + sides;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
            // 끝 막기
            int head = verts.Count;
            verts.Add(path[0]);
            int tail = verts.Count;
            verts.Add(path[n - 1]);
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                tris.Add(head); tris.Add(start + s); tris.Add(start + s1);
                int last = start + (n - 1) * sides;
                tris.Add(tail); tris.Add(last + s1); tris.Add(last + s);
            }
        }

        // ───────── 새둥지 ─────────

        /// <summary>
        /// 나뭇가지(갈대)를 엮은 새둥지. 안쪽 반지름 inner, 바깥 반지름 outer, 테두리 높이 height.
        /// 앞쪽(+z)은 gapDeg만큼 트여 있고, 트인 곳으로 갈수록 테두리가 낮아진다 → 드래곤이 둥지 턱을 넘지 않고 평평하게 달려 나간다.
        /// 가지마다 한쪽으로 휘감기며 오르내리고, 바깥으로 삐죽 나온 잔가지가 섞인다. 색 묶음 3개 (가지 색 세 가지).
        /// </summary>
        public static Mesh WovenNest(float inner, float outer, float height, float gapDeg, int seed, int strands = 110, int sticks = 22)
        {
            var rng = new System.Random(seed);
            var verts = new List<Vector3>();
            var groups = new[] { new List<int>(), new List<int>(), new List<int>() };
            float gap = gapDeg * Mathf.Deg2Rad, open = Mathf.PI * 2f - gap * 2f;
            float scale = outer / 4.5f;
            var path = new List<Vector3>();
            var rad = new List<float>();
            Vector3 Point(float phi, float tt, float wobble)
            {
                // 트인 곳 가까이에서는 테두리가 낮아진다
                float fromGap = Mathf.Min(phi - gap, Mathf.PI * 2f - gap - phi);
                float low = Mathf.SmoothStep(0.22f, 1f, Mathf.Clamp01(fromGap / 0.95f));
                float r = Mathf.Lerp(inner, outer, Mathf.Pow(tt, 0.8f)) + height * 0.25f * Mathf.Sin(tt * Mathf.PI) + wobble;
                return new Vector3(Mathf.Sin(phi) * r, height * tt * low, Mathf.Cos(phi) * r);
            }
            for (int i = 0; i < strands; i++)
            {
                path.Clear();
                rad.Clear();
                float t0 = Mathf.Pow((float)rng.NextDouble(), 0.7f);
                float span = Mathf.Min(open, Rand(rng, 0.9f, 2.2f));
                float begin = gap + Rand(rng, 0f, open - span);
                float phase = Rand(rng, 0f, Mathf.PI * 2f), wave = Rand(rng, 0.07f, 0.2f), turns = Rand(rng, 0.8f, 1.8f);
                float thick = Rand(rng, 0.055f, 0.1f) * scale;
                const int seg = 14;
                for (int j = 0; j <= seg; j++)
                {
                    float u = (float)j / seg;
                    float phi = begin + span * u;
                    float tt = Mathf.Clamp01(t0 + wave * Mathf.Sin(u * Mathf.PI * 2f * turns + phase));
                    float wob = RockMesh.Noise(new Vector3(phi * 2.3f, tt * 3.1f, i * 0.71f)) * 0.16f * scale;
                    var p = Point(phi, tt, wob);
                    p.y += thick * 0.8f;
                    path.Add(p);
                    rad.Add(thick * (0.4f + 0.6f * Mathf.Sin(u * Mathf.PI)));
                }
                Tube(verts, groups[i % 3], path, rad, 5);
            }
            // 바깥으로 삐죽 나온 잔가지
            for (int k = 0; k < sticks; k++)
            {
                path.Clear();
                rad.Clear();
                float phi = gap + 0.3f + Rand(rng, 0f, open - 0.6f);
                float tt = Rand(rng, 0.35f, 0.95f);
                var root = Point(phi, tt, 0f);
                var outward = new Vector3(Mathf.Sin(phi), 0f, Mathf.Cos(phi));
                var along = new Vector3(Mathf.Cos(phi), 0f, -Mathf.Sin(phi));
                var dir = (outward * Rand(rng, 0.6f, 1f) + along * Rand(rng, -0.8f, 0.8f) + Vector3.up * Rand(rng, -0.15f, 0.55f)).normalized;
                var bend = Vector3.up * Rand(rng, -0.25f, 0.2f);
                float len = Rand(rng, 0.7f, 1.7f) * scale, thick = Rand(rng, 0.035f, 0.06f) * scale;
                const int seg = 5;
                for (int j = 0; j <= seg; j++)
                {
                    float u = (float)j / seg;
                    path.Add(root - outward * 0.4f * scale + (dir * u + bend * u * u) * len);
                    rad.Add(thick * (1f - 0.75f * u));
                }
                Tube(verts, groups[k % 3], path, rad, 4);
            }
            return Finish("WovenNest", verts, groups);
        }

        // ───────── 바위굴 둥지 ─────────

        // ───────── 길 띠·풀·꽃 ─────────

        /// <summary>
        /// 납작한 띠: z = 0 ~ length를 따라 깐다. 가장자리가 들쭉날쭉하고 끝은 둥글게 좁아진다 (roundStart · roundEnd).
        /// 원점 = 시작선 가운데, y = 0, 위를 본다. 색 묶음 1개.
        /// </summary>
        public static Mesh Ribbon(float length, float halfWidth, float rough, int seed, bool roundStart = true, bool roundEnd = true, int rows = 0, int cols = 6)
        {
            if (rows <= 0) rows = Mathf.Clamp(Mathf.CeilToInt(length / 0.6f), 4, 60);
            var off = new Vector3(seed * 0.61f, 0f, seed * 0.23f);
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            float ends = Mathf.Max(0.05f, halfWidth * 0.9f);
            for (int r = 0; r <= rows; r++)
            {
                float z = length * r / rows;
                float taper = 1f;
                if (roundStart) taper = Mathf.Min(taper, Mathf.Sqrt(Mathf.Clamp01(z / ends)));
                if (roundEnd) taper = Mathf.Min(taper, Mathf.Sqrt(Mathf.Clamp01((length - z) / ends)));
                taper = Mathf.Max(taper, 0.04f);
                float left = halfWidth * taper * (1f + rough * RockMesh.Fbm(new Vector3(z * 0.45f, 1.7f, 0f) + off, 3));
                float right = halfWidth * taper * (1f + rough * RockMesh.Fbm(new Vector3(z * 0.45f, 8.9f, 0f) + off, 3));
                float sway = rough * halfWidth * 0.3f * RockMesh.Noise(new Vector3(z * 0.2f, 4.4f, 0f) + off);
                for (int c = 0; c <= cols; c++)
                {
                    float x = Mathf.Lerp(-left, right, (float)c / cols) + sway;
                    verts.Add(new Vector3(x, 0f, z));
                    normals.Add(Vector3.up);
                }
            }
            var tris = new List<int>();
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int a = r * (cols + 1) + c, b = a + 1, d = a + cols + 1, e = d + 1;
                tris.Add(a); tris.Add(d); tris.Add(b);
                tris.Add(b); tris.Add(d); tris.Add(e);
            }
            return Finish("Ribbon", verts, new[] { tris }, normals);
        }

        /// <summary>
        /// 풀 포기 (높이 1쯤, 원점 = 밑동). 가늘어지며 바깥으로 휘는 잎 여러 장. 앞뒤 양면, 빛은 위에서 받는 것처럼(법선 위).
        /// 색 묶음 2개: 0 = 짙은 잎, 1 = 밝은 잎.
        /// </summary>
        public static Mesh Tuft(int seed, int blades = 9)
        {
            var rng = new System.Random(seed);
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var groups = new[] { new List<int>(), new List<int>() };
            const int seg = 4;
            for (int i = 0; i < blades; i++)
            {
                float a = Rand(rng, 0f, Mathf.PI * 2f);
                var outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-outDir.z, 0f, outDir.x);
                var root = outDir * Rand(rng, 0f, 0.12f);
                float h = Rand(rng, 0.55f, 1f), lean = Rand(rng, 0.15f, 0.55f), w = Rand(rng, 0.035f, 0.06f);
                int start = verts.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float u = (float)s / seg;
                    var c = root + Vector3.up * (h * u) + outDir * (lean * u * u);
                    float half = w * (1f - u);
                    verts.Add(c - side * half); normals.Add(Vector3.up);
                    verts.Add(c + side * half); normals.Add(Vector3.up);
                }
                var tris = groups[i % 2];
                for (int s = 0; s < seg; s++)
                {
                    int p = start + s * 2;
                    // 앞면과 뒷면
                    tris.Add(p); tris.Add(p + 2); tris.Add(p + 1);
                    tris.Add(p + 1); tris.Add(p + 2); tris.Add(p + 3);
                    tris.Add(p); tris.Add(p + 1); tris.Add(p + 2);
                    tris.Add(p + 1); tris.Add(p + 3); tris.Add(p + 2);
                }
            }
            return Finish("GrassTuft", verts, groups, normals);
        }

        /// <summary>작은 꽃 (지름 1쯤, 원점 = 꽃 가운데, 위를 본다). 꽃잎 다섯 장과 가운데. 색 묶음 2개: 0 = 꽃잎, 1 = 가운데</summary>
        public static Mesh Flower()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var petals = new List<int>();
            var heart = new List<int>();
            const int count = 5;
            for (int i = 0; i < count; i++)
            {
                float a = (float)i / count * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var s = new Vector3(-d.z, 0f, d.x);
                int b = verts.Count;
                verts.Add(d * 0.08f);
                verts.Add(d * 0.28f + s * 0.17f + Vector3.up * 0.04f);
                verts.Add(d * 0.5f + Vector3.up * 0.08f);
                verts.Add(d * 0.28f - s * 0.17f + Vector3.up * 0.04f);
                for (int k = 0; k < 4; k++) normals.Add(Vector3.up);
                petals.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3, b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            int c = verts.Count;
            verts.Add(Vector3.up * 0.06f);
            normals.Add(Vector3.up);
            for (int i = 0; i < 8; i++)
            {
                float a = (float)i / 8 * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.12f, 0.05f, Mathf.Sin(a) * 0.12f));
                normals.Add(Vector3.up);
            }
            for (int i = 0; i < 8; i++)
            {
                int i1 = (i + 1) % 8;
                heart.Add(c); heart.Add(c + 1 + i1); heart.Add(c + 1 + i);
            }
            return Finish("Flower", verts, new[] { petals, heart }, normals);
        }
    }
}
