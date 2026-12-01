using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DragonRecipe.EditorTools
{
    [ScriptedImporter(2, "hatchling")]
    public class HatchlingImporter : ScriptedImporter
    {
        [Serializable] class ModelData { public Swatch[] palette; public Part[] parts; }
        [Serializable] class Swatch { public string key, hex; }
        [Serializable] class Part { public string path; public Vector3 anchor; public Group[] groups; }
        [Serializable] class Group { public string color; public float[] points; public int[] indices; public float[] neckBlend; }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            const string basePath = "Assets/_Project/Art/Materials/M_DragonBody.mat";
            ctx.DependsOnSourceAsset(basePath);
            var template = AssetDatabase.LoadAssetAtPath<Material>(basePath);
            var data = JsonUtility.FromJson<ModelData>(File.ReadAllText(ctx.assetPath));
            bool adultScales = Array.Exists(data.parts, p => p.path == "Neck" &&
                Array.Exists(p.groups, g => g.neckBlend != null && g.neckBlend.Length > 0));
            var materials = new Dictionary<string, Material>();
            foreach (var swatch in data.palette)
            {
                var name = swatch.key == "skin" ? "M_DragonBody_Apricot" :
                    swatch.key == "wing" ? "M_DragonWing_Apricot" : "Apricot_" + swatch.key;
                var mat = new Material(template) { name = name };
                if (!ColorUtility.TryParseHtmlString("#" + swatch.hex, out var color))
                    throw new InvalidDataException(swatch.hex);
                mat.color = color;
                if (adultScales && swatch.key != "ink" && swatch.key != "amber")
                {
                    mat.SetFloat("_SpecularHighlights", 0f);
                    mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                }
                materials.Add(swatch.key, mat);
                ctx.AddObjectToAsset("material-" + swatch.key, mat);
            }
            var root = new GameObject("Apricot");
            foreach (var part in data.parts)
            {
                var path = part.path;
                int slash = path.LastIndexOf('/');
                var parent = slash < 0 ? root.transform : root.transform.Find(path.Substring(0, slash));
                var anchor = new GameObject(path.Substring(slash + 1)).transform;
                anchor.SetParent(parent, false);
                anchor.position = part.anchor;
                foreach (var group in part.groups)
                {
                    var mesh = new Mesh { name = path.Replace('/', '_') + "_" + group.color };
                    // Split faces for the low-poly surface and keep a single palette colour per renderer.
                    var vertices = new Vector3[group.indices.Length];
                    var triangles = new int[vertices.Length];
                    var blend = group.neckBlend == null || group.neckBlend.Length == 0 ? null : new Vector2[vertices.Length];
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        int p = group.indices[i] * 3;
                        vertices[i] = new Vector3(group.points[p], group.points[p + 1], group.points[p + 2]);
                        if (blend != null)
                        {
                            int j = group.indices[i] * 2;
                            blend[i] = new Vector2(group.neckBlend[j], group.neckBlend[j + 1]);
                        }
                        triangles[i] = i;
                    }
                    mesh.vertices = vertices;
                    mesh.triangles = triangles;
                    if (blend != null) mesh.uv2 = blend;
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    ctx.AddObjectToAsset("mesh-" + mesh.name, mesh);
                    var surface = new GameObject(mesh.name);
                    surface.transform.SetParent(anchor, false);
                    surface.AddComponent<MeshFilter>().sharedMesh = mesh;
                    surface.AddComponent<MeshRenderer>().sharedMaterial = materials[group.color];
                }
            }
            ctx.AddObjectToAsset("model", root);
            ctx.SetMainObject(root);
        }
    }
}
