using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonRecipe.UI
{
    /// <summary>화면 조이스틱/버튼은 모바일·터치 기기·에디터에서만 보인다.</summary>
    public class MobileControlsVisibility : MonoBehaviour
    {
        public GameObject controlsRoot;
        public bool showInEditor = true;

        void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // 웹: PC 브라우저도 터치 지원을 알리는 경우가 많아(Touchscreen 장치가 생김) 휴대폰·태블릿 브라우저에서만 보인다
            bool show = Application.isMobilePlatform;
#else
            bool show = Application.isMobilePlatform
                        || Touchscreen.current != null
                        || (Application.isEditor && showInEditor);
#endif
            if (controlsRoot) controlsRoot.SetActive(show);
        }
    }
}
