using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 마을 주민·병사 한 명. 움직임은 TribeWorld가 한꺼번에 돌리고, 이 컴포넌트는 상태만 들고 있다.
    /// 공격·스킬은 TribeWorld.Hit / Stun / Knockback으로 건드린다.
    /// </summary>
    public class TribeMember : MonoBehaviour
    {
        public Tribe Tribe { get; internal set; }
        /// <summary>무기를 들고 드래곤을 쏠 수 있다</summary>
        public bool IsSoldier { get; internal set; }
        /// <summary>전쟁터에 나간 병사</summary>
        public bool IsWarParty { get; internal set; }
        /// <summary>방어전: 편든 쪽 마을로 몰려오는 적</summary>
        public bool IsRaider { get; internal set; }
        /// <summary>공격받아 쓰러져 있음</summary>
        public bool IsDown => Time.time < downUntil;
        /// <summary>기절·둔화 등으로 멈춰 있음</summary>
        public bool IsStunned => Time.time < stunUntil;

        internal Vector3 home;
        internal float groundY;
        internal Vector3 villageCenter;
        internal Transform weapon;
        internal Renderer tip;
        internal float reload;
        internal float aim;
        internal float fleeUntil = -1f;
        internal Vector3 fleeDir;
        internal float downUntil = -1f;
        internal float stunUntil = -1f;
        internal Vector3 push;
        internal Vector3 wanderTarget;
        internal float nextWander;
        internal float phase;
        /// <summary>전쟁터에서 마주 보는 쪽</summary>
        internal Vector3 warFacing;
        /// <summary>무기를 겨누는 쪽 (자기 위치 기준)</summary>
        internal Vector3 aimOffset;
        /// <summary>방어전: 마을 가운데에 닿음 (다음 정리 때 뚫림 처리)</summary>
        internal bool pendingBreach;
        /// <summary>전쟁 맵: 라인 마을을 치고 사라짐 (뚫림으로 세지 않음)</summary>
        internal bool pendingVanish;
        /// <summary>전쟁 맵: 내려오는 라인 (0 왼쪽 · 1 가운데 · 2 오른쪽, 아니면 -1)</summary>
        internal int lane = -1;
        /// <summary>전쟁 맵: 라인 마을을 지나 성채로 가는 중</summary>
        internal bool pastVillage;
        /// <summary>전쟁 맵 (R-352): 편든 쪽 병사가 적 전진기지를 지나 적 성채로 가는 중</summary>
        internal bool pastBase;
        /// <summary>전쟁 맵 (R-352): 적 병사가 빼앗긴 제 전진기지를 되찾으러 가는 중</summary>
        internal bool baseRetake;
        /// <summary>전쟁 맵: 편든 쪽 병사가 성채에서 라인을 따라 행군 중 (라인 마을을 지키거나 되찾으러)</summary>
        internal bool marcher;
        /// <summary>전쟁 맵: 점령한 라인 마을을 지키는 적 수비대</summary>
        internal bool garrison;
        /// <summary>둥지 습격대: 드래곤 둥지 아래로 행군해 창고를 턴다 (전쟁과 상관없이)</summary>
        internal bool nestRaider;
        /// <summary>전쟁터 앞줄: 활 대신 달려들어 근접전을 한다</summary>
        internal bool melee;
        /// <summary>다음에 내려칠 수 있는 때</summary>
        internal float nextStrike;
        /// <summary>내려치며 몸을 내미는 동안</summary>
        internal float lungeUntil = -1f;
        /// <summary>지금 맞붙고 있는 적과, 다음에 적을 다시 고를 때</summary>
        internal TribeMember foe;
        internal float nextFoeSearch;

        // ───── 난투 기질 (R-413): 병사마다 달라서 대열이 한 줄로 맞부딪치지 않는다 ─────
        /// <summary>달리고 내려치는 빠르기 배율 (0이면 아직 안 정함)</summary>
        internal float brawlPace;
        /// <summary>적에게 다가갈 때 옆으로 휘어 드는 각도 (도). 멀 때만 휘고 붙을수록 곧게 든다</summary>
        internal float brawlFlank;
        /// <summary>맞붙은 적 둘레를 도는 쪽 (+1 / -1)</summary>
        internal float brawlCircle = 1f;
        /// <summary>궁수가 적과 두려는 거리 (m)</summary>
        internal float brawlKeep = 18f;

        // ───── 마을 살림 (R-400) ─────
        /// <summary>일터 번호 (마을 살림의 work 목록). 없으면 -1</summary>
        internal int workSpot = -1;
        internal int restSpot = -1;
        internal int dropSpot;
        /// <summary>쉼터(짐꾼은 내려놓는 곳)에 가 있는 차례</summary>
        internal bool atRest;
        /// <summary>자리에 닿아 일하는 중, 그리고 그 일이 끝나는 때</summary>
        internal bool working;
        internal float workUntil;
        /// <summary>짐꾼: 일터에서 자루를 받아 장터·성채로 나른다</summary>
        internal bool carrier;
        /// <summary>같은 자리에 겹쳐 서지 않게 조금씩 비켜 선다</summary>
        internal Vector2 jitter;
        /// <summary>손에 든 도구 (휘두르는 도구면 toolSwings)</summary>
        internal Transform tool;
        internal bool toolSwings;
        /// <summary>병사 평소: 성벽 안쪽 순찰 / 병영 마당 훈련</summary>
        internal bool patrol;
        internal float patrolAngle, patrolDir = 1f;
        internal int drillSpot = -1;
        internal bool drilling;
        /// <summary>지금 몸을 숙인 각도 (도)</summary>
        internal float bendNow;
        /// <summary>경보에 성채·병영에서 나온 병사. 경보가 끝나면 문(home)으로 돌아가 사라진다</summary>
        internal bool sortie;
        internal bool retired;
        /// <summary>출격 원거리 병사가 드래곤과 두려는 거리 (m)</summary>
        internal float standOff = 16f;
        /// <summary>쏘는 화살·창 피해 배율</summary>
        internal float damageScale = 1f;

        // ───── 부락·길 (R-403) ─────
        /// <summary>사는 부락 번호 (본 마을이면 -1)</summary>
        internal int hamlet = -1;
        /// <summary>길 위의 무리(이동 무리·원정군)에 든 사람, 또는 원정군을 맞으러 나온 수비대</summary>
        internal bool traveler;
        internal bool army;
        internal bool defender;
        /// <summary>마을 앞 싸움 중</summary>
        internal bool skirmishing;
        /// <summary>무리 맨 앞에서 뒤로 떨어진 거리 · 길 가운데에서 옆으로 비킨 거리 (m)</summary>
        internal float bandLag, bandSide;
    }
}
