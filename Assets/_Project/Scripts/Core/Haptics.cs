using DragonRecipe.CameraRig;
using DragonRecipe.Flight;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 진동: 폰은 기기 진동, 패드는 럼블. 설정(<see cref="GameOptions.Vibration"/>)에서 끌 수 있다.
    /// 세기 0~1이 길이와 세기로 바뀐다.
    /// </summary>
    public static class Haptics
    {
        /// <summary>세기별 진동 길이 (초): 약한 것은 짧게, 센 것은 길게</summary>
        public const float MinSeconds = 0.03f, MaxSeconds = 0.28f;
        /// <summary>이보다 약한 진동은 내지 않는다</summary>
        public const float MinStrength = 0.05f;

        /// <summary>마지막으로 낸 진동 세기 (테스트·디버그용)</summary>
        public static float LastStrength { get; private set; }
        /// <summary>지금까지 낸 진동 횟수 (테스트·디버그용)</summary>
        public static int Count { get; private set; }

        public static float SecondsFor(float strength) => Mathf.Lerp(MinSeconds, MaxSeconds, Mathf.Clamp01(strength));

        /// <summary>피해량 → 진동 세기 (40 피해면 최대)</summary>
        public static float StrengthForDamage(float damage) => Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(damage / 40f));

        /// <summary>한 번 울린다. strength 0~1</summary>
        public static void Pulse(float strength)
        {
            strength = Mathf.Clamp01(strength);
            if (!GameOptions.Vibration || strength < MinStrength) return;
            LastStrength = strength;
            Count++;
            float seconds = SecondsFor(strength);
            HapticsRunner.Rumble(strength, seconds);
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidVibrate(seconds, strength);
#elif UNITY_IOS && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _vibrator;
        static AndroidJavaClass _effectClass;
        static bool _lookedUp;
        static int _sdk;

        static void AndroidVibrate(float seconds, float strength)
        {
            try
            {
                if (!_lookedUp)
                {
                    _lookedUp = true;
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                        _sdk = version.GetStatic<int>("SDK_INT");
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    if (_sdk >= 26) _effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                }
                if (_vibrator == null) return;
                long ms = (long)Mathf.Max(1f, seconds * 1000f);
                if (_effectClass != null)
                {
                    int amplitude = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(60f, 255f, strength)), 1, 255);
                    using (var effect = _effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude))
                        _vibrator.Call("vibrate", effect);
                }
                else
                {
                    _vibrator.Call("vibrate", ms);
                }
            }
            catch (System.Exception)
            {
                // 진동기가 없거나 권한이 없으면 조용히 넘어간다
                _vibrator = null;
            }
        }

        // Handheld.Vibrate를 코드에 두면 유니티가 VIBRATE 권한을 매니페스트에 넣는다
        static void KeepVibratePermission() => Handheld.Vibrate();
#endif
    }

    /// <summary>
    /// 비행 씬에서 진동을 낼 순간을 지켜본다: 벽·땅에 박음, 공격받음(피해), 소닉붐.
    /// 패드 럼블을 제때 끄는 일도 맡는다. 씬에 없으면 비행 씬이 열릴 때 스스로 생긴다.
    /// </summary>
    public class HapticsRunner : MonoBehaviour
    {
        [Tooltip("추락·충돌로 비행이 끝날 때")]
        public float crashStrength = 1f;
        [Tooltip("소닉붐(마지막 속도 단계)을 넘을 때")]
        public float sonicBoomStrength = 0.8f;
        [Tooltip("그 아래 속도 단계를 넘을 때")]
        public float speedTierStrength = 0.3f;

        static HapticsRunner _instance;
        static float _rumbleUntil;
        static float _rumble;

        DragonFlightController _dragon;
        SpeedJuice _juice;
        int _tierHits;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach();

        static void Attach()
        {
            if (FindAnyObjectByType<HapticsRunner>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session || !session.dragon) return;
            new GameObject("Haptics").AddComponent<HapticsRunner>()._dragon = session.dragon;
        }

        /// <summary>패드 럼블을 seconds 동안 켠다 (더 센 진동이 울리는 중이면 그대로 둔다)</summary>
        internal static void Rumble(float strength, float seconds)
        {
            var pad = Gamepad.current;
            if (pad == null) return;
            if (Time.unscaledTime < _rumbleUntil && strength < _rumble) return;
            _rumble = strength;
            _rumbleUntil = Time.unscaledTime + seconds;
            pad.SetMotorSpeeds(strength * 0.8f, strength);
        }

        static void StopRumble()
        {
            if (_rumbleUntil <= 0f) return;
            _rumbleUntil = 0f;
            _rumble = 0f;
            Gamepad.current?.SetMotorSpeeds(0f, 0f);
        }

        void Start()
        {
            _instance = this;
            if (!_dragon) return;
            _dragon.Damaged += OnDamaged;
            _dragon.Impacted += OnImpacted;
            _juice = FindAnyObjectByType<SpeedJuice>();
            if (_juice) _tierHits = _juice.TierHits;
        }

        void OnDestroy()
        {
            if (_dragon)
            {
                _dragon.Damaged -= OnDamaged;
                _dragon.Impacted -= OnImpacted;
            }
            if (_instance == this) StopRumble();
        }

        void OnDamaged(float damage)
        {
            if (damage > 0f) Haptics.Pulse(Haptics.StrengthForDamage(damage));
        }

        void OnImpacted(ImpactType type, Vector3 velocity)
        {
            if (type == ImpactType.Crashed) Haptics.Pulse(crashStrength);
        }

        void Update()
        {
            if (_rumbleUntil > 0f && Time.unscaledTime >= _rumbleUntil) StopRumble();
            if (!_juice || _juice.TierHits == _tierHits) return;
            // 속도 단계를 새로 넘음: 마지막 단계가 소닉붐
            _tierHits = _juice.TierHits;
            bool boom = _juice.CurrentTier >= _juice.tierSpeeds.Length;
            Haptics.Pulse(boom ? sonicBoomStrength : speedTierStrength);
        }
    }
}
