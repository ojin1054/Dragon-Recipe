using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Food
{
    /// <summary>날개 돌풍 규칙 (순수 계산 → 테스트 가능)</summary>
    public static class GustRules
    {
        /// <summary>끌려오는 데 걸리는 시간 (s). 드래곤이 빨라도 따라붙게 발 아래 기준으로 끌어온다</summary>
        public const float PullTime = 0.16f;
        /// <summary>들지 못해 놓친 동물을 다시 끌어오기까지 (s)</summary>
        public const float RetryDelay = 2f;

        /// <summary>돌풍이 닿는지: 발 아래(center)에서 낚아채는 반지름 + 돌풍 거리 안</summary>
        public static bool InReach(Vector3 center, Vector3 prey, float snatchRadius, float gustReach)
        {
            if (gustReach <= 0f) return false;
            float r = snatchRadius + gustReach;
            return (prey - center).sqrMagnitude <= r * r;
        }

        /// <summary>끌려오는 동안의 자리: 처음 어긋난 만큼(offset)이 0으로 줄어든다 (처음엔 빠르게, 끝에 살짝 느리게)</summary>
        public static Vector3 PullPosition(Vector3 center, Vector3 startOffset, float t)
        {
            float u = Mathf.Clamp01(t);
            return center + startOffset * ((1f - u) * (1f - u));
        }
    }

    /// <summary>
    /// 드래곤 발톱 아래 트리거. 먹이가 들어오면 낚아챈다.
    /// 날개 돌풍 업그레이드(gustReach)가 있으면, 조금 비켜 간 동물도 돌풍으로 발 아래까지 끌어와 낚아챈다.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class SnatchZone : MonoBehaviour
    {
        public event Action<Prey> Snatched;
        /// <summary>돌풍이 일었다 (연출용)</summary>
        public event Action Gusted;
        public bool Armed { get; set; }

        /// <summary>날개 돌풍이 끌어오는 거리 (m, 낚아채는 범위 바깥으로). 0이면 돌풍 없음</summary>
        [NonSerialized] public float gustReach;

        class Pull
        {
            public Prey prey;
            public Vector3 offset;
            public float t;
        }

        const int DustCount = 10;
        const float DustTime = 0.3f;

        SphereCollider _sphere;
        PreySpawner _spawner;
        readonly List<Pull> _pulls = new List<Pull>();
        readonly Dictionary<Prey, float> _retryAt = new Dictionary<Prey, float>();
        Transform[] _dust;
        float _dustT = -1f;
        Vector3 _dustCenter;
        float _dustRadius;

        /// <summary>낚아채는 반지름 (월드 기준: 드래곤이 자라 몸이 커지면 함께 커진다)</summary>
        public float WorldRadius
        {
            get
            {
                if (!_sphere) _sphere = GetComponent<SphereCollider>();
                return _sphere ? _sphere.radius * transform.lossyScale.x : 0f;
            }
        }

        void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (!Armed) return;
            var prey = other.GetComponentInParent<Prey>();
            if (prey != null && prey.IsAvailable)
                Snatched?.Invoke(prey);
        }

        void Update()
        {
            TickDust(Time.deltaTime);
            if (!Armed)
            {
                _pulls.Clear();
                return;
            }
            if (gustReach > 0f)
            {
                if (!_spawner) _spawner = FindAnyObjectByType<PreySpawner>();
                if (_spawner) StartPulls(_spawner.All);
            }
            TickPulls(Time.deltaTime);
        }

        /// <summary>돌풍 거리 안에 든 동물을 끌어오기 시작한다</summary>
        void StartPulls(IReadOnlyList<Prey> all)
        {
            Vector3 center = transform.position;
            float radius = WorldRadius;
            bool any = false;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                if (!p || !p.IsAvailable || p.Data == null) continue;
                if (!GustRules.InReach(center, p.transform.position, radius, gustReach)) continue;
                if (_retryAt.TryGetValue(p, out float at) && Time.time < at) continue;
                bool pulling = false;
                foreach (var q in _pulls)
                    if (q.prey == p) pulling = true;
                if (pulling) continue;
                _retryAt[p] = Time.time + GustRules.RetryDelay;
                p.Hold(GustRules.PullTime + 0.1f); // 끌려오는 동안은 제 발로 움직이지 않는다
                _pulls.Add(new Pull { prey = p, offset = p.transform.position - center });
                any = true;
            }
            if (!any) return;
            StartDust(center, radius + gustReach);
            Gusted?.Invoke();
        }

        void TickPulls(float dt)
        {
            for (int i = _pulls.Count - 1; i >= 0; i--)
            {
                var pull = _pulls[i];
                if (!pull.prey || !pull.prey.IsAvailable) // 끌려오다 트리거에 먼저 걸려 잡혔다
                {
                    _pulls.RemoveAt(i);
                    continue;
                }
                pull.t += dt / GustRules.PullTime;
                pull.prey.transform.position = GustRules.PullPosition(transform.position, pull.offset, pull.t);
                if (pull.t < 1f) continue;
                _pulls.RemoveAt(i);
                Snatched?.Invoke(pull.prey);
            }
        }

        // ───────── 돌풍 연출: 둘레의 흙먼지가 발 아래로 빨려 든다 ─────────

        void StartDust(Vector3 center, float radius)
        {
            if (_dust == null)
            {
                _dust = new Transform[DustCount];
                for (int i = 0; i < DustCount; i++)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = "GustDust";
                    Destroy(go.GetComponent<Collider>());
                    var r = go.GetComponent<Renderer>();
                    DragonRecipe.Core.TintCache.Apply(r, new Color(0.9f, 0.88f, 0.78f));
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    go.SetActive(false);
                    _dust[i] = go.transform;
                }
            }
            _dustT = 0f;
            _dustCenter = center;
            _dustRadius = radius;
            foreach (var d in _dust) d.gameObject.SetActive(true);
        }

        void TickDust(float dt)
        {
            if (_dustT < 0f || _dust == null) return;
            _dustT += dt / DustTime;
            if (_dustT >= 1f)
            {
                _dustT = -1f;
                foreach (var d in _dust)
                    if (d) d.gameObject.SetActive(false);
                return;
            }
            // 바깥 고리에서 소용돌이치며 안으로 모이고, 발 쪽으로 떠오른다
            float u = _dustT;
            var target = transform.position;
            for (int i = 0; i < _dust.Length; i++)
            {
                var d = _dust[i];
                if (!d) continue;
                float a = (i / (float)_dust.Length) * Mathf.PI * 2f + u * 3f;
                var ring = _dustCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * _dustRadius - Vector3.up * (_dustRadius * 0.5f);
                d.position = Vector3.Lerp(ring, target, u * u);
                d.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.08f, u);
                d.rotation = Quaternion.Euler(u * 300f, a * Mathf.Rad2Deg, 0f);
            }
        }

        void OnDestroy()
        {
            if (_dust == null) return;
            foreach (var d in _dust)
                if (d) Destroy(d.gameObject);
        }
    }
}
