using UnityEditor;
using UnityEditor.SceneManagement;

namespace DragonRecipe.EditorTools
{
    /// <summary>
    /// 에디터에서 Play를 누르면 어느 씬을 열어 두었든 메인 둥지(빌드 목록 첫 씬, Nest)에서 시작한다.
    /// 비행 씬을 바로 시험하고 싶으면 메뉴 Dragon Recipe/플레이는 메인 둥지에서 를 끈다(이 PC에만 저장).
    /// </summary>
    [InitializeOnLoad]
    static class PlayFromNest
    {
        const string Menu = "Dragon Recipe/플레이는 메인 둥지에서";
        const string Pref = "DragonRecipe.PlayFromNest";
        const string NestScene = "Assets/_Project/Scenes/Nest.unity";

        static PlayFromNest() => EditorApplication.delayCall += Apply;

        static bool On
        {
            get => EditorPrefs.GetBool(Pref, true);
            set => EditorPrefs.SetBool(Pref, value);
        }

        [MenuItem(Menu, false, 10)]
        static void Toggle()
        {
            On = !On;
            Apply();
        }

        [MenuItem(Menu, true)]
        static bool ToggleValidate()
        {
            UnityEditor.Menu.SetChecked(Menu, On);
            return true;
        }

        static void Apply()
        {
            // 배치 모드(자동 테스트)는 테스트가 직접 씬을 연다
            if (UnityEngine.Application.isBatchMode) return;
            EditorSceneManager.playModeStartScene = On ? AssetDatabase.LoadAssetAtPath<SceneAsset>(NestScene) : null;
        }
    }
}
