using System.Collections.Generic;
using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 연못 잠수 규칙. 연못은 가운데가 가장 깊고 가장자리로 갈수록 얕아지는 그릇 모양이다.
    /// 드래곤은 연못 위에서는 땅에 부딪히지 않고 물속으로 들어가며, 물속에서는 기수가 향하는 쪽으로 헤엄친다.
    /// </summary>
    public static class WaterRules
    {
        /// <summary>연못 가운데 깊이 (m)</summary>
        public const float MaxDepth = 14f;
        /// <summary>이보다 얕은 가장자리는 땅으로 친다 (물가에서는 평소처럼 미끄러진다)</summary>
        public const float MinDiveDepth = 0.4f;
        /// <summary>물속에서 헤엄치는 속도 (m/s). 더 빠르면 이 속도까지 느려지고, 느리면 이 속도까지 붙는다</summary>
        public const float SwimSpeed = 11f;
        /// <summary>물속에 있는 동안 초당 닳는 스태미나 (회복은 없다)</summary>
        public const float StaminaDrain = 5f;
        /// <summary>물에서 스태미나가 다하면 가라앉는다: 가라앉는 속도 (m/s)와 비행이 끝나기까지의 시간 (s)</summary>
        public const float SinkSpeed = 3.2f, SinkTime = 3f;

        /// <summary>물에 잠긴 채 스태미나가 바닥났는지 → 힘이 빠져 가라앉는다</summary>
        public static bool Exhausted(bool wet, float stamina) => wet && stamina <= 0f;

        /// <summary>가라앉는 중의 다음 높이: 일정한 속도로 내려가다 강바닥(수면 - 깊이) 조금 위에서 멈춘다</summary>
        public static float SinkY(float y, float depth, float dt, float surfaceY = 0f)
            => Mathf.Max(surfaceY - Mathf.Max(0f, depth) + 0.5f, y - SinkSpeed * dt);
        /// <summary>물의 저항: 헤엄 속도보다 빠를 때 초당 줄어드는 속도 (m/s²)</summary>
        public const float Drag = 16f;
        /// <summary>헤엄 속도보다 느릴 때 붙는 가속 (m/s²)</summary>
        public const float SwimAccel = 8f;
        /// <summary>가만히 있으면 이 속도로 떠오른다 (m/s)</summary>
        public const float Buoyancy = 1.2f;
        /// <summary>가만히 떠오르면 몸 중심이 수면 아래 이 깊이에서 멈춰 둥둥 뜬다 (m)</summary>
        public const float FloatDepth = 0.35f;
        /// <summary>위아래로 붙은 속도(날갯짓으로 박찬 것 등)가 풀리는 빠르기 (m/s²)</summary>
        public const float VerticalDrag = 5f;
        /// <summary>물속 선회 배율</summary>
        public const float TurnScale = 1.2f;
        /// <summary>물에 들어가는 순간 남는 속도 비율</summary>
        public const float EntrySpeedKeep = 0.65f;
        /// <summary>위를 보고 물 밖으로 나올 때 튀어 오르는 세기 (m/s, 기수가 수직일 때)</summary>
        public const float ExitHop = 7f;

        /// <summary>물속에서 숨을 참을 수 있는 시간 (초)</summary>
        public const float BreathSeconds = 10f;
        /// <summary>물 밖(또는 수면에 떠서 머리를 내밀고)에서 숨이 차오르는 빠르기 (초당 되찾는 초)</summary>
        public const float BreathRefill = 4f;
        /// <summary>숨이 다하면 초당 깎이는 체력 (최대 체력 비율)</summary>
        public const float DrownDamageFraction = 0.12f;

        /// <summary>머리까지 물에 잠겼는지 (수면에 둥둥 떠 있을 때는 머리를 내밀고 숨을 쉰다)</summary>
        public static bool HeadUnder(bool wet, float surfaceGap) => wet && surfaceGap > FloatDepth + 0.3f;

        /// <summary>남은 숨 (초): 잠겨 있으면 줄고, 숨을 쉬면 차오른다</summary>
        public static float StepBreath(float breath, bool headUnder, float dt)
            => headUnder ? Mathf.Max(0f, breath - dt) : Mathf.Min(BreathSeconds, breath + BreathRefill * dt);

        /// <summary>이번 걸음에 숨이 막혀 깎이는 체력 (숨이 남아 있으면 0)</summary>
        public static float DrownDamage(float breath, float maxHealth, float dt)
            => breath > 0f ? 0f : Mathf.Max(0f, maxHealth) * DrownDamageFraction * dt;

        /// <summary>뭍짐승이 물에 들어갔을 때 움직임 속도 배율</summary>
        public const float WadeSpeedScale = 0.45f;
        /// <summary>뭍짐승이 헤엄칠 때 몸이 잠기는 비율 (몸 높이 대비. 머리와 등만 물 위로)</summary>
        public const float WadeSink = 0.62f;
        /// <summary>이 깊이부터 헤엄친다 (그보다 얕은 물가는 걸어서 지난다, m)</summary>
        public const float WadeDepth = 0.5f;

        /// <summary>
        /// 헤엄치는 뭍짐승의 몸이 잠기는 깊이 (m). 물가에서 서서히 잠겨 WadeDepth의 세 배 깊이에서 다 잠긴다
        /// </summary>
        public static float WadeDrop(float waterDepth, float bodyHeight)
        {
            if (waterDepth < WadeDepth) return 0f;
            float k = Mathf.Clamp01((waterDepth - WadeDepth) / (WadeDepth * 2f));
            return Mathf.Max(0f, bodyHeight) * WadeSink * k;
        }

        /// <summary>물 깊이에 따른 뭍짐승 속도 배율 (얕은 물가는 그대로, 헤엄칠 깊이면 느려짐)</summary>
        public static float WadeSpeed(float waterDepth) => waterDepth >= WadeDepth ? WadeSpeedScale : 1f;

        /// <summary>이 자리의 물 깊이 (연못 밖이면 0)</summary>
        public static float DepthAt(IReadOnlyList<PondArea> ponds, Vector3 p, float maxDepth = MaxDepth)
        {
            if (ponds == null) return 0f;
            // 그리는 물과 같은 계산: 원과 원 사이를 둥글게 메운 자리도 (얕은) 물이다
            WaterField.Sample(ponds, p.x, p.z, 0f, maxDepth, out float depth);
            return depth;
        }

        /// <summary>이 연못의 가운데 깊이 (따로 정하지 않았으면 기본 깊이)</summary>
        public static float DepthOf(PondArea pond, float maxDepth = MaxDepth) => pond.depth > 0f ? pond.depth : maxDepth;

        /// <summary>강의 깊이: 넓을수록 깊다 (좁은 물길 약 3m, 큰 웅덩이는 연못만큼)</summary>
        public static float RiverDepth(float radius) => Mathf.Clamp(radius * 0.42f, 2.5f, MaxDepth);

        /// <summary>연못 가운데로부터의 거리² (타원 기준: 0 = 가운데, 1 = 가장자리)</summary>
        public static float Distance2(PondArea pond, Vector3 p)
        {
            if (pond.wobble > 0f) return pond.Dist2(p); // 들쭉날쭉한 물가 (강·바다)
            float dx = (p.x - pond.center.x) / Mathf.Max(0.01f, pond.radiusX);
            float dz = (p.z - pond.center.z) / Mathf.Max(0.01f, pond.radiusZ);
            return dx * dx + dz * dz;
        }

        /// <summary>잠수할 수 있을 만큼 깊은 물인지</summary>
        public static bool CanDive(float depth) => depth >= MinDiveDepth;

        /// <summary>몸 아래쪽이 수면 아래에 있는지</summary>
        public static bool IsWet(float depth, float y, float bodyRadius, float surfaceY = 0f)
            => CanDive(depth) && y - bodyRadius < surfaceY;

        /// <summary>
        /// 물속 드래곤을 따라가는 카메라 자리를 물 안쪽으로 당긴다.
        /// 연못 밖(땅속)이나 바닥 아래로 빠지면 풍경이 뚫려 보이므로, anchor(드래곤)가 있는 연못의
        /// 가장자리 안쪽(rimFraction)과, 바닥 위·수면 아래 margin 사이에 둔다.
        /// </summary>
        public static Vector3 KeepInWater(IReadOnlyList<PondArea> ponds, Vector3 anchor, Vector3 cam,
            float margin = 0.8f, float rimFraction = 0.88f, float surfaceY = 0f, float maxDepth = MaxDepth)
        {
            if (ponds == null) return cam;
            int best = -1;
            float bestD2 = 1f;
            for (int i = 0; i < ponds.Count; i++)
            {
                float d2 = Distance2(ponds[i], anchor);
                if (d2 < bestD2) { bestD2 = d2; best = i; }
            }
            if (best < 0) return cam;

            var pond = ponds[best];
            float d = Mathf.Sqrt(Distance2(pond, cam));
            if (d > rimFraction)
            {
                float k = rimFraction / d;
                cam.x = pond.center.x + (cam.x - pond.center.x) * k;
                cam.z = pond.center.z + (cam.z - pond.center.z) * k;
            }
            // 겹친 원(강)에서는 그 자리의 실제 깊이를 쓴다
            float depth = Mathf.Max(DepthOf(pond, maxDepth) * (1f - Distance2(pond, cam)), DepthAt(ponds, cam, maxDepth));
            float top = surfaceY - margin;
            float bottom = surfaceY - depth + margin;
            cam.y = bottom >= top ? surfaceY - depth * 0.5f : Mathf.Clamp(cam.y, bottom, top);
            return cam;
        }
    }
}
