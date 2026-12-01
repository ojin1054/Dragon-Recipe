using System.Collections.Generic;
using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// [임시 풍경] 먼 둥지마다 멀리서도 보이는 랜드마크. 화살표 대신 "저기 뭔가 있다"는 풍경으로 둥지를 찾게 한다.
    /// - 안개 숲: 거대한 고목과 그 둘레를 맴도는 정령 빛, 우듬지에서 피어오르는 안개
    /// - 거울 호수: 돌 아치 아래 떠 있는 물의 구슬, 솟구치는 물보라
    /// - 불꽃 봉우리: 연기를 뿜고 불티가 튀는 화산
    /// - 달빛 고원: 하늘에 떠서 도는 큰 수정과 그 둘레의 조각들
    /// 모두 위로 피어오르는 기둥(안개·물보라·연기·빛가루)이 폭풍 구름 위로 솟고, 하늘에 새 떼가 맴돈다.
    /// 둥지는 랜드마크 바로 앞 바위산 위에 있다. 찾으면 둥지의 화로에 불이 붙고, 피어오르는 기둥이 금빛을 띤다.
    /// 랜드마크 셰이더(LandmarkHaze)는 멀리서 안개에 완전히 묻히지 않아 1km 밖에서도 실루엣이 보인다.
    /// </summary>
    public class NestLandmark : MonoBehaviour
    {
        /// <summary>랜드마크가 둥지 뒤(고향 쪽)로 떨어진 거리 (생김새마다 조금씩 다름)</summary>
        public const float BehindNest = 75f;
        /// <summary>이보다 멀면 움직임을 멈춘다 (카메라 먼 클립 밖)</summary>
        const float AnimateDistance = 1700f;

        static readonly Color Gold = new Color(1f, 0.8f, 0.35f);

        public NestSite Site { get; private set; }
        public bool Discovered { get; private set; }
        /// <summary>피어오르는 기둥 꼭대기 높이 (땅에서)</summary>
        public float PlumeTop { get; private set; }
        /// <summary>화로 불 (찾으면 켜진다)</summary>
        public IReadOnlyList<Transform> Flames => _flames;

        struct Puff
        {
            public Transform t;
            public float phase, sway;
        }

        struct Orbiter
        {
            public Transform t;
            public float radius, height, speed, phase, bob;
            public Vector3 spin;
        }

        struct Bird
        {
            public Transform t, wingL, wingR;
            public float radius, height, speed, phase;
        }

        class Ember
        {
            public Transform t;
            public Vector3 vel;
            public float wait;
        }

        readonly List<Puff> _puffs = new List<Puff>();
        readonly List<Orbiter> _orbiters = new List<Orbiter>();
        readonly List<Bird> _birds = new List<Bird>();
        readonly List<Ember> _embers = new List<Ember>();
        readonly List<Transform> _flames = new List<Transform>();
        readonly List<(Transform t, Vector3 axis, float speed, float bob, Vector3 home)> _spinners = new List<(Transform, Vector3, float, float, Vector3)>();

        Vector3 _plumeBase;
        float _plumeHeight, _plumeSize0, _plumeSize1, _plumeSpeed;
        Material _plumeMat;
        Color _plumeColor;
        Vector3 _crater;
        Transform _ring;
        float _flash;
        Material _ringMat;
        Material _fallback;
        Camera _cam;

        // ───────── 세우기 ─────────

        /// <summary>둥지 하나의 랜드마크를 세운다 (fallback = 셰이더를 못 찾을 때 쓸 바탕 머티리얼)</summary>
        public static NestLandmark Build(NestSite site, Transform parent, Material fallback)
        {
            var go = new GameObject("Landmark_" + site.id);
            go.transform.SetParent(parent, false);
            var lm = go.AddComponent<NestLandmark>();
            lm.Site = site;
            lm._fallback = fallback;
            lm.Setup();
            return lm;
        }

        /// <summary>랜드마크가 서는 땅 자리: 둥지 바위산 뒤 (고향 쪽)</summary>
        public static Vector3 GroundSpot(NestSite site, float behind = BehindNest)
        {
            var p = site.nestFloor - site.Forward * behind;
            return new Vector3(p.x, 0f, p.z);
        }

        void Setup()
        {
            var rng = new System.Random((Site.id + "_landmark").GetHashCode() & 0x7fffffff);
            switch (Site.biome)
            {
                case NestBiome.MistForest: BuildGreatTree(rng); break;
                case NestBiome.MirrorLake: BuildWaterArch(rng); break;
                case NestBiome.EmberPeak: BuildVolcano(rng); break;
                default: BuildFloatingCrystal(rng); break;
            }
            BuildBraziers();
            _ringMat = Mat(Gold, 1f, 0.3f, unique: true);
            _ring = Prim(PrimitiveType.Cylinder, "FoundRing", transform, Site.nestFloor + Vector3.up * 2f, new Vector3(6f, 0.05f, 6f), _ringMat, collider: false);
            _ring.gameObject.SetActive(false);
            SetDiscovered(false);
        }

        void BuildGreatTree(System.Random rng)
        {
            var at = GroundSpot(Site);
            transform.position = at;
            var bark = Mat(new Color(0.3f, 0.22f, 0.15f));
            var leaf = Mat(new Color(0.13f, 0.34f, 0.17f));
            var leaf2 = Mat(new Color(0.18f, 0.42f, 0.2f));
            var spirit = Mat(new Color(0.65f, 1f, 0.7f), 1f, 0.4f);

            Prim(PrimitiveType.Cylinder, "Trunk", transform, at + Vector3.up * 55f, new Vector3(16f, 55f, 16f), bark);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * 360f + R(rng, -15f, 15f);
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                var root = Prim(PrimitiveType.Cube, "Root", transform, at + dir * 11f + Vector3.up * 3f, new Vector3(5f, 7f, 18f), bark);
                root.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(22f, 0f, 0f);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * 360f + R(rng, -20f, 20f);
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                float y = R(rng, 78f, 100f);
                var branch = Prim(PrimitiveType.Cylinder, "Branch", transform, at + dir * 16f + Vector3.up * (y + 8f), new Vector3(4.5f, 18f, 4.5f), bark, collider: false);
                branch.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(50f, 0f, 0f);
            }
            for (int i = 0; i < 9; i++)
            {
                float a = R(rng, 0f, Mathf.PI * 2f);
                float r = i == 0 ? 0f : R(rng, 14f, 34f);
                float s = R(rng, 30f, 46f);
                var p = at + new Vector3(Mathf.Cos(a) * r, R(rng, 104f, 128f) - (r * 0.3f), Mathf.Sin(a) * r);
                Prim(PrimitiveType.Sphere, "Canopy", transform, p, new Vector3(s, s * 0.7f, s), i % 3 == 0 ? leaf2 : leaf, collider: false);
            }
            for (int i = 0; i < 12; i++)
                AddOrbiter(Prim(PrimitiveType.Sphere, "Spirit", transform, at, Vector3.one * R(rng, 1.8f, 3f), spirit, collider: false),
                    R(rng, 34f, 58f), R(rng, 70f, 135f), R(rng, 8f, 18f) * (rng.Next(2) == 0 ? 1f : -1f), R(rng, 0f, 360f), R(rng, 3f, 8f));

            Plume(at + Vector3.up * 125f, height: 215f, size0: 16f, size1: 44f, speed: 0.035f, color: new Color(0.86f, 0.93f, 0.88f), count: 14, glow: 0.35f);
            Birds(rng, 7, new Color(0.15f, 0.15f, 0.17f), 70f, 100f, 150f, 185f);
        }

        void BuildWaterArch(System.Random rng)
        {
            var at = GroundSpot(Site, 80f);
            transform.position = at;
            var fwd = Site.Forward;
            var side = new Vector3(fwd.z, 0f, -fwd.x);
            var rot = Quaternion.LookRotation(fwd);
            var stone = Mat(new Color(0.8f, 0.82f, 0.85f));
            var moss = Mat(new Color(0.45f, 0.62f, 0.5f));
            var water = Mat(new Color(0.45f, 0.78f, 1f), 0.85f, 0.4f);

            foreach (int s in new[] { -1, 1 })
            {
                Prim(PrimitiveType.Cube, "ArchPillar", transform, at + side * (30f * s) + Vector3.up * 46f, new Vector3(11f, 92f, 11f), stone).rotation = rot;
                Prim(PrimitiveType.Cube, "ArchFoot", transform, at + side * (30f * s) + Vector3.up * 4f, new Vector3(16f, 8f, 16f), moss).rotation = rot;
            }
            Prim(PrimitiveType.Cube, "ArchTop", transform, at + Vector3.up * 96f, new Vector3(82f, 10f, 14f), stone).rotation = Quaternion.LookRotation(side) * Quaternion.Euler(0f, 90f, 0f);
            Prim(PrimitiveType.Cube, "ArchCrown", transform, at + Vector3.up * 104f, new Vector3(24f, 6f, 12f), moss).rotation = Quaternion.LookRotation(side) * Quaternion.Euler(0f, 90f, 0f);
            // 둘레의 선돌
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                var p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 52f;
                float h = R(rng, 12f, 24f);
                Prim(PrimitiveType.Cube, "StandingStone", transform, p + Vector3.up * (h * 0.45f), new Vector3(4f, h, 3f), stone)
                    .rotation = Quaternion.Euler(R(rng, -6f, 6f), a * Mathf.Rad2Deg, R(rng, -6f, 6f));
            }
            // 아치 아래 떠 있는 물의 구슬과 그 둘레를 도는 물방울
            var orb = Prim(PrimitiveType.Sphere, "WaterOrb", transform, at + Vector3.up * 62f, Vector3.one * 20f, water, collider: false);
            _spinners.Add((orb, Vector3.up, 20f, 3f, orb.position));
            for (int i = 0; i < 10; i++)
                AddOrbiter(Prim(PrimitiveType.Sphere, "Droplet", transform, at, Vector3.one * R(rng, 1.6f, 2.6f), water, collider: false),
                    R(rng, 15f, 22f), R(rng, 52f, 74f), R(rng, 30f, 50f), i * 36f, R(rng, 2f, 5f));

            Plume(at + Vector3.up * 72f, height: 250f, size0: 10f, size1: 34f, speed: 0.05f, color: new Color(0.88f, 0.95f, 1f), count: 14, glow: 0.5f);
            Birds(rng, 8, new Color(0.95f, 0.95f, 0.95f), 65f, 95f, 135f, 170f);
        }

        void BuildVolcano(System.Random rng)
        {
            var at = GroundSpot(Site, 105f);
            transform.position = at;
            var rock = Mat(new Color(0.19f, 0.15f, 0.14f));
            var rock2 = Mat(new Color(0.26f, 0.19f, 0.16f));
            var lava = Mat(new Color(1f, 0.45f, 0.1f), 1f, 0.35f);

            float[] widths = { 96f, 76f, 58f, 42f, 32f };
            float y = 0f;
            for (int i = 0; i < widths.Length; i++)
            {
                float h = i == widths.Length - 1 ? 10f : 20f;
                Prim(PrimitiveType.Cylinder, "Cone", transform, at + Vector3.up * (y + h * 0.5f), new Vector3(widths[i], h * 0.5f, widths[i]), i % 2 == 0 ? rock : rock2);
                y += h;
            }
            _crater = at + Vector3.up * (y + 0.6f);
            Prim(PrimitiveType.Cylinder, "Lava", transform, _crater, new Vector3(26f, 0.6f, 26f), lava, collider: false);
            // 비탈을 타고 흐르는 용암 줄기
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * 360f + R(rng, -20f, 20f);
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                float len = R(rng, 30f, 48f);
                var streak = Prim(PrimitiveType.Cube, "LavaStreak", transform, at + dir * 27f + Vector3.up * (y * 0.55f), new Vector3(3.5f, 2f, len), lava, collider: false);
                streak.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(38f, 0f, 0f);
            }
            for (int i = 0; i < 16; i++)
            {
                var t = Prim(PrimitiveType.Cube, "Ember", transform, _crater, Vector3.one * R(rng, 1.2f, 2.2f), lava, collider: false);
                _embers.Add(new Ember { t = t, wait = R(rng, 0f, 3f) });
                t.gameObject.SetActive(false);
            }

            Plume(_crater + Vector3.up * 4f, height: 260f, size0: 20f, size1: 62f, speed: 0.03f, color: new Color(0.27f, 0.24f, 0.24f), count: 16, glow: 0f);
            Birds(rng, 6, new Color(0.1f, 0.08f, 0.08f), 85f, 120f, 165f, 200f);
        }

        void BuildFloatingCrystal(System.Random rng)
        {
            var at = GroundSpot(Site, 80f);
            transform.position = at;
            var crystal = Mat(new Color(0.72f, 0.78f, 1f), 0.6f, 0.4f);
            var shard = Mat(new Color(0.62f, 0.55f, 0.95f), 0.4f, 0.5f);
            var stone = Mat(new Color(0.55f, 0.55f, 0.66f));

            // 땅에 박힌 수정 고리와 받침돌
            Prim(PrimitiveType.Cylinder, "Altar", transform, at + Vector3.up * 3f, new Vector3(30f, 3f, 30f), stone);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f;
                var p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 26f;
                float h = R(rng, 16f, 30f);
                Prim(PrimitiveType.Cube, "GroundShard", transform, p + Vector3.up * (h * 0.4f), new Vector3(4f, h, 4f), shard)
                    .rotation = Quaternion.Euler(R(rng, -18f, 18f), a * Mathf.Rad2Deg, R(rng, -18f, 18f));
            }
            // 떠 있는 큰 수정: 꼭짓점이 위아래를 보게 세운 정육면체를 위아래로 늘린다
            var big = Diamond("FloatingCrystal", at + Vector3.up * 130f, 22f, 2.4f, crystal);
            _spinners.Add((big, Vector3.up, 12f, 7f, big.position));
            for (int i = 0; i < 9; i++)
            {
                var small = Diamond("OrbitShard", at, R(rng, 3f, 5f), 2f, shard);
                AddOrbiter(small, R(rng, 32f, 46f), R(rng, 100f, 160f), R(rng, 10f, 20f), i * 40f, R(rng, 3f, 7f), new Vector3(0f, 60f, 0f));
            }

            Plume(at + Vector3.up * 160f, height: 170f, size0: 4f, size1: 12f, speed: 0.06f, color: new Color(0.85f, 0.85f, 1f), count: 16, glow: 0.9f);
            Birds(rng, 6, new Color(0.85f, 0.88f, 0.95f), 70f, 100f, 175f, 205f);
        }

        Transform Diamond(string name, Vector3 pos, float size, float stretch, Material mat)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(transform, false);
            holder.position = pos;
            holder.localScale = new Vector3(1f, stretch, 1f);
            var cube = Prim(PrimitiveType.Cube, "Body", holder, pos, Vector3.one * size, mat, collider: false);
            cube.localRotation = Quaternion.Euler(45f, 0f, 35.264f);
            cube.localScale = Vector3.one * size; // 부모가 늘어나 있으므로 한 번 더 맞춘다
            return holder;
        }

        /// <summary>둥지 양옆의 화로: 찾으면 불이 붙는다</summary>
        void BuildBraziers()
        {
            var fwd = Site.Forward;
            var side = new Vector3(fwd.z, 0f, -fwd.x);
            var stone = Mat(new Color(0.35f, 0.32f, 0.3f));
            var fire = Mat(new Color(1f, 0.6f, 0.15f), 1f, 0.3f);
            foreach (int s in new[] { -1, 1 })
            {
                var p = Site.nestFloor + side * (5.5f * s) - fwd * 1.5f;
                Prim(PrimitiveType.Cylinder, "Brazier", transform, p + Vector3.up * 0.9f, new Vector3(1.4f, 0.9f, 1.4f), stone, collider: false);
                var flame = Prim(PrimitiveType.Cube, "Flame", transform, p + Vector3.up * 2.4f, new Vector3(0.9f, 1.4f, 0.9f), fire, collider: false);
                _flames.Add(flame);
            }
        }

        /// <summary>랜드마크 위로 피어오르는 구름(연기) 덩이를 보일지. 둥지 근처에 둥근 구름이 떠 있는 게 거슬려 껐다</summary>
        public static bool ShowPlume = false;

        void Plume(Vector3 basePos, float height, float size0, float size1, float speed, Color color, int count, float glow)
        {
            _plumeBase = basePos;
            _plumeHeight = height;
            _plumeSize0 = size0;
            _plumeSize1 = size1;
            _plumeSpeed = speed;
            _plumeColor = color;
            _plumeMat = Mat(color, glow, 0.6f, unique: true);
            PlumeTop = basePos.y + height;
            if (!ShowPlume) return; // 랜드마크 위로 피어오르는 구름 덩이는 껐다 (요청으로 없앰)
            for (int i = 0; i < count; i++)
            {
                var t = Prim(PrimitiveType.Sphere, "Plume", transform, basePos, Vector3.one * size0, _plumeMat, collider: false);
                _puffs.Add(new Puff { t = t, phase = i / (float)count, sway = i * 1.7f });
            }
        }

        void Birds(System.Random rng, int count, Color color, float r0, float r1, float h0, float h1)
        {
            var mat = Mat(color);
            for (int i = 0; i < count; i++)
            {
                var bird = new GameObject("Bird").transform;
                bird.SetParent(transform, false);
                Prim(PrimitiveType.Cube, "Body", bird, Vector3.zero, new Vector3(0.8f, 0.6f, 2.4f), mat, collider: false).localPosition = Vector3.zero;
                var wl = WingOf(bird, -1, mat);
                var wr = WingOf(bird, 1, mat);
                _birds.Add(new Bird
                {
                    t = bird, wingL = wl, wingR = wr,
                    radius = R(rng, r0, r1), height = R(rng, h0, h1),
                    speed = R(rng, 0.12f, 0.2f) * (i % 3 == 0 ? -1f : 1f), phase = R(rng, 0f, Mathf.PI * 2f)
                });
            }
        }

        Transform WingOf(Transform bird, int side, Material mat)
        {
            var pivot = new GameObject(side < 0 ? "WingL" : "WingR").transform;
            pivot.SetParent(bird, false);
            var wing = Prim(PrimitiveType.Cube, "Wing", pivot, Vector3.zero, new Vector3(3.2f, 0.15f, 1.3f), mat, collider: false);
            wing.localPosition = new Vector3(1.6f * side, 0f, 0f);
            return pivot;
        }

        void AddOrbiter(Transform t, float radius, float height, float speed, float phaseDeg, float bob, Vector3 spin = default)
            => _orbiters.Add(new Orbiter { t = t, radius = radius, height = height, speed = speed, phase = phaseDeg, bob = bob, spin = spin });

        // ───────── 찾기 ─────────

        /// <summary>찾았는지에 따라 화로 불과 피어오르는 기둥 색을 맞춘다</summary>
        public void SetDiscovered(bool found)
        {
            Discovered = found;
            foreach (var f in _flames) f.gameObject.SetActive(found);
            if (_plumeMat) SetColor(_plumeMat, found ? Color.Lerp(_plumeColor, Gold, 0.45f) : _plumeColor);
        }

        /// <summary>찾은 순간: 둥지 둘레로 금빛 고리가 퍼지고 화로에 불이 붙는다</summary>
        public void Celebrate()
        {
            SetDiscovered(true);
            _flash = 1f;
            _ring.gameObject.SetActive(true);
        }

        // ───────── 움직임 ─────────

        void Update()
        {
            if (GamePause.IsPaused) return;
            if (!_cam) _cam = Camera.main;
            float dt = Time.deltaTime, time = Time.time;

            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt * 0.6f);
                float u = 1f - _flash;
                float r = Mathf.Lerp(6f, 110f, u);
                _ring.localScale = new Vector3(r, 0.05f, r);
                SetColor(_ringMat, Color.Lerp(Color.white, Gold, u));
                if (_flash <= 0f) _ring.gameObject.SetActive(false);
            }

            if (_cam && (_cam.transform.position - transform.position).sqrMagnitude > AnimateDistance * AnimateDistance) return;

            // 피어오르는 기둥: 아래에서 생겨 커지며 오르고, 꼭대기에서 흩어진다
            foreach (var p in _puffs)
            {
                float u = Mathf.Repeat(p.phase + time * _plumeSpeed, 1f);
                float size = Mathf.Lerp(_plumeSize0, _plumeSize1, u) * Mathf.Clamp01((1f - u) / 0.15f) * Mathf.Clamp01(u / 0.05f + 0.3f);
                var sway = new Vector3(Mathf.Sin(time * 0.3f + p.sway), 0f, Mathf.Cos(time * 0.23f + p.sway)) * (u * _plumeSize1 * 0.5f);
                p.t.position = _plumeBase + Vector3.up * (u * _plumeHeight) + sway;
                p.t.localScale = Vector3.one * Mathf.Max(0.01f, size);
            }

            var center = transform.position;
            foreach (var o in _orbiters)
            {
                float a = (o.phase + time * o.speed) * Mathf.Deg2Rad;
                o.t.position = center + new Vector3(Mathf.Cos(a) * o.radius, o.height + Mathf.Sin(time * 0.9f + o.phase) * o.bob, Mathf.Sin(a) * o.radius);
                if (o.spin != Vector3.zero) o.t.Rotate(o.spin * dt, Space.Self);
            }

            foreach (var s in _spinners)
            {
                s.t.Rotate(s.axis, s.speed * dt, Space.World);
                s.t.position = s.home + Vector3.up * (Mathf.Sin(time * 0.6f) * s.bob);
            }

            // 새 떼: 둥지 위를 크게 맴돈다
            var nest = Site.nestFloor;
            foreach (var b in _birds)
            {
                float a = b.phase + time * b.speed;
                var pos = new Vector3(nest.x + Mathf.Cos(a) * b.radius, b.height + Mathf.Sin(time * 0.5f + b.phase) * 6f, nest.z + Mathf.Sin(a) * b.radius);
                var tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(b.speed);
                b.t.SetPositionAndRotation(pos, Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, 18f * Mathf.Sign(b.speed)));
                float flap = Mathf.Sin(time * 7f + b.phase * 3f) * 30f;
                b.wingL.localRotation = Quaternion.Euler(0f, 0f, -flap);
                b.wingR.localRotation = Quaternion.Euler(0f, 0f, flap);
            }

            // 화산 불티: 분화구에서 튀어 올랐다가 떨어진다
            foreach (var e in _embers)
            {
                if (!e.t.gameObject.activeSelf)
                {
                    e.wait -= dt;
                    if (e.wait > 0f) continue;
                    e.t.gameObject.SetActive(true);
                    e.t.position = _crater + new Vector3(Random.Range(-8f, 8f), 1f, Random.Range(-8f, 8f));
                    e.vel = new Vector3(Random.Range(-9f, 9f), Random.Range(28f, 46f), Random.Range(-9f, 9f));
                }
                e.vel += Vector3.down * (14f * dt);
                e.t.position += e.vel * dt;
                e.t.Rotate(200f * dt, 150f * dt, 0f, Space.Self);
                if (e.t.position.y < _crater.y - 30f)
                {
                    e.t.gameObject.SetActive(false);
                    e.wait = Random.Range(0.2f, 2.5f);
                }
            }

            // 화로 불꽃이 일렁인다
            for (int i = 0; i < _flames.Count; i++)
            {
                var f = _flames[i];
                if (!f.gameObject.activeSelf) continue;
                float k = 1f + Mathf.Sin(time * 11f + i * 2f) * 0.2f + Mathf.Sin(time * 17f + i) * 0.1f;
                f.localScale = new Vector3(0.9f, 1.4f * k, 0.9f);
                f.Rotate(0f, 90f * dt, 0f, Space.World);
            }
        }

        // ───────── 도우미 ─────────

        static Shader _shader;
        static bool _shaderLooked;
        readonly Dictionary<(Color, float, float), Material> _mats = new Dictionary<(Color, float, float), Material>();

        /// <summary>랜드마크 머티리얼 (멀리서도 실루엣이 남는 셰이더. 없으면 바탕 머티리얼에 색만)</summary>
        Material Mat(Color c, float glow = 0f, float hazeMax = 0.72f, bool unique = false)
        {
            var key = (c, glow, hazeMax);
            if (!unique && _mats.TryGetValue(key, out var m)) return m;
            if (!_shaderLooked)
            {
                _shaderLooked = true;
                _shader = Shader.Find("DragonRecipe/LandmarkHaze");
                if (_shader && !_shader.isSupported) _shader = null;
            }
            if (_shader)
            {
                m = new Material(_shader) { name = "Landmark_" + ColorUtility.ToHtmlStringRGB(c) };
                m.SetFloat("_Glow", glow);
                m.SetFloat("_HazeMax", hazeMax);
            }
            else m = _fallback ? new Material(_fallback) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            SetColor(m, c);
            if (!unique) _mats[key] = m;
            return m;
        }

        static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        static float R(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 커다란 그림자가 둥지를 덮지 않게
            if (!collider) DestroyImmediate(go.GetComponent<Collider>()); // 즉시: 같은 프레임의 배치 레이에 안 걸리게
            return go.transform;
        }
    }
}
