using System;
using DragonRecipe.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 키보드(WASD/방향키 + Space, Shift/C, Esc/P, E), 게임패드(왼쪽 스틱 + A, B/RT, Start, X),
    /// 모바일 화면 조이스틱/버튼(OnScreenStick/Button → 가상 게임패드)을 한 번에 받는다.
    /// 설정에서 마우스 조작을 켜면 마우스 위치로 방향을 잡고 왼쪽 버튼으로 날갯짓한다 (키보드·패드를 밀고 있으면 그쪽이 먼저).
    /// </summary>
    public class DragonInput : MonoBehaviour
    {
        const string InvertPitchKey = "DragonRecipe.InvertPitch";
        const string MouseSteerKey = "DragonRecipe.MouseSteer";
        static bool? _mouseSteer;

        /// <summary>마우스로 방향 조절 (기본 꺼짐). 기기에 저장된다</summary>
        public static bool MouseSteerSetting
        {
            get => _mouseSteer ??= PlayerPrefs.GetInt(MouseSteerKey, 0) == 1;
            set
            {
                _mouseSteer = value;
                PlayerPrefs.SetInt(MouseSteerKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>마우스 조작이 지금 듣는지 (설정이 켜져 있고 마우스가 있는 기기)</summary>
        public static bool MouseSteerActive => MouseSteerSetting && !Application.isMobilePlatform && Mouse.current != null;

        InputAction _move;
        InputAction _flap;
        InputAction _mouseFlap;
        /// <summary>마우스 왼쪽 버튼을 UI 위에서 눌렀다 (뗄 때까지 날갯짓으로 치지 않는다)</summary>
        bool _mouseOnUi;
        /// <summary>마우스 왼쪽 버튼이 방금 눌림 (UI 위였는지는 Update에서 가린다)</summary>
        bool _mousePressed;

        void Update()
        {
            if (!_mousePressed) return;
            _mousePressed = false;
            _mouseOnUi = PointerOnUi();
            if (!GamePause.IsPaused && MouseSteerActive && !_mouseOnUi) _flapBuffered = true;
        }
        InputAction _crouch;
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
                // 키보드·패드를 밀고 있지 않을 때만 마우스가 방향을 잡는다
                if (v.sqrMagnitude < 0.01f && MouseSteerActive)
                    v = MouseSteer.Stick(Mouse.current.position.ReadValue(), new Vector2(Screen.width, Screen.height));
                if (InvertPitch) v.y = -v.y;
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        /// <summary>웅크리기 버튼(이륙 전용)을 지금 누르고 있는지</summary>
        public bool CrouchHeld => !GamePause.IsPaused && _crouch != null && _crouch.IsPressed();

        /// <summary>날갯짓 버튼을 지금 누르고 있는지 (꾹 누르면 정지 비행)</summary>
        public bool FlapHeld
        {
            get
            {
                if (GamePause.IsPaused || _flap == null) return false;
                if (_flap.IsPressed()) return true;
                return MouseSteerActive && !_mouseOnUi && _mouseFlap != null && _mouseFlap.IsPressed();
            }
        }

        static bool PointerOnUi()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            return es && es.IsPointerOverGameObject();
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
            _eat.AddBinding("<Keyboard>/e");
            _eat.AddBinding("<Gamepad>/buttonWest");
            _eat.performed += _ =>
            {
                if (!GamePause.IsPaused) _eatBuffered = true;
            };

            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddBinding("<Gamepad>/leftStick");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");

            _flap = new InputAction("Flap", InputActionType.Button);
            _flap.AddBinding("<Keyboard>/space");
            _flap.AddBinding("<Gamepad>/buttonSouth");
            _flap.performed += _ =>
            {
                if (!GamePause.IsPaused) _flapBuffered = true; // 일시정지 중 누른 건 재개 후에 터지지 않게
            };

            // 마우스 조작: 왼쪽 버튼 = 날갯짓 (UI를 누른 것은 빼고)
            _mouseFlap = new InputAction("MouseFlap", InputActionType.Button);
            _mouseFlap.AddBinding("<Mouse>/leftButton");
            // UI 위에서 눌렀는지는 입력 콜백 안에서 물으면 지난 프레임 상태가 나온다 → 다음 Update에서 가린다
            _mouseFlap.performed += _ => _mousePressed = true;
            _mouseFlap.canceled += _ => _mouseOnUi = false;

            _crouch = new InputAction("Crouch", InputActionType.Button);
            _crouch.AddBinding("<Keyboard>/leftShift");
            _crouch.AddBinding("<Keyboard>/c");
            _crouch.AddBinding("<Gamepad>/buttonEast");
            _crouch.AddBinding("<Gamepad>/rightTrigger");

            _pause = new InputAction("Pause", InputActionType.Button);
            // 모바일의 Esc는 뒤로가기 버튼이라 종료 확인 팝업(ExitConfirmPopup)이 받는다
            if (!Application.isMobilePlatform) _pause.AddBinding("<Keyboard>/escape");
            _pause.AddBinding("<Keyboard>/p");
            _pause.AddBinding("<Gamepad>/start");
            _pause.performed += _ => PausePressed?.Invoke();
        }

        void OnEnable()
        {
            _move.Enable();
            _flap.Enable();
            _mouseFlap.Enable();
            _crouch.Enable();
            _pause.Enable();
            _eat.Enable();
        }

        void OnDisable()
        {
            _move.Disable();
            _flap.Disable();
            _mouseFlap.Disable();
            _mouseOnUi = false;
            _crouch.Disable();
            _pause.Disable();
            _eat.Disable();
            _flapBuffered = false;
            _eatBuffered = false;
        }

        void OnDestroy()
        {
            _move.Dispose();
            _flap.Dispose();
            _mouseFlap.Dispose();
            _crouch.Dispose();
            _pause.Dispose();
            _eat.Dispose();
        }
    }
}
