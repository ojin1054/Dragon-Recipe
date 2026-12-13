using DragonRecipe.Care;
using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Skills
{
    /// <summary>
    /// 별미 입가 빛 (R-407): 별미가 걸린 비행 동안 드래곤 입가에 그 원소의 기운이 감돈다 (글 없이 연출로만).
    /// 입자는 세계 좌표에 남아서, 날면 입가에서 뒤로 짧게 흘러 꼬리를 만든다.
    /// - 불: 일렁이는 불꽃 혀와 위로 튀는 불티
    /// - 물: 옅은 물안개와 반짝이는 물방울
    /// - 땅: 흙먼지와 모래 알갱이
    /// - 바람: 옅은 바람 결과 반짝이는 가루
    /// 모든 입자는 SkillRibbon 셰이더(빛나는 것은 가산 섞기)로 그린다. Tick을 부르지 않은 프레임에는 새로 뿜지 않는다.
    /// </summary>
    public sealed class DelicacyGlow : MonoBehaviour
    {
        ParticleSystem _wisp, _mote;
        Light _light;
        FoodTrait _trait = FoodTrait.None;
        float _scale = 1f, _age;
        int _tickFrame = -1;
        bool _emitting;

        public static DelicacyGlow Create() => new GameObject("DelicacyGlow").AddComponent<DelicacyGlow>();

        /// <summary>날고 있는 동안 매 프레임 부른다. mouth = 입 위치, scale = 드래곤 크기</summary>
        public void Tick(Vector3 mouth, Vector3 forward, FoodTrait trait, float scale)
        {
            if (trait != _trait) Build(trait);
            _tickFrame = Time.frameCount;
            _scale = Mathf.Max(.2f, scale);
            _age += Time.deltaTime;
            transform.SetPositionAndRotation(mouth, Quaternion.LookRotation(forward.sqrMagnitude > 1e-4f ? forward : Vector3.forward));
            SetEmitting(true);
            if (_light)
            {
                float flicker = trait == FoodTrait.Fire ? 1f + .22f * Mathf.Sin(_age * 27f) * Mathf.Sin(_age * 13f) : 1f + .1f * Mathf.Sin(_age * 3f);
                _light.range = 3.2f * _scale;
                _light.intensity = 1.1f * flicker;
            }
            Size(_wisp, .55f);
            Size(_mote, .12f);
        }

        void LateUpdate()
        {
            if (_tickFrame != Time.frameCount && _tickFrame != Time.frameCount - 1) SetEmitting(false);
        }

        void SetEmitting(bool on)
        {
            if (on == _emitting) return;
            _emitting = on;
            foreach (var ps in new[] { _wisp, _mote })
            {
                if (!ps) continue;
                if (on) ps.Play(true);
                else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting); // 남은 입자는 스러지게 둔다
            }
            if (_light) _light.enabled = on;
        }

        void Size(ParticleSystem ps, float baseSize)
        {
            if (!ps) return;
            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(baseSize * .7f * _scale, baseSize * 1.3f * _scale);
            var shape = ps.shape;
            shape.radius = .18f * _scale;
        }

        void Build(FoodTrait trait)
        {
            _trait = trait;
            if (_wisp) Destroy(_wisp.gameObject);
            if (_mote) Destroy(_mote.gameObject);
            _emitting = false;
            var c = DragonLook.TraitColor(trait);
            Color core = Color.Lerp(c, Color.white, .55f);
            switch (trait)
            {
                case FoodTrait.Fire:
                    _wisp = System("Flame wisps", 7f, true, false, 34f, .38f, core, c, rise: 1.6f, drift: .8f);
                    _mote = System("Embers", 6f, true, true, 18f, .55f, new Color(1f, .85f, .4f), new Color(1f, .4f, .08f), rise: 3f, drift: 2.2f);
                    break;
                case FoodTrait.Water:
                    _wisp = System("Mist", 7f, false, false, 26f, .5f, new Color(.85f, .95f, 1f, .7f), new Color(c.r, c.g, c.b, .6f), rise: .3f, drift: .6f);
                    _mote = System("Droplets", 6f, true, true, 16f, .45f, Color.white, Color.Lerp(c, Color.white, .3f), rise: -1.5f, drift: 1.6f);
                    break;
                case FoodTrait.Earth:
                    _wisp = System("Dust", 7f, false, false, 24f, .6f, new Color(.78f, .66f, .5f, .65f), new Color(c.r, c.g, c.b, .5f), rise: .5f, drift: .7f);
                    _mote = System("Grit", 6f, false, true, 18f, .5f, new Color(.6f, .5f, .38f), new Color(.42f, .33f, .25f), rise: -2.5f, drift: 1.4f);
                    break;
                default: // 바람
                    _wisp = System("Gusts", 7f, true, false, 22f, .42f, new Color(.85f, 1f, .95f, .55f), new Color(c.r, c.g, c.b, .4f), rise: .2f, drift: 1.8f);
                    _mote = System("Glints", 12f, true, false, 14f, .6f, new Color(1f, 1f, .85f), core, rise: .6f, drift: 2.4f);
                    break;
            }
            if (!_light)
            {
                _light = new GameObject("Light").AddComponent<Light>();
                _light.transform.SetParent(transform, false);
                _light.type = LightType.Point;
                _light.shadows = LightShadows.None;
            }
            _light.color = Color.Lerp(c, Color.white, .25f);
            _light.enabled = false;
        }

        ParticleSystem System(string name, float style, bool glow, bool stretch, float rate, float life,
            Color a, Color b, float rise, float drift)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 96;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // 날면 입가에서 뒤로 흐른다
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .7f, life * 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(drift * .3f, drift);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = -rise / 9.81f;
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .18f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .18f), new GradientAlphaKey(.7f, .6f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var sizes = ps.sizeOverLifetime;
            sizes.enabled = true;
            sizes.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .6f, 1f, stretch ? .4f : 1.4f));
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = glow ? BoltBlast.Glow : SkillFx.RibbonMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = .04f;
                r.lengthScale = 1.4f;
            }
            else r.renderMode = ParticleSystemRenderMode.Billboard;
            var block = new MaterialPropertyBlock();
            block.SetFloat("_BreathStyle", style);
            block.SetFloat("_Strand", Random.Range(0f, 50f));
            r.SetPropertyBlock(block);
            return ps;
        }
    }
}
