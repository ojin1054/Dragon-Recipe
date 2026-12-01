using System;
using System.IO;
using DragonRecipe.Food;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DragonRecipe.EditorTools
{
    // Bake each sculpt into one flat-shaded mesh with a point-sampled coat palette.
    [ScriptedImporter(2, "fauna")]
    public class FaunaImporter : ScriptedImporter
    {
        [Serializable]
        class Sculpt
        {
            public float[] points;
            public int[] triangles, swatches;
            public string[] palette;
            public string gait;
            public float[] size;
            public Limb[] limbs;
        }

        [Serializable]
        class Limb
        {
            public int start, end;
            public float[] pivot;
            public float phase;
        }

        static void BakeCycle(AssetImportContext ctx, GameObject model, Mesh rest, Sculpt data, Vector2[] uv, int[] indices)
        {
            const int samples = 16;
            var motion = model.AddComponent<FaunaMotion>();
            motion.gait = (FaunaGait)Enum.Parse(typeof(FaunaGait), data.gait);
            motion.rest = rest;
            motion.poses = new Mesh[samples];
            var size = new Vector3(data.size[0], data.size[1], data.size[2]);
            var points = new Vector3[data.points.Length / 3];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Vector3(data.points[3*i], data.points[3*i+1], data.points[3*i+2]);
            var posed = new Vector3[points.Length];
            var verts = new Vector3[indices.Length];
            for (int frame = 0; frame < samples; frame++)
            {
                float t = frame * 2f * Mathf.PI / samples;
                Array.Copy(points, posed, points.Length);
                foreach (var limb in data.limbs)
                {
                    var pivot = new Vector3(limb.pivot[0], limb.pivot[1], limb.pivot[2]);
                    float step = t + limb.phase * 2f * Mathf.PI;
                    if (motion.gait == FaunaGait.Walk && pivot.z > 0) step += .38f;
                    bool crab = motion.gait == FaunaGait.Crab;
                    float angle = Mathf.Sin(step) * (crab ? 21f : 31f);
                    var swing = Quaternion.AngleAxis(angle, crab ? Vector3.forward : Vector3.right);
                    for (int i = limb.start; i < limb.end; i++)
                    {
                        var delta = Vector3.Scale(points[i] - pivot, size);
                        var p = swing * delta;
                        // The return stroke lifts the distal leg; the contact stroke stays low.
                        p.y += Mathf.Max(0, -delta.y) * .22f * Mathf.Max(0, Mathf.Cos(step));
                        posed[i] = pivot + new Vector3(p.x / size.x, p.y / size.y, p.z / size.z);
                    }
                }
                for (int i = 0; i < posed.Length; i++)
                {
                    var p = posed[i];
                    if (motion.gait == FaunaGait.Hop)
                        p.y += .34f * Mathf.Max(0, Mathf.Sin(t));
                    else if (motion.gait == FaunaGait.Fish || motion.gait == FaunaGait.Eel)
                    {
                        float tail = Mathf.InverseLerp(.35f, -.56f, p.z);
                        float wave = motion.gait == FaunaGait.Eel ? 5.2f : 2.2f;
                        p.x += Mathf.Sin(t - tail * wave) * tail * tail * .17f * size.z / size.x;
                    }
                    posed[i] = p;
                }
                for (int i = 0; i < verts.Length; i++) verts[i] = posed[data.triangles[i]];
                var mesh = new Mesh { name = model.name + "_stride_" + frame, vertices = verts, triangles = indices, uv = uv };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                motion.poses[frame] = mesh;
                ctx.AddObjectToAsset("stride-" + frame, mesh);
            }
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
            if (!string.IsNullOrEmpty(data.gait)) BakeCycle(ctx, model, mesh, data, uv, indices);
            ctx.AddObjectToAsset("coat", material);
            ctx.AddObjectToAsset("palette", palette);
            ctx.AddObjectToAsset("mesh", mesh);
            ctx.AddObjectToAsset("model", model);
            ctx.SetMainObject(model);
        }
    }
}
