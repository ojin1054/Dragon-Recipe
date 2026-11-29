using System.Collections.Generic;
using DragonRecipe.Flight;
using UnityEditor;
using UnityEngine;

namespace DragonRecipe.EditorTools
{
    /// <summary>
    /// 편집 모드에서 WingFoldPose의 미리보기를 켜면, 열린 씬의 드래곤 모델에 DragonSoftBody를 잠깐 붙여
    /// 접은 날개를 씬 뷰에 바로 보여 준다. 끄거나 플레이를 시작하거나 스크립트를 다시 컴파일하면 뗀다 (씬에 저장되지 않음).
    /// </summary>
    [InitializeOnLoad]
    static class WingFoldPreview
    {
        static readonly List<DragonSoftBody> Added = new List<DragonSoftBody>();

        static WingFoldPreview()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.ExitingEditMode) RemoveAll();
            };
            AssemblyReloadEvents.beforeAssemblyReload += RemoveAll;
        }

        static void Tick()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var pose = WingFoldPose.Load();
            if (!pose || !pose.preview)
            {
                if (Added.Count > 0) RemoveAll();
                return;
            }
            foreach (var visual in Object.FindObjectsByType<DragonVisual>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var model = visual.body ? visual.body : visual.transform.Find("Model");
                if (!model || model.GetComponent<DragonSoftBody>()) continue;
                var soft = model.gameObject.AddComponent<DragonSoftBody>();
                soft.hideFlags = HideFlags.DontSave;
                Added.Add(soft);
            }
            // 인스펙터에서 값을 고치면 바로 다시 그린다
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }

        static void RemoveAll()
        {
            foreach (var soft in Added)
                if (soft) Object.DestroyImmediate(soft); // OnDestroy에서 뼈·복제 메시를 지우고 원래 메시를 다시 보이게 한다
            Added.Clear();
        }
    }
}
