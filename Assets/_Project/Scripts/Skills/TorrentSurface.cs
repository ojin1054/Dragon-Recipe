using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonRecipe.Skills
{
    // Cross-sections travel in world space with the water that left the mouth.
    /// <summary>
    /// 브레스 기둥: 입에서 나간 단면이 세계 좌표로 날아가며 이어진 관을 그린다. 진한 속심과 옅은 껍질 두 겹 (R-373).
    /// 속성(R-376)마다 굵기·결이 다르고, 셰이더(TorrentWater)가 물·불·바람·흙먼지로 칠한다
    /// </summary>
    internal sealed class TorrentSurface : MonoBehaviour
    {
        const int Sides = 14;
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
        readonly List<Vector2> _layer = new List<Vector2>(2048); // x 0 속심 · 1 껍질, y 입에서 나간 거리
        readonly List<int> _indices = new List<int>(12288);
        Mesh _mesh;
        Material _material;
        Section _mouth;
        float _nextSample;
        int _cast;
        bool _feeding;
        BreathElement _element;

        public BreathElement Element
        {
            get => _element;
            set
            {
                _element = value;
                if (_material) _material.SetFloat("_Element", (float)value);
            }
        }

        void Awake()
        {
            _mesh = new Mesh { name = "Flowing water surface" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            _material = new Material(Resources.Load<Shader>("Shaders/TorrentWater"));
            _material.SetFloat("_Element", (float)_element);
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
            _vertices.Clear(); _normals.Clear(); _uv.Clear(); _layer.Clear(); _indices.Clear();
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
            // 진한 속심과 그것을 감싸는 옅은 물보라 껍질, 두 겹을 그린다 (R-373)
            AddTube(now, worldToLocal, false);
            AddTube(now, worldToLocal, true);

            _mesh.Clear();
            _mesh.SetVertices(_vertices); _mesh.SetNormals(_normals); _mesh.SetUVs(0, _uv); _mesh.SetUVs(1, _layer);
            _mesh.SetTriangles(_indices, 0);
        }

        void AddTube(float now, Matrix4x4 local, bool sheath)
        {
            int lastCast = -1;
            for (int i = 0; i < _sections.Count; i++)
            {
                var s = _sections[i];
                float distance = (now - s.birth) * s.speed;
                bool contiguous = i > 0 && s.birth - _sections[i - 1].birth < SampleInterval * 1.5f;
                AddRing(s, distance, local, lastCast == s.cast && contiguous, sheath);
                lastCast = s.cast;
            }
            if (_feeding && now == _mouth.birth)
                AddRing(_mouth, 0f, local, lastCast == _mouth.cast, sheath);
        }

        /// <param name="sheath">false 진한 속심, true 옅게 부서지는 바깥 껍질</param>
        void AddRing(Section s, float distance, Matrix4x4 local, bool join, bool sheath)
        {
            float spread = 1f - Mathf.Exp(-distance * .09f);
            float fraction = Mathf.Clamp01(distance / s.fullRange);
            // 나팔: 판정 반경을 따라 원뿔처럼 굵게 넓어진다 (R-369)
            float width = SkillRules.WaterHitRadius(s.width, fraction) * Mathf.Lerp(.96f, .78f, spread);
            float phase = s.birth * 31f - distance * .15f;
            float release = s.releaseWeight * Mathf.SmoothStep(0f, 1f, (Time.time - s.releasedAt) / .075f);
            width *= 1f - .7f * release;
            // 속성마다 속심·껍질 굵기, 껍질이 부서지는 정도, 겉면이 너울거리는 세기, 나선으로 감기는 정도
            float core, shell, breakup, wobble = 1f, twist = 0f;
            switch (_element)
            {
                case BreathElement.Fire: core = .4f; shell = 1.05f; breakup = .3f; wobble = 1.7f; break;      // 날름거리는 불길
                case BreathElement.Wind:                                                                          // 서로 반대로 감기는 두 겹
                    core = .5f; shell = 1.12f; breakup = .2f; wobble = .5f;
                    twist = (sheath ? 1f : -1.4f) * (distance * .06f + s.birth * 5f);
                    break;
                case BreathElement.Ice: core = .36f; shell = 1.12f; breakup = .35f; wobble = .7f; break;     // 냉기 줄기를 감싼 서리 안개
                default: core = .42f; shell = 1.2f; breakup = .5f; break;
            }
            width *= sheath ? shell : core;
            if (!sheath) breakup = 0f;
            Vector3 center = s.origin + s.direction * distance;
            var rotation = Quaternion.LookRotation(s.direction);
            int start = _vertices.Count;
            for (int j = 0; j <= Sides; j++)
            {
                float v = (float)j / Sides;
                float a = 2f * Mathf.PI * v;
                float swell = (Mathf.Sin(phase + 2f*a) * .23f + Mathf.Sin(phase*1.63f - 3f*a) * .12f
                    + Mathf.Sin(phase*.59f + a) * .17f) * wobble;
                if (twist != 0f) swell += Mathf.Sin(3f * (a - twist)) * .22f; // 세 갈래 나선 골
                Vector3 radial = rotation * new Vector3(Mathf.Cos(a + twist * .15f), Mathf.Sin(a + twist * .15f), 0f);
                _vertices.Add(local.MultiplyPoint3x4(center + radial * (width * (1f + spread * swell))));
                _normals.Add(local.MultiplyVector(radial).normalized);
                _uv.Add(new Vector4(phase, v, fraction, Mathf.Max(release, breakup)));
                _layer.Add(new Vector2(sheath ? 1f : 0f, distance));
                if (!join || j == 0) continue;
                int b = start + j, p = b - Sides - 1;
                _indices.Add(p-1); _indices.Add(b-1); _indices.Add(b);
                _indices.Add(p-1); _indices.Add(b); _indices.Add(p);
            }
        }

        void OnDestroy() { Destroy(_mesh); Destroy(_material); }
    }
}
