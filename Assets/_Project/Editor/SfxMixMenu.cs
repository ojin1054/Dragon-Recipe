using DragonRecipe.Core;
using UnityEditor;
using UnityEngine;

namespace DragonRecipe.EditorTools
{
    /// <summary>효과음 크기 조절판(<see cref="SfxMix"/>)을 Inspector에 바로 연다 (R-385)</summary>
    public static class SfxMixMenu
    {
        [MenuItem("Dragon Recipe/효과음 크기 조절", priority = 200)]
        static void Open()
        {
            var mix = Resources.Load<SfxMix>(SfxMix.ResourcePath);
            if (!mix)
            {
                Debug.LogWarning("[Sfx] Resources/" + SfxMix.ResourcePath + ".asset 이 없습니다");
                return;
            }
            Selection.activeObject = mix;
            EditorGUIUtility.PingObject(mix);
        }
    }
}
