using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 다리 동작 계산 (순수 계산이라 테스트할 수 있다). 각도는 deg, + = 발이 앞으로.
    /// 달리기는 대각선 짝(앞왼+뒤오른 / 앞오른+뒤왼)이 함께 움직이는 속보다
    /// </summary>
    public static class LegGait
    {
        /// <summary>속보 박자: 앞왼·뒤오른이 같은 박자, 나머지 둘은 반 박자 뒤</summary>
        public static float TrotOffset(bool front, bool left) => front == left ? 0f : Mathf.PI;

        /// <summary>
        /// 달리기: 발이 앞으로 나가는 동안(swing) 들리고, 뒤로 미는 동안(stance) 땅을 딛는다.
        /// height = 땅에서 발이 뜬 높이 (m, 다리 길이 기준)
        /// </summary>
        public static void Run(float phase, bool front, bool left, float power, float legLength, out float swing, out float height)
        {
            float a = phase + TrotOffset(front, left);
            power = Mathf.Clamp01(power);
            swing = Mathf.Sin(a) * Mathf.Lerp(14f, front ? 40f : 34f, power);
            height = Mathf.Max(0f, Mathf.Cos(a)) * legLength * Mathf.Lerp(0.08f, 0.32f, power);
        }

        /// <summary>날 때: 앞발은 가슴 아래로, 뒷발은 뒤로 쭉 뻗어 붙인다 (빠르게 날수록 더 바짝)</summary>
        public static float Tuck(bool front, float boost) => front ? Mathf.Lerp(-50f, -70f, boost) : Mathf.Lerp(-72f, -88f, boost);

        /// <summary>
        /// 활공 다리: 움직임을 따른다. 빠를수록·내리꽂을수록 뒤로 바짝 붙이고, 오를 때는 조금 풀리고,
        /// 선회하면 바깥 뒷발이 벌어지고, 바람에 살랑인다.
        /// swing = 앞뒤(deg, - = 뒤로), splay = 옆으로 벌림(deg, - = 안으로 모음),
        /// tuck = 다리를 몸 쪽으로 끌어올리는 양 (다리 길이 비율)
        /// </summary>
        public static void GlidePose(bool front, bool left, float boost, float speed, float pitch, float bank,
            float time, out float swing, out float splay, out float tuck)
        {
            float side = left ? 0f : 0.7f;
            float fast = Mathf.InverseLerp(8f, 30f, speed);
            float dive = Mathf.Clamp(-pitch / 40f, -1f, 1f); // + = 내리꽂기
            swing = front ? Mathf.Lerp(-50f, -72f, fast) : Mathf.Lerp(-46f, -80f, fast);
            swing += dive * (front ? -10f : -14f) - 10f * boost;
            // 바람에 살랑: 두 박자를 섞어 같은 모양이 되풀이되지 않게
            float flutter = Mathf.Sin(time * 3.1f + side * 2f + (front ? 0f : 2.3f)) + 0.5f * Mathf.Sin(time * 5.3f + side);
            swing += flutter * Mathf.Lerp(3f, 1f, fast) * (front ? 0.5f : 1f);
            float outward = Mathf.Clamp(bank / 45f, -1f, 1f) * (left ? 1f : -1f); // 선회 바깥쪽 다리 = +
            splay = (front ? -10f : 2f) + outward * (front ? 6f : 14f);
            tuck = (front ? 0.1f : 0.03f) + 0.08f * fast;
        }

        /// <summary>내려앉기 직전: 발을 앞으로 내밀어 땅을 짚을 준비</summary>
        public static float Reach(bool front) => front ? 24f : 8f;

        /// <summary>뛰어오르는 순간 땅을 박차는 자세: 뒷발이 크게 뒤로 민다</summary>
        public static float Push(bool front) => front ? -35f : -80f;

        /// <summary>헤엄: 개헤엄처럼 앞발과 뒷발을 번갈아 젓는다. 꼬리로 세게 찰 때(kick) 더 크게</summary>
        public static float Paddle(float phase, bool front, bool left, float kick)
        {
            float a = phase + TrotOffset(front, left) + (front ? 0f : 0.6f);
            return Mathf.Sin(a) * (front ? 34f : 26f) * (1f + 0.5f * Mathf.Clamp01(kick));
        }

        /// <summary>다리를 rot으로 돌렸을 때 발끝이 올라간 높이 (부모 공간). footFromPivot = 엉덩이에서 발끝까지</summary>
        public static float Raise(Quaternion rest, Quaternion rot, Vector3 footFromPivot) =>
            (rot * footFromPivot).y - (rest * footFromPivot).y;

        /// <summary>다리 모서리들(엉덩이 기준) 중 가장 낮은 점이 올라간 높이: 다리를 벌리거나 기울이면 발 모서리가 더 내려간다</summary>
        public static float Raise(Quaternion rest, Quaternion rot, Vector3[] cornersFromPivot)
        {
            float before = float.MaxValue, after = float.MaxValue;
            foreach (var c in cornersFromPivot)
            {
                before = Mathf.Min(before, (rest * c).y);
                after = Mathf.Min(after, (rot * c).y);
            }
            return cornersFromPivot.Length == 0 ? 0f : after - before;
        }

        /// <summary>
        /// 땅을 딛는 다리를 몸(엉덩이) 쪽에서 얼마나 내려/올려야 발끝이 땅에서 height만큼 뜨는지.
        /// bodyOffset = 몸이 원래 높이에서 올라간 양(웅크리면 음수), raise = 다리를 돌려서 발끝이 올라간 양
        /// </summary>
        public static float PlantedLift(float height, float bodyOffset, float raise) => height - bodyOffset - raise;
    }

    /// <summary>
    /// 드래곤 발 애니메이션: 앉기 · 웅크리기(무릎을 굽혀 발은 땅에) · 달리기(속보) · 박차기 · 날 때 접기 ·
    /// 내려앉기 직전 발 내밀기 · 착지 충격 받기 · 미끄러지며 버둥대기 · 헤엄(개헤엄).
    /// 다리(ClawL/ClawR/HindClawL/HindClawR)를 엉덩이 쪽을 축으로 돌린다. 위치는 더하고 빼기만 해서
    /// 성장 단계 모델이 다리 위치를 옮겨도(DragonStageSkin) 서로 꼬이지 않는다
    /// </summary>
    [DefaultExecutionOrder(-20)] // 몸통 뼈(DragonSpine, -10)보다 먼저: 다리 자세 위에 몸통 휨을 얹는다
    public class DragonLegs : MonoBehaviour
    {
        static readonly string[] Names = { "ClawL", "ClawR", "HindClawL", "HindClawR" };

        sealed class Leg
        {
            public Transform t;
            public bool front, left;
            public Quaternion restRot;
            public Vector3 pivot;  // 다리 자리 기준 엉덩이 (다리 메시 위쪽)
            public Vector3 foot;   // 다리 자리 기준 발끝
            public Vector3[] corners = new Vector3[0]; // 다리 메시를 감싼 상자의 모서리 (다리 자리 기준)
            public Vector3[] scaled = new Vector3[0];  // 위를 다리 크기로 늘리고 엉덩이 기준으로 옮긴 것
            public int key;
            public Vector3 applied;
            public float swing, splay, height, ground = 1f;
        }

        public DragonFlightController controller;
        public DragonVisual visual;
        Transform _body;
        readonly List<Leg> _legs = new();
        float _nextScan;
        float _skidPhase;
        float _push;

        /// <summary>찾은 다리 수 (테스트용)</summary>
        public int LegCount => _legs.Count;

        /// <summary>다리 하나의 지금 앞뒤 각도 (deg, + = 앞으로). 없으면 0</summary>
        public float SwingOf(string legName)
        {
            foreach (var l in _legs) if (l.t && l.t.name == legName) return l.swing;
            return 0f;
        }

        void Awake()
        {
            if (!visual) visual = GetComponent<DragonVisual>();
            if (!controller && visual) controller = visual.controller;
            _body = visual && visual.body ? visual.body : transform.Find("Model");
        }

        DragonFlightController _listening;

        void Listen()
        {
            if (!controller && visual) controller = visual.controller;
            if (_listening == controller) return;
            if (_listening) _listening.Launched -= OnLaunched;
            _listening = controller;
            if (_listening) _listening.Launched += OnLaunched;
        }

        void OnDisable()
        {
            if (_listening) _listening.Launched -= OnLaunched;
            _listening = null;
            ToRest();
        }

        void OnLaunched(LaunchPlan plan) => _push = 1f;

        /// <summary>다리를 원래 자세로 되돌린다 (발끝 높이를 잴 때). 다음 프레임에 다시 움직인다</summary>
        public void ToRest()
        {
            foreach (var l in _legs)
            {
                if (!l.t) continue;
                l.t.localPosition -= l.applied;
                l.t.localRotation = l.restRot;
                l.applied = Vector3.zero;
            }
        }

        void Scan()
        {
            if (!_body) return;
            _legs.RemoveAll(l => !l.t);
            foreach (var name in Names)
            {
                var t = _body.Find(name);
                if (!t) continue;
                var leg = _legs.Find(l => l.t == t);
                if (leg == null)
                {
                    leg = new Leg { t = t, front = !name.StartsWith("Hind"), left = name.EndsWith("L"), restRot = t.localRotation };
                    _legs.Add(leg);
                }
                Measure(leg);
            }
        }

        /// <summary>다리 메시(보이는 것)의 위·아래 끝으로 엉덩이 축과 발끝을 정한다. 모습이 바뀌었을 때만</summary>
        static void Measure(Leg leg)
        {
            var renderers = leg.t.GetComponentsInChildren<MeshRenderer>(false);
            int key = 7;
            foreach (var r in renderers) if (r.enabled) key = key * 31 + r.GetInstanceID();
            if (key == leg.key) return;
            leg.key = key;
            var toLeg = leg.t.worldToLocalMatrix;
            var b = new Bounds();
            bool any = false;
            foreach (var r in renderers)
            {
                if (!r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var mb = mf.sharedMesh.bounds;
                var m = toLeg * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(c, Vector3.zero); any = true; }
                    else b.Encapsulate(c);
                }
            }
            if (!any) { leg.pivot = leg.foot = Vector3.zero; leg.corners = new Vector3[0]; return; }
            leg.corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                leg.corners[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            // 엉덩이: 다리 위쪽 끝에서 조금 아래 (몸 안쪽). 발끝: 아래쪽 끝
            leg.pivot = new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.8f), b.center.z);
            leg.foot = new Vector3(b.center.x, b.min.y, b.center.z);
        }

        void LateUpdate()
        {
            if (!_body) return;
            Listen();
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 0.5f;
                Scan();
            }
            if (_legs.Count == 0) return;

            float dt = Time.deltaTime;
            bool flying = controller && controller.IsFlying;
            bool skidding = flying && controller.IsSkidding;
            float swim = visual ? visual.SwimWeight : 0f;
            _push = Mathf.Max(0f, _push - dt / 0.35f);
            var model = controller ? controller.Model : null;
            if (skidding && model != null) _skidPhase += dt * Mathf.Lerp(9f, 17f, Mathf.Clamp01(model.Speed / 20f));

            // 몸(Model)이 원래 자리에서 올라간 양 (웅크림·달리며 들썩임·착지 충격). 다리 공간 단위로
            float bodyOffset = visual ? (_body.localPosition.y - visual.BodyRestY) / Mathf.Max(0.01f, _body.localScale.y) : 0f;
            float crouch = visual ? visual.CrouchAmount : 0f;
            bool running = visual && visual.IsRunning;

            // 날 때 땅 가까이 내려오면 발을 내민다
            float reach = 0f;
            if (flying && !skidding && swim < 0.5f && model != null)
            {
                float clearance = controller.GroundClearance;
                float near = 1f - Mathf.InverseLerp(clearance + 0.4f, clearance + 5f, controller.Altitude);
                reach = model.Velocity.y < 0.5f ? Mathf.SmoothStep(0f, 1f, near) : 0f;
            }
            float boost = model != null && model.IsBoosting ? 1f : 0f;

            foreach (var leg in _legs)
            {
                if (!leg.t) continue;
                var s = Vector3.Scale(leg.t.localScale, leg.pivot);
                var f = Vector3.Scale(leg.t.localScale, leg.foot);
                float length = (f - s).magnitude;
                if (length < 1e-4f) continue;

                float swing = 0f, splay = 0f, height = 0f, ground = 1f, rate = 12f;
                if (!flying)
                {
                    if (running)
                    {
                        LegGait.Run(visual.RunPhase, leg.front, leg.left, visual.RunPower, length, out swing, out height);
                        rate = 30f;
                    }
                    // 웅크리기: 몸이 내려간 만큼 무릎을 굽혀 벌리고 발은 땅에 그대로 (뛰기 전 힘 모으기)
                    splay = 18f * crouch;
                    swing += (leg.front ? 8f : -10f) * crouch;
                    if (_push > 0f) { swing = Mathf.Lerp(swing, LegGait.Push(leg.front), _push); rate = 30f; }
                }
                else if (skidding)
                {
                    // 미끄러지며 땅을 버둥대며 딛는다
                    LegGait.Run(_skidPhase, leg.front, leg.left, 0.7f, length, out swing, out height);
                    rate = 30f;
                }
                else
                {
                    ground = 0f;
                    bool adult = DragonVisual.HasAdultForm;
                    float air;
                    if (model != null)
                    {
                        LegGait.GlidePose(leg.front, leg.left, boost, model.Speed, model.Pitch, model.Bank,
                            Time.time, out air, out splay, out float tuck);
                        height = length * tuck;
                    }
                    else
                    {
                        air = LegGait.Tuck(leg.front, boost);
                        height = adult ? 0f : length * 0.12f;
                    }
                    if (_push > 0f) air = Mathf.Lerp(air, LegGait.Push(leg.front), _push);
                    swing = Mathf.Lerp(air, LegGait.Reach(leg.front), reach);
                    splay *= 1f - reach;
                    if (swim > 0f)
                        swing = Mathf.Lerp(swing, LegGait.Paddle(visual.SwimPhase, leg.front, leg.left, visual.Kick), swim);
                    height *= 1f - reach;
                    rate = swim > 0.5f ? 20f : Mathf.Lerp(5f, 12f, reach); // 활공 중엔 느리게 따라가 출렁인다
                }
                // 착지 충격·웅크림으로 몸이 내려가면 다리를 벌려 받아 낸다
                if (ground > 0f && bodyOffset < 0f) splay = Mathf.Max(splay, Mathf.Clamp01(-bodyOffset / length * 2.5f) * 20f);

                float k = 1f - Mathf.Exp(-rate * dt);
                leg.swing = Mathf.Lerp(leg.swing, swing, k);
                leg.splay = Mathf.Lerp(leg.splay, splay, k);
                leg.height = Mathf.Lerp(leg.height, height, k);
                leg.ground = Mathf.MoveTowards(leg.ground, ground, dt * 6f);

                var rot = leg.restRot * Quaternion.Euler(-leg.swing, 0f, leg.left ? -leg.splay : leg.splay);
                var pivotKeep = leg.restRot * s - rot * s; // 엉덩이는 제자리, 다리만 돈다
                if (leg.scaled.Length != leg.corners.Length) leg.scaled = new Vector3[leg.corners.Length];
                for (int i = 0; i < leg.corners.Length; i++) leg.scaled[i] = Vector3.Scale(leg.t.localScale, leg.corners[i]) - s;
                float raise = LegGait.Raise(leg.restRot, rot, leg.scaled);
                // 땅을 딛는 동안은 발끝이 땅에서 height만큼만 뜨게, 공중에서는 살짝 끌어올린다
                float lift = Mathf.Lerp(leg.height, LegGait.PlantedLift(leg.height, bodyOffset, raise), leg.ground);
                var delta = pivotKeep + Vector3.up * lift;

                leg.t.localPosition += delta - leg.applied;
                leg.applied = delta;
                leg.t.localRotation = rot;
            }
        }
    }
}
