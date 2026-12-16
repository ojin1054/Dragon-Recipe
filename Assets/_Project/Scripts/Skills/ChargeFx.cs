using UnityEngine;

namespace DragonRecipe.Skills
{
    /// <summary>
    /// 볼트 모으기 연출 (R-368). 모으는 동안 입 앞(쏠 구체의 가운데)에 속성마다 다른 기운이 모여든다.
    /// 예전의 회색 공 퍼프 대신, 모든 입자를 SkillRibbon 셰이더로 그린다 (빛나는 것은 가산 섞기).
    /// - 불: 불꽃 혀가 소용돌이치며 빨려 들고, 불티가 꼬리를 끌며 모인다. 가운데는 하얗게 달아오르는 불씨.
    /// - 물: 물방울이 빨려 들고, 물결 고리가 바깥에서 안으로 좁혀 든다. 가운데는 맑은 물빛 덩어리.
    /// - 바위: 각진 돌 조각이 둘레를 돌며 점점 조여 들어 뭉치고, 흙먼지가 빨려 든다. 가운데는 데워진 듯 은은한 빛.
    /// - 씨앗: 잎이 빙글 돌며 소용돌이쳐 들고, 꽃가루가 반짝인다. 가운데는 연둣빛 덩어리.
    /// 모일수록 덩어리가 쏠 구체 크기에 가까워지고 빨려 드는 양이 늘며, 다 모이면 충격 고리가 한 번 퍼지고 가운데가 빠르게 고동친다.
    /// 한 프레임이라도 <see cref="Tick"/>을 부르지 않으면 (쐈거나 그만둠) 바로 사라진다.
    /// </summary>
    public sealed class ChargeFx : MonoBehaviour
    {
        const int RockCount = 14;

        BoltElement _element;
        bool _built, _visible, _wasFull;
        int _tickFrame = -1;
        float _emitCarry, _sparkCarry, _ringCarry, _age;
        float _diameter;

        ParticleSystem _core, _inflow, _sparks, _rings, _shock;
        readonly ParticleSystem.Particle[] _coreParts = new ParticleSystem.Particle[3];
        Light _light;
        Transform[] _rocks;
        Vector3[] _rockAxis;
        float[] _rockPhase, _rockSize;
        MaterialPropertyBlock _rockBlock;

        struct Palette
        {
            public Color core, main, deep, extra;
        }

        Palette _pal;

        static Palette PaletteOf(BoltElement e) => e switch
        {
            BoltElement.Water => new Palette { core = new Color(.9f, 1f, 1f), main = new Color(.38f, .76f, 1f), deep = new Color(.12f, .4f, .88f), extra = new Color(.8f, .95f, 1f) },
            BoltElement.Ice => new Palette { core = new Color(.95f, 1f, 1f), main = new Color(.6f, .88f, 1f), deep = new Color(.28f, .52f, .84f), extra = new Color(.82f, .96f, 1f) },
            BoltElement.Poison => new Palette { core = new Color(.86f, 1f, .5f), main = new Color(.62f, .32f, .9f), deep = new Color(.28f, .1f, .44f), extra = new Color(.55f, .85f, .3f) },
            _ => new Palette { core = new Color(1f, .96f, .74f), main = new Color(1f, .58f, .16f), deep = new Color(.9f, .22f, .05f), extra = new Color(1f, .8f, .3f) }
        };

        /// <summary>모으기 연출 하나를 만든다. 드래곤 크기를 물려받지 않게 씬 맨 위에 둔다 (씬이 바뀌면 함께 사라진다)</summary>
        public static ChargeFx Create() => new GameObject("ChargeFx").AddComponent<ChargeFx>();

        /// <summary>
        /// 모으는 동안 매 프레임 부른다. center = 쏠 구체의 가운데, forward = 조준 방향, diameter = 다 모았을 때 구체 지름,
        /// charge01 = 모은 정도 (0~1)
        /// </summary>
        public void Tick(Vector3 center, Vector3 forward, float diameter, float charge01, BoltElement element)
        {
            if (!_built || element != _element) Build(element);
            _tickFrame = Time.frameCount;
            if (!_visible) Show(true);
            var t = transform;
            t.SetPositionAndRotation(center, Quaternion.LookRotation(forward.sqrMagnitude > 1e-4f ? forward : t.forward));
            float dt = Time.deltaTime;
            _age += dt;
            _diameter = Mathf.Max(.1f, diameter);
            float c = Mathf.Clamp01(charge01);
            bool full = c >= 1f;
            float coreD = _diameter * Mathf.Lerp(.3f, 1f, Mathf.SmoothStep(0f, 1f, c));

            UpdateCore(coreD, c, full);
            Inflow(coreD, c, dt);
            if (_element == BoltElement.Ice) UpdateRocks(coreD, c);
            if (full && !_wasFull) FullFlash(coreD);
            _wasFull = full;

            if (_light)
            {
                float flicker = _element == BoltElement.Fire ? 1f + .18f * Mathf.Sin(_age * 31f) * Mathf.Sin(_age * 17f) : 1f;
                _light.color = Color.Lerp(_pal.main, Color.white, full ? .45f : .2f);
                _light.range = _diameter * Mathf.Lerp(3f, 6f, c);
                _light.intensity = Mathf.Lerp(.6f, full ? 4f : 2.6f, c) * flicker;
            }
        }

        void LateUpdate()
        {
            // 이번 프레임에 Tick이 없었다 = 쐈거나 그만뒀다: 바로 거둔다 (쏜 구체가 그 자리를 이어받는다)
            if (_visible && Time.frameCount > _tickFrame + 1) Show(false);
        }

        void Show(bool on)
        {
            _visible = on;
            if (!on)
            {
                _wasFull = false;
                _age = 0f;
                _emitCarry = _sparkCarry = _ringCarry = 0f;
            }
            foreach (var ps in new[] { _core, _inflow, _sparks, _rings, _shock })
                if (ps)
                {
                    if (on) ps.Play();
                    else ps.Clear();
                }
            if (_light) _light.enabled = on;
            if (_rocks != null)
                foreach (var r in _rocks)
                    if (r) r.gameObject.SetActive(on);
        }

        // ───────── 가운데 덩어리 ─────────

        void UpdateCore(float coreD, float c, bool full)
        {
            if (!_core) return;
            float beat = full ? 1f + .12f * Mathf.Sin(_age * 22f) : 1f + .05f * Mathf.Sin(_age * 9f);
            float flick = _element == BoltElement.Fire ? 1f + .08f * Mathf.Sin(_age * 37f + 1.3f) : 1f;
            Color hot = full ? Color.Lerp(_pal.core, Color.white, .5f) : _pal.core;
            bool rock = _element == BoltElement.Ice;
            // 빛무리 (크고 옅게) · 덩어리 · 하얀 속
            Set(0, coreD * (rock ? 2.4f : 3.2f) * beat, WithAlpha(_element == BoltElement.Fire ? _pal.deep : _pal.main, Mathf.Lerp(.3f, .6f, c) * (rock ? .6f : 1f)));
            Set(1, coreD * 1.5f * beat * flick, WithAlpha(Color.Lerp(_pal.main, hot, .35f), rock ? .55f : .95f));
            Set(2, coreD * .8f * beat * flick, WithAlpha(hot, 1f));
            _core.SetParticles(_coreParts, 3);
        }

        void Set(int i, float size, Color c)
        {
            _coreParts[i].position = Vector3.zero;
            _coreParts[i].startSize = size;
            _coreParts[i].startColor = c;
            _coreParts[i].remainingLifetime = 10f;
            _coreParts[i].startLifetime = 10f;
            _coreParts[i].rotation = i * 40f + _age * (i == 1 ? 40f : -25f);
        }

        // ───────── 빨려 드는 것 ─────────

        void Inflow(float coreD, float c, float dt)
        {
            float shell = _diameter * Mathf.Lerp(2.6f, 1.9f, c);
            float inner = coreD * .35f;
            float travel = Mathf.Max(.1f, shell - inner);
            switch (_element)
            {
                case BoltElement.Fire:
                {
                    // 불꽃 혀: 소용돌이치며 빨려 든다 (흐르는 불 무늬)
                    float speed = travel / .32f;
                    SetPull(_inflow, speed, 260f);
                    Spawn(ref _emitCarry, Mathf.Lerp(45f, 120f, c), dt, () =>
                    {
                        var p = Random.onUnitSphere * shell;
                        Emit(_inflow, p, _diameter * Random.Range(.3f, .55f), travel / speed,
                            Color.Lerp(_pal.extra, _pal.deep, Random.value * .8f), Random.Range(0f, 360f), Random.Range(-200f, 200f));
                    });
                    // 불씨 둘레에서 일렁이는 불꽃 (짧게 살다 사라진다)
                    Spawn(ref _ringCarry, Mathf.Lerp(20f, 45f, c), dt, () =>
                        Emit(_rings, Random.onUnitSphere * coreD * .45f, Random.onUnitSphere * _diameter * .6f, coreD * Random.Range(.7f, 1.1f),
                            Random.Range(.12f, .22f), WithAlpha(Color.Lerp(_pal.main, _pal.extra, Random.value), .8f)));
                    // 불티: 꼬리를 끌며 곧게 꽂힌다
                    Spawn(ref _sparkCarry, Mathf.Lerp(18f, 55f, c), dt, () =>
                    {
                        var dir = Random.onUnitSphere;
                        float r = shell * Random.Range(1f, 1.5f);
                        float v = r / .22f;
                        Emit(_sparks, dir * r, -dir * v, _diameter * Random.Range(.05f, .09f), (r - inner) / v,
                            Color.Lerp(_pal.core, _pal.extra, Random.value));
                    });
                    break;
                }
                case BoltElement.Water:
                {
                    // 물방울: 둥근 방울이 꼬리를 끌며 모인다
                    Spawn(ref _sparkCarry, Mathf.Lerp(24f, 70f, c), dt, () =>
                    {
                        var dir = Random.onUnitSphere;
                        float r = shell * Random.Range(.9f, 1.4f);
                        float v = r / .3f;
                        Emit(_sparks, dir * r, -dir * v, _diameter * Random.Range(.07f, .13f), (r - inner) / v,
                            Color.Lerp(_pal.extra, _pal.main, Random.value * .6f));
                    });
                    // 물결 고리: 바깥에서 안으로 좁혀 든다 (조준 축에 수직)
                    Spawn(ref _ringCarry, Mathf.Lerp(3.5f, 7f, c), dt, () =>
                        Emit(_rings, Vector3.forward * Random.Range(-.1f, .1f) * _diameter, Vector3.zero, shell * 1.2f, .45f,
                            WithAlpha(Color.Lerp(_pal.extra, _pal.main, .4f), .85f), Random.Range(0f, 360f), Random.Range(-90f, 90f)));
                    // 옅은 물안개가 휘감아 든다
                    float speed = travel / .4f;
                    SetPull(_inflow, speed, 200f);
                    Spawn(ref _emitCarry, Mathf.Lerp(10f, 26f, c), dt, () =>
                        Emit(_inflow, Random.onUnitSphere * shell, _diameter * Random.Range(.4f, .7f), travel / speed,
                            WithAlpha(_pal.main, .5f), Random.Range(0f, 360f), 0f));
                    break;
                }
                case BoltElement.Ice:
                {
                    // 서리 안개가 소용돌이쳐 빨려 들고, 둘레에 얼음 조각이 돈다
                    float speed = travel / .5f;
                    SetPull(_inflow, speed, 150f);
                    Spawn(ref _emitCarry, Mathf.Lerp(14f, 34f, c), dt, () =>
                        Emit(_inflow, Random.onUnitSphere * shell * 1.1f, _diameter * Random.Range(.4f, .75f), travel * 1.1f / speed,
                            WithAlpha(Color.Lerp(_pal.extra, _pal.deep, Random.value * .5f), .8f), Random.Range(0f, 360f), Random.Range(-60f, 60f)));
                    // 작은 눈송이가 반짝이며 끌려 온다
                    Spawn(ref _sparkCarry, Mathf.Lerp(10f, 30f, c), dt, () =>
                    {
                        var dir = Random.onUnitSphere;
                        float r = shell * Random.Range(1f, 1.4f);
                        float v = r / .3f;
                        Emit(_sparks, dir * r, -dir * v, _diameter * Random.Range(.04f, .07f), (r - inner) / v,
                            Color.Lerp(_pal.core, _pal.main, Random.value));
                    });
                    break;
                }
                default: // 씨앗
                {
                    // 잎: 빙글 돌며 소용돌이쳐 든다
                    float speed = travel / .55f;
                    SetPull(_inflow, speed, 320f);
                    Spawn(ref _emitCarry, Mathf.Lerp(14f, 40f, c), dt, () =>
                        Emit(_inflow, Random.onUnitSphere * shell, _diameter * Random.Range(.22f, .36f), travel / speed,
                            Color.Lerp(_pal.main, _pal.deep, Random.value * .6f), Random.Range(0f, 360f), Random.Range(-420f, 420f)));
                    // 꽃가루: 반짝이며 떠 모인다
                    Spawn(ref _sparkCarry, Mathf.Lerp(20f, 50f, c), dt, () =>
                    {
                        var dir = Random.onUnitSphere;
                        float r = shell * Random.Range(.8f, 1.3f);
                        float v = r / .5f;
                        Emit(_sparks, dir * r, -dir * v, _diameter * Random.Range(.06f, .11f), (r - inner) / v,
                            WithAlpha(_pal.extra, .9f));
                    });
                    break;
                }
            }
        }

        static void Spawn(ref float carry, float rate, float dt, System.Action emit)
        {
            carry += rate * dt;
            int n = Mathf.Min(8, (int)carry);
            carry -= n;
            for (int i = 0; i < n; i++) emit();
        }

        /// <summary>가운데로 빨려 드는 힘(radial)과 조준 축 둘레 소용돌이(orbitalZ, 도/초)</summary>
        static void SetPull(ParticleSystem ps, float speed, float swirlDeg)
        {
            if (!ps) return;
            var vel = ps.velocityOverLifetime;
            vel.radial = new ParticleSystem.MinMaxCurve(-speed);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(swirlDeg * Mathf.Deg2Rad);
        }

        static void Emit(ParticleSystem ps, Vector3 pos, float size, float life, Color c, float rot, float spin) =>
            Emit(ps, pos, Vector3.zero, size, life, c, rot, spin);

        static void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, float size, float life, Color c, float rot = 0f, float spin = 0f)
        {
            if (!ps || life <= 0.01f) return;
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = pos, velocity = vel, startSize = size, startLifetime = life, startColor = c,
                rotation = rot, angularVelocity = spin
            }, 1);
        }

        // ───────── 바위 조각 ─────────

        void UpdateRocks(float coreD, float c)
        {
            if (_rocks == null) return;
            // 모일수록 둘레를 도는 반지름이 줄어 덩어리 겉에 박힌다
            float orbit = Mathf.Lerp(_diameter * 1.3f, coreD * .45f, Mathf.SmoothStep(0f, 1f, c));
            float spinRate = Mathf.Lerp(140f, 420f, c);
            for (int i = 0; i < _rocks.Length; i++)
            {
                var r = _rocks[i];
                if (!r) continue;
                float a = _rockPhase[i] + _age * spinRate * (i % 2 == 0 ? 1f : -.8f);
                var around = Quaternion.AngleAxis(a, _rockAxis[i]) * Vector3.Cross(_rockAxis[i], Vector3.up).normalized;
                if (around.sqrMagnitude < 1e-4f) around = Vector3.right;
                r.localPosition = around * orbit * (1f + .08f * Mathf.Sin(_age * 7f + i));
                r.localRotation = Quaternion.Euler(_rockPhase[i] + _age * 300f, _rockPhase[i] * 2f + _age * 200f, 0f);
                r.localScale = Vector3.one * _diameter * _rockSize[i] * Mathf.Lerp(.7f, 1f, c);
            }
        }

        // ───────── 다 모임 ─────────

        void FullFlash(float coreD)
        {
            Emit(_shock, Vector3.zero, Vector3.zero, coreD * 3.4f, .35f, WithAlpha(Color.Lerp(_pal.main, Color.white, .35f), .65f));
            for (int i = 0; i < 14; i++)
            {
                var dir = Random.onUnitSphere;
                Emit(_sparks, dir * coreD * .4f, dir * _diameter * Random.Range(5f, 9f), _diameter * Random.Range(.05f, .09f), Random.Range(.18f, .3f),
                    Color.Lerp(_pal.core, _pal.extra, Random.value));
            }
        }

        // ───────── 만들기 ─────────

        void Build(BoltElement element)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            _rocks = null;
            _element = element;
            _pal = PaletteOf(element);
            _built = true;

            // 가운데: 하얗게 달아오르는 속 (hot flash)
            _core = System("Core", 12f, true, Billboard.Facing);
            var main = _core.main;
            main.maxParticles = 3;
            var coreFade = _core.colorOverLifetime;
            coreFade.enabled = false; // 덩어리는 늘 보인다 (매 프레임 SetParticles로 다시 놓는다)

            switch (element)
            {
                case BoltElement.Fire:
                    _inflow = System("Flame tongues", 7f, true, Billboard.Facing, sizeEnd: .35f, pull: true);
                    _rings = System("Flame core", 12f, true, Billboard.Facing, sizeStart: .6f, sizeEnd: 1.1f);
                    _sparks = System("Embers", 6f, true, Billboard.Stretch, sizeEnd: .6f);
                    break;
                case BoltElement.Water:
                    _inflow = System("Mist", 7f, false, Billboard.Facing, sizeEnd: .3f, pull: true);
                    _sparks = System("Droplets", 6f, true, Billboard.Stretch, sizeEnd: .7f);
                    _rings = System("Ripples", 8f, true, Billboard.Flat, sizeEnd: .3f);
                    break;
                case BoltElement.Ice:
                    _inflow = System("Frost mist", 7f, false, Billboard.Facing, sizeEnd: .3f, pull: true);
                    _sparks = System("Snow glints", 6f, true, Billboard.Stretch, sizeEnd: .6f);
                    BuildRocks();
                    break;
                default:
                    // 독: 보랏빛 독기가 빨려 들고 초록 독방울이 맺힌다
                    _inflow = System("Venom fumes", 7f, false, Billboard.Facing, sizeEnd: .5f, pull: true);
                    _sparks = System("Venom drops", 12f, true, Billboard.Facing, sizeEnd: .4f);
                    break;
            }
            _shock = System("Charged ring", 11f, true, Billboard.Flat, sizeStart: .35f, sizeEnd: 1f);

            var lightGo = new GameObject("Charge light");
            lightGo.transform.SetParent(transform, false);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.shadows = LightShadows.None;
            _light.intensity = 0f;
            Show(false);
        }

        void BuildRocks()
        {
            _rocks = new Transform[RockCount];
            _rockAxis = new Vector3[RockCount];
            _rockPhase = new float[RockCount];
            _rockSize = new float[RockCount];
            _rockBlock ??= new MaterialPropertyBlock();
            for (int i = 0; i < RockCount; i++)
            {
                var go = new GameObject("Rock " + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = FxChunk.RockMesh;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = FxChunk.Material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var col = Color.Lerp(_pal.deep, _pal.main, Random.value * .8f);
                _rockBlock.SetColor("_BaseColor", col);
                _rockBlock.SetColor("_Color", col);
                mr.SetPropertyBlock(_rockBlock);
                _rocks[i] = go.transform;
                // 고리 셋이 서로 비껴 돈다 (원자 모형처럼)
                _rockAxis[i] = Quaternion.Euler(0f, 0f, (i % 3) * 60f) * Quaternion.Euler(70f, 0f, 0f) * Vector3.forward;
                _rockPhase[i] = i * (360f / RockCount) + Random.Range(-15f, 15f);
                _rockSize[i] = Random.Range(.22f, .36f);
            }
        }

        enum Billboard { Facing, Stretch, Flat }

        ParticleSystem System(string name, float style, bool glow, Billboard mode, float sizeStart = 1f, float sizeEnd = 1f, bool pull = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; // 나는 드래곤 입 앞을 따라다닌다
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var shape = ps.shape; shape.enabled = false;
            var emission = ps.emission; emission.enabled = false;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(.9f, .75f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            if (!Mathf.Approximately(sizeStart, 1f) || !Mathf.Approximately(sizeEnd, 1f))
            {
                var sizes = ps.sizeOverLifetime;
                sizes.enabled = true;
                sizes.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, sizeStart, 1f, sizeEnd));
            }
            if (pull)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.orbitalOffsetX = vel.orbitalOffsetY = vel.orbitalOffsetZ = 0f;
                vel.radial = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            }
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = glow ? BoltBlast.Glow : SkillFx.RibbonMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            switch (mode)
            {
                case Billboard.Stretch:
                    r.renderMode = ParticleSystemRenderMode.Stretch;
                    r.velocityScale = .03f;
                    r.lengthScale = 1.6f;
                    break;
                case Billboard.Flat:
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    r.alignment = ParticleSystemRenderSpace.Local; // 조준 축에 수직인 판
                    break;
                default:
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
            }
            var block = new MaterialPropertyBlock();
            block.SetFloat("_BreathStyle", style);
            block.SetFloat("_Strand", Random.Range(0f, 50f));
            r.SetPropertyBlock(block);
            return ps;
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        void OnDisable()
        {
            if (_visible) Show(false);
        }
    }
}
