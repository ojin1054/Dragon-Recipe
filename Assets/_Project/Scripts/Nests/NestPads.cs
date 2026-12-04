using System;
using System.Collections.Generic;
using DragonRecipe.Care;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 둥지 착지대 (R-346): 둥지마다 드래곤이 내려앉을 수 있는 넓은 돌 단. 둥지 바위산 옆, 랜드마크 쪽 땅에 있고
    /// 랜드마크까지 디딤돌 길이 이어진다. 고향은 절벽 앞 골짜기에 있다.
    /// 둘레에 화로 넷, 가운데에 금빛 고리가 새겨져 있다. 네임드 몬스터를 들고 이 위에 내려앉으면 펫 창고로 데려간다.
    /// 자리는 지형을 다 세운 뒤 레이로 평지를 찾아 정한다 (산·물·마을·나무를 피한다).
    /// </summary>
    public static class NestPads
    {
        /// <summary>돌 단 반지름 (m). 넓게: 다 자란 드래곤도 여유 있게 내려앉는다</summary>
        public const float Radius = 17f;
        /// <summary>돌 단 높이 (땅 위, m)</summary>
        public const float Height = 1.1f;
        /// <summary>내려앉았다고 쳐 주는 반지름 (가장자리에 걸쳐도 된다)</summary>
        public const float CatchRadius = Radius + 5f;

        public struct Pad
        {
            public string siteId;
            /// <summary>돌 단 윗면 가운데</summary>
            public Vector3 center;
            public float radius;
        }

        static readonly List<Pad> _pads = new List<Pad>();
        public static IReadOnlyList<Pad> All => _pads;

        /// <summary>그 자리가 어느 둥지 착지대 위인지 (없으면 false)</summary>
        public static bool At(Vector3 pos, out Pad pad)
        {
            foreach (var p in _pads)
                if (NamedLogic.OnPad(pos, p.center, p.radius))
                {
                    pad = p;
                    return true;
                }
            pad = default;
            return false;
        }

        /// <summary>
        /// 날아 지나가며 내려놓는 범위 (R-358): 돌 단 가운데에서 수평 40m, 윗면에서 35m 높이 안.
        /// 빠르게 나는 드래곤이 평지도 아닌 곳에 정확히 멈춰 서기는 어려우므로, 낮게 스쳐 지나가기만 해도 데려간다.
        /// </summary>
        public const float DropRadius = 40f, DropHeight = 35f;

        /// <summary>그 자리가 어느 둥지 착지대의 내려놓는 범위 안인지 (없으면 false)</summary>
        public static bool InDropZone(Vector3 pos, out Pad pad)
        {
            foreach (var p in _pads)
                if (NamedLogic.InDropZone(pos, p.center, DropRadius, DropHeight))
                {
                    pad = p;
                    return true;
                }
            pad = default;
            return false;
        }

        public static void Clear() => _pads.Clear();

        static readonly Color Stone = new Color(0.56f, 0.53f, 0.49f);
        static readonly Color StoneDark = new Color(0.4f, 0.38f, 0.35f);
        static readonly Color Moss = new Color(0.42f, 0.47f, 0.33f);
        static readonly Color Gold = new Color(1f, 0.78f, 0.32f);
        static readonly Color Fire = new Color(1f, 0.55f, 0.15f);

        /// <summary>
        /// 둥지 하나의 착지대를 세운다. tint = 색 머티리얼, glow = 빛나는 머티리얼 (색, 세기).
        /// 평지를 못 찾으면 세우지 않는다 (false)
        /// </summary>
        public static bool Build(NestSite site, Transform parent, Func<Color, Material> tint, Func<Color, float, Material> glow)
        {
            if (!FindSpot(site, out var ground)) return false;
            var root = new GameObject("LandingPad_" + site.id).transform;
            root.SetParent(parent, false);
            var face = -site.Forward; // 둥지 → 랜드마크 쪽
            root.SetPositionAndRotation(ground, Quaternion.LookRotation(face));

            var stone = tint(Stone);
            var dark = tint(StoneDark);
            var moss = tint(Moss);

            // 돌 단: 모서리를 깎은 낮은 원판 (땅에 조금 묻힌다). 밟히는 콜라이더
            var slab = Piece(root, "Slab", SlabMesh(), Vector3.zero, Quaternion.identity, Vector3.one, stone);
            slab.AddComponent<MeshCollider>().sharedMesh = slab.GetComponent<MeshFilter>().sharedMesh;

            // 가장자리 연석: 납작하게 다듬은 돌들이 둘레를 두른다
            var rng = new System.Random(site.id.GetHashCode() & 0x7fffffff);
            const int Curbs = 22;
            for (int i = 0; i < Curbs; i++)
            {
                float a = (i + 0.5f) / Curbs * Mathf.PI * 2f;
                var at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Radius - 0.4f) + Vector3.up * (Height - 0.05f);
                var rot = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
                float len = 4.4f + (float)rng.NextDouble() * 0.5f;
                var curb = Piece(root, "Curb", RockMesh.Blob(30 + i, 0.12f, 14, 8), at, rot, new Vector3(len, 0.75f, 1.6f), dark);
                curb.GetComponent<MeshRenderer>().sharedMaterials = new[] { dark, moss };
            }

            // 가운데 금빛 고리 두 겹 (위에서 보면 과녁처럼 보인다)
            var ringMat = glow(Gold, 0.9f);
            Piece(root, "Ring", RingMesh(Radius * 0.58f, 0.55f, 0.1f), Vector3.up * (Height + 0.02f), Quaternion.identity, Vector3.one, ringMat, shadows: false);
            Piece(root, "RingInner", RingMesh(Radius * 0.2f, 0.4f, 0.1f), Vector3.up * (Height + 0.02f), Quaternion.identity, Vector3.one, ringMat, shadows: false);

            // 화로 넷: 돌 기둥 위 돌 그릇에 불이 탄다
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                var at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Radius + 2.4f);
                Brazier(root, at, stone, dark, glow(Fire, 2.2f));
            }

            // 랜드마크까지 디딤돌 길
            if (!site.IsHome && !site.side) Path(root, site, ground, dark, moss, rng);

            _pads.RemoveAll(p => p.siteId == site.id);
            _pads.Add(new Pad { siteId = site.id, center = ground + Vector3.up * Height, radius = CatchRadius });
            return true;
        }

        /// <summary>
        /// 평지 자리 찾기: 둥지 바위산에서 비켜 난 고리 위 여러 자리를 랜드마크 쪽(고향은 골짜기 쪽)부터 본다.
        /// 둘레 여러 점의 땅이 고르고, 산·물·마을이 아니어야 한다
        /// </summary>
        static bool FindSpot(NestSite site, out Vector3 ground)
        {
            var fwd = site.Forward;
            var right = new Vector3(fwd.z, 0f, -fwd.x);
            // 먼 둥지: 바위산 옆 뒤쪽 (랜드마크 방향으로 기운 양옆). 고향: 절벽 앞 골짜기
            float[] angles = site.IsHome
                ? new[] { 0f, 15f, -15f, 30f, -30f, 45f, -45f }
                : new[] { 120f, -120f, 100f, -100f, 140f, -140f, 80f, -80f, 160f, -160f, 60f, -60f };
            float[] dists = site.IsHome ? new[] { 120f, 150f, 95f, 180f } : new[] { 82f, 95f, 110f, 130f };
            foreach (float d in dists)
                foreach (float a in angles)
                {
                    float r = a * Mathf.Deg2Rad;
                    var dir = fwd * Mathf.Cos(r) + right * Mathf.Sin(r);
                    var p = site.nestFloor + dir * d;
                    p.y = 0f;
                    if (Fits(p, out ground)) return true;
                }
            ground = default;
            return false;
        }

        static bool Fits(Vector3 p, out Vector3 ground)
        {
            ground = default;
            if (NestPeaks.Contains(p, Radius + 4f)) return false;
            if (NestRivers.NearHomeWater(p, Radius + 6f)) return false;
            if (DragonRecipe.Tribes.TribeLands.Contains(p, DragonRecipe.Tribes.TribeLands.VillageRadius + Radius)) return false;
            if (!Ground(p, out var mid) || mid.y > 6f) return false;
            // 둘레 여덟 점이 모두 비슷한 높이의 맨땅이어야 한다 (나무·바위·물이 걸리면 안 됨)
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Radius + 3f);
                if (!Ground(q, out var h) || Mathf.Abs(h.y - mid.y) > 2.2f) return false;
            }
            if (mid.y < -0.3f) return false; // 물 밑
            ground = mid;
            return true;
        }

        static bool Ground(Vector3 p, out Vector3 point)
        {
            point = default;
            if (!Physics.Raycast(p + Vector3.up * 400f, Vector3.down, out var hit, 800f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < 0.85f) return false;
            point = hit.point;
            return true;
        }

        static void Path(Transform root, NestSite site, Vector3 from, Material dark, Material moss, System.Random rng)
        {
            var to = NestLandmark.GroundSpot(site);
            var flat = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float len = flat.magnitude - 34f; // 랜드마크 밑동 앞에서 멈춘다
            if (len <= Radius + 4f) return;
            var dir = flat / flat.magnitude;
            var side = new Vector3(dir.z, 0f, -dir.x);
            var path = new GameObject("Path").transform;
            path.SetParent(root.parent, false);
            int n = 0;
            for (float s = Radius + 4f; s < len; s += 5.2f)
            {
                float wobble = Mathf.Sin(s * 0.07f) * 3.5f;
                var p = from + dir * s + side * (wobble + ((float)rng.NextDouble() - 0.5f) * 1.2f);
                if (!Ground(p, out var g) || g.y > 6f || g.y < -0.3f) continue;
                var rot = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, (float)rng.NextDouble() * 50f - 25f, 0f);
                float w = 2.6f + (float)rng.NextDouble() * 0.8f;
                var go = Piece(path, "Step", RockMesh.Blob(70 + n++, 0.14f, 12, 7), g + Vector3.up * 0.08f, rot, new Vector3(w * 1.25f, 0.42f, w), dark);
                go.GetComponent<MeshRenderer>().sharedMaterials = new[] { dark, moss };
            }
        }

        static void Brazier(Transform root, Vector3 at, Material stone, Material dark, Material fire)
        {
            var b = new GameObject("Brazier").transform;
            b.SetParent(root, false);
            b.localPosition = at;
            // 기둥: 밑이 넓고 위로 살짝 가늘어지는 깎은 돌
            Piece(b, "Post", Lathe("PadPost", new[] { (0f, 0.95f), (0.35f, 0.9f), (0.5f, 0.68f), (2.3f, 0.58f), (2.5f, 0.75f), (2.7f, 0.75f) }), Vector3.zero, Quaternion.identity, Vector3.one, dark);
            // 그릇
            Piece(b, "Bowl", Lathe("PadBowl", new[] { (0f, 0.4f), (0.25f, 0.9f), (0.6f, 1.25f), (0.8f, 1.35f), (0.85f, 1.2f), (0.62f, 1.05f) }), Vector3.up * 2.6f, Quaternion.identity, Vector3.one, stone);
            // 불: 겹친 불꽃 셋이 일렁인다
            var flame = new GameObject("Flame").transform;
            flame.SetParent(b, false);
            flame.localPosition = Vector3.up * 3.3f;
            var mesh = FlameMesh();
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f;
                var off = Quaternion.Euler(0f, a, 0f) * new Vector3(0.28f, 0f, 0f);
                Piece(flame, "Tongue", mesh, off, Quaternion.Euler(0f, a, 0f), new Vector3(0.75f, 1.2f - i * 0.15f, 0.75f), fire, shadows: false);
            }
            Piece(flame, "Core", mesh, Vector3.zero, Quaternion.identity, new Vector3(1f, 1.7f, 1f), fire, shadows: false);
            flame.gameObject.AddComponent<PadFlame>();
        }

        // ───────── 메시 ─────────

        static Mesh _slab, _flame;
        static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

        /// <summary>모서리를 둥글게 깎은 원판 (반지름 Radius, 윗면 높이 Height, 땅속으로 1.5m)</summary>
        static Mesh SlabMesh()
        {
            if (_slab) return _slab;
            // (반지름 비율, 높이) 단면: 윗면 가운데 → 모서리 둥근 깎기 → 옆면 → 땅속
            var profile = new List<(float r, float y)> { (0f, Height + 0.06f), (Radius * 0.5f, Height + 0.03f), (Radius - 0.9f, Height) };
            for (int i = 1; i <= 5; i++)
            {
                float t = i / 5f * Mathf.PI * 0.5f;
                profile.Add((Radius - 0.9f + Mathf.Sin(t) * 0.9f, Height - 0.9f + Mathf.Cos(t) * 0.9f));
            }
            profile.Add((Radius + 0.15f, -0.2f));
            profile.Add((Radius + 0.3f, -1.5f));
            _slab = LatheMesh("PadSlab", profile, 64, 0.06f);
            return _slab;
        }

        static Mesh Lathe(string key, (float y, float r)[] rows)
        {
            if (_meshes.TryGetValue(key, out var m) && m) return m;
            var profile = new List<(float r, float y)>();
            // 위에서 아래로 훑어야 겉면이 바깥을 본다
            for (int i = rows.Length - 1; i >= 0; i--) profile.Add((rows[i].r, rows[i].y));
            return _meshes[key] = LatheMesh(key, profile, 20, 0f);
        }

        /// <summary>단면(반지름, 높이)을 y축으로 돌려 만든 매끈한 몸. wobble = 둘레를 조금 울퉁불퉁하게 (손으로 깎은 느낌)</summary>
        static Mesh LatheMesh(string name, List<(float r, float y)> profile, int sides, float wobble)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            int rows = profile.Count;
            for (int i = 0; i < rows; i++)
                for (int j = 0; j <= sides; j++)
                {
                    float a = j % sides * Mathf.PI * 2f / sides;
                    float r = profile[i].r * (1f + wobble * (Mathf.Sin(a * 5f) * 0.4f + Mathf.Sin(a * 13f + 1.3f) * 0.25f) * Mathf.Clamp01(profile[i].r / 4f) * 0.25f);
                    v.Add(new Vector3(Mathf.Cos(a) * r, profile[i].y, Mathf.Sin(a) * r));
                }
            for (int i = 0; i + 1 < rows; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * (sides + 1) + j, b = a + 1, c = a + sides + 1, d = c + 1;
                    t.Add(a); t.Add(b); t.Add(c);
                    t.Add(b); t.Add(d); t.Add(c);
                }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>바닥에 눕힌 납작한 고리 (반지름 r, 폭 w, 두께 h)</summary>
        static Mesh RingMesh(float r, float w, float h)
        {
            string key = $"PadRing_{r:0.0}_{w:0.00}";
            if (_meshes.TryGetValue(key, out var m) && m) return m;
            var profile = new List<(float r, float y)> { (r - w, 0f), (r - w * 0.6f, h), (r + w * 0.6f, h), (r + w, 0f) };
            return _meshes[key] = LatheMesh(key, profile, 72, 0f);
        }

        /// <summary>불꽃 한 혀: 밑이 둥글고 위로 뾰족하게 비틀린다</summary>
        static Mesh FlameMesh()
        {
            if (_flame) return _flame;
            var profile = new List<(float r, float y)>();
            for (int i = 10; i >= 0; i--) // 위에서 아래로 (겉면이 바깥을 보게)
            {
                float u = i / 10f;
                float r = Mathf.Sin(Mathf.Min(1f, u * 1.6f + 0.15f) * Mathf.PI * 0.5f) * (1f - u) * 0.45f;
                profile.Add((Mathf.Max(0.002f, r), u));
            }
            _flame = LatheMesh("PadFlame", profile, 12, 0f);
            return _flame;
        }

        static GameObject Piece(Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool shadows = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }

    /// <summary>착지대 화로 불꽃: 높이와 굵기가 일렁인다</summary>
    public class PadFlame : MonoBehaviour
    {
        float _seed;
        Vector3 _base;

        void Start()
        {
            _seed = transform.position.x * 0.13f + transform.position.z * 0.07f;
            _base = transform.localScale;
        }

        void Update()
        {
            float t = Time.time * 7f + _seed;
            float h = 1f + 0.16f * Mathf.Sin(t) + 0.08f * Mathf.Sin(t * 2.3f + 1f);
            float w = 1f - 0.07f * Mathf.Sin(t * 1.7f + 0.5f);
            transform.localScale = new Vector3(_base.x * w, _base.y * h, _base.z * w);
            transform.localRotation = Quaternion.Euler(0f, t * 9f, Mathf.Sin(t * 0.8f) * 4f);
        }
    }
}
