using System;
using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Farm;
using DragonRecipe.Flight;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 둥지 동물 농장. 위쪽 탭 세 개(고기 / 반짝이 / 새싹)로 나눈다.
    /// - 돌보기 탭: 우리(동물 칸) · 우리에서 배우는 것 · 바구니(잡아 온 먹이). 하나를 고르면 정보 카드(이름 · 포만 · 우리 버프 ·
    ///   먹였을 때 버프)와 먹이기 / 우리로 버튼. 고른 먹이를 먹이면 찰 만큼은 둥지 게이지가 미리 비춘다 (PreviewSatiety).
    /// - 조합 탭: 재료 칸 2개 → 결과 칸(아는 조합이면 결과 동물 · 이름 · 버프), 확률 · 시간 · 시작 버튼,
    ///   재료 목록(윗줄 농장 동물 / 아랫줄 바구니 먹이), 진행 중인 조합 칸(눌러서 동물을 넣으면 시간이 준다). 재료를 하나 넣으면 짝이 되는 재료에 반짝임이 붙고 나머지는 흐려진다.
    ///   바구니 먹이는 우리를 거치지 않고 바로 조합 칸으로 들어간다. 아직 만들어 보지 않은 결과는 동그라미 안의 ?로만 보인다.
    /// - 텃밭 탭: 식물(버섯 · 멜론)이 저절로 자라는 칸. 다 자란 칸을 누르면 거둬서 바구니에 넣고, 바로 다시 자란다.
    ///   자라는 중인 칸을 누르면 아래에 우리 동물 + 바구니 먹이가 펼쳐지고, 하나를 넣으면 조합처럼 남은 시간이 줄어든다.
    /// 상자 안의 내용은 실행할 때 직접 만든다 (씬 빌더는 상자와 버튼만 만든다).
    /// </summary>
    public class FarmPanel : MonoBehaviour
    {
        public UIIconSet icons;
        public Font font;
        public Sprite buttonSprite;
        public Button openButton;
        public Button closeButton;
        [Tooltip("열고 닫는 전체 덮개")]
        public GameObject panel;
        [Tooltip("내용이 들어갈 상자 (1300 x 900 기준)")]
        public RectTransform box;
        [Tooltip("농장을 열면 우리를 비추는 둥지 카메라")]
        public NestCamera nestCamera;
        [Tooltip("농장을 열어 둔 동안 감출 둥지 화면 조각 (우리가 가려지지 않게)")]
        public CanvasGroup[] hideWhileOpen;
        [Tooltip("[디버그] 상점이 생기기 전까지 우리를 넓히는 버튼")]
        public Button debugUpgradeButton;
        [Tooltip("끝난 조합을 확인하는 간격 (초)")]
        public float collectInterval = 1f;

        static readonly Color SlotColor = new Color(1f, 1f, 1f, 0.12f);
        static readonly Color SelectedColor = new Color(1f, 0.8f, 0.3f, 0.75f);
        static readonly Color LockedColor = new Color(0f, 0f, 0f, 0.45f);
        static readonly Color ActionColor = new Color(1f, 0.75f, 0.35f, 0.9f);
        static readonly Color BarBack = new Color(0f, 0f, 0f, 0.5f);
        static readonly Color BarFill = new Color(1f, 0.8f, 0.35f);
        static readonly Color SuccessColor = new Color(0.55f, 0.95f, 0.5f, 0.6f);
        static readonly Color FailColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
        static readonly Color GainColor = new Color(0.7f, 1f, 0.6f);
        static readonly Color DimText = new Color(1f, 1f, 1f, 0.7f);
        static readonly Color AreaColor = new Color(1f, 1f, 1f, 0.06f);
        static readonly Color ResultBack = new Color(0f, 0f, 0f, 0.3f);
        static readonly Color MysteryColor = new Color(0f, 0f, 0f, 0.55f);
        static readonly Color ReadyDot = new Color(0.6f, 0.85f, 0.35f);
        static readonly Color SoilColor = new Color(0.36f, 0.24f, 0.15f, 0.95f);

        public enum Tab { Care, Combine, Garden }

        /// <summary>고른 것 하나: 우리 동물(uid) 또는 바구니 먹이(종류 + 희귀)</summary>
        struct Pick
        {
            public string uid;
            public string foodId;
            public bool rare;
            public bool Basket => uid == null;
            public bool SameStack(string id, bool r) => Basket && foodId == id && rare == r;
        }

        // 공통
        IconFlow _header;
        IconFlow _buffs;
        Button _tabCare;
        Button _tabCombine;
        Button _tabGarden;
        Image _tabDot;
        Image _gardenDot;
        Button _potionButton;
        Text _potionCount;
        RectTransform _resultPop;

        // 돌보기 탭
        RectTransform _careRoot;
        RectTransform _pen;
        IconFlow _lessons;
        RectTransform _preview;
        IconFlow _info;
        Button _feedButton;
        Button _moveButton;
        Button _releaseButton;
        /// <summary>방출 버튼을 한 번 눌러 둔 대상 (다시 누르면 놓아준다). 고른 것이 바뀌거나 시간이 지나면 풀린다</summary>
        string _releaseArmed;
        float _releaseArmedUntil;
        const float ReleaseArmTime = 3f;
        static readonly Color ReleaseColor = new Color(0.85f, 0.85f, 0.85f, 0.75f);
        static readonly Color ReleaseArmedColor = new Color(1f, 0.35f, 0.3f, 0.95f);
        Image _moveIcon;
        Text _storageCount;
        RectTransform _storage;

        // 조합 탭
        RectTransform _comboRoot;
        RectTransform _slotA;
        RectTransform _slotB;
        RectTransform _result;
        IconFlow _comboInfo;
        Button _startButton;
        Button _boostButton;
        CanvasGroup _slotGroup;
        RectTransform _penLane;
        RectTransform _basketLane;
        Text _penLaneCount;
        Text _basketLaneCount;
        RectTransform _jobs;

        // 텃밭 탭
        RectTransform _gardenRoot;
        RectTransform _plots;
        /// <summary>고른 칸에 심을 식물 (지금 자라는 식물이 밝게)</summary>
        RectTransform _gardenSeeds;
        IconFlow _gardenInfo;
        Button _gardenBoostButton;
        RectTransform _gardenMats;
        // 시간을 줄일 텃밭 칸 (-1 = 없음) · 넣을 동물 · 줄어들 시간
        int _plotPick = -1;
        readonly List<Pick> _gardenFeed = new List<Pick>();
        float _gardenBoostMinutes;
        readonly List<(RectTransform plant, Image image, Sprite grown, Image fill, Image ghost, Text time, int index)> _plotViews
            = new List<(RectTransform, Image, Sprite, Image, Image, Text, int)>();

        Tab _tab = Tab.Care;
        readonly List<Pick> _carePick = new List<Pick>();
        readonly List<Pick> _slots = new List<Pick>();
        readonly List<RectTransform> _pairBadges = new List<RectTransform>();
        readonly List<(Image fill, Image ghost, Text time, CombineJob job)> _jobViews = new List<(Image, Image, Text, CombineJob)>();
        // 시간을 줄일 조합 (null = 재료 칸에 넣기) · 그 조합에 넣을 동물 · 줄어들 시간
        CombineJob _boostJob;
        readonly List<Pick> _boostPick = new List<Pick>();
        float _boostMinutes;
        string _key;
        float _nextCollect;
        float _popUntil;
        bool _built;
        // 고른 먹이를 먹이면 들어갈 포만도 (둥지 게이지 미리보기)
        float _previewSatiety;
        bool _slotBusy;

        static Sprite _circle;

        void Awake()
        {
            if (openButton) openButton.onClick.AddListener(Open);
            if (closeButton) closeButton.onClick.AddListener(Close);
            if (debugUpgradeButton) debugUpgradeButton.onClick.AddListener(() => DragonCare.UpgradePen());
            if (panel) panel.SetActive(false);
            DragonCare.CombinesCollected += OnCollected;
        }

        void OnDestroy()
        {
            DragonCare.CombinesCollected -= OnCollected;
        }

        public bool IsOpen => panel && panel.activeSelf;
        public Tab CurrentTab => _tab;

        public void Open()
        {
            if (!panel) return;
            panel.SetActive(true);
            _carePick.Clear();
            _slots.Clear();
            ClearBoost();
            ClearGardenBoost();
            _key = null;
            SetNestView(farm: true);
        }

        public void Close()
        {
            if (panel) panel.SetActive(false);
            SetNestView(farm: false);
        }

        public void ShowTab(Tab tab)
        {
            _tab = tab;
            _key = null;
        }

        void SetNestView(bool farm)
        {
            if (nestCamera) nestCamera.ShowFarm(farm);
            if (hideWhileOpen == null) return;
            foreach (var g in hideWhileOpen)
            {
                if (!g) continue;
                g.alpha = farm ? 0f : 1f;
                g.blocksRaycasts = !farm;
                g.interactable = !farm;
            }
        }

        void Update()
        {
            if (!DragonCare.IsLoaded || DragonCare.FarmSettings == null) return;

            // 둥지에 있는 동안은 닫혀 있어도 끝난 조합을 거둔다
            if (Time.unscaledTime >= _nextCollect)
            {
                _nextCollect = Time.unscaledTime + collectInterval;
                DragonCare.CollectCombines();
                DragonCare.TendGarden();
            }

            AnimateOpenButton();
            if (!IsOpen || !box || !icons) return;
            if (!_built) Build();

            var f = DragonCare.Farm;
            Validate(_carePick, f);
            Validate(_slots, f);
            if (_boostJob != null && (!f.jobs.Contains(_boostJob) || _boostJob.IsReady(DragonCare.Clock()))) ClearBoost();
            Validate(_boostPick, f);
            if (_boostPick.Count > 1) _boostPick.RemoveRange(1, _boostPick.Count - 1);
            // 고른 텃밭 칸이 다 자랐거나 사라졌으면 시간 줄이기를 푼다
            if (_plotPick >= 0 && (!GardenLogic.Active(f, DragonCare.FarmSettings, _plotPick) || f.garden[_plotPick].IsReady(DragonCare.Clock())))
                ClearGardenBoost();
            Validate(_gardenFeed, f);
            if (_gardenFeed.Count > 1) _gardenFeed.RemoveRange(1, _gardenFeed.Count - 1);
            string key = Key(f);
            if (key != _key)
            {
                _key = key;
                Rebuild(f);
            }
            UpdateJobs();
            UpdatePlots();
            // 조합 짝 반짝임이 숨 쉬듯 커졌다 작아진다
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.12f;
            foreach (var b in _pairBadges) if (b) b.localScale = Vector3.one * pulse;
            if (_tabDot) _tabDot.gameObject.SetActive(_tab != Tab.Combine && (AnyJobReady() || Time.unscaledTime < _popUntil));
            if (_gardenDot) _gardenDot.gameObject.SetActive(_tab != Tab.Garden && GardenReady());
            if (_resultPop) _resultPop.gameObject.SetActive(Time.unscaledTime < _popUntil);
        }

        bool AnyJobReady()
        {
            var now = DragonCare.Clock();
            foreach (var j in DragonCare.Farm.jobs) if (j.IsReady(now)) return true;
            return false;
        }

        bool GardenReady() => GardenLogic.AnyReady(DragonCare.Farm, DragonCare.FarmSettings, DragonCare.Clock());

        /// <summary>조합이 끝나 거둘 게 있거나 막 거뒀으면 농장 버튼이 통통 튄다 (다 자란 텃밭도)</summary>
        void AnimateOpenButton()
        {
            if (!openButton) return;
            var f = DragonCare.Farm;
            // 다쳤는데 치료약이 있어도 튄다
            bool heal = DragonCare.State.injured && f.potions > 0;
            bool bounce = !IsOpen && (AnyJobReady() || heal || GardenReady() || Time.unscaledTime < _popUntil);
            float s = bounce ? 1f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) * 0.12f : 1f;
            openButton.transform.localScale = Vector3.one * s;
        }

        /// <summary>먹였거나 조합에 쓴 것처럼 사라진 선택을 푼다</summary>
        static void Validate(List<Pick> picks, FarmState f)
        {
            var storage = DragonCare.State.storage;
            for (int i = picks.Count - 1; i >= 0; i--)
            {
                var p = picks[i];
                if (!p.Basket)
                {
                    if (FarmLogic.Find(f, p.uid) == null) picks.RemoveAt(i);
                    continue;
                }
                if (PicksOf(picks, p.foodId, p.rare) > StackCount(p.foodId, p.rare)) picks.RemoveAt(i);
            }
        }

        string Key(FarmState f)
        {
            var s = DragonCare.State;
            string k = $"{_tab}|{f.animals.Count}|{f.jobs.Count}|{f.penUpgradeLevel}|{s.storage.Count}|{CareLogic.HasRoom(s, DragonCare.Config.care)}|{f.potions}|{s.injured}|{f.recipes.Count}|";
            foreach (var a in f.animals) k += a.uid[0];
            foreach (var b in f.buffs) k += $"{b.sourceId}{b.flightsLeft}";
            foreach (var x in s.storage) k += x.id[0];
            foreach (var p in _carePick) k += $"|c{p.uid}{p.foodId}{p.rare}{ReleaseArmedFor(p)}";
            foreach (var p in _slots) k += $"|s{p.uid}{p.foodId}{p.rare}";
            k += $"|j{f.jobs.IndexOf(_boostJob)}";
            foreach (var p in _boostPick) k += $"|b{p.uid}{p.foodId}{p.rare}";
            // 텃밭: 칸 수 · 다 자란 칸 · 바구니 자리 · 고른 칸과 넣을 것
            var now = DragonCare.Clock();
            k += $"|g{GardenLogic.PlotCount(f, DragonCare.FarmSettings)}{DragonCare.StorageHasRoom}{_plotPick}";
            foreach (var p in f.garden) k += p != null && p.IsReady(now) ? "1" : "0";
            foreach (var p in _gardenFeed) k += $"|f{p.uid}{p.foodId}{p.rare}";
            return k;
        }

        // ───────────── 만들기 ─────────────

        void Build()
        {
            _built = true;

            // 탭: 고기(돌보기) / 반짝이(조합). 조합이 끝났으면 반짝이 탭에 초록 점
            _tabCare = ActionButton("TabCare", box, new Vector2(40, -24), new Vector2(92, 68), icons.meat, () => ShowTab(Tab.Care));
            _tabCombine = ActionButton("TabCombine", box, new Vector2(144, -24), new Vector2(92, 68), icons.sparkle, () => ShowTab(Tab.Combine));
            _tabDot = TabDot(_tabCombine);
            // 텃밭 탭: 다 자란 칸이 있으면 초록 점
            _tabGarden = ActionButton("TabGarden", box, new Vector2(248, -24), new Vector2(92, 68), icons.sprout ? icons.sprout : icons.leaf, () => ShowTab(Tab.Garden));
            _gardenDot = TabDot(_tabGarden);

            _header = Flow("Header", box, new Vector2(360, -30), new Vector2(180, 60), TextAnchor.MiddleLeft, 48f);
            _header.fontSize = 34;
            _buffs = Flow("Buffs", box, new Vector2(700, -30), new Vector2(460, 80), TextAnchor.UpperRight, 52f);

            // 치료약: 만들어 둔 개수, 다쳤을 때 누르면 먹인다
            _potionButton = ActionButton("Potion", box, new Vector2(540, -20), new Vector2(150, 100), icons.potion ? icons.potion : icons.bandage,
                () => DragonCare.UsePotion());
            _potionCount = MakeText(_potionButton.transform, "Count", new Vector2(0, 0), new Vector2(146, 96), 32, TextAnchor.LowerRight);

            BuildCare();
            BuildCombine();
            BuildGarden();

            _resultPop = Rect("ResultPop", box, new Vector2(840, -40), new Vector2(160, 80));
            _resultPop.gameObject.SetActive(false);
        }

        Image TabDot(Button tab)
        {
            var dot = Rect("Dot", tab.transform, new Vector2(70, 6), new Vector2(26, 26));
            var img = dot.gameObject.AddComponent<Image>();
            img.sprite = Circle();
            img.color = ReadyDot;
            img.raycastTarget = false;
            return img;
        }

        RectTransform TabRoot(string name)
        {
            var rt = Rect(name, box, Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        void BuildCare()
        {
            _careRoot = TabRoot("CareTab");
            _pen = Grid("Pen", _careRoot, new Vector2(40, -130), new Vector2(760, 360), 112f, 6);
            // 지금 우리에서 배우고 있는 것
            _lessons = Flow("Lessons", _careRoot, new Vector2(40, -500), new Vector2(760, 50), TextAnchor.MiddleLeft, 40f);

            _preview = Rect("Preview", _careRoot, new Vector2(840, -118), new Vector2(420, 96));
            var h = _preview.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            h.spacing = 8f;

            // 고른 것의 정보: 이름 · 포만 · 우리 버프 · 먹였을 때 버프
            _info = Flow("Info", _careRoot, new Vector2(840, -222), new Vector2(430, 200), TextAnchor.UpperLeft, 30f);
            _info.fontSize = 26;
            _info.rowSpacing = 2f;
            _info.itemSpacing = 6f;

            _feedButton = ActionButton("Feed", _careRoot, new Vector2(840, -444), new Vector2(130, 100), icons.meat, OnFeed);
            _moveButton = ActionButton("ToPen", _careRoot, new Vector2(980, -444), new Vector2(130, 100), icons.fence ? icons.fence : icons.arrowRight, OnMove);
            _moveIcon = _moveButton.transform.Find("Icon").GetComponent<Image>();
            // 방출: 한 번 누르면 붉게 바뀌고, 다시 눌러야 놓아준다 (잘못 눌러 잃지 않게)
            _releaseButton = ActionButton("Release", _careRoot, new Vector2(1120, -444), new Vector2(130, 100), icons.trash ? icons.trash : icons.no, OnRelease);

            // 바구니: 잡아 온 먹이. 골라서 바로 먹이거나 우리로 옮긴다
            var basket = Rect("StorageIcon", _careRoot, new Vector2(40, -575), new Vector2(110, 110));
            FarmIcons.Layer(basket, icons.basket, new Vector2(0.1f, 0.25f), new Vector2(0.9f, 1f), Color.white);
            _storageCount = MakeText(basket, "Count", Vector2.zero, new Vector2(110, 40), 28, TextAnchor.MiddleCenter);
            ((RectTransform)_storageCount.transform).anchoredPosition = new Vector2(0, -72);
            _storage = Grid("Storage", _careRoot, new Vector2(170, -570), new Vector2(1100, 300), 96f, 10);
            _storage.GetComponent<GridLayoutGroup>().spacing = new Vector2(10, 10);
        }

        void BuildCombine()
        {
            _comboRoot = TabRoot("ComboTab");

            // 재료 칸 2개 → 결과 칸
            var area = Rect("SlotArea", _comboRoot, new Vector2(40, -120), new Vector2(1220, 190));
            _slotGroup = area.gameObject.AddComponent<CanvasGroup>();
            var areaImg = area.gameObject.AddComponent<Image>();
            areaImg.sprite = buttonSprite;
            areaImg.type = Image.Type.Sliced;
            areaImg.color = AreaColor;
            _slotA = SlotFrame("SlotA", new Vector2(100, -145), () => RemoveSlot(0));
            Icon(_comboRoot, "Plus", new Vector2(262, -192), 50f, icons.sparkle, new Color(1f, 1f, 1f, 0.35f));
            _slotB = SlotFrame("SlotB", new Vector2(330, -145), () => RemoveSlot(1));
            Icon(_comboRoot, "Arrow", new Vector2(492, -192), 50f, icons.arrowRight, new Color(1f, 1f, 1f, 0.5f));
            _result = Rect("Result", _comboRoot, new Vector2(580, -145), new Vector2(140, 140));
            var rb = _result.gameObject.AddComponent<Image>();
            rb.sprite = buttonSprite;
            rb.type = Image.Type.Sliced;
            rb.color = ResultBack;

            // 확률 · 시간 / 시작
            // 결과 칸 오른쪽: 아는 조합이면 이름 · 먹였을 때 버프, 그리고 확률 · 시간
            _comboInfo = Flow("ComboInfo", _comboRoot, new Vector2(750, -132), new Vector2(330, 170), TextAnchor.MiddleLeft, 34f);
            _comboInfo.fontSize = 28;
            _comboInfo.rowSpacing = 2f;
            _startButton = ActionButton("Start", _comboRoot, new Vector2(1095, -170), new Vector2(150, 96), icons.sparkle, OnStart);
            // 진행 중인 조합을 고르면 시작 버튼 자리에 시간 줄이기 버튼
            _boostButton = ActionButton("Boost", _comboRoot, new Vector2(1095, -170), new Vector2(150, 96), icons.clock, OnBoost);

            // 재료 목록: 윗줄 농장(우리) 동물, 아랫줄 바구니 먹이
            _penLane = Lane("PenLane", -330, 92f, icons.fence ? icons.fence : icons.dragon, out _penLaneCount);
            var line = Rect("LaneLine", _comboRoot, new Vector2(40, -434), new Vector2(1220, 2));
            line.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.15f);
            _basketLane = Lane("BasketLane", -446, 184f, icons.basket, out _basketLaneCount);

            // 진행 중인 조합 칸
            _jobs = Rect("Jobs", _comboRoot, new Vector2(40, -756), new Vector2(1220, 124));
            var jh = _jobs.gameObject.AddComponent<HorizontalLayoutGroup>();
            jh.childAlignment = TextAnchor.MiddleLeft;
            jh.childControlWidth = jh.childControlHeight = true;
            jh.childForceExpandWidth = jh.childForceExpandHeight = false;
            jh.spacing = 20f;

        }

        /// <summary>재료 줄 하나: 왼쪽에 아이콘 + 칸 수, 오른쪽에 재료 칸</summary>
        RectTransform Lane(string name, float y, float height, Sprite icon, out Text count)
        {
            var tag = Rect(name + "Tag", _comboRoot, new Vector2(40, y), new Vector2(76, 84));
            FarmIcons.Layer(tag, icon, new Vector2(0.15f, 0.4f), new Vector2(0.85f, 1f), DimText);
            count = MakeText(tag, "Count", new Vector2(0, -56), new Vector2(76, 28), 22, TextAnchor.MiddleCenter);
            count.color = DimText;
            var grid = Grid(name, _comboRoot, new Vector2(124, y), new Vector2(1136, height), 84f, 12);
            grid.GetComponent<GridLayoutGroup>().spacing = new Vector2(8, 8);
            return grid;
        }

        void BuildGarden()
        {
            _gardenRoot = TabRoot("GardenTab");

            // 텃밭 칸들 (가로로)
            _plots = Rect("Plots", _gardenRoot, new Vector2(40, -120), new Vector2(1220, 300));
            var h = _plots.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.UpperLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            h.spacing = 20f;

            // 자라는 중인 칸을 골랐을 때: 심을 식물 · 줄어드는 시간 · 넣기 버튼 · 넣을 수 있는 것
            _gardenSeeds = Rect("GardenSeeds", _gardenRoot, new Vector2(40, -440), new Vector2(660, 90));
            var seeds = _gardenSeeds.gameObject.AddComponent<HorizontalLayoutGroup>();
            seeds.childAlignment = TextAnchor.MiddleLeft;
            seeds.childControlWidth = seeds.childControlHeight = true;
            seeds.childForceExpandWidth = seeds.childForceExpandHeight = false;
            seeds.spacing = 8f;
            _gardenInfo = Flow("GardenInfo", _gardenRoot, new Vector2(720, -450), new Vector2(250, 80), TextAnchor.MiddleLeft, 40f);
            _gardenInfo.fontSize = 32;
            _gardenBoostButton = ActionButton("GardenBoost", _gardenRoot, new Vector2(980, -440), new Vector2(280, 90), icons.clock, OnGardenBoost);
            _gardenMats = Grid("GardenMaterials", _gardenRoot, new Vector2(40, -560), new Vector2(1220, 320), 84f, 13);
            _gardenMats.GetComponent<GridLayoutGroup>().spacing = new Vector2(8, 8);
        }

        RectTransform SlotFrame(string name, Vector2 pos, Action onClick)
        {
            var rt = Rect(name, _comboRoot, pos, new Vector2(140, 140));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = buttonSprite;
            img.type = Image.Type.Sliced;
            img.color = SlotColor;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                onClick();
                _key = null;
            });
            return rt;
        }

        void Rebuild(FarmState f)
        {
            var settings = DragonCare.FarmSettings;
            var s = DragonCare.State;
            bool care = _tab == Tab.Care;
            bool combo = _tab == Tab.Combine;
            bool garden = _tab == Tab.Garden;
            _careRoot.gameObject.SetActive(care);
            _comboRoot.gameObject.SetActive(combo);
            _gardenRoot.gameObject.SetActive(garden);
            TabLook(_tabCare, care);
            TabLook(_tabCombine, combo);
            TabLook(_tabGarden, garden);

            _header.Clear();
            int slots = settings.combineSlots + f.bonusCombineSlots;
            if (care) _header.AddRow().Icon(icons.fence ? icons.fence : icons.basket, 1f).Text($"{f.animals.Count}/{FarmLogic.PenCapacity(f, settings)}");
            else if (combo) _header.AddRow().Icon(icons.sparkle, 1f).Text($"{f.jobs.Count}/{slots}");
            else _header.AddRow().Icon(icons.basket, 1f).Text($"{s.storage.Count}/{DragonCare.Care.storageCapacity}"); // 거두면 바구니로

            _buffs.Clear();
            if (f.buffs.Count > 0)
            {
                var row = _buffs.AddRow();
                foreach (var b in f.buffs) row = FarmIcons.Buff(row, icons, b, 0.8f);
            }
            RebuildPotion(f, s);

            _pairBadges.Clear();
            _previewSatiety = 0f;
            _slotBusy = false;
            _plotViews.Clear();
            if (care) RebuildCare(f, s, settings);
            else if (combo) RebuildCombine(f, settings);
            else RebuildGarden(f, settings);
        }

        void TabLook(Button b, bool on)
        {
            var img = b.targetGraphic as Image;
            if (img) img.color = on ? ActionColor : SlotColor;
            SetIconAlpha(b, true);
        }

        // ───────────── 돌보기 탭 ─────────────

        void RebuildCare(FarmState f, DragonState s, FarmSettings settings)
        {
            int cap = FarmLogic.PenCapacity(f, settings);
            int maxCap = settings.PenCapacity(settings.penUpgrades.Count);

            // 우리에서 배우는 것: 아이콘만 (같은 종은 한 번만)
            _lessons.Clear();
            var lesson = PenLessons.Buff(f, DragonCare.CombineTable);
            if (lesson.effects.Count > 0)
            {
                var lr = _lessons.AddRow().Icon(icons.dragon ? icons.dragon : icons.fence, 0.9f).Gap(8f);
                foreach (var e in lesson.effects) lr.Icon(FarmIcons.Buff(icons, e.stat), 0.85f, FarmIcons.BuffTint);
            }

            ClearChildren(_pen);
            for (int i = 0; i < maxCap; i++)
            {
                if (i < f.animals.Count)
                {
                    var a = f.animals[i];
                    bool picked = _carePick.Exists(p => p.uid == a.uid);
                    var btn = SlotButton(_pen, picked ? SelectedColor : SlotColor, out var rt);
                    FarmIcons.Draw(rt, icons, a);
                    LessonBadge(rt, a, dim: false);
                    if (picked) rt.localScale = Vector3.one * 1.06f;
                    string uid = a.uid;
                    btn.onClick.AddListener(() =>
                    {
                        bool same = _carePick.Count == 1 && _carePick[0].uid == uid;
                        _carePick.Clear();
                        if (!same) _carePick.Add(new Pick { uid = uid });
                        _key = null;
                    });
                }
                else EmptySlot(_pen, locked: i >= cap);
            }

            ClearChildren(_storage);
            _storageCount.text = $"{s.storage.Count}/{DragonCare.Care.storageCapacity}";
            foreach (var (food, count) in Stacks(s))
            {
                bool picked = _carePick.Count == 1 && _carePick[0].SameStack(food.id, food.rare);
                var btn = SlotButton(_storage, picked ? SelectedColor : SlotColor, out var rt);
                var a = FarmLogic.FromStorage(food.id, food.trait, food.satiety, food.rare, food.hybrid);
                FarmIcons.Draw(rt, icons, a);
                LessonBadge(rt, a, dim: true); // 우리에 넣으면 배울 것 (흐리게)
                if (count > 1) Count(rt, $"x{count}");
                if (picked) rt.localScale = Vector3.one * 1.06f;
                string id = food.id;
                bool rare = food.rare;
                btn.onClick.AddListener(() =>
                {
                    _carePick.Clear();
                    if (!picked) _carePick.Add(new Pick { foodId = id, rare = rare });
                    _key = null;
                });
            }

            // 고른 것: 정보 카드 + 먹이기 / 우리로
            ClearChildren(_preview);
            _info.Clear();
            bool room = CareLogic.HasRoom(s, DragonCare.Config.care);
            bool one = _carePick.Count == 1;
            _feedButton.interactable = one && room;
            // 바구니 먹이 → 우리로 / 우리 동물 → 바구니로
            bool fromPen = one && !_carePick[0].Basket;
            _moveIcon.sprite = fromPen ? icons.basket : icons.fence ? icons.fence : icons.arrowRight;
            _moveButton.interactable = one && (fromPen
                ? DragonCare.StorageHasRoom
                : FarmLogic.HasPenRoom(f, settings));
            if (one)
            {
                var a = PickAnimal(_carePick, 0);
                if (a != null) FarmIcons.Draw(Cell(_preview, 96f), icons, a);
                AnimalInfo(_info, a);
                if (a != null && room) _previewSatiety = a.satiety;
            }
            SetIconAlpha(_feedButton, _feedButton.interactable);
            SetIconAlpha(_moveButton, _moveButton.interactable);
            _releaseButton.interactable = one;
            SetIconAlpha(_releaseButton, one);
            bool armed = one && ReleaseArmedFor(_carePick[0]);
            if (!armed) _releaseArmed = null;
            _releaseButton.targetGraphic.color = armed ? ReleaseArmedColor : ReleaseColor;
            _releaseButton.transform.localScale = Vector3.one * (armed ? 1.08f : 1f);
        }

        /// <summary>동물 하나의 정보: 이름 · 포만 · 우리에 둘 때 버프 · 먹였을 때 버프</summary>
        void AnimalInfo(IconFlow flow, FarmAnimal a)
        {
            if (a == null) return;
            var hybrid = a.hybrid && DragonCare.CombineTable ? DragonCare.CombineTable.Hybrid(a.id) : null;
            var food = a.hybrid ? null : DragonCare.FindFood(a.id);
            string name = hybrid ? hybrid.displayName : food ? food.displayName : a.id;

            var title = flow.AddRow();
            if (a.rare) title.Icon(icons.star ? icons.star : icons.sparkle, 0.7f);
            title.Text(name);

            var feed = flow.AddRow().Icon(icons.meat, 0.8f).Text($"+{a.satiety:0}");
            if (hybrid != null)
                foreach (var t in hybrid.traits) feed.Icon(icons.Trait(t.trait), 0.7f);
            else
                feed.Icon(icons.Trait(a.trait), 0.7f);

            // 우리에 있는 동안 배우는 것
            var fx = PenLessons.Of(a, DragonCare.CombineTable);
            if (fx.Count > 0)
            {
                var row = flow.AddRow().Icon(icons.fence ? icons.fence : icons.dragon, 0.8f);
                foreach (var e in fx) row.Icon(FarmIcons.Buff(icons, e.stat), 0.7f, FarmIcons.BuffTint).Text(FarmIcons.BuffText(e), FarmIcons.BuffTint);
            }
            if (hybrid != null) HybridInfo(flow, hybrid);
        }

        /// <summary>조합 동물을 먹였을 때 붙는 버프 (또는 치료)</summary>
        void HybridInfo(IconFlow flow, HybridAnimalData h)
        {
            if (h.healsInjury)
            {
                flow.AddRow().Icon(icons.meat, 0.8f).Icon(icons.bandage, 0.7f).Text("부상 치료", GainColor);
                return;
            }
            if (h.buffs == null || h.buffs.Count == 0) return;
            var row = flow.AddRow().Icon(icons.meat, 0.8f);
            foreach (var e in h.buffs) row.Icon(FarmIcons.Buff(icons, e.stat), 0.7f, GainColor).Text(FarmIcons.BuffText(e), GainColor);
            row.Text($"· 비행 {h.buffFlights}회", DimText);
        }

        void RebuildPotion(FarmState f, DragonState s)
        {
            _potionButton.gameObject.SetActive(f.potions > 0);
            _potionButton.interactable = f.potions > 0 && s.injured;
            SetIconAlpha(_potionButton, _potionButton.interactable);
            _potionCount.text = $"x{f.potions} ";
        }

        // ───────────── 조합 탭 ─────────────

        void RebuildCombine(FarmState f, FarmSettings settings)
        {
            var table = DragonCare.CombineTable;
            var a = PickAnimal(_slots, 0);
            var b = PickAnimal(_slots, 1);

            // 재료 칸
            ClearChildren(_slotA);
            ClearChildren(_slotB);
            ClearChildren(_result);
            if (a != null) FarmIcons.Draw(Fill(_slotA, 0.08f), icons, a);
            if (b != null) FarmIcons.Draw(Fill(_slotB, 0.08f), icons, b);

            // 결과 · 확률 · 시간
            _comboInfo.Clear();
            _startButton.interactable = false;
            if (a != null && b != null)
            {
                var block = FarmLogic.CanCombine(f, settings, table, a, b, out var recipe);
                if (recipe != null)
                {
                    bool known = f.Discovered(recipe.id);
                    if (known && recipe.result) FarmIcons.DrawHybrid(Fill(_result, 0.08f), icons, recipe.result, FarmLogic.MainTrait(recipe.result), null);
                    else Mystery(Fill(_result, 0.1f));
                    if (known && recipe.result)
                    {
                        _comboInfo.AddRow().Text(recipe.result.displayName);
                        if (recipe.result.healsInjury)
                            _comboInfo.AddRow().Icon(icons.potion ? icons.potion : icons.bandage, 0.7f, FarmIcons.BuffTint);
                        foreach (var e in recipe.result.buffs)
                            _comboInfo.AddRow().Icon(FarmIcons.Buff(icons, e.stat), 0.7f, FarmIcons.BuffTint)
                                .Text(FarmIcons.BuffText(e), FarmIcons.BuffTint);
                    }
                    var row = _comboInfo.AddRow()
                        .Icon(icons.check, 0.8f).Text($"{FarmLogic.SuccessChance(f, table, a, b) * 100f:0}%").Gap(24f)
                        .Icon(icons.clock, 0.8f).Text(FormatMinutes(FarmLogic.CombineMinutes(recipe, DragonCare.CombineTimeScale)));
                    _slotBusy = block == CombineBlock.NoSlot;
                    if (_slotBusy) row.Gap(18f).Icon(icons.no, 0.8f);
                    _startButton.interactable = block == CombineBlock.None;
                }
                else
                {
                    FarmIcons.Layer(Fill(_result, 0.2f), icons.no, Vector2.zero, Vector2.one, Color.white);
                }
            }
            SetIconAlpha(_startButton, _startButton.interactable);

            // 진행 중인 조합을 골랐으면: 재료 칸은 흐리게, 넣을 동물과 줄어드는 시간
            bool boosting = _boostJob != null;
            Dim(_slotA, boosting);
            Dim(_slotB, boosting);
            Dim(_result, boosting);
            if (_slotGroup) _slotGroup.alpha = boosting ? 0.3f : 1f;
            _startButton.gameObject.SetActive(!boosting);
            _boostButton.gameObject.SetActive(boosting);
            _boostMinutes = 0f;
            if (boosting)
            {
                _comboInfo.Clear();
                var feed = PickAnimal(_boostPick, 0);
                _boostMinutes = feed != null ? settings.BoostMinutes(feed) : 0f;
                var row = _comboInfo.AddRow().Icon(icons.clock, 0.8f);
                if (feed != null) row.Text($"-{FormatMinutes(_boostMinutes)}", GainColor);
                _boostButton.interactable = feed != null && _boostMinutes > 0f;
                SetIconAlpha(_boostButton, _boostButton.interactable);
            }

            // 재료 목록: 하나만 넣었으면 짝이 되는 재료에 반짝임, 나머지는 흐리게.
            // 조합 시간을 줄일 때는 동물마다 줄어드는 시간
            var partner = _slots.Count == 1 && !boosting ? a : null;
            var picks = boosting ? _boostPick : _slots;
            ClearChildren(_penLane);
            ClearChildren(_basketLane);
            _penLaneCount.text = $"{f.animals.Count}/{FarmLogic.PenCapacity(f, settings)}";
            _basketLaneCount.text = $"{DragonCare.State.storage.Count}/{DragonCare.Care.storageCapacity}";
            foreach (var animal in f.animals)
            {
                bool used = picks.Exists(p => p.uid == animal.uid);
                var btn = SlotButton(_penLane, used ? SelectedColor : SlotColor, out var rt);
                FarmIcons.Draw(rt, icons, animal);
                LessonBadge(rt, animal, dim: false);
                MaterialHint(rt, partner, animal, used);
                if (boosting) BoostLabel(rt, settings.BoostMinutes(animal));
                string uid = animal.uid;
                btn.onClick.AddListener(() =>
                {
                    if (_boostJob != null)
                    {
                        bool same = _boostPick.Count == 1 && _boostPick[0].uid == uid;
                        _boostPick.Clear();
                        if (!same) _boostPick.Add(new Pick { uid = uid });
                    }
                    else
                    {
                        int at = _slots.FindIndex(p => p.uid == uid);
                        if (at >= 0) _slots.RemoveAt(at);
                        else AddSlot(new Pick { uid = uid });
                    }
                    _key = null;
                });
            }
            foreach (var (food, count) in Stacks(DragonCare.State))
            {
                int used = PicksOf(picks, food.id, food.rare);
                var btn = SlotButton(_basketLane, used > 0 ? SelectedColor : SlotColor, out var rt);
                var animal = FarmLogic.FromStorage(food.id, food.trait, food.satiety, food.rare, food.hybrid);
                FarmIcons.Draw(rt, icons, animal);
                if (count > 1 || used > 0) Count(rt, used > 0 ? $"{used}/{count}" : $"x{count}");
                MaterialHint(rt, partner, animal, used >= count);
                if (boosting) BoostLabel(rt, settings.BoostMinutes(animal));
                string id = food.id;
                bool rare = food.rare;
                int have = count;
                btn.onClick.AddListener(() =>
                {
                    if (_boostJob != null)
                    {
                        bool same = _boostPick.Count == 1 && _boostPick[0].SameStack(id, rare);
                        _boostPick.Clear();
                        if (!same) _boostPick.Add(new Pick { foodId = id, rare = rare });
                        _key = null;
                        return;
                    }
                    int n = PicksOf(_slots, id, rare);
                    if (n > 0 && (n >= have || _slots.Count >= 2)) _slots.RemoveAll(p => p.SameStack(id, rare));
                    else AddSlot(new Pick { foodId = id, rare = rare });
                    _key = null;
                });
            }

            RebuildJobs(f, settings);
        }

        /// <summary>재료 칸에 넣는다. 둘 다 차 있으면 두 번째를 바꾼다</summary>
        void AddSlot(Pick p)
        {
            if (_slots.Count >= 2) _slots.RemoveAt(1);
            _slots.Add(p);
        }

        void RemoveSlot(int i)
        {
            if (i < _slots.Count) _slots.RemoveAt(i);
        }

        /// <summary>재료 하나를 넣은 뒤: 짝이 되면 반짝임, 아니면 흐리게</summary>
        void MaterialHint(RectTransform cell, FarmAnimal partner, FarmAnimal candidate, bool used)
        {
            if (partner == null || used) return;
            if (CanPair(partner, candidate)) PartnerBadge(cell);
            else cell.gameObject.AddComponent<CanvasGroup>().alpha = 0.35f;
        }

        void RebuildJobs(FarmState f, FarmSettings settings)
        {
            ClearChildren(_jobs);
            _jobViews.Clear();
            int count = settings.combineSlots + f.bonusCombineSlots;
            // 조합 칸이 늘면 (업그레이드) 한 줄에 다 들어가게 좁힌다. 좁으면 재료 아이콘을 작게, 게이지는 아래로
            float width = Mathf.Min(590f, (1220f - 20f * (count - 1)) / Mathf.Max(1, count));
            bool narrow = width < 560f;
            float icon = narrow ? 62f : 90f;
            for (int i = 0; i < count; i++)
            {
                var slot = Rect($"Job_{i}", _jobs, Vector2.zero, new Vector2(width, 124));
                var le = slot.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = width;
                le.preferredHeight = 124;
                var bg = slot.gameObject.AddComponent<Image>();
                bg.sprite = buttonSprite;
                bg.type = Image.Type.Sliced;
                bg.color = SlotColor;

                if (i >= f.jobs.Count)
                {
                    var empty = Rect("Empty", slot, new Vector2(20, -17), new Vector2(icon, icon));
                    FarmIcons.Layer(empty, icons.sparkle, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.2f));
                    continue;
                }

                var job = f.jobs[i];
                // 진행 중인 조합을 누르면 동물을 넣어 시간을 줄일 수 있다 (다시 누르면 해제)
                if (job == _boostJob)
                {
                    bg.color = SelectedColor;
                    slot.localScale = Vector3.one * 1.03f;
                }
                if (!job.IsReady(DragonCare.Clock()))
                {
                    var jb = slot.gameObject.AddComponent<Button>();
                    jb.targetGraphic = bg;
                    var picked = job;
                    jb.onClick.AddListener(() =>
                    {
                        bool off = _boostJob == picked;
                        ClearBoost();
                        if (!off) _boostJob = picked;
                        _key = null;
                    });
                }
                FarmIcons.Draw(Rect("A", slot, new Vector2(14, narrow ? -8 : -17), new Vector2(icon, icon)), icons, job.inputA);
                FarmIcons.Draw(Rect("B", slot, new Vector2(14 + icon, narrow ? -8 : -17), new Vector2(icon, icon)), icons, job.inputB);

                var barBg = narrow
                    ? Rect("Bar", slot, new Vector2(14, -84), new Vector2(width - 28, 26))
                    : Rect("Bar", slot, new Vector2(214, -38), new Vector2(350, 30));
                barBg.gameObject.AddComponent<Image>().color = BarBack;
                // 동물을 넣으면 찰 만큼 (옅은 초록)
                var ghostRt = Rect("Ghost", barBg, Vector2.zero, Vector2.zero);
                ghostRt.anchorMin = Vector2.zero;
                ghostRt.anchorMax = Vector2.one;
                ghostRt.offsetMin = new Vector2(4, 4);
                ghostRt.offsetMax = new Vector2(-4, -4);
                var ghost = ghostRt.gameObject.AddComponent<Image>();
                ghost.sprite = buttonSprite;
                ghost.type = Image.Type.Filled;
                ghost.fillMethod = Image.FillMethod.Horizontal;
                ghost.color = new Color(GainColor.r, GainColor.g, GainColor.b, 0.6f);
                ghost.fillAmount = 0f;
                ghost.raycastTarget = false;
                var fillRt = Rect("Fill", barBg, Vector2.zero, Vector2.zero);
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = Vector2.one;
                fillRt.offsetMin = new Vector2(4, 4);
                fillRt.offsetMax = new Vector2(-4, -4);
                var fill = fillRt.gameObject.AddComponent<Image>();
                fill.sprite = buttonSprite;
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.color = BarFill;

                float tx = narrow ? 24 + icon * 2 : 214;
                FarmIcons.Layer(Rect("Clock", slot, new Vector2(tx, narrow ? -20 : -76), new Vector2(34, 34)), icons.clock, Vector2.zero, Vector2.one, Color.white);
                var time = MakeText(slot, "Time", new Vector2(tx + 38, narrow ? -16 : -74), new Vector2(Mathf.Max(60f, width - tx - 44), 42),
                    narrow ? 24 : 28, TextAnchor.MiddleLeft);
                fill.raycastTarget = false;
                barBg.GetComponent<Image>().raycastTarget = false;
                _jobViews.Add((fill, ghost, time, job));
            }
        }

        void UpdateJobs()
        {
            var now = DragonCare.Clock();
            foreach (var (fill, ghost, time, job) in _jobViews)
            {
                if (fill) fill.fillAmount = job.Progress(now);
                if (ghost)
                {
                    float g = 0f;
                    if (job == _boostJob && _boostMinutes > 0f)
                    {
                        long ready = Math.Max(now.Ticks, job.readyUtcTicks - TimeSpan.FromMinutes(_boostMinutes).Ticks);
                        long total = ready - job.startUtcTicks;
                        g = total <= 0 ? 1f : Mathf.Clamp01((float)((double)(now.Ticks - job.startUtcTicks) / total));
                    }
                    ghost.fillAmount = g;
                }
                if (!time) continue;
                var left = TimeSpan.FromTicks(Math.Max(0, job.readyUtcTicks - now.Ticks));
                time.text = left.TotalSeconds <= 0 ? "" : FormatMinutes((float)left.TotalMinutes);
            }
            // 조합 칸이 다 차서 못 넣을 때: 조합 칸 줄이 들썩인다
            if (_jobs) _jobs.localScale = Vector3.one * (_slotBusy ? 1f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) * 0.03f : 1f);
        }

        bool CanPair(FarmAnimal a, FarmAnimal b)
            => DragonCare.CombineTable && DragonCare.CombineTable.Find(a, b) != null;

        // ───────────── 텃밭 탭 ─────────────

        void RebuildGarden(FarmState f, FarmSettings settings)
        {
            var now = DragonCare.Clock();
            bool room = DragonCare.StorageHasRoom;
            ClearChildren(_plots);
            int count = GardenLogic.PlotCount(f, settings);
            for (int i = 0; i < count; i++)
            {
                var card = Rect($"Plot_{i}", _plots, Vector2.zero, new Vector2(230, 290));
                var le = card.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 230;
                le.preferredHeight = 290;
                var bg = card.gameObject.AddComponent<Image>();
                bg.sprite = buttonSprite;
                bg.type = Image.Type.Sliced;
                bg.color = i == _plotPick ? SelectedColor : SlotColor;
                if (i == _plotPick) card.localScale = Vector3.one * 1.03f;

                // 흙
                var soil = Rect("Soil", card, new Vector2(15, -186), new Vector2(200, 30));
                var si = soil.gameObject.AddComponent<Image>();
                si.sprite = buttonSprite;
                si.type = Image.Type.Sliced;
                si.color = SoilColor;
                si.raycastTarget = false;
                if (!GardenLogic.Active(f, settings, i)) continue;

                var plot = f.garden[i];
                var food = DragonCare.FindFood(plot.foodId);
                var grown = food && food.icon ? food.icon : icons.sprout;
                bool ready = plot.IsReady(now);

                // 식물: 흙 위에서 자라며 커진다 (아래 가운데 기준)
                var plant = Rect("Plant", card, new Vector2(115, -196), new Vector2(150, 150));
                plant.pivot = new Vector2(0.5f, 0f);
                plant.anchoredPosition = new Vector2(115, -196);
                var img = FarmIcons.Layer(plant, grown, Vector2.zero, Vector2.one, Color.white);
                img.preserveAspect = true;
                img.raycastTarget = false;

                // 자란 정도 게이지 (동물을 넣으면 찰 만큼은 옅은 초록)
                var barBg = Rect("Bar", card, new Vector2(15, -226), new Vector2(200, 24));
                var bb = barBg.gameObject.AddComponent<Image>();
                bb.color = BarBack;
                bb.raycastTarget = false;
                var ghost = BarFillImage(barBg, "Ghost", new Color(GainColor.r, GainColor.g, GainColor.b, 0.6f));
                var fill = BarFillImage(barBg, "Fill", ready ? GainColor : BarFill);
                var time = MakeText(card, "Time", new Vector2(15, -252), new Vector2(200, 34), 24, TextAnchor.MiddleCenter);

                // 다 자랐는데 바구니가 가득 차면 못 거둔다
                if (ready && !room)
                {
                    var full = Rect("Full", card, new Vector2(150, -12), new Vector2(66, 66));
                    FarmIcons.Layer(full, icons.basket, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.8f));
                    FarmIcons.Layer(full, icons.no, new Vector2(0.35f, 0f), new Vector2(1f, 0.65f), Color.white);
                }

                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                int index = i;
                btn.onClick.AddListener(() =>
                {
                    var g = DragonCare.Farm;
                    if (!GardenLogic.Active(g, DragonCare.FarmSettings, index)) return;
                    if (g.garden[index].IsReady(DragonCare.Clock()))
                    {
                        DragonCare.HarvestGarden(index);
                    }
                    else
                    {
                        bool off = _plotPick == index;
                        ClearGardenBoost();
                        if (!off) _plotPick = index;
                    }
                    _key = null;
                });
                _plotViews.Add((plant, img, grown, fill, ghost, time, i));
            }

            // 자라는 중인 칸을 골랐으면: 넣을 것 목록 · 줄어드는 시간 · 넣기 버튼
            bool boosting = _plotPick >= 0;
            _gardenInfo.Clear();
            _gardenBoostButton.gameObject.SetActive(boosting);
            _gardenMats.gameObject.SetActive(boosting);
            _gardenSeeds.gameObject.SetActive(boosting);
            _gardenBoostMinutes = 0f;
            ClearChildren(_gardenMats);
            ClearChildren(_gardenSeeds);
            if (!boosting) return;

            // 심을 식물: 누르면 그 칸이 새 식물로 처음부터 다시 자란다 (거둔 뒤에도 그 식물)
            string current = GardenLogic.Active(f, settings, _plotPick) ? f.garden[_plotPick].foodId : null;
            foreach (var plant in settings.gardenPlants)
            {
                if (plant == null) continue;
                var seedFood = DragonCare.FindFood(plant.foodId);
                bool on = plant.foodId == current;
                var seed = SlotButton(_gardenSeeds, on ? SelectedColor : SlotColor, out var seedRt);
                var le = seed.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = le.preferredHeight = 74;
                var icon = FarmIcons.Layer(seedRt, seedFood && seedFood.icon ? seedFood.icon : icons.sprout,
                    new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f), on ? Color.white : new Color(1f, 1f, 1f, 0.75f));
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                string seedId = plant.foodId;
                int plotIndex = _plotPick;
                seed.onClick.AddListener(() =>
                {
                    DragonCare.ReplantGarden(plotIndex, seedId);
                    _key = null;
                });
            }

            var feed = PickAnimal(_gardenFeed, 0);
            _gardenBoostMinutes = feed != null ? settings.BoostMinutes(feed) : 0f;
            var row = _gardenInfo.AddRow().Icon(icons.clock, 0.9f);
            if (feed != null) row.Text($"-{FormatMinutes(_gardenBoostMinutes)}", GainColor);
            _gardenBoostButton.interactable = feed != null && _gardenBoostMinutes > 0f;
            SetIconAlpha(_gardenBoostButton, _gardenBoostButton.interactable);

            foreach (var animal in f.animals)
            {
                bool used = _gardenFeed.Exists(p => p.uid == animal.uid);
                var btn = SlotButton(_gardenMats, used ? SelectedColor : SlotColor, out var rt);
                FarmIcons.Draw(rt, icons, animal);
                BoostLabel(rt, settings.BoostMinutes(animal));
                string uid = animal.uid;
                btn.onClick.AddListener(() =>
                {
                    bool same = _gardenFeed.Count == 1 && _gardenFeed[0].uid == uid;
                    _gardenFeed.Clear();
                    if (!same) _gardenFeed.Add(new Pick { uid = uid });
                    _key = null;
                });
            }
            foreach (var (food, count2) in Stacks(DragonCare.State))
            {
                bool used = PicksOf(_gardenFeed, food.id, food.rare) > 0;
                var btn = SlotButton(_gardenMats, used ? SelectedColor : SlotColor, out var rt);
                var animal = FarmLogic.FromStorage(food.id, food.trait, food.satiety, food.rare, food.hybrid);
                FarmIcons.Draw(rt, icons, animal);
                var mark = Rect("Basket", rt, Vector2.zero, Vector2.zero);
                mark.anchorMin = new Vector2(0.62f, 0.62f);
                mark.anchorMax = new Vector2(0.98f, 0.98f);
                mark.offsetMin = mark.offsetMax = Vector2.zero;
                FarmIcons.Layer(mark, icons.basket, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.7f));
                if (count2 > 1) Count(rt, $"x{count2}");
                BoostLabel(rt, settings.BoostMinutes(animal));
                string id = food.id;
                bool rare = food.rare;
                btn.onClick.AddListener(() =>
                {
                    bool same = _gardenFeed.Count == 1 && _gardenFeed[0].SameStack(id, rare);
                    _gardenFeed.Clear();
                    if (!same) _gardenFeed.Add(new Pick { foodId = id, rare = rare });
                    _key = null;
                });
            }
        }

        Image BarFillImage(RectTransform bar, string name, Color color)
        {
            var rt = Rect(name, bar, Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(4, 4);
            rt.offsetMax = new Vector2(-4, -4);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = buttonSprite;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.color = color;
            img.fillAmount = 0f;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>텃밭 칸: 게이지 · 남은 시간 · 식물 크기. 다 자란 식물은 통통 튄다</summary>
        void UpdatePlots()
        {
            if (_plotViews.Count == 0) return;
            var f = DragonCare.Farm;
            var now = DragonCare.Clock();
            foreach (var (plant, image, grown, fill, ghost, time, index) in _plotViews)
            {
                if (!plant || index >= f.garden.Count || f.garden[index] == null) continue;
                var plot = f.garden[index];
                float p = plot.Progress(now);
                bool ready = plot.IsReady(now);
                if (fill) fill.fillAmount = p;
                // 막 심었을 때는 새싹, 자라면 그 식물
                if (image) image.sprite = p < 0.3f && icons.sprout ? icons.sprout : grown;
                float s = ready ? 1f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f + index)) * 0.1f : Mathf.Lerp(0.45f, 0.95f, p);
                plant.localScale = Vector3.one * s;
                if (ghost)
                {
                    float g = 0f;
                    if (index == _plotPick && _gardenBoostMinutes > 0f)
                    {
                        long readyAt = Math.Max(now.Ticks, plot.readyUtcTicks - TimeSpan.FromMinutes(_gardenBoostMinutes).Ticks);
                        long total = readyAt - plot.startUtcTicks;
                        g = total <= 0 ? 1f : Mathf.Clamp01((float)((double)(now.Ticks - plot.startUtcTicks) / total));
                    }
                    ghost.fillAmount = g;
                }
                if (!time) continue;
                var left = TimeSpan.FromTicks(Math.Max(0, plot.readyUtcTicks - now.Ticks));
                time.text = ready ? "" : FormatMinutes((float)left.TotalMinutes);
            }
        }

        void OnGardenBoost()
        {
            if (_plotPick < 0 || _gardenFeed.Count != 1) return;
            var p = _gardenFeed[0];
            DragonCare.BoostGarden(_plotPick, p.uid, p.Basket ? StorageIndexOf(_gardenFeed, 0) : -1);
            _key = null; // 같은 먹이가 더 있으면 계속 골라 둔다
        }

        void ClearGardenBoost()
        {
            _plotPick = -1;
            _gardenFeed.Clear();
            _gardenBoostMinutes = 0f;
        }

        // ───────────── 고르기 ─────────────

        static int PicksOf(List<Pick> picks, string id, bool rare)
        {
            int n = 0;
            foreach (var p in picks) if (p.SameStack(id, rare)) n++;
            return n;
        }

        static int StackCount(string id, bool rare)
        {
            int n = 0;
            foreach (var x in DragonCare.State.storage) if (x.id == id && x.rare == rare) n++;
            return n;
        }

        /// <summary>같은 먹이 · 희귀끼리 묶은 바구니 칸 (처음 나온 순서)</summary>
        static List<(StoredFood food, int count)> Stacks(DragonState s)
        {
            var list = new List<(StoredFood, int)>();
            var seen = new HashSet<string>();
            foreach (var food in s.storage)
                if (seen.Add(food.id + food.rare)) list.Add((food, StackCount(food.id, food.rare)));
            return list;
        }

        /// <summary>i번째로 고른 것의 바구니 index (같은 먹이를 두 번 골랐으면 두 번째 것)</summary>
        static int StorageIndexOf(List<Pick> picks, int i)
        {
            if (i >= picks.Count) return -1;
            var p = picks[i];
            if (!p.Basket) return -1;
            int nth = 0;
            for (int k = 0; k < i; k++) if (picks[k].SameStack(p.foodId, p.rare)) nth++;
            var storage = DragonCare.State.storage;
            for (int k = 0; k < storage.Count; k++)
            {
                if (storage[k].id != p.foodId || storage[k].rare != p.rare) continue;
                if (nth-- == 0) return k;
            }
            return -1;
        }

        static FarmAnimal PickAnimal(List<Pick> picks, int i)
        {
            if (i >= picks.Count) return null;
            var p = picks[i];
            return p.Basket ? DragonCare.StorageAnimal(StorageIndexOf(picks, i)) : FarmLogic.Find(DragonCare.Farm, p.uid);
        }

        // ───────────── 버튼 ─────────────

        void OnFeed()
        {
            if (_carePick.Count != 1) return;
            if (_carePick[0].Basket)
            {
                int index = StorageIndexOf(_carePick, 0);
                if (index >= 0) DragonCare.FeedFromStorage(index);
                _key = null; // 같은 먹이가 더 있으면 계속 골라 둔다
                return;
            }
            if (DragonCare.FeedFarmAnimal(_carePick[0].uid)) _carePick.Clear();
        }

        static string ReleaseKey(Pick p) => p.Basket ? $"b:{p.foodId}:{p.rare}" : $"p:{p.uid}";

        bool ReleaseArmedFor(Pick p) => _releaseArmed != null && _releaseArmed == ReleaseKey(p) && Time.unscaledTime < _releaseArmedUntil;

        /// <summary>방출: 첫 번째 누름은 준비(붉게), 시간 안에 한 번 더 누르면 고른 동물·식물을 놓아준다</summary>
        void OnRelease()
        {
            if (_carePick.Count != 1) return;
            var p = _carePick[0];
            if (!ReleaseArmedFor(p))
            {
                _releaseArmed = ReleaseKey(p);
                _releaseArmedUntil = Time.unscaledTime + ReleaseArmTime;
                _key = null;
                return;
            }
            _releaseArmed = null;
            if (p.Basket)
            {
                int index = StorageIndexOf(_carePick, 0);
                if (index >= 0) DragonCare.ReleaseFromStorage(index);
            }
            else if (DragonCare.ReleaseFarmAnimal(p.uid)) _carePick.Clear();
            _key = null; // 같은 먹이가 바구니에 더 있으면 계속 골라 둔다 (다시 두 번 눌러야 한다)
        }

        void OnMove()
        {
            if (_carePick.Count != 1) return;
            if (!_carePick[0].Basket)
            {
                if (DragonCare.MoveFarmToStorage(_carePick[0].uid)) _carePick.Clear();
                _key = null;
                return;
            }
            int index = StorageIndexOf(_carePick, 0);
            if (index >= 0) DragonCare.MoveStorageToFarm(index);
            _key = null;
        }

        void OnBoost()
        {
            var f = DragonCare.Farm;
            int job = f.jobs.IndexOf(_boostJob);
            if (job < 0 || _boostPick.Count != 1) return;
            var p = _boostPick[0];
            DragonCare.BoostCombine(job, p.uid, p.Basket ? StorageIndexOf(_boostPick, 0) : -1);
            _key = null; // 같은 먹이가 더 있으면 계속 골라 둔다
        }

        void ClearBoost()
        {
            _boostJob = null;
            _boostPick.Clear();
            _boostMinutes = 0f;
        }

        /// <summary>재료 칸을 흐리게 (시간 줄이기 중)</summary>
        static void Dim(RectTransform rt, bool dim)
        {
            if (!rt) return;
            var g = rt.GetComponent<CanvasGroup>();
            if (!g) g = rt.gameObject.AddComponent<CanvasGroup>();
            g.alpha = dim ? 0.3f : 1f;
            g.interactable = g.blocksRaycasts = !dim;
        }

        /// <summary>재료 칸 위쪽: 이 동물을 넣으면 줄어드는 시간</summary>
        void BoostLabel(RectTransform cell, float minutes)
        {
            var t = MakeText(cell, "Boost", Vector2.zero, Vector2.zero, 20, TextAnchor.UpperLeft);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 0.62f);
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(4, 0);
            rt.offsetMax = Vector2.zero;
            t.color = GainColor;
            t.text = $"-{FormatMinutes(minutes)}";
        }

        void OnStart()
        {
            if (_slots.Count != 2) return;
            if (DragonCare.StartCombine(_slots[0].uid, StorageIndexOf(_slots, 0), _slots[1].uid, StorageIndexOf(_slots, 1))) _slots.Clear();
            _key = null;
        }

        void OnCollected(List<CombineResult> results)
        {
            if (results == null || results.Count == 0) return;
            _popUntil = Time.unscaledTime + 3f;
            _key = null;
            if (!_resultPop) return;
            ClearChildren(_resultPop);
            var r = results[results.Count - 1];
            var bg = _resultPop.GetComponent<Image>();
            if (!bg) bg = _resultPop.gameObject.AddComponent<Image>();
            bg.sprite = buttonSprite;
            bg.type = Image.Type.Sliced;
            bg.color = r.success ? SuccessColor : FailColor;
            var mark = Rect("Mark", _resultPop, new Vector2(4, -4), new Vector2(72, 72));
            FarmIcons.Layer(mark, r.success ? icons.check : icons.boom, Vector2.zero, Vector2.one, Color.white);
            if (r.potion)
            {
                var vial = Rect("Potion", _resultPop, new Vector2(84, -4), new Vector2(72, 72));
                FarmIcons.Layer(vial, icons.potion ? icons.potion : icons.bandage, Vector2.zero, Vector2.one, Color.white);
                return;
            }
            if (r.animal == null) return;
            var who = Rect("Animal", _resultPop, new Vector2(84, -4), new Vector2(72, 72));
            FarmIcons.Draw(who, icons, r.animal);
            if (r.firstDiscovery && icons.star)
            {
                var star = Rect("New", _resultPop, new Vector2(130, 10), new Vector2(40, 40));
                FarmIcons.Layer(star, icons.star, Vector2.zero, Vector2.one, Color.white);
            }
        }

        // ───────────── 먹이 미리보기 ─────────────

        /// <summary>고른 먹이를 먹이면 들어갈 포만도 (닫혀 있거나 조합 탭이면 0). 둥지 게이지가 미리 비춰 준다</summary>
        public float PreviewSatiety => IsOpen && _tab == Tab.Care ? _previewSatiety : 0f;

        /// <summary>현재 단계 안에서 xp만큼 자랐을 때의 진행도. 다음 단계로 넘어가면 1</summary>
        public static float ProgressAt(float xp, GrowthStage stage, CareSettings c) => stage switch
        {
            GrowthStage.Hatchling => Mathf.Clamp01(xp / Mathf.Max(1f, c.xpToJuvenile)),
            GrowthStage.Juvenile => Mathf.Clamp01((xp - c.xpToJuvenile) / Mathf.Max(1f, c.xpToAdult - c.xpToJuvenile)),
            _ => 1f
        };

        // ───────────── 조각 ─────────────

        /// <summary>아직 모르는 것: 실루엣 없이 어두운 동그라미 안에 ?만</summary>
        void Mystery(RectTransform parent)
        {
            var circle = Rect("Mystery", parent, Vector2.zero, Vector2.zero);
            circle.anchorMin = new Vector2(0.06f, 0.06f);
            circle.anchorMax = new Vector2(0.94f, 0.94f);
            circle.offsetMin = circle.offsetMax = Vector2.zero;
            var img = circle.gameObject.AddComponent<Image>();
            img.sprite = Circle();
            img.color = MysteryColor;
            img.raycastTarget = false;
            var q = MakeText(circle, "Q", Vector2.zero, Vector2.zero, 20, TextAnchor.MiddleCenter);
            var qt = q.rectTransform;
            qt.anchorMin = Vector2.zero;
            qt.anchorMax = Vector2.one;
            qt.offsetMin = qt.offsetMax = Vector2.zero;
            q.resizeTextForBestFit = true;
            q.resizeTextMinSize = 10;
            q.resizeTextMaxSize = 90;
            q.horizontalOverflow = HorizontalWrapMode.Wrap;
            q.verticalOverflow = VerticalWrapMode.Truncate;
            q.color = new Color(1f, 1f, 1f, 0.75f);
            q.text = "?";
        }

        /// <summary>코드로 만든 동그라미 (가장자리 부드럽게)</summary>
        static Sprite Circle()
        {
            if (_circle) return _circle;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float r = n * 0.5f - 1f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - n * 0.5f + 0.5f) * (x - n * 0.5f + 0.5f) + (y - n * 0.5f + 0.5f) * (y - n * 0.5f + 0.5f));
                byte a = (byte)(Mathf.Clamp01(r - d) * 255);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _circle;
        }

        /// <summary>칸 왼쪽 위 반짝임: 지금 고른 것과 조합할 수 있음</summary>
        void PartnerBadge(RectTransform parent)
        {
            var badge = Rect("Pair", parent, Vector2.zero, Vector2.zero);
            badge.anchorMin = new Vector2(0.02f, 0.6f);
            badge.anchorMax = new Vector2(0.4f, 0.98f);
            badge.offsetMin = badge.offsetMax = Vector2.zero;
            FarmIcons.Layer(badge, icons.sparkle, Vector2.zero, Vector2.one, FarmIcons.BuffTint);
            _pairBadges.Add(badge);
        }

        /// <summary>칸 오른쪽 아래: 이 동물을 지켜보며 배우는 것. 바구니 먹이는 흐리게 (아직 우리에 없음)</summary>
        void LessonBadge(RectTransform parent, FarmAnimal a, bool dim)
        {
            var fx = PenLessons.Of(a, DragonCare.CombineTable);
            for (int i = 0; i < fx.Count && i < 2; i++)
            {
                float x = 0.62f - i * 0.3f;
                var badge = Rect("Lesson", parent, Vector2.zero, Vector2.zero);
                badge.anchorMin = new Vector2(x, 0.02f);
                badge.anchorMax = new Vector2(x + 0.36f, 0.38f);
                badge.offsetMin = badge.offsetMax = Vector2.zero;
                var c = FarmIcons.BuffTint;
                if (dim) c.a = 0.45f;
                FarmIcons.Layer(badge, FarmIcons.Buff(icons, fx[i].stat), Vector2.zero, Vector2.one, c);
            }
        }

        void EmptySlot(RectTransform parent, bool locked)
        {
            var go = new GameObject(locked ? "Locked" : "Empty", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = buttonSprite;
            img.type = Image.Type.Sliced;
            img.color = locked ? LockedColor : new Color(1f, 1f, 1f, 0.05f);
        }

        Button SlotButton(RectTransform parent, Color color, out RectTransform rt)
        {
            var go = new GameObject("Slot", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            rt = (RectTransform)go.transform;
            var bg = go.AddComponent<Image>();
            bg.sprite = buttonSprite;
            bg.type = Image.Type.Sliced;
            bg.color = color;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            return btn;
        }

        /// <summary>parent 안을 margin(비율)만 남기고 꽉 채우는 사각형</summary>
        static RectTransform Fill(RectTransform parent, float margin)
        {
            var rt = Rect("Fill", parent, Vector2.zero, Vector2.zero);
            rt.anchorMin = new Vector2(margin, margin);
            rt.anchorMax = new Vector2(1f - margin, 1f - margin);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        void Icon(Transform parent, string name, Vector2 pos, float size, Sprite sprite, Color color)
        {
            var rt = Rect(name, parent, pos, new Vector2(size, size));
            FarmIcons.Layer(rt, sprite, Vector2.zero, Vector2.one, color);
        }

        static RectTransform Cell(RectTransform parent, float size)
        {
            var go = new GameObject("Cell", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = size;
            le.preferredHeight = le.minHeight = size;
            return (RectTransform)go.transform;
        }

        Button ActionButton(string name, Transform parent, Vector2 pos, Vector2 size, Sprite icon, Action onClick)
        {
            var rt = Rect(name, parent, pos, size);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = buttonSprite;
            bg.type = Image.Type.Sliced;
            bg.color = ActionColor;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick());
            var ic = FarmIcons.Layer(rt, icon, new Vector2(0.2f, 0.12f), new Vector2(0.8f, 0.88f), Color.white);
            ic.name = "Icon";
            ic.preserveAspect = true;
            return btn;
        }

        static void SetIconAlpha(Button b, bool on)
        {
            var ic = b.transform.Find("Icon")?.GetComponent<Image>();
            if (ic) ic.color = new Color(1f, 1f, 1f, on ? 1f : 0.3f);
        }

        void Count(RectTransform parent, string label)
        {
            var t = MakeText(parent, "Count", Vector2.zero, Vector2.zero, 26, TextAnchor.LowerRight);
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1f, 0.35f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            t.text = label + " ";
        }

        IconFlow Flow(string name, Transform parent, Vector2 pos, Vector2 size, TextAnchor align, float iconSize)
        {
            var rt = Rect(name, parent, pos, size);
            var flow = rt.gameObject.AddComponent<IconFlow>();
            flow.font = font;
            flow.fontSize = 38;
            flow.iconSize = iconSize;
            flow.alignment = align;
            return flow;
        }

        RectTransform Grid(string name, Transform parent, Vector2 pos, Vector2 size, float cell, int columns)
        {
            var rt = Rect(name, parent, pos, size);
            var g = rt.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(cell, cell);
            g.spacing = new Vector2(14, 14);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
            return rt;
        }

        /// <summary>왼쪽 위 기준 사각형</summary>
        static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        Text MakeText(Transform parent, string name, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
        {
            var rt = Rect(name, parent, pos, size);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.7f);
            return t;
        }

        static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        static string FormatMinutes(float minutes)
        {
            var t = TimeSpan.FromMinutes(Mathf.Max(0f, minutes));
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours}시간 {t.Minutes}분";
            if (t.TotalMinutes >= 1) return $"{(int)Math.Ceiling(t.TotalMinutes)}분";
            return $"{Math.Max(1, (int)Math.Ceiling(t.TotalSeconds))}초";
        }
    }
}
