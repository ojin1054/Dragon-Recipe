using System;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 성장 단계별 비행 수치. 순수 데이터라 EditMode 테스트에서 직접 만들어 쓸 수 있다.
    /// </summary>
    [Serializable]
    public class FlightParams
    {
        [Header("중력 / 양력")]
        [Tooltip("게임용 중력 가속도 (m/s²)")]
        public float gravity = 12f;
        [Tooltip("기준 속도에서 중력을 얼마나 상쇄하는지 (1 = 완전히 상쇄)")]
        public float liftCoefficient = 0.55f;
        [Tooltip("이 속도에서 양력 = liftCoefficient. 양력은 속도의 제곱에 비례")]
        public float liftReferenceSpeed = 14f;
        [Tooltip("수직 속도 감쇠 (클수록 낙하 종단속도가 작아짐)")]
        public float verticalDamping = 1.2f;
        public float maxSinkSpeed = 14f;
        public float maxRiseSpeed = 7f;

        [Header("속도")]
        [Tooltip("공기 저항 계수 (v² 비례)")]
        public float drag = 0.007f;
        public float minSpeed = 3f;
        [Tooltip("이 속도 아래로 떨어지면 실속: 양력이 급감하고 기수가 내려간다")]
        public float stallSpeed = 8f;
        public float maxSpeed = 40f;

        [Header("하강 (기수를 숙이면 날개를 접고 내리꽂는다)")]
        [Tooltip("하강 중 중력이 속도로 바뀌는 배율 (1 = 예전과 같음). 클수록 빨리 가속")]
        public float diveAcceleration = 1.8f;
        [Tooltip("최대로 숙였을 때 공기 저항 배율 (1 = 그대로, 작을수록 날개를 접어 덜 받음)")]
        public float diveDragScale = 0.45f;
        [Tooltip("최대로 숙였을 때 최고 속도에 더해지는 값 (m/s). 덜 숙이면 그만큼 덜 붙는다")]
        public float diveMaxSpeedBonus = 20f;

        [Header("이륙: 달리기 (= 파워 → 출발 속도)")]
        [Tooltip("탭 한 번에 붙는 달리기 속도 (m/s)")]
        public float runTapAccel = 3f;
        public float runMaxSpeed = 11f;
        [Tooltip("탭을 멈추면 줄어드는 달리기 속도 (m/s²)")]
        public float runFriction = 3f;
        [Tooltip("달리기 파워 0일 때 출발 속도")]
        public float launchSpeed = 12f;
        [Tooltip("최고 속도로 달려 뛰었을 때 출발 속도")]
        public float launchMaxSpeed = 24f;

        [Header("이륙: 웅크리기 (= 높이)")]
        [Tooltip("절벽 끝에서 이 거리 안(도약 구간)에서만 웅크릴 수 있다 (m)")]
        public float jumpZoneLength = 10f;
        [Tooltip("절벽 끝까지 이 거리 안에서 떼면 위치 만점 (m)")]
        public float perfectJumpDistance = 2.5f;
        [Tooltip("이 시간 동안 웅크려야 끝까지 웅크린 것 (초)")]
        public float crouchFullTime = 0.45f;
        [Tooltip("쓰지 않음: 웅크리는 동안은 웅크리기 직전 달리기 속도를 그대로 지닌다")]
        public float crouchDecel = 5f;
        [Tooltip("높이 점수가 이 이상이면 '좋은 도약'")]
        public float goodJumpThreshold = 0.6f;
        [Tooltip("높이 점수 0일 때 뛰어오르는 수직 속도")]
        public float launchRise = 2f;
        [Tooltip("높이 점수 1일 때 뛰어오르는 수직 속도 (maxRiseSpeed를 넘지 않음)")]
        public float launchMaxRise = 7f;
        [Tooltip("높이 점수 1일 때 출발 기수 각도 (deg). 속도를 높이로 바꿔 준다")]
        public float launchMaxPitch = 22f;
        [Tooltip("완벽한 도약일 때 기수 각도 배율")]
        public float launchPerfectBonus = 1.25f;
        [Tooltip("발을 헛디뎌 떨어질 때 기수 각도 (deg, 음수 = 아래)")]
        public float stumblePitch = -15f;

        [Header("이륙: 모두 완벽 (최고 속도로 달리고 끝까지 웅크려 절벽 끝에서 뜀)")]
        [Tooltip("달리기 속도가 최고 달리기 속도의 이 비율 이상이고 도약이 완벽하면 '모두 완벽'")]
        [Range(0f, 1f)] public float perfectRunFraction = 0.95f;
        [Tooltip("모두 완벽하면 그 비행 동안 내리꽂을 때 가속 배율 (diveAcceleration에 곱함)")]
        public float perfectDiveAcceleration = 1.4f;
        [Tooltip("모두 완벽하면 그 비행 동안 최대로 숙였을 때 최고 속도에 더 붙는 값 (m/s)")]
        public float perfectDiveSpeedBonus = 10f;
        [Tooltip("모두 완벽하면 출발할 때 최대 스태미나의 이 비율만큼 넘치는 스태미나를 더 준다 (0.3 = 30%)")]
        public float perfectLaunchOverflow = 0.3f;

        [Header("조종")]
        [Tooltip("공중제비 허용: 켜면 기수를 계속 당겨 세로로 한 바퀴 돌 수 있다 (maxPitchUp은 카메라가 따라 돌기 시작하는 각도로만 쓰임)")]
        public bool allowLoops = true;
        public float maxPitchUp = 35f;
        [Tooltip("아래로 도는 공중제비 허용: 켜면 기수를 계속 숙여 아래로도 한 바퀴 돌 수 있다 (끄면 maxPitchDown에서 멈춤)")]
        public bool allowDownLoops = true;
        [Tooltip("최대로 숙인 것으로 치는 각도 (하강 가속·최고 속도가 여기서 최대). allowDownLoops를 끄면 숙일 수 있는 한계이기도 하다")]
        public float maxPitchDown = 70f;
        [Tooltip("스틱을 끝까지 밀었을 때 기수가 돌아가는 속도 (deg/s). 손을 떼면 그 각도를 유지")]
        public float pitchResponse = 60f;
        [Tooltip("최대 기울기일 때의 선회 속도 (deg/s)")]
        public float turnRate = 70f;
        [Tooltip("최대 선회 속도가 나오는 기울기 (deg). 옆으로 한 바퀴를 허용하면 이 너머로도 계속 기울일 수 있다")]
        public float maxBank = 45f;
        [Tooltip("옆으로 한 바퀴(배럴 롤) 허용: 켜면 스틱을 계속 밀어 좌우로 360도 돌 수 있다 (끄면 maxBank에서 멈춤)")]
        public bool allowRolls = true;
        [Tooltip("스틱을 계속 밀 때 옆으로 도는 최고 속도 (deg/s). bankResponse에서 시작해 여기까지 빨라진다")]
        public float rollResponse = 180f;
        [Tooltip("옆으로 도는 속도가 빨라지는 정도 (deg/s²)")]
        public float rollAcceleration = 300f;
        [Tooltip("스틱을 끝까지 밀었을 때 몸이 기울어지는 속도 (deg/s). 손을 떼면 그 기울기를 유지")]
        public float bankResponse = 90f;

        [Header("제동 (왼쪽 Ctrl / 패드 LT)")]
        [Tooltip("제동을 누르는 동안 줄어드는 속도 (m/s²). 실속 속도 × 1.2 아래로는 줄이지 않는다")]
        public float airBrakeDecel = 12f;
        [Tooltip("제동하는 동안 몸을 드는 각도 (deg, 날개를 펴 공기를 받는 자세)")]
        public float airBrakePose = 28f;
        [Tooltip("제동하는 동안 모자란 양력을 채우는 정도 (0~1). 1이면 느려져도 가라앉지 않는다")]
        [Range(0f, 1f)] public float airBrakeLift = 0.7f;

        [Header("코브라 기동 (제동을 누른 채 기수를 끝까지 당기면 몸을 세워 급제동, 누르는 동안 버틴다)")]
        [Tooltip("선회 버프·업그레이드가 쌓인 배율 (1 = 없음). 코브라 기동을 쓸 수 있는지 가른다")]
        public float agility = 1f;
        [Tooltip("코브라 기동을 배웠다 (업그레이드). 배우지 않아도 선회 배율이 cobraMinAgility 이상이면 쓸 수 있다")]
        public bool allowCobra;
        [Tooltip("선회 배율이 이 이상이어야 코브라 기동을 쓸 수 있다")]
        public float cobraMinAgility = 1.15f;
        [Tooltip("이 속도 이상에서만 코브라 기동이 나온다 (m/s)")]
        public float cobraMinSpeed = 16f;
        [Tooltip("짧게 눌렀을 때 몸을 세웠다가 다시 눕히기까지 (초). 앞 60%는 세우고 버티고, 뒤 40%는 눕힌다")]
        public float cobraDuration = 0.9f;
        [Tooltip("그 뒤로 더 버틸 수 있는 시간 (초). 버티는 동안 속도가 더 빠진다")]
        public float cobraMaxHold = 2f;
        [Tooltip("더 버티는 동안 초당 드는 스태미나")]
        public float cobraHoldStaminaPerSecond = 14f;

        [Header("쿨빗 (코브라로 세운 뒤 제동만 놓고 계속 당기면 제자리에서 뒤로 한 바퀴)")]
        public bool allowKulbit = true;
        [Tooltip("세운 자세에서 뒤로 넘어가 한 바퀴를 마치기까지 (초)")]
        public float kulbitDuration = 1.05f;
        [Tooltip("쿨빗에 드는 스태미나 (한 번에). 모자라면 코브라로 버티기만 한다")]
        public float kulbitStaminaCost = 22f;
        [Tooltip("몸을 세우는 각도 (deg). 가는 방향은 그대로다. 수직(90)을 넘겨 배를 앞으로 내민다 (에이스 컴뱃 7 코브라)")]
        public float cobraMaxAngle = 110f;
        [Tooltip("세울 때 넘쳤다가 자리 잡는 각도 (deg)")]
        public float cobraOvershoot = 7f;
        [Tooltip("눕힐 때 기수가 수평 아래로 살짝 떨어졌다 돌아오는 각도 (deg)")]
        public float cobraNoseDip = 10f;
        [Tooltip("기동이 끝났을 때 남는 속도 비율")]
        [Range(0.1f, 1f)] public float cobraSpeedKeep = 0.45f;
        public float cobraStaminaCost = 18f;
        [Tooltip("하이 G 턴(G포스 기동)을 하는 동안 초당 드는 스태미나. 바닥나면 하이 G 턴이 풀린다")]
        public float highGStaminaPerSecond = 12f;

        [Header("선회 탄력 (업그레이드로 열림)")]
        [Tooltip("크게 돌고 몸을 펴면 붙는 추가 속도 (m/s, 반 바퀴 돌았을 때). 0이면 없다")]
        public float turnSlingshot;
        [Tooltip("선회 탄력이 붙는 시간 (초)")]
        public float turnSlingshotTime = 1.6f;

        [Header("정지 비행 (날갯짓을 꾹 누름, 업그레이드로 열림)")]
        public bool allowHover;
        [Tooltip("정지 비행에 들어가면 초당 속도의 이 배만큼 줄어든다 (빠를수록 세게 제동, 뚝 멈추지 않는다)")]
        public float hoverBrake = 2.2f;
        public float hoverStaminaPerSecond = 14f;
        [Tooltip("스태미나가 이만큼은 있어야 정지 비행을 시작한다")]
        public float hoverMinStamina = 10f;
        [Tooltip("정지 비행 중 스틱 좌우로 몸을 돌리는 속도 (deg/s)")]
        public float hoverTurnRate = 110f;
        [Tooltip("정지 비행 중 스틱 위아래로 겨누는 속도 (deg/s)")]
        public float hoverPitchRate = 60f;
        [Tooltip("정지 비행 중 위아래로 겨눌 수 있는 한계 (deg)")]
        public float hoverMaxPitch = 60f;
        [Tooltip("제동하는 동안 몸을 세우는 각도 (deg). 멈추면 다시 겨눈 쪽을 본다")]
        public float hoverBrakeLean = 40f;

        [Header("날갯짓")]
        [Tooltip("이 단계는 플레이어의 날갯짓 개입 없이는 고도를 유지할 수 없음 (UI 안내용)")]
        public bool needsFlapping = true;
        [Tooltip("날갯짓 한 번에 더해지는 상승 속도 (m/s)")]
        public float flapLift = 4f;
        [Tooltip("날갯짓 한 번에 더해지는 전진 속도 (m/s)")]
        public float flapThrust = 1.5f;
        public float flapStaminaCost = 8f;
        public float maxStamina = 100f;
        [Tooltip("초당 스태미나 회복량")]
        public float staminaRegen = 6f;
        [Tooltip("마지막 날갯짓 후 회복이 시작되기까지의 시간")]
        public float staminaRegenDelay = 0.5f;
        [Tooltip("공중에 있는 1초마다 쌓이는 피로 (스태미나 단위). 스태미나는 최대치에서 피로를 뺀 만큼까지만 찬다 → 활공만으로 무한히 날 수 없다. 최대 스태미나가 클수록(성체·업그레이드) 오래 난다")]
        public float airFatiguePerSecond = 0.6f;
        [Tooltip("공중에서 먹이를 먹어 회복한 스태미나 중 이 비율만큼 피로가 풀린다")]
        [Range(0f, 1f)] public float eatFatigueRecovery = 0.5f;
        [Tooltip("배고파서 줄어든 스태미나 비율 (0 = 배부름, 0.5 = 절반). 비행을 시작할 때 이만큼 피로가 쌓인 채로 출발한다. 둥지 상태(CareLogic)가 정한다")]
        [Range(0f, 1f)] public float hungerStaminaLoss;

        [Header("날갯짓 리듬")]
        [Tooltip("가장 효율적인 날갯짓 간격 (초)")]
        public float idealFlapInterval = 0.6f;
        [Tooltip("이상적 간격 ± 이 값 안이면 '완벽한 날갯짓'")]
        public float perfectWindow = 0.2f;
        public float perfectBonus = 1.3f;

        [Header("먹이 매달기 (무게)")]
        [Tooltip("드래곤의 힘 (DragonStats.strength가 들어감). 매단 동물 힘의 합이 이만큼이면 '무게 1배'")]
        public float carryStrength = 20f;
        [Tooltip("무게 1배일 때 잃는 양력 비율 (최대 80%)")]
        public float payloadLiftPenalty = 0.3f;
        [Tooltip("무게 1배일 때 잃는 날갯짓 상승력 비율 (최대 70%)")]
        public float payloadFlapPenalty = 0.25f;
        [Tooltip("무게 1배일 때 둔해지는 선회·기울기 비율 (최대 60%)")]
        public float payloadTurnPenalty = 0.3f;

        [Header("체력")]
        [Tooltip("비행을 시작할 때 체력. 0이 되면 추락(부상)으로 끝난다")]
        public float maxHealth = 100f;
        [Tooltip("땅에 닿을 때마다 받는 기본 피해")]
        public float touchDamage = 2f;
        [Tooltip("땅으로 파고드는 속도 1 m/s당 추가 피해. 가파르고 빠르게 닿을수록 커진다")]
        public float impactDamagePerSpeed = 6f;
        [Tooltip("땅으로 파고드는 속도가 이 이하면 추가 피해 없음 (m/s)")]
        public float impactFreeSpeed = 2f;
        [Tooltip("땅에서 미끄러지는 동안 초당 피해")]
        public float skidDamagePerSecond = 1.5f;

        [Header("착지 / 충돌")]
        [Tooltip("이 하강 속도 이하로 지면에 닿으면 끝나지 않고 미끄러진다 (넘으면 추락)")]
        public float safeLandingSink = 4.5f;
        [Tooltip("이 수평 속도 이하로 지면에 닿으면 안전 착지")]
        public float safeLandingSpeed = 17f;
        [Tooltip("(쓰지 않음) 예전에는 지면에 닿은 채 이 시간이 지나면 착지로 끝났다. 지금은 속도가 최저 속도까지 떨어져 멈춰야 끝난다")]
        public float touchdownGrace = 1.8f;
        [Tooltip("지면에서 미끄러질 때 줄어드는 속도 (m/s²)")]
        public float groundFriction = 4f;
        [Tooltip("지면에 닿는 순간 잃는 속도 비율의 최대값 (닿는 각도가 groundImpactMaxAngle 이상일 때)")]
        public float groundImpactLoss = 0.5f;
        [Tooltip("이 각도(deg) 이상으로 내리꽂듯 닿으면 감속이 최대. 스치듯 얕게 닿을수록 덜 감속")]
        public float groundImpactMaxAngle = 20f;

        /// <summary>업그레이드로 연 비행 기술 (R-347). 저장하지 않고 비행 수치를 만들 때마다 채운다</summary>
        [System.NonSerialized] FlightTricks _tricks;
        public FlightTricks Tricks
        {
            get => _tricks ??= new FlightTricks();
            set => _tricks = value;
        }

        public FlightParams Clone() => (FlightParams)MemberwiseClone();
    }
}
