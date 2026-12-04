using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 일시정지 메뉴. 다른 게임처럼 단계별로 들어간다:
    /// <code>
    /// 일시정지   계속하기 / 처음부터 다시 날기 / 설정 / 비행 포기 (둥지로) / 게임 종료
    /// └ 설정     조작 / 그래픽 (<see cref="SettingsMenu"/>, 둥지 화면과 같은 것)
    /// </code>
    /// Esc·P·패드 Start 또는 화면 오른쪽 위 버튼으로 연다.
    /// 설정 버튼과 설정 화면의 "설정" 제목을 이어서 5번 누르면 개발자 모드가 켜지고 꺼진다 (<see cref="DevMode"/>).
    /// 씬에는 첫 화면 상자와 버튼 몇 개만 있고, 설정 화면은 실행 중에 첫 상자를 본떠 만든다.
    /// 모바일 뒤로가기: 한 단계씩 뒤로, 메뉴가 닫혀 있으면 → 메뉴 열기, 첫 화면에서 → 게임 종료 팝업 (<see cref="ExitConfirmPopup"/>).
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public DragonInput input;
        public FlightSession session;
        public GameObject panel;
        [Tooltip("화면에 항상 떠 있는 일시정지 버튼 (모바일용, PC에서도 클릭 가능)")]
        public Button pauseButton;
        public Button resumeButton;
        [Tooltip("예전 씬의 상/하 반전 버튼. 이제 설정 → 조작 안에 있어 첫 화면에서는 감춘다")]
        public Button invertButton;
        public Text invertLabel;
        public Button restartButton;
        [Tooltip("비행을 포기하고 둥지 씬으로 (잡은 먹이는 사라짐)")]
        public Button nestButton;
        [Tooltip("조이스틱 설정 열기 (설정 → 조작 안). 실행 중에 채운다")]
        public Button stickButton;
        public JoystickSettingsPanel stickPanel;
        [Tooltip("게임 종료 (확인 팝업). 비어 있으면 실행 중에 만든다")]
        public Button quitButton;

        static readonly Color QuitColor = new Color(0.85f, 0.4f, 0.32f);

        RectTransform _mainBox;
        Button _settingsButton;

        public SettingsMenu Settings { get; private set; }
        public Button SettingsButton => _settingsButton;
        /// <summary>지금 보이는 화면 깊이 (0 = 첫 화면, 1 = 설정, 2 = 조작·그래픽)</summary>
        public int Depth => Settings ? Settings.Depth : 0;
        /// <summary>모바일 뒤로가기 한 번 (테스트용)</summary>
        public bool PressBack() => HandleBack();

        void Awake()
        {
            Build();
            if (pauseButton) pauseButton.onClick.AddListener(GamePause.Toggle);
            if (resumeButton) resumeButton.onClick.AddListener(() => GamePause.Set(false));
            if (restartButton) restartButton.onClick.AddListener(Restart);
            if (nestButton) nestButton.onClick.AddListener(SceneFlow.GoToNest);
            if (quitButton) quitButton.onClick.AddListener(ExitConfirmPopup.Show);
            if (panel) panel.SetActive(false);
        }

        void OnEnable()
        {
            GamePause.Changed += OnPauseChanged;
            if (input) input.PausePressed += OnPausePressed;
            ExitConfirmPopup.AddBackHandler(HandleBack);
        }

        void OnDisable()
        {
            GamePause.Changed -= OnPauseChanged;
            if (input) input.PausePressed -= OnPausePressed;
            ExitConfirmPopup.RemoveBackHandler(HandleBack);
        }

        void OnDestroy()
        {
            // 씬을 나갈 때 멈춘 채로 남지 않게
            GamePause.Set(false);
        }

        // 종료 팝업이 떠 있는 동안은 메뉴를 여닫지 않는다 (팝업 뒤에서 게임이 풀리지 않게)
        void OnPausePressed()
        {
            if (!ExitConfirmPopup.IsOpen && !SettingsMenu.CapturingKey) GamePause.Toggle();
        }

        /// <summary>모바일 뒤로가기 한 단계. 첫 화면에서는 false (→ 종료 팝업)</summary>
        bool HandleBack()
        {
            if (SettingsMenu.CapturingKey) return true;
            if (!GamePause.IsPaused)
            {
                GamePause.Set(true);
                return true;
            }
            return Settings && Settings.HandleBack();
        }

        void OnPauseChanged(bool paused)
        {
            if (!paused) ShowFirstPage();
            if (panel) panel.SetActive(paused);
            if (pauseButton) pauseButton.gameObject.SetActive(!paused);
            if (paused) Select(resumeButton);
            else if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        }

        void OpenSettings()
        {
            if (!Settings) return;
            _mainBox.gameObject.SetActive(false);
            Settings.Open();
        }

        void ShowFirstPage()
        {
            if (Settings) Settings.Close();
            if (_mainBox) _mainBox.gameObject.SetActive(true);
        }

        // ───────── 만들기 ─────────

        void Build()
        {
            var template = resumeButton ? resumeButton : invertButton;
            _mainBox = template ? template.transform.parent as RectTransform : null;
            if (!_mainBox || !panel) return;

            // 예전 씬: 안내 글("Esc / P / 패드 Start 로 열고 닫기")과 첫 화면의 상/하 반전은 감춘다
            var hint = _mainBox.Find("Hint");
            if (hint) hint.gameObject.SetActive(false);
            if (invertButton) invertButton.gameObject.SetActive(false);

            if (!quitButton) quitButton = Clone(template, "QuitButton", "게임 종료", QuitColor);
            _settingsButton = Clone(template, "SettingsButton", "설정", null);
            SettingsMenu.Layout(_mainBox, resumeButton, restartButton, _settingsButton, nestButton, quitButton);

            // 설정 화면: 첫 화면 상자를 본뜬다. 조이스틱 설정은 줄이 많아 본뜰 때만 상자를 760 이상으로 둔다
            var like = _mainBox;
            float keep = like.sizeDelta.y;
            like.sizeDelta = new Vector2(like.sizeDelta.x, Mathf.Max(keep, 760f));
            Settings = SettingsMenu.Build((RectTransform)panel.transform, template, like);
            like.sizeDelta = new Vector2(like.sizeDelta.x, keep);

            Settings.Closed += () =>
            {
                _mainBox.gameObject.SetActive(true);
                Select(_settingsButton);
            };
            _settingsButton.onClick.AddListener(OpenSettings);
            // 설정 버튼 → 설정 화면 제목까지 이어서 5번 누르면 개발자 모드 켜짐/꺼짐
            _settingsButton.onClick.AddListener(() => DevMode.Tap());
            stickButton = Settings.StickButton;
            stickPanel = Settings.StickPanel;
        }

        Button Clone(Button template, string name, string label, Color? color)
        {
            var b = JoystickSettingsPanel.Clone(template, _mainBox, name, Vector2.zero, ((RectTransform)template.transform).sizeDelta, label, out _);
            if (color.HasValue && b.targetGraphic is Image img) img.color = color.Value;
            return b;
        }

        void Restart()
        {
            GamePause.Set(false);
            if (session) session.ResetFlight();
        }

        static void Select(Selectable b)
        {
            if (b && b.gameObject.activeInHierarchy && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(b.gameObject);
        }
    }
}
