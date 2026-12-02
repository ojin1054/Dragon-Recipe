using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Skills
{
    /// <summary>
    /// 날아가는 구체가 잘 보이게: 둘레의 빛무리, 지나간 자리에 남는 반짝이, 주변을 비추는 빛.
    /// 뒤에서 따라가는 카메라에서 구체가 멀어져도 빛무리가 화면에서 일정 크기 아래로 줄지 않는다.
    /// </summary>
    internal sealed class BoltGlow : MonoBehaviour
    {
        /// <summary>빛무리가 화면에서 차지하는 최소 크기 (카메라 거리에 곱하는 값, 약 4.6도)</summary>
        const float MinAngular = .08f;
        const float HaloSize = 4.2f; // 볼트 지름 배수

        Transform _halo;
        Light _light;
        float _diameter, _peak, _seed;

        public static void Attach(GameObject bolt, SkillSpec spec, Color color)
        {
            var glow = bolt.AddComponent<BoltGlow>();
            glow._diameter = spec.BoltDiameter;
            glow._seed = Random.value * 10f;
            glow.Build(color);
        }

        void Build(Color color)
        {
            Color tint = Color.Lerp(color, Color.white, .3f);
            // 빛무리: 볼트에 붙어 다니는 큰 빛 한 장 + 하얗게 달아오른 작은 속
            _halo = new GameObject("Halo").transform;
            _halo.SetParent(transform, false);
            var halo = Particles(_halo, "Halo glow", false);
            Emit(halo, HaloSize, WithAlpha(tint, .85f));
            Emit(halo, HaloSize * .45f, WithAlpha(Color.Lerp(tint, Color.white, .6f), 1f));

            // 지나간 자리에 남는 반짝이 (세계 공간에 남는다)
            var sparkGo = new GameObject("Glints");
            sparkGo.transform.SetParent(transform, false);
            var sparks = Particles(sparkGo.transform, "Glints", true);
            var main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .5f);
            main.startSize = new ParticleSystem.MinMaxCurve(.25f, .5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(tint, Color.Lerp(tint, Color.white, .7f));
            var emission = sparks.emission;
            emission.enabled = true;
            emission.rateOverDistance = 3.5f / Mathf.Max(.2f, _diameter);
            var shape = sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .35f;
            var sizes = sparks.sizeOverLifetime;
            sizes.enabled = true;
            sizes.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            sparks.Play();

            // 지나가는 땅·물·드래곤을 비추는 빛
            var lightGo = new GameObject("Bolt light");
            lightGo.transform.SetParent(transform, false);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = tint;
            _light.range = _diameter * 9f;
            _peak = 2.6f;
            _light.intensity = _peak;
            _light.shadows = LightShadows.None;
        }

        static Material _onTop;

        /// <summary>
        /// 빛나는 가산 섞기 + 깊이 무시: 뒤에서 따라가는 카메라에서는 구체가 드래곤 머리·몸과 같은 선 위로 날아가
        /// 몸에 가려진다. 빛무리와 반짝이만은 무엇에도 가려지지 않게 맨 위에 그린다
        /// </summary>
        static Material OnTop
        {
            get
            {
                if (_onTop) return _onTop;
                _onTop = new Material(BoltBlast.Glow) { name = "Bolt glow (on top)" };
                _onTop.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
                return _onTop;
            }
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        static ParticleSystem Particles(Transform parent, string name, bool world)
        {
            var go = parent.gameObject;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = world;
            main.playOnAwake = false;
            main.maxParticles = world ? 96 : 4;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            if (world)
            {
                var fade = ps.colorOverLifetime;
                fade.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                fade.color = g;
            }
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = OnTop;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = world ? 0f : -10f; // 빛무리는 연기 등 다른 투명 효과보다 앞에
            var block = new MaterialPropertyBlock();
            block.SetFloat("_BreathStyle", 12f);
            r.SetPropertyBlock(block);
            go.name = name;
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps, float size, Color c) =>
            ps.Emit(new ParticleSystem.EmitParams { position = Vector3.zero, velocity = Vector3.zero, startSize = size, startLifetime = 9999f, startColor = c }, 1);

        void LateUpdate()
        {
            if (!_halo) return;
            float t = GamePause.IsPaused ? 0f : Time.time;
            float flicker = 1f + .07f * Mathf.Sin(t * 31f + _seed) + .04f * Mathf.Sin(t * 13f + _seed * 2f);
            float scale = 1f;
            var cam = Camera.main;
            if (cam)
            {
                float dist = Vector3.Distance(cam.transform.position, transform.position);
                scale = Mathf.Max(1f, dist * MinAngular / (HaloSize * _diameter));
            }
            _halo.localScale = Vector3.one * (scale * flicker);
            if (_light) _light.intensity = _peak * flicker;
        }
    }
}
