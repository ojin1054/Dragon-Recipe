using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DragonRecipe.EditorTools
{
    public static class HatchlingPreview
    {
        const string Menu = "Dragon Recipe/Apply Apricot Hatchling to Selected Dragon";
        const string DrakeMenu = "Dragon Recipe/Apply Drake/";
        const string Folder = "Assets/_Project/Art/Hatchling/";

        [MenuItem(Menu, true)]
        [MenuItem(DrakeMenu + "Windblade", true)]
        [MenuItem(DrakeMenu + "Moontide", true)]
        [MenuItem(DrakeMenu + "Basalt", true)]
        static bool CanApply() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            Selection.activeGameObject && !EditorUtility.IsPersistent(Selection.activeGameObject) &&
            Selection.activeGameObject.GetComponent<Care.DragonLook>() &&
            Selection.activeGameObject.transform.Find("Model");

        [MenuItem(Menu)]
        public static void Apply() => ApplyTo(Selection.activeGameObject.transform.Find("Model"));

        [MenuItem(DrakeMenu + "Windblade")]
        static void Windblade() => ApplySelected("WindbladeDrake");

        [MenuItem(DrakeMenu + "Moontide")]
        static void Moontide() => ApplySelected("MoontideDrake");

        [MenuItem(DrakeMenu + "Basalt")]
        static void Basalt() => ApplySelected("BasaltDrake");

        static void ApplySelected(string assetName) =>
            ApplyTo(Selection.activeGameObject.transform.Find("Model"), assetName);

        internal static void ApplyTo(Transform model, string assetName = "Apricot")
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + assetName + ".hatchling");
            if (!source || !model) throw new InvalidOperationException(assetName + " or Model is missing.");
            var anchors = source.GetComponentsInChildren<Transform>();
            foreach (var anchor in anchors)
            {
                if (anchor == source.transform || anchor.GetComponent<MeshFilter>()) continue;
                string path = AnimationUtility.CalculateTransformPath(anchor, source.transform);
                if (!model.Find(path) && path != "HindClawL" && path != "HindClawR")
                    throw new InvalidOperationException("Missing dragon part: " + path);
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply " + assetName);
            // Keep the live rig anchors so the flight controller retains its references.
            foreach (var mesh in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mesh.sharedMesh || !AssetDatabase.GetAssetPath(mesh.sharedMesh).StartsWith(Folder, StringComparison.Ordinal))
                    continue;
                Undo.DestroyObjectImmediate(mesh.gameObject);
            }
            foreach (var anchor in anchors)
            {
                if (anchor == source.transform || anchor.GetComponent<MeshFilter>()) continue;
                string path = AnimationUtility.CalculateTransformPath(anchor, source.transform);
                var target = model.Find(path);
                if (!target)
                {
                    target = new GameObject(anchor.name).transform;
                    Undo.RegisterCreatedObjectUndo(target.gameObject, "Add hind leg");
                    Undo.SetTransformParent(target, model, "Attach hind leg");
                }
                Undo.RecordObject(target, "Fit dragon part");
                target.localPosition = anchor.localPosition;
                target.localRotation = anchor.localRotation;
                target.localScale = anchor.localScale;
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
                var old = target.GetComponent<MeshRenderer>();
                if (old && old.enabled)
                {
                    Undo.RecordObject(old, "Hide prototype surface");
                    old.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(old);
                }
                foreach (Transform child in anchor)
                {
                    if (!child.GetComponent<MeshFilter>()) continue;
                    var surface = Object.Instantiate(child.gameObject, target, false);
                    surface.name = child.name;
                    Undo.RegisterCreatedObjectUndo(surface, "Add dragon surface");
                }
            }
            Undo.CollapseUndoOperations(group);
        }
    }
}
