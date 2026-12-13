using System;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 비행 한 판의 흐름: 둥지 대기 → 도움닫기(날갯짓 연타로 달리고, 도약 구간에서 웅크리기 버튼을 꾹 눌렀다가 떼면 도약)
    /// → 비행 → 착지/추락 → 결과.
    /// </summary>
    public class FlightSession : MonoBehaviour
    {
        public enum State
        {
            Ready,
            Flying,
            Ended
        }

        public DragonFlightController dragon;
        public DragonInput input;
        public SnatchZone snatchZone;
        public PreySpawner spawner;
        [Tooltip("이륙 지점 (둥지). 이 오브젝트의 앞 방향으로 달려 나간다")]
        public Transform nest;
        [Tooltip("절벽 끝 (도약 지점). 비우면 둥지 바로 앞이 도약 구간")]
        public Transform launchEdge;
        public HuntSettings hunt = new HuntSettings();

        public State Current { get; private set; } = State.Ready;
        public FlightResult Result { get; private set; } = new FlightResult();

        public event Action<State> StateChanged;
        /// <summary>화면 가운데 잠깐 뜨는 피드백 문구</summary>
        public event Action<string, Color> Feedback;
        /// <summary>발톱에 매단 먹이가 바뀜 (잡기 / 먹기 / 떨어뜨리기)</summary>
        public event Action CarryChanged;
        /// <summary>먹이를 잡음 (연속 사냥 횟수, 1 = 단독)</summary>
        public event Action<int> Caught;
        /// <summary>매달린 먹이가 버둥거림</summary>
        public event Action Struggled;
        /// <summary>너무 무거워 들어 올리지 못함 (동물 힘의 합이 한계를 넘음)</summary>
        public event Action<Prey> SnatchRefused;
        /// <summary>먹이를 낚아챔 (어떤 먹이인지. 가축 도둑질 판정 등에 쓴다)</summary>
        public event Action<Prey> Snatched;
        /// <summary>힘이 넘쳐 몸이 휘청임 (세기 0~1)</summary>
        public event Action<float> Overloaded;
        /// <summary>경험치를 얻음 (얻은 양, 크게 얻었는지: 아슬아슬한 사냥·스침·전투)</summary>
        public event Action<float, bool> XpGained;

        /// <summary>지금 이어지고 있는 연속 사냥 (0 = 없음)</summary>
        public int CurrentCombo { get; private set; }
        /// <summary>마지막으로 먹이를 잡은 시각 (Time.time)</summary>
        public float LastCatchTime { get; private set; } = -999f;

        float _nextStruggle;
        float _nextOverloadShake;

        /// <summary>드래곤의 힘 (버프 반영, 외골수 사냥이면 지금 들고 있는 마리 수에 따라 더 세다)</summary>
        public float DragonStrength => dragon && dragon.Model != null ? dragon.Model.Params.carryStrength * dragon.Model.CarryBonus : 0f;
        /// <summary>드래곤의 공격력</summary>
        public float DragonAttack => dragon && dragon.Stats != null ? dragon.Stats.attack : 0f;
        /// <summary>먹이 말고 따로 매단 무게 (들고 가는 네임드 몬스터, R-346)</summary>
        public float ExtraPayload { get; private set; }

        /// <summary>먹이 말고 따로 매단 무게를 바꾼다 (0 = 내려놓음)</summary>
        public void SetExtraPayload(float weight)
        {
            ExtraPayload = Mathf.Max(0f, weight);
            UpdatePayload();
        }

        /// <summary>
        /// 사냥 펫이 대신 잡은 먹이를 더한다 (R-346): 발톱에 매달리지 않고 창고로 간다. 연속 사냥·무게와 상관없다
        /// </summary>
        public void AddPetCatch(Prey prey)
        {
            if (Current != State.Flying || !prey || !prey.Data) return;
            Result.caught.Add(new CaughtFood
            {
                food = prey.Data,
                satiety = prey.Data.satiety * (prey.IsRare ? hunt.rareSatietyMultiplier : 1f) * prey.SizeScale,
                rare = prey.IsRare,
                combo = 1,
                byPet = true,
                nestId = DragonRecipe.Nests.NestLogic.SiteAt(prey.transform.position)?.id
            });
            spawner.OnCaught(prey);
            CarryChanged?.Invoke();
        }

        /// <summary>매단 동물 힘의 합</summary>
        public float CarriedStrength => dragon && dragon.Model != null ? dragon.Model.Payload : 0f;
        /// <summary>힘이 얼마나 넘치는지 0~1 (0 = 감당할 만함)</summary>
        public float OverloadAmount => HuntRules.Overload(CarriedStrength, DragonStrength, hunt);

        static readonly Color Info = new Color(0.85f, 0.95f, 1f);
        static readonly Color XpColor = new Color(1f, 0.85f, 0.35f);

        // 아슬아슬한 스침: 지형지물 가까이 들어왔다가 부딪히지 않고 빠져나가면 경험치
        static readonly Collider[] _near = new Collider[24];
        bool _nearInside;
        float _nearClosest;
        float _nearSpeed;
        float _nearReadyAt;

        void OnEnable()
        {
            if (dragon)
            {
                dragon.Impacted += OnImpacted;
            }
            if (snatchZone) snatchZone.Snatched += OnSnatched;
            DragonRecipe.Skills.SkillTargets.Defeated += OnEnemyDefeated;
        }

        void OnDisable()
        {
            if (dragon)
            {
                dragon.Impacted -= OnImpacted;
            }
            if (snatchZone) snatchZone.Snatched -= OnSnatched;
            DragonRecipe.Skills.SkillTargets.Defeated -= OnEnemyDefeated;
        }

        /// <summary>경험치를 번다. big = 크게 번 순간 (화면에 숫자가 잠깐 뜬다)</summary>
        public void AddXp(float amount, bool big)
        {
            if (amount <= 0f || Current != State.Flying) return;
            Result.xp += amount;
            XpGained?.Invoke(amount, big);
            if (big) Feedback?.Invoke($"+{amount:0}", XpColor);
        }

        void OnEnemyDefeated(Transform enemy)
        {
            if (Current != State.Flying) return;
            Result.kills++;
            AddXp(hunt.killXp, true);
        }

        /// <summary>
        /// 지형지물(나무·바위·절벽·성벽)을 아슬아슬하게 스쳐 지나갔는지 본다.
        /// 발밑의 땅과 움직이는 것(동물·유닛)은 치지 않는다.
        /// </summary>
        /// <summary>이번 비행에서 스침으로 번 경험치 (상한 nearMissXpPerFlight)</summary>
        float _nearXp;

        void UpdateNearMiss()
        {
            if (!dragon || !dragon.IsFlying || dragon.IsUnderwater) { _nearInside = false; return; }
            Vector3 pos = dragon.Model.Position;
            float body = dragon.collisionRadius * Mathf.Max(1f, dragon.transform.localScale.x);
            float reach = body + hunt.nearMissDistance;
            float closest = float.MaxValue;
            int n = Physics.OverlapSphereNonAlloc(pos, reach, _near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _near[i];
                if (!c || c.attachedRigidbody || c.transform.IsChildOf(dragon.transform)) continue;
                // ClosestPoint를 못 쓰는 것(지형, 볼록하지 않은 메시)은 대개 땅이다
                if (c is TerrainCollider || (c is MeshCollider mc && !mc.convex)) continue;
                if (c.GetComponentInParent<Prey>()) continue;
                Vector3 d = c.ClosestPoint(pos) - pos;
                float dist = d.magnitude;
                if (dist < 0.05f) continue;              // 안에 들어와 있음 (부딪힘은 따로 처리된다)
                if (d.y / dist < -0.6f) continue;        // 발밑: 땅이나 그 위를 넘어가는 중
                closest = Mathf.Min(closest, Mathf.Max(0f, dist - body));
            }

            if (closest <= hunt.nearMissDistance)
            {
                if (!_nearInside)
                {
                    _nearInside = true;
                    _nearClosest = closest;
                    _nearSpeed = 0f;
                }
                _nearClosest = Mathf.Min(_nearClosest, closest);
                _nearSpeed = Mathf.Max(_nearSpeed, dragon.Model.Velocity.magnitude);
                return;
            }
            if (!_nearInside) return;
            // 부딪히지 않고 빠져나왔다
            _nearInside = false;
            if (Time.time < _nearReadyAt) return;
            float xp = HuntRules.NearMissXp(_nearClosest, _nearSpeed, hunt);
            if (hunt.nearMissXpPerFlight > 0f) xp = Mathf.Min(xp, hunt.nearMissXpPerFlight - _nearXp);
            if (xp <= 0f) return;
            _nearXp += xp;
            _nearReadyAt = Time.time + hunt.nearMissCooldown;
            Result.nearMisses++;
            AddXp(xp, true);
        }

        void Start() => ResetFlight();

        void Update()
        {
            if (GamePause.IsPaused) return;

            switch (Current)
            {
                case State.Ready:
                    input?.ConsumeEat();
                    UpdateRunUp();
                    break;
                case State.Flying:
                    Result.airtime += Time.deltaTime;
                    Result.maxSpeed = Mathf.Max(Result.maxSpeed, dragon.Model.Velocity.magnitude);
                    if (CurrentCombo > 0 && Time.time - LastCatchTime > hunt.comboWindow) CurrentCombo = 0;
                    if (input && input.ConsumeEat()) EatInAir();
                    // 들판 착지 (업그레이드): 땅에 서 있는 동안은 둥지처럼 달려서 다시 난다
                    if (dragon.InField) UpdateRunUp();
                    if (spawner) spawner.TickRipen(Time.deltaTime);
                    UpdateStruggle();
                    UpdateOverload();
                    UpdateNearMiss();
                    break;
                case State.Ended:
                    input?.ConsumeFlap();
                    input?.ConsumeEat();
                    break;
            }
        }

        /// <summary>둥지로 돌아가 다음 비행 준비 (결과 화면의 "다시 날기" 버튼)</summary>
        public void ResetFlight()
        {
            Result = new FlightResult();
            ExtraPayload = 0f;
            _nearInside = false;
            _nearReadyAt = 0f;
            _nearXp = 0f;
            CurrentCombo = 0;
            LastCatchTime = -999f;
            if (snatchZone) snatchZone.Armed = false;
            if (nest) dragon.Park(nest.position, nest.eulerAngles.y, RunUpDistance());
            if (spawner) spawner.ResetAll();
            SetState(State.Ready);
            CarryChanged?.Invoke();
        }

        /// <summary>둥지에서 절벽 끝까지 (둥지 앞 방향 기준) 거리</summary>
        float RunUpDistance()
        {
            if (!nest || !launchEdge) return 0f;
            return Mathf.Max(0f, Vector3.Dot(launchEdge.position - nest.position, nest.forward));
        }

        /// <summary>날갯짓 연타 = 달리기, 도약 구간에서 웅크리기 버튼 누르기 = 웅크리기, 떼기 = 도약</summary>
        void UpdateRunUp()
        {
            var run = dragon.RunUp;
            if (run == null) return;
            if (run.Overran)
            {
                Launch(); // 떼지 못하고 절벽을 넘어감
                return;
            }

            var p = dragon.Model.Params;
            if (!input) return;
            if (!run.IsCrouching)
            {
                if (input.ConsumeFlap()) run.Tap(p);
                // 구간 밖에서 미리 누르고 있으면 구간에 들어서는 순간 웅크린다
                if (input.CrouchHeld) run.TryCrouch(p);
            }
            else
            {
                input.ConsumeFlap(); // 웅크린 뒤의 날갯짓은 무시
                if (!input.CrouchHeld) Launch(); // 웅크리기 버튼을 떼는 순간 도약
            }
        }

        void Launch()
        {
            if (dragon.InField)
            {
                dragon.Launch(); // 비행 중 다시 날기: 판은 그대로 이어진다
                return;
            }
            dragon.Launch();
            if (snatchZone) snatchZone.Armed = true;
            SetState(State.Flying);
        }

        void OnSnatched(Prey prey)
        {
            if (Current != State.Flying) return;

            bool rare = prey.IsRare;

            // 힘 겨루기: 동물 힘의 합이 한계를 넘으면 들어 올리지 못하고 놓친다
            float preyStrength = HuntRules.PreyStrength(prey.Data, rare, hunt);
            // 외골수 사냥: 이 동물까지 들었을 때의 마리 수로 힘을 본다
            float liftStrength = dragon.Model.Params.carryStrength * dragon.Model.Params.Tricks.CarryBonus(Result.CarriedCount + 1);
            if (!HuntRules.CanLift(CarriedStrength, preyStrength, liftStrength, hunt))
            {
                prey.Scatter(dragon.transform.position, 2.5f);
                dragon.Model.Jolt(0f, -hunt.refusedDip, 0f);
                SnatchRefused?.Invoke(prey);
                return;
            }

            // 연속 사냥: 짧은 간격으로 이어 잡을수록 포만도 배율이 붙는다
            CurrentCombo = Time.time - LastCatchTime <= hunt.comboWindow ? CurrentCombo + 1 : 1;
            LastCatchTime = Time.time;
            Result.maxCombo = Mathf.Max(Result.maxCombo, CurrentCombo);

            float satiety = prey.Data.satiety * (rare ? hunt.rareSatietyMultiplier : 1f)
                            * (prey.IsCooked ? Prey.CookedSatietyMultiplier : 1f) // 불 스킬로 익힌 먹이
                            * prey.SizeScale; // 살찐 사냥감 (업그레이드)
            // 경험치: 잡으면 얻고, 제 최고 속도에 가깝게 날며 낚아채면 크게 얻는다
            float catchXp = HuntRules.CatchXp(satiety, dragon.Model.Velocity.magnitude, dragon.Model.Params.maxSpeed, hunt, out bool daring);
            if (daring) Result.daringCatches++;

            Result.caught.Add(new CaughtFood
            {
                food = prey.Data,
                satiety = satiety,
                rare = rare,
                combo = CurrentCombo,
                nestId = DragonRecipe.Nests.NestLogic.SiteAt(prey.transform.position)?.id
            });
            spawner.OnCaught(prey);
            UpdatePayload();
            // 연속 사냥 보상: 스태미나가 차오르고 잠깐 속도가 붙어 다음 먹이로 이어 가기 쉬워진다
            if (CurrentCombo >= 2)
            {
                dragon.Model.Eat(HuntRules.ComboStamina(CurrentCombo, hunt));
                dragon.Model.Boost(HuntRules.ComboBoost(CurrentCombo, hunt), hunt.comboBoostTime);
            }
            Caught?.Invoke(CurrentCombo);
            Snatched?.Invoke(prey);
            CarryChanged?.Invoke();

            _nextStruggle = Time.time + hunt.struggleInterval;

            Feedback?.Invoke($"{prey.Data.displayName} 낚아챔", Info);
            AddXp(catchXp, daring);

            // 버둥거리는 먹이는 잡는 순간 걷어찬다. 공격력이 동물 힘 이상이면 제압해서 걷어차이지 않는다
            // 드래곤이 힘으로 압도하면 걷어차여도 덜 아프고, 충분히 세면 아예 걷어차이지 않는다
            if (prey.Data.struggles && HuntRules.Kicks(preyStrength, DragonAttack))
                dragon.ApplyDamage(hunt.kickDamage * HuntRules.StruggleFactor(preyStrength, DragonStrength, hunt));
        }

        void OnImpacted(ImpactType type, Vector3 velocity)
        {
            if (Current != State.Flying) return;

            if (snatchZone) snatchZone.Armed = false;
            Result.perfectFlapCount = dragon.Model.PerfectFlapCount;
            Result.reason = type == ImpactType.Landed
                ? FlightEndReason.Landed
                : dragon.transform.position.y < dragon.killY ? FlightEndReason.OutOfBounds : FlightEndReason.Crashed;
            if (Result.Injured) DropCarried();

            if (Result.Injured)
            {
                // 쓰러진 모습
                dragon.SetRestPose(Quaternion.Euler(0, dragon.Model.Yaw, 80f));
            }

            SetState(State.Ended);
            GameEvents.RaiseFlightEnded(Result);
        }

        /// <summary>마지막에 잡은 먹이를 공중에서 먹는다: 스태미나 회복, 대신 잠깐 조종이 굳는다</summary>
        public bool EatInAir()
        {
            if (Current != State.Flying || dragon.IsEating) return false;
            for (int i = Result.caught.Count - 1; i >= 0; i--)
            {
                var c = Result.caught[i];
                if (!c.InClaws) continue;
                c.eaten = true;
                Result.caught[i] = c;
                dragon.BeginEat(hunt.eatFreezeTime);
                dragon.Model.Eat(c.satiety * hunt.eatStaminaPerSatiety);
                UpdatePayload();
                CarryChanged?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>매단 먹이를 max 마리까지 마을에 준다 (먼저 잡은 것부터). 준 수를 돌려준다 (R-338)</summary>
        public int GiveCarried(int max, string foodId = null)
        {
            if (Current != State.Flying || max <= 0) return 0;
            int given = 0;
            for (int i = 0; i < Result.caught.Count && given < max; i++)
            {
                var c = Result.caught[i];
                if (!c.InClaws) continue;
                if (foodId != null && (!c.food || c.food.id != foodId)) continue; // 정해진 동물만 (R-379)
                c.given = true;
                Result.caught[i] = c;
                given++;
            }
            if (given == 0) return 0;
            UpdatePayload();
            CarryChanged?.Invoke();
            return given;
        }

        /// <summary>
        /// 종족 선물 (R-407): 발톱에 매단 희귀 동물을 모두 마을에 준다. 준 먹이를 into에 더하고 준 수를 돌려준다
        /// </summary>
        public int GiveRare(System.Collections.Generic.List<CaughtFood> into)
        {
            if (Current != State.Flying) return 0;
            int given = 0;
            for (int i = 0; i < Result.caught.Count; i++)
            {
                var c = Result.caught[i];
                if (!c.InClaws || !c.rare || !c.food) continue;
                c.given = true;
                Result.caught[i] = c;
                into?.Add(c);
                given++;
            }
            if (given == 0) return 0;
            UpdatePayload();
            CarryChanged?.Invoke();
            return given;
        }

        /// <summary>추락: 들고 있던 먹이 일부를 떨어뜨린다 (나중에 잡은 것부터)</summary>
        void DropCarried()
        {
            int drop = HuntRules.DropCount(Result.CarriedCount, hunt.crashDropFraction);
            for (int i = Result.caught.Count - 1; i >= 0 && drop > 0; i--)
            {
                var c = Result.caught[i];
                if (!c.InClaws) continue;
                c.dropped = true;
                Result.caught[i] = c;
                drop--;
            }
            UpdatePayload();
            CarryChanged?.Invoke();
        }

        void UpdatePayload()
        {
            if (dragon && dragon.Model != null)
            {
                dragon.Model.Payload = HuntRules.Payload(Result.caught, hunt) + ExtraPayload;
                dragon.Model.CarryBonus = dragon.Model.Params.Tricks.CarryBonus(Result.CarriedCount);
            }
        }

        /// <summary>버둥거리는 먹이를 매달고 있으면 가끔 몸이 홱 흔들린다</summary>
        void UpdateStruggle()
        {
            float strugglers = 0f;
            float attack = DragonAttack;
            float strength = DragonStrength;
            foreach (var c in Result.caught)
            {
                if (!c.InClaws || !c.food || !c.food.struggles) continue;
                // 공격력으로 제압한 동물은 약하게 버둥거린다
                // 그리고 드래곤이 힘으로 압도할수록 발버둥이 약해지다가, 충분히 세면 아무 효과도 없다
                float weight = HuntRules.CarryWeight(c, hunt);
                strugglers += (HuntRules.Kicks(weight, attack) ? 1f : hunt.subduedStruggle) * HuntRules.StruggleFactor(weight, strength, hunt);
            }
            if (strugglers <= 0.02f || Time.time < _nextStruggle) return;

            _nextStruggle = Time.time + hunt.struggleInterval * UnityEngine.Random.Range(0.7f, 1.3f);
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            float k = Mathf.Sqrt(strugglers);
            dragon.Model.Jolt(side * hunt.struggleBank * k, UnityEngine.Random.Range(-1f, 1f) * hunt.strugglePitch * k, hunt.struggleStamina * k);
            Struggled?.Invoke();
        }

        /// <summary>동물 힘의 합이 드래곤 힘을 넘으면 몸이 계속 휘청인다 (많이 넘칠수록 세고 잦게)</summary>
        void UpdateOverload()
        {
            float k = OverloadAmount;
            if (k <= 0f)
            {
                _nextOverloadShake = 0f;
                return;
            }
            if (_nextOverloadShake <= 0f) _nextOverloadShake = Time.time + hunt.overloadShakeInterval * 0.5f;
            if (Time.time < _nextOverloadShake) return;

            float power = Mathf.Lerp(0.3f, 1f, k);
            _nextOverloadShake = Time.time + hunt.overloadShakeInterval * Mathf.Lerp(1.6f, 0.6f, k) * UnityEngine.Random.Range(0.8f, 1.2f);
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            dragon.Model.Jolt(side * hunt.overloadShakeBank * power,
                UnityEngine.Random.Range(-1f, 0.3f) * hunt.overloadShakePitch * power, // 무게에 눌려 주로 아래로
                hunt.overloadShakeStamina * power);
            Overloaded?.Invoke(k);
        }

        void SetState(State s)
        {
            Current = s;
            StateChanged?.Invoke(s);
        }
    }
}
