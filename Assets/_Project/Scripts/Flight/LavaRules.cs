namespace DragonRecipe.Flight
{
    /// <summary>
    /// 용암 규칙. 용암 웅덩이·용암 강은 연못과 같은 그릇 모양이라 드래곤이 땅에 부딪히지 않고 빠져 들어가고,
    /// 그 안에서는 물처럼 느려지고 스태미나가 닳는다 (WaterRules의 헤엄 규칙을 그대로 쓴다).
    /// 다른 점: 숨은 줄지 않는 대신 빠져 있는 동안 체력이 계속 탄다. 물보다 얕아서 깊이 잠수하지는 못한다.
    /// </summary>
    public static class LavaRules
    {
        /// <summary>용암 웅덩이 가운데 깊이 (m)</summary>
        public const float Depth = 3f;
        /// <summary>용암에 빠져 있는 동안 초당 타는 체력 (최대 체력 비율)</summary>
        public const float BurnFraction = 0.1f;

        /// <summary>이번 걸음에 용암에 타서 깎이는 체력</summary>
        public static float BurnDamage(bool inLava, float maxHealth, float dt)
            => inLava ? UnityEngine.Mathf.Max(0f, maxHealth) * BurnFraction * dt : 0f;
    }
}
