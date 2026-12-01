using System.Collections;
using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Tribes;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 둥지 화면을 단순하게 다시 배치한다 (씬은 그대로 두고 실행 중에 옮김).
    /// - 항상 보이는 것: 왼쪽 위 허기·성장 게이지와 물약 개수, 왼쪽 아래 둥근 버튼 5개(창고·우리·종족·도감·업그레이드), 오른쪽 아래 비행 버튼.
    /// - 상태 패널·창고·종족 패널은 눌렀을 때만 열린다 (한 번에 하나).
    /// - 우리(농장)를 열어도 게이지·물약·버튼 줄은 그대로 남는다. 비행 버튼만 감춘다.
    ///   우리 버튼은 열린 동안 켜진 색이고, 다시 누르면 닫힌다. 다른 버튼을 누르면 우리는 닫힌다.
    /// - 디버그 버튼(+1시간·저장 초기화·우리 확장·DEV·WAR)은 "디버그" 버튼 하나로 여는 팝업에 모은다 (에디터 / 개발 빌드에서만).
    /// 둥지 씬 캔버스에 스스로 붙는다.
    /// </summary>
    public class NestHudLayout : MonoBehaviour
    {
        static readonly Color Chip = new Color(0.1f, 0.12f, 0.16f, 0.8f);
        static readonly Color ChipOn = new Color(1f, 0.72f, 0.3f, 0.95f);
        static readonly Color BarBack = new Color(1f, 1f, 1f, 0.18f);
        static readonly Color HungerOk = new Color(0.55f, 0.85f, 0.4f);
        static readonly Color HungerLow = new Color(1f, 0.75f, 0.3f);
        static readonly Color HungerEmpty = new Color(1f, 0.4f, 0.35f);
        static readonly Color Growth = new Color(0.36f, 0.79f, 0.65f);
        static readonly Color Alert = new Color(0.89f, 0.29f, 0.29f);
        static readonly Color Ghost = new Color(1f, 1f, 1f, 0.45f);
        static readonly Color Waste = new Color(1f, 0.35f, 0.3f, 0.6f);

        const float ButtonSize = 110f;
        const float ButtonGap = 20f;
        const float Margin = 40f;

        class Popup
        {
            public CanvasGroup group;
            public Image button;
        }

        NestUI _nest;
        FarmPanel _farm;
        CanvasGroup _hud;
        RectTransform _hungerFill, _growthFill;
        // 우리에서 먹이를 고르면 먹였을 때 찰 만큼을 게이지 뒤에 흐리게 비춘다 (넘치면 붉게)
        RectTransform _hungerGhost, _growthGhost;
        Image _hungerGhostImage;
        Image _hungerImage;
        // 성장 관문: 성장 게이지 끝의 동그라미. 다음 단계를 여는 둥지 색으로, 그 둥지에서 잡아 온 만큼 둥글게 찬다
        Image _gateBack, _gateFill;
        Image _tribeDot;
        /// <summary>목표 동물 고르기 창: 드래곤 옆 나무 펫말(WatchSigns)을 누르면 열린다 (HUD 버튼은 없다)</summary>
        Popup _watchPopup;
        public WatchPicker Watch { get; private set; }

        /// <summary>slot번째 펫말의 목표 동물을 고르는 창을 연다</summary>
        public void OpenWatch(int slot)
        {
            if (!Watch || _watchPopup == null) return;
            Watch.OpenFor(slot);
            if (_open != _watchPopup) Toggle(_watchPopup);
        }

        void CloseWatch()
        {
            if (_watchPopup != null && _open == _watchPopup) Toggle(_watchPopup);
        }
        /// <summary>펫 둥지: 펫 둥지 업그레이드를 배웠을 때만 버튼이 보인다</summary>
        Image _petButton;
        public PetPicker Pets { get; private set; }
        Image _farmButton;
        bool _farmWasOpen;
        // 물약: 따로 인벤토리가 없어 둥지에 개수를 늘 보여 준다. 다쳤고 물약이 있으면 칩이 두근거리고, 누르면 마신다
        Image _potionChip, _potionIcon;
        Text _potionCount;
        int _potionShown = -1;
        readonly List<Popup> _popups = new List<Popup>();
        Popup _open;
        GameObject _debugPanel;
        Sprite _round;
        Font _font;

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
            if (FindAnyObjectByType<NestHudLayout>()) return;
            var nest = FindAnyObjectByType<NestUI>();
            if (nest) nest.gameObject.AddComponent<NestHudLayout>()._nest = nest;
        }

        // ───────── 만들기 ─────────

        IEnumerator Start()
        {
            // 스스로 붙는 다른 패널(종족·업그레이드·DEV·WAR)이 Start에서 버튼을 만든 뒤에 옮긴다
            yield return null;
            if (!_nest) _nest = GetComponent<NestUI>();
            if (!_nest) yield break;
            _farm = GetComponent<FarmPanel>();
            _round = RoundSprite();
            var anyText = GetComponentInChildren<Text>(true);
            _font = anyText && anyText.font ? anyText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var hud = NewRect("NestHud", transform);
            Stretch(hud);
            hud.SetSiblingIndex(0);
            _hud = hud.gameObject.AddComponent<CanvasGroup>();

            BuildGauges(hud, out var gaugeButton);
            BuildButtons(hud, gaugeButton);
            KeepHudWithFarm(hud);
            BuildDebug(hud);
            BuildSettings(hud);
            ExitConfirmPopup.AddBackHandler(HandleBack);
        }

        void OnDestroy() => ExitConfirmPopup.RemoveBackHandler(HandleBack);

        /// <summary>모바일 뒤로가기 한 번 (테스트용)</summary>
        public bool PressBack() => HandleBack();

        /// <summary>모바일 뒤로가기 한 단계: 열린 우리 · 창을 닫는다. 다 닫혀 있으면 false (→ 종료 팝업)</summary>
        bool HandleBack()
        {
            if (!this) return false;
            if (_settingsRoot && _settingsRoot.activeSelf)
            {
                if (!_settings.HandleBack()) CloseSettings();
                return true;
            }
            if (_debugPanel && _debugPanel.activeSelf)
            {
                _debugPanel.SetActive(false);
                return true;
            }
            if (_farm && _farm.IsOpen)
            {
                _farm.Close();
                return true;
            }
            if (_open != null)
            {
                CloseAll();
                return true;
            }
            return false;
        }

        /// <summary>우리를 열어도 둥지 HUD가 이어지게: 감출 목록에서 버튼 줄을 빼고, 버튼끼리 서로 닫게 한다</summary>
        void KeepHudWithFarm(RectTransform hud)
        {
            if (!_farm) return;
            // 농장 창의 투명 덮개(화면 전체)가 아래 버튼 줄(종족·도감·업그레이드·둥지)을 막지 않게 한다.
            // 농장 상자는 그대로 눌리고, 버튼을 누르면 농장은 닫히고 그 창이 열린다
            var dim = _farm.panel ? _farm.panel.GetComponent<Image>() : null;
            if (dim) dim.raycastTarget = false;
            if (_farm.hideWhileOpen != null)
            {
                var keep = new List<CanvasGroup>();
                foreach (var g in _farm.hideWhileOpen)
                {
                    if (!g) continue;
                    if (g.name == "FarmButton" || g.name == "CodexButton")
                    {
                        g.alpha = 1f;
                        g.blocksRaycasts = g.interactable = true;
                        continue;
                    }
                    keep.Add(g); // 비행 버튼 등은 그대로 감춘다
                }
                _farm.hideWhileOpen = keep.ToArray();
            }

            // 우리 버튼: 열려 있으면 닫기, 닫혀 있으면 다른 창을 닫고 열기
            var farmButton = _farm.openButton;
            if (farmButton)
            {
                _farmButton = farmButton.GetComponent<Image>();
                farmButton.onClick.RemoveAllListeners();
                farmButton.onClick.AddListener(() =>
                {
                    if (_farm.IsOpen) _farm.Close();
                    else
                    {
                        CloseAll();
                        _farm.Open();
                    }
                });
            }

            // 도감·업그레이드·둥지 고르기를 열면 우리는 닫는다
            foreach (var name in new[] { "CodexButton", "UpgradeButton", NestSitePicker.ButtonName })
            {
                var t = transform.Find(name) ?? hud.Find(name);
                var b = t ? t.GetComponent<Button>() : null;
                if (b) b.onClick.AddListener(CloseFarm);
            }
        }

        void CloseFarm()
        {
            if (_farm && _farm.IsOpen) _farm.Close();
        }

        void CloseAll()
        {
            _open = null;
            foreach (var x in _popups) Show(x, false);
        }

        void BuildGauges(RectTransform hud, out Image gaugeButton)
        {
            // 게이지 묶음 전체가 버튼: 누르면 자세한 상태 패널이 열린다
            var box = NewRect("Gauges", hud);
            Place(box, new Vector2(0, 1), new Vector2(Margin, -Margin), new Vector2(430f, 112f), new Vector2(0, 1));
            gaugeButton = box.gameObject.AddComponent<Image>();
            gaugeButton.sprite = _round;
            gaugeButton.type = Image.Type.Sliced;
            gaugeButton.color = Chip;

            var icons = _nest.icons;
            _hungerFill = MakeGauge(box, icons ? icons.meat : null, -32f, HungerOk, out _hungerImage);
            _growthFill = MakeGauge(box, icons ? icons.sprout : null, -80f, Growth, out _);
            _hungerGhost = MakeGhost(_hungerFill, out _hungerGhostImage);
            _growthGhost = MakeGhost(_growthFill, out _);
            BuildGate(box, -80f);

            BuildPotion(hud, icons ? (icons.potion ? icons.potion : icons.bandage) : null);
        }

        /// <summary>성장 게이지 오른쪽 끝의 관문 동그라미</summary>
        void BuildGate(RectTransform box, float y)
        {
            _gateBack = NewRect("Gate", box).gameObject.AddComponent<Image>();
            Place(_gateBack.rectTransform, new Vector2(0, 1), new Vector2(400f, y), new Vector2(38f, 38f), new Vector2(0.5f, 0.5f));
            _gateBack.sprite = _round;
            _gateBack.raycastTarget = false;
            _gateFill = NewRect("Fill", _gateBack.rectTransform).gameObject.AddComponent<Image>();
            var rt = _gateFill.rectTransform;
            rt.anchorMin = new Vector2(0.14f, 0.14f);
            rt.anchorMax = new Vector2(0.86f, 0.86f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _gateFill.sprite = _round;
            _gateFill.type = Image.Type.Filled;
            _gateFill.fillMethod = Image.FillMethod.Radial360;
            _gateFill.fillOrigin = (int)Image.Origin360.Top;
            _gateFill.fillClockwise = true;
            _gateFill.raycastTarget = false;
            _gateBack.gameObject.SetActive(false);
        }

        /// <summary>
        /// 다음 단계를 여는 둥지에서 아직 덜 잡아 왔으면 그 둥지 색 동그라미가 보인다.
        /// 경험치가 문턱에서 멈춰 있으면 두근거린다
        /// </summary>
        void UpdateGate(DragonState s, CareSettings c)
        {
            if (!_gateBack) return;
            bool gated = CareLogic.IsGrowthGated(s, c, out var gate);
            _gateBack.gameObject.SetActive(gated);
            if (!gated) return;
            var color = NestSitePicker.BiomeColor(gate.biome);
            _gateBack.color = new Color(color.r * 0.35f, color.g * 0.35f, color.b * 0.35f, 0.95f);
            _gateFill.color = color;
            _gateFill.fillAmount = Mathf.Max(0.04f, DragonRecipe.Nests.NestLogic.GateProgress(s.nests, s.stage + 1));
            bool waiting = s.growthXp >= CareLogic.XpCap(s, c) - 0.01f;
            float pulse = waiting ? 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.12f : 1f;
            _gateBack.rectTransform.localScale = Vector3.one * pulse;
        }

        /// <summary>게이지 오른쪽의 물약 칩: 아이콘 + 개수</summary>
        void BuildPotion(RectTransform hud, Sprite icon)
        {
            _potionChip = NewRect("Potions", hud).gameObject.AddComponent<Image>();
            Place(_potionChip.rectTransform, new Vector2(0, 1), new Vector2(Margin + 430f + 16f + 80f, -Margin - 56f),
                new Vector2(160f, 112f), new Vector2(0.5f, 0.5f));
            _potionChip.sprite = _round;
            _potionChip.type = Image.Type.Sliced;
            _potionChip.color = Chip;
            var b = _potionChip.gameObject.AddComponent<Button>();
            b.targetGraphic = _potionChip;
            b.onClick.AddListener(() => DragonCare.UsePotion());

            _potionIcon = NewRect("Icon", _potionChip.rectTransform).gameObject.AddComponent<Image>();
            Place(_potionIcon.rectTransform, new Vector2(0, 0.5f), new Vector2(46f, 0f), new Vector2(64f, 64f), new Vector2(0.5f, 0.5f));
            _potionIcon.sprite = icon;
            _potionIcon.preserveAspect = true;
            _potionIcon.raycastTarget = false;
            _potionIcon.enabled = icon;

            _potionCount = MakeLabel(_potionChip.rectTransform, "", 40);
            Place(_potionCount.rectTransform, new Vector2(0, 0.5f), new Vector2(82f, 0f), new Vector2(76f, 60f), new Vector2(0, 0.5f));
            _potionCount.alignment = TextAnchor.MiddleLeft;
        }

        void UpdatePotion(DragonState s)
        {
            if (!_potionChip) return;
            int n = s.farm != null ? s.farm.potions : 0;
            if (n != _potionShown)
            {
                _potionShown = n;
                _potionCount.text = $"x{n}";
                // 없으면 흐리게
                var dim = n > 0 ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                _potionIcon.color = dim;
                _potionCount.color = dim;
            }
            bool usable = n > 0 && s.injured;
            var chip = _potionChip.rectTransform;
            chip.localScale = usable ? Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.06f) : Vector3.one;
            _potionChip.color = usable ? Color.Lerp(Chip, ChipOn, 0.35f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f)) : Chip;
            _potionChip.raycastTarget = usable;
        }

        RectTransform MakeGauge(RectTransform parent, Sprite icon, float y, Color color, out Image fillImage)
        {
            var ic = NewRect("Icon", parent).gameObject.AddComponent<Image>();
            Place(ic.rectTransform, new Vector2(0, 1), new Vector2(44f, y), new Vector2(42f, 42f), new Vector2(0.5f, 0.5f));
            ic.sprite = icon;
            ic.preserveAspect = true;
            ic.raycastTarget = false;
            ic.enabled = icon;

            var back = NewRect("Bar", parent).gameObject.AddComponent<Image>();
            Place(back.rectTransform, new Vector2(0, 1), new Vector2(80f, y), new Vector2(320f, 20f), new Vector2(0, 0.5f));
            back.sprite = _round;
            back.type = Image.Type.Sliced;
            back.color = BarBack;
            back.raycastTarget = false;

            fillImage = NewRect("Fill", back.rectTransform).gameObject.AddComponent<Image>();
            var fill = fillImage.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0.5f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fillImage.sprite = _round;
            fillImage.type = Image.Type.Sliced;
            fillImage.color = color;
            fillImage.raycastTarget = false;
            return fill;
        }

        /// <summary>채움 막대 뒤에 깔리는 미리보기 막대</summary>
        RectTransform MakeGhost(RectTransform fill, out Image img)
        {
            img = NewRect("Ghost", fill.parent).gameObject.AddComponent<Image>();
            var rt = img.rectTransform;
            rt.SetSiblingIndex(fill.GetSiblingIndex()); // 채움 막대 바로 뒤
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0f, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.sprite = _round;
            img.type = Image.Type.Sliced;
            img.color = Ghost;
            img.raycastTarget = false;
            return rt;
        }

        void BuildButtons(RectTransform hud, Image gaugeButton)
        {
            var canvas = transform;
            var icons = _nest.icons;

            // 상태 패널 + 지난 비행 결과: 게이지를 누르면 열림
            var status = NewPopup("StatusPopup", hud);
            Adopt(canvas.Find("StatusPanel"), status, new Vector2(0, 1), new Vector2(Margin, -170f), new Vector2(0, 1));
            Adopt(canvas.Find("ReportIcons"), status, new Vector2(0, 0), new Vector2(Margin, Margin + ButtonSize + 30f), new Vector2(0, 0));
            Bind(status, gaugeButton);

            // 창고(바구니)는 농장 화면에 합쳐졌다: 따로 있던 창고 창은 끈다
            var oldStorage = canvas.Find("StoragePanel");
            if (oldStorage) oldStorage.gameObject.SetActive(false);

            // 농장(우리 + 바구니)·도감: 원래 버튼을 줄에 맞춰 옮긴다 (누르면 각자 패널이 열림)
            MoveRound(canvas.Find("FarmButton"), 0);

            // 종족: 호감도·제단·전쟁 카드. 참전 요청이 오면 버튼에 빨간 점
            var tribe = NewPopup("TribePopup", hud);
            var tribePanel = FindAnyObjectByType<TribePanel>();
            if (tribePanel) tribePanel.transform.SetParent(tribe.group.transform, false);
            var tribeButton = MakeRound(hud, "TribeButton", 1, TribeLook.Face(Tribe.Human));
            Bind(tribe, tribeButton);
            _tribeDot = NewRect("Dot", tribeButton.rectTransform).gameObject.AddComponent<Image>();
            Place(_tribeDot.rectTransform, new Vector2(1, 1), new Vector2(-10f, -10f), new Vector2(26f, 26f), new Vector2(0.5f, 0.5f));
            _tribeDot.sprite = _round;
            _tribeDot.color = Alert;
            _tribeDot.raycastTarget = false;
            _tribeDot.enabled = false;

            MoveRound(canvas.Find("CodexButton"), 2);

            // 업그레이드: UpgradePanel이 만든 버튼을 같은 줄 네 번째로. HUD 안에 넣어 우리를 열면 같이 숨는다
            var upgrade = canvas.Find("UpgradeButton");
            if (upgrade)
            {
                upgrade.SetParent(hud, false);
                MoveRound(upgrade, 3);
            }

            // 둥지 고르기: NestSitePicker가 만든 버튼을 다섯 번째로
            var nestSite = canvas.Find(NestSitePicker.ButtonName);
            if (nestSite)
            {
                nestSite.SetParent(hud, false);
                MoveRound(nestSite, 4);
            }

            // 목표 동물: 드래곤 옆 나무 펫말을 누르면 이 창이 열린다 (과녁 버튼은 없앴다)
            _watchPopup = NewPopup("WatchPopup", hud);
            Watch = WatchPicker.Build(_watchPopup.group.transform, icons, _round);
            Watch.Closed += CloseWatch;

            // 펫 둥지: 하늘에서 데려온 펫을 고른다 (여섯 번째 버튼. 펫 둥지를 배우기 전에는 숨긴다)
            var pets = NewPopup("PetPopup", hud);
            Pets = PetPicker.Build(pets.group.transform, icons, _round, _font);
            _petButton = MakeRound(hud, "PetButton", 5, icons ? icons.egg : null);
            Bind(pets, _petButton);
            _petButton.GetComponent<Button>().onClick.AddListener(CloseFarm);
            _petButton.gameObject.SetActive(false);
        }

        /// <summary>흩어진 디버그 버튼을 팝업 하나로 모은다. 디버그 버튼이 하나도 없으면(정식 빌드) 아무것도 만들지 않는다</summary>
        void BuildDebug(RectTransform hud)
        {
            var found = new List<(Button button, string label)>();
            void Take(Transform t, string label)
            {
                var b = t ? t.GetComponent<Button>() : null;
                if (b && b.gameObject.activeInHierarchy) found.Add((b, label));
            }
            var debug = _nest.debugRoot ? _nest.debugRoot.transform : null;
            if (debug)
            {
                Take(debug.Find("Advance1h"), null);
                Take(debug.Find("ResetSave"), null);
                Take(debug.Find("UpgradePen"), null);
            }
            Take(transform.Find("DevButton"), "드래곤 고르기");
            Take(transform.Find("WarDebugButton"), "종족 · 전쟁");
            if (found.Count == 0) return;

            var dim = NewRect("DebugPopup", transform).gameObject.AddComponent<Image>();
            Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.6f);
            _debugPanel = dim.gameObject;

            int rows = (found.Count + 1) / 2;
            var box = NewRect("Box", dim.rectTransform).gameObject.AddComponent<Image>();
            box.rectTransform.sizeDelta = new Vector2(820f, 230f + rows * 100f);
            box.color = new Color(0.08f, 0.1f, 0.14f, 0.97f);
            float top = box.rectTransform.sizeDelta.y * 0.5f;

            var title = MakeLabel(box.rectTransform, "디버그", 38);
            Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, top - 60f), new Vector2(700f, 60f), new Vector2(0.5f, 0.5f));

            for (int i = 0; i < found.Count; i++)
            {
                var (button, label) = found[i];
                var rt = (RectTransform)button.transform;
                rt.SetParent(box.rectTransform, false);
                Place(rt, new Vector2(0.5f, 0.5f), new Vector2(i % 2 == 0 ? -195f : 195f, top - 160f - (i / 2) * 100f),
                    new Vector2(360f, 80f), new Vector2(0.5f, 0.5f));
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                var img = button.GetComponent<Image>();
                if (img) img.color = new Color(0.22f, 0.25f, 0.32f, 0.95f);
                if (label != null)
                {
                    // 다른 패널을 여는 버튼: 이름을 풀어 쓰고, 누르면 이 팝업은 닫는다
                    var text = button.GetComponentInChildren<Text>(true);
                    if (text) text.text = label;
                    button.onClick.AddListener(() => _debugPanel.SetActive(false));
                }
            }

            var close = MakeTextButton(box.rectTransform, "닫기", new Vector2(0f, -top + 60f), new Vector2(260f, 70f), 30);
            close.onClick.AddListener(() => _debugPanel.SetActive(false));
            _debugPanel.SetActive(false);

            // 여는 버튼: 화면 아래 가운데에 작게
            var open = MakeTextButton(hud, "디버그", Vector2.zero, new Vector2(170f, 52f), 26);
            Place((RectTransform)open.transform, new Vector2(0.5f, 0), new Vector2(0f, 24f), new Vector2(170f, 52f), new Vector2(0.5f, 0));
            open.GetComponent<Image>().color = new Color(1f, 0.6f, 0.3f, 0.3f);
            open.onClick.AddListener(() =>
            {
                _debugPanel.transform.SetAsLastSibling();
                _debugPanel.SetActive(true);
            });
        }

        // ───────── 설정 ─────────

        GameObject _settingsRoot;
        SettingsMenu _settings;

        /// <summary>오른쪽 위 톱니 버튼 → 설정 (조작·그래픽). 비행 중 일시정지 메뉴의 설정과 같은 화면</summary>
        void BuildSettings(RectTransform hud)
        {
            var gear = NewRect("SettingsButton", hud).gameObject.AddComponent<Image>();
            Place(gear.rectTransform, new Vector2(1, 1), new Vector2(-Margin, -Margin), new Vector2(ButtonSize * 0.85f, ButtonSize * 0.85f), new Vector2(1, 1));
            gear.sprite = _round;
            gear.color = Chip;
            var icon = NewRect("Icon", gear.rectTransform).gameObject.AddComponent<Image>();
            icon.rectTransform.sizeDelta = Vector2.one * ButtonSize * 0.55f;
            icon.sprite = SettingsMenu.GearSprite();
            icon.raycastTarget = false;
            var open = gear.gameObject.AddComponent<Button>();
            open.targetGraphic = gear;

            // 화면을 덮는 어두운 판: 그 아래 설정 상자들
            var dim = NewRect("SettingsPopup", transform).gameObject.AddComponent<Image>();
            Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            _settingsRoot = dim.gameObject;

            // 본뜰 상자와 버튼 (감춰 둔 틀)
            var holder = NewRect("Templates", dim.rectTransform);
            holder.gameObject.SetActive(false);
            var box = NewRect("Box", holder).gameObject.AddComponent<Image>();
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 760f), new Vector2(0.5f, 0.5f));
            box.sprite = _round;
            box.type = Image.Type.Sliced;
            box.color = new Color(0.08f, 0.1f, 0.14f, 0.97f);
            var title = MakeLabel(box.rectTransform, "", 52);
            title.name = "Title";
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(680f, 90f), new Vector2(0.5f, 0.5f));
            var template = MakeTextButton(holder, "", Vector2.zero, new Vector2(480f, 96f), 36);
            var timg = (Image)template.targetGraphic;
            timg.sprite = _round;
            timg.type = Image.Type.Sliced;
            // 복제할 때 글자 칸 크기를 버튼에 맞춰 다시 정하므로 가운데 고정으로 둔다
            Place(template.GetComponentInChildren<Text>(true).rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(460f, 86f), new Vector2(0.5f, 0.5f));

            _settings = SettingsMenu.Build(dim.rectTransform, template, box.rectTransform);
            _settings.Closed += CloseSettings;
            open.onClick.AddListener(OpenSettings);
            _settingsRoot.SetActive(false);
        }

        void OpenSettings()
        {
            CloseAll();
            _settingsRoot.transform.SetAsLastSibling();
            _settingsRoot.SetActive(true);
            _settings.Open();
        }

        void CloseSettings()
        {
            _settings.Close();
            _settingsRoot.SetActive(false);
        }

        // ───────── 갱신 ─────────

        void Update()
        {
            if (!_hud || !DragonCare.IsLoaded) return;

            // 우리(농장)를 열어도 HUD는 그대로. 우리 버튼만 켜진 색으로, 열린 팝업은 닫는다
            bool farm = _farm && _farm.IsOpen;
            if (farm && !_farmWasOpen) CloseAll();
            _farmWasOpen = farm;
            if (_farmButton) _farmButton.color = farm ? ChipOn : Chip;

            var s = DragonCare.State;
            var c = DragonCare.Care;
            if (_hungerFill)
            {
                _hungerFill.anchorMax = new Vector2(c.maxHunger > 0 ? Mathf.Clamp01(s.hunger / c.maxHunger) : 0f, 1f);
                _hungerImage.color = CareLogic.IsStarving(s) ? HungerEmpty : CareLogic.IsHungry(s, c) ? HungerLow : HungerOk;
            }
            if (_growthFill) _growthFill.anchorMax = new Vector2(Mathf.Clamp01(CareLogic.StageProgress(s, c)), 1f);
            UpdateGate(s, c);
            UpdatePreview(s, c);
            UpdatePotion(s);
            if (_petButton)
            {
                bool canPet = DragonCare.Upgrades.petSlots > 0;
                if (_petButton.gameObject.activeSelf != canPet) _petButton.gameObject.SetActive(canPet);
            }

            if (_tribeDot)
            {
                var war = s.tribes?.war;
                bool asking = war != null && war.status == WarStatus.Requested;
                _tribeDot.enabled = asking;
                if (asking) _tribeDot.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.15f);
            }
        }

        /// <summary>우리에서 고른 먹이를 먹이면 찰 포만도·성장 (예전 농장 패널 게이지가 하던 것)</summary>
        void UpdatePreview(DragonState s, CareSettings c)
        {
            if (!_hungerGhost) return;
            float satiety = _farm ? _farm.PreviewSatiety : 0f;
            float max = Mathf.Max(1f, c.maxHunger);
            float room = Mathf.Max(0f, c.maxHunger - s.hunger);
            float absorbed = Mathf.Min(room, satiety);
            float xp = (CareLogic.IsStarving(s) ? Mathf.Max(0f, absorbed - c.starvationRecovery) : absorbed) * Mathf.Max(0f, c.feedXpScale);
            _hungerGhost.anchorMax = new Vector2(absorbed > 0f ? Mathf.Clamp01((s.hunger + absorbed) / max) : 0f, 1f);
            _hungerGhostImage.color = satiety > room + 0.5f ? Waste : Ghost;
            _growthGhost.anchorMax = new Vector2(xp > 0f ? FarmPanel.ProgressAt(Mathf.Min(s.growthXp + xp, CareLogic.XpCap(s, c)), s.stage, c) : 0f, 1f);
        }

        void Toggle(Popup p)
        {
            var next = _open == p ? null : p;
            if (next != null) CloseFarm();
            _open = next;
            foreach (var x in _popups) Show(x, x == next);
        }

        static void Show(Popup p, bool on)
        {
            p.group.alpha = on ? 1f : 0f;
            p.group.blocksRaycasts = p.group.interactable = on;
            if (p.button) p.button.color = on ? ChipOn : Chip;
        }

        // ───────── 도우미 ─────────

        Popup NewPopup(string name, RectTransform hud)
        {
            var rt = NewRect(name, hud);
            Stretch(rt);
            var p = new Popup { group = rt.gameObject.AddComponent<CanvasGroup>() };
            _popups.Add(p);
            Show(p, false);
            return p;
        }

        void Bind(Popup p, Image button)
        {
            p.button = button;
            var b = button.GetComponent<Button>();
            if (!b) b = button.gameObject.AddComponent<Button>();
            b.targetGraphic = button;
            b.onClick.AddListener(() => Toggle(p));
            Show(p, false);
        }

        /// <summary>원래 있던 패널을 팝업 묶음 안으로 옮기고 자리를 잡는다 (크기는 그대로)</summary>
        static void Adopt(Transform t, Popup p, Vector2 anchor, Vector2 pos, Vector2 pivot)
        {
            if (!t) return;
            var rt = (RectTransform)t;
            rt.SetParent(p.group.transform, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
        }

        static Vector2 SlotPos(int index) => new Vector2(Margin + index * (ButtonSize + ButtonGap), Margin);

        Image MakeRound(RectTransform parent, string name, int slot, Sprite icon)
        {
            var img = NewRect(name, parent).gameObject.AddComponent<Image>();
            Place(img.rectTransform, new Vector2(0, 0), SlotPos(slot), new Vector2(ButtonSize, ButtonSize), new Vector2(0, 0));
            img.sprite = _round;
            img.color = Chip;
            var ic = NewRect("Icon", img.rectTransform).gameObject.AddComponent<Image>();
            ic.rectTransform.sizeDelta = Vector2.one * ButtonSize * 0.6f;
            ic.sprite = icon;
            ic.preserveAspect = true;
            ic.raycastTarget = false;
            ic.enabled = icon;
            return img;
        }

        /// <summary>씬에 있던 아이콘 버튼(우리·도감)을 둥글게 바꿔 버튼 줄로 옮긴다</summary>
        void MoveRound(Transform t, int slot)
        {
            if (!t) return;
            var rt = (RectTransform)t;
            Place(rt, new Vector2(0, 0), SlotPos(slot), new Vector2(ButtonSize, ButtonSize), new Vector2(0, 0));
            var img = t.GetComponent<Image>();
            if (img)
            {
                img.sprite = _round;
                img.type = Image.Type.Simple;
                img.color = Chip;
            }
            var icon = t.Find("Icon") as RectTransform;
            if (icon) icon.sizeDelta = Vector2.one * ButtonSize * 0.6f;
        }

        Button MakeTextButton(RectTransform parent, string text, Vector2 pos, Vector2 size, int fontSize)
        {
            var img = NewRect(text, parent).gameObject.AddComponent<Image>();
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, size, new Vector2(0.5f, 0.5f));
            img.color = new Color(0.22f, 0.25f, 0.32f, 0.95f);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var label = MakeLabel(img.rectTransform, text, fontSize);
            Stretch(label.rectTransform);
            return b;
        }

        Text MakeLabel(RectTransform parent, string text, int fontSize)
        {
            var t = NewRect("Text", parent).gameObject.AddComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.text = text;
            t.raycastTarget = false;
            return t;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        /// <summary>둥근 버튼·알약 모양 게이지에 쓰는 원 (가장자리를 늘려 쓰면 알약 모양이 된다)</summary>
        static Sprite RoundSprite()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            float r = n * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d));
            }
            tex.SetPixels32(px);
            tex.Apply();
            float b = r - 1f;
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }
    }
}
