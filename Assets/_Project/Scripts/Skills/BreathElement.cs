using DragonRecipe.Care;

namespace DragonRecipe.Skills
{
    /// <summary>브레스가 어떤 속성으로 보이는지 (R-376, 땅 → 얼음 R-428). 맞히는 방식·피해는 모두 같은 물줄기 브레스이고 모습만 다르다</summary>
    public enum BreathElement
    {
        Water,
        Fire,
        Wind,
        Ice,
    }

    public static class BreathElements
    {
        /// <summary>성체 모습의 속성을 따른다. 빛·어둠 모습(보류, R-375)과 아직 성체가 아닐 때는 물</summary>
        public static BreathElement Of(DragonForm form) => form switch
        {
            DragonForm.Ember => BreathElement.Fire,
            DragonForm.Grove => BreathElement.Wind,
            DragonForm.Frost => BreathElement.Ice,
            _ => BreathElement.Water,
        };
    }
}
