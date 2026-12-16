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
        public int residentsPerVillage = 8;
        [Tooltip("전쟁터에 나가는 한 편의 병사 수")]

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
            /// <summary>수도 · 마을 · 전초기지 (크기·주민·병사 수가 다르다)</summary>
            public VillageKind kind = VillageKind.Capital;
            public Vector3 center;
            public Transform root;
            public Renderer flag;
            /// <summary>드래곤을 수호신으로 모신 마을에 서는 드래곤 석상 (동맹일 때만 보인다)</summary>
            public GameObject shrine;
            public float flash;
            public float shownRep;
            /// <summary>마을 테두리(울타리)까지의 거리 (m). 실제 테두리는 이보다 조금 안쪽 ~ 바깥으로 굽는다 (wall)</summary>
            public float radius = 22f;
            /// <summary>성벽·방책·숲 테두리의 실제 모양 (R-412). 없으면 radius 동그라미 (전쟁 맵)</summary>
            public WallOutline wall;
            /// <summary>그 방향(마을 가운데에서의 각, 라디안)의 테두리까지 거리</summary>
            public float EdgeAt(float angle) => wall != null ? wall.RadiusAt(angle) : radius;
            /// <summary>그 방향(수평 벡터)의 테두리까지 거리</summary>
            public float EdgeToward(Vector3 dir) => EdgeAt(Mathf.Atan2(dir.z, dir.x));
            /// <summary>마을에 딸린 부락 (R-403). 본 마을은 -1</summary>
            public int hamlet = -1;
            /// <summary>이 구역 Settlements 목록 번호 (길 끝을 찾을 때)</summary>
            public int settlement = -1;
            /// <summary>일터·쉼터·출격 문 (R-400). 전쟁 맵 라인 마을은 비어 있다</summary>
            public VillageLife life;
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
            /// <summary>평소 비행 맵 전쟁: 이 종족의 전쟁터 병사를 맞히면 쓰러뜨린다 (탑·전쟁터 병사가 쏜 화살)</summary>
            public bool hitsFoe;
            public Tribe foeTribe;
        }

        static readonly Color TipIdle = new Color(0.55f, 0.55f, 0.6f);
        static readonly Color TipAim = new Color(1f, 0.12f, 0.08f);
        static Material _mat, _trailMat;

        [Header("마을 규모")]
        [Tooltip("대표 마을의 바깥 고리에 더 짓는 집 수 (안쪽 고리 6채는 그대로). 0이면 예전 크기")]
        public int outerHouses = 12;
        [Tooltip("커진 마을에 더 사는 주민 수")]
        public int extraResidents = 24;
        [Tooltip("넷째 고리까지 넓어진 수도에 더 사는 주민 수 (R-403)")]
        public int extraResidentsRing3 = 14;
        [Tooltip("부락 하나의 주민 · 순찰 병사 수 (R-403)")]
        public int hamletResidents = 7, hamletGuards = 1;
        /// <summary>바깥 고리 집이 서는 거리 (마을 가운데에서, m)</summary>
        public const float OuterRingMin = 25f, OuterRingMax = 33f;
        /// <summary>셋째 고리 (대표 마을만): 마을이 한 겹 더 넓어진다</summary>
        public int outerHouses2 = 10;
        public const float OuterRing2Min = 39f, OuterRing2Max = 45f;
        /// <summary>넷째 고리 (수도만, R-403): 수도가 한 겹 더 넓어진다 (성벽 51 → 64m)</summary>
        public int outerHouses3 = 16;
        public const float OuterRing3Min = 51f, OuterRing3Max = 58f;
        /// <summary>부락 집 고리 (R-403)</summary>
        public const float HamletRingMin = 8f, HamletRingMax = 13f;

        // ───── 전쟁터 근접전 ─────
        /// <summary>근접 병사가 달려드는 속도 (m/s)</summary>
        public float meleeSpeed = 3.2f;
        /// <summary>이 거리 안에서 내려친다 (m)</summary>
        public float meleeReach = 1.7f;
        /// <summary>이 거리 안의 적에게 달려든다 (m)</summary>
        public float meleeSight = 30f;
        /// <summary>맞은 병사가 쓰러질 확률과 쓰러져 있는 시간 (s)</summary>
        public float meleeDownChance = 0.3f, meleeDownTime = 4f;

        // ───── 물 ─────

        /// <summary>이 자리가 물(물가에서 margin m 밖까지)인지. 전쟁 맵에는 강이 없다</summary>
        bool InWater(Vector3 p, float margin = 0f)
        {
            if (_warMap) return false;
            if (DragonRecipe.Nests.NestRivers.NearHomeWater(p, margin)) return true;
            // 먼 둥지 구역의 호수·강 (출발한 둥지 구역만 마을이 서므로 그 구역의 물만 본다)
            foreach (var w in _siteWater)
            {
                float dx = (p.x - w.x) / (w.z + margin), dz = (p.z - w.y) / (w.w + margin);
                if (dx * dx + dz * dz < 1f) return true;
            }
            return false;
        }

        /// <summary>출발한 먼 둥지 구역의 물 원판 (x, z = 가운데, z·w = 반지름 x·z)</summary>
        readonly List<Vector4> _siteWater = new List<Vector4>();

        /// <summary>NestWorld가 세운 그 둥지 구역의 강·호수 원판을 모은다 (이름: Pond_River_{둥지 id}_n)</summary>
        void CollectSiteWater(string nestId)
        {
            _siteWater.Clear();
            var nw = DragonRecipe.Nests.NestWorld.Active;
            if (!nw || string.IsNullOrEmpty(nestId)) return;
            string prefix = DragonRecipe.Nests.NestRivers.Prefix + "_" + nestId + "_";
            foreach (var t in nw.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith(prefix)) continue;
                var sc = t.localScale;
                _siteWater.Add(new Vector4(t.position.x, t.position.z, sc.x * 0.5f, sc.z * 0.5f));
            }
        }

        /// <summary>p에서 가장 가까운 마른 땅 (물가에서 clearance m 이상 떨어진 자리). 마을·전쟁터·탑을 물 위에 세우지 않게</summary>
        Vector3 DryNear(Vector3 p, float clearance)
        {
            if (!InWater(p, clearance)) return p;
            for (float r = 8f; r <= 240f; r += 8f)
            for (int k = 0; k < 16; k++)
            {
                float a = k / 16f * Mathf.PI * 2f;
                var q = p + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                q.y = p.y;
                if (!InWater(q, clearance)) return q;
            }
            return p;
        }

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
            DragonFlightController.GroundCombat = false;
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
            if (s == FlightSession.State.Ended) OnQuestFlightEnded();
            if (s != FlightSession.State.Ready || !_built) return;
            if (LeaveWarMapIfNoWar()) return; // 전쟁이 끝난 뒤 다시 날기
            Populate();
            PlanQuest(); // 마을 도움 요청: 봉화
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
                if (v.shrine) v.shrine.SetActive(TribeLogic.IsAllied(st, v.tribe)); // 배신하면 석상이 사라진다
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
            AngerBandOf(m); // 길 위의 무리면 병사가 드래곤을 쏜다 (R-403)
            RaiseAlarm(m.Tribe, m.transform.position); // 성채·병영에서 병사가 나온다 (R-400)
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
                {
                    DragonCare.ReportTribeAttack(t, civilian[(int)t] ? 1f : Settings.raiderRepScale, count[(int)t]);
                    RaiseAlarm(t, center);
                }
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

        /// <summary>
        /// 지상전: 땅에 선 드래곤 발밑·몸에 닿은 적 병사는 짓밟혀 쓰러지고 튕겨 나간다 (편든 쪽 병사는 비켜 선다)
        /// </summary>
        void Trample(DragonFlightController dragon)
        {
            var st = State;
            if (st == null || st.war.status != WarStatus.Joined) return;
            Tribe ally = st.war.joined;
            var p = dragon.Model.Position;
            float r = dragon.collisionRadius * Mathf.Max(1f, dragon.transform.localScale.x) + 1.8f;
            foreach (var m in _members)
            {
                if (!m || m.IsDown || m.Tribe == ally) continue;
                var d = m.transform.position - p;
                d.y = 0f;
                if (d.sqrMagnitude > r * r) continue;
                if (!KnockDown(m)) continue;
                m.push = (d.sqrMagnitude > 0.01f ? d.normalized : Random.insideUnitSphere) * 9f;
                DragonRecipe.Skills.SkillFx.Burst(m.transform.position, new Color(0.7f, 0.62f, 0.5f), 1.2f);
            }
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
            // 지상전 (R-352): 참전한 전쟁 맵에서는 드래곤이 들판에 내려와 싸울 수 있다. 땅에 선 드래곤도 쏘고 맞는다
            DragonFlightController.GroundCombat = _warMap && st.war.status == WarStatus.Joined;
            bool flying = session.Current == FlightSession.State.Flying && dragon && (dragon.IsFlying || dragon.GroundFighting);
            if (flying && dragon.GroundFighting) Trample(dragon);
            Vector3 target = dragon ? dragon.Model.Position : Vector3.zero;
            Vector3 targetVel = dragon ? dragon.Model.Velocity : Vector3.zero;
            float hitRadius = dragon ? dragon.collisionRadius * dragon.transform.localScale.x + 0.5f : 1f;

            for (int i = 0; i < _members.Count; i++)
            {
                var m = _members[i];
                if (!m) continue;
                if (m.sortie && !m.IsDown && !m.IsStunned)
                {
                    // 출격 병사 (R-400): 밀려남만 먼저 적용하고 따로 돈다
                    var p = m.transform.position;
                    if (m.push.sqrMagnitude > 0.01f)
                    {
                        p += m.push * dt;
                        m.push = Vector3.MoveTowards(m.push, Vector3.zero, 12f * dt);
                    }
                    UpdateSortieMember(m, dt, p, flying, dragon, target, targetVel);
                    continue;
                }
                UpdateMember(m, dt, st, flying, target, targetVel);
            }
            UpdateSorties(dt);
            UpdateBands(dt, st);
            UpdateDefense(dt, st, flying);
            UpdateTowers(dt, flying, target, targetVel);
            UpdateProjectiles(dt, flying, dragon, target, hitRadius);
            UpdateFlags(dt, st);
            UpdateBoundaryStone(st);
            UpdateQuest(dt, flying, dragon);
            UpdateGifts(flying, dragon, st); // 희귀 동물 선물 (R-407). 퀘스트가 먼저 받는다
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
            if (m.traveler || m.defender)
            {
                UpdateTraveler(m, dt, pos, flying, target, targetVel); // 길 위의 무리 (R-403)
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
            Vector3 face = new Vector3(tr.forward.x, 0f, tr.forward.z);
            float hop = 0f;
            float bend = 0f; // 일하며 몸을 숙이는 각도 (R-400)
            m.drilling = false;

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
                    if (m.melee)
                    {
                        // 전쟁터 앞줄: 가까운 적에게 달려들어 내려친다
                        Melee(m, dt, pos, ref move, ref speed, ref face, ref hop);
                    }
                    else
                    {
                        // 전쟁터 뒷줄: 진군하다 사거리 안에 적 병사가 있으면 멈춰 쏜다 (드래곤은 다치지 않는 화살)
                        Volley(m, dt, pos, ref move, ref speed, ref face, ref hop);
                    }
                }
                else if (Live(m, dt, pos, ref move, ref speed, ref face, ref hop, ref bend))
                {
                    m.aim = 0f; // 마을 살림: 일·순찰·훈련 (R-400)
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
                    bend = 0f;
                }
            }

            if (speed > 0f)
            {
                // 주민·병사는 물로 걸어 들어가지 않는다 (이미 물에 있으면 빠져나오게 둔다)
                var next = pos + move * (speed * DragonFear.ScaleAt(pos) * dt);
                if (!InWater(next, 0.8f) || InWater(pos, 0.8f)) pos = next;
            }
            if (area && _warMap) pos = area.ClampToArea(pos);
            var yaw = face.sqrMagnitude > 0.001f
                ? Quaternion.Slerp(Quaternion.Euler(0f, tr.eulerAngles.y, 0f), Quaternion.LookRotation(face), 6f * dt)
                : Quaternion.Euler(0f, tr.eulerAngles.y, 0f);
            // 숙이기는 부드럽게 따라간다
            m.bendNow = Mathf.Lerp(m.bendNow, bend, 8f * dt);
            SetPose(m, pos, yaw * Quaternion.Euler(m.bendNow, 0f, 0f), hop);

            AnimateWeapon(m, dt);
        }

        /// <summary>근접 병사가 맞붙을 적을 다시 고르는 간격 (s). 매 프레임 전부 훑으면 100명 전투에서 무겁다</summary>
        const float MeleeRetarget = 0.5f;

        /// <summary>
        /// 근접전: 시야 안의 적 전쟁터 병사에게 휘어 들어가 붙고, 둘레를 돌며 내려친다 (난투, R-413).
        /// 맞은 병사는 밀려나고 가끔 쓰러졌다가 다시 일어난다 (전쟁의 승패는 따로 정해지므로 연출이다).
        /// 싸울 적이 없으면 적 마을 쪽으로 진군한다.
        /// </summary>
        void Melee(TribeMember m, float dt, Vector3 pos, ref Vector3 move, ref float speed, ref Vector3 face, ref float hop)
        {
            if (m.aim > 0f) m.aim -= dt; // 내려친 뒤 무기를 다시 든다
            // 맞붙을 적은 가끔만 다시 고른다 (고른 적이 쓰러지면 바로 다시)
            TribeMember foe = m.foe && !m.foe.IsDown ? m.foe : null;
            if (!foe || Time.time >= m.nextFoeSearch)
            {
                foe = PickBrawlFoe(m, pos, WarFighters(), meleeSight, true); // 난투 (R-413)
                m.foe = foe;
                m.nextFoeSearch = Time.time + MeleeRetarget * Random.Range(0.7f, 1.3f);
            }
            if (!foe)
            {
                // 맞붙을 적이 없으면 적 마을 쪽으로 진군한다 (가는 길의 탑부터 부순다)
                March(m, dt, pos, ref move, ref speed, ref face, ref hop);
                return;
            }
            BrawlStrike(m, foe, dt, pos, WarSurge(m), ref move, ref speed, ref face, ref hop);
            SpreadFromAllies(m, pos, ref move, ref speed);
        }

        /// <summary>시위를 당기는 동안 무기가 조준점(aimOffset) 쪽으로 들리고 끝이 빨개진다</summary>
        void AnimateWeapon(TribeMember m, float dt)
        {
            var combat = Settings.Combat(m.Tribe);
            float draw = m.aim > 0f ? (m.melee ? 1f : 1f - m.aim / Mathf.Max(0.01f, combat.aimTime)) : 0f;
            if (m.weapon)
            {
                float pitch = 60f;
                // 병영 마당 훈련 (R-400): 무기를 앞으로 내질렀다 거둔다
                if (m.drilling && draw <= 0f) pitch = 60f - Mathf.Max(0f, Mathf.Sin((Time.time + m.phase) * 3.2f)) * 65f;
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
            // 물에 들어가 있으면(강을 건너는 침입자, 밀려난 병사) 물 위에 뜨지 않고 몸이 잠긴다
            if (!_warMap)
            {
                float depth = DragonRecipe.Flight.WaterRules.DepthAt(DragonRecipe.Nests.NestRivers.HomeWater, pos);
                if (depth > 0f) pos.y -= DragonRecipe.Flight.WaterRules.WadeDrop(depth, 1.9f);
            }
            m.transform.SetPositionAndRotation(pos, rot);
        }

        /// <param name="raiderTribe">방어전: 이 종족의 침입자를 맞히는 화살 (편든 쪽 병사)</param>
        /// <param name="allyTribe">전쟁 맵: 이 종족의 주민·병사를 맞히는 화살 (침입자)</param>
        void AimAndFire(TribeMember m, float dt, Vector3 target, Vector3 targetVel, bool atDragon, Tribe? raiderTribe = null, Tribe? allyTribe = null, Tribe? foeTribe = null, float reloadScale = 1f)
        {
            var combat = Settings.Combat(m.Tribe);
            if (m.aim > 0f)
            {
                m.aim -= dt;
                if (m.aim > 0f) return;
                Fire(m, combat, target, targetVel, atDragon, raiderTribe, allyTribe, foeTribe);
                float scale = atDragon || allyTribe.HasValue ? 1f : raiderTribe.HasValue ? Settings.allyReloadScale : 1.5f;
                m.reload = Random.Range(combat.reloadMin, combat.reloadMax) * scale * reloadScale;
                return;
            }
            m.reload -= dt;
            if (m.reload <= 0f) m.aim = combat.aimTime;
        }

        void Fire(TribeMember m, TribeCombat combat, Vector3 target, Vector3 targetVel, bool atDragon, Tribe? raiderTribe = null, Tribe? allyTribe = null, Tribe? foeTribe = null)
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
                t = go.transform, velocity = dir * combat.projectileSpeed, damage = combat.damage * m.damageScale, hurtsDragon = atDragon,
                hitsRaiders = raiderTribe.HasValue, raiderTribe = raiderTribe ?? Tribe.Human,
                hitsAllies = allyTribe.HasValue, allyTribe = allyTribe ?? Tribe.Human,
                hitsFoe = foeTribe.HasValue, foeTribe = foeTribe ?? Tribe.Human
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
                if ((p.hitsRaiders && HitRaider(from, to, p.raiderTribe)) || (p.hitsAllies && HitAlly(from, to, p.allyTribe))
                    || (p.hitsFoe && HitFoe(from, to, p.foeTribe)))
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
            foreach (var v in AllVillages())
            {
                if (v == null || !v.flag) continue;
                var c = TribeLook.Of(TribeLogic.StandingOf(st, v.tribe, Settings));
                if (v.flash > 0f)
                {
                    v.flash = Mathf.Max(0f, v.flash - dt * 1.5f);
                    c = Color.Lerp(c, Color.white, Mathf.Abs(Mathf.Sin(v.flash * 12f)) * v.flash);
                }
                // 경보 (R-400): 공격받은 마을 깃발이 빨갛게 번쩍인다
                if (Alarmed(v)) c = Color.Lerp(c, new Color(1f, 0.1f, 0.05f), 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 6f)));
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
            // 마을은 출발한 둥지 구역에 있는 것만 세운다 (R-334: 수도는 둥지 환경마다, 마을은 둥지마다 흩어져 있다).
            // 그 구역에 마을이 없는 종족은 이번 비행에 나오지 않는다 (전쟁터·탑·둥지 습격도 마을이 있는 종족끼리만)
            var site = DragonRecipe.Nests.NestWorld.Site;
            string nestId = site != null ? site.id : DragonRecipe.Nests.NestCatalog.HomeId;
            CollectSiteWater(nestId);
            // 마을·부락·길 (R-403): 마을은 강·웅덩이에서 마을 크기만큼 떨어진 마른 땅에, 부락은 마을을 따라, 길은 그 사이에
            BuildSettlements(nestId);
            if (nestId == BoundaryStoneNest) BuildBoundaryStone(site);
            foreach (var v in _villages)
                if (v != null) v.shownRep = TribeLogic.Reputation(State, v.tribe);
            Populate();
            PlanQuest(); // 마을 도움 요청: 봉화
        }

        /// <summary>그 크기 마을의 반지름 (집 고리 바깥 + 여유)</summary>
        float VillageRadiusOf(VillageKind kind) => kind switch
        {
            VillageKind.Capital => outerHouses3 > 0 ? OuterRing3Max + 6f : outerHouses2 > 0 ? OuterRing2Max + 6f : outerHouses > 0 ? OuterRingMax + 6f : 22f,
            VillageKind.Village => outerHouses2 > 0 ? OuterRing2Max + 6f : outerHouses > 0 ? OuterRingMax + 6f : 22f,
            VillageKind.Outpost => outerHouses > 0 ? OuterRingMax + 6f : 22f,
            _ => HamletRingMax + 6f
        };

        /// <summary>마을 크기별 병사 배율 (수도 1, 마을 0.75, 전초기지 0.6). 병사가 있는 단계면 적어도 한 명</summary>
        static int SoldiersFor(VillageKind kind, int soldiers)
        {
            if (soldiers <= 0) return 0;
            float k = kind == VillageKind.Capital ? 1f : kind == VillageKind.Village ? 0.75f : 0.6f;
            return Mathf.Max(1, Mathf.CeilToInt(soldiers * k));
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
            ClearTowers(); // 탑은 비행마다 새로 선다 (무너진 탑도 다시)

            var s = Settings;
            foreach (var v in AllVillages())
            {
                if (v.life != null) { v.life.alarmUntil = -1f; v.life.sortieQueued = 0; } // 새 비행: 경보는 꺼진 채로
                bool hamlet = v.kind == VillageKind.Hamlet;
                int soldiers = hamlet ? 0 : SoldiersFor(v.kind, TribeLogic.SoldierCount(st, v.tribe, s));
                // 마을이 커진 만큼 주민도 늘고 넓게 퍼져 산다 (보통 마을은 절반만, R-403: 넷째 고리가 있는 수도는 더)
                int extra = v.radius <= 22f ? 0 : v.kind == VillageKind.Capital ? Mathf.Max(0, extraResidents) + (v.radius > OuterRing2Max + 6.5f ? extraResidentsRing3 : 0) : Mathf.Max(0, extraResidents) / 2;
                int residents = residentsPerVillage + extra;
                if (v.kind == VillageKind.Outpost) residents = Mathf.Max(4, residentsPerVillage - 2) + (v.radius > 22f ? 4 : 0);
                if (hamlet) residents = hamletResidents;
                for (int i = 0; i < residents; i++)
                {
                    // 마을 살림이 있으면 맡은 일터 옆에서 시작한다 (R-400)
                    var life = v.life;
                    Vector3 at = life != null && life.work.Count > 0
                        ? life.work[i % life.work.Count].pos + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f))
                        : Around(v.center, i < residentsPerVillage ? 9f : v.radius - 6f);
                    var r = Spawn(v, at, false, false);
                    if (r) AssignJob(v, r, i);
                }
                // 호감도에 따른 병사 + 늘 있는 순찰·훈련 병사
                int guards = _warMap ? 0 : hamlet ? hamletGuards : GuardsFor(v.kind);
                for (int i = 0; i < soldiers + guards; i++)
                {
                    var g = Spawn(v, Around(v.center, 14f), true, false);
                    if (g) AssignDuty(v, g, i);
                }
            }
            if (_warMap) PopulateLanes(); // 성채에서 뻗은 세 라인의 마을과 탑

            // 전쟁터: 두 군대가 제 마을 쪽에서 출발해 서로를 향해 진군한다 (전쟁 맵은 라인이 대신한다)
            var war = st.war;
            if (war.Active && !_warMap)
            {
                var a = _villages[(int)war.sideA];
                var b = _villages[(int)war.sideB];
                if (a != null && b != null)
                {
                    BuildVillageTowers(war); // 두 마을이 적 마을 쪽에 탑을 세운다
                    // 전쟁터는 두 마을 사이, 물에서 떨어진 마른 땅에 잡는다
                    Vector3 mid = DryNear((a.center + b.center) * 0.5f, 40f);
                    Vector3 axis = b.center - a.center;
                    axis.y = 0f;
                    axis = axis.sqrMagnitude > 0.01f ? axis.normalized : Vector3.right;
                    Vector3 side = Vector3.Cross(Vector3.up, axis);
                    // 편마다 절반은 근접, 절반은 활·창 던지기 (원거리는 덩어리 뒤쪽에 선다)
                    int party = TribeLogic.WarPartySize(war.scale);
                    int front = (party + 1) / 2;
                    // 난투 (R-413): 줄 맞춘 격자 대신 편마다 몇 덩어리로 흩어 서서, 도착이 엇갈리고 여기저기서 붙는다
                    _brawlSeed = Random.Range(0f, 100f);
                    var clumpsA = BrawlClumps(party);
                    var clumpsB = BrawlClumps(party);
                    for (int i = 0; i < party; i++)
                    {
                        bool melee = i < front;
                        var ma = Spawn(a, BrawlSpawnSpot(mid, axis, side, -1f, melee, i, party, clumpsA), true, true);
                        if (ma) { ma.warFacing = axis; ma.melee = melee; Temper(ma); }
                        var mb = Spawn(b, BrawlSpawnSpot(mid, axis, side, 1f, melee, i, party, clumpsB), true, true);
                        if (mb) { mb.warFacing = -axis; mb.melee = melee; Temper(mb); }
                    }
                }
            }
            ResetDefense();
            ResetBands(); // 길 위의 무리·비행 기병 (R-403)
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
                if (area && _warMap) p = area.ClampToArea(p);
                p.y = 200f;
                if (!Physics.Raycast(p, Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.95f || hit.point.y > 1f) continue; // 나무/바위/절벽 위는 제외
                if (InWater(hit.point, 1.5f)) continue; // 물 위에는 서지 않는다
                point = hit.point;
                return true;
            }
            point = DryNear(new Vector3(near.x, 0f, near.z), 1.5f);
            return false;
        }

        /// <param name="register">종족 대표 마을로 둔다 (깃발 색·땅·제물 기준). 전쟁 맵의 라인 마을은 false</param>
        /// <param name="kind">마을 크기. 비우면 대표 마을은 수도, 아니면 전초기지 크기</param>
        Village BuildVillage(Tribe tribe, Vector3 wanted, bool register = true, string name = null, VillageKind? kind = null)
        {
            GroundAt(wanted, 40f, out var center);
            _buildCenter = center;
            var size = kind ?? (register ? VillageKind.Capital : VillageKind.Outpost);
            var v = new Village { tribe = tribe, center = center, kind = size };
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

            // 마을 이름마다 다른 시드: 같은 종족이라도 구역마다 집 배치가 다르고, 같은 마을은 늘 같은 모습
            var rng = new System.Random(100 + (int)tribe + StableHash(root.name));
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // 안쪽 고리 6채 + 바깥 고리들 (R-403: 수도 넷째 고리, 마을 셋째 고리, 전초기지 둘째 고리까지). 전쟁 맵의 라인 마을은 작게 둔다
            bool hamlet = size == VillageKind.Hamlet;
            int outer = _warMap && !register ? 0
                : size == VillageKind.Outpost ? Mathf.Max(0, outerHouses) * 2 / 3
                : size != VillageKind.Hamlet ? Mathf.Max(0, outerHouses) : 0;
            // 전쟁 맵 성채 마을은 예전 크기 그대로 (라인·기지 배치가 그 크기에 맞춰져 있다)
            int outer2 = (size == VillageKind.Capital || size == VillageKind.Village && !_warMap) && outer > 0 ? Mathf.Max(0, outerHouses2) : 0;
            int outer3 = size == VillageKind.Capital && outer2 > 0 && !_warMap ? Mathf.Max(0, outerHouses3) : 0;
            v.radius = hamlet ? HamletRingMax + 6f : outer3 > 0 ? OuterRing3Max + 6f : outer2 > 0 ? OuterRing2Max + 6f : outer > 0 ? OuterRingMax + 6f : 22f;
            // 성채·병영·마을 가운데 일터 (R-400). 집은 이 건물들과 길(R-403)을 비켜 선다
            BuildCivic(v, rng);
            var houses = new List<Transform>();
            int innerCount = 6;
            for (int i = 0; i < innerCount + outer + outer2 + outer3; i++)
            {
                bool inner = i < innerCount, ring2 = i >= innerCount + outer && i < innerCount + outer + outer2, ring3 = i >= innerCount + outer + outer2;
                float ang = inner ? i / 6f * Mathf.PI * 2f + R(-0.3f, 0.3f)
                    : ring3 ? (i - innerCount - outer - outer2 + 0.6f) / outer3 * Mathf.PI * 2f + R(-0.1f, 0.1f)
                    : ring2 ? (i - innerCount - outer + 0.25f) / outer2 * Mathf.PI * 2f + R(-0.12f, 0.12f)
                    : (i - innerCount + 0.5f) / outer * Mathf.PI * 2f + R(-0.15f, 0.15f);
                float dist = inner ? (hamlet ? R(HamletRingMin, HamletRingMax) : R(11f, 17f))
                    : ring3 ? R(OuterRing3Min, OuterRing3Max) : ring2 ? R(OuterRing2Min, OuterRing2Max) : R(OuterRingMin, OuterRingMax);
                var at = new Vector3(Mathf.Cos(ang) * dist, 0, Mathf.Sin(ang) * dist);
                if (InWater(center + at, 3f)) continue; // 물가에 걸친 집은 짓지 않는다
                if (Reserved(at, 3.5f)) continue; // 성채·병영·일터 자리
                if (OnRoad(at, 4.5f)) continue; // 마을을 나서는 길 (R-403)
                var yaw = Quaternion.Euler(0, -ang * Mathf.Rad2Deg + 90f, 0);
                var house = new GameObject($"House_{i}").transform;
                house.SetParent(root, false);
                house.localPosition = at;
                house.localRotation = yaw;
                houses.Add(house);
                switch (tribe)
                {
                    case Tribe.Human: HumanHouse(house, size == VillageKind.Capital ? i % 3 != 2 : !hamlet && i % 3 == 0); break;
                    case Tribe.Orc: OrcHut(house, R(0f, 360f)); break;
                    default: ElfHome(house, inner ? i : i % 2, R(0.9f, 1.1f)); break;
                }
                // 집은 콜라이더가 없어 동물이 뚫고 지나가지 않게 바닥 원으로 막는다 (엘프 나무집은 줄기만)
                DragonRecipe.Food.PreyObstacles.AddCircle(house.gameObject, house.position,
                    tribe == Tribe.Human ? 2.4f : tribe == Tribe.Orc ? 2.1f : 2.5f);
            }

            // 테두리 모양: 종족·마을마다 다르고 땅을 따른다 (R-412). 전쟁 맵 마을은 라인 배치에 맞춘 동그라미 그대로
            if (!_warMap) v.wall = PlanOutline(v, root.name, hamlet);
            // 성벽: 인간은 돌 성벽, 오크는 통나무 방책, 엘프는 낮은 덩굴 울타리 (R-428). 엘프 마을은 울타리 바깥을 숲이 한 번 더 감싼다
            BuildWall(tribe, root, center, v.radius, hamlet, v.wall);
            // 밭(성벽 밖)·장작 패는 자리·집 앞 쉼터 (R-400)
            BuildOutskirts(v, rng, houses);

            var landmark = DragonRecipe.Nests.LandscapeArt.Place(tribe + "Landmark", root,
                new Vector3(4f, 0f, 3f), Quaternion.identity, Vector3.one * (hamlet ? 0.7f : 1f));
            if (landmark)
                DragonRecipe.Food.PreyObstacles.AddCircle(landmark.gameObject, landmark.position, 1.4f);
            if (register && size == VillageKind.Capital)
            {
                // 수호신 석상 (수도에만): 깃대 맞은편, 마을 한가운데를 바라본다. 동맹이 맺어지고 풀릴 때 켜고 끈다
                var shrineAt = new Vector3(-5.5f, 0f, -4.5f);
                var shrine = DragonRecipe.Nests.LandscapeArt.Place("GuardianShrine", root, shrineAt,
                    Quaternion.LookRotation(-shrineAt), Vector3.one * 1.15f);
                if (shrine)
                {
                    v.shrine = shrine.gameObject;
                    DragonRecipe.Food.PreyObstacles.AddCircle(v.shrine, shrine.position, 2.6f);
                    v.shrine.SetActive(State != null && TribeLogic.IsAllied(State, tribe));
                }
            }
            if (tribe == Tribe.Elf)
            {
                // 엘프 숲: 마을 둘레 큰 나무들 (넓어진 수도는 더 많이, 부락은 조금)
                int trees = hamlet ? 12 : Mathf.RoundToInt(30f * Mathf.Max(1f, v.radius / 51f));
                for (int i = 0; i < trees; i++)
                {
                    float ang = (i + R(0f, 0.8f)) / trees * Mathf.PI * 2f;
                    float edge = v.EdgeAt(ang); // 숲 가장자리도 굽이친다 (R-412)
                    float dist = R(edge + 1f, edge + (hamlet ? 9f : 16f));
                    if (InWater(center + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist), 3f)) continue;
                    if (OnRoad(new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist), 4f)) continue;
                    var t = new GameObject("ForestTree").transform;
                    t.SetParent(root, false);
                    t.localPosition = new Vector3(Mathf.Cos(ang) * dist, 0, Mathf.Sin(ang) * dist);
                    if (!DragonRecipe.Nests.LandscapeArt.Place(ElfForestModels[i % ElfForestModels.Length], t, Vector3.zero,
                            Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one * R(0.95f, 1.35f)))
                        ElfTree(t, R(1.2f, 1.8f), house: false);
                    DragonRecipe.Food.PreyObstacles.AddCircle(t.gameObject, t.position, 0.6f);
                }
            }
            return v;
        }

        void HumanHouse(Transform t, bool townhouse = false)
        {
            // 수도는 이층집이 많다 (R-400)
            if (townhouse && DragonRecipe.Nests.LandscapeArt.Place("Townhouse", t, Vector3.zero, Quaternion.identity, Vector3.one)) return;
            if (DragonRecipe.Nests.LandscapeArt.Place("Cottage", t, Vector3.zero, Quaternion.identity, Vector3.one)) return;
            Part(PrimitiveType.Cube, "Walls", t, new Vector3(0, 1.4f, 0), new Vector3(4f, 2.8f, 3.4f), new Color(0.85f, 0.78f, 0.62f));
            var roof = Part(PrimitiveType.Cube, "Roof", t, new Vector3(0, 3.3f, 0), new Vector3(2.9f, 2.9f, 3.8f), new Color(0.6f, 0.25f, 0.18f));
            roof.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            Part(PrimitiveType.Cube, "Door", t, new Vector3(0, 0.8f, 1.72f), new Vector3(0.9f, 1.6f, 0.05f), new Color(0.4f, 0.27f, 0.15f));
        }

        void OrcHut(Transform t, float spin)
        {
            if (DragonRecipe.Nests.LandscapeArt.Place("HideLodge", t, Vector3.zero, Quaternion.Euler(0, spin * .07f, 0), Vector3.one)) return;
            Part(PrimitiveType.Cylinder, "Hut", t, new Vector3(0, 1.2f, 0), new Vector3(4f, 1.2f, 4f), new Color(0.35f, 0.27f, 0.2f));
            var cone = Part(PrimitiveType.Cube, "HideRoof", t, new Vector3(0, 3f, 0), new Vector3(3f, 1.8f, 3f), new Color(0.45f, 0.33f, 0.22f));
            cone.transform.localRotation = Quaternion.Euler(45f, spin, 45f);
            for (int i = 0; i < 3; i++)
            {
                var spike = Part(PrimitiveType.Cube, "Spike", t, new Vector3(-1.5f + i * 1.5f, 3.6f, 0), new Vector3(0.15f, 2f, 0.15f), new Color(0.9f, 0.88f, 0.8f));
                spike.transform.localRotation = Quaternion.Euler(0, 0, -20f + i * 20f);
            }
        }

        /// <summary>엘프 숲 나무 모델 세 가지 (R-428): 은빛 큰 나무, 달빛 버드나무, 꼬인 쌍둥이 나무</summary>
        static readonly string[] ElfForestModels = { "ElfTallTree", "ElfWillowTree", "ElfSpiralTree" };

        /// <summary>
        /// 엘프 집 세 가지 (R-428): 큰 나무 뿌리에 들어앉은 뿌리 집, 아치 뿌리 위 꼬투리 집, 큰 잎을 인 잎 지붕 집. 문은 +z (마을 가운데).
        /// 앞뒤로 긴 잎 지붕 집은 울타리에 닿지 않게 안쪽 고리에만 선다 (바깥 고리는 index를 0·1로 넘긴다)
        /// </summary>
        void ElfHome(Transform t, int index, float scale)
        {
            string model = (index % 3) switch { 0 => "ElfRootHome", 1 => "ElfPodHome", _ => "ElfLeafHall" };
            if (DragonRecipe.Nests.LandscapeArt.Place(model, t, Vector3.zero, Quaternion.identity, Vector3.one * scale)) return;
            ElfTree(t, scale);
        }

        /// <summary>
        /// 엘프 나무 (모델이 없을 때 쓰는 기본 도형): 다른 나무(둥근 초록 한 덩이)와 달리 은빛 줄기가 높이 뻗고, 청록 잎이 세 층으로 쌓이며, 꼭대기에 빛나는 꽃이 달린다.
        /// </summary>
        void ElfTree(Transform t, float scale, bool house = true)
        {
            if (house && DragonRecipe.Nests.LandscapeArt.Place("ArborHouse", t, Vector3.zero, Quaternion.identity, Vector3.one * scale)) return;
            var bark = new Color(0.86f, 0.86f, 0.8f);
            Part(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0, 5f * scale, 0), new Vector3(0.7f, 5f * scale, 0.7f), bark);
            // 아래에서 위로 갈수록 작고 밝아지는 잎 세 층
            Part(PrimitiveType.Sphere, "Canopy", t, new Vector3(0, 7.2f * scale, 0), new Vector3(6.6f, 2.2f, 6.6f) * scale, new Color(0.16f, 0.52f, 0.5f));
            Part(PrimitiveType.Sphere, "Canopy", t, new Vector3(0, 9.3f * scale, 0), new Vector3(4.8f, 2.1f, 4.8f) * scale, new Color(0.24f, 0.66f, 0.6f));
            Part(PrimitiveType.Sphere, "Canopy", t, new Vector3(0, 11.2f * scale, 0), new Vector3(3f, 2f, 3f) * scale, new Color(0.42f, 0.82f, 0.72f));
            Part(PrimitiveType.Sphere, "Blossom", t, new Vector3(0, 12.6f * scale, 0), Vector3.one * (0.9f * scale), new Color(1f, 0.95f, 0.65f));
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f + scale * 3f;
                Part(PrimitiveType.Sphere, "Blossom", t, new Vector3(Mathf.Cos(a) * 2.3f * scale, 7.6f * scale, Mathf.Sin(a) * 2.3f * scale),
                    Vector3.one * (0.5f * scale), new Color(1f, 0.82f, 0.9f));
            }
            if (!house) return;
            // 나무 위 집
            Part(PrimitiveType.Cylinder, "TreeHouse", t, new Vector3(0, 5.2f * scale, 0), new Vector3(2.6f, 0.8f, 2.6f), new Color(0.9f, 0.9f, 0.78f));
        }

        /// <summary>성벽 한 칸의 길이 (m)</summary>
        const float WallStep = 6f;

        /// <summary>
        /// 마을 테두리 모양을 정한다 (R-412): 사람 = 모서리가 튀어나온 각진 돌 성벽, 오크 = 땅을 따라 구불구불한 방책, 엘프 = 크게 굽이치는 숲 가장자리.
        /// 마을 이름이 씨앗이라 마을마다 모양이 다르고 같은 마을은 늘 같다. 물은 피하고, 마을 바닥보다 높거나 낮은 땅을 비켜 테두리를 안팎으로 옮긴다.
        /// 안쪽 집 고리(radius − 6)를 넘지 않게 radius − 3부터, 풍경을 비운 마을 자리 안까지만 굽는다
        /// </summary>
        WallOutline PlanOutline(Village v, string name, bool hamlet)
        {
            var style = v.tribe == Tribe.Human ? WallStyle.Bastion : v.tribe == Tribe.Orc ? WallStyle.Palisade : WallStyle.Grove;
            float minR = v.radius - 3f;
            float cap = hamlet ? TribeRoutes.HamletRadius - 1f : TribeLands.VillageRadius - 2f;
            float maxR = Mathf.Max(minR, Mathf.Min(v.radius * 1.4f, cap));
            var center = v.center;
            float Cost(float ang, float r)
            {
                var p = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
                if (InWater(p, 2f)) return TribeWallPlan.Blocked;
                return Mathf.Abs(GroundProbe(p, center.y) - center.y) * 0.35f;
            }
            return TribeWallPlan.Plan(StableHash(name) * 31 + (int)v.tribe, style, minR, maxR, WallSegments((minR + maxR) * 0.5f), Cost);
        }

        /// <summary>테두리 한 바퀴를 몇 칸으로 나눌지 (칸 길이 약 WallStep, 짝수: 앞뒤 성문이 마주 선다)</summary>
        static int WallSegments(float radius)
        {
            int n = Mathf.Max(10, Mathf.RoundToInt(Mathf.PI * 2f * radius / WallStep));
            return n % 2 == 1 ? n + 1 : n;
        }

        /// <summary>그 자리 땅 높이 (마을 풍경 높이 근처에서 위아래로 잰다). 못 재면 fallback</summary>
        static float GroundProbe(Vector3 p, float fallback)
        {
            var from = new Vector3(p.x, fallback + 60f, p.z);
            return Physics.Raycast(from, Vector3.down, out var hit, 160f, ~0, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.5f ? hit.point.y : fallback;
        }

        /// <summary>
        /// 마을 둘레 성벽. 앞뒤 두 군데와 길이 나가는 칸은 성문으로 비우고 양옆에 문탑을 세운다. 물에 걸치는 칸은 세우지 않는다.
        /// - 인간: 회색 돌 성벽 + 위에 톱니(총안). 각진 성벽은 모서리마다 둥근 벽탑 (R-412).
        /// - 오크: 검은 통나무 방책 + 위에 뼈 가시, 문탑에 해골.
        /// 테두리 모양(outline)이 있으면 그 굽이를 따르고, 칸마다 땅 높이에 맞춰 세운다 (R-412). 없으면 radius 동그라미.
        /// 벽은 모양만 있다 (콜라이더 없음: 드래곤·주민·동물이 걸리지 않는다).
        /// </summary>
        void BuildWall(Tribe tribe, Transform root, Vector3 center, float radius, bool low = false, WallOutline outline = null)
        {
            bool orc = tribe == Tribe.Orc, elf = tribe == Tribe.Elf;
            int n = outline != null ? outline.Count : WallSegments(radius);
            // 길이 나가는 쪽 칸도 성문으로 비운다 (R-403)
            var roadGates = new HashSet<int>();
            foreach (float a in _buildRoadAngles)
            {
                float u = Mathf.Repeat(a / (Mathf.PI * 2f), 1f) * n;
                roadGates.Add(Mathf.FloorToInt(u) % n);
            }
            float h = elf ? 1.5f : orc ? 3.2f : 3.6f, thick = elf ? 0.25f : orc ? 0.9f : 1.2f;
            Color body = elf ? new Color(0.84f, 0.86f, 0.82f) : orc ? new Color(0.27f, 0.2f, 0.15f) : new Color(0.62f, 0.62f, 0.6f);
            Color top = elf ? new Color(0.37f, 0.6f, 0.49f) : orc ? new Color(0.9f, 0.88f, 0.8f) : new Color(0.72f, 0.72f, 0.7f);
            int gate = n / 2;
            var wall = new GameObject("Wall").transform;
            wall.SetParent(root, false);
            Vector3 At(int i)
            {
                if (outline != null) return outline.Point(i);
                float ang = i / (float)n * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
            }
            // 땅 높이를 따른다: 마을 바닥보다 조금 높거나 낮은 땅에서도 벽이 뜨거나 묻히지 않게 (조금 묻어 세운다)
            Vector3 OnGround(Vector3 local) => outline == null ? local
                : new Vector3(local.x, Mathf.Clamp(GroundProbe(center + local, center.y) - center.y, -3f, 5f) - 0.15f, local.z);
            bool IsGate(int i) => i % gate == 0 || roadGates.Contains(((i % n) + n) % n);
            // 각진 성벽의 모서리 칸 (벽탑을 세운다)
            var cornerAt = new HashSet<int>();
            if (outline != null)
                foreach (var c in outline.corners)
                    cornerAt.Add(Mathf.RoundToInt(Mathf.Repeat(c / (Mathf.PI * 2f), 1f) * n) % n);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = At(i), q = At((i + 1) % n);
                bool isGate = IsGate(i);
                if (isGate)
                {
                    // 성문: 칸을 비우고 양옆에 문탑
                    foreach (var corner in new[] { p, q })
                    {
                        if (InWater(center + corner, 1.5f)) continue;
                        var c = OnGround(corner);
                        // 엘프 문 기둥: 바깥으로 휜 은빛 기둥에 수정 등불 (R-428)
                        if (elf)
                        {
                            if (!DragonRecipe.Nests.LandscapeArt.Place("ElfFenceGate", wall, c, Quaternion.LookRotation(corner.normalized), Vector3.one * (low ? 0.8f : 1f)))
                                Part(PrimitiveType.Cylinder, "GatePost", wall, c + Vector3.up * 1.6f, new Vector3(0.35f, 1.6f, 0.35f), body);
                            continue;
                        }
                        // 사람 성문은 파란 고깔 지붕을 인 둥근 문탑 (R-400)
                        if (!orc && DragonRecipe.Nests.LandscapeArt.Place("HumanWallTower", wall, c, Quaternion.LookRotation(corner.normalized), Vector3.one * (low ? 0.6f : 0.9f)))
                            continue;
                        Part(PrimitiveType.Cube, "GateTower", wall, c + Vector3.up * ((h + 2.2f) * 0.5f), new Vector3(2.4f, h + 2.2f, 2.4f), body)
                            .transform.localRotation = Quaternion.LookRotation(corner.normalized);
                        if (orc)
                            Part(PrimitiveType.Sphere, "GateSkull", wall, c + Vector3.up * (h + 2.9f), Vector3.one * 1.3f, top);
                        else
                            Part(PrimitiveType.Cube, "GateCap", wall, c + Vector3.up * (h + 2.5f), new Vector3(3f, 0.6f, 3f), top)
                                .transform.localRotation = Quaternion.LookRotation(corner.normalized);
                    }
                    continue;
                }
                var mid = (p + q) * 0.5f;
                if (InWater(center + mid, 2f)) continue;
                // 사람 성벽 벽탑 (R-400): 각진 성벽은 모서리마다, 동그란 성벽은 성문 사이 가운데쯤
                bool tower = outline != null && outline.corners.Length > 0 ? cornerAt.Contains(i) : i % gate == gate / 2;
                if (!orc && !elf && !low && tower && !InWater(center + p, 2f) && !IsGate(i - 1))
                    DragonRecipe.Nests.LandscapeArt.Place("HumanWallTower", wall, OnGround(p), Quaternion.LookRotation(p.normalized), Vector3.one);
                float len = (q - p).magnitude + 0.25f;
                var look = Quaternion.LookRotation((q - p).normalized);
                var m = OnGround(mid);
                var section = DragonRecipe.Nests.LandscapeArt.Place(elf ? "ElfFence" : orc ? "LogWall" : "StoneWall", wall, m, look,
                    new Vector3(1f, low ? (elf ? 0.85f : 0.7f) : 1f, len / 6f));
                if (section) continue;
                if (elf)
                {
                    // 모델이 없을 때: 말뚝 하나 + 가로대 두 줄
                    Part(PrimitiveType.Cylinder, "FencePost", wall, p + Vector3.up * (h * 0.5f), new Vector3(0.22f, h * 0.5f, 0.22f), body);
                    for (int k = 1; k <= 2; k++)
                        Part(PrimitiveType.Cube, "FenceRail", wall, m + Vector3.up * (h * 0.36f * k), new Vector3(0.12f, 0.12f, len), top).transform.localRotation = look;
                    continue;
                }
                Part(PrimitiveType.Cube, "WallSeg", wall, m + Vector3.up * (h * 0.5f), new Vector3(thick, h, len), body).transform.localRotation = look;
                if (orc)
                {
                    // 끝을 깎은 통나무처럼 뼈 가시 두 개
                    for (int k = -1; k <= 1; k += 2)
                        Part(PrimitiveType.Cube, "Spike", wall, m + (q - p).normalized * (k * len * 0.25f) + Vector3.up * (h + 0.45f),
                            new Vector3(0.28f, 0.9f, 0.28f), top).transform.localRotation = look * Quaternion.Euler(0f, 45f, 0f);
                }
                else
                {
                    // 톱니: 칸마다 가운데 하나
                    Part(PrimitiveType.Cube, "Merlon", wall, m + Vector3.up * (h + 0.4f), new Vector3(thick, 0.8f, len * 0.45f), top).transform.localRotation = look;
                }
            }
        }

        TribeMember Spawn(Village v, Vector3 wanted, bool soldier, bool warParty)
        {
            GroundAt(wanted, 6f, out var at);
            var root = new GameObject($"{v.tribe}{(soldier ? "Soldier" : "Resident")}").transform;
            root.SetParent(_membersRoot, false);
            root.SetPositionAndRotation(at, Quaternion.Euler(0, Random.Range(0f, 360f), 0));

            var m = root.gameObject.AddComponent<TribeMember>();
            m.Tribe = v.tribe;
            m.hamlet = v.hamlet;
            m.IsSoldier = soldier;
            m.IsWarParty = warParty;
            m.home = at;
            m.groundY = at.y;
            m.villageCenter = v.center;
            m.phase = Random.Range(0f, 10f);
            m.reload = Random.Range(0.5f, Settings.Combat(v.tribe).reloadMax);
            m.wanderTarget = at;

            string figure = v.tribe.ToString() + (soldier ? "Soldier" : "Resident");
            DragonRecipe.Nests.LandscapeArt.Place(figure, root, Vector3.zero, Quaternion.identity, Vector3.one);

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

        /// <summary>실행마다 같은 문자열 해시 (string.GetHashCode는 실행마다 달라질 수 있다)</summary>
        static int StableHash(string s)
        {
            unchecked
            {
                int h = 17;
                foreach (char ch in s) h = h * 31 + ch;
                return h & 0x7fffffff;
            }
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
