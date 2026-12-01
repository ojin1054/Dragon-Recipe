using System.Collections.Generic;
using DragonRecipe.Food;
using DragonRecipe.Skills;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// [임시 풍경] 연못 물속: 그릇 모양 바닥, 수면 안쪽, 흔들리는 수초, 바위, 산호, 물고기 떼, 바닥에서 오르는 거품.
    /// 바닥 모양은 <see cref="WaterRules.DepthAt"/>와 같아서, 드래곤이 헤엄치다 닿는 바닥이 곧 보이는 바닥이다.
    /// 프리미티브와 만든 메시만 쓰고 콜라이더가 없다. 연못이 있는 씬에 스스로 붙는다.
    /// 카메라가 물속에 있으면 그대로 보이고, 물 밖에서는 수면에서 <see cref="peekDepth"/> 깊이까지만
    /// 수면 위로 비쳐 보인다 (WaterPeek 셰이더가 얇은 층으로 눌러 그린다. 바닥까지는 보이지 않는다).
    /// </summary>
    public class PondUnderwater : MonoBehaviour
    {
        public static readonly Color Sand = new Color(0.62f, 0.6f, 0.46f);
        public static readonly Color DeepSand = new Color(0.3f, 0.38f, 0.36f);
        public static readonly Color SurfaceFromBelow = new Color(0.55f, 0.82f, 0.9f);

        [Tooltip("연못 넓이 100㎡당 수초 수")]
        public float weedDensity = 0.9f;
        public int rocksPerPond = 14;
        public int coralPerPond = 9;
        public int schoolsPerPond = 3;
        public int fishPerSchool = 7;
        [Tooltip("바닥에서 거품이 오르는 간격 (초)")]
        public float bubbleInterval = 0.35f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static Material _lit;

        [Header("물 밖에서 들여다보기")]
        [Tooltip("물 밖에서 내려다볼 때 수면에서 이 깊이까지만 비쳐 보인다 (m)")]
        public float peekDepth = 3.5f;
        [Tooltip("비쳐 보이는 진하기 (0 = 안 보임, 1 = 또렷함)")]
        [Range(0f, 1f)] public float peekOpacity = 0.7f;
        public Color peekWaterColor = new Color(0.25f, 0.5f, 0.85f);

        Material _peek;
        Renderer[] _renderers;
        Material[] _originals;
        /// <summary>지금 물 밖에서 들여다보는 모습으로 그리고 있는지</summary>
        public bool Peeking { get; private set; }
        bool _modeSet;
        static readonly int WaterColorId = Shader.PropertyToID("_WaterColor");
        static readonly int ViewDepthId = Shader.PropertyToID("_ViewDepth");
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        readonly List<PondArea> _ponds = new List<PondArea>();
        readonly List<Transform> _vents = new List<Transform>();
        Transform _content;
        float _bubbleTimer;

        /// <summary>이 연못들의 물속 풍경 (테스트·확인용)</summary>
        public IReadOnlyList<PondArea> Ponds => _ponds;

        // ───────── 자동 부착 ─────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach();

        static void Attach()
        {
            if (FindAnyObjectByType<PondUnderwater>()) return;
            if (!FindAnyObjectByType<DragonFlightController>()) return;
            var map = HabitatMap.Scan();
            if (map.ponds.Count == 0) return;
            ClearObstacles(map.ponds);
            var go = new GameObject("UnderwaterWorld");
            go.AddComponent<PondUnderwater>().Build(map.ponds);
        }

        /// <summary>
        /// 연못 자리에 서 있는 나무·바위·기둥을 치운다 (연못을 넓히면 예전에 세운 것이 물에 잠기므로).
        /// 끄기만 하므로 지형 찾기(<see cref="HabitatMap.Scan"/>)에서도 빠진다.
        /// </summary>
        /// <summary>나무·바위·기둥이 물가에서 떨어져 있어야 하는 거리 (강가 모래띠 폭 + 여유). 물가에 바짝 서면 위에서 볼 때 물에 선 것처럼 보인다</summary>
        const float ShoreClear = 8f;

        static void ClearObstacles(IReadOnlyList<PondArea> ponds)
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string n = t.name;
                if (!n.StartsWith("Tree_") && !n.StartsWith("Rock_") && !n.StartsWith("Spire_")) continue;
                var s = t.lossyScale;
                float reach = n.StartsWith("Tree_") ? 3f : Mathf.Max(s.x, s.z) * 0.6f;
                // 합쳐진 물 모양(둥글게 메운 모서리 포함)에서 물가 밖으로 제 크기만큼은 떨어져 있어야 한다
                var p = t.position;
                if (WaterField.Signed(ponds, p.x, p.z) < reach + ShoreClear) t.gameObject.SetActive(false);
            }
        }

        // ───────── 만들기 ─────────

        public void Build(IReadOnlyList<PondArea> ponds)
        {
            _ponds.Clear();
            _ponds.AddRange(ponds);
            if (_content) Destroy(_content.gameObject);
            _content = new GameObject("Underwater_Content").transform;
            _content.SetParent(transform, false);
            _vents.Clear();

            var rng = new System.Random(4242);
            for (int i = 0; i < _ponds.Count; i++)
                BuildPond(_ponds[i], i, rng);
            BuildStream();

            // 물 밖에서 들여다볼 때 쓸 재질. 셰이더가 없으면(빌드에서 빠짐 등) 예전처럼 물속에서만 보인다
            _renderers = _content.GetComponentsInChildren<Renderer>(true);
            _originals = new Material[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++) _originals[i] = _renderers[i].sharedMaterial;
            var shader = Shader.Find("DragonRecipe/WaterPeek");
            if (shader && shader.isSupported)
            {
                _peek = new Material(shader) { name = "WaterPeek", hideFlags = HideFlags.HideAndDontSave };
                _peek.SetColor(WaterColorId, peekWaterColor);
                _peek.SetFloat(ViewDepthId, peekDepth);
                _peek.SetFloat(OpacityId, peekOpacity);
            }
            _modeSet = false;
            _content.gameObject.SetActive(_peek);
        }

        /// <summary>물속 모습 ↔ 물 밖에서 들여다보는 모습으로 재질을 바꾼다</summary>
        void SetPeeking(bool peeking)
        {
            if (_modeSet && Peeking == peeking) return;
            _modeSet = true;
            Peeking = peeking;
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (!r) continue;
                // 아래에서 올려다본 수면은 물 밖에서는 필요 없다
                if (r.name == "Underwater_Surface") { r.enabled = !peeking; continue; }
                r.sharedMaterial = peeking ? _peek : _originals[i];
            }
        }

        void OnDestroy()
        {
            if (_peek) Destroy(_peek);
        }

        void BuildPond(PondArea pond, int index, System.Random rng)
        {
            var root = new GameObject("Underwater_Pond" + index).transform;
            root.SetParent(_content, false);

            if (pond.stream)
            {
                // 강 원판은 수십 개가 겹쳐 있다: 바닥·수면은 강 전체를 한 장으로 만들고(BuildStream),
                // 풍경은 크기에 맞춰 조금씩만 둔다 (넓은 웅덩이에는 산호와 물고기 떼도)
                float r = Mathf.Min(pond.radiusX, pond.radiusZ);
                // 좁은 물길은 원판 셋에 수초 하나, 웅덩이는 넓이만큼 (원판이 수백 개라 아껴 둔다)
                int streamWeeds = r >= 14f ? Mathf.Clamp(Mathf.RoundToInt(r * r / 150f * weedDensity), 1, 6) : (index % 3 == 0 ? 1 : 0);
                for (int i = 0; i < streamWeeds; i++) Weed(pond, root, rng);
                if (index % 4 == 0) Rock(pond, root, rng);
                if (r >= 18f)
                {
                    Coral(pond, root, rng);
                    if (index % 2 == 0) School(pond, root, rng);
                }
                return;
            }
            Basin(pond, root);
            SurfaceUnderside(pond, root);

            float area = Mathf.PI * pond.radiusX * pond.radiusZ;
            int weeds = Mathf.RoundToInt(area / 100f * weedDensity);
            for (int i = 0; i < weeds; i++) Weed(pond, root, rng);
            for (int i = 0; i < rocksPerPond; i++) Rock(pond, root, rng);
            for (int i = 0; i < coralPerPond; i++) Coral(pond, root, rng);
            for (int i = 0; i < schoolsPerPond; i++) School(pond, root, rng);
            for (int i = 0; i < 4; i++)
            {
                var vent = new GameObject("Underwater_Vent").transform;
                vent.SetParent(root, false);
                vent.position = Floor(pond, Range(rng, 0f, 0.6f), Range(rng, 0f, Mathf.PI * 2f));
                _vents.Add(vent);
            }
        }

        /// <summary>강 전체의 바닥과 (물속에서 올려다본) 수면: 겹친 원판들을 합친 모양으로 한 장씩</summary>
        void BuildStream()
        {
            var discs = new List<PondArea>();
            foreach (var p in _ponds)
                if (p.stream) discs.Add(p);
            if (discs.Count == 0) return;
            const float cell = 3f;
            var root = new GameObject("Underwater_Stream").transform;
            root.SetParent(_content, false);
            // 바닥: 그 자리 물 깊이만큼 내려간 면 (넓은 바다 안쪽은 성기게 만들어진다)
            var bed = WaterField.Build("Underwater_StreamBed", discs, cell, 0f, bed: true);
            MeshObject("Underwater_Basin", root, Vector3.zero, bed, Color.Lerp(Sand, DeepSand, 0.35f), lit: true);
            var top = WaterField.Build("Underwater_StreamSurface", discs, cell, -0.03f, faceUp: false);
            MeshObject("Underwater_Surface", root, Vector3.zero, top, SurfaceFromBelow, lit: false);
        }

        /// <summary>연못 안 자리 (r = 가운데부터 0~1, a = 각도)의 바닥 높이 점. 겹친 물(강)에서는 가장 깊은 쪽을 따른다</summary>
        Vector3 Floor(PondArea pond, float r, float a)
        {
            var p = new Vector3(pond.center.x + Mathf.Cos(a) * r * pond.radiusX, 0f,
                pond.center.z + Mathf.Sin(a) * r * pond.radiusZ);
            p.y = -Mathf.Max(WaterRules.DepthOf(pond) * (1f - r * r), WaterRules.DepthAt(_ponds, p));
            return p;
        }

        static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        /// <summary>그릇 모양 바닥 메시</summary>
        void Basin(PondArea pond, Transform root)
        {
            const int rings = 14, segs = 48;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float r = (float)i / rings;
                for (int j = 0; j <= segs; j++)
                {
                    float a = (float)j / segs * Mathf.PI * 2f;
                    var p = Floor(pond, r, a) - pond.center;
                    p.y = Mathf.Min(p.y, -0.02f); // 가장자리는 땅과 겹치지 않게 살짝 아래
                    verts.Add(new Vector3(p.x, p.y, p.z));
                }
            }
            for (int i = 0; i < rings; i++)
            for (int j = 0; j < segs; j++)
            {
                int a = i * (segs + 1) + j, b = a + 1, c = a + segs + 1, d = c + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
            var mesh = MakeMesh("Underwater_BasinMesh", verts, tris, facingUp: true);
            var go = MeshObject("Underwater_Basin", root, pond.center, mesh, Color.Lerp(Sand, DeepSand, 0.35f), lit: true);
            go.transform.position = new Vector3(pond.center.x, 0f, pond.center.z);
        }

        /// <summary>물속에서 올려다본 수면 (아래를 향한 밝은 원판)</summary>
        void SurfaceUnderside(PondArea pond, Transform root)
        {
            const int segs = 48;
            var verts = new List<Vector3> { Vector3.zero };
            var tris = new List<int>();
            for (int j = 0; j <= segs; j++)
            {
                float a = (float)j / segs * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * pond.radiusX, 0f, Mathf.Sin(a) * pond.radiusZ));
            }
            for (int j = 1; j <= segs; j++) { tris.Add(0); tris.Add(j); tris.Add(j + 1); }
            var mesh = MakeMesh("Underwater_SurfaceMesh", verts, tris, facingUp: false);
            var go = MeshObject("Underwater_Surface", root, Vector3.zero, mesh, SurfaceFromBelow, lit: false);
            go.transform.position = new Vector3(pond.center.x, -0.03f, pond.center.z);
        }

        /// <summary>위로 갈수록 가늘어지는 수초 한 줄기 (마디마다 조금씩 늦게 흔들린다)</summary>
        void Weed(PondArea pond, Transform root, System.Random rng)
        {
            float r = Mathf.Sqrt(Range(rng, 0.02f, 0.8f));
            var at = Floor(pond, r, Range(rng, 0f, Mathf.PI * 2f));
            float depth = -at.y;
            if (depth < 1.5f) return;
            float height = Mathf.Min(depth - 0.8f, Range(rng, 1.5f, 6.5f));
            int segments = Mathf.Clamp(Mathf.RoundToInt(height / 1.1f), 2, 6);
            float seg = height / segments;
            var green = Color.Lerp(new Color(0.18f, 0.5f, 0.24f), new Color(0.42f, 0.66f, 0.3f), Range(rng, 0f, 1f));

            var stem = new GameObject("Underwater_Weed").transform;
            stem.SetParent(root, false);
            stem.position = at;
            stem.rotation = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);
            var sway = stem.gameObject.AddComponent<UnderwaterSway>();
            sway.phase = Range(rng, 0f, 10f);
            sway.speed = Range(rng, 0.7f, 1.3f);

            Transform parent = stem;
            float width = Range(rng, 0.18f, 0.32f);
            for (int i = 0; i < segments; i++)
            {
                var joint = new GameObject("Underwater_Joint").transform;
                joint.SetParent(parent, false);
                joint.localPosition = i == 0 ? Vector3.zero : Vector3.up * seg;
                float w = width * (1f - 0.5f * i / segments);
                var leaf = Prim(PrimitiveType.Cube, "Underwater_Leaf", joint, Vector3.up * seg * 0.5f,
                    new Vector3(w, seg * 1.05f, w * 0.35f), SkillFx.Vary(green, 0.05f), lit: true);
                leaf.transform.localRotation = Quaternion.Euler(0f, i * 25f, 0f);
                sway.joints.Add(joint);
                parent = joint;
            }
        }

        void Rock(PondArea pond, Transform root, System.Random rng)
        {
            var at = Floor(pond, Mathf.Sqrt(Range(rng, 0.05f, 0.85f)), Range(rng, 0f, Mathf.PI * 2f));
            float s = Range(rng, 0.8f, 2.6f);
            var c = Color.Lerp(new Color(0.36f, 0.38f, 0.4f), new Color(0.5f, 0.46f, 0.4f), Range(rng, 0f, 1f));
            var go = Prim(PrimitiveType.Sphere, "Underwater_Stone", root, Vector3.zero,
                new Vector3(s * Range(rng, 0.9f, 1.5f), s * Range(rng, 0.5f, 0.9f), s * Range(rng, 0.9f, 1.4f)), c, lit: true);
            go.transform.position = at + Vector3.down * s * 0.15f;
            go.transform.rotation = Quaternion.Euler(Range(rng, -15f, 15f), Range(rng, 0f, 360f), Range(rng, -15f, 15f));
        }

        /// <summary>알록달록한 산호 덤불 (가지 몇 개 + 끝 망울)</summary>
        void Coral(PondArea pond, Transform root, System.Random rng)
        {
            var at = Floor(pond, Mathf.Sqrt(Range(rng, 0.1f, 0.75f)), Range(rng, 0f, Mathf.PI * 2f));
            Color[] palette =
            {
                new Color(0.95f, 0.45f, 0.5f), new Color(1f, 0.65f, 0.3f), new Color(0.75f, 0.45f, 0.9f), new Color(0.95f, 0.85f, 0.4f)
            };
            var c = palette[rng.Next(palette.Length)];
            var bush = new GameObject("Underwater_Coral").transform;
            bush.SetParent(root, false);
            bush.position = at;
            int branches = rng.Next(3, 6);
            for (int i = 0; i < branches; i++)
            {
                float h = Range(rng, 0.6f, 1.6f);
                var tilt = Quaternion.Euler(Range(rng, -35f, 35f), Range(rng, 0f, 360f), 0f);
                var arm = Prim(PrimitiveType.Capsule, "Underwater_CoralArm", bush, tilt * Vector3.up * h * 0.5f,
                    new Vector3(0.22f, h * 0.5f, 0.22f), SkillFx.Vary(c, 0.08f), lit: true);
                arm.transform.localRotation = tilt;
                Prim(PrimitiveType.Sphere, "Underwater_CoralTip", bush, tilt * Vector3.up * h, Vector3.one * 0.38f,
                    Color.Lerp(c, Color.white, 0.35f), lit: true);
            }
        }

        /// <summary>물속을 빙빙 도는 작은 물고기 떼</summary>
        void School(PondArea pond, Transform root, System.Random rng)
        {
            var school = new GameObject("Underwater_School").transform;
            school.SetParent(root, false);
            float r = Range(rng, 0.15f, 0.4f);
            school.position = Floor(pond, Range(rng, 0f, 0.15f), Range(rng, 0f, Mathf.PI * 2f));
            school.position = new Vector3(school.position.x, -WaterRules.DepthOf(pond) * Range(rng, 0.2f, 0.4f), school.position.z);
            var swim = school.gameObject.AddComponent<UnderwaterSchool>();
            swim.radiusX = pond.radiusX * r;
            swim.radiusZ = pond.radiusZ * r;
            swim.speed = Range(rng, 0.25f, 0.45f) * (rng.Next(2) == 0 ? 1f : -1f);
            var c = Color.Lerp(new Color(0.95f, 0.75f, 0.3f), new Color(0.55f, 0.75f, 0.95f), Range(rng, 0f, 1f));
            for (int i = 0; i < fishPerSchool; i++)
            {
                var fish = new GameObject("Underwater_Fish").transform;
                fish.SetParent(school, false);
                Prim(PrimitiveType.Sphere, "Underwater_FishBody", fish, Vector3.zero, new Vector3(0.22f, 0.3f, 0.6f),
                    SkillFx.Vary(c, 0.06f), lit: false);
                var tail = Prim(PrimitiveType.Cube, "Underwater_FishTail", fish, new Vector3(0f, 0f, -0.38f),
                    new Vector3(0.04f, 0.26f, 0.18f), Color.Lerp(c, Color.white, 0.2f), lit: false);
                swim.fish.Add(fish);
                swim.tails.Add(tail.transform);
                swim.offsets.Add(new Vector3(Range(rng, -1.2f, 1.2f), Range(rng, -0.8f, 0.8f), Range(rng, -0.5f, 0.5f)));
            }
        }

        // ───────── 도우미 ─────────

        static Mesh MakeMesh(string name, List<Vector3> verts, List<int> tris, bool facingUp)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // 감는 방향과 상관없이 원하는 쪽을 보게 한다
            var n = mesh.normals;
            float sum = 0f;
            for (int i = 0; i < n.Length; i++) sum += n[i].y;
            if ((sum > 0f) != facingUp)
            {
                for (int i = 0; i < tris.Count; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        static GameObject MeshObject(string name, Transform parent, Vector3 pos, Mesh mesh, Color c, bool lit)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            Setup(r, c, lit);
            return go;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Color c, bool lit)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Setup(go.GetComponent<Renderer>(), c, lit);
            return go;
        }

        static MaterialPropertyBlock _block;

        static void Setup(Renderer r, Color c, bool lit)
        {
            r.sharedMaterial = lit ? Lit : SkillFx.Mat;
            // 땅(평면)이 물속 위를 덮고 있어 그림자를 받으면 전부 어두워진다
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor(BaseColorId, c);
            _block.SetColor(ColorId, c);
            r.SetPropertyBlock(_block);
        }

        static Material Lit
        {
            get
            {
                if (_lit) return _lit;
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) shader = Shader.Find("Standard");
                _lit = new Material(shader) { name = "UnderwaterTemp" };
                if (_lit.HasProperty("_Smoothness")) _lit.SetFloat("_Smoothness", 0.15f);
                if (_lit.HasProperty("_Cull")) _lit.SetFloat("_Cull", 0f); // 앞뒤 모두 그림 (바닥을 비스듬히 봐도 뚫려 보이지 않게)
                return _lit;
            }
        }

        // ───────── 매 프레임 ─────────

        void Update()
        {
            bool show = CameraRig.UnderwaterView.CameraUnderwater;
            if (_peek)
            {
                // 물 밖: 일정 깊이까지만 비쳐 보이게, 물속: 원래 모습
                if (_content && !_content.gameObject.activeSelf) _content.gameObject.SetActive(true);
                SetPeeking(!show);
            }
            else if (_content && _content.gameObject.activeSelf != show) _content.gameObject.SetActive(show);
            if (!show || _vents.Count == 0 || Core.GamePause.IsPaused) return;

            _bubbleTimer -= Time.deltaTime;
            if (_bubbleTimer > 0f) return;
            _bubbleTimer = bubbleInterval;
            var vent = _vents[Random.Range(0, _vents.Count)];
            if (!vent) return;
            var at = vent.position + new Vector3(Random.Range(-0.3f, 0.3f), 0.1f, Random.Range(-0.3f, 0.3f));
            SkillFx.Puff(at, Vector3.up * Random.Range(4f, 6f), 0.12f, 0.3f, 2.6f, new Color(0.85f, 0.95f, 1f));
        }
    }

    /// <summary>수초 흔들림: 마디마다 조금씩 늦게 휘어 물결처럼 보인다</summary>
    public class UnderwaterSway : MonoBehaviour
    {
        public readonly List<Transform> joints = new List<Transform>();
        public float phase;
        public float speed = 1f;
        public float amplitude = 9f;

        void Update()
        {
            float t = Time.time * speed + phase;
            for (int i = 0; i < joints.Count; i++)
            {
                if (!joints[i]) continue;
                float k = i + 1f;
                joints[i].localRotation = Quaternion.Euler(
                    Mathf.Sin(t * 1.3f - i * 0.6f) * amplitude * 0.6f * Mathf.Sqrt(k),
                    0f,
                    Mathf.Sin(t - i * 0.5f) * amplitude * Mathf.Sqrt(k) * 0.8f);
            }
        }
    }

    /// <summary>물고기 떼: 가운데를 중심으로 타원을 그리며 돌고, 꼬리를 흔든다</summary>
    public class UnderwaterSchool : MonoBehaviour
    {
        public readonly List<Transform> fish = new List<Transform>();
        public readonly List<Transform> tails = new List<Transform>();
        public readonly List<Vector3> offsets = new List<Vector3>();
        public float radiusX = 5f;
        public float radiusZ = 5f;
        [Tooltip("초당 도는 각도 (rad). 음수면 반대로 돈다")]
        public float speed = 0.35f;

        float _angle;

        void Update()
        {
            if (Core.GamePause.IsPaused) return;
            _angle += speed * Time.deltaTime;
            var center = transform.position;
            for (int i = 0; i < fish.Count; i++)
            {
                if (!fish[i]) continue;
                float a = _angle - i * 0.09f * Mathf.Sign(speed);
                var o = offsets[i];
                var p = new Vector3(Mathf.Cos(a) * (radiusX + o.x), o.y + Mathf.Sin(a * 3f + i) * 0.25f, Mathf.Sin(a) * (radiusZ + o.x));
                var tangent = new Vector3(-Mathf.Sin(a) * radiusX, 0f, Mathf.Cos(a) * radiusZ) * Mathf.Sign(speed);
                fish[i].position = center + p + Vector3.forward * o.z;
                if (tangent.sqrMagnitude > 1e-4f) fish[i].rotation = Quaternion.LookRotation(tangent);
                if (i < tails.Count && tails[i])
                    tails[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 14f + i) * 30f, 0f);
            }
        }
    }
}
