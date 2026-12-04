using UnityEngine;

namespace DragonRecipe.Care
{
    /// <summary>
    /// [개발자 전용] 테스트용 치트 (개발자 모드에서만 켜진다, <see cref="Core.DevMode"/>). DEV 패널에서 켜고 끈다.
    /// - 스킬 무료: 업그레이드를 값 없이 배운다 (선행 업그레이드 순서는 그대로)
    /// - 창고 무제한: 바구니가 가득 차도 잡은 동물·거둔 것을 버리지 않고 다 넣는다
    /// </summary>
    public static class DevCheats
    {
        const string FreeKey = "dev_free_upgrades";
        const string StorageKey = "dev_unlimited_storage";

        public static bool Available => Core.DevMode.Enabled;

        public static bool FreeUpgrades
        {
            get => Available && PlayerPrefs.GetInt(FreeKey, 1) == 1;
            set => PlayerPrefs.SetInt(FreeKey, value ? 1 : 0);
        }

        public static bool UnlimitedStorage
        {
            get => Available && PlayerPrefs.GetInt(StorageKey, 1) == 1;
            set => PlayerPrefs.SetInt(StorageKey, value ? 1 : 0);
        }
    }
}
