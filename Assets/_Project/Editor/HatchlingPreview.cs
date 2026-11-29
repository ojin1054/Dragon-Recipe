using UnityEditor;
using UnityEngine;

namespace DragonRecipe.EditorTools
{
    public static class HatchlingPreview
    {
        const string Menu = "Dragon Recipe/Apply Apricot Hatchling to Selected Dragon";
        const string Asset = "Assets/_Project/Art/Hatchling/Apricot.hatchling";

        [MenuItem(Menu, true)]
        static bool CanApply() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            Selection.activeGameObject && !EditorUtility.IsPersistent(Selection.activeGameObject) &&
            Selection.activeGameObject.GetComponent<Care.DragonLook>();

        [MenuItem(Menu)]
        public static void Apply() => ApplyTo(Selection.activeGameObject.transform.Find("Model"));

        internal static void ApplyTo(Transform model)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Asset);
            if (!source || !model) throw new System.InvalidOperationException("Apricot or Model is missing.");
            var surfaces = source.GetComponentsInChildren<MeshFilter>();
            // Check the entire rig before making any changes.
            foreach (var mesh in surfaces)
            {
                string path = AnimationUtility.CalculateTransformPath(mesh.transform.parent, source.transform);
                if (!model.Find(path)) throw new System.InvalidOperationException("Missing dragon part: " + path);
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply Apricot Hatchling");
            foreach (var mesh in surfaces)
            {
                var anchor = mesh.transform.parent;
                string path = AnimationUtility.CalculateTransformPath(anchor, source.transform);
                var target = model.Find(path);
                Undo.RecordObject(target, "Fit hatchling part");
                target.localPosition = anchor.localPosition;
                target.localRotation = anchor.localRotation;
                target.localScale = anchor.localScale;
                var old = target.GetComponent<MeshRenderer>();
                if (old && old.enabled)
                {
                    Undo.RecordObject(old, "Hide prototype surface");
                    old.enabled = false;
                }
                if (target.Find(mesh.name)) continue;
                var surface = Object.Instantiate(mesh.gameObject, target, false);
                surface.name = mesh.name;
                Undo.RegisterCreatedObjectUndo(surface, "Add hatchling surface");
            }
            Undo.CollapseUndoOperations(group);
        }
    }
}
