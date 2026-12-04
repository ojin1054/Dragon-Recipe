using System;
using UnityEngine;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 개발자 모드 스위치. 켜져 있을 때만 DEV·WAR 패널, 둥지 디버그 버튼, 개발 치트가 붙는다.
    /// 설정을 짧은 간격으로 5번 연달아 누르면 켜지고, 다시 5번 누르면 꺼진다 (<see cref="Tap"/>).
    /// "설정"으로 치는 것: 일시정지 첫 화면의 설정 버튼, 설정 화면 위쪽의 "설정" 제목.
    /// 상태는 PlayerPrefs에 남는다. 처음 값은 에디터에서는 켜짐, 빌드(개발 빌드 포함)에서는 꺼짐.
    /// </summary>
    public static class DevMode
    {
        const string Key = "dev_mode";

        /// <summary>켜고 끄는 데 필요한 연속 누름 횟수</summary>
        public const int TapsNeeded = 5;
        /// <summary>누름 사이 간격이 이보다 길면 처음부터 다시 센다 (실제 시간, 초)</summary>
        public const float MaxGap = 1.5f;

        static int _count;
        static float _lastTap = float.NegativeInfinity;

        public static event Action<bool> Changed;

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(Key, Application.isEditor ? 1 : 0) == 1;
            set
            {
                if (Enabled == value) return;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke(value);
            }
        }

        /// <summary>설정 한 번 누름. 연속 5번째에서 켜짐/꺼짐을 뒤집고 true</summary>
        public static bool Tap() => Tap(Time.unscaledTime);

        /// <summary>시각을 직접 넘기는 판 (테스트용)</summary>
        public static bool Tap(float now)
        {
            _count = now - _lastTap <= MaxGap ? _count + 1 : 1;
            _lastTap = now;
            if (_count < TapsNeeded) return false;
            _count = 0;
            _lastTap = float.NegativeInfinity;
            Enabled = !Enabled;
            Haptics.Pulse(0.6f);
            return true;
        }

        /// <summary>세던 누름을 버린다</summary>
        public static void ResetTaps()
        {
            _count = 0;
            _lastTap = float.NegativeInfinity;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ResetTaps();
            Changed = null;
        }
    }
}
