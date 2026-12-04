using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 드래곤 에임 표시 (R-356). 구체를 쏠 수 있을 때 비행 화면에 조준점을 띄운다.
    /// - 조준점: 겨눌 대상이 없을 때 구체가 날아갈 쪽(바라보는 방향에서 조금 아래, 35m 앞). 화면 밖으로 나가면 가장자리에 붙는다.
    /// - 잠금 표시: 자동 조준(<see cref="SkillRules.PickAimTarget"/>)이 고른 먹이·적 위에 네 모서리 괄호가 조여 든다 (구체 속성 색).
    /// 설정 → 조작 → "에임 표시"로 끄고 켠다 (<see cref="GameOptions.AimMark"/>). 글자 없이 모양으로만 보여 준다.
    /// 비행 HUD 캔버스 맨 뒤에 붙어 버튼보다 뒤에 그린다.
    /// </summary>
    public class AimMark : MonoBehaviour
    {
        const float ReticleSize = 84f, LockSize = 104f;
        /// <summary>조준점을 놓는 거리 (m). 멀리 두면 카메라가 내려다볼 때 화면 위로 벗어난다</summary>
        const float ReticleDistance = 35f;
        /// <summary>조준점이 화면 가장자리에서 떨어지는 여백 (캔버스 단위)</summary>
        const float EdgeMargin = 70f;
        static readonly Color ReticleColor = new Color(1f, 1f, 1f, 0.85f);

        RectTransform _root, _reticle, _lock;
        Image _lockImage;
        DragonSkills _skills;
        float _findTimer;
        readonly List<Vector3> _points = new List<Vector3>();
        bool _locked;
        float _lockT;
        Vector2 _lockPos;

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
            if (FindAnyObjectByType<AimMark>()) return;
            var hud = FindAnyObjectByType<FlightHUD>();
            var canvas = hud ? hud.GetComponentInParent<Canvas>() : null;
            if (!canvas) return;
            var go = new GameObject("AimMark", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas.rootCanvas.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetAsFirstSibling(); // HUD 버튼·게이지 뒤
            go.AddComponent<AimMark>();
        }

        // ───────── 만들기 ─────────

        void Awake()
        {
            _root = (RectTransform)transform;
            _reticle = MakeImage("Reticle", ReticleSprite(), ReticleSize, ReticleColor).rectTransform;
            _lockImage = MakeImage("Lock", LockSprite(), LockSize, Color.white);
            _lock = _lockImage.rectTransform;
            Hide();
        }

        Image MakeImage(string name, Sprite sprite, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var img = go.GetComponent<Image>();
            img.rectTransform.SetParent(_root, false);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = Vector2.zero;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        void Hide()
        {
            if (_reticle) _reticle.gameObject.SetActive(false);
            if (_lock) _lock.gameObject.SetActive(false);
            _locked = false;
        }

        // ───────── 갱신 ─────────

        void LateUpdate()
        {
            if (!_skills)
            {
                _findTimer -= Time.unscaledDeltaTime;
                if (_findTimer > 0f) { Hide(); return; }
                _findTimer = 1f;
                _skills = FindAnyObjectByType<DragonSkills>();
            }
            var cam = Camera.main;
            if (!GameOptions.AimMark || !_skills || !_skills.isActiveAndEnabled || _skills.Orb == null || !_skills.dragon || !cam)
            {
                Hide();
                return;
            }

            var dragon = _skills.dragon.transform;
            var look = Flight.FreeLook.Of(_skills.dragon);
            Vector3 fwd = look ? look.Aim : dragon.forward;
            Vector3 from = dragon.position;

            // 겨눌 대상이 없을 때: 구체는 바라보는 방향보다 조금 아래로 나간다
            var flatRight = Vector3.Cross(Vector3.up, fwd);
            if (flatRight.sqrMagnitude < 1e-4f) flatRight = dragon.right;
            var freeDir = Quaternion.AngleAxis(_skills.freeAimDown, flatRight.normalized) * fwd;
            bool shown = ToLocal(cam, from + freeDir * ReticleDistance, out var aimAt);
            if (shown)
            {
                var size = _root.rect.size;
                aimAt.x = Mathf.Clamp(aimAt.x, EdgeMargin, size.x - EdgeMargin);
                aimAt.y = Mathf.Clamp(aimAt.y, EdgeMargin, size.y - EdgeMargin);
                _reticle.anchoredPosition = aimAt;
            }
            _reticle.gameObject.SetActive(shown);

            // 자동 조준이 고를 대상 (구체를 쏠 때와 같은 규칙)
            _points.Clear();
            var spawner = _skills.session ? _skills.session.spawner : null;
            if (spawner)
                foreach (var p in spawner.All)
                    if (p && p.IsAvailable && !p.IsHeld) _points.Add(p.transform.position);
            foreach (var t in SkillTargets.All) t.CollectAimPoints(_points);
            int pick = SkillRules.PickAimTarget(from, fwd, _points, _skills.aimRange, _skills.aimAngle);

            Vector2 target = default;
            bool lockNow = pick >= 0 && ToLocal(cam, _points[pick], out target);
            if (lockNow && !_locked) { _lockT = 0f; _lockPos = target; } // 새로 잡으면 바깥에서 조여 든다
            _locked = lockNow;
            _lock.gameObject.SetActive(lockNow);
            if (!lockNow) return;

            _lockT += Time.unscaledDeltaTime;
            float grab = Mathf.Clamp01(_lockT / 0.16f);
            float ease = 1f - (1f - grab) * (1f - grab);
            _lockPos = Vector2.Lerp(_lockPos, target, 1f - Mathf.Exp(-30f * Time.unscaledDeltaTime));
            _lock.anchoredPosition = _lockPos;
            _lock.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, ease);
            _lock.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(45f, 0f, ease));
            var c = _skills.Orb.color;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 9f);
            _lockImage.color = new Color(Mathf.Lerp(c.r, 1f, 0.35f), Mathf.Lerp(c.g, 1f, 0.35f), Mathf.Lerp(c.b, 1f, 0.35f), ease * pulse);
        }

        /// <summary>월드 자리 → 이 판의 좌표 (왼쪽 아래 기준). 카메라 뒤면 false</summary>
        bool ToLocal(Camera cam, Vector3 world, out Vector2 local)
        {
            local = default;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0.5f) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, sp, null, out var p)) return false;
            local = p + _root.rect.size * 0.5f; // 가운데 기준 → 왼쪽 아래 기준 (anchor가 왼쪽 아래)
            return true;
        }

        // ───────── 모양 (코드로 그린다, 가장자리 부드럽게) ─────────

        static Sprite _reticleSprite, _lockSprite;

        /// <summary>조준점: 네 곳이 끊긴 얇은 고리 + 안쪽 짧은 눈금 넷 + 가운데 점. 하늘·땅 어디서나 보이게 옅은 그림자를 두른다</summary>
        static Sprite ReticleSprite()
        {
            if (_reticleSprite) return _reticleSprite;
            _reticleSprite = Draw(128, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float ang = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
                // 고리 (반지름 40, 두께 5): 위·아래·좌·우 ±16° 끊김
                float toCardinal = Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / 90f) * 90f));
                float ring = Mathf.Abs(r - 40f) - 2.6f;
                ring = Mathf.Max(ring, (16f - toCardinal) * Mathf.Deg2Rad * 40f); // 끊긴 자리는 밖
                // 안쪽 눈금: 위·아래·좌·우, 반지름 14~27, 두께 5
                float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
                float along = Mathf.Max(ax, ay), across = Mathf.Min(ax, ay);
                float tick = Mathf.Max(across - 2.4f, Mathf.Max(14f - along, along - 27f));
                // 가운데 점
                float dot = r - 4.5f;
                return Mathf.Min(ring, Mathf.Min(tick, dot));
            });
            return _reticleSprite;
        }

        /// <summary>잠금 표시: 네 모서리 괄호 (두께 6)</summary>
        static Sprite LockSprite()
        {
            if (_lockSprite) return _lockSprite;
            _lockSprite = Draw(128, (x, y) =>
            {
                float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
                const float edge = 50f, arm = 20f, half = 3f;
                // 모서리 바깥 변 두 개 (가로·세로 팔)
                float horiz = Mathf.Max(Mathf.Abs(ay - edge) - half, Mathf.Max(edge - arm - ax, ax - edge - half));
                float vert = Mathf.Max(Mathf.Abs(ax - edge) - half, Mathf.Max(edge - arm - ay, ay - edge - half));
                return Mathf.Min(horiz, vert);
            });
            return _lockSprite;
        }

        /// <summary>거리 함수(픽셀, 음수 = 안)로 흰 모양 + 아래 깔린 부드러운 어두운 그림자를 그린다</summary>
        static Sprite Draw(int n, System.Func<float, float, float> distance)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = distance(x - c, y - c);
                float fill = Mathf.Clamp01(0.5f - d);               // 1픽셀 부드러운 가장자리
                float shadow = Mathf.Clamp01(1f - (d - 0.5f) / 4f) * 0.55f; // 4픽셀 번지는 그림자
                float a = fill + shadow * (1f - fill);
                float v = a > 0f ? fill / a : 0f;                   // 그림자 쪽은 검게
                px[y * n + x] = new Color(v, v, v, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
