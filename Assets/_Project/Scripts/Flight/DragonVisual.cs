using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>프리미티브 드래곤의 날개 애니메이션 (날갯짓 / 활공 / 접기 / 헤엄).</summary>
    public class DragonVisual : MonoBehaviour
    {
        public DragonFlightController controller;
        public Transform leftWing;
        public Transform rightWing;
        public Transform tail;
        [Tooltip("달리기 흔들림/웅크리기에 쓰는 몸통 (비우면 자식 'Model')")]
        public Transform body;

        [Header("각도 (deg, + = 위로)")]
        public float glideAngle = 5f;
        public float foldedAngle = 70f;
        public float flapUpAngle = 55f;
        public float flapDownAngle = -40f;
        public float flapDuration = 1.3f;
        [Tooltip("앉아 있을 때 날개 뿌리 각도 (부드러운 날개가 접혀 등에 붙을 때)")]
        public float sitWingAngle = 0f;

        [Header("헤엄")]
        [Tooltip("물속에서 몸통을 좌우로 굽히는 폭 (deg)")]
        public float swimBodyWag = 12f;
        [Tooltip("물속에서 꼬리를 좌우로 흔드는 폭 (deg)")]
        public float swimTailWag = 40f;
        [Tooltip("물에 뛰어드는 순간 날개를 바짝 접고 있는 시간 (초)")]
        public float plungeTime = 0.45f;

        float _flapT = 1f;
        float _flapStrength = 1f;
        float _beatDuration;
        float _beatStartAngle;
        float _flightBob;
        float _wingVel; // 날개 각속도 (도/초, + = 아래로)
        float _strokeSplit; // 0 = 어깨로만 퍼덕임, 1 = 어깨·팔꿈치로 나눔
        float _current;
        float _wingSweep;
        internal static bool HasAdultForm => DragonRecipe.Care.DragonCare.IsLoaded
            && DragonRecipe.Care.DragonCare.State.stage == GrowthStage.Adult
            && DragonRecipe.Care.DragonCare.State.form != DragonRecipe.Care.DragonForm.None;
        internal static bool UsesOpenGlide => HasAdultForm || (DragonRecipe.Care.DragonCare.IsLoaded
            && DragonRecipe.Care.DragonCare.State.stage == GrowthStage.Juvenile);
        Vector3 _bodyBase;
        float _crouch;
        float _chew;
        float _swim;      // 0 = 공중, 1 = 물속 (자세가 부드럽게 바뀜)
        float _swimPhase;
        float _plunge;    // 뛰어든 뒤 남은 시간
        float _kick;      // 물속 날갯짓 = 꼬리를 세게 한 번 차기 (1 → 0)
        float _runPhase;  // 달리며 퍼덕이는 박자
        DragonSoftBody _soft; // 꼬리·날개가 휘는 뼈 (앉으면 날개를 접는다)
        float _prevWing;      // 지난 프레임 날개 각도 (날갯짓 빠르기 → 날개가 휘는 정도)
        float _tailSway;        // 꼬리 물결 박자
        internal float PettingJoy { get; set; }
        DragonPosture _posture; // 날 때 고개가 가는 쪽을 보고 꼬리·몸통이 선회를 따라 휜다
        float _land = 1f;     // 착지 충격으로 몸이 눌렸다 펴지는 진행 (0 → 1)
        float _landDepth;
        float _runPower;
        bool _running;
        bool _wasRunning;
        float _runOpen;       // 달리기 시작 후 날개를 펴며 퍼덕임으로 넘어간 정도 (0 → 1)
        float _runStartAngle; // 달리기를 시작한 순간의 날개 각도 (여기서 이어서 편다)
        float _runPowerEased; // 달리기 빠르기를 부드럽게 따라간 값 (탭할 때 날갯짓 폭이 툭 바뀌지 않게)
        float _runCenter;     // 달리며 퍼덕이는 날개의 가운데 각도 (두 쌍일 때 둘째 쌍은 이 각도를 축으로 반대로 친다)

        /// <summary>달리기 시작 후 접은 날개를 펴며 퍼덕임으로 넘어가는 시간 (초). 부드러운 날개가 펴지는 시간과 맞춘다</summary>
        public const float RunWingOpenTime = 0.45f;
        /// <summary>달리며 퍼덕일 때 내려치기를 올리기보다 빠르게 하는 정도 (0 = 같은 빠르기)</summary>
        public const float RunStrokeSkew = 0.35f;

        /// <summary>
        /// 달리며 퍼덕이는 날개의 모양 (-1 ~ 1, - = 들어 올림, + = 내려침). 박자 0에서 0으로 시작해 먼저 날개를 들고,
        /// 내려치기는 올리기보다 빠르다. 박자를 비틀어(φ = θ - k·sinθ) 만들기 때문에 꺾이는 곳 없이 매끄럽다
        /// </summary>
        public static float RunStroke(float phase) => -Mathf.Sin(phase - RunStrokeSkew * Mathf.Sin(phase));

        /// <summary>발 애니메이션(DragonLegs)이 쓰는 지금 자세</summary>
        public float RunPhase => _runPhase * 0.5f; // 들썩임 한 번 = 한 걸음 (대각선 짝 하나가 땅을 딛는다)
        public float RunPower => _runPower;
        public bool IsRunning => _running;
        public float CrouchAmount => _crouch;
        public float SwimWeight => _swim;
        public float SwimPhase => _swimPhase;
        public float Kick => _kick;
        public float BodyRestY => _bodyBase.y;

        Vector3 _appliedRaise; // 날개 뿌리 자리에 더해 둔 양 (등 투과 시안 4)
        RearWings _rear;       // 두 쌍의 날개 업그레이드의 뒷날개
        float _glideX;         // 두 쌍으로 활공할 때 위아래 쌍을 벌린 각도 (부드럽게)

        void Awake()
        {
            if (!body) body = transform.Find("Model");
            if (body) _bodyBase = body.localPosition;
            if (body)
            {
                _soft = body.GetComponent<DragonSoftBody>();
                if (!_soft) _soft = body.gameObject.AddComponent<DragonSoftBody>();
                if (!GetComponent<DragonLegs>()) gameObject.AddComponent<DragonLegs>();
                if (!GetComponent<DragonMorphs>()) gameObject.AddComponent<DragonMorphs>().model = body; // 몸 변화 (R-326)
                _posture = GetComponent<DragonPosture>();
                if (!_posture) _posture = gameObject.AddComponent<DragonPosture>();
                if (!_posture.controller) _posture.controller = controller;
                var spine = GetComponent<DragonSpine>();
                if (!spine) spine = gameObject.AddComponent<DragonSpine>();
                if (!spine.controller) spine.controller = controller;
                if (!spine.posture) spine.posture = _posture;
                if (!spine.visual) spine.visual = this;
            }
        }

        void OnEnable()
        {
            if (!controller) return;
            controller.Flapped += OnFlapped;
            controller.HoverBeat += OnHoverBeat;
            controller.Launched += OnLaunched;
            controller.Splashed += OnSplashed;
            controller.TouchedGround += OnTouchedGround;
        }

        void OnDisable()
        {
            if (!controller) return;
            controller.Flapped -= OnFlapped;
            controller.HoverBeat -= OnHoverBeat;
            controller.Launched -= OnLaunched;
            controller.Splashed -= OnSplashed;
            controller.TouchedGround -= OnTouchedGround;
        }

        /// <summary>땅에 닿는 순간 몸이 쿵 눌렸다가 펴진다 (다리는 벌려서 받아 낸다)</summary>
        void OnTouchedGround(Vector3 at, Vector3 normal, float strength)
        {
            _land = 0f;
            _landDepth = Mathf.Lerp(0.08f, 0.28f, Mathf.Clamp01(strength));
        }

        void OnSplashed(Vector3 at, bool entering, float strength)
        {
            if (entering)
            {
                _plunge = plungeTime; // 날개를 접고 쏙 들어간다
                return;
            }
            // 물 밖으로 나오며 날개를 크게 한 번 털어 낸다
            BeginBeat(flapDuration);
            _flapStrength = 1.3f;
        }

        void OnLaunched(LaunchPlan plan)
        {
            BeginBeat(flapDuration);
            // 높이 뛸수록 크게 내려친다. 모두 완벽이면 가장 크게
            var p = controller ? controller.Model?.Params : null;
            _flapStrength = p != null && RunUpModel.IsAllPerfect(plan, p) ? 1.8f
                : plan.grade == LaunchGrade.Perfect ? 1.5f
                : plan.grade == LaunchGrade.Stumble ? 0.4f
                : Mathf.Lerp(0.8f, 1.3f, plan.height);
        }

        /// <summary>정지 비행: 제자리에서 쉬지 않고 날갯짓한다</summary>
        void OnHoverBeat()
        {
            BeginBeat(Mathf.Min(flapDuration, Mathf.Max(0.2f, controller.Model.Params.idealFlapInterval * 0.7f)));
            _flapStrength = 0.9f;
        }

        void OnFlapped(FlapOutcome outcome)
        {
            if (controller && controller.IsUnderwater)
            {
                // 물속: 날개는 접은 채, 몸과 꼬리를 크게 휘둘러 차고 나간다
                if (outcome != FlapOutcome.Failed) _kick = 1f;
                return;
            }
            BeginBeat(flapDuration);
            if (outcome == FlapOutcome.Failed)
            {
                _flapStrength = 0.25f; // 힘없는 날갯짓
                return;
            }
            _flapStrength = outcome == FlapOutcome.Perfect ? 1.2f : 1f;
        }

        void BeginBeat(float duration)
        {
            _beatStartAngle = _current;
            _beatDuration = Mathf.Max(0.01f, duration);
            _flapT = 0f;
            _springAngle = _current;
            _springVel = _wingVel;
        }

        /// <summary>날갯짓 뒤 활공으로 이어지는 방식 (시안 비교용, R-315)</summary>
        public enum FlapSettle
        {
            /// <summary>지금: 네 구간을 따로 이어 붙임 (구간마다 멈칫)</summary>
            Stepped,
            /// <summary>시안 1: 내려친 뒤 한 번의 매끄러운 곡선으로 활공 자세까지</summary>
            Curve,
            /// <summary>시안 2: 목표 자세를 스프링으로 따라감 (관성으로 살짝 넘쳤다가 자리 잡음)</summary>
            Spring,
            /// <summary>시안 3: 내려친 반동이 잔물결처럼 줄어들며 활공 흔들림으로 이어짐</summary>
            Ripple,
        }

        public static FlapSettle Settle = FlapSettle.Curve;

        // 스프링 시안의 날개 각도·각속도
        float _springAngle, _springVel;

        /// <summary>활공할 때 쉬는 날개 각도 (성체는 수평)</summary>
        float GlideRest => UsesOpenGlide ? 0f : glideAngle;

        /// <summary>제동할 때 날개를 치켜드는 각도·앞으로 내미는 각도 (deg)</summary>
        public const float BrakeWingLift = 18f, BrakeWingSweep = 13f;
        /// <summary>코브라: 움츠리는 시간, 펼치는 시간 (초, 기동 시작부터)</summary>
        public const float CobraTuckTime = 0.09f, CobraSpreadTime = 0.24f;
        /// <summary>코브라로 세운 몸 앞에서 날개를 치켜드는 각도·앞으로 내미는 각도 (deg)</summary>
        public const float CobraWingLift = 40f, CobraWingSweep = 30f;
        /// <summary>쿨빗으로 넘어가는 동안 더 치켜드는 각도·더 내미는 각도</summary>
        public const float KulbitWingLift = 14f, KulbitWingSweep = 12f;

        /// <summary>
        /// 코브라 날개 (제동 자세에서 이어진다): 움츠림 → 앞위로 홱 펼침 → 버티며 떨림 → 크게 내려쳐 돌아옴.
        /// sweep = 날개를 앞으로 내민 각도, shudder = 몸 떨림, stroke = 내려치는 중 (팔꿈치가 같이 접힌다)
        /// </summary>
        float CobraWing(FlightModel m, out float sweep, out float shudder, out bool stroke)
        {
            float rest = GlideRest, t = m.CobraTime, back = m.CobraRecover;
            float hold = rest + CobraWingLift;
            stroke = false;
            // 버티는 동안의 떨림은 펼친 뒤 서서히 커지고, 놓으면 내려치기 첫머리에서 잦아든다 (각도가 튀지 않게)
            float settle = Mathf.SmoothStep(0f, 1f, (t - CobraSpreadTime) / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, back / 0.25f));
            float flutter = (Mathf.Sin(Time.time * 27f) * 3.2f + Mathf.Sin(Time.time * 6.3f) * 2.4f) * settle;
            float sway = Mathf.Sin(Time.time * 4.1f) * 3f * settle;
            if (back > 0f)
            {
                // 놓음: 치켜든 날개를 끝까지 내려쳤다가 활공 자리로 되돌린다 (몸이 앞으로 넘어가는 힘)
                float down = Mathf.Lerp(flapDownAngle, rest, 0.15f);
                float angle = back < 0.55f
                    ? Mathf.Lerp(hold + flutter, down, EaseIn(back / 0.55f))
                    : Mathf.Lerp(down, rest, Mathf.SmoothStep(0f, 1f, (back - 0.55f) / 0.45f));
                sweep = Mathf.Lerp(CobraWingSweep + sway, 0f, Mathf.SmoothStep(0f, 1f, back / 0.6f));
                shudder = 0f;
                stroke = back < 0.8f;
                return angle;
            }
            if (t < CobraTuckTime)
            {
                // 움츠림: 제동하던 날개를 잠깐 아래로 당겨 힘을 모은다
                float k = Mathf.SmoothStep(0f, 1f, t / CobraTuckTime);
                sweep = Mathf.Lerp(BrakeWingSweep, 4f, k);
                shudder = -0.04f * k;
                return Mathf.Lerp(rest + BrakeWingLift, rest - 12f, k);
            }
            if (t < CobraSpreadTime)
            {
                // 펼침: 앞위로 홱 (조금 넘쳤다가 자리 잡는다)
                float k = (t - CobraTuckTime) / (CobraSpreadTime - CobraTuckTime);
                float over = Mathf.Sin(k * Mathf.PI) * 0.18f;
                sweep = Mathf.Lerp(4f, CobraWingSweep, EaseOut(k)) * (1f + over);
                shudder = 0.05f * EaseOut(k);
                return Mathf.Lerp(rest - 12f, hold, EaseOut(k)) + over * CobraWingLift * 0.6f;
            }
            if (m.InKulbit)
            {
                // 쿨빗: 펼친 날개를 더 치켜들고 앞으로 감싸 공기를 퍼 올리며 넘어간다 (끝나면 그대로 내려치기로 이어진다)
                float arc = Mathf.Sin(Mathf.PI * m.KulbitProgress);
                sweep = CobraWingSweep + KulbitWingSweep * arc + sway;
                shudder = 0.03f * arc;
                return hold + KulbitWingLift * arc + flutter * (1f - 0.6f * arc);
            }
            // 버팀: 세운 몸에 부딪는 바람으로 날개막이 거세게 떨린다 (느린 일렁임 + 빠른 떨림)
            sweep = CobraWingSweep + sway;
            shudder = 0.05f * (1f - settle) + Mathf.Sin(Time.time * 23f) * 0.025f * settle;
            return hold + flutter;
        }

        static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }
        static float EaseIn(float x) { x = Mathf.Clamp01(x); return x * x; }

        float SettleWingAngle(float t, float dt)
        {
            float strength = Mathf.Min(_flapStrength, 1.3f);
            float high = -51f * strength;
            float low = 52f * strength;
            float rest = GlideRest;
            switch (Settle)
            {
                case FlapSettle.Curve:
                {
                    if (t < 0.25f) return Mathf.SmoothStep(_beatStartAngle, high, t / 0.25f);
                    if (t < 0.46f) return Mathf.SmoothStep(high, low, (t - 0.25f) / 0.21f);
                    // 바닥에서 멈칫하지 않고 한 번에: 처음엔 빠르게, 활공 자세에 가까울수록 천천히
                    float u = Mathf.Clamp01((t - 0.46f) / 0.54f);
                    float e = u * u * u * (u * (u * 6f - 15f) + 10f); // 양 끝 가속도까지 0
                    return Mathf.Lerp(low, rest, e);
                }
                case FlapSettle.Spring:
                {
                    // 목표만 바꾸고 각도는 스프링이 따라간다 (끊기는 곳이 생기지 않음)
                    float goal = t < 0.22f ? high * 1.12f : t < 0.42f ? low * 1.12f : rest;
                    const float w = 17f, zeta = 0.62f;
                    return SpringStep(goal, dt, w, zeta);
                }
                case FlapSettle.Ripple:
                {
                    if (t < 0.25f) return Mathf.SmoothStep(_beatStartAngle, high, t / 0.25f);
                    if (t < 0.46f) return Mathf.SmoothStep(high, low, (t - 0.25f) / 0.21f);
                    // 내려친 반동: 줄어드는 물결 (시작 속도 0 → 바닥에서 끊기지 않음), 끝은 활공 자세
                    float s = (t - 0.46f) * _beatDuration;
                    const float k = 4.2f, om = 2f * Mathf.PI * 1.35f;
                    float wave = Mathf.Exp(-k * s) * (Mathf.Cos(om * s) + k / om * Mathf.Sin(om * s));
                    float fade = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.85f, 1f, t)); // 마지막에 정확히 활공 자세로
                    return rest + (low - rest) * wave * fade;
                }
                default:
                    return ClimbWingAngle(t);
            }
        }

        float SpringStep(float goal, float dt, float w, float zeta)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                _springVel += (w * w * (goal - _springAngle) - 2f * zeta * w * _springVel) * h;
                _springAngle += _springVel * h;
            }
            return _springAngle;
        }

        float ClimbWingAngle(float t)
        {
            // 두 날개 피벗의 회전 방향 때문에 음수일 때 날개가 올라간다.
            float strength = Mathf.Min(_flapStrength, 1.3f);
            float high = -51f * strength;
            float low = 52f * strength;
            if (t < 0.25f) return Mathf.SmoothStep(_beatStartAngle, high, t / 0.25f);
            if (t < 0.46f) return Mathf.SmoothStep(high, low, (t - 0.25f) / 0.21f);
            if (t < 0.62f) return Mathf.SmoothStep(low, 38f * strength, (t - 0.46f) / 0.16f);
            return Mathf.SmoothStep(38f * strength, glideAngle, (t - 0.62f) / 0.38f);
        }

        void Update()
        {
            float target;
            bool flying = controller && controller.IsFlying;
            bool swimming = flying && controller.IsUnderwater;
            _swim = Mathf.MoveTowards(_swim, swimming ? 1f : 0f, 4f * Time.deltaTime);
            _plunge = swimming ? Mathf.Max(0f, _plunge - Time.deltaTime) : 0f;
            _kick = Mathf.Max(0f, _kick - Time.deltaTime * 1.8f);
            if (swimming && controller.Model != null)
                _swimPhase += Time.deltaTime * (Mathf.Lerp(5f, 9f, Mathf.Clamp01(controller.Model.Speed / (WaterRules.SwimSpeed * 1.5f))) + _kick * 8f);
            var run = !flying && controller ? controller.RunUp : null;
            var p = controller ? controller.Model?.Params : null;
            float bob = 0f;
            float flightBobTarget = 0f;
            float crouchTarget = 0f;
            _running = false;
            _runPower = 0f;
            bool sitting = false;
            bool openGlide = false;
            bool flapping = false;
            float glideBlend = 1f; // 활공 자세(날개 뒤로 젖힘)로 넘어간 정도
            float brakeSweep = 0f; // 제동: 날개를 앞으로 내미는 각도
            if (run != null && p != null && run.IsCrouching)
            {
                // 웅크릴수록 몸을 낮추고 날개를 치켜든다. 끝까지 웅크리면 부르르 떨림
                float d = run.CrouchDepth(p);
                crouchTarget = d;
                target = _soft && _soft.HasWings ? sitWingAngle + 8f * d : Mathf.Lerp(foldedAngle, flapUpAngle + 15f, d);
                if (d >= 1f) target += Mathf.Sin(Time.time * 60f) * 4f;
            }
            else if (run != null && p != null && run.Started)
            {
                // 달리기: 빠를수록 크게 들썩이고, 날개를 펴서 위아래로 퍼덕인다 (빨라질수록 크고 빠르게)
                float f = run.PowerFraction(p);
                float dt = Time.deltaTime;
                if (!_wasRunning)
                {
                    // 막 달리기 시작: 지금 날개 자리에서 이어서 펴고, 날갯짓은 들어 올리는 쪽부터 시작한다
                    _runOpen = 0f;
                    _runStartAngle = _current;
                    _runPhase = 0f;
                    _runPowerEased = f;
                }
                _running = true;
                _runPower = f;
                _runPowerEased = Mathf.Lerp(_runPowerEased, f, 1f - Mathf.Exp(-5f * dt));
                float pw = _runPowerEased;
                _runOpen = Mathf.MoveTowards(_runOpen, 1f, dt / RunWingOpenTime);
                float open = _runOpen * _runOpen * _runOpen * (_runOpen * (_runOpen * 6f - 15f) + 10f); // 양 끝이 부드러운 곡선
                // 펴는 동안은 박자도 천천히 시작해 점점 빨라진다
                _runPhase += dt * Mathf.Lerp(7f, 15f, pw) * Mathf.Lerp(0.55f, 1f, open);
                bob = Mathf.Abs(Mathf.Sin(_runPhase * 0.5f)) * 0.18f * f;
                float s = RunStroke(_runPhase);
                float center = glideAngle + 10f;
                // 올리는 쪽·내리치는 쪽 폭을 박자에 따라 이어 붙여 가운데에서 꺾이지 않게 한다
                float amp = Mathf.Lerp(center - flapDownAngle, flapUpAngle - center, (s + 1f) * 0.5f) * Mathf.Lerp(0.4f, 0.85f, pw);
                float beat = center + s * amp;
                // 막 달리기 시작할 때는 앉아 있던 날개 자리에서 이어서 펴며 퍼덕이기 시작한다
                _runCenter = Mathf.Lerp(_runStartAngle, center, open);
                target = Mathf.Lerp(_runStartAngle, beat, open);
            }
            else if (!flying)
            {
                // 앉아 있음: 휘는 날개가 있으면 어깨·팔꿈치에서 접어 등에 붙인다
                sitting = true;
                target = _soft && _soft.HasWings ? sitWingAngle : foldedAngle;
            }
            else if (_plunge > 0f)
            {
                target = foldedAngle + 10f; // 뛰어드는 중: 날개를 등 뒤로 바짝
            }
            else if (swimming)
            {
                // 헤엄: 날개를 몸에 바짝 붙이고 물고기처럼 몸과 꼬리로 나아간다
                target = foldedAngle + Mathf.Sin(_swimPhase * 2f) * 3f;
            }
            else if (controller.Model != null && controller.Model.InCobra)
            {
                // 코브라: 제동하던 날개를 한 번 아래로 움츠렸다가 앞위로 홱 펼쳐 세운 몸 앞에서 공기를 움켜쥐고,
                // 버티는 동안은 바람에 날개막이 거세게 떨리며, 놓으면 크게 한 번 내려쳐 몸을 앞으로 되돌린다
                target = CobraWing(controller.Model, out brakeSweep, out float shudder, out bool stroke);
                flightBobTarget = shudder;
                flapping = stroke;
                _flapT = 1f; // 코브라가 끝나도 끊겼던 날갯짓이 다시 이어지지 않게
                _current = target; // 움츠림·펼침·내려치기는 박자가 빨라 바로 반영한다
            }
            else if (_flapT < 1f)
            {
                _flapT = Mathf.Min(1f, _flapT + Time.deltaTime / _beatDuration);
                target = SettleWingAngle(_flapT, Time.deltaTime);
                flapping = true;
                openGlide = UsesOpenGlide;
                // 지금 방식: 날갯짓이 다 끝나야 날개를 뒤로 젖힌다. 시안: 내려친 뒤부터 서서히 젖혀 활공으로 넘어간다
                // 성체 날개는 젖히지 않으면(0°) 안쪽 막이 척추 너머까지 덮는다. 등 투과 시안은 퍼덕이는 동안에도 활공 때처럼 젖혀 둔다
                glideBlend = DragonSoftBody.RootStyle != DragonSoftBody.WingRootStyle.Swing ? 1f
                    : Settle == FlapSettle.Stepped ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, _flapT));
                flightBobTarget = (target - glideAngle) * 0.008f;
                _current = target; // 날갯짓은 즉시 반영
            }
            else if (controller.Model != null && controller.Model.Braking)
            {
                // 제동: 날개를 치켜들고 앞으로 펼쳐 공기를 받는다. 바람에 날개막이 떨린다
                target = GlideRest + BrakeWingLift + Mathf.Sin(Time.time * 21f) * 1.8f;
                brakeSweep = BrakeWingSweep;
                flightBobTarget = Mathf.Sin(Time.time * 9f) * 0.016f;
            }
            else if (controller.Model != null && controller.Model.IsBoosting)
            {
                target = Mathf.Lerp(glideAngle, foldedAngle, 0.4f); // 추가 속도: 날개를 반쯤 접고 쏜살같이
            }
            else
            {
                openGlide = UsesOpenGlide;
                target = openGlide ? Mathf.Sin(Time.time * 3f) : glideAngle + Mathf.Sin(Time.time * 3f) * 3f; // 활공 중 살짝 흔들림
            }

            // 공중에서 먹는 중: 날개를 펴고 고개를 숙였다 들었다 (와구와구)
            bool eating = controller && controller.IsEating;
            if (eating) target = glideAngle + 10f;
            _flightBob = Mathf.Lerp(_flightBob, eating ? 0f : flightBobTarget, 1f - Mathf.Exp(-9f * Time.deltaTime));
            _chew = eating ? _chew + Time.deltaTime * 14f : 0f;

            if (Settle == FlapSettle.Spring && flying && !swimming && _plunge <= 0f)
            {
                // 스프링 시안: 날갯짓이 끝난 뒤에도 같은 스프링으로 활공 흔들림을 따라가 이음매가 없다
                _current = flapping ? target : SpringStep(target, Time.deltaTime, 12f, 0.9f);
            }
            else
            {
                // 달리며 퍼덕일 때는 이미 매끄러운 곡선이라 그대로 쓴다 (따라가며 늦어지면 날갯짓이 뭉개진다)
                _current = _running ? target : Mathf.Lerp(_current, target, 12f * Time.deltaTime);
                _springAngle = _current;
                _springVel = _wingVel;
            }
            _wasRunning = _running;
            _crouch = Mathf.Lerp(_crouch, crouchTarget, 15f * Time.deltaTime);
            _land = Mathf.Min(1f, _land + Time.deltaTime / 0.32f);
            float landDip = _land < 1f ? Mathf.Sin(_land * Mathf.PI) * _landDepth : 0f;
            if (body && controller)
            {
                body.localPosition = _bodyBase + Vector3.up * (bob + _flightBob - 0.35f * _crouch - landDip);
                // 헤엄: 몸을 물결치듯 좌우·위아래로 굽힌다
                // 물고기처럼: 몸통이 먼저 휘고 꼬리가 뒤따라 휘는 물결 (차고 나갈 때 더 크게)
                float wag = swimBodyWag * (1f + _kick) * _swim;
                var swimPose = Quaternion.Euler(Mathf.Sin(_swimPhase * 2f) * 2f * _swim - _flightBob * 10f, Mathf.Sin(_swimPhase) * wag, Mathf.Sin(_swimPhase) * wag * 0.3f);
                body.localRotation = eating ? Quaternion.Euler(12f + Mathf.Sin(_chew) * 10f, 0f, 0f)
                    : Quaternion.Slerp(body.localRotation, swimPose, 10f * Time.deltaTime);
            }
            bool gatheringWings = !flying && !_running;
            float sweep = openGlide && !eating ? -22f * glideBlend : 0f;
            if (!eating) sweep += brakeSweep;
            _wingSweep = Mathf.Lerp(_wingSweep, sweep, 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (_soft)
            {
                float restTarget = sitting ? 1f : 0f;
                _soft.restingTail = Mathf.MoveTowards(_soft.restingTail, restTarget,
                    (sitting ? .85f : 2.5f) * Time.deltaTime);
                _soft.wingFold = gatheringWings ? 1f : 0f;
                _soft.flapVelocity = Time.deltaTime > 0f ? (_prevWing - _current) / Time.deltaTime : 0f;
            }
            _wingVel = Time.deltaTime > 0f ? (_current - _prevWing) / Time.deltaTime : 0f;
            _prevWing = _current;
            // 날 때 어깨는 조금만 돌리고 나머지는 팔꿈치에서 꺾는다 (뿌리 막이 몸을 덜 지나감, 등 투과 시안 2·3, 또는 슬라이더)
            float shoulder = _current;
            // 어깨 몫은 WingFoldPose의 shoulderShare (인스펙터 슬라이더), 1이면 시안 설정에 따른다
            float share = _soft ? _soft.StrokeShoulderShare : 1f;
            // 달릴 때도 날 때처럼 팔꿈치가 날갯짓을 나눠 맡아 날개가 판처럼 통째로 돌지 않는다
            bool split = _soft && _soft.HasWings && share < 0.999f && ((flying && !swimming && _plunge <= 0f) || _running);
            _strokeSplit = Mathf.MoveTowards(_strokeSplit, split ? 1f : 0f, 4f * Time.deltaTime);
            if (_soft)
            {
                float rest = GlideRest;
                shoulder = rest + (_current - rest) * Mathf.Lerp(1f, share, _strokeSplit);
                _soft.elbowStroke = _current - shoulder;
                _soft.shoulderStroke = (flapping || _running) && !eating ? rest - shoulder : 0f;
                var model = controller ? controller.Model : null;
                bool banking = flying && !swimming && !controller.IsSkidding && model != null;
                _soft.UpdateTurnBalance(banking ? FlightModel.TurnFactor(model.Bank, model.Params.maxBank) : 0f,
                    banking, Time.deltaTime);
            }
            // 등 투과 시안 4: 어깨를 등 위로 올린다 (부드러운 날개가 있을 때만, 막 뿌리는 DragonSoftBody가 옆구리에 남김)
            // 모습이 바뀌면 다른 곳에서 날개 자리를 다시 정하므로, 지난번에 더한 만큼만 빼고 새로 더한다
            {
                var raise = _soft && _soft.HasWings ? DragonSoftBody.ShoulderRaise : Vector3.zero;
                if (raise != _appliedRaise)
                {
                    var delta = raise - _appliedRaise;
                    if (leftWing) leftWing.localPosition += delta;
                    if (rightWing) rightWing.localPosition += new Vector3(-delta.x, delta.y, delta.z);
                    _appliedRaise = raise;
                }
            }
            // 두 쌍의 날개로 활공할 때: 첫 쌍은 살짝 위로, 둘째 쌍은 살짝 아래로 벌려 앞에서 보면 얕은 X자 (날갯짓할 때는 줄어든다)
            bool twoPairs = _rear != null && _rear.Active && flying && !swimming;
            float glideX = twoPairs ? RearWings.GlideSpread * (1f - Mathf.Clamp01(Mathf.Abs(shoulder - GlideRest) / 20f)) : 0f;
            _glideX = Mathf.Lerp(_glideX, glideX, 1f - Mathf.Exp(-6f * Time.deltaTime));
            if (leftWing) leftWing.localRotation = Quaternion.Euler(0, -_wingSweep, shoulder + _glideX);
            if (rightWing) rightWing.localRotation = Quaternion.Euler(0, _wingSweep, -(shoulder + _glideX));
            if (body && leftWing && rightWing && Application.isPlaying)
            {
                _rear ??= new RearWings(body);
                // 달릴 때도 둘째 쌍은 첫 쌍과 엇갈려 친다: 달리며 퍼덕이는 가운데 각도(어깨 몫)를 축으로 뒤집는다
                float rest = GlideRest;
                float pivot = _running ? rest + (_runCenter - rest) * (_soft ? Mathf.Lerp(1f, share, _strokeSplit) : 1f) : rest;
                _rear.Update(leftWing, rightWing, tail, _wingSweep, shoulder, pivot, (flying && !swimming) || _running, Time.deltaTime, _glideX);
            }
            if (tail)
            {
                // 물속에서는 꼬리를 크게 흔들어 나아간다
                float pitchWag = Mathf.Lerp(Mathf.Sin(Time.time * 4f) * 6f, Mathf.Sin(_swimPhase * 2f) * 4f, _swim);
                float yawWag = Mathf.Lerp(Mathf.Sin(Time.time * 2.3f) * 10f, Mathf.Sin(_swimPhase - 1.3f) * swimTailWag * (1f + 0.6f * _kick), _swim);
                // 선회·급상승을 따라 꼬리가 선회 중심 쪽으로 휜다
                var bend = _posture ? _posture.TailBend : Vector2.zero;
                if (_soft && _soft.BonesOf("TailPivot") != null)
                {
                    // 뿌리는 몸에 붙은 채 그대로, 흔들기·휘기는 뼈 마디마다 나눠 꺾는다 (끝 쪽은 한 박자 늦게 따라온다)
                    tail.localRotation = Quaternion.identity;
                    _soft.tailCurl = bend * 1.4f;
                    var m = controller ? controller.Model : null;
                    float speed = flying && m != null ? m.Velocity.magnitude : 0f;
                    float fast = Mathf.Clamp01(speed / 25f);
                    // 고양이 꼬리처럼 살랑살랑: 가만히 있을 때 느리고 크게, 빠르게 날면 바람에 눌려 작고 잦게
                    _tailSway += Time.deltaTime * Mathf.Lerp(Mathf.Lerp(1.5f, 2.8f, fast), Mathf.Lerp(4f, 7f, Mathf.Clamp01(speed / (WaterRules.SwimSpeed * 1.5f))) + _kick * 8f, _swim);
                    _tailSway += Time.deltaTime * PettingJoy * 3f;
                    _soft.tailSwayPhase = _tailSway;
                    _soft.tailSway = Vector2.Lerp(new Vector2(Mathf.Lerp(7f, 3f, fast), Mathf.Lerp(28f, 14f, fast) + PettingJoy * 16f),
                        new Vector2(6f, swimTailWag * 1.3f * (1f + 0.6f * _kick)), _swim);
                    // 바람과 중력: 날 때는 진행 반대쪽으로 흐르고(빠를수록 강하게), 느리면 아래로 처진다
                    var trail = Vector3.zero;
                    if (flying && m != null)
                    {
                        float flow = Mathf.Clamp01(speed / 12f);
                        var back = speed > 0.1f ? -m.Velocity / speed : -transform.forward;
                        var dir = (back * flow + Vector3.down * (1f - flow) * 0.8f).normalized;
                        float alignment = controller.IsUnderwater ? .5f : Mathf.Lerp(.48f, .8f, m.DiveFactor);
                        trail = dir * Mathf.Lerp(.3f, alignment, Mathf.Clamp01(speed / 20f));
                    }
                    _soft.tailTrail = trail;
                }
                else tail.localRotation = Quaternion.Euler(pitchWag + bend.x, yawWag + bend.y, 0); // 휘는 뼈가 없으면 통째로
            }
        }
    }
}
