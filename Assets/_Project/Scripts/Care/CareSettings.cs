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
        public float xpToJuvenile = 2400f;
        [Tooltip("드레이크 → 드래곤에 필요한 누적 경험치")]
        public float xpToAdult = 9600f;

        [Tooltip("먹이를 먹을 때 흡수한 포만도 1당 얻는 경험치. 0 = 먹어서는 자라지 않는다 (사냥·전투·아슬아슬한 비행으로 번 경험치로만 자란다)")]
        public float feedXpScale = 0f;

        [Header("스킬 수련 (R-405)")]
        [Tooltip("볼트를 배우려면 잡아 와야 하는 원소 먹이 수 (해츨링부터)")]
        public int boltQuestGoal = 10;
        [Tooltip("브레스를 배우려면 쓰러뜨려야 하는 적 수 (드레이크부터, 볼트를 배운 뒤)")]
        public int breathQuestGoal = 8;

        [Header("굶주림 패널티")]
        [Tooltip("굶주린 상태에서 먹으면, 처음 이만큼의 포만도는 회복에만 쓰이고 경험치가 되지 않는다")]
        public float starvationRecovery = 20f;
        [Tooltip("배고픈 만큼 스태미나가 줄어 출발한다: 배가 텅 비면 최대 스태미나의 이만큼(절반까지)이 처음부터 피로로 쌓여 있다")]
        [Range(0f, 0.5f)] public float hungerStaminaLossMax = 0.5f;
        [Tooltip("굶주린 채 비행하면 날갯짓 상승력 배율")]
        [Range(0.1f, 1f)] public float starvingFlapLiftMultiplier = 0.8f;
        [Tooltip("다친 채 비행하면 도움닫기(달리기) 속도 배율")]
        [Range(0.1f, 1f)] public float injuredRunMultiplier = 0.6f;
        [Tooltip("다친 채 비행하면 나는 속도 배율 (도약 속도·최고 속도·날갯짓 추진력)")]
        [Range(0.1f, 1f)] public float injuredSpeedMultiplier = 0.75f;

        [Tooltip("다친 뒤 실제 시간으로 이만큼 지나면 저절로 낫는다 (0 이하면 시간으로는 낫지 않는다)")]
        public float injuryHealHours = 3f;

        [Header("먹이 창고")]
        [Tooltip("창고에 둘 수 있는 먹이 수. 넘치면 버려진다")]
        public int storageCapacity = 12;

        [Header("성체 모습")]
        [Tooltip("한 원소가 전체 먹이의 이 비율 이상이면 그 원소의 모습, 아니면 골고루 먹은 모습")]
        [Range(0.26f, 1f)] public float formDominance = 0.4f;

        public CareSettings Clone() => (CareSettings)MemberwiseClone();
    }
}
