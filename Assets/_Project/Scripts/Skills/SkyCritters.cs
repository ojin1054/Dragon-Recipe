using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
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
            var color = PetLogic.SpeciesColor(species);
            var dark = Color.Lerp(color, Color.black, 0.22f);
            var light = Color.Lerp(color, Color.white, 0.4f);
            var root = new GameObject("SkyBeast_" + species).transform;
            if (parent) root.SetParent(parent, false);
            switch (species)
            {
                case "storm_roc": Roc(root, size, color, dark, light, out wingL, out wingR); break;
                case "cloud_wyvern": Wyvern(root, size, color, dark, light, out wingL, out wingR); break;
                case "moon_bat": Bat(root, size, color, dark, light, out wingL, out wingR); break;
                default: Ray(root, size, color, dark, light, out wingL, out wingR); break;
            }
            return root;
        }

        static GameObject Part(PrimitiveType type, string name, Transform root, float size, Vector3 pos, Vector3 scale, Color c, Vector3 euler = default)
        {
            var go = SkillFx.Shape(type, name, root, pos * size, scale * size, c);
            if (euler != default) go.transform.localRotation = Quaternion.Euler(euler);
            return go;
        }

        /// <summary>크고 멍한 눈 한 쌍 (흰자 + 한쪽으로 쏠린 눈동자)</summary>
        static void Eyes(Transform root, float s, Vector3 at, float gap, float r)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var p = at + new Vector3(side * gap, 0f, 0f);
                Part(PrimitiveType.Sphere, side < 0 ? "EyeL" : "EyeR", root, s, p, Vector3.one * r, Color.white);
                // 눈동자가 서로 다른 데를 본다 (멍한 얼굴)
                Part(PrimitiveType.Sphere, "Pupil", root, s, p + new Vector3(side * r * 0.12f, side * r * 0.1f, r * 0.36f), Vector3.one * r * 0.45f, new Color(0.08f, 0.08f, 0.1f));
            }
        }

        /// <summary>날개 한 장: 몸에 비해 짧고 뭉툭하다</summary>
        static Transform Wing(Transform root, int side, float size, Color color, float span, float chord, float y, float z)
        {
            var pivot = new GameObject(side < 0 ? "WingL" : "WingR").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(side * 0.3f, y, z) * size;
            Part(PrimitiveType.Sphere, "Flap", pivot, size, new Vector3(side * span * 0.5f, 0f, 0f), new Vector3(span, 0.1f, chord), color);
            return pivot;
        }

        /// <summary>둥실가오리: 납작한 빈대떡 몸, 짧은 꼬리</summary>
        static void Ray(Transform root, float s, Color c, Color dark, Color light, out Transform wingL, out Transform wingR)
        {
            Part(PrimitiveType.Sphere, "Body", root, s, Vector3.zero, new Vector3(1.2f, 0.4f, 1.3f), c);
            Part(PrimitiveType.Sphere, "Belly", root, s, new Vector3(0f, -0.1f, 0.05f), new Vector3(0.9f, 0.26f, 1f), light);
            Part(PrimitiveType.Cube, "Tail", root, s, new Vector3(0f, 0f, -0.95f), new Vector3(0.1f, 0.08f, 0.7f), dark, new Vector3(0f, 12f, 0f));
            Eyes(root, s, new Vector3(0f, 0.16f, 0.5f), 0.26f, 0.22f);
            wingL = Wing(root, -1, s, c, 0.9f, 0.9f, 0f, 0f);
            wingR = Wing(root, 1, s, c, 0.9f, 0.9f, 0f, 0f);
        }

        /// <summary>뚱보새: 공처럼 둥근 몸, 작은 머리, 뭉툭한 부리, 삐죽 솟은 깃 하나</summary>
        static void Roc(Transform root, float s, Color c, Color dark, Color light, out Transform wingL, out Transform wingR)
        {
            var beak = new Color(1f, 0.75f, 0.3f);
            Part(PrimitiveType.Sphere, "Body", root, s, Vector3.zero, new Vector3(1.05f, 1f, 1.2f), c);
            Part(PrimitiveType.Sphere, "Belly", root, s, new Vector3(0f, -0.15f, 0.2f), new Vector3(0.85f, 0.75f, 0.9f), light);
            Part(PrimitiveType.Sphere, "Head", root, s, new Vector3(0f, 0.45f, 0.6f), Vector3.one * 0.5f, c);
            Part(PrimitiveType.Sphere, "Beak", root, s, new Vector3(0f, 0.4f, 0.9f), new Vector3(0.2f, 0.14f, 0.26f), beak);
            Part(PrimitiveType.Cube, "Tuft", root, s, new Vector3(0.04f, 0.78f, 0.52f), new Vector3(0.05f, 0.22f, 0.05f), dark, new Vector3(0f, 0f, -18f));
            Part(PrimitiveType.Cube, "Tail", root, s, new Vector3(0f, 0.1f, -0.65f), new Vector3(0.3f, 0.06f, 0.3f), dark);
            Part(PrimitiveType.Cube, "FootL", root, s, new Vector3(-0.2f, -0.55f, 0.05f), new Vector3(0.08f, 0.18f, 0.14f), beak);
            Part(PrimitiveType.Cube, "FootR", root, s, new Vector3(0.2f, -0.55f, 0.05f), new Vector3(0.08f, 0.18f, 0.14f), beak);
            Eyes(root, s, new Vector3(0f, 0.55f, 0.78f), 0.17f, 0.18f);
            wingL = Wing(root, -1, s, dark, 0.75f, 0.6f, 0.1f, 0f);
            wingR = Wing(root, 1, s, dark, 0.75f, 0.6f, 0.1f, 0f);
        }

        /// <summary>꼬마 와이번: 몸에 비해 머리만 큰 새끼 비룡. 목이 짧고 꼬리가 통통하다</summary>
        static void Wyvern(Transform root, float s, Color c, Color dark, Color light, out Transform wingL, out Transform wingR)
        {
            Part(PrimitiveType.Sphere, "Body", root, s, Vector3.zero, new Vector3(0.8f, 0.75f, 1.1f), c);
            Part(PrimitiveType.Sphere, "Belly", root, s, new Vector3(0f, -0.14f, 0.1f), new Vector3(0.62f, 0.5f, 0.8f), light);
            Part(PrimitiveType.Sphere, "Head", root, s, new Vector3(0f, 0.38f, 0.75f), new Vector3(0.7f, 0.62f, 0.72f), c);
            Part(PrimitiveType.Sphere, "Snout", root, s, new Vector3(0f, 0.28f, 1.08f), new Vector3(0.36f, 0.26f, 0.3f), light);
            Part(PrimitiveType.Sphere, "NubL", root, s, new Vector3(-0.2f, 0.7f, 0.62f), Vector3.one * 0.14f, dark);
            Part(PrimitiveType.Sphere, "NubR", root, s, new Vector3(0.2f, 0.7f, 0.62f), Vector3.one * 0.14f, dark);
            Part(PrimitiveType.Sphere, "Tail", root, s, new Vector3(0f, -0.05f, -0.8f), new Vector3(0.34f, 0.3f, 0.8f), c);
            Eyes(root, s, new Vector3(0f, 0.5f, 1f), 0.22f, 0.22f);
            wingL = Wing(root, -1, s, dark, 0.85f, 0.7f, 0.15f, 0.05f);
            wingR = Wing(root, 1, s, dark, 0.85f, 0.7f, 0.15f, 0.05f);
        }

        /// <summary>졸린박쥐: 둥근 몸, 축 처진 큰 귀, 반쯤 감긴 눈</summary>
        static void Bat(Transform root, float s, Color c, Color dark, Color light, out Transform wingL, out Transform wingR)
        {
            Part(PrimitiveType.Sphere, "Body", root, s, Vector3.zero, new Vector3(0.9f, 0.9f, 1f), c);
            Part(PrimitiveType.Sphere, "Head", root, s, new Vector3(0f, 0.3f, 0.6f), Vector3.one * 0.62f, light);
            Part(PrimitiveType.Sphere, "EarL", root, s, new Vector3(-0.38f, 0.42f, 0.55f), new Vector3(0.22f, 0.5f, 0.1f), dark, new Vector3(0f, 0f, 70f));
            Part(PrimitiveType.Sphere, "EarR", root, s, new Vector3(0.38f, 0.42f, 0.55f), new Vector3(0.22f, 0.5f, 0.1f), dark, new Vector3(0f, 0f, -70f));
            Part(PrimitiveType.Sphere, "Nose", root, s, new Vector3(0f, 0.24f, 0.92f), Vector3.one * 0.12f, dark);
            Eyes(root, s, new Vector3(0f, 0.38f, 0.84f), 0.17f, 0.16f);
            // 반쯤 감긴 눈꺼풀
            Part(PrimitiveType.Cube, "LidL", root, s, new Vector3(-0.17f, 0.45f, 0.88f), new Vector3(0.2f, 0.07f, 0.14f), light);
            Part(PrimitiveType.Cube, "LidR", root, s, new Vector3(0.17f, 0.45f, 0.88f), new Vector3(0.2f, 0.07f, 0.14f), light);
            wingL = Wing(root, -1, s, dark, 0.95f, 0.8f, 0.1f, 0f);
            wingR = Wing(root, 1, s, dark, 0.95f, 0.8f, 0.1f, 0f);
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
    /// 조금 뒤 깨어나 다시 날아오른다. 떨어지는 중이든 땅에 누워 있든, 기절해 있는 동안 드래곤이 낚아채면(몸이 닿으면) 펫 둥지로 데려간다
    /// (펫 둥지 업그레이드로 자리가 있어야 한다). 씬에 없으면 비행 씬이 열릴 때 스스로 생긴다.
    /// </summary>
    public class SkyCritters : MonoBehaviour, ISkillTarget
    {
        public int count = 5;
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

        class Bird
        {
            public Transform root, wingL, wingR;
            public string species;
            public Vector3 center;
            public float radius, angle, dir, height, y, phase;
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

        /// <summary>기절한 새를 데려감</summary>
        public event System.Action<string> Captured;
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
            Vector3 center = spawner ? spawner.WildCenter : transform.position;
            center.y = 0f; // 높이(y)는 땅 높이 0 기준으로 따로 센다
            Vector2 half = (spawner ? spawner.WildSize : new Vector2(300f, 300f)) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                // 종을 골고루 섞는다
                string species = PetLogic.Species[i % PetLogic.Species.Length];
                var b = new Bird
                {
                    species = species,
                    size = PetLogic.SpeciesSize(species) * sizeScale,
                    maxHp = PetLogic.SpeciesHealth(species),
                    center = center + new Vector3(Random.Range(-half.x, half.x) * 0.7f, 0f, Random.Range(-half.y, half.y) * 0.7f),
                    radius = Random.Range(25f, 55f),
                    angle = Random.Range(0f, Mathf.PI * 2f),
                    dir = Random.value < 0.5f ? -1f : 1f,
                    height = Random.Range(minHeight, maxHeight),
                    phase = Random.Range(0f, 10f)
                };
                b.hp = b.maxHp;
                b.y = b.height;
                b.root = SkyBirdLook.Build(transform, b.species, b.size, out b.wingL, out b.wingR);
                Place(b);
                _birds.Add(b);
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
                    float reach = catchReach + body + b.Reach;
                    if (flying && (dragon.Model.Position - Body(b)).sqrMagnitude <= reach * reach && HasRoom())
                    {
                        Capture(b);
                        _birds.RemoveAt(i);
                    }
                    continue;
                }
                if (b.hp <= 0f)
                {
                    // 깨어남: 기운을 차리고 다시 날아오른다
                    b.hp = b.maxHp;
                    b.fall = 0f;
                    b.landed = false;
                }

                b.angle += b.dir * speed / Mathf.Max(1f, b.radius) * dt * DragonFear.ScaleAt(Body(b));
                // 뒤뚱뒤뚱: 위아래로 출렁이며 난다
                b.y = Mathf.MoveTowards(b.y, b.height + Mathf.Sin(Time.time * 1.6f + b.phase) * 2.5f, climbSpeed * dt);
                Place(b);
                var tangent = new Vector3(-Mathf.Sin(b.angle), 0f, Mathf.Cos(b.angle)) * b.dir;
                var look = Quaternion.LookRotation(tangent) * Quaternion.Euler(Mathf.Sin(Time.time * 1.6f + b.phase) * 10f, 0f, Mathf.Sin(Time.time * 2.3f + b.phase) * 14f);
                b.root.rotation = Quaternion.Slerp(b.root.rotation, look, 6f * dt);
                // 짧은 날개로 허둥지둥 퍼덕인다
                SkyBirdLook.Flap(b.wingL, b.wingR, Time.time * 13f + b.phase, 38f);
            }
        }

        /// <summary>펫 둥지에 자리가 남았는지 (이번 비행에서 잡아 둔 것까지 센다)</summary>
        bool HasRoom()
        {
            if (!DragonCare.IsLoaded || !_session) return false;
            DragonCare.State.pets ??= new PetState();
            return PetLogic.HasRoom(DragonCare.State.pets, DragonCare.Upgrades.petSlots, _session.Result.capturedPets.Count);
        }

        void Capture(Bird b)
        {
            _session.Result.capturedPets.Add(b.species);
            SkillFx.Burst(Body(b), PetLogic.SpeciesColor(b.species), b.size);
            Haptics.Pulse(0.5f);
            Captured?.Invoke(b.species);
            Destroy(b.root.gameObject);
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
    /// 데리고 나온 펫: 드래곤 뒤를 한 박자 늦게 따라 난다. 공격 펫은 가까운 적을 쪼고,
    /// 화물·유틸 펫의 효과는 비행 수치(DragonCare.CurrentFlightParams)에 이미 들어가 있다.
    /// 씬에 없으면 비행 씬이 열릴 때 스스로 생긴다.
    /// </summary>
    public class PetFollower : MonoBehaviour
    {
        FlightSession _session;
        Pet _pet;
        Transform _body, _wingL, _wingR;
        Vector3 _vel;
        float _size = 1f;
        float _attackAt;
        readonly List<Vector3> _aim = new List<Vector3>();
        readonly List<Transform> _hits = new List<Transform>();

        /// <summary>지금 따라다니는 펫 (없으면 null)</summary>
        public Pet Pet => _pet;
        public int Attacks { get; private set; }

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
            if (DragonCare.IsLoaded && DragonCare.State.pets != null)
                want = PetLogic.Active(DragonCare.State.pets, DragonCare.Upgrades.petSlots);
            if (want == _pet) return;
            _pet = want;
            if (_body) Destroy(_body.gameObject);
            _body = null;
            if (_pet == null || !_session || !_session.dragon) return;
            _size = PetLogic.PetSize(_pet.species);
            _body = SkyBirdLook.Build(transform, _pet.species, _size, out _wingL, out _wingR);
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
            Vector3 seat = Seat(dragon.transform, _size);
            _body.position = Vector3.SmoothDamp(_body.position, seat, ref _vel, 0.35f);
            if (_vel.sqrMagnitude > 0.5f) _body.rotation = Quaternion.Slerp(_body.rotation, Quaternion.LookRotation(_vel), 6f * Time.deltaTime);
            else _body.rotation = Quaternion.Slerp(_body.rotation, dragon.transform.rotation, 4f * Time.deltaTime);
            SkyBirdLook.Flap(_wingL, _wingR, Time.time * 13f, 38f);

            if (_pet.kind != PetKind.Attack || GamePause.IsPaused) return;
            if (!dragon.IsFlying || _session.Current != FlightSession.State.Flying || Time.time < _attackAt) return;
            _attackAt = Time.time + PetLogic.AttackInterval;
            Peck();
        }

        /// <summary>공격 펫: 가장 가까운 적 하나를 쪼아 피해를 준다 (기절한 하늘 동물은 건드리지 않는다)</summary>
        void Peck()
        {
            _aim.Clear();
            foreach (var t in SkillTargets.All)
                if (!(t is SkyCritters)) t.CollectAimPoints(_aim);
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
            if (!found) return;

            Attacks++;
            var color = PetLogic.SpeciesColor(_pet.species);
            SkillFx.Puff(from, (target - from) / 0.25f, 0.5f * _size, 0.2f, 0.25f, color);
            var area = SkillArea.Sphere(target, 1.5f);
            var hit = new SkillHit { damage = _pet.value };
            foreach (var t in SkillTargets.All)
            {
                if (t is SkyCritters) continue;
                _hits.Clear();
                t.ApplySkill(area, hit, _hits);
            }
            SkillFx.Burst(target, color, 0.9f);
        }
    }
}
