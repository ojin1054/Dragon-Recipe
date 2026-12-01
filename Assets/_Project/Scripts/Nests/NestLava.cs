using System.Collections.Generic;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Skills;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 용암 웅덩이와 그 사이를 잇는 용암 강 (불꽃 봉우리). 물길(NestRivers)과 같은 물길·원판 계산을 쓰고, 판정 원판 이름만 Lava_로 달라
    /// 드래곤은 물처럼 빠져 들어가되 숨 대신 체력이 탄다 (LavaRules). 물고기·헤엄치는 동물·물속 풍경은 용암을 물로 보지 않는다.
    /// 보이는 것: 검게 식은 가장자리 → 빛나는 용암 → 더 밝은 한가운데, 떠다니는 검은 굳은 껍질, 피어오르는 불티와 터지는 거품.
    /// </summary>
    public static class NestLava
    {
        public static List<PondArea> Build(Transform parent, string id, IReadOnlyList<RiverNode> nodes, Material lava, Material hot, Material crust,
            int seed, System.Func<Vector3, float, bool> skip = null)
        {
            var course = NestRivers.Course(nodes, seed);
            if (skip != null) course.RemoveAll(n => skip(n.pos, n.radius));
            var discs = NestRivers.Discs(course);
            if (discs.Count == 0) return discs;
            var root = new GameObject("LavaField_" + id).transform;
            root.SetParent(parent, true);
            const float y = 0.06f;
            for (int i = 0; i < discs.Count; i++)
            {
                var d = discs[i];
                var go = new GameObject($"{HabitatMap.LavaPrefix}River_{id}_{i}");
                go.transform.SetParent(root, true);
                go.transform.position = new Vector3(d.center.x, y, d.center.z);
                go.transform.localScale = new Vector3(d.radiusX * 2f, LavaRules.Depth, d.radiusZ * 2f);
            }
            const float Cell = 2f;
            Show(root, "LavaCrust_" + id, WaterField.Build("LavaCrust_" + id, discs, Cell, y - 0.012f, grow: 5.5f), crust);
            Show(root, "LavaSurface_" + id, WaterField.Build("LavaSurface_" + id, discs, Cell, y), lava);
            Show(root, "LavaCore_" + id, WaterField.Build("LavaCore_" + id, discs, Cell, y + 0.012f, grow: -6f), hot);

            // 떠다니는 검은 굳은 껍질
            var rng = new System.Random(seed ^ 0x5a5a);
            for (int i = 0; i < discs.Count; i += 5)
            {
                var d = discs[i];
                if (Mathf.Min(d.radiusX, d.radiusZ) < 9f || rng.NextDouble() < 0.35) continue;
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = (float)rng.NextDouble() * Mathf.Min(d.radiusX, d.radiusZ) * 0.55f;
                var at = new Vector3(d.center.x + Mathf.Cos(a) * r, y + 0.03f, d.center.z + Mathf.Sin(a) * r);
                var plate = new GameObject("LavaCrustPlate", typeof(MeshFilter), typeof(MeshRenderer));
                plate.transform.SetParent(root, true);
                plate.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                plate.GetComponent<MeshFilter>().sharedMesh = RockMesh.Patch(2.5f + (float)rng.NextDouble() * 3f, seed + i, 16);
                plate.GetComponent<MeshRenderer>().sharedMaterials = new[] { crust, crust };
                plate.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            root.gameObject.AddComponent<LavaBubbles>().discs = discs;
            return discs;
        }

        static void Show(Transform parent, string name, Mesh mesh, Material mat)
        {
            if (mesh.vertexCount == 0) return;
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, true);
            go.transform.position = Vector3.zero;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>빛나는 용암 재질: 바탕 재질에 색과 스스로 빛나는 색을 입힌다</summary>
        public static Material Glowing(Material baseMat, Color c, float glow)
        {
            var m = new Material(baseMat) { name = "Lava_" + ColorUtility.ToHtmlStringRGB(c), color = c * 0.6f };
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * glow);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.55f);
            return m;
        }
    }

    /// <summary>용암 위로 피어오르는 불티와 부글부글 터지는 거품 (카메라 가까운 웅덩이에서만)</summary>
    public class LavaBubbles : MonoBehaviour
    {
        public List<PondArea> discs;
        float _timer;
        static readonly Color Ember = new Color(1f, 0.55f, 0.12f);
        static readonly Color Pop = new Color(1f, 0.32f, 0.05f);
        static readonly Color Smoke = new Color(0.25f, 0.22f, 0.22f);

        void Update()
        {
            if (discs == null || discs.Count == 0 || Core.GamePause.IsPaused) return;
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 0.09f;
            var cam = Camera.main;
            if (!cam) return;
            var d = discs[Random.Range(0, discs.Count)];
            var c = cam.transform.position;
            if ((new Vector2(d.center.x - c.x, d.center.z - c.z)).sqrMagnitude > 260f * 260f) return;
            var off = Random.insideUnitCircle * 0.8f;
            var at = new Vector3(d.center.x + off.x * d.radiusX, 0.2f, d.center.z + off.y * d.radiusZ);
            if (Random.value < 0.35f)
            {
                SkillFx.Ring(at, Pop, Random.Range(0.8f, 1.8f), 0.5f);
                SkillFx.Puff(at, Vector3.up * Random.Range(1.5f, 3f), 0.6f, 1.6f, 1.4f, Smoke);
            }
            SkillFx.Puff(at, new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(3f, 6f), Random.Range(-0.6f, 0.6f)), 0.25f, 0.05f, 1.6f, SkillFx.Vary(Ember, 0.1f));
        }
    }
}
