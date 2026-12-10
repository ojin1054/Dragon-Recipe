using DragonRecipe.Nests;
using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Hostile;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Skills
{
    /// <summary>
    /// 하늘 동물(펫이 되는 어수룩한 하늘 생물)의 모습. 종마다 다르게 조립하고, 날개 두 장은 퍼덕인다.
    /// 일부러 허술하게 생겼다: 둥글고 통통한 몸, 몸에 비해 짧은 날개, 크고 멍한 눈. 뿔·발톱·가시 같은 사나운 것은 없다.
    /// size 1 = 몸길이 2m쯤
    /// </summary>
    public static class SkyBirdLook
    {
        public static Transform Build(Transform parent, string species, float size, out Transform wingL, out Transform wingR)
        {
            var root = new GameObject("SkyBeast_" + species).transform;
            if (parent) root.SetParent(parent, false);
            var visual = new GameObject("Plumage").transform;
            visual.SetParent(root, false);
            visual.localScale = Vector3.one * size;
            if (!LandscapeArt.Place(species, visual, Vector3.zero, Quaternion.identity, Vector3.one))
            {
                species = "sky_ray";
                LandscapeArt.Place(species, visual, Vector3.zero, Quaternion.identity, Vector3.one);
            }
            string wing = species + "Wing";
            wingL = LandscapeArt.Place(wing, visual, new Vector3(-.30f, .08f, 0f), Quaternion.identity, new Vector3(-1f, 1f, 1f));
            wingR = LandscapeArt.Place(wing, visual, new Vector3(.30f, .08f, 0f), Quaternion.identity, Vector3.one);
            return root;
        }

        /// <summary>날개 퍼덕임 (phase = 시간 x 빠르기)</summary>
        public static void Flap(Transform wingL, Transform wingR, float phase, float amplitude = 45f)
        {
            float a = Mathf.Sin(phase) * amplitude;
            if (wingL) wingL.localRotation = Quaternion.Euler(0f, 0f, -a);
            if (wingR) wingR.localRotation = Quaternion.Euler(0f, 0f, a);
        }
    }

    /// <summary>
    /// 하늘 동물: 비행 맵 하늘을 뒤뚱뒤뚱 도는 어수룩한 하늘 생물들 (둥실가오리 · 뚱보새 · 꼬마 와이번 · 졸린박쥐).
    /// 공격(구체·브레스)을 받아 체력이 다하면 기절해 돌멩이처럼 빠르게 떨어져 땅에 널브러지고,
    /// 조금 뒤 깨어나 다시 날아오른다. 펫으로 데려가지는 못한다 (펫은 둥지마다 사는 네임드 몬스터로 얻는다, R-346).
    /// 씬에 없으면 비행 씬이 열릴 때 스스로 생긴다.
    /// </summary>
    public class SkyCritters : MonoBehaviour, ISkillTarget
    {
        public int count = 11;
        public float minHeight = 22f, maxHeight = 55f;
        public float speed = 8f;
        [Tooltip("기절하면 떨어지는 가속 (m/s²)과 가장 빠른 낙하 속도 (m/s)")]
        public float fallGravity = 28f;
        public float fallMaxSpeed = 45f;
        [Tooltip("깨어나서 다시 날아오르는 속도 (m/s)")]
        public float climbSpeed = 7f;
        [Tooltip("기절해 있는 시간 (초). 지나면 깨어나 체력이 돌아온다")]
        public float stunTime = 9f;
        [Tooltip("기절한 하늘 동물을 낚아채는 거리 (드래곤 몸 둘레에서, m). 상대 몸 크기만큼 더해진다")]
        public float catchReach = 2.5f;
        [Tooltip("종마다 정해진 크기에 곱하는 배율")]
        public float sizeScale = 1f;

        // ───────── 떠돌기 (R-401) ─────────
        // 한자리만 빙빙 돌지 않는다: 도는 원의 가운데가 다음 목적지로 천천히 옮겨 가며 맵 여기저기를 돌아다니고,
        // 드래곤이 멀리 떠나 뒤에 남은 하늘 동물은 드래곤 둘레(둥지와 상관없는 곳)에서 다시 나타난다.
        /// <summary>원의 가운데가 목적지로 옮겨 가는 속도 (m/s)</summary>
        public const float DriftSpeed = 5f;
        /// <summary>다음 목적지는 지금 자리에서 이 거리 사이 (m)</summary>
        public const float LegMin = 120f, LegMax = 380f;
        /// <summary>드래곤에서 이보다 멀어지면 드래곤 둘레 고리로 옮긴다 (m)</summary>
        public const float Recycle = 750f;
        /// <summary>다시 나타나는 고리: 드래곤에서 이 거리 사이 (m). 처음엔 안쪽부터</summary>
        public const float RingMin = 260f, RingMax = 560f, FirstRingMin = 70f;
        /// <summary>하늘 동물끼리 적어도 이만큼 떨어져 나타난다 (m)</summary>
        public const float BirdGap = 110f;
        /// <summary>발밑 땅(산)에서 적어도 이만큼 위로 난다 (m)</summary>
        public const float GroundClear = 18f;

        class Bird
        {
            public Transform root, wingL, wingR;
            public string species;
            public Vector3 center, target;
            public float radius, angle, dir, height, y, phase;
            /// <summary>발밑 땅 높이 (가끔 다시 잰다)와 다음에 잴 때</summary>
            public float floor, floorAt;
            public float hp, maxHp, size, stunUntil = -1f;
            /// <summary>기절해 떨어지는 속도 (m/s, 아래로 +)와 떨어질 땅 높이</summary>
            public float fall, groundY;
            public bool landed;
            /// <summary>맞는 판정에 봐주는 몸 반지름 (m)</summary>
            public float Reach => size * 0.9f;
            public bool Stunned => Time.time < stunUntil;
        }

        FlightSession _session;
        readonly List<Bird> _birds = new List<Bird>();
        public int BirdCount => _birds.Count;
        public int StunnedCount
        {
            get
            {
                int n = 0;
                foreach (var b in _birds)
                    if (b.Stunned) n++;
                return n;
            }
        }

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
            if (FindAnyObjectByType<SkyCritters>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            new GameObject("SkyCritters").AddComponent<SkyCritters>()._session = session;
        }

        void OnEnable() => SkillTargets.Register(this);
        void OnDisable() => SkillTargets.Unregister(this);

        void Start()
        {
            if (_session) _session.StateChanged += OnState;
            Respawn();
        }

        void OnDestroy()
        {
            if (_session) _session.StateChanged -= OnState;
        }

        void OnState(FlightSession.State s)
        {
            if (s == FlightSession.State.Ready) Respawn(); // 다시 날 때마다 새로 채운다
        }

        void Respawn()
        {
            foreach (var b in _birds)
                if (b.root) Destroy(b.root.gameObject);
            _birds.Clear();
            var spawner = _session ? _session.spawner : null;
            float scale = spawner ? Mathf.Max(0.5f, spawner.countScale) : 1f;
            int n = Mathf.RoundToInt(count * scale);
            var around = Around;
            for (int i = 0; i < n; i++)
            {
                // 종을 골고루 섞는다
                string species = PetLogic.Species[i % PetLogic.Species.Length];
                var b = new Bird
                {
                    species = species,
                    size = PetLogic.SpeciesSize(species) * sizeScale,
                    maxHp = PetLogic.SpeciesHealth(species),
                    radius = Random.Range(25f, 55f),
                    angle = Random.Range(0f, Mathf.PI * 2f),
                    dir = Random.value < 0.5f ? -1f : 1f,
                    height = Random.Range(minHeight, maxHeight),
                    phase = Random.Range(0f, 10f)
                };
                b.hp = b.maxHp;
                b.center = SpotAround(around, FirstRingMin, RingMax);
                b.target = NextLeg(b.center);
                b.y = b.height;
                b.root = SkyBirdLook.Build(transform, b.species, b.size, out b.wingL, out b.wingR);
                Place(b);
                _birds.Add(b);
            }
        }

        /// <summary>드래곤 자리 (없으면 둥지, 그것도 없으면 야생 구역 가운데)</summary>
        Vector3 Around
        {
            get
            {
                if (_session && _session.dragon) return _session.dragon.transform.position;
                if (_session && _session.nest) return _session.nest.position;
                return _session && _session.spawner ? _session.spawner.WildCenter : transform.position;
            }
        }

        /// <summary>둘레 고리에서 다른 하늘 동물과 떨어진 자리 (y = 0)</summary>
        Vector3 SpotAround(Vector3 around, float min, float max)
        {
            Vector3 best = default;
            float bestGap = -1f;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                float r = Mathf.Sqrt(Random.Range(min * min, max * max));
                var p = new Vector3(around.x + Mathf.Cos(a) * r, 0f, around.z + Mathf.Sin(a) * r);
                float gap = float.MaxValue;
                foreach (var o in _birds)
                {
                    float d = Vector2.Distance(new Vector2(o.center.x, o.center.z), new Vector2(p.x, p.z));
                    if (d < gap) gap = d;
                }
                if (gap >= BirdGap) return p;
                if (gap > bestGap) { bestGap = gap; best = p; }
            }
            return best;
        }

        /// <summary>다음 목적지: 지금 자리에서 아무 쪽으로 LegMin~LegMax (둥지 바위산 한가운데는 피한다)</summary>
        static Vector3 NextLeg(Vector3 from)
        {
            Vector3 p = from;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), r = Random.Range(LegMin, LegMax);
                p = new Vector3(from.x + Mathf.Cos(a) * r, 0f, from.z + Mathf.Sin(a) * r);
                if (!NestPeaks.Contains(p, 40f)) return p;
            }
            return p;
        }

        /// <summary>떠돌기: 원의 가운데를 목적지로 옮기고, 드래곤에서 너무 멀면 드래곤 둘레로 옮긴다</summary>
        void Wander(Bird b, float dt, Vector3 dragon)
        {
            var flat = new Vector2(b.center.x - dragon.x, b.center.z - dragon.z);
            if (flat.sqrMagnitude > Recycle * Recycle)
            {
                b.center = SpotAround(dragon, RingMin, RingMax);
                b.target = NextLeg(b.center);
                b.y = b.height;
                b.floorAt = 0f;
                return;
            }
            var to = b.target - b.center;
            to.y = 0f;
            if (to.magnitude < 4f) b.target = NextLeg(b.center);
            else b.center += to.normalized * Mathf.Min(to.magnitude, DriftSpeed * dt);
            // 산을 넘을 때는 발밑 땅보다 높이 난다
            if (Time.time >= b.floorAt)
            {
                b.floorAt = Time.time + 0.5f;
                var probe = b.root ? b.root.position : b.center;
                b.floor = Physics.Raycast(new Vector3(probe.x, 600f, probe.z), Vector3.down, out var hit, 900f, ~0, QueryTriggerInteraction.Ignore)
                    ? Mathf.Max(0f, hit.point.y) : 0f;
            }
        }

        static Vector3 Body(Bird b) => b.root.position;

        void Place(Bird b)
        {
            var flat = new Vector3(Mathf.Cos(b.angle), 0f, Mathf.Sin(b.angle));
            b.root.position = b.center + flat * b.radius + Vector3.up * b.y;
        }

        void Update()
        {
            if (GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            var dragon = _session ? _session.dragon : null;
            bool flying = dragon && dragon.IsFlying && _session.Current == FlightSession.State.Flying;
            float body = dragon ? dragon.collisionRadius * Mathf.Max(1f, dragon.transform.localScale.x) : 1f;

            for (int i = _birds.Count - 1; i >= 0; i--)
            {
                var b = _birds[i];
                if (!b.root) { _birds.RemoveAt(i); continue; }
                if (b.Stunned)
                {
                    // 기절: 돌멩이처럼 빠르게 떨어져(중력 가속) 땅에 널브러진다. 떨어지는 동안은 뒤집혀 구른다
                    float rest = b.groundY + b.size * 0.45f;
                    if (!b.landed)
                    {
                        b.fall = Mathf.Min(fallMaxSpeed, b.fall + fallGravity * dt);
                        b.y -= b.fall * dt;
                        b.root.Rotate(420f * dt, 200f * dt, 0f, Space.Self);
                        if (b.y <= rest)
                        {
                            b.y = rest;
                            b.landed = true;
                            b.root.rotation = Quaternion.Euler(0f, b.root.eulerAngles.y, 180f); // 배를 드러내고 벌렁 눕는다
                            SkillFx.Burst(new Vector3(b.root.position.x, b.groundY + 0.3f, b.root.position.z), new Color(0.8f, 0.75f, 0.65f), b.size * 0.8f);
                        }
                    }
                    Place(b);
                    // 날개는 축 늘어져 가끔 움찔한다
                    SkyBirdLook.Flap(b.wingL, b.wingR, Time.time * 2f + b.phase, b.landed ? 6f : 70f);
                    // 펫은 이제 네임드 몬스터로만 얻는다 (R-346): 하늘 동물은 낚아채 데려가지 못한다
                    continue;
                }
                if (b.hp <= 0f)
                {
                    // 깨어남: 기운을 차리고 다시 날아오른다
                    b.hp = b.maxHp;
                    b.fall = 0f;
                    b.landed = false;
                }

                var before = b.root.position;
                Wander(b, dt, Around);
                b.angle += b.dir * speed / Mathf.Max(1f, b.radius) * dt * DragonFear.ScaleAt(Body(b));
                // 뒤뚱뒤뚱: 위아래로 출렁이며 난다 (산 위에서는 그만큼 높이)
                float cruise = Mathf.Max(b.height, b.floor + GroundClear);
                b.y = Mathf.MoveTowards(b.y, cruise + Mathf.Sin(Time.time * 1.6f + b.phase) * 2.5f, climbSpeed * 1.6f * dt);
                Place(b);
                // 나아가는 쪽을 본다 (원을 돌며 가운데가 옮겨 가므로 실제 움직임 방향)
                var moved = b.root.position - before;
                moved.y = 0f;
                var tangent = moved.sqrMagnitude > 1e-6f ? moved.normalized
                    : new Vector3(-Mathf.Sin(b.angle), 0f, Mathf.Cos(b.angle)) * b.dir;
                var look = Quaternion.LookRotation(tangent) * Quaternion.Euler(Mathf.Sin(Time.time * 1.6f + b.phase) * 10f, 0f, Mathf.Sin(Time.time * 2.3f + b.phase) * 14f);
                b.root.rotation = Quaternion.Slerp(b.root.rotation, look, 6f * dt);
                // 짧은 날개로 허둥지둥 퍼덕인다
                SkyBirdLook.Flap(b.wingL, b.wingR, Time.time * 13f + b.phase, 38f);
            }
        }

        void Stun(Bird b)
        {
            b.hp = 0f;
            b.fall = 0f;
            b.landed = false;
            // 떨어질 자리의 땅 높이 (자기 자신은 콜라이더가 없어 걸리지 않는다)
            b.groundY = Physics.Raycast(b.root.position + Vector3.up * 2f, Vector3.down, out var hit, 500f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point.y : 0f;
            b.stunUntil = Time.time + stunTime;
            SkillFx.Mark(b.root, SkillEffect.Stun, stunTime);
        }

        // ───────── ISkillTarget ─────────

        public int ApplySkill(SkillArea area, SkillHit hit, List<Transform> hits)
        {
            int n = 0;
            foreach (var b in _birds)
            {
                if (!b.root || b.Stunned || !area.Contains(Body(b), b.Reach)) continue;
                b.hp -= Mathf.Max(0f, hit.damage);
                // 기절·잠 효과는 체력과 상관없이 바로 기절시킨다
                if (b.hp <= 0f || hit.stun > 0f || hit.sleep > 0f) Stun(b);
                hits?.Add(b.root);
                n++;
            }
            return n;
        }

        public bool ProjectileHit(Vector3 from, Vector3 to, float radius, out Vector3 point)
        {
            point = default;
            float best = float.MaxValue;
            foreach (var b in _birds)
            {
                if (!b.root || b.Stunned) continue;
                var p = Body(b);
                if (SkillRules.SegmentDistance(from, to, p) > radius + b.Reach) continue;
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
            foreach (var b in _birds)
                if (b.root && !b.Stunned) points.Add(Body(b));
        }

        public void CollectHealth(List<UnitHealth> into)
        {
            foreach (var b in _birds)
                if (b.root && !b.Stunned) into.Add(new UnitHealth(b.root, b.maxHp > 0f ? b.hp / b.maxHp : 1f));
        }
    }

    /// <summary>
    /// 데리고 나온 펫: 드래곤 뒤를 한 박자 늦게 따라 난다 (배가 고픈 펫은 둥지에 남는다).
    /// - 버프형(화물·유틸): 효과는 비행 수치(DragonCare.CurrentFlightParams)에 이미 들어가 있다.
    /// - 싸움 펫: 가까운 적(사냥꾼·둥지 몬스터·그리핀·네임드)을 쪼고, 드래곤이 참전한 전쟁이면 적 편 사람도 친다. 평소 마을 사람은 건드리지 않는다.
    /// - 사냥 펫: 가까운 야생 먹이(주인 없는 것, 물고기 아님)에 날아들어 비행 한 번에 value마리까지 대신 잡아 온다 (창고로).
    /// 네임드 펫은 네임드 모습을 작게, 예전 하늘 동물 펫은 그 모습으로 난다. 씬에 없으면 비행 씬이 열릴 때 스스로 생긴다.
    /// </summary>
    public class PetFollower : MonoBehaviour
    {
        /// <summary>사냥 펫이 먹이를 찾는 거리 (펫에서, m)와 한 번 잡고 다음까지 (초)</summary>
        public const float HuntRange = 45f, HuntInterval = 4f;
        const float SwoopTime = 0.6f;

        FlightSession _session;
        Pet _pet;
        Transform _body, _wingL, _wingR;
        NamedBody _named;
        Vector3 _vel;
        float _size = 1f;
        float _attackAt, _huntAt;
        int _hunted;
        FlightResult _huntFlight;
        Prey _swoop;
        float _swoopT;
        Vector3 _swoopFrom;
        readonly List<Vector3> _aim = new List<Vector3>();
        readonly List<Transform> _hits = new List<Transform>();

        /// <summary>지금 따라다니는 펫 (없으면 null)</summary>
        public Pet Pet => _pet;
        public int Attacks { get; private set; }
        /// <summary>이번 비행에서 사냥 펫이 잡아 온 수</summary>
        public int Hunted => _hunted;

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
            if (FindAnyObjectByType<PetFollower>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            new GameObject("PetFollower").AddComponent<PetFollower>()._session = session;
        }

        void Refresh()
        {
            Pet want = null;
            // 비행 중에는 나올 때 고른 펫을 그대로 둔다 (배고픔은 비행이 끝날 때 줄어든다)
            if (DragonCare.IsLoaded && DragonCare.State.pets != null)
                want = _session && _session.Current == FlightSession.State.Flying && _pet != null
                    ? _pet
                    : PetLogic.Sortie(DragonCare.State.pets, DragonCare.Upgrades.petSlots);
            if (want == _pet) return;
            _pet = want;
            if (_body) Destroy(_body.gameObject);
            _body = null;
            _named = null;
            _swoop = null;
            if (_pet == null || !_session || !_session.dragon) return;
            _size = PetLogic.PetSize(_pet.species);
            if (NamedLogic.IsNamed(_pet.species))
            {
                _named = NamedLook.Build(_pet.species, transform, _size);
                _body = _named.root;
            }
            else _body = SkyBirdLook.Build(transform, _pet.species, _size, out _wingL, out _wingR);
            _body.position = Seat(_session.dragon.transform, _size);
        }

        /// <summary>펫이 나는 자리: 드래곤 오른쪽 뒤 위. 큰 몸끼리 날개가 겹치지 않게 펫 크기만큼 더 떨어진다</summary>
        static Vector3 Seat(Transform dragon, float petSize)
        {
            float s = Mathf.Max(1f, dragon.localScale.x);
            return dragon.position - dragon.forward * (3.5f * s + petSize * 2f) + dragon.right * (2f * s + petSize * 2.6f) + Vector3.up * (1.5f * s + petSize * 0.6f);
        }

        void LateUpdate()
        {
            Refresh();
            if (!_body || _pet == null) return;
            var dragon = _session.dragon;
            if (_session.Result != _huntFlight)
            {
                _huntFlight = _session.Result;
                _hunted = 0;
            }

            if (_swoop) Swoop(dragon);
            else
            {
                Vector3 seat = Seat(dragon.transform, _size);
                _body.position = Vector3.SmoothDamp(_body.position, seat, ref _vel, 0.35f);
                if (_vel.sqrMagnitude > 0.5f) _body.rotation = Quaternion.Slerp(_body.rotation, Quaternion.LookRotation(_vel), 6f * Time.deltaTime);
                else _body.rotation = Quaternion.Slerp(_body.rotation, dragon.transform.rotation, 4f * Time.deltaTime);
            }
            if (_named != null) NamedLook.Animate(_named, Time.time, false);
            else SkyBirdLook.Flap(_wingL, _wingR, Time.time * 13f, 38f);

            if (GamePause.IsPaused || !dragon.IsFlying || _session.Current != FlightSession.State.Flying) return;
            if (_pet.kind == PetKind.Attack && Time.time >= _attackAt)
            {
                _attackAt = Time.time + PetLogic.AttackInterval;
                Peck();
            }
            else if (_pet.kind == PetKind.Hunter && !_swoop && Time.time >= _huntAt && _hunted < Mathf.RoundToInt(_pet.value))
            {
                _huntAt = Time.time + HuntInterval;
                StartHunt();
            }
        }

        /// <summary>싸움 펫: 가장 가까운 적 하나를 쪼아 피해를 준다 (하늘 동물·마을 사람은 빼고, 참전한 전쟁의 적 편은 친다)</summary>
        void Peck()
        {
            _aim.Clear();
            foreach (var t in SkillTargets.All)
                if (!(t is SkyCritters) && !(t is TribeSkillTarget)) t.CollectAimPoints(_aim);
            Vector3 from = _body.position;
            float best = PetLogic.AttackRange * PetLogic.AttackRange;
            Vector3 target = default;
            bool found = false;
            foreach (var p in _aim)
            {
                float d = (p - from).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                target = p;
                found = true;
            }
            // 참전한 전쟁: 더 가까운 적 편 사람이 있으면 그쪽을 친다
            var tribes = DragonRecipe.Tribes.TribeWorld.Instance;
            DragonRecipe.Tribes.TribeMember foe = null;
            if (tribes && tribes.PetTarget(from, PetLogic.AttackRange, out var m) && (m.transform.position - from).sqrMagnitude < best)
            {
                foe = m;
                target = m.transform.position + Vector3.up;
                found = true;
            }
            if (!found) return;

            Attacks++;
            var color = PetLogic.SpeciesColor(_pet.species);
            SkillFx.Puff(from, (target - from) / 0.25f, 0.5f * _size, 0.2f, 0.25f, color);
            if (foe) tribes.PetStrike(foe);
            else
            {
                var area = SkillArea.Sphere(target, 1.5f);
                var hit = new SkillHit { damage = _pet.value };
                foreach (var t in SkillTargets.All)
                {
                    if (t is SkyCritters || t is TribeSkillTarget) continue;
                    _hits.Clear();
                    t.ApplySkill(area, hit, _hits);
                }
            }
            SkillFx.Burst(target, color, 0.9f);
        }

        /// <summary>사냥 펫: 가까운 야생 먹이 하나에 날아든다</summary>
        void StartHunt()
        {
            var spawner = _session.spawner;
            if (!spawner) return;
            Prey best = null;
            float bestD = HuntRange * HuntRange;
            foreach (var p in spawner.All)
            {
                if (!p || !p.IsAvailable || p.Owner != null || p.IsFish) continue;
                float d = (p.transform.position - _body.position).sqrMagnitude;
                if (d >= bestD) continue;
                bestD = d;
                best = p;
            }
            if (!best) return;
            _swoop = best;
            _swoopT = 0f;
            _swoopFrom = _body.position;
        }

        void Swoop(DragonFlightController dragon)
        {
            _swoopT += Time.deltaTime / SwoopTime;
            if (!_swoop || !_swoop.IsAvailable)
            {
                _swoop = null;
                return;
            }
            var at = _swoop.transform.position + Vector3.up * _size * 0.4f;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_swoopT));
            var p = Vector3.Lerp(_swoopFrom, at, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 4f;
            var dir = p - _body.position;
            _body.position = p;
            if (dir.sqrMagnitude > 0.001f) _body.rotation = Quaternion.Slerp(_body.rotation, Quaternion.LookRotation(dir), 10f * Time.deltaTime);
            if (_swoopT < 1f) return;
            SkillFx.Burst(_swoop.transform.position, PetLogic.SpeciesColor(_pet.species), 1.2f);
            _session.AddPetCatch(_swoop);
            _hunted++;
            _swoop = null;
            _vel = Vector3.zero;
        }
    }
}
