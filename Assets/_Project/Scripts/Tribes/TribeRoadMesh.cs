using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 종족 길의 바닥 (R-403). 땅 높이를 따라 깔리는 띠 메시를 칸(돌·흙·판석)마다 따로 색칠해 각진 포장처럼 보이게 한다.
    /// - 사람: 회색 자갈 포장 (한 줄씩 엇갈린 돌 + 밝은 연석), 가장자리는 흙.
    /// - 오크: 다져진 붉은 흙길 + 바퀴·발자국에 팬 두 줄, 가장자리는 짓밟힌 풀.
    /// - 엘프: 흰 대리석 판석 (두 칸씩 큰 판) 사이로 이끼, 가장자리는 이끼 낀 풀.
    /// 경계 길은 가운데에서 닦은 종족이 바뀐다. 물 위는 건너뛴다(여울). 콜라이더는 없다.
    /// </summary>
    public static class TribeRoadMesh
    {
        // 팔레트 (한 줄 텍스처의 칸 번호)
        static readonly Color[] Palette =
        {
            // 0~4 사람 자갈
            Hex("8e9190"), Hex("a3a49e"), Hex("7f8586"), Hex("b0aca1"), Hex("969b97"),
            // 5 사람 연석 · 6 사람 길가 흙
            Hex("c4c0b3"), Hex("8a7457"),
            // 7~9 오크 흙 · 10 오크 팬 자국 · 11 오크 길가 풀
            Hex("8c5f42"), Hex("96694a"), Hex("7f553b"), Hex("5e3f2d"), Hex("6e7a45"),
            // 12~14 엘프 판석 · 15 엘프 이끼 · 16 엘프 길가 풀
            Hex("e3e1d6"), Hex("d5d4c8"), Hex("ecebe2"), Hex("6f9a6a"), Hex("5d8c62"),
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

        /// <summary>한 칸의 색 (종족 · 가로 칸 · 세로 줄 · 시드)</summary>
        public static int CellColor(Tribe t, int col, int cols, int row, int seed)
        {
            uint h = (uint)(row * 73856093 ^ col * 19349663 ^ seed * 83492791);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            int r = (int)(h % 1000);
            switch (t)
            {
                case Tribe.Human:
                    return r % 5;
                case Tribe.Orc:
                {
                    // 두 줄로 팬 자국 (가로 칸 1과 cols-2)
                    if ((col == 1 || col == cols - 2) && r % 7 != 0) return 10;
                    return 7 + r % 3;
                }
                default:
                {
                    if (r < 140) return 15; // 판석 사이 이끼
                    return 12 + r % 3;
                }
            }
        }

        public static int CurbColor(Tribe t) => t == Tribe.Human ? 5 : t == Tribe.Orc ? 9 : 13;
        public static int ShoulderColor(Tribe t) => t == Tribe.Human ? 6 : t == Tribe.Orc ? 11 : 16;
        public static int Columns(Tribe t) => t == Tribe.Human ? 5 : t == Tribe.Orc ? 4 : 3;
        /// <summary>한 줄(돌 한 칸)의 길이 (m)</summary>
        public static float RowLength(Tribe t) => t == Tribe.Human ? 0.9f : t == Tribe.Orc ? 1.6f : 1.4f;

        /// <summary>
        /// 길 하나를 메시로 만든다. points는 땅 위 가운데 선(이미 마을 위치에 맞춘 것), ground는 그 자리 땅 높이,
        /// skip은 그 자리를 비울지(물). 너무 크면 여러 메시로 나눈다
        /// </summary>
        public static List<GameObject> Build(Transform parent, string name, List<Vector3> points, TribeRoad road, float borderAt,
            System.Func<Vector3, float> ground, System.Func<Vector3, bool> skip, int seed)
        {
            var made = new List<GameObject>();
            if (points == null || points.Count < 2) return made;
            // 고른 간격으로 다시 찍는다 (줄 길이는 종족마다 다르니 가장 짧은 0.9m 기준)
            var stations = new List<Vector3>();
            var dirs = new List<Vector3>();
            var dists = new List<float>();
            float total = 0f;
            for (int i = 0; i + 1 < points.Count; i++) total += Flat(points[i], points[i + 1]);
            const float step = 0.9f;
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
            Tribe prevTribe = road.tribe;
            float rowAcc = 0f;
            int row = 0;
            // 가로 단면: [길가 바깥, 길가 안(연석 밖), 연석 안, 칸 경계들..., 연석 안, 연석 밖, 길가 바깥]
            for (int k = 0; k < stations.Count; k++)
            {
                var tribe = road.border && dists[k] > borderAt ? road.other : road.tribe;
                int cols = Columns(tribe);
                var side = new Vector3(dirs[k].z, 0f, -dirs[k].x);
                var c = stations[k];
                bool ok = !skip(c) && !skip(c + side * hw) && !skip(c - side * hw);
                float gy = ground(c);
                float gl = ground(c - side * (hw + 0.8f));
                float gr = ground(c + side * (hw + 0.8f));
                // 칸 수가 바뀌면(경계) 이 자리에서 새로 시작한다
                int across = cols + 5;
                cur = new Vector3[across + 1];
                float curb = tribe == Tribe.Human ? 0.35f : tribe == Tribe.Elf ? 0.22f : 0f;
                float[] xs = new float[across + 1];
                xs[0] = -(hw + 1.1f);
                xs[1] = -(hw + 0.15f);
                xs[2] = -hw;
                for (int j = 0; j <= cols; j++) xs[3 + j] = -hw + curb + (2f * (hw - curb)) * j / cols;
                xs[cols + 3] = hw;
                xs[cols + 4] = hw + 0.15f;
                xs[cols + 5] = hw + 1.1f;
                // 연석 칸이 없는 오크는 2·3번이 겹치니 살짝 벌린다
                if (curb <= 0f) { xs[2] = -hw + 0.01f; xs[cols + 3] = hw - 0.01f; xs[3] = -hw + 0.02f; xs[cols + 2] = hw - 0.02f; }
                for (int j = 0; j <= across; j++)
                {
                    float x = xs[j];
                    float u = Mathf.InverseLerp(-(hw + 0.8f), hw + 0.8f, x);
                    float baseY = u < 0.5f ? Mathf.Lerp(gl, gy, u * 2f) : Mathf.Lerp(gy, gr, (u - 0.5f) * 2f);
                    float lift = j == 0 || j == across ? -0.12f : (j == 1 || j == across - 1) ? 0.04f : (j == 2 || j == across - 2) ? 0.1f + (curb > 0f ? 0.08f : 0f) : 0.08f;
                    // 가운데가 살짝 볼록 (물 빠짐)
                    if (j >= 3 && j <= cols + 3) lift += 0.04f * (1f - Mathf.Abs(x) / hw);
                    cur[j] = c + side * x + Vector3.up * (baseY - c.y + lift);
                }
                if (prev != null && prevOk && ok && prev.Length == cur.Length && prevTribe == tribe)
                {
                    rowAcc += Flat(stations[k - 1], stations[k]);
                    if (rowAcc >= RowLength(tribe) * 0.999f || k == stations.Count - 1)
                    {
                        // 한 줄 = prev ~ cur
                        for (int j = 0; j < across; j++)
                        {
                            int color;
                            if (j == 0 || j == across - 1) color = ShoulderColor(tribe);
                            else if (j == 1 || j == across - 2) color = ShoulderColor(tribe);
                            else if (j == 2 || j == across - 3) color = curb > 0f ? CurbColor(tribe) : CellColor(tribe, j - 2, cols, row, seed);
                            else
                            {
                                int col = j - 2;
                                // 사람 자갈은 한 줄씩 엇갈려 쌓은 것처럼, 엘프 판석은 두 줄이 한 판
                                int r2 = tribe == Tribe.Elf ? row / 2 : row;
                                int cc = tribe == Tribe.Human && row % 2 == 1 ? col + 7 : col;
                                color = CellColor(tribe, cc, cols, r2, seed);
                            }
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
                    prevTribe = tribe;
                    continue;
                }
                prev = cur;
                prevOk = ok;
                prevTribe = tribe;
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
