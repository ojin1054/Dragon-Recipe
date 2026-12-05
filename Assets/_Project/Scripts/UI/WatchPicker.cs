using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Food;
using DragonRecipe.Upgrades;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 둥지 화면: 목표 동물 펫말(WatchSigns) 하나를 누르면 열리는 창. 그 펫말의 목표 동물을 고른다.
    /// 먹이 아이콘 격자 + 위쪽에 펫말 수만큼의 점(지금 고르는 펫말이 밝게). 동물을 누르면 그 펫말에 정해지고 창이 닫힌다.
    /// 이미 그 펫말의 동물을 다시 누르면 비운다. 바깥을 누르면 그냥 닫힌다.
    /// 아직 못 잡아 본 먹이는 검은 실루엣으로 보인다. 글자는 쓰지 않는다.
    /// 여는 버튼과 팝업 틀은 NestHudLayout이 만든다.
    /// </summary>
    public class WatchPicker : MonoBehaviour
    {
        public static readonly Color WatchColor = new Color(0.45f, 0.95f, 1f);
        static readonly Color Box = new Color(0.08f, 0.1f, 0.14f, 0.97f);
        static readonly Color CardColor = new Color(0.16f, 0.19f, 0.25f, 1f);
        static readonly Color CardDim = new Color(0.1f, 0.11f, 0.15f, 1f);
        static readonly Color Unknown = new Color(0f, 0f, 0f, 0.85f);
        static readonly Color SlotEmpty = new Color(1f, 1f, 1f, 0.18f);

        const float Cell = 112f;
        const int Columns = 7;

        UIIconSet _icons;
        Sprite _round;
        RectTransform _box, _slots, _grid;
        string _shown;

        /// <summary>지금 고르고 있는 펫말 번호 (-1 = 펫말 없이 열림: 예전처럼 켜고 끄기)</summary>
        public int Slot { get; private set; } = -1;
        /// <summary>창을 닫아 달라 (고르기를 마쳤거나 바깥을 눌렀다)</summary>
        public event System.Action Closed;

        /// <summary>slot번째 펫말의 목표를 고르도록 연다</summary>
        public void OpenFor(int slot)
        {
            Slot = slot;
            _shown = null;
        }

        /// <summary>창을 닫는다 (틀을 가진 쪽이 듣고 감춘다)</summary>
        public void Close() => Closed?.Invoke();

        /// <summary>지금 그려진 먹이 칸 (테스트용: 먹이 id → 버튼)</summary>
        public readonly Dictionary<string, Button> Cards = new Dictionary<string, Button>();

        public static WatchPicker Build(Transform parent, UIIconSet icons, Sprite round)
        {
            var go = new GameObject("WatchPicker", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var p = go.AddComponent<WatchPicker>();
            p._icons = icons;
            p._round = round;
            p.BuildFrame();
            return p;
        }

        void BuildFrame()
        {
            // 바깥을 누르면 닫힌다
            var back = NewImage("Backdrop", (RectTransform)transform, null, new Color(0f, 0f, 0f, 0.35f));
            back.raycastTarget = true;
            back.rectTransform.anchorMin = Vector2.zero;
            back.rectTransform.anchorMax = Vector2.one;
            back.rectTransform.offsetMin = back.rectTransform.offsetMax = Vector2.zero;
            var backButton = back.gameObject.AddComponent<Button>();
            backButton.transition = Selectable.Transition.None;
            backButton.onClick.AddListener(Close);

            _box = NewImage("Box", (RectTransform)transform, null, Box).rectTransform;
            _box.anchorMin = _box.anchorMax = _box.pivot = new Vector2(0.5f, 0.5f);
            _box.GetComponent<Image>().raycastTarget = true; // 뒤의 드래곤 쓰다듬기로 새지 않게

            var head = NewImage("Eye", _box, _icons ? _icons.claw : null, WatchColor).rectTransform;
            head.anchorMin = head.anchorMax = new Vector2(0f, 1f);
            head.pivot = new Vector2(0f, 1f);
            head.anchoredPosition = new Vector2(30f, -26f);
            head.sizeDelta = new Vector2(56f, 56f);

            _slots = NewRect("Slots", _box);
            _slots.anchorMin = _slots.anchorMax = new Vector2(0f, 1f);
            _slots.pivot = new Vector2(0f, 1f);
            _slots.anchoredPosition = new Vector2(104f, -38f);

            _grid = NewRect("Grid", _box);
            _grid.anchorMin = _grid.anchorMax = new Vector2(0.5f, 1f);
            _grid.pivot = new Vector2(0.5f, 1f);
            _grid.anchoredPosition = new Vector2(0f, -108f);
            var g = _grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(Cell, Cell);
            g.spacing = new Vector2(10f, 10f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = Columns;
            g.childAlignment = TextAnchor.UpperCenter;
        }

        void OnEnable() => _shown = null;

        void Update()
        {
            if (!DragonCare.IsLoaded || _box == null) return;
            var s = DragonCare.State;
            int slots = DragonCare.Upgrades.watchSlots;
            string key = Slot + "|" + slots + "|" + string.Join(",", s.upgrades.watched ?? new List<string>()) + "|" + s.codexFoods.Count;
            if (key == _shown) return;
            _shown = key;
            Rebuild(s, slots);
        }

        void Rebuild(DragonState s, int slots)
        {
            for (int i = _grid.childCount - 1; i >= 0; i--) Destroy(_grid.GetChild(i).gameObject);
            for (int i = _slots.childCount - 1; i >= 0; i--) Destroy(_slots.GetChild(i).gameObject);
            Cards.Clear();

            var foods = DragonCare.Config != null ? DragonCare.Config.foods : null;
            int count = 0, used = 0;
            if (foods != null)
                foreach (var f in foods)
                {
                    if (!f) continue;
                    count++;
                    if (Card(f, s, slots)) used++;
                }

            // 펫말마다 점 하나: 목표가 정해진 펫말은 채워지고, 지금 고르는 펫말은 크게
            for (int i = 0; i < slots; i++)
            {
                bool filled = Slot >= 0 ? UpgradeLogic.WatchAt(s.upgrades, i).Length > 0 : i < used;
                var dot = NewImage("Slot", _slots, _round, filled ? WatchColor : SlotEmpty).rectTransform;
                if (i == Slot) dot.localScale = Vector3.one * 1.35f;
                dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(0f, 1f);
                dot.anchoredPosition = new Vector2(i * 40f, 0f);
                dot.sizeDelta = new Vector2(30f, 30f);
            }

            int rows = Mathf.Max(1, (count + Columns - 1) / Columns);
            float w = Columns * Cell + (Columns - 1) * 10f;
            float h = rows * Cell + (rows - 1) * 10f;
            _grid.sizeDelta = new Vector2(w, h);
            _box.sizeDelta = new Vector2(w + 60f, h + 108f + 30f);
        }

        /// <summary>먹이 칸 하나. 지정된 먹이면 true</summary>
        bool Card(FoodData f, DragonState s, int slots)
        {
            bool seen = (s.Codex(f.id)?.caught ?? 0) > 0;
            // 펫말을 골라 열었으면 그 펫말의 동물만 강조한다 (다른 펫말의 동물은 흐린 테두리)
            bool anywhere = UpgradeLogic.IsWatched(s.upgrades, f.id, slots);
            bool watched = Slot >= 0 ? UpgradeLogic.WatchAt(s.upgrades, Slot) == f.id : anywhere;

            var card = NewImage("Card_" + f.id, _grid, null, seen ? CardColor : CardDim);
            card.raycastTarget = true;
            var icon = NewImage("Icon", card.rectTransform, f.icon ? f.icon : (_icons ? _icons.meat : null), seen ? Color.white : Unknown).rectTransform;
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = new Vector2(Cell * 0.64f, Cell * 0.64f);

            if (watched)
            {
                var ring = card.gameObject.AddComponent<Outline>();
                ring.effectColor = WatchColor;
                ring.effectDistance = new Vector2(4f, -4f);
                var badge = NewImage("Watch", card.rectTransform, _round, WatchColor).rectTransform;
                badge.anchorMin = badge.anchorMax = new Vector2(1f, 1f);
                badge.anchoredPosition = new Vector2(-6f, -6f);
                badge.sizeDelta = new Vector2(34f, 34f);
                var t = NewImage("Icon", badge, _icons ? _icons.claw : null, new Color(0.02f, 0.23f, 0.25f)).rectTransform;
                t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
                t.sizeDelta = new Vector2(24f, 24f);
            }

            else if (anywhere)
            {
                var ring = card.gameObject.AddComponent<Outline>();
                ring.effectColor = new Color(WatchColor.r, WatchColor.g, WatchColor.b, 0.35f);
                ring.effectDistance = new Vector2(2f, -2f);
            }

            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            button.transition = Selectable.Transition.None;
            string id = f.id;
            // 못 잡아 본 동물(검은 실루엣)은 고를 수 없다 (R-361). 이미 걸려 있던 것은 비우기만 된다
            button.interactable = seen || anywhere;
            if (button.interactable) button.onClick.AddListener(() => Toggle(id));
            Cards[id] = button;
            return anywhere;
        }

        /// <summary>지정/해제하고 저장한다</summary>
        public void Toggle(string foodId)
        {
            if (!DragonCare.IsLoaded) return;
            int slots = DragonCare.Upgrades.watchSlots;
            if (slots <= 0) return;
            if (!UpgradeLogic.CanWatch(DragonCare.State, foodId) && !UpgradeLogic.IsWatched(DragonCare.State.upgrades, foodId, slots)) return;
            if (Slot >= 0)
            {
                // 펫말의 목표를 정하고 (같은 동물이면 비우고) 창을 닫는다
                UpgradeLogic.SetWatch(DragonCare.State.upgrades, Slot, foodId, slots);
                DragonCare.Save();
                _shown = null;
                Close();
                return;
            }
            UpgradeLogic.ToggleWatch(DragonCare.State.upgrades, foodId, slots);
            DragonCare.Save();
            _shown = null;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static Image NewImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            ((RectTransform)go.transform).SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = sprite;
            img.raycastTarget = false;
            return img;
        }
    }
}
