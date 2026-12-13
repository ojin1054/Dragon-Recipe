using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 희귀 동물 선물 (R-407): 잡은 희귀 동물을 둥지로 가져가지 않고 마을 광장에 내려놓으면 그 종족의 호감도가 오른다.
    /// 그 종족이 좋아하는 원소면 더 많이 오른다. 적대 종족은 받지 않는다. 순수 계산.
    /// </summary>
    public static class TribeGifts
    {
        /// <summary>종족이 좋아하는 원소 (사람 땅 · 오크 불 · 엘프 바람)</summary>
        public static FoodTrait Favorite(Tribe t) => t switch
        {
            Tribe.Orc => FoodTrait.Fire,
            Tribe.Elf => FoodTrait.Wind,
            _ => FoodTrait.Earth
        };

        /// <summary>희귀 동물 하나를 주면 오르는 호감도</summary>
        public static float RepFor(Tribe t, FoodTrait trait, TribeSettings s)
            => s == null ? 0f : trait == Favorite(t) ? s.giftFavoriteRep : s.giftRep;

        /// <summary>그 종족이 선물을 받는가 (적대면 안 받는다)</summary>
        public static bool Accepts(Standing standing) => standing > Standing.Hostile;

        /// <summary>드래곤이 마을 광장에 내려왔는가: 가운데에서 giftRadius 안, questTalkAltitude 아래</summary>
        public static bool InSquare(Vector3 dragon, float altitude, Vector3 center, TribeSettings s)
        {
            if (s == null) return false;
            float dx = dragon.x - center.x, dz = dragon.z - center.z;
            return dx * dx + dz * dz <= s.giftRadius * s.giftRadius && altitude <= s.questTalkAltitude;
        }
    }
}
