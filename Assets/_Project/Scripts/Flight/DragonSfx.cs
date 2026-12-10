using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 드래곤 날갯짓·이륙 효과음과 속도별 바람 (R-357). <see cref="DragonFlightController"/>가 스스로 붙인다.
    /// 어떤 소리를 낼지는 <see cref="DragonSfxRules"/>가 정한다.
    /// 바람은 느림·중간·빠름 세 반복 소리를 날아가는 빠르기에 맞춰 섞는다. 날고 있지 않거나 물속이면 잦아든다.
    /// 부딪힘(R-371), 이륙 돌풍·도움닫기 발소리·피격·낚아채기·공중에서 먹기(R-374)도 여기서 낸다.
    /// </summary>
    [RequireComponent(typeof(DragonFlightController))]
    public class DragonSfx : MonoBehaviour
    {
        DragonFlightController _c;
        float _lastFlapAt = float.NegativeInfinity;
        SfxLoop _windSlow, _windMid, _windFast;
        int _impactTake;
        /// <summary>물·용암에 가라앉는 중: 그 끝(비행 종료)은 부딪힘이 아니라 소리 없이 끝난다</summary>
        bool _sinking;
        FlightSession _session;
        float _lastStepAt;
        int _stepTake;
        int _beat;
        float _pendingStepAt = float.PositiveInfinity;
        float _pendingRun01;
        bool _wasCrouching, _wasEating;
        int _chompTake;

        GrowthStage Stage => _c && _c.stage ? _c.stage.stage : GrowthStage.Hatchling;
        static float Jitter => Random.Range(-1f, 1f);

        void Awake() => _c = GetComponent<DragonFlightController>();

        void OnEnable()
        {
            if (!_c) _c = GetComponent<DragonFlightController>();
            _c.Flapped += OnFlapped;
            _c.HoverBeat += OnHoverBeat;
            _c.Launched += OnLaunched;
            _c.TouchedGround += OnTouchedGround;
            _c.Impacted += OnImpacted;
            _c.SinkStarted += OnSinkStarted;
            _c.Trick += OnTrick;
            HookSession();
        }

        /// <summary>낚아채기 소리는 비행 세션 이벤트에서 온다 (이 드래곤의 세션만)</summary>
        void HookSession()
        {
            if (_session) return;
            foreach (var s in FindObjectsByType<FlightSession>(FindObjectsSortMode.None))
                if (s.dragon == _c) { _session = s; break; }
            if (!_session) return;
            _session.Caught += OnCaught;
            _session.SnatchRefused += OnSnatchRefused;
        }

        void UnhookSession()
        {
            if (!_session) return;
            _session.Caught -= OnCaught;
            _session.SnatchRefused -= OnSnatchRefused;
            _session = null;
        }

        void OnDisable()
        {
            if (!_c) return;
            _c.Flapped -= OnFlapped;
            _c.HoverBeat -= OnHoverBeat;
            _c.Launched -= OnLaunched;
            _c.TouchedGround -= OnTouchedGround;
            _c.Impacted -= OnImpacted;
            _c.SinkStarted -= OnSinkStarted;
            _c.Trick -= OnTrick;
            UnhookSession();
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
            UpdateRunUp();
            bool eating = _c.IsEating;
            if (eating && !_wasEating) Sfx.Play(DragonSfxRules.Chomp(Stage, _chompTake++, Jitter), transform.position);
            _wasEating = eating;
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
            float duck = DragonSfxRules.WindDuck(Time.time - _duckAt);
            SetWind(ref _windSlow, DragonSfxRules.WindSlowClip, slow * duck);
            SetWind(ref _windMid, DragonSfxRules.WindMidClip, mid * duck);
            SetWind(ref _windFast, DragonSfxRules.WindFastClip, fast * duck);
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

        // ───────── 부딪힘 (R-371) ─────────

        /// <summary>
        /// 날다가 땅에 닿음 (스침·튕겨 오르기 포함): 쿵. 크기는 각도와 받은 피해 중 센 쪽,
        /// 세게 박히면 쾅을 얹는다 (R-384). 이 충격으로 쓰러지면 쾅은 <see cref="OnImpacted"/>가 낸다
        /// </summary>
        void OnTouchedGround(Vector3 point, Vector3 normal, float strength)
        {
            var m = _c.Model;
            float impact = DragonSfxRules.GroundImpact(strength, _c.LastGroundImpactDamage, m != null ? m.Params.maxHealth : 0f);
            Sfx.Play(DragonSfxRules.GroundHit(Stage, impact, _impactTake++, Jitter), point);
            if (m != null && m.IsDead) return;
            var slam = DragonSfxRules.GroundSlam(Stage, impact, _impactTake, Jitter);
            if (slam.IsEmpty) return;
            Sfx.Play(slam); // 쾅은 화면 어디서든 같은 크기로
            DuckWind();
        }

        /// <summary>쾅이 바람에 묻히지 않게 잠깐 바람을 줄인다 (<see cref="DragonSfxRules.WindDuck"/>)</summary>
        void DuckWind()
        {
            _duckAt = Time.time;
            if (_windSlow) _windSlow.Stop(0.08f);
            if (_windMid) _windMid.Stop(0.08f);
            if (_windFast) _windFast.Stop(0.08f);
        }

        float _duckAt = float.NegativeInfinity;

        /// <summary>
        /// 벽·나무에 박거나 쓰러져 비행이 끝남: 쾅 (R-383). 쓰러지는 울음은 뺐다 (R-394). 바람을 바로 줄여 쾅이 묻히지 않게 (R-384). 안전 착지, 물·용암에 가라앉아 끝남은 소리 없음
        /// </summary>
        void OnImpacted(ImpactType type, Vector3 velocity)
        {
            bool sank = _sinking;
            _sinking = false;
            if (type != ImpactType.Crashed || sank) return;
            DuckWind();
            Sfx.Play(DragonSfxRules.Crash(Stage, _impactTake++, Jitter)); // 화면 어디서든 같은 크기로 (R-384)
        }

        void OnSinkStarted() => _sinking = true;

        // ───────── 1차 드래곤 소리 (R-374) ─────────

        /// <summary>도움닫기: 보폭마다 발소리, 웅크리기 시작에 발톱 소리</summary>
        void UpdateRunUp()
        {
            var run = _c.RunUp;
            if (run == null || !run.Started || _c.IsFlying && !_c.InField)
            {
                _lastStepAt = 0f;
                _beat = 0;
                _pendingStepAt = float.PositiveInfinity;
                _wasCrouching = false;
                return;
            }
            if (run.IsCrouching && !_wasCrouching) Sfx.Play(DragonSfxRules.Crouch(Stage, Jitter), transform.position);
            _wasCrouching = run.IsCrouching;
            if (run.Distance < _lastStepAt)
            {
                _lastStepAt = 0f; // 새로 달리기 시작
                _beat = 0;
            }
            float run01 = _c.Model != null ? run.PowerFraction(_c.Model.Params) : 0.5f;
            // 네 발 달리기 (R-401): 반 바퀴마다 짝의 첫 발, 조금 뒤 둘째 발 → 뒷발 "타닥", 앞발 "타닥"
            float half = DragonSfxRules.GallopLength * 0.5f * Mathf.Max(0.3f, transform.localScale.x);
            if (Time.time >= _pendingStepAt) PlayStep(_pendingRun01);
            if (run.Distance - _lastStepAt >= half)
            {
                _lastStepAt = run.Distance;
                if (_pendingStepAt < float.PositiveInfinity) PlayStep(_pendingRun01); // 앞 짝의 둘째 발이 남았으면 먼저
                if (_beat % 2 == 1) _beat++;
                PlayStep(run01);
                _pendingStepAt = Time.time + DragonSfxRules.PairGap(run01);
                _pendingRun01 = run01;
            }
        }

        void PlayStep(float run01)
        {
            _pendingStepAt = float.PositiveInfinity;
            Sfx.Play(DragonSfxRules.Footstep(Stage, run01, _stepTake++, Jitter, _beat), transform.position);
            _beat = (_beat + 1) % DragonSfxRules.GallopBeats;
        }

        void OnTrick(FlightTrick trick)
        {
            if (trick == FlightTrick.SecondWind) Sfx.Play(DragonSfxRules.SecondWindGust(Stage, Jitter));
        }

        void OnCaught(int combo) => Sfx.Play(DragonSfxRules.Grab(Stage, combo, Jitter), transform.position);

        void OnSnatchRefused(DragonRecipe.Food.Prey prey) => Sfx.Play(DragonSfxRules.GrabRefused(Stage, Jitter), transform.position);

        void OnLaunched(LaunchPlan plan)
        {
            _sinking = false;
            _lastFlapAt = Time.time; // 이륙 직후 첫 날갯짓이 "빠른 날갯짓"으로 잡히지 않게
            Sfx.Play(DragonSfxRules.Launch(Stage, plan.grade, Jitter));
            Sfx.Play(DragonSfxRules.LaunchGust(Stage, plan.grade, Jitter));
        }
    }
}
