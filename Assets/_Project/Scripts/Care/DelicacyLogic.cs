using DragonRecipe.Food;
using DragonRecipe.Skills;
using UnityEngine;

namespace DragonRecipe.Care
{
    /// <summary>
    /// 별미 (R-407): 둥지에서 희귀 동물을 먹이면 다음 비행 한 번 동안 볼트·브레스가 그 동물의 원소에 맞게 바뀐다.
    /// 드래곤 속성과 상관없이 먹은 동물의 원소를 따르고, 새로 먹이면 덮어쓴다. 순수 계산이라 테스트할 수 있다.
    /// - 불: 볼트가 세 갈래로 나간다 (양옆 갈래는 피해 절반)
    /// - 물: 볼트·브레스 스태미나 소모 -40%, 브레스 거리 +25% (사용자가 바꾸자고 함, 효과는 기본값)
    /// - 땅: 볼트 폭발 범위 1.5배, 맞은 적을 밀어낸다
    /// - 바람: 볼트 충전 +1, 30% 빨리 찬다
    /// </summary>
    public static class DelicacyLogic
    {
        /// <summary>별미가 가는 비행 수</summary>
        public const int Flights = 1;

        public const float SideBoltAngle = 12f;
        public const float SideBoltDamage = 0.5f;
        public const float WaterStamina = 0.6f;
        public const float WaterBreathRange = 1.25f;
        public const float EarthBurst = 1.5f;
        public const float EarthPush = 14f;
        public const float WindCooldown = 0.7f;

        /// <summary>별미가 되는 원소 (물·불·땅·바람. 보류된 빛·어둠은 빠진다, R-375)</summary>
        public static bool IsDelicacy(FoodTrait t) => t >= FoodTrait.Earth && t <= FoodTrait.Wind;

        /// <summary>희귀 먹이를 먹였을 때 부른다. 원소 먹이면 별미를 건다 (걸었으면 true)</summary>
        public static bool Serve(DragonState s, FoodTrait trait, bool rare, bool hybrid = false)
        {
            if (s == null || !rare || hybrid || !IsDelicacy(trait)) return false;
            s.delicacy = trait;
            s.delicacyFlights = Flights;
            return true;
        }

        /// <summary>지금 걸려 있는 별미 원소</summary>
        public static bool Active(DragonState s, out FoodTrait trait)
        {
            trait = s != null ? s.delicacy : FoodTrait.None;
            return s != null && s.delicacyFlights > 0 && IsDelicacy(s.delicacy);
        }

        /// <summary>비행이 끝나면 한 번 줄인다</summary>
        public static void AfterFlight(DragonState s)
        {
            if (s == null || s.delicacyFlights <= 0) return;
            s.delicacyFlights--;
        }

        /// <summary>불 별미: 볼트가 세 갈래로 나가는가</summary>
        public static bool TripleBolt(DragonState s) => Active(s, out var t) && t == FoodTrait.Fire;

        /// <summary>별미를 반영한 스킬 사본. 바뀌는 게 없으면 원본 그대로</summary>
        public static SkillSpec Apply(SkillSpec spec, DragonState s)
        {
            if (spec == null || !Active(s, out var t)) return spec;
            bool orb = spec.kind == SkillKind.Orb;
            switch (t)
            {
                case FoodTrait.Water:
                {
                    var c = spec.Clone();
                    if (orb) c.staminaCost *= WaterStamina;
                    else
                    {
                        c.staminaPerSecond *= WaterStamina;
                        c.range *= WaterBreathRange;
                    }
                    return c;
                }
                case FoodTrait.Earth when orb:
                {
                    var c = spec.Clone();
                    c.burstRadius *= EarthBurst;
                    c.enemyEffects |= SkillEffect.Push;
                    c.pushForce = Mathf.Max(c.pushForce, EarthPush);
                    return c;
                }
                case FoodTrait.Wind when orb:
                {
                    var c = spec.Clone();
                    c.maxCharges += 1;
                    c.cooldown *= WindCooldown;
                    return c;
                }
                default:
                    return spec;
            }
        }

        /// <summary>불 별미의 양옆 갈래: 피해만 줄인 사본</summary>
        public static SkillSpec SideBolt(SkillSpec spec)
        {
            if (spec == null) return null;
            var c = spec.Clone();
            c.damage *= SideBoltDamage;
            return c;
        }

        /// <summary>양옆 갈래의 속도: 가운데 속도를 수평으로 ±SideBoltAngle 돌린 것</summary>
        public static Vector3 SideVelocity(Vector3 vel, float sign)
        {
            // 세로축 둘레로 돌린다 (Quaternion.AngleAxis와 같은 방향: +면 오른쪽)
            float a = SideBoltAngle * Mathf.Sign(sign) * Mathf.Deg2Rad;
            float c = Mathf.Cos(a), sn = Mathf.Sin(a);
            return new Vector3(vel.x * c + vel.z * sn, vel.y, -vel.x * sn + vel.z * c);
        }
    }
}
