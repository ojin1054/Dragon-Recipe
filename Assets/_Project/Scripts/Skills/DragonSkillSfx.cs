using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Skills
{
    /// <summary>
    /// 볼트 기 모으기와 브레스 소리 (R-357). <see cref="DragonSkills"/>가 스스로 붙인다.
    /// 스킬 쪽 상태(모으는 중·모은 정도·브레스 중·맞은 자리)를 매 프레임 보고 소리를 켜고 끈다.
    /// 발사·명중 같은 한 번 소리는 <see cref="DragonSkills"/>가 직접 낸다.
    /// </summary>
    public class DragonSkillSfx : MonoBehaviour
    {
        public DragonSkills skills;

        /// <summary>마지막으로 맞은 뒤 이만큼 지나면 맞는 곳 소리를 끈다 (초)</summary>
        const float HitHold = 0.2f;

        SfxLoop _charge, _breath, _hit;
        bool _wasCharging, _full, _wasBreathing;

        void Update()
        {
            if (!skills) skills = GetComponent<DragonSkills>();
            if (!skills || GamePause.IsPaused) return;
            UpdateCharge();
            UpdateBreath();
        }

        void UpdateCharge()
        {
            bool charging = skills.IsCharging;
            if (charging)
            {
                if (!_wasCharging)
                {
                    Sfx.Play(DragonSfxRules.ChargeStart);
                    _full = false;
                }
                var cue = DragonSfxRules.ChargeLoop(skills.Charge01);
                if (!_charge) _charge = Sfx.Loop(cue.clip);
                if (_charge) _charge.Set(cue.volume, cue.pitch);
                if (!_full && skills.Charge01 >= 1f)
                {
                    _full = true;
                    Sfx.Play(DragonSfxRules.ChargeFull);
                }
            }
            else if (_wasCharging && _charge) _charge.Stop(0.08f); // 쏘면 발사 소리가 이어 받는다
            _wasCharging = charging;
        }

        void UpdateBreath()
        {
            bool breathing = skills.IsBreathing;
            if (breathing)
            {
                if (!_wasBreathing) Sfx.Play(DragonSfxRules.BreathStart);
                if (!_breath) _breath = Sfx.Loop(DragonSfxRules.BreathLoopClip);
                if (_breath) _breath.Set(DragonSfxRules.BreathLoopVolume);

                bool hitting = Time.time - skills.BreathHitTime <= HitHold;
                if (hitting)
                {
                    if (!_hit) _hit = Sfx.Loop(DragonSfxRules.BreathHitClip);
                    if (_hit)
                    {
                        _hit.At(skills.BreathHitPoint);
                        _hit.Set(DragonSfxRules.BreathHitVolume(skills.BreathHitStrength));
                    }
                }
                else if (_hit) _hit.Stop(0.25f);
            }
            else if (_wasBreathing)
            {
                // 끝 소리는 쓰지 않는다(R-357): 뿜는 소리를 빠르게 잦아들게
                if (_breath) _breath.Stop(0.2f);
                if (_hit) _hit.Stop(0.3f);
            }
            _wasBreathing = breathing;
        }

        void OnDisable()
        {
            if (_charge) _charge.Stop(0.05f);
            if (_breath) _breath.Stop(0.05f);
            if (_hit) _hit.Stop(0.05f);
            _wasCharging = _wasBreathing = false;
        }

        void OnDestroy()
        {
            if (_charge) _charge.Release();
            if (_breath) _breath.Release();
            if (_hit) _hit.Release();
        }
    }
}
