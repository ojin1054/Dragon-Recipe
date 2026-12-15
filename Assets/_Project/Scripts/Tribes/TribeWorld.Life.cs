using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 마을 살림 (R-400): 성채·병영·일터를 세우고, 주민이 일하고 병사가 순찰·훈련하며,
    /// 드래곤이 마을을 공격하면 성채와 병영에서 병사들이 줄지어 나와 드래곤과 싸운다.
    /// - 일터: 사람 = 밭·우물·장터, 오크 = 대장간·모닥불·가죽 건조대, 엘프 = 정원·달 샘·등불. 집 앞에는 장작 패는 자리.
    /// - 주민: 일터에서 일하고(괭이질·도끼질·망치질·물 긷기·장사·돌보기) 쉬는 자리(우물·모닥불·집 앞)를 오간다. 짐꾼은 자루를 메고 일터에서 장터·성채로 나른다.
    /// - 병사: 절반은 성벽 안쪽을 따라 순찰하고, 절반은 병영 마당에서 허수아비를 상대로 훈련한다.
    /// - 출격: 공격받은 마을의 경보가 울리면(깃발이 빨갛게 번쩍인다) 병사가 성채·병영 문에서 하나씩 뛰어나와
    ///   원거리 병사는 쏘고, 근접 병사는 드래곤 밑으로 달려가 낮게 내려온 드래곤을 찌른다. 경보가 끝나면 문으로 돌아가 들어간다.
    /// </summary>
    public partial class TribeWorld
    {
        [Header("마을 살림 (R-400)")]
        [Tooltip("경보: 마지막 공격 뒤 이만큼(초) 병사가 싸운다")]
        public float alarmTime = 35f;
        [Tooltip("경보: 마을 가장자리에서 이 거리(m) 안의 공격만 그 마을이 듣는다. 출격 병사도 이 밖으로는 쫓아가지 않는다")]
        public float alarmReach = 90f;
        [Tooltip("출격 인원 (수도 · 마을 · 전초기지)")]
        public int sortieCapital = 20, sortieVillage = 14, sortieOutpost = 8;
        [Tooltip("출격 병사가 문에서 하나씩 나오는 간격 (s)")]
        public float sortieInterval = 0.3f;
        public float sortieRunSpeed = 4.6f;
        [Tooltip("출격 병사의 화살 피해 배율과 장전 배율 (수가 많으니 한 발은 약하게)")]
        public float sortieDamageScale = 0.5f, sortieReloadScale = 1.6f;
        [Tooltip("근접 출격 병사가 낮게 내려온 드래곤을 찌르는 피해와 닿는 높이 (m)")]
        public float sortieMeleeDamage = 2.5f, sortieMeleeHeight = 6.5f;
        [Tooltip("순찰·훈련 병사 (수도 · 마을 · 전초기지). 호감도에 따른 병사와 따로 늘 있다")]
        public int guardsCapital = 6, guardsVillage = 4, guardsOutpost = 2;

        enum Job { Farm, Chop, Smith, Water, Trade, Tend, Carry, Rest, Drill }

        class WorkSpot
        {
            public Vector3 pos;
            public Vector3 face;
            public Job job;
        }

        /// <summary>마을의 일터·쉼터·훈련 자리와 출격 문</summary>
        class VillageLife
        {
            public readonly List<WorkSpot> work = new List<WorkSpot>();
            public readonly List<WorkSpot> rest = new List<WorkSpot>();
            public readonly List<WorkSpot> drill = new List<WorkSpot>();
            /// <summary>짐꾼이 짐을 내려놓는 곳 (장터·성채 문)</summary>
            public readonly List<WorkSpot> drop = new List<WorkSpot>();
            public readonly List<Vector3> doors = new List<Vector3>();
            public float alarmUntil = -1f;
            public int sortieQueued;
            public float nextSortie;
            public int doorTurn;
        }

        /// <summary>건물이 차지하는 자리 (마을 가운데 기준 로컬, 반지름). 집은 이 둘레를 비켜 선다</summary>
        readonly List<Vector4> _reserved = new List<Vector4>();

        bool Reserved(Vector3 local, float pad)
        {
            foreach (var r in _reserved)
            {
                float dx = local.x - r.x, dz = local.z - r.z;
                float rr = r.w + pad;
                if (dx * dx + dz * dz < rr * rr) return true;
            }
            return false;
        }

        // ───────── 세우기 ─────────

        /// <summary>
        /// 집을 짓기 전에: 성채(수도)·병영(수도·마을·전초기지)과 마을 가운데의 일터를 세우고 자리를 잡아 둔다.
        /// 건물의 문(+z)은 마을 가운데를 바라본다
        /// </summary>
        void BuildCivic(Village v, System.Random rng)
        {
            _reserved.Clear();
            v.life = new VillageLife();
            if (_warMap) return; // 전쟁 맵의 라인 마을은 따로 돈다
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var tribe = v.tribe;
            float baseAng = PickCivicAngle(R(0f, Mathf.PI * 2f)); // 길이 나가는 쪽은 비운다 (R-403)
            bool hamlet = v.kind == VillageKind.Hamlet;
            // 깃대·상징물·수호신 석상 자리는 비워 둔다
            _reserved.Add(new Vector4(0f, 0f, 0f, 2.5f));
            _reserved.Add(new Vector4(4f, 0f, 3f, 1.8f));
            if (v.kind == VillageKind.Capital) _reserved.Add(new Vector4(-5.5f, 0f, -4.5f, 2.8f));

            if (v.kind == VillageKind.Capital)
            {
                // 성채: 마을 한쪽에 크게. 문 앞이 출격 문
                string keep = tribe == Tribe.Human ? "HumanKeep" : tribe == Tribe.Orc ? "OrcStronghold" : "ElfSanctum";
                float keepR = tribe == Tribe.Orc ? 9.5f : tribe == Tribe.Human ? 9f : 7.5f;
                float door = tribe == Tribe.Orc ? 7.2f : tribe == Tribe.Human ? 9.2f : 3.2f;
                PlaceCivic(v, keep, baseAng, 24f, keepR, door, scale: 1f);
            }
            // 병영: 성채 맞은편 (전초기지는 작게, 가까이). 부락에는 없다
            if (!hamlet)
            {
                string barracks = tribe == Tribe.Human ? "HumanBarracks" : tribe == Tribe.Orc ? "OrcBarracks" : "ElfBarracks";
                bool small = v.kind == VillageKind.Outpost;
                float dist = v.kind == VillageKind.Capital ? 23f : small ? 14f : 21f;
                float scale = small ? 0.8f : 1f;
                float door = (tribe == Tribe.Human ? 3.4f : tribe == Tribe.Orc ? 0.2f : 1.5f) * scale;
                var t = PlaceCivic(v, barracks, baseAng + Mathf.PI, dist, 8.5f * scale, door, scale);
                if (t) AddDrillSpots(v, t, tribe, scale);
            }

            // 마을 가운데의 일터와 쉼터 (깃대·석상·상징물 사이)
            var life = v.life;
            if (tribe == Tribe.Human)
            {
                Prop(v, "VillageWell", new Vector3(-2.5f, 0f, 7.5f), 0f, 1.7f, (t) =>
                {
                    AddSpot(life.work, t, new Vector3(1.9f, 0, .3f), Job.Water);
                    AddSpot(life.rest, t, new Vector3(-1.9f, 0, .4f), Job.Rest);
                    AddSpot(life.rest, t, new Vector3(0f, 0, 2.0f), Job.Rest);
                });
                if (v.kind != VillageKind.Outpost && !hamlet)
                {
                    foreach (var at in new[] { new Vector3(8f, 0f, -3.5f), new Vector3(3f, 0f, -8.5f) })
                        Prop(v, "MarketStall", at, Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg, 2.2f, (t) =>
                        {
                            AddSpot(life.work, t, new Vector3(0f, 0, -.2f), Job.Trade);
                            AddSpot(life.rest, t, new Vector3(-.6f, 0, 2.4f), Job.Rest);
                            AddSpot(life.drop, t, new Vector3(-2.3f, 0, 1.8f), Job.Carry);
                        });
                }
            }
            else if (tribe == Tribe.Orc)
            {
                Prop(v, "OrcBonfire", new Vector3(-2f, 0f, 8.5f), 0f, 3.6f, (t) =>
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k / 4f * Mathf.PI * 2f + 0.4f;
                        AddSpot(life.rest, t, new Vector3(Mathf.Cos(a) * 2.5f, 0, Mathf.Sin(a) * 2.5f), Job.Rest, center: true);
                    }
                });
                if (v.kind != VillageKind.Outpost && !hamlet)
                    Prop(v, "OrcForge", new Vector3(8.5f, 0f, -4f), -60f, 3f, (t) =>
                    {
                        AddSpot(life.work, t, new Vector3(1.2f, 0, 1.55f), Job.Smith, face: new Vector3(0, 0, -1));
                        AddSpot(life.work, t, new Vector3(-.9f, 0, .9f), Job.Smith, face: new Vector3(0, 0, -1));
                        AddSpot(life.drop, t, new Vector3(2.6f, 0, 1.6f), Job.Carry);
                    });
                foreach (var at in new[] { new Vector3(-9f, 0f, 1f), new Vector3(6f, 0f, 6.5f) })
                    Prop(v, "HideRack", at, Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg, 2.2f, (t) =>
                    {
                        AddSpot(life.work, t, new Vector3(-.6f, 0, 1.0f), Job.Tend, face: new Vector3(0, 0, -1));
                        AddSpot(life.work, t, new Vector3(.8f, 0, 1.0f), Job.Tend, face: new Vector3(0, 0, -1));
                    });
            }
            else
            {
                Prop(v, "MoonWell", new Vector3(-2f, 0f, 8f), 0f, 2.6f, (t) =>
                {
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k / 3f * Mathf.PI * 2f;
                        AddSpot(k == 0 ? life.work : life.rest, t, new Vector3(Mathf.Cos(a) * 2.7f, 0, Mathf.Sin(a) * 2.7f),
                            k == 0 ? Job.Water : Job.Rest, center: true);
                    }
                });
                foreach (var at in new[] { new Vector3(8.5f, 0f, -3.5f), new Vector3(2f, 0f, -9f) })
                    Prop(v, "ElfGarden", at, R(0f, 360f), 3.6f, (t) =>
                    {
                        AddSpot(life.work, t, new Vector3(-1.6f, 0, 2.5f), Job.Tend, face: new Vector3(0, 0, -1));
                        AddSpot(life.work, t, new Vector3(1.9f, 0, -1.4f), Job.Tend, face: new Vector3(0, 0, 1));
                        AddSpot(life.drop, t, new Vector3(.2f, 0, -2.4f), Job.Carry);
                    });
                // 등불: 마을 길을 따라 고리로 (부락은 작은 고리)
                int lanterns = hamlet ? 5 : 8;
                float ringR = hamlet ? 11.5f : 19.5f;
                for (int k = 0; k < lanterns; k++)
                {
                    float a = k / (float)lanterns * Mathf.PI * 2f + 0.2f;
                    var at = new Vector3(Mathf.Cos(a) * ringR, 0f, Mathf.Sin(a) * ringR);
                    if (Reserved(at, 1f)) continue;
                    Prop(v, "ElfLantern", at, -a * Mathf.Rad2Deg, 0.5f, null);
                }
            }
            foreach (var d in life.doors) life.drop.Add(new WorkSpot { pos = d, face = (v.center - d).normalized, job = Job.Carry });
        }

        /// <summary>집을 지은 뒤: 바깥 일터 (사람 밭은 성벽 밖), 집 앞 장작 패는 자리, 집 앞 쉼터</summary>
        void BuildOutskirts(Village v, System.Random rng, List<Transform> houses)
        {
            if (_warMap || v.life == null) return;
            var life = v.life;
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            if (v.tribe == Tribe.Human)
            {
                // 밭: 성문(0°, 180°)을 비켜 옆쪽 성벽 밖
                int fields = v.kind == VillageKind.Capital ? 5 : v.kind == VillageKind.Village ? 3 : v.kind == VillageKind.Hamlet ? 2 : 1;
                for (int k = 0; k < fields; k++)
                {
                    float a = (k % 2 == 0 ? 0.5f : 1.5f) * Mathf.PI + (k / 2) * 0.42f * (k % 4 < 2 ? 1 : -1) + R(-0.08f, 0.08f);
                    float dist = v.EdgeAt(a) + 9f; // 굽은 성벽 바로 밖 (R-412)
                    var at = new Vector3(Mathf.Cos(a) * dist, 0f, Mathf.Sin(a) * dist);
                    if (InWater(v.center + at, 7f)) continue;
                    if (OnRoad(at, 6f)) continue; // 길 위에는 밭을 두지 않는다 (R-403)
                    var t = DragonRecipe.Nests.LandscapeArt.Place("CropField", v.root, at, Quaternion.LookRotation(-at), Vector3.one);
                    if (!t) continue;
                    for (int r = 0; r < 4; r++)
                        AddSpot(life.work, t, new Vector3(R(-3.5f, 3.5f), 0, -2.7f + r * 1.8f + 0.45f), Job.Farm, face: Vector3.right);
                    AddSpot(life.drop, t, new Vector3(5f, 0, -1.6f), Job.Carry);
                }
            }
            // 집 앞: 셋 중 하나는 장작 패는 자리 (통나무 하나를 둔다), 나머지는 문 앞 쉼터
            for (int i = 0; i < houses.Count; i++)
            {
                var h = houses[i];
                if (!h) continue;
                if (v.tribe != Tribe.Elf && i % 3 == 1)
                {
                    AddSpot(life.work, h, new Vector3(3.3f, 0, 2.2f), Job.Chop, face: new Vector3(0, 0, -1));
                    var log = DragonRecipe.Nests.LandscapeArt.Place("ToolLog", h, new Vector3(3.3f, .16f, 1.3f), Quaternion.Euler(0f, 20f, 0f), Vector3.one);
                    if (log) log.name = "ChoppingLog";
                }
                else if (i % 2 == 0)
                    AddSpot(life.rest, h, new Vector3(0.4f, 0, v.tribe == Tribe.Elf ? 4.2f : 3.0f), Job.Rest, face: new Vector3(0, 0, 1));
            }
            if (life.rest.Count == 0) life.rest.Add(new WorkSpot { pos = v.center + new Vector3(2f, 0f, 2f), face = Vector3.forward, job = Job.Rest });
        }

        Transform PlaceCivic(Village v, string model, float ang, float dist, float radius, float door, float scale)
        {
            var at = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
            if (InWater(v.center + at, radius))
            {
                // 물가면 마을 가운데 쪽으로 당겨 본다
                for (float d = dist - 4f; d >= 8f && InWater(v.center + at, radius); d -= 4f)
                    at = new Vector3(Mathf.Cos(ang) * d, 0f, Mathf.Sin(ang) * d);
                if (InWater(v.center + at, radius)) return null;
            }
            var rot = Quaternion.LookRotation(-at.normalized);
            var t = DragonRecipe.Nests.LandscapeArt.Place(model, v.root, at, rot, Vector3.one * scale);
            if (!t) return null;
            _reserved.Add(new Vector4(at.x, 0f, at.z, radius));
            DragonRecipe.Food.PreyObstacles.AddCircle(t.gameObject, t.position, radius * 0.75f);
            var doorWorld = t.TransformPoint(new Vector3(0f, 0f, door / Mathf.Max(0.01f, scale)));
            doorWorld.y = v.center.y;
            v.life.doors.Add(doorWorld);
            return t;
        }

        void Prop(Village v, string model, Vector3 at, float yaw, float radius, System.Action<Transform> spots)
        {
            if (Reserved(at, radius) || InWater(v.center + at, radius) || OnRoad(at, radius)) return;
            var t = DragonRecipe.Nests.LandscapeArt.Place(model, v.root, at, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            if (!t) return;
            _reserved.Add(new Vector4(at.x, 0f, at.z, radius));
            DragonRecipe.Food.PreyObstacles.AddCircle(t.gameObject, t.position, radius * 0.8f);
            spots?.Invoke(t);
        }

        void AddDrillSpots(Village v, Transform barracks, Tribe tribe, float scale)
        {
            // 허수아비·과녁 앞에 서서 훈련한다 (모델 로컬, 문 +z 쪽 마당)
            Vector3[] spots = tribe == Tribe.Human
                ? new[] { new Vector3(-3.4f, 0, 7.0f), new Vector3(0f, 0, 7.0f), new Vector3(3.4f, 0, 7.0f), new Vector3(-1.7f, 0, 4.8f), new Vector3(1.7f, 0, 4.8f) }
                : tribe == Tribe.Orc
                    ? new[] { new Vector3(-1.8f, 0, 3.6f), new Vector3(1.8f, 0, 3.6f), new Vector3(-1.8f, 0, 1.2f), new Vector3(1.8f, 0, 1.2f), new Vector3(0f, 0, 2.4f) }
                    : new[] { new Vector3(-3.4f, 0, 1.4f), new Vector3(0f, 0, 1.4f), new Vector3(3.4f, 0, 1.4f), new Vector3(-1.7f, 0, 0.4f), new Vector3(1.7f, 0, 0.4f) };
            Vector3[] targets = tribe == Tribe.Human
                ? new[] { new Vector3(-3.4f, 0, 9.2f), new Vector3(0f, 0, 9.2f), new Vector3(3.4f, 0, 9.2f), new Vector3(-3.4f, 0, 9.2f), new Vector3(3.4f, 0, 9.2f) }
                : tribe == Tribe.Orc
                    ? new[] { new Vector3(-1.8f, 0, 2.4f), new Vector3(1.8f, 0, 2.4f), new Vector3(-1.8f, 0, 2.4f), new Vector3(1.8f, 0, 2.4f), new Vector3(0f, 0, 3.6f) }
                    : new[] { new Vector3(-3.4f, 0, 5.2f), new Vector3(0f, 0, 5.2f), new Vector3(3.4f, 0, 5.2f), new Vector3(0f, 0, 5.2f), new Vector3(0f, 0, 5.2f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var p = barracks.TransformPoint(spots[i]);
                var q = barracks.TransformPoint(targets[i]);
                var f = q - p;
                f.y = 0f;
                v.life.drill.Add(new WorkSpot { pos = p, face = f.sqrMagnitude > 0.01f ? f.normalized : barracks.forward, job = Job.Drill });
            }
        }

        static WorkSpot AddSpot(List<WorkSpot> list, Transform owner, Vector3 local, Job job, Vector3? face = null, bool center = false)
        {
            var p = owner.TransformPoint(local);
            Vector3 f = center ? owner.position - p : face.HasValue ? owner.TransformDirection(face.Value) : owner.forward;
            f.y = 0f;
            var s = new WorkSpot { pos = p, face = f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward, job = job };
            list.Add(s);
            return s;
        }

        // ───────── 주민·병사 배치 ─────────

        int GuardsFor(VillageKind kind) => kind == VillageKind.Capital ? guardsCapital : kind == VillageKind.Village ? guardsVillage : guardsOutpost;
        int SortieFor(VillageKind kind) => kind == VillageKind.Capital ? sortieCapital : kind == VillageKind.Village ? sortieVillage : sortieOutpost;

        /// <summary>주민 i번째에게 일을 맡긴다 (일터를 돌아가며, 다섯에 하나는 짐꾼). 일터 옆에 세운다</summary>
        void AssignJob(Village v, TribeMember m, int i)
        {
            var life = v.life;
            if (life == null || life.work.Count == 0) return;
            m.workSpot = i % life.work.Count;
            m.carrier = i % 5 == 4 && life.drop.Count > 0;
            m.jitter = Random.insideUnitCircle * 0.7f;
            m.restSpot = life.rest.Count > 0 ? Random.Range(0, life.rest.Count) : -1;
            var spot = life.work[m.workSpot];
            m.atRest = Random.value < 0.3f; // 처음부터 다 일하지는 않는다
            m.workUntil = Time.time + Random.Range(2f, 12f);
            EquipTool(m, m.carrier ? Job.Carry : spot.job);
        }

        /// <summary>병사: 짝수는 성벽 안쪽 순찰, 홀수는 병영 마당 훈련</summary>
        void AssignDuty(Village v, TribeMember m, int i)
        {
            if (v.life == null) return;
            if (i % 2 == 1 && v.life.drill.Count > 0)
            {
                m.drillSpot = (i / 2) % v.life.drill.Count;
                m.jitter = Random.insideUnitCircle * 0.5f;
            }
            else
            {
                m.patrol = true;
                m.patrolAngle = Random.Range(0f, Mathf.PI * 2f);
                m.patrolDir = Random.value < 0.5f ? 1f : -1f;
            }
        }

        void EquipTool(TribeMember m, Job job)
        {
            string model = job switch
            {
                Job.Farm => "ToolHoe",
                Job.Chop => "ToolAxe",
                Job.Smith => "ToolHammer",
                Job.Water => "ToolBucket",
                Job.Tend => "ToolBasket",
                Job.Carry => "ToolSack",
                _ => null
            };
            if (model == null) return;
            float h = m.Tribe == Tribe.Orc ? 1.1f : 1.05f; // 팔 높이
            var hand = new GameObject("Hand").transform;
            hand.SetParent(m.transform, false);
            bool carried = job == Job.Carry;
            hand.localPosition = carried ? new Vector3(-0.22f, h * 1.48f, -0.05f) : new Vector3(0.38f, h, 0.1f);
            // 휘두르는 도구는 손잡이 가운데를 쥐고, 드는 도구는 손에 매단다
            Vector3 grip = job switch
            {
                Job.Farm => new Vector3(0f, -0.75f, 0f),
                Job.Chop => new Vector3(0f, -0.45f, 0f),
                Job.Smith => new Vector3(0f, -0.3f, 0f),
                Job.Water => new Vector3(0f, -0.55f, 0f),
                Job.Tend => new Vector3(0f, -0.55f, 0f),
                _ => new Vector3(0f, -0.25f, 0f)
            };
            var tool = DragonRecipe.Nests.LandscapeArt.Place(model, hand, grip, Quaternion.identity, Vector3.one);
            if (!tool) { Destroy(hand.gameObject); return; }
            m.tool = hand;
            m.toolSwings = job == Job.Farm || job == Job.Chop || job == Job.Smith;
            // 짐꾼의 자루는 짐을 들었을 때만 보인다
            if (carried) hand.gameObject.SetActive(false);
        }

        // ───────── 매 프레임: 일·순찰·훈련 ─────────

        /// <summary>마을 주민의 하루: 일터 ↔ 쉼터. 마을 살림이 없으면(전쟁 맵) false를 돌려 예전처럼 돌아다닌다</summary>
        bool Live(TribeMember m, float dt, Vector3 pos, ref Vector3 move, ref float speed, ref Vector3 face, ref float hop, ref float bend)
        {
            if (_warMap) return false;
            var v = VillageOf(m); // 부락 사람은 그 부락에서 산다 (R-403)
            var life = v?.life;
            if (life == null) return false;
            if (m.IsSoldier) return Guard(m, v, dt, pos, ref move, ref speed, ref face, ref hop);
            if (m.workSpot < 0 || m.workSpot >= life.work.Count) return false;

            WorkSpot spot;
            if (m.carrier)
                spot = m.atRest ? life.drop[m.dropSpot % life.drop.Count] : life.work[m.workSpot];
            else
                spot = m.atRest ? (m.restSpot >= 0 && m.restSpot < life.rest.Count ? life.rest[m.restSpot] : life.work[m.workSpot]) : life.work[m.workSpot];

            Vector3 goal = spot.pos + new Vector3(m.jitter.x, 0f, m.jitter.y) * (spot.job == Job.Smith || spot.job == Job.Trade ? 0.2f : 1f);
            Vector3 to = goal - pos;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist > 0.45f)
            {
                // 걸어간다 (짐꾼은 조금 바쁘게)
                move = to / dist;
                speed = walkSpeed * (m.carrier ? 1.25f : 1f);
                face = move;
                hop = Mathf.Abs(Mathf.Sin(Time.time * 6f + m.phase)) * 0.06f;
                m.working = false;
                if (m.tool && !m.carrier) m.tool.localRotation = Quaternion.Slerp(m.tool.localRotation, Quaternion.Euler(20f, 0f, 0f), 6f * dt);
                return true;
            }

            if (!m.working)
            {
                m.working = true;
                m.workUntil = Time.time + (m.atRest ? Random.Range(4f, 9f) : Random.Range(10f, 20f)) * (m.carrier ? 0.35f : 1f);
            }
            face = spot.face;
            var job = m.atRest ? Job.Rest : m.carrier ? Job.Carry : spot.job;
            float t = Time.time + m.phase;
            switch (job)
            {
                case Job.Farm:
                case Job.Chop:
                {
                    // 들어 올렸다가 내려친다
                    float cycle = job == Job.Chop ? 1.3f : 1.6f;
                    float k = Mathf.Repeat(t / cycle, 1f);
                    float swing = k < 0.6f ? Mathf.SmoothStep(0f, 1f, k / 0.6f) : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.6f) / 0.4f);
                    bend = 6f + (1f - swing) * 18f;
                    SwingTool(m, -60f + (1f - swing) * 140f, dt);
                    break;
                }
                case Job.Smith:
                {
                    float k = Mathf.Repeat(t / 0.55f, 1f);
                    SwingTool(m, k < 0.5f ? -40f : 70f, dt, 22f);
                    bend = 8f;
                    break;
                }
                case Job.Water:
                case Job.Tend:
                    bend = 20f + Mathf.Sin(t * 1.4f) * 14f;
                    SwingTool(m, Mathf.Sin(t * 2f) * 8f, dt);
                    break;
                case Job.Trade:
                    face = Quaternion.Euler(0f, Mathf.Sin(t * 0.5f) * 35f, 0f) * spot.face;
                    hop = Mathf.Max(0f, Mathf.Sin(t * 3f)) * 0.04f;
                    break;
                case Job.Carry:
                    bend = 10f;
                    break;
                default:
                    // 쉼터: 둘러서서 이야기하듯 가끔 몸을 흔들고 들썩인다
                    face = Quaternion.Euler(0f, Mathf.Sin(t * 0.3f) * 25f, 0f) * spot.face;
                    hop = Mathf.Max(0f, Mathf.Sin(t * 2.2f) - 0.85f) * 0.5f;
                    break;
            }

            if (Time.time >= m.workUntil)
            {
                // 일을 마치면 쉼터로, 쉬고 나면 다시 일터로. 짐꾼은 짐을 받아 내려놓으러 간다
                m.working = false;
                if (m.carrier)
                {
                    if (!m.atRest) m.dropSpot = Random.Range(0, life.drop.Count);
                    m.atRest = !m.atRest;
                    if (m.tool) m.tool.gameObject.SetActive(m.atRest); // 일터에서 받은 짐을 메고 간다
                }
                else
                {
                    m.atRest = !m.atRest;
                    if (m.atRest && life.rest.Count > 0) m.restSpot = Random.Range(0, life.rest.Count);
                    // 가끔은 다른 일터로 옮겨 간다 (같은 종류의 일)
                    if (!m.atRest && Random.value < 0.35f)
                    {
                        var kind = life.work[m.workSpot].job;
                        int pick = Random.Range(0, life.work.Count);
                        if (life.work[pick].job == kind) m.workSpot = pick;
                    }
                }
            }
            return true;
        }

        void SwingTool(TribeMember m, float pitch, float dt, float sharp = 10f)
        {
            if (!m.tool || !m.toolSwings) return;
            m.tool.localRotation = Quaternion.Slerp(m.tool.localRotation, Quaternion.Euler(pitch, 0f, 0f), sharp * dt);
        }

        /// <summary>병사 평소: 순찰(성벽 안쪽을 따라 돈다) 또는 병영 마당 훈련</summary>
        bool Guard(TribeMember m, Village v, float dt, Vector3 pos, ref Vector3 move, ref float speed, ref Vector3 face, ref float hop)
        {
            m.drilling = false;
            if (m.drillSpot >= 0 && m.drillSpot < v.life.drill.Count)
            {
                var spot = v.life.drill[m.drillSpot];
                Vector3 to = spot.pos + new Vector3(m.jitter.x, 0f, m.jitter.y) - pos;
                to.y = 0f;
                if (to.magnitude > 0.4f)
                {
                    move = to.normalized;
                    speed = walkSpeed;
                    face = move;
                    return true;
                }
                face = spot.face;
                m.drilling = true;
                // 찌르고 물러서는 발놀림
                float k = Mathf.Sin((Time.time + m.phase) * 3.2f);
                hop = Mathf.Max(0f, k) * 0.12f;
                return true;
            }
            if (m.patrol)
            {
                float r = Mathf.Max(8f, v.radius - 4f);
                Vector3 goal = v.center + new Vector3(Mathf.Cos(m.patrolAngle) * r, 0f, Mathf.Sin(m.patrolAngle) * r);
                Vector3 to = goal - pos;
                to.y = 0f;
                if (to.magnitude < 1.2f || InWater(goal, 1f))
                    m.patrolAngle += m.patrolDir * (5f / r); // 다음 걸음 자리 (5m씩)
                else
                {
                    move = to.normalized;
                    speed = walkSpeed * 0.9f;
                    face = move;
                    hop = Mathf.Abs(Mathf.Sin(Time.time * 5f + m.phase)) * 0.05f;
                }
                return true;
            }
            return false;
        }

        // ───────── 경보와 출격 ─────────

        /// <summary>
        /// 드래곤이 그 종족을 공격함: 그 자리가 이 구역 그 종족 마을 가까이면 경보를 울리고 성채·병영에서 병사가 나온다.
        /// 이미 경보 중이면 시간만 늘린다
        /// </summary>
        public void RaiseAlarm(Tribe tribe, Vector3 at)
        {
            if (_warMap || !_built) return;
            ScrambleRiders(tribe, at); // 비행 기병 (R-403): 마을에서 멀어도 날아온다
            var v = _villages[(int)tribe];
            if (v?.life == null) return;
            Vector3 d = at - v.center;
            if (new Vector2(d.x, d.z).magnitude > v.radius + alarmReach) return;
            var life = v.life;
            bool fresh = Time.time >= life.alarmUntil;
            life.alarmUntil = Time.time + alarmTime;
            v.flash = 1f;
            if (!fresh) return;
            int alive = 0;
            foreach (var m in _members)
                if (m && m.sortie && m.Tribe == tribe && !m.retired) alive++;
            life.sortieQueued = Mathf.Max(0, SortieFor(v.kind) - alive);
            life.nextSortie = Time.time + 0.6f; // 경보가 울리고 잠깐 뒤 문이 열린다
        }

        /// <summary>경보가 울린 마을인지 (깃발 색·병사 판단용)</summary>
        bool Alarmed(Village v) => v?.life != null && Time.time < v.life.alarmUntil;

        void UpdateSorties(float dt)
        {
            foreach (var v in _villages)
            {
                var life = v?.life;
                if (life == null || life.sortieQueued <= 0 || Time.time < life.nextSortie) continue;
                if (!Alarmed(v)) { life.sortieQueued = 0; continue; }
                life.nextSortie = Time.time + sortieInterval;
                life.sortieQueued--;
                Vector3 door = life.doors.Count > 0 ? life.doors[life.doorTurn++ % life.doors.Count] : v.center;
                var m = Spawn(v, door + Random.insideUnitSphere * 0.6f, true, false);
                if (!m) continue;
                m.sortie = true;
                m.home = door;
                m.melee = life.sortieQueued % 3 == 0; // 셋에 하나는 드래곤 밑으로 달려가 찌른다
                m.damageScale = sortieDamageScale;
                m.standOff = Random.Range(10f, 24f);
                m.reload = Random.Range(0.4f, 1.2f);
                if (life.sortieQueued % 4 == 0)
                    DragonRecipe.Skills.SkillFx.Burst(door + Vector3.up * 1.2f, new Color(0.78f, 0.72f, 0.62f), 1.1f);
            }
            // 경보가 끝나 문으로 들어간 병사를 치운다
            for (int i = _members.Count - 1; i >= 0; i--)
            {
                var m = _members[i];
                if (m && !m.retired) continue;
                if (m) Destroy(m.gameObject);
                _members.RemoveAt(i);
            }
        }

        /// <summary>출격 병사: 경보 중에는 드래곤을 쫓아 쏘고 찌르고, 경보가 끝나면 문으로 돌아가 들어간다</summary>
        void UpdateSortieMember(TribeMember m, float dt, Vector3 pos, bool flying, DragonFlightController dragon, Vector3 target, Vector3 targetVel)
        {
            var v = _villages[(int)m.Tribe];
            var tr = m.transform;
            Vector3 move = Vector3.zero, face = tr.forward;
            float speed = 0f, hop = 0f;
            bool alarm = Alarmed(v) && flying && dragon;
            if (alarm)
            {
                Vector3 toDragon = target - pos;
                Vector3 flat = new Vector3(toDragon.x, 0f, toDragon.z);
                // 드래곤 발밑을 쫓되 마을에서 너무 멀리는 가지 않는다
                Vector3 goal = new Vector3(target.x, pos.y, target.z);
                Vector3 fromC = goal - v.center;
                fromC.y = 0f;
                float leash = v.radius + alarmReach;
                if (fromC.magnitude > leash) goal = v.center + fromC.normalized * leash;
                Vector3 to = goal - pos;
                to.y = 0f;
                float d = to.magnitude;
                float keep = m.melee ? 1.2f : m.standOff;
                var combat = Settings.Combat(m.Tribe);
                bool inRange = toDragon.sqrMagnitude <= combat.range * combat.range;
                face = flat.sqrMagnitude > 0.01f ? flat : face;
                m.aimOffset = toDragon;

                if (m.melee)
                {
                    float height = target.y - m.groundY;
                    float reach = dragon.collisionRadius * Mathf.Max(1f, dragon.transform.localScale.x) + 2.5f;
                    if (flat.magnitude <= reach && height <= sortieMeleeHeight)
                    {
                        if (Time.time >= m.nextStrike)
                        {
                            m.nextStrike = Time.time + Random.Range(0.9f, 1.4f);
                            m.lungeUntil = Time.time + 0.25f;
                            m.aim = 0.3f;
                            dragon.ApplyDamage(sortieMeleeDamage);
                            if (dragon.IsFlying) dragon.Model.Jolt(Random.Range(-3f, 3f), Random.Range(1f, 3f), 0f);
                            DragonRecipe.Skills.SkillFx.Burst(pos + Vector3.up * 2.2f + flat.normalized, new Color(1f, 0.95f, 0.8f), 0.7f);
                        }
                    }
                    else if (d > keep)
                    {
                        move = to / d;
                        speed = sortieRunSpeed * 1.1f;
                        hop = Mathf.Abs(Mathf.Sin(Time.time * 11f + m.phase)) * 0.16f;
                    }
                    if (m.aim > 0f) m.aim -= dt;
                    // 높이 떠 있으면 손에 든 무기를 던져 본다 (드물게)
                    if (height > sortieMeleeHeight && inRange && speed == 0f)
                        AimAndFire(m, dt, target, targetVel, true);
                }
                else
                {
                    // 원거리: 시위를 당기는 동안은 멈추고, 아니면 알맞은 거리까지 달려간다
                    if (d > keep && m.aim <= 0f)
                    {
                        move = to / d;
                        speed = sortieRunSpeed;
                        hop = Mathf.Abs(Mathf.Sin(Time.time * 10f + m.phase)) * 0.14f;
                    }
                    if (inRange) AimAndFire(m, dt, target, targetVel, true, reloadScale: sortieReloadScale);
                }
                if (move.sqrMagnitude > 0.01f && m.aim <= 0f) face = move;
            }
            else
            {
                // 경보가 끝났다: 문으로 돌아간다
                m.aim = 0f;
                Vector3 to = m.home - pos;
                to.y = 0f;
                float d = to.magnitude;
                if (d < 1.2f) { m.retired = true; return; }
                move = to / d;
                speed = walkSpeed * 1.6f;
                face = move;
                hop = Mathf.Abs(Mathf.Sin(Time.time * 7f + m.phase)) * 0.08f;
            }
            if (Time.time < m.lungeUntil) hop = 0.3f;
            if (speed > 0f)
            {
                var next = pos + move * (speed * DragonFear.ScaleAt(pos) * dt);
                if (!InWater(next, 0.8f) || InWater(pos, 0.8f)) pos = next;
                // 걸어가며 땅 높이를 따라간다 (문 앞 높이에서 들판으로)
                m.groundY = Mathf.Lerp(m.groundY, GroundHeight(pos, m.groundY), 8f * dt);
            }
            var rot = face.sqrMagnitude > 0.001f ? Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(face), 8f * dt) : tr.rotation;
            SetPose(m, pos, rot, hop);
            AnimateWeapon(m, dt);
        }

        /// <summary>그 자리 땅 높이 (못 찾으면 fallback)</summary>
        static float GroundHeight(Vector3 p, float fallback)
        {
            var from = new Vector3(p.x, p.y + 30f, p.z);
            if (Physics.Raycast(from, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.6f && hit.point.y <= fallback + 1.5f)
                return hit.point.y;
            return fallback;
        }
    }
}
