using DragonRecipe.Care;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Core
{
    /// <summary>급강하 위압 규칙 (순수 계산 → 테스트 가능)</summary>
    public static class DiveFearRules
    {
        /// <summary>이만큼(m) 넘게 내리꽂아야 한다 ("높은 데서")</summary>
        public const float MinDrop = 18f;
        /// <summary>땅에서 이 높이(m) 안으로 내려와야 동물이 느낀다</summary>
        public const float MaxAltitude = 22f;
        /// <summary>제 최고 속도의 이 비율 넘게 빨라야 한다</summary>
        public const float MinSpeedRatio = 0.8f;
        /// <summary>한 번 터진 뒤 다시 터지기까지 (초)</summary>
        public const float Cooldown = 6f;

        /// <summary>내리꽂은 높이·지금 높이·빠르기로 위압이 터지는지</summary>
        public static bool Triggers(float drop, float altitude, float speed, float maxSpeed) =>
            drop >= MinDrop && altitude <= MaxAltitude && speed >= maxSpeed * MinSpeedRatio;

        /// <summary>드래곤 바로 아래 땅에서 수평으로 radius 안이면 굳는다</summary>
        public static bool InReach(Vector3 dragon, Vector3 prey, float radius)
        {
            float dx = prey.x - dragon.x, dz = prey.z - dragon.z;
            return dx * dx + dz * dz <= radius * radius;
        }
    }

    /// <summary>
    /// 업그레이드 비행·사냥 기술을 씬에 잇는다 (R-347). 비행 씬이 열리면 세션에 스스로 붙는다.
    /// - 활공 은신: 날갯짓 없이 활공하는 동안 동물이 늦게 알아챈다 (먹이 쪽에 알려 줌)
    /// - 급강하 위압: 높은 데서 빠르게 내리꽂으면 주변 동물이 잠깐 굳는다
    /// - 연출: 두 번째 숨·튕겨 오르기·하이 G 턴·공짜 날갯짓·완벽한 도약·들판 착지를 문구 없이 입자로 보인다
    /// </summary>
    public class FlightTrickDriver : MonoBehaviour
    {
        /// <summary>마지막 날갯짓 뒤 이만큼(초) 지나면 활공으로 본다</summary>
        public const float GlideAfter = 1.2f;

        FlightSession _session;
        DragonFlightController _dragon;
        float _diveTop = float.NegativeInfinity;
        float _fearReadyAt;
        float _nextGlow;
        float _nextTurnWake;
        float _nextCobraVapor;

        static readonly Color WindColor = new Color(0.85f, 0.97f, 1f, 0.85f);
        static readonly Color BreathColor = new Color(1f, 1f, 1f, 0.9f);
        static readonly Color DustColor = new Color(0.55f, 0.45f, 0.35f, 0.85f);
        static readonly Color FearColor = new Color(0.35f, 0.08f, 0.1f, 0.9f);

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
            if (FindAnyObjectByType<FlightTrickDriver>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session || !session.dragon) return;
            session.gameObject.AddComponent<FlightTrickDriver>();
        }

        void Awake()
        {
            _session = GetComponent<FlightSession>();
            _dragon = _session ? _session.dragon : null;
        }

        void OnEnable()
        {
            if (!_dragon) return;
            _dragon.Trick += OnTrick;
            _dragon.FieldLanded += OnFieldLanded;
        }

        void OnDisable()
        {
            if (!_dragon) return;
            _dragon.Trick -= OnTrick;
            _dragon.FieldLanded -= OnFieldLanded;
        }

        float Scale => _dragon ? _dragon.transform.localScale.x : 1f;

        void Update()
        {
            if (!_dragon || !_session || GamePause.IsPaused) return;
            var m = _dragon.Model;
            bool flying = _dragon.IsFlying && m != null && _session.Current == FlightSession.State.Flying;
            var spawner = _session.spawner;
            var bonus = DragonCare.IsLoaded ? DragonCare.Upgrades : null;

            // 활공 은신
            if (spawner)
            {
                spawner.glideStealth = bonus != null ? bonus.glideStealth : 1f;
                spawner.threatGliding = flying && !m.Hovering && !_dragon.IsUnderwater && m.TimeSinceLastFlap >= GlideAfter;
            }

            if (!flying)
            {
                _diveTop = float.NegativeInfinity;
                return;
            }

            if (m.InHighGTurn && Time.time >= _nextTurnWake)
            {
                _nextTurnWake = Time.time + 0.09f;
                var t = _dragon.transform;
                for (int side = -1; side <= 1; side += 2)
                {
                    var tip = t.position + t.right * (side * 1.8f * Scale);
                    SkillFx.Puff(tip, -t.forward * 5f, 0.32f * Scale, 0.04f, 0.4f, WindColor);
                }
            }

            // 코브라: 세운 날개 끝에서 하얀 비행운이 길게 끌리고, 등(날개 사이)에 공기가 뭉개진 안개가 핀다
            if (m.InCobra && m.PoseAngle > 40f && Time.time >= _nextCobraVapor)
            {
                _nextCobraVapor = Time.time + 0.05f;
                var t = _dragon.transform;
                var flow = -m.Velocity.normalized * Mathf.Max(4f, m.Speed * 0.6f);
                for (int side = -1; side <= 1; side += 2)
                {
                    var tip = t.position + t.right * (side * 2.1f * Scale) + t.up * (0.4f * Scale);
                    SkillFx.Puff(tip, flow, 0.38f * Scale, 0.05f, 0.55f, WindColor);
                }
                if (Random.value < 0.6f)
                {
                    var backMist = t.position + t.up * (0.9f * Scale) + Random.insideUnitSphere * (0.5f * Scale);
                    SkillFx.Puff(backMist, flow * 0.5f + t.up * 1.5f, 0.7f * Scale, 0.12f, 0.35f, new Color(1f, 1f, 1f, 0.45f));
                }
            }

            // 공짜 날갯짓이 준비되면 날개 끝에 바람이 맺힌다
            if (m.FreeFlapReady && Time.time >= _nextGlow)
            {
                _nextGlow = Time.time + 0.12f;
                var t = _dragon.transform;
                float side = Random.value < 0.5f ? -1f : 1f;
                var at = t.position + t.right * (side * 1.6f * Scale) + t.up * (0.3f * Scale);
                SkillFx.Puff(at, -t.forward * 3f, 0.18f * Scale, 0.02f, 0.35f, WindColor);
            }

            if (bonus != null && bonus.diveFear > 0f) StepDiveFear(m, spawner, bonus);
        }

        /// <summary>급강하 위압: 내리꽂기 시작한 높이를 기억했다가, 빠르게 땅 가까이 내려오면 둘레 동물이 굳는다</summary>
        void StepDiveFear(FlightModel m, PreySpawner spawner, Upgrades.UpgradeBonus bonus)
        {
            float alt = _dragon.Altitude;
            if (m.DiveFactor < 0.15f)
            {
                _diveTop = float.NegativeInfinity;
                return;
            }
            _diveTop = Mathf.Max(_diveTop, alt);
            if (Time.time < _fearReadyAt || !spawner) return;
            if (!DiveFearRules.Triggers(_diveTop - alt, alt, m.Speed, m.Params.maxSpeed)) return;

            _fearReadyAt = Time.time + DiveFearRules.Cooldown;
            _diveTop = float.NegativeInfinity;
            Vector3 at = _dragon.transform.position;
            float radius = Mathf.Max(4f, bonus.diveFearRadius);
            foreach (var p in spawner.All)
            {
                if (!p || !p.IsAvailable || !DiveFearRules.InReach(at, p.transform.position, radius)) continue;
                p.Hold(bonus.diveFear);
                SkillFx.Mark(p.transform, SkillEffect.Stun, bonus.diveFear);
            }
            var ground = at + Vector3.down * alt;
            SkillFx.Ring(ground + Vector3.up * 0.4f, FearColor, radius, 0.5f);
        }

        void OnTrick(FlightTrick trick)
        {
            if (!_dragon) return;
            var t = _dragon.transform;
            float s = Scale;
            switch (trick)
            {
                case FlightTrick.SecondWind:
                    // 몸 둘레로 흰 숨결이 퍼진다
                    SkillFx.Ring(t.position, BreathColor, 2.6f * s, 0.5f);
                    for (int i = 0; i < 8; i++)
                        SkillFx.Puff(t.position, Random.onUnitSphere * 4f, 0.35f * s, 0.05f, 0.6f, BreathColor);
                    break;
                case FlightTrick.Bounce:
                    for (int i = 0; i < 10; i++)
                    {
                        var dir = Random.insideUnitSphere;
                        dir.y = Mathf.Abs(dir.y) + 0.4f;
                        SkillFx.Puff(t.position + Vector3.down * (0.6f * s), dir * 6f, 0.45f * s, 0.08f, 0.6f, DustColor, PrimitiveType.Cube);
                    }
                    SkillFx.Ring(t.position + Vector3.down * (0.5f * s), DustColor, 2.4f * s, 0.35f);
                    break;
                case FlightTrick.HighGTurn:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i / 6f * Mathf.PI * 2f;
                        var off = (t.right * Mathf.Cos(a) + t.up * Mathf.Sin(a)) * (1.4f * s);
                        SkillFx.Puff(t.position + off, -t.forward * 8f + off * 2f, 0.3f * s, 0.04f, 0.45f, WindColor);
                    }
                    break;
                case FlightTrick.FreeFlap:
                    SkillFx.Ring(t.position, WindColor, 2f * s, 0.3f);
                    break;
                case FlightTrick.PerfectLaunch:
                    SkillFx.Ring(t.position, BreathColor, 3f * s, 0.45f);
                    for (int i = 0; i < 6; i++)
                        SkillFx.Puff(t.position - t.forward * s, -t.forward * 6f + Random.insideUnitSphere * 2f, 0.3f * s, 0.04f, 0.5f, BreathColor);
                    break;
            }
        }

        void OnFieldLanded()
        {
            if (!_dragon) return;
            var t = _dragon.transform;
            for (int i = 0; i < 8; i++)
            {
                var dir = Random.insideUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.4f + 0.2f;
                SkillFx.Puff(t.position + Vector3.down * (0.6f * Scale), dir * 3f, 0.4f * Scale, 0.1f, 0.7f, DustColor);
            }
        }
    }
}
