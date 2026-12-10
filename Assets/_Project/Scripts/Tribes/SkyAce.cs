using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>비행 기병이 지금 하는 기동 (R-403)</summary>
    public enum AceMove
    {
        /// <summary>성채·병영에서 막 날아올라 고도를 잡는다</summary>
        Scramble,
        /// <summary>멀리서 드래곤이 갈 자리를 앞질러 겨누며 곧장 다가간다 (정면 요격)</summary>
        Intercept,
        /// <summary>붐앤줌 1: 드래곤보다 높이 올라가 자리를 잡는다</summary>
        BoomClimb,
        /// <summary>붐앤줌 2: 높이에서 내리꽂으며 속도를 얻고 쏜다</summary>
        BoomDive,
        /// <summary>붐앤줌 3: 내리꽂은 속도로 가파르게 다시 올라간다</summary>
        Zoom,
        /// <summary>편대 분산: 윙맨이 드래곤 옆으로 벌어져 두 방향에서 조인다</summary>
        Bracket,
        /// <summary>뒤를 잡으려는 추격: 드래곤 꼬리보다 조금 뒤를 겨눠 지나치지 않게 거리를 좁힌다</summary>
        LagPursuit,
        /// <summary>사격 자세: 드래곤 앞쪽을 겨누고 속도를 맞춰 쏜다</summary>
        Gun,
        /// <summary>지나침: 드래곤을 스쳐 지나간 뒤 곧장 날아간다</summary>
        Overshoot,
        /// <summary>벌리기: 다시 돌아설 거리를 벌린다</summary>
        Extend,
        /// <summary>재진입: 높이를 쓰며 크게 돌아 다시 드래곤 쪽을 본다</summary>
        Reversal,
        /// <summary>회피 1: 꼬리를 물리면 옆으로 급선회한다 (속도를 잃는다)</summary>
        Break,
        /// <summary>회피 2: 좌우로 번갈아 비틀며 조준을 흔든다</summary>
        Jink,
        /// <summary>윙맨이 편대장 옆 자리로 돌아간다</summary>
        Rejoin,
        /// <summary>경보가 끝나 마을로 돌아간다</summary>
        Return
    }

    /// <summary>비행 기병 성능 (탈것마다 다르다)</summary>
    [System.Serializable]
    public struct AceParams
    {
        /// <summary>평소 · 가장 느린 · 가장 빠른 속도 (m/s)</summary>
        public float cruiseSpeed, minSpeed, maxSpeed;
        /// <summary>가장 잘 도는 속도와 그때의 선회 속도 (도/s)</summary>
        public float cornerSpeed, maxTurnRate;
        /// <summary>날갯짓으로 내는 가속 (m/s²)과 내리꽂을 때 중력으로 얻는 비율</summary>
        public float accel, gravityGain;
        /// <summary>급선회할 때 잃는 속도 (m/s², 최대 선회일 때)</summary>
        public float turnBleed;
        /// <summary>쏘는 거리와 조준 원뿔 반각 (도)</summary>
        public float fireRange, fireCone;
        /// <summary>이 거리 안으로 들면 스쳐 지나간 것으로 본다 (m)</summary>
        public float mergeRange;
        /// <summary>지나친 뒤 다시 돌아서기 전에 벌리는 거리 (m)</summary>
        public float extendDistance;
        /// <summary>붐앤줌: 드래곤보다 이만큼 높이 올라가서 내리꽂는다 (m)</summary>
        public float boomHeight;
        /// <summary>땅에서 이만큼은 떠 있으려 한다 (m)</summary>
        public float floor;

        public static AceParams Default => new AceParams
        {
            cruiseSpeed = 24f, minSpeed = 12f, maxSpeed = 42f,
            cornerSpeed = 25f, maxTurnRate = 95f,
            accel = 7f, gravityGain = 7f, turnBleed = 9f,
            fireRange = 48f, fireCone = 9f,
            mergeRange = 16f, extendDistance = 75f, boomHeight = 34f, floor = 14f
        };
    }

    /// <summary>비행 기병 한 기의 머릿속 (기동과 그 기동의 기억)</summary>
    public struct AcePilot
    {
        public AceMove move;
        /// <summary>이 기동을 시작한 때와, 이 기동을 적어도 이때까지는 한다</summary>
        public float since, until;
        /// <summary>0 = 편대장, 1 = 윙맨</summary>
        public int role;
        /// <summary>윙맨이 벌어지는 쪽 (-1 왼쪽 · +1 오른쪽). 회피 방향에도 쓴다</summary>
        public int side;
        /// <summary>붐앤줌을 즐기는 기병 (아니면 선회전)</summary>
        public bool boomer;
        /// <summary>벌리기·재진입을 시작한 자리와 방향</summary>
        public Vector3 anchor, heading;
        /// <summary>회피 비틀기 방향이 바뀌는 때</summary>
        public float jinkFlip;
        public int jinkSign;
        /// <summary>지나친 횟수 (정면 → 꼬리 잡기로 넘어가는 판단)</summary>
        public int passes;

        public AcePilot(int role, int side, bool boomer)
        {
            move = AceMove.Scramble;
            since = 0f;
            until = 0f;
            this.role = role;
            this.side = side == 0 ? 1 : side;
            this.boomer = boomer;
            anchor = Vector3.zero;
            heading = Vector3.forward;
            jinkFlip = 0f;
            jinkSign = 1;
            passes = 0;
        }
    }

    /// <summary>판단에 필요한 지금 모습</summary>
    public struct AceContext
    {
        public Vector3 pos, fwd;
        public float speed;
        public Vector3 target, targetVel;
        public float time;
        /// <summary>발밑 땅 높이</summary>
        public float groundY;
        /// <summary>윙맨이면 편대장 자리와 방향 (없으면 hasLead = false)</summary>
        public bool hasLead;
        public Vector3 leadPos, leadFwd;
        /// <summary>돌아갈 곳 (경보가 끝났을 때)</summary>
        public bool returning;
        public Vector3 home;
    }

    /// <summary>판단 결과: 어디로 얼마나 빨리, 얼마나 세게 돌고, 쏠지</summary>
    public struct AceCommand
    {
        public Vector3 desired;
        public float speed;
        /// <summary>선회 배율 (1 = 보통, 크면 급선회로 속도를 더 잃는다)</summary>
        public float turnScale;
        /// <summary>몸을 더 기울이는 각 (회피 비틀기)</summary>
        public float roll;
        public bool fire;
    }

    /// <summary>
    /// 비행 기병의 공중전 기동 (R-403, 순수 계산 → 테스트 가능).
    /// 이름·모습은 따오지 않고, 전투기 공중전의 기동 방식만 참고했다:
    /// 정면 요격 → 스쳐 지나감 → 벌리기 → 높이를 쓰는 재진입, 높이에서 내리꽂고 다시 솟는 붐앤줌,
    /// 윙맨이 양옆으로 벌어져 조이는 브래킷, 꼬리 뒤를 겨눠 지나치지 않게 붙는 지연 추격, 사격 자세,
    /// 꼬리를 물리면 급선회 후 좌우 비틀기로 빠져나가는 회피.
    /// 몸은 에너지를 따른다: 내리꽂으면 빨라지고 솟으면 느려지며, 가장 잘 도는 속도(코너 속도)가 있고 급선회하면 속도를 잃는다.
    /// </summary>
    public static class SkyAce
    {
        /// <summary>판단을 다시 하는 최소 간격 (s). 매 프레임 마음을 바꾸면 기동이 떨린다</summary>
        public const float MinHold = 0.35f;

        /// <summary>
        /// 그 속도에서 돌 수 있는 선회 속도 (도/s). 코너 속도보다 느리면 양력이 모자라 덜 돌고(속도에 비례),
        /// 빠르면 몸이 버티는 힘(G)에 막혀 덜 돈다(속도에 반비례)
        /// </summary>
        public static float TurnRate(float speed, in AceParams a)
        {
            float v = Mathf.Max(0.1f, speed);
            float k = v < a.cornerSpeed ? v / a.cornerSpeed : a.cornerSpeed / v;
            return a.maxTurnRate * k;
        }

        /// <summary>내 앞과 상대 쪽 사이 각 (도). 작을수록 상대를 똑바로 겨눈다</summary>
        public static float AntennaAngle(Vector3 pos, Vector3 fwd, Vector3 target)
        {
            var to = target - pos;
            return to.sqrMagnitude < 1e-4f ? 0f : Vector3.Angle(fwd, to);
        }

        /// <summary>내가 상대 꼬리 쪽에 얼마나 있는지 (도). 0 = 바로 뒤, 180 = 바로 앞</summary>
        public static float TailAngle(Vector3 pos, Vector3 target, Vector3 targetVel)
        {
            var back = -targetVel;
            var from = pos - target;
            if (back.sqrMagnitude < 1e-4f || from.sqrMagnitude < 1e-4f) return 90f;
            return Vector3.Angle(back, from);
        }

        /// <summary>
        /// 상대가 내 꼬리를 물었는지: 상대가 내 뒤쪽(꼬리 70° 안)에 가까이 있고 나를 겨누고 있다
        /// </summary>
        public static bool Threatened(in AceContext c, float range = 42f)
        {
            var from = c.target - c.pos;
            float d = from.magnitude;
            if (d > range || d < 0.1f) return false;
            bool behindMe = Vector3.Angle(-c.fwd, from) < 70f;
            bool pointing = c.targetVel.sqrMagnitude > 1f && Vector3.Angle(c.targetVel, -from) < 30f;
            return behindMe && pointing;
        }

        /// <summary>쏠 자리: 탄이 날아가는 동안 상대가 갈 곳 (속도 projectile)</summary>
        public static Vector3 LeadPoint(Vector3 pos, Vector3 target, Vector3 targetVel, float projectile)
        {
            float t = (target - pos).magnitude / Mathf.Max(1f, projectile);
            return target + targetVel * Mathf.Min(t, 2f);
        }

        static void Switch(ref AcePilot p, AceMove move, float time, float hold)
        {
            p.move = move;
            p.since = time;
            p.until = time + hold;
        }

        /// <summary>
        /// 이번 프레임의 판단. 기동이 끝나거나(until), 끝나지 않아도 꼭 바꿔야 할 일(꼬리를 물림, 스쳐 지나감)이 생기면 다음 기동을 고른다
        /// </summary>
        public static AceCommand Plan(ref AcePilot p, in AceContext c, in AceParams a, float projectile = 60f)
        {
            var cmd = new AceCommand { speed = a.cruiseSpeed, turnScale = 1f, desired = c.fwd };
            Vector3 to = c.target - c.pos;
            float range = to.magnitude;
            Vector3 toDir = range > 0.01f ? to / range : c.fwd;
            float ata = AntennaAngle(c.pos, c.fwd, c.target);
            float tail = TailAngle(c.pos, c.target, c.targetVel);
            float targetSpeed = c.targetVel.magnitude;
            float above = c.pos.y - c.target.y;
            bool ahead = Vector3.Dot(to, c.fwd) > 0f;

            if (c.returning)
            {
                if (p.move != AceMove.Return) Switch(ref p, AceMove.Return, c.time, 0f);
            }
            else if (p.move == AceMove.Return) Switch(ref p, AceMove.Intercept, c.time, MinHold);

            // ── 반드시 끊고 들어가는 일 ──
            if (p.move != AceMove.Return && p.move != AceMove.Scramble)
            {
                // 꼬리를 물렸다: 급선회부터
                if (p.move != AceMove.Break && p.move != AceMove.Jink && Threatened(c))
                {
                    // 상대 반대쪽으로 돈다 (상대가 내 오른쪽 뒤면 왼쪽으로)
                    var right = Vector3.Cross(Vector3.up, c.fwd);
                    p.side = Vector3.Dot(to, right) > 0f ? -1 : 1;
                    Switch(ref p, AceMove.Break, c.time, 1.3f);
                }
                // 스쳐 지나갔다: 바로 돌지 않고 지나친다
                // 붐앤줌은 맞히든 못 맞히든 한 번 내리꽂고 지나가면(또는 드래곤 높이 아래로 내려가면) 바로 솟는다 (선회전에 말려들지 않는다)
                else if ((p.move == AceMove.Intercept || p.move == AceMove.Gun || p.move == AceMove.Bracket || p.move == AceMove.LagPursuit)
                         && range < a.mergeRange * 1.6f && !ahead
                         || p.move == AceMove.BoomDive && (!ahead && range < 70f || above < -4f))
                {
                    p.passes++;
                    p.anchor = c.pos;
                    p.heading = Flat(c.fwd);
                    Switch(ref p, p.move == AceMove.BoomDive ? AceMove.Zoom : AceMove.Overshoot, c.time, p.move == AceMove.BoomDive ? 1.8f : 0.9f);
                }
            }

            // ── 기동이 끝나면 다음 기동 ──
            if (c.time >= p.until && p.move != AceMove.Return) Decide(ref p, c, a, range, ata, tail, above);

            // ── 기동마다 갈 쪽과 속도 ──
            Vector3 lead = LeadPoint(c.pos, c.target, c.targetVel, projectile);
            switch (p.move)
            {
                case AceMove.Scramble:
                {
                    // 앞으로 나아가며 가파르게 솟는다
                    var f = Flat(c.fwd);
                    cmd.desired = (f + Vector3.up * 0.9f).normalized;
                    cmd.speed = a.cruiseSpeed;
                    break;
                }
                case AceMove.Intercept:
                {
                    // 앞질러 겨눈다 (갈 자리로 곧장)
                    cmd.desired = (lead - c.pos).normalized;
                    cmd.speed = a.maxSpeed * 0.9f;
                    break;
                }
                case AceMove.BoomClimb:
                {
                    // 드래곤 뒤 높은 곳 (조금 비켜서)
                    var back = c.targetVel.sqrMagnitude > 1f ? -c.targetVel.normalized : -toDir;
                    var side = Vector3.Cross(Vector3.up, Flat(back)) * (p.side * 25f);
                    var perch = c.target + Flat(back) * 70f + side + Vector3.up * a.boomHeight;
                    cmd.desired = (perch - c.pos).normalized;
                    cmd.desired.y = Mathf.Max(cmd.desired.y, 0.35f);
                    cmd.desired.Normalize();
                    cmd.speed = a.maxSpeed;
                    break;
                }
                case AceMove.BoomDive:
                {
                    // 내리꽂으며 앞질러 겨눈다. 날갯짓을 접어 속도를 얻는다
                    cmd.desired = (lead - c.pos).normalized;
                    cmd.speed = a.maxSpeed;
                    cmd.turnScale = 0.8f; // 빠르게 꽂히는 중엔 크게 못 돈다
                    break;
                }
                case AceMove.Zoom:
                {
                    // 내리꽂은 속도로 가파르게 솟는다 (상대에게서 멀어지는 쪽으로)
                    var f = p.heading.sqrMagnitude > 0.01f ? p.heading : Flat(c.fwd);
                    cmd.desired = (f * 0.55f + Vector3.up).normalized;
                    cmd.speed = a.maxSpeed;
                    break;
                }
                case AceMove.Bracket:
                {
                    // 드래곤 옆 앞쪽으로 벌어져 들어간다 (편대장과 반대쪽에서 조이게)
                    var tf = c.targetVel.sqrMagnitude > 1f ? Flat(c.targetVel.normalized) : Flat(toDir);
                    var right = Vector3.Cross(Vector3.up, tf);
                    var spot = c.target + right * (p.side * 55f) + tf * 30f + Vector3.up * 6f;
                    cmd.desired = (spot - c.pos).normalized;
                    cmd.speed = a.maxSpeed * 0.85f;
                    break;
                }
                case AceMove.LagPursuit:
                {
                    // 꼬리보다 조금 뒤를 겨눈다: 안쪽으로 파고들지 않으니 지나치지 않고 거리만 줄인다
                    var tf = c.targetVel.sqrMagnitude > 1f ? c.targetVel.normalized : toDir;
                    var lag = c.target - tf * Mathf.Clamp(range * 0.35f, 8f, 30f);
                    cmd.desired = (lag - c.pos).normalized;
                    cmd.speed = Mathf.Clamp(targetSpeed + 8f, a.minSpeed, a.maxSpeed);
                    break;
                }
                case AceMove.Gun:
                {
                    // 앞질러 겨누고 속도를 맞춘다 (너무 가까우면 늦춘다)
                    cmd.desired = (lead - c.pos).normalized;
                    float close = range < 22f ? -4f : 3f;
                    cmd.speed = Mathf.Clamp(targetSpeed + close, a.minSpeed, a.maxSpeed);
                    cmd.turnScale = 1.15f;
                    break;
                }
                case AceMove.Overshoot:
                {
                    // 지나친 그대로 조금 솟으며 곧장
                    var f = p.heading.sqrMagnitude > 0.01f ? p.heading : Flat(c.fwd);
                    cmd.desired = (f + Vector3.up * 0.15f).normalized;
                    cmd.speed = a.maxSpeed;
                    break;
                }
                case AceMove.Extend:
                {
                    // 등지고 벌린다. 높이가 넉넉하면 살짝 내려가며 속도를 얻는다
                    var away = Flat(c.pos - c.target);
                    if (away.sqrMagnitude < 0.01f) away = p.heading;
                    var f = (away.normalized + p.heading * 0.6f).normalized;
                    float dip = c.pos.y - c.groundY > a.floor * 2.5f ? -0.18f : 0.08f;
                    cmd.desired = (f + Vector3.up * dip).normalized;
                    cmd.speed = a.maxSpeed;
                    break;
                }
                case AceMove.Reversal:
                {
                    // 높이를 쓰며 크게 돈다: 높으면 내려가며(빨리), 낮으면 솟으며(좁게) 드래곤 쪽으로
                    var back = Flat(toDir);
                    float lift = c.pos.y - c.groundY > a.floor * 3f ? -0.25f : 0.55f;
                    cmd.desired = (back + Vector3.up * lift).normalized;
                    cmd.speed = a.cornerSpeed;
                    cmd.turnScale = 1.25f;
                    break;
                }
                case AceMove.Break:
                {
                    // 옆으로 급선회 (상대 반대쪽). 속도를 크게 잃는다
                    var right = Vector3.Cross(Vector3.up, Flat(c.fwd));
                    cmd.desired = (right * p.side + Flat(c.fwd) * 0.2f + Vector3.down * 0.1f).normalized;
                    cmd.speed = a.maxSpeed;
                    cmd.turnScale = 1.6f;
                    cmd.roll = 25f * p.side;
                    break;
                }
                case AceMove.Jink:
                {
                    // 좌우로 번갈아 비튼다 (내려가며 속도를 얻는다)
                    if (c.time >= p.jinkFlip)
                    {
                        p.jinkSign = -p.jinkSign;
                        p.jinkFlip = c.time + 0.45f;
                    }
                    var right = Vector3.Cross(Vector3.up, Flat(c.fwd));
                    float down = c.pos.y - c.groundY > a.floor * 2f ? -0.3f : 0.1f;
                    cmd.desired = (Flat(c.fwd) + right * (0.9f * p.jinkSign) + Vector3.up * down).normalized;
                    cmd.speed = a.maxSpeed;
                    cmd.turnScale = 1.4f;
                    cmd.roll = 55f * p.jinkSign;
                    break;
                }
                case AceMove.Rejoin:
                {
                    // 편대장 옆 뒤 자리
                    if (c.hasLead)
                    {
                        var lf = Flat(c.leadFwd);
                        var right = Vector3.Cross(Vector3.up, lf);
                        var slot = c.leadPos - lf * 9f + right * (p.side * 9f);
                        cmd.desired = (slot - c.pos).normalized;
                        float gap = (slot - c.pos).magnitude;
                        cmd.speed = Mathf.Clamp(a.cruiseSpeed + gap * 0.4f, a.minSpeed, a.maxSpeed);
                    }
                    else cmd.desired = (lead - c.pos).normalized;
                    break;
                }
                default: // Return
                {
                    var goal = c.home + Vector3.up * a.floor;
                    cmd.desired = (goal - c.pos).normalized;
                    cmd.speed = a.cruiseSpeed;
                    break;
                }
            }

            // 쏘기: 상대를 앞질러 겨눈 쪽이 원뿔 안이고 사거리 안 (회피·벌리기 중에는 못 쏜다)
            bool canFire = p.move == AceMove.Intercept || p.move == AceMove.Gun || p.move == AceMove.BoomDive || p.move == AceMove.LagPursuit || p.move == AceMove.Bracket;
            cmd.fire = canFire && range <= a.fireRange && AntennaAngle(c.pos, c.fwd, lead) <= a.fireCone;

            // 땅을 피한다: 낮으면 아래로는 못 가고, 아주 낮으면 솟는다
            float height = c.pos.y - c.groundY;
            if (height < a.floor)
            {
                float k = Mathf.Clamp01((a.floor - height) / a.floor);
                cmd.desired.y = Mathf.Max(cmd.desired.y, Mathf.Lerp(0f, 0.7f, k));
                cmd.desired.Normalize();
            }
            if (cmd.desired.sqrMagnitude < 1e-4f) cmd.desired = c.fwd;
            return cmd;
        }

        /// <summary>지금 기동이 끝났을 때 다음 기동을 고른다</summary>
        static void Decide(ref AcePilot p, in AceContext c, in AceParams a, float range, float ata, float tail, float above)
        {
            float t = c.time;
            switch (p.move)
            {
                case AceMove.Scramble:
                    // 문 위로 솟아 고도를 잡을 때까지
                    if (c.pos.y - c.groundY < a.floor * 1.6f) { p.until = t + 0.2f; return; }
                    break;
                case AceMove.Break:
                    Switch(ref p, AceMove.Jink, t, 1.6f);
                    p.jinkFlip = t + 0.45f;
                    return;
                case AceMove.Jink:
                    p.anchor = c.pos;
                    p.heading = Flat(c.fwd);
                    Switch(ref p, AceMove.Extend, t, 1.2f);
                    return;
                case AceMove.Overshoot:
                    Switch(ref p, AceMove.Extend, t, 1.0f);
                    return;
                case AceMove.Zoom:
                    // 솟은 꼭대기에서 다시 돌아선다 (붐앤줌 반복)
                    if (Flat(c.fwd).sqrMagnitude > 0f && c.speed > a.minSpeed + 3f && t - p.since < 3.5f) { p.until = t + 0.25f; return; }
                    Switch(ref p, AceMove.Reversal, t, 1.0f);
                    return;
                case AceMove.Extend:
                {
                    // 충분히 벌렸으면 돌아선다 (거리 또는 시간)
                    float gone = Flat(c.pos - p.anchor).magnitude;
                    if (gone < a.extendDistance && range < a.extendDistance * 1.2f && t - p.since < 4.5f) { p.until = t + 0.2f; return; }
                    Switch(ref p, AceMove.Reversal, t, 1.0f);
                    return;
                }
                case AceMove.Reversal:
                    // 다시 드래곤을 볼 때까지 돈다
                    if (ata > 35f && t - p.since < 5f) { p.until = t + 0.2f; return; }
                    break;
            }
            Engage(ref p, c, a, range, ata, tail, above);
        }

        /// <summary>싸움 거리에서 어떤 공격 기동을 할지</summary>
        static void Engage(ref AcePilot p, in AceContext c, in AceParams a, float range, float ata, float tail, float above)
        {
            float t = c.time;
            // 윙맨: 처음엔 편대장과 반대쪽으로 벌어져 조인다
            if (p.role == 1 && range > 70f && p.passes == 0 && p.move != AceMove.Bracket)
            {
                Switch(ref p, AceMove.Bracket, t, 2.5f);
                return;
            }
            // 붐앤줌 기병: 높이가 모자라면 먼저 솟고, 높으면 내리꽂는다
            if (p.boomer)
            {
                if (above >= a.boomHeight * 0.65f && range < 150f)
                {
                    Switch(ref p, AceMove.BoomDive, t, 1.0f);
                    return;
                }
                if (range > 45f)
                {
                    Switch(ref p, AceMove.BoomClimb, t, 1.2f);
                    return;
                }
            }
            // 꼬리 쪽이면 뒤를 잡는다: 멀면 지연 추격, 가깝고 겨눴으면 사격 자세
            if (tail < 70f)
            {
                if (range < 55f && ata < 40f) Switch(ref p, AceMove.Gun, t, 1.2f);
                else Switch(ref p, AceMove.LagPursuit, t, 0.9f);
                return;
            }
            // 멀거나 정면이면 앞질러 요격 (정면으로 스쳐 쏜다)
            if (range > 120f || tail > 120f)
            {
                Switch(ref p, AceMove.Intercept, t, 1.0f);
                return;
            }
            // 옆구리: 꼬리 쪽으로 돌아 들어간다
            Switch(ref p, AceMove.LagPursuit, t, 0.9f);
        }

        /// <summary>
        /// 몸을 움직인다: 선회 속도 한도 안에서 원하는 쪽으로 돌고, 날갯짓·중력·급선회로 속도가 바뀐다
        /// </summary>
        public static void Fly(ref Vector3 pos, ref Vector3 fwd, ref float speed, in AceCommand cmd, float dt, in AceParams a)
        {
            if (dt <= 0f) return;
            var want = cmd.desired.sqrMagnitude > 1e-4f ? cmd.desired.normalized : fwd;
            float rate = TurnRate(speed, a) * Mathf.Max(0.1f, cmd.turnScale);
            float maxRad = rate * Mathf.Deg2Rad * dt;
            float angle = Vector3.Angle(fwd, want) * Mathf.Deg2Rad;
            fwd = RotateTowards(fwd, want, maxRad);
            // 돈 만큼 (한도 대비) 속도를 잃는다. 급선회일수록 더
            float turned = Mathf.Min(angle, maxRad) / Mathf.Max(1e-4f, TurnRate(a.cornerSpeed, a) * Mathf.Deg2Rad * dt);
            speed -= a.turnBleed * Mathf.Clamp01(turned) * Mathf.Max(1f, cmd.turnScale) * dt;
            // 날갯짓: 원하는 속도로 (빠를 땐 천천히 줄어든다)
            float diff = cmd.speed - speed;
            speed += Mathf.Clamp(diff, -a.accel * 0.6f * dt, a.accel * dt);
            // 중력: 내려가면 빨라지고 올라가면 느려진다
            speed -= fwd.y * a.gravityGain * dt;
            speed = Mathf.Clamp(speed, a.minSpeed, a.maxSpeed);
            pos += fwd * (speed * dt);
        }

        /// <summary>from을 to 쪽으로 maxRad(라디안)까지만 돌린다 (단위 벡터)</summary>
        public static Vector3 RotateTowards(Vector3 from, Vector3 to, float maxRad)
        {
            from = from.sqrMagnitude > 1e-8f ? from.normalized : Vector3.forward;
            to = to.sqrMagnitude > 1e-8f ? to.normalized : from;
            float dot = Mathf.Clamp(Vector3.Dot(from, to), -1f, 1f);
            float angle = Mathf.Acos(dot);
            if (angle <= maxRad || angle < 1e-5f) return to;
            var axis = Vector3.Cross(from, to);
            if (axis.sqrMagnitude < 1e-8f)
            {
                // 정반대: 위쪽(아니면 오른쪽)을 축으로 돈다
                axis = Vector3.Cross(from, Mathf.Abs(from.y) < 0.9f ? Vector3.up : Vector3.right);
            }
            axis.Normalize();
            float cos = Mathf.Cos(maxRad), sin = Mathf.Sin(maxRad);
            var v = from * cos + Vector3.Cross(axis, from) * sin + axis * (Vector3.Dot(axis, from) * (1f - cos));
            return v.normalized;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
