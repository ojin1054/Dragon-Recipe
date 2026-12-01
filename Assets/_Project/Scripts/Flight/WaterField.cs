using System.Collections.Generic;
using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 겹친 원(연못·강·바다 원판)들을 하나로 합친 물의 모양.
    /// - 원 하나하나를 따로 그리면 겹친 자리가 비늘처럼 보이고, 원과 원이 만나는 곳은 뾰족하게 꺾인다.
    ///   그래서 원들을 "부드럽게 합친" 거리장을 쓴다 (smooth union): 원과 원이 만나는 오목한 모서리가 둥글게 메워져
    ///   물가 어디에도 각진 곳이 없다. 강이 바다로 들어가는 하구도 같은 방식으로 둥글게 이어진다.
    /// - 격자 위에서 그 거리장을 재고 윤곽선을 따라 메시를 만든다 (마칭 스퀘어: 칸의 변에서 물가가 지나는 점을 보간).
    /// - 그리는 물(<see cref="Build"/>)과 물 판정(<see cref="WaterRules.DepthAt"/>)이 같은 <see cref="Sample"/>을 쓰므로
    ///   보이는 물과 헤엄·착지가 어긋나지 않는다.
    /// </summary>
    public static class WaterField
    {
        /// <summary>둥글게 메운 모서리(원판 밖이지만 물인 곳)의 깊이: 물가에서 1 m 들어갈 때마다 이만큼, 최대 FilletDepth</summary>
        const float FilletSlope = 0.5f, FilletDepth = 3f;

        static float SmoothMin(float a, float b, float k)
        {
            if (k <= 0f) return Mathf.Min(a, b);
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        /// <summary>
        /// 이 자리에서 물가까지의 거리 (m): 물 안쪽은 음수, 밖은 양수. depth = 이 자리의 물 깊이 (밖이면 0).
        /// grow = 물가를 이만큼 바깥으로 민다 (강가 모래띠는 양수, 깊은 물 얼룩은 음수).
        /// only = 이 번호의 원만 본다 (메시를 만들 때 가까운 원만 추려 넘긴다. null이면 전부)
        /// </summary>
        public static float Sample(IReadOnlyList<PondArea> discs, float x, float z, float grow, float maxDepth, out float depth,
            List<int> only = null)
        {
            depth = 0f;
            if (discs == null) return float.MaxValue;
            // 부드럽게 합치는 폭(blend)이 같은 원끼리 묶어 더한다: 강끼리, 바다끼리. 묶음끼리는 마지막에 다시 둥글게 잇는다
            float hard = float.MaxValue;
            float kA = 0f, sumA = 0f, kB = 0f, sumB = 0f;
            float amp = -1f, noise = 0f;
            int n = only != null ? only.Count : discs.Count;
            for (int i = 0; i < n; i++)
            {
                var d = discs[only != null ? only[i] : i];
                float r = Mathf.Min(d.radiusX, d.radiusZ);
                float ox = x - d.center.x, oz = z - d.center.z;
                // 멀리 있는 원은 일찍 걸러 낸다 (부드럽게 합치는 영향도 5배 폭 밖에서는 없다)
                float reach = Mathf.Max(d.radiusX, d.radiusZ) + d.wobble + Mathf.Max(0f, grow) + d.blend * 5f + 1f;
                if (ox * ox + oz * oz >= reach * reach) continue;
                if (d.wobble != amp)
                {
                    amp = d.wobble;
                    noise = PondArea.Noise(x, z, amp);
                }
                float d2 = d.Dist2(x, z, 0f, noise);
                // 타원도 다루도록: 정규화한 거리에 짧은 반지름을 곱해 미터로 바꾼다
                float sd = (Mathf.Sqrt(d2) - 1f) * Mathf.Max(0.01f, r + d.wobble * noise) - grow;
                if (d2 < 1f) depth = Mathf.Max(depth, WaterRules.DepthOf(d, maxDepth) * (1f - d2));

                if (d.blend <= 0f) hard = Mathf.Min(hard, sd);
                else if (kA == 0f || d.blend == kA)
                {
                    kA = d.blend;
                    sumA += Mathf.Exp(-sd / kA);
                }
                else
                {
                    kB = d.blend;
                    sumB += Mathf.Exp(-sd / kB);
                }
            }
            float s = hard;
            if (sumA > 0f)
            {
                float a = -kA * Mathf.Log(sumA);
                s = s == float.MaxValue ? a : SmoothMin(s, a, kA);
            }
            if (sumB > 0f)
            {
                float b = -kB * Mathf.Log(sumB);
                s = s == float.MaxValue ? b : SmoothMin(s, b, Mathf.Max(kA, kB) * 0.6f);
            }
            // 둥글게 메운 모서리: 원판 밖이지만 물 안이면 얕은 물
            if (s < 0f && grow == 0f) depth = Mathf.Max(depth, Mathf.Min(FilletDepth, -s * FilletSlope));
            return s;
        }

        /// <summary>이 자리에서 물가까지의 거리 (m, 물 안쪽은 음수)</summary>
        public static float Signed(IReadOnlyList<PondArea> discs, float x, float z, float grow = 0f)
            => Sample(discs, x, z, grow, WaterRules.MaxDepth, out _);

        /// <summary>원들을 다 덮는 범위 (xMin, zMin, xMax, zMax)</summary>
        public static Vector4 Bounds(IReadOnlyList<PondArea> discs, float pad)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            foreach (var d in discs)
            {
                float e = d.wobble + d.blend * 2f;
                x0 = Mathf.Min(x0, d.center.x - d.radiusX - e);
                x1 = Mathf.Max(x1, d.center.x + d.radiusX + e);
                z0 = Mathf.Min(z0, d.center.z - d.radiusZ - e);
                z1 = Mathf.Max(z1, d.center.z + d.radiusZ + e);
            }
            return new Vector4(x0 - pad, z0 - pad, x1 + pad, z1 + pad);
        }

        /// <summary>
        /// 합쳐진 물 모양의 메시.
        /// - grow: 물가를 이만큼 바깥으로 민다 (강가 모래띠는 양수, 깊은 물 얼룩은 음수).
        /// - bed: true면 꼭짓점을 그 자리 물 깊이만큼 내린다 (강바닥). false면 평평한 y.
        /// - faceUp: 위를 보는 면인지 (물속에서 올려다보는 수면은 false).
        /// 넓은 바다도 가볍게: 맵을 큰 칸(Block)으로 나눠 물이 있는 칸만 훑고, 온통 물인 큰 칸은 잘게 쪼개지 않는다.
        /// 물가가 지나는 칸만 촘촘해서 물가는 매끄럽고 꼭짓점 수는 적다.
        /// </summary>
        public static Mesh Build(string name, IReadOnlyList<PondArea> discs, float cell, float y, float grow = 0f,
            bool bed = false, bool faceUp = true, bool depthUV = false)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uv = depthUV ? new List<Vector2>() : null;
            if (discs != null && discs.Count > 0)
            {
                cell = Mathf.Max(0.5f, cell);
                var b = Bounds(discs, Mathf.Max(0f, grow) + cell * 2f);
                int nx = Mathf.Max(1, Mathf.CeilToInt((b.z - b.x) / cell));
                int nz = Mathf.Max(1, Mathf.CeilToInt((b.w - b.y) / cell));
                // 큰 칸마다 영향을 주는 원을 모아 둔다
                const int Block = 16;
                int bxn = nx / Block + 1, bzn = nz / Block + 1;
                var blocks = new List<int>[bxn * bzn];
                for (int d = 0; d < discs.Count; d++)
                {
                    var disc = discs[d];
                    float e = disc.wobble + disc.blend * 5f + Mathf.Max(0f, grow) + cell * 2f;
                    float rx = disc.radiusX + e, rz = disc.radiusZ + e;
                    int i0 = Mathf.Clamp(Mathf.FloorToInt((disc.center.x - rx - b.x) / cell) / Block, 0, bxn - 1);
                    int i1 = Mathf.Clamp(Mathf.FloorToInt((disc.center.x + rx - b.x) / cell) / Block, 0, bxn - 1);
                    int j0 = Mathf.Clamp(Mathf.FloorToInt((disc.center.z - rz - b.y) / cell) / Block, 0, bzn - 1);
                    int j1 = Mathf.Clamp(Mathf.FloorToInt((disc.center.z + rz - b.y) / cell) / Block, 0, bzn - 1);
                    for (int bj = j0; bj <= j1; bj++)
                    for (int bi = i0; bi <= i1; bi++)
                        (blocks[bj * bxn + bi] ??= new List<int>()).Add(d);
                }
                // 격자점마다 물 안쪽 값(물가까지 거리, 안쪽이 양수)과 깊이를 한 번씩만 잰다. 원이 없는 칸은 물 밖
                int stride = nx + 1;
                var f = new float[stride * (nz + 1)];
                var depth = bed || depthUV ? new float[f.Length] : null;
                for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    var near = blocks[Mathf.Min(j / Block, bzn - 1) * bxn + Mathf.Min(i / Block, bxn - 1)];
                    float v = -1f, deep = 0f;
                    if (near != null)
                        v = -Sample(discs, b.x + i * cell, b.y + j * cell, grow, WaterRules.MaxDepth, out deep, near);
                    f[j * stride + i] = Mathf.Max(v, -1e6f);
                    if (depth != null) depth[j * stride + i] = deep;
                }

                void Corner(int i, int j)
                {
                    if (depthUV) uv.Add(new Vector2(depth[j * stride + i], 0f));
                    verts.Add(new Vector3(b.x + i * cell, bed ? Mathf.Min(-0.02f, -depth[j * stride + i]) : y, b.y + j * cell));
                }
                void Quad(int i0, int j0, int step)
                {
                    // 위에서 봤을 때 시계 방향: (x0,z0) → (x0,z1) → (x1,z1) → (x1,z0)
                    int start = verts.Count;
                    Corner(i0, j0); Corner(i0, j0 + step); Corner(i0 + step, j0 + step); Corner(i0 + step, j0);
                    tris.Add(start);
                    if (faceUp) { tris.Add(start + 1); tris.Add(start + 2); } else { tris.Add(start + 2); tris.Add(start + 1); }
                    tris.Add(start);
                    if (faceUp) { tris.Add(start + 2); tris.Add(start + 3); } else { tris.Add(start + 3); tris.Add(start + 2); }
                }

                var poly = new List<Vector3>(8);
                var cx = new float[4];
                var cz = new float[4];
                var cv = new float[4];
                var cd = new float[4];
                for (int bj = 0; bj < bzn; bj++)
                for (int bi = 0; bi < bxn; bi++)
                {
                    int i0 = bi * Block, j0 = bj * Block;
                    int i1 = Mathf.Min(i0 + Block, nx), j1 = Mathf.Min(j0 + Block, nz);
                    if (i0 >= i1 || j0 >= j1) continue;
                    // 이 큰 칸이 온통 물인지, 물이 조금이라도 있는지
                    bool any = false, full = i1 - i0 == Block && j1 - j0 == Block;
                    for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        if (f[j * stride + i] > 0f) any = true;
                        else full = false;
                    }
                    if (!any) continue;
                    if (full)
                    {
                        // 온통 물: 수면은 큰 네모 하나, 바닥은 깊이가 바뀌므로 4×4로
                        int step = bed || depthUV ? Block / 4 : Block;
                        for (int j = j0; j < j1; j += step)
                        for (int i = i0; i < i1; i += step)
                            Quad(i, j, step);
                        continue;
                    }
                    for (int j = j0; j < j1; j++)
                    for (int i = i0; i < i1; i++)
                    {
                        float x0 = b.x + i * cell, z0 = b.y + j * cell, x1 = x0 + cell, z1 = z0 + cell;
                        cx[0] = x0; cz[0] = z0; cv[0] = f[j * stride + i];
                        cx[1] = x0; cz[1] = z1; cv[1] = f[(j + 1) * stride + i];
                        cx[2] = x1; cz[2] = z1; cv[2] = f[(j + 1) * stride + i + 1];
                        cx[3] = x1; cz[3] = z0; cv[3] = f[j * stride + i + 1];
                        if (cv[0] <= 0f && cv[1] <= 0f && cv[2] <= 0f && cv[3] <= 0f) continue;
                        if (cv[0] > 0f && cv[1] > 0f && cv[2] > 0f && cv[3] > 0f)
                        {
                            Quad(i, j, 1);
                            continue;
                        }
                        if (depth != null)
                        {
                            cd[0] = depth[j * stride + i];
                            cd[1] = depth[(j + 1) * stride + i];
                            cd[2] = depth[(j + 1) * stride + i + 1];
                            cd[3] = depth[j * stride + i + 1];
                        }
                        poly.Clear();
                        for (int k = 0; k < 4; k++)
                        {
                            int n = (k + 1) & 3;
                            // y에는 그 점의 깊이를 잠깐 담아 둔다 (물가 점은 0)
                            if (cv[k] > 0f) poly.Add(new Vector3(cx[k], depth != null ? cd[k] : 0f, cz[k]));
                            if ((cv[k] > 0f) != (cv[n] > 0f))
                            {
                                // 변 위에서 물가가 지나는 점
                                float t = cv[k] / (cv[k] - cv[n]);
                                poly.Add(new Vector3(Mathf.Lerp(cx[k], cx[n], t), 0f, Mathf.Lerp(cz[k], cz[n], t)));
                            }
                        }
                        if (poly.Count < 3) continue;
                        int start = verts.Count;
                        foreach (var p in poly)
                        {
                            if (depthUV) uv.Add(new Vector2(p.y, 0f));
                            verts.Add(new Vector3(p.x, bed ? Mathf.Min(-0.02f, -p.y) : y, p.z)); // 물가는 땅과 겹치지 않게 살짝 아래
                        }
                        for (int k = 1; k + 1 < poly.Count; k++)
                        {
                            tris.Add(start);
                            if (faceUp) { tris.Add(start + k); tris.Add(start + k + 1); }
                            else { tris.Add(start + k + 1); tris.Add(start + k); }
                        }
                    }
                }
            }
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            if (depthUV) mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            if (bed) mesh.RecalculateNormals();
            else
            {
                var normals = new Vector3[verts.Count];
                var up = faceUp ? Vector3.up : Vector3.down;
                for (int i = 0; i < normals.Length; i++) normals[i] = up;
                mesh.normals = normals;
            }
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
