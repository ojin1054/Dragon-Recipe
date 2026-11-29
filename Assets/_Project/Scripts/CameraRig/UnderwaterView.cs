using System.Collections.Generic;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.CameraRig
{
    /// <summary>
    /// 카메라가 연못 물속에 들어가면 화면을 물빛으로 바꾼다: 짙은 청록 안개 + 옅은 물빛 덧칠.
    /// 물 밖으로 나오면 원래 안개로 돌려 놓는다. <see cref="FollowCamera"/>가 붙인다.
    /// </summary>
    [DefaultExecutionOrder(200)] // 카메라가 따라간 뒤에 판정
    [RequireComponent(typeof(Camera))]
    public class UnderwaterView : MonoBehaviour
    {
        /// <summary>지금 카메라가 물속에 있음 (물속 풍경을 켜고 끄는 데 쓴다)</summary>
        public static bool CameraUnderwater { get; private set; }

        public Color fogColor = new Color(0.1f, 0.36f, 0.44f);
        public float fogStart = 0f;
        public float fogEnd = 32f;
        public Color tint = new Color(0.12f, 0.5f, 0.62f, 0.2f);
        [Tooltip("물에 들어가고 나올 때 바뀌는 빠르기")]
        public float blendSpeed = 10f;

        FollowCamera _follow;
        IReadOnlyList<PondArea> _ponds;
        Image _overlay;
        float _blend;
        bool _saved;
        bool _fog;
        FogMode _fogMode;
        Color _fogColor;
        float _fogStart, _fogEnd, _fogDensity;

        void Awake() => _follow = GetComponent<FollowCamera>();

        void OnDisable()
        {
            _blend = 0f;
            Apply();
            CameraUnderwater = false;
        }

        void LateUpdate()
        {
            var ponds = _follow && _follow.target ? _follow.target.Ponds : null;
            if (ponds == null) ponds = _ponds ??= HabitatMap.Scan().ponds;
            var p = transform.position;
            bool under = p.y < 0f && WaterRules.DepthAt(ponds, p) > 0f;
            CameraUnderwater = under;
            float goal = under ? 1f : 0f;
            // 들어갈 때는 바로, 나올 때는 물이 빠지듯 조금 천천히
            _blend = Mathf.MoveTowards(_blend, goal, (under ? blendSpeed : blendSpeed * 0.5f) * Time.deltaTime);
            Apply();
        }

        void Apply()
        {
            if (_blend <= 0f)
            {
                if (_saved)
                {
                    RenderSettings.fog = _fog;
                    RenderSettings.fogMode = _fogMode;
                    RenderSettings.fogColor = _fogColor;
                    RenderSettings.fogStartDistance = _fogStart;
                    RenderSettings.fogEndDistance = _fogEnd;
                    RenderSettings.fogDensity = _fogDensity;
                    _saved = false;
                }
                if (_overlay) _overlay.enabled = false;
                return;
            }

            if (!_saved)
            {
                _fog = RenderSettings.fog;
                _fogMode = RenderSettings.fogMode;
                _fogColor = RenderSettings.fogColor;
                _fogStart = RenderSettings.fogStartDistance;
                _fogEnd = RenderSettings.fogEndDistance;
                _fogDensity = RenderSettings.fogDensity;
                _saved = true;
            }
            float k = _blend;
            RenderSettings.fog = true;
            RenderSettings.fogColor = Color.Lerp(_fogColor, fogColor, k);
            RenderSettings.fogStartDistance = Mathf.Lerp(_fogStart, fogStart, k);
            RenderSettings.fogEndDistance = Mathf.Lerp(_fogEnd, fogEnd, k);
            RenderSettings.fogDensity = Mathf.Lerp(_fogDensity, 0.06f, k);

            EnsureOverlay();
            _overlay.enabled = true;
            var c = tint;
            c.a *= k;
            _overlay.color = c;
        }

        void EnsureOverlay()
        {
            if (_overlay) return;
            var go = new GameObject("UnderwaterTint");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -50; // HUD보다 뒤
            var img = new GameObject("Tint").AddComponent<Image>();
            img.transform.SetParent(go.transform, false);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _overlay = img;
        }

        void OnDestroy()
        {
            if (_overlay) Destroy(_overlay.transform.parent.gameObject);
        }
    }
}
