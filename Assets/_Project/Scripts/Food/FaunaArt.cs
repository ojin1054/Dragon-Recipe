using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Food
{
    public static class FaunaArt
    {
        static readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();

        public static Renderer Spawn(string id, Transform parent, Vector3 bodySize)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!Models.TryGetValue(id, out var model))
                Models[id] = model = Resources.Load<GameObject>("Fauna/" + id);
            if (!model) return null;
            var instance = Object.Instantiate(model, parent, false);
            instance.transform.localScale = bodySize;
            if (id == "crab") instance.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            return instance.GetComponent<Renderer>();
        }
    }
}
