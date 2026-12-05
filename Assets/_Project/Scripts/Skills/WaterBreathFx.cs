using UnityEngine;

namespace DragonRecipe.Skills
{
    internal sealed class WaterBreathFx
    {
        const float DropsPerSecond = 760f;

        /// <summary>
        /// 맞는 곳 이펙트 시안 고르는 중 (R-370): 0 지금, 1 물기둥이 솟음, 2 물결 고리가 퍼짐, 3 물보라 폭발.
        /// 고르면 나머지는 지운다
        /// </summary>
        internal static int HitLook = 1;
        readonly ParticleSystem _water;
        readonly TorrentSurface _surface;
        float _remainder;
        int _sequence;
        Vector3 _previousOrigin, _previousDirection;
        bool _emitting;
        Color _tint;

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
            main.maxParticles = 2048;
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
        }

        public void Emit(Vector3 origin, Vector3 direction, float speed, float range, float fullRange, float width, Color color, float dt)
        {
            if (dt <= 0f) return;
            if (range <= 0f) { Stop(); return; }
            _tint = color;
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
                Vector3 side = Quaternion.LookRotation(forward) * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                bool mist = (_sequence % 3) == 0;
                // 나팔처럼 끝으로 갈수록 판정 반경(WaterHitRadius)까지 퍼진다 (R-369)
                float spread = Mathf.Sqrt(radius) * SkillRules.WaterHitRadius(width, 1f) / fullRange;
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
                    startSize = mist ? Mathf.Lerp(1.1f, 2.2f, variation) * 1.6f : Mathf.Lerp(.16f, .63f, variation)
                };
                _water.Emit(drop, 1);
            }
            _remainder = total - count;
            _previousOrigin = origin;
            _previousDirection = direction;
        }

        /// <summary>물줄기가 닿은 자리 (<paramref name="radius"/>: 그 자리 판정 반경)</summary>
        public void Splash(Vector3 at, Vector3 normal, Vector3 incoming, float radius, float strength, Color color)
        {
            if (HitLook != 0) { SplashDraft(at, normal, incoming, radius, strength, color); return; }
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

        void SplashDraft(Vector3 at, Vector3 normal, Vector3 incoming, float radius, float strength, Color color)
        {
            Vector3 along = Vector3.ProjectOnPlane(incoming, normal);
            Vector3 tangent = along.sqrMagnitude > .001f ? along.normalized :
                Vector3.Cross(normal, Mathf.Abs(normal.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 side = Vector3.Cross(normal, tangent);
            float power = Mathf.Lerp(.6f, 1f, strength);
            Color foamTint = Color.Lerp(color, Color.white, .8f);
            Color dropTint = Color.Lerp(color, Color.white, .45f);
            for (int i = 0; i < 90; i++)
            {
                _sequence++;
                float a = _sequence * 2.39996f;
                float u = Mathf.Repeat(_sequence * .618034f, 1f);
                float v = Mathf.Repeat(_sequence * .7548777f, 1f);
                Vector3 radial = tangent * Mathf.Cos(a) + side * Mathf.Sin(a);
                bool mist = i % 4 == 0;
                var p = new ParticleSystem.EmitParams();
                switch (HitLook)
                {
                    case 1: // 물기둥: 닿은 자리에서 물이 위로 솟고 둘레에 거품이 깔린다
                        if (mist)
                        {
                            p.position = at + normal * 1f + radial * (radius * .45f * Mathf.Sqrt(u));
                            p.velocity = radial * (radius * .15f) + normal * 2f;
                            p.startLifetime = .6f + .25f * u;
                            p.startSize = Mathf.Lerp(4f, 8f, v);
                            p.startColor = new Color(foamTint.r, foamTint.g, foamTint.b, .45f);
                        }
                        else
                        {
                            p.position = at + normal * .5f + radial * (radius * .2f * Mathf.Sqrt(u));
                            p.velocity = (normal * (radius * (1.6f + 1f * v)) + radial * (radius * .15f * u) + along * 4f) * power;
                            p.startLifetime = .5f + .3f * u;
                            p.startSize = Mathf.Lerp(.5f, 1.6f, v);
                            p.startColor = Color.Lerp(dropTint, Color.white, u * .4f);
                        }
                        break;
                    case 2: // 물결 고리: 판정 반경만큼 둥근 물결이 땅을 쓸며 퍼진다
                        if (mist)
                        {
                            p.position = at + normal * 1.2f + radial * (radius * .8f * Mathf.Sqrt(u));
                            p.velocity = radial * 3f + normal * 1f;
                            p.startLifetime = .5f + .2f * u;
                            p.startSize = Mathf.Lerp(4f, 7f, v);
                            p.startColor = new Color(foamTint.r, foamTint.g, foamTint.b, .3f);
                        }
                        else
                        {
                            p.position = at + normal * 1f + radial * (radius * .12f);
                            p.velocity = radial * (radius * (1.8f + .25f * v)) * power + normal * (1f + 2f * u);
                            p.startLifetime = .42f + .08f * u;
                            p.startSize = Mathf.Lerp(1f, 2f, v);
                            p.startColor = foamTint;
                        }
                        break;
                    default: // 물보라 폭발: 반구로 물방울과 안개가 크게 터진다
                        float up = Mathf.Lerp(.25f, 1.2f, u);
                        Vector3 burst = (radial + normal * up + along * .5f).normalized;
                        if (mist)
                        {
                            p.position = at + normal * .5f + burst * 1.5f;
                            p.velocity = burst * (radius * (.6f + .4f * v)) * power;
                            p.startLifetime = .6f + .25f * u;
                            p.startSize = Mathf.Lerp(7f, 14f, v);
                            p.startColor = new Color(foamTint.r, foamTint.g, foamTint.b, .6f);
                        }
                        else
                        {
                            p.position = at + normal * .8f;
                            p.velocity = burst * (radius * (1.6f + 1f * v)) * power;
                            p.startLifetime = .45f + .25f * u;
                            p.startSize = Mathf.Lerp(.5f, 1.4f, v);
                            p.startColor = Color.Lerp(dropTint, Color.white, u * .4f);
                        }
                        break;
                }
                _water.Emit(p, 1);
            }
        }
    }
}
