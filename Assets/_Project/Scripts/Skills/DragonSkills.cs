using System;
using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Skills
{
    /// <summary>
    /// 드래곤 속성 스킬 두 칸.
    /// - 구체: 청소년부터. 가장 많이 먹은 성질의 구체를 한 발씩 (R / 패드 RB / 화면 버튼). 성체도 그대로 이어 받는다.
    /// - 브레스: 성체만. 누르고 있는 동안 공통 물 브레스 (F / 패드 LB / 화면 버튼). 모습은 성체 속성(물·불·바람·얼음)을 따른다 (R-376).
    /// 둘 다 스태미나를 쓴다.
    /// 씬에 없으면 비행 씬이 열릴 때 드래곤에 스스로 붙는다.
    /// </summary>
    public class DragonSkills : MonoBehaviour
    {
        public FlightSession session;
        public DragonFlightController dragon;
        public SkillBook book = new SkillBook();

        [Header("구체 자동 조준")]
        [Tooltip("이 각도(도) 안의 먹이·적을 겨눈다")]
        public float aimAngle = 28f;
        public float aimRange = 70f;
        [Tooltip("겨눌 대상이 없을 때 앞보다 이만큼 아래로 쏜다 (도)")]
        public float freeAimDown = 8f;

        [Header("브레스")]
        [Tooltip("브레스가 범위 안을 맞히는 간격 (초)")]
        public float breathTick = 0.15f;
        [Tooltip("앞보다 이만큼 아래로 뿜는다 (도) — 땅 위 먹이를 맞히기 쉽게")]
        public float breathDown = 14f;
        [Tooltip("브레스 앞머리가 입에서 뻗어 나가는 속도 (m/s). 닿는 거리까지 이 속도로 빠르게 퍼진다")]
        public float breathFrontSpeed = 160f;
        [Tooltip("익힘·흩어짐이 무리 쪽으로 퍼지는 배율")]
        public float scatterSpread = 2.5f;

        /// <summary>구체 칸 스킬 (없으면 null)</summary>
        public SkillSpec Orb { get; private set; }
        /// <summary>브레스 칸 스킬 (성체가 아니면 null)</summary>
        public SkillSpec Breath { get; private set; }
        /// <summary>구체 충전 (구체가 없으면 null)</summary>
        public SkillCharges Charges { get; private set; }
        public bool IsBreathing { get; private set; }

        /// <summary>쓸 수 있는 스킬이 바뀜 (성장, 모습 결정, 먹은 성질 변화)</summary>
        public event Action SkillChanged;
        /// <summary>구체를 쐈거나 브레스를 뿜기 시작함</summary>
        public event Action<SkillSpec> Used;

        InputAction _orbAction;
        InputAction _breathAction;
        bool _pressed;
        float _tickTimer;
        BreathFx _water;
        struct WaterPulse
        {
            public SkillSpec spec;
            public Vector3 position, direction;
            public float remaining, speed, hitScale;
        }
        readonly List<WaterPulse> _pulses = new List<WaterPulse>(12);
        Transform _head;
        /// <summary>브레스를 뿜기 시작한 뒤 흐른 시간 (앞머리가 어디까지 뻗었는지)</summary>
        float _breathTime;

        /// <summary>모아 쏘기 (업그레이드): 구체를 누르고 있는 중</summary>
        public bool IsCharging { get; private set; }
        /// <summary>모은 정도 0~1</summary>
        public float Charge01 { get; private set; }
        float _chargeTime;
        /// <summary>모아 쏘기를 다 모으는 데 걸리는 기본 시간 (초)</summary>
        public const float ChargeFullTime = 1f;

        /// <summary>모아 쏘기: 모은 정도(0~1)에 따른 폭발 배율 (1 ~ 1 + bonus)</summary>
        public static float ChargeScale(float bonus, float charge01) => 1f + Mathf.Max(0f, bonus) * Mathf.Clamp01(charge01);

        /// <summary>거대 폭발을 다 배웠을 때의 모아 쏘기 보너스 (0.4 + 0.3). 이때 다 모으면 구체가 가장 크다</summary>
        public const float FullChargeBonus = 0.7f;
        /// <summary>다 배우고 끝까지 모은 구체 지름 배율 (R-348: 불 구체 1.2 m → 3.7 m, 해츨링 몸만 하다)</summary>
        public const float MaxChargeOrbSize = 3f;

        /// <summary>모아 쏘기: 모은 정도에 따른 구체 크기 배율 (1 ~ 3). 배운 만큼 최대 크기가 커진다 (1레벨만이면 약 2.1배)</summary>
        public static float ChargeSize(float bonus, float charge01) =>
            1f + (MaxChargeOrbSize - 1f) * Mathf.Clamp01(Mathf.Max(0f, bonus) / FullChargeBonus) * Mathf.Clamp01(charge01);

        /// <summary>커진 구체가 머리를 덮지 않게 입에서 앞으로 밀어내는 거리 (커진 반지름만큼)</summary>
        public static float ChargePushOut(float baseDiameter, float size) => Mathf.Max(0f, baseDiameter * (size - 1f) * 0.5f);

        /// <summary>모으는 동안 화면이 떠는 세기 (0~1): 모을수록, 커질수록 세다</summary>
        public static float ChargeRumble(float bonus, float charge01)
        {
            float grow = (ChargeSize(bonus, charge01) - 1f) / (MaxChargeOrbSize - 1f);
            return Mathf.Clamp01(0.15f + 0.85f * grow) * Mathf.Clamp01(charge01 * 4f);
        }

        /// <summary>쏘는 순간 반동 세기 (0~1): 다 모아 가장 크게 쏘면 1</summary>
        public static float ReleaseKick(float bonus, float charge01) =>
            Mathf.Clamp01((ChargeSize(bonus, charge01) - 1f) / (MaxChargeOrbSize - 1f));

        /// <summary>쏘는 반동 최대 크기 (카메라 흔들림 · 시야각 펀치)</summary>
        public const float ReleaseShake = 0.55f, ReleaseFov = 6f;

        CameraRig.SpeedJuice _juice;
        float _nextChargeBuzz;

        CameraRig.SpeedJuice Juice => _juice ? _juice : (_juice = FindAnyObjectByType<CameraRig.SpeedJuice>());

        /// <summary>브레스가 지금 닿아 있는 거리 (m). 뿜기 시작하면 0에서 빠르게 늘어 스킬 거리에서 멈춘다</summary>
        public float BreathReachNow { get; private set; }
        /// <summary>브레스가 마지막으로 무언가에 맞은 자리·세기·시각 (맞는 곳 소리용, R-357)</summary>
        public Vector3 BreathHitPoint { get; private set; }
        public float BreathHitStrength { get; private set; }
        public float BreathHitTime { get; private set; } = float.NegativeInfinity;
        readonly List<Transform> _hits = new List<Transform>();
        readonly List<Vector3> _aimPoints = new List<Vector3>();

        // ───────── 자동 부착 ─────────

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
            if (FindAnyObjectByType<DragonSkills>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session || !session.dragon) return;
            var s = session.dragon.gameObject.AddComponent<DragonSkills>();
            s.session = session;
            s.dragon = session.dragon;
        }

        // ───────── 수명 ─────────

        void Awake()
        {
            // 0번 칸은 키 설정 (기본: 왼쪽 클릭 볼트, 오른쪽 클릭 브레스)
            _orbAction = new InputAction("SkillOrb", InputActionType.Button);
            _orbAction.AddBinding(KeyBindings.DefaultPath(KeyBindings.Key.Bolt));
            _orbAction.AddBinding("<Gamepad>/rightShoulder");
            _orbAction.performed += ctx =>
            {
                if (!GamePause.IsPaused && !ClickOnUi(ctx.control)) _pressed = true;
            };
            _breathAction = new InputAction("SkillBreath", InputActionType.Button);
            _breathAction.AddBinding(KeyBindings.DefaultPath(KeyBindings.Key.Breath));
            _breathAction.AddBinding("<Gamepad>/leftShoulder");
            _unbindOrb = KeyBindings.Apply(_orbAction, 0, KeyBindings.Key.Bolt);
            _unbindBreath = KeyBindings.Apply(_breathAction, 0, KeyBindings.Key.Breath);
        }

        Action _unbindOrb, _unbindBreath;

        /// <summary>커서가 보이는 채로 HUD 버튼 위를 마우스로 누른 것 (스킬로 치지 않는다)</summary>
        static bool ClickOnUi(InputControl c)
        {
            if (c == null || !(c.device is Mouse) || Cursor.lockState == CursorLockMode.Locked) return false;
            var es = UnityEngine.EventSystems.EventSystem.current;
            return es && es.IsPointerOverGameObject();
        }

        /// <summary>브레스 버튼을 누르고 있는지 (마우스로 HUD 위를 누른 것은 빼고)</summary>
        bool BreathHeld => _breathAction.IsPressed() && !ClickOnUi(_breathAction.activeControl);

        void OnEnable()
        {
            _orbAction.Enable();
            _breathAction.Enable();
            DragonCare.StageChanged += OnStageChanged;
            DragonCare.Fed += OnFed;
        }

        void OnDisable()
        {
            _orbAction.Disable();
            _breathAction.Disable();
            _pressed = false;
            _pulses.Clear();
            DragonCare.StageChanged -= OnStageChanged;
            DragonCare.Fed -= OnFed;
            StopBreath();
        }

        void OnDestroy()
        {
            _unbindOrb?.Invoke();
            _unbindBreath?.Invoke();
            _orbAction.Dispose();
            _breathAction.Dispose();
        }

        void Start()
        {
            if (!session) session = FindAnyObjectByType<FlightSession>();
            if (!dragon && session) dragon = session.dragon;
            if (!dragon) dragon = GetComponent<DragonFlightController>();
            if (dragon) _head = dragon.transform.Find("Model/Head");
            if (session) session.StateChanged += OnStateChanged;
            // 종족 마을 주민·병사도 스킬을 맞게
            var tribes = Tribes.TribeWorld.Instance ? Tribes.TribeWorld.Instance : FindAnyObjectByType<Tribes.TribeWorld>();
            TribeSkillTarget.EnsureFor(tribes);
            if (!GetComponent<DragonSkillSfx>()) gameObject.AddComponent<DragonSkillSfx>().skills = this; // 기 모으기·브레스 소리 (R-357)
            Refresh();
        }

        void OnStateChanged(FlightSession.State s)
        {
            if (s != FlightSession.State.Flying) { StopBreath(); _pulses.Clear(); }
            if (s == FlightSession.State.Ready) Refresh(true);
        }

        void OnStageChanged(GrowthStage _) => Refresh();
        void OnFed(FeedOutcome _) => Refresh();

        /// <summary>돌봄 상태에서 지금 스킬을 다시 고른다. refill이면 구체 충전도 가득 채운다</summary>
        SkillSpec _orbSrc, _breathSrc;
        int _upgradeVersion = -1, _delicacy = -1;

        /// <summary>지금 걸린 별미 원소 (없으면 false). 입가 빛·스킬 버튼 고리가 쓴다 (R-407)</summary>
        public static bool Delicacy(out FoodTrait trait)
        {
            trait = FoodTrait.None;
            return DragonCare.IsLoaded && DelicacyLogic.Active(DragonCare.State, out trait);
        }

        public void Refresh(bool refill = false)
        {
            var state = DragonCare.IsLoaded ? DragonCare.State : null;
            var orbSrc = SkillRules.PickOrb(book, state);
            var breathSrc = SkillRules.PickBreath(book, state);
            // 업그레이드를 반영한 사본을 쓴다. 고른 스킬과 업그레이드가 그대로면 사본도 그대로 둔다
            SkillSpec orb = Orb, breath = Breath;
            int delicacy = DelicacyLogic.Active(state, out var dt) ? (int)dt : -1;
            if (orbSrc != _orbSrc || breathSrc != _breathSrc || DragonCare.UpgradeVersion != _upgradeVersion || delicacy != _delicacy)
            {
                var bonus = DragonCare.Upgrades;
                orb = DelicacyLogic.Apply(bonus.Apply(orbSrc), state); // 별미는 업그레이드 위에 얹는다 (R-407)
                breath = DelicacyLogic.Apply(bonus.Apply(breathSrc), state);
                _orbSrc = orbSrc;
                _breathSrc = breathSrc;
                _upgradeVersion = DragonCare.UpgradeVersion;
                _delicacy = delicacy;
            }
            if (orb == Orb && breath == Breath)
            {
                if (refill && orb != null) Charges = new SkillCharges(orb.maxCharges, orb.cooldown);
                return;
            }
            if (orb != Orb) Charges = orb != null ? new SkillCharges(orb.maxCharges, orb.cooldown) : null;
            Orb = orb;
            Breath = breath;
            StopBreath();
            SkillChanged?.Invoke();
        }

        bool CanAct =>
            session && session.Current == FlightSession.State.Flying && dragon && (dragon.IsFlying || dragon.GroundFighting) && !dragon.IsEating;

        void Update()
        {
            bool pressed = _pressed;
            _pressed = false;
            if (GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            Charges?.Tick(dt);
            AdvanceWater(dt);

            // 별미 (R-407): 나는 동안 입가에 그 원소의 기운이 감돈다
            if (dragon && session && session.Current == FlightSession.State.Flying && Delicacy(out var dish))
            {
                if (!_delicacyGlow) _delicacyGlow = DelicacyGlow.Create();
                _delicacyGlow.Tick(Mouth, AimForward, dish, Scale);
            }

            if (!CanAct)
            {
                StopBreath();
                IsCharging = false;
                Charge01 = 0f;
                return;
            }

            // 구체 (브레스를 뿜는 중에도 쏠 수 있다)
            float chargeBonus = DragonCare.IsLoaded ? DragonCare.Upgrades.chargeShot : 0f;
            if (Orb != null && chargeBonus > 0f)
            {
                // 모아 쏘기: 누르고 있는 동안 모으고, 떼는 순간 쏜다 (오래 모을수록 크게 터진다)
                if (pressed && !IsCharging && SkillRules.CanFireOrb(Orb, Charges, dragon.Model.Stamina))
                {
                    IsCharging = true;
                    _chargeTime = 0f;
                }
                if (IsCharging)
                {
                    float full = ChargeFullTime * Mathf.Max(0.1f, DragonCare.Upgrades.chargeTime);
                    _chargeTime += dt;
                    Charge01 = Mathf.Clamp01(_chargeTime / full);
                    ChargeGlow(Orb, chargeBonus);
                    ChargeShake(chargeBonus);
                    if (!_orbAction.IsPressed())
                    {
                        IsCharging = false;
                        if (SkillRules.CanFireOrb(Orb, Charges, dragon.Model.Stamina) && Charges.TryUse())
                        {
                            dragon.Model.Stamina -= Orb.staminaCost;
                            dragon.Model.Exert();
                            var shot = Orb;
                            float scale = ChargeScale(chargeBonus, Charge01);
                            float size = ChargeSize(chargeBonus, Charge01);
                            if (scale > 1.001f || size > 1.001f)
                            {
                                // 폭발 범위와 함께 구체 자체(보이는 크기·맞는 판정)도 커진다
                                shot = Orb.Clone();
                                shot.burstRadius *= scale;
                                shot.projectileSize *= size;
                            }
                            FireOrb(shot, ChargePushOut(Orb.BoltDiameter, size));
                            ReleaseShakeNow(chargeBonus);
                            Used?.Invoke(Orb);
                        }
                        Charge01 = 0f;
                    }
                }
            }
            else if (Orb != null && pressed && SkillRules.CanFireOrb(Orb, Charges, dragon.Model.Stamina) && Charges.TryUse())
            {
                dragon.Model.Stamina -= Orb.staminaCost;
                dragon.Model.Exert();
                FireOrb(Orb);
                Used?.Invoke(Orb);
            }

            // 브레스
            if (Breath != null && BreathHeld && SkillRules.CanBreathe(Breath, dragon.Model.Stamina, IsBreathing))
            {
                if (!IsBreathing)
                {
                    IsBreathing = true;
                    _tickTimer = 0f;
                    _breathTime = 0f;
                    Used?.Invoke(Breath);
                }
                dragon.Model.Stamina -= SkillRules.BreathDrain(Breath, dt, dragon.Model.Stamina);
                dragon.Model.Exert(); // 뿜는 동안은 스태미나가 차지 않는다
                Breathe(Breath, dt);
            }
            else StopBreath();
        }

        /// <summary>
        /// 모으는 동안 입 앞에 속성 기운이 모여든다 (<see cref="ChargeFx"/>, R-368). 모일 자리는 쏠 구체의 가운데(커진 만큼 앞)이고,
        /// 모일수록 그 크기에 가까워진다 (다 모이면 충격 고리가 퍼지고 하얗게 달아오른다)
        /// </summary>
        void ChargeGlow(SkillSpec s, float bonus)
        {
            float grow = ChargeSize(bonus, Charge01);
            var at = Mouth + AimForward * ChargePushOut(s.BoltDiameter, grow);
            if (!_chargeFx) _chargeFx = ChargeFx.Create();
            _chargeFx.Tick(at, AimForward, s.BoltDiameter * grow, Charge01, BoltBlast.ElementOf(s, book));
        }

        ChargeFx _chargeFx;
        DelicacyGlow _delicacyGlow;

        /// <summary>모으는 동안: 화면이 점점 세게 떨리고, 패드는 잘게 웅웅거린다</summary>
        void ChargeShake(float bonus)
        {
            float level = ChargeRumble(bonus, Charge01);
            var juice = Juice;
            if (juice) juice.Rumble(level);
            if (Time.time >= _nextChargeBuzz)
            {
                _nextChargeBuzz = Time.time + Mathf.Lerp(0.3f, 0.12f, Charge01);
                Haptics.Pulse(Mathf.Lerp(0.08f, 0.35f, level));
            }
        }

        /// <summary>쏘는 순간: 모은 만큼 화면이 툭 튀고 시야가 넓어졌다 돌아온다</summary>
        void ReleaseShakeNow(float bonus)
        {
            float kick = ReleaseKick(bonus, Charge01);
            if (kick <= 0.01f) return;
            var juice = Juice;
            if (juice) juice.Kick(ReleaseShake * kick, ReleaseFov * kick);
            Haptics.Pulse(Mathf.Lerp(0.3f, 1f, kick));
        }

        void StopBreath()
        {
            _water?.Stop();
            IsBreathing = false;
            BreathReachNow = 0f;
        }

        // ───────── 위치 ─────────

        float Scale => dragon ? dragon.transform.localScale.x : 1f;

        Vector3 Mouth
        {
            get
            {
                if (_head) return _head.TransformPoint(new Vector3(0f, -.045f, .66f));
                var t = dragon.transform;
                return t.position + t.forward * (1.3f * Scale) + t.up * (0.2f * Scale);
            }
        }

        /// <summary>쏘는 쪽: 둘러보기로 바라보는 방향 (돌리지 않았으면 몸 앞)</summary>
        Vector3 AimForward
        {
            get
            {
                if (!_freeLook) _freeLook = FreeLook.Of(dragon);
                return _freeLook ? _freeLook.Aim : dragon.transform.forward;
            }
        }

        FreeLook _freeLook;

        /// <summary>바라보는 방향보다 degrees만큼 아래</summary>
        Vector3 DownTilted(float degrees)
        {
            var fwd = AimForward;
            if (dragon && dragon.GroundFighting) degrees = Mathf.Min(degrees, 1.5f); // 땅에 서서 쏘면 거의 앞으로 (발밑을 치지 않게)
            var flatRight = Vector3.Cross(Vector3.up, fwd);
            if (flatRight.sqrMagnitude < 1e-4f) flatRight = dragon.transform.right;
            return Quaternion.AngleAxis(degrees, flatRight.normalized) * fwd;
        }

        PreySpawner Spawner => session ? session.spawner : null;

        // ───────── 구체 ─────────

        void FireOrb(SkillSpec s, float pushOut = 0f)
        {
            Vector3 fwd = AimForward;
            Vector3 from = Mouth + fwd * pushOut; // 모아 커진 구체는 그 반지름만큼 앞에서 나간다

            // 바라보는 쪽 먹이·적 중 가장 가운데 있는 것을 겨눈다
            _aimPoints.Clear();
            if (Spawner)
                foreach (var p in Spawner.All)
                    if (p && p.IsAvailable && !p.IsHeld) _aimPoints.Add(p.transform.position);
            foreach (var t in SkillTargets.All) t.CollectAimPoints(_aimPoints);
            int pick = SkillRules.PickAimTarget(from, fwd, _aimPoints, aimRange, aimAngle);

            // 구체는 드래곤보다 항상 빠르다: 쏘는 순간의 드래곤 속도 위에 구체 속도를 얹는다
            float speed = SkillRules.OrbSpeed(s.projectileSpeed, dragon.Model != null ? dragon.Model.Velocity.magnitude : 0f);
            Vector3 vel = pick >= 0
                ? SkillRules.LaunchVelocity(from, _aimPoints[pick], speed, s.gravity)
                : DownTilted(freeAimDown) * speed;

            BoltBlast.Muzzle(from, vel, s, book, dragon.Model != null ? dragon.Model.Velocity : Vector3.zero);
            Sfx.Play(DragonSfxRules.OrbShot(BoltBlast.ElementOf(s, book), pushOut > 0f ? Charge01 : 0f, UnityEngine.Random.Range(-1f, 1f)));
            DragonMorphs.Pulse(dragon, s.color); // 목 결정이 속성 색으로 번쩍인다
            var go = SkillFx.Bolt(from, vel, s, book);
            var orb = go.AddComponent<SkillOrb>();
            orb.Init(this, s, vel);
            // 추적 볼트 (업그레이드): 겨눈 대상이 있으면 그쪽으로 휘며 따라간다
            float homing = DragonCare.IsLoaded ? DragonCare.Upgrades.homingTurn : 0f;
            if (homing > 0f && pick >= 0) orb.Track(_aimPoints[pick], homing);

            // 불 별미: 양옆으로 한 갈래씩 더 나간다 (피해 절반, R-407)
            if (DragonCare.IsLoaded && DelicacyLogic.TripleBolt(DragonCare.State))
            {
                var side = DelicacyLogic.SideBolt(s);
                for (int k = -1; k <= 1; k += 2)
                {
                    var sv = DelicacyLogic.SideVelocity(vel, k);
                    var sgo = SkillFx.Bolt(from, sv, side, book);
                    sgo.AddComponent<SkillOrb>().Init(this, side, sv);
                }
            }

        }

        /// <summary>
        /// 추적 중인 대상의 지금 자리: 지난 자리(last)에서 within m 안의 겨눌 점 중 가장 가까운 것.
        /// 대상이 쓰러졌거나 너무 멀리 움직였으면 false (구체는 그대로 곧게 날아간다)
        /// </summary>
        internal bool TrackPoint(Vector3 last, float within, out Vector3 point)
        {
            _trackPoints.Clear();
            if (Spawner)
                foreach (var p in Spawner.All)
                    if (p && p.IsAvailable && !p.IsHeld) _trackPoints.Add(p.transform.position);
            foreach (var t in SkillTargets.All) t.CollectAimPoints(_trackPoints);
            point = last;
            float best = within * within;
            bool found = false;
            foreach (var p in _trackPoints)
            {
                float d = (p - last).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                point = p;
                found = true;
            }
            return found;
        }

        readonly List<Vector3> _trackPoints = new List<Vector3>();

        /// <summary>날아가는 구체(from→to)가 먹이·적·땅에 닿았는지</summary>
        /// <summary>구체 길 위 땅·나무 판정에 다시 쓰는 버퍼 (RaycastAll은 부를 때마다 배열을 새로 만든다)</summary>
        static readonly RaycastHit[] _rayHits = new RaycastHit[16];

        internal bool OrbCollides(SkillSpec s, Vector3 from, Vector3 to, out Vector3 point)
        {
            return StreamCollides(from, to, s.BoltDiameter * .5f, out point, out _);
        }

        bool StreamCollides(Vector3 from, Vector3 to, float r, out Vector3 point, out Vector3 normal)
        {
            point = to;
            // Targets without collision geometry supply a hit position only.
            normal = (from - to).normalized;
            float best = float.MaxValue;
            bool hit = false;

            foreach (var t in SkillTargets.All)
            {
                if (!t.ProjectileHit(from, to, r, out var p)) continue;
                float d = (p - from).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    point = p;
                    hit = true;
                }
            }
            if (Spawner)
            {
                foreach (var prey in Spawner.All)
                {
                    if (!prey || !prey.IsAvailable) continue;
                    var p = prey.transform.position;
                    float size = prey.Data ? Mathf.Max(prey.Data.bodySize.x, prey.Data.bodySize.z) * 0.5f * prey.transform.localScale.x : 0.6f;
                    if (SkillRules.SegmentDistance(from, to, p) > r + size + 0.3f) continue;
                    float d = (p - from).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        point = p;
                        hit = true;
                    }
                }
            }
            // 땅·나무·바위 (드래곤 자신은 빼고)
            var dir = to - from;
            float len = dir.magnitude;
            if (len > 1e-4f)
            {
                int n = Physics.RaycastNonAlloc(from, dir / len, _rayHits, len, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var h = _rayHits[i];
                    if (dragon && h.transform.IsChildOf(dragon.transform)) continue;
                    float d = (h.point - from).sqrMagnitude;
                    if (d <= best)
                    {
                        best = d;
                        point = h.point;
                        normal = h.normal;
                        hit = true;
                    }
                }
            }
            return hit;
        }

        /// <summary>구체가 터짐: 반경 안 먹이·적에게 효과</summary>
        internal void Burst(SkillSpec s, Vector3 at, Vector3 travelDir)
        {
            var area = SkillArea.Sphere(at, s.burstRadius);
            HitPrey(s, area, at);
            HitEnemies(s, area, travelDir, 1f);
            BoltBlast.Impact(at, travelDir, s, book);
            Sfx.Play(DragonSfxRules.OrbImpact(BoltBlast.ElementOf(s, book), UnityEngine.Random.Range(-1f, 1f)), at);
            // 땅에 원소 지대를 남긴다 (R-431): 불은 타오르는 땅, 얼음은 얼음송곳, 독은 독웅덩이, 물은 물웅덩이
            var kind = GroundZoneRules.KindOf(BoltBlast.ElementOf(s, book));
            Zones.Leave(kind, at, Vector3.zero, GroundZoneRules.BoltRadius(s.burstRadius), GroundZoneRules.Duration(kind, true),
                GroundZoneRules.TickDamage(kind, s.damage, true), s.damage * GroundZoneRules.SpikeDamage);
        }

        GroundZones _zones;
        /// <summary>땅에 남은 원소 지대 (R-431)</summary>
        public GroundZones Zones
        {
            get
            {
                if (_zones) return _zones;
                _zones = GetComponent<GroundZones>();
                if (!_zones) _zones = gameObject.AddComponent<GroundZones>();
                _zones.Init(this);
                return _zones;
            }
        }

        /// <summary>원소 지대의 효과 한 번: 안에 있는 적에게 hit, 먹이는 hold초 멈추거나(얼음·독) 놀라 흩어진다(불)</summary>
        internal void ZoneHit(SkillArea area, SkillHit hit, Vector3 from, float preyHold, bool scatter, SkillEffect preyMark = SkillEffect.Stun)
        {
            hit.weak = DragonCare.IsLoaded ? DragonCare.Upgrades.weakPoint : 0f;
            foreach (var t in SkillTargets.All)
            {
                _hits.Clear();
                t.ApplySkill(area, hit, _hits);
                foreach (var h in _hits)
                {
                    if (hit.stun > 0f) SkillFx.Mark(h, SkillEffect.Stun, hit.stun);
                    if (hit.burn > 0f) SkillFx.Mark(h, SkillEffect.Burn, hit.burn);
                    if (hit.slow > 0f) SkillFx.Mark(h, SkillEffect.Slow, hit.slow);
                }
            }
            if (!Spawner || (preyHold <= 0f && !scatter)) return;
            foreach (var prey in Spawner.All)
            {
                if (!prey || !prey.IsAvailable || !area.Contains(prey.transform.position, 0.6f)) continue;
                if (preyHold > 0f)
                {
                    prey.Hold(preyHold);
                    SkillFx.Mark(prey.transform, preyMark, preyHold);
                }
                else prey.Scatter(from, 2f);
            }
        }

        // ───────── 브레스 ─────────

        void Breathe(SkillSpec s, float dt)
        {
            Vector3 origin = Mouth;
            Vector3 dir = DownTilted(breathDown);
            float speed = Mathf.Max(1f, breathFrontSpeed + dragon.Model.Speed);
            _breathTime += dt;
            BreathReachNow = Mathf.Min(s.range, speed * _breathTime);
            var element = BreathElements.Of(DragonCare.IsLoaded ? SkillLearning.BreathForm(DragonCare.State) : DragonForm.None); // 드레이크는 정해진 속성 (R-405)
            if (_water == null || _water.Element != element)
            {
                _water?.Dispose();
                _water = new BreathFx(transform, element);
            }
            float visibleRange = s.range;
            int count = Physics.RaycastNonAlloc(origin, dir, _rayHits, s.range, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!_rayHits[i].transform.IsChildOf(dragon.transform))
                    visibleRange = Mathf.Min(visibleRange, _rayHits[i].distance);
            _water.Emit(origin, dir, speed, visibleRange, s.range, s.width, s.color, dt);

            _tickTimer -= dt;
            float interval = Mathf.Max(.03f, breathTick);
            while (_tickTimer <= 0f)
            {
                _tickTimer += interval;
                _pulses.Add(new WaterPulse { spec = s, position = origin, direction = dir,
                    remaining = s.range, speed = speed, hitScale = interval });
            }
        }

        void AdvanceWater(float dt)
        {
            for (int i = _pulses.Count - 1; i >= 0; i--)
            {
                var pulse = _pulses[i];
                float step = Mathf.Min(pulse.remaining, pulse.speed * dt);
                Vector3 next = pulse.position + pulse.direction * step;
                float traveled = pulse.spec.range - pulse.remaining;
                float fraction = (traveled + step * .5f) / pulse.spec.range;
                float radius = SkillRules.WaterRadius(pulse.spec.width, fraction);
                // 판정은 보이는 물줄기보다 끝으로 갈수록 넓게 (R-369)
                float hitRadius = SkillRules.WaterHitRadius(pulse.spec.width, fraction);
                if (StreamCollides(pulse.position, next, hitRadius, out Vector3 contact, out Vector3 normal))
                {
                    float along = Mathf.Clamp(Vector3.Dot(contact - pulse.position, pulse.direction), 0f, step);
                    float strength = SkillRules.WaterStrength((traveled + along) / pulse.spec.range);
                    // 비스듬히 땅에 꽂히면 물보라가 앞으로 길게 퍼지는 자리까지 맞는다
                    float reach = SkillRules.WaterFootprint(contact, pulse.direction, normal, hitRadius, out Vector3 center);
                    var area = SkillArea.Sphere(center, reach);
                    HitPrey(pulse.spec, area, contact, strength);
                    HitEnemies(pulse.spec, area, pulse.direction, pulse.hitScale, strength);
                    _water.Splash(contact, normal, pulse.direction, hitRadius, strength, pulse.spec.color);
                    // 땅에 원소 지대를 남긴다 (R-431). 끝자락의 약한 물줄기는 남기지 않는다
                    if (strength > 0.35f)
                    {
                        var kind = GroundZoneRules.KindOf(_water.Element);
                        Zones.Leave(kind, contact, normal, GroundZoneRules.BreathRadius(hitRadius), GroundZoneRules.Duration(kind, false),
                            GroundZoneRules.TickDamage(kind, pulse.spec.damage, false), pulse.spec.damage * GroundZoneRules.SpikeDamage * 0.5f,
                            stroke: true); // 브레스는 지나간 자리를 따라 한 줄로 이어 긋는다
                    }
                    BreathHitPoint = contact;
                    BreathHitStrength = strength;
                    BreathHitTime = Time.time;
                    _pulses.RemoveAt(i);
                    continue;
                }
                // The swept interval also reaches effects without a solid collider (e.g. arrows).
                var swept = SkillArea.Of(pulse.spec, pulse.position, pulse.direction).WithRange(step);
                swept.width = hitRadius;
                if ((pulse.spec.enemyEffects & SkillEffect.ClearArrows) != 0)
                {
                    var arrowsOnly = new SkillHit { clearArrows = true };
                    foreach (var target in SkillTargets.All)
                    {
                        _hits.Clear();
                        target.ApplySkill(swept, arrowsOnly, _hits);
                    }
                }
                pulse.remaining -= step;
                pulse.position = next;
                if (pulse.remaining <= 0f) _pulses.RemoveAt(i);
                else _pulses[i] = pulse;
            }
        }

        // ───────── 효과 적용 ─────────

        void HitPrey(SkillSpec s, SkillArea area, Vector3 from, float strength = 1f)
        {
            if (!Spawner) return;
            var e = s.preyEffects;
            float hold = SkillRules.PreyHold(s) * strength;
            bool scatter = (e & SkillEffect.Scatter) != 0;
            // 흩어짐은 범위보다 넓게 (무리 전체가 놀라 달아난다)
            var wide = SkillArea.Sphere(area.Center, area.Radius * scatterSpread);

            foreach (var prey in Spawner.All)
            {
                if (!prey || !prey.IsAvailable) continue;
                var p = prey.transform.position;
                if (area.Contains(p, 0.6f))
                {
                    if ((e & SkillEffect.Cook) != 0) prey.Cook();
                    if (hold > 0f)
                    {
                        prey.Hold(hold);
                        SkillFx.Mark(prey.transform, HoldMark(e), hold);
                    }
                    else if (scatter) prey.Scatter(from, s.effectDuration);
                }
                else if (scatter && hold <= 0f && wide.Contains(p))
                    prey.Scatter(from, s.effectDuration);
            }
        }

        static SkillEffect HoldMark(SkillEffect e) =>
            (e & SkillEffect.Sleep) != 0 ? SkillEffect.Sleep : (e & SkillEffect.Bind) != 0 ? SkillEffect.Bind : SkillEffect.Stun;

        void HitEnemies(SkillSpec s, SkillArea area, Vector3 pushDir, float scale, float strength = 1f)
        {
            var hit = SkillRules.EnemyHit(s, pushDir, scale * strength);
            hit.push *= strength;
            hit.weak = DragonCare.IsLoaded ? DragonCare.Upgrades.weakPoint : 0f; // 약점 공격 (업그레이드)
            foreach (var t in SkillTargets.All)
            {
                _hits.Clear();
                t.ApplySkill(area, hit, _hits);
                foreach (var h in _hits)
                {
                    if (hit.stun > 0f) SkillFx.Mark(h, SkillEffect.Stun, hit.stun);
                    if (hit.sleep > 0f) SkillFx.Mark(h, SkillEffect.Sleep, hit.sleep);
                    if (hit.burn > 0f) SkillFx.Mark(h, SkillEffect.Burn, hit.burn);
                    if (hit.slow > 0f) SkillFx.Mark(h, SkillEffect.Slow, hit.slow);
                }
            }
        }
    }

    /// <summary>날아가는 구체 하나</summary>
    public class SkillOrb : MonoBehaviour
    {
        DragonSkills _owner;
        SkillSpec _spec;
        Vector3 _vel;
        float _age;
        // 추적 볼트: 따라가는 대상의 마지막 자리와 휘는 힘 (도/초). 놓치면 다시 따라가지 않는다
        Vector3 _target;
        float _turn;
        bool _tracking;

        public void Init(DragonSkills owner, SkillSpec spec, Vector3 velocity)
        {
            _owner = owner;
            _spec = spec;
            _vel = velocity;
        }

        /// <summary>대상을 따라 휜다 (turnDeg = 초당 도). 휘는 힘보다 대상이 빨리 틀면 빗나간다</summary>
        public void Track(Vector3 target, float turnDeg)
        {
            _target = target;
            _turn = turnDeg;
            _tracking = turnDeg > 0f;
        }

        /// <summary>대상 자리를 새로 읽고 그쪽으로 휜다. 지나쳤거나 크게 벗어나면 놓친다</summary>
        void Home(Vector3 from, float dt)
        {
            // 한 프레임에 대상이 움직일 수 있는 만큼만 찾는다 (다른 대상으로 갈아타지 않게)
            if (!_owner.TrackPoint(_target, 6f + _vel.magnitude * dt, out var p))
            {
                _tracking = false;
                return;
            }
            _target = p;
            if (SkillRules.HomingLost(_vel, from, _target, SkillRules.HomingLostAngle))
            {
                _tracking = false;
                return;
            }
            _vel = SkillRules.HomingSteer(_vel, from, _target, _turn, dt);
        }

        void Update()
        {
            if (GamePause.IsPaused) return;
            if (!_owner || _spec == null)
            {
                Destroy(gameObject);
                return;
            }
            float dt = Time.deltaTime;
            _age += dt;
            Vector3 from = transform.position;
            if (_tracking) Home(from, dt); // 따라가는 동안은 떨어지지 않는다
            else _vel += Vector3.down * (_spec.gravity * dt);
            Vector3 to = from + _vel * dt;

            if (_owner.OrbCollides(_spec, from, to, out var point))
            {
                _owner.Burst(_spec, point, _vel);
                Destroy(gameObject);
                return;
            }
            if (_age >= _spec.lifetime)
            {
                // 아무것도 못 맞히고 사그라든다
                SkillFx.Puff(to, Vector3.zero, _spec.BoltDiameter, _spec.BoltDiameter * 1.5f, 0.2f, _spec.color);
                Destroy(gameObject);
                return;
            }
            transform.position = to;
            if (_vel.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(_vel);
        }
    }
}
