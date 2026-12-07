using DragonRecipe.Core;
using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Care
{
    /// <summary>
    /// 둥지 드래곤 소리 (R-374). <see cref="NestDragonTouch"/>가 붙인다.
    /// - 평소엔 조용히 쉬는 숨이 반복되고, 쓰다듬으면 그르릉으로 넘어간다 (<see cref="DragonSfxRules.NestBreath"/>).
    /// - 먹이를 주면 먹는 소리 (<see cref="DragonCare.Fed"/>), 두 테이크를 번갈아.
    /// 소리 높이는 성장 단계를 따른다.
    /// </summary>
    [RequireComponent(typeof(NestDragonTouch))]
    public class NestDragonSfx : MonoBehaviour
    {
        NestDragonTouch _touch;
        SfxLoop _rest, _purr;
        int _chompTake;

        static GrowthStage Stage => DragonCare.State != null ? DragonCare.State.stage : GrowthStage.Hatchling;
        static float Jitter => Random.Range(-1f, 1f);

        void Awake() => _touch = GetComponent<NestDragonTouch>();

        void OnEnable() => DragonCare.Fed += OnFed;

        void OnDisable()
        {
            DragonCare.Fed -= OnFed;
            if (_rest) _rest.Stop(0.2f);
            if (_purr) _purr.Stop(0.2f);
        }

        void OnDestroy()
        {
            if (_rest) _rest.Release();
            if (_purr) _purr.Release();
        }

        void Update()
        {
            if (GamePause.IsPaused) return;
            var (rest, purr) = DragonSfxRules.NestBreath(_touch ? _touch.Joy : 0f);
            float pitch = DragonSfxRules.BodyPitch(Stage);
            SetLoop(ref _rest, DragonSfxRules.RestBreathClip, rest, pitch);
            SetLoop(ref _purr, DragonSfxRules.PurrClip, purr, pitch);
        }

        void SetLoop(ref SfxLoop loop, string clip, float volume, float pitch)
        {
            if (volume <= 0.001f)
            {
                if (loop) loop.Stop(0.3f);
                return;
            }
            if (!loop) loop = Sfx.Loop(clip);
            if (!loop) return;
            loop.At(transform.position);
            loop.Set(volume, pitch);
        }

        void OnFed(FeedOutcome o) => Sfx.Play(DragonSfxRules.Chomp(Stage, _chompTake++, Jitter), transform.position);
    }
}
