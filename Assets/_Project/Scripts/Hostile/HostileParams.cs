using System;
using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>드래곤을 공격하는 적(사냥꾼 무리, 그리핀) 수치.</summary>
    [Serializable]
    public class HostileParams
    {
        [Header("배치")]
        [Tooltip("출발 절벽(원점) 근처 이 반경 안에는 적을 두지 않는다")]
        public float keepOutRadius = 60f;

        [Header("사냥꾼 무리")]
        [Tooltip("종족 마을(TribeWorld)의 병사가 대신하므로 기본 0")]
        public int hunterGroups = 0;
        public int hunterGroupMin = 3;
        public int hunterGroupMax = 6;
        [Tooltip("무리 구성원이 모여 있는 반경")]
        public float hunterGroupSpread = 5f;
        [Tooltip("이 거리 안에 드래곤이 들어오면 활을 쏜다")]
        public float hunterRange = 55f;
        [Tooltip("시위를 당기는 시간 (활이 들리고 화살촉이 빨개짐)")]
        public float hunterAimTime = 0.7f;
        public float hunterReloadMin = 2f;
        public float hunterReloadMax = 3.5f;
        [Tooltip("조준 오차 (도)")]
        public float arrowSpread = 2.5f;
        public float arrowSpeed = 45f;
        public float arrowDamage = 6f;
        public float arrowLifetime = 3f;
        [Tooltip("드래곤이 이만큼 가까이 낮게 덮치면 무리가 흩어져 달아난다 (그동안 쏘지 않음)")]
        public float hunterFleeRadius = 9f;
        public float hunterFleeTime = 3f;
        public float hunterFleeSpeed = 6f;
        public float hunterWalkSpeed = 1.2f;

        [Header("그리핀")]
        public int monsterCount = 5;
        [Tooltip("둥지(맴도는 자리)의 지면 위 높이")]
        public float monsterHoverHeight = 16f;
        public float monsterCircleRadius = 10f;
        [Tooltip("드래곤이 이 거리 안에 오면 쫓아온다")]
        public float monsterAggroRadius = 55f;
        [Tooltip("쫓아오는 거리의 이 배율 안이면 드래곤을 의심한다 (머리 위 ?)")]
        public float monsterSuspectScale = 1.6f;
        [Tooltip("자기 자리에서 이만큼 멀어지면 포기하고 돌아간다")]
        public float monsterLeashRadius = 110f;
        public float monsterIdleSpeed = 8f;
        public float monsterChaseSpeed = 21f;
        [Tooltip("가까이 붙으면 이 속도로 덤벼든다")]
        public float monsterLungeSpeed = 30f;
        public float monsterLungeRange = 12f;
        [Tooltip("초당 회전 (도)")]
        public float monsterTurnRate = 110f;
        [Tooltip("드래곤이 이 속도(m/s) 이상일 때만 덤벼드는 그리핀이 헛물고 지나친다. 느리면 끝까지 따라 돌아 문다. " +
                 "61 m/s = 220 km/h, 소닉붐 속도와 같다 (해츨링은 못 닿고, 드레이크는 거의 끝까지 내리꽂아야, 드래곤은 쉽게)")]
        public float monsterDodgeSpeed = 61f;
        [Tooltip("덤벼드는 동안의 초당 회전 (도). 드래곤이 빠르면(monsterDodgeSpeed 이상) 방향을 거의 못 바꿔서 헛물고 지나친다")]
        public float monsterLungeTurnRate = 10f;
        [Tooltip("한 번 덤벼드는 시간 (초). 이 안에 못 물면 헛문 것")]
        public float monsterLungeTime = 1.2f;
        [Tooltip("헛물고 지나친 뒤 크게 돌아 다시 쫓기까지 걸리는 시간 (초)")]
        public float monsterMissRecover = 1.4f;
        [Tooltip("헛문 뒤 도는 동안의 회전 배율 (크게 돈다)")]
        [Range(0.05f, 1f)] public float monsterRecoverTurnScale = 0.4f;
        public float biteRange = 1.6f;
        public float biteDamage = 12f;
        [Tooltip("물고 나서 물러나 있는 시간")]
        public float monsterRetreatTime = 2f;

        [Header("그리핀 - 드래곤이 물속에 숨으면")]
        [Tooltip("쫓던 그리핀이 드래곤이 들어간 자리 위를 이만큼 서성이다 자기 자리로 돌아간다 (초). 그 전에 드래곤이 떠오르면 다시 쫓는다")]
        public float monsterSearchTime = 5f;
        [Tooltip("서성이는 원의 반지름")]
        public float monsterSearchRadius = 7f;
        [Tooltip("서성이는 높이 (수면 위)")]
        public float monsterSearchHeight = 7f;
        public float monsterSearchSpeed = 9f;

        /// <summary>한 녀석만 따로 고칠 수 있게 복사한다 (둥지 몬스터마다 수치가 다르다)</summary>
        public HostileParams Clone() => (HostileParams)MemberwiseClone();
    }
}
