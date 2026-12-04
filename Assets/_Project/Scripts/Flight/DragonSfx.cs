using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 드래곤 날갯짓·이륙 효과음 (R-357). <see cref="DragonFlightController"/>가 스스로 붙인다.
    /// 어떤 소리를 낼지는 <see cref="DragonSfxRules"/>가 정한다.
    /// </summary>
    [RequireComponent(typeof(DragonFlightController))]
    public class DragonSfx : MonoBehaviour
    {
        DragonFlightController _c;
        float _lastFlapAt = float.NegativeInfinity;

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
