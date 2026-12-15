using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Hostile;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 전쟁 포탑: 라인과 마을을 지키는 종족 탑. 몸체는 서 있고 머리(쇠뇌·뼈 창 던지개·빛 수정)가 돌아 겨눈다.
    /// - 전쟁 맵: 라인마다 편든 쪽 탑(라인 마을 앞)과 적 탑(적 진영 앞). 적 병사는 편든 쪽 탑을, 편든 쪽 병사는 적 탑을 쳐서 무너뜨려야 지나간다.
    /// - 평소 비행 맵: 전쟁 중인 두 마을이 적 마을 쪽에 탑을 세운다. 진군해 오는 적 병사를 쏘고, 병사는 탑부터 부순다.
    /// - 드래곤 견제: 참전한 드래곤의 적 편 탑(그리고 드래곤에게 적대인 종족의 탑)은 드래곤이 사거리에 들면 드래곤부터 쏜다.
    /// - 드래곤 스킬로도 탑을 부순다. 적 탑을 무너뜨리면 승률이 오르고, 편든 쪽 탑을 잃으면 한 번 뚫린 것으로 센다.
    /// 탑은 비행마다 새로 선다 (Populate).
    /// </summary>
    public partial class TribeWorld
    {
        public sealed class WarTower
        {
            public Tribe tribe;
            public Transform root;
            internal Transform head;
            internal Collider body;
            /// <summary>땅에 닿은 가운데</summary>
            public Vector3 position;
            public float hp, maxHp;
            internal float reload;
            internal float fallT = -1f;
            internal Vector3 fallAxis;
            internal Quaternion standRot;
            internal float flash;
            public bool IsDown => hp <= 0f;
            /// <summary>머리 높이 (쏘는 곳, 스킬이 맞는 곳)</summary>
            public Vector3 Top => position + Vector3.up * HeadY(tribe);
        }

        readonly List<WarTower> _towers = new List<WarTower>();
        Transform _towersRoot;
        /// <summary>전쟁 맵: 편든 쪽 병사가 적 진영에 닿은 수 (역습)</summary>
        int _pushReached;

        public IReadOnlyList<WarTower> Towers => _towers;

        static float HeadY(Tribe t) => t switch { Tribe.Orc => 8.0f, Tribe.Elf => 9.2f, _ => 8.4f };

        void ClearTowers()
        {
            if (_towersRoot) Destroy(_towersRoot.gameObject);
            _towers.Clear();
            _towersRoot = new GameObject("WarTowers").transform;
            _towersRoot.SetParent(transform, false);
        }

        WarTower BuildTower(Tribe tribe, Vector3 wanted, Vector3 facing)
        {
            GroundAt(wanted, 14f, out var ground);
            facing.y = 0f;
            var rot = Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward);
            var root = new GameObject($"WarTower_{tribe}").transform;
            root.SetParent(_towersRoot, false);
            root.SetPositionAndRotation(ground, rot);
            DragonRecipe.Nests.LandscapeArt.Place(tribe + "Tower", root, Vector3.zero, Quaternion.identity, Vector3.one);
            var head = DragonRecipe.Nests.LandscapeArt.Place(tribe + "TowerHead", root, Vector3.up * HeadY(tribe), Quaternion.identity, Vector3.one);
            // 몸통 콜라이더: 화살이 꽂히고 드래곤이 뚫고 지나가지 않는다 (무너지면 끈다)
            var cap = root.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = 2.1f;
            cap.height = HeadY(tribe);
            cap.center = Vector3.up * (HeadY(tribe) * 0.5f);
            DragonRecipe.Food.PreyObstacles.AddCircle(root.gameObject, ground, 3f);
            var s = Settings;
            var t = new WarTower
            {
                tribe = tribe, root = root, head = head, body = cap, position = ground, standRot = rot,
                hp = s.towerHp, maxHp = s.towerHp, reload = Random.Range(0.5f, s.towerReload)
            };
            _towers.Add(t);
            return t;
        }

        /// <summary>평소 비행 맵: 전쟁 중인 두 마을이 적 마을 쪽 성벽 밖에 탑을 세운다</summary>
        void BuildVillageTowers(WarState war)
        {
            int n = Mathf.Max(0, Settings.villageWarTowers);
            foreach (var t in new[] { war.sideA, war.sideB })
            {
                var v = _villages[(int)t];
                var e = _villages[(int)war.Enemy(t)];
                if (v == null || e == null) continue;
                Vector3 dir = FlatDir(v.center, e.center);
                for (int i = 0; i < n; i++)
                {
                    float ang = (i - (n - 1) * 0.5f) * 26f;
                    var towerDir = Quaternion.AngleAxis(ang, Vector3.up) * dir;
                    Vector3 at = v.center + towerDir * (v.EdgeToward(towerDir) + 10f);
                    BuildTower(t, DryNear(at, 4f), dir);
                }
            }
        }

        // ───────── 매 프레임 ─────────

        void UpdateTowers(float dt, bool flying, Vector3 dragonPos, Vector3 dragonVel)
        {
            var st = State;
            if (st == null) return;
            var s = Settings;
            float range2 = s.towerRange * s.towerRange;
            foreach (var t in _towers)
            {
                if (t == null || !t.root) continue;
                if (t.fallT >= 0f)
                {
                    Collapse(t, dt);
                    continue;
                }
                if (t.flash > 0f) t.flash = Mathf.Max(0f, t.flash - dt * 3f);
                if (t.head) t.head.localPosition = Vector3.MoveTowards(t.head.localPosition, Vector3.up * HeadY(t.tribe), dt); // 반동에서 돌아온다

                Vector3 top = t.Top;
                // 드래곤 견제: 드래곤에게 적대인 탑은 사거리 안의 드래곤부터 쏜다
                bool atDragon = flying && HostileToDragon(t, st) && (dragonPos - top).sqrMagnitude <= range2;
                TribeMember foe = atDragon ? null : TowerFoe(t, st, top, range2);
                if (!atDragon && !foe)
                {
                    t.reload = Mathf.Max(t.reload - dt, 0.4f); // 겨눌 게 없으면 곧 쏠 수 있게 장전만 해 둔다
                    continue;
                }
                Vector3 aim = atDragon ? dragonPos : foe.transform.position + Vector3.up * 1f;
                if (t.head)
                {
                    Vector3 look = aim - t.head.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                        t.head.rotation = Quaternion.Slerp(t.head.rotation, Quaternion.LookRotation(look), 5f * dt);
                }
                t.reload -= dt;
                if (t.reload > 0f) continue;
                t.reload = s.towerReload * Random.Range(0.85f, 1.15f);
                Vector3 vel = atDragon ? dragonVel : Vector3.zero;
                FireBolt(t, aim, vel, atDragon, foe);
            }
        }

        /// <summary>이 탑이 드래곤을 쏘는지 (스킬 자동 조준용)</summary>
        public bool TowerShootsDragon(WarTower t) => t != null && State != null && HostileToDragon(t, State);

        /// <summary>이 탑이 드래곤을 쏘는지: 참전한 드래곤의 적 편이거나, 드래곤에게 적대인 종족</summary>
        bool HostileToDragon(WarTower t, TribeState st)
        {
            var war = st.war;
            if (war.status == WarStatus.Joined) return t.tribe == war.Enemy(war.joined) || (t.tribe != war.joined && Aggressive(t, st));
            return Aggressive(t, st);
        }

        bool Aggressive(WarTower t, TribeState st) => TribeLogic.AggressionOf(st, t.tribe, Settings) == Aggression.Full;

        /// <summary>탑이 쏠 적 병사: 사거리 안에서 가장 가까운, 서 있는 적 편 병사</summary>
        TribeMember TowerFoe(WarTower t, TribeState st, Vector3 top, float range2)
        {
            TribeMember best = null;
            float bestD = range2;
            foreach (var m in _members)
            {
                if (!m || m.IsDown || !IsTowerFoe(t, m, st)) continue;
                float d = (m.transform.position - top).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = m;
                }
            }
            return best;
        }

        /// <summary>
        /// 이 탑에게 m이 적인지. 전쟁 맵: 편든 쪽 탑 ↔ 침입자·점령 수비대, 적 탑 ↔ 편든 쪽 주민·병사.
        /// 평소 비행 맵: 전쟁 상대 편의 전쟁터 병사
        /// </summary>
        bool IsTowerFoe(WarTower t, TribeMember m, TribeState st)
        {
            if (m.Tribe == t.tribe || m.nestRaider) return false;
            var war = st.war;
            if (_warMap)
            {
                if (war.status != WarStatus.Joined) return false;
                return t.tribe == war.joined ? (m.IsRaider || m.garrison) : !m.IsRaider && !m.garrison && m.Tribe == war.joined;
            }
            // 평소 비행 맵의 망루 방어전: 편든 쪽 탑은 몰려오는 침입자도 쏜다
            if (m.IsRaider) return war.status == WarStatus.Joined && t.tribe == war.joined;
            return m.IsWarParty && war.Involves(t.tribe) && m.Tribe == war.Enemy(t.tribe);
        }

        /// <summary>탑 머리에서 큰 쇠뇌 화살(오크는 돌촉 창, 엘프는 빛 화살)을 쏜다</summary>
        void FireBolt(WarTower t, Vector3 aim, Vector3 aimVel, bool atDragon, TribeMember foe)
        {
            var s = Settings;
            Transform head = t.head ? t.head : t.root;
            Vector3 from = head.position + Vector3.up * 1.6f + head.forward * 1.8f;
            HostileRules.LeadDirection(from, aim, aimVel, s.towerBoltSpeed, out var dir);
            float spread = atDragon ? 1.2f : 2f;
            dir = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * dir;

            bool elf = t.tribe == Tribe.Elf;
            var color = t.tribe == Tribe.Orc ? new Color(0.35f, 0.24f, 0.15f) : elf ? new Color(0.7f, 1f, 0.95f) : new Color(0.3f, 0.3f, 0.32f);
            var go = Part(PrimitiveType.Cube, "TowerBolt", null, Vector3.zero, new Vector3(0.16f, 0.16f, 2.4f), color);
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir));
            go.transform.SetParent(transform, true);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = TrailMat;
            trail.time = 0.3f;
            trail.widthMultiplier = 0.28f;
            var c = elf ? new Color(0.6f, 1f, 0.92f) : new Color(1f, 0.85f, 0.6f);
            trail.startColor = new Color(c.r, c.g, c.b, 0.9f);
            trail.endColor = new Color(c.r, c.g, c.b, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (t.head) t.head.localPosition = Vector3.up * HeadY(t.tribe) - t.head.localRotation * Vector3.forward * 0.25f; // 쏘는 반동

            var st = State;
            var p = new Projectile { t = go.transform, velocity = dir * s.towerBoltSpeed, damage = s.towerDamage, hurtsDragon = atDragon };
            if (!atDragon && foe && st != null)
            {
                if (foe.IsRaider || foe.garrison) { p.hitsRaiders = true; p.raiderTribe = foe.Tribe; }
                else if (_warMap) { p.hitsAllies = true; p.allyTribe = foe.Tribe; }
                else { p.hitsFoe = true; p.foeTribe = foe.Tribe; }
            }
            _projectiles.Add(p);
        }

        // ───────── 부수기 ─────────

        /// <summary>
        /// 탑에 피해를 준다. 무너지면 true. byDragon이면 드래곤이 한 것
        /// (참전한 전쟁의 적 탑이 아닌 탑을 무너뜨리면 그 종족 호감도가 깎인다)
        /// </summary>
        public bool DamageTower(WarTower t, float amount, bool byDragon)
        {
            if (t == null || t.IsDown || amount <= 0f) return false;
            t.hp -= amount;
            t.flash = 1f;
            if (byDragon) RaiseAlarm(t.tribe, t.position); // 탑을 치면 마을이 출격한다 (R-400)
            if (t.hp > 0f) return false;
            t.hp = 0f;
            Raze(t, byDragon);
            return true;
        }

        void Raze(WarTower t, bool byDragon)
        {
            t.fallT = 0f;
            var rnd = Random.insideUnitCircle.normalized;
            t.fallAxis = new Vector3(rnd.x, 0f, rnd.y);
            if (t.body) t.body.enabled = false;
            for (int i = 0; i < 4; i++)
                DragonRecipe.Skills.SkillFx.Burst(t.position + Vector3.up * (1.5f + i * 2f) + Random.insideUnitSphere * 1.2f,
                    new Color(0.78f, 0.72f, 0.62f), 1.6f);

            var st = State;
            if (st == null) return;
            var war = st.war;
            bool joined = war.status == WarStatus.Joined;
            if (joined && t.tribe == war.Enemy(war.joined)) DragonCare.ReportWarGain(Settings.towerRazeGain); // 적 탑: 승률이 오른다
            else if (joined && t.tribe == war.joined) Breach(war.joined); // 편든 쪽 탑을 잃음: 한 번 뚫림
            if (byDragon && !(joined && t.tribe == war.Enemy(war.joined)))
                DragonCare.ReportTribeAttack(t.tribe); // 남의 탑을 부숨
        }

        /// <summary>무너지는 탑: 기울며 땅으로 꺼져 아랫단만 폐허로 남는다</summary>
        void Collapse(WarTower t, float dt)
        {
            if (t.fallT >= 1.8f) return;
            t.fallT += dt;
            float k = Mathf.Clamp01(t.fallT / 1.8f);
            float e = k * k;
            t.root.SetPositionAndRotation(t.position + Vector3.down * (e * HeadY(t.tribe) * 0.62f),
                Quaternion.AngleAxis(e * 16f, t.fallAxis) * t.standRot);
        }

        // ───────── 병사가 탑을 친다 ─────────

        /// <summary>m이 지금 쳐야 할 탑 (사거리 안에 서 있는 적 탑). 없으면 null</summary>
        WarTower SiegeTarget(TribeMember m, Vector3 pos)
        {
            var st = State;
            if (st == null) return null;
            float r2 = Settings.towerSiegeRange * Settings.towerSiegeRange;
            WarTower best = null;
            float bestD = r2;
            foreach (var t in _towers)
            {
                if (t == null || t.IsDown || !IsTowerFoe(t, m, st)) continue;
                Vector3 d = t.position - pos;
                float d2 = d.x * d.x + d.z * d.z;
                if (d2 < bestD)
                {
                    bestD = d2;
                    best = t;
                }
            }
            return best;
        }

        /// <summary>가장 가까운, 서 있는 적 탑 (거리 상관없이). 평소 비행 맵 진군 목표</summary>
        WarTower NearestFoeTower(TribeMember m, Vector3 pos)
        {
            var st = State;
            if (st == null) return null;
            WarTower best = null;
            float bestD = float.MaxValue;
            foreach (var t in _towers)
            {
                if (t == null || t.IsDown || !IsTowerFoe(t, m, st)) continue;
                float d = (t.position - pos).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = t;
                }
            }
            return best;
        }

        /// <summary>탑 앞에 멈춰 친다: 근접 병사는 내려치고, 활·창 병사는 쏜다. 바라볼 쪽을 돌려준다</summary>
        Vector3 Siege(TribeMember m, float dt, Vector3 pos, WarTower t)
        {
            Vector3 to = t.position - pos;
            to.y = 0f;
            Vector3 aim = t.position + Vector3.up * Random.Range(2f, HeadY(t.tribe) - 1f);
            m.aimOffset = aim - pos;
            if (m.aim > 0f) m.aim -= dt;
            m.reload -= dt;
            if (m.reload <= 0f)
            {
                m.reload = Random.Range(1.4f, 2.4f);
                if (m.melee || !m.IsSoldier)
                {
                    m.lungeUntil = Time.time + 0.2f;
                    m.aim = 0.3f;
                    DragonRecipe.Skills.SkillFx.Burst(pos + to.normalized * 1.6f + Vector3.up * 1.2f, new Color(1f, 0.95f, 0.8f), 0.6f);
                }
                else Fire(m, Settings.Combat(m.Tribe), aim, Vector3.zero, false);
                DamageTower(t, 1f, false);
            }
            return to;
        }

        /// <summary>전쟁 맵: 편든 쪽 병사가 적 진영에 닿음 (역습). warPushesPerGain명마다 승률이 오른다</summary>
        void PushReached(Tribe enemy)
        {
            int before = TribeLogic.PushGains(_pushReached, Settings);
            _pushReached++;
            if (TribeLogic.PushGains(_pushReached, Settings) > before)
            {
                DragonCare.ReportWarGain(Settings.warPushGain);
                var e = _villages[(int)enemy];
                if (e != null) e.flash = 1f;
            }
        }

        /// <summary>평소 비행 맵 전쟁: 탑 화살·병사 화살이 적 편 전쟁터 병사에 맞았는지. 맞으면 쓰러뜨린다 (가끔 전사)</summary>
        bool HitFoe(Vector3 from, Vector3 to, Tribe foeTribe)
        {
            foreach (var o in _members)
            {
                if (!o || !(o.IsWarParty || o.skirmishing) || o.IsDown || o.Tribe != foeTribe) continue; // 마을 앞 싸움(R-403)도
                if (HostileRules.SegmentDistance(from, to, o.transform.position + Vector3.up * 1f) > 0.9f) continue;
                Fell(o);
                return true;
            }
            return false;
        }

        // ───────── 평소 비행 맵: 전쟁터 진군 ─────────

        /// <summary>전쟁터 뒷줄 활·창 병사가 적 병사를 찾는 거리 (m)</summary>
        const float VolleySight = 32f;

        /// <summary>
        /// 전쟁터 병사가 적 마을 쪽으로 진군한다. 가는 길에 서 있는 적 탑이 있으면 그 탑으로 가서 부수고,
        /// 탑이 다 무너지면 적 마을 성벽 앞까지 가서 성벽을 친다
        /// </summary>
        void March(TribeMember m, float dt, Vector3 pos, ref Vector3 move, ref float speed, ref Vector3 face, ref float hop)
        {
            var st = State;
            if (st == null || !st.war.Active) return;
            if (SiegeTarget(m, pos) is WarTower tower)
            {
                face = Siege(m, dt, pos, tower);
                if (Time.time < m.lungeUntil) hop = 0.3f;
                return;
            }
            var enemy = _villages[(int)st.war.Enemy(m.Tribe)];
            var next = NearestFoeTower(m, pos);
            Vector3 goal;
            if (next != null) goal = next.position;
            else if (enemy != null) goal = enemy.center + FlatDir(enemy.center, pos) * (enemy.radius + 2f);
            else
            {
                face = m.warFacing;
                return;
            }
            Vector3 to = goal - pos;
            to.y = 0f;
            if (to.magnitude < 1.5f)
            {
                // 적 마을 성벽 앞: 성벽을 내려친다
                face = enemy != null ? FlatDir(pos, enemy.center) : m.warFacing;
                if (Time.time >= m.nextStrike)
                {
                    m.nextStrike = Time.time + Random.Range(1f, 1.8f);
                    m.lungeUntil = Time.time + 0.2f;
                    m.aim = 0.3f;
                    m.aimOffset = face * 2f + Vector3.up * 0.3f;
                }
                if (Time.time < m.lungeUntil) hop = 0.3f;
                return;
            }
            move = to.normalized;
            speed = Settings.warMarchSpeed;
            face = move;
            hop = Mathf.Abs(Mathf.Sin(Time.time * 7f + m.phase)) * 0.12f;
        }

        /// <summary>
        /// 전쟁터 뒷줄: 사거리 안에 적 병사가 있으면 쏘고(맞으면 쓰러짐), 없으면 진군한다.
        /// 난투 (R-413): 병사마다 두려는 거리가 달라 다가가며 쏘고, 근접 병사가 파고들면 물러나며 쏜다.
        /// </summary>
        void Volley(TribeMember m, float dt, Vector3 pos, ref Vector3 move, ref float speed, ref Vector3 face, ref float hop)
        {
            TribeMember foe = m.foe && !m.foe.IsDown ? m.foe : null;
            if (!foe || Time.time >= m.nextFoeSearch)
            {
                foe = PickBrawlFoe(m, pos, WarFighters(), VolleySight, true);
                m.foe = foe;
                m.nextFoeSearch = Time.time + MeleeRetarget * Random.Range(0.7f, 1.3f);
            }
            if (!foe)
            {
                March(m, dt, pos, ref move, ref speed, ref face, ref hop);
                return;
            }
            Vector3 aim = foe.transform.position + Vector3.up * 1f;
            m.aimOffset = aim - pos;
            face = new Vector3(m.aimOffset.x, 0f, m.aimOffset.z);
            float dist = face.magnitude;
            Vector3 dir = dist > 0.01f ? face / dist : m.warFacing;
            hop = Mathf.Abs(Mathf.Sin(Time.time * 6f + m.phase)) * 0.15f;
            if (foe.melee && dist < m.brawlKeep * 0.4f)
            {
                // 근접 병사가 파고들면 비스듬히 물러난다
                move = (Quaternion.Euler(0f, 35f * m.brawlCircle, 0f) * -dir).normalized;
                speed = meleeSpeed * 0.85f;
            }
            else if (dist > m.brawlKeep && m.aim <= 0f)
            {
                // 시위를 당기지 않을 때는 제 거리까지 다가간다
                move = dir;
                speed = Settings.warMarchSpeed * m.brawlPace;
            }
            if (m.IsSoldier) AimAndFire(m, dt, aim, Vector3.zero, false, null, null, foe.Tribe);
            SpreadFromAllies(m, pos, ref move, ref speed);
        }

        /// <summary>전쟁터 병사가 쓰러짐: warFallChance 확률로 이번 비행 동안 일어나지 못한다(전사)</summary>
        void Fell(TribeMember o)
        {
            o.aim = 0f;
            o.downUntil = Random.value < Settings.warFallChance ? float.MaxValue : Time.time + meleeDownTime;
        }
    }
}
