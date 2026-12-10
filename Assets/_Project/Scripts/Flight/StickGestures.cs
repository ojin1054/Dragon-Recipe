using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 스틱(또는 키)을 한쪽으로 빠르게 두 번 미는 동작을 알아챈다 (순수 계산이라 테스트할 수 있다).
    /// 값이 press 이상으로 올라가는 순간을 한 번으로 세고, release 아래로 돌아와야 다음을 센다.
    /// 다른 축(<c>other</c>)으로 cancel 이상 밀면 그 밀기는 세지 않고 처음부터 다시 센다
    /// (뒤 → 오른쪽 → 뒤는 두 번 누른 것이 아니다).
    /// </summary>
    public class DoubleTap
    {
        public float press = 0.75f;
        public float release = 0.35f;
        /// <summary>두 번 사이에 허용하는 시간 (초). 코브라가 의도치 않게 나가지 않게 짧게 둔다 (R-393: 0.35 → 0.2)</summary>
        public float window = 0.2f;
        /// <summary>다른 축을 이만큼 밀면 지금까지 센 것을 버린다</summary>
        public float cancel = 0.5f;

        bool _down;
        float _lastPress = float.NegativeInfinity;

        /// <summary>
        /// 지금 값을 넣는다. 두 번째 밀기가 제때 들어온 순간에만 true.
        /// <paramref name="other"/>는 다른 축의 값 (앞뒤를 셀 때는 좌우).
        /// </summary>
        public bool Feed(float value, float time, float other = 0f)
        {
            if (Mathf.Abs(other) >= cancel)
            {
                // 옆으로 민 동안에는 세지 않는다. 이 축을 같이 누르고 있었다면 떼야 다음을 센다
                _lastPress = float.NegativeInfinity;
                if (value >= press) _down = true;
                else if (value <= release) _down = false;
                return false;
            }
            if (_down)
            {
                if (value <= release) _down = false;
                return false;
            }
            if (value < press) return false;
            _down = true;
            bool hit = time - _lastPress <= window;
            // 세 번 연달아 밀어도 한 번만 터지게, 터진 뒤에는 처음부터 다시 센다
            _lastPress = hit ? float.NegativeInfinity : time;
            return hit;
        }

        public void Reset()
        {
            _down = false;
            _lastPress = float.NegativeInfinity;
        }
    }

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
