using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>
    /// 네임드 서식지 (R-349): 둥지에서 멀리 떨어진, 그 구역의 정해진 땅에 선 랜드마크. 네임드는 이 둘레를 배회한다.
    /// 지도 표시는 없다: 드래곤이 구역을 날아다니며 찾아야 한다 (멀리서도 보이게 크고, 가운데 수정이 빛난다).
    /// 모습: 갈라진 돌 바닥, 바깥으로 기운 선돌 고리, 가운데로 휘어 덮는 거대한 갈비뼈, 네임드 색으로 빛나는 수정 무더기,
    /// 흩어진 돌 부스러기와 뼛조각.
    /// </summary>
    public static class NamedLair
    {
        /// <summary>서식지 크기 (반지름, m)</summary>
        public const float Radius = 15f;
        /// <summary>둥지 바위산에서 이만큼은 떨어진다 (둥지 앞에 있지 않게)</summary>
        public const float MinFromNest = 170f;

        static readonly Color Stone = new Color(0.42f, 0.4f, 0.38f);
        static readonly Color StoneDark = new Color(0.27f, 0.26f, 0.25f);
        static readonly Color Bone = new Color(0.86f, 0.82f, 0.72f);

        /// <summary>
        /// 서식지 자리: 그 구역 안, 둥지에서 MinFromNest 넘게 떨어진 평지 (산·물·마을·착지대를 피한다).
        /// 구역마다 자리가 늘 같게 씨앗을 정해 고른다. 멀리 못 잡으면 거리를 줄여 다시 본다
        /// </summary>
        public static bool FindSpot(NestSite site, out Vector3 point)
        {
            var rng = new System.Random((site.id + "_lair").GetHashCode() & 0x7fffffff);
            var half = site.areaSize * 0.5f;
            foreach (float minDist in new[] { MinFromNest, MinFromNest * 0.75f, 110f })
            {
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    var p = site.areaCenter + new Vector3(((float)rng.NextDouble() * 2f - 1f) * half.x, 0f, ((float)rng.NextDouble() * 2f - 1f) * half.y);
                    if (site.FlatDistance(p) < minDist) continue;
                    if (Fits(p, out point)) return true;
                }
            }
            point = default;
            return false;
        }

        static bool Fits(Vector3 p, out Vector3 ground)
        {
            ground = default;
            if (NestPeaks.Contains(p, Radius + 8f)) return false;
            if (NestRivers.NearHomeWater(p, Radius + 8f)) return false;
            if (DragonRecipe.Tribes.TribeLands.Contains(p, DragonRecipe.Tribes.TribeLands.VillageRadius + Radius + 10f)) return false;
            foreach (var pad in NestPads.All)
                if (new Vector2(pad.center.x - p.x, pad.center.z - p.z).magnitude < 90f) return false;
            if (!Ground(p, out var mid) || mid.y > 8f || mid.y < -0.3f) return false;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Radius;
                if (!Ground(q, out var h) || Mathf.Abs(h.y - mid.y) > 3f || h.y < -0.3f) return false;
            }
            ground = mid;
            return true;
        }

        static bool Ground(Vector3 p, out Vector3 point)
        {
            point = default;
            if (!Physics.Raycast(p + Vector3.up * 400f, Vector3.down, out var hit, 800f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < 0.8f) return false;
            point = hit.point;
            return true;
        }

        /// <summary>서식지 오브젝트를 세운다 (콜라이더 없음: 날아 지나가도 걸리지 않고, 네임드가 그 사이를 누빈다)</summary>
        public static Transform Build(NamedSpecies sp, Vector3 ground, Transform parent)
        {
            var root = new GameObject("Lair_" + sp.id).transform;
            root.SetParent(parent, false);
            root.position = ground;
            var rng = new System.Random(sp.id.GetHashCode() & 0x7fffffff);
            float R() => (float)rng.NextDouble();
            root.rotation = Quaternion.Euler(0f, R() * 360f, 0f);

            var stone = NamedLook.Mat;
            var tint = sp.color;
            Color dark = Color.Lerp(StoneDark, tint, 0.18f);
            Color mid = Color.Lerp(Stone, tint, 0.12f);

            // 갈라진 돌 바닥: 납작한 바위 몇 장을 겹쳐 깐다
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f + R() * 30f;
                var off = Quaternion.Euler(0f, a, 0f) * Vector3.forward * (i == 0 ? 0f : Radius * 0.45f);
                float w = i == 0 ? Radius * 1.3f : Radius * (0.7f + R() * 0.25f);
                Piece(root, "Floor", RockMesh.Blob(300 + i, 0.16f, 14, 6), off + Vector3.down * 0.25f, Quaternion.Euler(0f, R() * 360f, 0f),
                    new Vector3(w, 0.9f, w * (0.8f + R() * 0.3f)), dark, Color.Lerp(dark, mid, 0.5f));
            }

            // 선돌 고리: 바깥으로 기운 키 큰 돌 일곱
            const int stones = 7;
            for (int i = 0; i < stones; i++)
            {
                float a = (i + R() * 0.3f) / stones * 360f;
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                float h = 7f + R() * 6f;
                var rot = Quaternion.LookRotation(dir) * Quaternion.Euler(8f + R() * 10f, 0f, (R() - 0.5f) * 10f);
                var go = Piece(root, "Monolith", RockMesh.Blob(320 + i, 0.2f, 10, 10), dir * Radius + Vector3.up * (h * 0.4f), rot,
                    new Vector3(2.2f + R() * 0.8f, h, 1.5f + R() * 0.5f), mid, Color.Lerp(mid, tint, 0.35f));
                // 꼭대기에 빛나는 금 (새긴 무늬)
                if (i % 2 == 0)
                    Piece(go.transform, "Rune", BeastMesh.Egg(), new Vector3(0f, 0.25f, -0.52f), Quaternion.identity, new Vector3(0.18f, 0.06f, 0.05f),
                        NamedLook.Glow(tint), null, shadows: false);
            }

            // 거대한 갈비뼈: 땅에서 솟아 가운데로 휘어 덮는다 (짐승 무덤)
            var ribMesh = BeastMesh.Taper(0.065f, 0.014f, 0.55f, 10);
            var boneMat = NamedLook.Mat;
            for (int i = 0; i < 5; i++)
            {
                float z = (i - 2f) * 2.6f;
                foreach (int s in new[] { -1, 1 })
                {
                    var outward = new Vector3(s, 0f, 0f);
                    float len = 13f - Mathf.Abs(i - 2f) * 1.6f;
                    Piece(root, "Rib", ribMesh, new Vector3(s * 6.2f, -0.4f, z), Quaternion.LookRotation(outward) * Quaternion.Euler(-80f, 0f, 0f),
                        new Vector3(9f, 9f, len), Bone, null);
                }
            }
            // 등뼈: 갈비뼈를 잇는 마디
            for (int i = 0; i < 8; i++)
                Piece(root, "Vertebra", BeastMesh.Egg(), new Vector3(0f, 0.3f, (i - 3.5f) * 1.6f), Quaternion.Euler(0f, 0f, 0f), new Vector3(1.1f, 0.8f, 0.9f), Bone, null);

            // 수정 무더기: 네임드 색으로 빛난다 (멀리서도 보이는 표식)
            var glow = NamedLook.Glow(Color.Lerp(tint, Color.white, 0.25f));
            var crystal = CrystalMesh();
            for (int i = 0; i < 7; i++)
            {
                float h = i == 0 ? 11f : 3.5f + R() * 4f;
                float a = i * 51f + R() * 20f;
                var off = i == 0 ? Vector3.zero : Quaternion.Euler(0f, a, 0f) * Vector3.forward * (1.4f + R() * 1.6f);
                var rot = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(i == 0 ? 0f : 18f + R() * 22f, 0f, 0f);
                float w = i == 0 ? 2.6f : 1f + R() * 0.7f;
                var go = new GameObject("Crystal", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.transform.localPosition = off + Vector3.up * 0.2f;
                go.transform.localRotation = rot;
                go.transform.localScale = new Vector3(w, h, w);
                go.GetComponent<MeshFilter>().sharedMesh = crystal;
                go.GetComponent<MeshRenderer>().sharedMaterial = glow;
            }
            // 수정 빛이 둘레 돌을 물들인다
            var light = new GameObject("LairLight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = Vector3.up * 6f;
            light.type = LightType.Point;
            light.color = tint;
            light.range = Radius * 2.2f;
            light.intensity = 2.2f;
            light.shadows = LightShadows.None;

            // 부스러기·뼛조각
            for (int i = 0; i < 12; i++)
            {
                var at = Quaternion.Euler(0f, R() * 360f, 0f) * Vector3.forward * (3f + R() * (Radius + 4f));
                if (i % 3 == 0)
                    Piece(root, "BoneShard", BeastMesh.Taper(0.12f, 0.03f, 0.1f), at + Vector3.up * 0.15f, Quaternion.Euler(80f + R() * 15f, R() * 360f, 0f),
                        new Vector3(1.6f, 1.6f, 1.8f + R() * 1.6f), Bone, null);
                else
                {
                    float s = 0.6f + R() * 1.4f;
                    Piece(root, "Rubble", RockMesh.Blob(340 + i, 0.3f, 10, 7), at + Vector3.up * (s * 0.25f), Quaternion.Euler(R() * 360f, R() * 360f, 0f),
                        new Vector3(s * 1.2f, s * 0.8f, s), mid, Color.Lerp(mid, dark, 0.5f));
                }
            }
            return root;
        }

        static GameObject Piece(Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Color c, Color? top, bool shadows = true)
        {
            var mat = DragonRecipe.Core.TintCache.Get(NamedLook.Mat, c);
            return Piece(parent, name, mesh, pos, rot, scale, mat, top.HasValue ? DragonRecipe.Core.TintCache.Get(NamedLook.Mat, top.Value) : null, shadows);
        }

        static GameObject Piece(Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, Material top, bool shadows = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = top != null && mesh.subMeshCount > 1 ? new[] { mat, top } : new[] { mat };
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Mesh _crystal;

        /// <summary>육각 수정 기둥 (밑 지름 1, 높이 1, 끝이 뾰족). 면마다 꼭짓점을 따로 둬 각진 결정면이 반짝인다</summary>
        static Mesh CrystalMesh()
        {
            if (_crystal) return _crystal;
            const int sides = 6;
            // (반지름, 높이): 밑 → 어깨 → 끝
            var prof = new[] { (0.42f, 0f), (0.5f, 0.12f), (0.46f, 0.72f), (0f, 1f) };
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i + 1 < prof.Length; i++)
                for (int j = 0; j < sides; j++)
                {
                    float a0 = j * Mathf.PI * 2f / sides, a1 = (j + 1) * Mathf.PI * 2f / sides;
                    Vector3 P(float r, float y, float a) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    var p0 = P(prof[i].Item1, prof[i].Item2, a0);
                    var p1 = P(prof[i].Item1, prof[i].Item2, a1);
                    var p2 = P(prof[i + 1].Item1, prof[i + 1].Item2, a0);
                    var p3 = P(prof[i + 1].Item1, prof[i + 1].Item2, a1);
                    int b = v.Count;
                    v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                    // 겉면이 바깥을 보게 (y축 둘레 반시계)
                    t.Add(b); t.Add(b + 2); t.Add(b + 1);
                    t.Add(b + 1); t.Add(b + 2); t.Add(b + 3);
                }
            _crystal = new Mesh { name = "LairCrystal" };
            _crystal.SetVertices(v);
            _crystal.SetTriangles(t, 0);
            _crystal.RecalculateNormals();
            _crystal.RecalculateBounds();
            return _crystal;
        }
    }
}
