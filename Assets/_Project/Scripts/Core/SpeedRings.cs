using System.Collections.Generic;
using DragonRecipe.Care;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Core
{
    /// <summary>
    /// [임시] 바람 고리: "바람 고리" 업그레이드를 배우면 비행 구역의 동·서·남·북과 한가운데에 하나씩 생긴다.
    /// 드래곤이 고리를 지나가면 잠깐 추가 속도가 붙는다 (연속 사냥 가속과 같은 방식, 최고 속도도 그만큼 넘는다).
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
        [Tooltip("가운데 고리의 지면 위 높이 (m)")]
        public float centerHeight = 22f;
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
        bool _built;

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
            if (!Mathf.Approximately(now, _boost) || (now > 0f) != (_rings.Count > 0)) Rebuild();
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
            if (_boost <= 0f || !session) return;

            var area = session.spawner;
            Vector3 c = area ? area.areaCenter : new Vector3(0, 0, 200);
            Vector2 half = (area ? area.areaSize : new Vector2(300, 340)) * 0.5f * spread;
            MakeRing("Center", c, centerHeight);
            MakeRing("East", c + new Vector3(half.x, 0, 0), outerHeight);
            MakeRing("West", c - new Vector3(half.x, 0, 0), outerHeight);
            MakeRing("North", c + new Vector3(0, 0, half.y), outerHeight);
            MakeRing("South", c - new Vector3(0, 0, half.y), outerHeight);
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
                }

                r.pulse = Mathf.MoveTowards(r.pulse, 0f, dt * 2.5f);
                r.root.localScale = Vector3.one * (1f + r.pulse * 0.35f);
                // 지나간 직후 하얗게 번쩍 → 흐림 → 다시 켜지면 밝게 (숨 쉬듯 살짝 밝아졌다 어두워짐)
                Color c = ready ? Color.Lerp(Bright, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.time * 3f)) : Spent;
                Paint(r, Color.Lerp(c, Color.white, r.pulse));
            }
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
