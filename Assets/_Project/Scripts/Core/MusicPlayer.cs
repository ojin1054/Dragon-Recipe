using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 배경음악 재생기 (R-387). 게임이 시작되면 스스로 하나 생겨 씬이 바뀌어도 남는다.
    /// 장면이 바뀌면 <see cref="MusicRules.TrackFor"/>가 고른 곡으로 엇갈려 넘어간다(같은 곡이면 그대로 이어 튼다). 음악 없는 장면이면 앞 곡을 줄여 끈다.
    /// 크기는 효과음 크기 조절판(<see cref="SfxMix"/>)의 배경음악 슬라이더와 곡별 슬라이더를 매 프레임 따른다.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        AudioSource _a, _b;
        /// <summary>지금 커지고 있는(주인) 소스</summary>
        AudioSource _cur;
        string _curTrack;
        float _fade = 1f;
        /// <summary>엇갈림을 시작할 때 앞 곡의 크기</summary>
        float _outFrom;
        /// <summary>이번 넘어감에 걸리는 시간 (<see cref="MusicRules.FadeSeconds"/>)</summary>
        float _fadeSeconds = MusicRules.CrossfadeSeconds;

        /// <summary>
        /// 화면이 로딩 화면으로 덮여 있는 동안 켜진다 (<c>LoadingScreen</c>가 설정). 이 동안에는 새 곡을 0에서 기다리게 해서,
        /// 화면이 걷힐 때부터 페이드 인이 들리게 한다 (R-398). 앞 곡이 줄어드는 것은 멈추지 않는다.
        /// </summary>
        public static bool HoldFadeIn;

        static MusicPlayer _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (_instance) return;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MusicPlayer>();
        }

        void Awake()
        {
            _a = MakeSource();
            _b = MakeSource();
            SceneManager.activeSceneChanged += OnSceneChanged;
            OnSceneChanged(default, SceneManager.GetActiveScene());
        }

        void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            if (_instance == this) _instance = null;
        }

        AudioSource MakeSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.priority = 0; // 효과음이 많아도 끊기지 않게
            s.ignoreListenerPause = true;
            return s;
        }

        void OnSceneChanged(Scene from, Scene to)
        {
            string track = MusicRules.TrackFor(to.name);
            if (track == null || track == _curTrack) return;
            if (track == MusicRules.Silence)
            {
                // 음악 없는 장면: 비어 있는 소스를 주인으로 바꿔, 앞 곡만 줄어들어 꺼지게 한다
                var empty = _cur == _a ? _b : _a;
                empty.Stop();
                empty.clip = null;
                _outFrom = _cur ? _cur.volume : 0f;
                _cur = empty;
                _curTrack = track;
                _fade = 0f;
                _fadeSeconds = MusicRules.CrossfadeSeconds;
                return;
            }
            var clip = Resources.Load<AudioClip>(track);
            if (!clip)
            {
                Debug.LogWarning($"[Music] 배경음악을 찾지 못함: Resources/{track}");
                return;
            }
            var next = _cur == _a ? _b : _a;
            if (next.isPlaying) next.Stop(); // 엇갈리는 중에 또 바뀌면 가장 오래된 곡을 끊는다
            _outFrom = _cur ? _cur.volume : 0f;
            _fadeSeconds = MusicRules.FadeSeconds(_outFrom);
            next.clip = clip;
            next.volume = 0f;
            next.Play();
            _cur = next;
            _curTrack = track;
            _fade = 0f;
        }

        void Update()
        {
            if (!_cur) return;
            var other = _cur == _a ? _b : _a;
            bool hold = HoldFadeIn && _cur.clip && !other.isPlaying; // 조용한 데서 들어오는 곡만 기다린다
            if (!hold) _fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime / _fadeSeconds);
            float target = _cur.clip ? SfxMix.MusicGain(_curTrack) : 0f;
            _cur.volume = target * Mathf.SmoothStep(0f, 1f, _fade);
            if (other.isPlaying)
            {
                other.volume = _outFrom * (1f - Mathf.SmoothStep(0f, 1f, _fade));
                if (_fade >= 1f)
                {
                    other.Stop();
                    other.clip = null; // 다 사라진 곡은 메모리에서 놓는다
                }
            }
        }
    }
}
