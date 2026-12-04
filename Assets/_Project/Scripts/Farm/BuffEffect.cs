using System;
using System.Collections.Generic;
using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Farm
{
    /// <summary>조합 동물을 먹으면 붙는 버프가 바꾸는 비행 수치</summary>
    public enum BuffStat
    {
        /// <summary>최대 스태미나 (maxStamina)</summary>
        MaxStamina,
        /// <summary>스태미나 회복 속도 (staminaRegen)</summary>
        StaminaRegen,
        /// <summary>날갯짓 상승력 (flapLift)</summary>
        FlapLift,
        /// <summary>날갯짓 전진력과 최고 속도 (flapThrust, maxSpeed)</summary>
        Speed,
        /// <summary>활공 양력 (liftCoefficient)</summary>
        Glide,
        /// <summary>선회·기울기 속도 (turnRate, bankResponse)</summary>
        Agility,
        /// <summary>무거운 먹이를 드는 힘 (carryStrength)</summary>
        CarryStrength,
        /// <summary>최대 체력 (maxHealth)</summary>
        MaxHealth,
        /// <summary>땅에 닿거나 미끄러질 때 받는 피해 (배율이 1보다 작을수록 덜 다침)</summary>
        DamageTaken,
        /// <summary>날갯짓 한 번에 드는 스태미나 (배율이 1보다 작을수록 덜 든다)</summary>
        StaminaCost,
        /// <summary>옆으로 구르는 속도 (rollResponse, rollAcceleration). 저장된 값이 바뀌지 않게 맨 뒤에 둔다</summary>
        Roll,
        /// <summary>출발 달리기: 탭 가속과 출발 속도 (runTapAccel, launchSpeed, launchMaxSpeed)</summary>
        Run,
        /// <summary>웅크리기: 빨리 끝까지 웅크리고 더 높은 각도로 뛴다 (crouchFullTime ÷, launchMaxPitch ×)</summary>
        Crouch,

        // ── 업그레이드 단계마다 붙는 효과 (R-288). 저장된 값이 바뀌지 않게 여기부터는 맨 뒤에만 더한다 ──
        /// <summary>날갯짓 가속 (flapThrust)</summary>
        Thrust,
        /// <summary>내리꽂기: 하강 가속과 하강 최고 속도 (diveAcceleration, diveMaxSpeedBonus)</summary>
        Dive,
        /// <summary>가라앉는 속도 한계 (maxSinkSpeed, 1보다 작을수록 천천히 가라앉아 오래 활공)</summary>
        Sink,
        /// <summary>실속 속도 (stallSpeed, 1보다 작을수록 느리게 날아도 버틴다)</summary>
        Stall,
        /// <summary>오르는 속도 한계 (maxRiseSpeed)</summary>
        Climb,
        /// <summary>날갯짓 박자 판정 폭 (perfectWindow)</summary>
        Rhythm,
        /// <summary>완벽한 날갯짓의 힘 (perfectBonus)</summary>
        PerfectFlap,
        /// <summary>스태미나 회복이 시작되기까지 기다리는 시간 (staminaRegenDelay, 1보다 작을수록 빨리 찬다)</summary>
        RegenDelay,
        /// <summary>정지 비행 스태미나 소모 (hoverStaminaPerSecond, 1보다 작을수록 덜 든다)</summary>
        HoverCost,
        /// <summary>다치지 않고 내려앉는 한계 (safeLandingSpeed, safeLandingSink)</summary>
        Landing,
        /// <summary>최대 기울기 (maxBank)</summary>
        Bank,
        /// <summary>기수를 드는·숙이는 속도 (pitchResponse)</summary>
        Pitch,
        /// <summary>달리기 최고 속도 (runMaxSpeed)</summary>
        RunTop,
        /// <summary>뛰어오르는 높이 (launchRise, launchMaxRise)</summary>
        Rise,
        /// <summary>완벽한 도약으로 치는 거리 (perfectJumpDistance)</summary>
        JumpZone,
        /// <summary>먹이를 들었을 때 둔해지는 정도 (payloadLift/Flap/TurnPenalty, 1보다 작을수록 덜 둔해짐)</summary>
        Payload,
        /// <summary>공중에서 쌓이는 피로 (airFatiguePerSecond, 1보다 작을수록 덜 지친다)</summary>
        Fatigue,
        /// <summary>배고픔으로 줄어드는 스태미나 (hungerStaminaLoss, 1보다 작을수록 덜 준다)</summary>
        HungerFatigue,
        /// <summary>공중에서 먹을 때 풀리는 피로 (eatFatigueRecovery, 1까지)</summary>
        EatRecovery,
        /// <summary>코브라 기동 스태미나 소모 (cobraStaminaCost)</summary>
        CobraCost,
        /// <summary>코브라 기동 뒤 남는 속도 (cobraSpeedKeep, 1까지)</summary>
        CobraKeep
    }

    /// <summary>버프 하나가 주는 효과. multiplier 1.2 = 20% 증가</summary>
    [Serializable]
    public class BuffEffect
    {
        public BuffStat stat;
        public float multiplier = 1f;
    }

    /// <summary>지금 드래곤에게 붙어 있는 버프 (저장됨)</summary>
    [Serializable]
    public class ActiveBuff
    {
        /// <summary>버프를 준 조합 동물 id. 같은 동물을 또 먹으면 새로 쌓이지 않고 남은 횟수만 채운다</summary>
        public string sourceId;
        public List<BuffEffect> effects = new List<BuffEffect>();
        /// <summary>남은 비행 횟수. 비행을 시작할 때 1씩 줄고 0이 되면 사라진다</summary>
        public int flightsLeft;
    }

    public static class FarmBuffs
    {
        /// <summary>버프를 반영한 비행 수치. 원본은 건드리지 않는다. 같은 수치에 걸린 버프끼리는 곱한다</summary>
        public static FlightParams Apply(FlightParams source, IEnumerable<ActiveBuff> buffs)
        {
            var p = source.Clone();
            if (buffs == null) return p;
            foreach (var b in buffs)
            {
                if (b == null || b.flightsLeft <= 0) continue;
                foreach (var e in b.effects) ApplyOne(p, e.stat, Mathf.Max(0f, e.multiplier));
            }
            return p;
        }

        static void ApplyOne(FlightParams p, BuffStat stat, float m)
        {
            switch (stat)
            {
                case BuffStat.MaxStamina: p.maxStamina *= m; break;
                case BuffStat.StaminaRegen: p.staminaRegen *= m; break;
                case BuffStat.FlapLift: p.flapLift *= m; break;
                case BuffStat.Speed:
                    p.flapThrust *= m;
                    p.maxSpeed *= m;
                    break;
                case BuffStat.Glide: p.liftCoefficient *= m; break;
                case BuffStat.Agility:
                    p.turnRate *= m;
                    p.bankResponse *= m;
                    p.agility *= m;
                    break;
                case BuffStat.CarryStrength: p.carryStrength *= m; break;
                case BuffStat.MaxHealth: p.maxHealth *= m; break;
                case BuffStat.DamageTaken:
                    p.touchDamage *= m;
                    p.impactDamagePerSpeed *= m;
                    p.skidDamagePerSecond *= m;
                    break;
                case BuffStat.StaminaCost: p.flapStaminaCost *= m; break;
                case BuffStat.Roll:
                    p.rollResponse *= m;
                    p.rollAcceleration *= m;
                    break;
                case BuffStat.Run:
                    p.runTapAccel *= m;
                    p.launchSpeed *= m;
                    p.launchMaxSpeed *= m;
                    break;
                case BuffStat.Crouch:
                    if (m > 0f) p.crouchFullTime /= m;
                    p.launchMaxPitch *= m;
                    break;
                case BuffStat.Thrust: p.flapThrust *= m; break;
                case BuffStat.Dive:
                    p.diveAcceleration *= m;
                    p.diveMaxSpeedBonus *= m;
                    break;
                case BuffStat.Sink: p.maxSinkSpeed *= m; break;
                case BuffStat.Stall: p.stallSpeed *= m; break;
                case BuffStat.Climb: p.maxRiseSpeed *= m; break;
                case BuffStat.Rhythm: p.perfectWindow *= m; break;
                case BuffStat.PerfectFlap: p.perfectBonus *= m; break;
                case BuffStat.RegenDelay: p.staminaRegenDelay *= m; break;
                case BuffStat.HoverCost: p.hoverStaminaPerSecond *= m; break;
                case BuffStat.Landing:
                    p.safeLandingSpeed *= m;
                    p.safeLandingSink *= m;
                    break;
                case BuffStat.Bank: p.maxBank *= m; break;
                case BuffStat.Pitch: p.pitchResponse *= m; break;
                case BuffStat.RunTop: p.runMaxSpeed *= m; break;
                case BuffStat.Rise:
                    p.launchRise *= m;
                    p.launchMaxRise *= m;
                    break;
                case BuffStat.JumpZone: p.perfectJumpDistance *= m; break;
                case BuffStat.Payload:
                    p.payloadLiftPenalty *= m;
                    p.payloadFlapPenalty *= m;
                    p.payloadTurnPenalty *= m;
                    break;
                case BuffStat.Fatigue: p.airFatiguePerSecond *= m; break;
                case BuffStat.HungerFatigue: p.hungerStaminaLoss *= m; break;
                case BuffStat.EatRecovery: p.eatFatigueRecovery = Mathf.Min(1f, p.eatFatigueRecovery * m); break;
                case BuffStat.CobraCost: p.cobraStaminaCost *= m; break;
                case BuffStat.CobraKeep: p.cobraSpeedKeep = Mathf.Min(0.95f, p.cobraSpeedKeep * m); break;
            }
        }
    }
}
