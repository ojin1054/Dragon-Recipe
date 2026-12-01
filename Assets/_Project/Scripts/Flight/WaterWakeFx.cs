using DragonRecipe.Core;
using DragonRecipe.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// [임시 이펙트] 드래곤이 물 위를 낮게 스쳐 지나가면 물을 가른다: 몸 아래 수면에서 물보라가 양옆으로 V자로 갈라지고
    /// 뒤로 물결이 남는다. 낮고 빠를수록 세다. 씬에 없으면 비행 씬이 열릴 때 스스로 생긴다.
    /// </summary>
    public class WaterWakeFx : MonoBehaviour
    {
        [Tooltip("수면에서 이 높이 안으로 날아야 물이 갈라진다 (m, 몸 크기만큼 더해진다)")]
        public float maxHeight = 5f;
        [Tooltip("이 속도 이상이어야 한다 (m/s)")]
        public float minSpeed = 8f;
        [Tooltip("가장 셀 때 물보라를 만드는 간격 (초)")]
        public float interval = 0.035f;
        public Color waterColor = new Color(0.75f, 0.9f, 1f);

        FlightSession _session;
        float _timer;
        float _rippleTimer;

        /// <summary>지금 물을 가르는 세기 0~1 (테스트·다른 연출용)</summary>
        public float Strength { get; private set; }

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
            if (FindAnyObjectByType<WaterWakeFx>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            new GameObject("WaterWakeFx").AddComponent<WaterWakeFx>()._session = session;
        }

        /// <summary>
        /// 물을 가르는 세기 (0 = 안 가름): 수면 위 높이가 낮을수록, 빠를수록 세다.
        /// height = 몸 아래쪽에서 수면까지 (m), depth = 그 자리 물 깊이 (0이면 물이 아님)
        /// </summary>
        public static float WakeStrength(float height, float speed, float depth, float maxHeight, float minSpeed)
        {
            if (depth <= 0f || height < 0f || height > maxHeight || speed < minSpeed) return 0f;
            float low = 1f - Mathf.Clamp01(height / Mathf.Max(0.01f, maxHeight));
            float fast = Mathf.InverseLerp(minSpeed, minSpeed + 30f, speed);
            return Mathf.Clamp01(low * Mathf.Lerp(0.35f, 1f, fast));
        }

        void Update()
        {
            Strength = 0f;
            if (GamePause.IsPaused || !_session) return;
            var dragon = _session.dragon;
            if (!dragon || !dragon.IsFlying || dragon.IsUnderwater || dragon.Ponds == null) return;

            var m = dragon.Model;
            Vector3 pos = m.Position;
            float body = dragon.collisionRadius * Mathf.Max(1f, dragon.transform.localScale.x);
            float depth = WaterRules.DepthAt(dragon.Ponds, pos);
            Vector3 vel = m.Velocity;
            var flat = new Vector3(vel.x, 0f, vel.z);
            float speed = flat.magnitude;
            Strength = WakeStrength(pos.y - body - dragon.WaterSurfaceY, speed, depth, maxHeight + body, minSpeed);
            if (Strength <= 0f) return;

            Vector3 fwd = flat / speed;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            var at = new Vector3(pos.x, dragon.WaterSurfaceY + 0.1f, pos.z);
            float dt = Time.deltaTime;

            // 양옆으로 갈라지는 물보라 (V자)
            _timer -= dt;
            while (_timer <= 0f)
            {
                _timer += interval / Mathf.Lerp(0.4f, 1f, Strength);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 v = right * (side * speed * 0.28f) - fwd * (speed * 0.12f)
                                + Vector3.up * Random.Range(2.5f, 6f) * Strength + Random.insideUnitSphere * 0.8f;
                    SkillFx.Puff(at + right * (side * body * 0.6f) + Random.insideUnitSphere * 0.3f, v,
                        0.3f + 0.4f * Strength, 0.05f, Random.Range(0.4f, 0.75f), SkillFx.Vary(waterColor, 0.08f));
                }
            }

            // 지나간 자리에 남는 물결
            _rippleTimer -= dt;
            if (_rippleTimer <= 0f)
            {
                _rippleTimer = Mathf.Lerp(0.22f, 0.1f, Strength);
                SkillFx.Ring(at - fwd * body, waterColor, body * 1.5f + 2.5f * Strength, 0.6f);
            }
        }
    }
}
