using UnityEngine;

namespace DragonRecipe.Flight
{
    public enum FlapOutcome
    {
        /// <summary>스태미나 부족으로 실패</summary>
        Failed,
        Normal,
        /// <summary>리듬에 맞춘 날갯짓</summary>
        Perfect
    }

    /// <summary>업그레이드 비행 기술이 터진 순간 (연출용, R-347)</summary>
    public enum FlightTrick
    {
        /// <summary>두 번째 숨: 바닥난 스태미나가 다시 차오름</summary>
        SecondWind,
        /// <summary>땅에 부딪혀 튕겨 오름</summary>
        Bounce,
        /// <summary>하이 G 턴 진입</summary>
        HighGTurn,
        /// <summary>리듬 날갯짓: 다음 날갯짓이 공짜가 됨</summary>
        FreeFlapReady,
        /// <summary>공짜 날갯짓을 씀</summary>
        FreeFlap,
        /// <summary>완벽한 도약: 스태미나가 넘치게 참</summary>
        PerfectLaunch
    }

    /// <summary>
    /// 드래곤 비행 계산 (MonoBehaviour 없음 → 테스트 가능).
    /// - 기수를 내리면 중력이 속도로 바뀌어 빨라지고, 올리면 속도를 잃는다.
    /// - 양력은 속도² 에 비례. 어린 드래곤은 양력이 모자라 날갯짓으로 보충해야 한다.
    /// </summary>
    public class FlightModel
    {
        public FlightParams Params { get; private set; }

        public Vector3 Position;
        /// <summary>수평 진행 방향 (deg)</summary>
        public float Yaw;
        /// <summary>기수 각도 (deg, + = 위)</summary>
        public float Pitch;
        /// <summary>시각용 기울기 (deg, + = 오른쪽으로 기움)</summary>
        public float Bank;
        /// <summary>기수 방향 속도 (m/s)</summary>
        public float Speed;
        /// <summary>양력 부족/날갯짓으로 생기는 추가 수직 속도 (m/s)</summary>
        public float VerticalSpeed;
        public float Stamina;
        /// <summary>
        /// 넘치는 스태미나 (완벽한 도약·두 번째 숨). 스태미나 상한 위에 따로 쌓여 있다가, 스태미나가 줄면 먼저 들어가 채운다
        /// → 넘친 몫이 먼저 닳는다. HUD는 스태미나 바 끝에 흰색으로 덧붙여 보인다
        /// </summary>
        public float Overflow;
        /// <summary>이번 비행에서 쓴 두 번째 숨 횟수</summary>
        public int SecondWindsUsed { get; private set; }
        /// <summary>이번 비행에서 땅에 내려앉았다 다시 난 횟수 (들판 착지)</summary>
        public int ReflightsUsed { get; private set; }
        /// <summary>들판 착지로 다시 날 수 있는 횟수가 남았다</summary>
        public bool CanReflight => ReflightsUsed < Tricks.reflights;
        /// <summary>리듬 날갯짓: 다음 날갯짓은 스태미나를 쓰지 않는다</summary>
        public bool FreeFlapReady { get; private set; }
        /// <summary>기술이 터짐 (연출용). 컨트롤러가 이어 준다</summary>
        public System.Action<FlightTrick> OnTrick;
        FlightTricks Tricks => Params.Tricks;
        int _perfectChain;
        public bool InHighGTurn { get; private set; }
        float _lastBounce = float.NegativeInfinity;
        /// <summary>
        /// 공중에 오래 있을수록 쌓이는 피로 (스태미나 단위). 스태미나는 최대치에서 피로를 뺀 만큼까지만 찬다.
        /// 활공으로 아무리 아껴도 비행은 언젠가 끝난다. 먹이를 공중에서 먹으면 조금 풀린다
        /// </summary>
        public float Fatigue;
        /// <summary>지금 채울 수 있는 스태미나 상한 (최대치 − 피로)</summary>
        public float StaminaCeiling => Mathf.Max(0f, Params.maxStamina - Fatigue);
        public float Health;
        public float Time { get; private set; }
        public int PerfectFlapCount { get; private set; }
        /// <summary>발톱에 매단 먹이 무게 합</summary>
        public float Payload;
        /// <summary>잠깐 붙은 추가 속도 (연속 사냥 보상). 남은 시간 동안 최고 속도를 그만큼 넘을 수 있다</summary>
        public float BoostSpeed { get; private set; }
        public float BoostTimeLeft { get; private set; }
        public bool IsBoosting => BoostTimeLeft > 0f;
        /// <summary>이번 비행을 모두 완벽하게 출발했다 (최고 속도 달리기 + 완벽한 도약): 내리꽂을 때 더 빨라진다</summary>
        public bool PerfectLaunch { get; private set; }
        /// <summary>물속에 있음: 양력·중력 대신 헤엄 규칙으로 움직인다 (<see cref="WaterRules"/>)</summary>
        public bool Submerged;
        /// <summary>땅에 닿아 미끄러지는 중 (컨트롤러가 매 걸음 알려 준다). 땅에서는 스태미나가 회복되지 않는다</summary>
        public bool Grounded;
        /// <summary>땅에서 미끄러지다 멈췄다 (속도가 최저 속도까지 떨어짐). 이때 비행이 착지로 끝난다</summary>
        public bool Stopped => Speed <= Params.minSpeed + 0.05f;
        /// <summary>물속일 때 수면에서 몸 중심까지 깊이 (m). 수면 가까이 오면 더 떠오르지 않고 둥둥 뜬다</summary>
        public float SurfaceGap = float.PositiveInfinity;
        /// <summary>공중에서 몸을 함께 실어 나르는 바람 (m/s, 월드). 먼 둥지를 둘러싼 폭풍 장벽 등. 물속에서는 받지 않는다</summary>
        public Vector3 Wind;

        /// <summary>
        /// 몸만 드는 각도 (deg, + = 기수 위). 가는 방향(<see cref="Forward"/>)은 그대로 두고 보이는 자세만 세운다.
        /// 코브라 기동과 정지 비행 제동에서 쓴다
        /// </summary>
        public float PoseAngle { get; private set; }
        /// <summary>코브라 기동 중 (몸을 세워 급제동)</summary>
        public bool InCobra => _cobraAge >= 0f;
        /// <summary>코브라 기동을 계속 버틴다 (제동을 누른 채 기수를 당기고 있다). 조종 쪽이 매 걸음 넣어 준다</summary>
        public bool HoldCobra;
        /// <summary>코브라 중 제동은 놓고 기수만 끝까지 당기고 있음 → 몸을 다 세웠으면 쿨빗으로 넘어간다</summary>
        public bool PullThrough;
        /// <summary>제동을 누르고 있다: 날개를 펴 천천히 감속한다. 조종 쪽이 매 걸음 넣어 준다</summary>
        public bool WantBrake;
        /// <summary>쿨빗으로 뒤로 한 바퀴 도는 중</summary>
        public bool InKulbit => _cobraAge >= 0f && _cobraAge >= _kulbitAt && !_kulbitDone;
        /// <summary>쿨빗 진행 (0~1, 도는 중이 아니면 0). 연출이 읽는다</summary>
        public float KulbitProgress => InKulbit ? Mathf.Clamp01((_cobraAge - _kulbitAt) / Mathf.Max(0.1f, Params.kulbitDuration)) : 0f;
        /// <summary>쿨빗을 시작함 (연출·소리)</summary>
        public event System.Action KulbitStarted;
        /// <summary>코브라를 시작한 뒤 흐른 시간 (초, 기동 중이 아니면 -1). 연출이 읽는다</summary>
        public float CobraTime => _cobraAge;
        /// <summary>코브라에서 몸을 다시 눕히는 진행 (0 = 아직 버티는 중, 1 = 다 눕힘). 연출이 읽는다</summary>
        public float CobraRecover
        {
            get
            {
                if (_cobraAge < 0f || _cobraAge < _cobraReleaseAt) return 0f;
                float fall = Mathf.Max(0.05f, Mathf.Max(0.1f, Params.cobraDuration) * (1f - CobraBrakePart));
                return Mathf.Clamp01((_cobraAge - _cobraReleaseAt) / fall);
            }
        }
        /// <summary>지금 제동 중 (날개를 펴 공기를 받는다). 연출이 읽는다</summary>
        public bool Braking { get; private set; }
        /// <summary>정지 비행 중</summary>
        public bool Hovering { get; private set; }
        /// <summary>정지 비행을 원한다 (날갯짓을 꾹 누르고 있다). 조종 쪽이 매 걸음 넣어 준다</summary>
        public bool WantHover;

        /// <summary>코브라를 시작한 뒤 흐른 시간 (-1 = 기동 중 아님)</summary>
        float _cobraAge = -1f;
        /// <summary>몸을 다시 눕히기 시작한 때 (_cobraAge 기준, 무한 = 아직 버티는 중)</summary>
        float _cobraReleaseAt = float.PositiveInfinity;
        float _cobraTarget;
        /// <summary>코브라를 건 순간의 몸 각도 (제동하며 든 자세에서 이어서 세운다)</summary>
        float _cobraFromPose;
        /// <summary>쿨빗을 시작한 때 (_cobraAge 기준, 무한 = 안 함)</summary>
        float _kulbitAt = float.PositiveInfinity;
        /// <summary>쿨빗으로 한 바퀴를 다 돌았다 (남은 것은 기수를 자리 잡는 마무리)</summary>
        bool _kulbitDone;
        float _cobraDecel;
        const float PoseReturnRate = 240f;

        /// <summary>외골수 사냥: 지금 들고 있는 마리 수에 따른 드는 힘 배율 (사냥 쪽이 매단 먹이가 바뀔 때 넣어 준다)</summary>
        public float CarryBonus = 1f;
        /// <summary>매단 무게 / 드는 힘 (0 = 빈 발톱)</summary>
        public float LoadFactor => Mathf.Max(0f, Payload) / Mathf.Max(0.01f, Params.carryStrength * Mathf.Max(0.01f, CarryBonus));
        public float LiftLoadMultiplier => 1f - Mathf.Min(0.8f, LoadFactor * Params.payloadLiftPenalty);
        public float FlapLoadMultiplier => 1f - Mathf.Min(0.7f, LoadFactor * Params.payloadFlapPenalty);
        public float TurnLoadMultiplier => 1f - Mathf.Min(0.6f, LoadFactor * Params.payloadTurnPenalty);

        float _lastFlapTime = float.NegativeInfinity;
        float _lastExertTime = float.NegativeInfinity;

        /// <summary>
        /// 힘을 쓰는 동작(코브라 기동, 하이 G 턴, 브레스, 구체)을 했다: 날갯짓처럼 그 뒤 잠깐(staminaRegenDelay)은 스태미나가 차지 않는다
        /// </summary>
        public void Exert() => _lastExertTime = Time;
        /// <summary>지금 옆으로 도는 속도 (deg/s). 계속 밀면 빨라진다</summary>
        float _rollRate;
        /// <summary>선회 탄력: 크게 기울인 채 돈 각도 (deg)</summary>
        float _turnAccum;
        const float RollInputDeadzone = 0.05f;

        const float StallNoseDownPitch = -30f;
        const float StallNoseDropRate = 45f;

        public FlightModel(FlightParams p)
        {
            Params = p;
            Fatigue = HungerFatigue(p);
            Stamina = StaminaCeiling;
        }

        /// <summary>배고파서 처음부터 쌓여 있는 피로 (최대 스태미나의 hungerStaminaLoss, 절반까지)</summary>
        public static float HungerFatigue(FlightParams p) => p.maxStamina * Mathf.Clamp(p.hungerStaminaLoss, 0f, 0.5f);

        public Vector3 Forward => ForwardOf(Pitch, Yaw);
        public Vector3 Velocity => Forward * Speed + Vector3.up * VerticalSpeed;
        public Quaternion Rotation => Quaternion.Euler(-(Pitch + PoseAngle), Yaw, -Bank);
        public bool IsStalling => !Hovering && Speed < Params.stallSpeed;
        /// <summary>얼마나 깊이 하강 중인지 (0 = 수평 이상, 1 = 숙일 수 있는 한계 이상)</summary>
        public float DiveFactor
        {
            get
            {
                float full = Mathf.Sin(Mathf.Clamp(Params.maxPitchDown, 1f, 90f) * Mathf.Deg2Rad);
                return Mathf.Clamp01(-Mathf.Sin(Pitch * Mathf.Deg2Rad) / full);
            }
        }
        /// <summary>기수가 수직을 넘어가 등이 땅을 향함 (공중제비 윗부분)</summary>
        public bool IsInverted => Pitch > 90f || Pitch < -90f;
        /// <summary>기수 방향 (Quaternion 없이 계산: Euler(-pitch, yaw, *) * forward 와 같다)</summary>
        public static Vector3 ForwardOf(float pitch, float yaw)
        {
            float p = pitch * Mathf.Deg2Rad, y = yaw * Mathf.Deg2Rad;
            float cp = Mathf.Cos(p);
            return new Vector3(cp * Mathf.Sin(y), Mathf.Sin(p), cp * Mathf.Cos(y));
        }

        /// <summary>
        /// 몸의 앞·위·오른쪽 축 (<see cref="Rotation"/>과 같은 자세). bank + = 오른쪽 날개가 아래.
        /// </summary>
        public static void BodyAxes(float pitch, float yaw, float bank, out Vector3 forward, out Vector3 up, out Vector3 right)
        {
            float p = pitch * Mathf.Deg2Rad, y = yaw * Mathf.Deg2Rad, b = bank * Mathf.Deg2Rad;
            float cp = Mathf.Cos(p), sp = Mathf.Sin(p), cy = Mathf.Cos(y), sy = Mathf.Sin(y), cb = Mathf.Cos(b), sb = Mathf.Sin(b);
            forward = new Vector3(cp * sy, sp, cp * cy);
            var right0 = new Vector3(cy, 0f, -sy);           // 기울기 0일 때 오른쪽
            var up0 = new Vector3(-sp * sy, cp, -sp * cy);   // 기울기 0일 때 위
            right = cb * right0 - sb * up0;
            up = sb * right0 + cb * up0;
        }

        /// <summary>
        /// 기수를 몸 기준으로 든다: 앞 방향이 몸의 "위"(등 쪽)로 돈다.
        /// 왼쪽으로 90도 기울인 채 당기면 하늘이 아니라 왼쪽으로 돈다. 기울기가 0이면 예전처럼 기수만 오르내린다.
        /// 결과는 다시 (기수, 방향, 기울기)로 나누되, 지난 값과 가장 이어지는 쪽을 고른다 (공중제비 중 뒤집힌 표현 유지).
        /// </summary>
        public static void PitchInBody(ref float pitch, ref float yaw, ref float bank, float degrees, bool allowLoops)
        {
            if (degrees == 0f) return;
            if (Mathf.Abs(Mathf.DeltaAngle(0f, bank)) < 0.01f)
            {
                pitch += degrees;
                return;
            }
            BodyAxes(pitch, yaw, bank, out var f, out var u, out var r);
            float a = degrees * Mathf.Deg2Rad;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            var f2 = f * ca + u * sa;

            float p1 = Mathf.Asin(Mathf.Clamp(f2.y, -1f, 1f)) * Mathf.Rad2Deg;
            float flat = Mathf.Sqrt(f2.x * f2.x + f2.z * f2.z);
            float y1 = flat > 1e-4f ? Mathf.Atan2(f2.x, f2.z) * Mathf.Rad2Deg : yaw;
            // 거의 수직(75도 넘게)이면 기수 방향으로는 방향을 정하기 어렵다 (조금만 옆으로 비껴도 방향 값이 반 바퀴 돈다).
            // 그동안은 방향을 그대로 두고 기수가 90도를 넘어가게 한다 (예전 공중제비처럼). 카메라가 휙 돌지 않는다
            bool nearVertical = flat < 0.26f;

            // 같은 자세의 두 표현: (p, y, b) 와 뒤집힌 (180 - p, y + 180, b + 180)
            int n = allowLoops ? 2 : 1;
            System.Span<float> cp = stackalloc float[2]; // 매 걸음 불리므로 힙에 만들지 않는다
            System.Span<float> cy = stackalloc float[2];
            System.Span<float> cb = stackalloc float[2];
            System.Span<float> cost = stackalloc float[2];
            for (int k = 0; k < n; k++)
            {
                if (nearVertical)
                {
                    cy[k] = yaw + (k == 0 ? 0f : 180f);
                    float yr = cy[k] * Mathf.Deg2Rad;
                    cp[k] = Mathf.Atan2(f2.y, f2.x * Mathf.Sin(yr) + f2.z * Mathf.Cos(yr)) * Mathf.Rad2Deg;
                }
                else
                {
                    cp[k] = k == 0 ? p1 : Mathf.DeltaAngle(0f, 180f - p1);
                    cy[k] = yaw + Mathf.DeltaAngle(yaw, k == 0 ? y1 : y1 + 180f); // 방향은 이어지게 (한 바퀴 넘게 쌓인 값 유지)
                }
                BodyAxes(cp[k], cy[k], 0f, out _, out var up0, out var right0);
                cb[k] = Mathf.Atan2(-Vector3.Dot(r, up0), Vector3.Dot(r, right0)) * Mathf.Rad2Deg;
                cost[k] = Mathf.Abs(Mathf.DeltaAngle(pitch, cp[k])) + Mathf.Abs(Mathf.DeltaAngle(yaw, cy[k]))
                          + Mathf.Abs(Mathf.DeltaAngle(bank, cb[k]));
            }
            int best = n > 1 && cost[1] < cost[0] ? 1 : 0;
            // 수직 가까이에서는 기울기가 훨씬 작은 쪽을 고른다: 뒤집힌 채 당겨 내려가면(스플릿 S) 여기서 방향이 뒤로 바뀌며 똑바로 선다
            int other = 1 - best;
            if (n > 1 && nearVertical && Mathf.Abs(cb[other]) < Mathf.Abs(cb[best]) - 20f) best = other;
            pitch = cp[best];
            yaw = cy[best];
            bank = cb[best];
        }

        /// <summary>
        /// 공중제비로 뒤집힌 채(기수 90도 너머) 옆으로도 뒤집히면(기울기 90도 너머) 실제로는 똑바로 선 자세다
        /// (예: 기수를 올려 뒤집은 뒤 옆으로 반 바퀴 = 임멜만 턴). 같은 자세의 똑바른 표현
        /// (180 - 기수, 방향 + 180, 기울기 + 180)으로 바꿔 둔다. 카메라가 거꾸로 따라가지 않게 한다.
        /// </summary>
        void UprightIfDoublyFlipped()
        {
            if (!Params.allowLoops || !IsInverted || !IsRolledOver) return;
            Pitch = Mathf.DeltaAngle(0f, 180f - Pitch);
            Yaw += 180f;
            Bank = Mathf.DeltaAngle(0f, Bank + 180f);
        }

        /// <summary>옆으로 굴러 등이 하늘보다 땅 쪽을 향함 (배럴 롤 가운데)</summary>
        public bool IsRolledOver => Mathf.Abs(Bank) > 90f;

        /// <summary>
        /// 기울기 → 선회 세기 (-1~1). maxBank에서 최대이고 옆으로 선 90도까지 유지,
        /// 그 너머 뒤집힐수록 줄어 완전히 뒤집히면(180) 돌지 않는다.
        /// </summary>
        public static float TurnFactor(float bank, float maxBank)
        {
            bank = Mathf.DeltaAngle(0f, bank);
            float a = Mathf.Abs(bank);
            float f = a <= 90f ? Mathf.Min(1f, a / Mathf.Max(1f, maxBank)) : (180f - a) / 90f;
            return Mathf.Sign(bank) * f;
        }

        /// <summary>
        /// 스틱 좌우로 몸을 기울인다. 손을 떼면 그 기울기를 유지한다.
        /// 한 바퀴를 허용하면 기울기에 한계가 없다: 처음엔 bankResponse로 기울기 시작해
        /// 계속 밀수록 rollResponse까지 부드럽게 빨라져 그대로 옆으로 한 바퀴 돈다 (배럴 롤).
        /// 손을 떼면 어느 각도든(뒤집혀 있어도) 그 자리에서 멈춰 유지한다. 저절로 돌지 않는다.
        /// </summary>
        void StepBank(float dt, float stickX, float turnLoad)
        {
            var p = Params;
            if (!p.allowRolls)
            {
                Bank = Mathf.Clamp(Bank + stickX * p.bankResponse * turnLoad * dt, -p.maxBank, p.maxBank);
                return;
            }

            if (Mathf.Abs(stickX) >= RollInputDeadzone)
            {
                // 새로 밀거나 반대로 밀면 평소 기울이는 속도에서 시작 (반대로 밀 때 미끄러지지 않게)
                if (_rollRate == 0f || Mathf.Sign(_rollRate) != Mathf.Sign(stickX))
                    _rollRate = stickX * p.bankResponse;
                float target = stickX * Mathf.Max(p.bankResponse, p.rollResponse);
                _rollRate = Mathf.MoveTowards(_rollRate, target, p.rollAcceleration * dt);
            }
            else
            {
                _rollRate = 0f;
                return;
            }

            float step = _rollRate * turnLoad * dt;
            Bank = Mathf.DeltaAngle(0f, Bank + step);
        }

        /// <summary>
        /// 기수 각도 정리. 공중제비를 허용하면 (-180, 180]로 감기만 한다 (위로도 아래로도 한 바퀴).
        /// 아래로 도는 공중제비만 끄면(allowDownLoops) 똑바로 나는 중 아래로 숙이는 것을 maxPitchDown에서 막는다
        /// (뒤집혀 내려오는 공중제비 후반은 통과). 공중제비를 다 끄면 위아래 한계에서 자른다.
        /// </summary>
        static float ClampPitch(float before, float after, FlightParams p, bool rolledOver = false)
        {
            if (!p.allowLoops) return Mathf.Clamp(after, -p.maxPitchDown, p.maxPitchUp);
            // 옆으로 뒤집힌 채 당겨 내려가는 중(스플릿 S)은 막지 않는다
            if (!p.allowDownLoops && !rolledOver && after < before && before >= -p.maxPitchDown && before <= 90f && after < -p.maxPitchDown)
                after = -p.maxPitchDown;
            return Mathf.DeltaAngle(0f, after);
        }
        public bool IsDead => Health <= 0f;
        public float TimeSinceLastFlap => Time - _lastFlapTime;

        public void Reset(Vector3 position, float yaw, float speed)
        {
            ScriptHover = false;
            ScriptHoverHeight = float.NaN;
            Position = position;
            Yaw = yaw;
            Pitch = 0f;
            Bank = 0f;
            Speed = speed;
            VerticalSpeed = 0f;
            // 배고프면 그만큼 지친 채로 출발한다 (스태미나 상한이 낮다)
            Fatigue = HungerFatigue(Params);
            Stamina = StaminaCeiling;
            _turnAccum = 0f;
            Overflow = 0f;
            SecondWindsUsed = 0;
            ReflightsUsed = 0;
            FreeFlapReady = false;
            _perfectChain = 0;
            InHighGTurn = false;
            _lastBounce = float.NegativeInfinity;
            Health = Params.maxHealth;
            Time = 0f;
            PerfectFlapCount = 0;
            Payload = 0f;
            CarryBonus = 1f;
            BoostSpeed = 0f;
            BoostTimeLeft = 0f;
            Submerged = false;
            Grounded = false;
            PerfectLaunch = false;
            _lastFlapTime = float.NegativeInfinity;
            _lastExertTime = float.NegativeInfinity;
            _rollRate = 0f;
            PoseAngle = 0f;
            _cobraAge = -1f;
            Hovering = false;
            WantHover = false;
        }

        // ───────── 코브라 기동 ─────────

        /// <summary>지금 코브라 기동을 쓸 수 있는지: 선회 배율이 충분하고, 똑바로 빠르게 나는 중이고, 스태미나가 있다</summary>
        public bool CanCobra => !Submerged && !InCobra && !Hovering && !IsInverted && !IsRolledOver
                                && (Params.allowCobra || Params.agility >= Params.cobraMinAgility - 1e-4f)
                                && Speed >= Params.cobraMinSpeed && Stamina >= Params.cobraStaminaCost;

        /// <summary>
        /// 코브라 기동: 가는 방향은 그대로 두고 몸만 확 세워 공기를 받아 급제동한다. 뒤쫓던 상대가 앞으로 지나쳐 간다.
        /// 끝나면 몸을 다시 눕히고 줄어든 속도로 이어 난다 (실속하지 않을 만큼은 남긴다).
        /// </summary>
        public bool TryCobra()
        {
            if (!CanCobra) return false;
            var p = Params;
            Stamina -= p.cobraStaminaCost;
            Exert();
            float duration = Mathf.Max(0.1f, p.cobraDuration);
            _cobraAge = 0f;
            _cobraReleaseAt = float.PositiveInfinity;
            _cobraFromPose = Mathf.Clamp(PoseAngle, 0f, p.cobraMaxAngle);
            _kulbitAt = float.PositiveInfinity;
            _kulbitDone = false;
            _cobraTarget = Mathf.Min(Speed, Mathf.Max(p.stallSpeed * 1.15f, Speed * Mathf.Clamp01(p.cobraSpeedKeep)));
            // 몸을 세우고 버티는 앞 60% 동안 다 줄인다
            _cobraDecel = (Speed - _cobraTarget) / (duration * CobraBrakePart);
            return true;
        }

        const float CobraRisePart = 0.3f, CobraBrakePart = 0.6f;

        /// <summary>
        /// 코브라 한 걸음: 자세와 제동. 기동 중이면 true (양력을 잃지 않는다).
        /// 빠르게 몸을 세우고(앞 30%), 적어도 60%까지 버틴다. 그 뒤로도 HoldCobra면 cobraMaxHold까지 더 버티며
        /// 속도가 더 빠지고 스태미나가 든다. 놓으면 남은 40% 동안 몸을 다시 눕힌다.
        /// </summary>
        bool StepCobra(float dt)
        {
            var p = Params;
            if (_cobraAge < 0f)
            {
                float rest = WantBrake && !Grounded ? p.airBrakePose : 0f;
                PoseAngle = Mathf.MoveTowards(PoseAngle, rest, PoseReturnRate * dt);
                return false;
            }
            float duration = Mathf.Max(0.1f, p.cobraDuration);
            float rise = duration * CobraRisePart, minHold = duration * CobraBrakePart, fall = duration - minHold;
            _cobraAge += dt;
            bool released = _cobraAge >= _cobraReleaseAt;

            // 쿨빗: 몸을 다 세운 뒤 제동만 놓고 계속 당기면 뒤로 넘어가 한 바퀴 돈다 (스태미나가 모자라면 그냥 코브라를 마친다)
            if (!released && float.IsPositiveInfinity(_kulbitAt) && p.allowKulbit && PullThrough
                && _cobraAge >= rise && Stamina >= p.kulbitStaminaCost)
            {
                _kulbitAt = _cobraAge;
                Stamina -= p.kulbitStaminaCost;
                KulbitStarted?.Invoke();
            }
            bool kulbit = _cobraAge >= _kulbitAt && !_kulbitDone;
            if (kulbit && _cobraAge >= _kulbitAt + Mathf.Max(0.1f, p.kulbitDuration))
            {
                // 한 바퀴를 다 돌았다: 놓았든 아니든 기수를 자리 잡는 마무리로 넘어간다
                _kulbitDone = true;
                kulbit = false;
                _cobraReleaseAt = _cobraAge;
                released = true;
            }

            if (!released && !kulbit && _cobraAge >= minHold
                && (!HoldCobra || Stamina <= 0f || _cobraAge >= minHold + Mathf.Max(0f, p.cobraMaxHold)))
            {
                _cobraReleaseAt = _cobraAge;
                released = true;
            }

            float k;
            if (released)
            {
                k = 1f - (_cobraAge - _cobraReleaseAt) / fall;
                if (k <= 0f)
                {
                    _cobraAge = -1f;
                    PoseAngle = 0f;
                    return false;
                }
            }
            else k = Mathf.Min(1f, _cobraAge / rise);
            // 세울 때는 제동하며 들어 둔 자세에서 이어서, 눕힐 때는 0까지
            float from = released ? 0f : _cobraFromPose;
            // 눕힐 때는 앞 3/4 동안 수평까지 내리고, 마지막에 기수가 아래로 살짝 떨어졌다 돌아온다
            float kp = released ? Mathf.Clamp01((k - 0.25f) / 0.75f) : k;
            if (kulbit)
            {
                // 세운 자세(넘친 각도 포함)에서 그대로 뒤로 넘어가 한 바퀴(360°)를 채운다. 가는 방향은 그대로
                float u = (_cobraAge - _kulbitAt) / Mathf.Max(0.1f, p.kulbitDuration);
                PoseAngle = Mathf.Lerp(p.cobraMaxAngle, 360f, KulbitCurve(u));
            }
            else if (_kulbitDone)
                PoseAngle = CobraPoseAccent(_cobraAge, rise, 1f - k); // 한 바퀴 뒤(360° = 0°): 기수가 살짝 떨어졌다 자리 잡는다
            else
                PoseAngle = Mathf.Lerp(from, p.cobraMaxAngle, Mathf.SmoothStep(0f, 1f, kp)) + CobraPoseAccent(_cobraAge, rise, released ? 1f - k : -1f);

            if (kulbit)
            {
                // 도는 동안 실속 바로 위까지 빠진다 (나오면 날갯짓으로 다시 붙여야 한다)
                Speed = Mathf.Max(p.stallSpeed * 1.05f, Speed - _cobraDecel * 0.6f * dt);
            }
            else if (!released)
            {
                if (_cobraAge <= minHold)
                {
                    if (Speed > _cobraTarget) Speed = Mathf.Max(_cobraTarget, Speed - _cobraDecel * dt);
                }
                else
                {
                    // 더 버티면 실속 바로 위까지 더 빠진다 (놓은 뒤 날갯짓으로 다시 붙여야 한다)
                    // 바닥은 고정값: 공기 저항으로 조금씩 깎인 만큼 따라 내려가면 실속해 기수가 떨어진다
                    Speed = Mathf.Max(p.stallSpeed * 1.05f, Speed - _cobraDecel * 0.5f * dt);
                    Stamina = Mathf.Max(0f, Stamina - p.cobraHoldStaminaPerSecond * dt);
                }
            }
            Exert(); // 몸을 세우고 버티는 동안은 스태미나가 차지 않는다
            return true;
        }

        /// <summary>
        /// 쿨빗 회전 진행 (0~1 → 0~1): 세운 자세에서 이어서 빨라지고(뒤집힌 꼭대기에서 가장 빠름), 끝에서 부드럽게 자리 잡는다.
        /// 시작 기울기를 0이 아닌 값으로 두어 코브라로 세운 자세에서 멈칫하지 않고 바로 넘어간다
        /// </summary>
        public static float KulbitCurve(float u)
        {
            u = Mathf.Clamp01(u);
            // 시작 기울기 0.5, 끝 기울기 0인 3차 곡선
            return 0.5f * u + 1.5f * u * u - u * u * u;
        }

        /// <summary>
        /// 에이스 컴뱃 7 코브라의 손맛: 홱 세운 기수가 조금 넘쳤다가 자리 잡고(세운 직후),
        /// 놓으면 기수가 수평 아래로 살짝 떨어졌다가 돌아온다(back = 눕히는 진행 0~1, 버티는 중이면 음수)
        /// </summary>
        float CobraPoseAccent(float age, float rise, float back)
        {
            if (back >= 0f)
            {
                float dip = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.5f, 1f, back));
                return -Params.cobraNoseDip * dip * dip; // 제곱: 들어가고 나올 때 꺾이지 않게
            }
            float u = Mathf.InverseLerp(rise * 0.8f, rise * 1.9f, age);
            float bump = Mathf.Sin(Mathf.PI * u);
            return Params.cobraOvershoot * bump * bump;
        }

        /// <summary>제동: 날개를 펴 공기를 받아 천천히 감속한다 (실속하지 않을 만큼은 남긴다)</summary>
        void StepAirBrake(float dt)
        {
            var p = Params;
            float floor = Mathf.Max(p.minSpeed, p.stallSpeed * 1.2f);
            if (Speed > floor) Speed = Mathf.Max(floor, Speed - p.airBrakeDecel * dt);
        }

        // ───────── 정지 비행 ─────────

        /// <summary>정지 비행을 시작할 수 있는 자세인지 (업그레이드를 배웠고, 물 밖에서 똑바로 나는 중)</summary>
        public bool CanHover => Params.allowHover && HoverPoseOk;

        bool HoverPoseOk => !Submerged && !InCobra && !IsInverted && !IsRolledOver;

        /// <summary>
        /// 연출용 정지 비행 (마을 사람의 이야기를 들을 때, R-338). 업그레이드가 없어도 떠 있고, 스태미나·피로가 닳지 않는다.
        /// 켜 두는 동안 ScriptHoverHeight(지면이 아니라 월드 높이)로 천천히 높이를 맞춘다 (NaN이면 그대로)
        /// </summary>
        public bool ScriptHover;
        public float ScriptHoverHeight = float.NaN;

        /// <summary>
        /// 정지 비행 한 걸음. 제자리에서 날갯짓해 떠 있는다: 스태미나가 계속 닳고, 다 닳으면 풀린다.
        /// - 들어갈 때 속도에 비례해 제동한다 (빠를수록 세게 줄지만 뚝 멈추지는 않는다). 제동하는 동안 몸을 세운다.
        /// - 스틱 좌우는 몸을 돌리고, 위아래는 겨누는 각도를 바꾼다 (공격은 겨눈 쪽으로 나간다).
        /// 정지 비행 중이 아니면 false를 돌려주고 보통 비행으로 넘긴다.
        /// </summary>
        bool StepHover(float dt, Vector2 stick)
        {
            var p = Params;
            bool script = ScriptHover;
            if (!Hovering)
            {
                if (script ? !HoverPoseOk : (!WantHover || !CanHover || Stamina < p.hoverMinStamina)) return false;
                Hovering = true;
            }
            else if (!script && (!WantHover || !p.allowHover || Stamina <= 0f))
            {
                EndHover();
                return false;
            }

            Yaw += stick.x * p.hoverTurnRate * TurnLoadMultiplier * dt;
            Pitch += stick.y * p.hoverPitchRate * dt;
            // 한계를 넘은 자세(내리꽂다가 들어옴)는 한계로 부드럽게 돌아온다
            float limit = Mathf.Max(1f, p.hoverMaxPitch);
            if (Mathf.Abs(Pitch) > limit)
                Pitch = Mathf.MoveTowards(Pitch, Mathf.Sign(Pitch) * limit, p.hoverPitchRate * 2f * dt);
            Bank = Mathf.MoveTowards(Bank, 0f, 180f * dt);
            _rollRate = 0f;

            // 제동: 속도에 비례 (지수 감속) + 끝에서 완전히 멈추게 조금 더
            Speed = Mathf.Max(0f, Speed - (p.hoverBrake * Speed + 2f) * dt);
            float wantVs = script && !float.IsNaN(ScriptHoverHeight)
                ? Mathf.Clamp((ScriptHoverHeight - Position.y) * 0.8f, -6f, 4f) : 0f;
            VerticalSpeed = Mathf.MoveTowards(VerticalSpeed, wantVs, 20f * dt);
            float lean = p.hoverBrakeLean * Mathf.Clamp01(Speed / Mathf.Max(1f, p.maxSpeed * 0.5f));
            PoseAngle = Mathf.MoveTowards(PoseAngle, lean, PoseReturnRate * dt);

            if (!script) Stamina = Mathf.Max(0f, Stamina - p.hoverStaminaPerSecond * dt);
            _lastFlapTime = Time; // 날갯짓하는 중이라 회복하지 않는다
            if (BoostTimeLeft > 0f) BoostTimeLeft = Mathf.Max(0f, BoostTimeLeft - dt);

            Position += (Velocity + Wind) * dt;
            Time += dt;
            return true;
        }

        /// <summary>정지 비행을 푼다: 날개로 한 번 밀어 실속하지 않을 속도로 다시 나아간다</summary>
        void EndHover()
        {
            Hovering = false;
            Speed = Mathf.Max(Speed, Params.stallSpeed * 1.4f);
        }

        /// <summary>잠깐 속도를 붙인다: 바로 extraSpeed만큼 빨라지고, duration 동안은 최고 속도 제한도 그만큼 풀린다</summary>
        public void Boost(float extraSpeed, float duration)
        {
            if (extraSpeed <= 0f || duration <= 0f) return;
            BoostSpeed = Mathf.Max(IsBoosting ? BoostSpeed : 0f, extraSpeed);
            BoostTimeLeft = Mathf.Max(BoostTimeLeft, duration);
            Speed = Mathf.Min(Speed + extraSpeed, Params.maxSpeed + BoostSpeed);
        }

        /// <summary>
        /// 선회 탄력: 크게 기울여(최대 기울기의 60% 이상) 90도 넘게 돈 뒤 몸을 펴면(12도 안쪽) 돈 만큼 속도가 붙는다 (반 바퀴에서 최대).
        /// 뒤집혀 있을 때는 세지 않는다
        /// </summary>
        void StepSlingshot(float yawStep)
        {
            var p = Params;
            if (p.turnSlingshot <= 0f) return;
            float bank = Mathf.Abs(Mathf.DeltaAngle(0f, Bank));
            if (!IsInverted && bank >= p.maxBank * 0.6f)
            {
                _turnAccum += Mathf.Abs(yawStep);
                return;
            }
            if (bank > 12f) return;
            if (_turnAccum >= 90f) Boost(SlingshotSpeed(p.turnSlingshot, _turnAccum), p.turnSlingshotTime);
            _turnAccum = 0f;
        }

        /// <summary>선회 탄력으로 붙는 속도: 90도부터 붙기 시작해 반 바퀴(180도)에서 최대</summary>
        public static float SlingshotSpeed(float max, float turned) =>
            turned < 90f ? 0f : max * Mathf.Clamp01(turned / 180f);

        /// <summary>매달린 먹이가 버둥거려 몸이 흔들린다</summary>
        public void Jolt(float bankDelta, float pitchDelta, float staminaCost)
        {
            Bank = Params.allowRolls
                ? Mathf.DeltaAngle(0f, Bank + bankDelta)
                : Mathf.Clamp(Bank + bankDelta, -Params.maxBank, Params.maxBank);
            Pitch = ClampPitch(Pitch, Pitch + pitchDelta, Params);
            Stamina = Mathf.Max(0f, Stamina - staminaCost);
        }

        /// <summary>넘친 스태미나를 상한까지 스태미나로 옮긴다 (넘친 몫이 먼저 닳는다)</summary>
        public void FeedOverflow()
        {
            if (Overflow <= 0f) return;
            float room = StaminaCeiling - Stamina;
            if (room <= 0f) return;
            float move = Mathf.Min(room, Overflow);
            Stamina += move;
            Overflow -= move;
        }

        /// <summary>두 번째 숨: 공중에서 스태미나가 바닥나면 최대치의 일부가 (넘치는 스태미나로) 다시 차오른다</summary>
        void CheckSecondWind()
        {
            var t = Tricks;
            if (t.secondWind <= 0f || SecondWindsUsed >= t.secondWindCount || Grounded || Submerged) return;
            if (Stamina > Params.flapStaminaCost * 0.5f || Overflow > 0f) return;
            SecondWindsUsed++;
            Overflow += Params.maxStamina * t.secondWind;
            FeedOverflow();
            OnTrick?.Invoke(FlightTrick.SecondWind);
        }

        /// <summary>튕겨 오르기를 쓸 수 있다 (배웠고, 다시 튕길 시간이 지났다)</summary>
        public bool CanBounce => Tricks.bounceCooldown > 0f && !Submerged && Time - _lastBounce >= Tricks.bounceCooldown;

        /// <summary>
        /// 튕겨 오르기: 땅에 세게 부딪히는 순간 다치지 않고 위로 튕긴다. 속도는 bounceKeep만큼 남는다 (실속하지 않을 만큼은 챙긴다)
        /// </summary>
        public void Bounce()
        {
            _lastBounce = Time;
            if (IsInverted)
            {
                Yaw += 180f;
                Bank = -Bank;
            }
            if (IsRolledOver) Bank = 0f;
            _rollRate = 0f;
            Pitch = Mathf.Clamp(Mathf.Max(Pitch, BouncePitch), -Params.maxPitchDown, Params.maxPitchUp);
            Speed = Mathf.Max(Params.stallSpeed * 1.2f, Speed * Mathf.Clamp01(Tricks.bounceKeep));
            VerticalSpeed = Mathf.Min(Params.maxRiseSpeed, Mathf.Max(VerticalSpeed, BounceRise));
            Grounded = false;
            OnTrick?.Invoke(FlightTrick.Bounce);
        }

        public const float BouncePitch = 12f, BounceRise = 9f;

        /// <summary>
        /// 들판 착지 뒤 다시 날아오른다: 스태미나·피로·체력·매단 먹이는 그대로 두고 출발 속도와 높이만 새로 받는다
        /// </summary>
        public void Relaunch(Vector3 position, float yaw, LaunchPlan plan)
        {
            ReflightsUsed++;
            Position = position;
            Yaw = yaw;
            Bank = 0f;
            Grounded = false;
            _rollRate = 0f;
            InHighGTurn = false;
            _turnAccum = 0f;
            PoseAngle = 0f;
            _cobraAge = -1f;
            Hovering = false;
            WantHover = false;
            ApplyLaunch(plan);
        }

        /// <summary>땅에 서 있는 동안: 스태미나가 차고, 배웠으면 피로가 풀린다</summary>
        public void Rest(float dt)
        {
            Fatigue = Mathf.Max(0f, Fatigue - Mathf.Max(0f, Tricks.groundRest) * dt);
            Stamina = Mathf.Min(StaminaCeiling, Stamina + Params.staminaRegen * dt);
            FeedOverflow();
        }

        /// <summary>공중에서 먹이를 먹어 스태미나를 회복한다</summary>
        public void Eat(float staminaGain)
        {
            float gain = Mathf.Max(0f, staminaGain);
            Fatigue = Mathf.Max(0f, Fatigue - gain * Mathf.Max(0f, Params.eatFatigueRecovery));
            Stamina = Mathf.Min(StaminaCeiling, Stamina + gain);
        }

        /// <summary>공중에 있는 동안 피로가 쌓이고, 내려간 상한 위의 스태미나는 빠진다</summary>
        void Tire(float dt)
        {
            float rate = Mathf.Max(0f, Params.airFatiguePerSecond);
            if (rate <= 0f) return;
            Fatigue = Mathf.Min(Params.maxStamina, Fatigue + rate * dt);
            if (Stamina > StaminaCeiling) Stamina = StaminaCeiling;
        }

        /// <summary>땅 밖에서 입은 피해 (걷어차임 등)</summary>
        public void TakeDamage(float damage)
        {
            Health = Mathf.Max(0f, Health - Mathf.Max(0f, damage));
        }

        /// <summary>
        /// 절벽에서 도약한다. 달리기 파워 → 출발 속도, 웅크리기 판정 → 상승 속도와 기수 각도.
        /// </summary>
        public void Launch(Vector3 position, float yaw, LaunchPlan plan)
        {
            Reset(position, yaw, 0f);
            ApplyLaunch(plan);
        }

        /// <summary>도약 판정 → 출발 속도·기수·상승 속도. 완벽한 도약이면 넘치는 스태미나와 잠깐의 가속 (업그레이드)</summary>
        void ApplyLaunch(LaunchPlan plan)
        {
            var p = Params;
            Speed = Mathf.Min(Mathf.Lerp(p.launchSpeed, p.launchMaxSpeed, Mathf.Clamp01(plan.power)), p.maxSpeed);

            if (plan.grade == LaunchGrade.Stumble)
            {
                // 발을 헛디뎌 고꾸라짐: 속도는 남지만 높이는 없다
                Pitch = Mathf.Clamp(p.stumblePitch, -p.maxPitchDown, p.maxPitchUp);
                VerticalSpeed = 0f;
                return;
            }

            PerfectLaunch = RunUpModel.IsAllPerfect(plan, p);
            if (PerfectLaunch) Overflow += p.maxStamina * Mathf.Max(0f, p.perfectLaunchOverflow); // 모두 완벽: 넘치는 스태미나 (HUD 스태미나 바 위로 보임)
            float h = Mathf.Clamp01(plan.height);
            float bonus = plan.grade == LaunchGrade.Perfect ? p.launchPerfectBonus : 1f;
            Pitch = Mathf.Clamp(Mathf.Lerp(0f, p.launchMaxPitch, h) * bonus, -p.maxPitchDown, p.maxPitchUp);
            VerticalSpeed = Mathf.Min(Mathf.Lerp(p.launchRise, p.launchMaxRise, h), p.maxRiseSpeed);

            if (plan.grade == LaunchGrade.Perfect && (Tricks.launchOverflow > 0f || Tricks.launchBoost > 0f))
            {
                Overflow += p.maxStamina * Mathf.Max(0f, Tricks.launchOverflow);
                if (Tricks.launchBoost > 0f) Boost(Tricks.launchBoost, LaunchBoostTime);
                OnTrick?.Invoke(FlightTrick.PerfectLaunch);
            }
        }

        public const float LaunchBoostTime = 2.5f;

        /// <summary>현재 속도에서 중력을 상쇄하는 비율 (0~1)</summary>
        public float LiftFraction(float speed)
        {
            float ratio = speed / Mathf.Max(0.01f, Params.liftReferenceSpeed);
            float lift = ratio * ratio * Params.liftCoefficient;
            if (speed < Params.stallSpeed)
                lift *= Mathf.Clamp01(speed / Params.stallSpeed) * 0.5f; // 실속: 양력 급감
            return Mathf.Clamp01(lift);
        }

        /// <summary>마지막 날갯짓 이후 시간으로 효율을 판정</summary>
        public static FlapOutcome JudgeFlapTiming(float timeSinceLast, FlightParams p, out float efficiency)
        {
            if (Mathf.Abs(timeSinceLast - p.idealFlapInterval) <= p.perfectWindow)
            {
                efficiency = p.perfectBonus;
                return FlapOutcome.Perfect;
            }
            efficiency = 1f;
            return FlapOutcome.Normal;
        }

        public FlapOutcome TryFlap()
        {
            FeedOverflow();
            bool free = FreeFlapReady;
            if (!free && Stamina < Params.flapStaminaCost)
                return FlapOutcome.Failed;

            var outcome = JudgeFlapTiming(TimeSinceLastFlap, Params, out float eff);
            if (free)
            {
                // 리듬 날갯짓으로 얻은 공짜 날갯짓: 스태미나를 쓰지 않고 더 세게 친다
                FreeFlapReady = false;
                _perfectChain = 0;
                eff *= Mathf.Max(1f, Tricks.rhythmPower);
                OnTrick?.Invoke(FlightTrick.FreeFlap);
            }
            else
            {
                Stamina -= Params.flapStaminaCost;
                FeedOverflow();
                if (Tricks.rhythmChain > 0)
                {
                    _perfectChain = outcome == FlapOutcome.Perfect ? _perfectChain + 1 : 0;
                    if (_perfectChain >= Tricks.rhythmChain)
                    {
                        _perfectChain = 0;
                        FreeFlapReady = true;
                        OnTrick?.Invoke(FlightTrick.FreeFlapReady);
                    }
                }
            }
            _lastFlapTime = Time;

            VerticalSpeed = Mathf.Min(VerticalSpeed + Params.flapLift * eff * FlapLoadMultiplier, Params.maxRiseSpeed);
            // 추가 속도가 붙어 있으면 날갯짓이 그 속도를 깎지 않는다
            float cap = Params.maxSpeed + (IsBoosting ? BoostSpeed : 0f);
            Speed = Mathf.Max(Speed, Mathf.Min(Speed + Params.flapThrust * eff, cap));
            if (outcome == FlapOutcome.Perfect) PerfectFlapCount++;
            return outcome;
        }

        /// <summary>지면에 닿는 순간의 피해. 받은 피해량을 돌려준다</summary>
        public float TakeGroundImpact(Vector3 velocity, Vector3 surfaceNormal)
        {
            float damage = FlightRules.GroundImpactDamage(velocity, surfaceNormal, Params);
            Health = Mathf.Max(0f, Health - damage);
            return damage;
        }

        /// <summary>지면에 닿는 순간: 닿는 각도가 클수록 속도를 크게 잃는다. 충격 세기(0~1)를 돌려준다</summary>
        public float Touchdown(Vector3 velocity, Vector3 surfaceNormal)
        {
            float angle = FlightRules.ImpactAngle(velocity, surfaceNormal);
            Speed = Mathf.Max(Params.minSpeed, Speed * (1f - FlightRules.TouchdownSpeedLoss(angle, Params)));
            return FlightRules.TouchdownStrength(angle, Params);
        }

        /// <summary>물에 들어가는 순간: 속도가 꺾이고 내리꽂던 기세가 죽는다</summary>
        public void EnterWater(float speedKeep)
        {
            Speed = Mathf.Max(Params.minSpeed, Speed * speedKeep);
            VerticalSpeed *= 0.5f;
        }

        /// <summary>
        /// 물 밖으로 나오는 순간: 기수가 위를 향하고 있으면 수면을 박차고 튀어 오른다.
        /// 날 수 있는 속도도 챙겨 줘서 바로 실속하지 않는다.
        /// </summary>
        public void ExitWater(float hop)
        {
            float up = Forward.y;
            if (up > 0.1f) VerticalSpeed = Mathf.Max(VerticalSpeed, hop * up);
            Speed = Mathf.Max(Speed, Params.stallSpeed * 1.2f);
        }

        /// <summary>지면에 닿아 미끄러지는 중: 파고들지 않게 하고 마찰로 감속</summary>
        public void Skid(float dt)
        {
            if (VerticalSpeed < 0f) VerticalSpeed = 0f;
            if (IsInverted)
            {
                // 뒤집힌 채 닿음: 가던 방향은 그대로 두고 몸만 바로 세운다 (뒤집힌 기수는 Yaw의 반대쪽을 향하고 있었음)
                Yaw += 180f;
                Bank = -Bank;
                Pitch = 0f;
            }
            if (IsRolledOver)
            {
                // 옆으로 뒤집힌 채 닿음: 몸을 바로 세운다
                Bank = 0f;
                _rollRate = 0f;
            }
            if (Pitch < 0f) Pitch = 0f;
            Speed = Mathf.Max(Params.minSpeed, Speed - Params.groundFriction * dt);
            Health = Mathf.Max(0f, Health - Params.skidDamagePerSecond * dt);
        }

        /// <param name="stick">x = 선회, y = 기수 (+ 위)</param>
        public void Step(float dt, Vector2 stick, bool highGHeld = false)
        {
            var p = Params;
            stick = Vector2.ClampMagnitude(stick, 1f);
            Braking = false;
            if (!Grounded && !Submerged && !ScriptHover) Tire(dt); // 이야기를 듣는 동안은 지치지 않는다
            FeedOverflow();
            CheckSecondWind();
            if (Submerged)
            {
                InHighGTurn = false;
                if (Hovering) EndHover();
                PoseAngle = 0f;
                _cobraAge = -1f;
                Swim(dt, stick);
                return;
            }
            bool highG = highGHeld && Tricks.highGPitchBonus > 0f && Mathf.Abs(stick.y) > RollInputDeadzone
                         && !Grounded && !ScriptHover && !InCobra && Stamina > 0f;
            if (highG && Hovering) EndHover();
            if (!highG && (Hovering || WantHover || ScriptHover) && StepHover(dt, stick))
            {
                InHighGTurn = false;
                return;
            }

            // 코브라 중에는 당기는 입력이 버티기에 쓰인다: 가는 방향은 그대로 둔다
            if (InCobra) stick = Vector2.zero;

            // 기수: 스틱은 기수를 "돌리는" 입력. 손을 떼면 그 각도를 그대로 유지한다 (자동 수평 복귀 없음)
            // 몸 기준: 기울인 채 당기면 등 쪽으로 돈다 (왼쪽 90도 기울이고 당기면 왼쪽으로 꺾임)
            if (highG && !InHighGTurn) OnTrick?.Invoke(FlightTrick.HighGTurn);
            InHighGTurn = highG;
            if (highG)
            {
                Stamina = Mathf.Max(0f, Stamina - p.highGStaminaPerSecond * dt);
                Exert();
            }
            float pitchRate = p.pitchResponse * (highG ? 1f + Tricks.highGPitchBonus * TurnLoadMultiplier : 1f);
            float before = Pitch;
            PitchInBody(ref Pitch, ref Yaw, ref Bank, stick.y * pitchRate * dt, p.allowLoops);
            if (IsStalling)
            {
                // 실속하면 기수가 떨어져 속도를 회복하려 한다 (유일한 자동 개입).
                // 수직을 넘겨 뒤집힌 채 멈추면 앞으로 넘어간다 (공중제비 윗부분에서 힘이 빠진 경우)
                float stall = 1f - Mathf.Clamp01(Speed / p.stallSpeed);
                float rate = StallNoseDropRate * (stall + 0.3f) * dt;
                if (Pitch > 90f) Pitch = Mathf.MoveTowards(Pitch, 180f - StallNoseDownPitch, rate);
                else if (Pitch > StallNoseDownPitch) Pitch = Mathf.MoveTowards(Pitch, StallNoseDownPitch, rate);
            }
            Pitch = ClampPitch(before, Pitch, p, IsRolledOver);

            // 선회: 스틱 좌우는 몸을 "기울이는" 입력. 손을 떼면 기울기를 유지하고,
            // 기울어진 만큼 계속 선회한다 (수평으로 돌리려면 반대로 밀어야 함)
            // 무거운 먹이를 매달면 몸이 둔해진다
            float turnLoad = TurnLoadMultiplier;
            StepBank(dt, stick.x, turnLoad);
            UprightIfDoublyFlipped();
            // 뒤집혀 있을 때(공중제비 윗부분)는 같은 쪽으로 기울여도 진행 방향이 반대로 돈다
            float upright = IsInverted ? -1f : 1f;
            float yawStep = upright * TurnFactor(Bank, p.maxBank) * p.turnRate * turnLoad * dt;
            Yaw += yawStep;
            StepSlingshot(yawStep);

            // 속도: 내려가면 가속, 올라가면 감속
            // 하강: 숙인 만큼(dive 0~1) 중력을 더 크게 받고, 날개를 접어 공기 저항이 줄고, 최고 속도도 더 열린다
            float sinPitch = Mathf.Sin(Pitch * Mathf.Deg2Rad);
            float dive = DiveFactor;
            // 모두 완벽하게 출발한 비행: 내리꽂을 때 더 세게 가속하고 최고 속도도 더 열린다
            float diveAccel = Mathf.Max(1f, p.diveAcceleration) * (PerfectLaunch ? Mathf.Max(1f, p.perfectDiveAcceleration) : 1f);
            float diveBonus = Mathf.Max(0f, p.diveMaxSpeedBonus) + (PerfectLaunch ? Mathf.Max(0f, p.perfectDiveSpeedBonus) : 0f);
            float pull = sinPitch < 0f ? p.gravity * diveAccel : p.gravity;
            float drag = p.drag * Mathf.Lerp(1f, Mathf.Clamp01(p.diveDragScale), dive);
            float topSpeed = p.maxSpeed + diveBonus * dive;
            float turnDrag = highG ? Speed * Mathf.Abs(stick.y) * (Tricks.highGHandling ? 0.27f : 0.45f) : 0f;
            Speed += (-pull * sinPitch - drag * Speed * Speed - turnDrag) * dt;
            // 추가 속도가 붙어 있는 동안은 최고 속도를 넘을 수 있다 (끝나면 공기 저항으로 서서히 줄어듦)
            if (BoostTimeLeft > 0f)
            {
                BoostTimeLeft = Mathf.Max(0f, BoostTimeLeft - dt);
                Speed = Mathf.Clamp(Speed, p.minSpeed, topSpeed + BoostSpeed);
            }
            else if (Speed > topSpeed)
            {
                // 하강을 풀면 붙었던 속도가 서서히 빠진다 (바로 깎이지 않아 저공 스침으로 이어 갈 수 있음)
                Speed = Mathf.Max(topSpeed, Speed - p.maxSpeed * 0.25f * dt);
            }
            else
            {
                Speed = Mathf.Max(Speed, p.minSpeed);
            }
            bool cobra = StepCobra(dt);
            Braking = !cobra && WantBrake;
            if (Braking) StepAirBrake(dt);

            // 수직: 양력이 모자란 만큼 가라앉는다 (코브라 기동 중에는 세운 몸이 공기를 받아 가라앉지 않는다)
            float lift = cobra ? 1f : LiftFraction(Speed) * LiftLoadMultiplier;
            // 제동: 활짝 편 날개가 공기를 받아 느려진 만큼 덜 가라앉는다 (높이를 지키며 속도만 빠진다)
            if (Braking) lift = Mathf.Lerp(lift, 1f, Mathf.Clamp01(Params.airBrakeLift));
            VerticalSpeed += -p.gravity * (1f - lift) * dt;
            VerticalSpeed -= VerticalSpeed * p.verticalDamping * dt;
            VerticalSpeed = Mathf.Clamp(VerticalSpeed, -p.maxSinkSpeed, p.maxRiseSpeed);

            Position += (Velocity + Wind) * dt;

            // 스태미나 회복 (공중에서만: 땅에 닿아 있는 동안은 쉬어도 차지 않는다)
            // 피로가 쌓인 만큼 상한이 내려가 있어, 그 위로는 차지 않는다
            if (!Grounded && Time - Mathf.Max(_lastFlapTime, _lastExertTime) >= p.staminaRegenDelay)
                Stamina = Mathf.Min(StaminaCeiling, Stamina + p.staminaRegen * dt);

            Time += dt;
        }

        /// <summary>
        /// 물속 한 걸음. 기수가 향하는 쪽으로 일정한 속도(<see cref="WaterRules.SwimSpeed"/>)로 헤엄친다.
        /// - 기수를 숙이면 깊이 들어가고, 들면 올라간다. 실속·양력이 없다.
        /// - 날갯짓은 물을 한 번 크게 젓는 것: 앞·위로 밀려 나간 뒤 물의 저항으로 서서히 풀린다.
        /// - 가만히 있으면 천천히 떠오른다 (<see cref="WaterRules.Buoyancy"/>).
        /// </summary>
        void Swim(float dt, Vector2 stick)
        {
            var p = Params;
            float before = Pitch;
            PitchInBody(ref Pitch, ref Yaw, ref Bank, stick.y * p.pitchResponse * dt, p.allowLoops);
            Pitch = ClampPitch(before, Pitch, p, IsRolledOver);

            float turnLoad = TurnLoadMultiplier;
            StepBank(dt, stick.x, turnLoad);
            UprightIfDoublyFlipped();
            float upright = IsInverted ? -1f : 1f;
            Yaw += upright * TurnFactor(Bank, p.maxBank) * p.turnRate * WaterRules.TurnScale * turnLoad * dt;

            float cruise = Mathf.Max(p.minSpeed, WaterRules.SwimSpeed);
            float rate = Speed > cruise ? WaterRules.Drag : WaterRules.SwimAccel;
            Speed = Mathf.MoveTowards(Speed, cruise, rate * dt);
            float rise = WaterRules.Buoyancy * Mathf.Clamp01(SurfaceGap - WaterRules.FloatDepth);
            VerticalSpeed = Mathf.MoveTowards(VerticalSpeed, rise, WaterRules.VerticalDrag * dt);
            if (BoostTimeLeft > 0f) BoostTimeLeft = Mathf.Max(0f, BoostTimeLeft - dt);

            Position += Velocity * dt;

            // 물속에서는 회복 없이 계속 닳는다
            Stamina = Mathf.Max(0f, Stamina - WaterRules.StaminaDrain * dt);
            Time += dt;
        }
    }
}
