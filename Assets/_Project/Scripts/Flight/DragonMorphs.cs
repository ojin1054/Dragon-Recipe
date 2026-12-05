using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>업그레이드 줄 끝에서 드래곤 몸이 바뀌는 모습 (R-326 시안)</summary>
    [Flags]
    public enum DragonMorph
    {
        None = 0,
        /// <summary>선회: 꼬리 끝에 칼날 같은 부채 지느러미, 선회할 때 펴지고 기운다</summary>
        BladeFin = 1 << 0,
        /// <summary>활공·양력: 날개 뒷가장자리가 넓어지고 빛나는 핏줄이 비친다</summary>
        SkySail = 1 << 1,
        /// <summary>회전: 날개 끝에 긴 띠 깃이 생겨 회전할 때 나선을 그린다</summary>
        SpiralTips = 1 << 2,
        /// <summary>날갯짓 소모: 날개 뒷가장자리에 깃털이 겹겹이 돋는다</summary>
        FeatherEdge = 1 << 3,
        /// <summary>체력: 등과 어깨에 검게 빛나는 판비늘</summary>
        Obsidian = 1 << 4,
        /// <summary>출발: 다리에 깃털 바지와 길게 휜 발톱</summary>
        RaptorLegs = 1 << 5,
        /// <summary>도약: 꼬리 밑동을 감싼 근육 띠, 웅크리면 눌린다</summary>
        SpringTail = 1 << 6,
        /// <summary>스킬: 목 등줄기와 가슴에 결정, 구체를 쏠 때 번쩍인다</summary>
        NeckCrystals = 1 << 7,
    }

    /// <summary>
    /// 드래곤 몸 변화(R-326)를 실제 모델에 붙인다. 날개·꼬리·몸통은 부드러운 몸(DragonSoftBody·DragonSpine)의
    /// 스킨 뼈 가중치를 그대로 따라 움직이고(<see cref="Anchor"/>), 다리·목은 그 부위에 바로 붙인다.
    /// 모습(성장 단계·원소 날개·두 쌍의 날개)이 바뀌어 스킨이 새로 만들어지면 다시 붙인다.
    /// 칼날 꼬리깃·회오리 날개끝은 업그레이드로 붙고, 나머지는 <see cref="Preview"/>(시안)로만 켠다.
    /// </summary>
    [DefaultExecutionOrder(100)] // 부드러운 몸 뼈가 자리 잡은 뒤
    public class DragonMorphs : MonoBehaviour
    {
        /// <summary>시안 보기: 배우지 않아도 이 모습들을 붙인다</summary>
        public static DragonMorph Preview;

        public static readonly DragonMorph[] All =
        {
            DragonMorph.BladeFin, DragonMorph.SkySail, DragonMorph.SpiralTips, DragonMorph.FeatherEdge,
            DragonMorph.Obsidian, DragonMorph.RaptorLegs, DragonMorph.SpringTail, DragonMorph.NeckCrystals,
        };

        public static string NameOf(DragonMorph m) => m switch
        {
            DragonMorph.BladeFin => "칼날 꼬리깃",
            DragonMorph.SkySail => "하늘 돛 비막",
            DragonMorph.SpiralTips => "회오리 날개끝",
            DragonMorph.FeatherEdge => "깃털 날개 가장자리",
            DragonMorph.Obsidian => "흑요석 갑주",
            DragonMorph.RaptorLegs => "맹금 뒷다리",
            DragonMorph.SpringTail => "용수철 꼬리",
            DragonMorph.NeckCrystals => "불꽃 목 결정",
            _ => "없음",
        };

        public Transform model;

        DragonPosture _posture;
        DragonVisual _visual;
        Transform _root;
        DragonMorph _built;
        int _signature;
        float _nextCheck;
        readonly List<Piece> _pieces = new List<Piece>();
        readonly List<GameObject> _rigid = new List<GameObject>();
        readonly List<Ribbon> _ribbons = new List<Ribbon>();
        readonly List<Sail> _sails = new List<Sail>();
        readonly List<Piece> _fins = new List<Piece>();
        readonly List<Piece> _bands = new List<Piece>();
        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        Material _crystalMat;
        Color _crystalColor = new Color(1f, .5f, .18f);
        float _pulse;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            if (!model) model = transform.Find("Model");
            _posture = GetComponent<DragonPosture>();
            _visual = GetComponent<DragonVisual>();
        }

        /// <summary>구체를 쏠 때: 목 결정이 그 속성 색으로 번쩍인다</summary>
        public static void Pulse(Component dragon, Color color)
        {
            if (!dragon) return;
            var m = dragon.GetComponentInParent<DragonMorphs>();
            if (!m) m = dragon.GetComponentInChildren<DragonMorphs>();
            if (!m) return;
            m._pulse = 1f;
            m._crystalColor = color;
        }

        /// <summary>
        /// 지금 붙일 모습: 배운 업그레이드(칼날 꼬리깃 · 회오리 날개끝) + 시안 보기.
        /// 나머지 여섯(하늘 돛 비막 등)은 시안으로만 남겨 두었다 (R-326, 사용자가 둘만 골랐다)
        /// </summary>
        public DragonMorph Wanted
        {
            get
            {
                var m = Preview;
                if (Care.DragonCare.IsLoaded)
                {
                    var b = Care.DragonCare.Upgrades;
                    if (b.bladeFin) m |= DragonMorph.BladeFin;
                    if (b.spiralTips) m |= DragonMorph.SpiralTips;
                }
                return m;
            }
        }

        void OnDestroy() => Clear();

        void LateUpdate()
        {
            if (!model) return;
            var want = Wanted;
            if (want == DragonMorph.None)
            {
                if (_built != DragonMorph.None) Clear();
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (want != _built || now >= _nextCheck)
            {
                _nextCheck = now + .5f;
                int sig = Signature();
                if (want != _built || sig != _signature || !Alive())
                {
                    Clear();
                    Build(want);
                    _built = want;
                    _signature = sig;
                }
                RefreshColors();
            }
            Animate(Mathf.Min(Time.deltaTime, .05f));
        }

        // ───────────────────────── 만들기 ─────────────────────────

        Surface _tail, _wingL, _wingR, _wingL2, _wingR2, _body, _neck, _legL, _legR;

        int Signature()
        {
            int s = 17;
            foreach (var surf in Surfaces()) s = s * 31 + (surf != null ? surf.Id : 0);
            return s;
        }

        IEnumerable<Surface> Surfaces()
        {
            _tail = Surface.Find(model.Find("TailPivot"), "M_DragonBody");
            _wingL = Surface.Find(model.Find("WingL"), "M_DragonWing");
            _wingR = Surface.Find(model.Find("WingR"), "M_DragonWing");
            // 두 쌍의 날개 업그레이드의 둘째 쌍 (R-365): 있으면 날개 모습(회오리 날개끝 등)을 똑같이 붙인다
            _wingL2 = Surface.Find(model.Find(RearWings.LeftName), "M_DragonWing");
            _wingR2 = Surface.Find(model.Find(RearWings.RightName), "M_DragonWing");
            _body = Surface.Find(model.Find("Body"), "M_DragonBody");
            _neck = Surface.Find(model.Find("Neck"), "M_DragonBody", rigidOnly: true);
            _legL = Surface.Find(Leg("L"), "M_DragonBody", rigidOnly: true);
            _legR = Surface.Find(Leg("R"), "M_DragonBody", rigidOnly: true);
            yield return _tail;
            yield return _wingL;
            yield return _wingR;
            yield return _wingL2;
            yield return _wingR2;
            yield return _body;
            yield return _neck;
            yield return _legL;
            yield return _legR;
        }

        /// <summary>뒷다리가 있으면 뒷다리, 없으면(두 발 모습) 앞다리</summary>
        Transform Leg(string side)
        {
            var hind = model.Find("HindClaw" + side);
            if (hind && Surface.Find(hind, "M_DragonBody", rigidOnly: true) != null) return hind;
            return model.Find("Claw" + side);
        }

        bool Alive()
        {
            foreach (var p in _pieces) if (p.a != null && !p.a.Alive) return false;
            foreach (var r in _ribbons) if (!r.tip.Alive) return false;
            foreach (var s in _sails) if (!s.Alive) return false;
            foreach (var g in _rigid) if (!g) return false;
            return true;
        }

        void Clear()
        {
            foreach (var g in _rigid) if (g) Destroy(g);
            if (_root) Destroy(_root.gameObject);
            foreach (var o in _owned) if (o) Destroy(o);
            _owned.Clear();
            _rigid.Clear();
            _pieces.Clear();
            _ribbons.Clear();
            _sails.Clear();
            _fins.Clear();
            _bands.Clear();
            _crystalMat = null;
            _root = null;
            _built = DragonMorph.None;
            _signature = 0;
        }

        void Build(DragonMorph want)
        {
            foreach (var _ in Surfaces()) { }
            _root = new GameObject("Morphs").transform;
            _root.SetParent(model, false);
            if ((want & DragonMorph.BladeFin) != 0 && _tail != null) BuildBladeFin();
            if ((want & DragonMorph.SpringTail) != 0 && _tail != null) BuildSpringTail();
            foreach (var w in new[] { _wingL, _wingR, _wingL2, _wingR2 })
            {
                if (w == null) continue;
                var info = new WingInfo(w);
                if ((want & DragonMorph.SkySail) != 0) BuildSkySail(w, info);
                if ((want & DragonMorph.FeatherEdge) != 0) BuildFeathers(w, info);
                if ((want & DragonMorph.SpiralTips) != 0) BuildSpiral(w, info);
            }
            if ((want & DragonMorph.Obsidian) != 0 && _body != null) BuildObsidian();
            if ((want & DragonMorph.RaptorLegs) != 0)
            {
                if (_legL != null) BuildRaptor(_legL);
                if (_legR != null) BuildRaptor(_legR);
            }
            if ((want & DragonMorph.NeckCrystals) != 0) BuildCrystals();
            foreach (var g in _root.GetComponentsInChildren<Transform>(true)) g.gameObject.layer = model.gameObject.layer;
        }

        Material Mat(Material src, string name, Color c, float smooth, float metal, Color emission = default)
        {
            var m = new Material(src) { name = "Morph_" + name };
            m.SetColor(BaseColorId, c);
            m.SetColor(ColorId, c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor(EmissionId, emission);
            }
            _owned.Add(m);
            return m;
        }

        Material BodyMat => (_body ?? _tail ?? _wingL)?.renderer.sharedMaterial;

        GameObject Part(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            go.layer = model.gameObject.layer;
            return go;
        }

        Mesh Own(Mesh m)
        {
            _owned.Add(m);
            return m;
        }

        Piece AddPiece(string name, Mesh mesh, Material mat, Anchor a, Quaternion local, Vector3 offset)
        {
            var p = new Piece { t = Part(name, mesh, mat, _root).transform, a = a, local = local, offset = offset };
            _pieces.Add(p);
            return p;
        }

        /// <summary>
        /// 다리·목처럼 단단한 부위에 붙는 조각: 그 부위 공간의 자리·방향으로 둔다.
        /// 부위 밑에 자식으로 넣지 않는다 (다리 길이를 재는 DragonLegs 등이 렌더러를 세기 때문)
        /// </summary>
        Piece AddRigid(Surface s, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, float scale = 1f)
        {
            var p = AddPiece(name, mesh, mat, s.At(pos, rot * Vector3.forward, rot * Vector3.up), Quaternion.identity, Vector3.zero);
            p.size = scale;
            return p;
        }

        // ── 칼날 꼬리깃 ──
        void BuildBladeFin()
        {
            var t = new TailInfo(_tail);
            float z = t.zMin + t.length * .1f;
            var (c, r) = t.Section(z);
            var a = _tail.At(c, Vector3.back, Vector3.up);
            float len = t.length * .42f;
            var mesh = Own(MorphMesh.Blade(len, len * .34f, len * .03f, len * .02f, -len * .04f, .5f));
            var mat = Mat(BodyMat, "BladeFin", new Color(.62f, .78f, .84f), .78f, .45f);
            var rim = Mat(BodyMat, "BladeFinRim", new Color(.2f, .32f, .4f), .5f, .2f);
            var rimMesh = Own(MorphMesh.Blade(len * 1.06f, len * .38f, len * .02f, len * .02f, -len * .04f, .5f));
            for (int i = 0; i < 5; i++)
            {
                float k = i - 2;
                var p = AddPiece("BladeFin" + i, mesh, mat, a, Quaternion.identity, new Vector3(0f, r * .15f, -r * .2f));
                p.fin = k;
                _fins.Add(p);
                var q = AddPiece("BladeFinRim" + i, rimMesh, rim, a, Quaternion.identity, new Vector3(0f, r * .1f, -r * .25f));
                q.fin = k;
                _fins.Add(q);
            }
        }

        // ── 용수철 꼬리 ──
        void BuildSpringTail()
        {
            var t = new TailInfo(_tail);
            var mat = Mat(BodyMat, "SpringBand", new Color(.86f, .5f, .22f), .45f, .1f);
            var dark = Mat(BodyMat, "SpringBandDark", new Color(.42f, .22f, .12f), .3f, 0f);
            for (int k = 0; k < 5; k++)
            {
                float z = t.zMax - t.length * (.04f + .075f * k);
                var (c, r) = t.Section(z);
                float w = t.length * .028f * (1f - .1f * k);
                var mesh = Own(MorphMesh.Band(r * .98f, r * (.2f - .02f * k), w, 20));
                var p = AddPiece("SpringBand" + k, mesh, k % 2 == 0 ? mat : dark, _tail.At(c, Vector3.back, Vector3.up), Quaternion.identity, Vector3.zero);
                p.band = k;
                _bands.Add(p);
            }
        }

        // ── 날개 공통 ──
        sealed class WingInfo
        {
            public const int Bins = 24;
            public readonly float side, span;
            readonly float[] lead = new float[Bins], trail = new float[Bins];
            readonly int[] trailIdx = new int[Bins];
            public readonly int tipIdx;
            readonly Surface s;

            public WingInfo(Surface s)
            {
                this.s = s;
                float mean = 0f;
                foreach (var p in s.pv) mean += p.x;
                side = mean >= 0f ? 1f : -1f;
                span = .01f;
                for (int i = 0; i < s.pv.Length; i++)
                    if (s.pv[i].x * side > span) { span = s.pv[i].x * side; tipIdx = i; }
                for (int b = 0; b < Bins; b++) { lead[b] = float.MinValue; trail[b] = float.MaxValue; trailIdx[b] = -1; }
                for (int i = 0; i < s.pv.Length; i++)
                {
                    var p = s.pv[i];
                    int b = Bin(p.x * side / span);
                    if (p.z > lead[b]) lead[b] = p.z;
                    if (p.z < trail[b]) { trail[b] = p.z; trailIdx[b] = i; }
                }
                for (int b = 1; b < Bins; b++) if (trailIdx[b] < 0) { lead[b] = lead[b - 1]; trail[b] = trail[b - 1]; trailIdx[b] = trailIdx[b - 1]; }
                for (int b = Bins - 2; b >= 0; b--) if (trailIdx[b] < 0) { lead[b] = lead[b + 1]; trail[b] = trail[b + 1]; trailIdx[b] = trailIdx[b + 1]; }
            }

            static int Bin(float t) => Mathf.Clamp(Mathf.FloorToInt(t * Bins), 0, Bins - 1);

            /// <summary>뒷가장자리 점 (t = 뿌리 0 ~ 끝 1)</summary>
            public Vector3 Trail(float t) => s.pv[trailIdx[Bin(t)]];
            public float Chord(float t) { int b = Bin(t); return Mathf.Max(.05f, lead[b] - trail[b]); }

            /// <summary>같은 자리에서 뒷가장자리부터 앞쪽으로 f만큼 들어간 막 위 점</summary>
            public Vector3 Inner(float t, float f)
            {
                int b = Bin(t);
                float z = Mathf.Lerp(trail[b], lead[b], f);
                Vector3 best = Trail(t);
                float bd = float.MaxValue;
                foreach (var p in s.pv)
                {
                    if (Bin(p.x * side / span) != b) continue;
                    float d = Mathf.Abs(p.z - z);
                    if (d < bd) { bd = d; best = p; }
                }
                return best;
            }
        }

        // ── 깃털 날개 가장자리 ──
        void BuildFeathers(Surface w, WingInfo info)
        {
            var wingColor = w.Color(new Color(.8f, .6f, .45f));
            var light = Mat(BodyMat, "Feather", Color.Lerp(wingColor, new Color(1f, .96f, .88f), .55f), .25f, 0f);
            var dark = Mat(BodyMat, "FeatherDark", Color.Lerp(wingColor, new Color(.35f, .22f, .15f), .35f), .2f, 0f);
            const int N = 15;
            for (int row = 0; row < 2; row++)
            for (int i = 0; i < N; i++)
            {
                float t = Mathf.Lerp(.16f, .97f, (i + row * .5f) / N);
                var p = info.Trail(t);
                var inner = info.Inner(t, .25f);
                var dir = (p - inner);
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-6f) dir = Vector3.back;
                var a = w.At(row == 0 ? p : Vector3.Lerp(p, inner, .35f), dir.normalized, Vector3.up);
                float chord = info.Chord(t);
                float len = chord * (row == 0 ? .38f : .28f) * Mathf.Lerp(.8f, 1.35f, t);
                var mesh = Own(MorphMesh.Blade(len, len * .26f, len * .035f, len * .03f, -len * .05f, .8f));
                float yaw = -info.side * Mathf.Lerp(8f, 38f, t);
                AddPiece("Feather", mesh, (i + row) % 2 == 0 ? light : dark, a, Quaternion.Euler(row == 0 ? 2f : -2f, yaw, 0f),
                    new Vector3(0f, row == 0 ? .004f : .012f, -len * .25f));
            }
        }

        // ── 하늘 돛 비막 ──
        sealed class Sail
        {
            public Anchor[] edge, inner, vein;
            public float[] ext;
            public int[] veinAt;
            public Mesh mesh;
            public Renderer renderer, source;
            public Transform[] veins;
            public bool Alive
            {
                get
                {
                    foreach (var a in edge) if (!a.Alive) return false;
                    return source;
                }
            }
        }

        void BuildSkySail(Surface w, WingInfo info)
        {
            const int N = 28;
            var sail = new Sail { edge = new Anchor[N], inner = new Anchor[N], ext = new float[N] };
            for (int i = 0; i < N; i++)
            {
                float t = Mathf.Lerp(.06f, .985f, i / (N - 1f));
                var p = info.Trail(t);
                var inner = info.Inner(t, .3f);
                sail.edge[i] = w.At(p, Vector3.back, Vector3.up);
                sail.inner[i] = w.At(inner, Vector3.back, Vector3.up);
                // 끝과 뿌리로 갈수록 좁게, 사이사이 물결 (비막 뼈 사이가 늘어진 모양)
                float scallop = 1f - .38f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * 3.5f * t)), .6f);
                float taper = Mathf.SmoothStep(0f, 1f, t / .15f) * Mathf.SmoothStep(0f, 1f, (1f - t) / .2f);
                sail.ext[i] = info.Chord(t) * .5f * scallop * taper;
            }
            sail.mesh = new Mesh { name = "SkySail" };
            sail.mesh.MarkDynamic();
            _owned.Add(sail.mesh);
            var go = Part("SkySail", sail.mesh, w.renderer.sharedMaterial, _root);
            sail.renderer = go.GetComponent<MeshRenderer>();
            sail.source = w.renderer;

            // 빛나는 핏줄: 막 안쪽에서 넓어진 가장자리까지
            var veinMat = Mat(BodyMat, "SailVein", new Color(1f, .7f, .3f), .4f, 0f, new Color(1f, .5f, .12f) * .9f);
            var tube = Own(MorphMesh.Tube(new[] { Vector3.zero, new Vector3(0f, 0f, .5f), Vector3.forward }, new[] { 1f, .75f, .25f }, 8));
            var list = new List<int>();
            for (int i = 2; i < N - 2; i += 3) list.Add(i);
            sail.veinAt = list.ToArray();
            sail.vein = new Anchor[list.Count];
            sail.veins = new Transform[list.Count];
            for (int k = 0; k < list.Count; k++)
            {
                float t = Mathf.Lerp(.06f, .985f, list[k] / (N - 1f));
                sail.vein[k] = w.At(info.Inner(t, .22f), Vector3.back, Vector3.up);
                sail.veins[k] = Part("SailVein", tube, veinMat, _root).transform;
                sail.veins[k].GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _sails.Add(sail);
        }

        // ── 회오리 날개끝 ──
        sealed class Ribbon
        {
            public Anchor tip;
            public Vector3[] pos, prev;
            public float seg, width;
            public Mesh mesh;
            public Transform t;
            public bool primed;
        }

        void BuildSpiral(Surface w, WingInfo info)
        {
            var tip = w.pv[info.tipIdx];
            var a = w.At(tip, new Vector3(info.side, 0f, 0f), Vector3.up);
            // 날개 끝에서 뒤로 뻗는 긴 깃 하나 (띠가 여기서 나온다)
            float len = info.span * .32f;
            var plume = Own(MorphMesh.Blade(len, len * .2f, len * .03f, len * .03f, 0f, .7f));
            var mat = Mat(BodyMat, "SpiralPlume", new Color(.55f, .92f, 1f), .5f, 0f, new Color(.2f, .7f, 1f) * .6f);
            AddPiece("SpiralPlume", plume, mat, a, Quaternion.Euler(0f, info.side * 55f, 0f), Vector3.zero);
            var r = new Ribbon { tip = a, pos = new Vector3[16], prev = new Vector3[16], seg = info.span * .07f, width = info.span * .1f };
            r.mesh = new Mesh { name = "SpiralRibbon" };
            r.mesh.MarkDynamic();
            _owned.Add(r.mesh);
            var ribbonMat = Mat(BodyMat, "SpiralRibbon", new Color(.45f, .9f, 1f), .3f, 0f, new Color(.15f, .6f, 1f) * .7f);
            var go = Part("SpiralRibbon", r.mesh, ribbonMat, _root);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.t = go.transform;
            _ribbons.Add(r);
        }

        // ── 흑요석 갑주 ──
        void BuildObsidian()
        {
            var pv = _body.pv;
            float zMin = float.MaxValue, zMax = float.MinValue;
            foreach (var p in pv) { zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z); }
            float L = zMax - zMin;
            var stone = Mat(BodyMat, "Obsidian", new Color(.09f, .08f, .12f), .88f, .35f);
            var rim = Mat(BodyMat, "ObsidianRim", new Color(.34f, .24f, .48f), .7f, .2f, new Color(.25f, .12f, .45f) * .35f);
            var wingRoot = model.Find("WingL");
            float shoulderZ = wingRoot ? model.InverseTransformPoint(wingRoot.position).z : zMax - L * .3f;
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                float side = sideIdx == 0 ? -1f : 1f;
                for (int k = 0; k < 5; k++)
                {
                    float z = Mathf.Lerp(zMax - L * .14f, zMin + L * .3f, k / 4f);
                    float hw = HalfWidth(pv, z, L * .05f);
                    var (p, n) = Top(pv, _body.pn, z, side * hw * .5f, L * .05f);
                    float len = L * .27f, wid = hw * .85f;
                    var a = _body.At(p, Vector3.back, n);
                    var q = Quaternion.Euler(-6f, -side * 14f, 0f);
                    AddPiece("ObsidianRim", Own(MorphMesh.Blade(len * 1.08f, wid * 1.1f, len * .05f, -wid * .32f, -len * .06f, .55f)), rim, a, q, new Vector3(0f, .005f, -len * .3f));
                    AddPiece("Obsidian", Own(MorphMesh.Blade(len, wid, len * .09f, -wid * .3f, -len * .06f, .55f)), stone, a, q, new Vector3(0f, .02f, -len * .28f));
                }
                // 어깨받이: 날개 뿌리 앞
                {
                    float z = Mathf.Clamp(shoulderZ + L * .06f, zMin, zMax);
                    float hw = HalfWidth(pv, z, L * .05f);
                    var (p, n) = Top(pv, _body.pn, z, side * hw * .85f, L * .05f);
                    float len = L * .36f, wid = hw * 1.05f;
                    var a = _body.At(p, Vector3.back, n);
                    var q = Quaternion.Euler(-4f, -side * 30f, 0f);
                    AddPiece("ObsidianRim", Own(MorphMesh.Blade(len * 1.08f, wid * 1.1f, len * .05f, -wid * .35f, -len * .05f, .5f)), rim, a, q, new Vector3(0f, .005f, -len * .25f));
                    AddPiece("Obsidian", Own(MorphMesh.Blade(len, wid, len * .1f, -wid * .32f, -len * .05f, .5f)), stone, a, q, new Vector3(0f, .025f, -len * .23f));
                }
            }
        }

        static float HalfWidth(Vector3[] pv, float z, float band)
        {
            float hw = .05f;
            foreach (var p in pv) if (Mathf.Abs(p.z - z) < band) hw = Mathf.Max(hw, Mathf.Abs(p.x));
            return hw;
        }

        /// <summary>z 자리에서 x에 가까운 몸 윗면 점과 그 법선</summary>
        static (Vector3, Vector3) Top(Vector3[] pv, Vector3[] pn, float z, float x, float band)
        {
            int best = 0;
            float score = float.MinValue;
            for (int i = 0; i < pv.Length; i++)
            {
                var p = pv[i];
                if (Mathf.Abs(p.z - z) > band) continue;
                float s = p.y - 3f * Mathf.Abs(p.x - x);
                if (s > score) { score = s; best = i; }
            }
            var n = pn != null && pn.Length == pv.Length ? pn[best] : Vector3.up;
            if (n.y < .2f) n = (n + Vector3.up).normalized;
            return (pv[best], n);
        }

        // ── 맹금 뒷다리 ──
        void BuildRaptor(Surface leg)
        {
            var pv = leg.pv;
            float yMin = float.MaxValue, yMax = float.MinValue, xMid = 0f;
            foreach (var p in pv) { yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y); xMid += p.x; }
            xMid /= pv.Length;
            float H = yMax - yMin;
            // 발끝 (가장 낮은 점들 중 가장 앞)
            Vector3 toe = pv[0], heel = pv[0];
            float zf = float.MinValue, zb = float.MaxValue;
            float halfW = .05f;
            foreach (var p in pv)
            {
                if (p.y < yMin + H * .15f)
                {
                    if (p.z > zf) { zf = p.z; toe = p; }
                    if (p.z < zb) { zb = p.z; heel = p; }
                }
                if (p.y < yMin + H * .3f) halfW = Mathf.Max(halfW, Mathf.Abs(p.x - xMid));
            }
            var talonMat = Mat(BodyMat, "Talon", new Color(.16f, .13f, .12f), .7f, .1f);
            float tl = H * .62f;
            var talon = Own(MorphMesh.Horn(tl, tl * .15f, 80f, 14));
            for (int k = -1; k <= 1; k++)
            {
                AddRigid(leg, "Talon", talon, talonMat, new Vector3(xMid + k * halfW * .55f, yMin + H * .08f, toe.z - H * .05f), Quaternion.Euler(-25f, k * 16f, 0f));
            }
            {
                AddRigid(leg, "TalonBack", Own(MorphMesh.Horn(tl * .7f, tl * .13f, 70f, 12)), talonMat, new Vector3(xMid, yMin + H * .1f, heel.z + H * .04f), Quaternion.Euler(-25f, 180f, 0f));
            }
            // 깃털 바지: 다리 윗부분을 둘러 아래로 덮는 깃털
            var bodyColor = (_body ?? leg).Color(new Color(.8f, .55f, .35f));
            var cuff = Mat(BodyMat, "LegFeather", new Color(.52f, .36f, .22f), .2f, 0f);
            var cuffLight = Mat(BodyMat, "LegFeatherLight", new Color(.93f, .86f, .72f), .2f, 0f);
            float y0 = yMin + H * .62f;
            float rad = .05f;
            float zc = 0f;
            int cnt = 0;
            foreach (var p in pv)
                if (Mathf.Abs(p.y - y0) < H * .08f) { rad = Mathf.Max(rad, new Vector2(p.x - xMid, 0f).magnitude); zc += p.z; cnt++; }
            zc = cnt > 0 ? zc / cnt : 0f;
            float radZ = rad;
            foreach (var p in pv) if (Mathf.Abs(p.y - y0) < H * .08f) radZ = Mathf.Max(radZ, Mathf.Abs(p.z - zc));
            for (int ring = 0; ring < 2; ring++)
            {
                int n = 11;
                float fl = H * (ring == 0 ? .66f : .48f);
                var mesh = Own(MorphMesh.Blade(fl, fl * .34f, fl * .05f, fl * .06f, -fl * .12f, .8f));
                for (int i = 0; i < n; i++)
                {
                    float ang = (i + ring * .5f) / n * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                    float y = y0 + (ring == 0 ? H * .1f : -H * .08f);
                    AddRigid(leg, "LegFeather", mesh, (i + ring) % 2 == 0 ? cuff : cuffLight,
                        new Vector3(xMid + outward.x * rad * .9f, y, zc + outward.z * radZ * .9f), Quaternion.LookRotation(Vector3.down + outward * .45f, outward));
                }
            }
        }

        // ── 불꽃 목 결정 ──
        void BuildCrystals()
        {
            _crystalMat = Mat(BodyMat, "Crystal", new Color(.95f, .38f, .12f), .95f, .1f, _crystalColor * .5f);
            var big = Own(MorphMesh.Crystal(1f, .19f, 6));
            if (_neck != null)
            {
                var pv = _neck.pv;
                float zMin = float.MaxValue, zMax = float.MinValue, hw = .05f;
                foreach (var p in pv) { zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z); hw = Mathf.Max(hw, Mathf.Abs(p.x)); }
                for (int k = 0; k < 4; k++)
                {
                    float z = Mathf.Lerp(zMin + (zMax - zMin) * .15f, zMax - (zMax - zMin) * .2f, k / 3f);
                    var (p, n) = Top(pv, _neck.pn, z, 0f, (zMax - zMin) * .08f);
                    Cluster(_neck, p, n, hw * (k == 0 ? 1.9f : 1.6f - .15f * k), big);
                }
            }
            if (_body != null)
            {
                var pv = _body.pv;
                float zMax = float.MinValue, zMin = float.MaxValue;
                foreach (var p in pv) { zMax = Mathf.Max(zMax, p.z); zMin = Mathf.Min(zMin, p.z); }
                float L = zMax - zMin;
                for (int s = -1; s <= 1; s += 2)
                {
                    float z = zMax - L * .14f;
                    float hw = HalfWidth(pv, z, L * .04f);
                    // 가슴 옆 (몸 옆면 가운데 높이)
                    int best = 0;
                    float score = float.MinValue;
                    for (int i = 0; i < pv.Length; i++)
                    {
                        if (Mathf.Abs(pv[i].z - z) > L * .05f) continue;
                        float sc = pv[i].x * s - Mathf.Abs(pv[i].y - .05f) * 2f;
                        if (sc > score) { score = sc; best = i; }
                    }
                    var n = _body.pn != null ? _body.pn[best] : new Vector3(s, 0f, 0f);
                    var a = _body.At(pv[best], Vector3.forward, n);
                    for (int c = 0; c < 3; c++)
                    {
                        float h = hw * (c == 0 ? 1.1f : .65f);
                        var q = Quaternion.Euler(c == 0 ? -90f : -90f + (c == 1 ? 28f : -20f), c == 2 ? 35f : -30f * (c == 1 ? 1 : 0), 0f);
                        var piece = AddPiece("Crystal", big, _crystalMat, a, q, new Vector3(c == 0 ? 0f : (c == 1 ? .1f : -.1f) * hw, -.02f, (c == 2 ? .12f : -.06f) * hw));
                        piece.size = h;
                    }
                }
            }
        }

        void Cluster(Surface s, Vector3 p, Vector3 n, float size, Mesh mesh)
        {
            var up = n.normalized;
            var rot = Quaternion.FromToRotation(Vector3.forward, up);
            for (int c = 0; c < 3; c++)
            {
                float h = size * (c == 0 ? .9f : .5f);
                var tilt = c == 0 ? Quaternion.Euler(-18f, 0f, 0f) : Quaternion.Euler(c == 1 ? 10f : -30f, c == 1 ? 32f : -32f, 0f);
                AddRigid(s, "Crystal", mesh, _crystalMat, p - up * h * .12f + (rot * new Vector3(c == 0 ? 0f : (c == 1 ? .2f : -.2f), 0f, 0f)) * size, rot * tilt, h);
            }
        }

        void RefreshColors()
        {
            var block = new MaterialPropertyBlock();
            foreach (var s in _sails)
            {
                if (!s.source || !s.renderer) continue;
                s.source.GetPropertyBlock(block);
                s.renderer.SetPropertyBlock(block);
            }
        }

        // ───────────────────────── 움직임 ─────────────────────────

        void Animate(float dt)
        {
            float rootScale = _root ? Mathf.Max(1e-4f, _root.lossyScale.x) : 1f;
            var bend = _posture ? _posture.TailBend : Vector2.zero;
            float turn = Mathf.Clamp01(Mathf.Abs(bend.y) / 30f);
            float crouch = _visual ? _visual.CrouchAmount : 0f;
            foreach (var p in _fins)
            {
                // 선회할수록 부채가 펴지고 선회 쪽으로 기운다
                float spread = Mathf.Lerp(15f, 27f, turn);
                p.local = Quaternion.Euler(0f, 0f, Mathf.Clamp(-bend.y * 1.2f, -35f, 35f)) * Quaternion.Euler(-4f + Mathf.Abs(p.fin) * 3f, p.fin * spread, 0f);
            }
            foreach (var p in _bands)
            {
                // 웅크리면 띠가 눌려 굵어진다 (튀어 오르기 직전)
                float squash = crouch * (1f - .12f * p.band);
                p.stretch = new Vector3(1f + .18f * squash, 1f + .18f * squash, 1f - .35f * squash);
            }
            foreach (var p in _pieces)
            {
                if (p.a == null || !p.t) continue;
                p.a.Eval(out var pos, out var rot, out float s);
                p.t.SetPositionAndRotation(pos + rot * (p.offset * s), rot * p.local);
                p.t.localScale = p.stretch * (s * p.size / rootScale);
            }
            foreach (var s in _sails) UpdateSail(s, rootScale);
            foreach (var r in _ribbons) UpdateRibbon(r, dt);
            if (_crystalMat)
            {
                _pulse = Mathf.MoveTowards(_pulse, 0f, dt / .6f);
                float glow = .45f + 3f * _pulse * _pulse + .1f * Mathf.Sin(Time.time * 3f);
                _crystalMat.SetColor(EmissionId, _crystalColor * glow);
            }
        }

        static readonly List<Vector3> SailVerts = new List<Vector3>();
        static readonly List<int> SailTris = new List<int>();

        void UpdateSail(Sail s, float rootScale)
        {
            if (!s.renderer) return;
            int n = s.edge.Length;
            var tr = s.renderer.transform;
            SailVerts.Clear();
            SailTris.Clear();
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                s.edge[i].Eval(out var p, out _, out float sc);
                var inner = s.inner[i].Position();
                var dir = (p - inner).normalized;
                var q = p + dir * (s.ext[i] * sc);
                outer[i] = q;
                SailVerts.Add(tr.InverseTransformPoint(p - dir * (.06f * sc)));
                SailVerts.Add(tr.InverseTransformPoint(q));
            }
            // 앞면 + 뒷면 (날개 재질은 한쪽 면만 그린다)
            for (int side = 0; side < 2; side++)
            {
                int b = side * n * 2;
                if (side == 1) for (int i = 0; i < n * 2; i++) SailVerts.Add(SailVerts[i]);
                for (int i = 0; i < n - 1; i++)
                {
                    int a0 = b + i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                    if (side == 0) { SailTris.Add(a0); SailTris.Add(b0); SailTris.Add(a1); SailTris.Add(a1); SailTris.Add(b0); SailTris.Add(b1); }
                    else { SailTris.Add(a0); SailTris.Add(a1); SailTris.Add(b0); SailTris.Add(a1); SailTris.Add(b1); SailTris.Add(b0); }
                }
            }
            s.mesh.Clear();
            s.mesh.SetVertices(SailVerts);
            s.mesh.SetTriangles(SailTris, 0);
            s.mesh.RecalculateNormals();
            s.mesh.RecalculateBounds();
            for (int k = 0; k < s.veins.Length; k++)
            {
                var t = s.veins[k];
                if (!t) continue;
                s.vein[k].Eval(out var a, out var rot, out float sc);
                var b = outer[s.veinAt[k]];
                var d = b - a;
                float len = d.magnitude;
                if (len < 1e-4f) continue;
                t.SetPositionAndRotation(a, Quaternion.LookRotation(d / len, rot * Vector3.up));
                float w = .022f * sc;
                t.localScale = new Vector3(w, w, len) / rootScale;
            }
        }

        static readonly List<Vector3> RibbonVerts = new List<Vector3>();
        static readonly List<int> RibbonTris = new List<int>();

        void UpdateRibbon(Ribbon r, float dt)
        {
            if (!r.t) return;
            r.tip.Eval(out var tip, out var rot, out float sc);
            int n = r.pos.Length;
            float seg = r.seg * sc;
            if (!r.primed)
            {
                var back = -transform.forward;
                for (int i = 0; i < n; i++) r.pos[i] = r.prev[i] = tip + back * seg * i;
                r.primed = true;
            }
            r.pos[0] = tip;
            r.prev[0] = tip;
            // 몸 뒤쪽으로 흐르려 하면서 한 박자씩 늦게 따라온다: 회전하면 날개 끝이 도는 궤적이 나선으로 남는다
            var trail = -transform.forward;
            float pull = 1f - Mathf.Exp(-16f * dt);
            for (int i = 1; i < n; i++)
            {
                var v = (r.pos[i] - r.prev[i]) * .5f;
                r.prev[i] = r.pos[i];
                var rest = r.pos[i - 1] + trail * seg;
                r.pos[i] += v + (rest - r.pos[i]) * pull;
            }
            for (int iter = 0; iter < 2; iter++)
                for (int i = 1; i < n; i++)
                {
                    var d = r.pos[i] - r.pos[i - 1];
                    float len = d.magnitude;
                    if (len > 1e-5f) r.pos[i] = r.pos[i - 1] + d * (seg / len);
                }
            RibbonVerts.Clear();
            RibbonTris.Clear();
            var up = rot * Vector3.up;
            for (int i = 0; i < n; i++)
            {
                var tangent = (i < n - 1 ? r.pos[i + 1] - r.pos[i] : r.pos[i] - r.pos[i - 1]).normalized;
                var side = Vector3.Cross(tangent, up);
                if (side.sqrMagnitude < 1e-4f) side = rot * Vector3.right;
                side.Normalize();
                // 띠가 끝으로 갈수록 가늘어지고 한 번 꼬인다
                float t = i / (n - 1f);
                float w = r.width * sc * Mathf.Lerp(1f, .15f, t) * (.75f + .25f * Mathf.Sin(t * Mathf.PI * 2f + Time.time * 6f));
                side = Quaternion.AngleAxis(t * 160f, tangent) * side;
                RibbonVerts.Add(r.t.InverseTransformPoint(r.pos[i] - side * w * .5f));
                RibbonVerts.Add(r.t.InverseTransformPoint(r.pos[i] + side * w * .5f));
            }
            for (int i = 0; i < n * 2; i++) RibbonVerts.Add(RibbonVerts[i]);
            for (int i = 0; i < n - 1; i++)
            {
                int a0 = i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                RibbonTris.Add(a0); RibbonTris.Add(b0); RibbonTris.Add(a1); RibbonTris.Add(a1); RibbonTris.Add(b0); RibbonTris.Add(b1);
                int o = n * 2;
                RibbonTris.Add(o + a0); RibbonTris.Add(o + a1); RibbonTris.Add(o + b0); RibbonTris.Add(o + a1); RibbonTris.Add(o + b1); RibbonTris.Add(o + b0);
            }
            r.mesh.Clear();
            r.mesh.SetVertices(RibbonVerts);
            r.mesh.SetTriangles(RibbonTris, 0);
            r.mesh.RecalculateNormals();
            r.mesh.RecalculateBounds();
        }

        // ───────────────────────── 붙일 자리 ─────────────────────────

        sealed class Piece
        {
            public Transform t;
            public Anchor a;
            public Quaternion local = Quaternion.identity;
            public Vector3 offset;
            public Vector3 stretch = Vector3.one;
            public float size = 1f;
            public float fin;
            public int band;
        }

        /// <summary>꼬리 메시 (꼬리 뿌리 공간): 길이와 자리마다 단면</summary>
        sealed class TailInfo
        {
            public readonly float zMin, zMax, length;
            readonly Surface s;

            public TailInfo(Surface s)
            {
                this.s = s;
                zMin = float.MaxValue;
                zMax = float.MinValue;
                foreach (var p in s.pv) { zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z); }
                length = Mathf.Max(.1f, zMax - zMin);
            }

            public (Vector3 center, float radius) Section(float z)
            {
                float band = length * .03f;
                var c = Vector3.zero;
                int n = 0;
                foreach (var p in s.pv) if (Mathf.Abs(p.z - z) < band) { c += p; n++; }
                if (n == 0) return (new Vector3(0f, 0f, z), length * .05f);
                c /= n;
                float r = 0f;
                foreach (var p in s.pv) if (Mathf.Abs(p.z - z) < band) r = Mathf.Max(r, new Vector2(p.x - c.x, p.y - c.y).magnitude);
                c.z = z;
                return (c, Mathf.Max(r, length * .02f));
            }
        }

        /// <summary>
        /// 부위 메시 하나: 부드러운 몸 스킨(SkinnedMeshRenderer)이면 원래 메시 공간의 점을 뼈 가중치로 따라가고,
        /// 아니면 그 렌더러에 그대로 붙는다. pv·pn은 부위(part) 공간의 쉬는 자세 꼭짓점·법선
        /// </summary>
        sealed class Surface
        {
            public Renderer renderer; // 원래 메시 (스킨이면 숨겨진 원본)
            public Transform part;
            public SkinnedMeshRenderer skin;
            public Vector3[] pv, pn;
            Vector3[] mesh;
            BoneWeight[] weights;
            Matrix4x4[] bind;
            Transform[] bones;
            Matrix4x4 toMesh;

            public int Id => skin ? skin.GetInstanceID() : renderer ? renderer.GetInstanceID() : 0;

            public static Surface Find(Transform part, string prefix, bool rigidOnly = false)
            {
                if (!part) return null;
                SkinnedMeshRenderer best = null;
                if (!rigidOnly)
                {
                    int count = 0;
                    foreach (var s in part.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                    {
                        if (!s.enabled || !s.sharedMesh || !s.sharedMaterial || !s.sharedMaterial.name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                        if (s.sharedMesh.vertexCount > count) { count = s.sharedMesh.vertexCount; best = s; }
                    }
                }
                if (best)
                {
                    string name = best.name;
                    foreach (var suffix in new[] { "_Soft", "_Spine" })
                        if (name.EndsWith(suffix, StringComparison.Ordinal)) name = name.Substring(0, name.Length - suffix.Length);
                    foreach (var r in part.GetComponentsInChildren<MeshRenderer>(true))
                        if (r.name == name) return new Surface(part, r, best);
                }
                MeshRenderer rigid = null;
                int verts = 0;
                foreach (var r in part.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (!r.enabled || r.forceRenderingOff || !r.sharedMaterial || !r.sharedMaterial.name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                    if (mf.sharedMesh.vertexCount > verts) { verts = mf.sharedMesh.vertexCount; rigid = r; }
                }
                return rigid ? new Surface(part, rigid, null) : null;
            }

            Surface(Transform part, Renderer source, SkinnedMeshRenderer skin)
            {
                renderer = source;
                this.part = part;
                this.skin = skin;
                Mesh m = skin ? skin.sharedMesh : source.GetComponent<MeshFilter>().sharedMesh;
                mesh = m.vertices;
                var normals = m.normals;
                if (skin)
                {
                    weights = m.boneWeights;
                    bind = m.bindposes;
                    bones = skin.bones;
                }
                else
                {
                    weights = new BoneWeight[mesh.Length];
                    for (int i = 0; i < weights.Length; i++) weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
                    bind = new[] { Matrix4x4.identity };
                    bones = new[] { source.transform };
                }
                // 스킨 메시의 꼭짓점은 원본 렌더러 공간에 있다
                var toPart = part.worldToLocalMatrix * source.transform.localToWorldMatrix;
                toMesh = toPart.inverse;
                pv = new Vector3[mesh.Length];
                for (int i = 0; i < mesh.Length; i++) pv[i] = toPart.MultiplyPoint3x4(mesh[i]);
                if (normals != null && normals.Length == mesh.Length)
                {
                    pn = new Vector3[mesh.Length];
                    for (int i = 0; i < mesh.Length; i++) pn[i] = toPart.MultiplyVector(normals[i]).normalized;
                }
            }

            /// <summary>쉬는 자세의 원래 색 (몸 칠하기가 넣은 색)</summary>
            public Color Color(Color fallback)
            {
                var r = skin ? (Renderer)skin : renderer;
                if (!r) return fallback;
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                if (!block.isEmpty)
                {
                    var c = block.GetColor(BaseColorId);
                    if (c.maxColorComponent > 0f) return c;
                }
                var mat = r.sharedMaterial;
                return mat && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : fallback;
            }

            /// <summary>부위 공간의 점에 붙는 자리 (가까운 꼭짓점의 뼈 가중치를 빌린다)</summary>
            public Anchor At(Vector3 point, Vector3 forward, Vector3 up)
            {
                int best = 0;
                float bd = float.MaxValue;
                for (int i = 0; i < pv.Length; i++)
                {
                    float d = (pv[i] - point).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; }
                }
                var mp = toMesh.MultiplyPoint3x4(point);
                var mf = toMesh.MultiplyPoint3x4(point + forward.normalized * Anchor.D);
                var mu = toMesh.MultiplyPoint3x4(point + up.normalized * Anchor.D);
                var w = weights[best];
                var list = new List<(int, float)>();
                if (w.weight0 > .001f) list.Add((w.boneIndex0, w.weight0));
                if (w.weight1 > .001f) list.Add((w.boneIndex1, w.weight1));
                if (w.weight2 > .001f) list.Add((w.boneIndex2, w.weight2));
                if (w.weight3 > .001f) list.Add((w.boneIndex3, w.weight3));
                if (list.Count == 0) list.Add((0, 1f));
                float total = 0f;
                foreach (var (_, wt) in list) total += wt;
                var a = new Anchor(list.Count);
                for (int k = 0; k < list.Count; k++)
                {
                    var (bi, wt) = list[k];
                    bi = Mathf.Clamp(bi, 0, bones.Length - 1);
                    var bp = bind[Mathf.Min(bi, bind.Length - 1)];
                    a.Set(k, bones[bi], wt / total, bp.MultiplyPoint3x4(mp), bp.MultiplyPoint3x4(mf), bp.MultiplyPoint3x4(mu));
                }
                return a;
            }
        }

        /// <summary>뼈 몇 개에 가중치로 붙은 점 하나와 그 자리의 앞·위 방향 (스킨과 똑같이 계산한다)</summary>
        sealed class Anchor
        {
            public const float D = .1f;
            readonly Transform[] b;
            readonly float[] w;
            readonly Vector3[] p, f, u;

            public Anchor(int n)
            {
                b = new Transform[n];
                w = new float[n];
                p = new Vector3[n];
                f = new Vector3[n];
                u = new Vector3[n];
            }

            public void Set(int k, Transform bone, float weight, Vector3 point, Vector3 fwd, Vector3 up)
            {
                b[k] = bone;
                w[k] = weight;
                p[k] = point;
                f[k] = fwd;
                u[k] = up;
            }

            public bool Alive
            {
                get
                {
                    foreach (var t in b) if (!t) return false;
                    return true;
                }
            }

            public Vector3 Position()
            {
                var r = Vector3.zero;
                for (int k = 0; k < b.Length; k++) if (b[k]) r += w[k] * b[k].TransformPoint(p[k]);
                return r;
            }

            public void Eval(out Vector3 pos, out Quaternion rot, out float scale)
            {
                Vector3 P = Vector3.zero, F = Vector3.zero, U = Vector3.zero;
                for (int k = 0; k < b.Length; k++)
                {
                    if (!b[k]) continue;
                    var m = b[k].localToWorldMatrix;
                    P += w[k] * m.MultiplyPoint3x4(p[k]);
                    F += w[k] * m.MultiplyPoint3x4(f[k]);
                    U += w[k] * m.MultiplyPoint3x4(u[k]);
                }
                pos = P;
                var fwd = F - P;
                var up = U - P;
                scale = fwd.magnitude / D;
                rot = fwd.sqrMagnitude > 1e-10f ? Quaternion.LookRotation(fwd, up.sqrMagnitude > 1e-10f ? up : Vector3.up) : Quaternion.identity;
            }
        }
    }

    /// <summary>몸 변화에 쓰는 매끈한 메시 (각진 기본 도형 대신)</summary>
    public static class MorphMesh
    {
        /// <summary>
        /// 칼날·깃털·비늘판: +z로 len만큼 뻗고, 폭은 뿌리와 끝에서 0으로 줄어드는 매끈한 잎 모양.
        /// 가운데 줄기가 도톰하고 가장자리는 얇다. cup = 가장자리가 들리는 양(음수면 가장자리가 내려가 볼록), bend = 끝이 들리는 양.
        /// tipPow가 작을수록 가장 넓은 곳이 뿌리 쪽으로 가 끝이 길고 뾰족하다
        /// </summary>
        public static Mesh Blade(float len, float width, float thick, float cup, float bend, float tipPow = .75f, int seg = 14, int across = 5)
        {
            var v = new List<Vector3>();
            var tris = new List<int>();
            int cols = across * 2 + 1;
            for (int side = 0; side < 2; side++)
            {
                int start = v.Count;
                for (int i = 0; i <= seg; i++)
                {
                    float uu = i / (float)seg;
                    float shape = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(uu, tipPow))), .8f);
                    float hw = width * .5f * shape;
                    for (int j = 0; j < cols; j++)
                    {
                        float s = -1f + 2f * j / (cols - 1);
                        float swell = thick * Mathf.Sqrt(Mathf.Max(0f, 1f - s * s)) * shape;
                        float y = (side == 0 ? swell : -swell * .6f) + cup * s * s * shape + bend * uu * uu;
                        v.Add(new Vector3(s * hw, y, uu * len));
                    }
                }
                for (int i = 0; i < seg; i++)
                    for (int j = 0; j < cols - 1; j++)
                    {
                        int a = start + i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                        if (side == 0) { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                        else { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c); }
                    }
            }
            return Finish("Blade", v, tris);
        }

        /// <summary>z축을 도는 회전체: 자리마다 반지름 (끝이 0이면 닫힌다)</summary>
        public static Mesh Lathe(float[] z, float[] radius, int sides, string name = "Lathe")
        {
            var v = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < z.Length; i++)
                for (int k = 0; k < sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(a) * radius[i], Mathf.Sin(a) * radius[i], z[i]));
                }
            for (int i = 0; i < z.Length - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = i * sides + k, b = i * sides + (k + 1) % sides, c = a + sides, d = b + sides;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            return Finish(name, v, tris);
        }

        /// <summary>몸통에 감기는 띠: 반지름 r 위로 h만큼 둥글게 솟고, 꼬리 방향 폭 w</summary>
        public static Mesh Band(float r, float h, float w, int sides)
        {
            const int N = 9;
            var z = new float[N];
            var rad = new float[N];
            for (int i = 0; i < N; i++)
            {
                float s = -1f + 2f * i / (N - 1);
                z[i] = s * w;
                rad[i] = r + h * Mathf.Sqrt(Mathf.Max(0f, 1f - s * s));
            }
            return Lathe(z, rad, sides, "Band");
        }

        /// <summary>길이를 따라 굵기가 바뀌는 관 (끝 반지름이 0이면 뾰족하게 닫힌다)</summary>
        public static Mesh Tube(Vector3[] path, float[] radius, int sides)
        {
            var v = new List<Vector3>();
            var tris = new List<int>();
            Vector3 normal = Vector3.up;
            for (int i = 0; i < path.Length; i++)
            {
                var t = (i < path.Length - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1]).normalized;
                normal = Vector3.ProjectOnPlane(normal, t);
                if (normal.sqrMagnitude < 1e-6f) normal = Vector3.ProjectOnPlane(Vector3.right, t);
                normal.Normalize();
                var bin = Vector3.Cross(t, normal);
                for (int k = 0; k < sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    v.Add(path[i] + (normal * Mathf.Cos(a) + bin * Mathf.Sin(a)) * radius[i]);
                }
            }
            for (int i = 0; i < path.Length - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = i * sides + k, b = i * sides + (k + 1) % sides, c = a + sides, d = b + sides;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            // 시작 끝 막기
            if (radius[0] > 0f)
            {
                int center = v.Count;
                v.Add(path[0]);
                for (int k = 0; k < sides; k++) { tris.Add(center); tris.Add(k); tris.Add((k + 1) % sides); }
            }
            return Finish("Tube", v, tris);
        }

        /// <summary>발톱·뿔: +z로 뻗으며 아래(-y)로 curve도만큼 휘고 끝이 뾰족하다</summary>
        public static Mesh Horn(float len, float r0, float curve, int seg)
        {
            var path = new Vector3[seg + 1];
            var rad = new float[seg + 1];
            float arc = curve * Mathf.Deg2Rad;
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                if (arc < 1e-3f) path[i] = new Vector3(0f, 0f, t * len);
                else
                {
                    float R = len / arc;
                    path[i] = new Vector3(0f, -(R - R * Mathf.Cos(arc * t)), R * Mathf.Sin(arc * t));
                }
                rad[i] = r0 * Mathf.Pow(1f - t, .85f) * (t < .08f ? Mathf.Lerp(.85f, 1f, t / .08f) : 1f);
            }
            return Tube(path, rad, 10);
        }

        /// <summary>결정: 높이 1(+z), 육각 기둥에 뾰족한 머리. 면이 또렷하게 각진 보석 (크기는 transform으로)</summary>
        public static Mesh Crystal(float h, float r, int sides)
        {
            var m = Lathe(new[] { -.08f * h, 0f, .6f * h, .66f * h, h }, new[] { r * .55f, r, r * .92f, r * .8f, 0f }, sides, "Crystal");
            // 면마다 꼭짓점을 따로 두어 보석처럼 또렷한 면
            var src = m.vertices;
            var idx = m.triangles;
            var v = new Vector3[idx.Length];
            var t = new int[idx.Length];
            for (int i = 0; i < idx.Length; i++) { v[i] = src[idx[i]]; t[i] = i; }
            m.Clear();
            m.vertices = v;
            m.triangles = t;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh Finish(string name, List<Vector3> v, List<int> tris)
        {
            var m = new Mesh { name = "Morph_" + name };
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
