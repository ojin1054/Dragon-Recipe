using System;
using System.IO;
using UnityEngine;
using UnityEditor;

// Run after variant_a.py and package.py with COCKATRICE_EXPORT pointing at .utmp/CockatriceSculpt.
public static class ImportCockatrice
{
    [Serializable] class Data {
        public string[] names; public int[] parents, indices, joints;
        public float[] centers, vertices, normals, uv, weights; public Motion[] clips;
    }
    [Serializable] class Motion { public string name; public float duration; public int frames; public float[] rot,pos; }
    static readonly string Target = Directory.Exists("Assets/_Project/Resources") ? "Assets/_Project/Resources/Cockatrice" : "Assets/Resources/Cockatrice";
    static Vector3 Vector(float[] src,int i) => new Vector3(src[3*i],src[3*i+1],src[3*i+2]);
    public static void Run()
    {
        string source = Environment.GetEnvironmentVariable("COCKATRICE_EXPORT");
        var d = JsonUtility.FromJson<Data>(File.ReadAllText(Path.Combine(source,"unity.json")));
        Directory.CreateDirectory(Target);
        File.Copy(Path.Combine(source,"Stonefeather.png"),Target+"/Plumage.png",true);
        AssetDatabase.Refresh();
        var importer=(TextureImporter)AssetImporter.GetAtPath(Target+"/Plumage.png");
        importer.npotScale=TextureImporterNPOTScale.None; importer.maxTextureSize=2048;
        importer.mipmapEnabled=false; importer.textureCompression=TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
        var root=new GameObject("Stonefeather"); var joints=new Transform[d.names.Length];
        for(int i=0;i<joints.Length;i++){
            var joint=joints[i]=new GameObject(d.names[i]).transform;
            joint.SetParent(d.parents[i]<0?root.transform:joints[d.parents[i]],false);
            joint.position=Vector(d.centers,i);
        }
        var shape=new Mesh{name="Stonefeather skin"};
        int count=d.vertices.Length/3;
        var pts=new Vector3[count];var norm=new Vector3[count];var uv=new Vector2[count];var weights=new BoneWeight[count];
        for(int i=0;i<count;i++){
            pts[i]=Vector(d.vertices,i);norm[i]=Vector(d.normals,i);uv[i]=new Vector2(d.uv[2*i],1-d.uv[2*i+1]);
            int k=i*4;
            weights[i]=new BoneWeight{boneIndex0=d.joints[k],boneIndex1=d.joints[k+1],boneIndex2=d.joints[k+2],boneIndex3=d.joints[k+3],weight0=d.weights[k],weight1=d.weights[k+1],weight2=d.weights[k+2],weight3=d.weights[k+3]};
        }
        shape.vertices=pts;shape.normals=norm;shape.uv=uv;shape.boneWeights=weights;
        shape.bindposes=Array.ConvertAll(joints,j=>j.worldToLocalMatrix);
        shape.triangles=d.indices;shape.RecalculateBounds();AssetDatabase.CreateAsset(shape,Target+"/Skin.asset");
        var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat=new Material(shader){name="Plumage",mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Target+"/Plumage.png")};
        mat.SetFloat(mat.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness",.18f);AssetDatabase.CreateAsset(mat,Target+"/Plumage.mat");
        var skin=root.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=shape;skin.bones=joints;skin.rootBone=joints[0];skin.sharedMaterial=mat;
        skin.localBounds=new Bounds(Vector3.zero,new Vector3(5,4,5));
        var player=root.AddComponent<Animation>();player.playAutomatically=false;player.cullingType=AnimationCullingType.AlwaysAnimate;
        foreach(var m in d.clips){
            var clip=new AnimationClip{name=m.name,legacy=true,frameRate=30,wrapMode=(m.name=="Fold"||m.name=="Spread")?WrapMode.ClampForever:WrapMode.Loop};
            for(int bone=0;bone<joints.Length;bone++){
                string path=AnimationUtility.CalculateTransformPath(joints[bone],root.transform);
                for(int axis=0;axis<7;axis++){
                    bool isRot=axis<4;int c=isRot?axis:axis-4;
                    var keys=new Keyframe[m.frames];bool animated=false;
                    for(int f=0;f<m.frames;f++){
                        int k=f*joints.Length+bone;
                        float value=isRot?m.rot[4*k+c]:m.pos[3*k+c]+joints[bone].localPosition[c];
                        keys[f]=new Keyframe(f*m.duration/(m.frames-1),value);
                        if(isRot ? Mathf.Abs(value-(c==3?1:0))>.00001f : Mathf.Abs(value-joints[bone].localPosition[c])>.00001f)animated=true;
                    }
                    // Identity channels also reset on state transitions.
                    if(!animated && !isRot && bone!=0)continue;
                    var curve=new AnimationCurve(keys);
                    for(int n=0;n<keys.Length;n++){AnimationUtility.SetKeyLeftTangentMode(curve,n,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(curve,n,AnimationUtility.TangentMode.Linear);}
                    clip.SetCurve(path,typeof(Transform),(isRot?"localRotation.":"localPosition.")+"xyzw"[c],curve);
                }
            }
            clip.EnsureQuaternionContinuity();
            AssetDatabase.CreateAsset(clip,Target+"/"+m.name+".anim");player.AddClip(clip,m.name);
        }
        PrefabUtility.SaveAsPrefabAsset(root,Target+"/Stonefeather.prefab");UnityEngine.Object.DestroyImmediate(root);AssetDatabase.SaveAssets();
        var test=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Target+"/Stonefeather.prefab"));
        var baked=new Mesh();var renderer=test.GetComponent<SkinnedMeshRenderer>();var animation=test.GetComponent<Animation>();
        foreach(var m in d.clips){animation.Play(m.name);animation[m.name].normalizedTime=.5f;animation.Sample();renderer.BakeMesh(baked);if(baked.vertexCount!=count||baked.bounds.size.sqrMagnitude<1)throw new Exception(m.name);}
        UnityEngine.Object.DestroyImmediate(test);
        var body=DragonRecipe.Hostile.NamedLook.Build("named_cockatrice",null,3.2f);
        var preview=body.visual.GetComponentInChildren<Animation>();
        DragonRecipe.Hostile.NamedLook.Animate(body,0f,false,1f,0f,true);
        if(!preview.IsPlaying("Idle")) throw new Exception("Idle entry");
        DragonRecipe.Hostile.NamedLook.Animate(body,0f,false,1f,1f,true);
        if(!preview.IsPlaying("Walk")) throw new Exception("Ground gait");
        DragonRecipe.Hostile.NamedLook.Animate(body,0f,false);
        if(!preview.IsPlaying("Spread")) throw new Exception("Spread entry");
        preview["Spread"].normalizedTime=1f;
        DragonRecipe.Hostile.NamedLook.Animate(body,1f,false);
        if(!preview.IsPlaying("Flight")) throw new Exception("Flight entry");
        DragonRecipe.Hostile.NamedLook.Animate(body,1f,false,1f,1f,true);
        if(!preview.IsPlaying("Fold")) throw new Exception("Fold entry");
        preview["Fold"].normalizedTime=1f;
        DragonRecipe.Hostile.NamedLook.Animate(body,2f,false,1f,1f,true);
        if(!preview.IsPlaying("Walk")) throw new Exception("Walk return");
        UnityEngine.Object.DestroyImmediate(body.root.gameObject);
        Debug.Log("Validated skinned prefab and "+d.clips.Length+" sampled clips");
    }
}
