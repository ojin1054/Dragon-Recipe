using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Food
{
    /// <summary>그림자 덮치기 규칙 (순수 계산 → 테스트 가능)</summary>
    public static class ShadowRules
    {
        /// <summary>얼어붙는 시간 (s)</summary>
        public const float FreezeTime = 1.5f;
        /// <summary>그림자 반지름 (몸 크기 1 기준, 날개 폭의 절반쯤)</summary>
        public const float BaseRadius = 2.4f;
        /// <summary>이보다 높이 날면 그림자가 흐려서 동물이 겁먹지 않는다 (m)</summary>
        public const float MaxHeight = 45f;

        /// <summary>드래곤 그림자가 땅(groundY)에 떨어지는 자리. 해가 너무 낮으면 바로 아래</summary>
        public static Vector3 ShadowPoint(Vector3 dragon, Vector3 lightDir, float groundY)
        {
            float h = dragon.y - groundY;
            if (h <= 0f || lightDir.y > -0.2f) return new Vector3(dragon.x, groundY, dragon.z);
            var p = dragon + lightDir * (h / -lightDir.y);
            p.y = groundY;
            return p;
        }

        /// <summary>그림자가 이 동물을 덮었는지</summary>
        public static bool Covers(Vector3 shadow, Vector3 prey, float radius, float dragonHeightAbovePrey)
        {
            if (dragonHeightAbovePrey < 0f || dragonHeightAbovePrey > MaxHeight) return false;
            float dx = prey.x - shadow.x, dz = prey.z - shadow.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        /// <summary>그림자가 막 덮은 순간 한 번 굴린다: roll(0~1)이 확률보다 작으면 얼어붙는다</summary>
        public static bool Freezes(float chance, float roll) => chance > 0f && roll < chance;
    }

    /// <summary>
    /// 그림자 덮치기 업그레이드: 드래곤 그림자가 동물을 덮는 순간, 확률(chance)로 그 동물이 겁에 질려 잠깐 얼어붙는다.
    /// 얼어붙은 동물 발밑에는 어두운 그림자 얼룩이 깔리고, 풀릴 때까지 줄어든다 (남은 시간 표시).
    /// 낚아채기 구역(SnatchZone)에 붙고, 낚아챌 수 있는 동안(비행 중)에만 돈다.
    /// </summary>
    public class ShadowPounce : MonoBehaviour
    {
        /// <summary>그림자가 덮을 때 얼어붙을 확률 0~1 (0 = 업그레이드 없음)</summary>
        [System.NonSerialized] public float chance;

        /// <summary>지금까지 얼린 횟수 (테스트 · 통계)</summary>
        public int Frozen { get; private set; }

        class Mark
        {
            public Transform t;
            public Prey prey;
            public float until, size;
        }

        SnatchZone _zone;
        PreySpawner _spawner;
        Light _sun;
        readonly HashSet<Prey> _inside = new HashSet<Prey>();
        readonly List<Prey> _left = new List<Prey>();
        readonly List<Mark> _marks = new List<Mark>();

        /// <summary>낚아채기 구역에 붙은 것을 돌려준다 (없으면 붙인다)</summary>
        public static ShadowPounce For(SnatchZone zone)
        {
            if (!zone) return null;
            var s = zone.GetComponent<ShadowPounce>();
            return s ? s : zone.gameObject.AddComponent<ShadowPounce>();
        }

        void Awake() => _zone = GetComponent<SnatchZone>();

        void Update()
        {
            TickMarks();
            if (chance <= 0f || !_zone || !_zone.Armed)
            {
                _inside.Clear();
                return;
            }
            if (!_spawner) _spawner = FindAnyObjectByType<PreySpawner>();
            if (!_spawner) return;
            if (!_sun) _sun = RenderSettings.sun ? RenderSettings.sun : FindSun();
            Vector3 lightDir = _sun ? _sun.transform.forward : Vector3.down;

            // 그림자는 드래곤 몸(구역의 부모)에서 떨어진다
            Vector3 dragon = transform.parent ? transform.parent.position : transform.position;
            float radius = ShadowRules.BaseRadius * transform.lossyScale.x;
            var all = _spawner.All;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                if (!p || !p.IsAvailable) continue;
                Vector3 at = p.transform.position;
                // 멀리 있는 동물은 건너뛴다 (그림자는 드래곤 높이만큼만 비켜 떨어진다)
                float far = radius + ShadowRules.MaxHeight * 2f;
                if (Mathf.Abs(at.x - dragon.x) > far || Mathf.Abs(at.z - dragon.z) > far) continue;
                var shadow = ShadowRules.ShadowPoint(dragon, lightDir, at.y);
                if (!ShadowRules.Covers(shadow, at, radius, dragon.y - at.y)) continue;
                if (!_inside.Add(p)) continue; // 이미 덮여 있다: 덮는 순간에만 굴린다
                if (p.IsHeld || !ShadowRules.Freezes(chance, Random.value)) continue;
                p.Hold(ShadowRules.FreezeTime);
                Frozen++;
                AddMark(p);
            }

            // 그림자에서 벗어난 동물은 다음에 다시 덮일 때 또 굴린다
            _left.Clear();
            foreach (var p in _inside)
            {
                if (!p || !p.IsAvailable) { _left.Add(p); continue; }
                Vector3 at = p.transform.position;
                var shadow = ShadowRules.ShadowPoint(dragon, lightDir, at.y);
                if (!ShadowRules.Covers(shadow, at, radius * 1.3f, dragon.y - at.y)) _left.Add(p);
            }
            foreach (var p in _left) _inside.Remove(p);
        }

        static Light FindSun()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) return l;
            return null;
        }

        // ───────── 얼어붙은 표시: 발밑의 어두운 얼룩이 풀릴 때까지 줄어든다 ─────────

        void AddMark(Prey prey)
        {
            Mark mark = null;
            foreach (var m in _marks)
                if (!m.t.gameObject.activeSelf) mark = m;
            if (mark == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "ShadowGrip";
                Destroy(go.GetComponent<Collider>());
                var r = go.GetComponent<Renderer>();
                DragonRecipe.Core.TintCache.Apply(r, new Color(0.08f, 0.07f, 0.12f));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mark = new Mark { t = go.transform };
                _marks.Add(mark);
            }
            var b = prey.Data ? prey.Data.bodySize : Vector3.one;
            mark.prey = prey;
            mark.until = Time.time + ShadowRules.FreezeTime;
            mark.size = Mathf.Max(b.x, b.z) * 2.2f + 0.6f;
            mark.t.gameObject.SetActive(true);
            PlaceMark(mark, 1f);
        }

        void TickMarks()
        {
            foreach (var m in _marks)
            {
                if (!m.t || !m.t.gameObject.activeSelf) continue;
                float left = (m.until - Time.time) / ShadowRules.FreezeTime;
                if (left <= 0f || !m.prey || !m.prey.IsAvailable)
                {
                    m.t.gameObject.SetActive(false);
                    continue;
                }
                PlaceMark(m, left);
            }
        }

        static void PlaceMark(Mark m, float left)
        {
            var p = m.prey.transform.position;
            float half = m.prey.Data ? m.prey.Data.bodySize.y * 0.5f : 0.3f;
            float d = m.size * Mathf.Lerp(0.35f, 1f, left);
            m.t.position = new Vector3(p.x, p.y - half + 0.06f, p.z);
            m.t.localScale = new Vector3(d, 0.02f, d);
        }

        void OnDestroy()
        {
            foreach (var m in _marks)
                if (m.t) Destroy(m.t.gameObject);
        }
    }
}
