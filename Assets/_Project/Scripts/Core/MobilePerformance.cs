using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 모바일 화면 깜빡임 대책 (씬마다 스스로 적용).
    /// - 프레임: Android는 targetFrameRate를 안 정하면 30fps로 묶여 빠른 비행에서 뚝뚝 끊겨 보인다 → 60 (<see cref="GraphicsQuality"/>).
    /// - 깊이 정밀도: near 0.3 / far 1500 은 모바일 깊이 버퍼에서 먼 곳 면끼리 앞뒤가 뒤바뀌며 깜빡인다(z-fighting).
    ///   안개가 끝나는 거리 너머는 어차피 안 보이므로 far를 거기까지 줄이고 near를 조금 키운다.
    /// - 시야 거리: 설정(<see cref="GameOptions.ViewDistance"/>)에 따라 안개 거리와 far를 함께 늘이고 줄인다.
    /// </summary>
    public static class MobilePerformance
    {
        const float MinNear = 0.5f;
        const float FarPastFog = 50f;
        const float FallbackFar = 700f;

        // 씬에 놓인 안개 거리 (설정의 시야 거리 배율을 여기에 곱한다)
        static bool _linearFog;
        static float _fogStart, _fogEnd;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            // 목표 프레임(모바일 60, 저사양 30)은 GraphicsQuality가 성능 단계와 함께 정한다
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameOptions.Changed -= ApplyViewDistance;
            GameOptions.Changed += ApplyViewDistance;
            CaptureFog();
            ApplyViewDistance();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CaptureFog();
            ApplyViewDistance();
        }

        static void CaptureFog()
        {
            _linearFog = RenderSettings.fog && RenderSettings.fogMode == FogMode.Linear;
            _fogStart = RenderSettings.fogStartDistance;
            _fogEnd = RenderSettings.fogEndDistance;
        }

        /// <summary>시야 거리 설정: 안개가 걷히는 거리와 카메라가 그리는 거리를 함께 늘이고 줄인다</summary>
        static void ApplyViewDistance()
        {
            float k = GameOptions.ViewScale;
            if (_linearFog)
            {
                RenderSettings.fogStartDistance = _fogStart * k;
                RenderSettings.fogEndDistance = _fogEnd * k;
            }
            FitCameras(FarFor(_linearFog, _fogEnd, k));
        }

        /// <summary>카메라가 그릴 거리: 안개가 끝나는 거리 조금 너머 (너머는 어차피 안 보인다)</summary>
        public static float FarFor(bool linearFog, float sceneFogEnd, float viewScale)
            => (linearFog ? sceneFogEnd : FallbackFar) * viewScale + FarPastFog;

        static void FitCameras(float far)
        {
            foreach (var cam in Camera.allCameras)
            {
                if (cam.orthographic || cam.targetTexture) continue;
                cam.nearClipPlane = Mathf.Max(cam.nearClipPlane, MinNear);
                cam.farClipPlane = Mathf.Max(far, cam.nearClipPlane * 100f);
            }
        }
    }
}
