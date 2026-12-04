using System;
using UnityEngine;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 기기에 저장되는 그래픽 설정 (성능 단계, 시야 거리, 화면 흔들림)과 진동·에임 표시 설정. 조작 설정은 <c>DragonInput.InvertPitch</c>와 <c>StickSettings</c>.
    /// </summary>
    public static class GameOptions
    {
        const string Key = "DragonRecipe.Options.";

        /// <summary>시야 거리 단계별 배율 (씬의 안개 거리에 곱한다)</summary>
        static readonly float[] ViewScales = { 0.7f, 1f, 1.5f, 2f };
        static readonly string[] ViewNames = { "가까이", "보통", "멀리", "아주 멀리" };

        public const int DefaultViewDistance = 1;
        public static int ViewDistanceLevels => ViewScales.Length;

        /// <summary>설정이 바뀜</summary>
        public static event Action Changed;

        /// <summary>시야 거리 단계 0 ~ ViewDistanceLevels-1</summary>
        public static int ViewDistance
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(Key + "ViewDistance", DefaultViewDistance), 0, ViewScales.Length - 1);
            set
            {
                int v = Mathf.Clamp(value, 0, ViewScales.Length - 1);
                if (v == ViewDistance && PlayerPrefs.HasKey(Key + "ViewDistance")) return;
                PlayerPrefs.SetInt(Key + "ViewDistance", v);
                Save();
            }
        }

        public static float ViewScale => ViewScales[ViewDistance];
        public static string ViewDistanceName => ViewNames[ViewDistance];

        /// <summary>속도감 화면 흔들림 (끄면 카메라가 흔들리지 않는다)</summary>
        public static bool CameraShake
        {
            // 카메라가 매 프레임 읽으므로 한 번 읽어 둔다
            get => _shake ??= PlayerPrefs.GetInt(Key + "CameraShake", 1) == 1;
            set
            {
                _shake = value;
                PlayerPrefs.SetInt(Key + "CameraShake", value ? 1 : 0);
                Save();
            }
        }

        static bool? _shake;

        /// <summary>진동 (벽에 박음, 소닉붐, 공격받음). 조작 설정에서 끈다</summary>
        public static bool Vibration
        {
            get => _vibration ??= PlayerPrefs.GetInt(Key + "Vibration", 1) == 1;
            set
            {
                _vibration = value;
                PlayerPrefs.SetInt(Key + "Vibration", value ? 1 : 0);
                Save();
            }
        }

        static bool? _vibration;

        /// <summary>비행 중 드래곤 에임 표시 (조준점·자동 조준 잠금, R-356). 조작 설정에서 끈다</summary>
        public static bool AimMark
        {
            // 에임 표시가 매 프레임 읽으므로 한 번 읽어 둔다
            get => _aimMark ??= PlayerPrefs.GetInt(Key + "AimMark", 1) == 1;
            set
            {
                _aimMark = value;
                PlayerPrefs.SetInt(Key + "AimMark", value ? 1 : 0);
                Save();
            }
        }

        static bool? _aimMark;

        // ───── 성능 (그래픽 품질) ─────

        static readonly string[] QualityNames = { "저사양", "보통", "고사양" };
        public const int QualityLow = 0, QualityMedium = 1, QualityHigh = 2;
        public const int DefaultQuality = QualityMedium;
        public static int QualityLevels => QualityNames.Length;

        /// <summary>성능 단계: 저사양(해상도·그림자·프레임을 낮춤) / 보통(기본) / 고사양</summary>
        public static int Quality
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(Key + "Quality", DefaultQuality), 0, QualityNames.Length - 1);
            set
            {
                PlayerPrefs.SetInt(Key + "Quality", Mathf.Clamp(value, 0, QualityNames.Length - 1));
                Save();
            }
        }

        public static string QualityName => QualityNames[Quality];

        /// <summary>화면 설정을 모두 기본값으로</summary>
        public static void ResetDisplay()
        {
            PlayerPrefs.DeleteKey(Key + "ViewDistance");
            PlayerPrefs.DeleteKey(Key + "CameraShake");
            PlayerPrefs.DeleteKey(Key + "Quality");
            _shake = null;
            Save();
        }

        static void Save()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
