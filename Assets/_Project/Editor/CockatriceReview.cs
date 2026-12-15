using System.IO;
using DragonRecipe.Care;
using DragonRecipe.Hostile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Batch-only preview. Renders the runtime prefab without modifying a saved scene.
public static class CockatriceReview
{
    public static void Capture()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException("Batch preview only");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var species = System.Array.Find(NamedLogic.All, s => s.id == "named_cockatrice");
        float size = species.size;
        var body = NamedLook.Build(species.id, null, size);
        body.root.position = Vector3.up * (size * .45f);
        var skin = body.root.GetComponentInChildren<SkinnedMeshRenderer>();
        skin.updateWhenOffscreen = true;
        var player = skin.GetComponent<Animation>();
        var cam = new GameObject("Camera").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.95f,.96f,.97f);
        cam.orthographic = true;
        cam.orthographicSize = 1.34f * size;
        cam.allowHDR = true; cam.nearClipPlane = 1; cam.farClipPlane = 120;
        var light = new GameObject("Sun").AddComponent<Light>();
        light.type = LightType.Directional;
        light.shadows = LightShadows.Soft;
        light.transform.rotation = Quaternion.Euler(48, -142, 0);
        light.intensity = 1.05f;
        RenderSettings.sun = light;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.76f,.76f,.78f);
        const string dir = "Builds/NamedMonsters/Cockatrice/A";
        Directory.CreateDirectory(dir);
        var sampled = new GameObject("Sampled mesh");
        sampled.transform.SetParent(skin.transform,false);
        sampled.AddComponent<MeshRenderer>().sharedMaterial = skin.sharedMaterial;
        var snapshot = new Mesh();
        sampled.AddComponent<MeshFilter>().sharedMesh = snapshot;
        skin.enabled = false;
        void Pose(string clip, float t)
        {
            player.Play(clip);
            player[clip].normalizedTime = t;
            player.Sample();
        }
        void Shot(string name, Vector3 from, Vector3 focus, int width, int height)
        {
            skin.BakeMesh(snapshot, true);
            sampled.transform.localScale = Vector3.one;
            cam.transform.position = focus + from;
            cam.transform.rotation = Quaternion.LookRotation(-from, from.x == 0 && from.z == 0 ? Vector3.right : Vector3.up);
            var rt = RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            cam.targetTexture = rt;
            cam.aspect = (float)width / height;
            cam.Render();
            RenderTexture.active = rt;
            var image = new Texture2D(width,height,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,width,height),0,0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(dir,name+".png"), image.EncodeToPNG());
            Object.DestroyImmediate(image);
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
        }
        var mesh = skin.sharedMesh;
        
        Debug.Log("Bind bounds " + mesh.bounds + " feet " + skin.transform.TransformPoint(mesh.bounds.min).y);
        var focus = skin.transform.TransformPoint(mesh.bounds.center);
        Shot("Front", Vector3.forward * 20,focus,800,800);
        Shot("Back", Vector3.back * 20,focus,800,800);
        Shot("Side", Vector3.left * 20,focus,800,800);
        Shot("Top", Vector3.up * 20,focus,800,800);
        cam.orthographicSize = 1.32f * size;
        Pose("Spread",.99f);
        Shot("Wings", new Vector3(3,11,19), focus, 1200, 660);
        NamedLair.Build(species,new Vector3(-11,0,-19),null,new Vector3(-11,0,0));
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = Vector3.one * 70;
        ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.47f,.61f,.32f) };
        cam.orthographic = false;
        cam.fieldOfView = 32;
        cam.backgroundColor = new Color(.74f,.85f,.92f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = cam.backgroundColor;
        RenderSettings.fogStartDistance = 22;
        RenderSettings.fogEndDistance = 85;
        body.root.rotation = Quaternion.Euler(0,63,0);
        Pose("Idle",0);
        var angle = new Vector3(0,4.3f,18);
        var target = new Vector3(-1.1f,3.85f,0);
        Shot("Nest",angle,target,1440,810);
        if (System.Environment.GetEnvironmentVariable("COCKATRICE_MOTION") == "1")
        {
            Directory.CreateDirectory(dir+"/frames");
            int index=0;
            float distance = 0;
            Vector3 start = body.root.position;
            Vector3 forward = body.root.forward;
            foreach (string name in new[]{"Idle","Walk","Walk","Spread","Flight","Flight","Fold","Idle"})
            {
                int count = Mathf.RoundToInt(24 * player[name].length);
                for(int i=0;i<count;i++)
                {
                    float t = (float)i/count;
                    float air = name == "Flight" ? 1f : name == "Spread" ? Mathf.SmoothStep(0,1,t)
                        : name == "Fold" ? Mathf.SmoothStep(1,0,t) : 0;
                    body.root.rotation = Quaternion.Euler(0,63 - 42 * air,0);
                    body.root.position = start + forward * distance + Vector3.up * (1.85f * air);
                    Pose(name,t);
                    Shot("frames/"+(index++).ToString("D4"),angle + Vector3.forward * air * 3, target + forward * distance + Vector3.up * air,800,450);
                    if (name == "Walk") distance += 2f * .288f * size / count;
                }
            }
            Debug.Log("Motion frames " + index);
        }
        Debug.Log("Cockatrice render complete");
    }
}

