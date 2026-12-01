using System.Collections.Generic;
using DragonRecipe.Care;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Core
{
    /// <summary>
    /// [임시] 바람 고리: 바람 고리 업그레이드를 배울 때마다 비행 구역에 하나씩 생긴다 (북 → 동 → 서 → 남, 많아야 네 개).
    /// 드래곤이 고리를 지나가면 잠깐 추가 속도가 붙는다 (연속 사냥 가속과 같은 방식, 최고 속도도 그만큼 넘는다).
    /// 지나가는 순간: 고리에서 바람이 뒤로 터져 나가고, 시야각이 확 넓어지고, 화면에 바람 줄기가 쏟아지고, 진동이 울린다.
    /// 가속이 붙어 있는 동안에는 몸 옆으로 바람 조각이 계속 흘러 지나간다.
    /// - 고리는 제자리에서 천천히 돌아 어느 쪽에서 와도 지나갈 수 있다. 판정은 고리 가운데의 공 모양.
    /// - 한 번 지나가면 잠깐 흐려졌다가 다시 밝아진다 (그동안은 다시 밀어 주지 않음).
    /// 프리미티브만 쓰고 콜라이더가 없다. 비행 씬에 스스로 붙는다.
    /// </summary>
    public class SpeedRings : MonoBehaviour
    {
        public FlightSession session;
        [Tooltip("고리 반지름 (m). 판정도 이 반경")]
        public float radius = 8f;
        [Tooltip("구역 가운데에서 동서남북 고리까지: 구역 절반 크기의 이 비율")]
        [Range(0.2f, 0.9f)] public float spread = 0.6f;
        [Tooltip("동서남북 고리의 지면 위 높이 (m)")]
        public float outerHeight = 16f;
        [Tooltip("지나가는 순간 연출 세기 (0~1): 시야각·카메라 튐·바람 줄기")]
        [Range(0f, 1f)] public float passSurge = 0.9f;
        [Tooltip("지나가는 순간 고리에서 뒤로 터져 나가는 바람 조각 수")]
        public int passBurst = 26;
        [Tooltip("추가 속도가 붙어 있는 시간 (초)")]
        public float boostTime = 2.5f;
        [Tooltip("지나간 고리가 다시 켜지기까지 (초)")]
        public float cooldown = 4f;
        public float spinSpeed = 35f;
        public int segments = 18;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly Color Bright = new Color(0.55f, 0.95f, 1f);
        static readonly Color Spent = new Color(0.3f, 0.4f, 0.48f);
        static Material _mat;

        class Ring
        {
            public Transform root;
            public readonly List<Renderer> parts = new List<Renderer>();
            public float readyAt;
            public float pulse; // 지나간 순간 1 → 0
        }

        readonly List<Ring> _rings = new List<Ring>();
        MaterialPropertyBlock _block;
        float _boost;
        int _count;
        bool _built;
        float _windUntil;
        float _windTimer;
        DragonRecipe.CameraRig.SpeedJuice _juice;

        /// <summary>고리가 서는 차례: 배운 횟수만큼 앞에서부터 (북 = 둥지에서 날아가는 쪽)</summary>
        public static readonly string[] Order = { "North", "East", "West", "South" };
        public const int MaxRings = 4;

        /// <summary>고리를 지나간 횟수 (이번 씬)</summary>
        public int Passes { get; private set; }
        /// <summary>고리를 지나감</summary>
        public event System.Action Passed;

        /// <summary>
        /// 배운 횟수(count)만큼의 고리 자리 (구역 가운데 기준, x = 동서, z = 남북). half = 가운데에서 고리까지의 거리
        /// </summary>
        public static List<Vector3> Offsets(int count, Vector2 half)
        {
            var list = new List<Vector3>();
            count = Mathf.Clamp(count, 0, MaxRings);
            for (int i = 0; i < count; i++)
                list.Add(Order[i] switch
                {
                    "North" => new Vector3(0f, 0f, half.y),
                    "East" => new Vector3(half.x, 0f, 0f),
                    "West" => new Vector3(-half.x, 0f, 0f),
                    _ => new Vector3(0f, 0f, -half.y)
                });
            return list;
        }

        /// <summary>지금 세워진 고리 수 (업그레이드가 없으면 0)</summary>
        public int Count => _rings.Count;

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
            if (FindAnyObjectByType<SpeedRings>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (session) new GameObject("SpeedRings").AddComponent<SpeedRings>().session = session;
        }

        // ───────── 수명 ─────────

        void Start()
        {
            if (!session) session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            session.StateChanged += OnStateChanged;
        }

        void OnDestroy()
        {
            if (session) session.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(FlightSession.State s)
        {
            if (s != FlightSession.State.Ready) return;
            // 다시 날기: 고리를 모두 다시 켠다 (디버그로 업그레이드가 바뀌었으면 새로 세움)
            float now = DragonCare.IsLoaded ? DragonCare.Upgrades.ringBoost : 0f;
            int count = DragonCare.IsLoaded ? Mathf.Min(MaxRings, DragonCare.Upgrades.ringCount) : 0;
            if (!Mathf.Approximately(now, _boost) || count != _count || count != _rings.Count) Rebuild();
            _windUntil = 0f;
            foreach (var r in _rings) r.readyAt = 0f;
        }

        /// <summary>업그레이드에 맞춰 고리를 새로 세운다 (없으면 모두 치움)</summary>
        public void Rebuild()
        {
            foreach (var r in _rings)
                if (r.root) Destroy(r.root.gameObject);
            _rings.Clear();
            _built = true;
            _boost = DragonCare.IsLoaded ? DragonCare.Upgrades.ringBoost : 0f;
            _count = DragonCare.IsLoaded ? Mathf.Min(MaxRings, DragonCare.Upgrades.ringCount) : 0;
            if (_boost <= 0f || _count <= 0 || !session) return;

            // 배운 횟수만큼만 세운다: 한 번 배우면 하나, 다 배우면 동서남북 네 개
            var area = session.spawner;
            Vector3 c = area ? area.areaCenter : new Vector3(0, 0, 200);
            Vector2 half = (area ? area.areaSize : new Vector2(300, 340)) * 0.5f * spread;
            var offsets = Offsets(_count, half);
            for (int i = 0; i < offsets.Count; i++) MakeRing(Order[i], c + offsets[i], outerHeight);
        }

        /// <summary>
        /// 고리를 지나가는 순간의 연출: 고리 둘레에서 바람 조각이 뒤로 터져 나가고, 카메라가 확 넓어지며 바람 줄기가 쏟아지고, 진동.
        /// </summary>
        void PassFx(Ring ring, DragonRecipe.Flight.DragonFlightController dragon)
        {
            Passes++;
            Vector3 vel = dragon.Model.Velocity;
            float speed = Mathf.Max(10f, vel.magnitude);
            Vector3 dir = vel.sqrMagnitude > 0.01f ? vel.normalized : dragon.transform.forward;
            Vector3 at = ring.root.position;

            // 고리 둘레에서 뒤로 쏟아지는 바람 (드래곤이 뚫고 나간 자리)
            var side = Vector3.Cross(Vector3.up, dir);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            var up = Vector3.Cross(dir, side);
            int n = Mathf.Max(8, passBurst);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                Vector3 rim = (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius;
                Vector3 v = -dir * speed * Random.Range(0.5f, 0.9f) + rim.normalized * Random.Range(3f, 9f);
                DragonRecipe.Skills.SkillFx.Puff(at + rim * Random.Range(0.6f, 1f), v, Random.Range(0.5f, 0.9f), 0.05f,
                    Random.Range(0.35f, 0.6f), Color.Lerp(Bright, Color.white, Random.value), PrimitiveType.Cube);
            }
            // 가운데에서 터지는 흰 섬광
            DragonRecipe.Skills.SkillFx.Puff(at, dir * speed * 0.3f, radius * 0.5f, radius * 1.8f, 0.25f, new Color(1f, 1f, 1f));

            if (!_juice) _juice = FindAnyObjectByType<DragonRecipe.CameraRig.SpeedJuice>();
            if (_juice) _juice.Surge(passSurge, boostTime);
            Haptics.Pulse(0.65f);
            _windUntil = Time.time + boostTime;
            Passed?.Invoke();
        }

        /// <summary>가속이 붙어 있는 동안: 몸 양옆으로 바람 조각이 뒤로 흘러 지나간다</summary>
        void BoostWind(DragonRecipe.Flight.DragonFlightController dragon, float dt)
        {
            if (Time.time >= _windUntil) return;
            _windTimer -= dt;
            if (_windTimer > 0f) return;
            _windTimer = 0.04f;
            var t = dragon.transform;
            float s = Mathf.Max(1f, t.localScale.x);
            Vector3 vel = dragon.Model.Velocity;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 at = t.position + t.right * (side * Random.Range(1.2f, 2.6f) * s) + t.up * Random.Range(-0.6f, 0.9f) * s + t.forward * (1.5f * s);
                DragonRecipe.Skills.SkillFx.Puff(at, -vel * 0.7f, 0.28f, 0.04f, 0.3f, Color.Lerp(Bright, Color.white, 0.5f), PrimitiveType.Cube);
            }
        }

        void MakeRing(string name, Vector3 flat, float height)
        {
            // 그 자리의 땅(바위·나무 꼭대기 포함) 위로 띄운다
            float ground = 0f;
            if (Physics.Raycast(new Vector3(flat.x, 300f, flat.z), Vector3.down, out var hit, 600f, ~0, QueryTriggerInteraction.Ignore))
                ground = hit.point.y;

            var ring = new Ring { root = new GameObject("SpeedRing_" + name).transform };
            ring.root.SetParent(transform, false);
            ring.root.position = new Vector3(flat.x, ground + height, flat.z);
            ring.root.rotation = Quaternion.Euler(0f, Random.Range(0f, 180f), 0f);

            int n = Mathf.Max(8, segments);
            float arc = 2f * Mathf.PI * radius / n;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Segment";
                DestroyImmediate(go.GetComponent<Collider>()); // 드래곤 충돌·배치 Raycast에 걸리지 않게
                go.transform.SetParent(ring.root, false);
                go.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                go.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + 90f);
                go.transform.localScale = new Vector3(arc * 0.8f, 0.55f, 0.55f);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = Mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ring.parts.Add(r);
            }
            Paint(ring, Bright);
            _rings.Add(ring);
        }

        void Update()
        {
            // 드래곤 상태가 불러와진 뒤에 처음 한 번 세운다
            if (!_built && session && DragonCare.IsLoaded) Rebuild();
            if (_rings.Count == 0 || !session || GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            var dragon = session.dragon;
            bool flying = session.Current == FlightSession.State.Flying && dragon && dragon.IsFlying;
            Vector3 pos = dragon ? dragon.Model.Position : Vector3.zero;

            foreach (var r in _rings)
            {
                if (!r.root) continue;
                bool ready = Time.time >= r.readyAt;
                r.root.Rotate(0f, spinSpeed * (ready ? 1f : 0.3f) * dt, 0f, Space.World);

                if (flying && ready && (pos - r.root.position).sqrMagnitude <= radius * radius)
                {
                    dragon.Model.Boost(_boost, boostTime);
                    r.readyAt = Time.time + cooldown;
                    r.pulse = 1f;
                    ready = false;
                    PassFx(r, dragon);
                }

                r.pulse = Mathf.MoveTowards(r.pulse, 0f, dt * 2.5f);
                r.root.localScale = Vector3.one * (1f + r.pulse * 0.6f);
                // 지나간 직후 하얗게 번쩍 → 흐림 → 다시 켜지면 밝게 (숨 쉬듯 살짝 밝아졌다 어두워짐)
                Color c = ready ? Color.Lerp(Bright, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.time * 3f)) : Spent;
                Paint(r, Color.Lerp(c, Color.white, r.pulse));
            }
            if (flying) BoostWind(dragon, dt);
        }

        void Paint(Ring ring, Color c)
        {
            _block ??= new MaterialPropertyBlock();
            _block.SetColor(BaseColorId, c);
            _block.SetColor(ColorId, c);
            foreach (var p in ring.parts)
                if (p) p.SetPropertyBlock(_block);
        }

        static Material Mat
        {
            get
            {
                if (_mat) return _mat;
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) shader = Shader.Find("Standard");
                _mat = new Material(shader) { name = "SpeedRingTemp" };
                return _mat;
            }
        }
    }
}
