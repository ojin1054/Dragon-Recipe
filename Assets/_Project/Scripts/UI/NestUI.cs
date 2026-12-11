using System;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 둥지 화면: 허기·성장 표시, 능력치, 지난 비행 결과, 비행 나가기. (기분은 드래곤 머리 위 말풍선: NestMoodBubble)
    /// </summary>
    public class NestUI : MonoBehaviour
    {
        public GameConfig config;

        public Text titleText;
        public Image hungerFill;
        public Text hungerLabel;
        public Image growthFill;
        public Text growthLabel;
        [Tooltip("예전 기분 아이콘 칸. 기분은 이제 드래곤 머리 위 말풍선(NestMoodBubble)에 나오고, 이 칸 자리에는 능력치가 온다")]
        public IconFlow statusIcons;
        [Tooltip("지난 비행 결과를 아이콘으로")]
        public IconFlow reportIcons;
        [Tooltip("능력치 (힘·스태미나·체력·공격력). 비우면 상태 아이콘 아래에 만든다")]
        public IconFlow statsIcons;
        public UIIconSet icons;
        public Button flyButton;
        [Tooltip("성체가 되면 나타나는 새 알 버튼 (두 번 눌러야 부화)")]
        public Button eggButton;

        [Header("디버그 (에디터 / 개발 빌드에서만 보임)")]
        public GameObject debugRoot;
        public Button debugAdvanceButton;
        public Button debugResetButton;
        public Text debugResetLabel;

        static readonly Color HungerOk = new Color(0.55f, 0.85f, 0.4f);
        static readonly Color HungerLow = new Color(1f, 0.75f, 0.3f);
        static readonly Color HungerEmpty = new Color(1f, 0.4f, 0.35f);

        float _resetConfirmUntil;
        float _eggConfirmUntil;
        GrowthStage _shownStage;
        FlightCareReport _shownReport;
        int _shownFlights = -1;
        string _statsKey;

        void OnDestroy() => DevMode.Changed -= ShowDebugRoot;

        // 디버그 버튼 묶음은 개발자 모드에서만 보인다
        void ShowDebugRoot(bool on)
        {
            if (debugRoot) debugRoot.SetActive(on);
        }

        void Awake()
        {
            DragonCare.EnsureLoaded(config);
            if (flyButton) flyButton.onClick.AddListener(SceneFlow.GoToFlight);
            if (debugAdvanceButton) debugAdvanceButton.onClick.AddListener(() => DragonCare.DebugAdvanceHours(1f));
            if (debugResetButton) debugResetButton.onClick.AddListener(OnResetPressed);
            if (eggButton) eggButton.onClick.AddListener(OnEggPressed);
            ShowDebugRoot(DevMode.Enabled);
            DevMode.Changed += ShowDebugRoot;
            if (DragonCare.IsLoaded) _shownStage = DragonCare.State.stage;
            if (!statsIcons && statusIcons) statsIcons = BuildStatsFlow();
            MoveStatsIntoStatusSlot();
        }

        /// <summary>
        /// 기분은 말풍선(배고픔)과 드래곤 몸의 상처(부상)로 보여 주므로, 패널의 기분 칸을 감추고 능력치 줄을 그 자리로 올린다.
        /// 남는 높이만큼 패널도 줄인다.
        /// </summary>
        void MoveStatsIntoStatusSlot()
        {
            if (!statusIcons) return;
            var slot = (RectTransform)statusIcons.transform;
            statusIcons.Clear();
            statusIcons.gameObject.SetActive(false);
            if (!statsIcons) return;
            var stats = (RectTransform)statsIcons.transform;
            if (stats.parent != slot.parent) return;
            stats.pivot = new Vector2(slot.pivot.x, 1f);
            stats.anchoredPosition = slot.anchoredPosition + new Vector2(0f, slot.sizeDelta.y * (1f - slot.pivot.y));
            float freed = slot.sizeDelta.y - stats.sizeDelta.y - 14f;
            var panel = slot.parent as RectTransform;
            if (panel && panel.GetComponent<Image>() && freed > 0f && panel.anchorMin.y == panel.anchorMax.y)
            {
                // 위쪽 가장자리는 그대로 두고 아래를 줄인다
                float top = panel.anchoredPosition.y + panel.sizeDelta.y * (1f - panel.pivot.y);
                panel.sizeDelta -= new Vector2(0f, freed);
                panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, top - panel.sizeDelta.y * (1f - panel.pivot.y));
            }
        }

        IconFlow BuildStatsFlow()
        {
            var src = (RectTransform)statusIcons.transform;
            var go = new GameObject("StatsIcons", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(src.parent, false);
            rt.anchorMin = src.anchorMin;
            rt.anchorMax = src.anchorMax;
            rt.pivot = new Vector2(src.pivot.x, 1f);
            rt.sizeDelta = new Vector2(src.sizeDelta.x, 56f);
            // 상태 아이콘 칸 바로 아래
            rt.anchoredPosition = src.anchoredPosition + new Vector2(0f, -src.sizeDelta.y * src.pivot.y - 6f);
            var flow = go.AddComponent<IconFlow>();
            flow.font = statusIcons.font;
            flow.fontSize = 30;
            flow.iconSize = 42f;
            flow.textColor = statusIcons.textColor;
            flow.alignment = statusIcons.alignment;
            return flow;
        }

        void OnResetPressed()
        {
            if (Time.unscaledTime < _resetConfirmUntil)
            {
                DragonCare.ResetSave();
                _resetConfirmUntil = 0f;
                _shownStage = DragonCare.State.stage;
                return;
            }
            _resetConfirmUntil = Time.unscaledTime + 3f; // 3초 안에 한 번 더 누르면 초기화
        }

        /// <summary>새 알: 3초 안에 한 번 더 눌러야 부화 (실수로 누르지 않게, 첫 번째에는 알이 흔들림)</summary>
        void OnEggPressed()
        {
            if (Time.unscaledTime < _eggConfirmUntil)
            {
                _eggConfirmUntil = 0f;
                if (DragonCare.HatchNewEgg())
                {
                    _shownStage = DragonCare.State.stage;
                }
                return;
            }
            _eggConfirmUntil = Time.unscaledTime + 3f;
        }

        void UpdateEggButton(DragonState s)
        {
            if (!eggButton) return;
            bool adult = s.stage == GrowthStage.Adult;
            if (eggButton.gameObject.activeSelf != adult) eggButton.gameObject.SetActive(adult);
            if (!adult) return;
            bool armed = Time.unscaledTime < _eggConfirmUntil;
            var t = eggButton.transform;
            t.localRotation = armed ? Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * 25f) * 12f) : Quaternion.identity;
            t.localScale = Vector3.one * (armed ? 1.12f : 1f + Mathf.Sin(Time.unscaledTime * 2f) * 0.03f);
        }

        void Update()
        {
            if (!DragonCare.IsLoaded) DragonCare.EnsureLoaded(config); // 다른 곳에서 상태를 비웠으면 다시 읽는다
            if (!DragonCare.IsLoaded) return;
            DragonCare.Tick();
            var s = DragonCare.State;
            var c = DragonCare.Care;

            if (s.stage != _shownStage)
            {
                _shownStage = s.stage;
            }

            if (titleText) titleText.text = CareLogic.StageName(s.stage); // 해츨링 → 드레이크 → 드래곤

            float h = c.maxHunger > 0 ? s.hunger / c.maxHunger : 0f;
            if (hungerFill)
            {
                hungerFill.fillAmount = h;
                hungerFill.color = CareLogic.IsStarving(s) ? HungerEmpty : CareLogic.IsHungry(s, c) ? HungerLow : HungerOk;
            }
            if (hungerLabel)
            {
                string eta = s.hunger > 0 && c.hungerDecayPerHour > 0
                    ? $" · {FormatHours(s.hunger / c.hungerDecayPerHour)} 뒤 굶주림"
                    : "";
                hungerLabel.text = $"포만도 {h * 100f:0}%{eta}";
            }

            if (growthFill) growthFill.fillAmount = CareLogic.StageProgress(s, c);
            if (growthLabel)
            {
                growthLabel.text = s.stage switch
                {
                    GrowthStage.Hatchling => $"성장 {s.growthXp:0} / {c.xpToJuvenile:0}  → 드레이크",
                    GrowthStage.Juvenile => $"성장 {s.growthXp:0} / {c.xpToAdult:0}  → 드래곤",
                    _ => "다 자랐어요!"
                };
            }

            RefreshStatsIcons();
            UpdateEggButton(s);
            RefreshReportIcons(s);

            if (debugResetLabel)
                debugResetLabel.text = Time.unscaledTime < _resetConfirmUntil ? "한 번 더 누르면 초기화" : "저장 초기화";
        }

        // 아이콘은 GameObject를 만들기 때문에, 내용이 바뀔 때만 다시 그린다
        /// <summary>힘 · 스태미나 · 체력 · 공격력 (굶주림·버프 반영)</summary>
        void RefreshStatsIcons()
        {
            if (!statsIcons || !icons) return;
            var st = CareStats.Current();
            var ds = DragonCare.State;
            string key = $"{st.strength:0}|{st.stamina:0}|{st.health:0}|{st.attack:0}|{ds.stage}|{ds.boltLearned}{ds.boltProgress}|{ds.breathLearned}{ds.breathProgress}|{ds.elementLocked}{ds.element}|{ds.TotalTraits > 0f}";
            if (key == _statsKey) return;
            _statsKey = key;

            statsIcons.Clear();
            statsIcons.AddRow()
                .Icon(icons.strength).Text($"{st.strength:0}").Gap(18f)
                .Icon(icons.stamina).Text($"{st.stamina:0}").Gap(18f)
                .Icon(icons.heart).Text($"{st.health:0}").Gap(18f)
                .Icon(icons.claw).Text($"{st.attack:0}");
            SkillLearnRow(ds);
        }

        static readonly Color SkillFaded = new Color(1f, 1f, 1f, 0.4f);
        static readonly Color SkillDone = new Color(1f, 0.85f, 0.3f);

        /// <summary>
        /// 볼트·브레스 수련 (R-405): 배웠으면 체크, 수련 중이면 흐린 아이콘과 센 수, 아직 못 하는 단계면 흐린 아이콘과 금지 표시.
        /// 브레스는 드레이크부터 보인다
        /// </summary>
        void SkillLearnRow(DragonState s)
        {
            var c = DragonCare.Care;
            var elem = SkillLearning.Element(s, out var t) ? icons.Trait(t) : icons.meat;
            var row = statsIcons.AddRow();
            if (s.boltLearned) row.Icon(elem, 1f, SkillDone).Icon(icons.check);
            else row.Icon(elem, 1f, SkillFaded).Text($"{s.boltProgress}/{c.boltQuestGoal}");
            if (s.stage < GrowthStage.Juvenile) return;
            row.Gap(28f);
            if (s.breathLearned) row.Icon(elem, 1f, SkillDone).Icon(icons.wind, 1f, SkillDone).Icon(icons.check);
            else if (!s.boltLearned) row.Icon(elem, 1f, SkillFaded).Icon(icons.wind, 1f, SkillFaded).Icon(icons.no);
            else row.Icon(elem, 1f, SkillFaded).Icon(icons.wind, 1f, SkillFaded).Text($"{s.breathProgress}/{c.breathQuestGoal}");
        }

        void RefreshReportIcons(DragonState s)
        {
            if (!reportIcons || !icons) return;
            var r = DragonCare.LastFlightReport;
            if (r == _shownReport && s.totalFlights == _shownFlights) return;
            _shownReport = r;
            _shownFlights = s.totalFlights;

            reportIcons.Clear();
            if (r != null)
            {
                reportIcons.AddRow().Icon(icons.wing, 1.2f); // 지난 비행
                CareIcons.Report(reportIcons, icons, r);
            }
            else
            {
                reportIcons.AddRow().Icon(icons.wing).Text($"x{s.totalFlights}"); // 총 비행 횟수
            }
        }

        static string FormatHours(float hours)
        {
            var t = TimeSpan.FromHours(hours);
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}시간 {t.Minutes}분" : $"{t.Minutes}분";
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) DragonCare.Save();
        }

        void OnApplicationQuit() => DragonCare.Save();
    }
}
