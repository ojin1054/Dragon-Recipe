namespace DragonRecipe.Flight
{
    /// <summary>
    /// 업그레이드로 여는 비행 기술 (R-347). 같은 능력을 수치가 아니라 "다른 방식"으로 올린다.
    /// 값이 0(또는 기본값)이면 그 기술이 없다. 배운 업그레이드에서 계산해(UpgradeBonus) 비행 수치에 실어 보낸다.
    /// </summary>
    public class FlightTricks
    {
        /// <summary>두 번째 숨: 스태미나가 바닥나면 최대치의 이 비율만큼 다시 차오른다</summary>
        public float secondWind;
        /// <summary>두 번째 숨을 비행마다 몇 번</summary>
        public int secondWindCount;

        /// <summary>튕겨 오르기: 땅에 세게 부딪히면 다치지 않고 튕겨 오른다. 다시 튕길 수 있기까지 초 (0 = 없음)</summary>
        public float bounceCooldown;
        /// <summary>튕겨 오를 때 남는 속도 비율</summary>
        public float bounceKeep = BounceKeepBase;
        public const float BounceKeepBase = 0.8f;

        /// <summary>하이 G 턴 중 추가 기수 회전 배율 (0 = 미습득)</summary>
        public float highGPitchBonus;
        /// <summary>하이 G 턴 중 추가 감속 40% 감소</summary>
        public bool highGHandling;

        /// <summary>리듬 날갯짓: 완벽한 날갯짓을 이만큼 이으면 다음 날갯짓은 스태미나를 쓰지 않는다 (0 = 없음)</summary>
        public int rhythmChain;
        /// <summary>공짜 날갯짓의 힘 배율</summary>
        public float rhythmPower = 1f;

        /// <summary>들판 착지: 땅에 멈춰도 비행이 이어지고 달려서 다시 날 수 있는 횟수 (0 = 없음, 멈추면 착지로 끝)</summary>
        public int reflights;
        /// <summary>땅에 서 있는 동안 1초마다 풀리는 피로 (스태미나 단위)</summary>
        public float groundRest;

        /// <summary>완벽한 도약이면 최대 스태미나의 이 비율만큼 넘치게 찬다</summary>
        public float launchOverflow;
        /// <summary>완벽한 도약이면 잠깐 붙는 속도 (m/s)</summary>
        public float launchBoost;

        /// <summary>외골수 사냥: soloCarryCount 마리 이하로 들고 있으면 드는 힘이 이 비율만큼 더 세다</summary>
        public float soloCarry;
        /// <summary>외골수 보너스가 이어지는 마리 수</summary>
        public int soloCarryCount = 1;

        /// <summary>외골수 보너스: 들고 있는(들려는) 마리 수가 count일 때 드는 힘 배율</summary>
        public float CarryBonus(int count) => soloCarry > 0f && count > 0 && count <= soloCarryCount ? 1f + soloCarry : 1f;

        public FlightTricks Clone() => (FlightTricks)MemberwiseClone();
    }
}
