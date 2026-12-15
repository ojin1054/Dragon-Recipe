using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Skills;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 비행 기병 (R-403): 종족이 공격받으면 성채·병영(부락은 본 마을)에서 날개 달린 탈것을 탄 병사가 날아올라 드래곤과 공중전을 한다.
    /// - 사람: 갈색 큰 매를 탄 쇠뇌 기사 (고르게 빠르고 잘 돈다)
    /// - 오크: 가죽 날개 박쥐 짐승을 탄 창잡이 (느리지만 좁게 돌고, 창이 아프다)
    /// - 엘프: 달빛 나방을 탄 궁수 (가장 빠르고 높이 솟지만 덜 돈다)
    /// 둘·셋씩 편대를 짜고, 편대장은 높이에서 내리꽂는 붐앤줌을, 윙맨은 양옆으로 벌어져 조이고 꼬리를 잡는다 (SkyAce).
    /// 구체·브레스에 맞아 체력이 다하면 연기를 끌며 빙글빙글 떨어진다. 드래곤과 부딪치면 서로 다친다.
    /// 경보가 끝나거나 드래곤이 땅에 내려앉으면 마을로 돌아가 내려앉는다. 화면 문구는 없다.
    /// </summary>
    public class TribeSkyRiders : MonoBehaviour, ISkillTarget
    {
        public TribeWorld world;
        public FlightSession session;

        [Tooltip("종족마다 한꺼번에 떠 있는 비행 기병 수")]
        public int maxPerTribe = 6;
        [Tooltip("기병 체력 (구체·브레스 피해로 깎인다)")]
        public float health = 3f;
        [Tooltip("쏘는 간격 (s, 이 사이에서)")]
        public float fireMin = 1.6f, fireMax = 2.5f;
        [Tooltip("드래곤과 부딪쳤을 때 드래곤이 받는 피해 · 기병이 받는 피해")]
        public float ramDamage = 4f, ramSelfDamage = 2f;
        [Tooltip("떨어진 기병이 땅에 남아 있는 시간 (s)")]
        public float wreckTime = 6f;

        /// <summary>종족별 탄: 피해 · 속도 · 퍼짐 (도)</summary>
        static float BoltDamage(Tribe t) => t == Tribe.Orc ? 4.5f : t == Tribe.Elf ? 2.2f : 2.6f;
        static float BoltSpeed(Tribe t) => t == Tribe.Orc ? 48f : t == Tribe.Elf ? 80f : 64f;
        static float BoltSpread(Tribe t) => t == Tribe.Orc ? 3.2f : t == Tribe.Elf ? 1.2f : 2f;

        /// <summary>탈것마다 기동 성능 (드래곤 최고 속도에 맞춰 늘린다)</summary>
        public static AceParams ParamsFor(Tribe t)
        {
            var a = AceParams.Default;
            switch (t)
            {
                case Tribe.Orc:
                    a.cruiseSpeed = 20f; a.minSpeed = 10f; a.maxSpeed = 34f; a.cornerSpeed = 18f; a.maxTurnRate = 120f;
                    a.accel = 8f; a.turnBleed = 11f; a.fireRange = 38f; a.fireCone = 11f; a.boomHeight = 24f;
                    break;
                case Tribe.Elf:
                    a.cruiseSpeed = 27f; a.minSpeed = 13f; a.maxSpeed = 48f; a.cornerSpeed = 30f; a.maxTurnRate = 85f;
                    a.accel = 8f; a.gravityGain = 6f; a.fireRange = 60f; a.fireCone = 7f; a.boomHeight = 42f; a.extendDistance = 90f;
                    break;
            }
            return a;
        }

        class Rider
        {
            public Transform root, visual, wingL, wingR;
            public Tribe tribe;
            public AcePilot pilot;
            public AceParams ap;
            public Vector3 pos, fwd;
            public float speed, hp, nextShot, roll, flap;
            public Rider lead;
            public Vector3 home;
            public bool down, crashed;
            public Vector3 fall;
            public float spin, gone, nextSmoke, groundY, groundAt;
            public Vector3 lastFwd;
        }

        class Bolt
        {
            public Transform t;
            public Vector3 vel;
            public float age, damage;
        }

        readonly List<Rider> _riders = new List<Rider>();
        readonly List<Bolt> _bolts = new List<Bolt>();
        readonly float[] _alarmUntil = new float[3];
        readonly float[] _nextScramble = new float[3];
        static Material _boltMat;

        public int Count => _riders.Count;

        /// <summary>떠 있는(떨어지지 않은) 그 종족 기병 수</summary>
        public int Airborne(Tribe t)
        {
            int n = 0;
            foreach (var r in _riders)
                if (r.tribe == t && !r.down) n++;
            return n;
        }

        void OnEnable() => SkillTargets.Register(this);
        void OnDisable() => SkillTargets.Unregister(this);

        /// <summary>새 비행: 모두 치운다</summary>
        public void Clear()
        {
            foreach (var r in _riders)
                if (r.root) Destroy(r.root.gameObject);
            _riders.Clear();
            foreach (var b in _bolts)
                if (b.t) Destroy(b.t.gameObject);
            _bolts.Clear();
            for (int i = 0; i < 3; i++) { _alarmUntil[i] = -1f; _nextScramble[i] = 0f; }
        }

        /// <summary>
        /// 경보: 그 종족 기병이 launch 위(성채·병영 지붕)에서 날아오른다. 이미 떠 있으면 시간만 늘리고 모자란 만큼만 더 띄운다.
        /// home은 돌아가 내려앉을 마을 가운데
        /// </summary>
        public void Scramble(Tribe tribe, IReadOnlyList<Vector3> launch, Vector3 home, int count, float alarmFor)
        {
            int ti = (int)tribe;
            _alarmUntil[ti] = Mathf.Max(_alarmUntil[ti], Time.time + alarmFor);
            if (Time.time < _nextScramble[ti]) return;
            int want = Mathf.Min(count, maxPerTribe) - Airborne(tribe);
            if (want <= 0) return;
            _nextScramble[ti] = Time.time + 6f; // 한꺼번에 몰려 뜨지 않게
            var ap = ParamsFor(tribe);
            float k = SpeedScale();
            ap.cruiseSpeed *= k; ap.minSpeed *= k; ap.maxSpeed *= k; ap.cornerSpeed *= k;
            Rider lead = null;
            int inFlight = 0;
            for (int i = 0; i < want; i++)
            {
                Vector3 from = launch != null && launch.Count > 0 ? launch[i % launch.Count] : home;
                // 편대: 셋씩 (편대장 하나 + 양옆 윙맨)
                bool leader = inFlight == 0;
                int side = leader ? 1 : (inFlight % 2 == 1 ? -1 : 1);
                var r = Make(tribe, from + Vector3.up * (6f + i * 0.8f) + Random.insideUnitSphere * 1.5f, home, ap);
                if (r == null) continue;
                r.pilot = new AcePilot(leader ? 0 : 1, side, leader && (i / 3) % 2 == 0);
                r.pilot.until = Time.time + 1.2f + i * 0.25f;
                r.lead = leader ? null : lead;
                r.nextShot = Time.time + Random.Range(1.5f, 3f);
                if (leader) lead = r;
                inFlight = (inFlight + 1) % 3;
                SkillFx.Burst(from + Vector3.up * 5f, new Color(0.85f, 0.8f, 0.7f), 1.4f);
            }
        }

        /// <summary>드래곤이 빠를수록(성장·업그레이드) 기병도 빨리 난다</summary>
        float SpeedScale()
        {
            var d = session ? session.dragon : null;
            float top = d && d.Model != null && d.Model.Params != null ? d.Model.Params.maxSpeed : 40f;
            return Mathf.Clamp(top / 40f, 0.75f, 1.8f);
        }

        Rider Make(Tribe tribe, Vector3 at, Vector3 home, in AceParams ap)
        {
            var root = new GameObject(tribe + "SkyRider").transform;
            root.SetParent(transform, false);
            root.position = at;
            var visual = new GameObject("Mount").transform;
            visual.SetParent(root, false);
            string body = tribe + "SkyMount";
            if (!DragonRecipe.Nests.LandscapeArt.Place(body, visual, Vector3.zero, Quaternion.identity, Vector3.one))
            {
                Destroy(root.gameObject);
                return null;
            }
            // 날개는 어깨에서 퍼덕인다 (모델은 오른쪽 날개, 왼쪽은 거울)
            var wingAt = WingRoot(tribe);
            var wingL = new GameObject("WingL").transform;
            wingL.SetParent(visual, false);
            wingL.localPosition = new Vector3(-wingAt.x, wingAt.y, wingAt.z);
            DragonRecipe.Nests.LandscapeArt.Place(body + "Wing", wingL, Vector3.zero, Quaternion.identity, new Vector3(-1f, 1f, 1f));
            var wingR = new GameObject("WingR").transform;
            wingR.SetParent(visual, false);
            wingR.localPosition = wingAt;
            DragonRecipe.Nests.LandscapeArt.Place(body + "Wing", wingR, Vector3.zero, Quaternion.identity, Vector3.one);
            var dir = home - at;
            dir.y = 0f;
            var r = new Rider
            {
                root = root, visual = visual, wingL = wingL, wingR = wingR, tribe = tribe, ap = ap,
                pos = at, fwd = dir.sqrMagnitude > 1f ? -dir.normalized : Random.onUnitSphere,
                speed = ap.cruiseSpeed * 0.7f, hp = health, home = home, groundY = at.y - 6f, flap = Random.Range(0f, 10f)
            };
            r.fwd.y = 0f;
            r.fwd = r.fwd.sqrMagnitude > 0.01f ? r.fwd.normalized : Vector3.forward;
            r.lastFwd = r.fwd;
            _riders.Add(r);
            return r;
        }

        /// <summary>날개 어깨 자리 (모델 로컬)</summary>
        static Vector3 WingRoot(Tribe t) => t == Tribe.Orc ? new Vector3(0.55f, 0.55f, 0.35f) : t == Tribe.Elf ? new Vector3(0.35f, 0.55f, 0.25f) : new Vector3(0.45f, 0.6f, 0.3f);

        void Update()
        {
            if (GamePause.IsPaused || _riders.Count == 0 && _bolts.Count == 0) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var dragon = session ? session.dragon : null;
            bool active = session && session.Current == FlightSession.State.Flying && dragon && dragon.IsFlying && dragon.Model != null;
            Vector3 target = active ? dragon.Model.Position : Vector3.zero;
            Vector3 targetVel = active ? dragon.Model.Velocity : Vector3.zero;
            float hitRadius = active ? dragon.collisionRadius * Mathf.Max(1f, dragon.transform.localScale.x) + 0.6f : 1f;

            for (int i = _riders.Count - 1; i >= 0; i--)
            {
                var r = _riders[i];
                if (!r.root) { _riders.RemoveAt(i); continue; }
                if (r.down)
                {
                    if (Fall(r, dt)) { Destroy(r.root.gameObject); _riders.RemoveAt(i); }
                    continue;
                }
                bool returning = !active || Time.time >= _alarmUntil[(int)r.tribe];
                if (Time.time >= r.groundAt)
                {
                    r.groundAt = Time.time + 0.4f;
                    r.groundY = GroundBelow(r.pos, r.groundY);
                }
                var lead = r.lead != null && !r.lead.down && r.lead.root ? r.lead : null;
                var c = new AceContext
                {
                    pos = r.pos, fwd = r.fwd, speed = r.speed, target = target, targetVel = targetVel, time = Time.time,
                    groundY = r.groundY, hasLead = lead != null, leadPos = lead != null ? lead.pos : Vector3.zero,
                    leadFwd = lead != null ? lead.fwd : Vector3.forward, returning = returning, home = r.home
                };
                var cmd = SkyAce.Plan(ref r.pilot, c, r.ap, BoltSpeed(r.tribe));
                SkyAce.Fly(ref r.pos, ref r.fwd, ref r.speed, cmd, dt, r.ap);
                if (r.pos.y < r.groundY + 2f) r.pos.y = r.groundY + 2f;

                // 돌아와 마을 위에 닿으면 내려앉아 사라진다
                if (returning)
                {
                    var flat = r.pos - r.home;
                    flat.y = 0f;
                    if (flat.magnitude < 14f) { Destroy(r.root.gameObject); _riders.RemoveAt(i); continue; }
                }
                else
                {
                    if (cmd.fire && Time.time >= r.nextShot)
                    {
                        r.nextShot = Time.time + Random.Range(fireMin, fireMax);
                        Shoot(r, target, targetVel);
                    }
                    // 몸통 박치기: 서로 다친다
                    if ((r.pos - target).magnitude < hitRadius + 1.4f)
                    {
                        dragon.ApplyDamage(ramDamage);
                        dragon.Model.Jolt(Random.value < 0.5f ? -18f : 18f, -5f, 0f);
                        SkillFx.Burst(r.pos, new Color(1f, 0.92f, 0.75f), 1.3f);
                        r.fwd = (r.pos - target).normalized;
                        r.pilot.move = AceMove.Extend;
                        r.pilot.since = Time.time;
                        r.pilot.until = Time.time + 1.2f;
                        r.pilot.anchor = r.pos;
                        r.pilot.heading = new Vector3(r.fwd.x, 0f, r.fwd.z).normalized;
                        Damage(r, ramSelfDamage);
                        if (r.down) continue;
                    }
                }
                Pose(r, cmd, dt);
            }
            UpdateBolts(dt, active, dragon, target, hitRadius);
        }

        /// <summary>몸 기울기·날갯짓: 도는 만큼 기울고, 내리꽂을 땐 날개를 접고, 솟을 땐 세게 퍼덕인다</summary>
        void Pose(Rider r, in AceCommand cmd, float dt)
        {
            // 도는 속도(좌우)에 비례해 기운다
            var a = new Vector3(r.lastFwd.x, 0f, r.lastFwd.z);
            var b = new Vector3(r.fwd.x, 0f, r.fwd.z);
            float yawRate = a.sqrMagnitude > 1e-4f && b.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(a, b, Vector3.up) / dt : 0f;
            r.lastFwd = r.fwd;
            float bank = Mathf.Clamp(-yawRate * 0.75f, -75f, 75f) - cmd.roll;
            r.roll = Mathf.Lerp(r.roll, bank, 5f * dt);
            r.root.position = r.pos;
            r.root.rotation = Quaternion.LookRotation(r.fwd) * Quaternion.Euler(0f, 0f, r.roll);

            var move = r.pilot.move;
            bool tucked = move == AceMove.BoomDive || (move == AceMove.Extend && r.fwd.y < -0.1f);
            bool hard = move == AceMove.Zoom || move == AceMove.Scramble || move == AceMove.Break || move == AceMove.BoomClimb || r.fwd.y > 0.3f;
            float rate = r.tribe == Tribe.Elf ? 6f : r.tribe == Tribe.Orc ? 9f : 7.5f;
            r.flap += dt * rate * (hard ? 1.5f : 1f);
            float amp = tucked ? 0f : hard ? 48f : 30f;
            float fold = tucked ? -55f : 0f; // 내리꽂을 땐 날개를 뒤로 접는다
            float wing = Mathf.Sin(r.flap) * amp;
            if (r.wingL) r.wingL.localRotation = Quaternion.Euler(0f, -fold, -wing);
            if (r.wingR) r.wingR.localRotation = Quaternion.Euler(0f, fold, wing);
        }

        void Shoot(Rider r, Vector3 target, Vector3 targetVel)
        {
            float speed = BoltSpeed(r.tribe);
            Vector3 from = r.pos + r.fwd * 1.6f + Vector3.up * 0.4f;
            HostileLead(from, target, targetVel, speed, out var dir);
            float spread = BoltSpread(r.tribe);
            dir = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * dir;
            var go = new GameObject(r.tribe == Tribe.Orc ? "SkyJavelin" : "SkyBolt");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir));
            DragonRecipe.Nests.LandscapeArt.Place(r.tribe == Tribe.Orc ? "SkyJavelin" : "SkyBolt", go.transform, Vector3.zero, Quaternion.identity,
                Vector3.one * (r.tribe == Tribe.Elf ? 0.85f : 1f));
            Dress(go, r.tribe);
            _bolts.Add(new Bolt { t = go.transform, vel = dir * speed + r.fwd * r.speed * 0.5f, damage = BoltDamage(r.tribe) });
        }

        /// <summary>종족별 탄 빛깔: 하늘·숲·바위 어디서 날아와도 눈에 띄게 채도를 높였다</summary>
        static Color BoltColor(Tribe t) =>
            t == Tribe.Elf ? new Color(0.35f, 1f, 0.65f) : t == Tribe.Orc ? new Color(1f, 0.42f, 0.12f) : new Color(1f, 0.82f, 0.3f);

        /// <summary>
        /// 날아오는 탄이 잘 보이게: 하얗게 달아오른 머리에서 종족 빛깔로 식어 가는 긴 꼬리,
        /// 탄을 감싼 빛무리(멀어져도 화면에서 일정 크기 아래로 줄지 않는다), 지나간 자리의 반짝이
        /// </summary>
        static void Dress(GameObject go, Tribe tribe)
        {
            var c = BoltColor(tribe);
            bool orc = tribe == Tribe.Orc;
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = BoltMat;
            trail.time = orc ? 0.55f : 0.45f;
            trail.minVertexDistance = 0.4f;
            trail.widthMultiplier = orc ? 0.55f : 0.38f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.7f), new Keyframe(1f, 0f));
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.75f), 0f), new GradientColorKey(c, 0.2f), new GradientColorKey(c * 0.8f, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            BoltGlow.Attach(go, orc ? 0.45f : 0.32f, c, 0.035f);
        }

        static void HostileLead(Vector3 from, Vector3 target, Vector3 vel, float speed, out Vector3 dir)
        {
            DragonRecipe.Hostile.HostileRules.LeadDirection(from, target, vel, speed, out dir);
            if (dir.sqrMagnitude < 1e-4f) dir = (target - from).normalized;
        }

        void UpdateBolts(float dt, bool active, DragonFlightController dragon, Vector3 target, float hitRadius)
        {
            for (int i = _bolts.Count - 1; i >= 0; i--)
            {
                var b = _bolts[i];
                if (!b.t) { _bolts.RemoveAt(i); continue; }
                b.age += dt;
                if (b.age > 2.6f) { Destroy(b.t.gameObject); _bolts.RemoveAt(i); continue; }
                b.vel += Vector3.down * 4f * dt;
                Vector3 from = b.t.position, to = from + b.vel * dt;
                if (active && DragonRecipe.Hostile.HostileRules.SegmentDistance(from, to, target) <= hitRadius)
                {
                    dragon.ApplyDamage(b.damage);
                    dragon.Model.Jolt(Random.Range(-7f, 7f), Random.Range(-3f, 2f), 0f);
                    SkillFx.Burst(b.t.position, new Color(1f, 0.85f, 0.7f), 0.6f);
                    Destroy(b.t.gameObject);
                    _bolts.RemoveAt(i);
                    continue;
                }
                if (Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore))
                {
                    Destroy(b.t.gameObject);
                    _bolts.RemoveAt(i);
                    continue;
                }
                b.t.position = to;
                b.t.rotation = Quaternion.LookRotation(b.vel);
            }
        }

        // ───────── 맞고 떨어지기 ─────────

        void Damage(Rider r, float amount)
        {
            if (r.down || amount <= 0f) return;
            r.hp -= amount;
            SkillFx.Burst(r.pos + Vector3.up * 0.5f, new Color(1f, 0.95f, 0.85f), 0.5f);
            if (r.hp > 0f) return;
            r.down = true;
            r.fall = r.fwd * r.speed * 0.6f;
            r.spin = (Random.value < 0.5f ? -1f : 1f) * Random.Range(260f, 420f);
            SkillTargets.RaiseDefeated(r.root);
            if (world) world.OnRiderDowned(r.tribe, r.pos);
        }

        /// <summary>떨어지는 중: 연기를 끌며 빙글빙글 돌다 땅에 처박힌다. 다 끝나면 true</summary>
        bool Fall(Rider r, float dt)
        {
            if (r.crashed)
            {
                r.gone += dt;
                return r.gone >= wreckTime;
            }
            r.fall += Vector3.down * 22f * dt;
            r.fall = Vector3.ClampMagnitude(r.fall, 55f);
            r.pos += r.fall * dt;
            r.roll += r.spin * dt;
            if (Time.time >= r.nextSmoke)
            {
                r.nextSmoke = Time.time + 0.08f;
                SkillFx.Puff(r.pos, Vector3.up * 1.5f, 0.6f, 2.2f, 1.1f, new Color(0.25f, 0.24f, 0.24f, 0.8f));
            }
            float ground = GroundBelow(r.pos, r.groundY);
            if (r.pos.y <= ground + 0.4f)
            {
                r.pos.y = ground + 0.4f;
                r.crashed = true;
                SkillFx.Burst(r.pos, new Color(0.6f, 0.5f, 0.4f), 2.2f);
                r.root.rotation = Quaternion.Euler(0f, r.root.eulerAngles.y, Random.Range(60f, 110f));
                r.root.position = r.pos;
                if (r.wingL) r.wingL.localRotation = Quaternion.Euler(0f, 0f, -70f);
                if (r.wingR) r.wingR.localRotation = Quaternion.Euler(0f, 0f, 10f);
                return false;
            }
            var down = r.fall.sqrMagnitude > 0.01f ? r.fall.normalized : Vector3.down;
            r.root.position = r.pos;
            r.root.rotation = Quaternion.LookRotation(Vector3.Lerp(r.fwd, down, 0.6f)) * Quaternion.Euler(0f, 0f, r.roll);
            float wing = Mathf.Sin(Time.time * 18f) * 60f;
            if (r.wingL) r.wingL.localRotation = Quaternion.Euler(0f, 0f, -wing);
            if (r.wingR) r.wingR.localRotation = Quaternion.Euler(0f, 0f, wing * 0.3f);
            return false;
        }

        static float GroundBelow(Vector3 p, float fallback)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + 2f, p.z), Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return Mathf.Min(fallback, 0f);
        }

        static Material BoltMat
        {
            get
            {
                if (_boltMat) return _boltMat;
                var shader = Shader.Find("Sprites/Default");
                if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
                _boltMat = new Material(shader) { name = "SkyRiderTrail" };
                return _boltMat;
            }
        }

        // ───────── 스킬 대상 ─────────

        static Vector3 Body(Rider r) => r.pos;

        public int ApplySkill(SkillArea area, SkillHit hit, List<Transform> hits)
        {
            int n = 0;
            // 떨어뜨리면 경보가 울려 새 기수가 목록에 붙는다 → 맞기 전 숫자까지만 돈다
            for (int i = 0, count = _riders.Count; i < count; i++)
            {
                var r = _riders[i];
                if (!r.root || r.down || !area.Contains(Body(r), 1.8f)) continue;
                float dmg = Mathf.Max(0f, hit.damage) + Mathf.Max(0f, hit.burn) * 0.6f;
                // 기절·잠은 탈것이 날갯짓을 멈춰 그대로 떨어진다
                if (hit.stun > 0f || hit.sleep > 0f) dmg = Mathf.Max(dmg, r.hp);
                if (hit.push.sqrMagnitude > 0f) r.fwd = Vector3.Slerp(r.fwd, hit.push.normalized, 0.6f).normalized;
                hits?.Add(r.root);
                Damage(r, dmg);
                n++;
            }
            return n;
        }

        public bool ProjectileHit(Vector3 from, Vector3 to, float radius, out Vector3 point)
        {
            point = default;
            float best = float.MaxValue;
            foreach (var r in _riders)
            {
                if (!r.root || r.down) continue;
                var p = Body(r);
                if (SkillRules.SegmentDistance(from, to, p) > radius + 1.8f) continue;
                float d = (p - from).sqrMagnitude;
                if (d < best) { best = d; point = p; }
            }
            return best < float.MaxValue;
        }

        public void CollectAimPoints(List<Vector3> points)
        {
            foreach (var r in _riders)
                if (r.root && !r.down) points.Add(Body(r));
        }

        public void CollectHealth(List<UnitHealth> into)
        {
            foreach (var r in _riders)
                if (r.root && !r.down && r.hp < health) into.Add(new UnitHealth(r.root, r.hp / Mathf.Max(0.01f, health)));
        }
    }
}
