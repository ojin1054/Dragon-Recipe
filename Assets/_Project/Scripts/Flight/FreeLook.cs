using DragonRecipe.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 고개 돌림 계산 (순수 계산이라 테스트할 수 있다).
    /// look.x = 오른쪽(+)·왼쪽(-)으로 돌린 각, look.y = 위(+)·아래(-)로 든 각. 둘 다 몸이 가는 방향 기준 (도).
    /// 목이 돌아가는 만큼만 볼 수 있다: 옆으로는 100도까지라 북쪽으로 날면서 남쪽(뒤)은 못 본다.
    /// </summary>
    public static class NeckLook
    {
        /// <summary>좌우로 돌릴 수 있는 한계 (도)</summary>
        public const float YawLimit = 100f;
        /// <summary>위로 들 수 있는 한계 (도)</summary>
        public const float UpLimit = 40f;
        /// <summary>아래로 숙일 수 있는 한계 (도)</summary>
        public const float DownLimit = 65f;

        public static Vector2 Clamp(Vector2 look) =>
            new Vector2(Mathf.Clamp(look.x, -YawLimit, YawLimit), Mathf.Clamp(look.y, -DownLimit, UpLimit));

        /// <summary>몸이 가는 방향(forward)에서 고개를 look만큼 돌리는 회전</summary>
        public static Quaternion Offset(Vector3 forward, Vector2 look)
        {
            if (look.sqrMagnitude < 1e-6f) return Quaternion.identity;
            var flat = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
            var right = Vector3.Cross(Vector3.up, flat.normalized);
            return Quaternion.AngleAxis(look.x, Vector3.up) * Quaternion.AngleAxis(-look.y, right);
        }

        /// <summary>바라보는 방향 (월드)</summary>
        public static Vector3 Direction(Vector3 forward, Vector2 look) => (Offset(forward, look) * forward).normalized;
    }

    /// <summary>
    /// PC 둘러보기: 마우스(패드는 오른쪽 스틱)로 화면만 돌린다. 날아가는 방향은 WASD가 정하고,
    /// 볼트·브레스는 지금 바라보는 쪽으로 나간다(<see cref="Aim"/>). 목이 돌아가는 만큼만 돌아간다(<see cref="NeckLook"/>).
    /// 나는 동안에는 마우스 커서를 숨기고 가운데에 묶고, 일시정지·결과 화면에서는 풀어 준다.
    /// 비행 씬의 드래곤에 스스로 붙는다.
    /// </summary>
    public class FreeLook : MonoBehaviour
    {
        [Tooltip("마우스 1픽셀에 도는 각 (도)")]
        public float mouseSensitivity = 0.12f;
        [Tooltip("패드 오른쪽 스틱을 끝까지 밀 때 1초에 도는 각 (도)")]
        public float stickSpeed = 160f;
        [Tooltip("가운데로 돌아올 때 1초에 도는 각 (도)")]
        public float recenterSpeed = 360f;

        DragonFlightController _dragon;
        FlightSession _session;
        bool _recentering;
        bool _locked;

        /// <summary>지금 고개를 돌린 각 (x = 오른쪽, y = 위)</summary>
        public Vector2 Look { get; private set; }

        /// <summary>바라보는 방향 (월드). 돌리지 않았으면 몸 앞</summary>
        public Vector3 Aim => NeckLook.Direction(BodyForward, Look);

        /// <summary>몸이 가는 방향에서 바라보는 방향으로 돌리는 회전</summary>
        public Quaternion Offset => NeckLook.Offset(BodyForward, Look);

        Vector3 BodyForward => _dragon && _dragon.IsFlying && _dragon.Model != null
            ? _dragon.Model.Rotation * Vector3.forward
            : transform.forward;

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
            if (FindAnyObjectByType<FreeLook>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session || !session.dragon) return;
            session.dragon.gameObject.AddComponent<FreeLook>();
        }

        /// <summary>드래곤의 FreeLook (없으면 null)</summary>
        public static FreeLook Of(Component dragon) => dragon ? dragon.GetComponent<FreeLook>() : null;

        // ───────── 수명 ─────────

        void Awake()
        {
            _dragon = GetComponent<DragonFlightController>();
            _session = FindAnyObjectByType<FlightSession>();
        }

        void OnDisable() => Unlock();
        void OnDestroy() => Unlock();

        bool CanLook => _dragon && _dragon.IsFlying && _dragon.input && !GamePause.IsPaused
                        && (!_session || _session.Current == FlightSession.State.Flying);

        void Update()
        {
            // 커서: 나는 동안 PC에서는 숨겨 가운데에 묶는다
            bool lockCursor = CanLook && !Application.isMobilePlatform;
            if (lockCursor && !_locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                _locked = true;
            }
            else if (!lockCursor) Unlock();

            float dt = Time.unscaledDeltaTime;
            if (!CanLook)
            {
                // 내려앉거나 끝나면 고개를 천천히 앞으로
                if (!GamePause.IsPaused) Look = Vector2.MoveTowards(Look, Vector2.zero, recenterSpeed * 0.5f * dt);
                _recentering = false;
                return;
            }

            var input = _dragon.input;
            if (input.ConsumeLookCenter()) _recentering = true;
            Vector2 move = Vector2.zero;
            if (_locked) move += input.LookDelta * mouseSensitivity;
            move += input.LookStick * (stickSpeed * dt);
            if (move.sqrMagnitude > 1e-4f) _recentering = false;

            var look = Look + move;
            if (_recentering)
            {
                look = Vector2.MoveTowards(look, Vector2.zero, recenterSpeed * dt);
                if (look == Vector2.zero) _recentering = false;
            }
            Look = NeckLook.Clamp(look);
        }

        void Unlock()
        {
            if (!_locked) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _locked = false;
        }
    }
}
