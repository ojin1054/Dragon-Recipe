using System.Collections.Generic;
using DragonRecipe.Care;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 둥지 드래곤 머리 위 말풍선: 배고프면 먹이 아이콘, 다쳤으면 물약 아이콘을 띄운다 (굶주리면 더 크게 떨린다).
    /// 바라는 게 없으면 없다. 다친 모습은 드래곤 몸의 상처(DragonWounds)로도 보인다.
    /// 아이콘을 누르면 그 위로 목록이 펼쳐진다 (<see cref="NestCarePicker"/>): 먹이 → 창고 먹이, 물약 → 물약.
    /// 드래곤을 따라 화면에서 움직이고, 나타날 때 톡 튀어나온다. 우리(농장)를 보는 동안에는 숨는다.
    /// 둥지 씬 캔버스에 스스로 붙는다.
    /// </summary>
    public class NestMoodBubble : MonoBehaviour
    {
        [Tooltip("드래곤 머리 위로 띄우는 높이 (m, 드래곤 크기에 곱해짐)")]
        public float headGap = 0.35f;
        [Tooltip("말풍선 꼬리 길이 (px)")]
        public float tail = 26f;
        public float iconSize = 64f;
        public Color bubbleColor = new Color(1f, 1f, 1f, 0.96f);
        [Tooltip("위아래로 살랑이는 크기 (px)")]
        public float bob = 5f;

        public static NestMoodBubble Instance { get; private set; }

        /// <summary>말풍선 안의 아이콘</summary>
        public IconFlow Flow { get; private set; }
        /// <summary>지금 화면에 보이는지</summary>
        public bool IsShown => _root && _root.gameObject.activeSelf;
        public RectTransform Bubble => _root;
        /// <summary>지금 보여 주는 기분</summary>
        public CareIcons.Mood ShownMood { get; private set; }
        /// <summary>말풍선 아이콘 순서대로 바라는 것</summary>
        public IReadOnlyList<CareNeed> Needs => _needs;
        /// <summary>누르면 펼쳐지는 목록</summary>
        public NestCarePicker Picker { get; private set; }

        NestUI _nest;
        NestDragonView _dragon;
        Transform _head;
        FarmPanel _farm;
        RectTransform _canvas;
        RectTransform _root;
        Camera _cam;
        string _key;
        float _pop;
        readonly List<CareNeed> _needs = new List<CareNeed>();
        static Sprite _roundSprite, _tailSprite;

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
            if (FindAnyObjectByType<NestMoodBubble>()) return;
            var nest = FindAnyObjectByType<NestUI>();
            if (nest) nest.gameObject.AddComponent<NestMoodBubble>()._nest = nest;
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (!_nest) _nest = GetComponent<NestUI>();
            if (!_nest) return;
            _farm = GetComponent<FarmPanel>();
            _canvas = (RectTransform)transform;
            Build();
        }

        // ───────── 만들기 ─────────

        void Build()
        {
            // 말풍선 몸통: 내용 크기에 맞춰 늘어나는 둥근 상자
            var go = new GameObject("MoodBubble", typeof(RectTransform), typeof(Image));
            _root = (RectTransform)go.transform;
            _root.SetParent(_canvas, false);
            _root.SetSiblingIndex(0); // 다른 둥지 UI 뒤 (패널이 열리면 그 아래로 가려진다)
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.pivot = new Vector2(0.5f, 0f);
            var bg = go.GetComponent<Image>();
            bg.sprite = RoundSprite();
            bg.type = Image.Type.Sliced;
            bg.color = bubbleColor;
            bg.raycastTarget = true; // 말풍선 아무 데나 눌러도 첫 번째 바라는 것을 연다
            var open = go.AddComponent<Button>();
            open.targetGraphic = bg;
            open.onClick.AddListener(() => { if (_needs.Count > 0) Toggle(_needs[0]); });
            var pad = go.AddComponent<HorizontalLayoutGroup>();
            pad.padding = new RectOffset(22, 22, 14, 14);
            pad.childAlignment = TextAnchor.MiddleCenter;
            pad.childControlWidth = pad.childControlHeight = true;
            pad.childForceExpandWidth = pad.childForceExpandHeight = false;
            var fit = go.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 꼬리: 아래로 뾰족한 세모 (레이아웃에서 빠짐)
            var tailGo = new GameObject("Tail", typeof(RectTransform), typeof(Image));
            var trt = (RectTransform)tailGo.transform;
            trt.SetParent(_root, false);
            tailGo.AddComponent<LayoutElement>().ignoreLayout = true;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, 2f);
            trt.sizeDelta = new Vector2(tail * 1.1f, tail);
            var timg = tailGo.GetComponent<Image>();
            timg.sprite = TailSprite();
            timg.color = bubbleColor;
            timg.raycastTarget = false;

            // 내용
            var flowGo = new GameObject("Icons", typeof(RectTransform));
            flowGo.transform.SetParent(_root, false);
            Flow = flowGo.AddComponent<IconFlow>();
            Flow.alignment = TextAnchor.MiddleCenter;
            Flow.iconSize = iconSize;
            Flow.itemSpacing = 6f;
            Flow.rowSpacing = 4f;
            var anyText = _nest.GetComponentInChildren<Text>(true);
            Flow.font = anyText ? anyText.font : null;
            Flow.textColor = new Color(0.15f, 0.12f, 0.1f);

            _root.gameObject.SetActive(false);

            Picker = gameObject.AddComponent<NestCarePicker>();
            Picker.Init(_canvas, _nest.icons, Flow.font, RoundSprite());
        }

        /// <summary>그 목록을 펼친다 (이미 펼쳐져 있으면 닫는다)</summary>
        public void Toggle(CareNeed need)
        {
            if (!Picker) return;
            if (Picker.IsOpen && Picker.Need == need) Picker.Close();
            else Picker.Open(need);
        }

        // ───────── 갱신 ─────────

        void LateUpdate()
        {
            if (!_root || !DragonCare.IsLoaded || !_nest.icons) return;
            if (!_dragon) _dragon = FindAnyObjectByType<NestDragonView>();
            if (!_cam) _cam = Camera.main;

            var mood = CareIcons.MoodOf(DragonCare.State, DragonCare.Care);
            ShownMood = mood;
            bool hungry = mood == CareIcons.Mood.Hungry || mood == CareIcons.Mood.Starving;
            bool injured = DragonCare.State.injured;

            Vector2 local = default;
            bool show = (hungry || injured) && _dragon && _cam && !(_farm && _farm.IsOpen) && HeadOnScreen(out local);
            if (_root.gameObject.activeSelf != show)
            {
                _root.gameObject.SetActive(show);
                if (show) _pop = 1f; // 나타날 때 톡
            }
            if (!show)
            {
                if (Picker && Picker.IsOpen) Picker.Close();
                return;
            }

            if (_root.GetSiblingIndex() != 0) _root.SetAsFirstSibling(); // 패널들보다 항상 뒤
            Refresh(mood, hungry, injured);
            // 바라던 것이 채워지면 (배가 차거나 나음) 목록을 닫는다
            if (Picker && Picker.IsOpen && !_needs.Contains(Picker.Need)) Picker.Close();

            // 드래곤 머리 위에 꼬리 끝이 오게, 살랑살랑. 굶주리면 다급하게 떨린다
            float t = Time.unscaledTime;
            bool starving = mood == CareIcons.Mood.Starving;
            float shake = starving ? Mathf.Sin(t * 28f) * 3f : 0f;
            _root.anchoredPosition = local + new Vector2(shake, tail + Mathf.Sin(t * 2.2f) * bob);
            _pop = Mathf.MoveTowards(_pop, 0f, Time.unscaledDeltaTime * 3.5f);
            float s = 1f + Mathf.Sin(_pop * Mathf.PI) * 0.22f + (starving ? Mathf.Abs(Mathf.Sin(t * 4f)) * 0.08f : 0f);
            _root.localScale = new Vector3(s, s, 1f);
            if (Picker && Picker.IsOpen)
                Picker.Follow(_root.anchoredPosition + Vector2.up * _root.rect.height * s);
        }

        void Refresh(CareIcons.Mood mood, bool hungry, bool injured)
        {
            string key = $"{mood}|{hungry}|{injured}";
            if (key == _key) return;
            _key = key;
            _needs.Clear();
            if (hungry) _needs.Add(CareNeed.Food);
            if (injured) _needs.Add(CareNeed.Potion);

            // 바라는 것마다 아이콘 하나: 배고파요(먹이) / 아파요(물약). 아이콘을 누르면 그 목록이 열린다
            Flow.Clear();
            var row = Flow.AddRow();
            foreach (var need in _needs)
            {
                var icon = need == CareNeed.Food ? _nest.icons.meat
                    : _nest.icons.potion ? _nest.icons.potion : _nest.icons.bandage;
                row.Icon(icon, need == CareNeed.Food && mood == CareIcons.Mood.Starving ? 1.25f : 1f);
            }
            var images = Flow.GetComponentsInChildren<Image>();
            for (int i = 0; i < images.Length && i < _needs.Count; i++)
            {
                var need = _needs[i];
                images[i].raycastTarget = true;
                var btn = images[i].gameObject.AddComponent<Button>();
                btn.targetGraphic = images[i];
                btn.onClick.AddListener(() => Toggle(need));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(_root);
        }

        /// <summary>
        /// 드래곤 머리 위 지점을 캔버스 좌표로. 카메라 뒤면 false.
        /// 몸 전체가 아니라 머리(Head) 둘레만 잰다: 날개·꼬리·스킨 모델·꺼 둔 기본 몸까지 넣으면
        /// 꼭대기가 화면 위로 넘어가 말풍선이 사라졌다. 화면 끝에 걸리면 안쪽으로 밀어 넣어 항상 다 보이게 한다.
        /// </summary>
        bool HeadOnScreen(out Vector2 local)
        {
            local = default;
            if (!_head || !_head.IsChildOf(_dragon.transform)) _head = FindHead(_dragon.transform);
            if (!TopOf(_head ? _head : _dragon.transform, out var b) && !(_head && TopOf(_dragon.transform, out b)))
                return false;
            float scale = Mathf.Max(0.1f, _dragon.transform.lossyScale.y);
            var world = new Vector3(b.center.x, b.max.y + headGap * scale, b.center.z);

            // 화면 픽셀이 아니라 화면 비율(0~1)로 잡는다: 해상도·캔버스 모드가 달라도 같은 자리
            Vector3 vp = _cam.WorldToViewportPoint(world);
            if (vp.z <= 0f) return false;
            var size = _canvas.rect.size;
            local = new Vector2((vp.x - 0.5f) * size.x, (vp.y - 0.5f) * size.y);

            // 말풍선(꼬리 포함)이 화면 안에 다 들어오게
            const float margin = 12f;
            var box = _root.rect.size;
            float halfW = Mathf.Max(0f, size.x * 0.5f - box.x * 0.5f - margin);
            local.x = Mathf.Clamp(local.x, -halfW, halfW);
            float top = size.y * 0.5f - box.y - tail - bob - margin;
            float bottom = -size.y * 0.5f + margin;
            local.y = Mathf.Clamp(local.y, bottom, Mathf.Max(bottom, top));
            return true;
        }

        /// <summary>root 아래 켜져 있는 모습(메시)만 모은 둘레. 효과·꺼 둔 기본 몸은 뺀다</summary>
        static bool TopOf(Transform root, out Bounds b)
        {
            b = default;
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (any) b.Encapsulate(r.bounds);
                else { b = r.bounds; any = true; }
            }
            return any;
        }

        static Transform FindHead(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>())
                if (t.name == "Head") return t;
            return null;
        }

        // ───────── 그림 ─────────

        static Sprite RoundSprite()
        {
            if (_roundSprite) return _roundSprite;
            const int n = 48;
            const float r = 18f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // 모서리 반지름 r인 둥근 네모
                float dx = Mathf.Max(0f, Mathf.Max(r - (x + 0.5f), (x + 0.5f) - (n - r)));
                float dy = Mathf.Max(0f, Mathf.Max(r - (y + 0.5f), (y + 0.5f) - (n - r)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d));
            }
            tex.SetPixels32(px);
            tex.Apply();
            _roundSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return _roundSprite;
        }

        static Sprite TailSprite()
        {
            if (_tailSprite) return _tailSprite;
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // 위가 넓고 아래가 뾰족한 세모
                float half = (y + 0.5f) / n * (n * 0.5f);
                float d = half - Mathf.Abs(x + 0.5f - n * 0.5f);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(d));
            }
            tex.SetPixels32(px);
            tex.Apply();
            _tailSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 1f), 100f);
            return _tailSprite;
        }
    }
}
