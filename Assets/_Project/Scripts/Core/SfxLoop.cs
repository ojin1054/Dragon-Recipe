using UnityEngine;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 계속 이어지는 효과음 하나 (R-357): 기 모으는 소리, 브레스, 바람처럼 켜 둔 동안 반복된다.
    /// <see cref="Sfx.Loop"/>로 만들고, 매 프레임 <see cref="Set"/>으로 크기·높이를 주고, 끝나면 <see cref="Stop"/>.
    /// 크기는 갑자기 바뀌지 않고 짧게 따라간다(딸깍 소리 방지). 일시정지 중에는 멈춘다.
    /// 쓰던 쪽이 사라질 때 <see cref="Release"/>로 지운다.
    /// </summary>
    public class SfxLoop : MonoBehaviour
    {
        /// <summary>크기를 따라가는 빠르기 (초당 볼륨 변화)</summary>
        const float FollowRate = 6f;

        AudioSource _src;
        float _target;
        float _rate = FollowRate;
        bool _stopping;
        bool _paused;
        /// <summary>파일 크기 맞춤 (<see cref="SfxLoudness"/>)</summary>
        float _trim = 1f;
        /// <summary>크기 조절판(<see cref="SfxMix"/>)에서 찾을 이름: 켠 채로 바꿔도 바로 따라간다</summary>
        string _clipPath;

        /// <summary>소리를 내는 중 (멈추는 중은 아님)</summary>
        public bool IsOn => _src && _src.isPlaying && !_stopping;

        internal void Init(AudioClip clip, string clipPath)
        {
            _clipPath = clipPath;
            _trim = Mathf.Clamp01(SfxLoudness.Trim(clipPath));
            _src = gameObject.AddComponent<AudioSource>();
            _src.clip = clip;
            _src.loop = true;
            _src.playOnAwake = false;
            _src.volume = 0f;
            _src.spatialBlend = 0f;
            _src.rolloffMode = AudioRolloffMode.Linear;
            _src.minDistance = 15f;
            _src.maxDistance = 220f;
            _src.dopplerLevel = 0f;
        }

        /// <summary>켜거나(꺼져 있으면 0에서 올라온다) 크기·높이를 바꾼다</summary>
        public void Set(float volume, float pitch = 1f)
        {
            if (!_src) return;
            _target = Mathf.Clamp01(volume);
            _src.pitch = Mathf.Clamp(pitch, 0.3f, 3f);
            if (_stopping) { _stopping = false; _rate = FollowRate; }
            if (!_src.isPlaying && !_paused)
            {
                _src.volume = 0f;
                // 반복 소리를 늘 같은 자리에서 시작하면 티가 나서 아무 데서나 시작한다
                if (_src.clip) _src.timeSamples = Random.Range(0, Mathf.Max(1, _src.clip.samples - 1));
                _src.Play();
            }
        }

        /// <summary>위치가 있는 소리로 (null이면 2D)</summary>
        public void At(Vector3? position)
        {
            if (!_src) return;
            if (position.HasValue)
            {
                transform.position = position.Value;
                _src.spatialBlend = 0.85f;
            }
            else _src.spatialBlend = 0f;
        }

        /// <summary><paramref name="fade"/>초에 걸쳐 줄이고 멈춘다</summary>
        public void Stop(float fade = 0.15f)
        {
            if (!_src || !_src.isPlaying) return;
            _stopping = true;
            _target = 0f;
            _rate = 1f / Mathf.Max(0.01f, fade);
        }

        public void Release()
        {
            if (this) Destroy(gameObject);
        }

        void Update()
        {
            if (!_src) return;
            if (GamePause.IsPaused != _paused)
            {
                _paused = GamePause.IsPaused;
                if (_paused) _src.Pause();
                else _src.UnPause();
            }
            if (_paused || !_src.isPlaying) return;
            // 일시정지(timeScale 0)와 상관없이 따라가게 실제 시간으로
            _src.volume = Mathf.MoveTowards(_src.volume, Mathf.Clamp01(_target * _trim * SfxMix.Gain(_clipPath)) * Sfx.Volume, _rate * Time.unscaledDeltaTime);
            if (_stopping && _src.volume <= 0.001f)
            {
                _src.Stop();
                _stopping = false;
                _rate = FollowRate;
            }
        }
    }
}
