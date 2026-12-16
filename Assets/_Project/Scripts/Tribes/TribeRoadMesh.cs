using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 종족 길의 바닥 (R-403). 땅 높이를 따라 깔리는 띠 메시를 칸마다 따로 색칠한다.
    /// 종족과 상관없이 모두 같은 흙길이다 (R-428): 다져진 갈색 흙에 바퀴·발자국에 팬 두 줄이 옅게 나 있고,
    /// 가장자리는 흙과 풀이 섞여 땅으로 스며든다. 물 위는 건너뛴다(여울). 콜라이더는 없다.
    /// </summary>
    public static class TribeRoadMesh
    {
        // 팔레트 (한 줄 텍스처의 칸 번호)
        static readonly Color[] Palette =
        {
            // 0~4 다져진 흙 (서로 가까운 빛깔이라 칸이 튀지 않고 흙결처럼 보인다)
            Hex("8a6a4c"), Hex("917152"), Hex("85664a"), Hex("957657"), Hex("8d6d4f"),
            // 5~6 팬 자국 (조금 짙은 흙)
            Hex("76583f"), Hex("7b5d43"),
            // 7 길 가장자리 (흙 + 풀) · 8 길가 (풀 섞인 흙, 땅으로 사라짐)
            Hex("7f6e4b"), Hex("6f7447"),
            // 9 군데군데 박힌 잔돌
            Hex("9c9384"),
        };

        static Texture2D _palette;
        static Material _material;

        static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            return c;
        }

        public static Material Material
        {
            get
            {
                if (_material) return _material;
                _palette = new Texture2D(32, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "TribeRoadPalette" };
                for (int i = 0; i < 32; i++) _palette.SetPixel(i, 0, i < Palette.Length ? Palette[i] : Color.magenta);
                _palette.Apply(false, true);
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) shader = Shader.Find("Standard");
                _material = new Material(shader) { name = "TribeRoad" };
                if (_material.HasProperty("_BaseMap")) _material.SetTexture("_BaseMap", _palette);
                if (_material.HasProperty("_MainTex")) _material.SetTexture("_MainTex", _palette);
                if (_material.HasProperty("_Smoothness")) _material.SetFloat("_Smoothness", 0.08f);
                return _material;
            }
        }

        static Vector2 Uv(int idx) => new Vector2((idx + 0.5f) / 32f, 0.5f);

        /// <summary>가로 칸 수 (길 폭 안)</summary>
        public const int Columns = 4;
        /// <summary>한 줄(흙 한 칸)의 길이 (m)</summary>
        public const float RowLength = 1.3f;
        /// <summary>길 가장자리(흙 + 풀) 색 · 길가 색</summary>
        public const int EdgeColor = 7, ShoulderColor = 8;

        /// <summary>한 칸의 색 (가로 칸 · 세로 줄 · 시드)</summary>
        public static int CellColor(int col, int cols, int row, int seed)
        {
            uint h = (uint)(row * 73856093 ^ col * 19349663 ^ seed * 83492791);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            int r = (int)(h % 1000);
            // 두 줄로 팬 자국 (가로 칸 1과 cols-2), 군데군데 끊긴다
            if ((col == 1 || col == cols - 2) && r % 5 != 0) return 5 + r % 2;
            if (r < 25) return 9; // 잔돌
            return r % 5;
        }

        /// <summary>
        /// 길 하나를 메시로 만든다. points는 땅 위 가운데 선(이미 마을 위치에 맞춘 것), ground는 그 자리 땅 높이,
        /// skip은 그 자리를 비울지(물). 너무 크면 여러 메시로 나눈다
        /// </summary>
        public static List<GameObject> Build(Transform parent, string name, List<Vector3> points,
            System.Func<Vector3, float> ground, System.Func<Vector3, bool> skip, int seed)
        {
            var made = new List<GameObject>();
            if (points == null || points.Count < 2) return made;
            // 고른 간격으로 다시 찍는다
            var stations = new List<Vector3>();
            var dirs = new List<Vector3>();
            var dists = new List<float>();
            float total = 0f;
            for (int i = 0; i + 1 < points.Count; i++) total += Flat(points[i], points[i + 1]);
            const float step = RowLength * 0.5f;
            int n = Mathf.Max(2, Mathf.CeilToInt(total / step));
            int seg = 0;
            float segStart = 0f;
            for (int k = 0; k <= n; k++)
            {
                float d = total * k / n;
                while (seg < points.Count - 2 && segStart + Flat(points[seg], points[seg + 1]) < d)
                {
                    segStart += Flat(points[seg], points[seg + 1]);
                    seg++;
                }
                float len = Mathf.Max(1e-4f, Flat(points[seg], points[seg + 1]));
                var p = Vector3.Lerp(points[seg], points[seg + 1], Mathf.Clamp01((d - segStart) / len));
                var dir = points[seg + 1] - points[seg];
                dir.y = 0f;
                stations.Add(p);
                dirs.Add(dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward);
                dists.Add(d);
            }
            // 방향을 조금 부드럽게 (굽는 곳에서 칸이 겹치지 않게)
            for (int pass = 0; pass < 2; pass++)
                for (int k = 1; k + 1 < dirs.Count; k++)
                    dirs[k] = (dirs[k - 1] + dirs[k] * 2f + dirs[k + 1]).normalized;

            float hw = TribeRoutes.RoadHalfWidth;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            Vector3[] prev = null, cur;
            bool prevOk = false;
            float rowAcc = 0f;
            int row = 0;
            // 가로 단면: [길가 바깥, 길가 안, 가장자리 안, 칸 경계들..., 가장자리 안, 길가 안, 길가 바깥]
            const int cols = Columns;
            const float edge = 0.3f;
            for (int k = 0; k < stations.Count; k++)
            {
                var side = new Vector3(dirs[k].z, 0f, -dirs[k].x);
                var c = stations[k];
                bool ok = !skip(c) && !skip(c + side * hw) && !skip(c - side * hw);
                float gy = ground(c);
                float gl = ground(c - side * (hw + 0.8f));
                float gr = ground(c + side * (hw + 0.8f));
                int across = cols + 6;
                cur = new Vector3[across + 1];
                float[] xs = new float[across + 1];
                // 길가는 자리마다 폭이 조금씩 달라 가장자리가 반듯한 띠로 보이지 않는다
                float wob = Mathf.PerlinNoise(dists[k] * 0.11f + seed * 0.37f, 3.1f);
                float wob2 = Mathf.PerlinNoise(dists[k] * 0.11f + seed * 0.37f, 9.7f);
                xs[0] = -(hw + 0.7f + 0.8f * wob);
                xs[1] = -(hw + 0.1f + 0.3f * wob);
                xs[2] = -hw;
                for (int j = 0; j <= cols; j++) xs[3 + j] = -hw + edge + (2f * (hw - edge)) * j / cols;
                xs[cols + 4] = hw;
                xs[cols + 5] = hw + 0.1f + 0.3f * wob2;
                xs[cols + 6] = hw + 0.7f + 0.8f * wob2;
                for (int j = 0; j <= across; j++)
                {
                    float x = xs[j];
                    float u = Mathf.InverseLerp(-(hw + 0.8f), hw + 0.8f, x);
                    float baseY = u < 0.5f ? Mathf.Lerp(gl, gy, u * 2f) : Mathf.Lerp(gy, gr, (u - 0.5f) * 2f);
                    // 바깥 끝은 땅속으로 묻혀 길가가 땅과 이어진다. 흙길이라 턱(연석)은 없다
                    float lift = j == 0 || j == across ? -0.12f : (j == 1 || j == across - 1) ? 0.05f : 0.08f;
                    // 가운데가 살짝 볼록 (물 빠짐)
                    if (j >= 3 && j <= cols + 3) lift += 0.04f * (1f - Mathf.Abs(x) / hw);
                    cur[j] = c + side * x + Vector3.up * (baseY - c.y + lift);
                }
                if (prev != null && prevOk && ok)
                {
                    rowAcc += Flat(stations[k - 1], stations[k]);
                    if (rowAcc >= RowLength * 0.999f || k == stations.Count - 1)
                    {
                        // 한 줄 = prev ~ cur
                        for (int j = 0; j < across; j++)
                        {
                            int color;
                            if (j == 0 || j == across - 1) color = ShoulderColor;
                            else if (j == 1 || j == across - 2 || j == 2 || j == across - 3) color = EdgeColor;
                            else color = CellColor(j - 3, cols, row, seed);
                            Quad(verts, uvs, tris, prev[j], prev[j + 1], cur[j + 1], cur[j], color);
                        }
                        prev = cur;
                        rowAcc = 0f;
                        row++;
                    }
                    if (verts.Count > 60000)
                    {
                        made.Add(Emit(parent, name + "_" + made.Count, verts, uvs, tris));
                        verts.Clear(); uvs.Clear(); tris.Clear();
                    }
                    prevOk = ok;
                    continue;
                }
                prev = cur;
                prevOk = ok;
                rowAcc = 0f;
            }
            if (verts.Count > 0) made.Add(Emit(parent, name + "_" + made.Count, verts, uvs, tris));
            return made;
        }

        static void Quad(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            var u = Uv(color);
            uv.Add(u); uv.Add(u); uv.Add(u); uv.Add(u);
            // 위에서 보이게 (a→b가 가로, a→d가 앞으로)
            t.Add(i); t.Add(i + 2); t.Add(i + 1);
            t.Add(i); t.Add(i + 3); t.Add(i + 2);
        }

        static GameObject Emit(Transform parent, string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
