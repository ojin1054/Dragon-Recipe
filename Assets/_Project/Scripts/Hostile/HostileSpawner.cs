using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Hostile
{
    /// <summary>
    /// [임시] 비행 구역에 드래곤을 공격하는 적을 배치한다.
    /// - 사냥꾼 무리: 땅에 모여 있다가 드래곤이 다가오면 시위를 당겨(활이 들리고 화살촉이 빨개짐) 앞질러 쏜다.
    ///   드래곤이 낮게 덮치면 흩어져 달아난다.
    /// - 그리핀: 자기 자리 상공을 맴돌다 드래곤이 다가오면 눈이 빨개지며 쫓아와 문다. 물고 나면 잠깐 물러난다.
    /// 프리미티브로만 만든 자리표시용이고 콜라이더가 없어 드래곤 충돌 판정에 걸리지 않는다.
    /// 씬에 없으면 비행 씬(FlightSession)이 열릴 때 스스로 붙는다.
    /// </summary>
    public partial class HostileSpawner : MonoBehaviour
    {
        public FlightSession session;
        [Tooltip("배치 구역을 따라갈 먹이 스포너 (비우면 session.spawner)")]
        public PreySpawner area;
        public HostileParams settings = new HostileParams();

        class Hunter
        {
            public Transform root;
            public Transform bow;
            public Renderer tip;
            public Vector3 home;
            public float groundY;
            public float reload;
            public float aim; // > 0: 시위 당기는 중
            public float fleeUntil;
            public Vector3 fleeDir;
            /// <summary>이 녀석의 수치 (둥지 몬스터는 제 것, 사냥꾼은 settings)</summary>
            public HostileParams p;
            /// <summary>둥지 몬스터: 쏘는 것의 모양·색, 입(쏘는 자리), 조준할 때 들썩이는 몸</summary>
            public BeastShot shot;
            public Transform muzzle, body;
            public Vector3 bodyRest;
            /// <summary>마을 도움 요청으로 세운 무리 번호 (0 = 보통 사냥꾼). 겁먹으면 돌아오지 않고 떠난다</summary>
            public int quest;
            public bool scared;
        }

        class Monster
        {
            public Transform root;
            public Transform wingL, wingR;
            public Renderer[] eyes;
            public Vector3 home;
            public Vector3 forward;
            public float retreatUntil;
            public float circlePhase;
            public bool chasing;
            public HostileRules.GriffinChase chase;
            /// <summary>헛물고 지나쳐 크게 도는 중 (몸이 휘청인다)</summary>
            public bool recovering;
            /// <summary>드래곤이 물속에 숨어 놓쳤다: 들어간 자리(searchAt) 위를 searchUntil까지 서성인다</summary>
            public bool searching;
            public float searchUntil;
            public Vector3 searchAt;
            /// <summary>이 녀석의 수치 (둥지 몬스터는 제 것, 그리핀은 settings)</summary>
            public HostileParams p;
            /// <summary>날갯짓 (느릴 때·쫓을 때 빠르기, 폭 도)</summary>
            public float flapSlow = 9f, flapFast = 18f, flapAmp = 40f;
            public Color eyeIdle = EyeIdle, eyeAngry = EyeAngry;
            /// <summary>둥지 몬스터 (멀면 쉰다)</summary>
            public bool beast;
        }

        class Arrow
        {
            public Transform t;
            public Vector3 velocity;
            public float age;
            public bool stuck;
            public float damage;
            /// <summary>몬스터가 뱉은 덩어리: 꽂히지 않고 땅에 닿으면 터진다</summary>
            public BeastShot orb;
        }

        static readonly Color TipIdle = new Color(0.55f, 0.55f, 0.6f);
        static readonly Color TipAim = new Color(1f, 0.15f, 0.1f);
        static readonly Color EyeIdle = new Color(1f, 0.85f, 0.3f);
        static readonly Color EyeAngry = new Color(1f, 0.05f, 0.05f);
        static readonly Color[] Tunics =
        {
            new Color(0.55f, 0.2f, 0.18f), new Color(0.25f, 0.35f, 0.6f),
            new Color(0.3f, 0.45f, 0.25f), new Color(0.5f, 0.4f, 0.25f)
        };

        static Material _mat;
        static Material _trailMat;

        readonly List<Hunter> _hunters = new List<Hunter>();
        readonly List<Monster> _monsters = new List<Monster>();
        readonly List<Arrow> _arrows = new List<Arrow>();
        bool _built;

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
            if (FindAnyObjectByType<HostileSpawner>()) return;
            if (FindAnyObjectByType<DragonRecipe.Tribes.WarMap>()) return; // 전쟁 맵은 종족 군대만
            var session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            var go = new GameObject("Hostiles");
            go.AddComponent<HostileSpawner>().session = session;
        }

        // ───────── 수명 ─────────

        void Start()
        {
            if (!session) session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            if (!area) area = session.spawner;
            session.StateChanged += OnStateChanged;
            Build();
            // 둥지마다 그 풍토의 몬스터 (둥지 세계가 있는 비행 씬에서만)
            if (DragonRecipe.Nests.NestWorld.Active) StartCoroutine(SpawnBeasts());
        }

        void OnDestroy()
        {
            if (session) session.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(FlightSession.State s)
        {
            if (s == FlightSession.State.Ready) ResetAll(); // 다시 날기: 처음 자리로
        }

        /// <summary>모든 적을 처음 자리로 되돌리고 날아가던 화살을 지운다</summary>
        public void ResetAll()
        {
            if (!_built) return;
            foreach (var a in _arrows)
                if (a.t) Destroy(a.t.gameObject);
            _arrows.Clear();
            ClearQuestHunters();
            ResetSkillStatus();
            foreach (var h in _hunters)
            {
                h.root.position = new Vector3(h.home.x, h.groundY, h.home.z);
                h.aim = 0f;
                h.fleeUntil = -1f;
                h.reload = Random.Range(0f, h.p.hunterReloadMax);
            }
            foreach (var m in _monsters)
            {
                m.root.position = m.home;
                m.forward = Vector3.forward;
                m.retreatUntil = -1f;
                m.chasing = false;
                m.searching = false;
            }
        }

        void Update()
        {
            if (!_built || !session || GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            var dragon = session.dragon;
            bool active = session.Current == FlightSession.State.Flying && dragon && dragon.IsFlying;
            Vector3 target = dragon ? dragon.Model.Position : Vector3.zero;
            Vector3 targetVel = dragon ? dragon.Model.Velocity : Vector3.zero;
            float hitRadius = dragon ? dragon.collisionRadius * dragon.transform.localScale.x + 0.5f : 1f;

            // 둥지 몬스터는 드래곤이 멀면 쉰다 (여러 둥지에 흩어져 있다)
            Vector3 near = dragon ? dragon.transform.position : target;
            foreach (var h in _hunters)
            {
                if (!h.root) continue; // 떠나 버린 퀘스트 사냥꾼
                if (h.shot != null && FarAway(h.root.position, near)) continue;
                float hd = dt;
                if (!SkillHoldHunter(h, ref hd)) UpdateHunter(h, hd, active, target, targetVel); // 스킬 기절·잠·쓰러짐·둔화
            }
            foreach (var m in _monsters)
            {
                if (m.beast && !m.chasing && FarAway(m.root.position, near)) continue;
                float md = dt;
                if (!SkillHoldMonster(m, ref md)) UpdateMonster(m, md, active, dragon, target, hitRadius);
            }
            UpdateArrows(dt, active, dragon, target, hitRadius);
        }

        /// <summary>둥지 몬스터가 쉬는 거리 (m)</summary>
        const float BeastSleepDistance = 480f;

        static bool FarAway(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz > BeastSleepDistance * BeastSleepDistance;
        }

        // ───────── 사냥꾼 ─────────

        void UpdateHunter(Hunter h, float dt, bool active, Vector3 target, Vector3 targetVel)
        {
            var p = h.p;
            Vector3 pos = h.root.position;

            if (active && HostileRules.Frightened(pos, target, p) && Time.time >= h.fleeUntil)
            {
                // 낮게 덮치면 겁먹고 흩어진다
                Vector3 away = pos - target;
                away.y = 0f;
                var rnd = Random.insideUnitCircle.normalized;
                h.fleeDir = away.sqrMagnitude > 0.01f ? away.normalized : new Vector3(rnd.x, 0f, rnd.y);
                h.fleeUntil = Time.time + p.hunterFleeTime;
                h.aim = 0f;
                h.scared = true;
            }
            if (h.quest > 0 && h.scared && Time.time >= h.fleeUntil)
            {
                // 마을 도움 요청의 사냥꾼: 한 번 겁먹고 달아나면 돌아오지 않는다
                Destroy(h.root.gameObject);
                h.root = null;
                return;
            }

            Vector3 move = Vector3.zero;
            float speed = 0f;
            Vector3 face = h.root.forward;
            bool fleeing = Time.time < h.fleeUntil;
            Vector3 toTarget = target - pos;

            if (fleeing)
            {
                move = h.fleeDir;
                speed = p.hunterFleeSpeed;
                face = move;
            }
            else if (active && toTarget.sqrMagnitude <= p.hunterRange * p.hunterRange)
            {
                face = new Vector3(toTarget.x, 0f, toTarget.z);
                if (h.aim > 0f)
                {
                    h.aim -= dt;
                    if (h.aim <= 0f)
                    {
                        Fire(h, target, targetVel);
                        h.reload = Random.Range(p.hunterReloadMin, p.hunterReloadMax);
                    }
                }
                else
                {
                    h.reload -= dt;
                    if (h.reload <= 0f) h.aim = p.hunterAimTime;
                }
            }
            else
            {
                h.aim = 0f;
                // 무리 자리로 천천히 돌아간다
                Vector3 back = h.home - pos;
                back.y = 0f;
                if (back.magnitude > 1f)
                {
                    move = back.normalized;
                    speed = p.hunterWalkSpeed;
                    face = move;
                }
            }

            if (speed > 0f)
            {
                pos += move * (speed * DragonFear.ScaleAt(pos) * dt);
                if (h.shot != null) pos = Leash(pos, h.home, BeastLeash); // 둥지 몬스터는 제 자리 둘레에서만
                else if (area) pos = area.ClampToArea(pos);
                pos.y = h.groundY;
                h.root.position = pos;
            }
            if (face.sqrMagnitude > 0.001f)
                h.root.rotation = Quaternion.Slerp(h.root.rotation, Quaternion.LookRotation(face), 6f * dt);

            // 시위를 당기는 동안 활이 들리고 화살촉이 빨개진다
            float draw = h.aim > 0f ? 1f - h.aim / Mathf.Max(0.01f, p.hunterAimTime) : 0f;
            if (h.bow)
            {
                float pitch = draw > 0f && active ? -Mathf.Clamp(Mathf.Atan2(toTarget.y, new Vector2(toTarget.x, toTarget.z).magnitude) * Mathf.Rad2Deg, -10f, 80f) : 60f;
                h.bow.localRotation = Quaternion.Slerp(h.bow.localRotation, Quaternion.Euler(pitch, 0f, 0f), 10f * dt);
            }
            if (h.shot != null)
            {
                if (h.tip) SetColor(h.tip, Color.Lerp(h.shot.idle, h.shot.color, draw));
                AnimateShooter(h, draw);
            }
            else if (h.tip) SetColor(h.tip, Color.Lerp(TipIdle, TipAim, draw));
        }

        void Fire(Hunter h, Vector3 target, Vector3 targetVel)
        {
            var p = h.p;
            Vector3 from = h.muzzle ? h.muzzle.position : h.bow ? h.bow.position : h.root.position + Vector3.up * 1.4f;
            if (h.shot != null)
            {
                FireOrb(h, from, target, targetVel);
                return;
            }
            HostileRules.LeadDirection(from, target, targetVel, p.arrowSpeed, out var dir);
            dir = Quaternion.Euler(Random.Range(-p.arrowSpread, p.arrowSpread), Random.Range(-p.arrowSpread, p.arrowSpread), 0f) * dir;

            var go = Part(PrimitiveType.Cube, "Arrow", null, Vector3.zero, new Vector3(0.07f, 0.07f, 1.1f), new Color(0.35f, 0.25f, 0.15f));
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir));
            go.transform.SetParent(transform, true);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = TrailMat;
            trail.time = 0.25f;
            trail.widthMultiplier = 0.12f;
            trail.startColor = new Color(1f, 0.9f, 0.8f, 0.8f);
            trail.endColor = new Color(1f, 0.9f, 0.8f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _arrows.Add(new Arrow { t = go.transform, velocity = dir * p.arrowSpeed, damage = p.arrowDamage });
        }

        void UpdateArrows(float dt, bool active, DragonFlightController dragon, Vector3 target, float hitRadius)
        {
            for (int i = _arrows.Count - 1; i >= 0; i--)
            {
                var a = _arrows[i];
                if (!a.t)
                {
                    _arrows.RemoveAt(i);
                    continue;
                }
                a.age += dt;
                if (a.age >= settings.arrowLifetime)
                {
                    Destroy(a.t.gameObject);
                    _arrows.RemoveAt(i);
                    continue;
                }
                if (a.stuck) continue;

                Vector3 from = a.t.position;
                Vector3 to = from + a.velocity * dt;
                if (active && HostileRules.SegmentDistance(from, to, target) <= hitRadius)
                {
                    // 명중: 체력 감소 + 몸이 움찔 (체력 바가 흔들리는 건 HUD가 처리)
                    dragon.ApplyDamage(a.damage);
                    if (dragon.IsFlying) dragon.Model.Jolt(Random.Range(-8f, 8f), Random.Range(-4f, 2f), 0f);
                    if (a.orb != null) Burst(a.orb, a.t.position);
                    Destroy(a.t.gameObject);
                    _arrows.RemoveAt(i);
                    continue;
                }
                if (Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (a.orb != null)
                    {
                        // 덩어리는 땅에 닿으면 터진다
                        Burst(a.orb, hit.point);
                        Destroy(a.t.gameObject);
                        _arrows.RemoveAt(i);
                        continue;
                    }
                    // 땅이나 나무에 꽂힘
                    a.t.position = hit.point;
                    a.stuck = true;
                    a.age = Mathf.Max(a.age, settings.arrowLifetime - 1.5f);
                    continue;
                }
                a.t.position = to;
            }
        }

        // ───────── 그리핀 ─────────

        void UpdateMonster(Monster m, float dt, bool active, DragonFlightController dragon, Vector3 target, float hitRadius)
        {
            var p = m.p;
            Vector3 pos = m.root.position;
            bool retreating = Time.time < m.retreatUntil;

            // 드래곤이 물속에 숨으면 보이지 않는다: 쫓던 그리핀은 들어간 자리 위를 서성이다 돌아간다
            bool hidden = active && dragon.IsUnderwater && !dragon.IsInLava; // 용암 속은 숨을 데가 아니다
            if (hidden && !m.searching && (m.chasing || retreating))
            {
                m.searching = true;
                m.searchUntil = Time.time + p.monsterSearchTime;
                m.searchAt = new Vector3(target.x, dragon.WaterSurfaceY + p.monsterSearchHeight, target.z);
                m.retreatUntil = -1f;
                retreating = false;
                m.chase = default;
            }
            if (m.searching && (!hidden || Time.time >= m.searchUntil)) m.searching = false; // 떠오르면 다시 쫓고, 시간이 다 되면 돌아간다

            m.chasing = active && !hidden && !retreating && HostileRules.ShouldChase(pos, m.home, target, p);

            Vector3 desired;
            float speed;
            float turnRate = p.monsterTurnRate;
            m.recovering = false;
            if (!m.chasing && !retreating && Time.time >= m.chase.recoverUntil) m.chase = default;
            if (m.chasing)
            {
                Vector3 to = target - pos;
                Vector3 vel = dragon ? dragon.Model.Velocity : Vector3.zero;
                // 멀면 쫓고, 가까우면 덤벼든다. 덤벼드는 중엔 거의 못 돌아서 급선회하면 헛물고 지나친다
                var move = HostileRules.PlanChase(ref m.chase, pos, m.forward, target, vel, Time.time, p,
                    out desired, out speed, out turnRate);
                m.recovering = move == HostileRules.GriffinMove.Recover;
                if (!m.recovering && to.magnitude <= p.biteRange + hitRadius)
                {
                    dragon.ApplyDamage(p.biteDamage);
                    if (dragon.IsFlying) dragon.Model.Jolt(Random.value < 0.5f ? -20f : 20f, -6f, 0f);
                    m.retreatUntil = Time.time + p.monsterRetreatTime;
                    m.chase = default;
                }
            }
            else if (retreating)
            {
                // 물고 나서 위로 빠져나간다
                desired = (pos - target).normalized + Vector3.up;
                speed = p.monsterChaseSpeed;
            }
            else if (m.searching)
            {
                // 드래곤이 들어간 물 위를 천천히 맴돌며 내려다본다
                m.circlePhase += dt * p.monsterSearchSpeed / Mathf.Max(1f, p.monsterSearchRadius);
                Vector3 ring = m.searchAt + new Vector3(Mathf.Cos(m.circlePhase), 0f, Mathf.Sin(m.circlePhase)) * p.monsterSearchRadius;
                desired = ring - pos;
                speed = Vector3.Distance(pos, m.searchAt) > p.monsterSearchRadius * 2f ? p.monsterChaseSpeed : p.monsterSearchSpeed;
            }
            else
            {
                // 자기 자리 상공을 맴돈다
                m.circlePhase += dt * p.monsterIdleSpeed / Mathf.Max(1f, p.monsterCircleRadius);
                Vector3 ring = m.home + new Vector3(Mathf.Cos(m.circlePhase), 0f, Mathf.Sin(m.circlePhase)) * p.monsterCircleRadius;
                desired = ring - pos;
                speed = Vector3.Distance(pos, m.home) > p.monsterCircleRadius * 2f ? p.monsterChaseSpeed : p.monsterIdleSpeed;
            }

            m.forward = HostileRules.Steer(m.forward, desired, turnRate * dt);
            pos += m.forward * (speed * DragonFear.ScaleAt(pos) * dt);
            // 땅 속으로 파고들지 않게
            if (Physics.Raycast(pos + Vector3.up * 50f, Vector3.down, out var ground, 100f, ~0, QueryTriggerInteraction.Ignore))
                pos.y = Mathf.Max(pos.y, ground.point.y + 1.5f);
            m.root.position = pos;
            m.root.rotation = Quaternion.LookRotation(m.forward);
            // 헛물고 지나치면 몸이 휘청이며 크게 돈다
            if (m.recovering) m.root.rotation *= Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 9f + m.circlePhase) * 28f);
            // 서성이는 동안 고개를 숙이고 두리번거린다
            else if (m.searching) m.root.rotation *= Quaternion.Euler(18f, Mathf.Sin(Time.time * 2.3f + m.circlePhase) * 30f, 0f);

            // 날갯짓: 쫓을 때 더 빠르게
            float flap = Mathf.Sin(Time.time * (m.chasing ? m.flapFast : m.flapSlow) + m.circlePhase) * m.flapAmp;
            if (m.wingL) m.wingL.localRotation = Quaternion.Euler(0f, 0f, flap);
            if (m.wingR) m.wingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
            var eye = m.chasing ? m.eyeAngry : m.eyeIdle;
            foreach (var e in m.eyes) SetColor(e, eye);
        }

        // ───────── 배치 ─────────

        void Build()
        {
            if (_built) return;
            _built = true;
            var p = settings;
            ApplyNestDanger(p);
            for (int g = 0; g < p.hunterGroups; g++)
            {
                if (!FindGround(out var center)) continue;
                int size = Random.Range(p.hunterGroupMin, p.hunterGroupMax + 1);
                MakeCamp(center);
                for (int i = 0; i < size; i++)
                {
                    var off = Random.insideUnitCircle * p.hunterGroupSpread;
                    var at = center + new Vector3(off.x, 0f, off.y);
                    var hunter = MakeHunter(at, center.y);
                    hunter.p = settings;
                    _hunters.Add(hunter);
                }
            }
            for (int i = 0; i < p.monsterCount; i++)
            {
                if (!FindGround(out var g)) continue;
                var griffin = MakeMonster(g + Vector3.up * p.monsterHoverHeight);
                griffin.p = settings;
                _monsters.Add(griffin);
            }
            ResetAll();
        }

        /// <summary>
        /// 고른 둥지의 위험도: 그리핀 수(고향·가까운 둥지는 없음), 사냥꾼 무리, 피해·그리핀 속도 배율.
        /// 비행 씬에 둥지 세계(NestWorld)가 없으면 그대로 둔다
        /// </summary>
        static void ApplyNestDanger(HostileParams p)
        {
            var site = DragonRecipe.Nests.NestWorld.Site;
            if (site == null) return;
            p.monsterCount = Mathf.Max(0, site.griffins);
            p.hunterGroups = Mathf.Max(p.hunterGroups, site.hunterGroups);
            p.arrowDamage *= site.damageScale;
            p.biteDamage *= site.damageScale;
            p.monsterChaseSpeed *= site.griffinSpeedScale;
            p.monsterLungeSpeed *= site.griffinSpeedScale;
        }

        /// <summary>적을 둘 땅: 야생 동물 구역(고른 둥지 둘레) 안, 출발 둥지에서 떨어진 곳</summary>
        bool FindGround(out Vector3 point)
        {
            Vector3 center = area ? area.WildCenter : new Vector3(0, 0, 200);
            Vector2 half = (area ? area.WildSize : new Vector2(300, 340)) * 0.5f;
            Vector3 keep = area ? area.KeepOutCenter : Vector3.zero;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var p = new Vector3(center.x + Random.Range(-half.x, half.x), 200f, center.z + Random.Range(-half.y, half.y));
                if (new Vector2(p.x - keep.x, p.z - keep.z).magnitude < settings.keepOutRadius) continue;
                if (!Physics.Raycast(p, Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.95f || hit.point.y > 1f) continue; // 나무/바위/절벽 위는 제외
                point = hit.point;
                return true;
            }
            point = default;
            return false;
        }

        Transform MakeCamp(Vector3 at)
        {
            var camp = new GameObject("HunterCamp").transform;
            camp.SetParent(transform, false);
            camp.position = at;
            // 모닥불과 천막
            Part(PrimitiveType.Cube, "Fire", camp, new Vector3(0, 0.25f, 0), new Vector3(0.6f, 0.5f, 0.6f), new Color(1f, 0.5f, 0.1f))
                .transform.localRotation = Quaternion.Euler(0, 45f, 0);
            var tent = Part(PrimitiveType.Cube, "Tent", camp, new Vector3(3f, 0.9f, 2f), new Vector3(2.2f, 2.2f, 3f), new Color(0.75f, 0.68f, 0.5f));
            tent.transform.localRotation = Quaternion.Euler(0, 20f, 45f);
            return camp;
        }

        Hunter MakeHunter(Vector3 at, float groundY)
        {
            var root = new GameObject("Hunter").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(new Vector3(at.x, groundY, at.z), Quaternion.Euler(0, Random.Range(0f, 360f), 0));
            var tunic = Tunics[Random.Range(0, Tunics.Length)];
            Part(PrimitiveType.Capsule, "Body", root, new Vector3(0, 0.75f, 0), new Vector3(0.55f, 0.75f, 0.45f), tunic);
            Part(PrimitiveType.Sphere, "Head", root, new Vector3(0, 1.7f, 0), Vector3.one * 0.38f, new Color(0.93f, 0.75f, 0.6f));

            // 활 (팔 위치를 축으로 들어 올린다)
            var bow = new GameObject("Bow").transform;
            bow.SetParent(root, false);
            bow.localPosition = new Vector3(0.3f, 1.3f, 0.15f);
            bow.localRotation = Quaternion.Euler(60f, 0, 0);
            Part(PrimitiveType.Cube, "Limb", bow, new Vector3(0, 0, 0.35f), new Vector3(0.06f, 1.1f, 0.06f), new Color(0.4f, 0.27f, 0.12f));
            var tip = Part(PrimitiveType.Cube, "ArrowTip", bow, new Vector3(0, 0, 0.75f), new Vector3(0.12f, 0.12f, 0.25f), TipIdle);

            return new Hunter { root = root, bow = bow, tip = tip.GetComponent<Renderer>(), home = root.position, groundY = groundY };
        }

        /// <summary>그리핀: 독수리 머리·날개·앞발톱에 사자 몸통·꼬리. 앞(+z)을 보고 난다</summary>
        Monster MakeMonster(Vector3 home)
        {
            var root = new GameObject("Griffin").transform;
            root.SetParent(transform, false);
            root.position = home;
            var fur = new Color(0.78f, 0.58f, 0.28f);      // 사자 몸통
            var furDark = new Color(0.55f, 0.38f, 0.18f);
            var feather = new Color(0.95f, 0.93f, 0.86f);  // 독수리 머리·가슴 깃
            var beak = new Color(0.98f, 0.76f, 0.18f);
            var wingColor = new Color(0.5f, 0.33f, 0.17f);

            // 사자 몸통과 뒷다리, 꼬리
            Part(PrimitiveType.Sphere, "Body", root, new Vector3(0, 0, -0.1f), new Vector3(1.2f, 1.05f, 2f), fur);
            Part(PrimitiveType.Sphere, "Haunch", root, new Vector3(0, -0.05f, -0.75f), new Vector3(1.15f, 1f, 1f), furDark);
            foreach (int side in new[] { -1, 1 })
                Part(PrimitiveType.Capsule, "HindLeg", root, new Vector3(side * 0.38f, -0.55f, -0.85f), new Vector3(0.28f, 0.42f, 0.28f), furDark)
                    .transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
            Part(PrimitiveType.Cube, "Tail", root, new Vector3(0, 0.1f, -1.55f), new Vector3(0.12f, 0.12f, 1f), furDark)
                .transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            Part(PrimitiveType.Sphere, "TailTuft", root, new Vector3(0, 0.28f, -2.05f), Vector3.one * 0.32f, new Color(0.35f, 0.22f, 0.1f));

            // 독수리 가슴 깃·머리·부리
            Part(PrimitiveType.Sphere, "Chest", root, new Vector3(0, 0.1f, 0.65f), new Vector3(1.05f, 1.05f, 1f), feather);
            Part(PrimitiveType.Sphere, "Head", root, new Vector3(0, 0.5f, 1.2f), Vector3.one * 0.72f, feather);
            Part(PrimitiveType.Cube, "Beak", root, new Vector3(0, 0.42f, 1.62f), new Vector3(0.24f, 0.2f, 0.4f), beak);
            Part(PrimitiveType.Cube, "BeakHook", root, new Vector3(0, 0.3f, 1.8f), new Vector3(0.16f, 0.22f, 0.12f), beak)
                .transform.localRotation = Quaternion.Euler(25f, 0f, 0f);
            foreach (int side in new[] { -1, 1 })
                Part(PrimitiveType.Cube, "EarTuft", root, new Vector3(side * 0.22f, 0.9f, 1.02f), new Vector3(0.1f, 0.3f, 0.12f), wingColor)
                    .transform.localRotation = Quaternion.Euler(-20f, 0f, side * -18f);
            var eyes = new[]
            {
                Part(PrimitiveType.Sphere, "EyeL", root, new Vector3(-0.24f, 0.6f, 1.45f), Vector3.one * 0.17f, EyeIdle).GetComponent<Renderer>(),
                Part(PrimitiveType.Sphere, "EyeR", root, new Vector3(0.24f, 0.6f, 1.45f), Vector3.one * 0.17f, EyeIdle).GetComponent<Renderer>()
            };

            // 독수리 앞발톱 (앞으로 뻗어 움켜쥐려는 자세)
            foreach (int side in new[] { -1, 1 })
            {
                Part(PrimitiveType.Capsule, "ForeLeg", root, new Vector3(side * 0.36f, -0.5f, 0.75f), new Vector3(0.2f, 0.4f, 0.2f), beak)
                    .transform.localRotation = Quaternion.Euler(-50f, 0f, 0f);
                Part(PrimitiveType.Cube, "Talons", root, new Vector3(side * 0.36f, -0.78f, 1.08f), new Vector3(0.3f, 0.1f, 0.34f), new Color(0.2f, 0.18f, 0.16f));
            }

            var wingL = MakeGriffinWing(root, "WingL", -1);
            var wingR = MakeGriffinWing(root, "WingR", 1);

            return new Monster
            {
                root = root, wingL = wingL, wingR = wingR, eyes = eyes, home = home,
                forward = Vector3.forward, circlePhase = Random.Range(0f, Mathf.PI * 2f)
            };
        }

        /// <summary>깃털 날개: 안쪽은 갈색, 끝은 밝은 깃 세 가닥</summary>
        Transform MakeGriffinWing(Transform root, string name, int side)
        {
            var w = new GameObject(name).transform;
            w.SetParent(root, false);
            w.localPosition = new Vector3(side * 0.5f, 0.35f, 0.15f);
            DragonRecipe.Nests.LandscapeArt.Place("GriffinFlight", w, Vector3.zero, Quaternion.identity, new Vector3(side * 3.2f, 1f, 1.65f));
            return w;
        }

        // ───────── 경계 표시용 (AwarenessMarks) ─────────

        public int GriffinCount => _monsters.Count;

        /// <summary>
        /// i번째 그리핀이 드래곤을 어떻게 보고 있는지.
        /// alerted = 쫓아오는 중 (!), suspicious = 가까워져서 의심하는 중 (?). 쓰러졌거나 물고 물러나는 중이면 둘 다 false
        /// </summary>
        public Transform Griffin(int i, Vector3 dragon, out bool suspicious, out bool alerted)
        {
            suspicious = alerted = false;
            var m = _monsters[i];
            if (!m.root || !m.root.gameObject.activeInHierarchy) return m.root;
            alerted = m.chasing;
            // 물속에 숨은 드래곤을 찾아 서성이는 동안에도 ?
            suspicious = !alerted && (m.searching || Time.time >= m.retreatUntil
                         && HostileRules.Suspects(m.root.position, m.home, dragon, m.p));
            return m.root;
        }

        GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            // 즉시 제거: 드래곤 SphereCast·배치 Raycast에 걸리지 않게
            DestroyImmediate(go.GetComponent<Collider>());
            if (parent) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mat;
            SetColor(r, color);
            return go;
        }

        void SetColor(Renderer r, Color c)
        {
            DragonRecipe.Core.TintCache.Apply(r, c); // 색별 공유 머티리얼 (PropertyBlock은 SRP Batcher를 끊는다)
        }

        static Material Mat
        {
            get
            {
                if (_mat) return _mat;
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) shader = Shader.Find("Standard");
                _mat = new Material(shader) { name = "HostileTemp" };
                if (_mat.HasProperty("_Smoothness")) _mat.SetFloat("_Smoothness", 0.1f);
                return _mat;
            }
        }

        static Material TrailMat
        {
            get
            {
                if (_trailMat) return _trailMat;
                var shader = Shader.Find("Sprites/Default");
                if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
                _trailMat = new Material(shader) { name = "ArrowTrailTemp" };
                return _trailMat;
            }
        }
    }
}
