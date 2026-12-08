namespace DragonRecipe.Core
{
    /// <summary>
    /// 장면별 배경음악 고르기 (R-387). MonoBehaviour 없음 → 테스트 가능.
    /// 곡은 직접 작곡한 것(<c>Tools/Bgm</c>): 둥지 = 첫 시안, 월드 = <c>songs5.py</c>(R-390).
    /// 비행과 전투는 같은 월드 곡을 쓴다 — 전투로 넘어가도 끊기지 않고 이어진다. 전투 전용 곡은 없다.
    /// </summary>
    public static class MusicRules
    {
        public const string Folder = "Audio/Music/";
        public const string NestTrack = Folder + "bgm_nest";
        public const string WorldTrack = Folder + "bgm_world";

        /// <summary>곡이 바뀔 때 앞 곡이 사라지고 새 곡이 올라오는 시간 (초)</summary>
        public const float CrossfadeSeconds = 1.6f;
        /// <summary>배경음악 기본 크기: 효과음 밑에 깔리게</summary>
        public const float DefaultVolume = 0.45f;

        /// <summary>장면 이름 → 틀 곡. 모르는 장면이면 null (지금 곡을 그대로 둔다)</summary>
        public static string TrackFor(string sceneName) => sceneName switch
        {
            "Nest" => NestTrack,
            "FlightPrototype" => WorldTrack,
            "WarBattle" => WorldTrack,
            _ => null,
        };

        public static readonly string[] AllTracks = { NestTrack, WorldTrack };
    }
}
