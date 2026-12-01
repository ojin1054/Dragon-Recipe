using UnityEngine;

namespace DragonRecipe.Nests
{
    public static class LandscapeArt
    {
        public static void DressObstacles(Transform world)
        {
            var obstacles = world.Find("Obstacles");
            if (!obstacles) return;
            var tree = Resources.Load<GameObject>("Landscape/WindTree");
            var stone = Resources.Load<GameObject>("Landscape/VeinStone");
            foreach (Transform item in obstacles)
            {
                if (tree && item.name.StartsWith("Tree_"))
                {
                    var trunk = item.Find("Trunk");
                    var crown = item.Find("Crown");
                    if (!trunk || !crown) continue;
                    var top = crown.GetComponent<Renderer>().bounds;
                    var art = Object.Instantiate(tree, item, false).transform;
                    art.localScale = new Vector3(top.size.x * 1.5f, (top.max.y - item.position.y) / 1.12f, top.size.z * 1.5f);
                    art.localRotation = Quaternion.Euler(0, item.GetSiblingIndex() * 137.5f, 0);
                    trunk.GetComponent<Renderer>().enabled = false;
                    crown.GetComponent<Renderer>().enabled = false;
                }
                else if (stone && (item.name.StartsWith("Rock_") || item.name.StartsWith("Spire_")))
                {
                    item.GetComponent<MeshFilter>().sharedMesh = stone.GetComponent<MeshFilter>().sharedMesh;
                    item.GetComponent<Renderer>().sharedMaterial = stone.GetComponent<Renderer>().sharedMaterial;
                }
            }
        }

        public static void DressMouth(Transform frame, float mouth, float halfWidth, float height)
        {
            var gate = Resources.Load<GameObject>("Landscape/CalciteGate");
            if (!gate) return;
            var art = Object.Instantiate(gate, frame, false).transform;
            art.localPosition = Vector3.forward * mouth;
            art.localScale = new Vector3(halfWidth, height * .67f, halfWidth);
        }
    }
}
