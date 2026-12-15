using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.CameraRig;
using DragonRecipe.Core;
using DragonRecipe.Hostile;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 참전 중 비행 = 방어전.
    /// - 출발: 둥지 동굴 대신 편든 쪽 마을의 망루(긴 나무 발판)에서 달려 나가 이륙한다.
    /// - 이륙하면 적 마을 쪽에서 적 무리가 몇 번에 걸쳐 편든 쪽 마을로 몰려온다 (무리마다 더 많이).
    ///   적은 행군하면서 드래곤을 쏘고, 마을 가운데에 닿으면 뚫린다: 방어 칸이 하나 줄고, 승률이 깎이고, 주민이 쓰러진다.
    /// - 드래곤이 적을 쓰러뜨리면(공격·스킬 → Hit) 승률이 오른다. 편든 쪽 병사도 조금 돕는다 (승률에는 안 셈).
    /// </summary>
    public partial class TribeWorld
    {
        Transform _homeNest, _homeEdge;
        Transform _towerRoot, _towerNest, _towerEdge;
        int _towerTribe = -1;
        int _wave;
        float _raidTimer;

        /// <summary>
        /// 지금 방어전 중 (참전한 전쟁이 있음). 평소 맵에서는 편든 종족과 적 종족 마을이 둘 다
        /// 이 둥지 구역에 있을 때만 (R-334: 맞닿지 않은 구역에서는 적 무리가 오지 않으니 방어 칸도 숨긴다)
        /// </summary>
        public bool DefenseActive => State != null && State.war.status == WarStatus.Joined
            && (_warMap || (_villages[(int)State.war.joined] != null && _villages[(int)State.war.Enemy(State.war.joined)] != null));
        /// <summary>이번 비행에서 남은 방어 칸</summary>
        public int DefenseLeft { get; private set; }
        public int DefenseMax => Settings.villageDefense;
        /// <summary>아직 오지 않은 적 무리 수</summary>
        public int WavesLeft => Mathf.Max(0, WaveCount - _wave);
        /// <summary>비행 한 번에 오는 적 무리 수 (전쟁 맵은 더 많다)</summary>
        int WaveCount => _warMap ? Settings.warWaves : Settings.raidWaves;
        /// <summary>침입자 행군 속도</summary>
        float RaidSpeed => _warMap ? Settings.warRaidSpeed : Settings.raidSpeed;
        /// <summary>쓰러지지 않은 침입자 수</summary>
        public int RaidersAlive
        {
            get
            {
                int n = 0;
                foreach (var m in _members)
                    if (m && m.IsRaider && !m.IsDown) n++;
                return n;
            }
        }

        /// <summary>디버그: 다음 적 무리를 바로 부른다 (비행 중일 때)</summary>
        public void DebugCallWave() => _raidTimer = 0f;

        // ───────── 둥지 습격 ─────────

        readonly List<Tribe> _nestRaidPlan = new List<Tribe>();
        float _nestRaidTimer;
        bool _nestRaidSent;
        /// <summary>이번 비행에서 둥지에 닿은 습격대 수</summary>
        public int NestRaidersReached { get; private set; }
        /// <summary>이번 비행에 습격하러 오는(올) 종족 수</summary>
        public int NestRaidsPlanned => _nestRaidPlan.Count;

        /// <summary>습격대가 향하는 곳: 고향 둥지 아래 땅 (절벽 앞)</summary>
        Vector3 NestRaidTarget
        {
            get
            {
                var nest = _homeNest ? _homeNest : session ? session.nest : null;
                var edge = _homeEdge ? _homeEdge : session ? session.launchEdge : null;
                if (!nest) return Vector3.zero;
                Vector3 p = edge ? edge.position + nest.forward * 8f : nest.position + nest.forward * 30f;
                p.y = 0f;
                return p;
            }
        }

        void PlanNestRaid()
        {
            _nestRaidPlan.Clear();
            _nestRaidSent = false;
            NestRaidersReached = 0;
            DragonCare.ClearNestRaid();
            _nestRaidTimer = Settings.nestRaidDelay;
            if (_warMap || State == null) return;
            _nestRaidPlan.AddRange(TribeLogic.NestRaiders(State, Settings, () => Random.value));
            // 이 둥지 구역에 마을이 없는 종족은 습격대를 보내지 않는다 (R-334)
            _nestRaidPlan.RemoveAll(t => _villages[(int)t] == null);
        }

        /// <summary>이륙하고 조금 뒤, 적대 종족의 마을에서 습격대가 둥지로 떠난다</summary>
        void UpdateNestRaid(float dt, bool flying)
        {
            if (_nestRaidSent || _nestRaidPlan.Count == 0 || !flying) return;
            _nestRaidTimer -= dt;
            if (_nestRaidTimer > 0f) return;
            _nestRaidSent = true;
            Vector3 target = NestRaidTarget;
            foreach (var tribe in _nestRaidPlan)
            {
                var v = _villages[(int)tribe];
                if (v == null) continue;
                Vector3 dir = target - v.center;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                Vector3 from = v.center + dir * (v.EdgeToward(dir) + 6f);
                int n = Mathf.Max(1, Settings.nestRaidSize);
                for (int i = 0; i < n; i++)
                {
                    float lateral = (i - (n - 1) * 0.5f) * 2.2f + Random.Range(-0.5f, 0.5f);
                    var m = Spawn(v, from + side * lateral - dir * Random.Range(0f, 3f), true, false);
                    if (!m) continue;
                    MakeRaider(m, target);
                    m.nestRaider = true;
                }
            }
        }

        /// <summary>둥지 습격대 한 명: 둥지 아래로 행군하며 드래곤이 가까우면 쏜다. 닿으면 창고를 턴다</summary>
        void UpdateNestRaider(TribeMember m, float dt, Vector3 pos, bool flying, Vector3 target, Vector3 targetVel)
        {
            var s = Settings;
            Vector3 to = m.home - pos;
            to.y = 0f;
            if (to.magnitude <= s.nestRaidReach)
            {
                m.pendingBreach = true;
                return;
            }
            var combat = s.Combat(m.Tribe);
            Vector3 toTarget = target - pos;
            Vector3 face = to;
            float speedScale = 1f;
            if (flying && toTarget.sqrMagnitude <= combat.range * combat.range)
            {
                m.aimOffset = toTarget;
                AimAndFire(m, dt, target, targetVel, true);
                if (m.aim > 0f)
                {
                    face = new Vector3(toTarget.x, 0f, toTarget.z);
                    speedScale = 0.35f;
                }
            }
            else m.aim = 0f;

            pos += to.normalized * RaidSpeed * speedScale * DragonFear.ScaleAt(pos) * dt;
            float bob = Mathf.Abs(Mathf.Sin(Time.time * 7f + m.phase)) * 0.12f;
            var rot = face.sqrMagnitude > 0.001f ? Quaternion.Slerp(m.transform.rotation, Quaternion.LookRotation(face), 6f * dt) : m.transform.rotation;
            SetPose(m, pos, rot, bob);
            AnimateWeapon(m, dt);
        }

        void ResetDefense()
        {
            PlanNestRaid();
            _wave = 0;
            _raidTimer = _warMap ? Settings.warFirstDelay : Settings.raidFirstDelay;
            DefenseLeft = Settings.villageDefense;
            _reachedSinceBreach = 0;
            _pushReached = 0;
        }

        // ───────── 출발 자리 ─────────

        /// <summary>참전 중이면 편든 쪽 망루, 아니면 원래 둥지에서 출발하도록 바꾼다 (대기 중이면 바로 옮겨 세움)</summary>
        void ApplyLaunchSite()
        {
            if (!session || !session.dragon) return;
            var st = State;
            Transform nest = _homeNest, edge = _homeEdge;
            // 전쟁 맵은 씬의 진영 절벽(_homeNest)에서 그대로 출발
            if (!_warMap && st != null && st.war.status == WarStatus.Joined && _villages[(int)st.war.joined] != null)
            {
                EnsureTower(st.war.joined, st.war.Enemy(st.war.joined));
                nest = _towerNest;
                edge = _towerEdge;
            }
            if (!nest || session.nest == nest) return;

            session.nest = nest;
            session.launchEdge = edge;
            if (session.Current != FlightSession.State.Ready) return;
            float run = edge ? Mathf.Max(0f, Vector3.Dot(edge.position - nest.position, nest.forward)) : 0f;
            session.dragon.Park(nest.position, nest.eulerAngles.y, run);
            var cam = FindAnyObjectByType<FollowCamera>();
            if (cam) cam.Snap();
        }

        /// <summary>편든 쪽 마을 앞, 적이 오는 쪽을 바라보는 망루 (달리기 발판 + 기둥 + 깃발)</summary>
        void EnsureTower(Tribe ally, Tribe enemy)
        {
            if (_towerTribe == (int)ally && _towerNest) return;
            if (_towerRoot) Destroy(_towerRoot.gameObject);

            var s = Settings;
            var a = _villages[(int)ally];
            var e = _villages[(int)enemy];
            Vector3 dir = e != null ? e.center - a.center : (area ? area.areaCenter : Vector3.zero) - a.center;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;

            // 둥지 쪽 달리기 길이와 같게
            float runLength = 28f;
            if (_homeNest && _homeEdge)
                runLength = Mathf.Max(10f, Vector3.Dot(_homeEdge.position - _homeNest.position, _homeNest.forward));

            float h = s.watchtowerHeight;
            float groundY = a.center.y;
            Vector3 edgeFlat = a.center + dir * 20f;
            Vector3 startFlat = edgeFlat - dir * runLength;
            var rot = Quaternion.LookRotation(dir);

            _towerRoot = new GameObject($"Watchtower_{ally}").transform;
            _towerRoot.SetParent(transform, false);
            _towerTribe = (int)ally;

            // 발판 (콜라이더 있음: 달리다 내려앉으면 그 위를 미끄러진다)
            float deckLen = runLength + 6f;
            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "Deck";
            deck.transform.SetParent(_towerRoot, false);
            deck.transform.SetPositionAndRotation((startFlat + edgeFlat) * 0.5f - dir * 3f + Vector3.up * (groundY + h - 0.5f), rot);
            deck.transform.localScale = new Vector3(6f, 1f, deckLen);
            var dr = deck.GetComponent<Renderer>();
            dr.sharedMaterial = Mat;
            Tint(dr, new Color(0.55f, 0.4f, 0.25f));

            // 기둥·난간 (콜라이더 없음)
            var wood = new Color(0.4f, 0.28f, 0.16f);
            int posts = Mathf.CeilToInt(deckLen / 6f);
            for (int i = 0; i <= posts; i++)
            {
                Vector3 along = startFlat - dir * 6f + dir * (i * deckLen / posts);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 p = along + Vector3.Cross(Vector3.up, dir) * (side * 2.6f);
                    var post = Part(PrimitiveType.Cylinder, "Post", _towerRoot, Vector3.zero, new Vector3(0.5f, h * 0.5f, 0.5f), wood);
                    post.transform.position = new Vector3(p.x, groundY + h * 0.5f, p.z);
                    var rail = Part(PrimitiveType.Cube, "Rail", _towerRoot, Vector3.zero, new Vector3(0.15f, 0.9f, 0.15f), wood);
                    rail.transform.position = new Vector3(p.x, groundY + h + 0.45f, p.z);
                }
            }

            // 편든 종족 깃발 (출발 지점)
            Vector3 flagAt = startFlat - dir * 2f + Vector3.Cross(Vector3.up, dir) * 2.6f;
            var pole = Part(PrimitiveType.Cylinder, "TowerPole", _towerRoot, Vector3.zero, new Vector3(0.2f, 2.5f, 0.2f), wood);
            pole.transform.position = new Vector3(flagAt.x, groundY + h + 2.5f, flagAt.z);
            var flag = Part(PrimitiveType.Cube, "TowerFlag", _towerRoot, Vector3.zero, new Vector3(1.8f, 1.1f, 0.06f), TribeLook.Skin(ally));
            flag.transform.SetPositionAndRotation(new Vector3(flagAt.x, groundY + h + 4.3f, flagAt.z) + rot * Vector3.right * 0.9f, rot);

            float standY = groundY + h + 1.2f; // 둥지와 같은 높이 차 (발판 위 1.2m)
            _towerNest = new GameObject("WarNest").transform;
            _towerNest.SetParent(_towerRoot, false);
            _towerNest.SetPositionAndRotation(new Vector3(startFlat.x, standY, startFlat.z), rot);
            _towerEdge = new GameObject("WarLaunchEdge").transform;
            _towerEdge.SetParent(_towerRoot, false);
            _towerEdge.SetPositionAndRotation(new Vector3(edgeFlat.x, standY, edgeFlat.z), rot);
        }

        // ───────── 적 무리 ─────────

        void UpdateDefense(float dt, TribeState st, bool flying)
        {
            var war = st.war;
            bool joined = war.status == WarStatus.Joined;

            // 쓰러진 침입자는 일어나지 않고 사라진다 / 마을에 닿은 침입자는 뚫고 들어간다
            for (int i = _members.Count - 1; i >= 0; i--)
            {
                var m = _members[i];
                if (!m || !(m.IsRaider || m.pendingVanish)) continue;
                if (m.pendingVanish)
                {
                    Destroy(m.gameObject);
                    _members.RemoveAt(i);
                }
                else if (m.pendingBreach)
                {
                    if (m.nestRaider)
                    {
                        // 둥지에 닿음: 창고를 털어 간다 (비행이 끝날 때 반영)
                        NestRaidersReached++;
                        DragonCare.ReportNestRaid(m.Tribe);
                    }
                    else if (joined) RaiderReached(war.joined);
                    Destroy(m.gameObject);
                    _members.RemoveAt(i);
                }
                else if (m.IsDown && m.downUntil - Time.time < downTime - 2.5f)
                {
                    Destroy(m.gameObject);
                    _members.RemoveAt(i);
                }
            }

            UpdateNestRaid(dt, flying);
            if (!joined || !flying) return;
            if (_wave >= WaveCount) return;
            _raidTimer -= dt;
            if (_raidTimer > 0f) return;
            if (_warMap)
            {
                SpawnWarWave(war.joined, war.Enemy(war.joined), _wave);
                SpawnAllyWave(war.joined, _wave); // 편든 쪽도 세 라인으로 병사를 보낸다
            }
            else SpawnWave(war.joined, war.Enemy(war.joined), _wave);
            _wave++;
            _raidTimer = _warMap ? Settings.warInterval : Settings.raidInterval;
        }

        void SpawnWave(Tribe ally, Tribe enemy, int wave)
        {
            var a = _villages[(int)ally];
            var e = _villages[(int)enemy];
            if (a == null || e == null) return;
            Vector3 dir = e.center - a.center;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            // 무리마다 조금씩 다른 방향에서
            Vector3 from = a.center + Quaternion.Euler(0f, (wave - 1) * 25f, 0f) * dir * Settings.raidSpawnDistance;
            if (area && _warMap) from = area.ClampToArea(from);

            int n = TribeLogic.RaidSize(wave, Settings);
            for (int i = 0; i < n; i++)
            {
                float lateral = (i - (n - 1) * 0.5f) * 2.2f + Random.Range(-0.6f, 0.6f);
                var m = Spawn(e, from + side * lateral - dir * Random.Range(0f, 4f), true, false);
                if (m) MakeRaider(m, a.center); // 목표 = 편든 쪽 마을 가운데
            }
        }

        void UpdateRaider(TribeMember m, float dt, Vector3 pos, bool flying, Vector3 target, Vector3 targetVel)
        {
            if (m.nestRaider)
            {
                UpdateNestRaider(m, dt, pos, flying, target, targetVel);
                return;
            }
            var s = Settings;
            var st = State;
            Vector3 to = m.home - pos;
            to.y = 0f;
            if (st == null || st.war.status != WarStatus.Joined)
            {
                SetPose(m, pos, m.transform.rotation, 0f);
                return;
            }
            if (m.pendingVanish) return;
            if (_warMap) LaneRetarget(m); // 가는 길에 라인 마을이 무너졌으면 성채로
            if (to.magnitude <= s.breachRadius)
            {
                if (_warMap && LaneArrive(m)) return; // 라인 마을을 쳤거나, 성채로 방향을 돌림
                m.pendingBreach = true;
                return;
            }

            var combat = s.Combat(m.Tribe);
            Vector3 toTarget = target - pos;
            Vector3 face = to;
            float speedScale = 1f;
            bool dragonNear = flying && toTarget.sqrMagnitude <= combat.range * combat.range;
            if (_warMap && SiegeTarget(m, pos) is WarTower tower)
            {
                // 라인의 편든 쪽 탑 앞: 멈춰서 탑을 친다 (드래곤이 가까우면 드래곤을 쏜다)
                if (dragonNear)
                {
                    m.aimOffset = toTarget;
                    AimAndFire(m, dt, target, targetVel, true);
                    face = new Vector3(toTarget.x, 0f, toTarget.z);
                }
                else face = Siege(m, dt, pos, tower);
                var stand = face.sqrMagnitude > 0.001f ? Quaternion.Slerp(m.transform.rotation, Quaternion.LookRotation(face), 6f * dt) : m.transform.rotation;
                SetPose(m, pos, stand, 0f);
                AnimateWeapon(m, dt);
                return;
            }
            if (dragonNear)
            {
                // 행군하며 쏜다 (시위를 당길 때는 느려짐)
                m.aimOffset = toTarget;
                AimAndFire(m, dt, target, targetVel, true);
                if (m.aim > 0f)
                {
                    face = new Vector3(toTarget.x, 0f, toTarget.z);
                    speedScale = 0.35f;
                }
            }
            else if (_warMap && NearestAlly(pos, st.war.joined, combat.range * 0.6f) is TribeMember foe)
            {
                // 드래곤이 멀면 편든 종족과 싸운다: 가까운 주민·병사를 쏜다
                Vector3 aimAt = foe.transform.position + Vector3.up * 1f;
                m.aimOffset = aimAt - pos;
                AimAndFire(m, dt, aimAt, Vector3.zero, false, null, st.war.joined);
                if (m.aim > 0f)
                {
                    face = new Vector3(m.aimOffset.x, 0f, m.aimOffset.z);
                    speedScale = 0.35f;
                }
            }
            else
            {
                m.aim = 0f;
            }

            pos += to.normalized * RaidSpeed * speedScale * DragonFear.ScaleAt(pos) * dt;
            float bob = Mathf.Abs(Mathf.Sin(Time.time * 7f + m.phase)) * 0.12f;
            var rot = face.sqrMagnitude > 0.001f ? Quaternion.Slerp(m.transform.rotation, Quaternion.LookRotation(face), 6f * dt) : m.transform.rotation;
            SetPose(m, pos, rot, bob);
            AnimateWeapon(m, dt);
        }

        /// <summary>뚫림: 방어 칸 하나, 승률 깎임, 마을 주민 몇이 쓰러지고 깃발이 번쩍인다</summary>
        void Breach(Tribe ally)
        {
            DefenseLeft = Mathf.Max(0, DefenseLeft - 1);
            DragonCare.ReportWarBreach();
            var v = _villages[(int)ally];
            if (v == null) return;
            v.flash = 1f;
            int knocked = 0;
            foreach (var m in _members)
            {
                if (knocked >= 2) break;
                if (!m || m.Tribe != ally || m.IsSoldier || m.IsDown) continue;
                if ((m.transform.position - v.center).sqrMagnitude > 30f * 30f) continue;
                KnockDown(m);
                knocked++;
            }
        }

        /// <summary>편든 쪽 병사: 사거리 안의 가장 가까운 침입자를 쏜다</summary>
        bool TryDefend(TribeMember m, float dt, Vector3 pos, out Vector3 face)
        {
            face = Vector3.zero;
            var st = State;
            if (st == null || st.war.status != WarStatus.Joined || m.Tribe != st.war.joined) return false;

            var combat = Settings.Combat(m.Tribe);
            TribeMember best = null;
            float bestD = combat.range * combat.range;
            foreach (var r in _members)
            {
                if (!r || !(r.IsRaider || r.garrison) || r.IsDown) continue;
                float d = (r.transform.position - pos).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = r;
                }
            }
            if (!best) return false;

            Vector3 aimAt = best.transform.position + Vector3.up * 1f;
            Vector3 vel = best.IsRaider ? best.home - best.transform.position : Vector3.zero;
            vel.y = 0f;
            vel = vel.sqrMagnitude > 0.01f ? vel.normalized * RaidSpeed : Vector3.zero;
            m.aimOffset = aimAt - pos;
            AimAndFire(m, dt, aimAt, vel, false, best.Tribe);
            face = new Vector3(m.aimOffset.x, 0f, m.aimOffset.z);
            return true;
        }

        /// <summary>편든 쪽 화살이 침입자에 맞았는지. 맞으면 쓰러뜨린다 (드래곤이 한 게 아니라 호감도·승률엔 안 셈)</summary>
        bool HitRaider(Vector3 from, Vector3 to, Tribe raiderTribe)
        {
            foreach (var r in _members)
            {
                if (!r || !(r.IsRaider || r.garrison) || r.IsDown || r.Tribe != raiderTribe) continue;
                if (HostileRules.SegmentDistance(from, to, r.transform.position + Vector3.up * 1f) > 0.9f) continue;
                KnockDown(r);
                return true;
            }
            return false;
        }
    }
}
