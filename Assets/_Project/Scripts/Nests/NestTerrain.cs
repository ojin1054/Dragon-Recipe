using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 먼 둥지로 가는 길의 지형: 고향 둘레는 평지 그대로 두고, 둥지가 멀어질수록(tier가 높을수록)
    /// 언덕이 많아지고, 앞 둥지에서 오는 길 한가운데에 좌우 절벽 사이로 지그재그로 꺾이는 협곡이 놓인다.
    /// 협곡은 멀수록 길고 좁고 높다. 위로 넘어갈 수도 있지만, 안으로 빠져나가면 아슬아슬한 비행이 된다.
    /// 절벽과 언덕은 콜라이더가 있어 박으면 추락한다.
    /// </summary>
    public static class NestTerrain
    {
        /// <summary>앞 둥지에서 이 둥지까지 길의 어느 구간에 협곡을 놓는지 (0~1)</summary>
        public const float CanyonFrom = 0.32f, CanyonTo = 0.74f;
        public const float WallThickness = 34f;

        /// <summary>협곡이 꺾이는 마디 수 (멀수록 많다)</summary>
        public static int Bends(int tier) => 3 + Mathf.Clamp(tier, 1, 6);
        /// <summary>협곡 가운데 길에서 좌우로 벗어나는 거리 (m)</summary>
        public static float Sway(int tier) => 25f + 5f * Mathf.Clamp(tier, 1, 6);
        /// <summary>협곡 가운데에서 절벽까지 (m). 멀수록 좁다</summary>
        public static float HalfWidth(int tier) => Mathf.Max(24f, 40f - 3f * Mathf.Clamp(tier, 1, 6));
        /// <summary>절벽 높이 (m). 멀수록 높다</summary>
        public static float WallHeight(int tier) => 25f + 12f * Mathf.Clamp(tier, 1, 6);
        /// <summary>길 둘레 언덕 수. 멀수록 많다</summary>
        public static int Hills(int tier) => 6 + 5 * Mathf.Clamp(tier, 1, 6);

        /// <summary>
        /// 협곡 가운데 길의 꺾이는 점들 (땅 위, y = 0). 처음과 끝은 길 위에 있고, 그 사이는 좌우로 번갈아 벗어난다.
        /// </summary>
        public static List<Vector3> CanyonPath(Vector3 from, Vector3 to, int tier)
        {
            from.y = to.y = 0f;
            var pts = new List<Vector3>();
            Vector3 along = to - from;
            if (along.sqrMagnitude < 1f) return pts;
            Vector3 dir = along.normalized;
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            int bends = Bends(tier);
            float sway = Sway(tier);
            for (int i = 0; i <= bends; i++)
            {
                float t = Mathf.Lerp(CanyonFrom, CanyonTo, i / (float)bends);
                float off = i == 0 || i == bends ? 0f : (i % 2 == 1 ? sway : -sway);
                pts.Add(from + along * t + side * off);
            }
            return pts;
        }

        /// <summary>점 p가 협곡 길(가운데 선)에서 얼마나 떨어져 있는지 (m). 길이 없으면 아주 큰 값</summary>
        public static float DistanceToPath(List<Vector3> path, Vector3 p)
        {
            float best = float.MaxValue;
            p.y = 0f;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector3 a = path[i], b = path[i + 1], ab = b - a;
                float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, Vector3.Distance(p, a + ab * t));
            }
            return best;
        }

        /// <summary>앞 둥지(prev)에서 site로 가는 길에 협곡과 언덕을 세운다</summary>
        public static Transform Build(Transform parent, NestSite prev, NestSite site, Material rock, Material hill)
        {
            var root = new GameObject("NestTerrain_" + site.id).transform;
            root.SetParent(parent, false);
            if (prev == null || site == null || site.tier <= 0 || !rock) return root;

            var rng = new System.Random(site.id.GetHashCode() & 0x7fffffff);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            Vector3 from = prev.areaCenter, to = site.areaCenter;
            rock = LandscapeArt.Slate(rock);
            var path = CanyonPath(from, to, site.tier);
            float half = HalfWidth(site.tier), height = WallHeight(site.tier);

            // ── 협곡: 마디마다 좌우 절벽 한 쌍. 마디가 이어지는 모서리는 조금 겹쳐 틈이 없게 한다 ──
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector3 a = path[i], b = path[i + 1];
                Vector3 seg = b - a;
                float len = seg.magnitude;
                if (len < 1f) continue;
                Vector3 dir = seg / len;
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                var rot = Quaternion.LookRotation(dir);
                Vector3 mid = (a + b) * 0.5f;
                for (int s = -1; s <= 1; s += 2)
                {
                    float h = height * R(0.85f, 1.15f);
                    var wall = Prim(PrimitiveType.Cube, "Canyon_Wall", root,
                        mid + side * (s * (half + WallThickness * 0.5f)) + Vector3.up * (h * 0.5f),
                        new Vector3(WallThickness, h, len + WallThickness * 0.6f), rock);
                    wall.transform.rotation = rot;
                    // 절벽 위 울퉁불퉁한 바위 (모양만)
                    for (int k = 0; k < 2; k++)
                    {
                        float along = R(-0.4f, 0.4f) * len;
                        float size = R(10f, 18f);
                        var lump = Prim(PrimitiveType.Cube, "Canyon_Crag", root,
                            mid + dir * along + side * (s * (half + WallThickness * R(0.35f, 0.75f))) + Vector3.up * (h + size * 0.3f),
                            new Vector3(size * 1.4f, size, size * 1.6f), rock, collider: false);
                        lump.transform.rotation = rot * Quaternion.Euler(R(-12f, 12f), R(0f, 90f), R(-12f, 12f));
                    }
                }
            }

            // ── 언덕: 길 둘레에 둥근 둔덕. 협곡 안과 둥지 구역(동물이 사는 곳)은 피한다 ──
            Vector3 route = to - from;
            route.y = 0f;
            float routeLen = route.magnitude;
            if (routeLen > 1f)
            {
                Vector3 dir = route / routeLen;
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                float keepOut = half + WallThickness + 20f;
                int want = Hills(site.tier);
                for (int i = 0, tries = 0; i < want && tries < want * 8; tries++)
                {
                    Vector3 p = from + dir * (routeLen * R(0.18f, 0.9f)) + side * R(-260f, 260f);
                    if (DistanceToPath(path, p) < keepOut) continue;
                    if (InArea(site, p, 30f) || InArea(prev, p, 30f)) continue;
                    float radius = R(26f, 58f);
                    float h = R(5f, 9f) + 3f * site.tier;
                    var go = new GameObject("Hill", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                    go.transform.SetParent(root, false);
                    go.transform.position = p;
                    var mesh = RockMesh.Hill(radius, h * .65f, i + site.tier * 431, 22, 8);
                    go.GetComponent<MeshFilter>().sharedMesh = mesh;
                    go.GetComponent<MeshCollider>().sharedMesh = mesh;
                    go.GetComponent<Renderer>().sharedMaterials = new[] { hill ? hill : rock, rock };
                    i++;
                }
            }
            return root;
        }

        static bool InArea(NestSite s, Vector3 p, float margin)
        {
            Vector2 half = s.areaSize * 0.5f + Vector2.one * margin;
            return Mathf.Abs(p.x - s.areaCenter.x) <= half.x && Mathf.Abs(p.z - s.areaCenter.z) <= half.y;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
