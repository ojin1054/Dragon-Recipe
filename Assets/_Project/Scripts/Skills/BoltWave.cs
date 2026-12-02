using DragonRecipe.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonRecipe.Skills
{
    public enum MuzzleStyle { DoublePulse, Vortex, Crown }

    internal sealed class BoltWave : MonoBehaviour
    {
        LineRenderer[] _bands;
        MuzzleStyle _style;
        Color _color;
        float _age, _size;

        public void Init(float size, Color color, MuzzleStyle style)
        {
            _size = size;
            _color = color;
            _style = style;
            int count = style == MuzzleStyle.Crown ? 9 : 3;
            _bands = new LineRenderer[count];
            for (int i = 0; i < count; i++)
            {
                var band = new GameObject("Wave band").AddComponent<LineRenderer>();
                band.transform.SetParent(transform, false);
                band.sharedMaterial = SkillFx.RibbonMaterial;
                band.useWorldSpace = false;
                band.shadowCastingMode = ShadowCastingMode.Off;
                bool loop = style == MuzzleStyle.DoublePulse || (style == MuzzleStyle.Crown && i == 0);
                band.loop = loop;
                band.alignment = loop ? LineAlignment.TransformZ : LineAlignment.View;
                band.positionCount = loop ? 48 : 30;
                for (int j = 0; j < band.positionCount; j++)
                {
                    float u = (float)j / (loop ? band.positionCount : band.positionCount - 1);
                    float a = 2f * Mathf.PI * u;
                    float radius = 1f, z = 0f;
                    if (style == MuzzleStyle.Vortex)
                    {
                        a = a * .79f + i * 2f * Mathf.PI / count;
                        radius = .28f + .85f * u;
                        z = 1.25f * (1f - u);
                    }
                    else if (style == MuzzleStyle.Crown && i > 0)
                    {
                        a = (i - 1) * Mathf.PI / 4f + .18f * u;
                        radius = .27f + 1.28f * u;
                        z = 1.35f * u * u;
                    }
                    else if (style == MuzzleStyle.DoublePulse)
                    {
                        radius = 1f - .22f * i;
                        z = .42f * i;
                    }
                    band.SetPosition(j, new Vector3(radius*Mathf.Cos(a), radius*Mathf.Sin(a), z));
                }
                if (!loop) band.widthCurve = new AnimationCurve(new Keyframe(0,.08f),new Keyframe(.36f,1f),new Keyframe(1,0));
                _bands[i] = band;
            }
            Draw(0);
        }

        void Update()
        {
            if (GamePause.IsPaused) return;
            _age += Time.deltaTime;
            float t = _age / .32f;
            if (t >= 1f) { Destroy(gameObject); return; }
            Draw(t);
        }

        void Draw(float t)
        {
            float remaining = 1f - t;
            float scale = _size * (.32f + 2.4f * (1f - remaining * remaining));
            transform.localScale = Vector3.one * scale;
            for (int i = 0; i < _bands.Length; i++)
            {
                var band = _bands[i];
                float width = _style == MuzzleStyle.DoublePulse && i == 1 ? .09f : .28f;
                band.widthMultiplier = _size * width * (.3f + .7f * remaining);
                if (_style == MuzzleStyle.Vortex)
                    band.transform.localRotation = Quaternion.AngleAxis(100f * t, Vector3.forward);
                Color tint = Color.Lerp(_color, Color.white, i == 0 ? .82f : .22f);
                tint.a = 1f - Mathf.SmoothStep(0f,1f,t);
                band.startColor = band.endColor = tint;
            }
        }
    }
}
