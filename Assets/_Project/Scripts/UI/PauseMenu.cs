using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 일시정지 메뉴: 계속하기 / 상·하 반전 / 다시 날기 / 둥지로 돌아가기 / 조이스틱 설정 / 게임 종료.
    /// Esc·P·패드 Start 또는 화면 오른쪽 위 버튼으로 연다.
    /// 모바일 뒤로가기: 조이스틱 설정 → 메뉴로, 메뉴가 닫혀 있으면 → 메뉴 열기, 메뉴에서 → 게임 종료 팝업 (<see cref="ExitConfirmPopup"/>).
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public DragonInput input;
        public FlightSession session;
        public GameObject panel;
        [Tooltip("화면에 항상 떠 있는 일시정지 버튼 (모바일용, PC에서도 클릭 가능)")]
        public Button pauseButton;
        public Button resumeButton;
        public Button invertButton;
        public Text invertLabel;
        public Button restartButton;
        [Tooltip("비행을 포기하고 둥지 씬으로 (잡은 먹이는 사라짐)")]
        public Button nestButton;
        [Tooltip("조이스틱 설정 열기. 비어 있으면 실행 중에 만든다")]
        public Button stickButton;
        public JoystickSettingsPanel stickPanel;
        [Tooltip("게임 종료 (확인 팝업). 비어 있으면 실행 중에 만든다")]
        public Button quitButton;

        static readonly Color QuitColor = new Color(0.85f, 0.4f, 0.32f);

        void Awake()
        {
            // 예전에 만든 씬: 메뉴 상자를 늘려 '조이스틱 설정' · '게임 종료' 버튼을 더한다
            bool added = false;
            if (!stickButton) added |= stickButton = AddButtonBelow("StickSettingsButton", "조이스틱 설정", null);
            if (!quitButton) added |= quitButton = AddButtonBelow("QuitButton", "게임 종료", QuitColor);
            if (added) CompactMenu();
            if (stickButton && !stickPanel) BuildStickPanel();
            if (stickButton && stickPanel) stickButton.onClick.AddListener(stickPanel.Open);
            if (quitButton) quitButton.onClick.AddListener(ExitConfirmPopup.Show);
            if (pauseButton) pauseButton.onClick.AddListener(GamePause.Toggle);
            if (resumeButton) resumeButton.onClick.AddListener(() => GamePause.Set(false));
            if (invertButton) invertButton.onClick.AddListener(ToggleInvert);
            if (restartButton) restartButton.onClick.AddListener(Restart);
            if (nestButton) nestButton.onClick.AddListener(SceneFlow.GoToNest);
            if (panel) panel.SetActive(false);
        }

        void OnEnable()
        {
            GamePause.Changed += OnPauseChanged;
            if (input) input.PausePressed += OnPausePressed;
            ExitConfirmPopup.AddBackHandler(HandleBack);
            RefreshInvertLabel();
        }

        void OnDisable()
        {
            GamePause.Changed -= OnPauseChanged;
            if (input) input.PausePressed -= OnPausePressed;
            ExitConfirmPopup.RemoveBackHandler(HandleBack);
        }

        // 종료 팝업이 떠 있는 동안은 메뉴를 여닫지 않는다 (팝업 뒤에서 게임이 풀리지 않게)
        void OnPausePressed()
        {
            if (!ExitConfirmPopup.IsOpen) GamePause.Toggle();
        }

        /// <summary>모바일 뒤로가기 한 단계: 조이스틱 설정 → 메뉴, 게임 중 → 메뉴 열기. 메뉴에서는 false (→ 종료 팝업)</summary>
        bool HandleBack()
        {
            if (stickPanel && stickPanel.IsMoving)
            {
                stickPanel.EndMove();
                return true;
            }
            if (stickPanel && stickPanel.IsOpen)
            {
                stickPanel.Close();
                return true;
            }
            if (!GamePause.IsPaused)
            {
                GamePause.Set(true);
                return true;
            }
            return false;
        }

        void OnDestroy()
        {
            // 씬을 나갈 때 멈춘 채로 남지 않게
            GamePause.Set(false);
        }

        void OnPauseChanged(bool paused)
        {
            if (!paused && stickPanel) stickPanel.ResetView();
            if (panel) panel.SetActive(paused);
            if (pauseButton) pauseButton.gameObject.SetActive(!paused);
            RefreshInvertLabel();
            if (paused && resumeButton && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
            else if (!paused && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>메뉴 상자를 한 줄 늘리고 맨 아래에 버튼을 하나 더한다 (상/하 반전 버튼을 복제)</summary>
        Button AddButtonBelow(string name, string label, Color? color)
        {
            if (!invertButton || !panel) return null;
            var box = invertButton.transform.parent as RectTransform;
            if (!box) return null;

            const float extra = 120f;
            box.sizeDelta += new Vector2(0f, extra);
            foreach (RectTransform child in box)
            {
                if (!child.GetComponent<Button>()) continue;
                if (child.anchorMin == new Vector2(0.5f, 0.5f) && child.anchorMax == child.anchorMin)
                    child.anchoredPosition += new Vector2(0f, extra * 0.5f);
            }
            float lowest = float.MaxValue;
            foreach (RectTransform child in box)
                if (child.GetComponent<Button>()) lowest = Mathf.Min(lowest, child.anchoredPosition.y);
            var b = JoystickSettingsPanel.Clone(invertButton, box, name,
                new Vector2(0f, lowest - 120f), ((RectTransform)invertButton.transform).sizeDelta, label, out _);
            if (color.HasValue && b.targetGraphic is Image img) img.color = color.Value;
            return b;
        }

        /// <summary>
        /// 버튼이 늘어 상자가 화면(긴 폰은 세로 약 960)을 넘지 않게: 버튼 간격·높이를 줄여 다시 늘어놓는다.
        /// 제목(위)과 아래 글은 상자 가장자리에 붙어 있어 그대로 따라간다.
        /// </summary>
        void CompactMenu()
        {
            var box = invertButton ? invertButton.transform.parent as RectTransform : null;
            if (!box) return;
            var buttons = new System.Collections.Generic.List<RectTransform>();
            foreach (RectTransform child in box)
                if (child.GetComponent<Button>() && child.anchorMin == new Vector2(0.5f, 0.5f) && child.anchorMax == child.anchorMin)
                    buttons.Add(child);
            buttons.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));
            const float step = 104f, height = 92f, top = 150f, bottom = 90f;
            float h = top + buttons.Count * step + bottom;
            if (h >= box.sizeDelta.y) return;
            box.sizeDelta = new Vector2(box.sizeDelta.x, h);
            float y = h * 0.5f - top - step * 0.5f;
            foreach (var b in buttons)
            {
                b.anchoredPosition = new Vector2(b.anchoredPosition.x, y);
                b.sizeDelta = new Vector2(b.sizeDelta.x, height);
                y -= step;
            }
        }

        /// <summary>조이스틱 설정 상자 (메뉴 상자와 같은 크기)</summary>
        void BuildStickPanel()
        {
            if (!invertButton || !panel) return;
            var box = invertButton.transform.parent as RectTransform;
            var dim = panel.transform as RectTransform;
            if (box && dim) stickPanel = JoystickSettingsPanel.Build(dim, box, invertButton);
        }

        void ToggleInvert()
        {
            if (!input) return;
            input.InvertPitch = !input.InvertPitch;
            RefreshInvertLabel();
        }

        void RefreshInvertLabel()
        {
            if (invertLabel && input)
                invertLabel.text = input.InvertPitch ? "상/하 반전: 켜짐" : "상/하 반전: 꺼짐";
        }

        void Restart()
        {
            GamePause.Set(false);
            if (session) session.ResetFlight();
        }
    }
}
