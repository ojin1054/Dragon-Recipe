using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Care
{
    // The bottom row uses the same vertebrae as the chest; the top row follows the jaw.
    // Neck and head can be posed independently in flight or reparented for petting.
    [DefaultExecutionOrder(100)]
    public sealed class DragonNeckSkin : MonoBehaviour
    {
        DragonSpine _spine;
        Transform _body, _neck, _head, _boundSpine;
        Vector3 _toBody, _toHead;
        Mesh _mesh;
        SkinnedMeshRenderer _surface;
        Vector2[] _blend;
        Vector3[] _vertices;

        internal static void Bind(GameObject source, Transform body, Transform neck, Transform head,
            Vector3 toBody, Vector3 toHead)
        {
            var original = source.GetComponent<MeshFilter>().sharedMesh;
            if (!original.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1)) return;
            var renderer = source.GetComponent<MeshRenderer>();
            var child = new GameObject("NeckSkin");
            child.transform.SetParent(source.transform, false);
            var skin = child.AddComponent<DragonNeckSkin>();
            skin._body = body;
            skin._neck = neck;
            skin._head = head;
            skin._spine = body.GetComponentInParent<DragonSpine>();
            skin._toBody = toBody;
            skin._toHead = toHead;
            skin._mesh = Instantiate(original);
            skin._blend = original.uv2;
            skin._vertices = original.vertices;
            skin._surface = child.AddComponent<SkinnedMeshRenderer>();
            skin._surface.sharedMaterials = renderer.sharedMaterials;
            skin._surface.shadowCastingMode = renderer.shadowCastingMode;
            skin._surface.receiveShadows = renderer.receiveShadows;
            skin._surface.quality = SkinQuality.Bone4;
            skin._surface.rootBone = neck;
            skin.Rebind();
            renderer.forceRenderingOff = true;
        }

        void LateUpdate()
        {
            var bone = _spine && _spine.Active ? _spine.BoneAt(0) : null;
            if (!ReferenceEquals(bone, _boundSpine)) Rebind();
        }

        void Rebind()
        {
            bool active = _spine && _spine.Active;
            _boundSpine = active ? _spine.BoneAt(0) : null;
            int count = SpineMath.Bones;
            var bones = new Transform[count + 2];
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < count; i++)
            {
                bones[i] = active ? _spine.BoneAt(i) : _body;
                bind[i] = (active ? _spine.RestInverse(i) : Matrix4x4.identity) * Matrix4x4.Translate(_toBody);
            }
            bones[count] = _neck;
            bones[count + 1] = _head;
            bind[count] = Matrix4x4.identity;
            bind[count + 1] = Matrix4x4.Translate(_toHead);

            var weights = new BoneWeight[_blend.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                Vector2 motion = _blend[i];
                float chest = Mathf.Max(0f, 1f - motion.x - motion.y);
                int a = 0, b = 0;
                float wa = 1f, wb = 0f;
                if (active) _spine.ChestWeights(_vertices[i].z + _toBody.z, out a, out wa, out b, out wb);
                weights[i] = new BoneWeight {
                    boneIndex0 = a, weight0 = wa * chest, boneIndex1 = b, weight1 = wb * chest,
                    boneIndex2 = count, weight2 = motion.x, boneIndex3 = count + 1, weight3 = motion.y
                };
            }
            _mesh.bindposes = bind;
            _mesh.boneWeights = weights;
            _surface.bones = bones;
            _surface.sharedMesh = _mesh;
            var bounds = _mesh.bounds;
            bounds.Expand(2f);
            _surface.localBounds = bounds;
        }

        void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }
}
