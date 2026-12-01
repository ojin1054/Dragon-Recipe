using UnityEngine;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 드래곤 피어: 드래곤이 일정 시간마다 넓게 내뿜는 공포. 파동에 휩쓸린 동물과 유닛(주민·병사·침입자·사냥꾼·그리핀)은
    /// 한동안 겁에 질려 느려진다. 세기는 비행을 시작할 때 업그레이드에서 받아 온다 (FlightCareBridge).
    /// 파동은 <c>DragonFearPulse</c>가 내고, 움직이는 쪽이 <see cref="ScaleAt"/>을 자기 속도에 곱해 쓴다.
    /// </summary>
    public static class DragonFear
    {
        /// <summary>배운 세기 (업그레이드를 곱한 값). 1 = 피어 없음, 0.8 = 한 단계에 20% 느림</summary>
        public static float SpeedScale = 1f;

        /// <summary>파동을 내는 간격 (초)</summary>
        public const float Interval = 6f;
        /// <summary>파동이 닿는 거리 (m)</summary>
        public const float Radius = 60f;
        /// <summary>겁에 질려 있는 시간 (초)</summary>
        public const float Duration = 3.5f;

        static Vector3 _center;
        static float _radius;
        static float _until = float.NegativeInfinity;

        /// <summary>피어를 배웠는지</summary>
        public static bool Learned => SpeedScale < 0.999f;

        /// <summary>
        /// 겁에 질린 동안의 속도 배율. 늘 느리게 하던 예전과 달리 파동에 휩쓸린 동안만 걸리므로, 그동안은 배운 세기를 두 번 곱한다
        /// </summary>
        public static float PulseScale => Mathf.Clamp(SpeedScale * SpeedScale, 0.15f, 1f);

        /// <summary>파동을 낸다: center 둘레 radius 안이 until(Time.time 기준)까지 겁에 질린다</summary>
        public static void Begin(Vector3 center, float radius, float until)
        {
            _center = center;
            _radius = radius;
            _until = until;
        }

        public static void Clear() => _until = float.NegativeInfinity;

        /// <summary>지금 파동이 살아 있는지</summary>
        public static bool ActiveAt(float now) => Learned && now < _until;

        /// <summary>그 자리에 있는 대상이 지금 겁에 질려 있는지</summary>
        public static bool Feared(Vector3 position, float now)
        {
            if (!ActiveAt(now)) return false;
            float dx = position.x - _center.x, dz = position.z - _center.z;
            return dx * dx + dz * dz <= _radius * _radius;
        }

        /// <summary>그 자리에 있는 대상의 움직임 속도 배율 (겁에 질렸으면 느려짐, 아니면 1)</summary>
        public static float ScaleAt(Vector3 position, float now) => Feared(position, now) ? PulseScale : 1f;

        /// <summary>그 자리에 있는 대상의 움직임 속도 배율 (지금 시각 기준)</summary>
        public static float ScaleAt(Vector3 position) => ScaleAt(position, Time.time);
    }
}
