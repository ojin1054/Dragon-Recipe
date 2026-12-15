using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>마우스로 방향을 잡는 계산</summary>
    public static class MouseSteer
    {
        /// <summary>화면 높이의 이 비율만큼 가운데에서 벗어나면 스틱을 끝까지 민 것</summary>
        public const float RadiusFraction = 0.35f;
        public const float Deadzone = 0.08f;

        /// <summary>
        /// 마우스 위치 → 스틱 값. 화면 가운데가 중립이고, 가운데에서 멀어질수록 그쪽으로 세게 민 것으로 친다
        /// (오른쪽 = 오른쪽 선회, 위 = 기수 위). 가운데 근처(Deadzone)는 0.
        /// </summary>
        public static Vector2 Stick(Vector2 mouse, Vector2 screen)
        {
            if (screen.x <= 0f || screen.y <= 0f) return Vector2.zero;
            var v = (mouse - screen * 0.5f) / (screen.y * RadiusFraction);
            float m = v.magnitude;
            if (m <= Deadzone) return Vector2.zero;
            return v / m * Mathf.Clamp01((m - Deadzone) / (1f - Deadzone));
        }
    }
}
