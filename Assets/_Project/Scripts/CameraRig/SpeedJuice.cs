using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.CameraRig
{
    /// <summary>
    /// 빠르게 날수록 커지는 속도감 연출 (문구 없이 화면으로만).
    /// - 바람 줄기: 화면 가장자리로 하얀 줄기가 스쳐 지나간다. 빠를수록 많고 길고 진하다.
    /// - 카메라 떨림: 일정 속도를 넘으면 잔잔하게 떨리고, 빠를수록 세진다.
    /// - 날개 끝 비행운: 빠를 때 양 날개 끝에서 흰 꼬리가 뻗는다.
    /// - 속도 단계: 정해 둔 속도를 넘는 순간 시야각이 '펑' 넓어지고, 카메라가 툭 튀고, 바람 줄기가 한꺼번에 쏟아진다.
    ///   마지막 단계가 '초음속'. 기준은 절대 속도(m/s)라서, 제 최고 속도가 그 단계에 못 미치는 드래곤(새끼)은
    ///   급강하나 연속 사냥 가속으로 잠깐 빨라져도 그 단계에 들지 못한다.
    /// <see cref="FollowCamera"/>에 자동으로 붙는다.
    /// </summary>
    [RequireComponent(typeof(FollowCamera))]
    public class SpeedJuice : MonoBehaviour
    {
        [Header("속도 구간 (m/s)")]
        [Tooltip("이 속도부터 연출이 시작된다")]
        public float startSpeed = 30f;
        [Tooltip("이 속도에서 연출이 가장 세다")]
        public float fullSpeed = 75f;
        [Tooltip("이 속도들을 넘는 순간 한 번씩 '펑' (낮은 순서). 마지막이 소닉붐 (61 m/s = 220 km/h, 그리핀을 따돌리는 속도와 같다)")]
        public float[] tierSpeeds = { 44f, 61f };
        [Tooltip("단계를 넘은 뒤 이만큼 느려져야 다시 '펑'할 수 있다 (m/s)")]
        public float tierHysteresis = 4f;
        [Tooltip("드래곤의 제 최고 속도(끝까지 내리꽂을 때)가 단계 속도에 닿아야 그 단계에 들 수 있다. 고리 가속·연속 사냥 가속만으로는 안 된다")]
        public bool needOwnTopSpeed = true;

        [Header("바람 줄기")]
        public bool windStreaks = true;
        public float maxStreakRate = 70f;
        public int tierBurst = 24;
        [Tooltip("카메라 앞 이 거리에서 생겨서 카메라 쪽으로 지나간다")]
        public float streakDistance = 26f;
        [Tooltip("화면 가운데(드래곤)를 비워 두는 반지름")]
        public float streakRadius = 9f;

        [Header("카메라 떨림")]
        public float maxShake = 0.12f;
        public float maxShakeRoll = 0.8f;
        public float shakeFrequency = 22f;
        public float tierKickShake = 0.35f;
        [Tooltip("이어지는 떨림(모아 쏘기 등)이 가장 셀 때의 흔들림")]
        public float maxRumbleShake = 0.16f;
        public float maxRumbleRoll = 1.2f;

        [Header("시야각 펀치")]
        public float tierFovPunch = 7f;
        public float punchDecay = 4f;

        [Header("날개 끝 비행운")]
        public bool contrails = true;
        [Tooltip("연출 세기(0~1)가 이 값을 넘으면 비행운이 나온다")]
        public float contrailFrom = 0.45f;
        public float contrailTime = 0.35f;
        public float contrailWidth = 0.12f;

        /// <summary>지금 연출 세기 (0 = 보통, 1 = 최고 속도)</summary>
        public float Intensity { get; private set; }
        /// <summary>지금까지 넘은 속도 단계 수 (이번 비행 중 '펑' 횟수)</summary>
        public int TierHits { get; private set; }
        /// <summary>지금 속도로 도달해 있는 단계 (0 = 아직 아무 단계도 아님)</summary>
        public int CurrentTier { get; private set; }

        public ParticleSystem Streaks => _streaks;
        public TrailRenderer LeftContrail => _trailL;
        public TrailRenderer RightContrail => _trailR;

        FollowCamera _follow;
        ParticleSystem _streaks;
        TrailRenderer _trailL;
        TrailRenderer _trailR;
        TrailRenderer _trailL2, _trailR2; // 두 쌍의 날개일 때 둘째 쌍 끝 (R-365)
        DragonVisual _visual;
        float _kick;
        float _punch;
        float _seed;
        // 바람 고리 등으로 확 빨라진 순간: 한동안 연출 세기를 끌어올리고 시야각을 넓게 유지한다
        float _surge;
        float _surgeLeft;
        float _surgeTime = 1f;

        [Header("가속 연출 (바람 고리 등)")]
        [Tooltip("가속 연출 동안 넓게 유지하는 시야각 (deg)")]
        public float surgeFov = 9f;
        [Tooltip("가속 연출이 끝날 때 풀리는 시간 (초)")]
        public float surgeFade = 0.6f;

        /// <summary>지금 가속 연출 세기 0~1 (끝나갈수록 줄어든다)</summary>
        public float SurgeLevel => _surgeLeft <= 0f ? 0f : _surge * Mathf.Clamp01(_surgeLeft / Mathf.Max(0.01f, surgeFade));
        /// <summary>지금까지 가속 연출이 터진 횟수 (테스트용)</summary>
        public int Surges { get; private set; }

        /// <summary>
        /// 확 빨라진 순간의 연출: 시야각이 '펑' 넓어지고 카메라가 툭 튀고 바람 줄기가 쏟아진 뒤,
        /// duration 동안 속도와 상관없이 연출 세기(바람 줄기·떨림·비행운)를 strength 이상으로 유지한다.
        /// </summary>
        public void Surge(float strength, float duration)
        {
            strength = Mathf.Clamp01(strength);
            if (strength <= 0f || duration <= 0f) return;
            Surges++;
            _surge = Mathf.Max(SurgeLevel, strength);
            _surgeLeft = Mathf.Max(_surgeLeft, duration);
            _surgeTime = duration;
            _kick = Mathf.Max(_kick, tierKickShake * strength);
            _punch = Mathf.Max(_punch, tierFovPunch * strength);
            if (_streaks) _streaks.Emit(Mathf.RoundToInt(tierBurst * 1.5f * strength));
        }
        /// <summary>
        /// 이어지는 떨림 (0~1): 부르는 동안만 유지되고, 부르지 않으면 금방 가라앉는다.
        /// 모아 쏘기처럼 힘을 모으는 동안 매 프레임 부른다
        /// </summary>
        public void Rumble(float level)
        {
            _rumbleGoal = Mathf.Max(_rumbleGoal, Mathf.Clamp01(level));
        }

        /// <summary>지금 이어지는 떨림 세기 (테스트·디버그용)</summary>
        public float RumbleLevel => _rumble;
        float _rumble, _rumbleGoal;

        /// <summary>폭발·발사 반동: 카메라가 툭 흔들리고(shake) 시야각이 fov도만큼 튄 뒤 가라앉는다</summary>
        public void Kick(float shake, float fov)
        {
            _kick = Mathf.Max(_kick, Mathf.Max(0f, shake));
            _punch = Mathf.Max(_punch, Mathf.Max(0f, fov));
        }

        [Header("코브라")]
        [Tooltip("코브라를 거는 순간 카메라가 툭 튀는 세기")]
        public float cobraKick = 0.32f;
        [Tooltip("코브라로 버티는 동안 이어지는 떨림 (0~1)")]
        public float cobraRumble = 0.55f;
        [Tooltip("놓고 기수가 넘어가는 순간 시야각이 튀는 정도 (deg)")]
        public float cobraRecoverFov = 4f;
        [Tooltip("쿨빗으로 넘어가는 순간 카메라가 툭 튀는 세기")]
        public float kulbitKick = 0.4f;
        bool _wasCobra, _wasRecovering, _wasKulbit;

        /// <summary>
        /// 코브라: 거는 순간 툭(패드도 한 번 울림), 버티는 동안 세운 몸에 부딪는 바람으로 계속 떨리고,
        /// 놓고 기수가 넘어가는 순간 시야각이 살짝 벌어지며 다시 내달린다
        /// </summary>
        void StepCobra(DragonFlightController dragon, bool flying)
        {
            var m = flying ? dragon.Model : null;
            bool cobra = m != null && m.InCobra;
            bool recovering = cobra && m.CobraRecover > 0f;
            if (cobra && !_wasCobra)
            {
                Kick(cobraKick, 0f);
                DragonRecipe.Core.Haptics.Pulse(0.55f);
            }
            if (cobra && !recovering)
                Rumble(cobraRumble * Mathf.Clamp01(m.PoseAngle / 90f));
            // 쿨빗: 넘어가는 순간 한 번 더 툭(패드는 세게), 도는 동안은 버틸 때보다 조금 더 떨린다
            bool kulbit = cobra && m.InKulbit;
            if (kulbit && !_wasKulbit)
            {
                Kick(kulbitKick, 0f);
                DragonRecipe.Core.Haptics.Pulse(0.7f);
            }
            if (kulbit) Rumble(cobraRumble * 1.2f);
            _wasKulbit = kulbit;
            if (recovering && !_wasRecovering)
            {
                Kick(cobraKick * 0.5f, cobraRecoverFov);
                DragonRecipe.Core.Haptics.Pulse(0.35f);
            }
            _wasCobra = cobra;
            _wasRecovering = recovering;
        }

        static Material _mat;

        void Awake()
        {
            _follow = GetComponent<FollowCamera>();
            _seed = Random.value * 100f;
            if (windStreaks) _streaks = BuildStreaks();
        }

        void Update()
        {
            var dragon = _follow ? _follow.target : null;
            bool flying = dragon && dragon.IsFlying && dragon.Model != null;
            float speed = flying ? dragon.Model.Velocity.magnitude : 0f;
            float top = flying ? OwnTopSpeed(dragon.Model.Params) : 0f;
            float dt = Time.deltaTime;

            // 제 최고 속도로 낼 수 있는 만큼만 세진다 (해츨링은 내리꽂아도 약한 연출까지만)
            float felt = needOwnTopSpeed ? Mathf.Min(speed, top) : speed;
            float goal = Mathf.Clamp01(Mathf.InverseLerp(startSpeed, fullSpeed, felt));
            // 올라갈 때는 빠르게, 내려갈 때는 천천히 풀린다
            float rate = goal > Intensity ? 6f : 2.5f;
            Intensity = Mathf.MoveTowards(Intensity, goal, rate * dt);
            if (!flying)
            {
                Intensity = 0f;
                _surgeLeft = 0f;
            }
            else if (_surgeLeft > 0f)
            {
                _surgeLeft = Mathf.Max(0f, _surgeLeft - dt);
                Intensity = Mathf.Max(Intensity, SurgeLevel);
            }

            StepCobra(dragon, flying);
            UpdateTiers(speed, top, flying);
            UpdateStreaks();
            UpdateShake(dt);
            UpdateContrails(dragon, flying);
        }

        /// <summary>끝까지 내리꽂을 때의 최고 속도 (드레이크도 내리꽂으면 소닉붐에 닿는다)</summary>
        public static float OwnTopSpeed(FlightParams p) => p.maxSpeed + Mathf.Max(0f, p.diveMaxSpeedBonus);

        /// <summary>이 드래곤이 들 수 있는 단계 수 (제 최고 속도 기준)</summary>
        public int ReachableTiers(float ownTopSpeed)
        {
            if (!needOwnTopSpeed) return tierSpeeds.Length;
            int n = 0;
            while (n < tierSpeeds.Length && ownTopSpeed >= tierSpeeds[n]) n++;
            return n;
        }

        void UpdateTiers(float speed, float ownTopSpeed, bool flying)
        {
            if (!flying)
            {
                CurrentTier = 0;
                return;
            }
            // 떨어질 때: 단계 속도보다 충분히 느려지면 그 단계를 다시 열어 둔다
            while (CurrentTier > 0 && speed < tierSpeeds[CurrentTier - 1] - tierHysteresis)
                CurrentTier--;
            // 올라갈 때: 넘은 단계마다 '펑'
            int reachable = ReachableTiers(ownTopSpeed);
            while (CurrentTier < reachable && speed >= tierSpeeds[CurrentTier])
            {
                CurrentTier++;
                TierHits++;
                float strength = (float)CurrentTier / Mathf.Max(1, tierSpeeds.Length);
                _kick = Mathf.Max(_kick, tierKickShake * Mathf.Lerp(0.6f, 1f, strength));
                _punch = Mathf.Max(_punch, tierFovPunch * Mathf.Lerp(0.6f, 1f, strength));
                if (_streaks) _streaks.Emit(Mathf.RoundToInt(tierBurst * Mathf.Lerp(0.6f, 1f, strength)));
            }
        }

        void UpdateStreaks()
        {
            if (!_streaks) return;
            var em = _streaks.emission;
            em.rateOverTime = maxStreakRate * Intensity * Intensity;
            var main = _streaks.main;
            main.startColor = new Color(1f, 1f, 1f, Mathf.Lerp(0.2f, 0.55f, Intensity));
            var r = _streaks.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = Mathf.Lerp(0.04f, 0.1f, Intensity);
        }

        void UpdateShake(float dt)
        {
            float t = Time.time * shakeFrequency + _seed;
            float n1 = Mathf.PerlinNoise(t, 0.3f) * 2f - 1f;
            float n2 = Mathf.PerlinNoise(0.7f, t) * 2f - 1f;
            float n3 = Mathf.PerlinNoise(t * 0.6f, t * 0.6f + 5f) * 2f - 1f;
            // 이어지는 떨림: 올라갈 때 빠르게, 손을 떼면 금방 가라앉는다. 더 잘게(빠르게) 떤다
            _rumble = Mathf.MoveTowards(_rumble, _rumbleGoal, dt * (_rumbleGoal > _rumble ? 6f : 10f));
            _rumbleGoal = 0f;
            float tr = Time.time * shakeFrequency * 1.6f + _seed * 2f;
            float r1 = Mathf.PerlinNoise(tr, 1.7f) * 2f - 1f;
            float r2 = Mathf.PerlinNoise(3.1f, tr) * 2f - 1f;
            float rumble = _rumble * _rumble;
            float amp = maxShake * Intensity * Intensity + _kick;
            _follow.ShakeOffset = new Vector3(n1, n2, 0f) * amp + new Vector3(r1, r2, 0f) * (maxRumbleShake * rumble);
            _follow.ShakeRoll = n3 * (maxShakeRoll * Intensity * Intensity + _kick * 4f) + r1 * (maxRumbleRoll * rumble);
            _follow.ExtraFov = _punch + surgeFov * SurgeLevel;

            _kick = Mathf.MoveTowards(_kick, 0f, dt * 1.5f);
            _punch = Mathf.Lerp(_punch, 0f, 1f - Mathf.Exp(-punchDecay * dt));
            if (_punch < 0.01f) _punch = 0f;
        }

        void UpdateContrails(DragonFlightController dragon, bool flying)
        {
            if (!contrails || !dragon) return;
            if (!_visual) _visual = dragon.GetComponent<DragonVisual>();
            if (!_visual) return;
            if (!_trailL && _visual.leftWing) _trailL = BuildTrail(_visual.leftWing, "ContrailL");
            if (!_trailR && _visual.rightWing) _trailR = BuildTrail(_visual.rightWing, "ContrailR");
            // 둘째 쌍 날개(두 쌍의 날개 업그레이드)도 끝에서 비행운이 나온다 (R-365)
            if (!_trailL2 && _visual.leftWing && _visual.leftWing.parent)
            {
                var w = _visual.leftWing.parent.Find(DragonRecipe.Flight.RearWings.LeftName);
                if (w) _trailL2 = BuildTrail(w, "ContrailL2", _visual.leftWing);
            }
            if (!_trailR2 && _visual.rightWing && _visual.rightWing.parent)
            {
                var w = _visual.rightWing.parent.Find(DragonRecipe.Flight.RearWings.RightName);
                if (w) _trailR2 = BuildTrail(w, "ContrailR2", _visual.rightWing);
            }

            float k = Mathf.InverseLerp(contrailFrom, 1f, Intensity);
            bool on = flying && Intensity > contrailFrom;
            float scale = Mathf.Max(0.1f, dragon.transform.localScale.x);
            foreach (var trail in new[] { _trailL, _trailR, _trailL2, _trailR2 })
            {
                if (!trail) continue;
                trail.emitting = on;
                trail.widthMultiplier = contrailWidth * scale * Mathf.Lerp(0.5f, 1f, k);
                trail.time = contrailTime * Mathf.Lerp(0.5f, 1f, k);
                trail.startColor = new Color(1f, 1f, 1f, 0.55f * Mathf.Max(0.3f, k));
                if (!flying) trail.Clear();
            }
        }

        static Material Mat
        {
            get
            {
                if (_mat) return _mat;
                var shader = Shader.Find("Sprites/Default");
                if (!shader) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
                _mat = new Material(shader) { name = "SpeedJuice" };
                return _mat;
            }
        }

        /// <param name="like">둘째 쌍 날개처럼 끝 뼈가 없는 복제 날개면, 본뜬 앞날개: 그 끝 자리를 같은 날개 공간에 둔다</param>
        TrailRenderer BuildTrail(Transform wing, string name, Transform like = null)
        {
            // 날개 끝 (없으면 날개 자체)
            var tip = wing.Find("Tip") ?? wing;
            var go = new GameObject(name);
            go.transform.SetParent(tip, false);
            if (tip == wing && like)
            {
                var likeTip = like.Find("Tip");
                if (likeTip) go.transform.localPosition = like.InverseTransformPoint(likeTip.position);
            }
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Mat;
            trail.time = contrailTime;
            trail.minVertexDistance = 0.3f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.startColor = new Color(1f, 1f, 1f, 0.55f);
            trail.endColor = new Color(1f, 1f, 1f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
        }

        ParticleSystem BuildStreaks()
        {
            var go = new GameObject("WindStreaks");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, streakDistance);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // 카메라 쪽으로 날아온다

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.55f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(42f, 58f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.maxParticles = 160;
            main.scalingMode = ParticleSystemScalingMode.Local;

            var em = ps.emission;
            em.rateOverTime = 0f;

            // 가장자리 고리에서만 생겨 화면 가운데(드래곤)는 비워 둔다
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 4f;
            shape.radius = streakRadius;
            shape.radiusThickness = 0.35f;
            shape.arc = 360f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 2f;
            r.sharedMaterial = Mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            ps.Play();
            return ps;
        }
    }
}
