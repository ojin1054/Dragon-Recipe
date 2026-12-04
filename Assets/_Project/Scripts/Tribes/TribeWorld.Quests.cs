using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Hostile;
using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 마을 도움 요청 (R-338).
    /// 1. 비행이 시작될 때 그 구역 마을 하나가 마을 가장자리에 봉화를 올린다. 연기 기둥이 멀리서도 보이고, 땅 위 원이 자리를 알린다.
    /// 2. 드래곤이 원 안으로 낮게 내려오면 정지 비행으로 멈추고(연출), 청하는 사람이 마을에서 걸어 나와 손짓한다. 퀘스트 카드가 뜬다.
    /// 3. 도움: 사냥꾼 무리 쫓아내기(원이 무리를 따라간다) 또는 잡은 먹이 가져다주기(원 안으로 낮게 들고 오면 준다).
    /// 4. 마치면 그 종족 호감도·경험치, 봉화가 꺼지고 청한 사람이 기뻐 뛴다.
    /// 안내 문구 없이 연기·원·인물·아이콘 카드로만 보여 준다.
    /// </summary>
    public partial class TribeWorld
    {
        public TribeQuestStage QuestStage { get; private set; }
        public Tribe QuestTribe { get; private set; }
        public TribeQuestKind QuestKind { get; private set; }
        public int QuestGoal { get; private set; }
        public int QuestProgress { get; private set; }
        /// <summary>이야기 중 청하는 사람이 다가와 카드가 뜰 때</summary>
        public bool QuestCardShown => QuestStage == TribeQuestStage.Talk && _talkT >= TalkCardDelay;
        /// <summary>마친 뒤 지난 시간 (초)</summary>
        public float QuestDoneAge => QuestStage == TribeQuestStage.Done ? Time.time - _doneAt : 0f;

        const float TalkCardDelay = 1.3f;
        /// <summary>청하는 사람이 처음 서는 거리 (원 가운데에서 마을 쪽으로, m)</summary>
        const float GiverWalk = 9f;
        const int SmokePuffs = 18;
        const float SmokeLife = 9f;

        static readonly Color RingQuest = new Color(1f, 0.82f, 0.3f);
        static readonly Color RingThreat = new Color(1f, 0.38f, 0.22f);
        static readonly Color RingDone = new Color(0.45f, 1f, 0.5f);

        class Puff
        {
            public Transform t;
            public float age;
            public float size;
            public Vector2 drift;
        }

        Transform _questRoot, _ring, _beacon, _flame;
        Renderer _ringRenderer;
        readonly List<Puff> _puffs = new List<Puff>();
        bool _smokeOn;
        Vector3 _questSpot, _ringAt, _questDir;
        Transform _giver;
        Vector3 _giverFrom;
        float _talkT, _doneAt, _giverHop;
        int _hunterGroup;
        HostileSpawner _hostiles;
        static Material _ringMat;
        static Mesh _ringMesh;

        // ───────── 계획 ─────────

        /// <summary>새 비행: 지난 퀘스트를 치우고, 확률에 따라 이 구역 마을 하나가 봉화를 올린다</summary>
        void PlanQuest()
        {
            ClearQuest();
            var st = State;
            if (_warMap || st == null) return;
            var present = new List<Tribe>();
            foreach (var v in _villages)
                if (v != null) present.Add(v.tribe);
            if (!TribeQuests.PickAsker(st, Settings, present, () => Random.value, out var tribe)) return;

            var village = _villages[(int)tribe];
            if (!_hostiles) _hostiles = FindAnyObjectByType<HostileSpawner>();
            QuestTribe = tribe;
            QuestKind = TribeQuests.PickKind(Random.value, _hostiles);
            QuestGoal = TribeQuests.Goal(QuestKind, Settings);
            QuestProgress = 0;

            // 자리: 마을 가장자리 바깥, 출발 둥지 쪽 (돌아오는 길에 보인다)
            Vector3 toward = session && session.nest ? session.nest.position : area ? area.areaCenter : Vector3.zero;
            _questDir = toward - village.center;
            _questDir.y = 0f;
            _questDir = _questDir.sqrMagnitude > 1f ? _questDir.normalized : Vector3.forward;
            var want = DryNear(village.center + _questDir * (village.radius + Settings.questRingRadius), Settings.questRingRadius * 0.6f);
            GroundAt(want, 10f, out _questSpot);
            BuildBeacon();
            QuestStage = TribeQuestStage.Beacon;
        }

        void ClearQuest()
        {
            if (session && session.dragon && session.dragon.IsScripted) session.dragon.EndScriptedHover();
            if (_questRoot) Destroy(_questRoot.gameObject);
            _questRoot = _ring = _beacon = _flame = null;
            _ringRenderer = null;
            _giver = null;
            _puffs.Clear();
            _smokeOn = false;
            _hunterGroup = 0;
            QuestStage = TribeQuestStage.None;
            QuestProgress = QuestGoal = 0;
        }

        // ───────── 매 프레임 ─────────

        void UpdateQuest(float dt, bool flying, DragonFlightController dragon)
        {
            if (QuestStage == TribeQuestStage.None || !_questRoot) return;
            UpdateSmoke(dt);
            UpdateRing(dt);
            var s = Settings;

            switch (QuestStage)
            {
                case TribeQuestStage.Beacon:
                    if (flying && !dragon.IsScripted && !dragon.IsUnderwater
                        && TribeQuests.InReach(dragon.Model.Position, dragon.Altitude, _questSpot, s))
                        StartTalk(dragon);
                    break;

                case TribeQuestStage.Talk:
                    _talkT += dt;
                    UpdateGiverTalk(dt, dragon);
                    if (!flying) break;
                    if (_talkT >= Mathf.Max(TalkCardDelay + 1f, s.questTalkTime)) StartHelp(dragon);
                    break;

                case TribeQuestStage.Active:
                    UpdateGiverIdle(dt, dragon);
                    if (QuestKind == TribeQuestKind.DriveOffHunters) UpdateDriveOff();
                    else if (flying) UpdateBringFood(dragon);
                    break;

                case TribeQuestStage.Done:
                    UpdateGiverIdle(dt, dragon);
                    break;
            }
        }

        void StartTalk(DragonFlightController dragon)
        {
            QuestStage = TribeQuestStage.Talk;
            _talkT = 0f;
            // 원 가운데 위 9m에서 멈춰 선다
            dragon.BeginScriptedHover(_questSpot, _questSpot.y + 9f);

            // 청하는 사람: 마을 쪽에서 걸어 나온다. 주민 무리와 따로 움직인다 (다시 세우기에 지워지지 않게 퀘스트 밑에 둔다)
            var v = _villages[(int)QuestTribe];
            if (v == null) return;
            var m = Spawn(v, _questSpot - _questDir * GiverWalk, false, false);
            _members.Remove(m);
            _giver = m.transform;
            _giver.SetParent(_questRoot, true);
            _giver.name = $"{QuestTribe}QuestGiver";
            _giverFrom = _giver.position;
            Destroy(m); // 움직임은 여기서 직접 (전투·쓰러짐 판정 대상이 아니다)
        }

        void StartHelp(DragonFlightController dragon)
        {
            dragon.EndScriptedHover();
            QuestStage = TribeQuestStage.Active;
            if (QuestKind == TribeQuestKind.DriveOffHunters)
            {
                // 사냥꾼 무리: 마을 가장자리 바깥, 원 너머 (마을에서 멀어지는 쪽)
                var v = _villages[(int)QuestTribe];
                Vector3 from = v != null ? v.center : _questSpot;
                Vector3 side = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * _questDir;
                var want = DryNear(from + side * ((v != null ? v.radius : 30f) + Settings.questHunterDistance), 6f);
                GroundAt(want, 20f, out var camp);
                _hunterGroup = _hostiles ? _hostiles.SpawnQuestHunters(camp, QuestGoal) : 0;
                if (_hunterGroup == 0) QuestKind = TribeQuestKind.BringFood; // 세우지 못하면 먹이 가져다주기로
                else
                {
                    _ringAt = camp;
                    if (_ringRenderer) Tint(_ringRenderer, RingThreat);
                }
                QuestGoal = TribeQuests.Goal(QuestKind, Settings);
            }
        }

        void UpdateDriveOff()
        {
            if (!_hostiles) return;
            int left = _hostiles.QuestHuntersLeft(_hunterGroup);
            QuestProgress = Mathf.Clamp(QuestGoal - left, 0, QuestGoal);
            if (_hostiles.QuestHuntersCenter(_hunterGroup, out var c)) _ringAt = Vector3.Lerp(_ringAt, c, 2f * Time.deltaTime);
            if (left <= 0) Complete();
        }

        void UpdateBringFood(DragonFlightController dragon)
        {
            if (dragon.IsScripted || !TribeQuests.InReach(dragon.Model.Position, dragon.Altitude, _questSpot, Settings)) return;
            int given = session.GiveCarried(QuestGoal - QuestProgress);
            if (given <= 0) return;
            QuestProgress += given;
            _giverHop = 1f;
            var v = _villages[(int)QuestTribe];
            if (v != null) v.flash = 1f;
            if (QuestProgress >= QuestGoal) Complete();
        }

        void Complete()
        {
            QuestStage = TribeQuestStage.Done;
            _doneAt = Time.time;
            _smokeOn = false; // 봉화가 꺼지고 남은 연기만 흩어진다
            _ringAt = _questSpot;
            if (_ringRenderer) Tint(_ringRenderer, RingDone);
            _giverHop = 1f;
            DragonCare.ReportQuestDone(QuestTribe);
            if (session) session.AddXp(Settings.questXp, true);
            var v = _villages[(int)QuestTribe];
            if (v != null) v.flash = 1f;
        }

        /// <summary>비행이 끝나면 연출을 풀어 둔다 (봉화와 진행은 다음 비행 계획 때 새로)</summary>
        void OnQuestFlightEnded()
        {
            if (session && session.dragon && session.dragon.IsScripted) session.dragon.EndScriptedHover();
        }

        // ───────── 청하는 사람 ─────────

        void UpdateGiverTalk(float dt, DragonFlightController dragon)
        {
            if (!_giver) return;
            // 드래곤 발밑 조금 앞까지 걸어와 올려다보며 두 팔 대신 몸 전체로 손짓한다
            Vector3 dragonAt = dragon ? dragon.Model.Position : _questSpot;
            Vector3 stand = _questSpot - _questDir * 2.5f;
            float walk = Mathf.Clamp01(_talkT / TalkCardDelay);
            float ease = walk * walk * (3f - 2f * walk);
            Vector3 pos = Vector3.Lerp(_giverFrom, stand, ease);
            float hop = walk < 1f ? Mathf.Abs(Mathf.Sin(_talkT * 9f)) * 0.12f : Mathf.Abs(Mathf.Sin(_talkT * 5f)) * 0.35f;
            Vector3 look = dragonAt - pos;
            look.y = 0f;
            float sway = walk < 1f ? 0f : Mathf.Sin(_talkT * 6f) * 14f;
            var rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) * Quaternion.Euler(0f, 0f, sway) : _giver.rotation;
            _giver.SetPositionAndRotation(new Vector3(pos.x, _questSpot.y + hop, pos.z), rot);
        }

        void UpdateGiverIdle(float dt, DragonFlightController dragon)
        {
            if (!_giver) return;
            Vector3 pos = _giver.position;
            float jump = 0f;
            if (_giverHop > 0f)
            {
                _giverHop = Mathf.Max(0f, _giverHop - dt * 0.5f);
                jump = Mathf.Abs(Mathf.Sin(_giverHop * 14f)) * 0.8f * _giverHop;
            }
            if (QuestStage == TribeQuestStage.Done && QuestDoneAge < 3f)
                jump = Mathf.Max(jump, Mathf.Abs(Mathf.Sin(QuestDoneAge * 8f)) * 0.7f); // 기뻐 뛴다
            Quaternion rot = _giver.rotation;
            if (dragon)
            {
                Vector3 look = dragon.Model.Position - pos;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) rot = Quaternion.Slerp(rot, Quaternion.LookRotation(look), 3f * dt);
            }
            _giver.SetPositionAndRotation(new Vector3(pos.x, _questSpot.y + jump, pos.z), rot);
        }

        // ───────── 봉화 ─────────

        void BuildBeacon()
        {
            _questRoot = new GameObject("VillageQuest").transform;
            _questRoot.SetParent(transform, false);
            _questRoot.position = _questSpot;
            _ringAt = _questSpot;

            // 봉화대: 돌 둘레 + 장작 더미 + 불꽃. 원 가운데에서 마을 쪽으로 조금 물러나 선다
            _beacon = new GameObject("Beacon").transform;
            _beacon.SetParent(_questRoot, false);
            _beacon.position = _questSpot - _questDir * 5f + Vector3.right * 0.01f;
            var stone = TintCache.Get(Mat, new Color(0.45f, 0.44f, 0.42f));
            var moss = TintCache.Get(Mat, new Color(0.36f, 0.42f, 0.3f));
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f;
                Piece(_beacon, "Stone", new Vector3(Mathf.Cos(a) * 1.5f, 0.2f, Mathf.Sin(a) * 1.5f), Quaternion.Euler(0f, i * 47f, 0f),
                    new Vector3(0.9f, 0.6f, 0.8f), RockMesh.Blob(700 + i, 0.3f, 9, 6), false, stone, moss);
            }
            var wood = TintCache.Get(Mat, new Color(0.36f, 0.24f, 0.14f));
            // 장작: 울퉁불퉁한 통나무를 원뿔처럼 기대 세운다
            var bark = TintCache.Get(Mat, new Color(0.26f, 0.17f, 0.1f));
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f;
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Piece(_beacon, "Log", dir * 0.45f + Vector3.up * 0.55f, Quaternion.LookRotation(Vector3.up * 1.4f - dir) * Quaternion.Euler(0f, 0f, a),
                    new Vector3(0.32f, 0.3f, 1.5f), RockMesh.Blob(760 + i, 0.12f, 10, 6), false, wood, bark);
            }
            var flame = new GameObject("Flame");
            flame.transform.SetParent(_beacon, false);
            flame.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            flame.AddComponent<MeshFilter>().sharedMesh = RockMesh.Blob(733, 0.35f, 10, 7);
            var fr = flame.AddComponent<MeshRenderer>();
            fr.sharedMaterial = TintCache.Get(RingMat, new Color(1f, 0.55f, 0.15f));
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _flame = flame.transform;

            // 연기 기둥: 부드러운 덩어리가 피어올라 커지며 흩어진다 (멀리서도 보인다)
            var smoke = TintCache.Get(Mat, new Color(0.78f, 0.78f, 0.8f));
            var mesh = RockMesh.Blob(751, 0.16f, 12, 8);
            for (int i = 0; i < SmokePuffs; i++)
            {
                var go = new GameObject("Smoke");
                go.transform.SetParent(_beacon, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = smoke;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var p = new Puff { t = go.transform, age = SmokeLife * i / SmokePuffs, drift = Random.insideUnitCircle };
                _puffs.Add(p);
            }
            _smokeOn = true;
            UpdateSmoke(0f);

            // 땅 위 원
            var ring = new GameObject("QuestRing");
            ring.transform.SetParent(_questRoot, false);
            ring.AddComponent<MeshFilter>().sharedMesh = RingMesh;
            _ringRenderer = ring.AddComponent<MeshRenderer>();
            _ringRenderer.sharedMaterial = RingMat;
            _ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ringRenderer.receiveShadows = false;
            Tint(_ringRenderer, RingQuest);
            _ring = ring.transform;
            UpdateRing(0f);
        }

        void UpdateSmoke(float dt)
        {
            if (_flame)
            {
                float f = _smokeOn ? 1f + 0.18f * Mathf.Sin(Time.time * 13f) + 0.1f * Mathf.Sin(Time.time * 29f) : 0f;
                _flame.localScale = new Vector3(0.9f, 1.5f, 0.9f) * f;
            }
            foreach (var p in _puffs)
            {
                if (!p.t) continue;
                p.age += dt;
                if (p.age >= SmokeLife)
                {
                    if (!_smokeOn)
                    {
                        p.t.gameObject.SetActive(false);
                        continue;
                    }
                    p.age -= SmokeLife;
                    p.drift = Random.insideUnitCircle;
                }
                float u = p.age / SmokeLife;
                // 위로 갈수록 바람에 기울고 커진다. 끝에서 줄어들며 사라진다
                float height = 1.5f + u * 62f;
                Vector2 lean = p.drift * (1f + u * 7f) + new Vector2(u * u * 9f, 0f);
                float size = Mathf.Lerp(1.6f, 8.5f, Mathf.Sqrt(u)) * Mathf.Clamp01((1f - u) * 4f);
                p.t.localPosition = new Vector3(lean.x, height, lean.y);
                p.t.localScale = new Vector3(size, size * 0.8f, size);
                p.t.localRotation = Quaternion.Euler(0f, u * 120f + p.drift.x * 90f, 0f);
            }
        }

        void UpdateRing(float dt)
        {
            if (!_ring) return;
            var s = Settings;
            Vector3 at = _ringAt;
            if (Physics.Raycast(new Vector3(at.x, 200f, at.z), Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y < at.y + 3f)
                at.y = hit.point.y;
            _ring.position = at + Vector3.up * 0.25f;
            // 기다리는 동안 천천히 숨 쉬고, 마친 뒤엔 퍼지며 사라진다
            float breathe = 1f + 0.04f * Mathf.Sin(Time.time * 2.4f);
            float scale = s.questRingRadius * breathe;
            if (QuestStage == TribeQuestStage.Done)
            {
                float u = Mathf.Clamp01(QuestDoneAge / 2.5f);
                scale *= 1f + u * 0.6f;
                if (u >= 1f) _ring.gameObject.SetActive(false);
            }
            _ring.localScale = new Vector3(scale, 1f, scale);
            _ring.Rotate(0f, 12f * dt, 0f);
        }

        /// <summary>반지름 1인 고리 두 겹 (굵은 바깥 고리 + 가는 안쪽 고리, 사이사이 끊긴 점선)</summary>
        static Mesh RingMesh
        {
            get
            {
                if (_ringMesh) return _ringMesh;
                var verts = new List<Vector3>();
                var tris = new List<int>();
                void Band(float inner, float outer, int segments, float gapEvery)
                {
                    for (int i = 0; i < segments; i++)
                    {
                        if (gapEvery > 0f && i % (int)gapEvery == (int)gapEvery - 1) continue; // 끊긴 점선
                        float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                        int b = verts.Count;
                        verts.Add(new Vector3(Mathf.Cos(a0) * inner, 0f, Mathf.Sin(a0) * inner));
                        verts.Add(new Vector3(Mathf.Cos(a0) * outer, 0f, Mathf.Sin(a0) * outer));
                        verts.Add(new Vector3(Mathf.Cos(a1) * inner, 0f, Mathf.Sin(a1) * inner));
                        verts.Add(new Vector3(Mathf.Cos(a1) * outer, 0f, Mathf.Sin(a1) * outer));
                        tris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
                    }
                }
                Band(0.93f, 1f, 96, 0f);
                Band(0.82f, 0.86f, 96, 4f);
                _ringMesh = new Mesh { name = "QuestRing" };
                _ringMesh.SetVertices(verts);
                _ringMesh.SetTriangles(tris, 0);
                _ringMesh.RecalculateNormals();
                _ringMesh.RecalculateBounds();
                return _ringMesh;
            }
        }

        /// <summary>빛을 받지 않는 밝은 재질 (원·불꽃)</summary>
        static Material RingMat
        {
            get
            {
                if (_ringMat) return _ringMat;
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) shader = Shader.Find("Unlit/Color");
                _ringMat = shader ? new Material(shader) { name = "TribeQuestGlow" } : new Material(Mat) { name = "TribeQuestGlow" };
                return _ringMat;
            }
        }
    }
}
