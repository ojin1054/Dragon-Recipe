using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 지면이 얼마나 가까운지 보여 주는 연출 (R-426). 글자는 없다.
    /// ① 접지 그림자: 해 방향과 상관없이 드래곤 바로 아래에 깔리는 둥근 그림자. 높으면 크고 흐리고 퍼지고,
    ///    가까울수록 작고 진하고 또렷하다. 지형을 따라 휘어 비탈·바위 위에도 붙는다.
    /// ② 날개 바람: 땅 가까이 날면 몸 아래에서 흙먼지가 바깥으로 흩날린다. 낮고 빠를수록(정지 비행이면 빠르기와 상관없이) 세고,
    ///    낮게 날갯짓하면 땅에 먼지 고리가 퍼진다. 물·용암 위는 물 가르기(<see cref="WaterWakeFx"/>)가 맡는다.
    /// 씬에 없으면 비행 씬이 열릴 때 스스로 생긴다.
    /// </summary>
    public class GroundProximityFx : MonoBehaviour
    {
        [Header("① 접지 그림자")]
        [Tooltip("몸 아래에서 지면까지 이 높이를 넘으면 그림자가 사라진다 (m, 몸 크기만큼 더해진다)")]
        public float shadowMaxHeight = 60f;
        [Tooltip("땅에 닿을 듯할 때 그림자 진하기 (0~1)")]
        public float shadowMaxAlpha = 0.5f;
        [Tooltip("가장 높을 때 진하기 (사라지기 직전)")]
        public float shadowMinAlpha = 0.14f;
        [Tooltip("가장 높을 때 그림자가 퍼지는 배율")]
        public float shadowSpread = 1.8f;
        [Tooltip("그림자 앞뒤 반지름 = 몸 크기 × 이 값")]
        public float shadowLength = 2.2f;
        [Tooltip("날 때 그림자 좌우 반지름 = 몸 크기 × 이 값 (날개를 편 폭)")]
        public float shadowWingWidth = 2.8f;
        [Tooltip("땅에 있을 때 그림자 좌우 반지름 = 몸 크기 × 이 값 (날개를 접은 폭)")]
        public float shadowFoldedWidth = 1.4f;
        public Color shadowColor = new Color(0.05f, 0.06f, 0.1f);

        [Header("② 날개 바람 (흙먼지)")]
        [Tooltip("몸 아래에서 지면까지 이 높이 안이어야 먼지가 인다 (m, 몸 크기만큼 더해진다)")]
        public float dustMaxHeight = 7f;
        [Tooltip("이 속도 이상이어야 한다 (m/s). 정지 비행이면 상관없다")]
        public float dustMinSpeed = 6f;
        [Tooltip("가장 셀 때 먼지 입자를 만드는 간격 (초)")]
        public float dustInterval = 0.04f;
        public Color dustColor = new Color(0.62f, 0.52f, 0.4f);

        FlightSession _session;
        Transform _shadowRoot;
        Mesh _mesh;
        Material _mat;
        Vector3[] _verts;
        Color[] _colors;
        int _grid;
        float _width = -1f;
        float _dustTimer;
        DragonFlightController _hooked;
        readonly RaycastHit[] _hits = new RaycastHit[8];
        readonly Dictionary<int, Color> _groundTint = new Dictionary<int, Color>();

        /// <summary>지금 몸 아래에서 지면까지 높이 (m, 지면을 못 찾으면 양의 무한대)</summary>
        public float GroundHeight { get; private set; } = float.PositiveInfinity;
        /// <summary>지금 흙먼지 세기 0~1</summary>
        public float DustStrengthNow { get; private set; }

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
            if (FindAnyObjectByType<GroundProximityFx>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            new GameObject("GroundProximityFx").AddComponent<GroundProximityFx>()._session = session;
        }

        // ── 순수 계산 (테스트용) ──

        /// <summary>그림자 모습: 크기 배율, 진하기, 또렷한 안쪽 반지름(0~1)</summary>
        public struct ShadowLook
        {
            public float scale;
            public float alpha;
            public float inner;
        }

        /// <summary>
        /// 높이에 따른 그림자 모습. height = 몸 아래에서 지면까지 (m).
        /// 낮을수록 작고 진하고 가장자리가 또렷하다. maxHeight에 가까워지면 옅어져 사라진다.
        /// </summary>
        public static ShadowLook Look(float height, float maxHeight, float maxAlpha, float minAlpha, float spread)
        {
            float t = Mathf.Clamp01(Mathf.Max(0f, height) / Mathf.Max(0.01f, maxHeight));
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, t));
            return new ShadowLook
            {
                scale = Mathf.Lerp(1f, Mathf.Max(1f, spread), Mathf.Sqrt(t)),
                alpha = Mathf.Lerp(maxAlpha, minAlpha, Mathf.Sqrt(t)) * fadeOut,
                inner = Mathf.Lerp(0.55f, 0f, Mathf.Sqrt(t)),
            };
        }

        /// <summary>
        /// 날개 바람으로 흙먼지가 이는 세기 (0 = 안 임): 낮을수록, 빠를수록 세다. 정지 비행이면 빠르기와 상관없이 날갯짓 바람이 세다.
        /// height = 몸 아래에서 지면까지 (m)
        /// </summary>
        public static float DustStrength(float height, float speed, float maxHeight, float minSpeed, bool hovering)
        {
            if (height < -0.5f || height > maxHeight) return 0f;
            if (!hovering && speed < minSpeed) return 0f;
            float low = 1f - Mathf.Clamp01(Mathf.Max(0f, height) / Mathf.Max(0.01f, maxHeight));
            float fast = hovering ? 1f : Mathf.InverseLerp(minSpeed, minSpeed + 30f, speed);
            return Mathf.Clamp01(low * low * Mathf.Lerp(0.4f, 1f, fast));
        }

        // ── 실행 ──

        void OnDestroy()
        {
            Hook(null);
            if (_shadowRoot) Destroy(_shadowRoot.gameObject);
            if (_mesh) Destroy(_mesh);
            if (_mat) Destroy(_mat);
        }

        void Hook(DragonFlightController dragon)
        {
            if (_hooked == dragon) return;
            if (_hooked)
            {
                _hooked.Flapped -= OnFlapped;
                _hooked.HoverBeat -= OnHoverBeat;
            }
            _hooked = dragon;
            if (_hooked)
            {
                _hooked.Flapped += OnFlapped;
                _hooked.HoverBeat += OnHoverBeat;
            }
        }

        void LateUpdate()
        {
            DustStrengthNow = 0f;
            var dragon = _session ? _session.dragon : null;
            Hook(dragon);
            if (!dragon || !dragon.isActiveAndEnabled || dragon.Model == null || dragon.IsUnderwater || dragon.IsInLava)
            {
                GroundHeight = float.PositiveInfinity;
                ShowShadow(false);
                return;
            }

            var m = dragon.Model;
            Vector3 pos = m.Position;
            float body = Body(dragon);
            float reach = shadowMaxHeight + body * 4f;

            if (!Probe(dragon, pos + Vector3.up * body, reach + body, out var ground, out var collider, out bool wet))
            {
                GroundHeight = float.PositiveInfinity;
                ShowShadow(false);
                return;
            }
            GroundHeight = pos.y - body - ground.y;

            UpdateShadow(dragon, pos, body);
            if (!GamePause.IsPaused) UpdateDust(dragon, pos, body, ground, collider, wet);
        }

        static float Body(DragonFlightController dragon)
            => dragon.collisionRadius * Mathf.Max(1f, dragon.transform.localScale.x);

        /// <summary>
        /// from에서 바로 아래 지면을 찾는다. 드래곤 몸·잡은 먹이·동물(리지드바디)은 건너뛴다.
        /// 물·용암 위면 수면을 지면으로 친다 (wet = true).
        /// </summary>
        bool Probe(DragonFlightController dragon, Vector3 from, float distance, out Vector3 point, out Collider collider, out bool wet)
        {
            point = default;
            collider = null;
            wet = false;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, _hits, distance, ~0, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h.distance >= best || h.collider.attachedRigidbody || h.collider.transform.IsChildOf(dragon.transform)) continue;
                best = h.distance;
                point = h.point;
                collider = h.collider;
            }

            float surface = dragon.WaterSurfaceY;
            bool overLiquid = from.y > surface
                              && ((dragon.Ponds != null && WaterRules.DepthAt(dragon.Ponds, from) > 0f) || dragon.LavaAt(from) > 0f);
            if (overLiquid && (collider == null || point.y < surface))
            {
                point = new Vector3(from.x, surface, from.z);
                collider = null;
                wet = true;
                return true;
            }
            return collider != null;
        }

        // ── ① 접지 그림자 ──

        void EnsureShadow()
        {
            if (_shadowRoot) return;
            _grid = Application.isMobilePlatform ? 5 : 7;
            var shader = Resources.Load<Shader>("Shaders/GroundShadow");
            if (!shader) return;
            _mat = new Material(shader) { name = "Ground shadow" };

            int n = _grid * _grid;
            _verts = new Vector3[n];
            _colors = new Color[n];
            var uv = new Vector2[n];
            for (int z = 0; z < _grid; z++)
            for (int x = 0; x < _grid; x++)
                uv[z * _grid + x] = new Vector2(x / (_grid - 1f) * 2f - 1f, z / (_grid - 1f) * 2f - 1f);
            var tris = new int[(_grid - 1) * (_grid - 1) * 6];
            int t = 0;
            for (int z = 0; z < _grid - 1; z++)
            for (int x = 0; x < _grid - 1; x++)
            {
                int a = z * _grid + x, b = a + 1, c = a + _grid, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
            _mesh = new Mesh { name = "Ground shadow" };
            _mesh.MarkDynamic();
            _mesh.vertices = _verts;
            _mesh.uv = uv;
            _mesh.colors = _colors;
            _mesh.triangles = tris;

            var go = new GameObject("GroundShadow");
            _shadowRoot = go.transform;
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        void ShowShadow(bool on)
        {
            if (_shadowRoot && _shadowRoot.gameObject.activeSelf != on) _shadowRoot.gameObject.SetActive(on);
        }

        void UpdateShadow(DragonFlightController dragon, Vector3 pos, float body)
        {
            var look = Look(GroundHeight, shadowMaxHeight + body, shadowMaxAlpha, shadowMinAlpha, shadowSpread);
            if (look.alpha <= 0.005f) { ShowShadow(false); return; }
            EnsureShadow();
            if (!_shadowRoot) return;
            ShowShadow(true);

            // 날 때는 날개를 편 폭, 땅에서는 접은 폭 (부드럽게 바뀐다)
            float targetWidth = dragon.IsFlying ? shadowWingWidth : shadowFoldedWidth;
            _width = _width < 0f ? targetWidth : Mathf.MoveTowards(_width, targetWidth, 3f * Time.deltaTime);

            Vector3 fwd = Quaternion.Euler(0f, dragon.Model.Yaw, 0f) * Vector3.forward;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            float halfLen = body * shadowLength * look.scale;
            float halfWide = body * _width * look.scale;
            float lift = 0.04f + 0.002f * GroundHeight;   // 지면에서 살짝 띄워 깜빡임을 막는다
            float rayFrom = pos.y + body;
            float rayLen = rayFrom - (pos.y - body - GroundHeight) + halfLen + halfWide + 4f;
            float centerY = pos.y - body - GroundHeight;
            float slope = Mathf.Max(halfLen, halfWide) * 1.2f;

            for (int z = 0; z < _grid; z++)
            for (int x = 0; x < _grid; x++)
            {
                int i = z * _grid + x;
                float u = x / (_grid - 1f) * 2f - 1f, v = z / (_grid - 1f) * 2f - 1f;
                Vector3 at = pos + right * (u * halfWide) + fwd * (v * halfLen);
                at.y = rayFrom;
                if (Probe(dragon, at, rayLen, out var hit, out _, out _))
                {
                    _verts[i] = hit + Vector3.up * lift;
                    // 절벽 너머처럼 가운데보다 크게 낮거나 높은 곳은 옅게 (허공에 떠 보이지 않게)
                    _colors[i] = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(Mathf.Abs(hit.y - centerY) / slope));
                }
                else
                {
                    _verts[i] = new Vector3(at.x, centerY + lift, at.z);
                    _colors[i] = new Color(1f, 1f, 1f, 0f);
                }
            }
            _mesh.vertices = _verts;
            _mesh.colors = _colors;
            _mesh.RecalculateBounds();

            _mat.SetFloat("_Alpha", look.alpha);
            _mat.SetFloat("_Inner", look.inner);
            _mat.SetColor("_ShadowColor", shadowColor);
        }

        // ── ② 날개 바람 ──

        void UpdateDust(DragonFlightController dragon, Vector3 pos, float body, Vector3 ground, Collider collider, bool wet)
        {
            // 땅에서 미끄러질 때는 GroundImpactFx가 흙을 뿌린다. 물·용암 위는 WaterWakeFx가 맡는다
            if (!dragon.IsFlying || dragon.IsSkidding || wet) return;
            var m = dragon.Model;
            Vector3 vel = m.Velocity;
            var flat = new Vector3(vel.x, 0f, vel.z);
            float speed = flat.magnitude;
            DustStrengthNow = DustStrength(GroundHeight, speed, dustMaxHeight + body, dustMinSpeed, m.Hovering);
            float s = DustStrengthNow;
            if (s <= 0f) return;

            Vector3 fwd = speed > 0.5f ? flat / speed : Quaternion.Euler(0f, m.Yaw, 0f) * Vector3.forward;
            Color tint = GroundTint(collider);
            float dt = Time.deltaTime;
            _dustTimer -= dt;
            while (_dustTimer <= 0f)
            {
                _dustTimer += dustInterval / Mathf.Lerp(0.3f, 1f, s);
                // 몸 아래 둘레에서 바깥으로 밀려 나가고, 지나가는 방향 뒤로 끌린다
                Vector2 c = Random.insideUnitCircle.normalized;
                Vector3 outward = new Vector3(c.x, 0f, c.y);
                Vector3 at = ground + outward * (body * Random.Range(0.6f, 1.6f)) + Vector3.up * 0.15f;
                Vector3 v = outward * (Random.Range(3f, 7f) * Mathf.Lerp(0.5f, 1.2f, s) * Mathf.Sqrt(body))
                            - fwd * (speed * Random.Range(0.08f, 0.2f))
                            + Vector3.up * Random.Range(0.3f, 1.6f);
                float size = body * Random.Range(0.35f, 0.6f);
                SkillFx.Puff(at, v, size * 0.5f, size * Mathf.Lerp(1.4f, 2.4f, s), Random.Range(0.55f, 0.95f), SkillFx.Vary(tint, 0.05f));
            }
        }

        void OnFlapped(FlapOutcome outcome)
        {
            if (outcome != FlapOutcome.Failed) Gust(1f);
        }

        void OnHoverBeat() => Gust(0.8f);

        /// <summary>낮게 날갯짓하면 바람이 땅을 때려 먼지 고리가 퍼진다</summary>
        void Gust(float power)
        {
            var dragon = _hooked;
            if (!dragon || !dragon.IsFlying || dragon.IsSkidding || GamePause.IsPaused) return;
            float body = Body(dragon);
            float s = DustStrength(GroundHeight, dustMinSpeed + 30f, dustMaxHeight + body, dustMinSpeed, true) * power;
            if (s < 0.15f) return;
            Vector3 pos = dragon.Model.Position;
            if (!Probe(dragon, pos + Vector3.up * body, GroundHeight + body * 3f, out var ground, out var collider, out bool wet) || wet) return;

            Color tint = GroundTint(collider);
            SkillFx.Ring(ground + Vector3.up * 0.1f, tint, body * (1.8f + 2.5f * s), 0.5f);
            int count = Mathf.RoundToInt(Mathf.Lerp(4f, 12f, s));
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value * 0.6f) / count * Mathf.PI * 2f;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                SkillFx.Puff(ground + outward * body * 0.8f + Vector3.up * 0.2f,
                    outward * Random.Range(5f, 9f) * s * Mathf.Sqrt(body) + Vector3.up * Random.Range(0.5f, 1.5f),
                    body * 0.3f, body * Random.Range(0.9f, 1.4f) * (0.6f + s), Random.Range(0.5f, 0.8f), SkillFx.Vary(tint, 0.05f));
            }
        }

        /// <summary>먼지 색: 밟은 지면 재질 색을 흙색과 섞고 살짝 밝게 (같은 지면은 기억해 둔다)</summary>
        Color GroundTint(Collider collider)
        {
            if (!collider) return dustColor;
            int id = collider.GetInstanceID();
            if (_groundTint.TryGetValue(id, out var cached)) return cached;
            Color tint = dustColor;
            var r = collider.GetComponent<Renderer>();
            var mat = r ? r.sharedMaterial : null;
            if (mat)
            {
                Color c = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                    : mat.HasProperty("_Color") ? mat.GetColor("_Color") : dustColor;
                // 흰색(텍스처만 쓰는 재질)이면 흙색을 그대로 쓴다
                if (c.r + c.g + c.b < 2.7f) tint = Color.Lerp(Color.Lerp(dustColor, c, 0.6f), Color.white, 0.12f);
            }
            tint.a = 1f;
            _groundTint[id] = tint;
            return tint;
        }
    }
}
