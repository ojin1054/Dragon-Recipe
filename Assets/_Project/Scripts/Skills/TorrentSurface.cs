using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonRecipe.Skills
{
    // Cross-sections travel in world space with the water that left the mouth.
    internal sealed class TorrentSurface : MonoBehaviour
    {
        const int Sides = 14;
        const float SampleInterval = 1f / 90f;

        struct Section
        {
            public Vector3 origin, direction;
            public float birth, speed, range, fullRange, width;
            public int cast;
        }

        readonly List<Section> _sections = new List<Section>(128);
        readonly List<Vector3> _vertices = new List<Vector3>(2048);
        readonly List<Vector3> _normals = new List<Vector3>(2048);
        readonly List<Vector3> _uv = new List<Vector3>(2048);
        readonly List<int> _indices = new List<int>(12288);
        Mesh _mesh;
        Material _material;
        Section _mouth;
        float _nextSample;
        int _cast;
        bool _feeding;

        void Awake()
        {
            _mesh = new Mesh { name = "Flowing water surface" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            _material = new Material(Resources.Load<Shader>("Shaders/TorrentWater"));
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void EndCast() => _feeding = false;

        public void Feed(Vector3 origin, Vector3 direction, float speed, float range, float fullRange, float width)
        {
            float now = Time.time;
            var next = new Section { origin = origin, direction = direction, speed = speed,
                range = range, fullRange = fullRange, width = width, birth = now, cast = _cast };
            if (!_feeding)
            {
                _feeding = true;
                next.cast = ++_cast;
                _mouth = next;
                _nextSample = now;
            }
            _nextSample = Mathf.Max(_nextSample, now - range / speed);
            while (_nextSample <= now)
            {
                float t = Mathf.InverseLerp(_mouth.birth, now, _nextSample);
                var s = next;
                s.birth = _nextSample;
                s.origin = Vector3.Lerp(_mouth.origin, origin, t);
                s.direction = Vector3.Slerp(_mouth.direction, direction, t);
                s.range = Mathf.Lerp(_mouth.range, range, t);
                s.width = Mathf.Lerp(_mouth.width, width, t);
                _sections.Add(s);
                _nextSample += SampleInterval;
            }
            _mouth = next;
        }

        void LateUpdate()
        {
            if (_sections.Count == 0 && !_feeding && _vertices.Count == 0) return;
            _vertices.Clear(); _normals.Clear(); _uv.Clear(); _indices.Clear();
            float now = Time.time;
            var worldToLocal = transform.worldToLocalMatrix;
            int lastCast = -1, kept = 0;
            for (int i = 0; i < _sections.Count; i++)
            {
                var s = _sections[i];
                float distance = (now - s.birth) * s.speed;
                if (distance >= s.range) { lastCast = -1; continue; }
                _sections[kept++] = s;
                bool contiguous = kept > 1 && s.birth - _sections[kept - 2].birth < SampleInterval * 1.5f;
                AddRing(s, distance, worldToLocal, lastCast == s.cast && contiguous);
                lastCast = s.cast;
            }
            _sections.RemoveRange(kept, _sections.Count - kept);
            if (_feeding && now == _mouth.birth)
                AddRing(_mouth, 0f, worldToLocal, lastCast == _mouth.cast);

            _mesh.Clear();
            _mesh.SetVertices(_vertices); _mesh.SetNormals(_normals); _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_indices, 0);
        }

        void AddRing(Section s, float distance, Matrix4x4 local, bool join)
        {
            float spread = 1f - Mathf.Exp(-distance * .09f);
            float fraction = Mathf.Clamp01(distance / s.fullRange);
            float width = SkillRules.WaterRadius(s.width, fraction) * Mathf.Lerp(.96f, .34f, spread);
            float phase = s.birth * 31f - distance * .15f;
            Vector3 center = s.origin + s.direction * distance;
            var rotation = Quaternion.LookRotation(s.direction);
            int start = _vertices.Count;
            for (int j = 0; j <= Sides; j++)
            {
                float v = (float)j / Sides;
                float a = 2f * Mathf.PI * v;
                float swell = Mathf.Sin(phase + 2f*a) * .23f + Mathf.Sin(phase*1.63f - 3f*a) * .12f
                    + Mathf.Sin(phase*.59f + a) * .17f;
                Vector3 radial = rotation * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                _vertices.Add(local.MultiplyPoint3x4(center + radial * (width * (1f + spread * swell))));
                _normals.Add(local.MultiplyVector(radial).normalized);
                _uv.Add(new Vector3(phase, v, fraction));
                if (!join || j == 0) continue;
                int b = start + j, p = b - Sides - 1;
                _indices.Add(p-1); _indices.Add(b-1); _indices.Add(b);
                _indices.Add(p-1); _indices.Add(b); _indices.Add(p);
            }
        }

        void OnDestroy() { Destroy(_mesh); Destroy(_material); }
    }
}
