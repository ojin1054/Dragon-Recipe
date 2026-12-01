using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Hostile;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// [임시] 비행 맵의 세 종족 마을: 집과 깃발, 돌아다니는 주민, 병사, 전쟁터.
    /// - 깃발 색 = 호감도 단계 (빨강 적대 · 주황 경계 · 회색 중립 · 초록 우호 · 금색 숭배). 호감도가 바뀌면 번쩍인다.
    /// - 병사: 적대면 사거리 안에서, 경계면 마을 땅에 들어왔을 때 쏜다. 시위를 당기는 동안 무기 끝이 빨개진다.
    ///   사람 = 활, 오크 = 무겁고 아픈 창, 엘프 = 멀리서 정확한 저격.
    /// - 주민: 드래곤이 낮게 덮치면 흩어진다. 우호 이상이면 드래곤이 지나갈 때 펄쩍펄쩍 반긴다.
    /// - 전쟁 중이면 두 마을 사이에 전쟁터가 생기고 양쪽 병사가 서로 쏜다.
    /// 공격·스킬은 Hit / AttackArea / Stun / Knockback / ClearProjectilesIn으로.
    /// 프리미티브만 쓰고 콜라이더가 없어 드래곤 충돌 판정에 걸리지 않는다. 비행 씬에 스스로 붙는다.
    /// </summary>
    public partial class TribeWorld : MonoBehaviour
    {
        public static TribeWorld Instance { get; private set; }

        public FlightSession session;
        [Tooltip("배치 구역을 따라갈 먹이 스포너 (비우면 session.spawner)")]
        public PreySpawner area;

        [Header("마을 자리 (구역 가운데 기준, x/z)")]
        public Vector2 humanVillage = new Vector2(-95f, -40f);
        public Vector2 orcVillage = new Vector2(100f, 20f);
        public Vector2 elfVillage = new Vector2(0f, 120f);
        public int residentsPerVillage = 5;
        [Tooltip("전쟁터에 나가는 한 편의 병사 수")]
        public int warPartySize = 4;

        [Header("움직임")]
        public float wanderRadius = 12f;
        public float walkSpeed = 1.1f;
        public float fleeSpeed = 5.5f;
        public float fleeTime = 3f;
        [Tooltip("드래곤이 이만큼 가까이 낮게 오면 겁먹고 흩어진다")]
        public float frightRadius = 9f;
        [Tooltip("우호 이상일 때 드래곤이 이 거리 안을 지나가면 반긴다")]
        public float cheerRadius = 35f;
        [Tooltip("공격받아 쓰러져 있는 시간")]
        public float downTime = 6f;
        [Tooltip("엘프 땅: 엘프 마을에서 이 반경 안에서 사냥하면 엘프가 싫어한다")]
        public float elfLandRadius = 70f;

        class Village
        {
            public Tribe tribe;
            public Vector3 center;
            public Transform root;
            public Renderer flag;
            public float flash;
            public float shownRep;
            /// <summary>마을 테두리(울타리)까지의 거리 (m)</summary>
            public float radius = 22f;
        }

        class Projectile
        {
            public Transform t;
            public Vector3 velocity;
            public float age;
            public float damage;
            public bool stuck;
            public bool hurtsDragon;
            /// <summary>방어전: 이 종족의 침입자를 맞히면 쓰러뜨린다 (편든 쪽 병사가 쏜 화살)</summary>
            public bool hitsRaiders;
            public Tribe raiderTribe;
            /// <summary>전쟁 맵: 이 종족의 주민·병사를 맞히면 쓰러뜨린다 (침입자가 쏜 화살)</summary>
            public bool hitsAllies;
            public Tribe allyTribe;
        }

        static readonly Color TipIdle = new Color(0.55f, 0.55f, 0.6f);
        static readonly Color TipAim = new Color(1f, 0.12f, 0.08f);
        static Material _mat, _trailMat;

        [Header("마을 규모")]
        [Tooltip("대표 마을의 바깥 고리에 더 짓는 집 수 (안쪽 고리 6채는 그대로). 0이면 예전 크기")]
        public int outerHouses = 8;
        [Tooltip("커진 마을에 더 사는 주민 수")]
        public int extraResidents = 5;
        /// <summary>바깥 고리 집이 서는 거리 (마을 가운데에서, m)</summary>
        public const float OuterRingMin = 25f, OuterRingMax = 33f;

        readonly Village[] _villages = new Village[3];
        readonly List<TribeMember> _members = new List<TribeMember>();
        readonly List<Projectile> _projectiles = new List<Projectile>();
        Transform _membersRoot;
        bool _built;

        public IReadOnlyList<TribeMember> Members => _members;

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
            if (FindAnyObjectByType<TribeWorld>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            new GameObject("Tribes").AddComponent<TribeWorld>().session = session;
        }

        // ───────── 수명 ─────────

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (session)
            {
                session.StateChanged -= OnStateChanged;
                session.Caught -= OnCaught;
            }
            DragonCare.TribesChanged -= OnTribesChanged;
        }

        void Start()
        {
            if (!session) session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            if (!area) area = session.spawner;
            session.StateChanged += OnStateChanged;
            session.Caught += OnCaught;
            DragonCare.TribesChanged += OnTribesChanged;
            _homeNest = session.nest;
            _homeEdge = session.launchEdge;
            _warMap = WarMap.Current ? WarMap.Current : FindAnyObjectByType<WarMap>();
            if (LeaveWarMapIfNoWar()) return;
            Build();
            ApplyLaunchSite();
        }

        /// <summary>전쟁 맵인데 참전한 전쟁이 없으면(끝났거나 디버그로 지움) 평소 비행 맵으로 보낸다</summary>
        bool LeaveWarMapIfNoWar()
        {
            if (!_warMap) return false;
            var st = State;
            if (st == null || st.war.status == WarStatus.Joined) return false;
            SceneFlow.GoToFlight();
            return true;
        }

        static TribeState State => DragonCare.IsLoaded ? DragonCare.Tribes : null;
        static TribeSettings Settings => DragonCare.TribeSettings;

        void OnStateChanged(FlightSession.State s)
        {
            // 다시 날기: 바뀐 호감도·전쟁에 맞춰 주민과 병사를 새로 세운다
            if (s != FlightSession.State.Ready || !_built) return;
            if (LeaveWarMapIfNoWar()) return; // 전쟁이 끝난 뒤 다시 날기
            Populate();
            ApplyLaunchSite(); // 참전 중이면 편든 쪽 망루에서 출발
        }

        void OnTribesChanged()
        {
            var st = State;
            if (st == null) return;
            foreach (var v in _villages)
            {
                if (v == null) continue;
                float rep = TribeLogic.Reputation(st, v.tribe);
                if (!Mathf.Approximately(rep, v.shownRep)) v.flash = 1f;
                v.shownRep = rep;
            }
        }

        /// <summary>엘프 땅에서 먹이를 잡으면 엘프가 싫어한다</summary>
        void OnCaught(int combo)
        {
            var elf = _villages[(int)Tribe.Elf];
            if (elf == null || !session.dragon) return;
            Vector3 d = session.dragon.Model.Position - elf.center;
            if (new Vector2(d.x, d.z).magnitude <= elfLandRadius) DragonCare.ReportElfLandHunt();
        }

        /// <summary>호감도·전쟁이 바뀐 걸 바로 보이게 주민·병사·전쟁터를 다시 세운다 (디버그용)</summary>
        public void Repopulate()
        {
            if (!_built) return;
            Populate();
            ApplyLaunchSite();
        }

        // ───────── 공격·스킬용 API ─────────

        /// <summary>범위 안의 (쓰러지지 않은) 주민·병사</summary>
        public List<TribeMember> MembersIn(Vector3 center, float radius)
        {
            var list = new List<TribeMember>();
            float r2 = radius * radius;
            foreach (var m in _members)
                if (m && !m.IsDown && (m.transform.position - center).sqrMagnitude <= r2) list.Add(m);
            return list;
        }

        /// <summary>
        /// 드래곤이 주민·병사 하나를 공격함: 쓰러뜨리고 호감도에 반영한다.
        /// 이미 쓰러져 있으면 아무 일 없이 false
        /// </summary>
        public bool Hit(TribeMember m)
        {
            if (!KnockDown(m)) return false;
            DragonCare.ReportTribeAttack(m.Tribe, m.IsRaider ? Settings.raiderRepScale : 1f);
            return true;
        }

        /// <summary>범위 공격: 범위 안 주민·병사를 모두 쓰러뜨리고, 맞힌 종족마다 한 번씩 호감도에 반영. 맞힌 수</summary>
        public int AttackArea(Vector3 center, float radius)
        {
            int hit = 0;
            var count = new int[3];
            var civilian = new bool[3]; // 침입자가 아닌 주민·병사도 맞혔는지
            foreach (var m in MembersIn(center, radius))
            {
                if (!KnockDown(m)) continue;
                hit++;
                count[(int)m.Tribe]++;
                if (!m.IsRaider) civilian[(int)m.Tribe] = true;
            }
            // 종족마다 호감도는 한 번만, 승률 기여는 쓰러뜨린 수만큼
            foreach (var t in TribeLogic.All)
                if (count[(int)t] > 0)
                    DragonCare.ReportTribeAttack(t, civilian[(int)t] ? 1f : Settings.raiderRepScale, count[(int)t]);
            return hit;
        }

        /// <summary>기절·둔화: seconds 동안 움직이지도 쏘지도 못한다 (호감도에는 반영 안 함)</summary>
        public void Stun(TribeMember m, float seconds)
        {
            if (!m) return;
            m.stunUntil = Mathf.Max(m.stunUntil, Time.time + seconds);
            m.aim = 0f;
        }

        /// <summary>밀어내기 (m/s). 땅 위에서 미끄러지다 멈춘다</summary>
        public void Knockback(TribeMember m, Vector3 push)
        {
            if (!m) return;
            push.y = 0f;
            m.push += push;
        }

        /// <summary>범위 안에 날아가는 화살·창을 지운다. 지운 수</summary>
        public int ClearProjectilesIn(Vector3 center, float radius)
        {
            int n = 0;
            float r2 = radius * radius;
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                if (!p.t || p.stuck || (p.t.position - center).sqrMagnitude > r2) continue;
                Destroy(p.t.gameObject);
                _projectiles.RemoveAt(i);
                n++;
            }
            return n;
        }

        /// <summary>그 자리가 어느 종족 땅인지 (마을 둘레 territoryRadius 안). 아니면 false</summary>
        public bool TerritoryAt(Vector3 point, out Tribe tribe)
        {
            tribe = Tribe.Human;
            float best = float.MaxValue;
            float r = Settings.territoryRadius;
            foreach (var v in _villages)
            {
                if (v == null) continue;
                Vector3 d = point - v.center;
                float dist = new Vector2(d.x, d.z).magnitude;
                if (dist <= r && dist < best)
                {
                    best = dist;
                    tribe = v.tribe;
                }
            }
            return best < float.MaxValue;
        }

        bool KnockDown(TribeMember m)
        {
            if (!m || m.IsDown) return false;
            m.downUntil = Time.time + downTime;
            m.aim = 0f;
            m.fleeUntil = -1f;
            return true;
        }

        // ───────── 매 프레임 ─────────

        void Update()
        {
            if (!_built || !session || GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var st = State;
            if (st == null) return;

            var dragon = session.dragon;
            bool flying = session.Current == FlightSession.State.Flying && dragon && dragon.IsFlying;
            Vector3 target = dragon ? dragon.Model.Position : Vector3.zero;
            Vector3 targetVel = dragon ? dragon.Model.Velocity : Vector3.zero;
            float hitRadius = dragon ? dragon.collisionRadius * dragon.transform.localScale.x + 0.5f : 1f;

            foreach (var m in _members)
                if (m) UpdateMember(m, dt, st, flying, target, targetVel);
            UpdateDefense(dt, st, flying);
            UpdateProjectiles(dt, flying, dragon, target, hitRadius);
            UpdateFlags(dt, st);
        }

        void UpdateMember(TribeMember m, float dt, TribeState st, bool flying, Vector3 target, Vector3 targetVel)
        {
            var s = Settings;
            var tr = m.transform;
            Vector3 pos = tr.position;

            // 밀려남은 쓰러져 있어도 적용
            if (m.push.sqrMagnitude > 0.01f)
            {
                pos += m.push * dt;
                m.push = Vector3.MoveTowards(m.push, Vector3.zero, 12f * dt);
            }

            if (m.IsDown)
            {
                SetPose(m, pos, Quaternion.Euler(85f, tr.eulerAngles.y, 0f), 0f);
                Tint(m.tip, TipIdle);
                return;
            }
            if (m.IsStunned)
            {
                SetPose(m, pos, Quaternion.Euler(0f, tr.eulerAngles.y + 360f * dt, 0f), 0f); // 빙글빙글
                Tint(m.tip, TipIdle);
                return;
            }
            if (m.IsRaider)
            {
                UpdateRaider(m, dt, pos, flying, target, targetVel);
                return;
            }
            if (m.marcher)
            {
                UpdateMarcher(m, dt, pos);
                return;
            }

            Vector3 toTarget = target - pos;
            float flat = new Vector2(toTarget.x, toTarget.z).magnitude;
            var standing = TribeLogic.StandingOf(st, m.Tribe, s);
            var aggression = TribeLogic.AggressionOf(st, m.Tribe, s);

            // 낮게 덮치면 겁먹고 흩어진다 (적대 병사는 버티고 쏜다)
            bool brave = m.IsSoldier && aggression == Aggression.Full;
            if (flying && !brave && flat <= frightRadius && toTarget.y <= frightRadius && Time.time >= m.fleeUntil)
            {
                Vector3 away = pos - target;
                away.y = 0f;
                var rnd = Random.insideUnitCircle.normalized;
                m.fleeDir = away.sqrMagnitude > 0.01f ? away.normalized : new Vector3(rnd.x, 0f, rnd.y);
                m.fleeUntil = Time.time + fleeTime;
                m.aim = 0f;
            }

            Vector3 move = Vector3.zero;
            float speed = 0f;
            Vector3 face = tr.forward;
            float hop = 0f;

            bool canShoot = flying && m.IsSoldier && CanShoot(m, aggression, toTarget);
            if (Time.time < m.fleeUntil)
            {
                move = m.fleeDir;
                speed = fleeSpeed;
                face = move;
            }
            else if (canShoot)
            {
                face = new Vector3(toTarget.x, 0f, toTarget.z);
                m.aimOffset = toTarget;
                AimAndFire(m, dt, target, targetVel, true);
            }
            else if (m.IsSoldier && !m.IsWarParty && TryDefend(m, dt, pos, out var defendFace))
            {
                // 방어전: 편든 쪽 병사가 다가오는 침입자를 쏜다
                face = defendFace;
            }
            else
            {
                if (m.IsWarParty)
                {
                    // 전쟁터: 마주 본 적 편을 향해 쏜다 (드래곤은 다치지 않는 화살)
                    face = m.warFacing;
                    hop = Mathf.Abs(Mathf.Sin(Time.time * 6f + m.phase)) * 0.15f;
                    m.aimOffset = m.warFacing * 14f + Vector3.up * 1.2f;
                    if (m.IsSoldier) AimAndFire(m, dt, pos + m.aimOffset, Vector3.zero, false);
                }
                else
                {
                    m.aim = 0f;
                    if (Time.time >= m.nextWander)
                    {
                        var off = Random.insideUnitCircle * wanderRadius;
                        m.wanderTarget = m.home + new Vector3(off.x, 0f, off.y);
                        m.nextWander = Time.time + Random.Range(3f, 7f);
                    }
                    Vector3 to = m.wanderTarget - pos;
                    to.y = 0f;
                    if (to.magnitude > 0.5f)
                    {
                        move = to.normalized;
                        speed = walkSpeed;
                        face = move;
                    }
                }

                // 우호 이상: 드래곤이 지나가면 펄쩍펄쩍 반긴다
                if (flying && standing >= Standing.Friendly && toTarget.magnitude <= cheerRadius)
                {
                    face = new Vector3(toTarget.x, 0f, toTarget.z);
                    hop = Mathf.Abs(Mathf.Sin(Time.time * 9f + m.phase)) * (standing == Standing.Revered ? 0.8f : 0.5f);
                    speed = 0f;
                }
            }

            if (speed > 0f) pos += move * (speed * DragonFear.ScaleAt(pos) * dt);
            if (area) pos = area.ClampToArea(pos);
            var rot = face.sqrMagnitude > 0.001f
                ? Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(face), 6f * dt)
                : tr.rotation;
            SetPose(m, pos, rot, hop);

            AnimateWeapon(m, dt);
        }

        /// <summary>시위를 당기는 동안 무기가 조준점(aimOffset) 쪽으로 들리고 끝이 빨개진다</summary>
        void AnimateWeapon(TribeMember m, float dt)
        {
            var combat = Settings.Combat(m.Tribe);
            float draw = m.aim > 0f ? 1f - m.aim / Mathf.Max(0.01f, combat.aimTime) : 0f;
            if (m.weapon)
            {
                float pitch = 60f;
                if (draw > 0f)
                {
                    var a = m.aimOffset;
                    pitch = -Mathf.Clamp(Mathf.Atan2(a.y, new Vector2(a.x, a.z).magnitude) * Mathf.Rad2Deg, -10f, 80f);
                }
                m.weapon.localRotation = Quaternion.Slerp(m.weapon.localRotation, Quaternion.Euler(pitch, 0f, 0f), 10f * dt);
            }
            Tint(m.tip, Color.Lerp(TipIdle, TipAim, draw));
        }

        bool CanShoot(TribeMember m, Aggression aggression, Vector3 toTarget)
        {
            var combat = Settings.Combat(m.Tribe);
            if (toTarget.sqrMagnitude > combat.range * combat.range) return false;
            switch (aggression)
            {
                case Aggression.Full: return true;
                case Aggression.Territorial:
                    Vector3 fromVillage = toTarget + m.transform.position - m.villageCenter;
                    return new Vector2(fromVillage.x, fromVillage.z).magnitude <= Settings.territoryRadius;
                default: return false;
            }
        }

        void SetPose(TribeMember m, Vector3 pos, Quaternion rot, float hop)
        {
            pos.y = m.groundY + hop;
            m.transform.SetPositionAndRotation(pos, rot);
        }

        /// <param name="raiderTribe">방어전: 이 종족의 침입자를 맞히는 화살 (편든 쪽 병사)</param>
        /// <param name="allyTribe">전쟁 맵: 이 종족의 주민·병사를 맞히는 화살 (침입자)</param>
        void AimAndFire(TribeMember m, float dt, Vector3 target, Vector3 targetVel, bool atDragon, Tribe? raiderTribe = null, Tribe? allyTribe = null)
        {
            var combat = Settings.Combat(m.Tribe);
            if (m.aim > 0f)
            {
                m.aim -= dt;
                if (m.aim > 0f) return;
                Fire(m, combat, target, targetVel, atDragon, raiderTribe, allyTribe);
                float scale = atDragon || allyTribe.HasValue ? 1f : raiderTribe.HasValue ? Settings.allyReloadScale : 1.5f;
                m.reload = Random.Range(combat.reloadMin, combat.reloadMax) * scale;
                return;
            }
            m.reload -= dt;
            if (m.reload <= 0f) m.aim = combat.aimTime;
        }

        void Fire(TribeMember m, TribeCombat combat, Vector3 target, Vector3 targetVel, bool atDragon, Tribe? raiderTribe = null, Tribe? allyTribe = null)
        {
            Vector3 from = m.tip ? m.tip.transform.position : m.transform.position + Vector3.up * 1.4f;
            HostileRules.LeadDirection(from, target, targetVel, combat.projectileSpeed, out var dir);
            float spread = combat.spread * (atDragon || raiderTribe.HasValue || allyTribe.HasValue ? 1f : 3f);
            dir = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * dir;

            bool spear = m.Tribe == Tribe.Orc;
            var go = Part(PrimitiveType.Cube, spear ? "Spear" : "Arrow", null, Vector3.zero,
                spear ? new Vector3(0.12f, 0.12f, 2f) : new Vector3(0.07f, 0.07f, 1.1f),
                spear ? new Color(0.3f, 0.2f, 0.12f) : new Color(0.35f, 0.25f, 0.15f));
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir));
            go.transform.SetParent(transform, true);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = TrailMat;
            trail.time = 0.25f;
            trail.widthMultiplier = spear ? 0.2f : 0.12f;
            var c = m.Tribe == Tribe.Elf ? new Color(0.75f, 1f, 0.8f) : new Color(1f, 0.9f, 0.8f);
            trail.startColor = new Color(c.r, c.g, c.b, 0.8f);
            trail.endColor = new Color(c.r, c.g, c.b, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _projectiles.Add(new Projectile
            {
                t = go.transform, velocity = dir * combat.projectileSpeed, damage = combat.damage, hurtsDragon = atDragon,
                hitsRaiders = raiderTribe.HasValue, raiderTribe = raiderTribe ?? Tribe.Human,
                hitsAllies = allyTribe.HasValue, allyTribe = allyTribe ?? Tribe.Human
            });
        }

        void UpdateProjectiles(float dt, bool flying, DragonFlightController dragon, Vector3 target, float hitRadius)
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                if (!p.t)
                {
                    _projectiles.RemoveAt(i);
                    continue;
                }
                p.age += dt;
                if (p.age >= 3.5f)
                {
                    Destroy(p.t.gameObject);
                    _projectiles.RemoveAt(i);
                    continue;
                }
                if (p.stuck) continue;

                Vector3 from = p.t.position;
                Vector3 to = from + p.velocity * dt;
                if ((p.hitsRaiders && HitRaider(from, to, p.raiderTribe)) || (p.hitsAllies && HitAlly(from, to, p.allyTribe)))
                {
                    Destroy(p.t.gameObject);
                    _projectiles.RemoveAt(i);
                    continue;
                }
                if (p.hurtsDragon && flying && HostileRules.SegmentDistance(from, to, target) <= hitRadius)
                {
                    dragon.ApplyDamage(p.damage);
                    if (dragon.IsFlying) dragon.Model.Jolt(Random.Range(-8f, 8f) * (p.damage / 6f), Random.Range(-4f, 2f), 0f);
                    Destroy(p.t.gameObject);
                    _projectiles.RemoveAt(i);
                    continue;
                }
                if (Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore))
                {
                    p.t.position = hit.point;
                    p.stuck = true;
                    p.age = Mathf.Max(p.age, 2f);
                    continue;
                }
                p.t.position = to;
            }
        }

        void UpdateFlags(float dt, TribeState st)
        {
            foreach (var v in _villages)
            {
                if (v == null || !v.flag) continue;
                var c = TribeLook.Of(TribeLogic.StandingOf(st, v.tribe, Settings));
                if (v.flash > 0f)
                {
                    v.flash = Mathf.Max(0f, v.flash - dt * 1.5f);
                    c = Color.Lerp(c, Color.white, Mathf.Abs(Mathf.Sin(v.flash * 12f)) * v.flash);
                }
                Tint(v.flag, c);
                // 펄럭임
                v.flag.transform.parent.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 3f + (int)v.tribe) * 12f, 0f);
            }
        }

        // ───────── 배치 ─────────

        void Build()
        {
            if (_built || State == null) return;
            _built = true;
            if (_warMap)
            {
                BuildWarCamps();
                return;
            }
            Vector3 c = area ? area.areaCenter : new Vector3(0, 0, 200);
            BuildVillage(Tribe.Human, c + new Vector3(humanVillage.x, 0, humanVillage.y));
            BuildVillage(Tribe.Orc, c + new Vector3(orcVillage.x, 0, orcVillage.y));
            BuildVillage(Tribe.Elf, c + new Vector3(elfVillage.x, 0, elfVillage.y));
            foreach (var v in _villages)
                if (v != null) v.shownRep = TribeLogic.Reputation(State, v.tribe);
            Populate();
        }

        /// <summary>주민·병사·전쟁터를 지금 호감도와 전쟁 상태에 맞게 새로 세운다</summary>
        void Populate()
        {
            var st = State;
            if (st == null) return;
            foreach (var p in _projectiles)
                if (p.t) Destroy(p.t.gameObject);
            _projectiles.Clear();
            if (_membersRoot) Destroy(_membersRoot.gameObject);
            _members.Clear();
            _membersRoot = new GameObject("Members").transform;
            _membersRoot.SetParent(transform, false);

            var s = Settings;
            foreach (var v in _villages)
            {
                if (v == null) continue;
                int soldiers = TribeLogic.SoldierCount(st, v.tribe, s);
                // 마을이 커진 만큼 주민도 늘고 넓게 퍼져 산다
                int residents = residentsPerVillage + (v.radius > 22f ? Mathf.Max(0, extraResidents) : 0);
                for (int i = 0; i < residents; i++) Spawn(v, Around(v.center, i < residentsPerVillage ? 9f : v.radius - 6f), false, false);
                for (int i = 0; i < soldiers; i++) Spawn(v, Around(v.center, 14f), true, false);
            }
            if (_warMap) PopulateLanes(); // 성채에서 뻗은 세 라인의 마을

            // 전쟁터: 두 마을 사이 한가운데서 마주 본다 (전쟁 맵은 라인 마을이 대신한다)
            var war = st.war;
            if (war.Active && !_warMap)
            {
                var a = _villages[(int)war.sideA];
                var b = _villages[(int)war.sideB];
                if (a != null && b != null)
                {
                    Vector3 mid = (a.center + b.center) * 0.5f;
                    Vector3 axis = b.center - a.center;
                    axis.y = 0f;
                    axis = axis.sqrMagnitude > 0.01f ? axis.normalized : Vector3.right;
                    Vector3 side = Vector3.Cross(Vector3.up, axis);
                    for (int i = 0; i < warPartySize; i++)
                    {
                        float lateral = (i - (warPartySize - 1) * 0.5f) * 2.5f;
                        var ma = Spawn(a, mid - axis * 7f + side * lateral, true, true);
                        if (ma) ma.warFacing = axis;
                        var mb = Spawn(b, mid + axis * 7f + side * lateral, true, true);
                        if (mb) mb.warFacing = -axis;
                    }
                }
            }
            ResetDefense();
        }

        static Vector3 Around(Vector3 center, float radius)
        {
            var off = Random.insideUnitCircle * radius;
            return center + new Vector3(off.x, 0f, off.y);
        }

        bool GroundAt(Vector3 near, float searchRadius, out Vector3 point)
        {
            for (int attempt = 0; attempt < 30; attempt++)
            {
                var off = attempt == 0 ? Vector2.zero : Random.insideUnitCircle * searchRadius;
                var p = new Vector3(near.x + off.x, 200f, near.z + off.y);
                if (area) p = area.ClampToArea(p);
                p.y = 200f;
                if (!Physics.Raycast(p, Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.95f || hit.point.y > 1f) continue; // 나무/바위/절벽 위는 제외
                point = hit.point;
                return true;
            }
            point = new Vector3(near.x, 0f, near.z);
            return false;
        }

        /// <param name="register">종족 대표 마을로 둔다 (깃발 색·땅·제물 기준). 전쟁 맵의 라인 마을은 false</param>
        Village BuildVillage(Tribe tribe, Vector3 wanted, bool register = true, string name = null)
        {
            GroundAt(wanted, 40f, out var center);
            var v = new Village { tribe = tribe, center = center };
            if (register) _villages[(int)tribe] = v;

            var root = new GameObject(name ?? $"Village_{tribe}").transform;
            root.SetParent(transform, false);
            root.position = center;
            v.root = root;

            // 깃발 (색 = 호감도 단계)
            Part(PrimitiveType.Cylinder, "BannerPole", root, new Vector3(0, 4f, 0), new Vector3(0.25f, 4f, 0.25f), new Color(0.35f, 0.25f, 0.15f));
            var flagPivot = new GameObject("FlagPivot").transform;
            flagPivot.SetParent(root, false);
            flagPivot.localPosition = new Vector3(0, 7.2f, 0);
            v.flag = Part(PrimitiveType.Cube, "Flag", flagPivot, new Vector3(1.4f, 0, 0), new Vector3(2.8f, 1.6f, 0.08f), TribeLook.NeutralColor)
                .GetComponent<Renderer>();

            var rng = new System.Random(100 + (int)tribe);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // 안쪽 고리 6채 + (대표 마을만) 바깥 고리. 전쟁 맵의 라인 마을은 작게 둔다
            int outer = register ? Mathf.Max(0, outerHouses) : 0;
            v.radius = outer > 0 ? OuterRingMax + 6f : 22f;
            for (int i = 0; i < 6 + outer; i++)
            {
                bool inner = i < 6;
                float ang = inner ? i / 6f * Mathf.PI * 2f + R(-0.3f, 0.3f) : (i - 6 + 0.5f) / outer * Mathf.PI * 2f + R(-0.15f, 0.15f);
                float dist = inner ? R(11f, 17f) : R(OuterRingMin, OuterRingMax);
                var at = new Vector3(Mathf.Cos(ang) * dist, 0, Mathf.Sin(ang) * dist);
                var yaw = Quaternion.Euler(0, -ang * Mathf.Rad2Deg + 90f, 0);
                var house = new GameObject($"House_{i}").transform;
                house.SetParent(root, false);
                house.localPosition = at;
                house.localRotation = yaw;
                switch (tribe)
                {
                    case Tribe.Human: HumanHouse(house); break;
                    case Tribe.Orc: OrcHut(house, R(0f, 360f)); break;
                    default: ElfTree(house, R(0.85f, 1.25f)); break;
                }
                // 집은 콜라이더가 없어 동물이 뚫고 지나가지 않게 바닥 원으로 막는다 (엘프 나무집은 줄기만)
                DragonRecipe.Food.PreyObstacles.AddCircle(house.gameObject, house.position,
                    tribe == Tribe.Human ? 2.4f : tribe == Tribe.Orc ? 2.1f : 0.6f);
            }

            if (tribe == Tribe.Human)
            {
                // 울타리 (마을이 커진 만큼 넓게, 말뚝도 더 촘촘히)
                int posts = outer > 0 ? 30 : 16;
                for (int i = 0; i < posts; i++)
                {
                    float ang = i / (float)posts * Mathf.PI * 2f;
                    Part(PrimitiveType.Cube, "Fence", root, new Vector3(Mathf.Cos(ang) * v.radius, 0.5f, Mathf.Sin(ang) * v.radius),
                        new Vector3(0.2f, 1f, 0.2f), new Color(0.55f, 0.4f, 0.25f));
                }
            }
            else if (tribe == Tribe.Orc)
            {
                // 토템
                var totem = Part(PrimitiveType.Cylinder, "Totem", root, new Vector3(4f, 2.5f, 3f), new Vector3(0.9f, 2.5f, 0.9f), new Color(0.3f, 0.22f, 0.15f));
                DragonRecipe.Food.PreyObstacles.AddCircle(totem, totem.transform.position, 0.5f);
                Part(PrimitiveType.Sphere, "TotemSkull", root, new Vector3(4f, 5.4f, 3f), Vector3.one * 1.1f, new Color(0.9f, 0.88f, 0.8f));
            }
            else
            {
                // 엘프 숲: 마을 둘레 큰 나무들
                for (int i = 0; i < 10; i++)
                {
                    float ang = R(0f, Mathf.PI * 2f);
                    float dist = R(v.radius + 2f, v.radius + 18f);
                    var t = new GameObject("ForestTree").transform;
                    t.SetParent(root, false);
                    t.localPosition = new Vector3(Mathf.Cos(ang) * dist, 0, Mathf.Sin(ang) * dist);
                    ElfTree(t, R(1.2f, 1.8f), house: false);
                    DragonRecipe.Food.PreyObstacles.AddCircle(t.gameObject, t.position, 0.6f);
                }
            }
            return v;
        }

        void HumanHouse(Transform t)
        {
            Part(PrimitiveType.Cube, "Walls", t, new Vector3(0, 1.4f, 0), new Vector3(4f, 2.8f, 3.4f), new Color(0.85f, 0.78f, 0.62f));
            var roof = Part(PrimitiveType.Cube, "Roof", t, new Vector3(0, 3.3f, 0), new Vector3(2.9f, 2.9f, 3.8f), new Color(0.6f, 0.25f, 0.18f));
            roof.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            Part(PrimitiveType.Cube, "Door", t, new Vector3(0, 0.8f, 1.72f), new Vector3(0.9f, 1.6f, 0.05f), new Color(0.4f, 0.27f, 0.15f));
        }

        void OrcHut(Transform t, float spin)
        {
            Part(PrimitiveType.Cylinder, "Hut", t, new Vector3(0, 1.2f, 0), new Vector3(4f, 1.2f, 4f), new Color(0.35f, 0.27f, 0.2f));
            var cone = Part(PrimitiveType.Cube, "HideRoof", t, new Vector3(0, 3f, 0), new Vector3(3f, 1.8f, 3f), new Color(0.45f, 0.33f, 0.22f));
            cone.transform.localRotation = Quaternion.Euler(45f, spin, 45f);
            for (int i = 0; i < 3; i++)
            {
                var spike = Part(PrimitiveType.Cube, "Spike", t, new Vector3(-1.5f + i * 1.5f, 3.6f, 0), new Vector3(0.15f, 2f, 0.15f), new Color(0.9f, 0.88f, 0.8f));
                spike.transform.localRotation = Quaternion.Euler(0, 0, -20f + i * 20f);
            }
        }

        void ElfTree(Transform t, float scale, bool house = true)
        {
            Part(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0, 4f * scale, 0), new Vector3(0.9f, 4f * scale, 0.9f) * 1f, new Color(0.45f, 0.36f, 0.25f));
            Part(PrimitiveType.Sphere, "Canopy", t, new Vector3(0, 8.5f * scale, 0), new Vector3(6f, 3.5f, 6f) * scale, new Color(0.3f, 0.6f, 0.35f));
            if (!house) return;
            // 나무 위 집
            Part(PrimitiveType.Cylinder, "TreeHouse", t, new Vector3(0, 5.5f * scale, 0), new Vector3(2.6f, 0.8f, 2.6f), new Color(0.82f, 0.85f, 0.7f));
        }

        TribeMember Spawn(Village v, Vector3 wanted, bool soldier, bool warParty)
        {
            GroundAt(wanted, 6f, out var at);
            var root = new GameObject($"{v.tribe}{(soldier ? "Soldier" : "Resident")}").transform;
            root.SetParent(_membersRoot, false);
            root.SetPositionAndRotation(at, Quaternion.Euler(0, Random.Range(0f, 360f), 0));

            var m = root.gameObject.AddComponent<TribeMember>();
            m.Tribe = v.tribe;
            m.IsSoldier = soldier;
            m.IsWarParty = warParty;
            m.home = at;
            m.groundY = at.y;
            m.villageCenter = v.center;
            m.phase = Random.Range(0f, 10f);
            m.reload = Random.Range(0.5f, Settings.Combat(v.tribe).reloadMax);
            m.wanderTarget = at;

            var skin = TribeLook.Skin(v.tribe);
            switch (v.tribe)
            {
                case Tribe.Orc:
                    Part(PrimitiveType.Capsule, "Body", root, new Vector3(0, 0.95f, 0), new Vector3(0.8f, 0.95f, 0.65f),
                        soldier ? new Color(0.25f, 0.2f, 0.18f) : new Color(0.45f, 0.35f, 0.25f));
                    Part(PrimitiveType.Sphere, "Head", root, new Vector3(0, 2.05f, 0.05f), Vector3.one * 0.5f, skin);
                    Part(PrimitiveType.Cube, "TuskL", root, new Vector3(-0.12f, 1.92f, 0.28f), new Vector3(0.06f, 0.14f, 0.06f), Color.white);
                    Part(PrimitiveType.Cube, "TuskR", root, new Vector3(0.12f, 1.92f, 0.28f), new Vector3(0.06f, 0.14f, 0.06f), Color.white);
                    break;
                case Tribe.Elf:
                    Part(PrimitiveType.Capsule, "Body", root, new Vector3(0, 0.9f, 0), new Vector3(0.42f, 0.9f, 0.38f),
                        soldier ? new Color(0.2f, 0.45f, 0.3f) : new Color(0.55f, 0.75f, 0.55f));
                    Part(PrimitiveType.Sphere, "Head", root, new Vector3(0, 1.95f, 0), Vector3.one * 0.34f, skin);
                    Part(PrimitiveType.Cube, "EarL", root, new Vector3(-0.2f, 2.02f, 0), new Vector3(0.18f, 0.06f, 0.06f), skin)
                        .transform.localRotation = Quaternion.Euler(0, 0, -25f);
                    Part(PrimitiveType.Cube, "EarR", root, new Vector3(0.2f, 2.02f, 0), new Vector3(0.18f, 0.06f, 0.06f), skin)
                        .transform.localRotation = Quaternion.Euler(0, 0, 25f);
                    Part(PrimitiveType.Sphere, "Hair", root, new Vector3(0, 2.05f, -0.06f), new Vector3(0.36f, 0.3f, 0.36f), new Color(0.98f, 0.86f, 0.45f));
                    break;
                default:
                    var tunics = new[] { new Color(0.55f, 0.2f, 0.18f), new Color(0.25f, 0.35f, 0.6f), new Color(0.5f, 0.4f, 0.25f) };
                    Part(PrimitiveType.Capsule, "Body", root, new Vector3(0, 0.75f, 0), new Vector3(0.55f, 0.75f, 0.45f),
                        soldier ? new Color(0.45f, 0.47f, 0.52f) : tunics[Random.Range(0, tunics.Length)]);
                    Part(PrimitiveType.Sphere, "Head", root, new Vector3(0, 1.7f, 0), Vector3.one * 0.38f, skin);
                    if (soldier) Part(PrimitiveType.Sphere, "Helmet", root, new Vector3(0, 1.8f, 0), new Vector3(0.42f, 0.25f, 0.42f), new Color(0.6f, 0.62f, 0.66f));
                    break;
            }

            if (soldier)
            {
                var weapon = new GameObject("Weapon").transform;
                weapon.SetParent(root, false);
                float h = v.tribe == Tribe.Orc ? 1.6f : v.tribe == Tribe.Elf ? 1.5f : 1.3f;
                weapon.localPosition = new Vector3(0.35f, h, 0.15f);
                weapon.localRotation = Quaternion.Euler(60f, 0, 0);
                if (v.tribe == Tribe.Orc)
                {
                    Part(PrimitiveType.Cube, "Shaft", weapon, new Vector3(0, 0, 0.6f), new Vector3(0.1f, 0.1f, 2f), new Color(0.3f, 0.2f, 0.12f));
                    m.tip = Part(PrimitiveType.Cube, "SpearTip", weapon, new Vector3(0, 0, 1.7f), new Vector3(0.2f, 0.06f, 0.35f), TipIdle).GetComponent<Renderer>();
                }
                else
                {
                    float len = v.tribe == Tribe.Elf ? 1.5f : 1.1f;
                    Part(PrimitiveType.Cube, "Limb", weapon, new Vector3(0, 0, 0.35f), new Vector3(0.06f, len, 0.06f),
                        v.tribe == Tribe.Elf ? new Color(0.85f, 0.8f, 0.6f) : new Color(0.4f, 0.27f, 0.12f));
                    m.tip = Part(PrimitiveType.Cube, "ArrowTip", weapon, new Vector3(0, 0, 0.75f), new Vector3(0.12f, 0.12f, 0.25f), TipIdle).GetComponent<Renderer>();
                }
                m.weapon = weapon;
            }
            _members.Add(m);
            return m;
        }

        // ───────── 프리미티브 ─────────

        GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>()); // 드래곤 SphereCast·배치 Raycast에 걸리지 않게 즉시 제거
            if (parent) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mat;
            Tint(r, color);
            return go;
        }

        void Tint(Renderer r, Color c)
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
                _mat = new Material(shader) { name = "TribeTemp" };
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
                _trailMat = new Material(shader) { name = "TribeTrailTemp" };
                return _trailMat;
            }
        }
    }
}
