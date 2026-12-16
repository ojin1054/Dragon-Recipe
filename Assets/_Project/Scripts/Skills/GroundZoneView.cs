using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Skills
{
    /// <summary>
    /// 원소 지대 하나의 모습 (R-431). 바닥에 깔리는 무늬(GroundMark 셰이더, 땅 굴곡을 따른다) 위에 원소마다 다른 것이 올라간다.
    /// 불: 그을린 땅의 숯불 틈 + 피어오르는 불꽃·불티·연기 + 일렁이는 빛.
    /// 얼음: 서리와 얼음판 + 땅에서 솟는 얼음송곳(각진 결정 메시) + 낮게 깔리는 냉기 + 반짝임.
    /// 독: 소용돌이치는 독웅덩이 + 오르다 터지는 거품 + 낮게 퍼지는 독기 + 희미한 빛.
    /// 물: 하늘이 비치는 웅덩이와 잔물결 + 이따금 튀는 물방울.
    /// </summary>
    public class GroundZoneView : MonoBehaviour
    {
        const int Rings = 6, Segments = 28;
        /// <summary>바닥 무늬가 번져 나가는 시간, 사라질 때 옅어지는 시간 (초)</summary>
        const float SpreadTime = .35f, FadeTime = 1.1f;

        static Material _markMat, _spikeMat;
        static Mesh[] _spikeMeshes;
        static readonly RaycastHit[] Hits = new RaycastHit[8];

        GroundZoneKind _kind;
        float _radius, _born, _ends, _endAt = -1f, _seed;
        /// <summary>띠의 끝 (시작점 기준). 동그란 지대는 0</summary>
        Vector3 _endLocal;
        Transform _emitters;
        readonly List<float> _rates = new List<float>();
        GroundZoneKind _endedBy;
        Mesh _mesh;
        MeshRenderer _mark;
        MaterialPropertyBlock _block;
        readonly List<ParticleSystem> _systems = new List<ParticleSystem>();
        ParticleSystem _flames, _embers, _smoke, _mist, _bubbles, _glints, _drops;
        Light _light;
        float _lightBase;
        readonly List<Spike> _spikes = new List<Spike>();
        Transform _dragon;

        struct Spike
        {
            public Transform t;
            public Vector3 scale;
            public float delay;
            public MaterialPropertyBlock block;
            public Renderer r;
        }

        public GroundZoneKind Kind => _kind;
        public bool Ending => _endAt >= 0f;

        public static GroundZoneView Create(GroundZone z, Transform dragon, bool erupt)
        {
            var go = new GameObject("Ground zone " + z.kind);
            go.transform.position = z.center;
            var v = go.AddComponent<GroundZoneView>();
            v._dragon = dragon;
            v.Build(z, erupt);
            return v;
        }

        void Build(GroundZone z, bool erupt)
        {
            _kind = z.kind;
            _radius = z.radius;
            _endLocal = z.end - z.center;
            _born = Time.time;
            _ends = Time.time + (z.ends - z.born);
            _seed = Random.Range(0f, 50f);
            BuildMark();
            switch (_kind)
            {
                case GroundZoneKind.Fire: BuildFire(); break;
                case GroundZoneKind.Ice: BuildIce(erupt); break;
                case GroundZoneKind.Poison: BuildPoison(); break;
                default: BuildWater(); break;
            }
        }

        /// <summary>같은 지대가 넓어지거나 시간이 늘어남</summary>
        public void Refresh(GroundZone z)
        {
            _ends = Time.time + Mathf.Max(0f, z.ends - z.born);
            var end = z.end - z.center;
            bool longer = (end - _endLocal).sqrMagnitude > .09f;
            if (z.radius > _radius * 1.08f || longer)
            {
                float was = Length;
                _radius = Mathf.Max(_radius, z.radius);
                _endLocal = end;
                Conform();
                Reshape();
                // 띠가 늘어난 만큼 얼음송곳이 새로 솟는다
                if (_kind == GroundZoneKind.Ice && Length > was + .3f) AddSpikes(was, Length, true);
            }
        }

        /// <summary>끝남: 다른 원소에 지워졌으면 그 연출(김·녹음)과 함께 옅어진다</summary>
        public void End(GroundZoneKind by)
        {
            if (Ending) return;
            _endAt = Time.time;
            _endedBy = by;
            foreach (var ps in _systems)
            {
                var em = ps.emission;
                em.enabled = false;
            }
            var top = transform.position + Vector3.up * .4f;
            if (_kind == GroundZoneKind.Fire && by == GroundZoneKind.Water)
                Steam(top, 14, new Color(.92f, .95f, 1f, .7f));       // 불이 꺼지며 김이 확 오른다
            else if (_kind == GroundZoneKind.Ice && by == GroundZoneKind.Fire)
                Steam(top, 10, new Color(.85f, .95f, 1f, .55f));      // 얼음이 녹으며 김
            else if (_kind == GroundZoneKind.Water && by == GroundZoneKind.Ice)
                Steam(top, 6, new Color(.9f, .97f, 1f, .5f));         // 얼어붙으며 냉기
            else if (_kind == GroundZoneKind.Poison && by == GroundZoneKind.Water)
                Steam(top, 8, new Color(.6f, .85f, .4f, .45f));       // 독이 씻기며 옅은 독기
        }

        void Steam(Vector3 at, int n, Color c)
        {
            for (int i = 0; i < n; i++)
            {
                var o = RandomPoint() - transform.position;
                SkillFx.Puff(at + new Vector3(o.x, 0f, o.z), Vector3.up * Random.Range(2f, 4.5f) + Random.insideUnitSphere,
                    _radius * .35f, _radius * .9f, Random.Range(.8f, 1.4f), c);
            }
        }

        void Update()
        {
            float now = Time.time;
            float age = now - _born;
            float grow = Mathf.Clamp01(age / SpreadTime);
            float fade;
            if (Ending)
            {
                float k = (now - _endAt) / (_endedBy == GroundZoneKind.None ? FadeTime : FadeTime * .7f);
                fade = 1f - Mathf.Clamp01(k);
                if (k >= 1f && AllParticlesGone())
                {
                    Destroy(gameObject);
                    return;
                }
            }
            else
            {
                // 끝나기 전 마지막 1.2초 동안 옅어진다. 불꽃·거품은 그보다 먼저 줄어든다
                float left = _ends - now;
                fade = Mathf.Clamp01(left / 1.2f);
                if (left <= 1.6f)
                    foreach (var ps in _systems)
                    {
                        var em = ps.emission;
                        em.enabled = false;
                    }
                if (left <= 0f) End(GroundZoneKind.None);
            }

            float heat = _kind == GroundZoneKind.Fire ? Mathf.Clamp01(fade * 1.2f) * (1f - .4f * Mathf.Clamp01((age - 2f) / 6f)) : 1f;
            _block.SetFloat("_Fade", fade * Mathf.Clamp01(age / .12f));
            _block.SetFloat("_Grow", grow);
            _block.SetFloat("_Heat", heat);
            _mark.SetPropertyBlock(_block);

            if (_light)
            {
                float flick = _kind == GroundZoneKind.Fire
                    ? .75f + .25f * Mathf.PerlinNoise(now * 7f, _seed) + .1f * Mathf.Sin(now * 23f)
                    : .85f + .15f * Mathf.Sin(now * 1.7f + _seed);
                _light.intensity = _lightBase * flick * fade * grow;
            }
            UpdateSpikes(age);
        }

        bool AllParticlesGone()
        {
            foreach (var ps in _systems)
                if (ps && ps.particleCount > 0) return false;
            foreach (var s in _spikes)
                if (s.t && s.t.localScale.y > .01f) return false;
            return true;
        }

        void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }

        // ───────── 바닥 무늬 ─────────

        void BuildMark()
        {
            if (!_markMat) _markMat = new Material(Resources.Load<Shader>("Shaders/GroundMark")) { name = "Ground marks" };
            var go = new GameObject("Mark");
            go.transform.SetParent(transform, false);
            _mesh = new Mesh { name = "Ground mark" };
            _mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _mark = go.AddComponent<MeshRenderer>();
            _mark.sharedMaterial = _markMat;
            _mark.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mark.receiveShadows = false;
            _block = new MaterialPropertyBlock();
            _block.SetFloat("_Kind", _kind switch { GroundZoneKind.Fire => 0f, GroundZoneKind.Ice => 1f, GroundZoneKind.Poison => 2f, _ => 3f });
            _block.SetFloat("_Seed", _seed);
            var (a, b) = _kind switch
            {
                GroundZoneKind.Fire => (new Color(.09f, .07f, .06f), new Color(1f, .42f, .08f)),
                GroundZoneKind.Ice => (new Color(.86f, .95f, 1f), new Color(.52f, .78f, .96f)),
                GroundZoneKind.Poison => (new Color(.36f, .13f, .5f), new Color(.5f, .9f, .22f)),
                _ => (new Color(.1f, .24f, .38f), new Color(.2f, .17f, .13f)),
            };
            _block.SetColor("_ColorA", a);
            _block.SetColor("_ColorB", b);
            Conform();
        }

        /// <summary>원판 메시를 땅 굴곡에 맞춘다 (꼭짓점마다 아래로 쏴서 땅 높이를 찾는다)</summary>
        /// <summary>
        /// 바닥 무늬 메시를 땅 굴곡에 맞춘다 (꼭짓점마다 아래로 쏴서 땅 높이를 찾는다).
        /// 동그란 지대는 원판, 브레스 띠는 양 끝이 둥근 막대. uv0 = 가운데 선(띠는 선분)에서 떨어진 거리를 반지름으로 나눈 값(무늬의 테두리),
        /// uv1 = 바닥 좌표 (무늬 결: 이어진 띠 토막끼리 무늬가 맞물린다)
        /// </summary>
        void Conform()
        {
            var origin = transform.position;
            float len = Flat(_endLocal).magnitude;
            Vector3 along = len > .01f ? new Vector3(_endLocal.x, 0f, _endLocal.z) / len : Vector3.forward;
            Vector3 across = Vector3.Cross(Vector3.up, along);
            float r = _radius, margin = r * 1.12f;
            float step = Mathf.Max(.35f, r / 3.5f);
            int nu = Mathf.Max(2, Mathf.CeilToInt((len + margin * 2f) / step) + 1);
            int nv = Mathf.Max(2, Mathf.CeilToInt(margin * 2f / step) + 1);
            int count = nu * nv;
            var verts = new Vector3[count];
            var uvs = new Vector2[count];
            var uv1 = new Vector2[count];
            var cols = new Color[count];
            for (int iu = 0, v = 0; iu < nu; iu++)
            {
                float u = -margin + (len + margin * 2f) * iu / (nu - 1);
                float t = len > .01f ? Mathf.Clamp01(u / len) : 0f;
                float near = origin.y + _endLocal.y * t;
                for (int iv = 0; iv < nv; iv++, v++)
                {
                    float w = -margin + margin * 2f * iv / (nv - 1);
                    var flat = along * u + across * w;
                    var world = origin + flat;
                    float alpha = 1f;
                    float y = GroundY(world, near, out bool found);
                    if (!found || Mathf.Abs(y - near) > r * .8f) { y = near; alpha = 0f; }
                    verts[v] = new Vector3(flat.x, y - origin.y + .04f, flat.z);
                    float beyond = u < 0f ? u : u > len ? u - len : 0f;
                    uvs[v] = new Vector2(w, beyond) / r;
                    uv1[v] = new Vector2(world.x, world.z) / 2.6f;
                    cols[v] = new Color(1f, 1f, 1f, alpha);
                }
            }
            var tris = new List<int>((nu - 1) * (nv - 1) * 6);
            for (int iu = 0; iu < nu - 1; iu++)
                for (int iv = 0; iv < nv - 1; iv++)
                {
                    int a = iu * nv + iv, b = a + nv;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            _mesh.Clear();
            _mesh.vertices = verts;
            _mesh.uv = uvs;
            _mesh.uv2 = uv1;
            _mesh.colors = cols;
            _mesh.SetTriangles(tris, 0);
            _mesh.RecalculateBounds();
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
        float Length => Flat(_endLocal).magnitude;
        /// <summary>지대 안 아무 자리 (띠면 선분 둘레)</summary>
        Vector3 RandomPoint(float spread = .7f)
        {
            var o = Random.insideUnitCircle * _radius * spread;
            return transform.position + _endLocal * Random.value + new Vector3(o.x, 0f, o.y);
        }

        float GroundY(Vector3 at, float near, out bool found)
        {
            found = false;
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 4f, Vector3.down, Hits, 9f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, y = near;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (!IsGround(c, _dragon)) continue;
                float d = Mathf.Abs(Hits[i].point.y - near);
                if (d < best) { best = d; y = Hits[i].point.y; found = true; }
            }
            return y;
        }

        /// <summary>
        /// 지대가 깔릴 수 있는 땅인지: 드래곤·움직이는 것·작은 것(먹이·사람·작은 돌, 가장 긴 변 2.5m 미만)·얼음송곳은 빼고.
        /// 작은 것 위에 맞으면 그 아래 땅을 다시 찾는다
        /// </summary>
        internal static bool IsGround(Collider c, Transform dragon)
        {
            if (!c) return false;
            if (dragon && c.transform.IsChildOf(dragon)) return false;
            if (c.attachedRigidbody && !c.attachedRigidbody.isKinematic) return false;
            var size = c.bounds.size;
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < 2.5f) return false;
            if (c.GetComponentInParent<DragonRecipe.Food.Prey>()) return false;
            if (c.GetComponentInParent<GroundZoneView>()) return false;
            return true;
        }

        // ───────── 입자 ─────────

        ParticleSystem System(string name, float style, bool glow, float rate, int max)
        {
            if (!_emitters)
            {
                _emitters = new GameObject("Emitters").transform;
                _emitters.SetParent(transform, false);
            }
            var go = new GameObject(name);
            go.transform.SetParent(_emitters, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // 원(띠면 상자) 모양 방출을 바닥에 눕힌다
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.startSpeed = 0f;
            var shape = ps.shape;
            shape.enabled = true;
            var em = ps.emission;
            em.enabled = true;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = glow ? BoltBlast.Glow : SkillFx.RibbonMaterial;
            var block = new MaterialPropertyBlock();
            block.SetFloat("_BreathStyle", style);
            r.SetPropertyBlock(block);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _systems.Add(ps);
            _rates.Add(rate / Area); // 넓이당 양: 띠가 늘어나면 그만큼 늘린다
            Reshape();
            return ps;
        }

        /// <summary>방출 자리·양을 지금 모양(원판 / 띠)에 맞춘다</summary>
        void Reshape()
        {
            if (_emitters)
            {
                _emitters.localPosition = _endLocal * .5f;
                var flat = new Vector3(_endLocal.x, 0f, _endLocal.z);
                _emitters.localRotation = flat.sqrMagnitude > .01f ? Quaternion.LookRotation(flat) : Quaternion.identity;
            }
            for (int i = 0; i < _systems.Count; i++)
            {
                var ps = _systems[i];
                var shape = ps.shape;
                if (Length < .5f)
                {
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.radius = _radius * .85f;
                    shape.radiusThickness = 1f;
                    shape.scale = Vector3.one;
                }
                else
                {
                    // 띠: 눕힌 상자 (가로 = 폭, 세로 = 길이). 눕히면 세로축이 띠 방향을 따른다
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(_radius * 1.6f, Length + _radius * 1.2f, .05f);
                }
                var em = ps.emission;
                em.rateOverTime = _rates[i] * Area;
                var main = ps.main;
                main.maxParticles = Mathf.Max(main.maxParticles, Mathf.RoundToInt(_rates[i] * Area * 3f));
            }
            if (_light)
            {
                _light.transform.localPosition = _endLocal * .5f + Vector3.up * .8f;
                _light.range = _radius * 2.5f + Length * .6f + 3f;
            }
        }

        static void Fade(ParticleSystem ps, Gradient g)
        {
            var c = ps.colorOverLifetime;
            c.enabled = true;
            c.color = g;
        }

        static Gradient Ramp(params (Color c, float t)[] keys)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[keys.Length];
            var ak = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                ck[i] = new GradientColorKey(keys[i].c, keys[i].t);
                ak[i] = new GradientAlphaKey(keys[i].c.a, keys[i].t);
            }
            g.SetKeys(ck, ak);
            return g;
        }

        static void SizeCurve(ParticleSystem ps, float a, float b, float c)
        {
            var s = ps.sizeOverLifetime;
            s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, a), new Keyframe(.4f, b), new Keyframe(1f, c)));
        }

        static void Rise(ParticleSystem ps, float min, float max, float wander)
        {
            var v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-wander, wander);
            v.y = new ParticleSystem.MinMaxCurve(min, max);
            v.z = new ParticleSystem.MinMaxCurve(-wander, wander);
        }

        static void Wobble(ParticleSystem ps, float strength, float frequency)
        {
            var n = ps.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = frequency;
            n.scrollSpeed = .6f;
            n.quality = ParticleSystemNoiseQuality.Low;
        }

        /// <summary>바닥 넓이 (반지름² 단위: 원판이면 r², 띠면 그만큼 더 넓게)</summary>
        float Area => Mathf.Max(1f, _radius * _radius + .64f * _radius * Length);

        void AddLight(Color c, float intensity, float range)
        {
            var go = new GameObject("Glow");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * .8f;
            _light = go.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = c;
            _light.range = range;
            _light.shadows = LightShadows.None;
            _light.intensity = 0f;
            _lightBase = intensity;
        }

        void BuildFire()
        {
            // 불꽃 혀: 가산 섞기 일렁이는 덩어리가 빠르게 오르며 노랑 → 주황 → 빨강으로 사그라든다
            _flames = System("Flames", 7f, true, 9f * Area, 400);
            var m = _flames.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .9f);
            m.startSize = new ParticleSystem.MinMaxCurve(.55f, 1.25f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Rise(_flames, 1.6f, 3.2f, .25f);
            Wobble(_flames, .6f, 1.3f);
            SizeCurve(_flames, .6f, 1f, .2f);
            Fade(_flames, Ramp((new Color(1f, .95f, .6f, 0f), 0f), (new Color(1f, .78f, .3f, .95f), .12f),
                (new Color(1f, .42f, .08f, .8f), .5f), (new Color(.75f, .12f, .03f, 0f), 1f)));
            _flames.Play();

            // 불티: 작은 점이 흔들리며 높이 날아오른다
            _embers = System("Embers", 12f, true, 4f * Area, 200);
            m = _embers.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(.9f, 1.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(.07f, .16f);
            Rise(_embers, 2.5f, 5f, .8f);
            Wobble(_embers, 1.2f, 2f);
            Fade(_embers, Ramp((new Color(1f, .95f, .7f, 1f), 0f), (new Color(1f, .55f, .15f, 1f), .5f), (new Color(.9f, .2f, .05f, 0f), 1f)));
            _embers.Play();

            // 연기: 어두운 연기가 불꽃 위로 천천히 부풀며 오른다
            _smoke = System("Smoke", 7f, false, 1.4f * Area, 120);
            m = _smoke.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(.9f, 1.6f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Rise(_smoke, 1.2f, 2.2f, .3f);
            Wobble(_smoke, .4f, .5f);
            SizeCurve(_smoke, .5f, 1.1f, 2.2f);
            Fade(_smoke, Ramp((new Color(.2f, .17f, .15f, 0f), 0f), (new Color(.22f, .19f, .17f, .5f), .25f), (new Color(.35f, .33f, .32f, 0f), 1f)));
            _smoke.Play();

            AddLight(new Color(1f, .5f, .15f), 2.2f, _radius * 3f + 4f);
        }

        void BuildPoison()
        {
            // 거품: 웅덩이에서 고리 모양 거품이 천천히 떠올랐다가 톡 터진다
            _bubbles = System("Bubbles", 8f, false, 5f * Area, 160);
            var m = _bubbles.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.1f);
            m.startSize = new ParticleSystem.MinMaxCurve(.15f, .42f);
            Rise(_bubbles, .25f, .7f, .05f);
            SizeCurve(_bubbles, .3f, 1f, 1.25f);
            Fade(_bubbles, Ramp((new Color(.75f, 1f, .45f, 0f), 0f), (new Color(.7f, 1f, .4f, .95f), .2f), (new Color(.85f, .6f, 1f, .9f), .85f), (new Color(1f, 1f, 1f, 0f), 1f)));
            _bubbles.Play();

            // 독기: 낮게 깔려 흐르는 보랏빛·초록 안개
            _mist = System("Venom mist", 7f, false, 2.2f * Area, 140);
            m = _mist.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3f);
            m.startSize = new ParticleSystem.MinMaxCurve(1f, 1.9f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Rise(_mist, .15f, .45f, .35f);
            Wobble(_mist, .3f, .4f);
            SizeCurve(_mist, .6f, 1f, 1.5f);
            Fade(_mist, Ramp((new Color(.55f, .25f, .75f, 0f), 0f), (new Color(.5f, .7f, .3f, .38f), .4f), (new Color(.45f, .25f, .6f, 0f), 1f)));
            _mist.Play();

            AddLight(new Color(.6f, .95f, .35f), .9f, _radius * 2.2f + 3f);
        }

        void BuildWater()
        {
            // 물방울: 이따금 작은 물방울이 튀어 오른다 (잔물결은 바닥 무늬가 그린다)
            _drops = System("Drops", 6f, false, .8f * Area, 60);
            var m = _drops.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .6f);
            m.startSize = new ParticleSystem.MinMaxCurve(.06f, .12f);
            m.gravityModifier = 1.2f;
            Rise(_drops, 2f, 3.5f, .4f);
            Fade(_drops, Ramp((new Color(.85f, .95f, 1f, .9f), 0f), (new Color(.8f, .92f, 1f, 0f), 1f)));
            _drops.Play();
        }

        // ───────── 얼음송곳 ─────────

        void BuildIce(bool erupt)
        {
            // 냉기: 하얀 안개가 낮게 깔려 천천히 번진다
            _mist = System("Cold mist", 7f, false, 2f * Area, 140);
            var m = _mist.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(.9f, 1.7f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Rise(_mist, .05f, .25f, .45f);
            Wobble(_mist, .25f, .4f);
            SizeCurve(_mist, .6f, 1f, 1.6f);
            Fade(_mist, Ramp((new Color(.9f, .97f, 1f, 0f), 0f), (new Color(.9f, .97f, 1f, .42f), .35f), (new Color(.85f, .95f, 1f, 0f), 1f)));
            _mist.Play();

            // 반짝임: 서리 위에서 작은 빛이 톡톡 켜졌다 꺼진다
            _glints = System("Frost glints", 12f, true, 3f * Area, 80);
            m = _glints.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .5f);
            m.startSize = new ParticleSystem.MinMaxCurve(.08f, .18f);
            Rise(_glints, .1f, .5f, .05f);
            SizeCurve(_glints, 0f, 1f, 0f);
            Fade(_glints, Ramp((new Color(.9f, .98f, 1f, 1f), 0f), (new Color(.75f, .9f, 1f, 1f), 1f)));
            _glints.Play();

            BuildSpikes(erupt);
            AddLight(new Color(.6f, .85f, 1f), .7f, _radius * 2f + 3f);
        }

        void BuildSpikes(bool erupt)
        {
            if (!_spikeMat) _spikeMat = new Material(Resources.Load<Shader>("Shaders/IceSpike")) { name = "Ice spikes" };
            if (_spikeMeshes == null)
            {
                _spikeMeshes = new Mesh[4];
                for (int i = 0; i < _spikeMeshes.Length; i++) _spikeMeshes[i] = CrystalMesh(5 + i % 3, 1000 + i * 17);
            }
            if (Length >= .5f)
            {
                AddSpikes(0f, Length, erupt);
                return;
            }
            int count = Mathf.Clamp(Mathf.RoundToInt(4f + _radius * 2.6f), 5, 18);
            for (int i = 0; i < count; i++)
            {
                // 가운데는 크고 바깥은 작게, 바깥 것은 바깥쪽으로 기운다 (안에서 밀고 올라온 것처럼)
                float f = i == 0 ? 0f : Mathf.Sqrt((i + Random.value * .6f) / count);
                float ang = i * 2.39996f + _seed;
                var flat = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * f * _radius * .82f;
                var outward = new Vector3(flat.x, 0f, flat.y);
                MakeSpike(outward, outward, f, i, erupt ? f * .12f : f * .3f);
            }
        }

        /// <summary>
        /// 브레스 띠를 따라 얼음송곳을 세운다 (from~to m 구간). 가운데 선 가까이는 크고, 양옆은 작게 바깥으로 기운다.
        /// 띠가 늘어날 때마다 새 구간만 더해, 브레스가 지나간 자리를 따라 송곳이 줄지어 솟는다
        /// </summary>
        void AddSpikes(float from, float to, bool erupt)
        {
            if (!_spikeMat || _spikeMeshes == null) return;
            var along = new Vector3(_endLocal.x, 0f, _endLocal.z).normalized;
            var across = Vector3.Cross(Vector3.up, along);
            float spacing = Mathf.Max(.45f, _radius * .5f);
            float now = Time.time - _born;
            int i = _spikes.Count;
            for (float u = from + spacing * Random.Range(.2f, .8f); u <= to; u += spacing * Random.Range(.75f, 1.25f), i++)
            {
                float side = Random.Range(-1f, 1f);
                float f = Mathf.Abs(side) * Random.Range(.7f, 1f);
                var flat = along * u + across * side * _radius * .78f;
                // 막 늘어난 구간은 지나간 순서대로 이어 솟는다
                float delay = erupt ? f * .12f : now + (u - from) / Mathf.Max(.01f, to - from) * .2f + f * .06f;
                MakeSpike(flat, across * side, f, i, delay);
                // 굵은 줄기 옆에 작은 송곳 하나씩 더 (빽빽하게)
                if (Random.value < .55f)
                {
                    float side2 = Mathf.Clamp(side + Random.Range(-.5f, .5f), -1f, 1f);
                    float f2 = Mathf.Clamp01(Mathf.Abs(side2) * .8f + .35f);
                    MakeSpike(along * (u + spacing * .4f) + across * side2 * _radius * .78f, across * side2, f2, i + 7, delay + .03f);
                }
            }
        }

        /// <summary>얼음송곳 하나. flat = 지대 시작점 기준 바닥 자리, outward = 기우는 쪽, f = 0(가운데·큼) ~ 1(바깥·작음)</summary>
        void MakeSpike(Vector3 flat, Vector3 outward, float f, int i, float delay)
        {
            var origin = transform.position;
            var at = origin + flat;
            float near = origin.y + _endLocal.y * Mathf.Clamp01(Length > .01f ? Vector3.Dot(flat, new Vector3(_endLocal.x, 0f, _endLocal.z)) / (Length * Length) : 0f);
            float y = GroundY(at, near, out bool found);
            if (!found) return;
            float height = Mathf.Lerp(2.4f, .7f, f) * Random.Range(.75f, 1.2f) * Mathf.Clamp(_radius / 3f, .7f, 1.4f);
            float girth = height * Random.Range(.2f, .28f);
            var go = new GameObject("Ice spike");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(at.x, y - .15f, at.z);
            outward.y = 0f;
            var tiltAxis = outward.sqrMagnitude > .01f ? Vector3.Cross(Vector3.up, outward.normalized) : Random.onUnitSphere;
            go.transform.rotation = Quaternion.AngleAxis(Mathf.Lerp(4f, 32f, f) + Random.Range(-6f, 6f), tiltAxis)
                                    * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.AddComponent<MeshFilter>().sharedMesh = _spikeMeshes[i % _spikeMeshes.Length];
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _spikeMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var block = new MaterialPropertyBlock();
            float tint = Random.Range(-.06f, .06f);
            block.SetColor("_Deep", new Color(.2f + tint, .46f + tint, .8f));
            block.SetColor("_Light", new Color(.86f, .97f, 1f));
            r.SetPropertyBlock(block);
            var scale = new Vector3(girth, height, girth);
            go.transform.localScale = scale * .01f;
            _spikes.Add(new Spike { t = go.transform, scale = scale, delay = delay, block = block, r = r });
        }

        void UpdateSpikes(float age)
        {
            float melt = Ending ? Mathf.Clamp01((Time.time - _endAt) / (_endedBy == GroundZoneKind.Fire ? .6f : .9f)) : 0f;
            float lastSecond = Ending ? 0f : Mathf.Clamp01((_ends - Time.time) / .9f);
            foreach (var s in _spikes)
            {
                if (!s.t) continue;
                // 솟음: 단번에 튀어나와 조금 넘쳤다가 자리 잡는다
                float k = Mathf.Clamp01((age - s.delay) / .16f);
                float pop = k < 1f ? k * k * (3f - 2f * k) * 1.12f : 1f + .12f * Mathf.Max(0f, 1f - (age - s.delay - .16f) / .12f);
                pop = Mathf.Min(pop, 1.12f);
                // 끝: 녹으면서(불) 또는 금이 가며 가라앉는다
                float keep = Ending ? 1f - melt : lastSecond;
                var sc = s.scale;
                float h = sc.y * pop * keep;
                float w = Ending && _endedBy == GroundZoneKind.Fire ? Mathf.Lerp(1f, .35f, melt) : 1f;
                s.t.localScale = new Vector3(sc.x * w, Mathf.Max(.001f, h), sc.z * w);
                float glint = k < 1f ? 1f - k : Mathf.Max(0f, 1f - (age - s.delay - .16f) / .25f);
                s.block.SetFloat("_Glint", glint * .8f);
                s.r.SetPropertyBlock(s.block);
            }
        }

        /// <summary>
        /// 얼음 결정 하나: 밑동(조금 굵음) → 어깨 → 비스듬히 깎인 뾰족한 끝. 면마다 꼭짓점을 따로 두어 각진 결정처럼 보이게 한다.
        /// 높이 1, 굵기 지름 약 1 (스케일로 크기를 정한다)
        /// </summary>
        static Mesh CrystalMesh(int sides, int seed)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var ring0 = new Vector3[sides];
            var ring1 = new Vector3[sides];
            float shoulder = R(.6f, .74f);
            var tip = new Vector3(R(-.06f, .06f), 1f, R(-.06f, .06f));
            for (int i = 0; i < sides; i++)
            {
                float a = (i + R(-.18f, .18f)) / sides * Mathf.PI * 2f;
                float rb = .5f * R(.85f, 1.1f);
                ring0[i] = new Vector3(Mathf.Cos(a) * rb, 0f, Mathf.Sin(a) * rb);
                float rs = rb * R(.72f, .9f);
                ring1[i] = new Vector3(Mathf.Cos(a) * rs, shoulder + R(-.05f, .05f), Mathf.Sin(a) * rs);
            }
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int n = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(new Vector2(0f, a.y)); uvs.Add(new Vector2(.5f, b.y)); uvs.Add(new Vector2(1f, c.y));
                tris.Add(n); tris.Add(n + 1); tris.Add(n + 2);
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                // 옆면 (두 삼각형) — 바깥을 보게
                Tri(ring0[i], ring1[i], ring1[j]);
                Tri(ring0[i], ring1[j], ring0[j]);
                // 끝
                Tri(ring1[i], tip, ring1[j]);
            }
            var mesh = new Mesh { name = "Ice crystal" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // 감는 방향이 안쪽을 보면 뒤집는다 (옆면 하나로 확인)
            var n0 = mesh.normals[0];
            var mid = (ring0[0] + ring1[0]) * .5f;
            if (Vector3.Dot(n0, new Vector3(mid.x, 0f, mid.z)) < 0f)
            {
                for (int i = 0; i < tris.Count; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
