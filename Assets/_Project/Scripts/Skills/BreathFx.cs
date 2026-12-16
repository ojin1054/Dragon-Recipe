using UnityEngine;

namespace DragonRecipe.Skills
{
    /// <summary>
    /// 브레스 모습: 입에서 뻗는 기둥(<see cref="TorrentSurface"/>), 기둥을 따라 날아가는 입자, 닿은 자리에서 터지는 입자.
    /// 속성마다 다르게 그린다 (R-376). 퍼지는 넓이는 모두 판정 반경(<see cref="SkillRules.WaterHitRadius"/>)을 따른다.
    /// - 물: 물방울과 물보라 안개, 닿으면 물보라가 반구로 터짐
    /// - 불: 흰 속불이 주황·빨강으로 식으며 끝에서 검은 연기로, 불똥이 튐. 닿으면 불덩이가 솟고 불똥이 흩어짐
    /// - 바람: 나선으로 감기는 바람 줄기, 나뭇잎이 휩쓸려 감. 닿으면 바람이 땅을 쓸며 고리로 퍼짐
    /// - 땅: 흙먼지 기둥 속에 돌덩이가 날아가 떨어져 구름. 닿으면 흙먼지가 피어오르고 돌이 튀어 오름
    /// </summary>
    internal sealed class BreathFx
    {
        readonly GameObject _root;
        readonly ParticleSystem _main;   // 물방울·불꽃·바람 줄기·흙먼지
        readonly ParticleSystem _accent; // 불똥·나뭇잎·돌덩이 (물은 없음)
        readonly TorrentSurface _surface;
        readonly float _mainRate, _accentRate;
        float _remainder, _accentRemainder;
        int _sequence;
        Vector3 _previousOrigin, _previousDirection;
        bool _emitting;
        Color _tint;

        public BreathElement Element { get; }

        // 속성별 색
        static readonly Color FireCore = new Color(1f, .93f, .62f), FireFlame = new Color(1f, .46f, .1f);
        static readonly Color Ember = new Color(1f, .62f, .22f);
        static readonly Color WindStreak = new Color(.88f, .98f, 1f), WindTint = new Color(.62f, .9f, .84f);
        // 얼음 (예전 땅, R-428): 서리 안개와 얼음 조각
        static readonly Color Frost = new Color(.86f, .95f, 1f), FrostDeep = new Color(.52f, .74f, .94f);
        static readonly Color IceShard = new Color(.74f, .92f, 1f);
        static readonly Color[] Leaves = { new Color(.45f, .74f, .26f), new Color(.68f, .82f, .3f), new Color(.33f, .6f, .24f), new Color(.86f, .7f, .27f) };

        public BreathFx(Transform owner, BreathElement element)
        {
            Element = element;
            _root = new GameObject(element + " breath");
            _root.transform.SetParent(owner, false);
            var skin = new GameObject("Breath column");
            skin.transform.SetParent(_root.transform, false);
            _surface = skin.AddComponent<TorrentSurface>();
            _surface.Element = element;
            _main = NewSystem(_root.transform, "Breath particles");
            _mainRate = element switch { BreathElement.Fire => 560f, BreathElement.Wind => 430f, BreathElement.Ice => 330f, _ => 760f };
            SetupMain();
            if (element != BreathElement.Water)
            {
                _accent = NewSystem(_root.transform, element switch { BreathElement.Fire => "Embers", BreathElement.Wind => "Leaves", _ => "Ice shards" });
                _accentRate = element switch { BreathElement.Fire => 190f, BreathElement.Wind => 46f, _ => 64f };
                SetupAccent();
            }
        }

        public void Dispose()
        {
            if (_root) Object.Destroy(_root);
        }

        static ParticleSystem NewSystem(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.playOnAwake = false;
            main.maxParticles = 2048;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            return ps;
        }

        static void Collide(ParticleSystem ps, float radius, float bounce, float dampen, float loss)
        {
            // 줄기 가운데는 바위를 비켜 가도 옆으로 퍼진 입자는 걸릴 수 있다
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.collidesWith = Physics.DefaultRaycastLayers;
            collision.enableDynamicColliders = true;
            collision.radiusScale = radius;
            collision.bounce = bounce;
            collision.dampen = dampen;
            collision.lifetimeLoss = loss;
        }

        static void Fade(ParticleSystem ps, Gradient g)
        {
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = g;
        }

        static Gradient Ramp((Color c, float t)[] colors, (float a, float t)[] alphas)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) ck[i] = new GradientColorKey(colors[i].c, colors[i].t);
            var ak = new GradientAlphaKey[alphas.Length];
            for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i].a, alphas[i].t);
            g.SetKeys(ck, ak);
            return g;
        }

        static void Grow(ParticleSystem ps, float from, float peak, float end)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, from), new Keyframe(.55f, peak), new Keyframe(1f, end)));
        }

        static void Style(ParticleSystemRenderer r, float style, Material material = null)
        {
            r.sharedMaterial = material ? material : SkillFx.RibbonMaterial;
            var block = new MaterialPropertyBlock();
            block.SetFloat("_BreathStyle", style);
            r.SetPropertyBlock(block);
        }

        void SetupMain()
        {
            var r = _main.GetComponent<ParticleSystemRenderer>();
            var white = (Color.white, 0f);
            switch (Element)
            {
                case BreathElement.Fire:
                    // 흰 속불 → 주황 → 빨강 → 검은 연기. 불꽃은 날아가며 부풀어 오른다
                    Fade(_main, Ramp(new[] { (new Color(1f, 1f, .9f), 0f), (new Color(1f, .78f, .34f), .14f), (new Color(1f, .4f, .08f), .38f),
                            (new Color(.62f, .13f, .04f), .62f), (new Color(.13f, .11f, .1f), .86f), (new Color(.1f, .09f, .09f), 1f) },
                        new[] { (.0f, 0f), (.95f, .05f), (.9f, .45f), (.55f, .78f), (0f, 1f) }));
                    Grow(_main, .25f, .9f, 1.25f);
                    Style(r, 7f); // 흰 점이 박힌 공이 아니라 가장자리가 흩어지는 불길 덩어리
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    Collide(_main, .3f, .05f, .6f, .1f);
                    break;
                case BreathElement.Wind:
                    // 길게 늘어난 바람 줄기
                    Fade(_main, Ramp(new[] { white, (Color.white, 1f) }, new[] { (0f, 0f), (.75f, .12f), (.5f, .7f), (0f, 1f) }));
                    Style(r, 0f);
                    r.renderMode = ParticleSystemRenderMode.Stretch;
                    r.velocityScale = .014f;
                    r.lengthScale = 2.4f;
                    break;
                case BreathElement.Ice:
                    // 서리 안개: 뭉게뭉게 퍼지며 커진다
                    Fade(_main, Ramp(new[] { white, (Color.white, 1f) }, new[] { (0f, 0f), (.8f, .08f), (.6f, .55f), (0f, 1f) }));
                    Grow(_main, .3f, .85f, 1.2f);
                    Style(r, 7f);
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    Collide(_main, .25f, .05f, .5f, .05f);
                    break;
                default:
                    Fade(_main, Ramp(new[] { white, (Color.white, 1f) }, new[] { (1f, 0f), (.85f, .32f), (.48f, .76f), (0f, 1f) }));
                    Style(r, 7f);
                    r.renderMode = ParticleSystemRenderMode.Stretch;
                    r.velocityScale = .002f;
                    r.lengthScale = 1.1f;
                    Collide(_main, .2f, .12f, .35f, .25f);
                    break;
            }
        }

        static Material _glow, _rock;
        static Mesh _rockMesh;

        void SetupAccent()
        {
            var r = _accent.GetComponent<ParticleSystemRenderer>();
            var main = _accent.main;
            switch (Element)
            {
                case BreathElement.Fire:
                    // 불똥: 빛을 더하는(가산) 작은 점이 길게 끌리며 날아오른다
                    if (!_glow)
                    {
                        _glow = new Material(SkillFx.RibbonMaterial) { name = "Breath embers" };
                        _glow.SetFloat("_DstBlend", 1f);
                    }
                    Style(r, 12f, _glow);
                    r.renderMode = ParticleSystemRenderMode.Stretch;
                    r.velocityScale = .02f;
                    r.lengthScale = 1.4f;
                    main.gravityModifier = -.25f;
                    Fade(_accent, Ramp(new[] { (new Color(1f, .95f, .7f), 0f), (Ember, .4f), (new Color(.9f, .25f, .05f), 1f) },
                        new[] { (1f, 0f), (1f, .6f), (0f, 1f) }));
                    break;
                case BreathElement.Wind:
                    // 나뭇잎: 빙글빙글 돌며 휩쓸려 간다
                    Style(r, 10f);
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    main.gravityModifier = .06f;
                    Fade(_accent, Ramp(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (1f, .08f), (1f, .75f), (0f, 1f) }));
                    break;
                default:
                    // 돌덩이: 울퉁불퉁한 돌 메시가 구르며 날아가 떨어지고 땅에서 튄다
                    if (!_rock) _rock = new Material(Resources.Load<Shader>("Shaders/BreathRock")) { name = "Breath rocks" };
                    if (!_rockMesh) _rockMesh = RockMesh();
                    r.sharedMaterial = _rock;
                    r.renderMode = ParticleSystemRenderMode.Mesh;
                    r.mesh = _rockMesh;
                    r.alignment = ParticleSystemRenderSpace.World;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    main.startRotation3D = true;
                    main.gravityModifier = 1.4f;
                    Collide(_accent, .5f, .35f, .25f, 0f);
                    Fade(_accent, Ramp(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (1f, 0f), (1f, .9f), (0f, 1f) }));
                    var shrink = _accent.sizeOverLifetime;
                    shrink.enabled = true;
                    shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.85f, 1f), new Keyframe(1f, 0f)));
                    break;
            }
        }

        /// <summary>울퉁불퉁한 돌 (잘게 나눈 정이십면체를 고르지 않게 부풀림, 윤곽은 둥글게)</summary>
        internal static Mesh RockMesh()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new System.Collections.Generic.List<Vector3> {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            var f = new System.Collections.Generic.List<int> {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int level = 0; level < 2; level++)
            {
                var mid = new System.Collections.Generic.Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(key, out int i)) return i;
                    v.Add((v[a] + v[b]) * .5f);
                    return mid[key] = v.Count - 1;
                }
                var next = new System.Collections.Generic.List<int>(f.Count * 4);
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = next;
            }
            for (int i = 0; i < v.Count; i++)
            {
                var n = v[i].normalized;
                // 몇 개의 큰 혹과 잔 굴곡: 납작하고 길쭉한 돌
                float bump = .16f * Mathf.Sin(n.x * 3.1f + 1.3f) * Mathf.Sin(n.y * 2.7f + .4f)
                    + .1f * Mathf.Sin(n.z * 5.3f + n.x * 2.1f) + .05f * Mathf.Sin(n.y * 9.7f - n.z * 6.1f);
                v[i] = Vector3.Scale(n * (.5f + bump * .5f), new Vector3(1.15f, .78f, 1f));
            }
            var mesh = new Mesh { name = "Breath rock" };
            mesh.SetVertices(v);
            mesh.SetTriangles(f, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Stop()
        {
            if (!_emitting) return;
            _surface.EndCast(_main, _tint);
            _main.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            if (_accent) _accent.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            _emitting = false;
            _remainder = _accentRemainder = 0f;
        }

        Color Tint(Color color) => Element switch
        {
            BreathElement.Fire => FireFlame,
            BreathElement.Wind => WindStreak,
            BreathElement.Ice => Frost,
            _ => color,
        };

        public void Emit(Vector3 origin, Vector3 direction, float speed, float range, float fullRange, float width, Color color, float dt)
        {
            if (dt <= 0f) return;
            if (range <= 0f) { Stop(); return; }
            _tint = Tint(color);
            _surface.Feed(origin, direction, speed, range, fullRange, width);
            if (!_emitting)
            {
                _main.Play(false);
                if (_accent) _accent.Play(false);
                _previousOrigin = origin;
                _previousDirection = direction;
                _emitting = true;
            }
            float endRadius = SkillRules.WaterHitRadius(width, 1f);
            float total = _remainder + dt * _mainRate;
            int count = Mathf.FloorToInt(total);
            for (int i = 0; i < count; i++)
            {
                float age = (total - i - 1f) / _mainRate;
                float fraction = Mathf.Clamp01(1f - age / dt);
                EmitMain(origin, direction, speed, range, fullRange, endRadius, color, age, fraction);
            }
            _remainder = total - count;
            if (_accent)
            {
                float extra = _accentRemainder + dt * _accentRate;
                int n = Mathf.FloorToInt(extra);
                for (int i = 0; i < n; i++)
                {
                    float age = (extra - i - 1f) / _accentRate;
                    float fraction = Mathf.Clamp01(1f - age / dt);
                    EmitAccent(origin, direction, speed, range, fullRange, endRadius, age, fraction);
                }
                _accentRemainder = extra - n;
            }
            _previousOrigin = origin;
            _previousDirection = direction;
        }

        void Frame(Vector3 direction, float fraction, out Vector3 forward, out Vector3 side, out Vector3 swirl, out float radius, out float variation)
        {
            float a = _sequence * 2.39996f;
            radius = Mathf.Repeat(_sequence * .618034f, 1f);
            variation = Mathf.Repeat(_sequence * .7548777f, 1f);
            _sequence++;
            forward = Vector3.Slerp(_previousDirection, direction, fraction);
            var frame = Quaternion.LookRotation(forward);
            side = frame * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            swirl = frame * new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f);
        }

        void EmitMain(Vector3 origin, Vector3 direction, float speed, float range, float fullRange, float endRadius, Color color, float age, float fraction)
        {
            Frame(direction, fraction, out var forward, out var side, out var swirl, out float radius, out float variation);
            // 나팔처럼 끝으로 갈수록 판정 반경(WaterHitRadius)까지 퍼진다 (R-369)
            float spread = Mathf.Sqrt(radius) * endRadius / fullRange;
            Vector3 start = Vector3.Lerp(_previousOrigin, origin, fraction);
            var p = new ParticleSystem.EmitParams();
            switch (Element)
            {
                case BreathElement.Fire:
                {
                    // 가운데일수록 빠르고 뜨겁다. 바깥 불꽃은 조금 늦게 따라와 너울거린다
                    float pace = Mathf.Lerp(1f, .82f, radius);
                    Vector3 velocity = speed * pace * (forward + side * spread * .85f);
                    float life = range / (speed * pace) - age;
                    if (life <= 0f) return;
                    p.position = start + velocity * age;
                    p.velocity = velocity;
                    p.startLifetime = life * Mathf.Lerp(1f, 1.12f, variation);
                    p.startSize = Mathf.Lerp(.55f, 1.05f, variation) * Mathf.Lerp(.3f, .62f, Mathf.Sqrt(radius)) * endRadius * (range / fullRange);
                    p.startColor = new Color(1f, 1f, 1f, Mathf.Lerp(.55f, .8f, variation));
                    p.rotation = variation * 360f;
                    break;
                }
                case BreathElement.Wind:
                {
                    // 바깥으로 퍼지면서 둘레를 따라 비스듬히 감긴다 (나선)
                    Vector3 velocity = speed * (forward + side * spread * .9f + swirl * (.07f + .1f * radius));
                    float life = range / speed - age;
                    if (life <= 0f) return;
                    p.position = start + velocity * age + side * (radius * 1.2f);
                    p.velocity = velocity;
                    p.startLifetime = life;
                    p.startSize = Mathf.Lerp(.18f, .5f, variation) * (1f + 1.4f * radius);
                    Color c = Color.Lerp(WindStreak, WindTint, variation * .6f);
                    c.a = Mathf.Lerp(.35f, .7f, 1f - radius);
                    p.startColor = c;
                    break;
                }
                case BreathElement.Ice:
                {
                    // 서리 안개는 무거워 조금 느리게 가고, 가운데 짙은 냉기 · 바깥 옅은 서리
                    float pace = Mathf.Lerp(.95f, .8f, radius);
                    Vector3 velocity = speed * pace * (forward + side * spread * .8f);
                    float life = range / (speed * pace) - age;
                    if (life <= 0f) return;
                    p.position = start + velocity * age;
                    p.velocity = velocity;
                    p.startLifetime = life * Mathf.Lerp(1f, 1.25f, variation);
                    p.startSize = Mathf.Lerp(.5f, 1f, variation) * Mathf.Lerp(.25f, .55f, Mathf.Sqrt(radius)) * endRadius * (range / fullRange);
                    Color c = Color.Lerp(FrostDeep, Frost, radius * .7f + variation * .3f);
                    c.a = Mathf.Lerp(.75f, .45f, radius);
                    p.startColor = c;
                    p.rotation = variation * 360f;
                    break;
                }
                default:
                {
                    bool mist = (_sequence % 3) == 0;
                    Vector3 velocity = speed * (forward + side * spread);
                    Color tint = Color.Lerp(color, Color.white, .15f + .65f * variation);
                    tint.a = mist ? .29f : .86f;
                    float life = range / speed - age;
                    if (life <= 0f) return;
                    p.position = start + velocity * age;
                    p.velocity = velocity;
                    p.startLifetime = life;
                    p.startColor = tint;
                    p.startSize = mist ? Mathf.Lerp(1.1f, 2.2f, variation) * 1.6f : Mathf.Lerp(.16f, .63f, variation);
                    break;
                }
            }
            _main.Emit(p, 1);
        }

        void EmitAccent(Vector3 origin, Vector3 direction, float speed, float range, float fullRange, float endRadius, float age, float fraction)
        {
            Frame(direction, fraction, out var forward, out var side, out var swirl, out float radius, out float variation);
            float spread = Mathf.Sqrt(radius) * endRadius / fullRange;
            Vector3 start = Vector3.Lerp(_previousOrigin, origin, fraction);
            var p = new ParticleSystem.EmitParams();
            switch (Element)
            {
                case BreathElement.Fire:
                {
                    float pace = Mathf.Lerp(.75f, 1.05f, variation);
                    Vector3 velocity = speed * pace * (forward + side * spread * 1.05f) + swirl * (8f * (variation - .5f));
                    float life = range / (speed * pace) * Mathf.Lerp(.55f, 1.1f, radius) - age;
                    if (life <= 0f) return;
                    p.position = start + velocity * age;
                    p.velocity = velocity;
                    p.startLifetime = life;
                    p.startSize = Mathf.Lerp(.18f, .5f, variation);
                    p.startColor = Color.white;
                    break;
                }
                case BreathElement.Wind:
                {
                    // 잎은 바람보다 느리게, 감기며 따라간다
                    float pace = Mathf.Lerp(.45f, .7f, variation);
                    Vector3 velocity = speed * pace * (forward + side * spread * .9f) + swirl * (speed * .06f);
                    float life = Mathf.Min(2.2f, range / (speed * pace)) - age;
                    if (life <= 0f) return;
                    p.position = start + velocity * age + side * (.6f + radius);
                    p.velocity = velocity;
                    p.startLifetime = life;
                    p.startSize = Mathf.Lerp(.7f, 1.5f, variation);
                    p.startColor = Leaves[_sequence % Leaves.Length];
                    p.rotation = variation * 360f;
                    p.angularVelocity = Mathf.Lerp(-540f, 540f, radius);
                    break;
                }
                default:
                {
                    // 얼음 조각은 조금 느리게 날아가 무게로 떨어진다. 가늘고 길쭉한 결정 모양
                    float pace = Mathf.Lerp(.6f, .85f, variation);
                    Vector3 velocity = speed * pace * (forward + side * spread * .55f) + Vector3.up * (4f * radius);
                    float life = range / (speed * pace) + .9f - age;
                    if (life <= 0f) return;
                    p.position = start + velocity * age + side * (radius * 1.5f);
                    p.velocity = velocity;
                    p.startLifetime = life;
                    float size = Mathf.Lerp(.45f, 1.7f, variation * variation);
                    p.startSize3D = new Vector3(size * .5f, size * Mathf.Lerp(1.3f, 1.8f, radius), size * .5f);
                    p.startColor = Color.Lerp(IceShard, FrostDeep, radius * .6f);
                    p.rotation3D = new Vector3(variation * 360f, radius * 360f, (variation + radius) * 180f);
                    p.angularVelocity3D = new Vector3(Mathf.Lerp(-400f, 400f, radius), Mathf.Lerp(-300f, 300f, variation), 120f);
                    break;
                }
            }
            _accent.Emit(p, 1);
        }

        /// <summary>
        /// 브레스가 닿은 자리 (R-370). <paramref name="radius"/>는 그 자리 판정 반경이라 터지는 크기가 맞는 범위를 따른다
        /// </summary>
        public void Splash(Vector3 at, Vector3 normal, Vector3 incoming, float radius, float strength, Color color)
        {
            Vector3 along = Vector3.ProjectOnPlane(incoming, normal);
            Vector3 tangent = along.sqrMagnitude > .001f ? along.normalized :
                Vector3.Cross(normal, Mathf.Abs(normal.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 side = Vector3.Cross(normal, tangent);
            float power = Mathf.Lerp(.6f, 1f, strength);
            switch (Element)
            {
                case BreathElement.Fire: FireSplash(at, normal, along, tangent, side, radius, power); return;
                case BreathElement.Wind: WindSplash(at, normal, along, tangent, side, radius, power); return;
                case BreathElement.Ice: IceSplash(at, normal, along, tangent, side, radius, power); return;
            }
            Color foamTint = Color.Lerp(color, Color.white, .8f);
            Color dropTint = Color.Lerp(color, Color.white, .45f);
            for (int i = 0; i < 90; i++)
            {
                Burst(tangent, side, out var radial, out float u, out float v);
                float up = Mathf.Lerp(.25f, 1.2f, u);
                Vector3 burst = (radial + normal * up + along * .5f).normalized;
                bool mist = i % 4 == 0;
                _main.Emit(mist
                    ? new ParticleSystem.EmitParams {
                        position = at + normal * .5f + burst * 1.5f,
                        velocity = burst * (radius * (.6f + .4f * v)) * power,
                        startLifetime = .6f + .25f * u,
                        startSize = Mathf.Lerp(7f, 14f, v),
                        startColor = new Color(foamTint.r, foamTint.g, foamTint.b, .6f) }
                    : new ParticleSystem.EmitParams {
                        position = at + normal * .8f,
                        velocity = burst * (radius * (1.6f + 1f * v)) * power,
                        startLifetime = .45f + .25f * u,
                        startSize = Mathf.Lerp(.5f, 1.4f, v),
                        startColor = Color.Lerp(dropTint, Color.white, u * .4f) }, 1);
            }
        }

        void Burst(Vector3 tangent, Vector3 side, out Vector3 radial, out float u, out float v)
        {
            _sequence++;
            float a = _sequence * 2.39996f;
            u = Mathf.Repeat(_sequence * .618034f, 1f);
            v = Mathf.Repeat(_sequence * .7548777f, 1f);
            radial = tangent * Mathf.Cos(a) + side * Mathf.Sin(a);
        }

        /// <summary>불: 닿은 자리에서 불덩이가 솟아 부풀고, 불똥이 사방으로 흩어진다</summary>
        void FireSplash(Vector3 at, Vector3 normal, Vector3 along, Vector3 tangent, Vector3 side, float radius, float power)
        {
            for (int i = 0; i < 46; i++)
            {
                Burst(tangent, side, out var radial, out float u, out float v);
                Vector3 dir = (radial * Mathf.Lerp(.5f, 1.1f, v) + normal * Mathf.Lerp(.35f, 1.4f, u) + along * .4f).normalized;
                _main.Emit(new ParticleSystem.EmitParams {
                    position = at + normal * 1f + radial * (radius * .15f * v),
                    velocity = dir * (radius * Mathf.Lerp(.5f, 1.1f, v)) * power,
                    startLifetime = Mathf.Lerp(.5f, .95f, u),
                    startSize = radius * Mathf.Lerp(.3f, .6f, v) * power,
                    startColor = Color.Lerp(Color.white, FireCore, u),
                    rotation = u * 360f }, 1);
            }
            for (int i = 0; i < 40; i++)
            {
                Burst(tangent, side, out var radial, out float u, out float v);
                Vector3 dir = (radial + normal * Mathf.Lerp(.4f, 1.6f, u) + along * .3f).normalized;
                _accent.Emit(new ParticleSystem.EmitParams {
                    position = at + normal * .6f,
                    velocity = dir * (radius * Mathf.Lerp(1.4f, 2.6f, v)) * power,
                    startLifetime = Mathf.Lerp(.4f, .9f, u),
                    startSize = Mathf.Lerp(.25f, .6f, v),
                    startColor = Color.white }, 1);
            }
        }

        /// <summary>바람: 닿은 자리에서 바람이 땅을 납작하게 쓸며 고리로 퍼지고, 잎이 날려 오른다</summary>
        void WindSplash(Vector3 at, Vector3 normal, Vector3 along, Vector3 tangent, Vector3 side, float radius, float power)
        {
            for (int i = 0; i < 80; i++)
            {
                Burst(tangent, side, out var radial, out float u, out float v);
                // 둘레를 따라 비스듬히 돌며 바깥으로 (소용돌이)
                Vector3 curl = Vector3.Cross(normal, radial);
                Vector3 dir = (radial + curl * .45f + normal * Mathf.Lerp(.02f, .25f, u) + along * .3f).normalized;
                Color c = Color.Lerp(WindStreak, WindTint, v * .5f);
                c.a = Mathf.Lerp(.45f, .8f, u);
                _main.Emit(new ParticleSystem.EmitParams {
                    position = at + normal * Mathf.Lerp(.4f, 2.5f, u) + radial * (radius * .1f),
                    velocity = dir * (radius * Mathf.Lerp(1.6f, 2.6f, v)) * power,
                    startLifetime = Mathf.Lerp(.35f, .6f, u),
                    startSize = Mathf.Lerp(.35f, .9f, v),
                    startColor = c }, 1);
            }
            for (int i = 0; i < 10; i++)
            {
                Burst(tangent, side, out var radial, out float u, out float v);
                Vector3 dir = (radial * .7f + normal * Mathf.Lerp(.8f, 1.5f, u) + Vector3.Cross(normal, radial) * .4f).normalized;
                _accent.Emit(new ParticleSystem.EmitParams {
                    position = at + normal * .5f + radial * (radius * .3f * v),
                    velocity = dir * (radius * Mathf.Lerp(.35f, .6f, v)) * power,
                    startLifetime = Mathf.Lerp(1.1f, 1.8f, u),
                    startSize = Mathf.Lerp(.7f, 1.4f, v),
                    startColor = Leaves[i % Leaves.Length],
                    rotation = u * 360f,
                    angularVelocity = Mathf.Lerp(-600f, 600f, v) }, 1);
            }
        }

        /// <summary>땅: 닿은 자리에서 흙먼지가 뭉게뭉게 피어오르고, 돌이 튀어 올랐다 떨어진다</summary>
        void IceSplash(Vector3 at, Vector3 normal, Vector3 along, Vector3 tangent, Vector3 side, float radius, float power)
        {
            for (int i = 0; i < 44; i++)
            {
                Burst(tangent, side, out var radial, out float u, out float v);
                Vector3 dir = (radial + normal * Mathf.Lerp(.15f, .9f, u) + along * .45f).normalized;
                Color c = Color.Lerp(FrostDeep, Frost, v);
                c.a = Mathf.Lerp(.5f, .8f, u);
                _main.Emit(new ParticleSystem.EmitParams {
                    position = at + normal * 1.2f + radial * (radius * .1f),
                    velocity = dir * (radius * Mathf.Lerp(.45f, .95f, v)) * power,
                    startLifetime = Mathf.Lerp(.8f, 1.3f, u),
                    startSize = radius * Mathf.Lerp(.25f, .5f, v) * power,
                    startColor = c,
                    rotation = v * 360f }, 1);
            }
            for (int i = 0; i < 12; i++)
            {
                Burst(tangent, side, out var radial, out float u, out float v);
                Vector3 dir = (radial * Mathf.Lerp(.4f, .9f, v) + normal * Mathf.Lerp(.9f, 1.6f, u) + along * .3f).normalized;
                float size = Mathf.Lerp(.6f, 1.8f, v * v);
                _accent.Emit(new ParticleSystem.EmitParams {
                    position = at + normal * 1f,
                    velocity = dir * Mathf.Lerp(9f, 18f, u) * power,
                    startLifetime = Mathf.Lerp(1.4f, 2f, v),
                    startSize3D = new Vector3(size * .5f, size * 1.6f, size * .5f),
                    startColor = Color.Lerp(IceShard, FrostDeep, u * .5f),
                    rotation3D = new Vector3(u * 360f, v * 360f, 0f),
                    angularVelocity3D = new Vector3(Mathf.Lerp(-500f, 500f, u), 200f, Mathf.Lerp(-300f, 300f, v)) }, 1);
            }
        }
    }
}
