using System.Collections.Generic;
using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 먼 둥지 구역을 둘러싼 폭풍 장벽.
    /// - 띠 안에서는 바깥으로 밀어내는 맞바람과 내리바람이 드래곤을 실어 나른다 (<see cref="DragonRecipe.Flight.FlightModel.Wind"/>).
    ///   맞바람보다 빨리 날지 못하면 뚫지 못한다 → 성장 단계(최고 속도)와 속도 업그레이드가 갈 수 있는 둥지를 가른다.
    /// - 난기류가 몸을 흔들고 스태미나를 깎는다. 먼 둥지의 폭풍은 번개처럼 피해도 준다.
    /// - 한 번 뚫고 들어가 둥지를 찾으면(등록) 그 둥지의 폭풍은 걷힌다: 바람·난기류가 없어지고 보호막이 흩어지는 연출이 나온다.
    /// - 보이는 것: 못 찾은 둥지 구역을 덮은 바람길 보호막 돔(<see cref="NestBarrier"/>), 드래곤 둘레로 바깥쪽으로 흘러가는 바람 줄기. 문구는 띄우지 않는다.
    /// NestWorld가 비행 씬에서 붙인다.
    /// </summary>
    public class NestStorm : MonoBehaviour
    {
        const int StreakCount = 26;
        const float StreakRange = 26f;
        FlightSession _session;
        readonly List<NestBarrier> _barriers = new List<NestBarrier>();
        readonly List<Transform> _streaks = new List<Transform>();
        Material _streakMat;
        float _nextJolt;

        // ───── 바람 안개: 돔 겉의 두꺼운 층에 들어서면 화면이 뿌예진다 ─────
        /// <summary>지금 화면의 안개 짙기 0~1 (테스트·확인용)</summary>
        public float Mist { get; private set; }
        bool _fogSaved, _fog;
        FogMode _fogMode;
        Color _fogColor;
        float _fogStart, _fogEnd, _fogDensity;
        /// <summary>
        /// 시야를 둥글게 감싸는 뿌연 막: 카메라를 한가운데 둔 큰 공의 안쪽 면. 안개가 다 짙어지는 거리에 있어서
        /// 그 너머(하늘·먼 풍경)만 덮고, 드래곤과 그 둘레는 어느 쪽을 보든 똑같은 거리만큼 맑게 보인다.
        /// 평평한 판을 세우면 네모난 벽처럼 보이고 화면을 돌릴 때 가장자리가 드러난다.
        /// </summary>
        Renderer _mistVeil;
        Material _mistMat;
        MaterialPropertyBlock _mistBlock;
        /// <summary>카메라에서 드래곤까지의 거리 (m). 안개는 이보다 뒤에서 시작한다</summary>
        float _dragonDist = 12f;
        Camera _mistCam;
        /// <summary>안개가 가장 짙어도 드래곤 뒤로 이만큼은 보인다 (m)</summary>
        const float MistBehindDragon = 200f;
        /// <summary>안으로 들어온 뒤 뿌연 막의 가장 짙은 정도 (1이면 그 너머가 전혀 안 보인다). 앞쪽 지형·하늘이 어렴풋이 비친다</summary>
        const float VeilInside = 0.7f;
        /// <summary>돔 바깥에서 다가가는 중일 때 돔 면까지의 거리 (m). 안쪽이면 음수</summary>
        float _wallDist = -1f;
        float _sight = -1f;
        /// <summary>안개가 없을 때 보이는 거리로 치는 값 (m)</summary>
        const float ClearSight = 1200f;

        void LateUpdate()
        {
            // 카메라가 있는 자리로 잰다. 걷히는 연출 중이거나 물속(물속 화면이 따로 있다)이면 끈다
            float goal = 0f, sight = ClearSight;
            _wallDist = -1f;
            Color color = Color.white;
            var cam = Camera.main;
            var dragon = _session ? _session.dragon : null;
            bool busy = NestBarrier.AnyUnveiling || (dragon && dragon.IsUnderwater);
            _mistCam = cam;
            if (cam && dragon) _dragonDist = Mathf.Clamp(Vector3.Distance(cam.transform.position, dragon.transform.position), 4f, 60f);
            if (cam && !busy)
            {
                var nests = DragonRecipe.Care.DragonCare.IsLoaded ? DragonRecipe.Care.DragonCare.Nests : null;
                foreach (var b in _barriers)
                {
                    if (!b || b.Unveiling || !NestLogic.StormActive(nests, b.Site)) continue;
                    float k = NestBarrier.MistAt(b.Site, cam.transform.position);
                    // 다가갈수록 돔 면과 겉의 바람 띠가 옅어져 사라진다 (들어설 때 벽처럼 막지 않게)
                    // 돔은 화면의 안개(부드럽게 따라가는 Mist)보다 먼저 옅어지지 않는다: 빠르게 날아들어도 안이 비치지 않게
                    b.SetApproach(Mathf.Min(k, Mist), -NestBarrier.InsideDistance(b.Site, cam.transform.position));
                    if (k > goal)
                    {
                        goal = k;
                        _wallDist = -NestBarrier.InsideDistance(b.Site, cam.transform.position);
                        sight = NestBarrier.SightAt(b.Site, cam.transform.position, ClearSight);
                        color = NestBarrier.MistColor(b.Site);
                    }
                }
            }
            if (busy)
            {
                Mist = 0f;
                _sight = -1f;
            }
            else
            {
                // 빠르게 날아들어도 따라가게 넉넉히 빠르게, 그래도 툭 바뀌지는 않게
                float dt = Time.unscaledDeltaTime;
                Mist = Mathf.MoveTowards(Mist, goal, dt * 5f);
                _sight = _sight < 0f ? sight : Mathf.Lerp(_sight, sight, 1f - Mathf.Exp(-12f * dt));
            }
            ApplyMist(color);
        }

        void ApplyMist(Color color)
        {
            if (Mist <= 0.001f)
            {
                if (_fogSaved)
                {
                    RenderSettings.fog = _fog;
                    RenderSettings.fogMode = _fogMode;
                    RenderSettings.fogColor = _fogColor;
                    RenderSettings.fogStartDistance = _fogStart;
                    RenderSettings.fogEndDistance = _fogEnd;
                    RenderSettings.fogDensity = _fogDensity;
                    _fogSaved = false;
                }
                if (_mistVeil && _mistVeil.enabled) _mistVeil.enabled = false;
                return;
            }
            if (!_fogSaved)
            {
                _fog = RenderSettings.fog;
                _fogMode = RenderSettings.fogMode;
                _fogColor = RenderSettings.fogColor;
                _fogStart = RenderSettings.fogStartDistance;
                _fogEnd = RenderSettings.fogEndDistance;
                _fogDensity = RenderSettings.fogDensity;
                _fogSaved = true;
            }
            // 장면 안개: 보이는 거리를 돔 면까지의 거리에 맞춰 당긴다 → 돔 면이 다가오는 만큼 안개에 녹아 사라진다.
            // 다만 드래곤은 늘 보여야 한다: 안개는 드래곤보다 뒤에서 시작하고, 가장 짙을 때도 드래곤 뒤로 조금은 보인다
            float far = _fog && _fogMode == FogMode.Linear ? _fogEnd : ClearSight;
            float clearTo = _dragonDist + 4f; // 여기까지는 안개가 끼지 않는다 (드래곤 몸 전체)
            float end = Mathf.Min(far, Mathf.Max(_sight > 0f ? _sight : far, clearTo + MistBehindDragon));
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(_fog ? _fogColor : color, color, Mathf.Clamp01(Mist * 2.5f));
            float normalStart = _fog && _fogMode == FogMode.Linear ? _fogStart : far * 0.5f;
            // 가까운 절반쯤은 맑게 두어 앞이 보이게 한다 (안개는 그 뒤부터 서서히 짙어진다)
            RenderSettings.fogStartDistance = Mathf.Min(normalStart, Mathf.Max(clearTo, end * 0.4f));
            RenderSettings.fogEndDistance = end;

            // 하늘은 장면 안개가 덮지 못한다: 안개가 다 짙어지는 거리에 시야를 둥글게 감싸는 막(공의 안쪽 면)을 둔다
            if (!_mistVeil) _mistVeil = MakeMistVeil();
            if (_mistVeil && _mistCam)
            {
                if (!_mistVeil.enabled) _mistVeil.enabled = true;
                float radius = Mathf.Min(end, _mistCam.farClipPlane * 0.9f);
                var vt = _mistVeil.transform;
                vt.position = _mistCam.transform.position;
                vt.localScale = Vector3.one * (radius * 2f); // 구 프리미티브는 지름 1
                _mistBlock ??= new MaterialPropertyBlock();
                // 다 짙어져도 VeilInside까지만: 그 너머 지형·하늘이 어렴풋이 비친다
                // 바깥에서 다가갈 때는 돔이 옅어지는 만큼 이 막이 안쪽을 가린다 (다가가는 사이로 안이 비치지 않게)
                var c = new Color(color.r, color.g, color.b, NestBarrier.VeilAlphaFor(Mist, _wallDist, VeilInside));
                _mistBlock.SetColor("_Color", c);
                _mistVeil.SetPropertyBlock(_mistBlock);
            }
        }

        Renderer MakeMistVeil()
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) return null;
            _mistMat = new Material(shader) { name = "StormMistVeil", hideFlags = HideFlags.HideAndDontSave };
            _mistMat.renderQueue = 3200; // 물·바람 띠보다 나중에: 그것들도 안개에 덮인다
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "StormMistVeil";
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = _mistMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        void OnDestroy()
        {
            if (_mistMat) Destroy(_mistMat);
        }

        void OnDisable()
        {
            Mist = 0f;
            _sight = -1f;
            ApplyMist(Color.white);
        }

        public void Setup(FlightSession session, Material baseMat)
        {
            _session = session;
            // 아직 못 찾은 둥지만 보호막이 덮여 있다
            var nests = DragonRecipe.Care.DragonCare.IsLoaded ? DragonRecipe.Care.DragonCare.Nests : null;
            foreach (var site in NestCatalog.All)
                if (NestLogic.StormActive(nests, site)) _barriers.Add(NestBarrier.Build(site, transform, baseMat));

            _streakMat = new Material(baseMat) { color = new Color(0.92f, 0.95f, 1f), name = "StormStreak" };
            var streakRoot = new GameObject("StormStreaks").transform;
            streakRoot.SetParent(transform, false);
            for (int i = 0; i < StreakCount; i++)
            {
                var s = Prim(PrimitiveType.Cube, "Streak", streakRoot, Vector3.zero, new Vector3(0.06f, 0.06f, 3f), _streakMat);
                s.gameObject.SetActive(false);
                _streaks.Add(s);
            }
        }

        void Update()
        {
            if (!_session || GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            var nests = DragonRecipe.Care.DragonCare.IsLoaded ? DragonRecipe.Care.DragonCare.Nests : null;
            // 방금 찾은 둥지: 보호막이 흩어지는 연출 (끝나면 보호막이 스스로 없어진다)
            for (int i = _barriers.Count - 1; i >= 0; i--)
            {
                var b = _barriers[i];
                if (!b) { _barriers.RemoveAt(i); continue; }
                if (b.Unveiling || NestLogic.StormActive(nests, b.Site)) continue;
                var from = _session.dragon ? _session.dragon.transform.position : b.transform.position - b.Site.Forward;
                b.Unveil(from);
            }

            var dragon = _session.dragon;
            bool flying = dragon && dragon.IsFlying && dragon.Model != null;
            if (!flying)
            {
                if (dragon && dragon.Model != null) dragon.Model.Wind = Vector3.zero;
                ShowStreaks(0f, Vector3.zero, Vector3.zero, dt);
                return;
            }

            var model = dragon.Model;
            var pos = model.Position;
            var site = NestLogic.StormAt(nests, pos, out float k);
            var wind = model.Submerged ? Vector3.zero : NestLogic.WindAt(nests, pos);
            model.Wind = wind;
            ShowStreaks(model.Submerged ? 0f : k, wind, pos, dt);

            // 난기류: 셀수록 자주, 크게 흔들린다
            if (site == null || k < 0.2f || model.Submerged)
            {
                _nextJolt = Mathf.Max(_nextJolt, Time.time + 0.4f);
                return;
            }
            if (Time.time < _nextJolt) return;
            _nextJolt = Time.time + site.stormJoltInterval / Mathf.Lerp(0.6f, 1.2f, k) * Random.Range(0.7f, 1.3f);
            float side = Random.value < 0.5f ? -1f : 1f;
            model.Jolt(side * Random.Range(6f, 16f) * k, -Random.Range(2f, 7f) * k, JoltStamina(site.tier) * k);
            if (site.stormJoltDamage > 0f) dragon.ApplyDamage(site.stormJoltDamage * k);
        }

        /// <summary>
        /// 난기류 한 번에 깎이는 스태미나 (세기 1일 때). 장벽을 가르는 것은 맞바람이지 스태미나가 아니라서,
        /// 날갯짓으로 속도를 지킬 만큼은 남게 작게 잡는다 (안개 숲 1.5 … 달빛 고원 3).
        /// </summary>
        public static float JoltStamina(int tier) => 1f + 0.5f * Mathf.Max(0, tier);

        /// <summary>바람 줄기: 드래곤 둘레에 흩어 바람 방향으로 흘려보낸다. 세기만큼 많이 보인다</summary>
        void ShowStreaks(float strength, Vector3 wind, Vector3 center, float dt)
        {
            int shown = Mathf.RoundToInt(StreakCount * Mathf.Clamp01(strength));
            var flow = wind.sqrMagnitude > 0.01f ? wind : Vector3.forward;
            var look = Quaternion.LookRotation(flow.normalized);
            float len = Mathf.Lerp(2f, 6f, Mathf.Clamp01(wind.magnitude / 60f));
            for (int i = 0; i < _streaks.Count; i++)
            {
                var s = _streaks[i];
                bool on = i < shown;
                if (s.gameObject.activeSelf != on) s.gameObject.SetActive(on);
                if (!on) continue;
                var p = s.position + flow * (1.6f * dt);
                if ((p - center).sqrMagnitude > StreakRange * StreakRange || !s.gameObject.activeInHierarchy || p == Vector3.zero)
                    p = center + Random.insideUnitSphere * StreakRange * 0.9f - flow.normalized * 6f;
                s.SetPositionAndRotation(p, look);
                s.localScale = new Vector3(0.06f, 0.06f, len);
            }
        }

        static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>());
            var t = go.transform;
            t.SetParent(parent, true);
            t.position = pos;
            t.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return t;
        }
    }
}
