using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 드래곤 날갯짓·이륙 효과음과 속도별 바람 (R-357). <see cref="DragonFlightController"/>가 스스로 붙인다.
    /// 어떤 소리를 낼지는 <see cref="DragonSfxRules"/>가 정한다.
    /// 바람은 느림·중간·빠름 세 반복 소리를 날아가는 빠르기에 맞춰 섞는다. 날고 있지 않거나 물속이면 잦아든다.
    /// </summary>
    [RequireComponent(typeof(DragonFlightController))]
    public class DragonSfx : MonoBehaviour
    {
        DragonFlightController _c;
        float _lastFlapAt = float.NegativeInfinity;
        SfxLoop _windSlow, _windMid, _windFast;

        GrowthStage Stage => _c && _c.stage ? _c.stage.stage : GrowthStage.Hatchling;
        static float Jitter => Random.Range(-1f, 1f);

        void Awake() => _c = GetComponent<DragonFlightController>();

        void OnEnable()
        {
            if (!_c) _c = GetComponent<DragonFlightController>();
            _c.Flapped += OnFlapped;
            _c.HoverBeat += OnHoverBeat;
            _c.Launched += OnLaunched;
        }

        void OnDisable()
        {
            if (!_c) return;
            _c.Flapped -= OnFlapped;
            _c.HoverBeat -= OnHoverBeat;
            _c.Launched -= OnLaunched;
            if (_windSlow) _windSlow.Stop(0.1f);
            if (_windMid) _windMid.Stop(0.1f);
            if (_windFast) _windFast.Stop(0.1f);
        }

        void OnDestroy()
        {
            if (_windSlow) _windSlow.Release();
            if (_windMid) _windMid.Release();
            if (_windFast) _windFast.Release();
        }

        void Update()
        {
            if (!_c || GamePause.IsPaused) return;
            bool airborne = _c.IsFlying && !_c.IsUnderwater && _c.Model != null;
            if (!airborne)
            {
                // 착지·추락·물에 들어가면 바람이 잦아든다
                if (_windSlow) _windSlow.Stop(0.4f);
                if (_windMid) _windMid.Stop(0.4f);
                if (_windFast) _windFast.Stop(0.4f);
                return;
            }
            var (slow, mid, fast) = DragonSfxRules.WindMix(_c.Model.Velocity.magnitude);
            SetWind(ref _windSlow, DragonSfxRules.WindSlowClip, slow);
            SetWind(ref _windMid, DragonSfxRules.WindMidClip, mid);
            SetWind(ref _windFast, DragonSfxRules.WindFastClip, fast);
        }

        static void SetWind(ref SfxLoop loop, string clip, float volume)
        {
            if (volume <= 0.001f)
            {
                if (loop) loop.Stop(0.3f);
                return;
            }
            if (!loop) loop = Sfx.Loop(clip);
            if (loop) loop.Set(volume);
        }

        void OnFlapped(FlapOutcome outcome)
        {
            float since = Time.time - _lastFlapAt;
            _lastFlapAt = Time.time;
            if (_c.IsUnderwater) return; // 물속에선 날개를 접고 몸으로 찬다
            bool quick = DragonSfxRules.IsQuickFlap(since, _c.Model?.Params);
            Sfx.Play(DragonSfxRules.Flap(Stage, outcome, quick, Jitter));
        }

        void OnHoverBeat() => Sfx.Play(DragonSfxRules.HoverBeat(Stage, Jitter));

        void OnLaunched(LaunchPlan plan)
        {
            _lastFlapAt = Time.time; // 이륙 직후 첫 날갯짓이 "빠른 날갯짓"으로 잡히지 않게
            Sfx.Play(DragonSfxRules.Launch(Stage, plan.grade, Jitter));
        }
    }
}
