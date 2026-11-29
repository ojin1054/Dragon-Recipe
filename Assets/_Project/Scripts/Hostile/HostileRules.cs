using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>적의 조준·추격·명중 계산 (순수 함수).</summary>
    public static class HostileRules
    {
        /// <summary>
        /// 움직이는 목표를 맞히는 발사 방향 (앞질러 쏘기).
        /// 따라잡을 수 없으면 false, dir은 지금 목표 쪽.
        /// </summary>
        public static bool LeadDirection(Vector3 from, Vector3 target, Vector3 targetVelocity, float projectileSpeed, out Vector3 dir)
        {
            Vector3 r = target - from;
            dir = r.sqrMagnitude > 1e-6f ? r.normalized : Vector3.forward;
            if (projectileSpeed <= 0f) return false;

            float a = Vector3.Dot(targetVelocity, targetVelocity) - projectileSpeed * projectileSpeed;
            float b = 2f * Vector3.Dot(r, targetVelocity);
            float c = Vector3.Dot(r, r);
            float t;
            if (Mathf.Abs(a) < 1e-5f)
            {
                if (Mathf.Abs(b) < 1e-5f) return false;
                t = -c / b;
            }
            else
            {
                float disc = b * b - 4f * a * c;
                if (disc < 0f) return false;
                float sq = Mathf.Sqrt(disc);
                float t1 = (-b - sq) / (2f * a);
                float t2 = (-b + sq) / (2f * a);
                t = t1 > 0f && t2 > 0f ? Mathf.Min(t1, t2) : Mathf.Max(t1, t2);
            }
            if (t <= 0f) return false;
            Vector3 aim = r + targetVelocity * t;
            if (aim.sqrMagnitude < 1e-6f) return false;
            dir = aim.normalized;
            return true;
        }

        /// <summary>선분 a→b와 점 p 사이 최단 거리 (빠른 화살이 한 프레임에 목표를 지나쳐도 잡아내기 위해)</summary>
        public static float SegmentDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
            return Vector3.Distance(a + ab * t, p);
        }

        /// <summary>최대 회전각 안에서 원하는 방향으로 몸을 돌린다</summary>
        public static Vector3 Steer(Vector3 forward, Vector3 desired, float maxDegrees)
        {
            if (desired.sqrMagnitude < 1e-6f) return forward;
            if (forward.sqrMagnitude < 1e-6f) return desired.normalized;
            return Vector3.RotateTowards(forward.normalized, desired.normalized, maxDegrees * Mathf.Deg2Rad, 0f).normalized;
        }

        /// <summary>몬스터가 드래곤을 쫓기 시작하는지: 가깝고, 자기 자리에서 너무 멀지 않음</summary>
        /// <summary>그리핀이 드래곤을 의심하는지: 아직 쫓아올 거리는 아니지만 그 근처까지 들어옴</summary>
        public static bool Suspects(Vector3 monster, Vector3 home, Vector3 dragon, HostileParams p)
        {
            float r = p.monsterAggroRadius * Mathf.Max(1f, p.monsterSuspectScale);
            return (dragon - monster).sqrMagnitude <= r * r
                   && (monster - home).sqrMagnitude <= p.monsterLeashRadius * p.monsterLeashRadius;
        }

        public static bool ShouldChase(Vector3 monster, Vector3 home, Vector3 dragon, HostileParams p)
            => (dragon - monster).sqrMagnitude <= p.monsterAggroRadius * p.monsterAggroRadius
               && (monster - home).sqrMagnitude <= p.monsterLeashRadius * p.monsterLeashRadius;

        /// <summary>그리핀 추격 상태: 덤벼드는 중 / 헛물고 지나쳐 크게 도는 중</summary>
        public struct GriffinChase
        {
            public float lungeUntil;
            public float recoverUntil;
            /// <summary>지금 덤벼드는 중이었나 (끝났는데 못 물었으면 헛문 것)</summary>
            public bool lunging;
        }

        public enum GriffinMove { Chase, Lunge, Recover }

        /// <summary>덤벼들다 드래곤을 지나쳤는가: 드래곤이 몸 뒤쪽에 있다</summary>
        public static bool LungeMissed(Vector3 forward, Vector3 toTarget) => Vector3.Dot(forward, toTarget) < 0f;

        /// <summary>
        /// 쫓는 그리핀이 이번 프레임에 어디로 · 얼마나 빨리 · 얼마나 돌 수 있는지.
        /// - 멀면 쫓는다 (잘 돈다).
        /// - 가까우면 드래곤이 갈 곳을 노려 덤벼든다. 드래곤이 빠르면(monsterDodgeSpeed 이상) 덤벼드는 동안 거의 못 돌아서 지나친다.
        ///   느리면 덤벼드는 동안에도 끝까지 따라 돈다 (급선회로는 못 피한다).
        /// - 지나쳤거나 덤벼들기가 끝났는데 못 물었으면 잠시 그대로 날며 크게 돈다 (그동안 드래곤은 거리를 번다).
        /// </summary>
        public static GriffinMove PlanChase(ref GriffinChase c, Vector3 pos, Vector3 forward, Vector3 target, Vector3 targetVel,
            float now, HostileParams p, out Vector3 desired, out float speed, out float turnRate)
        {
            Vector3 to = target - pos;
            float dist = to.magnitude;
            if (now < c.recoverUntil)
                return Recover(forward, to, p, out desired, out speed, out turnRate);
            bool fast = targetVel.magnitude >= p.monsterDodgeSpeed;
            if (c.lunging)
            {
                bool missed = (fast && LungeMissed(forward, to)) || now >= c.lungeUntil;
                if (missed)
                {
                    c.lunging = false;
                    c.recoverUntil = now + p.monsterMissRecover;
                    return Recover(forward, to, p, out desired, out speed, out turnRate);
                }
                desired = to;
                speed = p.monsterLungeSpeed;
                turnRate = fast ? p.monsterLungeTurnRate : p.monsterTurnRate;
                return GriffinMove.Lunge;
            }
            if (dist <= p.monsterLungeRange)
            {
                // 덤벼들기 시작: 드래곤이 날아갈 곳을 노리고 한 번에 몸을 튼다
                c.lunging = true;
                c.lungeUntil = now + p.monsterLungeTime;
                desired = LeadDirection(pos, target, targetVel, p.monsterLungeSpeed, out var lead) ? lead : to;
                speed = p.monsterLungeSpeed;
                turnRate = p.monsterTurnRate;
                return GriffinMove.Lunge;
            }
            desired = to;
            speed = p.monsterChaseSpeed;
            turnRate = p.monsterTurnRate;
            return GriffinMove.Chase;
        }

        static GriffinMove Recover(Vector3 forward, Vector3 to, HostileParams p, out Vector3 desired, out float speed, out float turnRate)
        {
            // 하던 방향으로 날면서 천천히 드래곤 쪽으로 돈다
            desired = forward.normalized + (to.sqrMagnitude > 1e-6f ? to.normalized * 0.35f : Vector3.zero);
            speed = p.monsterChaseSpeed;
            turnRate = p.monsterTurnRate * p.monsterRecoverTurnScale;
            return GriffinMove.Recover;
        }

        /// <summary>쫓을 때 속도: 가까이 붙으면 덤벼든다</summary>
        public static float ChaseSpeed(float distance, HostileParams p)
            => distance <= p.monsterLungeRange ? p.monsterLungeSpeed : p.monsterChaseSpeed;

        /// <summary>사냥꾼이 겁먹고 흩어지는지: 드래곤이 가까이, 낮게 덮침</summary>
        public static bool Frightened(Vector3 hunter, Vector3 dragon, HostileParams p)
        {
            Vector3 d = dragon - hunter;
            float flat = new Vector2(d.x, d.z).magnitude;
            return flat <= p.hunterFleeRadius && d.y <= p.hunterFleeRadius;
        }
    }
}
