using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonRecipe.Skills
{
    // Cross-sections travel in world space with the water that left the mouth.
    internal sealed class TorrentSurface : MonoBehaviour
    {
        const int Sides = 14;

        /// <summary>
        /// 물기둥 시안 고르는 중 (R-373): 0 지금, 1 꼬인 물줄기, 2 물결 마디, 3 속심과 물보라 껍질.
        /// 고르면 나머지는 지운다
        /// </summary>
        internal static int ColumnLook = 1;
        const float SampleInterval = 1f / 90f;

        struct Section
        {
            public Vector3 origin, direction;
            public float birth, speed, range, fullRange, width;
            public int cast;
            public float releaseWeight, releasedAt;
        }

        readonly List<Section> _sections = new List<Section>(128);
        readonly List<Vector3> _vertices = new List<Vector3>(2048);
        readonly List<Vector3> _normals = new List<Vector3>(2048);
        readonly List<Vector4> _uv = new List<Vector4>(2048);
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

        public void EndCast(ParticleSystem drops, Color tint)
        {
            if (!_feeding) return;
            _feeding = false;
            float now = Time.time;
            for (int i = _sections.Count - 1; i >= 0; i--)
            {
                var s = _sections[i];
                float offset = _mouth.birth - s.birth;
                if (s.cast != _cast || offset >= .12f) break;
                float distance = (now - s.birth) * s.speed;
                if (distance >= s.range) continue;
                s.releaseWeight = 1f - Mathf.SmoothStep(0f, 1f, offset / .12f);
                s.releasedAt = now;
                _sections[i] = s;
                var frame = Quaternion.LookRotation(s.direction);
                for (int j = 0; j < 5; j++)
                {
                    float angle = (i * 5 + j) * 2.39996f;
                    Vector3 radial = frame * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    float speed = s.speed * (.68f + .075f * j);
                    drops.Emit(new ParticleSystem.EmitParams {
                        position = s.origin + s.direction * distance + radial * (s.width * (.1f + .07f * j)),
                        velocity = s.direction * speed + radial * (1.5f + .8f * j),
                        startLifetime = Mathf.Min(.18f + j * .042f, (s.range - distance) / speed),
                        startSize = s.width * (.16f + j * .055f),
                        startColor = Color.Lerp(tint, Color.white, .2f + .12f * j)
                    }, 1);
                }
            }
        }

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
            int kept = 0;
            for (int i = 0; i < _sections.Count; i++)
            {
                var s = _sections[i];
                if ((now - s.birth) * s.speed >= s.range) continue;
                _sections[kept++] = s;
            }
            _sections.RemoveRange(kept, _sections.Count - kept);
            if (ColumnLook == 3) { AddTube(now, worldToLocal, 1); AddTube(now, worldToLocal, 2); }
            else AddTube(now, worldToLocal, 0);

            _mesh.Clear();
            _mesh.SetVertices(_vertices); _mesh.SetNormals(_normals); _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_indices, 0);
        }

        /// <summary>layer 0 물기둥 하나, 1 속심, 2 바깥 물보라 껍질 (시안 3)</summary>
        void AddTube(float now, Matrix4x4 local, int layer)
        {
            int lastCast = -1;
            for (int i = 0; i < _sections.Count; i++)
            {
                var s = _sections[i];
                float distance = (now - s.birth) * s.speed;
                bool contiguous = i > 0 && s.birth - _sections[i - 1].birth < SampleInterval * 1.5f;
                AddRing(s, distance, local, lastCast == s.cast && contiguous, layer);
                lastCast = s.cast;
            }
            if (_feeding && now == _mouth.birth)
                AddRing(_mouth, 0f, local, lastCast == _mouth.cast, layer);
        }

        void AddRing(Section s, float distance, Matrix4x4 local, bool join, int layer)
        {
            float spread = 1f - Mathf.Exp(-distance * .09f);
            float fraction = Mathf.Clamp01(distance / s.fullRange);
            // 나팔: 판정 반경을 따라 원뿔처럼 굵게 넓어진다 (R-369)
            float width = SkillRules.WaterHitRadius(s.width, fraction) * Mathf.Lerp(.96f, .78f, spread);
            float phase = s.birth * 31f - distance * .15f;
            float release = s.releaseWeight * Mathf.SmoothStep(0f, 1f, (Time.time - s.releasedAt) / .075f);
            width *= 1f - .7f * release;
            float twist = 0f, sheath = 0f;
            switch (ColumnLook)
            {
                case 1: twist = distance * .05f + s.birth * 4f; break;                     // 나선으로 꼬인다
                case 2: width *= 1f + .3f * spread * Mathf.Sin(s.birth * 38f); break;       // 물과 함께 흘러가는 마디
                case 3:
                    if (layer == 1) width *= .42f;                                           // 진한 속심
                    else { width *= 1.2f; sheath = .5f; }                                 // 옅게 부서지는 껍질
                    break;
            }
            Vector3 center = s.origin + s.direction * distance;
            var rotation = Quaternion.LookRotation(s.direction);
            int start = _vertices.Count;
            for (int j = 0; j <= Sides; j++)
            {
                float v = (float)j / Sides;
                float a = 2f * Mathf.PI * v;
                float swell = Mathf.Sin(phase + 2f*a) * .23f + Mathf.Sin(phase*1.63f - 3f*a) * .12f
                    + Mathf.Sin(phase*.59f + a) * .17f;
                if (ColumnLook == 1) swell = swell * .35f + Mathf.Sin(3f * (a - twist)) * .42f;
                Vector3 radial = rotation * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                _vertices.Add(local.MultiplyPoint3x4(center + radial * (width * (1f + spread * swell))));
                _normals.Add(local.MultiplyVector(radial).normalized);
                _uv.Add(new Vector4(phase, v, fraction, Mathf.Max(release, sheath)));
                if (!join || j == 0) continue;
                int b = start + j, p = b - Sides - 1;
                _indices.Add(p-1); _indices.Add(b-1); _indices.Add(b);
                _indices.Add(p-1); _indices.Add(b); _indices.Add(p);
            }
        }

        void OnDestroy() { Destroy(_mesh); Destroy(_material); }
    }
}
