using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Food
{
    /// <summary>
    /// 동물이 뚫고 지나가지 못하는 것들.
    /// - 콜라이더가 있는 것(나무 · 바위 · 기둥 · 절벽 벽): 몸 높이에서 SphereCast로 찾는다.
    /// - 콜라이더를 일부러 뺀 것(마을 집 · 엘프 나무 줄기 — 드래곤 충돌·배치 Raycast에 안 걸리게): 바닥 위 원으로 등록해 둔다.
    /// 막히면 벽을 따라 미끄러지고, 그쪽도 막혔으면 튕겨 나오는 쪽으로 방향을 바꾼다.
    /// </summary>
    public static class PreyObstacles
    {
        struct Circle
        {
            public Object owner;
            public Vector2 center;
            public float radius;
        }

        static readonly List<Circle> _circles = new List<Circle>();

        /// <summary>바닥 위 원 하나를 막힌 곳으로 등록한다 (owner가 사라지면 저절로 빠진다)</summary>
        public static void AddCircle(Object owner, Vector3 center, float radius)
        {
            if (radius <= 0f) return;
            _circles.Add(new Circle { owner = owner, center = new Vector2(center.x, center.z), radius = radius });
        }

        public static int CircleCount
        {
            get
            {
                Prune();
                return _circles.Count;
            }
        }

        public static void ClearCircles() => _circles.Clear();

        static void Prune()
        {
            for (int i = _circles.Count - 1; i >= 0; i--)
                if (!_circles[i].owner) _circles.RemoveAt(i);
        }

        /// <summary>
        /// 반지름 r인 몸이 from에서 dir(수평, 정규화)로 dist만큼 갈 때 등록된 원에 부딪히는지.
        /// 부딪히면 그 자리의 바깥쪽 법선 (수평). 처음부터 안에 있으면 막지 않는다 (빠져나올 수 있게)
        /// </summary>
        public static bool HitCircle(Vector2 c, float radius, Vector2 from, Vector2 dir, float r, float dist, out Vector2 normal)
        {
            normal = Vector2.zero;
            float R = radius + r;
            Vector2 f = from - c;
            if (f.sqrMagnitude <= R * R) return false;
            float b = Vector2.Dot(f, dir);
            if (b >= 0f) return false; // 멀어지는 중
            float disc = b * b - (f.sqrMagnitude - R * R);
            if (disc < 0f) return false;
            float t = -b - Mathf.Sqrt(disc);
            if (t < 0f || t > dist) return false;
            normal = (f + dir * t).normalized;
            return true;
        }

        static bool HitCircles(Vector3 from, Vector3 dir, float r, float dist, out Vector3 normal)
        {
            normal = Vector3.zero;
            bool pruned = false;
            var f = new Vector2(from.x, from.z);
            var d = new Vector2(dir.x, dir.z);
            for (int i = 0; i < _circles.Count; i++)
            {
                var c = _circles[i];
                if (!c.owner)
                {
                    pruned = true;
                    continue;
                }
                if (!HitCircle(c.center, c.radius, f, d, r, dist, out var n)) continue;
                normal = new Vector3(n.x, 0f, n.y);
                if (pruned) Prune();
                return true;
            }
            if (pruned) Prune();
            return false;
        }

        /// <summary>
        /// origin(몸 가운데 높이)에서 dir(수평)로 dist만큼 가는 길이 막혔는지. 막혔으면 막은 면의 수평 법선.
        /// 바닥·완만한 비탈, 트리거(다른 동물 · 낚아채기 영역), 드래곤은 막지 않는다
        /// </summary>
        public static bool Blocked(Vector3 origin, Vector3 dir, float r, float dist, out Vector3 normal)
        {
            normal = Vector3.zero;
            if (Physics.SphereCast(origin, r, dir, out var hit, dist, ~0, QueryTriggerInteraction.Ignore)
                && hit.normal.y < 0.6f
                && !hit.collider.GetComponentInParent<DragonRecipe.Flight.DragonFlightController>())
            {
                normal = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (normal.sqrMagnitude < 1e-4f) normal = -dir;
                normal.Normalize();
                return true;
            }
            return HitCircles(origin, dir, r, dist, out normal);
        }

        /// <summary>벽을 따라 미끄러지는 방향 (dir에서 법선 성분을 뺀 것). 거의 정면이면 zero</summary>
        public static Vector3 Slide(Vector3 dir, Vector3 normal)
        {
            Vector3 s = dir - normal * Vector3.Dot(dir, normal);
            s.y = 0f;
            return s.sqrMagnitude < 0.04f ? Vector3.zero : s.normalized;
        }
    }
}
