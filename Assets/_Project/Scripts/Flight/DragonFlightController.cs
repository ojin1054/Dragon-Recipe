using System;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// FlightModel을 씬에 연결: 입력 → 계산 → 이동, 그리고 지면/장애물 충돌 감지.
    /// 드래곤 자체에는 일반 콜라이더가 없고, 이동 경로를 SphereCast로 검사한다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class DragonFlightController : MonoBehaviour
    {
        public DragonStageData stage;
        public DragonInput input;
        [Tooltip("충돌 검사 반경")]
        public float collisionRadius = 0.6f;
        [Tooltip("이 높이 아래로 떨어지면 맵 밖으로 추락한 것으로 처리")]
        public float killY = -20f;

        public FlightModel Model { get; private set; }
        /// <summary>지금 드래곤의 능력치 (힘·공격력 등. 비행 수치에 들어가는 값은 Model.Params에도 반영됨)</summary>
        public DragonStats Stats { get; private set; }
        public bool IsFlying { get; private set; }
        /// <summary>바로 아래 지면까지 거리 (m)</summary>
        public float Altitude { get; private set; }

        /// <summary>이륙 전 도움닫기 (둥지 → 절벽 끝). 비행 중에는 null</summary>
        public RunUpModel RunUp { get; private set; }

        /// <summary>지금 연못 물속에 있음 (수면 아래)</summary>
        public bool IsUnderwater { get; private set; }
        /// <summary>물이 아니라 용암에 빠져 있다 (IsUnderwater도 true: 헤엄은 같고, 숨 대신 체력이 탄다)</summary>
        public bool IsInLava { get; private set; }
        /// <summary>가장 최근에 땅에 닿을 때 받은 피해 (<see cref="TouchedGround"/> 직전에 정해진다. 튕겨 오르면 0)</summary>
        public float LastGroundImpactDamage { get; private set; }
        /// <summary>연못 수면 높이</summary>
        public float WaterSurfaceY => 0f;
        /// <summary>물속에서 남은 숨 (초). 다하면 체력이 깎인다</summary>
        public float Breath { get; private set; } = WaterRules.BreathSeconds;
        /// <summary>남은 숨 비율 (1 = 가득)</summary>
        public float Breath01 => Breath / WaterRules.BreathSeconds;
        /// <summary>비행 맵의 연못들 (출발할 때 씬에서 찾음)</summary>
        public System.Collections.Generic.IReadOnlyList<DragonRecipe.Food.PondArea> Ponds => _waterMap?.ponds;
        /// <summary>물에 들어가거나 나옴 (수면 위치, 들어감 여부, 세기 0~1)</summary>
        public event Action<Vector3, bool, float> Splashed;

        public event Action<FlapOutcome> Flapped;
        /// <summary>정지 비행 중 날갯짓 한 번 (연출용. 스태미나는 정지 비행이 따로 깎는다)</summary>
        public event Action HoverBeat;
        /// <summary>코브라 기동을 시작함</summary>
        public event Action CobraStarted;
        /// <summary>날갯짓을 이만큼 누르고 있으면 정지 비행으로 넘어간다 (초). 짧게 누르면 보통 날갯짓</summary>
        public const float HoverHoldTime = 0.3f;
        public event Action<LaunchPlan> Launched;
        /// <summary>업그레이드 비행 기술이 터짐 (두 번째 숨·튕겨 오르기 등, 연출용)</summary>
        public event Action<FlightTrick> Trick;
        /// <summary>들판 착지: 비행 중 땅에 멈춰 섰다 (다시 날 수 있음). 비행은 끝나지 않는다</summary>
        public event Action FieldLanded;

        /// <summary>
        /// 들판 착지 중 (R-347): 비행 중 땅에 멈췄지만 다시 날기 횟수가 남아 서 있다. IsFlying은 false이고, 도움닫기(RunUp)로 다시 난다
        /// </summary>
        public bool InField { get; private set; }
        /// <summary>
        /// 지상전 (R-352): 종족 전쟁 맵에서 참전 중이면 켜진다. 둥지 둘레가 아닌 들판에 내려앉으면 업그레이드 없이도 서서 싸우고,
        /// 땅 위를 걸어 다니며 스킬을 쓰고, 다시 달려 날아오른다
        /// </summary>
        public static bool GroundCombat;
        /// <summary>지상전에서 들판 착지로 치지 않는 둥지 둘레 반지름 (m): 여기 내려앉으면 비행이 끝난다</summary>
        public const float NestLandingRadius = 60f;
        /// <summary>지상전에서 걷는 빠르기 (m/s, 몸 크기 배율을 곱한다)와 뒷걸음 비율</summary>
        public const float WalkSpeed = 7f, BackWalk = 0.45f;
        /// <summary>지금 들판에 서서 싸우는 중 (지상전)</summary>
        public bool GroundFighting => InField && GroundCombat;
        Vector3 _nestPark;

        /// <summary>들판에서 다시 날 때 도움닫기 길이 (m). 끝 무렵이 도약 구간이다</summary>
        public const float FieldRunUpDistance = 12f;
        /// <summary>들판에 서 있는 동안 몸을 돌리는 속도 (도/초)</summary>
        public const float FieldTurnRate = 120f;
        /// <summary>비행 중 지면에 살짝 닿아 미끄러지기 시작함 (아직 끝난 게 아님). (닿은 점, 지면 법선, 충격 세기 0~1)</summary>
        public event Action<Vector3, Vector3, float> TouchedGround;
        /// <summary>땅에 부딪혀 체력이 깎임 (피해량)</summary>
        public event Action<float> Damaged;

        /// <summary>지면에 닿아 미끄러지는 중</summary>
        public bool IsSkidding => IsFlying && _groundTime > 0f;
        /// <summary>미끄러진 시간 / 유예 시간 (0~1). 1이 되면 착지로 끝남</summary>
        public float SkidProgress => Model == null || !IsSkidding ? 0f
            : Mathf.Clamp01(Mathf.InverseLerp(Mathf.Max(_skidStartSpeed, Model.Params.minSpeed + 0.1f), Model.Params.minSpeed, Model.Speed));
        float _skidStartSpeed;
        /// <summary>(종류, 충돌 시 속도)</summary>
        public event Action<ImpactType, Vector3> Impacted;

        /// <summary>공중에서 먹이를 먹는 중 (조종이 잠깐 굳음)</summary>
        public bool IsEating => IsFlying && Time.time < _eatUntil;
        float _eatUntil = -1f;

        /// <summary>먹기 시작: duration 동안 스틱과 날갯짓이 듣지 않는다</summary>
        public void BeginEat(float duration)
        {
            _eatUntil = Time.time + Mathf.Max(0f, duration);
            _flapRequested = false;
        }

        /// <summary>연출로 정지 비행 중 (마을 사람의 이야기를 듣는 중). 스틱·날갯짓이 듣지 않는다</summary>
        public bool IsScripted => IsFlying && Model != null && Model.ScriptHover;
        Vector3 _scriptFace;

        /// <summary>
        /// 연출용 정지 비행을 시작한다 (R-338): 제자리에 멈춰 face 쪽으로 몸을 돌리고, height(월드 높이)로 천천히 맞춘다.
        /// 업그레이드가 없어도 되고 스태미나가 닳지 않는다. EndScriptedHover로 푼다
        /// </summary>
        public void BeginScriptedHover(Vector3 face, float height)
        {
            if (!IsFlying || Model == null) return;
            _scriptFace = face;
            Model.ScriptHover = true;
            Model.ScriptHoverHeight = height;
            Model.WantHover = false;
            _flapRequested = false;
            input?.ConsumeFlap();
        }

        public void EndScriptedHover()
        {
            if (Model == null) return;
            Model.ScriptHover = false;
            Model.ScriptHoverHeight = float.NaN;
            _flapHeldFor = 0f;
            _hoverSpent = true; // 누르고 있던 날갯짓이 바로 정지 비행으로 이어지지 않게
        }

        /// <summary>연출 중 스틱 대신: 바라볼 쪽으로 천천히 몸을 돌린다</summary>
        Vector2 ScriptStick()
        {
            Vector3 to = _scriptFace - Model.Position;
            to.y = 0f;
            if (to.sqrMagnitude < 1f) return Vector2.zero;
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float diff = Mathf.DeltaAngle(Model.Yaw, want);
            return new Vector2(Mathf.Clamp(diff / 40f, -1f, 1f), 0f);
        }

        /// <summary>땅 밖에서 피해를 입는다 (걷어차임 등). 체력이 다하면 추락</summary>
        public void ApplyDamage(float damage)
        {
            if ((!IsFlying && !GroundFighting) || damage <= 0f) return;
            Model.TakeDamage(damage);
            Damaged?.Invoke(damage);
            if (Model.IsDead) EndFlight(ImpactType.Crashed, Model.Velocity);
        }

        Rigidbody _rb;
        bool _flapRequested;
        float _flapHeldFor;
        /// <summary>스태미나가 바닥나 정지 비행이 풀렸다: 버튼을 뗐다가 다시 눌러야 한다</summary>
        bool _hoverSpent;
        float _hoverBeatAt;
        /// <summary>코브라를 건 뒤 제동이나 당기기를 놓기 전까지는 다시 걸지 않는다</summary>
        bool _cobraLatched;
        /// <summary>이만큼 당겨야 끝까지 당긴 것 (코브라)</summary>
        const float CobraPull = 0.75f;
        Vector3 _runStart;
        Vector3 _parkPosition;

        /// <summary>도약 직후 이 시간 동안은 "땅 가까이 있음"만으로 땅에 닿은 것으로 치지 않는다 (발판에서 막 뛰어오른 순간)</summary>
        const float LaunchGrace = 0.4f;

        static readonly System.Collections.Generic.List<Vector3> _verts = new System.Collections.Generic.List<Vector3>();
        float _footDrop = -1f; // 모델에서 잰 발끝 깊이 (m). 음수 = 아직 못 잼
        int _footKey;
        float _nextFootCheck;
        float _launchTime = -10f;
        float _floorY;
        bool _hasFloor;

        /// <summary>
        /// 땅에 내려앉을 때 몸 가운데가 땅에서 떠 있는 높이 = 실제 모델의 발끝까지의 깊이.
        /// 모델을 못 쟀으면 몸 크기(bodyScale)에 맞춘 값. 나무·바위에 부딪히는 판정(collisionRadius)은 그대로다
        /// </summary>
        public float GroundClearance => _footDrop > 0f
            ? Mathf.Max(collisionRadius, _footDrop)
            : GroundClearanceFor(collisionRadius, transform.localScale.x);

        public static float GroundClearanceFor(float radius, float bodyScale) => radius * Mathf.Max(1f, bodyScale);

        /// <summary>
        /// 모델(Model 아래의 보이는 메시)에서 가장 낮은 점까지의 깊이를 잰다. 날개와 꼬리는 뺀다 (아래로 늘어져도 발이 아니다).
        /// Model 기준으로 재므로 몸의 출렁임·웅크림·기울기에 흔들리지 않는다. 모습이 바뀌었을 때만 다시 잰다
        /// </summary>
        public void MeasureFeet(bool force = false)
        {
            var model = transform.Find("Model");
            if (!model) return;
            var renderers = model.GetComponentsInChildren<MeshRenderer>(false);
            int key = renderers.Length * 31 + Mathf.RoundToInt(transform.localScale.x * 1000f);
            foreach (var r in renderers)
                if (r.enabled) key = key * 17 + r.GetInstanceID();
            if (!force && key == _footKey) return;
            _footKey = key;
            var legs = GetComponent<DragonLegs>();
            if (legs) legs.ToRest(); // 다리를 굽히거나 접은 채로 재지 않게

            float min = float.MaxValue;
            foreach (var r in renderers)
            {
                if (!r.enabled || IsWingOrTail(r.transform, model)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                if (mf.sharedMesh.isReadable)
                {
                    _verts.Clear();
                    mf.sharedMesh.GetVertices(_verts);
                    var toModel = model.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    foreach (var v in _verts) min = Mathf.Min(min, toModel.MultiplyPoint3x4(v).y);
                    continue;
                }
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    min = Mathf.Min(min, model.InverseTransformPoint(r.transform.TransformPoint(corner)).y);
                }
            }
            _footDrop = min < float.MaxValue ? Mathf.Max(0f, -min) * transform.lossyScale.y : -1f;
        }

        static bool IsWingOrTail(Transform t, Transform model)
        {
            for (; t && t != model; t = t.parent)
            {
                string n = t.name;
                if (n.StartsWith("Wing", System.StringComparison.OrdinalIgnoreCase) || n.StartsWith("Tail", System.StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("CarriedFood", System.StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>둥지·도움닫기 길에서 서는 높이: 바닥(또는 둥지 원판 윗면)에 발끝이 닿게</summary>
        float StandY(float distanceFromNest)
        {
            // 둥지 바닥은 길과 같은 높이로 깔려 있다: 둥지에서 발판 끝까지 같은 높이로 달린다 (둥지 턱에서 내려서지 않는다)
            if (!_hasFloor) return _parkPosition.y + (GroundClearance - collisionRadius);
            return _floorY + GroundClearance;
        }
        float _groundTime;
        float _airTime;
        DragonRecipe.Food.HabitatMap _waterMap;
        float _drown;      // 숨이 막혀 쌓인 피해 (모아서 한 번에 입힌다)
        float _drownTick;
        const float GroundSkin = 0.05f;
        /// <summary>이만큼 더 떠올라야 "지면에서 떨어짐"으로 본다 (닿았다 떨어졌다 깜빡임 방지)</summary>
        const float LiftOffMargin = 0.15f;
        /// <summary>떨어져 있던 시간이 이보다 짧으면 다시 닿아도 새 충격으로 치지 않는다</summary>
        const float ReimpactDelay = 0.25f;
        /// <summary>경로 검사를 이만큼 뒤에서 시작한다 (이미 면에 붙어 있을 때 엉뚱한 법선이 나오는 것 방지)</summary>
        const float CastBackoff = 0.1f;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            // SetStage가 먼저 불렸으면 (FlightCareBridge) 그 값을 유지
            if (Model == null) Model = new FlightModel(stage ? stage.FlightWithStats() : new FlightParams());
            Model.OnTrick = RaiseTrick;
            if (Stats == null) Stats = stage ? stage.stats.Clone() : new DragonStats();
            // [임시] 이미 만들어 둔 씬에도 흙 이펙트가 붙도록
            if (!GetComponent<GroundImpactFx>()) gameObject.AddComponent<GroundImpactFx>().controller = this;
            if (!GetComponent<WaterSplashFx>()) gameObject.AddComponent<WaterSplashFx>().controller = this;
            if (!GetComponent<DragonSfx>()) gameObject.AddComponent<DragonSfx>(); // 날갯짓·이륙 소리 (R-357)
        }

        /// <param name="flightOverride">굶주림 등이 반영된 수치. null이면 단계 기본값</param>
        /// <param name="stats">성체 모습 등이 반영된 능력치. null이면 단계 기본값</param>
        public void SetStage(DragonStageData data, FlightParams flightOverride = null, DragonStats stats = null)
        {
            stage = data;
            Stats = (stats ?? data.stats).Clone();
            float yaw = Model != null ? Model.Yaw : transform.eulerAngles.y;
            Model = new FlightModel(flightOverride ?? data.FlightWithStats(Stats));
            Model.OnTrick = RaiseTrick;
            Model.Reset(transform.position, yaw, 0f); // 대기 중 위치/방향 유지
            transform.localScale = Vector3.one * data.bodyScale;
            // 둥지에 서 있는 중이면 새 몸 크기에 맞춰 서는 높이를 다시 잡는다 (도움닫기를 시작하기 전에만)
            if (!IsFlying && RunUp != null && !RunUp.Started) Stand(_parkPosition, yaw);
        }

        void RaiseTrick(FlightTrick t) => Trick?.Invoke(t);

        /// <summary>둥지에 세워 둔다 (비행 안 함)</summary>
        /// <param name="runUpDistance">둥지에서 절벽 끝까지 거리. 0이면 바로 도약 구간</param>
        public void Park(Vector3 position, float yaw, float runUpDistance = 0f)
        {
            IsFlying = false;
            InField = false;
            IsUnderwater = false;
            IsInLava = false;
            RunUp = new RunUpModel(runUpDistance);
            _nestPark = position;
            Stand(position, yaw);
        }

        /// <summary>둥지 자리(position)에 몸 크기만큼 띄워 세운다</summary>
        void Stand(Vector3 position, float yaw)
        {
            _parkPosition = position;
            MeasureFeet();
            // 발판 바닥을 찾는다 (둥지 자리는 바닥에서 조금 떠 있는 점이다)
            _hasFloor = Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out var floor, 6f, ~0, QueryTriggerInteraction.Ignore);
            _floorY = floor.point.y;
            position.y = StandY(0f);
            _runStart = position;
            Model.Reset(position, yaw, 0f);
            if (!_rb) _rb = GetComponent<Rigidbody>();
            _rb.position = position;
            _rb.rotation = Quaternion.Euler(0, yaw, 0);
            transform.SetPositionAndRotation(position, _rb.rotation);
            UpdateAltitude();
        }

        /// <summary>도움닫기를 끝내고 도약한다 (판정은 RunUp 상태로 계산)</summary>
        public LaunchPlan Launch()
        {
            var plan = RunUp != null
                ? RunUp.Release(Model.Params)
                : RunUpModel.Evaluate(0f, 0f, 0f, Model.Params);
            // 들판에서 다시 날 때는 스태미나·체력·매단 먹이를 그대로 둔다
            if (InField) Model.Relaunch(_rb.position, Model.Yaw, plan);
            else Model.Launch(_rb.position, Model.Yaw, plan);
            InField = false;
            RunUp = null;
            _launchTime = Time.time;
            IsSinking = false;
            _groundTime = 0f;
            _airTime = ReimpactDelay;
            IsUnderwater = false;
            IsInLava = false;
            Breath = WaterRules.BreathSeconds;
            _drown = 0f;
            _drownTick = 0f;
            _waterMap ??= DragonRecipe.Food.HabitatMap.Scan(); // 연못 위치
            IsFlying = true;
            _eatUntil = -1f;
            _flapHeldFor = 0f;
            _hoverSpent = false;
            _cobraLatched = false;
            input?.ConsumeFlap();
            Launched?.Invoke(plan);
            return plan;
        }

        void Update()
        {
            // 비행 중일 때만 날갯짓을 가져간다 (대기 중 입력은 FlightSession이 이륙에 사용)
            if (IsFlying && input != null && input.ConsumeFlap())
                _flapRequested = true;
        }

        void FixedUpdate()
        {
            if (!IsFlying)
            {
                _flapRequested = false;
                if (InField)
                {
                    StepField(Time.fixedDeltaTime);
                    return;
                }
                // 모습이 바뀌면(성장 단계의 모델이 붙은 뒤) 발끝 높이를 다시 재고, 서 있는 중이면 높이를 맞춘다
                if (RunUp != null && Time.time >= _nextFootCheck)
                {
                    _nextFootCheck = Time.time + 0.25f;
                    float before = GroundClearance;
                    MeasureFeet();
                    if (!RunUp.Started && Mathf.Abs(GroundClearance - before) > 0.005f) Stand(_parkPosition, Model.Yaw);
                }
                StepRunUp(Time.fixedDeltaTime);
                return;
            }

            bool eating = IsEating;
            bool scripted = Model.ScriptHover;
            if (_flapRequested)
            {
                _flapRequested = false;
                if (!eating && !scripted) Flapped?.Invoke(Model.TryFlap());
            }

            float dt = Time.fixedDeltaTime;
            if (IsSinking)
            {
                StepSink(dt);
                return;
            }
            Vector2 move = scripted ? ScriptStick() : input && !eating ? input.Move : Vector2.zero;

            // 날갯짓을 꾹 누르면 정지 비행 (업그레이드를 배웠을 때만 모델이 받아 준다)
            bool held = input && !eating && !scripted && input.FlapHeld;
            _flapHeldFor = held ? _flapHeldFor + dt : 0f;
            if (!held) _hoverSpent = false;
            bool wasHovering = Model.Hovering;
            Model.WantHover = held && !_hoverSpent && _flapHeldFor >= HoverHoldTime;

            // 제동(웅크리기 키 = 왼쪽 Ctrl / 패드 B·LT): 누르면 감속, 누른 채 기수를 끝까지 당기면 코브라 기동 (누르는 동안 버틴다)
            bool highGHeld = !scripted && !eating && input && input.HighGHeld && Model.Params.Tricks.highGPitchBonus > 0f;
            bool brake = !scripted && !eating && input && input.BrakeHeld;
            bool pull = move.y >= CobraPull;
            Model.WantBrake = brake && !highGHeld;
            Model.HoldCobra = brake && pull;
            // 쿨빗: 코브라로 세운 뒤 제동만 놓고 계속 당긴다
            Model.PullThrough = !brake && pull && !scripted && !eating;
            if (!(brake && pull)) _cobraLatched = false;
            else if (!_cobraLatched && !highGHeld && !Model.InCobra)
            {
                // 걸린 뒤에는 놓기 전까지 다시 걸지 않는다 (속도가 모자라 안 걸렸으면 계속 노린다)
                _cobraLatched = Model.TryCobra();
                if (_cobraLatched) CobraStarted?.Invoke();
            }

            Vector3 from = Model.Position;
            Model.Step(dt, move, highGHeld);
            Vector3 to = Model.Position;

            if (Model.Hovering)
            {
                if (Time.time >= _hoverBeatAt)
                {
                    _hoverBeatAt = Time.time + Mathf.Max(0.2f, Model.Params.idealFlapInterval * 0.7f);
                    HoverBeat?.Invoke();
                }
            }
            else if (wasHovering && held) _hoverSpent = true;

            Vector3 delta = to - from;
            float dist = delta.magnitude;
            bool touching = false;
            Vector3 touchPoint = default, touchNormal = Vector3.up, touchVelocity = Model.Velocity;
            // 연못: 잠수할 만큼 깊은 곳에서는 바닥(지면)에 부딪히지 않고 물속으로 들어간다
            // 용암 웅덩이도 같은 그릇 모양이다 (더 얕다): 둘 중 깊은 쪽에 빠진다
            var ponds = _waterMap != null ? _waterMap.ponds : null;
            float waterDepth = WaterRules.DepthAt(ponds, to);
            float lavaDepth = LavaAt(to);
            float depth = Mathf.Max(waterDepth, lavaDepth);
            bool lavaHere = lavaDepth > waterDepth;
            RaycastHit hit = default;
            bool hitSomething = dist > 0.0001f && SweepPath(from, delta / dist, dist, out hit);
            if (hitSomething && FlightRules.IsGround(hit.normal) && hit.point.y <= WaterSurfaceY + 0.3f
                && WaterRules.CanDive(Mathf.Max(WaterRules.DepthAt(ponds, hit.point), LavaAt(hit.point))))
                hitSomething = false;
            if (hitSomething)
            {
                Vector3 velocity = Model.Velocity;
                if (!FlightRules.IsGround(hit.normal))
                {
                    // 나무·바위 옆면 같은 벽에 박음 → 바로 추락
                    Model.Position = hit.point + hit.normal * collisionRadius;
                    _rb.MovePosition(Model.Position);
                    EndFlight(ImpactType.Crashed, velocity);
                    return;
                }

                // 지면에 닿음: 지면 위에 올려놓고 미끄러진다 (세게 닿으면 체력이 크게 깎임)
                to.y = Mathf.Max(to.y, hit.point.y + GroundClearance);
                Model.Position = to;
                touching = true;
                touchPoint = hit.point;
                touchNormal = hit.normal;
                touchVelocity = velocity;
            }

            // 물속: 그릇 모양 바닥 위에 머문다 (가장자리로 갈수록 얕아져 자연스럽게 물 밖으로 나온다)
            bool wasWet = IsUnderwater;
            if (depth > 0f || wasWet)
            {
                float floor = WaterSurfaceY - depth + collisionRadius;
                if (to.y < floor)
                {
                    to.y = floor;
                    Model.Position = to;
                    if (Model.VerticalSpeed < 0f) Model.VerticalSpeed = 0f;
                }
            }
            bool wet = WaterRules.IsWet(depth, to.y, collisionRadius, WaterSurfaceY);
            if (wet != wasWet)
            {
                IsUnderwater = wet;
                IsInLava = wet && lavaHere;
                float strength = Mathf.Clamp01(touchVelocity.magnitude / 30f);
                Splashed?.Invoke(new Vector3(to.x, WaterSurfaceY, to.z), wet, strength);
                if (wet) Model.EnterWater(WaterRules.EntrySpeedKeep);
                else Model.ExitWater(WaterRules.ExitHop);
            }
            Model.Submerged = wet;
            Model.SurfaceGap = WaterSurfaceY - to.y;

            // 물에서 스태미나가 다하면 힘이 빠져 가라앉는다 (조종이 듣지 않고, 다 가라앉으면 비행이 끝난다)
            if (WaterRules.Exhausted(wet, Model.Stamina))
            {
                Model.Position = to;
                BeginSink();
                return;
            }

            // 숨: 머리까지 잠겨 있으면 줄고, 다하면 체력이 깎인다 (피해는 0.5초마다 모아서 → 체력 바가 움찔)
            // 용암: 숨은 줄지 않고, 빠져 있는 동안 체력이 계속 탄다 (같은 0.5초 묶음으로 깎는다)
            if (wet) IsInLava = lavaHere;
            Breath = WaterRules.StepBreath(Breath, WaterRules.HeadUnder(wet && !IsInLava, Model.SurfaceGap), dt);
            _drown += WaterRules.DrownDamage(Breath, Model.Params.maxHealth, dt);
            _drown += LavaRules.BurnDamage(wet && IsInLava, Model.Params.maxHealth, dt);
            _drownTick -= dt;
            if (_drownTick <= 0f)
            {
                _drownTick = 0.5f;
                if (_drown > 0f)
                {
                    float dmg = _drown;
                    _drown = 0f;
                    Model.Position = to;
                    ApplyDamage(dmg);
                    if (!IsFlying) return;
                }
            }

            _rb.MovePosition(to);
            _rb.MoveRotation(Model.Rotation);
            UpdateAltitude();
            if (wet)
            {
                // 물속에서는 지면 판정을 하지 않는다 (미끄러짐·착지·충격 없음)
                Altitude = Mathf.Max(0f, to.y - (WaterSurfaceY - depth));
                Model.Grounded = false;
                _groundTime = 0f;
                _airTime = ReimpactDelay;
                return;
            }

            // 지면에 붙어 있는 동안 유예 시간을 센다. 날갯짓 등으로 충분히 떠오르면 초기화
            // 깊은 물 위에서는 수면 근처를 땅으로 치지 않는다 (그대로 가라앉아 물속으로 들어가게)
            float clearance = GroundClearance;
            if (!touching && Altitude <= clearance + GroundSkin && !WaterRules.CanDive(depth) && Time.time - _launchTime >= LaunchGrace)
            {
                touching = true;
                touchPoint = Model.Position + Vector3.down * Altitude;
                // 몸이 큰 드래곤: 배와 다리가 땅에 묻히기 전에 발끝 높이에서 멈춘다
                if (Altitude < clearance)
                {
                    to.y += clearance - Altitude;
                    Model.Position = to;
                    _rb.MovePosition(to);
                    Altitude = clearance;
                }
            }
            Model.Grounded = touching;
            if (touching)
            {
                if (_groundTime <= 0f) _skidStartSpeed = Model.Speed;
                if (_groundTime <= 0f && _airTime >= ReimpactDelay && Model.CanBounce
                    && FlightRules.GroundImpactDamage(touchVelocity, touchNormal, Model.Params) > Model.Params.touchDamage + 0.5f)
                {
                    // 튕겨 오르기 (업그레이드): 세게 부딪히면 다치지 않고 위로 튕긴다. 흙은 튀지만 미끄러지지 않는다
                    Model.Bounce();
                    LastGroundImpactDamage = 0f;
                    TouchedGround?.Invoke(touchPoint, touchNormal, 1f);
                    to = Model.Position + Vector3.up * 0.3f;
                    Model.Position = to;
                    _rb.MovePosition(to);
                    _launchTime = Time.time; // 막 튕긴 순간은 땅 가까이 있어도 닿은 것으로 치지 않는다
                    _groundTime = 0f;
                    _airTime = 0f;
                    Model.Grounded = false;
                    return;
                }
                if (_groundTime <= 0f && _airTime >= ReimpactDelay)
                {
                    // 새로 닿음: 각도·속도만큼 피해 + 감속 + 흙 이펙트
                    float damage = Model.TakeGroundImpact(touchVelocity, touchNormal);
                    float strength = Model.Touchdown(touchVelocity, touchNormal);
                    LastGroundImpactDamage = damage;
                    TouchedGround?.Invoke(touchPoint, touchNormal, strength);
                    Damaged?.Invoke(damage);
                }
                _airTime = 0f;
                Model.Skid(dt); // 미끄러지는 동안에도 조금씩 깎인다
                if (Model.IsDead)
                {
                    EndFlight(ImpactType.Crashed, touchVelocity);
                    return;
                }
                _groundTime += dt;
                // 속도가 남아 있는 한 미끄러지며 계속 난다. 완전히 멈춰야 착지로 끝난다
                if (Model.Stopped)
                {
                    // 들판 착지 (업그레이드): 다시 날기 횟수가 남았으면 그 자리에 서서 달려 다시 난다
                    if (Model.CanReflight || CanGroundFight(Model.Position)) LandInField();
                    else EndFlight(ImpactType.Landed, Model.Velocity);
                    return;
                }
            }
            else
            {
                _airTime += dt;
                if (Altitude > clearance + GroundSkin + LiftOffMargin) _groundTime = 0f;
            }

            if (to.y < killY)
            {
                IsFlying = false;
                Impacted?.Invoke(ImpactType.Crashed, Model.Velocity);
            }
        }

        /// <summary>이 자리의 용암 깊이 (용암 밖이면 0)</summary>
        public float LavaAt(Vector3 p)
        {
            var lavas = _waterMap != null ? _waterMap.lavas : null;
            if (lavas == null || lavas.Count == 0) return 0f;
            return Mathf.Min(LavaRules.Depth, WaterRules.DepthAt(lavas, p, LavaRules.Depth));
        }

        /// <summary>물에서 스태미나가 다해 가라앉는 중 (조종 불가)</summary>
        public bool IsSinking { get; private set; }
        /// <summary>가라앉기 시작한 순간</summary>
        public event Action SinkStarted;
        float _sinkTime, _nextBubble;

        void BeginSink()
        {
            if (IsSinking) return;
            IsSinking = true;
            IsUnderwater = true;
            _sinkTime = 0f;
            _nextBubble = 0f;
            _flapRequested = false;
            Model.WantHover = false;
            Model.Wind = Vector3.zero;
            SinkStarted?.Invoke();
        }

        /// <summary>
        /// 가라앉기: 앞으로 가던 힘이 빠르게 죽고, 몸이 기울며 강바닥 쪽으로 내려간다. 공기 방울이 뽀글뽀글 올라온다.
        /// <see cref="WaterRules.SinkTime"/>이 지나면 비행이 끝난다.
        /// </summary>
        void StepSink(float dt)
        {
            _sinkTime += dt;
            var pos = Model.Position;
            var ponds = _waterMap != null ? _waterMap.ponds : null;
            float depth = Mathf.Max(WaterRules.DepthAt(ponds, pos), LavaAt(pos));
            Model.Speed = Mathf.MoveTowards(Model.Speed, 0f, 10f * dt);
            var flat = Model.Forward;
            flat.y = 0f;
            pos += flat * (Model.Speed * dt);
            pos.y = WaterRules.SinkY(pos.y, depth, dt, WaterSurfaceY);
            // 힘이 빠져 고개를 떨구고 옆으로 천천히 돈다
            Model.Pitch = Mathf.MoveTowards(Model.Pitch, -25f, 40f * dt);
            Model.Bank = Mathf.MoveTowards(Model.Bank, 70f, 28f * dt);
            Model.Position = pos;
            Model.Submerged = true;
            Model.SurfaceGap = WaterSurfaceY - pos.y;
            _rb.MovePosition(pos);
            _rb.MoveRotation(Model.Rotation);
            Altitude = Mathf.Max(0f, pos.y - (WaterSurfaceY - depth));

            // 공기 방울: 처음엔 많이, 갈수록 드문드문
            _nextBubble -= dt;
            if (_nextBubble <= 0f)
            {
                _nextBubble = Mathf.Lerp(0.05f, 0.22f, Mathf.Clamp01(_sinkTime / WaterRules.SinkTime));
                float scale = transform.localScale.x;
                var at = pos + UnityEngine.Random.insideUnitSphere * (0.8f * scale) + Vector3.up * (0.4f * scale);
                float size = UnityEngine.Random.Range(0.12f, 0.38f);
                DragonRecipe.Skills.SkillFx.Puff(at, Vector3.up * UnityEngine.Random.Range(2.2f, 4.2f) + UnityEngine.Random.insideUnitSphere * 0.5f,
                    size, size * 1.6f, 1.1f, IsInLava ? new Color(0.28f, 0.22f, 0.2f, 0.8f) : new Color(0.85f, 0.95f, 1f, 0.75f));
            }

            if (_sinkTime >= WaterRules.SinkTime) EndFlight(ImpactType.Crashed, Vector3.down * WaterRules.SinkSpeed);
        }

        void EndFlight(ImpactType type, Vector3 velocity)
        {
            IsSinking = false;
            IsFlying = false;
            InField = false;
            IsUnderwater = false;
            Model.Submerged = false;
            _groundTime = 0f;
            if (type == ImpactType.Landed)
                _rb.MoveRotation(Quaternion.Euler(0, Model.Yaw, 0));
            Impacted?.Invoke(type, velocity);
        }

        /// <summary>들판에 내려앉아 선다: 비행은 이어지고(결과는 아직), 도움닫기로 다시 날 수 있다</summary>
        void LandInField()
        {
            IsFlying = false;
            InField = true;
            _groundTime = 0f;
            _flapHeldFor = 0f;
            Model.Speed = 0f;
            Model.VerticalSpeed = 0f;
            Model.Pitch = 0f;
            Model.Bank = 0f;
            Model.WantHover = false;
            Model.Grounded = true;
            RunUp = new RunUpModel(FieldRunUpDistance);
            _runStart = Model.Position;
            _parkPosition = Model.Position;
            _rb.MoveRotation(Quaternion.Euler(0, Model.Yaw, 0));
            input?.ConsumeFlap();
            FieldLanded?.Invoke();
        }

        /// <summary>지상전: 둥지 둘레가 아닌 곳이면 들판에 내려앉아 싸울 수 있다</summary>
        bool CanGroundFight(Vector3 p) =>
            GroundCombat && new Vector2(p.x - _nestPark.x, p.z - _nestPark.z).magnitude > NestLandingRadius;

        /// <summary>
        /// 들판에 서 있는 동안: 쉬고(스태미나·피로), 달리기 전에는 몸을 돌릴 수 있고, 달리면 앞으로 나간다.
        /// 지상전이면 막대기 앞뒤로 땅 위를 걸어 다닌다 (지형을 따라, 가파른 데는 못 오른다)
        /// </summary>
        void StepField(float dt)
        {
            Model.Rest(dt);
            if (RunUp == null) return;
            if (!RunUp.Started && input)
            {
                float turn = input.Move.x;
                if (Mathf.Abs(turn) > 0.1f)
                {
                    Model.Yaw += turn * FieldTurnRate * dt;
                    _rb.MoveRotation(Quaternion.Euler(0, Model.Yaw, 0));
                }
                if (GroundCombat) Walk(input.Move.y, dt);
                _runStart = Model.Position;
                return;
            }
            StepRunUp(dt);
        }

        /// <summary>지상전 걷기: 앞(+)·뒤(-)로 걷는다. 앞이 막혔거나 너무 가파르면 멈춘다</summary>
        void Walk(float move, float dt)
        {
            if (Mathf.Abs(move) < 0.15f) return;
            float scale = Mathf.Max(1f, transform.localScale.x);
            float speed = WalkSpeed * scale * (move > 0f ? move : move * BackWalk);
            Vector3 forward = Quaternion.Euler(0, Model.Yaw, 0) * Vector3.forward;
            Vector3 pos = Model.Position + forward * (speed * dt);
            float y = FieldStandY(pos);
            if (y - Model.Position.y > 1.2f * scale) return; // 벽·바위
            if (Physics.Raycast(Model.Position + Vector3.up * collisionRadius, forward * Mathf.Sign(speed), collisionRadius * 1.5f + Mathf.Abs(speed) * dt,
                    ~0, QueryTriggerInteraction.Ignore))
                return;
            pos.y = y;
            Model.Position = pos;
            _rb.MovePosition(pos);
        }

        /// <summary>들판에서 발이 닿는 높이 (지형을 따라)</summary>
        float FieldStandY(Vector3 pos)
        {
            return Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point.y + GroundClearance
                : pos.y;
        }

        /// <summary>둥지에서 절벽 끝 방향으로 달린다 (땅 위, 높이 고정)</summary>
        void StepRunUp(float dt)
        {
            if (RunUp == null || !RunUp.Started) return;
            RunUp.Step(dt, Model.Params);
            Vector3 forward = Quaternion.Euler(0, Model.Yaw, 0) * Vector3.forward;
            Vector3 pos = _runStart + forward * RunUp.Distance;
            pos.y = InField ? FieldStandY(pos) : StandY(RunUp.Distance); // 발판 바닥(들판이면 지형)을 딛고 달린다
            Model.Position = pos;
            _rb.MovePosition(pos);
        }

        /// <summary>비행 중이 아닐 때 자세를 바꾼다 (예: 추락 후 쓰러진 모습)</summary>
        public void SetRestPose(Quaternion rotation)
        {
            if (IsFlying) return;
            _rb.rotation = rotation;
            transform.rotation = rotation;
        }

        /// <summary>
        /// 이동 경로 검사. SphereCast를 그대로 쓰면 지면을 스치며 날 때 오판이 생긴다.
        /// - 시작부터 면과 겹치면 점이 (0,0,0), 법선이 진행 반대 방향(수평)으로 나와 "벽"으로 판정됨
        /// - 바위·절벽 모서리를 스치면 법선이 옆으로 누워, 윗면인데도 "벽"으로 판정됨
        /// 그래서 시작점을 살짝 물리고, 겹침은 아래 지면으로, 모서리는 실제 면 법선으로 다시 본다.
        /// </summary>
        bool SweepPath(Vector3 from, Vector3 dir, float dist, out RaycastHit hit)
        {
            Vector3 origin = from - dir * CastBackoff;
            if (!Physics.SphereCast(origin, collisionRadius, dir, out hit, dist + CastBackoff,
                    ~0, QueryTriggerInteraction.Ignore))
                return false;

            if (hit.distance <= 0f)
            {
                // 시작부터 겹침: 점·법선을 믿을 수 없다 → 바로 아래 지면에 붙은 것으로 처리
                if (Physics.Raycast(from + Vector3.up * collisionRadius, Vector3.down, out var down,
                        collisionRadius * 3f, ~0, QueryTriggerInteraction.Ignore)
                    && FlightRules.IsGround(down.normal))
                {
                    hit = down;
                    return true;
                }
                return false;
            }

            // 멀어지는 쪽 면(뒤로 물린 구간에서 걸린 것)은 부딪힌 게 아니다
            if (Vector3.Dot(hit.normal, dir) >= 0f) return false;

            if (!FlightRules.IsGround(hit.normal))
            {
                // 모서리 접촉일 수 있다: 닿은 점을 향해 레이를 쏴 실제 면의 법선을 얻는다
                Vector3 center = origin + dir * hit.distance;
                Vector3 toPoint = hit.point - center;
                if (toPoint.sqrMagnitude > 1e-6f &&
                    hit.collider.Raycast(new Ray(center, toPoint.normalized), out var face, collisionRadius * 2f) &&
                    FlightRules.IsGround(face.normal))
                    hit.normal = face.normal;
            }
            return true;
        }

        void UpdateAltitude()
        {
            Altitude = Physics.Raycast(Model.Position, Vector3.down, out var hit, 1000f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.distance
                : Model.Position.y;
        }
    }
}
