using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Nests;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 돌 고리 길 도전 중 표시 (안내 문구 없음): 위 가운데, 체력 바들 아래.
    /// - 남은 시간: 줄어드는 둥근 게이지 (가운데 남은 초). 4분의 1 아래로 남으면 붉어지며 빨리 깜박인다
    /// - 고리: 길의 고리 수만큼 작은 점. 지나간 고리는 금빛, 다음 고리는 하얗게 숨 쉰다
    /// 성공하면 게이지가 금빛으로 가득 차며 부풀었다 사라지고(최고 기록이면 둘레에 금빛 테가 한 번 더 퍼진다), 실패하면 붉게 잦아들며 사라진다.
    /// <see cref="RingTrailEvent"/>가 붙인다.
    /// </summary>
    public class RingTrailHUD : MonoBehaviour
    {
        [Tooltip("화면 위에서 게이지 가운데까지 (1920x1080 기준 px)")]
        public float top = 250f;
        public float gaugeSize = 116f;
        public float dotSize = 16f;
        public float dotGap = 24f;

        static readonly Color Back = new Color(0f, 0f, 0f, 0.45f);
        static readonly Color Low = new Color(1f, 0.42f, 0.3f);
        static readonly Color DotIdle = new Color(1f, 1f, 1f, 0.28f);
        static Sprite _circle;

        RingTrailEvent _event;
        RectTransform _root;
        CanvasGroup _group;
        Image _fill;
        Image _halo;
        Text _seconds;
        readonly List<Image> _dots = new List<Image>();
        float _pop;      // 시작·성공 때 부푸는 정도 1 → 0
        float _outro;    // 사라지는 중: 남은 시간 (초)
        bool _success;
        bool _best;
        float _haloT;    // 최고 기록 테 1 → 0
        int _lastSecond = -1;

        void Start()
        {
            _event = GetComponent<RingTrailEvent>() ?? RingTrailEvent.Instance;
            BuildCanvas();
            if (_event == null) return;
            _event.Started += OnStarted;
            _event.Completed += OnCompleted;
            _event.Failed += OnFailed;
        }

        void OnDestroy()
        {
            if (_event == null) return;
            _event.Started -= OnStarted;
            _event.Completed -= OnCompleted;
            _event.Failed -= OnFailed;
        }

        void OnStarted()
        {
            _outro = 0f;
            _success = false;
            _best = false;
            _haloT = 0f;
            _pop = 1f;
            _lastSecond = -1;
            MakeDots(_event.RingCount);
            _group.alpha = 1f;
            _root.gameObject.SetActive(true);
        }

        void OnCompleted(float time, bool best, float xp)
        {
            _success = true;
            _best = best;
            _haloT = best ? 1f : 0f;
            _pop = 1f;
            _outro = 1.8f;
            _fill.fillAmount = 1f;
            _fill.color = RingTrailEvent.Gold;
            _seconds.text = time.ToString("0.0");
            foreach (var d in _dots) d.color = RingTrailEvent.Gold;
        }

        void OnFailed()
        {
            if (!_root.gameObject.activeSelf) return;
            _success = false;
            _outro = 0.9f;
            _fill.color = Low;
        }

        void Update()
        {
            if (!_root || !_root.gameObject.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            _pop = Mathf.MoveTowards(_pop, 0f, dt * 3f);
            _root.localScale = Vector3.one * (1f + 0.18f * Smooth(_pop));

            if (_outro > 0f)
            {
                _outro -= dt;
                // 성공은 잠깐 머물다 사라지고, 실패는 곧바로 잦아든다
                float fade = _success ? Mathf.Clamp01(_outro / 0.6f) : Mathf.Clamp01(_outro / 0.9f);
                _group.alpha = fade;
                if (_success && _best)
                {
                    _haloT = Mathf.MoveTowards(_haloT, 0f, dt * 1.1f);
                    _halo.enabled = true;
                    _halo.rectTransform.localScale = Vector3.one * (1f + (1f - _haloT) * 0.9f);
                    _halo.color = new Color(RingTrailEvent.Gold.r, RingTrailEvent.Gold.g, RingTrailEvent.Gold.b, _haloT * 0.8f);
                }
                if (_outro <= 0f)
                {
                    _halo.enabled = false;
                    _root.gameObject.SetActive(false);
                }
                return;
            }

            var run = _event ? _event.Run : null;
            if (run == null || !run.Active) return;
            float left = run.TimeLeft, frac = run.TimeLimit > 0f ? left / run.TimeLimit : 0f;
            _fill.fillAmount = frac;
            bool low = frac < 0.25f;
            float blink = low ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f) : 1f;
            _fill.color = low ? Color.Lerp(Low, Color.white, 0.25f * blink) : RingTrailEvent.NextColor;
            int sec = Mathf.CeilToInt(left);
            if (sec != _lastSecond)
            {
                _lastSecond = sec;
                _seconds.text = sec.ToString();
            }
            _seconds.color = low ? Color.Lerp(Low, Color.white, blink * 0.5f) : Color.white;

            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            for (int i = 0; i < _dots.Count; i++)
            {
                // 점은 지나가는 차례대로 왼쪽부터 (마지막 고리에서 시작해도 왼쪽부터 찬다)
                int ring = run.Direction > 0 ? i : _dots.Count - 1 - i;
                var d = _dots[i];
                if (run.IsPassed(ring))
                {
                    d.color = RingTrailEvent.Gold;
                    d.rectTransform.localScale = Vector3.one;
                }
                else if (ring == run.Next)
                {
                    d.color = Color.Lerp(RingTrailEvent.NextColor, Color.white, breathe);
                    d.rectTransform.localScale = Vector3.one * (1.1f + 0.2f * breathe);
                }
                else
                {
                    d.color = DotIdle;
                    d.rectTransform.localScale = Vector3.one * 0.85f;
                }
            }
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        // ───────── 화면 만들기 ─────────

        void BuildCanvas()
        {
            var canvasGo = new GameObject("RingTrailHUD", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40; // 비행 HUD 위, 일시 정지·종료 팝업 아래
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = canvasGo.GetComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            _root = new GameObject("Gauge", typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(canvasGo.transform, false);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 1f);
            _root.pivot = new Vector2(0.5f, 0.5f);
            _root.anchoredPosition = new Vector2(0f, -top);
            _root.sizeDelta = new Vector2(gaugeSize, gaugeSize);

            _halo = Circle(_root, "BestHalo", gaugeSize * 1.12f, Color.clear);
            _halo.enabled = false;
            Circle(_root, "Back", gaugeSize, Back);
            _fill = Circle(_root, "Time", gaugeSize * 0.92f, RingTrailEvent.NextColor);
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Radial360;
            _fill.fillOrigin = (int)Image.Origin360.Top;
            _fill.fillClockwise = false;
            // 가운데를 비워 테 모양 게이지로
            Circle(_root, "Hole", gaugeSize * 0.7f, new Color(0.05f, 0.08f, 0.1f, 0.85f));

            var textGo = new GameObject("Seconds", typeof(RectTransform), typeof(Text));
            var tr = textGo.GetComponent<RectTransform>();
            tr.SetParent(_root, false);
            tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0.5f, 0.5f);
            tr.sizeDelta = new Vector2(gaugeSize, gaugeSize * 0.6f);
            _seconds = textGo.GetComponent<Text>();
            var anyText = FindAnyObjectByType<Text>();
            _seconds.font = anyText && anyText.font ? anyText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _seconds.fontSize = 38;
            _seconds.fontStyle = FontStyle.Bold;
            _seconds.alignment = TextAnchor.MiddleCenter;
            _seconds.raycastTarget = false;
            var shadow = textGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);

            _root.gameObject.SetActive(false);
        }

        void MakeDots(int count)
        {
            foreach (var d in _dots)
                if (d) Destroy(d.gameObject);
            _dots.Clear();
            float width = (count - 1) * dotGap;
            for (int i = 0; i < count; i++)
            {
                var img = Circle(_root, "Ring" + i, dotSize, DotIdle);
                img.rectTransform.anchoredPosition = new Vector2(-width * 0.5f + i * dotGap, -gaugeSize * 0.5f - 22f);
                _dots.Add(img);
            }
        }

        static Image Circle(Transform parent, string name, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = CircleSprite();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>가장자리가 부드러운 흰 원 (런타임에 한 번 만든다)</summary>
        static Sprite CircleSprite()
        {
            if (_circle) return _circle;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float r = n * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - 0.5f - d) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _circle;
        }
    }
}
