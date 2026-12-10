using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 자연스러운 지형 메시 만들기: 바위 덩이·바위산(메사)·산·언덕·땅 얼룩.
    /// 상자·공 같은 기본 도형을 늘어놓는 대신, 노이즈로 울퉁불퉁하게 만든 면을 각지게(면마다 평평하게) 깎아
    /// 로우폴리 바위 느낌을 낸다. 면마다 기울기·높이에 따라 색 묶음(서브메시)을 나눠 풀·바위·눈 색을 입힌다.
    /// 같은 seed면 언제나 같은 모양이다.
    /// </summary>
    public static class RockMesh
    {
        // ───────── 노이즈 ─────────

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(y * 668265263) ^ (uint)(z * 1274126177);
                h = (h ^ (h >> 13)) * 1103515245u;
                h ^= h >> 16;
                return (h & 0xffffff) / (float)0xffffff;
            }
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>3차원 값 노이즈 (-1 ~ 1)</summary>
        public static float Noise(Vector3 p)
        {
            int xi = Mathf.FloorToInt(p.x), yi = Mathf.FloorToInt(p.y), zi = Mathf.FloorToInt(p.z);
            float fx = Smooth(p.x - xi), fy = Smooth(p.y - yi), fz = Smooth(p.z - zi);
            float a = Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, zi), Hash(xi + 1, yi, zi), fx), Mathf.Lerp(Hash(xi, yi + 1, zi), Hash(xi + 1, yi + 1, zi), fx), fy);
            float b = Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, zi + 1), Hash(xi + 1, yi, zi + 1), fx), Mathf.Lerp(Hash(xi, yi + 1, zi + 1), Hash(xi + 1, yi + 1, zi + 1), fx), fy);
            return Mathf.Lerp(a, b, fz) * 2f - 1f;
        }

        /// <summary>여러 겹 노이즈 (-1 ~ 1 안팎): 큰 굴곡 위에 잔굴곡</summary>
        public static float Fbm(Vector3 p, int octaves = 3)
        {
            float sum = 0f, amp = 1f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise(p) * amp;
                total += amp;
                p = p * 2.03f + new Vector3(17.3f, 5.1f, 9.7f);
                amp *= 0.5f;
            }
            return sum / total;
        }

        // ───────── 각진 면으로 풀기 ─────────

        /// <summary>
        /// 꼭짓점을 공유하는 메시를 면마다 따로 떼어(평평한 면) 색 묶음별 서브메시로 나눈다.
        /// pick(면의 세 점, 면 법선) = 색 묶음 번호 (0 ~ groups-1).
        /// inside = 메시 안쪽의 한 점: 모든 면이 이 점에서 바깥을 보도록 감는 방향을 맞춘다 (면이 뒤집혀 안 보이는 일이 없게).
        /// </summary>
        public static Mesh Facet(string name, List<Vector3> verts, List<int> tris, int groups, Func<Vector3, Vector3, Vector3, Vector3, int> pick,
            Vector3? inside = null, IList<int> triGroup = null)
        {
            var outVerts = new List<Vector3>(tris.Count);
            var outNormals = new List<Vector3>(tris.Count);
            var subs = new List<int>[Mathf.Max(1, groups)];
            for (int i = 0; i < subs.Length; i++) subs[i] = new List<int>();
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                var n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) continue; // 넓이가 없는 면
                n.Normalize();
                if (inside.HasValue && Vector3.Dot(n, (a + b + c) / 3f - inside.Value) < 0f)
                {
                    (b, c) = (c, b);
                    n = -n;
                }
                int g = Mathf.Clamp(triGroup != null ? triGroup[i / 3] : pick != null ? pick(a, b, c, n) : 0, 0, subs.Length - 1);
                int at = outVerts.Count;
                outVerts.Add(a); outVerts.Add(b); outVerts.Add(c);
                outNormals.Add(n); outNormals.Add(n); outNormals.Add(n);
                subs[g].Add(at); subs[g].Add(at + 1); subs[g].Add(at + 2);
            }
            var mesh = new Mesh { name = name };
            if (outVerts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(outVerts);
            mesh.SetNormals(outNormals);
            mesh.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 꼭짓점을 나눠 쓰는 매끈한 메시 (면이 각져 보이지 않게 법선을 이웃 면끼리 고르게 섞는다).
        /// triGroup[i] = i번째 삼각형의 색 묶음. inside = 메시 안쪽의 한 점 (모든 면이 바깥을 보게 감는 방향을 맞춘다).
        /// </summary>
        /// <param name="rampHeight">0보다 크면 색 지도(<see cref="RampPixels"/>)용 UV를 싣는다: u = 면이 위를 보는 정도, v = 높이 / rampHeight</param>
        public static Mesh Shade(string name, List<Vector3> verts, List<int> tris, int groups, IList<int> triGroup, Vector3? inside = null, float rampHeight = 0f)
        {
            var normals = new Vector3[verts.Count];
            var subs = new List<int>[Mathf.Max(1, groups)];
            for (int i = 0; i < subs.Length; i++) subs[i] = new List<int>();
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                int ia = tris[i], ib = tris[i + 1], ic = tris[i + 2];
                Vector3 a = verts[ia], b = verts[ib], c = verts[ic];
                var n = Vector3.Cross(b - a, c - a); // 길이 = 넓이의 두 배: 넓은 면이 법선에 더 많이 실린다
                if (n.sqrMagnitude < 1e-10f) continue;
                if (inside.HasValue && Vector3.Dot(n, (a + b + c) / 3f - inside.Value) < 0f)
                {
                    (ib, ic) = (ic, ib);
                    n = -n;
                }
                normals[ia] += n; normals[ib] += n; normals[ic] += n;
                int g = Mathf.Clamp(triGroup != null ? triGroup[i / 3] : 0, 0, subs.Length - 1);
                subs[g].Add(ia); subs[g].Add(ib); subs[g].Add(ic);
            }
            for (int i = 0; i < normals.Length; i++)
                normals[i] = normals[i].sqrMagnitude > 1e-12f ? normals[i].normalized : Vector3.up;
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            if (rampHeight > 0f)
            {
                var uv = new List<Vector2>(verts.Count);
                for (int i = 0; i < verts.Count; i++)
                {
                    var v = verts[i];
                    // 높이에 잔굴곡을 조금 실어 눈·풀의 경계가 등고선처럼 반듯하지 않게
                    float wob = 0.035f * Noise(new Vector3(v.x * 0.013f, 2.7f, v.z * 0.013f));
                    uv.Add(new Vector2(Mathf.Clamp(normals[i].y, 0.02f, 0.98f), Mathf.Clamp(v.y / rampHeight + wob, 0.02f, 0.98f)));
                }
                mesh.SetUVs(0, uv);
            }
            mesh.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 산비탈 색 지도 (size × size 픽셀): 가로 = 면이 위를 보는 정도(0 = 수직 암벽, 1 = 평지), 세로 = 높이 비율(0 = 산자락, 1 = 꼭대기).
        /// 가파르면 암벽, 완만하면 바위 비탈, 낮고 평평하면 풀, 높고 완만하면 눈. 색이 꼭짓점 사이에서 서서히 바뀌어
        /// 면 단위로 칠할 때의 톱니 경계가 생기지 않는다.
        /// </summary>
        public static Color32[] RampPixels(Color grass, Color rock, Color cliff, Color snow, float snowFrom, float grassTo, int size = 64)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float up = (x + 0.5f) / size, h = (y + 0.5f) / size;
                var c = Color.Lerp(cliff, rock, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.74f, up)));
                float g = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(grassTo - 0.05f, grassTo + 0.07f, h))) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 0.9f, up));
                var meadow = Color.Lerp(grass, new Color(.74f, .76f, .42f), .29f * Mathf.SmoothStep(0f, 1f, h));
                c = Color.Lerp(c, meadow, g);
                float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(snowFrom - 0.05f, snowFrom + 0.07f, h)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.62f, up));
                c = Color.Lerp(c, snow, s);
                c.a = 1f;
                px[y * size + x] = c;
            }
            return px;
        }

        static void Quad(List<int> tris, int a, int b, int c, int d)
        {
            // a-b 아래 줄, c-d 윗줄 (a 위가 c). 바깥에서 봤을 때 시계 방향
            tris.Add(a); tris.Add(c); tris.Add(b);
            tris.Add(b); tris.Add(c); tris.Add(d);
        }

        // ───────── 바위 덩이 ─────────

        /// <summary>
        /// 울퉁불퉁한 바위 덩이 (지름 1쯤, 원점이 가운데). 색 묶음 2개: 0 = 옆·아래(바위), 1 = 위를 보는 면(이끼·흙).
        /// rough = 울퉁불퉁한 정도 (0.15 = 둥글둥글, 0.4 = 거칠게).
        /// </summary>
        public static Mesh Blob(int seed, float rough = 0.28f, int segments = 12, int rings = 8)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.731f, seed * 1.37f, seed * 0.419f);
            for (int i = 0; i <= rings; i++)
            {
                float v = (float)i / rings;
                float lat = (v - 0.5f) * Mathf.PI;
                for (int j = 0; j <= segments; j++)
                {
                    float lon = (float)(j % segments) / segments * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    float r = 0.5f * (1f + rough * Fbm(d * 1.9f + off, 3) + rough * 0.35f * Noise(d * 5.3f + off));
                    verts.Add(d * r);
                }
            }
            for (int i = 0; i < rings; i++)
            for (int j = 0; j < segments; j++)
            {
                int a = i * (segments + 1) + j, b = a + 1, c = a + segments + 1, d = c + 1;
                Quad(tris, b, a, d, c);
            }
            return Facet("RockBlob", verts, tris, 2, (a, b, c, n) => n.y > 0.55f ? 1 : 0, Vector3.zero);
        }

        // ───────── 둥지 바위산 ─────────

        /// <summary>경기장 모양(양 끝이 둥근 긴 네모) 둘레의 점과 바깥 방향. u = 0~1 한 바퀴, z0~z1 = 곧은 구간, half = 반폭</summary>
        static void Stadium(float u, float half, float z0, float z1, out Vector3 point, out Vector3 normal)
        {
            float straight = Mathf.Max(0.01f, z1 - z0), arc = Mathf.PI * half;
            float total = 2f * straight + 2f * arc, d = Mathf.Repeat(u, 1f) * total;
            if (d < straight)
            {
                point = new Vector3(half, 0f, z0 + d);
                normal = Vector3.right;
            }
            else if (d < straight + arc)
            {
                float a = (d - straight) / half;
                normal = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                point = new Vector3(0f, 0f, z1) + normal * half;
            }
            else if (d < 2f * straight + arc)
            {
                point = new Vector3(-half, 0f, z1 - (d - straight - arc));
                normal = Vector3.left;
            }
            else
            {
                float a = Mathf.PI + (d - 2f * straight - arc) / half;
                normal = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                point = new Vector3(0f, 0f, z0) + normal * half;
            }
        }

        /// <summary>
        /// 둥지 바위산: 위가 평평한(둥지·도움닫기 자리) 길쭉한 바위 봉우리. 평평한 꼭대기는 y = height, x는 ±half, z는 z0 ~ z1 (+z = 달려 나가는 쪽).
        /// 아래로 갈수록 층층이 넓어지고 울퉁불퉁하다. 달려 나가는 쪽 끝은 뛰어내리기 좋게 가파르다.
        /// 색 묶음 3개: 0 = 꼭대기 바닥, 1 = 바위 벽, 2 = 턱에 쌓인 흙·이끼(위를 보는 비탈).
        /// </summary>
        public static Mesh Mesa(float half, float z0, float z1, float height, int seed, float flare = 0.9f)
        {
            const int around = 44, levels = 9;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.37f, seed * 0.91f, seed * 1.73f);
            float reach = Mathf.Max(8f, height * flare);
            for (int l = 0; l <= levels; l++)
            {
                float t = (float)l / levels; // 0 = 꼭대기, 1 = 땅
                float y = height * (1f - t);
                for (int k = 0; k < around; k++)
                {
                    float u = (float)k / around;
                    Stadium(u, half, z0, z1, out var p, out var n);
                    // 앞쪽(달려 나가는 쪽)은 덜 퍼져 가파르다
                    float front = Mathf.Clamp01(Vector3.Dot(n, Vector3.forward));
                    float spread = reach * (0.35f + 0.65f * (1f - front * 0.8f));
                    // 층층이: 두세 번 턱이 진다
                    float step = Mathf.Floor(t * 3f) / 3f, within = t * 3f - Mathf.Floor(t * 3f);
                    float terrace = step + Smooth(Mathf.Clamp01(within * 1.6f)) / 3f;
                    float outward = spread * Mathf.Lerp(t * t, terrace, 0.55f);
                    float bump = l == 0 ? 0f : Fbm(new Vector3(p.x * 0.09f, y * 0.11f, p.z * 0.09f) + off, 3) * (1.2f + 4.5f * t);
                    var q = p + n * (outward + bump);
                    verts.Add(new Vector3(q.x, y, q.z));
                }
            }
            for (int l = 0; l < levels; l++)
            for (int k = 0; k < around; k++)
            {
                int k1 = (k + 1) % around;
                int a = (l + 1) * around + k, b = (l + 1) * around + k1, c = l * around + k, d = l * around + k1;
                Quad(tris, b, a, d, c);
            }
            // 꼭대기 뚜껑
            int center = verts.Count;
            verts.Add(new Vector3(0f, height, (z0 + z1) * 0.5f));
            for (int k = 0; k < around; k++)
            {
                tris.Add(center); tris.Add((k + 1) % around); tris.Add(k);
            }
            return Facet("NestMesa", verts, tris, 3, (a, b, c, n) =>
            {
                float top = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                if (top >= height - 0.01f) return 0;
                return n.y > 0.6f ? 2 : 1;
            }, new Vector3(0f, height * 0.4f, (z0 + z1) * 0.5f));
        }

        // ───────── 산·언덕 ─────────

        /// <summary>
        /// 산 한가운데에서 dist(0~1, 1 = 산자락 끝)만큼 떨어진 자리의 높이 비율 0~1.
        /// 꼭대기는 뾰족하고 자락은 완만하게 퍼진다 (sharp가 클수록 뾰족).
        /// </summary>
        public static float PeakProfile(float dist, float sharp = 1.6f)
        {
            float d = Mathf.Clamp01(dist);
            float cone = 1f - d;
            return Mathf.Pow(cone, sharp) * (0.55f + 0.45f * Smooth(cone));
        }

        /// <summary>
        /// 산: 능선과 골이 있는 봉우리. 바닥 반지름 radius, 높이 height, 원점이 산자락 가운데(땅).
        /// 색 묶음 4개: 0 = 풀 덮인 자락, 1 = 바위 비탈, 2 = 가파른 암벽(짙은 바위), 3 = 눈 덮인 꼭대기.
        /// snowFrom = 이 높이 비율부터 눈 (1 이상이면 눈 없음).
        /// </summary>
        /// <param name="smooth">true면 면이 각지지 않은 매끈한 메시에 색 묶음 하나 (색 지도 <see cref="RampPixels"/>로 칠한다)</param>
        public static Mesh Mountain(float radius, float height, int seed, float snowFrom = 0.72f, int segments = 30, int rings = 13, bool smooth = false)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.53f, seed * 0.17f, seed * 0.89f);
            int ridges = 4 + Mathf.Abs(seed) % 4;
            float twist = Hash(seed, 3, 7) * 6.28f;
            // 산마다 다른 생김새 (seed로 정해진다): 뾰족한 정도, 한쪽으로 쏠린 꼭대기, 곁봉우리, 몸통이 차지하는 폭
            float sharp = Mathf.Lerp(0.9f, 1.4f, Hash(seed, 11, 3)); // 낮을수록 몸통이 두툼하다 (가늘고 뾰족한 뿔처럼 보이지 않게)
            float body = Mathf.Lerp(0.82f, 0.96f, Hash(seed, 12, 9));
            var lean = new Vector2(Hash(seed, 5, 1) - 0.5f, Hash(seed, 6, 2) - 0.5f) * (radius * 0.34f);
            float subA = Hash(seed, 7, 4) * 6.28f, subD = radius * (0.26f + 0.16f * Hash(seed, 8, 5));
            float subH = Hash(seed, 9, 6) < 0.6f ? height * (0.4f + 0.3f * Hash(seed, 10, 7)) : 0f;
            var sub = new Vector2(Mathf.Cos(subA), Mathf.Sin(subA)) * subD;
            float subR = radius * 0.20f;
            verts.Add(Vector3.zero); // 꼭대기 (아래에서 높이를 채운다)
            for (int i = 1; i <= rings; i++)
            {
                float d = (float)i / rings;
                for (int j = 0; j < segments; j++)
                {
                    float a = (float)j / segments * Mathf.PI * 2f;
                    // 산자락은 들쭉날쭉: 능선 쪽은 멀리 뻗고 골은 들어간다
                    float ridge = Mathf.Cos(a * ridges + twist + d * 1.3f);
                    float rr = radius * d * (1f + 0.16f * ridge * d + 0.14f * Fbm(new Vector3(Mathf.Cos(a) * 1.4f, d * 2f, Mathf.Sin(a) * 1.4f) + off, 2));
                    // 꼭대기는 한쪽으로 쏠린다 (자락은 그대로)
                    float pull = (1f - d) * (1f - d);
                    float x = Mathf.Cos(a) * rr + lean.x * pull, z = Mathf.Sin(a) * rr + lean.y * pull;
                    // 몸통: 가운데 body 비율 안에서 솟는다
                    float h = height * PeakProfile(d / body, sharp);
                    // 능선은 솟고 골은 팬다 + 바위 요철
                    // A broken shoulder just below the summit catches snow beneath the sharp ridge.
                    float shoulder = Mathf.Exp(-Mathf.Pow((d - .34f - .055f * ridge) / .11f, 2f));
                    h += height * .105f * shoulder * (.65f + .35f * ridge);
                    h *= 1f + 0.29f * ridge * (1f - d) * d * 4f;
                    h += height * 0.07f * Fbm(new Vector3(x * 0.012f, 3.1f, z * 0.012f) + off, 3) * Mathf.Sin(d * Mathf.PI);
                    // 곁봉우리
                    if (subH > 0f)
                    {
                        float sx = x - sub.x, sz = z - sub.y;
                        float bump = subH * Mathf.Exp(-(sx * sx + sz * sz) / (2f * subR * subR));
                        h += bump * Mathf.Clamp01(1f - h / Mathf.Max(1f, height));
                    }
                    // 산자락: 몸통 밖으로 낮은 둔덕이 울룩불룩 퍼져 들판과 이어진다 (평지에 뿔을 세워 놓은 것처럼 보이지 않게)
                    float apron = Smooth(1f - d) * (0.075f + 0.055f * Fbm(new Vector3(x * 0.006f, 7.7f, z * 0.006f) + off, 2));
                    h += height * apron;
                    if (i == rings) h = 0f;
                    verts.Add(new Vector3(x, Mathf.Max(0f, h), z));
                }
            }
            verts[0] = new Vector3(lean.x, height * (1f + 0.075f), lean.y);
            for (int j = 0; j < segments; j++)
            {
                int j1 = (j + 1) % segments;
                tris.Add(0); tris.Add(1 + j1); tris.Add(1 + j);
            }
            for (int i = 1; i < rings; i++)
            for (int j = 0; j < segments; j++)
            {
                int j1 = (j + 1) % segments;
                int a = 1 + i * segments + j, b = 1 + i * segments + j1, c = 1 + (i - 1) * segments + j, d = 1 + (i - 1) * segments + j1;
                Quad(tris, b, a, d, c);
            }
            if (smooth) return Shade("Mountain", verts, tris, 1, null, new Vector3(0f, -radius, 0f), height);
            return Facet("Mountain", verts, tris, 4, (a, b, c, n) =>
            {
                float y = (a.y + b.y + c.y) / 3f / Mathf.Max(0.01f, height);
                if (y >= snowFrom && n.y > 0.35f) return 3;
                if (n.y < 0.5f) return 2;
                return y < 0.22f && n.y > 0.8f ? 0 : 1;
            }, new Vector3(0f, -radius, 0f));
        }

        /// <summary>
        /// 언덕: 둥글고 완만한 풀 둔덕. 색 묶음 2개: 0 = 풀, 1 = 드러난 흙·바위(가파른 면).
        /// </summary>
        public static Mesh Hill(float radius, float height, int seed, int segments = 20, int rings = 7, bool smooth = false)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.29f, seed * 0.61f, seed * 0.97f);
            float twistHill = Hash(seed, 4, 1) * Mathf.PI;
            verts.Add(new Vector3(0f, height, 0f));
            for (int i = 1; i <= rings; i++)
            {
                float d = (float)i / rings;
                for (int j = 0; j < segments; j++)
                {
                    float a = (float)j / segments * Mathf.PI * 2f;
                    float rr = radius * d * (1f + 0.18f * Fbm(new Vector3(Mathf.Cos(a) * 1.2f, 0.7f, Mathf.Sin(a) * 1.2f) + off, 2));
                    float x = Mathf.Cos(a) * rr * 1.12f, z = Mathf.Sin(a) * rr * .93f;
                    // 종 모양: 꼭대기는 둥글고 자락은 땅에 스며든다
                    float bell = Mathf.Cos(d * Mathf.PI * 0.5f);
                    float saddle = Mathf.Sin(d * Mathf.PI) * Mathf.Cos(2f * a + twistHill);
                    float h = height * bell * bell * (1f + .32f * saddle + 0.25f * Fbm(new Vector3(x * 0.03f, 1.7f, z * 0.03f) + off, 2));
                    if (i == rings) h = 0f;
                    verts.Add(new Vector3(x, Mathf.Max(0f, h), z));
                }
            }
            for (int j = 0; j < segments; j++)
            {
                int j1 = (j + 1) % segments;
                tris.Add(0); tris.Add(1 + j1); tris.Add(1 + j);
            }
            for (int i = 1; i < rings; i++)
            for (int j = 0; j < segments; j++)
            {
                int j1 = (j + 1) % segments;
                int a = 1 + i * segments + j, b = 1 + i * segments + j1, c = 1 + (i - 1) * segments + j, d = 1 + (i - 1) * segments + j1;
                Quad(tris, b, a, d, c);
            }
            if (smooth) return Shade("Hill", verts, tris, 1, null, new Vector3(0f, -radius, 0f), Mathf.Max(1f, height));
            return Facet("Hill", verts, tris, 2, (a, b, c, n) => n.y > 0.78f ? 0 : 1, new Vector3(0f, -radius, 0f));
        }

        /// <summary>
        /// 땅 얼룩: 네모난 판 대신 까는, 가장자리가 들쭉날쭉한 납작한 땅. 원점이 가운데, y = 0.
        /// 색 묶음 2개: 0 = 안쪽, 1 = 가장자리 띠(둘레 땅과 섞이는 색).
        /// </summary>
        public static Mesh Patch(float radius, int seed, int segments = 40)
        {
            var verts = new List<Vector3> { Vector3.zero };
            var tris = new List<int>();
            var off = new Vector3(seed * 0.47f, seed * 0.83f, seed * 0.19f);
            float[] rings = { 0.45f, 0.8f, 1f };
            for (int i = 0; i < rings.Length; i++)
            for (int j = 0; j < segments; j++)
            {
                float a = (float)j / segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float wob = 1f + rings[i] * (0.2f * Fbm(dir * 1.3f + off, 3) + 0.07f * Noise(dir * 4.7f + off));
                // 높이에 고리 번호를 아주 조금 실어 둔다 (0.2 mm씩): 가장자리 띠인지 가릴 때 쓴다
                var v = dir * (radius * rings[i] * wob);
                v.y = i * 0.0002f;
                verts.Add(v);
            }
            for (int j = 0; j < segments; j++)
            {
                int j1 = (j + 1) % segments;
                tris.Add(0); tris.Add(1 + j1); tris.Add(1 + j);
            }
            for (int i = 1; i < rings.Length; i++)
            for (int j = 0; j < segments; j++)
            {
                int j1 = (j + 1) % segments;
                int a = 1 + i * segments + j, b = 1 + i * segments + j1, c = 1 + (i - 1) * segments + j, d = 1 + (i - 1) * segments + j1;
                Quad(tris, b, a, d, c);
            }
            // 맨 바깥 고리에 걸친 면만 가장자리 띠 (면 가운데 거리로 가르면 톱니처럼 번갈아 칠해진다)
            return Facet("GroundPatch", verts, tris, 2, (a, b, c, n) =>
                Mathf.Max(a.y, Mathf.Max(b.y, c.y)) > 0.0003f ? 1 : 0, new Vector3(0f, -radius, 0f));
        }

        // ───────── 산맥 ─────────

        /// <summary>
        /// 산맥: 길게 이어진 능선에 봉우리가 여럿 솟은 산줄기. +z로 length만큼 뻗고(원점이 한가운데), 폭은 width, 가장 높은 봉우리가 height.
        /// 능선은 좌우로 휘고, 봉우리와 고개가 번갈아 나온다. 양 끝은 들판으로 낮아진다.
        /// 색 묶음 4개: 0 = 풀 덮인 자락, 1 = 바위 비탈, 2 = 가파른 암벽, 3 = 눈 덮인 봉우리.
        /// </summary>
        /// <param name="smooth">true면 면이 각지지 않은 매끈한 메시에 색 묶음 하나 (색 지도로 칠한다)</param>
        public static Mesh Range(float length, float width, float height, int seed, float snowFrom = 0.62f, int along = 46, int across = 16, bool smooth = false)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.41f, seed * 0.77f, seed * 0.23f);
            float bendA = Hash(seed, 1, 2) * 6.28f, bendK = 1.5f + Hash(seed, 5, 9) * 1.5f;
            for (int i = 0; i <= along; i++)
            {
                float u = (float)i / along;
                float z = (u - 0.5f) * length;
                // 능선이 좌우로 휜다
                float bend = Mathf.Sin(u * Mathf.PI * bendK + bendA) * width * 0.28f;
                // 양 끝으로 갈수록 낮아지고 좁아진다
                float taper = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(u * Mathf.PI)), 0.6f);
                // 봉우리와 고개: 굵은 굴곡 + 잔굴곡
                float crest = 0.62f + 0.38f * Fbm(new Vector3(u * 5.5f, 0.3f, 1.7f) + off, 2);
                crest = Mathf.Clamp(crest + 0.18f * Noise(new Vector3(u * 13f, 2.1f, 0.4f) + off), 0.3f, 1.05f);
                float half = width * 0.5f * (0.55f + 0.45f * taper) * (0.85f + 0.3f * crest);
                for (int j = 0; j <= across; j++)
                {
                    float v = (float)j / across * 2f - 1f; // -1 ~ 1 (능선이 0)
                    // 옆으로 뻗은 가지 능선: 자락이 들쭉날쭉하다
                    float spur = 1f + 0.22f * Mathf.Cos(u * 31f + (v > 0f ? 0f : 1.7f) + seed) * Mathf.Abs(v);
                    float x = bend + v * half * spur;
                    float h = height * crest * taper * PeakProfile(Mathf.Abs(v), 1.1f);
                    h += height * 0.06f * Fbm(new Vector3(x * 0.009f, 4.3f, z * 0.009f) + off, 3) * (1f - Mathf.Abs(v));
                    if (j == 0 || j == across || i == 0 || i == along) h = 0f;
                    verts.Add(new Vector3(x, Mathf.Max(0f, h), z));
                }
            }
            for (int i = 0; i < along; i++)
            for (int j = 0; j < across; j++)
            {
                int a = i * (across + 1) + j, b = a + 1, c = a + across + 1, d = c + 1;
                Quad(tris, a, b, c, d);
            }
            if (smooth) return Shade("MountainRange", verts, tris, 1, null, new Vector3(0f, -width, 0f), height);
            return Facet("MountainRange", verts, tris, 4, (a, b, c, n) =>
            {
                float y = (a.y + b.y + c.y) / 3f / Mathf.Max(0.01f, height);
                if (y >= snowFrom && n.y > 0.35f) return 3;
                if (n.y < 0.5f) return 2;
                return y < 0.16f && n.y > 0.8f ? 0 : 1;
            }, new Vector3(0f, -width, 0f));
        }

        // ───────── 절벽 ─────────

        /// <summary>
        /// 절벽(단애): 한쪽은 깎아지른 암벽이고 반대쪽은 완만하게 내려가는 긴 바위 턱. x로 length만큼 뻗고(원점이 한가운데),
        /// 암벽은 +z 쪽을 본다. 높이 height, 뒤쪽 비탈은 -z로 depth만큼.
        /// 실제 암벽처럼: 세로로 갈라진 바위 기둥(버팀벽)이 저마다 다르게 튀어나오고 들어가며, 기둥마다 다른 높이에
        /// 턱(선반)이 지고, 일부는 위쪽이 앞으로 내밀어 처마를 이룬다. 꼭대기 선도 기둥마다 들쭉날쭉하다.
        /// 면은 각지게(면마다 평평하게) 깎아 바위 결이 드러난다. 가로 줄무늬는 없다: 색은 큰 얼룩으로 나뉜다.
        /// 색 묶음 4개: 0 = 위·뒤쪽 풀과 턱에 앉은 이끼, 1 = 밝은 바위, 2 = 어두운 바위, 3 = 발치의 돌무더기.
        /// </summary>
        /// <param name="along">길이 방향으로 나누는 수의 아래 한계 (실제로는 7 m마다 한 칸 이상)</param>
        /// <param name="taperLeft">-x 쪽 끝을 들판으로 낮출지 (false면 그 끝은 높이 그대로 잘린다: 다른 바위에 붙여 쓸 때)</param>
        /// <param name="taperRight">+x 쪽 끝을 들판으로 낮출지</param>
        public static Mesh Escarpment(float length, float height, float depth, int seed, int along = 40, bool taperLeft = true, bool taperRight = true)
        {
            // 단면 (z, y 비율): 발치 돌무더기 → 암벽 → 꼭대기 → 뒤쪽 비탈
            const int face = 11;
            var pz = new List<float> { 0.26f, 0.16f, 0.11f };
            var py = new List<float> { 0f, 0.05f, 0.1f };
            int faceFrom = pz.Count;
            for (int k = 1; k <= face; k++)
            {
                float f = (float)k / face;
                pz.Add(0.11f - 0.1f * f);
                py.Add(0.1f + 0.88f * f);
            }
            int faceTo = pz.Count - 1;
            pz.Add(-0.05f); py.Add(1f);
            pz.Add(-0.2f); py.Add(0.95f);
            pz.Add(-0.5f); py.Add(0.58f);
            pz.Add(-1f); py.Add(0f);
            int across = pz.Count - 1;
            along = Mathf.Clamp(Mathf.Max(along, Mathf.CeilToInt(length / 7f)), 8, 200);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.59f, seed * 0.13f, seed * 0.71f);
            float colW = 13f + 9f * Hash(seed, 21, 4); // 바위 기둥 하나의 폭 (m)
            for (int i = 0; i <= along; i++)
            {
                float u = (float)i / along;
                float x = (u - 0.5f) * length;
                float taper = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(u * Mathf.PI)), 0.45f);
                if ((u < 0.5f && !taperLeft) || (u >= 0.5f && !taperRight)) taper = 1f;
                // 바위 기둥: 이 자리가 몇 번째 기둥인지, 옆 기둥과의 경계가 얼마나 가까운지 (경계는 좁고 가파르다)
                float c = x / colW + 1.4f * Fbm(new Vector3(x * 0.011f, 5.5f, 0.3f) + off, 2) + 1000f;
                int ci = Mathf.FloorToInt(c);
                float edge = Smooth(Mathf.InverseLerp(0.72f, 1f, c - ci));
                float Col(int salt) => Mathf.Lerp(Hash(ci, salt, seed), Hash(ci + 1, salt, seed), edge);
                float block = Col(1) * 2f - 1f;          // 기둥이 튀어나온(+)·들어간(-) 정도
                float overhang = Mathf.Max(0f, Col(2) - 0.55f) * 2.2f; // 위쪽이 앞으로 내민 정도
                float shelfAt = 0.25f + 0.5f * Col(3);     // 턱이 지는 높이
                float shelf = (Col(4) - 0.35f) * 1.5f;     // 턱의 깊이 (+ = 위쪽이 물러난다)
                float cleft = Mathf.Sin(Mathf.InverseLerp(0.72f, 1f, c - ci) * Mathf.PI); // 기둥 사이의 갈라진 틈 (세로 골)
                float top = height * taper * (0.84f + 0.1f * Fbm(new Vector3(u * 4.1f, 0.9f, 2.3f) + off, 2) + 0.1f * block);
                // 암벽 선이 안팎으로 굽는다
                float wave = depth * 0.16f * Fbm(new Vector3(u * 3.3f, 1.1f, 0.2f) + off, 3);
                // 양 끝으로 갈수록 폭이 좁아지고, 뒤쪽 자락은 들쭉날쭉하다: 위에서 봐도 네모난 판으로 보이지 않는다
                float narrow = 0.3f + 0.7f * taper;
                float back = 1f + 0.38f * Fbm(new Vector3(u * 5.3f, 6.1f, 1.9f) + off, 3);
                for (int j = 0; j <= across; j++)
                {
                    float z = pz[j] * depth * narrow * (pz[j] < -0.1f ? back : 1f) + wave * (1f - Mathf.Abs(pz[j]) * 0.6f);
                    float y = py[j] * top;
                    // 기둥마다 줄의 높이가 조금씩 어긋난다: 면의 모서리가 가로로 죽 이어지지 않는다
                    if (j >= faceFrom && j < faceTo) y += top * 0.045f * (Col(10 + j) - 0.5f);
                    if (j >= faceFrom - 1 && j <= faceTo + 1)
                    {
                        float f = Mathf.InverseLerp(faceFrom - 1, faceTo, j); // 암벽 아래 0 → 위 1
                        float push = 0.075f * block - 0.07f * cleft * Mathf.Sin(Mathf.Clamp01(f * 1.15f) * Mathf.PI * 0.5f);
                        // 턱: 그 높이 위로는 암벽이 물러나거나(선반) 내민다
                        push -= 0.05f * shelf * Smooth(Mathf.InverseLerp(shelfAt - 0.04f, shelfAt + 0.04f, f));
                        // 처마: 위로 갈수록 앞으로 나온다
                        push += 0.11f * overhang * f * f;
                        push += .046f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.60f, .74f, f + block * .09f));
                        // 바위 결: 굵은 굴곡 + 잔 요철
                        push += 0.03f * Fbm(new Vector3(x * 0.03f, y * 0.035f, 3.7f) + off, 2) + 0.012f * Noise(new Vector3(x * 0.11f, y * 0.12f, 9.1f) + off);
                        z += depth * push * taper;
                    }
                    else if (pz[j] < -0.1f && j < across)
                        y *= 1f + 0.22f * Fbm(new Vector3(x * 0.02f, 8.3f, z * 0.02f) + off, 2); // 뒤쪽 비탈도 굴곡진다
                    if ((i == 0 && taperLeft) || (i == along && taperRight)) y = 0f;
                    // 꼭대기부터 뒤쪽 비탈은 줄마다 반드시 뒤로 물러난다: 암벽 맨 윗줄이 뒤로 밀려 뒤 비탈 줄을 넘어서면
                    // 면이 접혀 뒤집히고, 뒤집힌 면은 그려지지 않아 절벽 속이 뚫려 보인다
                    if (j > faceTo)
                    {
                        float prevZ = verts[verts.Count - 1].z;
                        z = Mathf.Min(z, prevZ - depth * 0.025f * narrow);
                    }
                    verts.Add(new Vector3(x, Mathf.Max(0f, y), z));
                }
            }
            // 색은 단면의 줄로 정한다: 발치 = 돌무더기, 암벽 = 바위(턱도 바위 그대로: 가로 초록 줄이 생기지 않는다), 꼭대기·뒤 = 풀.
            // 암벽의 밝고 어두운 바위는 세로로 길쭉한 큰 얼룩으로 섞인다 (물 흐른 자국·기둥의 결)
            var groups = new List<int>();
            for (int i = 0; i < along; i++)
            for (int j = 0; j < across; j++)
            {
                int a = i * (across + 1) + j, b = a + 1, c = a + across + 1, d = c + 1;
                Quad(tris, a, b, c, d);
                var m = (verts[a] + verts[d]) * 0.5f;
                int g;
                if (j < faceFrom - 1) g = 3;
                else if (j > faceTo) g = 0;
                else g = Fbm(new Vector3(m.x * 0.045f, m.y * 0.008f, 1.9f) + off, 2) > 0.04f ? 2 : 1;
                groups.Add(g); groups.Add(g);
            }
            // 높이 그대로 잘린 끝은 단면을 막는다 (막지 않으면 잘린 끝으로 절벽 속이 들여다보인다).
            // 단면 둘레를 한 바퀴 돌며 땅 위 가운데 점에서 부채꼴로 채운다. 색은 어두운 바위
            void Cap(int i, bool left)
            {
                int start = i * (across + 1);
                var mid = Vector3.zero;
                for (int j = 0; j <= across; j++) mid += verts[start + j];
                mid /= across + 1;
                mid.y *= 0.5f;
                int center = verts.Count;
                verts.Add(mid);
                for (int j = 0; j <= across; j++)
                {
                    int p = start + j, q = start + (j + 1) % (across + 1);
                    // 왼쪽 끝은 -x를, 오른쪽 끝은 +x를 보게 감는다
                    var n = Vector3.Cross(verts[p] - verts[center], verts[q] - verts[center]);
                    if ((n.x > 0f) == left) (p, q) = (q, p);
                    tris.Add(center); tris.Add(p); tris.Add(q);
                    groups.Add(2);
                }
            }
            if (!taperLeft) Cap(0, true);
            if (!taperRight) Cap(along, false);
            // 감는 방향은 격자에서 이미 바깥을 본다 (안쪽 점 기준으로 다시 뒤집으면 처마처럼 아래를 보는 면이 안으로 뒤집힌다)
            return Facet("Escarpment", verts, tris, 4, null, null, groups);
        }

        // ───────── 바위 아치 ─────────

        /// <summary>
        /// 바위 아치: 가운데에 둥근 구멍이 뚫린 바위 고리. 구멍은 z 방향으로 뚫려 있고(구멍 한가운데가 원점), 구멍 반지름은 hole.
        /// 고리의 굵기는 thick, 구멍이 뚫린 길이(터널 깊이)는 depth. 아래로 갈수록 굵어져 땅에 묻힌 발치가 든든하다.
        /// even = true면 어디나 같은 굵기 (둥지 테두리처럼 눕혀 쓸 때).
        /// 구멍 안쪽은 매끈한 편이고 바깥은 울퉁불퉁하다. 색 묶음 2개: 0 = 바위, 1 = 위에 앉은 이끼.
        /// </summary>
        public static Mesh Arch(float hole, float thick, float depth, int seed, bool even = false, int around = 40, int tube = 12)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var cores = new List<Vector3>();
            var off = new Vector3(seed * 0.27f, seed * 0.63f, seed * 0.91f);
            for (int i = 0; i < around; i++)
            {
                float a = (float)i / around * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                float t = thick * (even ? 1f : 1f + 0.9f * Mathf.Max(0f, -dir.y)) * (1f + (even ? 0.2f : 0.45f) * Fbm(dir * 1.1f + off, 2));
                var core = dir * (hole + t);
                for (int j = 0; j < tube; j++)
                {
                    float b = (float)j / tube * Mathf.PI * 2f;
                    float cb = Mathf.Cos(b), sb = Mathf.Sin(b);
                    // 바깥쪽(cb > 0)은 울퉁불퉁, 구멍 쪽(cb < 0)은 매끈: 구멍이 둥글게 남는다
                    float rough = cb > 0f ? (even ? 0.34f : 0.6f) * cb : 0.05f;
                    float k = 1f + rough * Fbm(new Vector3(dir.x * 2.1f + sb, dir.y * 2.1f, sb * 1.7f + cb) + off, 3);
                    verts.Add(core + dir * (t * cb * k) + Vector3.forward * (depth * 0.5f * sb * (1f + (even ? 0.25f : 0.5f) * Fbm(dir * 1.6f + off * 1.7f, 2))));
                    cores.Add(core);
                }
            }
            for (int i = 0; i < around; i++)
            for (int j = 0; j < tube; j++)
            {
                int i1 = (i + 1) % around, j1 = (j + 1) % tube;
                int a = i * tube + j, b = i * tube + j1, c = i1 * tube + j, d = i1 * tube + j1;
                // 고리 속심에서 바깥을 보도록 면마다 감는 방향을 맞춘다
                void Tri(int p, int q, int r)
                {
                    var n = Vector3.Cross(verts[q] - verts[p], verts[r] - verts[p]);
                    var mid = (verts[p] + verts[q] + verts[r]) / 3f;
                    if (Vector3.Dot(n, mid - (cores[p] + cores[q] + cores[r]) / 3f) < 0f) (q, r) = (r, q);
                    tris.Add(p); tris.Add(q); tris.Add(r);
                }
                Tri(a, b, c);
                Tri(b, d, c);
            }
            return Facet("RockArch", verts, tris, 2, (a, b, c, n) => n.y > 0.6f ? 1 : 0);
        }

        // ───────── 화구호가 있는 산 ─────────

        /// <summary>화구 테두리가 산자락 반지름의 이 비율에 있다</summary>
        public const float CraterRim = 0.3f;
        /// <summary>화구 바닥과 호수 물높이 (산 높이에 대한 비율)</summary>
        public const float CraterFloor = 0.78f, CraterLake = 0.86f;

        /// <summary>
        /// 화구가 있는 뭉툭한 산의 높이 비율 0~1. dist = 가운데에서의 거리 (0~1, 1 = 산자락 끝).
        /// 테두리(CraterRim)에서 가장 높고, 안쪽은 그릇처럼 패여 바닥(CraterFloor)까지 내려간다. 바깥은 어깨가 넓은 완만한 비탈.
        /// </summary>
        public static float CalderaProfile(float dist)
        {
            float d = Mathf.Clamp01(dist);
            if (d < CraterRim)
            {
                float s = d / CraterRim;
                return CraterFloor + (1f - CraterFloor) * s * s * (0.35f + 0.65f * s);
            }
            float t = (d - CraterRim) / (1f - CraterRim);
            return PeakProfile(t, 1.25f);
        }

        /// <summary>화구호 물가의 반지름 (m): 그릇 모양 화구에 물이 CraterLake 높이까지 찼을 때. 물 원반은 이보다 넉넉히 깔아 바위 속에 묻는다</summary>
        public static float CraterLakeRadius(float radius) => radius * CraterRim * 0.78f;

        /// <summary>
        /// 화구호가 있는 산 (백두산 천지 같은): 끝이 뭉툭하게 잘린 넓은 산이고 꼭대기에 그릇 모양 화구가 패여 있다.
        /// 바닥 반지름 radius, 테두리 높이 height, 원점이 산자락 가운데(땅). 화구 테두리는 봉우리와 낮은 목이 번갈아 나온다.
        /// 물은 따로 깐다 (<see cref="Disc"/>를 CraterLake 높이에).
        /// 색은 묶음 하나에 색 지도(<see cref="RampPixels"/>)로 입힌다.
        /// </summary>
        public static Mesh Caldera(float radius, float height, int seed, int segments = 48)
        {
            // 화구 테두리 둘레에 고리를 촘촘히 둔다
            float[] ring = { 0.07f, 0.13f, 0.18f, 0.22f, 0.25f, 0.275f, 0.3f, 0.325f, 0.36f, 0.41f, 0.47f, 0.54f, 0.62f, 0.71f, 0.8f, 0.9f, 1f };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.53f, seed * 0.17f, seed * 0.89f);
            int ridges = 5 + Mathf.Abs(seed) % 4;
            float twist = Hash(seed, 3, 7) * 6.28f;
            verts.Add(new Vector3(0f, height * CalderaProfile(0f), 0f));
            for (int i = 0; i < ring.Length; i++)
            {
                float d = ring[i];
                for (int j = 0; j < segments; j++)
                {
                    float a = (float)j / segments * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float ridge = Mathf.Cos(a * ridges + twist + d * 1.1f);
                    float outer = Mathf.InverseLerp(CraterRim, 1f, d);
                    float rr = radius * d * (1f + outer * (0.13f * ridge + 0.1f * Fbm(dir * 1.4f + new Vector3(0f, d * 2f, 0f) + off, 2)));
                    // 테두리 높이가 둘레를 따라 들쭉날쭉: 봉우리와 낮은 목
                    float crown = 1f + 0.11f * Fbm(dir * 1.7f + off, 2) + 0.05f * Noise(dir * 4.3f + off);
                    float h = height * CalderaProfile(d) * Mathf.Lerp(1f, crown, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CraterRim * 0.62f, CraterRim, d)));
                    // 바깥 비탈: 능선은 솟고 골은 팬다 + 바위 요철
                    h *= 1f + 0.16f * ridge * outer * (1f - outer) * 4f;
                    h += height * 0.045f * Fbm(new Vector3(dir.x * rr * 0.012f, 3.1f, dir.z * rr * 0.012f) + off, 3) * Mathf.Sin(outer * Mathf.PI);
                    if (i == ring.Length - 1) h = 0f;
                    verts.Add(new Vector3(dir.x * rr, Mathf.Max(0f, h), dir.z * rr));
                }
            }
            for (int j = 0; j < segments; j++)
            {
                int j1 = (j + 1) % segments;
                tris.Add(0); tris.Add(1 + j1); tris.Add(1 + j);
            }
            for (int i = 1; i < ring.Length; i++)
            for (int j = 0; j < segments; j++)
            {
                int j1 = (j + 1) % segments;
                int a = 1 + i * segments + j, b = 1 + i * segments + j1, c = 1 + (i - 1) * segments + j, d = 1 + (i - 1) * segments + j1;
                Quad(tris, b, a, d, c);
            }
            return Shade("Caldera", verts, tris, 1, null, new Vector3(0f, -radius, 0f), height);
        }

        /// <summary>납작한 둥근 판 (화구호의 물). 원점이 가운데, y = 0, 위를 본다</summary>
        public static Mesh Disc(float radius, int segments = 48)
        {
            var verts = new List<Vector3> { Vector3.zero };
            var tris = new List<int>();
            for (int j = 0; j < segments; j++)
            {
                float a = (float)j / segments * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            for (int j = 0; j < segments; j++)
            {
                tris.Add(0); tris.Add(1 + (j + 1) % segments); tris.Add(1 + j);
            }
            return Shade("Disc", verts, tris, 1, null, new Vector3(0f, -radius, 0f));
        }

        // ───────── 이어진 산 (연봉) ─────────

        /// <summary>이어진 산의 봉우리 하나. at = 산줄기 기준 (x, z), caldera = 화구호가 있는 뭉툭한 봉우리</summary>
        public struct ChainPeak
        {
            public Vector2 at;
            public float radius, height;
            public bool caldera;
            public int seed;
        }

        static float SmoothMax(float a, float b, float k)
        {
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0f);
            return Mathf.Max(a, b) + h * h / (4f * k);
        }

        /// <summary>
        /// 이어진 산의 (x, z) 자리 높이 (m). 봉우리마다 솟은 산과, 이웃 봉우리 사이를 잇는 안부(고개) 능선을 부드럽게 합친다.
        /// 산자락 밖은 음수(땅속)로 내려가, 메시가 땅과 만나는 선이 자연스러운 곡선이 된다.
        /// </summary>
        public static float ChainHeight(IReadOnlyList<ChainPeak> peaks, float x, float z, int seed)
        {
            var off = new Vector3(seed * 0.41f, seed * 0.77f, seed * 0.23f);
            // 자리를 조금 비틀어 자락과 능선이 반듯하지 않게
            float wx = x + 46f * Fbm(new Vector3(x * 0.0031f, 1.3f, z * 0.0031f) + off, 2);
            float wz = z + 46f * Fbm(new Vector3(x * 0.0031f, 7.9f, z * 0.0031f) + off, 2);
            float h = 0f, near = float.MaxValue;
            for (int i = 0; i < peaks.Count; i++)
            {
                var k = peaks[i];
                float dx = wx - k.at.x, dz = wz - k.at.y;
                float d = Mathf.Sqrt(dx * dx + dz * dz) / k.radius;
                near = Mathf.Min(near, d);
                if (d < 1f)
                {
                    float m;
                    if (k.caldera) m = k.height * CalderaProfile(d);
                    else
                    {
                        // 능선은 솟고 골은 팬다
                        float a = Mathf.Atan2(dz, dx);
                        float ridge = Mathf.Cos(a * (4 + Mathf.Abs(k.seed) % 4) + k.seed + d * 1.3f);
                        m = k.height * PeakProfile(d, 1.2f) * (1f + 0.2f * ridge * (1f - d) * d * 4f);
                    }
                    h = SmoothMax(h, m, 36f);
                }
                if (i + 1 >= peaks.Count) continue;
                // 이웃 봉우리와 잇는 안부 능선: 가운데가 가장 낮은 고개
                var n = peaks[i + 1];
                Vector2 ab = n.at - k.at;
                float t = Mathf.Clamp01(((wx - k.at.x) * ab.x + (wz - k.at.y) * ab.y) / Mathf.Max(1f, ab.sqrMagnitude));
                float px = wx - (k.at.x + ab.x * t), pz = wz - (k.at.y + ab.y * t);
                float half = Mathf.Lerp(k.radius, n.radius, t) * 0.8f;
                float sd = Mathf.Sqrt(px * px + pz * pz) / half;
                near = Mathf.Min(near, sd);
                if (sd < 1f)
                {
                    float crest = Mathf.Lerp(k.height, n.height, t) * (0.74f - 0.14f * Mathf.Sin(t * Mathf.PI));
                    crest *= 1f + 0.12f * Noise(new Vector3(t * 4.2f, i * 3.1f, 0.6f) + off);
                    h = SmoothMax(h, crest * PeakProfile(sd, 1.05f), 36f);
                }
            }
            if (near >= 1f) return -70f * (near - 1f);
            // 바위 요철 (자락 끝에서는 0)
            h += 26f * Fbm(new Vector3(wx * 0.011f, 4.3f, wz * 0.011f) + off, 3) * Mathf.Clamp01((1f - near) * 3f);
            return h;
        }

        /// <summary>
        /// 이어진 산 (연봉): 봉우리 여럿이 고개로 이어져 하나의 산줄기를 이루는 메시. 봉우리 자리는 peaks (산줄기 기준 좌표).
        /// 뾰족한 봉우리와 화구호가 있는 뭉툭한 봉우리가 섞일 수 있다. 땅 밑으로 조금 묻어, 땅과 만나는 선이 곡선이다.
        /// 색은 묶음 하나에 색 지도(<see cref="RampPixels"/>)로 입힌다 (세로 = 높이 / 가장 높은 봉우리).
        /// </summary>
        public static Mesh Chain(IReadOnlyList<ChainPeak> peaks, int seed, float cell = 24f)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue, tallest = 1f;
            foreach (var k in peaks)
            {
                x0 = Mathf.Min(x0, k.at.x - k.radius); x1 = Mathf.Max(x1, k.at.x + k.radius);
                z0 = Mathf.Min(z0, k.at.y - k.radius); z1 = Mathf.Max(z1, k.at.y + k.radius);
                tallest = Mathf.Max(tallest, k.height);
            }
            x0 -= 80f; x1 += 80f; z0 -= 80f; z1 += 80f;
            int nx = Mathf.CeilToInt((x1 - x0) / cell), nz = Mathf.CeilToInt((z1 - z0) / cell);
            const float sink = -6f; // 이보다 깊이 묻힌 곳은 만들지 않는다
            var height = new float[(nx + 1) * (nz + 1)];
            var index = new int[height.Length];
            for (int iz = 0; iz <= nz; iz++)
            for (int ix = 0; ix <= nx; ix++)
                height[iz * (nx + 1) + ix] = ChainHeight(peaks, x0 + ix * cell, z0 + iz * cell, seed);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < index.Length; i++) index[i] = -1;
            int V(int ix, int iz)
            {
                int at = iz * (nx + 1) + ix;
                if (index[at] < 0)
                {
                    index[at] = verts.Count;
                    verts.Add(new Vector3(x0 + ix * cell, Mathf.Max(sink, height[at]), z0 + iz * cell));
                }
                return index[at];
            }
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                int at = iz * (nx + 1) + ix;
                if (height[at] <= sink && height[at + 1] <= sink && height[at + nx + 1] <= sink && height[at + nx + 2] <= sink) continue;
                int a = V(ix, iz), b = V(ix + 1, iz), c = V(ix, iz + 1), d = V(ix + 1, iz + 1);
                Quad(tris, a, b, c, d);
            }
            return Shade("MountainChain", verts, tris, 1, null, new Vector3((x0 + x1) * 0.5f, -5000f, (z0 + z1) * 0.5f), tallest);
        }

        // ───────── 종유석 ─────────

        /// <summary>
        /// 종유석·석순 하나: 밑동이 원점이고 +y로 길이 1만큼 뻗는 울퉁불퉁한 뿔 (밑동 반지름 0.2쯤).
        /// 천장에 매달 때는 뒤집어 쓴다. 색 묶음 2개: 0 = 몸통, 1 = 끝(밝은 석회).
        /// </summary>
        public static Mesh Spike(int seed, int sides = 8, int levels = 6)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.33f, seed * 0.87f, seed * 0.51f);
            float lean = (Hash(seed, 2, 4) - 0.5f) * 0.12f;
            for (int l = 0; l <= levels; l++)
            {
                float t = (float)l / levels;
                // 밑동은 넓게 퍼지고 끝으로 갈수록 가늘어진다. 마디마다 조금씩 불룩하다
                float r = 0.22f * Mathf.Pow(1f - t, 1.25f) + 0.02f * (1f - t) * Mathf.Sin(t * 14f + seed);
                for (int k = 0; k < sides; k++)
                {
                    float a = (float)k / sides * Mathf.PI * 2f;
                    float rr = r * (1f + 0.25f * Noise(new Vector3(Mathf.Cos(a) * 1.6f, t * 3f, Mathf.Sin(a) * 1.6f) + off));
                    verts.Add(new Vector3(Mathf.Cos(a) * rr + lean * t, t, Mathf.Sin(a) * rr));
                }
            }
            for (int l = 0; l < levels; l++)
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                int a = l * sides + k, b = l * sides + k1, c = (l + 1) * sides + k, d = (l + 1) * sides + k1;
                Quad(tris, a, b, c, d);
            }
            return Facet("Spike", verts, tris, 2, (a, b, c, n) => (a.y + b.y + c.y) / 3f > 0.7f ? 1 : 0, new Vector3(lean * 0.4f, 0.4f, 0f));
        }

        /// <summary>
        /// 나무 줄기: 밑동이 원점이고 +y로 높이 1. 밑동 반지름 0.5(뿌리 날개가 퍼진 곳은 더 넓다), 꼭대기 반지름 0.3쯤.
        /// 끝이 뾰족해지지 않고 굵기를 지닌 채 잎 덩어리 속으로 들어간다. 둘레를 촘촘히 나누고 법선을 고르게 섞어 윤곽이 둥글다.
        /// 나무껍질처럼 세로로 조금 울퉁불퉁하고, 몸통이 살짝 휜다. 색 묶음 1개.
        /// </summary>
        public static Mesh Bark(int seed, int sides = 14, int levels = 10)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.61f, seed * 0.29f, seed * 0.93f);
            float phase = Hash(seed, 7, 3) * Mathf.PI * 2f;
            float bendX = (Hash(seed, 1, 9) - 0.5f) * 0.14f, bendZ = (Hash(seed, 4, 2) - 0.5f) * 0.14f;
            for (int l = 0; l <= levels; l++)
            {
                float t = (float)l / levels;
                float y = Mathf.Lerp(-0.04f, 1f, t);
                float h = Mathf.Clamp01(y);
                // 밑동에서 위로 가늘어지되 꼭대기도 밑동의 60%쯤은 남는다
                float r = 0.3f + 0.2f * Mathf.Pow(1f - h, 1.6f);
                float roots = Mathf.Pow(1f - h, 6f); // 땅 가까이만 퍼지는 뿌리 날개
                var center = new Vector3(bendX * Mathf.Sin(h * Mathf.PI), y, bendZ * Mathf.Sin(h * Mathf.PI * 0.8f));
                for (int k = 0; k < sides; k++)
                {
                    float a = (float)k / sides * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float lobe = 0.5f + 0.5f * Mathf.Cos(a * 5f + phase);
                    float grain = 0.05f * Noise(new Vector3(dir.x * 2.2f, h * 5f, dir.z * 2.2f) + off);
                    float rr = r * (1f + 0.55f * roots * lobe * lobe + grain);
                    verts.Add(center + dir * rr);
                }
            }
            for (int l = 0; l < levels; l++)
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                Quad(tris, l * sides + k, l * sides + k1, (l + 1) * sides + k, (l + 1) * sides + k1);
            }
            // 꼭대기 마개 (잎 덩어리 사이로 보여도 구멍이 나 있지 않게)
            int top = verts.Count, last = levels * sides;
            verts.Add(new Vector3(bendX * Mathf.Sin(Mathf.PI), 1.03f, bendZ * Mathf.Sin(Mathf.PI * 0.8f)));
            for (int k = 0; k < sides; k++)
            {
                tris.Add(top); tris.Add(last + (k + 1) % sides); tris.Add(last + k);
            }
            // 감는 방향은 Quad가 이미 바깥을 보게 맞춘다 (안쪽 점으로 맞추면 땅으로 퍼진 뿌리 날개 면이 뒤집힐 수 있다)
            return Shade("Bark", verts, tris, 1, null);
        }

        /// <summary>
        /// 돌 고리를 받치는 바위 기둥 (원점 = 땅 가운데, 꼭대기 높이 height, 굵기 반지름 radius).
        /// 밑동은 넓게 퍼져 땅속으로 묻히고, 허리는 바람에 깎인 듯 잘록하며, 꼭대기는 다시 조금 벌어져 고리 테를 받쳐 안는 오목한 자리다.
        /// 둘레를 촘촘히 나눠 윤곽이 둥글다. 색 묶음 2개: 0 = 바위, 1 = 위를 보는 면(이끼).
        /// </summary>
        public static Mesh Pillar(float height, float radius, int seed, int sides = 20, int levels = 14)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.41f, seed * 0.77f, seed * 1.13f);
            float bottom = -radius * 0.6f;
            float lean = (Hash(seed, 5, 1) - 0.5f) * radius * 0.35f;
            for (int l = 0; l <= levels; l++)
            {
                float t = (float)l / levels;
                float y = Mathf.Lerp(bottom, height, t);
                float h = Mathf.Clamp01(y / Mathf.Max(1f, height));
                // 밑동 퍼짐 + 잘록한 허리 + 꼭대기 받침 턱
                float flare = 0.85f * Mathf.Pow(1f - h, 3f);
                float cap = 0.22f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 1f, h));
                float waist = -0.08f * Mathf.Sin(h * Mathf.PI);
                for (int k = 0; k < sides; k++)
                {
                    float a = (float)k / sides * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    // 층층이 쌓인 듯한 결: 높이로 물결치는 띠 + 덩어리진 울퉁불퉁함
                    float strata = 0.05f * Mathf.Sin(y / radius * 2.3f + Fbm(dir * 1.3f + off, 2) * 2f);
                    float lump = 0.16f * Fbm(new Vector3(dir.x * 1.7f, y / radius * 0.55f, dir.z * 1.7f) + off, 3);
                    float r = radius * (1f + flare + cap + waist + strata + lump);
                    verts.Add(dir * r + new Vector3(lean * h * h, y, 0f));
                }
            }
            // 꼭대기: 가운데가 살짝 오목한 받침 자리 (고리 아래 테가 들어앉는다)
            int top = verts.Count;
            verts.Add(new Vector3(lean, height - radius * 0.25f, 0f));
            for (int l = 0; l < levels; l++)
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                Quad(tris, l * sides + k, l * sides + k1, (l + 1) * sides + k, (l + 1) * sides + k1);
            }
            int last = levels * sides;
            for (int k = 0; k < sides; k++)
            {
                tris.Add(top); tris.Add(last + k); tris.Add(last + (k + 1) % sides);
            }
            return Facet("RockPillar", verts, tris, 2, (a, b, c, n) => n.y > 0.6f ? 1 : 0, new Vector3(lean * 0.3f, height * 0.4f, 0f));
        }

        /// <summary>뾰족한 수정 한 개 (높이 1, 밑동이 원점). 색 묶음 1개</summary>
        public static Mesh Crystal(int sides = 6)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            verts.Add(new Vector3(0f, 1f, 0f));
            verts.Add(Vector3.zero);
            for (int j = 0; j < sides; j++)
            {
                float a = (float)j / sides * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.22f, 0.62f, Mathf.Sin(a) * 0.22f));
            }
            for (int j = 0; j < sides; j++)
            {
                int a = 2 + j, b = 2 + (j + 1) % sides;
                tris.Add(0); tris.Add(b); tris.Add(a);
                tris.Add(1); tris.Add(a); tris.Add(b);
            }
            return Facet("Crystal", verts, tris, 1, null, new Vector3(0f, 0.5f, 0f));
        }
    }
}
