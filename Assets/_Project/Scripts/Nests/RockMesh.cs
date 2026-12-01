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
            Vector3? inside = null)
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
                int g = Mathf.Clamp(pick != null ? pick(a, b, c, n) : 0, 0, subs.Length - 1);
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
        public static Mesh Mountain(float radius, float height, int seed, float snowFrom = 0.72f, int segments = 30, int rings = 13)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.53f, seed * 0.17f, seed * 0.89f);
            int ridges = 4 + Mathf.Abs(seed) % 4;
            float twist = Hash(seed, 3, 7) * 6.28f;
            verts.Add(Vector3.zero); // 꼭대기 (아래에서 높이를 채운다)
            for (int i = 1; i <= rings; i++)
            {
                float d = (float)i / rings;
                for (int j = 0; j < segments; j++)
                {
                    float a = (float)j / segments * Mathf.PI * 2f;
                    // 산자락은 들쭉날쭉: 능선 쪽은 멀리 뻗고 골은 들어간다
                    float ridge = Mathf.Cos(a * ridges + twist + d * 1.3f);
                    float rr = radius * d * (1f + 0.16f * ridge * d + 0.12f * Fbm(new Vector3(Mathf.Cos(a) * 1.4f, d * 2f, Mathf.Sin(a) * 1.4f) + off, 2));
                    float x = Mathf.Cos(a) * rr, z = Mathf.Sin(a) * rr;
                    float h = height * PeakProfile(d);
                    // 능선은 솟고 골은 팬다 + 바위 요철
                    h *= 1f + 0.22f * ridge * (1f - d) * d * 4f;
                    h += height * 0.07f * Fbm(new Vector3(x * 0.012f, 3.1f, z * 0.012f) + off, 3) * Mathf.Sin(d * Mathf.PI);
                    if (i == rings) h = 0f;
                    verts.Add(new Vector3(x, Mathf.Max(0f, h), z));
                }
            }
            verts[0] = new Vector3(0f, height, 0f);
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
        public static Mesh Hill(float radius, float height, int seed, int segments = 20, int rings = 7)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.29f, seed * 0.61f, seed * 0.97f);
            verts.Add(new Vector3(0f, height, 0f));
            for (int i = 1; i <= rings; i++)
            {
                float d = (float)i / rings;
                for (int j = 0; j < segments; j++)
                {
                    float a = (float)j / segments * Mathf.PI * 2f;
                    float rr = radius * d * (1f + 0.18f * Fbm(new Vector3(Mathf.Cos(a) * 1.2f, 0.7f, Mathf.Sin(a) * 1.2f) + off, 2));
                    float x = Mathf.Cos(a) * rr, z = Mathf.Sin(a) * rr;
                    // 종 모양: 꼭대기는 둥글고 자락은 땅에 스며든다
                    float bell = Mathf.Cos(d * Mathf.PI * 0.5f);
                    float h = height * bell * bell * (1f + 0.25f * Fbm(new Vector3(x * 0.03f, 1.7f, z * 0.03f) + off, 2));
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
        public static Mesh Range(float length, float width, float height, int seed, float snowFrom = 0.62f, int along = 46, int across = 16)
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
                    float h = height * crest * taper * PeakProfile(Mathf.Abs(v), 1.35f);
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
        /// 암벽은 층층이 턱이 지고 안팎으로 들쭉날쭉하다. 양 끝은 들판으로 낮아진다.
        /// 색 묶음 4개: 0 = 위·뒤쪽 풀, 1 = 밝은 지층, 2 = 어두운 지층, 3 = 발치의 돌무더기.
        /// </summary>
        /// <param name="taperLeft">-x 쪽 끝을 들판으로 낮출지 (false면 그 끝은 높이 그대로 잘린다: 다른 바위에 붙여 쓸 때)</param>
        /// <param name="taperRight">+x 쪽 끝을 들판으로 낮출지</param>
        public static Mesh Escarpment(float length, float height, float depth, int seed, int along = 40, bool taperLeft = true, bool taperRight = true)
        {
            // 단면 (z, y 비율): 발치 돌무더기 → 암벽 (두 번 턱) → 꼭대기 → 뒤쪽 비탈
            float[] pz = { 0.2f, 0.11f, 0.075f, 0.06f, 0.025f, 0.015f, -0.02f, -0.12f, -0.45f, -1f };
            float[] py = { 0f, 0.09f, 0.34f, 0.37f, 0.66f, 0.69f, 0.97f, 1f, 0.55f, 0f };
            int across = pz.Length - 1;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var off = new Vector3(seed * 0.59f, seed * 0.13f, seed * 0.71f);
            for (int i = 0; i <= along; i++)
            {
                float u = (float)i / along;
                float x = (u - 0.5f) * length;
                float taper = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(u * Mathf.PI)), 0.45f);
                if ((u < 0.5f && !taperLeft) || (u >= 0.5f && !taperRight)) taper = 1f;
                float top = height * taper * (0.8f + 0.2f * Fbm(new Vector3(u * 4.1f, 0.9f, 2.3f) + off, 2));
                // 암벽 선이 안팎으로 굽는다
                float wave = depth * 0.16f * Fbm(new Vector3(u * 3.3f, 1.1f, 0.2f) + off, 3);
                for (int j = 0; j <= across; j++)
                {
                    float z = pz[j] * depth + wave * (1f - Mathf.Abs(pz[j]) * 0.6f);
                    float y = py[j] * top;
                    // 암벽 면은 바위 결대로 조금씩 튀어나온다
                    if (j > 0 && j < across - 1) z += depth * 0.035f * Noise(new Vector3(x * 0.07f, y * 0.09f, j * 1.3f) + off);
                    if ((i == 0 && taperLeft) || (i == along && taperRight)) y = 0f;
                    verts.Add(new Vector3(x, Mathf.Max(0f, y), z));
                }
            }
            for (int i = 0; i < along; i++)
            for (int j = 0; j < across; j++)
            {
                int a = i * (across + 1) + j, b = a + 1, c = a + across + 1, d = c + 1;
                Quad(tris, a, b, c, d);
            }
            float band = Mathf.Max(1f, height / 5f);
            return Facet("Escarpment", verts, tris, 4, (a, b, c, n) =>
            {
                float y = (a.y + b.y + c.y) / 3f;
                if (n.y > 0.72f) return y < height * 0.14f && n.z > -0.2f ? 3 : 0;
                if (y < height * 0.1f) return 3;
                // 지층: 높이 띠마다 밝고 어두운 바위가 번갈아
                return Mathf.FloorToInt(y / band) % 2 == 0 ? 2 : 1;
            }, new Vector3(0f, -depth, -depth * 0.3f));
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
