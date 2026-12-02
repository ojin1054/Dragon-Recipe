using UnityEngine;
using UnityEngine.Rendering;
using DragonRecipe.Care;

namespace DragonRecipe.Skills
{
    // Reuse the same five ribbons throughout a flight, including successive casts.
    internal sealed class BreathRibbons
    {
        const int Strands = 5;
        const int Samples = 33;
        readonly LineRenderer[] _lines = new LineRenderer[Strands];
        readonly Vector3[] _points = new Vector3[Samples];
        readonly GameObject _root;
        SkillSpec _spec;
        DragonForm _form;
        readonly MaterialPropertyBlock _style = new MaterialPropertyBlock();
        readonly LineRenderer _impact;
        readonly ParticleSystem _spray;
        readonly ParticleSystem.Particle[] _drops = new ParticleSystem.Particle[80];

        public BreathRibbons(Transform owner)
        {
            _root = new GameObject("Breath ribbons");
            _root.transform.SetParent(owner, false);
            for (int i = 0; i < Strands; i++)
            {
                var strand = new GameObject("Strand");
                strand.transform.SetParent(_root.transform, false);
                var line = strand.AddComponent<LineRenderer>();
                line.sharedMaterial = SkillFx.RibbonMaterial;
                line.useWorldSpace = true;
                line.positionCount = Samples;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                _lines[i] = line;
            }
            _impact = new GameObject("Contact flare").AddComponent<LineRenderer>();
            _impact.transform.SetParent(_root.transform, false);
            _impact.sharedMaterial = SkillFx.RibbonMaterial;
            _impact.loop = true;
            _impact.positionCount = Samples;
            _impact.shadowCastingMode = ShadowCastingMode.Off;
            var spray = new GameObject("Breath spray");
            spray.transform.SetParent(_root.transform, false);
            _spray = spray.AddComponent<ParticleSystem>();
            _spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _spray.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = _drops.Length;
            main.playOnAwake = false;
            var emission = _spray.emission;
            emission.enabled = false;
            var renderer = _spray.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SkillFx.RibbonMaterial;
            _style.SetFloat("_BreathStyle", 6);
            renderer.SetPropertyBlock(_style);
        }

        public void Hide() => _root.SetActive(false);

        void Configure(SkillSpec spec, SkillBook book, DragonForm form)
        {
            _spec = spec;
            _form = form;
            bool ring = spec.shape == SkillShape.Ring;
            bool jet = spec.shape == SkillShape.Line;
            bool pollen = spec.id == book.pollenMist.id;
            for (int i = 0; i < Strands; i++)
            {
                var line = _lines[i];
                line.enabled = !ring || i < 2;
                line.loop = ring;
                Color tint = spec.id == book.rainbowBreath.id
                    ? Color.HSVToRGB(i / (float)Strands, 0.76f, 1f) : spec.color;
                if (form == DragonForm.Radiant) tint = Color.Lerp(new Color(1f,.54f,.08f), Color.white, i * .16f);
                if (form == DragonForm.Umbra) tint = Color.Lerp(new Color(.24f,.05f,.44f), new Color(.83f,.46f,1f), i * .2f);
                if (spec.id == book.fireBreath.id) tint = i == 0 ? new Color(1f,.91f,.32f) : Color.Lerp(new Color(1f,.15f,.025f), spec.color, i * .2f);
                _style.SetFloat("_BreathStyle", ring ? 4 : jet ? 2 : pollen ? 3 : spec.id == book.fireBreath.id ? 1 : 5);
                _style.SetFloat("_Strand", i);
                line.SetPropertyBlock(_style);
                line.startColor = Color.Lerp(tint, Color.white, 0.43f);
                tint.a = pollen ? 0.24f : 0.65f;
                line.endColor = tint;
                line.widthCurve = ring ? AnimationCurve.Constant(0f, 1f, 1f) :
                    new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(jet ? 0.18f : 0.7f, 1f),
                        new Keyframe(1f, jet ? 0.22f : 0f));
            }
            _impact.startColor = _impact.endColor = _lines[0].startColor;
        }

        void DrawSpray(SkillSpec spec, SkillBook book, Vector3 origin, Quaternion basis,
            float reach, float time, Vector3 normal)
        {
            bool fire = spec.id == book.fireBreath.id;
            bool water = spec.shape == SkillShape.Line;
            bool pollen = spec.id == book.pollenMist.id;
            float spread = water ? spec.width : reach * Mathf.Sin(spec.width * Mathf.Deg2Rad);
            for (int i = 0; i < _drops.Length; i++)
            {
                // Evenly spaced emission phases and a golden-angle disk avoid random flicker.
                float t = Mathf.Repeat(i * .618034f + time * (pollen ? .34f : .92f), 1f);
                float a = i * 2.39996f + t * (water ? 2f : .7f);
                Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                float scatter = .18f + Mathf.Repeat(i * .41421f, 1f) * .76f;
                Vector3 p = origin + basis * (Vector3.forward * (t * reach) + radial * (t * spread * scatter));
                if (normal.sqrMagnitude > .5f && i % 3 == 0)
                    p = origin + basis * Vector3.forward * reach + Quaternion.FromToRotation(Vector3.forward, normal)
                        * (radial * (t * spread * .52f) + Vector3.forward * (spread * .32f * Mathf.Sin(t * Mathf.PI)));
                var tint = _lines[i % Strands].startColor;
                if (fire) tint = Color.Lerp(new Color(1f,.29f,.025f), new Color(1f,.94f,.42f), scatter);
                tint.a = Mathf.Sin(t * Mathf.PI) * (pollen ? .64f : .9f);
                _drops[i].position = p;
                _drops[i].startColor = tint;
                _drops[i].startSize = (.12f + scatter * .34f) * Mathf.Clamp(reach / 16f, .1f, 1.6f);
                _drops[i].startLifetime = _drops[i].remainingLifetime = 1f;
            }
            _spray.SetParticles(_drops, _drops.Length);
        }

        public void Draw(SkillSpec spec, SkillBook book, Vector3 origin, Vector3 dir, float reach, float time,
            DragonForm form, Vector3 contactNormal)
        {
            if (_spec != spec || _form != form) Configure(spec, book, form);
            if (!_root.activeSelf) _root.SetActive(true);
            _impact.enabled = contactNormal.sqrMagnitude > .5f;
            if (_impact.enabled)
            {
                var plane = Quaternion.FromToRotation(Vector3.forward, contactNormal);
                float pulse = Mathf.Repeat(time * 3f, 1f);
                float radius = Mathf.Clamp(reach * .08f, .15f, 2.5f) * (.4f + pulse);
                for (int j = 0; j < Samples; j++)
                {
                    float a = j * (2f * Mathf.PI / Samples);
                    _points[j] = origin + dir * reach + contactNormal * .08f
                        + plane * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                }
                _impact.widthMultiplier = radius * (.7f - .55f * pulse);
                _impact.SetPositions(_points);
            }
            if (spec.shape == SkillShape.Ring)
            {
                _spray.Clear();
                for (int i = 0; i < 2; i++)
                {
                    float phase = Mathf.Repeat(time / 0.42f + i * 0.5f, 1f);
                    float radius = reach * phase;
                    for (int j = 0; j < Samples; j++)
                    {
                        float a = 2f * Mathf.PI * j / Samples;
                        _points[j] = origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                    }
                    _lines[i].widthMultiplier = 1.35f * (1f - phase * phase);
                    _lines[i].SetPositions(_points);
                }
                return;
            }

            Quaternion basis = Quaternion.LookRotation(dir);
            bool jet = spec.shape == SkillShape.Line;
            bool pollen = spec.id == book.pollenMist.id;
            bool fire = spec.id == book.fireBreath.id;
            DrawSpray(spec, book, origin, basis, reach, time, contactNormal);
            float angle = spec.width * Mathf.Deg2Rad;
            for (int i = 0; i < Strands; i++)
            {
                float phase = 2f * Mathf.PI * i / Strands;
                float spread = i == 0 ? 0.025f : fire ? .33f : jet ? .40f : .66f;
                for (int j = 0; j < Samples; j++)
                {
                    float t = j / (Samples - 1f);
                    float wave = phase + t * (jet ? 11f : 4f) - time * (pollen ? 2.1f : 7f);
                    float extent = jet ? Mathf.Min(reach * t, spec.width) : reach * t * Mathf.Sin(angle);
                    float twist = phase + t * (jet ? 7f : pollen ? 1.3f : 3.4f) - time * (pollen ? .4f : 1.8f);
                    Vector3 offset = new Vector3(Mathf.Cos(twist) + 0.27f * Mathf.Sin(wave),
                        Mathf.Sin(twist) + 0.27f * Mathf.Cos(wave), 0f) * (extent * spread);
                    float distance = jet ? reach * t : Mathf.Sqrt(Mathf.Max(0f, reach * reach * t * t - offset.sqrMagnitude));
                    _points[j] = origin + basis * (offset + Vector3.forward * distance);
                }
                _lines[i].widthMultiplier = jet ? Mathf.Min(reach, spec.width) * (i == 0 ? .95f : .35f) :
                    Mathf.Max(0.1f, reach * Mathf.Sin(angle) * (pollen ? .60f : fire ? .47f : .36f));
                _lines[i].SetPositions(_points);
            }
        }
    }
}
