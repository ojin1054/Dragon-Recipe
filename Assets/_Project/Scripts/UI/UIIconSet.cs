using UnityEngine;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 안내용 픽셀 아이콘 모음. 필드 이름의 snake_case가 파일 이름이 된다
    /// (예: faceHappy → Art/Icons/icon_face_happy.png). 씬 빌더가 자동으로 채운다.
    /// 원본: ArtSource/ui_icons.aseprite (16x16 격자)
    /// </summary>
    [CreateAssetMenu(menuName = "Dragon Recipe/UI Icon Set", fileName = "UIIconSet")]
    public class UIIconSet : ScriptableObject
    {
        [Header("드래곤 기분")]
        public Sprite faceHappy;
        public Sprite faceHungry;
        public Sprite faceStarving;
        public Sprite faceFull;

        [Header("상태")]
        public Sprite meat;
        public Sprite sprout;
        public Sprite no;
        public Sprite trash;
        public Sprite bandage;
        public Sprite potion;
        public Sprite star;

        [Header("비행")]
        public Sprite boom;
        public Sprite check;
        public Sprite clock;
        public Sprite wind;
        public Sprite sparkle;
        public Sprite target;
        public Sprite wing;

        [Header("화살표")]
        public Sprite arrowRight;
        public Sprite arrowDown;

        [Header("사냥 / 창고 / 도감")]
        public Sprite claw;
        public Sprite basket;
        public Sprite book;
        public Sprite egg;
        public Sprite dragon;

        [Header("먹이 (얼음·물 아이콘이 없을 때 대신 씀)")]
        public Sprite flame;
        public Sprite leaf;
        public Sprite fish;

        [Header("동물 농장")]
        public Sprite fence;
        public Sprite heart;

        [Header("능력치 (체력 = heart, 공격력 = claw)")]
        public Sprite strength;
        public Sprite stamina;

        [Header("원소 (불 = flame, 바람 = wind)")]
        [UnityEngine.Serialization.FormerlySerializedAs("earth")] public Sprite ice;
        public Sprite water;
        public Sprite light;
        public Sprite dark;

        /// <summary>원소 아이콘. 식물(원소 없음)은 잎</summary>
        public Sprite Trait(DragonRecipe.Food.FoodTrait t) => t switch
        {
            DragonRecipe.Food.FoodTrait.Ice => ice ? ice : meat,
            DragonRecipe.Food.FoodTrait.Water => water ? water : fish,
            DragonRecipe.Food.FoodTrait.Fire => flame,
            DragonRecipe.Food.FoodTrait.Wind => wind,
            DragonRecipe.Food.FoodTrait.Light => light ? light : sparkle,
            DragonRecipe.Food.FoodTrait.Dark => dark ? dark : star,
            _ => leaf
        };
    }
}
