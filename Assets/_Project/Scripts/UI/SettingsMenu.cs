using System;
using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 설정 화면 (일시정지 메뉴와 둥지 화면이 같이 쓴다). 단계별로 들어간다:
    /// <code>
    /// 설정        조작 / 그래픽 / 돌아가기
    /// ├ 조작      상/하 반전 / 조이스틱 / 키 설정(PC) / 진동 / 에임 표시 / 돌아가기
    /// │ ├ 조이스틱 (<see cref="JoystickSettingsPanel"/>)
    /// │ └ 키 설정  키 10개 (두 줄) / 기본값으로 / 돌아가기 (<see cref="KeyBindings"/>)
    /// └ 그래픽    성능 − + / 시야 거리 − + / 화면 흔들림 / 기본값으로 / 돌아가기
    /// </code>
    /// 실행 중에 <see cref="Build"/>로 만든다. 버튼은 주어진 버튼을 복제하고, 상자는 주어진 상자 모양을 본뜬다.
    /// 설정에서 "돌아가기"로 나가면 <see cref="Closed"/>.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        static readonly Color BackColor = new Color(0.55f, 0.8f, 1f);
        const float Step = 112f, ButtonHeight = 96f, ButtonWidth = 480f, Top = 160f, Bottom = 70f;

        class Page
        {
            public GameObject box;
            public Button first;
            /// <summary>이 화면으로 들어온 버튼 (돌아가면 고른다)</summary>
            public Button from;
        }

        Button _template;
        RectTransform _boxLike;
        Page _settings, _controls, _graphics, _keys;
        readonly Stack<Page> _stack = new Stack<Page>();
        Text _invertLabel, _qualityLabel, _viewLabel, _shakeLabel, _vibrationLabel, _aimLabel;
        readonly List<(KeyBindings.Key key, Text label)> _keyLabels = new List<(KeyBindings.Key, Text)>();
        static int _captureEndFrame = -1;
        static int _capturers;

        /// <summary>키 설정에서 새 버튼을 기다리는 중이거나 이번 프레임에 막 끝남 (그 Esc로 메뉴가 닫히지 않게)</summary>
        public static bool CapturingKey => _capturers > 0 || Time.frameCount == _captureEndFrame;

        /// <summary>새 버튼을 기다리는 중인 키 (없으면 null)</summary>
        KeyBindings.Key? _capturing;
        IDisposable _captureListener;
        GameObject _captureBlocker;

        /// <summary>설정을 다 빠져나옴 (부른 쪽이 자기 화면을 다시 보인다)</summary>
        public event Action Closed;

        public JoystickSettingsPanel StickPanel { get; private set; }
        public bool IsOpen => _stack.Count > 0 || (StickPanel && StickPanel.IsOpen);
        /// <summary>보이는 깊이 (0 = 닫힘, 1 = 설정, 2 = 조작·그래픽)</summary>
        public int Depth => _stack.Count;

        public Button ControlsButton { get; private set; }
        public Button GraphicsButton { get; private set; }
        public Button InvertButton { get; private set; }
        public Button StickButton { get; private set; }
        public Button QualityLess { get; private set; }
        public Button QualityMore { get; private set; }
        public Button ViewLess { get; private set; }
        public Button ViewMore { get; private set; }
        public Button ShakeButton { get; private set; }
        public Button VibrationButton { get; private set; }
        /// <summary>에임 표시 켜기/끄기 (R-356)</summary>
        public Button AimButton { get; private set; }
        /// <summary>마우스 조작 켜기/끄기 (모바일에는 없다)</summary>
        /// <summary>키 설정 화면을 여는 버튼 (PC에서만)</summary>
        public Button KeysButton { get; private set; }

        void OnEnable()
        {
            // 꺼져 있던 캔버스를 켤 때 덮어쓰기 설정이 풀릴 수 있어 켤 때마다 다시 건다
            BringToFront((RectTransform)transform);
            GameOptions.Changed += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            GameOptions.Changed -= Refresh;
            StopCapture();
        }

        // ───────── 열고 닫기 ─────────

        /// <summary>설정 첫 화면을 연다</summary>
        public void Open()
        {
            HideAll();
            _stack.Clear();
            Push(_settings, null);
        }

        /// <summary>어디에 있든 바로 닫는다 (Closed는 부르지 않는다)</summary>
        public void Close()
        {
            if (StickPanel) StickPanel.ResetView();
            HideAll();
            _stack.Clear();
        }

        /// <summary>뒤로가기 한 단계. 열려 있지 않으면 false</summary>
        public bool HandleBack()
        {
            if (StickPanel && StickPanel.IsMoving)
            {
                StickPanel.EndMove();
                return true;
            }
            if (StickPanel && StickPanel.IsOpen)
            {
                StickPanel.Close();
                Select(StickButton);
                return true;
            }
            if (_stack.Count == 0) return false;
            Back();
            return true;
        }

        void Push(Page page, Button from)
        {
            if (_stack.Count > 0) _stack.Peek().box.SetActive(false);
            page.from = from;
            _stack.Push(page);
            page.box.SetActive(true);
            Refresh();
            Select(page.first);
        }

        void Back()
        {
            StopCapture();
            var page = _stack.Pop();
            page.box.SetActive(false);
            if (_stack.Count > 0)
            {
                _stack.Peek().box.SetActive(true);
                Select(page.from);
            }
            else
            {
                Closed?.Invoke();
            }
        }

        void HideAll()
        {
            StopCapture();
            foreach (var p in new[] { _settings, _controls, _graphics, _keys })
                if (p?.box) p.box.SetActive(false);
        }

        // ───────── 만들기 ─────────

        /// <summary>
        /// <paramref name="root"/>(화면을 덮는 판) 아래에 설정 화면을 만든다.
        /// <paramref name="template"/>: 복제할 버튼, <paramref name="boxLike"/>: 본뜰 상자 (제목 글자 "Title"이 있으면 그것도 본뜬다).
        /// </summary>
        public static SettingsMenu Build(RectTransform root, Button template, RectTransform boxLike)
        {
            BringToFront(root);
            var menu = root.gameObject.AddComponent<SettingsMenu>();
            menu._template = template;
            menu._boxLike = boxLike;
            menu.BuildPages(root);
            return menu;
        }

        /// <summary>설정 화면을 그리는 순서: 화면의 모든 버튼·HUD(0~500) 위, 종료 팝업(1000)·로딩 화면(2000) 아래</summary>
        public const int SortingOrder = 900;

        /// <summary>
        /// 설정을 덮는 판에 따로 캔버스를 달아 맨 앞에 그린다. 같은 캔버스 안 형제 순서만으로는
        /// 다른 캔버스에 있는 버튼(펫·종족·조이스틱 등)이 설정 위로 올라오기 때문이다.
        /// </summary>
        static void BringToFront(RectTransform root)
        {
            var canvas = root.GetComponent<Canvas>();
            if (!canvas) canvas = root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;
            if (!root.GetComponent<GraphicRaycaster>()) root.gameObject.AddComponent<GraphicRaycaster>();
        }

        void BuildPages(RectTransform root)
        {
            _settings = NewPage(root, "Settings", "설정");
            MakeDevTapTarget(_settings);
            ControlsButton = NewButton(Box(_settings), "Controls", "조작", null);
            GraphicsButton = NewButton(Box(_settings), "Graphics", "그래픽", null);
            var settingsBack = NewButton(Box(_settings), "Back", "돌아가기", BackColor);
            _settings.first = ControlsButton;

            _controls = NewPage(root, "Controls", "조작");
            InvertButton = NewButton(Box(_controls), "InvertPitch", "", null);
            _invertLabel = InvertButton.GetComponentInChildren<Text>(true);
            StickButton = NewButton(Box(_controls), "StickSettingsButton", "조이스틱", null);
            if (!Application.isMobilePlatform)
                KeysButton = NewButton(Box(_controls), "KeyBindings", "키 설정", null);
            VibrationButton = NewButton(Box(_controls), "Vibration", "", null);
            _vibrationLabel = VibrationButton.GetComponentInChildren<Text>(true);
            AimButton = NewButton(Box(_controls), "AimMark", "", null);
            _aimLabel = AimButton.GetComponentInChildren<Text>(true);
            var controlsBack = NewButton(Box(_controls), "Back", "돌아가기", BackColor);
            _controls.first = InvertButton;

            _graphics = NewPage(root, "Graphics", "그래픽");
            var quality = NewButton(Box(_graphics), "Quality", "", null);
            BuildStepper(quality, out _qualityLabel, out var qLess, out var qMore);
            var view = NewButton(Box(_graphics), "ViewDistance", "", null);
            BuildStepper(view, out _viewLabel, out var vLess, out var vMore);
            ShakeButton = NewButton(Box(_graphics), "CameraShake", "", null);
            _shakeLabel = ShakeButton.GetComponentInChildren<Text>(true);
            var reset = NewButton(Box(_graphics), "Reset", "기본값으로", null);
            var graphicsBack = NewButton(Box(_graphics), "Back", "돌아가기", BackColor);
            QualityLess = qLess;
            QualityMore = qMore;
            ViewLess = vLess;
            ViewMore = vMore;
            _graphics.first = qMore;

            // 조이스틱 설정: 조작 화면 자리에 뜨고, 돌아가면 조작 화면으로.
            // 줄 수가 많아 조작 화면을 줄이기 전(본뜬 상자 크기)에 만든다
            StickPanel = JoystickSettingsPanel.Build(root, Box(_controls), _template);

            Layout(Box(_settings), ControlsButton, GraphicsButton, settingsBack);
            Layout(Box(_controls), InvertButton, StickButton, KeysButton, VibrationButton, AimButton, controlsBack);
            if (KeysButton)
            {
                BuildKeysPage(root);
                KeysButton.onClick.AddListener(() => Push(_keys, KeysButton));
            }
            Layout(Box(_graphics), quality, view, ShakeButton, reset, graphicsBack);

            ControlsButton.onClick.AddListener(() => Push(_controls, ControlsButton));
            GraphicsButton.onClick.AddListener(() => Push(_graphics, GraphicsButton));
            settingsBack.onClick.AddListener(Back);
            controlsBack.onClick.AddListener(Back);
            graphicsBack.onClick.AddListener(Back);
            InvertButton.onClick.AddListener(() =>
            {
                DragonInput.InvertPitchSetting = !DragonInput.InvertPitchSetting;
                Refresh();
            });
            StickButton.onClick.AddListener(StickPanel.Open);
            VibrationButton.onClick.AddListener(() =>
            {
                GameOptions.Vibration = !GameOptions.Vibration;
                if (GameOptions.Vibration) Haptics.Pulse(0.5f); // 켜면 한 번 울려 확인
            });
            AimButton.onClick.AddListener(() => GameOptions.AimMark = !GameOptions.AimMark);
            qLess.onClick.AddListener(() => GameOptions.Quality--);
            qMore.onClick.AddListener(() => GameOptions.Quality++);
            vLess.onClick.AddListener(() => GameOptions.ViewDistance--);
            vMore.onClick.AddListener(() => GameOptions.ViewDistance++);
            ShakeButton.onClick.AddListener(() => GameOptions.CameraShake = !GameOptions.CameraShake);
            reset.onClick.AddListener(GameOptions.ResetDisplay);

            HideAll();
            Refresh();
        }

        static RectTransform Box(Page p) => (RectTransform)p.box.transform;

        // ───────── 키 설정 ─────────

        const float KeyColumnGap = 24f;

        /// <summary>키 설정 화면: 키 버튼을 두 줄로, 아래에 기본값으로·돌아가기를 나란히</summary>
        void BuildKeysPage(RectTransform root)
        {
            _keys = NewPage(root, "KeyBindings", "키 설정");
            var box = Box(_keys);
            var buttons = new List<Button>();
            foreach (var e in KeyBindings.All)
            {
                var key = e.key;
                var b = NewButton(box, "Key_" + key, "", null);
                _keyLabels.Add((key, b.GetComponentInChildren<Text>(true)));
                b.onClick.AddListener(() => StartCapture(key));
                buttons.Add(b);
            }
            var reset = NewButton(box, "Reset", "기본값으로", null);
            var back = NewButton(box, "Back", "돌아가기", BackColor);
            reset.onClick.AddListener(() =>
            {
                StopCapture();
                KeyBindings.ResetAll();
                Refresh();
            });
            back.onClick.AddListener(Back);
            _keys.first = buttons[0];

            int rows = (buttons.Count + 1) / 2;
            float width = ButtonWidth * 2f + KeyColumnGap + 80f;
            float h = Top + (rows + 1) * Step + Bottom;
            box.sizeDelta = new Vector2(Mathf.Max(box.sizeDelta.x, width), h);
            float x = (ButtonWidth + KeyColumnGap) * 0.5f;
            float y0 = h * 0.5f - Top - Step * 0.5f;
            for (int i = 0; i < buttons.Count; i++)
                Place(buttons[i], new Vector2(i < rows ? -x : x, y0 - (i % rows) * Step));
            Place(reset, new Vector2(-x, y0 - rows * Step));
            Place(back, new Vector2(x, y0 - rows * Step));
        }

        static void Place(Button b, Vector2 pos)
        {
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            var text = rt.GetComponentInChildren<Text>(true);
            if (text) text.rectTransform.sizeDelta = new Vector2(ButtonWidth - 20f, ButtonHeight - 10f);
        }

        /// <summary>키 하나를 고른다: 다음에 누르는 키보드 키나 마우스 버튼이 그 키가 된다 (Esc는 그만두기)</summary>
        void StartCapture(KeyBindings.Key key)
        {
            StopCapture();
            _capturing = key;
            _capturers++;
            // 화면 전체를 덮는 판: 기다리는 동안 누른 클릭이 다른 버튼으로 가지 않게
            _captureBlocker = new GameObject("KeyCaptureBlocker", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)_captureBlocker.transform;
            rt.SetParent(_keys.box.transform.parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();
            _captureBlocker.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);
            _captureListener = InputSystem.onAnyButtonPress.Call(OnCapturedPress);
            Refresh();
        }

        void OnCapturedPress(InputControl c)
        {
            if (_capturing == null) return;
            if (c.device is Keyboard && c.name == "escape")
            {
                StopCapture();
                return;
            }
            if (!KeyBindings.Accepts(c)) return;
            var key = _capturing.Value;
            string path = $"<{(c.device is Mouse ? "Mouse" : "Keyboard")}>/{c.name}";
            StopCapture();
            KeyBindings.Set(key, path);
            Refresh();
        }

        void StopCapture()
        {
            _captureListener?.Dispose();
            _captureListener = null;
            if (_captureBlocker) Destroy(_captureBlocker);
            _captureBlocker = null;
            if (_capturing == null) return;
            _capturing = null;
            _capturers = Mathf.Max(0, _capturers - 1);
            _captureEndFrame = Time.frameCount;
            Refresh();
        }

        /// <summary>설정 화면의 "설정" 제목도 누를 수 있게 한다: 연달아 누르면 개발자 모드 (<see cref="DevMode.Tap"/>)</summary>
        static void MakeDevTapTarget(Page page)
        {
            var title = page.box.transform.Find("Title");
            var text = title ? title.GetComponent<Text>() : null;
            if (!text) return;
            text.raycastTarget = true;
            var b = title.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.targetGraphic = text;
            b.onClick.AddListener(() => DevMode.Tap());
        }

        /// <summary>본뜬 상자 모양의 빈 상자 (제목만)</summary>
        Page NewPage(RectTransform root, string name, string title)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = _boxLike.anchorMin;
            rt.anchorMax = _boxLike.anchorMax;
            rt.pivot = _boxLike.pivot;
            rt.anchoredPosition = _boxLike.anchoredPosition;
            rt.sizeDelta = _boxLike.sizeDelta;
            var src = _boxLike.GetComponent<Image>();
            var img = go.GetComponent<Image>();
            if (src)
            {
                img.color = src.color;
                img.sprite = src.sprite;
                img.type = src.type;
            }

            var srcTitle = _boxLike.Find("Title");
            if (srcTitle)
            {
                var t = Instantiate(srcTitle.gameObject, rt);
                t.name = "Title";
                var text = t.GetComponent<Text>();
                if (text) text.text = title;
            }
            return new Page { box = go };
        }

        Button NewButton(RectTransform box, string name, string label, Color? color)
        {
            var b = JoystickSettingsPanel.Clone(_template, box, name, Vector2.zero, new Vector2(ButtonWidth, ButtonHeight), label, out _);
            if (color.HasValue && b.targetGraphic is Image img) img.color = color.Value;
            return b;
        }

        /// <summary>한 줄 버튼을 "− 글자 +"로 바꾼다: 가운데는 누를 수 없는 이름표, 양 끝에 작은 버튼</summary>
        void BuildStepper(Button row, out Text label, out Button less, out Button more)
        {
            label = row.GetComponentInChildren<Text>(true);
            row.interactable = false;
            row.transition = Selectable.Transition.None;
            var nav = row.navigation;
            nav.mode = Navigation.Mode.None;
            row.navigation = nav;
            if (row.targetGraphic is Image bg) bg.color = new Color(bg.color.r, bg.color.g, bg.color.b, 0.35f);
            if (label)
            {
                label.color = Color.white;
                label.rectTransform.sizeDelta = new Vector2(ButtonWidth - 2f * ButtonHeight - 20f, ButtonHeight - 10f);
            }
            var rt = (RectTransform)row.transform;
            float side = ButtonWidth * 0.5f - ButtonHeight * 0.5f;
            less = JoystickSettingsPanel.Clone(_template, rt, "Less", new Vector2(-side, 0f), new Vector2(ButtonHeight, ButtonHeight), "-", out _);
            more = JoystickSettingsPanel.Clone(_template, rt, "More", new Vector2(side, 0f), new Vector2(ButtonHeight, ButtonHeight), "+", out _);
        }

        /// <summary>버튼을 위에서부터 순서대로 늘어놓고 상자 높이를 맞춘다 (제목은 위 가장자리에 붙어 따라간다)</summary>
        public static void Layout(RectTransform box, params Button[] buttons)
        {
            var list = new List<RectTransform>();
            foreach (var b in buttons)
                if (b) list.Add((RectTransform)b.transform);
            float h = Top + list.Count * Step + Bottom;
            box.sizeDelta = new Vector2(box.sizeDelta.x, h);
            float y = h * 0.5f - Top - Step * 0.5f;
            foreach (var rt in list)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, y);
                rt.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
                var text = rt.GetComponentInChildren<Text>(true);
                if (text && text.transform.parent == rt && rt.Find("Less") == null)
                    text.rectTransform.sizeDelta = new Vector2(ButtonWidth - 20f, ButtonHeight - 10f);
                y -= Step;
            }
        }

        // ───────── 값 ─────────

        void Refresh()
        {
            if (_invertLabel) _invertLabel.text = DragonInput.InvertPitchSetting ? "상/하 반전: 켜짐" : "상/하 반전: 꺼짐";
            if (_qualityLabel) _qualityLabel.text = $"성능: {GameOptions.QualityName}";
            if (QualityLess) QualityLess.interactable = GameOptions.Quality > 0;
            if (QualityMore) QualityMore.interactable = GameOptions.Quality < GameOptions.QualityLevels - 1;
            if (_viewLabel) _viewLabel.text = $"시야 거리: {GameOptions.ViewDistanceName}";
            if (ViewLess) ViewLess.interactable = GameOptions.ViewDistance > 0;
            if (ViewMore) ViewMore.interactable = GameOptions.ViewDistance < GameOptions.ViewDistanceLevels - 1;
            foreach (var (key, label) in _keyLabels)
                if (label) label.text = $"{KeyBindings.Label(key)}: " + (_capturing == key ? "..." : KeyBindings.Display(KeyBindings.Path(key)));
            if (_vibrationLabel) _vibrationLabel.text = GameOptions.Vibration ? "진동: 켜짐" : "진동: 꺼짐";
            if (_aimLabel) _aimLabel.text = GameOptions.AimMark ? "에임 표시: 켜짐" : "에임 표시: 꺼짐";
            if (_shakeLabel) _shakeLabel.text = GameOptions.CameraShake ? "화면 흔들림: 켜짐" : "화면 흔들림: 꺼짐";
        }

        static void Select(Selectable b)
        {
            if (b && b.gameObject.activeInHierarchy && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(b.gameObject);
        }

        // ───────── 톱니 아이콘 ─────────

        /// <summary>설정 버튼에 쓰는 톱니바퀴 (이 8개, 가운데 구멍)</summary>
        public static Sprite GearSprite()
        {
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            float c = n * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - c, dy = y + 0.5f - c;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / c; // 0 ~ 1
                float a = Mathf.Atan2(dy, dx);
                // 이: 8개, 끝이 살짝 둥근 사각파
                float tooth = Mathf.Clamp01((Mathf.Cos(a * 8f) - 0.1f) * 3f);
                float outer = Mathf.Lerp(0.72f, 0.95f, tooth);
                float alpha = Mathf.Clamp01((outer - r) * c) * Mathf.Clamp01((r - 0.3f) * c);
                px[y * n + x] = new Color(1f, 1f, 1f, alpha);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
