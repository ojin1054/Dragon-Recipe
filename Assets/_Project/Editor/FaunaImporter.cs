using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DragonRecipe.EditorTools
{
    // Bake each sculpt into one flat-shaded mesh with a point-sampled coat palette.
    [ScriptedImporter(1, "fauna")]
    public class FaunaImporter : ScriptedImporter
    {
        [Serializable]
        class Sculpt
        {
            public float[] points;
            public int[] triangles, swatches;
            public string[] palette;
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            const string templatePath = "Assets/_Project/Art/Materials/M_DragonBody.mat";
            ctx.DependsOnSourceAsset(templatePath);
            var data = JsonUtility.FromJson<Sculpt>(File.ReadAllText(ctx.assetPath));
            var palette = new Texture2D(data.palette.Length, 1, TextureFormat.RGBA32, false)
            {
                name = "CoatPalette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            for (int i = 0; i < data.palette.Length; i++)
            {
                if (!ColorUtility.TryParseHtmlString("#" + data.palette[i], out var color))
                    throw new InvalidDataException(data.palette[i]);
                palette.SetPixel(i, 0, color);
            }
            palette.Apply(false, true);

            var vertices = new Vector3[data.triangles.Length];
            var uv = new Vector2[vertices.Length];
            var indices = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                int p = data.triangles[i] * 3;
                vertices[i] = new Vector3(data.points[p], data.points[p + 1], data.points[p + 2]);
                uv[i] = new Vector2((data.swatches[i / 3] + 0.5f) / palette.width, 0.5f);
                indices[i] = i;
            }
            var name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            var mesh = new Mesh { name = name, vertices = vertices, uv = uv, triangles = indices };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            var material = new Material(AssetDatabase.LoadAssetAtPath<Material>(templatePath));
            material.name = name + " coat";
            material.SetTexture("_BaseMap", palette);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.16f);
            var model = new GameObject(name);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial = material;
            ctx.AddObjectToAsset("coat", material);
            ctx.AddObjectToAsset("palette", palette);
            ctx.AddObjectToAsset("mesh", mesh);
            ctx.AddObjectToAsset("model", model);
            ctx.SetMainObject(model);
        }
    }
}
