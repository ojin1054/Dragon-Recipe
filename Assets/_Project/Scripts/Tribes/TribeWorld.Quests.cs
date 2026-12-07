using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Hostile;
using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 마을 도움 요청 (R-338, R-379).
    /// 1. 비행이 시작될 때 그 구역 마을 하나가 마을 가장자리에 봉화를 올린다. 연기 기둥이 멀리서도 보이고, 땅 위 원이 자리를 알린다.
    /// 2. 드래곤이 원 안으로 낮게 내려오면 정지 비행으로 멈추고(연출), 청하는 사람이 마을에서 걸어 나와 성격대로 움직인다. 퀘스트 카드가 뜬다.
    /// 3. 도움 (난이도 하·중·상):
    ///    - 사냥꾼 무리 쫓아내기 (원이 무리를 따라간다. 상이면 멀리 큰 무리)
    ///    - 먹이 가져다주기 / 정해진 동물 잡아 오기 (원 안으로 낮게 들고 오면 준다. 상이면 먼 지역에만 사는 동물, 그 지역에 빛기둥)
    ///    - 물건 찾아오기 (들판 끝 또는 먼 지역에 빛기둥이 서고, 낮게 스치면 발톱에 매달려 마을로 가져온다)
    /// 4. 마치면 그 종족 호감도·경험치(난이도만큼), 봉화가 꺼지고 청한 사람이 기뻐 뛴다.
    /// 안내 문구 없이 연기·원·빛기둥·인물·아이콘 카드로만 보여 준다.
    /// </summary>
    public partial class TribeWorld
    {
        public TribeQuestStage QuestStage { get; private set; }
        /// <summary>지금 퀘스트 내용 (없으면 null)</summary>
        public TribeQuestPlan Quest { get; private set; }
        public Tribe QuestTribe => Quest != null ? Quest.tribe : Tribe.Human;
        public TribeQuestKind QuestKind => Quest != null ? Quest.kind : TribeQuestKind.BringFood;
        public int QuestGoal => Quest != null ? Quest.goal : 0;
        public int QuestProgress { get; private set; }
        /// <summary>이야기 중 청하는 사람이 다가와 카드가 뜰 때</summary>
        public bool QuestCardShown => QuestStage == TribeQuestStage.Talk && _talkT >= TalkCardDelay;
        /// <summary>마친 뒤 지난 시간 (초)</summary>
        public float QuestDoneAge => QuestStage == TribeQuestStage.Done ? Time.time - _doneAt : 0f;
        /// <summary>도움 중 지금 가야 할 곳 (진행 칸 방향 화살표). 없으면 false</summary>
        public bool QuestTarget(out Vector3 at)
        {
            at = _target;
            return QuestStage == TribeQuestStage.Active && _hasTarget;
        }
        /// <summary>물건을 발톱에 들고 있는지 (FetchItem)</summary>
        public bool QuestItemHeld => _itemHeld;

        const float TalkCardDelay = 1.3f;
        /// <summary>청하는 사람이 처음 서는 거리 (원 가운데에서 마을 쪽으로, m)</summary>
        const float GiverWalk = 9f;
        const int SmokePuffs = 18;
        const float SmokeLife = 9f;
        /// <summary>물건이 이 수평 거리 안에 들어오면 땅에 놓는다 (먼 땅은 그때 높이를 잴 수 있다)</summary>
        const float ItemPlaceRange = 380f;
        /// <summary>빛기둥 높이 (m)</summary>
        const float PillarHeight = 140f;

        static readonly Color RingQuest = new Color(1f, 0.82f, 0.3f);
        static readonly Color RingThreat = new Color(1f, 0.38f, 0.22f);
        static readonly Color RingDone = new Color(0.45f, 1f, 0.5f);
        static readonly Color PillarItem = new Color(1f, 0.85f, 0.45f);
        static readonly Color PillarAnimal = new Color(0.55f, 1f, 0.6f);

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

        // 가야 할 곳 · 물건 · 빛기둥 (R-379)
        Vector3 _target, _itemSpot;
        bool _hasTarget, _itemPlaced, _itemHeld;
        Transform _item, _pillar;
        float _itemSwing;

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
            var stage = DragonCare.IsLoaded ? DragonCare.State.stage : GrowthStage.Hatchling;
            Quest = TribeQuests.Plan(Settings, tribe, TribeLogic.StandingOf(st, tribe, Settings), stage, _hostiles,
                HomeAnimals(), NestCatalog.All, id => DragonCare.FindFood(id)?.displayName, () => Random.value);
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

        /// <summary>고향 구역에 사는 동물 id (원소가 있는 먹이만, 식물 제외)</summary>
        List<string> HomeAnimals()
        {
            var ids = new List<string>();
            if (area && area.foods != null)
                foreach (var f in area.foods)
                    if (f && FoodElements.IsElement(f.trait) && !ids.Contains(f.id)) ids.Add(f.id);
            return ids;
        }

        void ClearQuest()
        {
            if (session && session.dragon && session.dragon.IsScripted) session.dragon.EndScriptedHover();
            if (_questRoot) Destroy(_questRoot.gameObject);
            _questRoot = _ring = _beacon = _flame = null;
            _item = _pillar = null;
            _ringRenderer = null;
            _giver = null;
            _puffs.Clear();
            _smokeOn = false;
            _hunterGroup = 0;
            _hasTarget = _itemPlaced = _itemHeld = false;
            QuestStage = TribeQuestStage.None;
            Quest = null;
            QuestProgress = 0;
        }

        // ───────── 매 프레임 ─────────

        void UpdateQuest(float dt, bool flying, DragonFlightController dragon)
        {
            if (QuestStage == TribeQuestStage.None || !_questRoot || Quest == null) return;
            UpdateSmoke(dt);
            UpdateRing(dt);
            UpdatePillar(dt);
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
                    switch (Quest.kind)
                    {
                        case TribeQuestKind.DriveOffHunters: UpdateDriveOff(); break;
                        case TribeQuestKind.FetchItem: if (flying) UpdateFetchItem(dt, dragon); break;
                        default: if (flying) UpdateBringFood(dragon); break;
                    }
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
            _giver.name = $"{QuestTribe}QuestGiver_{Quest.temper}";
            _giverFrom = _giver.position;
            Destroy(m); // 움직임은 여기서 직접 (전투·쓰러짐 판정 대상이 아니다)
        }

        void StartHelp(DragonFlightController dragon)
        {
            dragon.EndScriptedHover();
            QuestStage = TribeQuestStage.Active;
            var v = _villages[(int)QuestTribe];
            switch (Quest.kind)
            {
                case TribeQuestKind.DriveOffHunters:
                {
                    // 사냥꾼 무리: 마을 가장자리 바깥, 원 너머 (마을에서 멀어지는 쪽). 상이면 훨씬 멀리
                    Vector3 from = v != null ? v.center : _questSpot;
                    Vector3 side = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * _questDir;
                    var want = DryNear(from + side * ((v != null ? v.radius : 30f) + TribeQuests.HunterDistance(Quest.difficulty, Settings)), 6f);
                    GroundAt(want, 20f, out var camp);
                    _hunterGroup = _hostiles ? _hostiles.SpawnQuestHunters(camp, Quest.goal) : 0;
                    if (_hunterGroup == 0)
                    {
                        // 세우지 못하면 먹이 가져다주기로
                        Quest.kind = TribeQuestKind.BringFood;
                        Quest.goal = TribeQuests.Goal(Quest.kind, Quest.difficulty, Settings);
                        SetTarget(_questSpot);
                    }
                    else
                    {
                        _ringAt = camp;
                        SetTarget(camp);
                        if (_ringRenderer) Tint(_ringRenderer, RingThreat);
                    }
                    break;
                }
                case TribeQuestKind.FetchItem:
                {
                    if (Quest.Far)
                    {
                        // 먼 지역 구역 안 아무 데나 (가운데 쪽 70%)
                        var half = Quest.regionSize * 0.35f;
                        _itemSpot = Quest.regionCenter + new Vector3(Random.Range(-half.x, half.x), 0f, Random.Range(-half.y, half.y));
                    }
                    else
                    {
                        // 고향 들판 끝: 마을에서 둥지 반대쪽으로 멀리
                        Vector3 from = v != null ? v.center : _questSpot;
                        Vector3 away = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * -_questDir;
                        _itemSpot = from + away * Settings.questNearItemDistance;
                    }
                    _itemSpot.y = 0f;
                    SetTarget(_itemSpot);
                    BuildPillar(_itemSpot, PillarItem);
                    break;
                }
                case TribeQuestKind.BringAnimal:
                    if (Quest.Far)
                    {
                        SetTarget(Quest.regionCenter);
                        BuildPillar(Quest.regionCenter, PillarAnimal);
                    }
                    break;
                default:
                    SetTarget(_questSpot);
                    break;
            }
        }

        void SetTarget(Vector3 at)
        {
            _target = at;
            _hasTarget = true;
        }

        void UpdateDriveOff()
        {
            if (!_hostiles) return;
            int left = _hostiles.QuestHuntersLeft(_hunterGroup);
            QuestProgress = Mathf.Clamp(QuestGoal - left, 0, QuestGoal);
            if (_hostiles.QuestHuntersCenter(_hunterGroup, out var c))
            {
                _ringAt = Vector3.Lerp(_ringAt, c, 2f * Time.deltaTime);
                _target = c;
            }
            if (left <= 0) Complete();
        }

        void UpdateBringFood(DragonFlightController dragon)
        {
            // 정해진 동물을 들고 있으면 마을로, 아니면 그 동물이 사는 곳(먼 지역)으로
            if (Quest.kind == TribeQuestKind.BringAnimal)
            {
                bool carrying = CarriedOf(Quest.animalId) > 0;
                if (carrying) SetTarget(_questSpot);
                else if (Quest.Far) SetTarget(Quest.regionCenter);
                else _hasTarget = false;
                if (_pillar) _pillar.gameObject.SetActive(!carrying);
            }
            if (dragon.IsScripted || !TribeQuests.InReach(dragon.Model.Position, dragon.Altitude, _questSpot, Settings)) return;
            string only = Quest.kind == TribeQuestKind.BringAnimal ? Quest.animalId : null;
            int given = session.GiveCarried(QuestGoal - QuestProgress, only);
            if (given <= 0) return;
            QuestProgress += given;
            _giverHop = 1f;
            var v = _villages[(int)QuestTribe];
            if (v != null) v.flash = 1f;
            if (QuestProgress >= QuestGoal) Complete();
        }

        /// <summary>발톱에 매단 먹이 가운데 그 동물 수</summary>
        int CarriedOf(string id)
        {
            if (!session || string.IsNullOrEmpty(id)) return 0;
            int n = 0;
            foreach (var c in session.Result.caught)
                if (c.InClaws && c.food && c.food.id == id) n++;
            return n;
        }

        void UpdateFetchItem(float dt, DragonFlightController dragon)
        {
            Vector3 d = dragon.Model.Position;
            if (!_itemPlaced)
            {
                // 가까이 와야 그 땅 높이를 잴 수 있어 그때 놓는다
                float dx = d.x - _itemSpot.x, dz = d.z - _itemSpot.z;
                if (dx * dx + dz * dz > ItemPlaceRange * ItemPlaceRange) return;
                GroundAt(_itemSpot, 25f, out var ground);
                _itemSpot = ground;
                _item = BuildItem(QuestTribe, Quest.item);
                _item.position = _itemSpot;
                _itemPlaced = true;
                _ringAt = _itemSpot;
                SetTarget(_itemSpot);
                if (_pillar) _pillar.position = new Vector3(_itemSpot.x, _itemSpot.y, _itemSpot.z);
                return;
            }
            if (!_itemHeld)
            {
                // 물건 위로 낮게 스치면 발톱에 매단다
                if (_item) _item.Rotate(0f, 25f * dt, 0f, Space.World);
                if (dragon.IsScripted || !TribeQuests.InReach(d, dragon.Altitude, _itemSpot, Settings)) return;
                _itemHeld = true;
                _ringAt = _questSpot;
                SetTarget(_questSpot);
                if (_pillar) _pillar.gameObject.SetActive(false);
                if (_ringRenderer) Tint(_ringRenderer, RingQuest);
                return;
            }
            // 매달고 나른다: 드래곤 아래에서 흔들린다
            if (_item)
            {
                _itemSwing += dt;
                var hang = d + Vector3.down * 2.6f + dragon.transform.right * (Mathf.Sin(_itemSwing * 3f) * 0.25f);
                _item.SetPositionAndRotation(Vector3.Lerp(_item.position, hang, 1f - Mathf.Exp(-14f * dt)),
                    Quaternion.Euler(Mathf.Sin(_itemSwing * 2.3f) * 10f, dragon.transform.eulerAngles.y, Mathf.Sin(_itemSwing * 3f) * 12f));
            }
            if (dragon.IsScripted || !TribeQuests.InReach(d, dragon.Altitude, _questSpot, Settings)) return;
            // 마을 원에 닿으면 청한 사람 앞에 내려놓는다
            if (_item)
            {
                Vector3 put = _giver ? _giver.position + _questDir * 1.6f : _questSpot;
                put.y = _questSpot.y;
                _item.SetPositionAndRotation(put, Quaternion.Euler(0f, _item.eulerAngles.y, 0f));
            }
            _itemHeld = false;
            QuestProgress = 1;
            Complete();
        }

        void Complete()
        {
            QuestStage = TribeQuestStage.Done;
            _doneAt = Time.time;
            _smokeOn = false; // 봉화가 꺼지고 남은 연기만 흩어진다
            _ringAt = _questSpot;
            _hasTarget = false;
            if (_pillar) _pillar.gameObject.SetActive(false);
            if (_ringRenderer) Tint(_ringRenderer, RingDone);
            _giverHop = 1f;
            DragonCare.ReportQuestDone(QuestTribe, Quest.difficulty);
            if (session) session.AddXp(TribeQuests.Xp(Quest.difficulty, Settings), true);
            var v = _villages[(int)QuestTribe];
            if (v != null) v.flash = 1f;
        }

        /// <summary>비행이 끝나면 연출을 풀어 둔다 (봉화와 진행은 다음 비행 계획 때 새로)</summary>
        void OnQuestFlightEnded()
        {
            if (session && session.dragon && session.dragon.IsScripted) session.dragon.EndScriptedHover();
        }

        // ───────── 청하는 사람 (성격마다 다른 몸짓, R-379) ─────────

        /// <summary>드래곤에게서 떨어져 서는 거리: 겁먹은 사람은 멀찍이, 거만한 사람은 바짝</summary>
        float GiverStand => Quest == null ? 2.5f : Quest.temper switch
        {
            NpcTemper.Fearful => 7f,
            NpcTemper.Arrogant => 1.5f,
            _ => 2.5f
        };

        void UpdateGiverTalk(float dt, DragonFlightController dragon)
        {
            if (!_giver) return;
            Vector3 dragonAt = dragon ? dragon.Model.Position : _questSpot;
            Vector3 stand = _questSpot - _questDir * GiverStand;
            float walk = Mathf.Clamp01(_talkT / TalkCardDelay);
            float ease = walk * walk * (3f - 2f * walk);
            Vector3 pos = Vector3.Lerp(_giverFrom, stand, ease);
            Vector3 look = dragonAt - pos;
            look.y = 0f;
            float t = _talkT;
            float hop = walk < 1f ? Mathf.Abs(Mathf.Sin(t * 9f)) * 0.12f : 0f;
            float pitch = 0f, roll = 0f, jitter = 0f;
            if (walk >= 1f)
            {
                switch (Quest.temper)
                {
                    case NpcTemper.Fearful: // 움츠려 바들바들 떤다
                        jitter = Mathf.Sin(t * 55f) * 0.05f;
                        pitch = 12f;
                        break;
                    case NpcTemper.Arrogant: // 가슴을 펴고 꼼짝 않는다. 가끔 고개를 젖힌다
                        pitch = -10f - 4f * Mathf.Max(0f, Mathf.Sin(t * 1.3f));
                        break;
                    case NpcTemper.Gruff: // 발을 쿵쿵 구른다
                        hop = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 3f)), 8f) * 0.25f;
                        pitch = 6f;
                        break;
                    case NpcTemper.Cheerful: // 펄쩍펄쩍 뛰며 몸을 흔든다
                        hop = Mathf.Abs(Mathf.Sin(t * 6f)) * 0.55f;
                        roll = Mathf.Sin(t * 6f) * 16f;
                        break;
                    default: // 공손: 천천히 고개 숙여 인사한다
                        pitch = 28f * Mathf.Max(0f, Mathf.Sin(t * 1.6f));
                        break;
                }
            }
            var side = look.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, look.normalized) : Vector3.right;
            var rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) * Quaternion.Euler(pitch, 0f, roll) : _giver.rotation;
            _giver.SetPositionAndRotation(new Vector3(pos.x, _questSpot.y + hop, pos.z) + side * jitter, rot);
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
            bool fearful = Quest != null && Quest.temper == NpcTemper.Fearful;
            bool arrogant = Quest != null && Quest.temper == NpcTemper.Arrogant;
            if (QuestStage == TribeQuestStage.Done && QuestDoneAge < 3f)
                jump = Mathf.Max(jump, Mathf.Abs(Mathf.Sin(QuestDoneAge * 8f)) * (arrogant ? 0.2f : 0.7f)); // 기뻐 뛴다 (거만하면 살짝)
            Quaternion rot = _giver.rotation;
            if (dragon)
            {
                Vector3 look = dragon.Model.Position - pos;
                look.y = 0f;
                float pitch = fearful ? 12f : arrogant ? -10f : 0f;
                if (look.sqrMagnitude > 0.01f) rot = Quaternion.Slerp(rot, Quaternion.LookRotation(look) * Quaternion.Euler(pitch, 0f, 0f), 3f * dt);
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

        // ───────── 빛기둥 · 물건 (R-379) ─────────

        static Mesh _pillarMesh;

        /// <summary>멀리서도 보이는 빛기둥: 가운데 굵은 기둥 + 둘레의 옅은 기둥, 위로 갈수록 가늘어진다</summary>
        void BuildPillar(Vector3 at, Color color)
        {
            if (_pillar) Destroy(_pillar.gameObject);
            _pillar = new GameObject("QuestPillar").transform;
            _pillar.SetParent(_questRoot, true);
            _pillar.position = new Vector3(at.x, 0f, at.z);
            void Layer(string name, float width, Color c)
            {
                var go = new GameObject(name);
                go.transform.SetParent(_pillar, false);
                go.transform.localScale = new Vector3(width, PillarHeight, width);
                go.AddComponent<MeshFilter>().sharedMesh = PillarMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = TintCache.Get(RingMat, c);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            Layer("Core", 1.1f, Color.Lerp(color, Color.white, 0.55f));
            Layer("Glow", 2.6f, color * 0.85f);
        }

        void UpdatePillar(float dt)
        {
            if (!_pillar || !_pillar.gameObject.activeSelf) return;
            // 땅 높이를 따라가고 천천히 숨 쉰다
            var p = _pillar.position;
            if (Physics.Raycast(new Vector3(p.x, 300f, p.z), Vector3.down, out var hit, 600f, ~0, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y;
            _pillar.position = p;
            float b = 1f + 0.12f * Mathf.Sin(Time.time * 2.2f);
            _pillar.localScale = new Vector3(b, 1f, b);
        }

        /// <summary>반지름 1 · 높이 1 원기둥 (위로 갈수록 0.35배로 가늘어짐, 뚜껑 없음)</summary>
        static Mesh PillarMesh
        {
            get
            {
                if (_pillarMesh) return _pillarMesh;
                const int seg = 20, rows = 6;
                var verts = new List<Vector3>();
                var tris = new List<int>();
                for (int y = 0; y <= rows; y++)
                {
                    float v = y / (float)rows;
                    float r = Mathf.Lerp(1f, 0.35f, v);
                    for (int i = 0; i <= seg; i++)
                    {
                        float a = i * Mathf.PI * 2f / seg;
                        verts.Add(new Vector3(Mathf.Cos(a) * r, v, Mathf.Sin(a) * r));
                    }
                }
                for (int y = 0; y < rows; y++)
                for (int i = 0; i < seg; i++)
                {
                    int a = y * (seg + 1) + i, b = a + seg + 1;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    tris.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); // 안쪽에서도 보이게
                }
                _pillarMesh = new Mesh { name = "QuestPillar" };
                _pillarMesh.SetVertices(verts);
                _pillarMesh.SetTriangles(tris, 0);
                _pillarMesh.RecalculateNormals();
                _pillarMesh.RecalculateBounds();
                return _pillarMesh;
            }
        }

        /// <summary>찾아올 물건 (종족마다 셋). 둥근 덩어리 메시를 겹쳐 모양을 만들고, 발밑에 옅은 빛 고리를 둔다</summary>
        Transform BuildItem(Tribe tribe, int item)
        {
            var root = new GameObject($"QuestItem_{tribe}_{item}").transform;
            root.SetParent(_questRoot, true);
            Material M(Color c) => TintCache.Get(Mat, c);
            Mesh Smooth(int seed) => RockMesh.Blob(seed, 0.05f, 16, 10);
            Mesh Lumpy(int seed) => RockMesh.Blob(seed, 0.18f, 12, 8);
            void P(string n, Vector3 pos, Vector3 euler, Vector3 scale, Mesh mesh, Material m)
                => Piece(root, n, pos, Quaternion.Euler(euler), scale, mesh, false, m);

            var rope = M(new Color(0.62f, 0.5f, 0.3f));
            switch (tribe, item)
            {
                case (Tribe.Orc, 0): // 전쟁 북: 가죽 북통 + 테 + 북채 둘
                    P("Shell", new Vector3(0f, 0.75f, 0f), Vector3.zero, new Vector3(1.7f, 1.3f, 1.7f), Smooth(901), M(new Color(0.42f, 0.24f, 0.12f)));
                    P("Hide", new Vector3(0f, 1.38f, 0f), Vector3.zero, new Vector3(1.55f, 0.18f, 1.55f), Smooth(902), M(new Color(0.85f, 0.74f, 0.55f)));
                    P("Band", new Vector3(0f, 0.75f, 0f), Vector3.zero, new Vector3(1.78f, 0.22f, 1.78f), Smooth(903), M(new Color(0.55f, 0.15f, 0.1f)));
                    P("StickA", new Vector3(0.5f, 1.5f, 0.2f), new Vector3(0f, 20f, 70f), new Vector3(0.12f, 0.9f, 0.12f), Smooth(904), M(new Color(0.9f, 0.86f, 0.74f)));
                    P("StickB", new Vector3(-0.4f, 1.5f, -0.3f), new Vector3(0f, -30f, -65f), new Vector3(0.12f, 0.9f, 0.12f), Smooth(905), M(new Color(0.9f, 0.86f, 0.74f)));
                    break;
                case (Tribe.Orc, 1): // 조상의 뼈 토템: 뼈 기둥 + 해골 + 붉은 천
                    var bone = M(new Color(0.9f, 0.86f, 0.74f));
                    P("Pole", new Vector3(0f, 1.2f, 0f), Vector3.zero, new Vector3(0.35f, 2.4f, 0.35f), Lumpy(911), bone);
                    P("Skull", new Vector3(0f, 2.5f, 0f), Vector3.zero, new Vector3(0.8f, 0.7f, 0.85f), Lumpy(912), bone);
                    P("EyeL", new Vector3(0.18f, 2.55f, 0.36f), Vector3.zero, new Vector3(0.18f, 0.18f, 0.12f), Smooth(913), M(new Color(0.08f, 0.06f, 0.05f)));
                    P("EyeR", new Vector3(-0.18f, 2.55f, 0.36f), Vector3.zero, new Vector3(0.18f, 0.18f, 0.12f), Smooth(914), M(new Color(0.08f, 0.06f, 0.05f)));
                    P("Cloth", new Vector3(0f, 1.8f, 0.12f), new Vector3(8f, 0f, 0f), new Vector3(0.55f, 0.6f, 0.12f), Lumpy(915), M(new Color(0.6f, 0.12f, 0.1f)));
                    break;
                case (Tribe.Orc, _): // 훈제 고기 통: 나무통 + 쇠테 + 삐져나온 고기
                    P("Barrel", new Vector3(0f, 0.85f, 0f), Vector3.zero, new Vector3(1.35f, 1.7f, 1.35f), Smooth(921), M(new Color(0.48f, 0.32f, 0.18f)));
                    P("HoopA", new Vector3(0f, 0.4f, 0f), Vector3.zero, new Vector3(1.4f, 0.12f, 1.4f), Smooth(922), M(new Color(0.3f, 0.3f, 0.32f)));
                    P("HoopB", new Vector3(0f, 1.3f, 0f), Vector3.zero, new Vector3(1.4f, 0.12f, 1.4f), Smooth(923), M(new Color(0.3f, 0.3f, 0.32f)));
                    P("Meat", new Vector3(0.15f, 1.75f, 0f), new Vector3(0f, 0f, 25f), new Vector3(0.7f, 0.45f, 0.5f), Lumpy(924), M(new Color(0.62f, 0.25f, 0.18f)));
                    break;
                case (Tribe.Elf, 0): // 달빛 수정: 길쭉한 빛나는 수정 셋 + 은빛 받침
                    var glow = TintCache.Get(RingMat, new Color(0.7f, 0.9f, 1f));
                    P("Base", new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(1.2f, 0.4f, 1.2f), Lumpy(931), M(new Color(0.7f, 0.72f, 0.78f)));
                    P("Big", new Vector3(0f, 1.2f, 0f), new Vector3(0f, 0f, 4f), new Vector3(0.55f, 2f, 0.55f), RockMesh.Blob(932, 0.32f, 6, 5), glow);
                    P("SmallA", new Vector3(0.45f, 0.75f, 0.1f), new Vector3(0f, 0f, -24f), new Vector3(0.32f, 1.1f, 0.32f), RockMesh.Blob(933, 0.32f, 6, 5), glow);
                    P("SmallB", new Vector3(-0.35f, 0.7f, -0.2f), new Vector3(10f, 0f, 22f), new Vector3(0.3f, 0.95f, 0.3f), RockMesh.Blob(934, 0.32f, 6, 5), glow);
                    break;
                case (Tribe.Elf, 1): // 고대 두루마리: 누운 두루마리 + 끈 + 금빛 끝
                    P("Scroll", new Vector3(0f, 0.45f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.8f, 2.2f, 0.8f), Smooth(941), M(new Color(0.92f, 0.86f, 0.68f)));
                    P("Tie", new Vector3(0f, 0.45f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.86f, 0.18f, 0.86f), Smooth(942), M(new Color(0.25f, 0.5f, 0.3f)));
                    P("CapL", new Vector3(1.12f, 0.45f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.5f, 0.2f, 0.5f), Smooth(943), M(new Color(0.85f, 0.68f, 0.25f)));
                    P("CapR", new Vector3(-1.12f, 0.45f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.5f, 0.2f, 0.5f), Smooth(944), M(new Color(0.85f, 0.68f, 0.25f)));
                    break;
                case (Tribe.Elf, _): // 씨앗 항아리: 둥근 항아리 + 목 + 잎 뚜껑
                    var clay = M(new Color(0.55f, 0.66f, 0.55f));
                    P("Pot", new Vector3(0f, 0.75f, 0f), Vector3.zero, new Vector3(1.5f, 1.4f, 1.5f), Smooth(951), clay);
                    P("Neck", new Vector3(0f, 1.5f, 0f), Vector3.zero, new Vector3(0.8f, 0.45f, 0.8f), Smooth(952), clay);
                    P("LeafA", new Vector3(0.2f, 1.8f, 0f), new Vector3(0f, 0f, -35f), new Vector3(0.25f, 0.6f, 0.1f), Smooth(953), M(new Color(0.35f, 0.62f, 0.3f)));
                    P("LeafB", new Vector3(-0.2f, 1.8f, 0.05f), new Vector3(0f, 0f, 35f), new Vector3(0.25f, 0.55f, 0.1f), Smooth(954), M(new Color(0.35f, 0.62f, 0.3f)));
                    break;
                case (_, 0): // 마을 종: 청동 종 + 테 + 고리
                    var bronze = M(new Color(0.72f, 0.52f, 0.25f));
                    P("Bell", new Vector3(0f, 0.95f, 0f), Vector3.zero, new Vector3(1.4f, 1.6f, 1.4f), Smooth(961), bronze);
                    P("Lip", new Vector3(0f, 0.3f, 0f), Vector3.zero, new Vector3(1.65f, 0.25f, 1.65f), Smooth(962), bronze);
                    P("Loop", new Vector3(0f, 1.85f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.4f, 0.12f, 0.4f), Smooth(963), M(new Color(0.35f, 0.3f, 0.26f)));
                    P("Clapper", new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.3f, 0.3f, 0.3f), Smooth(964), M(new Color(0.3f, 0.28f, 0.26f)));
                    break;
                case (_, 1): // 약초 바구니: 엮은 바구니 + 손잡이 + 풀 더미
                    var wicker = M(new Color(0.66f, 0.5f, 0.28f));
                    P("Basket", new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(1.6f, 0.9f, 1.3f), Lumpy(971), wicker);
                    P("Handle", new Vector3(0f, 1.05f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.12f, 1.5f, 0.12f), Smooth(972), wicker);
                    P("HerbA", new Vector3(0.3f, 0.95f, 0.1f), Vector3.zero, new Vector3(0.6f, 0.4f, 0.5f), Lumpy(973), M(new Color(0.35f, 0.6f, 0.28f)));
                    P("HerbB", new Vector3(-0.3f, 0.9f, -0.1f), Vector3.zero, new Vector3(0.55f, 0.35f, 0.5f), Lumpy(974), M(new Color(0.45f, 0.68f, 0.3f)));
                    P("Flower", new Vector3(0f, 1.05f, 0.25f), Vector3.zero, new Vector3(0.2f, 0.2f, 0.2f), Smooth(975), M(new Color(0.85f, 0.45f, 0.6f)));
                    break;
                default: // 양털 꾸러미: 복슬복슬한 털 뭉치 + 끈
                    var wool = M(new Color(0.95f, 0.93f, 0.88f));
                    P("Wool", new Vector3(0f, 0.75f, 0f), Vector3.zero, new Vector3(1.8f, 1.4f, 1.5f), Lumpy(981), wool);
                    P("WoolTop", new Vector3(0.2f, 1.35f, 0.1f), Vector3.zero, new Vector3(1f, 0.7f, 0.9f), Lumpy(982), wool);
                    P("RopeA", new Vector3(0f, 0.75f, 0f), Vector3.zero, new Vector3(1.85f, 0.12f, 1.55f), Smooth(983), rope);
                    P("RopeB", new Vector3(0f, 0.75f, 0f), new Vector3(0f, 0f, 90f), new Vector3(1.45f, 0.12f, 1.55f), Smooth(984), rope);
                    break;
            }
            return root;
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
