using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 돌 고리 길 도전: 길 양 끝 어느 고리든 지나가면 시작되고, 제한 시간 안에 반대쪽 끝까지 고리를 차례로 지나가면 성공.
    /// 제한 시간은 지금 드래곤의 최고 속도로 정해진다 (<see cref="RingTrailRules.TimeLimit"/>, 성장 단계마다 다르다).
    /// 보상(경험치)은 길마다 하루 한 번, 최고 기록은 언제나 남는다.
    /// 화면 문구 없이 빛으로 보여 준다: 도전할 수 있는 길은 양 끝 고리 안쪽 테가 은은하게 빛나고,
    /// 도전 중에는 다음 고리가 밝게 숨 쉬듯 빛나고 지나간 고리는 금빛이 된다. 성공하면 고리가 한꺼번에 금빛으로 번쩍이고,
    /// 시간이 다 되거나 비행이 끝나면 빛이 붉게 잦아들며 꺼진다. 남은 시간과 고리 수는 <see cref="DragonRecipe.UI.RingTrailHUD"/>.
    /// 고리(돌)는 <see cref="NestPeaks"/>가 세운다. 여기서는 그 자리에 빛 테만 겹쳐 둔다. 비행 씬에 스스로 붙는다.
    /// </summary>
    public class RingTrailEvent : MonoBehaviour
    {
        public FlightSession session;

        [Tooltip("빛 테를 켜 두는 거리 (m): 이보다 먼 길은 그리지 않는다")]
        public float showDistance = 1400f;
        [Tooltip("빛 테 굵기 (구멍 반지름에 대한 비율)")]
        public float glowTube = 0.035f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        /// <summary>도전할 수 있는 길의 끝 고리 (은은한 물빛)</summary>
        public static readonly Color Ready = new Color(0.45f, 0.9f, 1f);
        /// <summary>오늘 보상을 받은 길의 끝 고리 (옅은 금빛)</summary>
        public static readonly Color Done = new Color(0.95f, 0.78f, 0.4f);
        /// <summary>다음에 지나갈 고리</summary>
        public static readonly Color NextColor = new Color(0.7f, 1f, 1f);
        /// <summary>지나간 고리</summary>
        public static readonly Color Gold = new Color(1f, 0.82f, 0.3f);
        static readonly Color FailColor = new Color(0.85f, 0.3f, 0.25f);

        public static RingTrailEvent Instance { get; private set; }

        class Ring
        {
            public Vector3 center;
            public Vector3 forward;
            public float hole;
            public Renderer glow;
            public float pulse; // 지나간 순간 1 → 0
        }

        class Trail
        {
            public Peak peak;
            public readonly List<Ring> rings = new List<Ring>();
            public float pathLength;
            public Vector3 middle;
            public float reach;
            public bool visible = true;
            public float flash;      // 성공 1 → 0
            public float failFlash;  // 실패 1 → 0
        }

        readonly List<Trail> _trails = new List<Trail>();
        readonly RingTrailRun _run = new RingTrailRun();
        MaterialPropertyBlock _block;
        Vector3 _prev;
        bool _hasPrev;
        float _cullTimer;
        static Material _mat;
        static Mesh _torus;
        DragonRecipe.CameraRig.SpeedJuice _juice;

        /// <summary>지금 도전 (없으면 Active = false)</summary>
        public RingTrailRun Run => _run;
        /// <summary>끝 고리를 지나 도전이 시작됨</summary>
        public event System.Action Started;
        /// <summary>차례인 고리를 지나감</summary>
        public event System.Action Advanced;
        /// <summary>성공: (걸린 시간, 최고 기록인지, 받은 경험치)</summary>
        public event System.Action<float, bool, float> Completed;
        /// <summary>실패 (시간이 다 됨, 비행이 끝남)</summary>
        public event System.Action Failed;

        /// <summary>길의 고리 수 (도전 중인 길)</summary>
        public int RingCount => _run.Active && _run.Trail < _trails.Count ? _trails[_run.Trail].rings.Count : 0;

        // ───────── 자동 부착 ─────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach();

        static void Attach()
        {
            if (FindAnyObjectByType<RingTrailEvent>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            var go = new GameObject("RingTrailEvent");
            go.AddComponent<RingTrailEvent>().session = session;
            go.AddComponent<DragonRecipe.UI.RingTrailHUD>();
        }

        // ───────── 수명 ─────────

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (session) session.StateChanged -= OnStateChanged;
        }

        void Start()
        {
            if (!session) session = FindAnyObjectByType<FlightSession>();
            if (session) session.StateChanged += OnStateChanged;
            Build();
        }

        void OnStateChanged(FlightSession.State s)
        {
            // 비행이 끝나면(내려앉음·부딪힘) 도전도 끝난다
            if (s != FlightSession.State.Flying && _run.Active) Fail();
            _hasPrev = false;
        }

        void Build()
        {
            foreach (var k in NestPeaks.All)
            {
                if (k.kind != PeakKind.RingTrail) continue;
                var t = new Trail { peak = k };
                var centers = new List<Vector3>();
                foreach (var r in NestPeaks.RingsOf(k))
                {
                    // NestPeaks.BuildTrail과 같은 자리: 고리 가운데는 땅에서 (구멍 반지름 + 띄운 높이)
                    var c = NestPeaks.TrailToWorld(k, r.at) + Vector3.up * (r.hole + NestPeaks.ArchClearance);
                    float a = (k.yaw + r.yaw) * Mathf.Deg2Rad;
                    var ring = new Ring { center = c, forward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), hole = r.hole };
                    ring.glow = MakeGlow(c, Quaternion.Euler(0f, k.yaw + r.yaw, r.roll), r.hole);
                    t.rings.Add(ring);
                    centers.Add(c);
                    t.middle += c;
                }
                if (t.rings.Count < 2) continue;
                t.middle /= t.rings.Count;
                foreach (var c in centers) t.reach = Mathf.Max(t.reach, Vector3.Distance(c, t.middle));
                t.pathLength = RingTrailRules.PathLength(centers);
                _trails.Add(t);
            }
        }

        /// <summary>빛 테 반지름: 돌 고리 안쪽 면(구멍 반지름)보다 조금 안에 둬 돌에 묻히지 않게</summary>
        static float GlowRadius(float hole) => Mathf.Max(1f, hole - 0.25f);

        Renderer MakeGlow(Vector3 at, Quaternion rot, float hole)
        {
            var go = new GameObject("TrailRingGlow", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at, rot); // 돌 고리와 같은 기울기
            go.transform.localScale = Vector3.one * GlowRadius(hole);
            go.GetComponent<MeshFilter>().sharedMesh = Torus(glowTube);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        // ───────── 매 프레임 ─────────

        void Update()
        {
            if (!session || _trails.Count == 0 || GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            var dragon = session.dragon;
            bool flying = session.Current == FlightSession.State.Flying && dragon && dragon.IsFlying;
            Vector3 pos = dragon ? dragon.Model.Position : Vector3.zero;

            if (flying)
            {
                if (_hasPrev) CheckRings(_prev, pos, dragon);
                _prev = pos;
                _hasPrev = true;
                if (_run.Tick(dt)) Fail();
            }
            else _hasPrev = false;

            _cullTimer -= dt;
            if (_cullTimer <= 0f)
            {
                _cullTimer = 0.5f;
                Vector3 eye = Camera.main ? Camera.main.transform.position : pos;
                foreach (var t in _trails)
                {
                    float dx = eye.x - t.middle.x, dz = eye.z - t.middle.z;
                    t.visible = dx * dx + dz * dz < (showDistance + t.reach) * (showDistance + t.reach);
                }
            }
            Paint(dt);
        }

        void CheckRings(Vector3 prev, Vector3 cur, DragonRecipe.Flight.DragonFlightController dragon)
        {
            // 움직인 거리가 너무 크면(순간 이동·부활) 판정하지 않는다
            if ((cur - prev).sqrMagnitude > 60f * 60f) return;
            for (int ti = 0; ti < _trails.Count; ti++)
            {
                var t = _trails[ti];
                float dx = cur.x - t.middle.x, dz = cur.z - t.middle.z;
                float near = t.reach + 40f;
                if (dx * dx + dz * dz > near * near) continue;
                for (int ri = 0; ri < t.rings.Count; ri++)
                {
                    var r = t.rings[ri];
                    if (!RingTrailRules.Crossed(prev, cur, r.center, r.forward, r.hole)) continue;
                    float limit = RingTrailRules.TimeLimit(t.pathLength, dragon.Model.Params.maxSpeed);
                    var result = _run.Pass(ti, ri, t.rings.Count, limit);
                    if (result == RingPass.Ignored) continue;
                    r.pulse = 1f;
                    OnPassed(t, r, result, dragon);
                }
            }
        }

        void OnPassed(Trail t, Ring r, RingPass result, DragonRecipe.Flight.DragonFlightController dragon)
        {
            Vector3 vel = dragon.Model.Velocity;
            Burst(r, vel, result == RingPass.Completed ? Gold : NextColor, result == RingPass.Completed ? 30 : 14);
            switch (result)
            {
                case RingPass.Started:
                    Haptics.Pulse(0.4f);
                    Started?.Invoke();
                    break;
                case RingPass.Next:
                    Haptics.Pulse(0.3f);
                    Advanced?.Invoke();
                    break;
                case RingPass.Completed:
                    Finish(t, dragon);
                    break;
            }
        }

        void Finish(Trail t, DragonRecipe.Flight.DragonFlightController dragon)
        {
            float time = _run.Elapsed;
            float xp = 0f;
            bool best = false;
            if (DragonCare.IsLoaded)
            {
                DragonCare.State.ringTrails ??= new RingTrailState();
                int today = RingTrailRules.Day(DragonCare.Clock().ToLocalTime());
                xp = RingTrailRules.Complete(DragonCare.State.ringTrails, t.peak.seed, today, time, t.rings.Count, out best);
                DragonCare.Save();
            }
            if (xp > 0f) session.AddXp(xp, true);
            // 고리가 한꺼번에 금빛으로 번쩍인다
            t.flash = 1f;
            foreach (var r in t.rings)
            {
                r.pulse = 1f;
                DragonRecipe.Skills.SkillFx.Puff(r.center, Vector3.up * 3f, r.hole * 0.4f, r.hole * 2.2f, 0.5f, Color.Lerp(Gold, Color.white, 0.4f));
            }
            if (!_juice) _juice = FindAnyObjectByType<DragonRecipe.CameraRig.SpeedJuice>();
            if (_juice) _juice.Surge(0.6f, 1.2f);
            Haptics.Pulse(0.8f);
            Completed?.Invoke(time, best, xp);
        }

        void Fail()
        {
            int ti = _run.Trail;
            _run.Cancel();
            if (ti >= 0 && ti < _trails.Count) _trails[ti].failFlash = 1f;
            Failed?.Invoke();
        }

        /// <summary>고리를 지나간 순간: 고리 테에서 빛 조각이 지나간 쪽으로 흩어진다</summary>
        void Burst(Ring r, Vector3 vel, Color color, int count)
        {
            Vector3 dir = vel.sqrMagnitude > 0.01f ? vel.normalized : r.forward;
            var side = Vector3.Cross(Vector3.up, r.forward).normalized;
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                Vector3 rim = (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * r.hole;
                Vector3 v = dir * Random.Range(4f, 10f) + rim.normalized * Random.Range(2f, 6f);
                DragonRecipe.Skills.SkillFx.Puff(r.center + rim, v, Random.Range(0.35f, 0.6f), 0.05f, Random.Range(0.4f, 0.7f),
                    Color.Lerp(color, Color.white, Random.value * 0.5f), PrimitiveType.Cube);
            }
        }

        // ───────── 빛 ─────────

        void Paint(float dt)
        {
            int today = DragonCare.IsLoaded ? RingTrailRules.Day(DragonCare.Clock().ToLocalTime()) : -1;
            var state = DragonCare.IsLoaded ? DragonCare.State.ringTrails : null;
            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
            for (int ti = 0; ti < _trails.Count; ti++)
            {
                var t = _trails[ti];
                t.flash = Mathf.MoveTowards(t.flash, 0f, dt * 0.7f);
                t.failFlash = Mathf.MoveTowards(t.failFlash, 0f, dt * 1.4f);
                bool running = _run.Active && _run.Trail == ti;
                bool rewarded = !RingTrailRules.CanReward(state, t.peak.seed, today);
                for (int ri = 0; ri < t.rings.Count; ri++)
                {
                    var r = t.rings[ri];
                    r.pulse = Mathf.MoveTowards(r.pulse, 0f, dt * 2f);
                    if (!r.glow) continue;
                    bool end = ri == 0 || ri == t.rings.Count - 1;
                    Color c;
                    float strength;
                    if (running)
                    {
                        if (_run.IsPassed(ri)) { c = Gold; strength = 0.85f; }
                        else if (ri == _run.Next) { c = NextColor; strength = 0.75f + 0.25f * breathe; }
                        else { c = Ready; strength = 0.22f; }
                    }
                    else if (t.flash > 0f) { c = Gold; strength = t.flash; }
                    else if (t.failFlash > 0f) { c = FailColor; strength = t.failFlash * 0.8f; }
                    else if (end && !_run.Active) { c = rewarded ? Done : Ready; strength = rewarded ? 0.35f : 0.45f + 0.15f * Mathf.Sin(Time.time * 1.6f); }
                    else { c = Ready; strength = 0f; }
                    strength = Mathf.Max(strength, r.pulse);
                    bool on = t.visible && strength > 0.02f;
                    if (r.glow.enabled != on) r.glow.enabled = on;
                    if (!on) continue;
                    // 지나간 순간 하얗게 번쩍이며 살짝 부푼다
                    var col = Color.Lerp(c * strength, Color.white, r.pulse * 0.6f);
                    col.a = 1f;
                    r.glow.transform.localScale = Vector3.one * GlowRadius(r.hole) * (1f + r.pulse * 0.08f);
                    _block ??= new MaterialPropertyBlock();
                    _block.SetColor(BaseColorId, col);
                    _block.SetColor(ColorId, col);
                    r.glow.SetPropertyBlock(_block);
                }
            }
        }

        static Material Mat
        {
            get
            {
                if (_mat) return _mat;
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) shader = Shader.Find("Unlit/Color");
                if (!shader) shader = Shader.Find("Standard");
                _mat = new Material(shader) { name = "TrailRingGlow" };
                return _mat;
            }
        }

        /// <summary>반지름 1인 매끈한 빛 테 (구멍이 z 방향). tube = 굵기 반지름</summary>
        static Mesh Torus(float tube)
        {
            if (_torus) return _torus;
            const int around = 64, side = 10;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= around; i++)
            {
                float a = i / (float)around * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j <= side; j++)
                {
                    float b = j / (float)side * Mathf.PI * 2f;
                    var n = dir * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    verts.Add(dir + n * tube);
                    normals.Add(n);
                }
            }
            for (int i = 0; i < around; i++)
            for (int j = 0; j < side; j++)
            {
                int a = i * (side + 1) + j, b = a + 1, c = a + side + 1, d = c + 1;
                // 바깥(n 방향)을 보게 감는다
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
            _torus = new Mesh { name = "TrailRingGlow" };
            _torus.SetVertices(verts);
            _torus.SetNormals(normals);
            _torus.SetTriangles(tris, 0);
            _torus.RecalculateBounds();
            return _torus;
        }
    }
}
