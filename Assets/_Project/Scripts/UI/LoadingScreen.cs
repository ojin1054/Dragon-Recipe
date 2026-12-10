using System.Collections;
using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Nests;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 씬을 넘어갈 때 덮는 로딩 화면: 검은 바탕 가운데에 "Loading" 글자, 화면 아래에 진행 막대, 막대가 찬 끝을 따라 그 위를 나는 작은 드래곤.
    /// 화면을 먼저 덮고 나서 씬을 불러오고, 새 씬의 지형이 다 세워진 뒤(<see cref="NestWorld.Building"/>)에 서서히 걷힌다.
    /// 지형은 여러 프레임에 나눠 세우므로 그동안에도 드래곤과 막대가 계속 움직인다.
    /// 씬과 상관없이 하나만 살아 있다 (스스로 생성, DontDestroyOnLoad). 게임 시간이 멈춰 있어도 돈다.
    /// 덮여 있는 동안에는 키보드·마우스·패드를 꺼 둬서 키 입력이 아래 화면(비행·메뉴)으로 가지 않는다 (터치는 바탕이 막는다).
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        static LoadingScreen _instance;
        /// <summary>지금 씬을 불러오는 중인지 (이 동안 다시 부르면 무시한다)</summary>
        public static bool IsLoading => _instance && _instance._busy;

        const float FadeIn = 0.18f, FadeOut = 0.45f;
        /// <summary>막대에서 씬 불러오기가 차지하는 몫 (나머지는 지형 세우기)</summary>
        const float LoadShare = 0.3f;

        bool _busy;
        CanvasGroup _group;
        RectTransform _fill, _dragon;
        Text _label;
        RectTransform[] _streaks;
        float[] _streakSpeed;
        float _shown;
        /// <summary>로딩 동안 꺼 둔 입력 장치 (끝나면 이것만 다시 켠다)</summary>
        readonly List<InputDevice> _blocked = new List<InputDevice>();

        /// <summary>로딩 화면을 띄우고 씬을 불러온다</summary>
        public static void Load(string scene)
        {
            if (IsLoading) return;
            if (!_instance)
            {
                var go = new GameObject("LoadingScreen");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<LoadingScreen>();
                _instance.Build();
            }
            _instance.gameObject.SetActive(true);
            _instance.StartCoroutine(_instance.Run(scene));
        }

        IEnumerator Run(string scene)
        {
            _busy = true;
            _shown = 0f;
            SetProgress(0f);
            _group.blocksRaycasts = true;
            BlockInput();
            MusicPlayer.HoldFadeIn = true; // 새 곡은 화면이 걷힐 때부터 커진다 (R-398)
            // 화면을 덮는다
            for (float t = 0f; t < FadeIn; t += Time.unscaledDeltaTime)
            {
                _group.alpha = t / FadeIn;
                yield return null;
            }
            _group.alpha = 1f;
            yield return null; // 덮인 화면이 실제로 그려진 뒤에 불러오기 시작한다

            var op = SceneManager.LoadSceneAsync(scene);
            if (op == null) Debug.LogError($"[LoadingScreen] 씬을 불러올 수 없습니다: {scene}");
            else
            {
                while (!op.isDone)
                {
                    Advance(Mathf.Clamp01(op.progress / 0.9f) * LoadShare);
                    yield return null;
                }
            }
            // 새 씬이 켜진 뒤: 지형을 다 세울 때까지 덮고 있는다 (여러 프레임에 나눠 세운다)
            yield return null;
            while (NestWorld.Building)
            {
                Advance(LoadShare + (1f - LoadShare) * NestWorld.BuildProgress);
                yield return null;
            }
            // 막대를 끝까지 채우고, 카메라가 자리 잡을 틈을 준 뒤 걷는다
            while (_shown < 0.999f)
            {
                Advance(1f, 2.5f);
                yield return null;
            }
            SetProgress(1f);
            yield return null;
            _group.blocksRaycasts = false;
            UnblockInput();
            MusicPlayer.HoldFadeIn = false;
            for (float t = 0f; t < FadeOut; t += Time.unscaledDeltaTime)
            {
                _group.alpha = 1f - t / FadeOut;
                yield return null;
            }
            _group.alpha = 0f;
            _busy = false;
            gameObject.SetActive(false);
        }

        /// <summary>키보드·마우스·패드를 끈다 (켜져 있던 것만, 다시 켤 때 그것만 켠다)</summary>
        void BlockInput()
        {
            foreach (var d in InputSystem.devices)
            {
                if (!d.enabled || _blocked.Contains(d)) continue;
                if (!(d is Keyboard || d is Mouse || d is Gamepad || d is Joystick)) continue;
                InputSystem.DisableDevice(d);
                _blocked.Add(d);
            }
        }

        void UnblockInput()
        {
            foreach (var d in _blocked)
                if (d != null && d.added && !d.enabled) InputSystem.EnableDevice(d);
            _blocked.Clear();
        }

        // 도중에 꺼지거나 지워져도 입력이 꺼진 채로 남지 않게
        void OnDisable()
        {
            UnblockInput();
            MusicPlayer.HoldFadeIn = false;
        }

        /// <summary>막대를 target 쪽으로 부드럽게 채운다 (뒤로 가지는 않는다)</summary>
        void Advance(float target, float speed = 1.2f)
        {
            _shown = Mathf.MoveTowards(_shown, Mathf.Max(_shown, target), Mathf.Min(0.05f, Time.unscaledDeltaTime) * speed);
            SetProgress(_shown);
        }

        void Update()
        {
            if (_label)
            {
                // 점이 하나씩 늘었다 사라진다 (글자 폭은 그대로: 흔들리지 않는다)
                int dots = (int)(Time.unscaledTime * 2.5f) % 4;
                _label.text = "Loading" + new string('.', dots) + new string(' ', 3 - dots);
            }
            if (_streaks == null) return;
            // 바람 줄기가 뒤로 흘러 드래곤이 앞으로 나는 것처럼 보인다
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            for (int i = 0; i < _streaks.Length; i++)
            {
                var p = _streaks[i].anchoredPosition;
                p.x -= _streakSpeed[i] * dt;
                if (p.x < -1150f) p.x += 2300f;
                _streaks[i].anchoredPosition = p;
            }
        }

        void SetProgress(float v)
        {
            if (_fill) _fill.anchorMax = new Vector2(Mathf.Clamp01(v), 1f);
            // 드래곤은 막대가 찬 끝을 따라 그 위를 난다
            if (_dragon) _dragon.anchorMin = _dragon.anchorMax = new Vector2(Mathf.Clamp01(v), 1f);
        }

        // ───────── 만들기 ─────────

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2000; // 종료 팝업(1000)보다도 위
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;

            // 검은 바탕
            var back = MakeImage("Back", transform, null, Color.black);
            back.rectTransform.anchorMin = Vector2.zero;
            back.rectTransform.anchorMax = Vector2.one;
            back.rectTransform.offsetMin = back.rectTransform.offsetMax = Vector2.zero;
            back.raycastTarget = true; // 아래 화면을 누르지 못하게

            var round = RoundSprite();
            // 뒤로 흐르는 바람 줄기
            var rng = new System.Random(7);
            _streaks = new RectTransform[6];
            _streakSpeed = new float[_streaks.Length];
            for (int i = 0; i < _streaks.Length; i++)
            {
                float depth = (float)rng.NextDouble();
                var img = MakeImage("Wind", transform, round, new Color(1f, 1f, 1f, 0.06f + 0.16f * depth));
                img.type = Image.Type.Sliced;
                _streaks[i] = img.rectTransform;
                _streaks[i].sizeDelta = new Vector2(90f + 240f * depth, 3f + 3f * depth);
                _streaks[i].anchoredPosition = new Vector2((float)rng.NextDouble() * 2300f - 1150f, -440f + (float)rng.NextDouble() * 110f); // 막대 바로 위, 드래곤이 나는 높이
                _streakSpeed[i] = 500f + 900f * depth;
            }

            // 날아가는 드래곤
            var dragonGo = new GameObject("Dragon", typeof(RectTransform), typeof(CanvasRenderer), typeof(FlyingDragonGraphic));
            var drt = (RectTransform)dragonGo.transform;
            dragonGo.GetComponent<FlyingDragonGraphic>().raycastTarget = false;

            // 가운데 글자
            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(transform, false);
            _label = labelGo.GetComponent<Text>();
            _label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.fontSize = 46;
            _label.fontStyle = FontStyle.Bold;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.horizontalOverflow = HorizontalWrapMode.Overflow;
            _label.color = new Color(1f, 1f, 1f, 0.9f);
            _label.raycastTarget = false;
            _label.text = "Loading";
            _label.rectTransform.sizeDelta = new Vector2(600f, 70f);
            _label.rectTransform.anchoredPosition = Vector2.zero; // 화면 한가운데

            // 화면 아래 진행 막대
            var bar = MakeImage("Bar", transform, round, new Color(1f, 1f, 1f, 0.14f));
            bar.type = Image.Type.Sliced;
            var brt = bar.rectTransform;
            brt.anchorMin = new Vector2(0.12f, 0f);
            brt.anchorMax = new Vector2(0.88f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.offsetMin = new Vector2(0f, 72f);
            brt.offsetMax = new Vector2(0f, 88f);
            var fill = MakeImage("Fill", bar.transform, round, new Color(1f, 0.8f, 0.36f));
            fill.type = Image.Type.Sliced;
            _fill = fill.rectTransform;
            _fill.anchorMin = Vector2.zero;
            _fill.anchorMax = new Vector2(0f, 1f);
            _fill.offsetMin = _fill.offsetMax = Vector2.zero;

            // 작은 드래곤이 막대 위를, 막대가 찬 끝을 따라 난다
            drt.SetParent(bar.transform, false);
            drt.sizeDelta = new Vector2(480f, 360f);
            drt.pivot = new Vector2(0.5f, 0.5f);
            drt.anchorMin = drt.anchorMax = new Vector2(0f, 1f);
            drt.anchoredPosition = new Vector2(-6f, 34f);
            drt.localScale = Vector3.one * 0.3f;
            _dragon = drt;
        }

        static Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>가장자리가 부드러운 둥근 점 (막대에는 늘여 쓴다: 양 끝이 둥글다)</summary>
        static Sprite RoundSprite()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "LoadingRound", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                byte a = (byte)(255f * Mathf.Clamp01(c - d + 0.5f));
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * (size * 0.5f - 1f));
        }
    }

    /// <summary>
    /// 옆에서 본, 날갯짓하며 나는 드래곤 (그림 파일 없이 도형으로 그린다). 오른쪽을 보고 난다.
    /// 몸통은 꼬리 끝에서 머리까지 등뼈를 따라 굵기를 바꿔 가며 잇고, 꼬리는 물결친다.
    /// 날개는 어깨에서 펼친 막: 위아래로 접혔다 펴지고, 먼 쪽 날개는 조금 앞서 움직인다. 몸은 날갯짓과 반대로 오르내린다.
    /// </summary>
    public class FlyingDragonGraphic : MaskableGraphic
    {
        static readonly Color Body = new Color(0.74f, 0.68f, 0.96f), Belly = new Color(0.9f, 0.86f, 1f);
        static readonly Color Wing = new Color(1f, 0.62f, 0.78f), FarWing = new Color(0.62f, 0.36f, 0.52f), Horn = new Color(1f, 0.92f, 0.7f);
        const float Flap = 7.5f;

        // 등뼈를 따라가는 굵기 (자리 0 = 꼬리 끝, 1 = 주둥이 끝 → 반두께)
        static readonly float[] ThickAt = { 0f, 0.18f, 0.36f, 0.5f, 0.62f, 0.74f, 0.84f, 0.92f, 1f };
        static readonly float[] Thick = { 2f, 7f, 15f, 30f, 31f, 17f, 13f, 21f, 8f };

        void Update() => SetVerticesDirty();

        static float Sample(float[] at, float[] v, float s)
        {
            for (int i = 0; i + 1 < at.Length; i++)
                if (s <= at[i + 1])
                {
                    float t = Mathf.InverseLerp(at[i], at[i + 1], s);
                    return Mathf.Lerp(v[i], v[i + 1], t * t * (3f - 2f * t));
                }
            return v[v.Length - 1];
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float time = Application.isPlaying ? Time.unscaledTime : 0f;
            float beat = Mathf.Sin(time * Flap);
            var bob = new Vector2(0f, -beat * 9f);

            void Tri(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
            {
                int i = vh.currentVertCount;
                vh.AddVert(a + bob, ca, Vector2.zero);
                vh.AddVert(b + bob, cb, Vector2.zero);
                vh.AddVert(c + bob, cc, Vector2.zero);
                vh.AddTriangle(i, i + 1, i + 2);
            }

            // 등뼈: 꼬리는 물결치고 목은 들린다
            const int n = 30;
            var top = new Vector2[n + 1];
            var bottom = new Vector2[n + 1];
            var mid = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float s = (float)i / n;
                float x = Mathf.Lerp(-200f, 150f, s);
                float tail = Mathf.Clamp01((0.45f - s) / 0.45f);
                float y = Mathf.Sin(time * Flap - s * 9f) * 16f * tail * tail - 10f * tail;
                float neck = Mathf.Clamp01((s - 0.66f) / 0.34f);
                y += 46f * Mathf.Pow(neck, 1.25f) - 8f * neck * neck;
                mid[i] = new Vector2(x, y);
            }
            for (int i = 0; i <= n; i++)
            {
                var dir = (mid[Mathf.Min(n, i + 1)] - mid[Mathf.Max(0, i - 1)]).normalized;
                var normal = new Vector2(-dir.y, dir.x);
                float h = Sample(ThickAt, Thick, (float)i / n);
                top[i] = mid[i] + normal * h;
                bottom[i] = mid[i] - normal * h * 0.92f;
            }

            Vector2 shoulder = mid[(int)(n * 0.6f)] + new Vector2(0f, 16f);

            // 날개: 어깨에서 펼친 막. lift = 1이면 위로 활짝, 음수면 아래로 내려친다
            void DrawWing(Vector2 root, float lift, Color color, float size)
            {
                Vector2[] shape =
                {
                    new Vector2(26f, 34f), new Vector2(4f, 104f), new Vector2(-92f, 158f), new Vector2(-96f, 104f),
                    new Vector2(-128f, 82f), new Vector2(-104f, 50f), new Vector2(-112f, 24f), new Vector2(-76f, 12f), new Vector2(-60f, -12f)
                };
                // 내려칠 때는 날개가 조금 뒤로 젖혀진다
                float sweep = (1f - lift) * 22f;
                Vector2 P(Vector2 v) => root + new Vector2((v.x - sweep * (v.y / 160f)) * size, v.y * lift * size);
                var tip = Color.Lerp(color, Color.white, 0.12f);
                for (int i = 0; i + 1 < shape.Length; i++)
                    Tri(root, P(shape[i]), P(shape[i + 1]), color, i < 2 ? tip : color, color);
                // 날개 뼈대 (앞전)
                var bone = Color.Lerp(color, Body, 0.6f);
                Vector2 a = P(shape[0]), b = P(shape[1]), c = P(shape[2]);
                Tri(root + new Vector2(8f, 0f), a, root + new Vector2(-8f, 0f), bone, bone, bone);
                Tri(a, b, a + new Vector2(-9f, -4f), bone, bone, bone);
                Tri(b, c, b + new Vector2(-9f, -5f), bone, bone, bone);
            }

            // 먼 쪽 날개 (몸 뒤, 조금 앞서 움직인다)
            float farLift = Mathf.Lerp(-0.5f, 1f, Mathf.Sin(time * Flap + 0.5f) * 0.5f + 0.5f);
            DrawWing(shoulder + new Vector2(16f, 4f), farLift, FarWing, 0.92f);

            // 뒷다리와 앞다리 (몸에 붙여 접었다)
            Vector2 hip = mid[(int)(n * 0.47f)], chest = mid[(int)(n * 0.64f)];
            Tri(hip + new Vector2(8f, -14f), hip + new Vector2(-14f, -22f), hip + new Vector2(-44f, -44f), Body, Body, Body);
            Tri(chest + new Vector2(6f, -18f), chest + new Vector2(-16f, -20f), chest + new Vector2(-30f, -46f), Body, Body, Body);

            // 몸통: 등은 짙고 배는 밝다
            for (int i = 0; i < n; i++)
            {
                Tri(top[i], top[i + 1], bottom[i], Body, Body, Belly);
                Tri(top[i + 1], bottom[i + 1], bottom[i], Body, Belly, Belly);
            }
            // 꼬리 끝의 화살촉
            var tipDir = (mid[0] - mid[2]).normalized;
            var tipSide = new Vector2(-tipDir.y, tipDir.x);
            Tri(mid[0] + tipDir * 30f, mid[1] + tipSide * 15f, mid[1] - tipSide * 15f, Wing, Wing, Wing);
            // 뿔 둘과 등의 가시
            Vector2 head = mid[(int)(n * 0.9f)], headUp = top[(int)(n * 0.9f)];
            Tri(headUp + new Vector2(4f, -4f), headUp + new Vector2(-12f, -6f), headUp + new Vector2(-34f, 30f), Horn, Horn, Horn);
            Tri(headUp + new Vector2(-10f, -6f), headUp + new Vector2(-24f, -10f), headUp + new Vector2(-50f, 14f), Horn, Horn, Horn);
            for (int i = 9; i <= 21; i += 3)
                Tri(top[i] + new Vector2(7f, -2f), top[i] + new Vector2(-7f, -2f), top[i] + new Vector2(-9f, 13f), Wing, Wing, Wing);
            // 눈
            var eye = head + new Vector2(6f, 7f);
            var dark = new Color(0.12f, 0.1f, 0.2f);
            Tri(eye + new Vector2(-5f, 0f), eye + new Vector2(0f, 5f), eye + new Vector2(5f, 0f), dark, dark, dark);
            Tri(eye + new Vector2(-5f, 0f), eye + new Vector2(5f, 0f), eye + new Vector2(0f, -4f), dark, dark, dark);

            // 가까운 쪽 날개 (몸 앞)
            float lift = Mathf.Lerp(-0.5f, 1f, beat * 0.5f + 0.5f);
            DrawWing(shoulder, lift, Wing, 1f);
        }
    }
}
