using System.Collections.Generic;
using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Care
{
    // Pose the small throat surface on its existing renderer. The same geometry is
    // drawn on every quality tier, including players that strip unused UV channels.
    [DefaultExecutionOrder(100)]
    public sealed class DragonNeckSkin : MonoBehaviour
    {
        [SerializeField] Vector3[] controlPoints;
        [SerializeField] Vector2[] influences;
        int[] _indices;
        Vector3[] _posedPoints, _vertices;
        Transform _body, _head;
        DragonSpine _spine;
        Vector3 _toBody, _toHead;
        Mesh _mesh;
        readonly Matrix4x4[] _chest = new Matrix4x4[SpineMath.Bones];

        public void SetAuthoringData(Vector3[] points, Vector2[] weights)
        {
            controlPoints = points;
            influences = weights;
        }

        internal void Bind(Transform body, Transform head, Vector3 toBody, Vector3 toHead)
        {
            _body = body;
            _head = head;
            _spine = body.GetComponentInParent<DragonSpine>();
            _toBody = toBody;
            _toHead = toHead;
            _mesh = GetComponent<MeshFilter>().mesh;
            _mesh.MarkDynamic();
            _vertices = _mesh.vertices;
            _indices = new int[_vertices.Length];
            _posedPoints = new Vector3[controlPoints.Length];
            var byPosition = new Dictionary<Vector3, int>(controlPoints.Length);
            for (int i = 0; i < controlPoints.Length; i++) byPosition[controlPoints[i]] = i;
            for (int i = 0; i < _indices.Length; i++) _indices[i] = byPosition[_vertices[i]];
            LateUpdate();
        }

        void LateUpdate()
        {
            if (!_mesh) return;
            var local = transform.worldToLocalMatrix;
            var chest = local * _body.localToWorldMatrix * Matrix4x4.Translate(_toBody);
            var jaw = local * _head.localToWorldMatrix * Matrix4x4.Translate(_toHead);
            bool flying = _spine && _spine.Active;
            if (flying)
                for (int i = 0; i < _chest.Length; i++)
                    _chest[i] = local * _spine.BoneAt(i).localToWorldMatrix * _spine.RestInverse(i)
                        * Matrix4x4.Translate(_toBody);

            for (int i = 0; i < controlPoints.Length; i++)
            {
                var p = controlPoints[i];
                var w = influences[i];
                float bodyWeight = Mathf.Max(0f, 1f - w.x - w.y);
                var basePoint = chest.MultiplyPoint3x4(p);
                if (flying && bodyWeight > 0f)
                {
                    _spine.ChestWeights(p.z + _toBody.z, out int a, out float wa, out int b, out float wb);
                    basePoint = _chest[a].MultiplyPoint3x4(p) * wa + _chest[b].MultiplyPoint3x4(p) * wb;
                }
                _posedPoints[i] = basePoint * bodyWeight + p * w.x + jaw.MultiplyPoint3x4(p) * w.y;
            }
            for (int i = 0; i < _indices.Length; i++) _vertices[i] = _posedPoints[_indices[i]];
            _mesh.vertices = _vertices;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }
}
