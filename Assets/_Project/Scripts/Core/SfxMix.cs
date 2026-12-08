using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 효과음 크기 조절판 (R-385). <c>Resources/Audio/SfxMix.asset</c> 하나를 Inspector에서 슬라이더로 조절한다.
    /// 메뉴 Dragon Recipe → 효과음 크기 조절로 바로 연다. 게임을 켠 채로 바꿔도 바로 들리고, 끈 뒤에도 남는다.
    /// 파일 크기 맞춤(<see cref="SfxLoudness"/>)과 규칙 클래스의 볼륨 위에 곱한다. 1이 기본, 0이면 안 들림.
    /// 다 곱한 값이 1을 넘으면 1로 잘린다(그 이상 키우려면 파일을 다시 만들거나 Audio Mixer).
    /// </summary>
    [CreateAssetMenu(menuName = "Dragon Recipe/효과음 크기", fileName = "SfxMix")]
    public class SfxMix : ScriptableObject
    {
        public const string ResourcePath = "Audio/SfxMix";

        [Serializable]
        public class Entry
        {
            [Tooltip("이 소리가 나는 때 (목록에 보이는 이름)")]
            public string label;
            [Tooltip("Resources/Audio 아래 파일 이름 (확장자 없음). 바꾸지 마세요")]
            public string clip;
            [Range(0f, 2f)] public float volume = 1f;
        }

        [Tooltip("모든 효과음")]
        [Range(0f, 1f)] public float master = 1f;
        [Tooltip("모든 배경음악 (R-387). 곡마다 크기는 목록의 \"배경음악 …\" 항목")]
        [Range(0f, 1f)] public float music = MusicRules.DefaultVolume;
        public List<Entry> entries = new List<Entry>();

        Dictionary<string, float> _byClip;

        static SfxMix _instance;
        static bool _looked;

        /// <summary>Resources의 조절판 (없으면 null → 모두 1)</summary>
        public static SfxMix Instance
        {
            get
            {
                if (!_looked)
                {
                    _looked = true;
                    _instance = Resources.Load<SfxMix>(ResourcePath);
                }
                return _instance;
            }
        }

        /// <summary>이 소리에 곱할 크기. <paramref name="clipPath"/>는 Resources 경로여도 된다</summary>
        public static float Gain(string clipPath)
        {
            var mix = Instance;
            return mix ? mix.GainOf(clipPath) : 1f;
        }

        /// <summary>배경음악 크기: 배경음악 슬라이더 × 곡 슬라이더 (조절판이 없으면 기본값)</summary>
        public static float MusicGain(string trackPath)
        {
            var mix = Instance;
            return mix ? Mathf.Clamp01(mix.music * mix.EntryVolume(trackPath)) : MusicRules.DefaultVolume;
        }

        float EntryVolume(string clipPath)
        {
            if (_byClip == null) Rebuild();
            string name = ClipName(clipPath);
            return name != null && _byClip.TryGetValue(name, out float g) ? g : 1f;
        }

        public float GainOf(string clipPath)
        {
            if (_byClip == null) Rebuild();
            string name = ClipName(clipPath);
            float v = name != null && _byClip.TryGetValue(name, out float g) ? g : 1f;
            return Mathf.Max(0f, master) * v;
        }

        public static string ClipName(string clipPath)
        {
            if (string.IsNullOrEmpty(clipPath)) return null;
            int slash = clipPath.LastIndexOf('/');
            return slash >= 0 ? clipPath.Substring(slash + 1) : clipPath;
        }

        void Rebuild()
        {
            _byClip = new Dictionary<string, float>();
            if (entries == null) return;
            foreach (var e in entries)
                if (e != null && !string.IsNullOrEmpty(e.clip)) _byClip[e.clip] = Mathf.Max(0f, e.volume);
        }

        void OnEnable() => _byClip = null;

        /// <summary>Inspector에서 바꿀 때마다 다시 읽고, 크기를 잰 파일 중 빠진 것은 목록 끝에 더한다</summary>
        void OnValidate()
        {
            if (entries == null) entries = new List<Entry>();
            var have = new HashSet<string>();
            foreach (var e in entries)
                if (e != null && !string.IsNullOrEmpty(e.clip)) have.Add(e.clip);
            foreach (var name in SfxLoudness.Measured.Keys)
                if (!have.Contains(name)) entries.Add(new Entry { label = name, clip = name, volume = 1f });
            foreach (var track in MusicRules.AllTracks)
            {
                string name = ClipName(track);
                if (!have.Contains(name)) entries.Add(new Entry { label = name, clip = name, volume = 1f });
            }
            _byClip = null;
        }
    }
}
