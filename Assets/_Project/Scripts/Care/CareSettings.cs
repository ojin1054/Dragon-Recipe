using System;
using UnityEngine;

namespace DragonRecipe.Care
{
    /// <summary>허기 / 성장 수치. GameConfig 에셋에서 튜닝한다.</summary>
    [Serializable]
    public class CareSettings
    {
        [Header("허기")]
        public float maxHunger = 100f;
        public float startingHunger = 50f;
        [Tooltip("실제 시간 1시간당 줄어드는 포만도")]
        public float hungerDecayPerHour = 20f;
        [Tooltip("게임을 꺼 둔 동안 반영할 최대 시간. 이보다 오래 꺼 둬도 이만큼만 줄어든다")]
        public float offlineCapHours = 8f;
        [Tooltip("이 비율 아래면 '배고픔' 경고")]
        [Range(0f, 1f)] public float hungryThreshold = 0.3f;

        [Header("성장")]
        [Tooltip("해츨링 → 드레이크에 필요한 누적 경험치")]
        public float xpToJuvenile = 150f;
        [Tooltip("드레이크 → 드래곤에 필요한 누적 경험치")]
        public float xpToAdult = 450f;

        [Header("굶주림 패널티")]
        [Tooltip("굶주린 상태에서 먹으면, 처음 이만큼의 포만도는 회복에만 쓰이고 경험치가 되지 않는다")]
        public float starvationRecovery = 20f;
        [Tooltip("굶주린 채 비행하면 최대 스태미나 배율")]
        [Range(0.1f, 1f)] public float starvingStaminaMultiplier = 0.6f;
        [Tooltip("굶주린 채 비행하면 날갯짓 상승력 배율")]
        [Range(0.1f, 1f)] public float starvingFlapLiftMultiplier = 0.8f;
        [Tooltip("다친 채 비행하면 도움닫기(달리기) 속도 배율")]
        [Range(0.1f, 1f)] public float injuredRunMultiplier = 0.6f;
        [Tooltip("다친 채 비행하면 나는 속도 배율 (도약 속도·최고 속도·날갯짓 추진력)")]
        [Range(0.1f, 1f)] public float injuredSpeedMultiplier = 0.75f;

        [Header("먹이 창고")]
        [Tooltip("창고에 둘 수 있는 먹이 수. 넘치면 버려진다")]
        public int storageCapacity = 12;

        [Header("성체 모습")]
        [Tooltip("한 원소가 전체 먹이의 이 비율 이상이면 그 원소의 모습, 아니면 골고루 먹은 모습")]
        [Range(0.26f, 1f)] public float formDominance = 0.4f;

        public CareSettings Clone() => (CareSettings)MemberwiseClone();
    }
}
