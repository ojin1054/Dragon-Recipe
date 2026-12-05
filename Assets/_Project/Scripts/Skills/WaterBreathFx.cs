using UnityEngine;

namespace DragonRecipe.Skills
{
    internal sealed class WaterBreathFx
    {
        const float DropsPerSecond = 760f;
        const float BloomPerSecond = 520f;

        /// <summary>
        /// 시안 고르는 중 (R-369): 0 지금, 1 나팔(원뿔로 고르게 넓어짐), 2 끝에서 터지는 물보라, 3 납작 부채.
        /// 고르면 나머지는 지운다
        /// </summary>
        internal static int Look = 1;
        readonly ParticleSystem _water;
        readonly TorrentSurface _surface;
        float _remainder;
        int _sequence;
        Vector3 _previousOrigin, _previousDirection;
        bool _emitting;
        Color _tint;
        float _castTime;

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
            main.maxParticles = 1024;
            var fade = _water.colorOverLifetime;
            fade.enabled = true;
            var opacity = new Gradient();
            opacity.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.85f, .32f),
                    new GradientAlphaKey(.48f, .76f), new GradientAlphaKey(0f, 1f) });
            fade.color = opacity;
            var emission = _water.emission;
            emission.enabled = false;
            var shape = _water.shape;
            shape.enabled = false;
            // Off-axis spray can clip a rock even while the centre of the jet clears it.
            var collision = _water.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.collidesWith = Physics.DefaultRaycastLayers;
            collision.enableDynamicColliders = true;
            collision.radiusScale = .2f;
            collision.bounce = .12f;
            collision.dampen = .35f;
            collision.lifetimeLoss = .25f;
            var render = go.GetComponent<ParticleSystemRenderer>();
            render.sharedMaterial = SkillFx.RibbonMaterial;
            render.renderMode = ParticleSystemRenderMode.Stretch;
            render.velocityScale = .002f;
            render.lengthScale = 1.1f;
            var style = new MaterialPropertyBlock();
            style.SetFloat("_BreathStyle", 7f);
            render.SetPropertyBlock(style);
        }

        public void Stop()
        {
            if (!_emitting) return;
            _surface.EndCast(_water, _tint);
            _water.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            _emitting = false;
            _remainder = 0f;
            _castTime = 0f;
        }

        public void Emit(Vector3 origin, Vector3 direction, float speed, float range, float fullRange, float width, Color color, float dt)
        {
            if (dt <= 0f) return;
            if (range <= 0f) { Stop(); return; }
            _tint = color;
            _castTime += dt;
            _surface.Feed(origin, direction, speed, range, fullRange, width);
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
                bool flat = Look == 3;
                Vector3 side = Quaternion.LookRotation(forward) * new Vector3(Mathf.Cos(a), Mathf.Sin(a) * (flat ? .22f : 1f), 0f);
                bool mist = (_sequence % 3) == 0;
                float endRadius = Look switch
                {
                    1 => SkillRules.WaterHitRadius(width, 1f),
                    2 => SkillRules.WaterRadius(width, 1f) * .35f,
                    3 => SkillRules.WaterHitRadius(width, 1f) * 1.15f,
                    _ => SkillRules.WaterRadius(width, 1f)
                };
                float spread = Mathf.Sqrt(radius) * endRadius / fullRange;
                Vector3 velocity = speed * (forward + side * spread);
                float variation = Mathf.Repeat(_sequence * .7548777f, 1f);
                Color tint = Color.Lerp(color, Color.white, .15f + .65f * variation);
                tint.a = mist ? .29f : .86f;
                float life = range / speed - age;
                if (life <= 0f) continue;
                var drop = new ParticleSystem.EmitParams {
                    position = Vector3.Lerp(_previousOrigin, origin, fraction) + velocity * age,
                    velocity = velocity, startLifetime = life,
                    startColor = tint,
                    startSize = mist ? Mathf.Lerp(1.1f, 2.2f, variation) * (Look == 1 ? 1.6f : 1f) : Mathf.Lerp(.16f, .63f, variation)
                };
                _water.Emit(drop, 1);
            }
            _remainder = total - count;
            if (Look == 2) Bloom(origin, direction, speed, range, fullRange, width, color, dt);
            _previousOrigin = origin;
            _previousDirection = direction;
        }

        float _bloomRemainder;

        /// <summary>시안 B: 물줄기 뒤쪽 45%에서 물보라가 안개처럼 확 퍼진다</summary>
        void Bloom(Vector3 origin, Vector3 direction, float speed, float range, float fullRange, float width, Color color, float dt)
        {
            float reach = Mathf.Min(range, speed * _castTime);
            float start = fullRange * .42f;
            if (reach <= start) return;
            float total = _bloomRemainder + dt * BloomPerSecond * Mathf.Clamp01((reach - start) / (fullRange * .3f));
            int count = Mathf.FloorToInt(total);
            _bloomRemainder = total - count;
            var frame = Quaternion.LookRotation(direction);
            float endRadius = SkillRules.WaterHitRadius(width, 1f);
            for (int i = 0; i < count; i++)
            {
                _sequence++;
                float u = Mathf.Repeat(_sequence * .618034f, 1f);
                float v = Mathf.Repeat(_sequence * .7548777f, 1f);
                float a = _sequence * 2.39996f;
                float d = Mathf.Lerp(start, reach, Mathf.Sqrt(u));
                float f = d / fullRange;
                Vector3 side = frame * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                float r = Mathf.Sqrt(v) * SkillRules.WaterHitRadius(width, f) * .7f;
                Color tint = Color.Lerp(color, Color.white, .45f + .4f * v);
                tint.a = .4f;
                _water.Emit(new ParticleSystem.EmitParams {
                    position = origin + direction * d + side * r,
                    velocity = direction * (speed * .1f) + side * (endRadius * (.5f + .5f * v)),
                    startLifetime = .5f + .3f * u,
                    startColor = tint,
                    startSize = Mathf.Lerp(5f, 12f, v)
                }, 1);
            }
        }

        public void Splash(Vector3 at, Vector3 normal, Vector3 incoming, float radius, float strength, Color color)
        {
            Vector3 along = Vector3.ProjectOnPlane(incoming, normal);
            Vector3 tangent = along.sqrMagnitude > .001f ? along.normalized :
                Vector3.Cross(normal, Mathf.Abs(normal.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 side = Vector3.Cross(normal, tangent);
            float footprint = Mathf.Clamp(radius * .25f, .12f, .9f);
            for (int i = 0; i < 60; i++)
            {
                float a = (i + _sequence) * 2.39996f;
                Vector3 radial = tangent * Mathf.Cos(a) + side * Mathf.Sin(a);
                bool foam = i % 3 == 0;
                float speed = (foam ? 5f : 11f) + i % 7;
                Vector3 velocity = (radial + .85f * along) * speed * Mathf.Lerp(.55f, 1f, strength);
                velocity += normal * (foam ? .7f : 1.8f + i % 4);
                _water.Emit(new ParticleSystem.EmitParams {
                    position = at + normal * .12f + radial * (footprint * (i % 5) / 5f),
                    velocity = velocity, startLifetime = .24f + .03f * (i % 8),
                    startColor = Color.Lerp(color, Color.white, foam ? .85f : .55f),
                    startSize = foam ? .72f : .15f + .045f * (i % 5)
                }, 1);
            }
        }
    }
}
