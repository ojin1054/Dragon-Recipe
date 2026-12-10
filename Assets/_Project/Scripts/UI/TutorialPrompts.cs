using System;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Skills;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 튜토리얼 화면 (R-400). 처음 날 때 지금 눌러야 할 버튼을 화면 아래 가운데에 키 모양으로 띄우고, 그 키가 눌리는 모습
    /// (톡톡 / 꾹 / 떼기 / 네 방향)을 되풀이해 보여 준다. 문장은 쓰지 않는다 (CLAUDE.md 화면 문구 규칙).
    /// 마지막으로 누른 장치에 맞춰 키보드 키·마우스·패드 버튼 모양으로 바뀐다. 해낸 단계는 금빛으로 번쩍이고 사라지며
    /// PlayerPrefs(<see cref="PrefKey"/>)에 남아 다시 나오지 않는다. 비행 씬에 스스로 붙는다. 모바일에서는 띄우지 않는다.
    /// </summary>
    public class TutorialPrompts : MonoBehaviour
    {
        public const string PrefKey = "tutorial_done";

        /// <summary>끝낸 단계 (비트)</summary>
        public static int Done
        {
            get => PlayerPrefs.GetInt(PrefKey, 0);
            private set
            {
                PlayerPrefs.SetInt(PrefKey, value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>튜토리얼을 처음부터 다시 (저장 초기화 때)</summary>
        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(PrefKey);
            PlayerPrefs.Save();
        }

        [Tooltip("화면 아래에서 아이콘 가운데까지 (1920x1080 기준 px)")]
        public float bottom = 250f;
        [Tooltip("단계가 정해진 뒤 아이콘이 뜨기까지 (초). 이미 아는 사람은 그 전에 해 버린다")]
        public float appearDelay = 0.7f;

        FlightSession _session;
        DragonFlightController _dragon;
        DragonInput _input;
        DragonSkills _skills;
        IDisposable _anyButton;

        int _done;
        TutorialRules.Step _shown = TutorialRules.Step.None;
        TutorialRules.Step _want = TutorialRules.Step.None;
        float _wantSince;
        float _launchTime = -999f;
        int _airFlaps;
        float _steerTime;
        bool _pad;
        bool _padShown;

        // 화면
        RectTransform _root;
        CanvasGroup _group;
        Font _font;
        float _alpha;
        float _pop;
        float _clock;
        // 해낸 단계가 금빛으로 번쩍이며 사라지는 중 (남은 비율 1 → 0)
        float _finish;

        Key _single;
        readonly Key[] _arrows = new Key[4];
        Image _barBack, _barFill;
        GameObject _stick;
        RectTransform _knob;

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
            if (Application.isMobilePlatform) return; // Steam PC 기준 (모바일은 화면 버튼이 따로 있다)
            if (Done == TutorialRules.AllDone) return;
            if (FindAnyObjectByType<TutorialPrompts>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session || !session.dragon) return;
            var go = new GameObject("TutorialPrompts");
            go.AddComponent<TutorialPrompts>()._session = session;
        }

        // ───────── 수명 ─────────

        void Start()
        {
            if (!_session) _session = FindAnyObjectByType<FlightSession>();
            if (!_session) { Destroy(gameObject); return; }
            _dragon = _session.dragon;
            _input = _session.input;
            _skills = FindAnyObjectByType<DragonSkills>();
            _done = Done;
            _pad = Gamepad.current != null && Keyboard.current == null;

            if (_dragon)
            {
                _dragon.Launched += OnLaunched;
                _dragon.Flapped += OnFlapped;
            }
            if (_skills) _skills.Used += OnSkillUsed;
            _anyButton = InputSystem.onAnyButtonPress.Call(OnAnyButton);
            BuildCanvas();
        }

        void OnDestroy()
        {
            if (_dragon)
            {
                _dragon.Launched -= OnLaunched;
                _dragon.Flapped -= OnFlapped;
            }
            if (_skills) _skills.Used -= OnSkillUsed;
            _anyButton?.Dispose();
        }

        void OnAnyButton(InputControl c)
        {
            if (c == null || c.device == null) return;
            if (c.device is Gamepad) _pad = true;
            else if (c.device is Keyboard || c.device is Mouse) _pad = false;
        }

        void OnLaunched(LaunchPlan plan)
        {
            _launchTime = Time.time;
            _airFlaps = 0;
            Complete(TutorialRules.Step.Release);
        }

        void OnFlapped(FlapOutcome outcome)
        {
            if (_session.Current != FlightSession.State.Flying || !_dragon.IsFlying) return;
            if (++_airFlaps >= TutorialRules.FlapsNeeded) Complete(TutorialRules.Step.Flap);
        }

        void OnSkillUsed(SkillSpec spec)
        {
            if (spec == null) return;
            if (spec.kind == SkillKind.Orb) Complete(TutorialRules.Step.Bolt);
            else if (spec.kind == SkillKind.Breath) Complete(TutorialRules.Step.Breath);
        }

        void Complete(TutorialRules.Step s)
        {
            if (TutorialRules.IsDone(_done, s)) return;
            _done = TutorialRules.MarkDone(_done, s);
            Done = _done;
            if (_shown == s && _alpha > 0.05f) _finish = 1f;
        }

        void Update()
        {
            if (!_root) return;
            float dt = Time.unscaledDeltaTime;
            _clock += dt;

            if (Gamepad.current != null && Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.25f) _pad = true;
            if (_shown != TutorialRules.Step.None && _finish <= 0f && _pad != _padShown) Rebuild(_shown);

            var ctx = ReadContext();
            TrackProgress(ctx);

            var pick = GamePause.IsPaused ? TutorialRules.Step.None : TutorialRules.Pick(ctx, _done);
            if (pick != _want)
            {
                _want = pick;
                _wantSince = Time.unscaledTime;
            }

            if (_finish > 0f)
            {
                // 금빛으로 번쩍이며 부풀었다 사라진다
                _finish = Mathf.MoveTowards(_finish, 0f, dt * 2.2f);
                _alpha = _finish;
                PressAll(1f);
                _root.localScale = Vector3.one * (1f + 0.25f * (1f - _finish));
                _group.alpha = _alpha;
                if (_finish <= 0f) Show(TutorialRules.Step.None);
                return;
            }

            bool ready = _want != TutorialRules.Step.None && Time.unscaledTime - _wantSince >= appearDelay;
            if (_want != _shown && (ready || _want == TutorialRules.Step.None))
            {
                // 바뀔 때는 먼저 사라졌다가 새로 뜬다
                _alpha = Mathf.MoveTowards(_alpha, 0f, dt * 6f);
                if (_alpha <= 0f) Show(ready ? _want : TutorialRules.Step.None);
            }
            else if (_shown != TutorialRules.Step.None)
            {
                _alpha = Mathf.MoveTowards(_alpha, 1f, dt * 4f);
            }

            _group.alpha = _alpha;
            _pop = Mathf.MoveTowards(_pop, 0f, dt * 3f);
            _root.localScale = Vector3.one * (1f + 0.2f * _pop * _pop);
            if (_shown != TutorialRules.Step.None) Animate();
        }

        TutorialRules.Context ReadContext()
        {
            var c = new TutorialRules.Context();
            if (!_dragon || _dragon.Model == null) return c;
            var run = _dragon.RunUp;
            var p = _dragon.Model.Params;
            bool ready = _session.Current == FlightSession.State.Ready || (_session.Current == FlightSession.State.Flying && _dragon.InField);
            if (ready && run != null)
            {
                c.onGround = true;
                c.runStarted = run.Started;
                c.inJumpZone = run.InJumpZone(p);
                c.crouching = run.IsCrouching;
            }
            c.flying = _session.Current == FlightSession.State.Flying && _dragon.IsFlying
                       && !_dragon.IsUnderwater && !_dragon.IsScripted && !_dragon.IsSinking;
            c.airTime = Time.time - _launchTime;
            c.carrying = _session.Result != null && _session.Result.CarriedCount > 0;
            c.stamina01 = p.maxStamina > 0f ? _dragon.Model.Stamina / p.maxStamina : 1f;
            c.hasBolt = _skills && _skills.Orb != null;
            c.hasBreath = _skills && _skills.Breath != null;
            return c;
        }

        /// <summary>아이콘이 떠 있든 아니든, 해낸 동작은 끝난 것으로 친다</summary>
        void TrackProgress(in TutorialRules.Context c)
        {
            if (c.onGround && c.runStarted) Complete(TutorialRules.Step.Run);
            if (c.onGround && c.crouching) Complete(TutorialRules.Step.Crouch);
            if (c.flying && _input && !GamePause.IsPaused && _input.Move.sqrMagnitude > 0.25f)
            {
                _steerTime += Time.deltaTime;
                if (_steerTime >= TutorialRules.SteerNeeded) Complete(TutorialRules.Step.Steer);
            }
            if (c.flying && _dragon.IsEating) Complete(TutorialRules.Step.Eat);
        }

        // ───────── 아이콘 ─────────

        static readonly Color Gold = new Color(1f, 0.83f, 0.35f);
        static readonly Color FaceColor = new Color(0.93f, 0.95f, 0.97f);
        static readonly Color LipColor = new Color(0.45f, 0.5f, 0.56f);
        static readonly Color LabelColor = new Color(0.14f, 0.17f, 0.22f);
        const float Lip = 9f;

        /// <summary>눌리는 키 하나 (키보드 키, 패드 버튼, 마우스)</summary>
        class Key
        {
            public RectTransform root;
            public RectTransform face;
            public Image faceImage;
            public Image lip;
            public Text label;
            public Image mouseHalf;
            public Color faceColor = FaceColor;
            public float lip3d = Lip;
        }

        void Show(TutorialRules.Step s)
        {
            _shown = s;
            _finish = 0f;
            _root.localScale = Vector3.one;
            Rebuild(s);
            if (s != TutorialRules.Step.None)
            {
                _pop = 1f;
                _clock = 0f;
            }
        }

        void Rebuild(TutorialRules.Step s)
        {
            _padShown = _pad;
            for (int i = _root.childCount - 1; i >= 0; i--) Destroy(_root.GetChild(i).gameObject);
            _single = null;
            for (int i = 0; i < 4; i++) _arrows[i] = null;
            _barBack = _barFill = null;
            _stick = null;
            _knob = null;
            if (s == TutorialRules.Step.None) return;

            if (s == TutorialRules.Step.Steer)
            {
                if (_pad) MakeStick();
                else MakeArrows();
                return;
            }

            _single = _pad ? MakePadButton(PadButton(s)) : MakeBound(BindingOf(s));
            if (TutorialRules.MotionOf(s) == TutorialRules.Motion.Hold)
            {
                float w = Mathf.Max(90f, _single.root.sizeDelta.x);
                _barBack = MakeImage(_root, "HoldBack", RoundSprite(), new Color(0f, 0f, 0f, 0.45f), new Vector2(w, 12f));
                _barBack.rectTransform.anchoredPosition = new Vector2(0f, -_single.root.sizeDelta.y * 0.5f - 22f);
                _barFill = MakeImage(_barBack.rectTransform, "HoldFill", RoundSprite(), Gold, new Vector2(w - 4f, 8f));
                _barFill.type = Image.Type.Filled;
                _barFill.fillMethod = Image.FillMethod.Horizontal;
                _barFill.fillOrigin = 0;
            }
        }

        void Animate()
        {
            var m = TutorialRules.MotionOf(_shown);
            if (_shown == TutorialRules.Step.Steer)
            {
                int k = TutorialRules.SteerKey(_clock, out float press);
                if (_knob)
                {
                    // 스틱 손잡이가 위 → 왼쪽 → 아래 → 오른쪽으로 밀렸다 돌아온다
                    var dir = k == 0 ? Vector2.up : k == 1 ? Vector2.left : k == 2 ? Vector2.down : Vector2.right;
                    _knob.anchoredPosition = dir * (24f * press);
                }
                for (int i = 0; i < 4; i++)
                    if (_arrows[i] != null) Press(_arrows[i], i == k ? press : 0f);
                return;
            }
            if (_single == null) return;
            TutorialRules.Animate(m, _clock, out float p, out float ring);
            Press(_single, p);
            if (_barFill) _barFill.fillAmount = ring;
        }

        static void Press(Key k, float press)
        {
            if (k.face) k.face.anchoredPosition = new Vector2(0f, k.lip3d * (1f - press));
            if (k.faceImage) k.faceImage.color = Color.Lerp(k.faceColor, Color.Lerp(k.faceColor, Gold, 0.55f), press);
            if (k.mouseHalf) k.mouseHalf.color = new Color(Gold.r, Gold.g, Gold.b, 0.45f + 0.55f * press);
        }

        void PressAll(float press)
        {
            if (_single != null) Press(_single, press);
            for (int i = 0; i < 4; i++)
                if (_arrows[i] != null) Press(_arrows[i], press);
            if (_barFill) _barFill.fillAmount = 1f;
        }

        // ───────── 어떤 버튼인지 ─────────

        static KeyBindings.Key BindingOf(TutorialRules.Step s)
        {
            switch (s)
            {
                case TutorialRules.Step.Crouch:
                case TutorialRules.Step.Release: return KeyBindings.Key.Crouch;
                case TutorialRules.Step.Eat: return KeyBindings.Key.Eat;
                case TutorialRules.Step.Bolt: return KeyBindings.Key.Bolt;
                case TutorialRules.Step.Breath: return KeyBindings.Key.Breath;
                default: return KeyBindings.Key.Flap;
            }
        }

        /// <summary>패드 버튼 (DragonInput·DragonSkills의 패드 연결과 같다)</summary>
        static string PadButton(TutorialRules.Step s)
        {
            switch (s)
            {
                case TutorialRules.Step.Crouch:
                case TutorialRules.Step.Release: return "B";
                case TutorialRules.Step.Eat: return "X";
                case TutorialRules.Step.Bolt: return "RB";
                case TutorialRules.Step.Breath: return "LB";
                default: return "A";
            }
        }

        /// <summary>키 설정에 묶인 버튼 모양: 마우스 버튼이면 마우스, 아니면 키보드 키</summary>
        Key MakeBound(KeyBindings.Key key)
        {
            string path = KeyBindings.Path(key);
            if (path == "<Mouse>/leftButton") return MakeMouse(0);
            if (path == "<Mouse>/rightButton") return MakeMouse(1);
            if (path == "<Mouse>/middleButton") return MakeMouse(2);
            return MakeKey(_root, TutorialRules.ShortName(KeyBindings.Display(path)), Vector2.zero);
        }

        // ───────── 모양 만들기 ─────────

        void MakeArrows()
        {
            // 위 키 하나, 그 아래 왼쪽·아래·오른쪽 (역 T자)
            const float size = 76f, gap = 10f;
            var up = MakeKey(_root, TutorialRules.ShortName(KeyBindings.Display(KeyBindings.Path(KeyBindings.Key.Forward))), new Vector2(0f, size * 0.5f + gap * 0.5f), size);
            var left = MakeKey(_root, TutorialRules.ShortName(KeyBindings.Display(KeyBindings.Path(KeyBindings.Key.Left))), new Vector2(-size - gap, -size * 0.5f - gap * 0.5f), size);
            var down = MakeKey(_root, TutorialRules.ShortName(KeyBindings.Display(KeyBindings.Path(KeyBindings.Key.Back))), new Vector2(0f, -size * 0.5f - gap * 0.5f), size);
            var right = MakeKey(_root, TutorialRules.ShortName(KeyBindings.Display(KeyBindings.Path(KeyBindings.Key.Right))), new Vector2(size + gap, -size * 0.5f - gap * 0.5f), size);
            _arrows[0] = up;
            _arrows[1] = left;
            _arrows[2] = down;
            _arrows[3] = right;
        }

        void MakeStick()
        {
            // 패드 왼쪽 스틱: 어두운 홈 위에 손잡이가 네 방향으로 밀린다
            _stick = new GameObject("Stick", typeof(RectTransform));
            var rt = _stick.GetComponent<RectTransform>();
            rt.SetParent(_root, false);
            rt.sizeDelta = new Vector2(120f, 120f);
            MakeImage(rt, "Shadow", CircleSprite(), new Color(0f, 0f, 0f, 0.35f), new Vector2(124f, 124f)).rectTransform.anchoredPosition = new Vector2(0f, -4f);
            MakeImage(rt, "Well", CircleSprite(), new Color(0.2f, 0.23f, 0.28f, 0.92f), new Vector2(116f, 116f));
            MakeImage(rt, "Rim", CircleSprite(), new Color(0.32f, 0.36f, 0.42f, 1f), new Vector2(96f, 96f));
            MakeImage(rt, "Inner", CircleSprite(), new Color(0.16f, 0.18f, 0.22f, 1f), new Vector2(88f, 88f));
            var knob = MakeImage(rt, "Knob", CircleSprite(), LipColor, new Vector2(64f, 64f));
            _knob = knob.rectTransform;
            var top = MakeImage(_knob, "Top", CircleSprite(), FaceColor, new Vector2(58f, 58f));
            top.rectTransform.anchoredPosition = new Vector2(0f, 3f);
            MakeImage(top.rectTransform, "Dimple", CircleSprite(), new Color(0.8f, 0.83f, 0.87f), new Vector2(34f, 34f));
            var l = MakeText(rt, "L", 24, new Color(0.9f, 0.92f, 0.95f, 0.75f));
            l.rectTransform.anchoredPosition = new Vector2(-70f, 46f);
        }

        Key MakePadButton(string name)
        {
            if (name.Length == 1)
            {
                // 얼굴 버튼: 둥근 버튼에 글자, 버튼마다 색
                var k = MakeKey(_root, name, Vector2.zero, 84f, true);
                Color c = name == "A" ? new Color(0.38f, 0.78f, 0.36f) : name == "B" ? new Color(0.9f, 0.36f, 0.32f)
                    : name == "X" ? new Color(0.32f, 0.56f, 0.95f) : new Color(0.98f, 0.8f, 0.25f);
                k.faceColor = Color.Lerp(new Color(0.16f, 0.18f, 0.22f), c, 0.18f);
                k.faceImage.color = k.faceColor;
                k.lip.color = new Color(0.08f, 0.09f, 0.11f);
                k.label.color = c;
                k.label.fontSize = 40;
                return k;
            }
            // 어깨 버튼: 납작하고 넓은 키
            var s = MakeKey(_root, name, Vector2.zero, 64f, false, 120f);
            s.faceColor = new Color(0.22f, 0.24f, 0.29f);
            s.faceImage.color = s.faceColor;
            s.lip.color = new Color(0.08f, 0.09f, 0.11f);
            s.label.color = new Color(0.92f, 0.94f, 0.97f);
            return s;
        }

        Key MakeMouse(int button)
        {
            // 마우스 몸통 위에 누를 쪽(왼쪽·오른쪽·휠)만 금빛으로 숨 쉰다
            var k = new Key();
            var go = new GameObject("Mouse", typeof(RectTransform));
            k.root = go.GetComponent<RectTransform>();
            k.root.SetParent(_root, false);
            k.root.sizeDelta = new Vector2(84f, 120f);
            k.lip3d = 0f;
            MakeImage(k.root, "Shadow", PillSprite(), new Color(0f, 0f, 0f, 0.35f), new Vector2(88f, 124f)).rectTransform.anchoredPosition = new Vector2(0f, -5f);
            var body = MakeImage(k.root, "Body", PillSprite(), FaceColor, new Vector2(84f, 120f));
            if (button == 2)
            {
                var wheel = MakeImage(body.rectTransform, "Wheel", PillSprite(), Gold, new Vector2(14f, 30f));
                wheel.rectTransform.anchoredPosition = new Vector2(0f, 30f);
                k.mouseHalf = wheel;
            }
            else
            {
                // 누를 쪽 버튼 칸(몸통 위쪽 절반의 왼쪽 또는 오른쪽)만 잘라 보이는 창 안에 몸통 모양을 금빛으로 한 번 더 그린다
                float side = button == 0 ? -21f : 21f;
                var clip = new GameObject("ButtonClip", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
                clip.SetParent(body.rectTransform, false);
                clip.sizeDelta = new Vector2(42f, 51f);
                clip.anchoredPosition = new Vector2(side, 34.5f);
                var half = MakeImage(clip, "Button", PillSprite(), Gold, new Vector2(84f, 120f));
                half.rectTransform.anchoredPosition = new Vector2(-side, -34.5f);
                k.mouseHalf = half;
            }
            var seam = MakeImage(body.rectTransform, "Seam", null, new Color(0.6f, 0.64f, 0.7f), new Vector2(3f, 50f));
            seam.rectTransform.anchoredPosition = new Vector2(0f, 35f);
            var belt = MakeImage(body.rectTransform, "Belt", null, new Color(0.6f, 0.64f, 0.7f), new Vector2(84f, 3f));
            belt.rectTransform.anchoredPosition = new Vector2(0f, 9f);
            return k;
        }

        /// <summary>키보드 키 하나: 아래 턱(어두운) 위에 윗면이 떠 있고, 눌리면 윗면이 턱까지 내려간다</summary>
        Key MakeKey(RectTransform parent, string text, Vector2 pos, float height = 80f, bool round = false, float minWidth = 0f)
        {
            var k = new Key();
            var go = new GameObject("Key_" + text, typeof(RectTransform));
            k.root = go.GetComponent<RectTransform>();
            k.root.SetParent(parent, false);
            k.root.anchoredPosition = pos;

            var label = MakeText(k.root, text, text.Length > 3 ? 28 : 34, LabelColor);
            float w = round ? height : Mathf.Max(height, minWidth, label.preferredWidth + 40f);
            k.root.sizeDelta = new Vector2(w, height);

            var sprite = round ? CircleSprite() : RoundSprite();
            var shadow = MakeImage(k.root, "Shadow", sprite, new Color(0f, 0f, 0f, 0.35f), new Vector2(w + 6f, height + 6f));
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            if (!round) shadow.type = Image.Type.Sliced;
            k.lip = MakeImage(k.root, "Lip", sprite, LipColor, new Vector2(w, height));
            if (!round) k.lip.type = Image.Type.Sliced;
            k.faceImage = MakeImage(k.root, "Face", sprite, FaceColor, new Vector2(w - 4f, height - 4f));
            if (!round) k.faceImage.type = Image.Type.Sliced;
            k.face = k.faceImage.rectTransform;
            k.face.anchoredPosition = new Vector2(0f, Lip);
            // 윗면 위쪽에 옅은 빛
            var shine = MakeImage(k.face, "Shine", sprite, new Color(1f, 1f, 1f, 0.35f), new Vector2(w - 16f, height * 0.4f));
            if (!round) shine.type = Image.Type.Sliced;
            shine.rectTransform.anchoredPosition = new Vector2(0f, height * 0.22f);

            label.rectTransform.SetParent(k.face, false);
            label.rectTransform.SetAsLastSibling();
            k.label = label;
            return k;
        }

        Text MakeText(RectTransform parent, string s, int size, Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(240f, 60f);
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.text = s;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        static Image MakeImage(RectTransform parent, string name, Sprite sprite, Color color, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        void BuildCanvas()
        {
            var canvasGo = new GameObject("TutorialCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 39; // 비행 HUD 위, 고리 길 표시·일시 정지 아래
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = canvasGo.GetComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _group.alpha = 0f;

            _root = new GameObject("Prompt", typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(canvasGo.transform, false);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0f);
            _root.pivot = new Vector2(0.5f, 0.5f);
            _root.anchoredPosition = new Vector2(0f, bottom);
            _root.sizeDelta = new Vector2(300f, 200f);

            var anyText = FindAnyObjectByType<Text>();
            _font = anyText && anyText.font ? anyText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ───────── 스프라이트 (런타임에 한 번 만든다) ─────────

        static Sprite _circle, _round, _pill;

        static Sprite CircleSprite() => _circle ? _circle : (_circle = Rounded(128, 128, 64f, 0));

        /// <summary>모서리가 둥근 사각형 (9칸으로 늘려 쓴다)</summary>
        static Sprite RoundSprite() => _round ? _round : (_round = Rounded(64, 64, 18f, 20));

        /// <summary>마우스 몸통: 세로로 긴 둥근 알약</summary>
        static Sprite PillSprite() => _pill ? _pill : (_pill = Rounded(84, 120, 40f, 0));

        static Sprite Rounded(int w, int h, float radius, int border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, w - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, h - radius);
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(radius - 0.5f - d + 1f) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }
    }
}
