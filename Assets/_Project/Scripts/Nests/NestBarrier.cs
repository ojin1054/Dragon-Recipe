using System.Collections;
using System.Collections.Generic;
using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 바람길 보호막: 아직 못 찾은 둥지 구역을 둥글게 덮은 바람의 돔.
    /// - 밖에서는 안이 보이지 않는다 (불투명한 돔). 안에서는 밖이 보인다 (돔 안쪽 면은 그리지 않는다).
    /// - 돔 겉에는 바람 줄기 띠가 두 겹으로 서로 반대쪽으로 돈다.
    /// - 돔 겉에서 안쪽으로 두꺼운 바람 안개 층이 있다: 드래곤이 들어서면 화면이 안개에 든 것처럼 뿌예졌다가, 층을 지나면 걷힌다
    ///   (<see cref="MistAt"/>, 화면 처리는 NestStorm). 돔 면을 지나는 순간에는 이미 뿌옇기 때문에 돔 조각이 화면을 가리지 않는다.
    /// - 뚫고 들어가 둥지를 찾으면(등록) 연출이 나온다: 화면이 둥지 구역을 멀리서 비추고,
    ///   바람이 점점 세게 돔을 휘감다가, 돔이 조각나지 않고 통째로 옅어지면서 바람 줄기들이 제각기 다른 쪽으로 풀려 날아가 사라진다.
    ///   그동안 게임은 멈춰 있다.
    /// 돔은 폭풍 띠를 거의 다 덮을 만큼 크다. NestStorm이 만든다.
    /// </summary>
    public class NestBarrier : MonoBehaviour
    {
        /// <summary>돔은 이음매 없는 한 장이다 (걷힐 때 조각나지 않고 통째로 옅어진다)</summary>
        public const int Wedges = 1;
        const int Rings = 18;
        /// <summary>돔 둘레를 나누는 칸 수</summary>
        const int Columns = 64;
        const int Ribbons = 18;
        /// <summary>걷히는 연출 전체 길이 (s, 실제 시간)</summary>
        public const float UnveilTime = 5.8f;
        /// <summary>바람이 휘감기는 시간과, 그 뒤 풀려 흩어지는 시간 (s)</summary>
        const float SwirlTime = 2f, ScatterTime = 3f;

        /// <summary>돔 반지름: 폭풍 띠를 다 덮고 그 바깥까지 (띠 폭의 40%만큼 더 넓다)</summary>
        public static float Radius(NestSite site) => site.stormInner + site.stormWidth * 1.4f;
        /// <summary>돔 높이: 먼 둥지일수록 높다</summary>
        public static float Height(NestSite site) => 260f + 40f * Mathf.Max(0, site.tier);

        /// <summary>바람 안개 층의 두께: 돔 겉면에서 안쪽으로 이만큼 (m). 폭풍 띠 폭과 비슷하게 두껍다</summary>
        public static float MistThickness(NestSite site) => Mathf.Max(90f, site.stormWidth * 1.25f);
        /// <summary>돔 바깥에서 이 거리부터 뿌예지기 시작한다 (m). 멀리서부터 서서히 흐려져야 돔 면이 벽처럼 보이지 않는다</summary>
        public const float MistLead = 160f;
        /// <summary>안개가 가장 짙을 때 보이는 거리 (m)</summary>
        public const float MistSight = 200f;

        /// <summary>돔 면에서 안쪽으로 들어온 거리 (m, 바깥이면 음수). 돔(납작한 타원체) 겉면까지를 반지름 방향으로 잰다</summary>
        public static float InsideDistance(NestSite site, Vector3 p)
        {
            float r = Radius(site), h = Height(site);
            float dx = p.x - site.areaCenter.x, dz = p.z - site.areaCenter.z, dy = Mathf.Max(0f, p.y);
            // e = 1이 돔 면, 1보다 작으면 안쪽
            float e = Mathf.Sqrt((dx * dx + dz * dz) / (r * r) + dy * dy / (h * h));
            if (e <= 1e-4f) return Mathf.Min(r, h);
            float dist = Mathf.Sqrt(dx * dx + dz * dz + dy * dy);
            return dist * (1f - e) / e;
        }

        /// <summary>
        /// 이 자리의 안개 짙기 0~1. 돔 바깥 MistLead m에서 옅게 시작해 다가갈수록 짙어지고(돔 면에 닿기 한참 전에 다 짙어진다),
        /// 안쪽으로 MistThickness만큼은 짙게 이어지다가 층 끝 30%에서 서서히 걷힌다.
        /// </summary>
        public static float MistAt(NestSite site, Vector3 p)
        {
            float inside = InsideDistance(site, p);
            if (inside < 0f) return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((MistLead + inside) / (MistLead * 0.65f)));
            float thick = MistThickness(site);
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((thick - inside) / (thick * 0.3f)));
        }

        /// <summary>
        /// 이 자리에서 안개 너머로 보이는 거리 (m). far = 평소 보이는 거리.
        /// 짙기에 반비례해 줄어들되 MistSight 아래로는 내려가지 않는다 (들어설 때도 앞이 보인다).
        /// </summary>
        public static float SightAt(NestSite site, Vector3 p, float far)
        {
            float k = MistAt(site, p);
            if (k <= 0.0001f) return far;
            return Mathf.Clamp(MistSight / k, MistSight, far);
        }

        /// <summary>
        /// 다가오는 드래곤에게 보이는 돔 면의 진하기 0~1. mist = 그 자리의 안개 짙기, wallDist = 돔 면까지의 거리 (m, 안쪽이면 음수).
        /// 돔 면은 안개가 거의 다 짙어진 뒤에야 옅어진다 (1 - mist⁶). 둥근 안개 막(진하기 = mist)과 겹쳐 보면
        /// 다가오는 내내 둘 중 하나가 안쪽을 가리고 있어서, 돔이 옅어지는 사이로 안이 비치지 않는다 (가장 많이 비칠 때도 6% 미만).
        /// 안쪽에서는 보이지 않는다.
        /// </summary>
        public static float DomeAlphaFor(float mist, float wallDist)
        {
            if (wallDist <= 0f) return 0f;
            float m = Mathf.Clamp01(mist);
            return 1f - m * m * m * m * m * m;
        }

        /// <summary>
        /// 둥근 안개 막의 진하기. 바깥에서 다가갈 때는 mist 그대로(돔이 옅어지는 만큼 막이 안쪽을 가린다),
        /// 안으로 들어오면 40 m에 걸쳐 inside(다 짙을 때의 진하기)까지 옅어져 앞쪽이 어렴풋이 비친다.
        /// </summary>
        public static float VeilAlphaFor(float mist, float wallDist, float inside)
        {
            float m = Mathf.Clamp01(mist);
            if (wallDist > 0f) return m;
            return m * m * Mathf.Lerp(1f, inside, Mathf.Clamp01(-wallDist / 40f));
        }

        /// <summary>안개 색: 돔과 같은 색이라 돔 면이 안개에 녹아든다. 먼 둥지일수록 어두운 폭풍 빛</summary>
        public static Color MistColor(NestSite site)
        {
            float dark = Mathf.Lerp(0.86f, 0.5f, Mathf.Clamp01((site.tier - 1) / 3f));
            return new Color(dark * 0.92f, dark * 0.97f, dark * 1.05f);
        }

        /// <summary>돔 겉면의 점 (방위각 a, 올려본각 e — 라디안)</summary>
        public static Vector3 Point(float radius, float height, float a, float e)
            => new Vector3(Mathf.Cos(e) * Mathf.Cos(a) * radius, Mathf.Sin(e) * height, Mathf.Cos(e) * Mathf.Sin(a) * radius);

        public NestSite Site { get; private set; }
        /// <summary>걷히는 연출이 시작됐다 (끝나면 스스로 없어진다)</summary>
        public bool Unveiling { get; private set; }
        /// <summary>지금 어떤 보호막이든 걷히는 연출 중인지</summary>
        public static bool AnyUnveiling { get; private set; }

        float _radius, _height;
        readonly List<Transform> _wedges = new List<Transform>();
        readonly List<Vector3> _wedgeHome = new List<Vector3>();
        readonly List<Renderer> _shellRenderers = new List<Renderer>();
        readonly List<Transform> _shells = new List<Transform>();
        readonly List<float> _shellSpin = new List<float>();
        Material _solid, _streak, _veil;
        Mesh _wedgeMesh, _ribbonMesh, _gustMesh;
        readonly List<Renderer> _wedgeRenderers = new List<Renderer>();
        MaterialPropertyBlock _veilBlock;
        Color _domeColor;
        MaterialPropertyBlock _block;
        float _spinScale = 1f;
        float _windSpeed;
        readonly List<float> _shellBase = new List<float>();
        /// <summary>걷힐 때 바람 띠 겹마다 흘러가는 쪽 (서로 다른 방향)</summary>
        static readonly Vector3[] ShellDrift =
        {
            new Vector3(1f, 0.25f, 0.2f), new Vector3(-0.6f, 0.4f, 0.8f), new Vector3(0.2f, 0.55f, -1f),
            new Vector3(-1f, 0.2f, -0.3f), new Vector3(0.5f, 0.65f, 0.9f)
        };

        // 연출 중 바꿔 둔 것 (끝나거나 중간에 꺼지면 되돌린다)
        Camera _cineCam, _mainCam;
        GameObject _bars;
        readonly List<Canvas> _hidden = new List<Canvas>();
        bool _fogWas, _restoring;

        static readonly int ColorId = Shader.PropertyToID("_Color");

        public static NestBarrier Build(NestSite site, Transform parent, Material baseMat)
        {
            var go = new GameObject("NestBarrier_" + site.id);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(site.areaCenter.x, 0f, site.areaCenter.z);
            var b = go.AddComponent<NestBarrier>();
            b.Setup(site, baseMat);
            return b;
        }

        void Setup(NestSite site, Material baseMat)
        {
            Site = site;
            _radius = Radius(site);
            _height = Height(site);

            // 먼 둥지일수록 어두운 폭풍 색
            _domeColor = MistColor(site);
            _solid = new Material(baseMat) { color = _domeColor, name = "NestBarrier_" + site.id };
            _wedgeMesh = WedgeMesh(_radius, _height, out var pivot);
            float span = 360f / Wedges;
            for (int i = 0; i < Wedges; i++)
            {
                var w = new GameObject("BarrierWedge", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                w.SetParent(transform, false);
                var rot = Quaternion.Euler(0f, -span * i, 0f); // 방위각이 커지는 쪽 (x→z)이 y축 음의 회전
                w.localRotation = rot;
                w.localPosition = rot * pivot;
                w.GetComponent<MeshFilter>().sharedMesh = _wedgeMesh;
                var r = w.GetComponent<MeshRenderer>();
                r.sharedMaterial = _solid;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                _wedgeRenderers.Add(r);
                _wedges.Add(w);
                _wedgeHome.Add(w.localPosition);
            }

            var shader = Shader.Find("Sprites/Default");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader)
            {
                _streak = new Material(shader) { name = "NestBarrierStreak", hideFlags = HideFlags.HideAndDontSave };
                _veil = new Material(shader) { name = "NestBarrierVeil", hideFlags = HideFlags.HideAndDontSave };
                // 옅어지는 돔 위에 바람 줄기가 늘 보이게: 바람을 나중에 그린다
                _veil.renderQueue = 3000;
                _streak.renderQueue = 3100;
                // 돔은 늘 이 반투명 재질로 그린다: 드래곤이 다가오면 서서히 옅어져야 하기 때문 (불투명 재질은 옅어질 수 없다)
                _veilBlock = new MaterialPropertyBlock();
                foreach (var wr in _wedgeRenderers)
                    if (wr) wr.sharedMaterial = _veil;
                SetDomeAlpha(1f);
                _ribbonMesh = RibbonMesh(_radius, _height, (site.id + "_ribbon").GetHashCode() & 0x7fffffff, Ribbons, 0.5f, 1.3f, 0.012f, 0.035f);
                // 걷힐 때 쓰는 굵고 긴 바람 줄기
                _gustMesh = RibbonMesh(_radius, _height, (site.id + "_gust").GetHashCode() & 0x7fffffff, 14, 1.3f, 2.8f, 0.03f, 0.085f);
                // 두 겹: 서로 반대쪽으로 돈다. 바람이 셀수록 빨리 돈다
                float speed = 2.5f + site.stormWind * 0.09f;
                _windSpeed = speed;
                Shell(1.006f, speed, 0f);
                Shell(1.02f, -speed * 0.7f, 67f);
            }
            _block = new MaterialPropertyBlock();
            SetStreakAlpha(1f);
        }

        void Shell(float scale, float spin, float yaw, Mesh mesh = null)
        {
            var s = new GameObject("BarrierWind", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            s.SetParent(transform, false);
            s.localScale = Vector3.one * scale;
            s.localRotation = Quaternion.Euler(0f, yaw, 0f);
            s.GetComponent<MeshFilter>().sharedMesh = mesh ? mesh : _ribbonMesh;
            var r = s.GetComponent<MeshRenderer>();
            r.sharedMaterial = _streak;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _shells.Add(s);
            _shellBase.Add(scale);
            _shellSpin.Add(spin);
            _shellRenderers.Add(r);
        }

        void SetDomeAlpha(float a)
        {
            if (_veilBlock == null) return;
            _veilBlock.SetColor(ColorId, new Color(_domeColor.r, _domeColor.g, _domeColor.b, Mathf.Clamp01(a)));
            foreach (var r in _wedgeRenderers)
                if (r) r.SetPropertyBlock(_veilBlock);
        }

        /// <summary>
        /// 드래곤이 다가와 안개가 짙어지는 만큼(mist 0~1) 돔 겉의 바람 띠를 옅게 한다.
        /// 띠는 장면 안개를 타지 않아서, 그대로 두면 뿌연 화면에 흰 줄만 또렷이 떠 있게 된다.
        /// </summary>
        public void SetApproach(float mist, float wallDist)
        {
            if (Unveiling) return;
            float a = DomeAlphaFor(mist, wallDist);
            // 돔 면과 겉의 바람 띠가 함께 옅어진다
            SetDomeAlpha(a);
            SetStreakAlpha(a);
            ShowDome(a > 0.01f);
        }

        void ShowDome(bool on)
        {
            foreach (var r in _wedgeRenderers)
                if (r && r.enabled != on) r.enabled = on;
        }

        void SetStreakAlpha(float a)
        {
            if (_block == null) return;
            _block.SetColor(ColorId, new Color(1f, 1f, 1f, Mathf.Clamp01(a * 0.7f)));
            foreach (var r in _shellRenderers)
                if (r) r.SetPropertyBlock(_block);
        }

        void Update()
        {
            // 걷히는 중에는 게임이 멈춰 있으므로 실제 시간으로 돌린다
            float dt = Unveiling ? Mathf.Min(Time.unscaledDeltaTime, 0.05f) : Time.deltaTime;
            for (int i = 0; i < _shells.Count; i++)
                if (_shells[i]) _shells[i].Rotate(0f, _shellSpin[i] * _spinScale * dt, 0f, Space.Self);
        }

        // ───────── 메시 ─────────

        /// <summary>
        /// 돔 한 장: 방위각 한 바퀴, 바닥에서 꼭대기까지. 겹치는 이음매가 없어서 반투명해져도 격자 줄이 비치지 않는다.
        /// 법선은 바깥쪽이라 (불투명할 때는) 밖에서만 보인다.
        /// </summary>
        public static Mesh WedgeMesh(float radius, float height, out Vector3 pivot)
        {
            const int cols = Columns;
            float span = Mathf.PI * 2f;
            pivot = Vector3.zero;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= Rings; i++)
            {
                float e = (float)i / Rings * Mathf.PI * 0.5f;
                // 걷힐 때는 조명 없는 반투명 재질로 그린다: 아래는 어둡고 위는 밝게 미리 칠해 둔다
                float shade = Mathf.Lerp(0.74f, 1.04f, Mathf.Sin(e));
                for (int j = 0; j <= cols; j++)
                {
                    float a = span * j / cols;
                    var p = Point(radius, height, a, e);
                    verts.Add(p - pivot);
                    normals.Add(new Vector3(p.x / (radius * radius), p.y / (height * height), p.z / (radius * radius)).normalized);
                    colors.Add(new Color(shade, shade, shade, 1f));
                }
            }
            for (int i = 0; i < Rings; i++)
            for (int j = 0; j < cols; j++)
            {
                int a = i * (cols + 1) + j, b = a + 1, c = a + cols + 1, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
            var mesh = new Mesh { name = "NestBarrierWedge", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>돔 겉을 비스듬히 감아 오르는 바람 띠들. 띠 양 끝과 가장자리는 투명해진다 (꼭짓점 알파)</summary>
        static Mesh RibbonMesh(float radius, float height, int seed, int count, float arcMin, float arcMax, float halfMin, float halfMax)
        {
            const int steps = 18;
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int k = 0; k < count; k++)
            {
                float a0 = R(0f, Mathf.PI * 2f), arc = R(arcMin, arcMax);
                float e0 = R(0.03f, 0.95f), rise = R(0.05f, 0.25f), half = R(halfMin, halfMax);
                float bright = R(0.6f, 1f);
                int start = verts.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float u = (float)i / steps;
                    float a = a0 + arc * u, e = Mathf.Clamp(e0 + rise * u, 0.01f, 1.45f);
                    float alpha = Mathf.Sin(u * Mathf.PI) * bright;
                    float w = half * Mathf.Sin(u * Mathf.PI);
                    verts.Add(Point(radius, height, a, Mathf.Max(0f, e - w)));
                    verts.Add(Point(radius, height, a, e));
                    verts.Add(Point(radius, height, a, Mathf.Min(1.5f, e + w)));
                    colors.Add(new Color(1f, 1f, 1f, 0f));
                    colors.Add(new Color(1f, 1f, 1f, alpha));
                    colors.Add(new Color(1f, 1f, 1f, 0f));
                }
                for (int i = 0; i < steps; i++)
                for (int j = 0; j < 2; j++)
                {
                    int a = start + i * 3 + j, b = a + 1, c = a + 3, d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }
            var mesh = new Mesh { name = "NestBarrierRibbons", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ───────── 걷히는 연출 ─────────

        /// <summary>연출 시간 t(초)에서 돔의 진하기 1~0: 휘감기는 동안은 그대로, 흩어지기 앞 절반에 통째로 옅어져 사라진다 (조각나지 않는다)</summary>
        public static float DomeAlphaAt(float t)
            => 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - SwirlTime) / (ScatterTime * 0.55f)));

        /// <summary>연출 시간 t(초)에서 바람 줄기의 진하기: 휘감기며 짙어졌다가(최대 1.5), 흩어지며 0으로</summary>
        public static float WindAlphaAt(float t)
        {
            float swirl = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / SwirlTime));
            float loose = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - SwirlTime - ScatterTime * 0.15f) / (ScatterTime * 0.85f)));
            return (1f + 0.5f * swirl) * (1f - loose);
        }

        /// <summary>둥지를 찾았다: 보호막이 흩어지는 연출을 틀고 끝나면 없어진다. from = 드래곤 자리 (카메라가 그 쪽에서 비춘다)</summary>
        public void Unveil(Vector3 from)
        {
            if (Unveiling) return;
            Unveiling = true;
            if (!isActiveAndEnabled)
            {
                Destroy(gameObject);
                return;
            }
            StartCoroutine(UnveilRoutine(from));
        }

        IEnumerator UnveilRoutine(Vector3 from)
        {
            AnyUnveiling = true;
            Time.timeScale = 0f;
            BeginShot(from, out var camStart, out var camEnd, out var lookAt);
            // 휘감는 바람: 같은 방향으로 도는 띠를 더 두른다 (가는 띠 세 겹 + 굵고 긴 줄기 네 겹)
            if (_ribbonMesh)
            {
                Shell(1.035f, _windSpeed * 1.4f, 140f);
                Shell(1.05f, _windSpeed * 1.15f, 215f);
                Shell(1.012f, _windSpeed * 0.9f, 290f);
                Shell(1.02f, _windSpeed * 1.25f, 20f, _gustMesh);
                Shell(1.045f, _windSpeed * 1.05f, 110f, _gustMesh);
                Shell(1.07f, _windSpeed * 1.5f, 200f, _gustMesh);
                Shell(1.03f, _windSpeed * 0.85f, 300f, _gustMesh);
                _shellSpin[1] = Mathf.Abs(_shellSpin[1]); // 반대로 돌던 겹도 같은 쪽으로 휘감는다
            }
            // 돔은 조각내지 않고 통째로 옅어진다 (다가오며 옅어져 있었더라도 연출은 다시 또렷한 돔에서 시작한다)
            ShowDome(true);
            SetDomeAlpha(1f);

            float t = 0f;
            while (t < UnveilTime)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f); // 끊긴 프레임이 연출을 건너뛰지 않게
                // 연출 도중 무슨 일이 생겨도 게임이 멈춘 채 남지 않게 한다
                try { Animate(t, camStart, camEnd, lookAt); }
                catch (System.Exception e)
                {
                    Debug.LogException(e);
                    break;
                }
                yield return null;
            }
            EndShot();
            Destroy(gameObject);
        }

        /// <summary>연출 시간 t(초)의 모습: 바람 띠가 빨라지다 풀리고, 조각이 차례로 날아가고, 카메라가 다가간다</summary>
        void Animate(float t, Vector3 camStart, Vector3 camEnd, Vector3 lookAt)
        {
            {
                // 1) 휘감기: 바람 띠가 점점 빨리, 짙게 돌며 돔을 조인다
                float swirl = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / SwirlTime));
                // 2) 흩어지기: 스르륵 풀리며 가닥마다 다른 쪽으로 흘러가 사라진다
                float all = Mathf.Clamp01((t - SwirlTime) / ScatterTime);
                float loose = Mathf.SmoothStep(0f, 1f, all);
                _spinScale = Mathf.Lerp(1f + 15f * swirl, 3f, loose);
                float squeeze = 1f - 0.07f * swirl * (1f - loose);
                float tremble = 1f + Mathf.Sin(t * 34f) * 0.005f * swirl * (1f - Mathf.Clamp01(all * 4f));

                // 돔: 조각나지 않는다. 휘감길 때 살짝 조였다가, 풀리면서 조금 부풀며 통째로 옅어져 사라진다
                float span = 360f / Wedges;
                float domeAlpha = DomeAlphaAt(t);
                float puff = squeeze * (1f + 0.06f * loose);
                for (int i = 0; i < _wedges.Count; i++)
                {
                    var w = _wedges[i];
                    if (!w) continue;
                    var home = _wedgeHome[i];
                    w.localPosition = new Vector3(home.x * puff, home.y, home.z * puff) * tremble;
                    w.localRotation = Quaternion.Euler(0f, -span * i, 0f);
                    w.localScale = new Vector3(puff, 1f + 0.05f * swirl, puff);
                    if (domeAlpha <= 0.001f && w.gameObject.activeSelf) w.gameObject.SetActive(false);
                }
                SetDomeAlpha(domeAlpha);
                for (int i = 0; i < _shells.Count; i++)
                {
                    var sh = _shells[i];
                    if (!sh) continue;
                    // 바람 줄기: 겹마다 다른 쪽으로 풀려 날아간다. 날아가는 쪽으로 길게 늘어나며 옅어진다
                    var dir = ShellDrift[i % ShellDrift.Length].normalized;
                    float grow = _shellBase[i] * squeeze * (1f + 0.5f * all * all);
                    var stretch = Vector3.one + new Vector3(Mathf.Abs(dir.x), Mathf.Abs(dir.y) * 0.5f, Mathf.Abs(dir.z)) * (0.7f * loose);
                    sh.localScale = Vector3.Scale(Vector3.one * grow, stretch);
                    sh.localPosition = dir * (_radius * (0.9f + 0.25f * (i % 3)) * loose * all);
                }
                SetStreakAlpha(WindAlphaAt(t));

                if (_cineCam)
                {
                    float c = Mathf.SmoothStep(0f, 1f, t / UnveilTime);
                    _cineCam.transform.position = Vector3.Lerp(camStart, camEnd, c);
                    _cineCam.transform.rotation = Quaternion.LookRotation(lookAt - _cineCam.transform.position, Vector3.up);
                }
                if (_bars) SetBars(Mathf.Min(Mathf.Clamp01(t / 0.5f), Mathf.Clamp01((UnveilTime - t) / 0.5f)));
            }
        }

        /// <summary>에디터에서 연출만 미리 본다 (컴포넌트 메뉴). 둥지 등록 기록은 바꾸지 않는다</summary>
        [ContextMenu("Preview Unveil")]
        void PreviewUnveil()
        {
            var cam = Camera.main;
            Unveil(cam ? cam.transform.position : transform.position - Site.Forward * 100f);
        }

        void BeginShot(Vector3 from, out Vector3 camStart, out Vector3 camEnd, out Vector3 lookAt)
        {
            var center = transform.position;
            var dir = new Vector3(from.x - center.x, 0f, from.z - center.z);
            dir = dir.sqrMagnitude > 1f ? dir.normalized : -Site.Forward;
            camStart = center + Quaternion.Euler(0f, -22f, 0f) * dir * (_radius * 2.05f) + Vector3.up * (_height * 1.35f);
            camEnd = center + Quaternion.Euler(0f, 14f, 0f) * dir * (_radius * 1.6f) + Vector3.up * (_height * 0.95f);
            lookAt = center + Vector3.up * (_height * 0.3f);

            // HUD를 잠깐 끄고 위아래 검은 띠를 친다
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas)
                {
                    c.enabled = false;
                    _hidden.Add(c);
                }
            _bars = MakeBars();

            // 멀리서 구역 전체를 비추므로 안개를 잠깐 걷는다
            _fogWas = RenderSettings.fog;
            RenderSettings.fog = false;

            _mainCam = Camera.main;
            var go = new GameObject("NestUnveilCamera") { tag = "MainCamera" };
            _cineCam = go.AddComponent<Camera>();
            if (_mainCam)
            {
                _cineCam.CopyFrom(_mainCam);
                _cineCam.depth = _mainCam.depth + 10f;
                _mainCam.enabled = false;
            }
            _cineCam.fieldOfView = 52f;
            _cineCam.nearClipPlane = 1f;
            _cineCam.farClipPlane = Mathf.Max(_cineCam.farClipPlane, _radius * 6f);
            _cineCam.transform.position = camStart;
            _cineCam.transform.rotation = Quaternion.LookRotation(lookAt - camStart, Vector3.up);
        }

        void EndShot()
        {
            if (_restoring) return;
            _restoring = true;
            if (_cineCam) Destroy(_cineCam.gameObject);
            if (_mainCam) _mainCam.enabled = true;
            if (_bars) Destroy(_bars);
            foreach (var c in _hidden)
                if (c) c.enabled = true;
            _hidden.Clear();
            if (AnyUnveiling)
            {
                RenderSettings.fog = _fogWas;
                Time.timeScale = GamePause.IsPaused ? 0f : 1f;
            }
            AnyUnveiling = false;
        }

        RectTransform _barTop, _barBottom;

        GameObject MakeBars()
        {
            var go = new GameObject("NestUnveilBars", typeof(Canvas));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            _barTop = Bar(go.transform, true);
            _barBottom = Bar(go.transform, false);
            SetBars(0f);
            return go;
        }

        static RectTransform Bar(Transform parent, bool top)
        {
            var go = new GameObject(top ? "Top" : "Bottom", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.anchoredPosition = Vector2.zero;
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            return rt;
        }

        void SetBars(float k)
        {
            float h = Screen.height * 0.11f * Mathf.SmoothStep(0f, 1f, k);
            if (_barTop) _barTop.sizeDelta = new Vector2(0f, h);
            if (_barBottom) _barBottom.sizeDelta = new Vector2(0f, h);
        }

        void OnDisable()
        {
            // 연출 도중에 씬이 바뀌거나 꺼져도 화면·시간을 되돌린다
            if (Unveiling && AnyUnveiling) EndShot();
        }

        void OnDestroy()
        {
            if (_solid) Destroy(_solid);
            if (_veil) Destroy(_veil);
            if (_gustMesh) Destroy(_gustMesh);
            if (_streak) Destroy(_streak);
            if (_wedgeMesh) Destroy(_wedgeMesh);
            if (_ribbonMesh) Destroy(_ribbonMesh);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => AnyUnveiling = false;
    }
}
