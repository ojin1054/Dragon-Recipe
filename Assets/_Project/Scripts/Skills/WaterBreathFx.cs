using UnityEngine;

namespace DragonRecipe.Skills
{
    internal sealed class WaterBreathFx
    {
        const float DropsPerSecond = 170f;
        readonly ParticleSystem _water;
        readonly TorrentSurface _surface;
        float _remainder;
        int _sequence;
        Vector3 _previousOrigin, _previousDirection;
        bool _emitting;

        public WaterBreathFx(Transform owner)
        {
            var go = new GameObject("Water breath");
            go.transform.SetParent(owner, false);
            var skin = new GameObject("Torrent surface");
            skin.transform.SetParent(go.transform, false);
            _surface = skin.AddComponent<TorrentSurface>();
            _water = go.AddComponent<ParticleSystem>();
            _water.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _water.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.playOnAwake = false;
            main.maxParticles = 768;
            var emission = _water.emission;
            emission.enabled = false;
            var shape = _water.shape;
            shape.enabled = false;
            var render = go.GetComponent<ParticleSystemRenderer>();
            render.sharedMaterial = SkillFx.RibbonMaterial;
            render.renderMode = ParticleSystemRenderMode.Stretch;
            render.velocityScale = .002f;
            render.lengthScale = 1.1f;
            var style = new MaterialPropertyBlock();
            style.SetFloat("_BreathStyle", 6f);
            render.SetPropertyBlock(style);
        }

        public void Stop()
        {
            if (!_emitting) return;
            _surface.EndCast();
            _water.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            _emitting = false;
            _remainder = 0f;
        }

        public void Emit(Vector3 origin, Vector3 direction, float speed, float range, float width, Color color, float dt)
        {
            if (dt <= 0f) return;
            if (range <= 0f) { Stop(); return; }
            _surface.Feed(origin, direction, speed, range, width);
            if (!_emitting)
            {
                _water.Play(false);
                _previousOrigin = origin;
                _previousDirection = direction;
                _emitting = true;
            }
            float total = _remainder + dt * DropsPerSecond;
            int count = Mathf.FloorToInt(total);
            for (int i = 0; i < count; i++)
            {
                float age = (total - i - 1f) / DropsPerSecond;
                float fraction = Mathf.Clamp01(1f - age / dt);
                float a = _sequence * 2.39996f;
                float radius = Mathf.Repeat(_sequence++ * .618034f, 1f);
                Vector3 forward = Vector3.Slerp(_previousDirection, direction, fraction);
                Vector3 side = Quaternion.LookRotation(forward) * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 velocity = speed * (forward + side * (width / range * (.72f + .56f * radius)));
                float life = range / speed - age;
                if (life <= 0f) continue;
                var drop = new ParticleSystem.EmitParams {
                    position = Vector3.Lerp(_previousOrigin, origin, fraction) + velocity * age,
                    velocity = velocity, startLifetime = life,
                    startColor = Color.Lerp(color, Color.white, radius * .75f),
                    startSize = Mathf.Lerp(.34f, .09f, radius)
                };
                _water.Emit(drop, 1);
            }
            _remainder = total - count;
            _previousOrigin = origin;
            _previousDirection = direction;
        }

        public void Splash(Vector3 at, Vector3 direction, Color color)
        {
            Quaternion basis = Quaternion.LookRotation(direction);
            for (int i = 0; i < 30; i++)
            {
                float a = i * 2.39996f;
                var velocity = basis * new Vector3(Mathf.Cos(a), Mathf.Sin(a), -.45f) * (5f + i % 7);
                _water.Emit(new ParticleSystem.EmitParams {
                    position = at, velocity = velocity, startLifetime = .18f + .01f * i,
                    startColor = Color.Lerp(color, Color.white, .8f), startSize = .16f + .055f * (i % 5)
                }, 1);
            }
        }
    }
}
