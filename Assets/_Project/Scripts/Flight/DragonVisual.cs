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
        Vector3 _bodyBase;
        float _crouch;
        float _chew;
        float _swim;      // 0 = 공중, 1 = 물속 (자세가 부드럽게 바뀜)
        float _swimPhase;
        float _plunge;    // 뛰어든 뒤 남은 시간
        float _kick;      // 물속 날갯짓 = 꼬리를 세게 한 번 차기 (1 → 0)
        float _runPhase;  // 달리며 퍼덕이는 박자

        void Awake()
        {
            if (!body) body = transform.Find("Model");
            if (body) _bodyBase = body.localPosition;
        }

        void OnEnable()
        {
            if (!controller) return;
            controller.Flapped += OnFlapped;
            controller.Launched += OnLaunched;
            controller.Splashed += OnSplashed;
        }

        void OnDisable()
        {
            if (!controller) return;
            controller.Flapped -= OnFlapped;
            controller.Launched -= OnLaunched;
            controller.Splashed -= OnSplashed;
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
                target = foldedAngle;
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
                target = glideAngle + Mathf.Sin(Time.time * 3f) * 3f; // 활공 중 살짝 흔들림
            }

            // 공중에서 먹는 중: 날개를 펴고 고개를 숙였다 들었다 (와구와구)
            bool eating = controller && controller.IsEating;
            if (eating) target = glideAngle + 10f;
            _chew = eating ? _chew + Time.deltaTime * 14f : 0f;

            _current = Mathf.Lerp(_current, target, 12f * Time.deltaTime);
            _crouch = Mathf.Lerp(_crouch, crouchTarget, 15f * Time.deltaTime);
            if (body && controller)
            {
                body.localPosition = _bodyBase + Vector3.up * (bob - 0.35f * _crouch);
                // 헤엄: 몸을 물결치듯 좌우·위아래로 굽힌다
                // 물고기처럼: 몸통이 먼저 휘고 꼬리가 뒤따라 휘는 물결 (차고 나갈 때 더 크게)
                float wag = swimBodyWag * (1f + _kick) * _swim;
                var swimPose = Quaternion.Euler(Mathf.Sin(_swimPhase * 2f) * 2f * _swim, Mathf.Sin(_swimPhase) * wag, Mathf.Sin(_swimPhase) * wag * 0.3f);
                body.localRotation = eating ? Quaternion.Euler(12f + Mathf.Sin(_chew) * 10f, 0f, 0f)
                    : Quaternion.Slerp(body.localRotation, swimPose, 10f * Time.deltaTime);
            }
            if (leftWing) leftWing.localRotation = Quaternion.Euler(0, 0, _current);
            if (rightWing) rightWing.localRotation = Quaternion.Euler(0, 0, -_current);
            if (tail)
            {
                // 물속에서는 꼬리를 크게 흔들어 나아간다
                float pitchWag = Mathf.Lerp(Mathf.Sin(Time.time * 4f) * 6f, Mathf.Sin(_swimPhase * 2f) * 4f, _swim);
                float yawWag = Mathf.Lerp(Mathf.Sin(Time.time * 2.3f) * 10f, Mathf.Sin(_swimPhase - 1.3f) * swimTailWag * (1f + 0.6f * _kick), _swim);
                tail.localRotation = Quaternion.Euler(pitchWag, yawWag, 0);
            }
        }
    }
}
