using System.Collections.Generic;
using DragonRecipe.Care;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>드래곤이 지금 바라는 것 (말풍선 아이콘 하나 = 하나)</summary>
    public enum CareNeed
    {
        /// <summary>배고픔 → 창고 먹이 목록</summary>
        Food,
        /// <summary>다침 → 물약 목록</summary>
        Potion
    }

    /// <summary>
    /// 말풍선을 누르면 그 위로 펼쳐지는 작은 목록: 배고프면 창고 먹이, 다쳤으면 물약.
    /// 칸을 누르면 바로 먹이거나 마시게 한다. 바깥을 누르거나 바라던 것이 채워지면 닫힌다.
    /// 글자 안내 없이 아이콘과 개수만 보여 준다. <see cref="NestMoodBubble"/>가 만든다.
    /// 칸은 한 줄: 칸 수에 맞춰 폭이 줄고 늘며, 한 번에 4칸까지 보이고 넘치면 좌우로 끌어서 본다.
    /// </summary>
    public class NestCarePicker : MonoBehaviour
    {
        public float cell = 92f;
        [Tooltip("한 번에 보이는 칸 수. 넘치면 좌우로 끌어서 본다")]
        public int maxVisible = 4;
        public float gap = 18f;
        const float Spacing = 10f;
        const float Pad = 16f;

        static readonly Color Panel = new Color(1f, 1f, 1f, 0.97f);
        static readonly Color SlotColor = new Color(0.93f, 0.9f, 0.84f, 1f);
        static readonly Color RareSlot = new Color(1f, 0.86f, 0.4f, 1f);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.35f);
        static readonly Color CountColor = new Color(0.2f, 0.16f, 0.12f);

        /// <summary>지금 펼쳐져 있는지</summary>
        public bool IsOpen => _root && _root.gameObject.activeSelf;
        /// <summary>펼친 목록 종류</summary>
        public CareNeed Need { get; private set; }
        /// <summary>목록 칸 수 (먹이 종류 수 또는 물약 1)</summary>
        public int SlotCount { get; private set; }
        public RectTransform Root => _root;

        UIIconSet _icons;
        Font _font;
        Sprite _round;
        RectTransform _canvas;
        RectTransform _blocker;
        RectTransform _root;
        RectTransform _grid;
        ScrollRect _scroll;
        string _key;
        float _pop;

        public void Init(RectTransform canvas, UIIconSet icons, Font font, Sprite round)
        {
            _canvas = canvas;
            _icons = icons;
            _font = font;
            _round = round;
            Build();
        }

        void Build()
        {
            // 바깥 누르면 닫히는 투명 막
            var block = new GameObject("CarePickerBlocker", typeof(RectTransform), typeof(Image), typeof(Button));
            _blocker = (RectTransform)block.transform;
            _blocker.SetParent(_canvas, false);
            _blocker.anchorMin = Vector2.zero;
            _blocker.anchorMax = Vector2.one;
            _blocker.offsetMin = _blocker.offsetMax = Vector2.zero;
            block.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            block.GetComponent<Button>().transition = Selectable.Transition.None;
            block.GetComponent<Button>().onClick.AddListener(Close);

            var go = new GameObject("CarePicker", typeof(RectTransform), typeof(Image));
            _root = (RectTransform)go.transform;
            _root.SetParent(_canvas, false);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.pivot = new Vector2(0.5f, 0f);
            var bg = go.GetComponent<Image>();
            bg.sprite = _round;
            bg.type = Image.Type.Sliced;
            bg.color = Panel;
            var outline = go.AddComponent<Shadow>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.25f);
            outline.effectDistance = new Vector2(0f, -4f);

            // 보이는 창: 판 안쪽 (넘친 칸은 잘린다)
            var view = new GameObject("View", typeof(RectTransform), typeof(RectMask2D));
            var viewRt = (RectTransform)view.transform;
            viewRt.SetParent(_root, false);
            viewRt.anchorMin = Vector2.zero;
            viewRt.anchorMax = Vector2.one;
            viewRt.offsetMin = new Vector2(Pad, Pad);
            viewRt.offsetMax = new Vector2(-Pad, -Pad);

            // 칸 줄: 왼쪽부터 한 줄로
            var gridGo = new GameObject("Slots", typeof(RectTransform));
            _grid = (RectTransform)gridGo.transform;
            _grid.SetParent(viewRt, false);
            _grid.anchorMin = new Vector2(0f, 0f);
            _grid.anchorMax = new Vector2(0f, 1f);
            _grid.pivot = new Vector2(0f, 0.5f);
            _grid.offsetMin = _grid.offsetMax = Vector2.zero;
            var row = gridGo.AddComponent<HorizontalLayoutGroup>();
            row.spacing = Spacing;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;

            _scroll = go.AddComponent<ScrollRect>();
            _scroll.viewport = viewRt;
            _scroll.content = _grid;
            _scroll.horizontal = true;
            _scroll.vertical = false;
            _scroll.movementType = ScrollRect.MovementType.Elastic;
            _scroll.inertia = true;
            _scroll.scrollSensitivity = 30f;

            Hide();
        }

        public void Open(CareNeed need)
        {
            if (!_root) return;
            Need = need;
            _key = null;
            _blocker.gameObject.SetActive(true);
            _root.gameObject.SetActive(true);
            _blocker.SetAsLastSibling();
            _root.SetAsLastSibling();
            _pop = 1f;
            Refresh();
            _grid.anchoredPosition = Vector2.zero; // 열 때마다 맨 왼쪽부터
        }

        public void Close() => Hide();

        void Hide()
        {
            if (_root) _root.gameObject.SetActive(false);
            if (_blocker) _blocker.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (_blocker) Destroy(_blocker.gameObject);
            if (_root) Destroy(_root.gameObject);
        }

        /// <summary>말풍선 위(캔버스 좌표 bubbleTop)에 붙여 따라간다</summary>
        public void Follow(Vector2 bubbleTop)
        {
            if (!IsOpen) return;
            Refresh();
            var size = _root.rect.size;
            var half = _canvas.rect.size * 0.5f;
            var p = bubbleTop + new Vector2(0f, gap);
            // 화면 밖으로 나가지 않게
            p.x = Mathf.Clamp(p.x, -half.x + size.x * 0.5f + 12f, half.x - size.x * 0.5f - 12f);
            p.y = Mathf.Min(p.y, half.y - size.y - 12f);
            _root.anchoredPosition = p;
            _pop = Mathf.MoveTowards(_pop, 0f, Time.unscaledDeltaTime * 5f);
            float s = 1f - _pop * _pop * 0.35f;
            _root.localScale = new Vector3(s, s, 1f);
        }

        // ───────── 목록 ─────────

        void Refresh()
        {
            if (!DragonCare.IsLoaded) return;
            if (!_icons) _icons = FindAnyObjectByType<NestUI>()?.icons;
            if (!_icons) return;
            var st = DragonCare.State;
            string key = Need + "|";
            if (Need == CareNeed.Food)
            {
                key += $"{st.storage.Count}|{CareLogic.HasRoom(st, DragonCare.Care)}|";
                foreach (var f in st.storage) key += f.id + (f.rare ? "*" : "") + ",";
            }
            else
            {
                key += $"{(st.farm != null ? st.farm.potions : 0)}|{st.injured}";
            }
            if (key == _key) return;
            _key = key;

            for (int i = _grid.childCount - 1; i >= 0; i--)
            {
                var c = _grid.GetChild(i).gameObject;
                c.SetActive(false);
                Destroy(c);
            }
            SlotCount = 0;
            if (Need == CareNeed.Food) FoodSlots(st);
            else PotionSlots(st);
            Resize(Mathf.Max(1, _grid.childCount - CountDying()));
        }

        /// <summary>방금 Destroy를 부른 칸은 이 프레임 끝까지 남아 있으므로 꺼진 것은 빼고 센다</summary>
        int CountDying()
        {
            int n = 0;
            for (int i = 0; i < _grid.childCount; i++)
                if (!_grid.GetChild(i).gameObject.activeSelf) n++;
            return n;
        }

        /// <summary>판 폭 = 보이는 칸 수(최대 maxVisible)만큼. 넘치면 좌우 스크롤</summary>
        void Resize(int count)
        {
            float RowWidth(int n) => n * cell + Mathf.Max(0, n - 1) * Spacing;
            int visible = Mathf.Clamp(count, 1, Mathf.Max(1, maxVisible));
            _root.sizeDelta = new Vector2(RowWidth(visible) + Pad * 2f, cell + Pad * 2f);
            _grid.sizeDelta = new Vector2(RowWidth(count), 0f);
            bool scrolls = count > visible;
            _scroll.horizontal = scrolls;
            _scroll.StopMovement();
            if (!scrolls) _grid.anchoredPosition = Vector2.zero;
            else _scroll.horizontalNormalizedPosition = Mathf.Clamp01(_scroll.horizontalNormalizedPosition);
        }

        /// <summary>지금 판에 보이는 칸 수 (최대 maxVisible)</summary>
        public int VisibleCount => Mathf.Clamp(SlotCount, 1, Mathf.Max(1, maxVisible));
        /// <summary>칸이 넘쳐 좌우로 끌 수 있는지</summary>
        public bool Scrolls => _scroll && _scroll.horizontal;

        void FoodSlots(DragonState st)
        {
            bool room = CareLogic.HasRoom(st, DragonCare.Care);
            var groups = new List<(string id, bool rare, int count)>();
            foreach (var f in st.storage)
            {
                int at = groups.FindIndex(g => g.id == f.id && g.rare == f.rare);
                if (at < 0) groups.Add((f.id, f.rare, 1));
                else groups[at] = (groups[at].id, groups[at].rare, groups[at].count + 1);
            }
            if (groups.Count == 0)
            {
                // 창고가 비었어요: 바구니 + 없음
                Empty(_icons.basket);
                return;
            }
            foreach (var g in groups)
            {
                var food = DragonCare.FindFood(g.id);
                var hybrid = DragonCare.CombineTable ? DragonCare.CombineTable.Hybrid(g.id) : null;
                var icon = food && food.icon ? food.icon : hybrid && hybrid.icon ? hybrid.icon : _icons.meat;
                string id = g.id;
                bool rare = g.rare;
                Slot(icon, g.count, rare, room, () => Feed(id, rare));
            }
        }

        void PotionSlots(DragonState st)
        {
            int potions = st.farm != null ? st.farm.potions : 0;
            var icon = _icons.potion ? _icons.potion : _icons.bandage;
            if (potions <= 0)
            {
                Empty(icon); // 물약이 없어요
                return;
            }
            Slot(icon, potions, false, st.injured, Drink, showOne: true);
        }

        static void Feed(string id, bool rare)
        {
            var st = DragonCare.State.storage;
            int index = st.FindIndex(f => f.id == id && f.rare == rare);
            if (index >= 0) DragonCare.FeedFromStorage(index);
        }

        void Drink()
        {
            if (DragonCare.UsePotion()) Close();
        }

        // ───────── 칸 ─────────

        void Slot(Sprite icon, int count, bool rare, bool usable, UnityEngine.Events.UnityAction onClick, bool showOne = false)
        {
            var go = new GameObject("Slot", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_grid, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(cell, cell);
            var bg = go.GetComponent<Image>();
            bg.sprite = _round;
            bg.type = Image.Type.Sliced;
            bg.color = rare ? RareSlot : SlotColor;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.interactable = usable;
            btn.onClick.AddListener(onClick);
            SlotCount++;

            var img = Child(go.transform, "Icon", new Vector2(0.14f, 0.18f), new Vector2(0.86f, 0.9f)).gameObject.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = usable ? Color.white : Dim;

            if (rare && _icons.sparkle)
            {
                var sp = Child(go.transform, "Rare", new Vector2(0.62f, 0.62f), new Vector2(1f, 1f)).gameObject.AddComponent<Image>();
                sp.sprite = _icons.sparkle;
                sp.preserveAspect = true;
                sp.raycastTarget = false;
            }
            if (count > 1 || showOne)
            {
                var t = Child(go.transform, "Count", new Vector2(0f, 0f), new Vector2(0.96f, 0.4f)).gameObject.AddComponent<Text>();
                t.font = _font ? _font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                t.fontSize = 24;
                t.fontStyle = FontStyle.Bold;
                t.alignment = TextAnchor.LowerRight;
                t.color = CountColor;
                t.text = $"x{count}";
                t.raycastTarget = false;
            }
        }

        /// <summary>목록이 비었을 때: 그 아이콘을 흐리게 + 없음 표시</summary>
        void Empty(Sprite icon)
        {
            var go = new GameObject("Empty", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_grid, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(cell, cell);
            var bg = go.GetComponent<Image>();
            bg.sprite = _round;
            bg.type = Image.Type.Sliced;
            bg.color = SlotColor;
            var img = Child(go.transform, "Icon", new Vector2(0.14f, 0.18f), new Vector2(0.86f, 0.9f)).gameObject.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.color = Dim;
            img.raycastTarget = false;
            if (_icons.no)
            {
                var no = Child(go.transform, "No", new Vector2(0.45f, 0f), new Vector2(1f, 0.55f)).gameObject.AddComponent<Image>();
                no.sprite = _icons.no;
                no.preserveAspect = true;
                no.raycastTarget = false;
            }
        }

        static RectTransform Child(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }
    }
}
