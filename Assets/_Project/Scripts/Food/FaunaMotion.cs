using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Food
{
    public enum FaunaGait { Walk, Biped, Hop, Crab, Fish, Eel }

    // Poses are baked once per species. All individuals keep one renderer and share
    // immutable meshes, including their shadows, tint and faceted normals.
    public sealed class FaunaMotion : MonoBehaviour
    {
        public FaunaGait gait;
        public Mesh rest;
        public Mesh[] poses;

        MeshFilter _filter;
        MeshRenderer _surface;
        Vector3 _last;
        float _sampleAt, _lastTime, _phase;
        int _shown = -1;

        static int _budgetFrame = -1;
        static float _meanFrame, _scale;
        static bool _busy, _low;
        static Camera _camera;
        static readonly Plane[] Frustum = new Plane[6];

        void OnEnable()
        {
            _filter = GetComponent<MeshFilter>();
            _surface = GetComponent<MeshRenderer>();
            _last = transform.position;
            _lastTime = Time.time;
            _phase = Mathf.Repeat(GetInstanceID() * .618034f, 1f);
            _sampleAt = _lastTime + _phase * .09f;
            _shown = -1;
            if (rest) _filter.sharedMesh = rest;
        }

        static void ReadBudget()
        {
            if (_budgetFrame == Time.frameCount) return;
            _budgetFrame = Time.frameCount;
            _camera = Camera.main;
            if (_camera) GeometryUtility.CalculateFrustumPlanes(_camera, Frustum);
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            _meanFrame = Mathf.Lerp(_meanFrame, dt, 1f - Mathf.Exp(-dt * 2f));
            int quality = GameOptions.Quality;
            float target = Application.targetFrameRate > 0 ? 1f / Application.targetFrameRate : 1f / 60f;
            if (_meanFrame > target * 1.28f) _busy = true;
            else if (_meanFrame < target * 1.12f) _busy = false;
            _low = quality == GameOptions.QualityLow;
            _scale = quality == GameOptions.QualityLow ? .68f : quality == GameOptions.QualityHigh ? 1.2f : 1f;
            if (_busy) _scale *= .72f;
        }

        void LateUpdate()
        {
            float now = Time.time;
            if (now < _sampleAt || Time.deltaTime <= 0f || GamePause.IsPaused) return;
            ReadBudget();
            var position = transform.position;
            float elapsed = Mathf.Max(.001f, now - _lastTime);
            Vector3 travel = position - _last;
            travel.y = 0;
            _last = position;
            _lastTime = now;
            var range = _camera ? Vector3.SqrMagnitude(position - _camera.transform.position) : float.MaxValue;
            float far = 95f * _scale;
            int pose = -1;
            if (_camera && range < far * far && GeometryUtility.TestPlanesAABB(Frustum, _surface.bounds))
            {
                float near = 24f * _scale;
                float hz = range < near * near ? 48f : 14f;
                if (_busy || _low) hz *= .65f;
                _sampleAt = now + 1f / hz;
                float distance = travel.magnitude;
                // Ignore placement, respawn and large teleports.
                if (distance > .012f * elapsed && distance < 35f * elapsed)
                {
                    float length = Mathf.Max(.12f, Mathf.Abs(transform.lossyScale.z) * rest.bounds.size.z);
                    if (gait == FaunaGait.Biped) length = Mathf.Max(.12f, Mathf.Abs(transform.lossyScale.y) * rest.bounds.size.y);
                    float cycles = Mathf.Min(distance / Mathf.Max(.14f, length * .72f), 3.6f * elapsed);
                    _phase = Mathf.Repeat(_phase + cycles, 1f);
                    pose = Mathf.Min(poses.Length - 1, (int)(_phase * poses.Length));
                }
            }
            else _sampleAt = now + .24f + _phase * .09f;
            if (pose == _shown) return;
            _shown = pose;
            _filter.sharedMesh = pose < 0 ? rest : poses[pose];
        }

    }
}
