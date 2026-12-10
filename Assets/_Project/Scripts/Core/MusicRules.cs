namespace DragonRecipe.Core
{
    /// <summary>
    /// 장면별 배경음악 고르기 (R-387). MonoBehaviour 없음 → 테스트 가능.
    /// 곡은 직접 작곡한 것(<c>Tools/Bgm</c>): 둥지 = 첫 시안.
    /// 비행과 전투에는 음악을 깔지 않는다(R-391) — 바람·날갯짓 소리가 그 자리를 채운다.
    /// </summary>
    public static class MusicRules
    {
        public const string Folder = "Audio/Music/";
        public const string NestTrack = Folder + "bgm_nest";
        /// <summary>음악 없음: 지금 곡을 엇갈림 시간 동안 줄여 끈다</summary>
        public const string Silence = "";

        /// <summary>곡이 바뀔 때 앞 곡이 사라지고 새 곡이 올라오는 시간 (초)</summary>
        public const float CrossfadeSeconds = 1.6f;
        /// <summary>음악이 없던 상태에서 곡이 들어올 때 서서히 커지는 시간 (초, R-398)</summary>
        public const float FadeInSeconds = 4f;

        /// <summary>새 곡이 커지는 데 걸리는 시간: 앞 곡이 들리고 있었으면 엇갈림, 조용했으면 페이드 인 (R-398)</summary>
        public static float FadeSeconds(float outgoingVolume) => outgoingVolume > 0.01f ? CrossfadeSeconds : FadeInSeconds;
        /// <summary>배경음악 기본 크기: 효과음 밑에 깔리게</summary>
        public const float DefaultVolume = 0.45f;

        /// <summary>장면 이름 → 틀 곡. <see cref="Silence"/>면 음악을 끄고, 모르는 장면이면 null (지금 곡을 그대로 둔다)</summary>
        public static string TrackFor(string sceneName) => sceneName switch
        {
            "Nest" => NestTrack,
            "FlightPrototype" => Silence,
            "WarBattle" => Silence,
            _ => null,
        };

        public static readonly string[] AllTracks = { NestTrack };
    }
}
