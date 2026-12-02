using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DragonRecipe.EditorTools
{
    [ScriptedImporter(7, "hatchling")]
    public class HatchlingImporter : ScriptedImporter
    {
        [Serializable] class ModelData { public Swatch[] palette; public Part[] parts; public bool wingTexture; public string wingTextureName; }
        [Serializable] class Swatch { public string key, hex; }
        [Serializable] class Part { public string path; public Vector3 anchor; public Group[] groups; }
        [Serializable] class Group { public string color; public float[] points; public int[] indices; public float[] neckBlend; public float[] uv; }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            const string basePath = "Assets/_Project/Art/Materials/M_DragonBody.mat";
            ctx.DependsOnSourceAsset(basePath);
            var template = AssetDatabase.LoadAssetAtPath<Material>(basePath);
            var data = JsonUtility.FromJson<ModelData>(File.ReadAllText(ctx.assetPath));
            bool weightedNeck = Array.Exists(data.parts, p => p.path == "Neck" &&
                Array.Exists(p.groups, g => g.neckBlend != null && g.neckBlend.Length > 0));
            bool adultScales = weightedNeck && Array.Exists(data.palette, swatch => swatch.key == "scale");
            Texture2D scales = null;
            if (adultScales)
            {
                const string scalePath = "Assets/_Project/Art/Materials/GuardianScales.png";
                ctx.DependsOnSourceAsset(scalePath);
                scales = AssetDatabase.LoadAssetAtPath<Texture2D>(scalePath);
            }
            var materials = new Dictionary<string, Material>();
            foreach (var swatch in data.palette)
            {
                var name = swatch.key == "skin" ? "M_DragonBody_Apricot" :
                    swatch.key == "wing" ? "M_DragonWing_Apricot" : "Apricot_" + swatch.key;
                var mat = new Material(template) { name = name };
                if (!ColorUtility.TryParseHtmlString("#" + swatch.hex, out var color))
                    throw new InvalidDataException(swatch.hex);
                mat.color = color;
                if (data.wingTexture && swatch.key == "wing")
                {
                    string textureName = string.IsNullOrEmpty(data.wingTextureName) ? "IvoryWingVeins" : data.wingTextureName;
                    string veinPath = $"Assets/_Project/Art/Materials/{textureName}.png";
                    ctx.DependsOnSourceAsset(veinPath);
                    mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(veinPath));
                    mat.color = Color.white;
                }
                if (scales && (swatch.key == "skin" || swatch.key == "scale" || swatch.key == "cream"))
                    mat.SetTexture("_BaseMap", scales);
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
                    // Adult sculpts share vertices across adjoining faces so light follows
                    // the contour, including when the live neck recalculates its normals.
                    int countOut = weightedNeck ? group.points.Length / 3 : group.indices.Length;
                    var vertices = new Vector3[countOut];
                    var triangles = weightedNeck ? group.indices : new int[countOut];
                    for (int i = 0; i < countOut; i++)
                    {
                        int p = (weightedNeck ? i : group.indices[i]) * 3;
                        vertices[i] = new Vector3(group.points[p], group.points[p + 1], group.points[p + 2]);
                        if (!weightedNeck) triangles[i] = i;
                    }
                    mesh.vertices = vertices;
                    mesh.triangles = triangles;
                    if (weightedNeck)
                    {
                        var uv = new Vector2[countOut];
                        for (int i = 0; i < uv.Length; i++)
                        {
                            var p = part.anchor + vertices[i];
                            uv[i] = new Vector2(p.z + .34f*p.x, p.y + .65f*p.x) * 1.6f;
                            if (group.uv != null && group.uv.Length == 2 * countOut)
                                uv[i] = new Vector2(group.uv[2*i], group.uv[2*i+1]);
                        }
                        mesh.uv = uv;
                    }
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    ctx.AddObjectToAsset("mesh-" + mesh.name, mesh);
                    var surface = new GameObject(mesh.name);
                    surface.transform.SetParent(anchor, false);
                    if (group.neckBlend != null && group.neckBlend.Length > 0)
                    {
                        int count = group.points.Length / 3;
                        var points = new Vector3[count];
                        var weights = new Vector2[count];
                        for (int i = 0; i < count; i++)
                        {
                            points[i] = new Vector3(group.points[3*i], group.points[3*i+1], group.points[3*i+2]);
                            weights[i] = new Vector2(group.neckBlend[2*i], group.neckBlend[2*i+1]);
                        }
                        surface.AddComponent<DragonRecipe.Care.DragonNeckSkin>().SetAuthoringData(points, weights);
                    }
                    surface.AddComponent<MeshFilter>().sharedMesh = mesh;
                    surface.AddComponent<MeshRenderer>().sharedMaterial = materials[group.color];
                }
            }
            ctx.AddObjectToAsset("model", root);
            ctx.SetMainObject(root);
        }
    }
}
