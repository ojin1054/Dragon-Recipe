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
        public float flapDuration = 0.35f;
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
        float _current;
        float _wingSweep;
        internal static bool HasAdultForm => DragonRecipe.Care.DragonCare.IsLoaded
            && DragonRecipe.Care.DragonCare.State.stage == GrowthStage.Adult
            && DragonRecipe.Care.DragonCare.State.form != DragonRecipe.Care.DragonForm.None;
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

        /// <summary>발 애니메이션(DragonLegs)이 쓰는 지금 자세</summary>
        public float RunPhase => _runPhase * 0.5f; // 들썩임 한 번 = 한 걸음 (대각선 짝 하나가 땅을 딛는다)
        public float RunPower => _runPower;
        public bool IsRunning => _running;
        public float CrouchAmount => _crouch;
        public float SwimWeight => _swim;
        public float SwimPhase => _swimPhase;
        public float Kick => _kick;
        public float BodyRestY => _bodyBase.y;

        void Awake()
        {
            if (!body) body = transform.Find("Model");
            if (body) _bodyBase = body.localPosition;
            if (body)
            {
                _soft = body.GetComponent<DragonSoftBody>();
                if (!_soft) _soft = body.gameObject.AddComponent<DragonSoftBody>();
                if (!GetComponent<DragonLegs>()) gameObject.AddComponent<DragonLegs>();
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
            _flapT = 0f;
            _flapStrength = 1.3f;
        }

        void OnLaunched(LaunchPlan plan)
        {
            _flapT = 0f;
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
            _flapT = 0f;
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
            if (outcome == FlapOutcome.Failed)
            {
                _flapT = 0f;
                _flapStrength = 0.25f; // 힘없는 날갯짓
                return;
            }
            _flapT = 0f;
            _flapStrength = outcome == FlapOutcome.Perfect ? 1.2f : 1f;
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
            float crouchTarget = 0f;
            _running = false;
            _runPower = 0f;
            bool sitting = false;
            bool openGlide = false;
            if (run != null && p != null && run.IsCrouching)
            {
                // 웅크릴수록 몸을 낮추고 날개를 치켜든다. 끝까지 웅크리면 부르르 떨림
                float d = run.CrouchDepth(p);
                crouchTarget = d;
                target = Mathf.Lerp(foldedAngle, flapUpAngle + 15f, d);
                if (d >= 1f) target += Mathf.Sin(Time.time * 60f) * 4f;
            }
            else if (run != null && p != null && run.Started)
            {
                // 달리기: 빠를수록 크게 들썩이고, 날개를 펴서 위아래로 퍼덕인다 (빨라질수록 크고 빠르게)
                float f = run.PowerFraction(p);
                _running = true;
                _runPower = f;
                _runPhase += Time.deltaTime * Mathf.Lerp(7f, 15f, f);
                bob = Mathf.Abs(Mathf.Sin(_runPhase * 0.5f)) * 0.18f * f;
                float s = Mathf.Sin(_runPhase);
                float amp = (s >= 0f ? flapUpAngle - glideAngle : glideAngle - flapDownAngle) * Mathf.Lerp(0.35f, 0.85f, f);
                float beat = glideAngle + 10f + s * amp;
                // 막 달리기 시작할 때는 접은 날개를 펴면서 퍼덕이기 시작한다
                target = Mathf.Lerp(foldedAngle, beat, Mathf.Clamp01(f * 3f));
                _current = Mathf.Lerp(_current, target, 30f * Time.deltaTime); // 날갯짓이 뭉개지지 않게 빠르게 따라간다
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
            else if (_flapT < 1f)
            {
                // 물속 날갯짓은 물을 크게 한 번 젓는 것이라 더 느리고 묵직하다
                _flapT += Time.deltaTime / (flapDuration * (swimming ? 1.7f : 1f));
                float s = Mathf.Sin(Mathf.Clamp01(_flapT) * Mathf.PI * 2f); // 위 → 아래 → 원위치
                float amp = s >= 0 ? flapUpAngle - glideAngle : glideAngle - flapDownAngle;
                target = glideAngle + s * amp * _flapStrength;
                _current = target; // 날갯짓은 즉시 반영
            }
            else if (controller.Model != null && controller.Model.IsBoosting)
            {
                target = Mathf.Lerp(glideAngle, foldedAngle, 0.4f); // 추가 속도: 날개를 반쯤 접고 쏜살같이
            }
            else
            {
                openGlide = HasAdultForm;
                target = openGlide ? Mathf.Sin(Time.time * 3f) : glideAngle + Mathf.Sin(Time.time * 3f) * 3f; // 활공 중 살짝 흔들림
            }

            // 공중에서 먹는 중: 날개를 펴고 고개를 숙였다 들었다 (와구와구)
            bool eating = controller && controller.IsEating;
            if (eating) target = glideAngle + 10f;
            _chew = eating ? _chew + Time.deltaTime * 14f : 0f;

            _current = Mathf.Lerp(_current, target, 12f * Time.deltaTime);
            _crouch = Mathf.Lerp(_crouch, crouchTarget, 15f * Time.deltaTime);
            _land = Mathf.Min(1f, _land + Time.deltaTime / 0.32f);
            float landDip = _land < 1f ? Mathf.Sin(_land * Mathf.PI) * _landDepth : 0f;
            if (body && controller)
            {
                body.localPosition = _bodyBase + Vector3.up * (bob - 0.35f * _crouch - landDip);
                // 헤엄: 몸을 물결치듯 좌우·위아래로 굽힌다
                // 물고기처럼: 몸통이 먼저 휘고 꼬리가 뒤따라 휘는 물결 (차고 나갈 때 더 크게)
                float wag = swimBodyWag * (1f + _kick) * _swim;
                var swimPose = Quaternion.Euler(Mathf.Sin(_swimPhase * 2f) * 2f * _swim, Mathf.Sin(_swimPhase) * wag, Mathf.Sin(_swimPhase) * wag * 0.3f);
                body.localRotation = eating ? Quaternion.Euler(12f + Mathf.Sin(_chew) * 10f, 0f, 0f)
                    : Quaternion.Slerp(body.localRotation, swimPose, 10f * Time.deltaTime);
            }
            bool broadAdult = sitting && HasAdultForm;
            float sweep = broadAdult ? 30f : openGlide && !eating ? -22f : 0f;
            _wingSweep = Mathf.Lerp(_wingSweep, sweep, 1f - Mathf.Exp(-10f * Time.deltaTime));
            float restLift = Mathf.Max(0f, _wingSweep) * .27f;
            if (_soft)
            {
                float restTarget = sitting ? 1f : 0f;
                _soft.restingTail = Mathf.MoveTowards(_soft.restingTail, restTarget,
                    (sitting ? .85f : 2.5f) * Time.deltaTime);
                _soft.wingFold = sitting ? (broadAdult ? .18f : 1f) : 0f;
                _soft.flapVelocity = Time.deltaTime > 0f ? (_current - _prevWing) / Time.deltaTime : 0f;
            }
            _prevWing = _current;
            if (leftWing) leftWing.localRotation = Quaternion.Euler(0, -_wingSweep, _current - restLift);
            if (rightWing) rightWing.localRotation = Quaternion.Euler(0, _wingSweep, -_current + restLift);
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
