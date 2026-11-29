using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DragonRecipe.Core
{
    /// <summary>성능 단계 하나가 정하는 렌더링 값</summary>
    public struct QualityTier
    {
        /// <summary>화면 해상도 배율 (URP renderScale)</summary>
        public float renderScale;
        /// <summary>안티에일리어싱 샘플 수 (1 = 끔)</summary>
        public int msaa;
        /// <summary>그림자 거리 (0 = 그림자 끔)</summary>
        public float shadowDistance;
        /// <summary>모바일 목표 프레임</summary>
        public int frameRate;
    }

    /// <summary>
    /// 설정의 성능 단계(<see cref="GameOptions.Quality"/>)를 렌더링에 적용한다.
    /// 프로젝트의 품질 단계(Mobile / PC)가 쓰는 URP 에셋을 실행 중에 복제해 그 복제본만 고친다 (에셋 파일은 그대로).
    /// - 저사양: 해상도 80%, 안티에일리어싱·그림자 끔, 30프레임
    /// - 보통: 에셋에 정해 둔 값 그대로 (예전과 같음), 60프레임
    /// - 고사양: 해상도 100%, 안티에일리어싱 4x, 그림자 1.6배 멀리, 60프레임
    /// </summary>
    public static class GraphicsQuality
    {
        static UniversalRenderPipelineAsset _source, _copy;
        static RenderPipelineAsset _originalOverride;

        /// <summary>지금 쓰는 해상도 배율 (URP 에셋이 없으면 1)</summary>
        public static float CurrentRenderScale => _copy ? _copy.renderScale : 1f;
        /// <summary>지금 쓰는 그림자 거리 (URP 에셋이 없으면 0)</summary>
        public static float CurrentShadowDistance => _copy ? _copy.shadowDistance : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            GameOptions.Changed -= Apply;
            GameOptions.Changed += Apply;
            Application.quitting -= Restore;
            Application.quitting += Restore;
            Apply();
        }

        /// <summary>에셋에 정해 둔 값(보통)에서 단계별 값을 만든다 (순수 함수 → 테스트 가능)</summary>
        public static QualityTier TierFor(int quality, float baseScale, int baseMsaa, float baseShadow)
        {
            switch (quality)
            {
                case GameOptions.QualityLow:
                    return new QualityTier { renderScale = baseScale * 0.8f, msaa = 1, shadowDistance = 0f, frameRate = 30 };
                case GameOptions.QualityHigh:
                    return new QualityTier
                    {
                        renderScale = Mathf.Max(baseScale, 1f), msaa = Mathf.Max(baseMsaa, 4),
                        shadowDistance = baseShadow * 1.6f, frameRate = 60
                    };
                default:
                    return new QualityTier { renderScale = baseScale, msaa = baseMsaa, shadowDistance = baseShadow, frameRate = 60 };
            }
        }

        public static void Apply()
        {
            var tier = default(QualityTier);
            var rp = CopyOfCurrent();
            if (rp)
            {
                tier = TierFor(GameOptions.Quality, _source.renderScale, _source.msaaSampleCount, _source.shadowDistance);
                rp.renderScale = Mathf.Clamp(tier.renderScale, 0.1f, 2f);
                rp.msaaSampleCount = tier.msaa;
                rp.shadowDistance = tier.shadowDistance;
            }
            else
            {
                tier = TierFor(GameOptions.Quality, 1f, 1, 0f);
            }

            if (Application.isMobilePlatform)
            {
                Application.targetFrameRate = tier.frameRate;
                QualitySettings.vSyncCount = 0;
            }
        }

        /// <summary>지금 품질 단계의 URP 에셋 복제본 (처음 부를 때 만들어 끼운다)</summary>
        static UniversalRenderPipelineAsset CopyOfCurrent()
        {
            var current = GraphicsSettings.currentRenderPipeline;
            if (_copy && current == _copy) return _copy;
            var source = current as UniversalRenderPipelineAsset;
            if (!source) return null;
            _source = source;
            _originalOverride = QualitySettings.renderPipeline;
            _copy = Object.Instantiate(source);
            _copy.name = source.name + " (설정)";
            _copy.hideFlags = HideFlags.DontSave;
            QualitySettings.renderPipeline = _copy;
            return _copy;
        }

        /// <summary>에디터에서 플레이를 끝낼 때 원래 에셋으로 되돌린다 (프로젝트 설정에 복제본이 남지 않게)</summary>
        static void Restore()
        {
            if (!_copy) return;
            QualitySettings.renderPipeline = _originalOverride;
            Object.Destroy(_copy);
            _copy = null;
        }
    }
}
