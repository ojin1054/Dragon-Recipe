using UnityEngine;
using UnityEngine.Rendering;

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
        }

        public void Hide() => _root.SetActive(false);

        void Configure(SkillSpec spec, SkillBook book)
        {
            _spec = spec;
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
                line.startColor = Color.Lerp(tint, Color.white, 0.43f);
                tint.a = pollen ? 0.24f : 0.65f;
                line.endColor = tint;
                line.widthCurve = ring ? AnimationCurve.Constant(0f, 1f, 1f) :
                    new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(jet ? 0.18f : 0.7f, 1f),
                        new Keyframe(1f, jet ? 0.22f : 0f));
            }
        }

        public void Draw(SkillSpec spec, SkillBook book, Vector3 origin, Vector3 dir, float reach, float time)
        {
            if (_spec != spec) Configure(spec, book);
            if (!_root.activeSelf) _root.SetActive(true);
            if (spec.shape == SkillShape.Ring)
            {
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
            float angle = spec.width * Mathf.Deg2Rad;
            for (int i = 0; i < Strands; i++)
            {
                float phase = 2f * Mathf.PI * i / Strands;
                float spread = i == 0 ? 0.08f : 0.72f;
                for (int j = 0; j < Samples; j++)
                {
                    float t = j / (Samples - 1f);
                    float wave = phase + t * (jet ? 11f : 4f) - time * (pollen ? 2.1f : 7f);
                    float extent = jet ? Mathf.Min(reach * t, spec.width) : reach * t * Mathf.Sin(angle);
                    Vector3 offset = new Vector3(Mathf.Cos(phase) + 0.27f * Mathf.Sin(wave),
                        Mathf.Sin(phase) + 0.27f * Mathf.Cos(wave), 0f) * (extent * spread);
                    float distance = jet ? reach * t : Mathf.Sqrt(Mathf.Max(0f, reach * reach * t * t - offset.sqrMagnitude));
                    _points[j] = origin + basis * (offset + Vector3.forward * distance);
                }
                _lines[i].widthMultiplier = jet ? Mathf.Min(reach, spec.width) * 0.85f :
                    Mathf.Max(0.1f, reach * Mathf.Sin(angle) * (pollen ? 0.95f : 0.72f));
                _lines[i].SetPositions(_points);
            }
        }
    }
}
