using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 효과음 한 번 재생에 필요한 값. 어떤 소리를 얼마나 크게·높게 낼지는
    /// 규칙 클래스(<see cref="DragonSfxRules"/> 등)가 정하고, 재생은 <see cref="Sfx"/>가 한다.
    /// </summary>
    public readonly struct SfxCue
    {
        /// <summary>Resources 아래 경로 (확장자 없음). 비어 있으면 소리 없음</summary>
        public readonly string clip;
        public readonly float volume;
        public readonly float pitch;

        public SfxCue(string clip, float volume = 1f, float pitch = 1f)
        {
            this.clip = clip;
            this.volume = volume;
            this.pitch = pitch;
        }

        public bool IsEmpty => string.IsNullOrEmpty(clip);
        public static readonly SfxCue None = default;
    }

    /// <summary>
    /// 효과음 재생기 (R-357). AudioSource를 모아 두고 돌려 쓴다.
    /// 클립은 Resources에서 이름으로 불러와 캐시한다. 씬이 바뀌어도 남는다.
    /// </summary>
    public static class Sfx
    {
        /// <summary>효과음 전체 볼륨 (0~1). 설정 메뉴가 생기면 여기에 연결한다</summary>
        public static float Volume = 1f;

        const int PoolSize = 16;
        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> Missing = new HashSet<string>();
        static AudioSource[] _pool;
        static int _next;

        /// <summary>플레이어 쪽 소리 (화면 어디서든 같은 크기)</summary>
        public static void Play(SfxCue cue) => Play(cue, null);

        /// <summary>
        /// 위치가 있는 소리. 카메라에서 멀면 작게 들린다.
        /// <paramref name="at"/>이 null이면 2D로 재생한다.
        /// </summary>
        public static void Play(SfxCue cue, Vector3? at)
        {
            if (cue.IsEmpty || Volume <= 0f || !Application.isPlaying) return;
            var clip = Load(cue.clip);
            if (!clip) return;
            var src = NextSource();
            if (!src) return;
            src.Stop();
            src.clip = clip;
            src.volume = Mathf.Clamp01(cue.volume * SfxLoudness.Trim(cue.clip) * SfxMix.Gain(cue.clip) * Volume);
            src.pitch = Mathf.Clamp(cue.pitch, 0.3f, 3f);
            if (at.HasValue)
            {
                src.transform.position = at.Value;
                src.spatialBlend = 0.85f; // 완전 3D면 먼 소리가 사라져 버려서 조금은 남긴다
            }
            else src.spatialBlend = 0f;
            src.Play();
        }

        /// <summary>
        /// 계속 이어지는 소리를 하나 만든다 (꺼진 채로). 소리 파일이 없으면 null.
        /// 쓰던 쪽이 사라질 때 <see cref="SfxLoop.Release"/>를 부른다.
        /// </summary>
        public static SfxLoop Loop(string clipPath)
        {
            if (string.IsNullOrEmpty(clipPath) || !Application.isPlaying) return null;
            var clip = Load(clipPath);
            if (!clip) return null;
            var go = new GameObject("Loop " + clip.name);
            go.transform.SetParent(Root, false);
            var loop = go.AddComponent<SfxLoop>();
            loop.Init(clip, clipPath);
            return loop;
        }

        static Transform _root;
        static Transform Root
        {
            get
            {
                if (!_root)
                {
                    var go = new GameObject("Sfx");
                    Object.DontDestroyOnLoad(go);
                    _root = go.transform;
                }
                return _root;
            }
        }

        static AudioClip Load(string path)
        {
            if (Clips.TryGetValue(path, out var clip)) return clip;
            if (Missing.Contains(path)) return null;
            clip = Resources.Load<AudioClip>(path);
            if (clip) Clips[path] = clip;
            else
            {
                Missing.Add(path);
                Debug.LogWarning($"[Sfx] 효과음을 찾지 못함: Resources/{path}");
            }
            return clip;
        }

        static AudioSource NextSource()
        {
            if (_pool == null || _pool.Length == 0 || !_pool[0])
            {
                _pool = new AudioSource[PoolSize];
                for (int i = 0; i < PoolSize; i++)
                {
                    var go = new GameObject("Voice" + i);
                    go.transform.SetParent(Root, false);
                    var s = go.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.rolloffMode = AudioRolloffMode.Linear;
                    s.minDistance = 15f;
                    s.maxDistance = 220f;
                    s.dopplerLevel = 0f;
                    _pool[i] = s;
                }
                _next = 0;
            }

            // 비어 있는 소스를 먼저 쓰고, 다 차 있으면 가장 오래된 것을 끊는다
            for (int k = 0; k < _pool.Length; k++)
            {
                var s = _pool[(_next + k) % _pool.Length];
                if (!s.isPlaying)
                {
                    _next = (_next + k + 1) % _pool.Length;
                    return s;
                }
            }
            var oldest = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            return oldest;
        }
    }
}
