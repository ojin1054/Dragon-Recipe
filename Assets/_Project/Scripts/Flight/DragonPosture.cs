using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 몸 자세 계산 (순수 계산이라 테스트할 수 있다). 각도는 Unity 회전 그대로 (x + = 고개 숙임, y + = 오른쪽).
    /// 선회하면 몸 전체가 선회 중심 쪽으로 휜 C자가 된다: 머리는 더 돌 쪽을 미리 보고, 꼬리 끝은 지나온 길을 따라 안쪽으로 휜다
    /// </summary>
    public static class PostureMath
    {
        public const float LookYawLimit = 50f, LookPitchLimit = 38f, HeadRollLimit = 35f;
        /// <summary>둘러볼 때 고개가 옆으로 도는 한계 (보는 각도 한계 <see cref="NeckLook.YawLimit"/>의 0.8배)</summary>
        public const float FreeLookYawLimit = 80f;

        /// <summary>
        /// 고개가 볼 곳: 날아가는 방향(몸 기준 속도) + 도는 쪽을 미리(lead 초) + 급하게 속도가 바뀌면 관성으로 한 박자 늦게.
        /// localVelocity·localAngular(deg/s)·localAccel은 몸 공간
        /// </summary>
        public static Vector2 Look(Vector3 localVelocity, Vector3 localAngular, Vector3 localAccel, float lead)
        {
            float yaw = 0f, pitch = 0f;
            float fwd = Mathf.Max(localVelocity.z, 0.5f);
            if (localVelocity.sqrMagnitude > 1f)
            {
                // 몸이 미끄러지듯 비스듬히 갈 때 고개는 실제로 가는 쪽을 본다
                yaw = Mathf.Atan2(localVelocity.x, fwd) * Mathf.Rad2Deg * 0.8f;
                pitch = -Mathf.Atan2(localVelocity.y, fwd) * Mathf.Rad2Deg * 0.8f;
            }
            yaw += localAngular.y * lead;
            pitch += localAngular.x * lead;
            // 관성: 위로 세게 치고 오르면 고개가 아래로 눌리고, 옆으로 홱 밀리면 반대쪽으로 쏠린다
            pitch += Mathf.Clamp(localAccel.y * 0.9f, -16f, 16f);
            yaw -= Mathf.Clamp(localAccel.x * 0.9f, -16f, 16f);
            return new Vector2(Mathf.Clamp(pitch, -LookPitchLimit, LookPitchLimit), Mathf.Clamp(yaw, -LookYawLimit, LookYawLimit));
        }

        /// <summary>몸이 기울어도(뱅크) 고개는 수평을 어느 정도 지킨다 (새처럼)</summary>
        public static float HeadRoll(float bankDegrees, float keep = 0.6f) =>
            Mathf.Clamp(-Mathf.DeltaAngle(0f, bankDegrees) * keep, -HeadRollLimit, HeadRollLimit);

        /// <summary>
        /// 꼬리 휘기: 지나온 길을 따라 선회 중심 쪽으로 (오른쪽으로 돌면 꼬리 끝도 오른쪽, 치고 오르면 꼬리 끝도 위).
        /// 꼬리 끝은 -z 쪽이라 회전 부호가 머리와 반대다
        /// </summary>
        public static Vector2 TailBend(Vector3 localAngular, float gain, float limit = 35f) =>
            new Vector2(Mathf.Clamp(-localAngular.x * gain, -limit, limit), Mathf.Clamp(-localAngular.y * gain, -limit, limit));

        /// <summary>목·머리 마디: 목 뿌리(baseP)에서 neck만큼, 목과 머리 사이(joint)에서 head만큼 돌린 뒤 점 p의 자리</summary>
        public static Vector3 Bend(Vector3 p, Vector3 baseP, Vector3 joint, Quaternion neck, Quaternion head, bool onHead) =>
            onHead ? baseP + neck * (joint + head * (p - joint) - baseP) : baseP + neck * (p - baseP);

        /// <summary>감쇠 스프링 한 걸음 (조금 넘쳤다가 자리 잡는다 → 살아 있는 움직임)</summary>
        public static void Spring(ref float x, ref float v, float target, float omega, float damping, float dt)
        {
            if (dt <= 0f) return;
            // 큰 dt에도 터지지 않게 잘게 나눈다
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.01f), 1, 8);
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                float a = omega * omega * (target - x) - 2f * damping * omega * v;
                v += a * h;
                x += v * h;
            }
        }
    }

    /// <summary>
    /// 날 때 몸 자세: 머리·목이 날아가는 방향과 도는 쪽을 바라보고(목은 반쯤, 머리가 나머지), 몸이 기울어도 고개는 수평을 지킨다.
    /// 급하게 치고 오르거나 홱 꺾으면 관성으로 고개가 한 박자 늦게 따라왔다가 자리 잡는다.
    /// 꼬리 휘기(<see cref="TailBend"/>)는 DragonVisual이, 몸 회전 빠르기·가속은 몸통 뼈(DragonSpine)가 쓴다.
    /// 목·머리·눈·뿔은 위치를 더하고 빼기만 해서 성장 단계 모델(DragonStageSkin)과 꼬이지 않는다
    /// </summary>
    // 몸통 뼈(DragonSpine, -10)가 이 자세 위에 몸통 휨을 얹고, 그 뒤 꼬리·날개 뼈(DragonSoftBody, 0)가 따라온다
    [DefaultExecutionOrder(-30)]
    public class DragonPosture : MonoBehaviour
    {
        static readonly string[] HeadParts = { "Head", "EyeL", "EyeR", "HornL", "HornR" };

        public DragonFlightController controller;
        [Tooltip("도는 쪽을 몇 초 앞서 바라보는지")]
        public float lookLead = 0.3f;
        [Tooltip("목이 맡는 몫 (나머지는 머리)")]
        [Range(0f, 1f)] public float neckShare = 0.5f;
        [Tooltip("꼬리가 선회를 따라 휘는 정도 (deg / (deg/s))")]
        public float tailGain = 0.22f;

        Transform _model, _neck;
        FreeLook _freeLook;
        readonly Transform[] _head = new Transform[5];
        readonly Vector3[] _applied = new Vector3[6];
        readonly Quaternion[] _restRot = new Quaternion[6];
        readonly bool[] _hasRest = new bool[6];
        float _nextScan;

        Quaternion _lastRot;
        Vector3 _lastVel;
        bool _hasLast;
        Vector3 _angular, _accel;
        float _pitch, _pitchV, _yaw, _yawV, _roll, _rollV;
        float _tailP, _tailPV, _tailY, _tailYV;
        bool _posed;

        /// <summary>지금 고개 각도 (x = 숙임, y = 오른쪽, z = 기울임)</summary>
        public Vector3 HeadAngles => new Vector3(_pitch, _yaw, _roll);
        /// <summary>꼬리를 더 휠 각도 (x, y). DragonVisual이 꼬리 흔들기에 더한다</summary>
        public Vector2 TailBend => new Vector2(_tailP, _tailY);
        /// <summary>몸이 도는 빠르기 (deg/s, 몸 공간, 부드럽게 거른 값)</summary>
        public Vector3 Angular => _angular;
        /// <summary>몸의 가속 (m/s², 몸 공간, 부드럽게 거른 값)</summary>
        public Vector3 Accel => _accel;

        void Awake()
        {
            if (!controller) controller = GetComponent<DragonFlightController>();
            _model = transform.Find("Model");
        }

        void OnDisable()
        {
            ToRest();
            _hasLast = false;
        }

        /// <summary>목·머리를 원래 자세로 되돌린다</summary>
        public void ToRest()
        {
            for (int i = 0; i < 6; i++)
            {
                var t = Part(i);
                if (!t) continue;
                t.localPosition -= _applied[i];
                if (_hasRest[i]) t.localRotation = _restRot[i];
                _applied[i] = Vector3.zero;
            }
            _posed = false;
        }

        Transform Part(int i) => i == 0 ? _neck : _head[i - 1];

        void Scan()
        {
            if (!_model) return;
            for (int i = 0; i < 6; i++)
            {
                var t = _model.Find(i == 0 ? "Neck" : HeadParts[i - 1]);
                if (t == Part(i)) continue;
                // 바뀐 부위: 예전 것은 원래대로 두고 새로 잡는다
                var old = Part(i);
                if (old) { old.localPosition -= _applied[i]; if (_hasRest[i]) old.localRotation = _restRot[i]; }
                _applied[i] = Vector3.zero;
                _hasRest[i] = t;
                if (t) _restRot[i] = t.localRotation;
                if (i == 0) _neck = t; else _head[i - 1] = t;
            }
        }

        void LateUpdate()
        {
            if (!_model || !controller) return;
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 0.5f;
                Scan();
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var model = controller.Model;
            bool flying = controller.IsFlying && model != null;

            // 몸의 회전 빠르기와 가속 (몸 공간)
            // 물리 회전 대신 비행 계산의 자세를 쓴다 (물리 프레임마다 끊기지 않게)
            var rot = flying ? model.Rotation : transform.rotation;
            var vel = flying ? model.Velocity : Vector3.zero;
            if (_hasLast)
            {
                var d = Quaternion.Inverse(_lastRot) * rot;
                d.ToAngleAxis(out float ang, out var axis);
                if (ang > 180f) ang -= 360f;
                var w = float.IsFinite(axis.x) ? axis * (ang / dt) : Vector3.zero;
                _angular = Vector3.Lerp(_angular, w, 1f - Mathf.Exp(-10f * dt));
                var a = Quaternion.Inverse(rot) * ((vel - _lastVel) / dt);
                _accel = Vector3.Lerp(_accel, a, 1f - Mathf.Exp(-12f * dt));
            }
            _lastRot = rot;
            _lastVel = vel;
            _hasLast = true;

            Vector2 look = Vector2.zero;
            float roll = 0f;
            Vector2 tail = Vector2.zero;
            if (flying)
            {
                var localVel = Quaternion.Inverse(rot) * vel;
                look = PostureMath.Look(localVel, _angular, _accel, lookLead);
                // Look into a descent even once the flight path and the body have aligned.
                float downInput = controller.input ? Mathf.Max(0f, -controller.input.Move.y) : 0f;
                float downLook = Mathf.Max(downInput, model.DiveFactor);
                look.x = Mathf.Clamp(look.x + 28f * downLook, -PostureMath.LookPitchLimit, 56f);
                roll = PostureMath.HeadRoll(-model.Bank); // Rotation = Euler(-Pitch, Yaw, -Bank)
                tail = PostureMath.TailBend(_angular, tailGain);
                if (model.InCobra || model.Braking)
                {
                    // 제동·코브라: 몸을 세운 만큼 고개는 숙여 앞(쫓아오던 상대)을 계속 본다.
                    // 꼬리는 배 쪽으로 말아 세운 몸 밑에서 방향타처럼 버틴다
                    // 쿨빗(한 바퀴)이면 넘어가는 동안 고개를 젖혀 도는 안쪽을 보고, 꼬리는 반대로 펴 몸을 돌리는 추가 된다
                    float pose = model.PoseAngle;
                    float rear = pose > 180f ? Mathf.Max(0f, 360f - pose) : Mathf.Clamp(pose, 0f, 120f);
                    if (model.InKulbit)
                    {
                        float swing = Mathf.Sin(Mathf.PI * model.KulbitProgress);
                        look.x = Mathf.Lerp(Mathf.Min(56f, look.x + rear * 0.55f), -38f, swing);
                        tail.x += 26f * swing;
                    }
                    else
                    {
                        look.x = Mathf.Min(56f, look.x + rear * 0.55f);
                        tail.x -= Mathf.Min(30f, rear * 0.3f);
                    }
                }
                // 둘러보기: 바라보는 쪽으로 고개를 돌린다 (목 한계까지 돌리면 고개도 그만큼 많이 돈다)
                if (!_freeLook) _freeLook = FreeLook.Of(controller);
                if (_freeLook && _freeLook.Look.sqrMagnitude > 0.01f)
                {
                    var free = _freeLook.Look;
                    look.y = Mathf.Clamp(look.y * 0.3f + free.x * 0.8f, -PostureMath.FreeLookYawLimit, PostureMath.FreeLookYawLimit);
                    look.x = Mathf.Clamp(look.x * 0.3f - free.y * 0.8f, -PostureMath.LookPitchLimit, 56f);
                }
                if (controller.IsEating) look.x = 0f; // 먹을 때는 DragonVisual이 고개를 숙였다 든다
            }
            // 조금 넘쳤다가 자리 잡는 스프링: 고개는 빠르게, 꼬리는 묵직하게
            PostureMath.Spring(ref _pitch, ref _pitchV, look.x, 11f, 0.55f, dt);
            PostureMath.Spring(ref _yaw, ref _yawV, look.y, 11f, 0.55f, dt);
            PostureMath.Spring(ref _roll, ref _rollV, roll, 9f, 0.7f, dt);
            PostureMath.Spring(ref _tailP, ref _tailPV, tail.x, 6f, 0.45f, dt);
            PostureMath.Spring(ref _tailY, ref _tailYV, tail.y, 6f, 0.45f, dt);

            bool still = !flying && Mathf.Abs(_pitch) + Mathf.Abs(_yaw) + Mathf.Abs(_roll) < 0.05f;
            if (still)
            {
                if (_posed) ToRest(); // 앉아 있을 때는 손대지 않는다 (둥지에서 쓰다듬기 등)
                return;
            }
            Pose();
        }

        void Pose()
        {
            if (!_neck || !_head[0]) return;
            // 원래 자리 (더해 둔 것을 뺀 위치)
            var neckRest = _neck.localPosition - _applied[0];
            var headRest = _head[0].localPosition - _applied[1];
            var axis = headRest - neckRest;
            var baseP = neckRest - axis * 0.55f; // 목 뿌리 (몸 앞쪽)
            var joint = neckRest + axis * 0.6f;  // 목과 머리 사이

            var full = Quaternion.Euler(_pitch, _yaw, 0f);
            var neckQ = Quaternion.Slerp(Quaternion.identity, full, neckShare);
            // 머리: 남은 고개 돌림 + 수평 지키기
            var headQ = Quaternion.Slerp(Quaternion.identity, full, 1f - neckShare) * Quaternion.Euler(0f, 0f, _roll);
            for (int i = 0; i < 6; i++)
            {
                var t = Part(i);
                if (!t) continue;
                bool onHead = i > 0;
                var rest = t.localPosition - _applied[i];
                var to = PostureMath.Bend(rest, baseP, joint, neckQ, headQ, onHead);
                var delta = to - rest;
                t.localPosition = rest + delta;
                _applied[i] = delta;
                t.localRotation = (onHead ? neckQ * headQ : neckQ) * _restRot[i];
            }
            _posed = true;
        }
    }
}
