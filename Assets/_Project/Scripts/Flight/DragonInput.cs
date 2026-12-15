using System;
using DragonRecipe.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 키보드(WASD/방향키 + Space, Shift, Esc/P, E), 마우스(움직여 둘러보기, 왼쪽 볼트, 오른쪽 브레스, 휠 클릭 시점 가운데로),
    /// 게임패드(왼쪽 스틱 + A, B/RT, Start, X, 오른쪽 스틱 둘러보기), 모바일 화면 조이스틱/버튼(OnScreenStick/Button → 가상 게임패드)을 한 번에 받는다.
    /// 키보드·마우스 쪽 버튼은 설정 → 조작 → 키 설정에서 바꾼다 (<see cref="KeyBindings"/>).
    /// </summary>
    public class DragonInput : MonoBehaviour
    {
        const string InvertPitchKey = "DragonRecipe.InvertPitch";

        InputAction _move;
        InputAction _flap;
        InputAction _look;
        InputAction _lookStick;
        InputAction _lookCenter;
        bool _lookCenterBuffered;
        readonly System.Collections.Generic.List<Action> _unbind = new System.Collections.Generic.List<Action>();

        InputAction _crouch;
        InputAction _brake;
        InputAction _pause;
        InputAction _eat;
        bool _flapBuffered;
        bool _eatBuffered;

        /// <summary>일시정지 버튼(Esc / P / 패드 Start)이 눌림</summary>
        public event Action PausePressed;

        /// <summary>
        /// 상/하 반전. 기본(꺼짐)은 스틱 위 = 기수 위, 켜면 스틱 위 = 기수 아래 (비행기식).
        /// 기기에 저장된다.
        /// </summary>
        public bool InvertPitch
        {
            get => InvertPitchSetting;
            set => InvertPitchSetting = value;
        }

        /// <summary>상/하 반전 저장값 (비행 씬 밖, 둥지 화면 설정에서도 바꾼다)</summary>
        public static bool InvertPitchSetting
        {
            get => PlayerPrefs.GetInt(InvertPitchKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(InvertPitchKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public Vector2 Move
        {
            get
            {
                if (GamePause.IsPaused || _move == null) return Vector2.zero;
                var v = _move.ReadValue<Vector2>();
                if (InvertPitch) v.y = -v.y;
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        /// <summary>웅크리기 / 공중 하이 G 턴 버튼을 지금 누르고 있는지</summary>
        public bool CrouchHeld => !GamePause.IsPaused && _crouch != null && _crouch.IsPressed();

        /// <summary>제동 버튼(왼쪽 Ctrl / 패드 LT)을 지금 누르고 있는지. 기수를 끝까지 당기면 코브라 기동</summary>
        public bool BrakeHeld => !GamePause.IsPaused && _brake != null && _brake.IsPressed();

        public bool HighGHeld => CrouchHeld || (!GamePause.IsPaused && Keyboard.current != null && Keyboard.current.shiftKey.isPressed);

        /// <summary>날갯짓 버튼을 지금 누르고 있는지 (꾹 누르면 정지 비행)</summary>
        public bool FlapHeld
        {
            get
            {
                if (GamePause.IsPaused || _flap == null) return false;
                return _flap.IsPressed();
            }
        }

        /// <summary>이번 프레임 마우스가 움직인 양 (픽셀). 일시정지 중에는 0</summary>
        public Vector2 LookDelta => GamePause.IsPaused || _look == null ? Vector2.zero : _look.ReadValue<Vector2>();

        /// <summary>패드 오른쪽 스틱 (둘러보기, -1~1)</summary>
        public Vector2 LookStick => GamePause.IsPaused || _lookStick == null ? Vector2.zero : _lookStick.ReadValue<Vector2>();

        /// <summary>마지막 호출 이후 "시점 가운데로" 버튼이 눌렸는지 (한 번 읽으면 지워짐)</summary>
        public bool ConsumeLookCenter()
        {
            bool c = _lookCenterBuffered;
            _lookCenterBuffered = false;
            return c;
        }

        /// <summary>마지막 호출 이후 날갯짓 버튼이 눌렸는지 (한 번 읽으면 지워짐)</summary>
        public bool ConsumeFlap()
        {
            bool f = _flapBuffered;
            _flapBuffered = false;
            return f;
        }

        /// <summary>마지막 호출 이후 먹기 버튼(E / 패드 X)이 눌렸는지 (한 번 읽으면 지워짐)</summary>
        public bool ConsumeEat()
        {
            bool e = _eatBuffered;
            _eatBuffered = false;
            return e;
        }

        void Awake()
        {
            _eat = new InputAction("Eat", InputActionType.Button);
            _eat.AddBinding(KeyBindings.DefaultPath(KeyBindings.Key.Eat)); // 0: 키 설정
            _eat.AddBinding("<Gamepad>/buttonWest");
            _eat.performed += _ =>
            {
                if (!GamePause.IsPaused) _eatBuffered = true;
            };

            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddBinding("<Gamepad>/leftStick");
            // 1: 묶음, 2~5: 위·아래·왼쪽·오른쪽 (키 설정)
            _move.AddCompositeBinding("2DVector")
                .With("Up", KeyBindings.DefaultPath(KeyBindings.Key.Forward)).With("Down", KeyBindings.DefaultPath(KeyBindings.Key.Back))
                .With("Left", KeyBindings.DefaultPath(KeyBindings.Key.Left)).With("Right", KeyBindings.DefaultPath(KeyBindings.Key.Right));
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");

            _flap = new InputAction("Flap", InputActionType.Button);
            _flap.AddBinding(KeyBindings.DefaultPath(KeyBindings.Key.Flap)); // 0: 키 설정
            _flap.AddBinding("<Gamepad>/buttonSouth");
            _flap.performed += _ =>
            {
                if (!GamePause.IsPaused) _flapBuffered = true; // 일시정지 중 누른 건 재개 후에 터지지 않게
            };

            // 둘러보기: 마우스 움직임, 패드 오른쪽 스틱 (FreeLook이 읽는다)
            _look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            _lookStick = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick", expectedControlType: "Vector2");
            _lookCenter = new InputAction("LookCenter", InputActionType.Button);
            _lookCenter.AddBinding(KeyBindings.DefaultPath(KeyBindings.Key.LookCenter)); // 0: 키 설정
            _lookCenter.AddBinding("<Gamepad>/rightStickPress");
            _lookCenter.performed += _ =>
            {
                if (!GamePause.IsPaused) _lookCenterBuffered = true;
            };

            _crouch = new InputAction("Crouch", InputActionType.Button);
            _crouch.AddBinding(KeyBindings.DefaultPath(KeyBindings.Key.Crouch)); // 0: 키 설정
            _crouch.AddBinding("<Gamepad>/buttonEast");
            _crouch.AddBinding("<Gamepad>/rightTrigger");

            _brake = new InputAction("Brake", InputActionType.Button);
            _brake.AddBinding(KeyBindings.DefaultPath(KeyBindings.Key.Brake)); // 0: 키 설정
            _brake.AddBinding("<Gamepad>/leftTrigger");

            _pause = new InputAction("Pause", InputActionType.Button);
            // 모바일의 Esc는 뒤로가기 버튼이라 종료 확인 팝업(ExitConfirmPopup)이 받는다
            if (!Application.isMobilePlatform) _pause.AddBinding("<Keyboard>/escape");
            _pause.AddBinding("<Keyboard>/p");
            _pause.AddBinding("<Gamepad>/start");
            _pause.performed += _ => PausePressed?.Invoke();

            _unbind.Add(KeyBindings.Apply(_move, 2, KeyBindings.Key.Forward));
            _unbind.Add(KeyBindings.Apply(_move, 3, KeyBindings.Key.Back));
            _unbind.Add(KeyBindings.Apply(_move, 4, KeyBindings.Key.Left));
            _unbind.Add(KeyBindings.Apply(_move, 5, KeyBindings.Key.Right));
            _unbind.Add(KeyBindings.Apply(_flap, 0, KeyBindings.Key.Flap));
            _unbind.Add(KeyBindings.Apply(_crouch, 0, KeyBindings.Key.Crouch));
            _unbind.Add(KeyBindings.Apply(_brake, 0, KeyBindings.Key.Brake));
            _unbind.Add(KeyBindings.Apply(_eat, 0, KeyBindings.Key.Eat));
            _unbind.Add(KeyBindings.Apply(_lookCenter, 0, KeyBindings.Key.LookCenter));
        }

        void OnEnable()
        {
            _move.Enable();
            _flap.Enable();
            _look.Enable();
            _lookStick.Enable();
            _lookCenter.Enable();
            _crouch.Enable();
            _brake.Enable();
            _pause.Enable();
            _eat.Enable();
        }

        void OnDisable()
        {
            _move.Disable();
            _flap.Disable();
            _look.Disable();
            _lookStick.Disable();
            _lookCenter.Disable();
            _lookCenterBuffered = false;
            _crouch.Disable();
            _brake.Disable();
            _pause.Disable();
            _eat.Disable();
            _flapBuffered = false;
            _eatBuffered = false;
        }

        void OnDestroy()
        {
            _move.Dispose();
            foreach (var u in _unbind) u();
            _unbind.Clear();
            _flap.Dispose();
            _look.Dispose();
            _lookStick.Dispose();
            _lookCenter.Dispose();
            _crouch.Dispose();
            _brake.Dispose();
            _pause.Dispose();
            _eat.Dispose();
        }
    }
}
