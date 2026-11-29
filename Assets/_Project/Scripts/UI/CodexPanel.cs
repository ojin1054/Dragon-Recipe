using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Food;
using DragonRecipe.Upgrades;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 도감. 위쪽 탭 세 개: 동물 · 식물 · 드래곤.
    /// - 동물: 원소(불 · 물 · 땅 · 바람 · 빛 · 어둠)별 줄. 줄 앞에 원소 배지, 칸마다 동물 아이콘 · 잡은 수 · 희귀 별.
    ///   못 잡아 본 동물은 검은 실루엣.
    /// - 식물: 원소가 없는 조합 재료 (버섯 · 멜론 등). 한 칸에 모아 보여 준다.
    /// - 드래곤: 받은 알 수와 키워 본 성체 모습.
    /// 천리안을 배웠으면 칸을 눌러 지정한다 (지정한 칸 모서리에 과녁 배지). 실루엣도 지정할 수 있다.
    /// 글자는 숫자만 쓴다. 화면은 씬에 만들어 둔 상자 안에 처음 열 때 코드로 짓는다.
    /// </summary>
    public class CodexPanel : MonoBehaviour
    {
        public UIIconSet icons;
        public GameObject panel;
        public Button openButton;
        public Button closeButton;
        [Tooltip("먹이 기록 (이 칸의 부모 상자 안에 새 화면을 짓고, 이 칸은 숨긴다)")]
        public IconFlow foodFlow;
        [Tooltip("성체 모습 기록 (숨김)")]
        public IconFlow formFlow;

        public enum Tab
        {
            Animals,
            Plants,
            Dragons
        }

        static readonly Color Unknown = new Color(0f, 0f, 0f, 0.85f);
        static readonly Color WatchColor = new Color(0.45f, 0.95f, 1f);
        static readonly Color CardColor = new Color(0.16f, 0.19f, 0.27f, 1f);
        static readonly Color CardDim = new Color(0.12f, 0.14f, 0.2f, 1f);
        static readonly Color TabIdle = new Color(0.14f, 0.17f, 0.24f, 1f);
        static readonly Color TabOn = new Color(0.24f, 0.29f, 0.4f, 1f);
        static readonly Color Gold = new Color(0.91f, 0.76f, 0.35f);
        static readonly Color Muted = new Color(0.62f, 0.69f, 0.78f);

        /// <summary>도감에 늘어놓는 성체 모습 순서 (원소 순서 + 골고루)</summary>
        public static readonly DragonForm[] Forms =
        {
            DragonForm.Ember, DragonForm.Tide, DragonForm.Hunter, DragonForm.Grove,
            DragonForm.Radiant, DragonForm.Umbra, DragonForm.Prism
        };

        const float Cell = 104f;
        const float Badge = 64f;

        Tab _tab = Tab.Animals;
        bool _built;
        Font _font;
        RectTransform _content;
        ScrollRect _scroll;
        readonly Image[] _tabBg = new Image[3];
        readonly Text[] _tabCount = new Text[3];
        static Sprite _circle;

        void Awake()
        {
            if (openButton) openButton.onClick.AddListener(Open);
            if (closeButton) closeButton.onClick.AddListener(Close);
            if (panel) panel.SetActive(false);
        }

        public bool IsOpen => panel && panel.activeSelf;

        public void Open()
        {
            if (!panel) return;
            panel.SetActive(true);
            Rebuild();
            if (_scroll) _scroll.verticalNormalizedPosition = 1f;
        }

        public void Close()
        {
            if (panel) panel.SetActive(false);
        }

        public void Show(Tab tab)
        {
            _tab = tab;
            Rebuild();
            if (_scroll) _scroll.verticalNormalizedPosition = 1f;
        }

        // ───────── 분류 (순수 규칙) ─────────

        /// <summary>식물 = 원소가 없는 먹이 (조합 재료)</summary>
        public static bool IsPlant(FoodTrait element) => !FoodElements.IsElement(element);

        // ───────── 화면 ─────────

        public void Rebuild()
        {
            if (!DragonCare.IsLoaded || !icons) return;
            EnsureBuilt();
            if (!_content) return;

            var s = DragonCare.State;
            var foods = DragonCare.Config.foods ?? new FoodData[0];
            RefreshTabs(s, foods);

            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            switch (_tab)
            {
                case Tab.Animals:
                    foreach (var element in FoodElements.Display)
                    {
                        var grid = Section(element);
                        foreach (var f in foods)
                            if (f && f.trait == element) FoodCard(grid, f, s);
                    }
                    break;
                case Tab.Plants:
                {
                    var grid = Section(null);
                    foreach (var f in foods)
                        if (f && IsPlant(f.trait)) FoodCard(grid, f, s);
                    break;
                }
                case Tab.Dragons:
                    DragonPage(s);
                    break;
            }
        }

        void RefreshTabs(DragonState s, IReadOnlyList<FoodData> foods)
        {
            int animals = 0, animalsSeen = 0, plants = 0, plantsSeen = 0;
            foreach (var f in foods)
            {
                if (!f) continue;
                bool seen = (s.Codex(f.id)?.caught ?? 0) > 0;
                if (IsPlant(f.trait)) { plants++; if (seen) plantsSeen++; }
                else { animals++; if (seen) animalsSeen++; }
            }
            int forms = 0;
            foreach (var form in Forms)
                if (s.HasForm(form)) forms++;

            _tabCount[0].text = $"{animalsSeen} / {animals}";
            _tabCount[1].text = $"{plantsSeen} / {plants}";
            _tabCount[2].text = $"{forms} / {Forms.Length}";
            for (int i = 0; i < 3; i++)
            {
                bool on = (int)_tab == i;
                _tabBg[i].color = on ? TabOn : TabIdle;
                var bar = _tabBg[i].transform.Find("Bar");
                if (bar) bar.gameObject.SetActive(on);
            }
        }

        /// <summary>원소 줄 하나 (element가 null이면 배지 없는 줄). 칸을 담을 격자를 돌려준다</summary>
        RectTransform Section(FoodTrait? element)
        {
            var row = new GameObject(element.HasValue ? $"Section_{element}" : "Section", typeof(RectTransform));
            var rt = (RectTransform)row.transform;
            rt.SetParent(_content, false);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 14f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            if (element.HasValue)
            {
                var e = element.Value;
                var badge = NewImage("Badge", rt, Circle(), DragonLook.TraitColor(e));
                Fixed(badge.gameObject, Badge, Badge);
                var ic = NewImage("Icon", (RectTransform)badge.transform, icons.Trait(e), Color.white);
                Center(ic.rectTransform, Badge * 0.62f);
            }

            var shelf = NewImage("Shelf", rt, null, element.HasValue
                ? Color.Lerp(new Color(0.1f, 0.12f, 0.17f), DragonLook.TraitColor(element.Value), 0.12f)
                : new Color(0.11f, 0.15f, 0.12f));
            var le = shelf.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minHeight = Cell + 16f;
            var grid = shelf.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(Cell, Cell);
            grid.spacing = new Vector2(10f, 10f);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.childAlignment = TextAnchor.MiddleLeft; // 높이는 바깥 줄이 격자의 선호 높이로 잡는다
            return shelf.rectTransform;
        }

        void FoodCard(RectTransform grid, FoodData f, DragonState s)
        {
            var entry = s.Codex(f.id);
            int caught = entry?.caught ?? 0;
            int slots = DragonCare.Upgrades.watchSlots;

            var card = NewImage($"Card_{f.id}", grid, null, caught > 0 ? CardColor : CardDim);
            var icon = NewImage("Icon", card.rectTransform, f.icon ? f.icon : icons.meat, caught > 0 ? Color.white : Unknown);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.62f);
            icon.rectTransform.sizeDelta = new Vector2(Cell * 0.56f, Cell * 0.56f);

            if (caught > 0)
            {
                var count = NewText("Count", card.rectTransform, $"x{caught}", 24, Color.white);
                count.rectTransform.anchorMin = new Vector2(0f, 0f);
                count.rectTransform.anchorMax = new Vector2(1f, 0.3f);
                count.rectTransform.offsetMin = count.rectTransform.offsetMax = Vector2.zero;
                if (entry.rareCaught > 0)
                {
                    var star = NewImage("Rare", card.rectTransform, icons.star, Gold);
                    star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(0f, 1f);
                    star.rectTransform.anchoredPosition = new Vector2(16f, -16f);
                    star.rectTransform.sizeDelta = new Vector2(24f, 24f);
                }
            }

            if (UpgradeLogic.IsWatched(s.upgrades, f.id, slots))
            {
                var ring = card.gameObject.AddComponent<Outline>();
                ring.effectColor = WatchColor;
                ring.effectDistance = new Vector2(3f, -3f);
                var badge = NewImage("Watch", card.rectTransform, Circle(), WatchColor);
                badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(1f, 1f);
                badge.rectTransform.anchoredPosition = new Vector2(-4f, -4f);
                badge.rectTransform.sizeDelta = new Vector2(30f, 30f);
                var t = NewImage("Icon", badge.rectTransform, icons.target, new Color(0.02f, 0.23f, 0.25f));
                Center(t.rectTransform, 22f);
            }

            if (slots > 0)
            {
                card.raycastTarget = true;
                var button = card.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                string id = f.id;
                button.onClick.AddListener(() =>
                {
                    UpgradeLogic.ToggleWatch(DragonCare.State.upgrades, id, slots);
                    DragonCare.Save();
                    float keep = _scroll ? _scroll.verticalNormalizedPosition : 1f;
                    Rebuild();
                    if (_scroll) _scroll.verticalNormalizedPosition = keep;
                });
            }
        }

        void DragonPage(DragonState s)
        {
            var eggRow = new GameObject("Eggs", typeof(RectTransform));
            var er = (RectTransform)eggRow.transform;
            er.SetParent(_content, false);
            var h = eggRow.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            Fixed(NewImage("Egg", er, icons.egg, Color.white).gameObject, 72f, 72f);
            var n = NewText("Count", er, $"x{s.generation}", 34, Color.white);
            n.alignment = TextAnchor.MiddleLeft;
            Fixed(n.gameObject, 140f, 72f);

            var grid = Section(null);
            grid.GetComponent<Image>().color = new Color(0.12f, 0.14f, 0.2f);
            foreach (var form in Forms)
            {
                bool known = s.HasForm(form);
                var card = NewImage($"Form_{form}", grid, null, known ? CardColor : CardDim);
                var d = NewImage("Dragon", card.rectTransform, icons.dragon, known ? DragonLook.FormColor(form) : Unknown);
                Center(d.rectTransform, Cell * 0.7f);
            }
        }

        // ───────── 처음 한 번 짓기 ─────────

        void EnsureBuilt()
        {
            if (_built) return;
            var box = foodFlow ? foodFlow.transform.parent as RectTransform : null;
            if (!box && panel) box = panel.transform as RectTransform;
            if (!box) return;
            _built = true;

            _font = foodFlow && foodFlow.font ? foodFlow.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (foodFlow) foodFlow.gameObject.SetActive(false);
            if (formFlow) formFlow.gameObject.SetActive(false);
            var title = box.Find("Title");
            if (title) title.gameObject.SetActive(false); // 위쪽은 탭이 대신한다

            // 탭 (위쪽 왼편, 닫기 버튼은 오른편에 그대로)
            var bar = new GameObject("Tabs", typeof(RectTransform));
            var br = (RectTransform)bar.transform;
            br.SetParent(box, false);
            br.anchorMin = new Vector2(0f, 1f);
            br.anchorMax = new Vector2(1f, 1f);
            br.pivot = new Vector2(0f, 1f);
            br.offsetMin = new Vector2(40f, -126f);
            br.offsetMax = new Vector2(-150f, -30f);
            var line = NewImage("Line", br, null, TabOn);
            line.rectTransform.anchorMin = new Vector2(0f, 0f);
            line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.pivot = new Vector2(0.5f, 0f);
            line.rectTransform.sizeDelta = new Vector2(0f, 4f);
            line.rectTransform.anchoredPosition = Vector2.zero;

            var tabIcons = new[] { icons.claw ? icons.claw : icons.meat, icons.sprout ? icons.sprout : icons.leaf, icons.egg };
            for (int i = 0; i < 3; i++)
            {
                var tab = (Tab)i;
                var bg = NewImage($"Tab_{tab}", br, null, TabIdle);
                bg.raycastTarget = true;
                bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = new Vector2(0f, 0f);
                bg.rectTransform.pivot = new Vector2(0f, 0f);
                bg.rectTransform.sizeDelta = new Vector2(230f, 92f);
                bg.rectTransform.anchoredPosition = new Vector2(i * 244f, 0f);
                var top = NewImage("Bar", bg.rectTransform, null, Gold);
                top.rectTransform.anchorMin = new Vector2(0f, 1f);
                top.rectTransform.anchorMax = new Vector2(1f, 1f);
                top.rectTransform.pivot = new Vector2(0.5f, 1f);
                top.rectTransform.sizeDelta = new Vector2(0f, 6f);
                top.rectTransform.anchoredPosition = Vector2.zero;
                var ic = NewImage("Icon", bg.rectTransform, tabIcons[i], Color.white);
                ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                ic.rectTransform.anchoredPosition = new Vector2(52f, -2f);
                ic.rectTransform.sizeDelta = new Vector2(58f, 58f);
                var count = NewText("Count", bg.rectTransform, "", 28, Muted);
                count.alignment = TextAnchor.MiddleLeft;
                count.rectTransform.anchorMin = new Vector2(0f, 0f);
                count.rectTransform.anchorMax = new Vector2(1f, 1f);
                count.rectTransform.offsetMin = new Vector2(94f, 0f);
                count.rectTransform.offsetMax = new Vector2(-8f, 0f);
                var button = bg.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => Show(tab));
                _tabBg[i] = bg;
                _tabCount[i] = count;
            }

            // 내용: 세로로 넘치면 끌어서 본다
            var view = NewImage("Scroll", box, null, new Color(0, 0, 0, 0.01f));
            view.raycastTarget = true;
            view.rectTransform.anchorMin = Vector2.zero;
            view.rectTransform.anchorMax = Vector2.one;
            view.rectTransform.offsetMin = new Vector2(40f, 36f);
            view.rectTransform.offsetMax = new Vector2(-40f, -146f);
            view.gameObject.AddComponent<RectMask2D>();
            _scroll = view.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 30f;

            var content = new GameObject("Content", typeof(RectTransform));
            _content = (RectTransform)content.transform;
            _content.SetParent(view.rectTransform, false);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.sizeDelta = Vector2.zero;
            var v = content.AddComponent<VerticalLayoutGroup>();
            v.spacing = 12f;
            v.padding = new RectOffset(4, 4, 4, 4);
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _scroll.content = _content;
            _scroll.viewport = view.rectTransform;
        }

        // ───────── UI 조각 ─────────

        static Image NewImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = sprite;
            img.raycastTarget = false;
            return img;
        }

        Text NewText(string name, RectTransform parent, string text, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.color = color;
            t.text = text;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.6f);
            shadow.effectDistance = new Vector2(2, -2);
            return t;
        }

        static void Fixed(GameObject go, float w, float h)
        {
            var le = go.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = w;
            le.minHeight = le.preferredHeight = h;
        }

        static void Center(RectTransform rt, float size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);
        }

        /// <summary>둥근 배지용 원 스프라이트 (런타임에 한 번 만든다)</summary>
        static Sprite Circle()
        {
            if (_circle) return _circle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float r = n * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                byte a = (byte)(Mathf.Clamp01(r - d) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _circle;
        }
    }
}
