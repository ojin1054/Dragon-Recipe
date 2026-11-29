using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Nests;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 둥지 화면: 어느 둥지에서 날아오를지 고른다. 찾은 둥지만 고를 수 있고, 못 찾은 둥지는 어둡게 "?"로 남는다.
    /// 카드마다 환경 색 · 이름 · 희귀도(반짝이 수) · 위험도(발톱 수). 고른 둥지는 금색 테두리.
    /// 여는 버튼은 HUD 줄(NestHudLayout)이 다른 둥근 버튼 옆으로 옮긴다. 버튼 귀퉁이 점 = 지금 고른 둥지의 환경 색.
    /// NestUI가 있는 씬에 스스로 붙는다.
    /// </summary>
    public class NestSitePicker : MonoBehaviour
    {
        public const string ButtonName = "NestSiteButton";

        static readonly Color Gold = new Color(1f, 0.8f, 0.3f);
        static readonly Color CardBack = new Color(0.1f, 0.12f, 0.17f, 0.98f);
        static readonly Color CardLocked = new Color(0.07f, 0.08f, 0.11f, 0.95f);
        static readonly Color Soft = new Color(0.8f, 0.84f, 0.92f);
        static readonly Color Danger = new Color(1f, 0.45f, 0.4f);

        const float CardWidth = 900f;
        const float CardHeight = 170f;
        const float CardGap = 24f;

        class Card
        {
            public NestSite site;
            public Image back;
            public Image rim;
            public Image swatch;
            public Image check;
            public Text name;
            public GameObject details;
        }

        Font _font;
        UIIconSet _icons;
        RectTransform _panel;
        Image _openDot;
        readonly List<Card> _cards = new List<Card>();
        static Sprite _circle;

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
            if (FindAnyObjectByType<NestSitePicker>()) return;
            var nest = FindAnyObjectByType<NestUI>();
            if (!nest) return;
            var canvas = nest.GetComponentInParent<Canvas>();
            if (canvas) canvas.gameObject.AddComponent<NestSitePicker>();
        }

        // ───────── 수명 ─────────

        void Start()
        {
            var nest = GetComponentInChildren<NestUI>(true);
            if (!nest) nest = FindAnyObjectByType<NestUI>();
            _icons = nest ? nest.icons : null;
            var anyText = nest && nest.titleText ? nest.titleText : GetComponentInChildren<Text>(true);
            _font = anyText && anyText.font ? anyText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            Refresh();
        }

        void OnEnable() => DragonCare.NestsChanged += Refresh;
        void OnDisable() => DragonCare.NestsChanged -= Refresh;

        public void Toggle()
        {
            if (!_panel) return;
            bool open = !_panel.gameObject.activeSelf;
            _panel.gameObject.SetActive(open);
            if (open)
            {
                _panel.SetAsLastSibling();
                Refresh();
            }
        }

        void Pick(NestSite site)
        {
            if (!DragonCare.IsLoaded) return;
            if (!NestLogic.IsDiscovered(DragonCare.Nests, site.id)) return;
            DragonCare.SelectNest(site.id); // NestsChanged → Refresh
        }

        void Refresh()
        {
            if (!DragonCare.IsLoaded) return;
            var nests = DragonCare.Nests;
            var current = DragonCare.CurrentNest;
            if (_openDot) _openDot.color = BiomeColor(current.biome);
            foreach (var c in _cards)
            {
                bool found = NestLogic.IsDiscovered(nests, c.site.id);
                bool picked = c.site == current;
                c.back.color = found ? CardBack : CardLocked;
                c.rim.color = picked ? Gold : new Color(1f, 1f, 1f, found ? 0.12f : 0.05f);
                c.swatch.color = found ? BiomeColor(c.site.biome) : new Color(0.25f, 0.27f, 0.32f);
                c.name.text = found ? c.site.name : "?";
                c.name.color = found ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                c.check.gameObject.SetActive(picked);
                c.details.SetActive(found);
            }
        }

        /// <summary>환경을 나타내는 색 (카드 · 여는 버튼)</summary>
        public static Color BiomeColor(NestBiome b) => b switch
        {
            NestBiome.MistForest => new Color(0.2f, 0.42f, 0.22f),
            NestBiome.MirrorLake => new Color(0.35f, 0.6f, 0.8f),
            NestBiome.EmberPeak => new Color(0.85f, 0.35f, 0.15f),
            NestBiome.MoonHighland => new Color(0.7f, 0.72f, 0.95f),
            _ => new Color(0.45f, 0.7f, 0.35f)
        };

        // ───────── 만들기 ─────────

        void Build()
        {
            // 여는 버튼 (HUD 줄이 자리를 잡아 준다)
            var openBack = MakeImage(transform, ButtonName, new Vector2(0, 0), new Vector2(560, 40), new Vector2(110, 110), Color.white);
            openBack.sprite = Circle;
            openBack.rectTransform.pivot = Vector2.zero;
            openBack.gameObject.AddComponent<Button>().onClick.AddListener(Toggle);
            // 오른쪽 위 작은 점 = 지금 고른 둥지의 환경 색
            _openDot = MakeImage(openBack.transform, "Biome", new Vector2(1, 1), new Vector2(-14f, -14f), new Vector2(30, 30), Color.white);
            _openDot.sprite = Circle;
            _openDot.raycastTarget = false;
            var openIcon = MakeImage(openBack.transform, "Icon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76, 76), Color.white);
            openIcon.sprite = _icons ? _icons.wing : null;
            openIcon.preserveAspect = true;
            openIcon.raycastTarget = false;

            // 화면 전체를 덮는 판
            var dim = MakeImage(transform, "NestSitePanel", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.04f, 0.07f, 0.93f));
            _panel = dim.rectTransform;
            _panel.anchorMin = Vector2.zero;
            _panel.anchorMax = Vector2.one;
            _panel.offsetMin = _panel.offsetMax = Vector2.zero;

            var close = MakeImage(_panel, "Close", new Vector2(1, 1), new Vector2(-70, -70), new Vector2(90, 90), new Color(1f, 1f, 1f, 0.2f));
            close.gameObject.AddComponent<Button>().onClick.AddListener(Toggle);
            var closeIcon = MakeImage(close.transform, "Icon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 64), Color.white);
            closeIcon.sprite = _icons ? _icons.no : null;
            closeIcon.raycastTarget = false;

            // 가까운 둥지부터 위에서 아래로
            var all = NestCatalog.All;
            float total = all.Count * CardHeight + (all.Count - 1) * CardGap;
            for (int i = 0; i < all.Count; i++)
            {
                float y = total * 0.5f - CardHeight * 0.5f - i * (CardHeight + CardGap);
                _cards.Add(MakeCard(all[i], new Vector2(0f, y)));
            }
            _panel.gameObject.SetActive(false);
        }

        Card MakeCard(NestSite site, Vector2 pos)
        {
            var c = new Card { site = site };
            c.rim = MakeImage(_panel, "Card_" + site.id, new Vector2(0.5f, 0.5f), pos, new Vector2(CardWidth + 8f, CardHeight + 8f), Color.white);
            c.rim.gameObject.AddComponent<Button>().onClick.AddListener(() => Pick(site));
            c.back = MakeImage(c.rim.transform, "Back", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardWidth, CardHeight), CardBack);
            c.back.raycastTarget = false;

            // 환경 색 동그라미 (+ 고른 둥지면 체크)
            c.swatch = MakeImage(c.back.transform, "Swatch", new Vector2(0f, 0.5f), new Vector2(95f, 0f), new Vector2(120f, 120f), Color.white);
            c.swatch.sprite = Circle;
            c.swatch.raycastTarget = false;
            c.check = MakeImage(c.swatch.transform, "Check", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 70f), Color.white);
            c.check.sprite = _icons ? _icons.check : null;
            c.check.preserveAspect = true;
            c.check.raycastTarget = false;

            c.name = MakeText(c.back.transform, "Name", new Vector2(0f, 0.5f), new Vector2(180f, 26f), new Vector2(520f, 70f), 46, TextAnchor.MiddleLeft, Color.white);

            // 희귀도(반짝이) · 위험도(발톱): 먼 둥지일수록 많다
            c.details = new GameObject("Details", typeof(RectTransform));
            var d = (RectTransform)c.details.transform;
            d.SetParent(c.back.transform, false);
            d.anchorMin = d.anchorMax = new Vector2(0f, 0.5f);
            d.pivot = new Vector2(0f, 0.5f);
            d.anchoredPosition = new Vector2(180f, -38f);
            d.sizeDelta = new Vector2(680f, 56f);
            float x = 0f;
            int rare = Mathf.Max(1, site.tier + 1);
            for (int i = 0; i < rare; i++, x += 50f) Icon(d, _icons ? _icons.sparkle : null, x, Gold);
            x += 40f;
            for (int i = 0; i < site.tier; i++, x += 50f) Icon(d, _icons ? _icons.claw : null, x, Danger);
            if (site.griffins > 0) Icon(d, _icons ? _icons.boom : null, x + 10f, Danger);
            return c;
        }

        void Icon(RectTransform parent, Sprite sprite, float x, Color color)
        {
            var img = MakeImage(parent, "Icon", new Vector2(0f, 0.5f), new Vector2(x + 24f, 0f), new Vector2(46f, 46f), color);
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(anchor.x, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        static Image MakeImage(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        static Sprite Circle
        {
            get
            {
                if (_circle) return _circle;
                const int n = 96;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "NestCircle", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                float r = n * 0.5f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dd = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                        byte a = (byte)(Mathf.Clamp01(r - dd) * 255f);
                        px[y * n + x] = new Color32(255, 255, 255, a);
                    }
                tex.SetPixels32(px);
                tex.Apply();
                _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                return _circle;
            }
        }
    }
}
