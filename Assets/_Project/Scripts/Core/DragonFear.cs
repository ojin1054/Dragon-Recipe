namespace DragonRecipe.Core
{
    /// <summary>
    /// 드래곤 피어: 동물과 유닛(주민·병사·침입자·사냥꾼·그리핀)이 겁에 질려 느려지는 정도.
    /// 비행을 시작할 때 업그레이드에서 받아 온다 (FlightCareBridge). 움직이는 쪽이 자기 속도에 곱해 쓴다.
    /// </summary>
    public static class DragonFear
    {
        /// <summary>움직임 속도 배율. 1 = 그대로, 0.8 = 20% 느림</summary>
        public static float SpeedScale = 1f;
    }
}
