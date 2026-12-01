using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Care
{
    // Keep the scene rig: flight, petting and injuries all hold references to these transforms.
    sealed class DragonStageSkin
    {
        readonly Transform model;
        readonly Dictionary<string, Transform> anchors = new();
        readonly Dictionary<Transform, Vector3> restPositions = new();
        readonly List<MeshRenderer> hidden = new();
        readonly List<GameObject> surfaces = new();
        readonly Dictionary<Transform, Vector3> offsets = new();
        GameObject current;

        public DragonStageSkin(Transform model)
        {
            this.model = model;
            Register(model, "");
        }

        void Register(Transform parent, string prefix)
        {
            foreach (Transform part in parent)
            {
                string path = prefix + part.name;
                anchors[path] = part;
                restPositions[part] = part.localPosition;
                Register(part, path + "/");
            }
        }

        public bool Set(GameObject source)
        {
            if (current == source) return false;
            foreach (var surface in surfaces)
            {
                surface.SetActive(false);
                Object.Destroy(surface);
            }
            surfaces.Clear();
            foreach (var renderer in hidden) renderer.enabled = true;
            hidden.Clear();
            foreach (var offset in offsets) offset.Key.localPosition -= offset.Value;
            offsets.Clear();

            current = source;
            if (source)
            {
                Attach(source.transform, model, "");
                var neck = source.transform.Find("Neck");
                if (neck && anchors.TryGetValue("Head", out var head))
                    foreach (var surface in surfaces)
                    {
                        if (surface.transform.parent != anchors["Neck"]) continue;
                        DragonNeckSkin.Bind(surface, anchors["Body"], anchors["Neck"], head,
                            neck.localPosition - source.transform.Find("Body").localPosition,
                            neck.localPosition - source.transform.Find("Head").localPosition);
                    }
            }
            return true;
        }

        void Attach(Transform source, Transform parent, string prefix)
        {
            foreach (Transform part in source)
            {
                if (part.GetComponent<MeshFilter>())
                {
                    surfaces.Add(Object.Instantiate(part.gameObject, parent, false));
                    continue;
                }
                string path = prefix + part.name;
                if (!anchors.TryGetValue(path, out var target))
                {
                    target = new GameObject(part.name).transform;
                    target.SetParent(parent, false);
                    anchors.Add(path, target);
                    restPositions.Add(target, Vector3.zero);
                }

                var offset = part.localPosition - restPositions[target];
                target.localPosition += offset;
                offsets.Add(target, offset);
                foreach (Transform child in target)
                {
                    // Imported surfaces are named for their rig path and palette swatch.
                    if (!child.name.StartsWith(path.Replace('/', '_') + "_", System.StringComparison.Ordinal)) continue;
                    var renderer = child.GetComponent<MeshRenderer>();
                    if (!renderer || !renderer.enabled || !child.gameObject.activeSelf) continue;
                    renderer.enabled = false;
                    hidden.Add(renderer);
                }
                Attach(part, target, path + "/");
            }
        }
    }
}
