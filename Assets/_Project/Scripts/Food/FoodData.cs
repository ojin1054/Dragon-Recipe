using UnityEngine;
using UnityEngine.Serialization;

namespace DragonRecipe.Food
{
    /// <summary>
    /// 먹이 원소. 어떤 원소를 많이 먹었는지로 성체 외형이 갈리고, 업그레이드 값도 원소로 치른다.
    /// 숫자는 저장 데이터와 맞춰 둔다 (예전 고기 = 땅 → 얼음(R-428), 물고기 = 물, 불 = 불, 식물 = 바람).
    /// 식물(버섯·멜론)은 원소가 없는 조합 재료라 None.
    /// </summary>
    public enum FoodTrait
    {
        /// <summary>얼음 (예전 땅, R-428). 저장 값 0 그대로</summary>
        Ice = 0,
        Water = 1,
        Fire = 2,
        Wind = 3,
        Light = 4,
        Dark = 5,
        None = 6
    }

    public static class FoodElements
    {
        // 빛·어둠은 보류 (R-374): 게임에서 쓰는 원소는 물·불·얼음·바람 넷이다 (땅은 R-428에서 얼음으로).
        // 열거값은 예전 저장을 읽으려고 남겨 두고, 남아 있던 빛·어둠은 Fold로 넷 중 하나로 옮긴다.

        /// <summary>게임에서 쓰는 원소 넷 (숫자 순서)</summary>
        public static readonly FoodTrait[] All =
            { FoodTrait.Ice, FoodTrait.Water, FoodTrait.Fire, FoodTrait.Wind };

        /// <summary>화면에 늘어놓는 순서: 불 · 물 · 얼음 · 바람</summary>
        public static readonly FoodTrait[] Display =
            { FoodTrait.Fire, FoodTrait.Water, FoodTrait.Ice, FoodTrait.Wind };

        /// <summary>보류한 원소를 쓰는 원소로 옮긴다: 빛 → 불, 어둠 → 얼음. 나머지는 그대로</summary>
        public static FoodTrait Fold(FoodTrait t) => t switch
        {
            FoodTrait.Light => FoodTrait.Fire,
            FoodTrait.Dark => FoodTrait.Ice,
            _ => t
        };

        public static bool IsElement(FoodTrait t) => t >= FoodTrait.Ice && t <= FoodTrait.Dark;
    }

    [CreateAssetMenu(menuName = "Dragon Recipe/Food", fileName = "Food_")]
    public class FoodData : ScriptableObject
    {
        /// <summary>씬 빌더가 새 필드 기본값을 채웠는지 (기존 에셋 이전용)</summary>
        [HideInInspector] public int schema;

        public string id = "food";
        public string displayName = "먹이";
        [Tooltip("허기를 채우는 양")]
        public int satiety = 10;
        [Tooltip("원소. 원소 없는 식물(조합 재료)은 None")]
        public FoodTrait trait = FoodTrait.Ice;
        [Tooltip("식물: 원소가 있어도 식물로 친다 (도감의 식물 칸, 텃밭에서 거둔다). 원소가 None이면 켜지 않아도 식물")]
        public bool plant;

        /// <summary>식물인지 (원소 없는 예전 식물 + 원소가 있는 식물)</summary>
        public bool IsPlant => plant || !FoodElements.IsElement(trait);

        [Tooltip("결과 화면 등에 쓰는 아이콘")]
        public Sprite icon;

        [Header("외형 (프리미티브 placeholder)")]
        public Color color = Color.white;
        public Vector3 bodySize = new Vector3(0.8f, 0.6f, 1.2f);

        [Header("행동")]
        public float wanderSpeed = 1f;
        [Tooltip("드래곤이 가까이 오면 도망가는지")]
        public bool flees;
        public float fleeSpeed = 5f;
        [Tooltip("드래곤을 알아채는 거리. 드래곤이 자랄수록 성장 단계의 배율만큼 좁아진다")]
        public float fleeRadius = 25f;

        [Header("무리")]
        [Tooltip("한 무리의 최소 / 최대 마릿수 (1 = 혼자 다님)")]
        public int herdMin = 1;
        public int herdMax = 1;
        [Tooltip("무리 중 하나가 잡히면 나머지가 흩어지는 속도")]
        public float scatterSpeed = 5f;

        [Header("사냥")]
        [Tooltip("동물의 힘. 매단 동물 힘의 합이 드래곤 힘보다 크면 비행이 흔들리고, 무거울수록 둔해진다")]
        [FormerlySerializedAs("carryWeight")]
        public float strength = 10f;
        [Tooltip("매달린 채 버둥거려 드래곤을 흔든다. 제압하지 못하면 잡는 순간 걷어차인다")]
        public bool struggles;

        [Header("서식지")]
        [Tooltip("사는 곳. Auto면 먹이 id로 정한다 (HabitatRules)")]
        public Habitat habitat = Habitat.Auto;

        /// <summary>움직이지도 도망가지도 않는 것 (버섯·멜론 같은 식물). 드래곤을 알아채지 못한다</summary>
        public bool IsStationary => !flees && wanderSpeed <= 0f;

        [Header("스폰")]
        [Tooltip("스폰 가중치 (클수록 자주 등장)")]
        public float spawnWeight = 1f;
    }
}
