using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>
    /// 네임드 거처 (R-349 서식지 → R-402): 둥지에서 멀리 떨어진, 그 구역의 정해진 땅에 네임드마다 생김새에 맞는 거처를 세운다.
    /// 네임드는 평소 이 거처 안에 숨어 있다가, 드래곤이 가까이 낮게 오거나 거처를 치면 튀어나온다 (R-410). 지도 표시는 없다: 드래곤이 사냥 구역을 지나 더 나아가며 수상한 곳을 찾아야 한다.
    /// 자리 (R-415): 둥지 폭풍 돔 밖 가까운 산자락이나 바닷가에 등을 붙인다 (NamedLair.Hideout.cs). 마을·길에서 멀다.
    /// 그런 자리를 못 찾을 때만 예전 자리: 사냥 구역 밖, 폭풍 안쪽 경계 안 — 구역 가운데에서 250~290m, 둥지 반대쪽(앞) ±45°.
    /// 모습(사용자가 시안 중 고름, Docs/NamedLairs): 코카트리스 = 돌이 된 숲의 둥지, 페리톤 = 고목 꼭대기 둥지,
    /// 서펜트 = 바위 기둥을 감는 돌 고리, 키메라 = 뼈 쌓인 바위 처마 굴, 만티코어 = 바위 첨탑 꼭대기 둥지, 가고일 = 절벽을 깎은 아치 굴.
    /// </summary>
    public static partial class NamedLair
    {
        /// <summary>거처 자리의 평평한 바닥 반지름 (m): 이 둘레가 고르게 평평해야 세운다</summary>
        public const float Radius = 18f;
        /// <summary>둥지 자리에서 이만큼은 떨어진다 (둥지 바위산에서 보이지 않게)</summary>
        public const float MinFromNest = 400f;
        /// <summary>끝내 못 찾을 때 마지막으로 허락하는 거리</summary>
        public const float MinFromNestLast = 340f;

        /// <summary>
        /// 거처 후보 자리 (순수 계산, 테스트용). 구역 가운데에서 둥지 반대쪽(forward)으로 부채꼴 안의 한 점.
        /// pass 0 = ±45° · 250~290m, pass 1 = ±70° · 230~290m, pass 2 = 한 바퀴 · 220~300m. u, v = 0~1
        /// </summary>
        public static Vector3 Candidate(Vector3 areaCenter, Vector3 forward, int pass, float u, float v)
        {
            float spread = pass == 0 ? 45f : pass == 1 ? 70f : 180f;
            float near = pass == 0 ? 250f : pass == 1 ? 230f : 220f;
            float far = pass == 2 ? 300f : 290f;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            forward.Normalize();
            // y축 둘레로 돌린다 (엔진 호출 없이: 테스트에서도 돈다)
            float ang = (u * 2f - 1f) * spread * Mathf.Deg2Rad, c = Mathf.Cos(ang), s = Mathf.Sin(ang);
            var dir = new Vector3(forward.x * c + forward.z * s, 0f, -forward.x * s + forward.z * c);
            var p = areaCenter + dir * Mathf.Lerp(near, far, v);
            p.y = 0f;
            return p;
        }

        /// <summary>
        /// 거처 자리: 사냥 구역 밖, 둥지에서 MinFromNest 넘게 떨어진 평지 (산·물·마을·길·착지대를 피한다).
        /// 구역마다 자리가 늘 같게 씨앗을 정해 고른다. 못 잡으면 부채꼴을 넓혀 다시 보고, 마지막에만 거리를 MinFromNestLast까지 줄인다
        /// </summary>
        public static bool FindSpot(NestSite site, out Vector3 point)
        {
            var rng = new System.Random((site.id + "_lair").GetHashCode() & 0x7fffffff);
            for (int pass = 0; pass < 3; pass++)
            {
                float minDist = pass < 2 ? MinFromNest : MinFromNestLast;
                for (int attempt = 0; attempt < 90; attempt++)
                {
                    var p = Candidate(site.areaCenter, site.Forward, pass, (float)rng.NextDouble(), (float)rng.NextDouble());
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
            if (DragonRecipe.Tribes.TribeRoutes.Occupied(p, Radius + 10f)) return false;
            if (DragonRecipe.Tribes.TribeLands.Contains(p, DragonRecipe.Tribes.TribeLands.Radius + Radius)) return false; // 마을 땅 밖 (R-415)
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

        /// <summary>
        /// 거처를 세운다 (콜라이더 없음: 날아 지나가도 걸리지 않고, 네임드가 그 사이를 누빈다).
        /// face = 거처 앞(굴 입구·둥지가 보이는 쪽)이 바라볼 곳 (둥지 쪽: 다가오는 드래곤에게 앞모습이 보인다)
        /// </summary>
        public static Transform Build(NamedSpecies sp, Vector3 ground, Transform parent, Vector3 face)
        {
            var root = new GameObject("Lair_" + sp.id).transform;
            root.SetParent(parent, false);
            root.position = ground;
            var look = face - ground;
            look.y = 0f;
            root.rotation = look.sqrMagnitude > 1f ? Quaternion.LookRotation(look.normalized) : Quaternion.identity;
            switch (sp.id)
            {
                case "named_cockatrice": PetrifiedNest(sp, root); break;
                case "named_peryton": CrownNest(sp, root); break;
                case "named_amphiptere": CoilPillars(sp, root); break;
                case "named_chimera": BoneDen(sp, root); break;
                case "named_manticore": SpireEyrie(sp, root); break;
                default: CarvedCave(sp, root); break;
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
