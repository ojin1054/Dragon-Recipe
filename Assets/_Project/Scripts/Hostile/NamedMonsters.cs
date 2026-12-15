using System.Collections;
using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Nests;
using DragonRecipe.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Hostile
{
    /// <summary>
    /// 네임드 몬스터 (R-346, R-349): 둥지 구역마다 하나씩, 둥지에서 멀리 떨어진 서식지(NamedLair)에 산다.
    /// 평소에는 거처 안에 숨어 보이지 않는다 (R-410). 지도 표시가 없어 수상한 거처를 찾아 가까이 낮게 다가가거나 거처를 공격해야
    /// 흙먼지를 일으키며 튀어나와 덤빈다 (해츨링은 상대하지 않는다: 쫓지도, 맞지도 않는다). 드래곤이 가까이 오면 거처에서 가끔 흙먼지가 인다.
    /// 싸움이 끝나 거처로 돌아가면 다시 숨는다.
    /// - 날짐승: 드래곤과 맞먹는 빠르기로 공격 비행을 한다 (에이스 컴뱃처럼). 앞을 겨누고 정면으로 달려들며 탄을 쏘고,
    ///   스쳐 지나가면 급선회해 빠졌다가 다시 붙는다. 드래곤이 꼬리를 물면 좌우로 흔들며 떨쳐 내려 한다.
    /// - 땅짐승: 서식지 둘레를 달리며 하늘의 드래곤에게 탄을 쏘고, 낮게 오면 뛰어올라 문다.
    /// - 탄은 드래곤을 따라 휘지만 휘는 힘에 한계가 있어 크게 틀면 빗나간다. 강함 단계(먼 구역일수록 높다)마다 빠르기·탄·연사가 오른다.
    /// - 체력이 다하면 땅에 널브러지고, 머리 위로 별이 돌며 스스로 깨어나지 않는다.
    /// - 기절한 녀석에게 몸이 닿으면 낚아챈다. 드래곤 힘이 (지금 든 것 + 네임드 무게) 이상이어야 들린다.
    /// - 들고 가는 동안 가끔 버둥거리고, 힘이 빠듯할수록 잘 풀려난다. 풀려나면 체력이 조금 남은 채 땅에 내려앉았다가 다시 덤빈다.
    /// - 둥지 착지대(NestPads)에 내려앉으면 펫 창고로 데려간다. 펫 창고에 자리가 없거나 다른 곳에 내려앉거나 추락하면 풀려나 서식지로 돌아간다.
    /// - 데려간 녀석은 세 번 날고 나면 새 개체로 서식지에 돌아온다.
    /// 씬에 없으면 비행 씬이 열릴 때 스스로 생긴다.
    /// </summary>
    public class NamedMonsters : MonoBehaviour, ISkillTarget
    {
        const float FallGravity = 26f;
        const float CatchReach = 3f;
        const float BiteCooldown = 2.2f;
        /// <summary>풀려나 땅에 내려앉은 뒤 다시 움직이기까지 (초)</summary>
        const float RecoverTime = 2.5f;
        /// <summary>날짐승이 서식지 위를 도는 높이 (m). 도는 반지름은 둥지별 빠르기에 맞춘다 (NamedLogic.RoamRadius)</summary>
        const float PatrolHeight = 38f;
        /// <summary>날짐승이 땅에서 띄우는 최소 높이 (m)</summary>
        const float MinClearance = 9f;

        /// <summary>Hidden = 거처 안에 숨어 있다 (몸이 보이지 않고 맞지도 않는다, R-410)</summary>
        enum Mode { Roam, Fight, Stunned, Carried, Recover, Home, Hidden }
        /// <summary>날짐승 공중전: 달려들기 → (스쳐 지나가면) 급선회해 빠지기 → 다시 달려들기. 꼬리를 물리면 흔들어 떨치기</summary>
        enum Air { Attack, Break, Evade }

        class Named
        {
            public NamedSpecies species;
            public NamedCombat combat;
            /// <summary>배회 반지름·쫓는 거리 (둥지별 빠르기에 맞춤, R-353)</summary>
            public float roam, leash;
            public NamedBody body;
            public Vector3 lair;
            public Mode mode;
            public Air air;
            public float damageScale = 1f;
            public float hp, maxHp, phase, biteReady, shotReady, fall, groundY, timer, struggleAt, airTimer, groundAt, groundCheck;
            public int volleyLeft, side = 1;
            public float volleyAt, sideFlip;
            public bool landed, leaping;
            public Vector3 vel, waypoint, breakDir;
            public float Reach => species.size * 0.85f;
            public Transform Root => body.root;
        }

        /// <summary>날아가는 탄 하나</summary>
        class Shot
        {
            public Transform t;
            public Vector3 vel;
            public float age, turn, damage;
            public bool tracking;
            public Color color;
        }

        FlightSession _session;
        readonly List<Named> _all = new List<Named>();
        readonly List<Shot> _shots = new List<Shot>();
        readonly Dictionary<string, Vector3> _lairs = new Dictionary<string, Vector3>();
        Transform _lairRoot;
        Named _carried;
        bool _spawned;
        float _warnAt;

        static SkillBook _shotBook;
        static readonly Dictionary<string, SkillSpec> _shotSpecs = new Dictionary<string, SkillSpec>();

        public int Count => _all.Count;
        public bool Carrying => _carried != null;
        /// <summary>서식지 자리 (종 id → 땅). 서식지를 세운 뒤에 찬다</summary>
        public IReadOnlyDictionary<string, Vector3> Lairs => _lairs;
        /// <summary>네임드를 데려와 펫 창고에 들임 (종 id)</summary>
        public event System.Action<string> Delivered;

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
            if (FindAnyObjectByType<NamedMonsters>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            new GameObject("NamedMonsters").AddComponent<NamedMonsters>()._session = session;
        }

        void OnEnable() => SkillTargets.Register(this);
        void OnDisable() => SkillTargets.Unregister(this);

        IEnumerator Start()
        {
            if (!_session) yield break;
            _session.StateChanged += OnState;
            if (_session.dragon) _session.dragon.FieldLanded += OnFieldLanded;
            // 산·바위·착지대가 다 선 뒤에 서식지 자리를 찾는다
            while (NestWorld.Building) yield return null;
            yield return null;
            Physics.SyncTransforms();
            BuildLairs();
            Respawn();
        }

        void OnDestroy()
        {
            foreach (var b in _beacons)
                if (b) Destroy(b.gameObject);
            if (_session) _session.StateChanged -= OnState;
            if (_session && _session.dragon) _session.dragon.FieldLanded -= OnFieldLanded;
        }

        void OnState(FlightSession.State s)
        {
            if (s == FlightSession.State.Ready && _spawned) Respawn();
            else if (s == FlightSession.State.Ended)
            {
                ClearShots();
                if (_carried == null) return;
                // 비행이 끝났다: 착지대에 내려앉았으면 데려가고, 아니면 (추락 포함) 풀려난다
                if (_session.Result.reason == FlightEndReason.Landed && TryDeliver()) return;
                Escape(_carried, toLair: true);
            }
        }

        void OnFieldLanded()
        {
            if (_carried == null) return;
            if (!TryDeliver()) Escape(_carried, toLair: false);
        }

        static bool Hatchling => DragonCare.IsLoaded && !NamedLogic.CanFight(DragonCare.State.stage);

        // ───────── 세우기 ─────────

        /// <summary>구역마다 서식지 오브젝트를 한 번 세운다 (자리는 늘 같다)</summary>
        void BuildLairs()
        {
            if (_lairRoot) Destroy(_lairRoot.gameObject);
            _lairs.Clear();
            _lairRoot = new GameObject("NamedLairs").transform;
            _lairRoot.SetParent(transform, false);
            var taken = new List<Vector3>();
            foreach (var sp in NamedLogic.All)
            {
                var site = NestCatalog.Find(sp.nestId);
                if (site == null) continue;
                // 구역 밖 산자락·바닷가에 숨긴다 (R-415). 못 찾을 때만 예전처럼 구역 안 평지
                if (!NamedLair.FindHideout(sp, site, taken, out var ground, out var face))
                {
                    if (!NamedLair.FindSpot(site, out ground)) continue;
                    face = site.nestFloor;
                }
                NamedLair.Build(sp, ground, _lairRoot, face);
                _lairs[sp.id] = ground;
                taken.Add(ground);
            }
        }

        void Respawn()
        {
            foreach (var n in _all)
                if (n.body != null && n.Root) Destroy(n.Root.gameObject);
            _all.Clear();
            ClearShots();
            _carried = null;
            if (_session) _session.SetExtraPayload(0f);
            _spawned = true;

            var captures = DragonCare.IsLoaded ? DragonCare.State.named : null;
            int flights = DragonCare.IsLoaded ? DragonCare.State.totalFlights : 0;
            foreach (var sp in NamedLogic.All)
            {
                if (!NamedLogic.IsHome(captures, sp.id, flights)) continue;
                if (!_lairs.TryGetValue(sp.id, out var lair)) continue;
                var site = NestCatalog.Find(sp.nestId);
                var n = new Named
                {
                    species = sp,
                    combat = NamedLogic.CombatOf(sp),
                    roam = NamedLogic.RoamRadius(sp),
                    leash = NamedLogic.LeashFor(sp),
                    lair = lair,
                    maxHp = sp.health * Mathf.Max(1f, (site != null ? site.damageScale : 1f) * 0.8f),
                    damageScale = Mathf.Max(1f, site != null ? site.damageScale : 1f),
                    phase = Random.Range(0f, 10f)
                };
                n.hp = n.maxHp;
                n.body = NamedLook.Build(sp.id, transform, sp.size);
                var start = lair + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * (sp.flyer ? 0.6f : 0.4f) * NamedLogic.RoamRadius(sp);
                start.y = GroundBelow(start) + (sp.flyer ? PatrolHeight : sp.size * 0.45f);
                n.Root.position = start;
                n.waypoint = start;
                n.groundAt = GroundBelow(start);
                n.vel = sp.flyer ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * n.combat.cruise : Vector3.zero;
                Hide(n, puff: false); // 거처 안에 숨어서 시작한다 (R-410)
                _all.Add(n);
            }
        }

        // ───────── 움직임 ─────────

        void Update()
        {
            if (GamePause.IsPaused || !_session) return;
            float dt = Time.deltaTime;
            var dragon = _session.dragon;
            bool flying = dragon && dragon.IsFlying && _session.Current == FlightSession.State.Flying;
            bool hatchling = Hatchling;
            float body = dragon ? dragon.collisionRadius * Mathf.Max(1f, dragon.transform.localScale.x) : 1f;

            // 들고 착지대 위를 낮게 스쳐 지나가면 내려놓는다 (R-358: 멈춰 서지 않아도 된다)
            if (_carried != null && flying && NestPads.InDropZone(dragon.transform.position, out var pad)) TryDeliver(pad);
            UpdateBeacons(flying && _carried != null && HasRoom());

            foreach (var n in _all)
            {
                if (!n.Root) continue;
                if (n.mode == Mode.Hidden)
                {
                    if (!flying || hatchling) continue;
                    var dp = dragon.Model.Position;
                    if (NamedLogic.ShouldReveal(dp, n.lair)) Reveal(n, dp);
                    else
                    {
                        Rustle(n, dp, dt);
                        continue;
                    }
                }
                switch (n.mode)
                {
                    case Mode.Roam:
                    case Mode.Home:
                        if (n.species.flyer) Patrol(n, dt);
                        else Wander(n, dt);
                        // 서식지 가까이 온 드래곤을 알아채고 덤빈다
                        if (flying && !hatchling && n.mode == Mode.Roam && Flat(dragon.Model.Position, n.lair) < NamedLogic.AggroRange) Engage(n);
                        break;
                    case Mode.Fight:
                        if (!flying || hatchling || Flat(dragon.Model.Position, n.lair) > n.leash) { n.mode = Mode.Home; break; }
                        if (n.species.flyer) Dogfight(n, dragon, body, dt);
                        else GroundFight(n, dragon, body, dt);
                        Volley(n, dragon, dt);
                        break;
                    case Mode.Stunned:
                        Fall(n, dt);
                        // 기절한 녀석에게 몸이 닿으면 낚아챈다
                        float reach = CatchReach + body + n.Reach;
                        if (flying && _carried == null && (dragon.Model.Position - n.Root.position).sqrMagnitude <= reach * reach) TrySnatch(n, dragon);
                        break;
                    case Mode.Carried:
                        Carry(n, dragon, body, dt);
                        break;
                    case Mode.Recover:
                        Fall(n, dt);
                        if (n.landed && (n.timer -= dt) <= 0f)
                        {
                            n.mode = flying && !hatchling ? Mode.Fight : Mode.Home;
                            n.vel = n.species.flyer ? Vector3.up * n.combat.cruise * 0.6f + n.Root.forward * n.combat.cruise * 0.5f : Vector3.zero;
                            n.groundAt = n.groundY;
                        }
                        break;
                }
                // 거처에 돌아오면 다시 숨는다 (R-410)
                if (n.mode == Mode.Home && Flat(n.Root.position, n.lair) < (n.species.flyer ? 24f : 8f))
                {
                    Hide(n, puff: true);
                    continue;
                }
                bool limp = n.mode == Mode.Stunned || n.mode == Mode.Carried || (n.mode == Mode.Recover && !n.landed);
                bool walking = !n.species.flyer && !limp && !n.leaping && n.mode != Mode.Recover;
                float gait = walking ? Mathf.Clamp(new Vector2(n.vel.x, n.vel.z).magnitude / Mathf.Max(1f, n.combat.run), 0.25f, 1f) : 0f;
                if (walking && n.body.cockatrice != null && n.vel.sqrMagnitude < 0.04f) gait = 0f;
                NamedLook.Animate(n.body, Time.time + n.phase, limp, n.mode == Mode.Fight ? 1.4f : 1f, gait, walking);
            }
            UpdateShots(dragon, body, dt);
        }

        /// <summary>거처 안으로 숨는다: 몸을 감추고 기운을 되찾는다 (R-410)</summary>
        void Hide(Named n, bool puff)
        {
            if (puff && n.Root.gameObject.activeSelf) SkillFx.Burst(n.Root.position, DustColor, n.species.size * 1.2f);
            SkillFx.Clear(n.Root);
            n.mode = Mode.Hidden;
            n.hp = n.maxHp;
            n.vel = Vector3.zero;
            n.leaping = false;
            n.volleyLeft = 0;
            n.timer = Random.Range(1f, 3f);
            n.Root.position = n.lair;
            n.Root.gameObject.SetActive(false);
        }

        /// <summary>거처에서 튀어나온다: 드래곤 쪽 거처 가장자리에서 흙먼지와 함께 솟아 곧장 덤빈다 (R-410)</summary>
        void Reveal(Named n, Vector3 dragonAt)
        {
            var dir = dragonAt - n.lair;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1f ? dir.normalized : Vector3.forward;
            var start = n.lair + dir * (NamedLair.Radius * 0.35f);
            n.groundAt = GroundBelow(start);
            start.y = n.groundAt + n.species.size * 0.45f;
            n.Root.gameObject.SetActive(true);
            n.Root.SetPositionAndRotation(start, Quaternion.LookRotation(dir));
            n.waypoint = start;
            n.vel = n.species.flyer ? (dir * 0.45f + Vector3.up).normalized * n.combat.boost * 0.8f : Vector3.zero;
            n.landed = false;
            SkillFx.Burst(start, DustColor, n.species.size * 2.4f);
            SkillFx.Burst(start + Vector3.up * n.species.size, n.species.color, n.species.size * 1.3f);
            Haptics.Pulse(0.45f);
            Engage(n);
        }

        /// <summary>숨은 채 드래곤이 근처(RustleRange)를 지나면 거처에서 가끔 흙먼지가 피어오른다: 무언가 있다는 낌새 (R-410)</summary>
        void Rustle(Named n, Vector3 dragonAt, float dt)
        {
            if (Flat(dragonAt, n.lair) > NamedLogic.RustleRange || (n.timer -= dt) > 0f) return;
            n.timer = Random.Range(2.2f, 4.5f);
            float a = Random.Range(0f, Mathf.PI * 2f);
            var at = n.lair + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(2f, NamedLair.Radius * 0.6f);
            at.y = GroundBelow(at) + 0.6f;
            SkillFx.Puff(at, Vector3.up * 2.5f + Random.insideUnitSphere, n.species.size * 0.35f, n.species.size * 0.9f, 1.1f, DustColor);
        }

        static readonly Color DustColor = new Color(0.75f, 0.7f, 0.62f);

        void Engage(Named n)
        {
            n.mode = Mode.Fight;
            n.air = Air.Attack;
            n.shotReady = Time.time + Random.Range(0.6f, 1.4f);
            n.volleyLeft = 0;
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>
        /// 비행기처럼 난다: 속도 방향을 초당 turn도까지만 틀고, 속력은 want로 서서히 맞춘다. 몸은 도는 쪽으로 기운다.
        /// 땅에 너무 가까우면 기수를 든다
        /// </summary>
        void Fly(Named n, Vector3 target, float speed, float turn, float dt)
        {
            var pos = n.Root.position;
            if (n.vel.sqrMagnitude < 1f) n.vel = n.Root.forward * Mathf.Max(4f, speed * 0.5f);
            // 땅 높이는 가끔만 잰다 (빠르게 날면 0.15초마다)
            if ((n.groundCheck -= dt) <= 0f)
            {
                n.groundCheck = 0.15f;
                n.groundAt = GroundBelow(pos + n.vel * 0.6f);
            }
            float floor = n.groundAt + MinClearance + n.species.size;
            if (target.y < floor) target.y = floor;
            var before = n.vel;
            n.vel = SkillRules.HomingSteer(n.vel, pos, target, turn, dt);
            if (pos.y < floor) n.vel = SkillRules.HomingSteer(n.vel, pos, pos + n.vel.normalized * 10f + Vector3.up * 12f, turn * 1.5f, dt);
            float s = Mathf.MoveTowards(n.vel.magnitude, speed, speed * 0.8f * dt);
            n.vel = n.vel.normalized * s;
            pos += n.vel * dt;
            if (pos.y < n.groundAt + n.species.size * 0.5f) pos.y = n.groundAt + n.species.size * 0.5f;
            n.Root.position = pos;
            // 도는 만큼 기운다
            float yawRate = Vector3.SignedAngle(new Vector3(before.x, 0f, before.z), new Vector3(n.vel.x, 0f, n.vel.z), Vector3.up) / Mathf.Max(1e-4f, dt);
            var look = Quaternion.LookRotation(n.vel) * Quaternion.Euler(0f, 0f, Mathf.Clamp(-yawRate * 0.6f, -70f, 70f));
            n.Root.rotation = Quaternion.Slerp(n.Root.rotation, look, 6f * dt);
        }

        /// <summary>날짐승 순찰: 서식지 위를 크게 돌며 고리 위 다음 점으로 날아간다 (돌아가는 중이면 서식지 쪽으로)</summary>
        void Patrol(Named n, float dt)
        {
            var c = n.combat;
            if (n.mode == Mode.Home) n.waypoint = n.lair + Vector3.up * PatrolHeight;
            else if ((n.waypoint - n.Root.position).sqrMagnitude < 30f * 30f)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                var wp = n.lair + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(n.roam * 0.5f, n.roam);
                wp.y = n.lair.y + PatrolHeight + Random.Range(-10f, 18f);
                n.waypoint = wp;
            }
            Fly(n, n.waypoint, n.mode == Mode.Home ? c.boost : c.cruise, c.turn * 0.6f, dt);
            n.hp = Mathf.MoveTowards(n.hp, n.maxHp, n.maxHp * 0.04f * dt); // 서식지에서 기운을 되찾는다
        }

        /// <summary>
        /// 공중전. 달려들기: 드래곤이 갈 자리를 내다보고 정면으로 붙는다 (가까우면 문다).
        /// 스쳐 지나가면 급선회해 빠졌다가(빠지기) 다시 달려든다. 드래곤이 뒤에 붙어 있으면 좌우로 흔들며 떨친다
        /// </summary>
        void Dogfight(Named n, DragonFlightController dragon, float body, float dt)
        {
            var c = n.combat;
            var pos = n.Root.position;
            var dp = dragon.Model.Position;
            var dv = dragon.Model.Velocity;
            var toDragon = dp - pos;
            float dist = toDragon.magnitude;
            n.airTimer -= dt;

            // 꼬리를 물렸다: 드래곤이 뒤쪽 가까이에서 이쪽을 보고 있다
            bool onTail = dist < 90f && Vector3.Angle(n.vel, -toDragon) < 40f && Vector3.Angle(dv, -toDragon) < 45f;
            if (n.air == Air.Attack && onTail && Random.value < dt * 1.2f)
            {
                n.air = Air.Evade;
                n.airTimer = Random.Range(1.8f, 3f);
            }

            switch (n.air)
            {
                case Air.Attack:
                {
                    float lead = Mathf.Clamp(dist / Mathf.Max(10f, c.boost + dv.magnitude * 0.5f), 0f, 1.2f);
                    var aim = dp + dv * lead;
                    Fly(n, aim, dist > 60f ? c.boost : Mathf.Lerp(c.cruise, c.boost, 0.6f), c.turn, dt);
                    float reach = body + n.Reach + 1.5f;
                    if (dist <= reach && Time.time >= n.biteReady) Bite(n, dragon);
                    // 스쳐 지나감: 드래곤이 뒤로 넘어갔거나 너무 가깝다 → 빠지기
                    if (dist < 22f || (dist < 60f && Vector3.Angle(n.vel, toDragon) > 100f)) StartBreak(n);
                    break;
                }
                case Air.Break:
                    Fly(n, pos + n.breakDir * 80f, c.boost, c.turn * 1.2f, dt);
                    if (n.airTimer <= 0f) n.air = Air.Attack;
                    break;
                case Air.Evade:
                {
                    // 좌우로 흔든다 (가로 축을 따라 번갈아 꺾는다), 오르내리기도 섞는다
                    var fwd = n.vel.sqrMagnitude > 0.1f ? n.vel.normalized : n.Root.forward;
                    var side = Vector3.Cross(Vector3.up, fwd).normalized;
                    float weave = Mathf.Sign(Mathf.Sin(Time.time * 2.4f + n.phase));
                    var target = pos + fwd * 60f + side * (weave * 45f) + Vector3.up * (Mathf.Sin(Time.time * 1.3f + n.phase) * 20f);
                    Fly(n, target, c.boost * 1.05f, c.turn * 1.25f, dt);
                    if (n.airTimer <= 0f) StartBreak(n);
                    break;
                }
            }
        }

        void StartBreak(Named n)
        {
            var fwd = n.vel.sqrMagnitude > 0.1f ? n.vel.normalized : n.Root.forward;
            var side = Vector3.Cross(Vector3.up, fwd).normalized * (Random.value < 0.5f ? -1f : 1f);
            n.breakDir = (fwd * 0.4f + side + Vector3.up * Random.Range(-0.2f, 0.6f)).normalized;
            n.air = Air.Break;
            n.airTimer = Random.Range(1.4f, 2.4f);
        }

        void Bite(Named n, DragonFlightController dragon)
        {
            n.biteReady = Time.time + BiteCooldown;
            dragon.ApplyDamage(n.species.bite * n.damageScale);
            dragon.Model.Jolt(Random.Range(-14f, 14f), -6f, 0f);
            SkillFx.Burst(Vector3.Lerp(n.Root.position, dragon.Model.Position, 0.6f), n.species.color, 1.2f);
            Haptics.Pulse(0.5f);
        }

        /// <summary>땅짐승 배회: 서식지 둘레 점을 골라 달려간다 (돌아가는 중이면 서식지로)</summary>
        void Wander(Named n, float dt)
        {
            if (n.leaping || n.Root.position.y > GroundBelow(n.Root.position) + n.species.size)
            {
                Leap(n, null, 0f, dt);
                return;
            }
            var to = n.waypoint - n.Root.position;
            to.y = 0f;
            if (n.mode == Mode.Home) n.waypoint = n.lair;
            else if (to.magnitude < 6f)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                n.waypoint = n.lair + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(n.roam * 0.3f, n.roam);
            }
            Run(n, n.waypoint, n.mode == Mode.Home ? n.combat.run : n.combat.run * 0.45f, dt);
            n.hp = Mathf.MoveTowards(n.hp, n.maxHp, n.maxHp * 0.04f * dt);
        }

        /// <summary>땅 위를 달린다: 지형을 따라 붙고, 도는 만큼 몸을 튼다</summary>
        void Run(Named n, Vector3 target, float speed, float dt)
        {
            var pos = n.Root.position;
            var to = target - pos;
            to.y = 0f;
            var want = to.sqrMagnitude > 1f ? to.normalized * speed : Vector3.zero;
            var flat = new Vector3(n.vel.x, 0f, n.vel.z);
            flat = Vector3.MoveTowards(flat, want, speed * 2.2f * dt);
            n.vel = flat;
            pos += flat * dt;
            n.groundAt = GroundBelow(pos);
            pos.y = Mathf.MoveTowards(pos.y, n.groundAt + n.species.size * 0.45f, 20f * dt);
            n.Root.position = pos;
            if (flat.sqrMagnitude > 0.5f) n.Root.rotation = Quaternion.Slerp(n.Root.rotation, Quaternion.LookRotation(flat), 6f * dt);
        }

        /// <summary>
        /// 땅짐승 전투 (R-359 치고 빠지기): 드래곤 밑으로 파고들지 않는다. 드래곤이 갈 자리 둘레 KiteRange 고리를
        /// 이리저리 돌며 탄을 쏘고, 드래곤이 다가오면 바깥으로 달아난다. 드래곤이 낮게 바짝 덮쳐 오면 그때만 뛰어올라 문다
        /// </summary>
        void GroundFight(Named n, DragonFlightController dragon, float body, float dt)
        {
            var c = n.combat;
            var dp = dragon.Model.Position;
            if (n.leaping)
            {
                Leap(n, dragon, body, dt);
                return;
            }
            // 도는 방향은 가끔 바꾼다 (읽히지 않게)
            if (Time.time >= n.sideFlip)
            {
                if (n.sideFlip > 0f && Random.value < 0.55f) n.side = -n.side;
                n.sideFlip = Time.time + Random.Range(2.5f, 5f);
            }
            float keep = NamedLogic.KiteRange(n.species);
            var foe = dp + dragon.Model.Velocity * 0.6f;
            var pos = n.Root.position;
            var dir = NamedLogic.KiteDirection(pos, foe, keep, n.side);
            // 달아날 땐 전속력, 고리를 돌 땐 조금 늦춘다
            float speed = Flat(foe, pos) < keep * 0.85f ? c.run : c.run * 0.75f;
            Run(n, pos + dir * 20f, speed, dt);
            float flat = Flat(dp, n.Root.position);
            float above = dp.y - n.Root.position.y;
            if (flat < 22f && above < c.leap + 4f && above > -2f && Time.time >= n.biteReady)
            {
                // 뛰어오른다: 드래곤이 있을 자리로 포물선
                n.leaping = true;
                float up = Mathf.Sqrt(2f * FallGravity * Mathf.Max(3f, Mathf.Min(c.leap, above + 2f)));
                float t = up / FallGravity;
                var horiz = new Vector3(dp.x - n.Root.position.x, 0f, dp.z - n.Root.position.z) / Mathf.Max(0.3f, t);
                n.vel = horiz + Vector3.up * up;
                n.biteReady = Time.time + 0.4f;
                SkillFx.Burst(n.Root.position - Vector3.up * n.species.size * 0.4f, new Color(0.72f, 0.66f, 0.56f), n.species.size);
            }
        }

        /// <summary>뛰어오른 땅짐승: 포물선으로 날아 드래곤에 닿으면 물고, 땅에 닿으면 다시 달린다</summary>
        void Leap(Named n, DragonFlightController dragon, float body, float dt)
        {
            n.leaping = true;
            n.vel += Vector3.down * (FallGravity * dt);
            var pos = n.Root.position + n.vel * dt;
            if (dragon && Time.time >= n.biteReady)
            {
                float reach = body + n.Reach + 1.5f;
                if ((dragon.Model.Position - pos).sqrMagnitude <= reach * reach) Bite(n, dragon);
            }
            float rest = GroundBelow(pos) + n.species.size * 0.45f;
            if (pos.y <= rest && n.vel.y < 0f)
            {
                pos.y = rest;
                n.leaping = false;
                n.vel = new Vector3(n.vel.x, 0f, n.vel.z) * 0.3f;
                SkillFx.Burst(new Vector3(pos.x, rest - n.species.size * 0.4f, pos.z), new Color(0.72f, 0.66f, 0.56f), n.species.size * 0.8f);
            }
            n.Root.position = pos;
            if (n.vel.sqrMagnitude > 1f) n.Root.rotation = Quaternion.Slerp(n.Root.rotation, Quaternion.LookRotation(n.vel), 5f * dt);
        }

        // ───────── 탄 ─────────

        /// <summary>
        /// 연사: 날짐승은 드래곤이 앞쪽 좁은 각 안에 있을 때, 땅짐승은 사거리 안이면 쏜다.
        /// 한 번에 volley발을 짧은 틈을 두고 잇달아 쏜다
        /// </summary>
        void Volley(Named n, DragonFlightController dragon, float dt)
        {
            var c = n.combat;
            var from = n.Root.position + n.Root.forward * (n.species.size * 0.7f);
            var to = dragon.Model.Position - from;
            if (n.volleyLeft > 0)
            {
                if (Time.time < n.volleyAt) return;
                Fire(n, from, dragon);
                n.volleyLeft--;
                n.volleyAt = Time.time + 0.22f;
                return;
            }
            if (Time.time < n.shotReady || to.magnitude > 170f) return;
            if (n.species.flyer && (n.air != Air.Attack || Vector3.Angle(n.vel, to) > 28f)) return;
            n.volleyLeft = c.volley;
            n.volleyAt = Time.time;
            n.shotReady = Time.time + c.shotInterval * Random.Range(0.85f, 1.15f);
        }

        void Fire(Named n, Vector3 from, DragonFlightController dragon)
        {
            var c = n.combat;
            var aim = dragon.Model.Position + dragon.Model.Velocity * 0.35f;
            var dir = (aim - from).normalized;
            // 쏘는 쪽 속도를 얹는다 (날짐승은 빠르게 날며 쏜다)
            var vel = dir * c.shotSpeed + (n.species.flyer ? Vector3.Project(n.vel, dir) * 0.5f : Vector3.zero);
            var spec = ShotSpec(n.species);
            var go = SkillFx.Bolt(from, vel, spec, ShotBook);
            _shots.Add(new Shot { t = go.transform, vel = vel, turn = c.shotTurn, damage = c.shotDamage * n.damageScale, tracking = true, color = n.species.color });
            SkillFx.Burst(from, n.species.color, n.species.size * 0.35f);
        }

        static SkillBook ShotBook => _shotBook ??= new SkillBook();

        static SkillSpec ShotSpec(NamedSpecies sp)
        {
            if (_shotSpecs.TryGetValue(sp.id, out var s)) return s;
            return _shotSpecs[sp.id] = new SkillSpec { id = "named_shot_" + sp.id, color = Color.Lerp(sp.color, Color.white, 0.35f), projectileSize = 0.75f };
        }

        void UpdateShots(DragonFlightController dragon, float body, float dt)
        {
            bool canHit = dragon && (dragon.IsFlying || dragon.InField);
            float nearest = float.MaxValue;
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                var s = _shots[i];
                if (!s.t)
                {
                    _shots.RemoveAt(i);
                    continue;
                }
                s.age += dt;
                var from = s.t.position;
                if (s.tracking && canHit)
                {
                    var target = dragon.Model.Position;
                    if (SkillRules.HomingLost(s.vel, from, target, SkillRules.HomingLostAngle)) s.tracking = false; // 크게 틀어 따돌렸다
                    else s.vel = SkillRules.HomingSteer(s.vel, from, target, s.turn, dt);
                }
                var to = from + s.vel * dt;
                if (canHit)
                {
                    var dp = dragon.Model.Position;
                    if (SkillRules.SegmentDistance(from, to, dp) <= body + 0.9f)
                    {
                        dragon.ApplyDamage(s.damage);
                        dragon.Model.Jolt(Random.Range(-10f, 10f), Random.Range(-5f, 3f), 0f);
                        SkillFx.Burst(dp, s.color, 1.6f);
                        Haptics.Pulse(0.55f);
                        Kill(i, false);
                        continue;
                    }
                    if (s.tracking) nearest = Mathf.Min(nearest, (dp - to).magnitude / Mathf.Max(1f, s.vel.magnitude));
                }
                if (s.age > NamedLogic.ShotLife || Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore) && !(dragon && hit.transform.IsChildOf(dragon.transform)))
                {
                    Kill(i, true);
                    continue;
                }
                s.t.position = to;
                if (s.vel.sqrMagnitude > 0.01f) s.t.rotation = Quaternion.LookRotation(s.vel);
            }
            // 따라오는 탄이 가까우면 패드가 점점 잦게 울린다 (경보)
            if (nearest < 2.5f && Time.time >= _warnAt)
            {
                _warnAt = Time.time + Mathf.Lerp(0.12f, 0.6f, nearest / 2.5f);
                Haptics.Pulse(0.12f);
            }
        }

        void Kill(int i, bool puff)
        {
            var s = _shots[i];
            if (s.t)
            {
                if (puff) SkillFx.Burst(s.t.position, s.color, 1.1f);
                Destroy(s.t.gameObject);
            }
            _shots.RemoveAt(i);
        }

        void ClearShots()
        {
            for (int i = _shots.Count - 1; i >= 0; i--) Kill(i, false);
        }

        // ───────── 쓰러짐 ─────────

        /// <summary>기절·풀려남: 땅으로 떨어져 널브러진다 (풀려난 녀석은 날개를 펴 천천히 내려앉는다)</summary>
        void Fall(Named n, float dt)
        {
            if (n.landed) return;
            bool stunned = n.mode == Mode.Stunned;
            float rest = n.groundY + n.species.size * 0.42f;
            n.fall = Mathf.Min(stunned ? 40f : 9f, n.fall + (stunned ? FallGravity : 8f) * dt);
            var p = n.Root.position;
            p.y -= n.fall * dt;
            // 날던 기세가 조금 남아 앞으로 미끄러진다
            n.vel = Vector3.MoveTowards(new Vector3(n.vel.x, 0f, n.vel.z), Vector3.zero, 20f * dt);
            p += n.vel * dt;
            if (stunned) n.Root.Rotate(160f * dt, 0f, 90f * dt, Space.Self);
            if (p.y <= rest)
            {
                p.y = rest;
                n.landed = true;
                n.vel = Vector3.zero;
                n.Root.rotation = Quaternion.Euler(0f, n.Root.eulerAngles.y, stunned ? 160f : 0f); // 기절하면 벌렁 눕는다
                SkillFx.Burst(new Vector3(p.x, n.groundY + 0.4f, p.z), new Color(0.75f, 0.7f, 0.62f), n.species.size * 1.1f);
                Haptics.Pulse(0.3f);
            }
            n.Root.position = p;
        }

        static float GroundBelow(Vector3 p)
        {
            return Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out var hit, 600f, ~0, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(hit.point.y, 0f) : 0f;
        }

        void Stun(Named n)
        {
            n.mode = Mode.Stunned;
            n.hp = 0f;
            n.fall = 0f;
            n.landed = false;
            n.leaping = false;
            n.volleyLeft = 0;
            n.groundY = GroundBelow(n.Root.position);
            SkillFx.Mark(n.Root, SkillEffect.Stun, 3600f); // 스스로 깨어나지 않는다
            SkillFx.Burst(n.Root.position, new Color(1f, 0.92f, 0.3f), n.species.size);
        }

        // ───────── 낚아채기·들고 가기 ─────────

        void TrySnatch(Named n, DragonFlightController dragon)
        {
            float payload = Mathf.Max(0f, _session.CarriedStrength - _session.ExtraPayload);
            if (!NamedLogic.CanSnatch(payload, n.species.weight, _session.DragonStrength))
            {
                // 너무 무겁다: 기수가 꺾이고 놓친다
                dragon.Model.Jolt(0f, -_session.hunt.refusedDip, 0f);
                n.Root.position += Vector3.down * 0.2f;
                return;
            }
            n.mode = Mode.Carried;
            n.landed = false;
            n.struggleAt = Time.time + NamedLogic.StruggleInterval;
            _carried = n;
            _session.SetExtraPayload(n.species.weight);
            SkillFx.Burst(n.Root.position, n.species.color, n.species.size * 0.8f);
            Haptics.Pulse(0.6f);
        }

        void Carry(Named n, DragonFlightController dragon, float body, float dt)
        {
            if (!dragon) return;
            var t = dragon.transform;
            var seat = t.position - Vector3.up * (body + n.species.size * 0.55f) - t.forward * (n.species.size * 0.2f);
            n.Root.position = Vector3.Lerp(n.Root.position, seat, 12f * dt);
            n.Root.rotation = Quaternion.Slerp(n.Root.rotation, Quaternion.Euler(0f, t.eulerAngles.y, 0f) * Quaternion.Euler(20f, 0f, 0f), 8f * dt);
            if (!dragon.IsFlying || Time.time < n.struggleAt) return;
            // 버둥거림: 몸이 홱 흔들리고, 힘이 빠듯하면 풀려난다
            n.struggleAt = Time.time + NamedLogic.StruggleInterval * Random.Range(0.8f, 1.25f);
            float load = _session.CarriedStrength;
            float tight = Mathf.InverseLerp(0.4f, 1f, load / Mathf.Max(0.01f, _session.DragonStrength));
            dragon.Model.Jolt(Random.Range(-1f, 1f) * Mathf.Lerp(8f, 24f, tight), Random.Range(-6f, 3f), Mathf.Lerp(1f, 5f, tight));
            SkillFx.Puff(n.Root.position, Random.onUnitSphere * 3f, n.species.size * 0.3f, n.species.size * 0.6f, 0.4f, new Color(0.85f, 0.8f, 0.7f));
            if (Random.value < NamedLogic.EscapeChance(load, _session.DragonStrength)) Escape(n, toLair: false);
        }

        /// <summary>
        /// 풀려남: 드래곤 발톱에서 벗어나 체력이 조금 남은 채 땅에 내려앉는다 (다시 기절시켜 잡아야 한다).
        /// toLair면 (비행이 끝남) 서식지로 돌아가 기운을 되찾는다
        /// </summary>
        void Escape(Named n, bool toLair)
        {
            if (_carried == n)
            {
                _carried = null;
                _session.SetExtraPayload(0f);
            }
            if (!n.Root) return;
            SkillFx.Clear(n.Root);
            if (toLair)
            {
                n.hp = n.maxHp;
                n.mode = Mode.Home;
                n.Root.rotation = Quaternion.Euler(0f, n.Root.eulerAngles.y, 0f);
                return;
            }
            n.hp = n.maxHp * NamedLogic.EscapeHealth;
            n.mode = Mode.Recover;
            n.timer = RecoverTime;
            n.fall = 0f;
            n.landed = false;
            n.vel = Vector3.zero;
            n.groundY = GroundBelow(n.Root.position);
            n.Root.rotation = Quaternion.Euler(0f, n.Root.eulerAngles.y, 0f);
            SkillFx.Burst(n.Root.position, n.species.color, n.species.size);
            if (_session.dragon) _session.dragon.Model.Jolt(Random.Range(-20f, 20f), 8f, 0f);
        }

        /// <summary>둥지 착지대 위에 내려앉았고 펫 창고에 자리가 있으면 데려간다</summary>
        bool TryDeliver()
        {
            var dragon = _session.dragon;
            return dragon && NestPads.At(dragon.transform.position, out var pad) && TryDeliver(pad);
        }

        /// <summary>펫 창고에 이번 비행에 데려온 것까지 넣을 칸이 남았는지</summary>
        bool HasRoom()
        {
            if (!DragonCare.IsLoaded) return false;
            DragonCare.State.pets ??= new PetState();
            return NamedLogic.HasRoom(DragonCare.State.pets, DragonCare.Upgrades.petSlots - _session.Result.capturedPets.Count);
        }

        /// <summary>그 착지대로 데려간다 (내려앉았거나 위를 스쳐 지나감). 펫 창고에 자리가 없으면 false</summary>
        bool TryDeliver(NestPads.Pad pad)
        {
            var n = _carried;
            if (n == null || !_session.dragon || !HasRoom()) return false;
            _session.Result.capturedPets.Add(n.species.id);
            _carried = null;
            _session.SetExtraPayload(0f);
            _all.Remove(n);
            SkillFx.Burst(n.Root.position, new Color(1f, 0.85f, 0.35f), n.species.size * 1.4f);
            SkillFx.Burst(pad.center, new Color(1f, 0.85f, 0.35f), n.species.size * 1.2f);
            SkillFx.Ring(pad.center, new Color(1f, 0.85f, 0.35f), NestPads.Radius);
            Haptics.Pulse(0.8f);
            Delivered?.Invoke(n.species.id);
            SkillFx.Clear(n.Root);
            Destroy(n.Root.gameObject);
            return true;
        }

        // ───────── 착지대 빛기둥 (R-358) ─────────

        static readonly Color BeaconColor = new Color(1f, 0.82f, 0.32f);
        const float BeaconHeight = 160f, BeaconWidth = 7f;
        readonly List<Renderer> _beacons = new List<Renderer>();
        float _beaconAlpha;

        /// <summary>
        /// 네임드를 들고 있고 펫 창고에 칸이 있으면 모든 착지대 위로 금빛 기둥을 세워 멀리서도 찾게 한다
        /// (양 끝이 흐려지는 기둥, 천천히 고동침). 글자는 없다
        /// </summary>
        void UpdateBeacons(bool show)
        {
            _beaconAlpha = Mathf.MoveTowards(_beaconAlpha, show ? 1f : 0f, Time.deltaTime * 2.5f);
            var pads = NestPads.All;
            for (int i = 0; i < Mathf.Max(pads.Count, _beacons.Count); i++)
            {
                bool on = _beaconAlpha > 0.01f && i < pads.Count;
                if (!on)
                {
                    if (i < _beacons.Count && _beacons[i] && _beacons[i].gameObject.activeSelf) _beacons[i].gameObject.SetActive(false);
                    continue;
                }
                var r = i < _beacons.Count ? _beacons[i] : MakeBeacon();
                if (!r) return;
                if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
                float pulse = 1f + Mathf.Sin(Time.time * 2.2f + i) * 0.1f;
                r.transform.position = pads[i].center;
                r.transform.localScale = new Vector3(BeaconWidth * pulse, BeaconHeight, BeaconWidth * pulse);
                DragonRecipe.UI.ClairvoyanceMarks.TintBeam(r, BeaconColor, _beaconAlpha); // 모든 빛기둥은 같은 옅기 (R-379)
            }
        }

        Renderer MakeBeacon()
        {
            var r = DragonRecipe.UI.ClairvoyanceMarks.MakeBeamRenderer("PadBeacon");
            if (!r) return null;
            r.transform.SetParent(transform, false);
            _beacons.Add(r);
            return r;
        }

        // ───────── ISkillTarget ─────────

        static bool Fighting(Named n) => n.Root && (n.mode == Mode.Roam || n.mode == Mode.Fight || n.mode == Mode.Home || n.mode == Mode.Recover);

        public int ApplySkill(SkillArea area, SkillHit hit, List<Transform> hits)
        {
            // 물줄기 등 화살을 떨어뜨리는 공격은 날아오는 탄도 지운다
            if (hit.clearArrows)
                for (int i = _shots.Count - 1; i >= 0; i--)
                    if (_shots[i].t && area.Contains(_shots[i].t.position, 0.8f)) Kill(i, true);
            if (Hatchling) return 0; // 해츨링의 공격은 먹히지 않는다
            int count = 0;
            foreach (var n in _all)
            {
                // 숨은 거처를 치면 튀어나온다 (R-410)
                if (n.mode == Mode.Hidden && n.Root && (hit.damage > 0f || hit.stun > 0f || hit.burn > 0f || hit.push.sqrMagnitude > 0.01f)
                    && area.Contains(n.lair, NamedLair.Radius * 0.8f) && _session.dragon)
                {
                    Reveal(n, _session.dragon.Model.Position);
                    continue;
                }
                if (!Fighting(n) || !area.Contains(n.Root.position, n.Reach)) continue;
                if (hit.damage <= 0f && hit.stun <= 0f && hit.sleep <= 0f && hit.slow <= 0f && hit.burn <= 0f && hit.push.sqrMagnitude < 0.01f) continue;
                n.hp -= Mathf.Max(0f, hit.damage);
                if (n.mode != Mode.Recover && n.mode != Mode.Fight) Engage(n); // 맞으면 덤빈다
                if (n.hp <= 0f) Stun(n);
                hits?.Add(n.Root);
                count++;
            }
            return count;
        }

        public bool ProjectileHit(Vector3 from, Vector3 to, float radius, out Vector3 point)
        {
            point = default;
            if (Hatchling) return false;
            float best = float.MaxValue;
            foreach (var n in _all)
            {
                if (!Fighting(n)) continue;
                var p = n.Root.position;
                if (SkillRules.SegmentDistance(from, to, p) > radius + n.Reach) continue;
                float d = (p - from).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    point = p;
                }
            }
            return best < float.MaxValue;
        }

        public void CollectAimPoints(List<Vector3> points)
        {
            if (Hatchling) return;
            foreach (var n in _all)
                if (Fighting(n)) points.Add(n.Root.position);
        }

        public void CollectHealth(List<UnitHealth> into)
        {
            foreach (var n in _all)
                if (Fighting(n) && n.hp < n.maxHp - 0.01f) into.Add(new UnitHealth(n.Root, n.hp / Mathf.Max(0.01f, n.maxHp)));
        }
    }
}
