using System.Collections.Generic;
using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>네임드 몬스터 모습에서 움직이는 부분 (날개·머리·꼬리)과 눈</summary>
    public class NamedBody
    {
        public Transform root, visual, wingL, wingR, head, tail;
        public Renderer[] eyes;
        /// <summary>날갯짓 폭 (deg)과 빠르기</summary>
        public float flapAmp = 38f, flapSpeed = 4.2f;
    }

    /// <summary>
    /// 네임드 몬스터 6종의 모습 (R-346). 있는 동물이 아니라 판타지 몬스터로, 모두 날개가 있어 하늘에서 맞서고 펫이 되어 따라 난다.
    /// 상자·공 대신 단면을 이어 붙인 매끈한 몸통(BeastMesh.Loft), 끝이 가늘어지는 뿔·다리·꼬리, 막·깃털 날개로 조립한다.
    ///  · 고향 돌깃 코카트리스: 통통한 새 몸에 뱀 꼬리, 붉은 볏, 돌빛 깃털 날개
    ///  · 안개 숲 이끼뿔 페리톤: 사슴 몸에 이끼 낀 가지뿔, 초록 깃털 날개
    ///  · 거울 호수 물날개 서펜트: 다리 없는 긴 뱀 몸, 지느러미 볏, 푸른 막 날개
    ///  · 불꽃 봉우리 잿불 키메라: 사자 몸에 불씨 갈기, 굽은 염소 뿔, 뱀 머리 꼬리, 검붉은 막 날개
    ///  · 달빛 고원 달그림자 만티코어: 보랏빛 사자 몸, 등 위로 휜 전갈 꼬리와 빛나는 독침, 막 날개
    ///  · 바위굴 바위껍질 가고일: 웅크린 바위 몸, 굵은 뿔과 팔, 돌 막 날개
    /// size 1 = 몸길이 2m쯤. 원점은 몸통 가운데, +z가 앞.
    /// </summary>
    public static class NamedLook
    {
        static Material _mat;
        static readonly Dictionary<Color, Material> _glows = new Dictionary<Color, Material>();

        internal static Material Mat
        {
            get
            {
                if (_mat) return _mat;
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) shader = Shader.Find("Standard");
                _mat = new Material(shader) { name = "NamedBeast" };
                if (_mat.HasProperty("_Smoothness")) _mat.SetFloat("_Smoothness", 0.18f);
                return _mat;
            }
        }

        internal static Material Glow(Color c)
        {
            if (_glows.TryGetValue(c, out var m) && m) return m;
            m = new Material(Mat) { name = "NamedGlow", color = c };
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 2.4f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return _glows[c] = m;
        }

        public static NamedBody Build(string id, Transform parent, float size)
        {
            var root = new GameObject("Named_" + id).transform;
            if (parent) root.SetParent(parent, false);
            var visual = new GameObject("Body").transform;
            visual.SetParent(root, false);
            visual.localScale = Vector3.one * size;
            var b = new NamedBody { root = root, visual = visual };
            switch (id)
            {
                case "named_peryton": Peryton(b); break;
                case "named_amphiptere": Amphiptere(b); break;
                case "named_chimera": Chimera(b); break;
                case "named_manticore": Manticore(b); break;
                case "named_gargoyle": Gargoyle(b); break;
                default: Cockatrice(b); break;
            }
            return b;
        }

        /// <summary>
        /// 날갯짓·숨쉬기·꼬리 흔들기 (phase = 시간, calm = 기절해 축 늘어짐).
        /// gait &gt; 0이면 땅에서 달린다: 날개를 등 뒤로 접고 몸이 걸음마다 들썩인다 (gait = 걸음 빠르기 0~1)
        /// </summary>
        public static void Animate(NamedBody b, float time, bool limp, float flapScale = 1f, float gait = 0f)
        {
            if (b == null) return;
            if (gait > 0f && !limp)
            {
                // 날개 접기: 등 뒤로 젖히고 살짝 들썩인다
                float lift = Mathf.Sin(time * 9f * gait) * 4f;
                if (b.wingL) b.wingL.localRotation = Quaternion.Euler(0f, -72f, 18f + lift);
                if (b.wingR) b.wingR.localRotation = Quaternion.Euler(0f, 72f, -18f - lift);
                if (b.visual)
                {
                    float step = Mathf.Abs(Mathf.Sin(time * 9f * gait));
                    b.visual.localPosition = Vector3.up * (step * 0.09f * b.visual.localScale.y);
                    b.visual.localRotation = Quaternion.Euler(Mathf.Sin(time * 18f * gait) * 3f * gait, 0f, 0f);
                }
            }
            else
            {
                float amp = limp ? 4f : b.flapAmp * flapScale;
                float a = Mathf.Sin(time * (limp ? 1.2f : b.flapSpeed)) * amp + (limp ? -25f : 6f);
                if (b.wingL) b.wingL.localRotation = Quaternion.Euler(0f, 0f, -a);
                if (b.wingR) b.wingR.localRotation = Quaternion.Euler(0f, 0f, a);
                if (b.visual)
                {
                    b.visual.localPosition = Vector3.zero;
                    b.visual.localRotation = Quaternion.identity;
                }
            }
            if (b.head) b.head.localRotation = Quaternion.Euler(limp ? 25f : Mathf.Sin(time * 1.3f) * 6f, Mathf.Sin(time * 0.7f) * (limp ? 2f : 12f), 0f);
            if (b.tail) b.tail.localRotation = Quaternion.Euler(Mathf.Sin(time * 1.1f) * (limp ? 2f : 8f), Mathf.Sin(time * 1.6f) * (limp ? 3f : 18f), 0f);
        }

        // ───────── 조각 ─────────

        static GameObject Piece(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 euler, Vector3 scale, Color c, bool glow = false, bool shadows = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = glow ? Glow(c) : DragonRecipe.Core.TintCache.Get(Mat, c);
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Transform Pivot(Transform parent, string name, Vector3 pos, Vector3 euler = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(euler);
            return t;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static Renderer Eye(Transform parent, Vector3 pos, float s, Color c) =>
            Piece(parent, "Eye", BeastMesh.Egg(), pos, Vector3.zero, V(s, s, s * 0.8f), c, glow: true, shadows: false).GetComponent<Renderer>();

        /// <summary>몸통: z(-1 꼬리 쪽 ~ +1 가슴 쪽) 단면 목록으로 매끈하게</summary>
        static Mesh Torso(string key, params (float z, float y, float rx, float ry)[] rows)
        {
            var rings = new List<BeastMesh.Ring>();
            foreach (var r in rows) rings.Add(new BeastMesh.Ring(r.z, r.y, r.rx, r.ry));
            return BeastMesh.Loft("Named_" + key, rings, 18);
        }

        /// <summary>두 마디 다리 (넓적다리 + 정강이 + 발). 원점 = 엉덩이·어깨</summary>
        static void Leg(Transform parent, Vector3 hip, float side, float len, float thick, Color c, Color claw, bool bird = false, float lean = 0f)
        {
            var thigh = Pivot(parent, "Leg", hip, V(lean, 0f, 0f));
            Piece(thigh, "Thigh", BeastMesh.Taper(thick, thick * 0.6f, 0f), Vector3.zero, V(100f, 0f, 0f), V(1f, 1f, len * 0.55f), c);
            var knee = Pivot(thigh, "Knee", V(0f, -len * 0.53f, -0.04f));
            Piece(knee, "Shin", BeastMesh.Taper(thick * 0.62f, thick * 0.38f, 0f), Vector3.zero, V(bird ? 70f : 82f, 0f, 0f), V(1f, 1f, len * 0.5f), bird ? claw : c);
            var foot = Pivot(knee, "Foot", V(0f, -len * 0.48f, bird ? 0.12f : 0.06f));
            for (int t = -1; t <= 1; t++)
                Piece(foot, "Toe", BeastMesh.Taper(thick * 0.28f, 0.006f, -0.06f), V(t * thick * 0.35f, 0f, 0f), V(8f, t * 20f, 0f), V(1f, 1f, bird ? 0.28f : 0.2f), claw, shadows: false);
        }

        static void Wings(NamedBody b, Vector3 shoulder, Mesh wing, float scale, Color c, float sweep = 10f)
        {
            b.wingL = Pivot(b.visual, "WingL", V(-shoulder.x, shoulder.y, shoulder.z));
            b.wingR = Pivot(b.visual, "WingR", shoulder);
            Piece(b.wingL, "Wing", wing, Vector3.zero, V(0f, sweep, 0f), V(-scale, scale, scale), c);
            Piece(b.wingR, "Wing", wing, Vector3.zero, V(0f, -sweep, 0f), V(scale, scale, scale), c);
        }

        // ───────── 고향: 돌깃 코카트리스 ─────────

        static void Cockatrice(NamedBody b)
        {
            var v = b.visual;
            var body = new Color(0.78f, 0.62f, 0.42f);
            var feather = new Color(0.55f, 0.52f, 0.47f);
            var comb = new Color(0.85f, 0.2f, 0.15f);
            var beak = new Color(0.95f, 0.75f, 0.25f);
            var scale = new Color(0.45f, 0.5f, 0.32f);
            Piece(v, "Torso", Torso("Cockatrice", (-0.7f, 0.05f, 0.18f, 0.2f), (-0.4f, 0f, 0.42f, 0.42f), (0f, 0f, 0.52f, 0.5f), (0.35f, 0.08f, 0.46f, 0.46f), (0.62f, 0.22f, 0.3f, 0.32f)), Vector3.zero, Vector3.zero, Vector3.one, body);
            // 가슴 깃털 덧층
            Piece(v, "Ruff", BeastMesh.Egg(0.4f, 0.4f), V(0f, -0.08f, 0.32f), V(-10f, 0f, 0f), V(0.82f, 0.74f, 0.6f), feather);
            b.head = Pivot(v, "Head", V(0f, 0.42f, 0.7f));
            Piece(b.head, "Neck", BeastMesh.Taper(0.2f, 0.16f, 0.05f), V(0f, -0.25f, -0.1f), V(-55f, 0f, 0f), V(1f, 1f, 0.45f), body);
            Piece(b.head, "Skull", BeastMesh.Egg(0.25f), V(0f, 0.08f, 0.08f), Vector3.zero, V(0.32f, 0.3f, 0.36f), body);
            Piece(b.head, "Beak", BeastMesh.Taper(0.09f, 0.005f, -0.12f), V(0f, 0.04f, 0.26f), Vector3.zero, V(1f, 0.8f, 0.3f), beak);
            Piece(b.head, "Comb", BeastMesh.Fin(0.22f, 3), V(0f, 0.2f, -0.06f), V(-90f, 0f, 90f), V(1f, 1f, 0.32f), comb);
            Piece(b.head, "Wattle", BeastMesh.Egg(), V(0f, -0.09f, 0.2f), Vector3.zero, V(0.08f, 0.14f, 0.08f), comb);
            b.eyes = new[] { Eye(b.head, V(-0.13f, 0.12f, 0.16f), 0.08f, new Color(1f, 0.85f, 0.2f)), Eye(b.head, V(0.13f, 0.12f, 0.16f), 0.08f, new Color(1f, 0.85f, 0.2f)) };
            // 뱀 꼬리: 비늘 줄무늬를 두르고 끝이 위로 말린다
            b.tail = Pivot(v, "Tail", V(0f, 0.04f, -0.7f));
            var tail = BeastMesh.Tube("NamedCockTail", u => Mathf.Lerp(0.17f, 0.02f, u) * (1f + 0.1f * Mathf.Sin(u * 40f)), u => 0.25f * u * u * u);
            Piece(b.tail, "Snake", tail, Vector3.zero, V(0f, 180f, 0f), V(1f, 1f, 1.7f), scale);
            foreach (int s in new[] { -1, 1 })
                Leg(v, V(s * 0.24f, -0.25f, 0.05f), s, 0.62f, 0.09f, beak, new Color(0.35f, 0.3f, 0.25f), bird: true);
            Wings(b, V(0.32f, 0.3f, 0.12f), BeastMesh.FeatherWing(1.55f, 0.85f, 10), 1f, feather);
            b.flapAmp = 42f;
        }

        // ───────── 안개 숲: 이끼뿔 페리톤 ─────────

        static void Peryton(NamedBody b)
        {
            var v = b.visual;
            var hide = new Color(0.48f, 0.38f, 0.26f);
            var belly = new Color(0.72f, 0.64f, 0.5f);
            var moss = new Color(0.34f, 0.52f, 0.28f);
            var antler = new Color(0.82f, 0.76f, 0.62f);
            var hoof = new Color(0.18f, 0.15f, 0.12f);
            Piece(v, "Torso", Torso("Peryton", (-0.9f, 0.08f, 0.2f, 0.24f), (-0.6f, 0.02f, 0.36f, 0.4f), (-0.1f, 0f, 0.4f, 0.44f), (0.4f, 0.04f, 0.38f, 0.46f), (0.75f, 0.2f, 0.24f, 0.3f)), Vector3.zero, Vector3.zero, Vector3.one, hide);
            Piece(v, "Belly", BeastMesh.Egg(0f, 0.3f), V(0f, -0.2f, -0.05f), Vector3.zero, V(0.6f, 0.42f, 1.3f), belly);
            b.head = Pivot(v, "Head", V(0f, 0.55f, 0.82f));
            Piece(b.head, "Neck", BeastMesh.Taper(0.2f, 0.13f, 0f), V(0f, -0.42f, -0.18f), V(-60f, 0f, 0f), V(1f, 1f, 0.6f), hide);
            Piece(b.head, "Skull", BeastMesh.Egg(-0.3f), V(0f, 0.04f, 0.12f), V(18f, 0f, 0f), V(0.24f, 0.24f, 0.46f), hide);
            Piece(b.head, "Muzzle", BeastMesh.Egg(), V(0f, -0.06f, 0.34f), V(18f, 0f, 0f), V(0.15f, 0.13f, 0.16f), belly);
            b.eyes = new[] { Eye(b.head, V(-0.1f, 0.1f, 0.2f), 0.06f, new Color(0.6f, 1f, 0.55f)), Eye(b.head, V(0.1f, 0.1f, 0.2f), 0.06f, new Color(0.6f, 1f, 0.55f)) };
            foreach (int s in new[] { -1, 1 })
            {
                Piece(b.head, "Ear", BeastMesh.Taper(0.05f, 0.005f, 0.04f), V(s * 0.12f, 0.12f, 0.02f), V(-20f, s * 60f, 0f), V(1f, 0.5f, 0.18f), hide);
                // 가지뿔: 줄기에서 갈래가 뻗고, 이끼가 늘어진다
                var beam = Pivot(b.head, "Antler", V(s * 0.08f, 0.18f, 0.02f), V(-62f, s * 22f, 0f));
                Piece(beam, "Beam", BeastMesh.Taper(0.04f, 0.012f, 0.25f), Vector3.zero, Vector3.zero, V(1f, 1f, 0.85f), antler);
                for (int t = 0; t < 3; t++)
                {
                    float z = 0.25f + t * 0.2f;
                    Piece(beam, "Tine", BeastMesh.Taper(0.022f, 0.004f, 0.12f), V(0f, 0.02f + z * z * 0.25f, z), V(-30f - t * 8f, s * (35f - t * 10f), 0f), V(1f, 1f, 0.32f - t * 0.05f), antler, shadows: false);
                    Piece(beam, "Moss", BeastMesh.Egg(0f, 0.6f), V(0f, -0.04f + z * z * 0.25f, z), Vector3.zero, V(0.07f, 0.1f, 0.09f), moss, shadows: false);
                }
            }
            b.tail = Pivot(v, "Tail", V(0f, 0.15f, -0.92f));
            Piece(b.tail, "Scut", BeastMesh.FeatherWing(0.35f, 0.25f, 5), Vector3.zero, V(0f, 90f, -20f), Vector3.one, moss);
            foreach (int s in new[] { -1, 1 })
            {
                Leg(v, V(s * 0.22f, -0.22f, 0.5f), s, 0.85f, 0.08f, hide, hoof, lean: -4f);
                Leg(v, V(s * 0.22f, -0.2f, -0.6f), s, 0.85f, 0.1f, hide, hoof, lean: 6f);
            }
            Wings(b, V(0.3f, 0.28f, 0.3f), BeastMesh.FeatherWing(1.7f, 0.8f, 11), 1f, moss, 14f);
            b.flapAmp = 40f;
        }

        // ───────── 거울 호수: 물날개 서펜트 ─────────

        static void Amphiptere(NamedBody b)
        {
            var v = b.visual;
            var skin = new Color(0.22f, 0.5f, 0.68f);
            var belly = new Color(0.72f, 0.86f, 0.82f);
            var fin = new Color(0.4f, 0.78f, 0.85f);
            var membrane = new Color(0.32f, 0.62f, 0.82f);
            // 몸: S자로 굽이치는 긴 관. 앞이 굵고 꼬리로 갈수록 가늘다
            var bodyMesh = BeastMesh.Tube("NamedAmphiBody", u => Mathf.Lerp(0.26f, 0.03f, u * u) * (1f + 0.25f * Mathf.Sin(Mathf.Min(1f, u * 3f) * Mathf.PI)),
                u => Mathf.Sin(u * Mathf.PI * 1.6f) * 0.22f, 0.85f, 26);
            b.tail = Pivot(v, "Tail", V(0f, 0f, 0.55f));
            Piece(b.tail, "Coil", bodyMesh, Vector3.zero, V(0f, 180f, 0f), V(1f, 1f, 3.2f), skin);
            Piece(b.tail, "BellyLine", bodyMesh, V(0f, -0.06f, 0f), V(0f, 180f, 0f), V(0.82f, 0.9f, 3.15f), belly);
            Piece(b.tail, "Dorsal", BeastMesh.Fin(0.2f, 6), V(0f, 0.2f, -0.2f), V(0f, 180f, 90f), V(1f, 1f, 2.2f), fin, shadows: false);
            Piece(b.tail, "TailFin", BeastMesh.BatWing(0.45f, 0.4f), V(0f, -0.4f, -3.1f), V(0f, 0f, 90f), Vector3.one, fin);
            b.head = Pivot(v, "Head", V(0f, 0.06f, 0.6f));
            Piece(b.head, "Skull", BeastMesh.Egg(-0.4f), V(0f, 0.02f, 0.22f), Vector3.zero, V(0.36f, 0.28f, 0.6f), skin);
            Piece(b.head, "Jaw", BeastMesh.Egg(-0.5f), V(0f, -0.08f, 0.24f), V(6f, 0f, 0f), V(0.3f, 0.14f, 0.5f), belly);
            Piece(b.head, "Frill", BeastMesh.Fin(0.3f, 4), V(0f, 0.12f, 0.05f), V(-90f, 0f, 90f), V(1f, 1f, 0.45f), fin, shadows: false);
            foreach (int s in new[] { -1, 1 })
            {
                Piece(b.head, "Whisker", BeastMesh.Taper(0.02f, 0.003f, -0.2f), V(s * 0.12f, -0.04f, 0.42f), V(10f, s * 40f, 0f), V(1f, 1f, 0.5f), fin, shadows: false);
                Piece(b.head, "Cheek", BeastMesh.Fin(0.14f, 3), V(s * 0.16f, 0f, 0.06f), V(0f, s * -50f, 90f), V(1f, 1f, 0.3f), fin, shadows: false);
            }
            b.eyes = new[] { Eye(b.head, V(-0.13f, 0.08f, 0.36f), 0.08f, new Color(0.6f, 1f, 1f)), Eye(b.head, V(0.13f, 0.08f, 0.36f), 0.08f, new Color(0.6f, 1f, 1f)) };
            Wings(b, V(0.22f, 0.16f, 0.25f), BeastMesh.BatWing(1.8f, 0.9f), 1f, membrane, 6f);
            b.flapAmp = 34f;
            b.flapSpeed = 3.6f;
        }

        // ───────── 불꽃 봉우리: 잿불 키메라 ─────────

        static void Chimera(NamedBody b)
        {
            var v = b.visual;
            var fur = new Color(0.55f, 0.24f, 0.14f);
            var dark = new Color(0.2f, 0.12f, 0.1f);
            var ember = new Color(1f, 0.45f, 0.08f);
            var horn = new Color(0.82f, 0.74f, 0.6f);
            var snake = new Color(0.3f, 0.4f, 0.2f);
            Piece(v, "Torso", Torso("Chimera", (-0.85f, 0.05f, 0.22f, 0.26f), (-0.5f, 0f, 0.38f, 0.42f), (0f, 0.02f, 0.44f, 0.48f), (0.45f, 0.1f, 0.5f, 0.56f), (0.8f, 0.22f, 0.32f, 0.38f)), Vector3.zero, Vector3.zero, Vector3.one, fur);
            // 불씨 갈기: 목 둘레로 뾰족한 털이 겹겹이, 끝이 달아오른다
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * 360f;
                var dir = Quaternion.Euler(0f, 0f, a) * Vector3.up;
                var at = V(0f, 0.3f, 0.62f) + dir * 0.36f;
                var rot = Quaternion.LookRotation(Vector3.back + dir * 1.3f).eulerAngles;
                Piece(v, "Mane", BeastMesh.Taper(0.09f, 0.01f, 0.12f), at, rot, V(1f, 1f, 0.55f), i % 2 == 0 ? dark : fur);
                if (i % 3 == 0) Piece(v, "Ember", BeastMesh.Egg(), at - V(0f, 0f, 0.42f) + dir * 0.18f, Vector3.zero, Vector3.one * 0.06f, ember, glow: true, shadows: false);
            }
            b.head = Pivot(v, "Head", V(0f, 0.38f, 0.95f));
            Piece(b.head, "Skull", BeastMesh.Egg(0.2f), V(0f, 0f, 0.05f), Vector3.zero, V(0.42f, 0.38f, 0.46f), fur);
            Piece(b.head, "Snout", BeastMesh.Egg(-0.2f), V(0f, -0.08f, 0.26f), Vector3.zero, V(0.26f, 0.2f, 0.24f), fur);
            Piece(b.head, "Nose", BeastMesh.Egg(), V(0f, -0.02f, 0.38f), Vector3.zero, V(0.1f, 0.06f, 0.06f), dark);
            foreach (int s in new[] { -1, 1 })
            {
                // 뒤로 굽어 말린 염소 뿔
                var hb = Pivot(b.head, "Horn", V(s * 0.13f, 0.16f, 0f), V(-20f, s * 150f, 0f));
                Piece(hb, "Horn", BeastMesh.Taper(0.07f, 0.01f, 0.5f), Vector3.zero, Vector3.zero, V(1f, 1f, 0.5f), horn);
                Piece(b.head, "Fang", BeastMesh.Taper(0.02f, 0.002f, 0f), V(s * 0.07f, -0.16f, 0.32f), V(95f, 0f, 0f), V(1f, 1f, 0.12f), horn, shadows: false);
            }
            b.eyes = new[] { Eye(b.head, V(-0.13f, 0.07f, 0.2f), 0.07f, ember), Eye(b.head, V(0.13f, 0.07f, 0.2f), 0.07f, ember) };
            // 꼬리 끝은 뱀 머리
            b.tail = Pivot(v, "Tail", V(0f, 0.15f, -0.86f));
            var tail = BeastMesh.Tube("NamedChimeraTail", u => Mathf.Lerp(0.09f, 0.05f, u), u => 0.5f * u * u, 1f, 16);
            Piece(b.tail, "Tail", tail, Vector3.zero, V(0f, 180f, 0f), V(1f, 1f, 1.1f), snake);
            var sh = Pivot(b.tail, "SnakeHead", V(0f, 0.52f, -1.12f), V(-30f, 180f, 0f));
            Piece(sh, "Skull", BeastMesh.Egg(-0.3f), V(0f, 0f, 0.06f), Vector3.zero, V(0.14f, 0.1f, 0.2f), snake);
            Piece(sh, "Eye", BeastMesh.Egg(), V(0f, 0.04f, 0.1f), Vector3.zero, V(0.12f, 0.03f, 0.03f), ember, glow: true, shadows: false);
            foreach (int s in new[] { -1, 1 })
            {
                Leg(v, V(s * 0.26f, -0.24f, 0.5f), s, 0.78f, 0.12f, fur, dark, lean: -4f);
                Leg(v, V(s * 0.26f, -0.22f, -0.55f), s, 0.78f, 0.13f, fur, dark, lean: 6f);
            }
            Wings(b, V(0.32f, 0.36f, 0.25f), BeastMesh.BatWing(1.9f, 1f), 1f, new Color(0.35f, 0.12f, 0.1f));
            // 날개 막에 불씨 자국
            foreach (var w in new[] { b.wingL, b.wingR })
                for (int i = 0; i < 3; i++)
                    Piece(w, "Spark", BeastMesh.Egg(), V((w == b.wingL ? -1f : 1f) * (0.5f + i * 0.4f), 0.05f, -0.1f - i * 0.08f), Vector3.zero, V(0.07f, 0.02f, 0.07f), ember, glow: true, shadows: false);
            b.flapAmp = 36f;
        }

        // ───────── 달빛 고원: 달그림자 만티코어 ─────────

        static void Manticore(NamedBody b)
        {
            var v = b.visual;
            var fur = new Color(0.36f, 0.32f, 0.55f);
            var dark = new Color(0.16f, 0.14f, 0.26f);
            var shell = new Color(0.25f, 0.22f, 0.4f);
            var glow = new Color(0.65f, 0.85f, 1f);
            Piece(v, "Torso", Torso("Manticore", (-0.85f, 0.06f, 0.24f, 0.26f), (-0.45f, 0f, 0.42f, 0.44f), (0.05f, 0.02f, 0.48f, 0.5f), (0.5f, 0.1f, 0.5f, 0.56f), (0.82f, 0.24f, 0.32f, 0.36f)), Vector3.zero, Vector3.zero, Vector3.one, fur);
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * 360f;
                var dir = Quaternion.Euler(0f, 0f, a) * Vector3.up;
                var rot = Quaternion.LookRotation(Vector3.back + dir * 1.1f).eulerAngles;
                Piece(v, "Mane", BeastMesh.Taper(0.1f, 0.012f, 0.08f), V(0f, 0.3f, 0.66f) + dir * 0.36f, rot, V(1f, 1f, 0.5f), dark);
            }
            b.head = Pivot(v, "Head", V(0f, 0.36f, 0.98f));
            Piece(b.head, "Skull", BeastMesh.Egg(0.15f), V(0f, 0f, 0.04f), Vector3.zero, V(0.44f, 0.38f, 0.44f), fur);
            Piece(b.head, "Jaw", BeastMesh.Egg(-0.2f), V(0f, -0.1f, 0.24f), Vector3.zero, V(0.3f, 0.2f, 0.26f), fur);
            foreach (int s in new[] { -1, 1 })
            {
                Piece(b.head, "Fang", BeastMesh.Taper(0.025f, 0.002f, 0f), V(s * 0.08f, -0.18f, 0.32f), V(95f, 0f, 0f), V(1f, 1f, 0.16f), new Color(0.9f, 0.9f, 0.95f), shadows: false);
                Piece(b.head, "Ear", BeastMesh.Taper(0.06f, 0.005f, 0.1f), V(s * 0.16f, 0.16f, -0.02f), V(-50f, s * 30f, 0f), V(1f, 0.6f, 0.22f), dark);
            }
            b.eyes = new[] { Eye(b.head, V(-0.13f, 0.07f, 0.2f), 0.075f, glow), Eye(b.head, V(0.13f, 0.07f, 0.2f), 0.075f, glow) };
            // 전갈 꼬리: 마디가 등 위로 휘어 올라 앞을 겨눈다. 끝에 빛나는 독침
            b.tail = Pivot(v, "Tail", V(0f, 0.2f, -0.82f));
            var seg = Pivot(b.tail, "Seg0", Vector3.zero, V(-55f, 0f, 0f));
            for (int i = 0; i < 7; i++)
            {
                float k = 1f - i * 0.08f;
                Piece(seg, "Plate", BeastMesh.Egg(0.2f), V(0f, 0f, -0.09f), Vector3.zero, V(0.2f * k, 0.18f * k, 0.24f), shell);
                seg = Pivot(seg, "Seg" + (i + 1), V(0f, 0f, -0.2f), V(-22f, 0f, 0f));
            }
            Piece(seg, "Bulb", BeastMesh.Egg(0.3f), V(0f, 0f, -0.08f), Vector3.zero, V(0.18f, 0.16f, 0.22f), shell);
            Piece(seg, "Stinger", BeastMesh.Taper(0.05f, 0.003f, 0.2f), V(0f, 0f, -0.18f), V(0f, 180f, 0f), V(1f, 1f, 0.3f), glow, glow: true, shadows: false);
            foreach (int s in new[] { -1, 1 })
            {
                Leg(v, V(s * 0.28f, -0.26f, 0.5f), s, 0.8f, 0.13f, fur, dark, lean: -4f);
                Leg(v, V(s * 0.28f, -0.24f, -0.55f), s, 0.8f, 0.14f, fur, dark, lean: 6f);
            }
            Wings(b, V(0.34f, 0.38f, 0.22f), BeastMesh.BatWing(2f, 1.05f), 1f, new Color(0.24f, 0.2f, 0.38f));
            b.flapAmp = 34f;
            b.flapSpeed = 3.8f;
        }

        // ───────── 바위굴: 바위껍질 가고일 ─────────

        static void Gargoyle(NamedBody b)
        {
            var v = b.visual;
            var stone = new Color(0.5f, 0.5f, 0.52f);
            var dark = new Color(0.32f, 0.32f, 0.35f);
            var lichen = new Color(0.55f, 0.6f, 0.45f);
            var eye = new Color(1f, 0.55f, 0.2f);
            // 웅크린 바위 몸: 매끈한 몸통 위에 거친 바위 판이 덮인다
            Piece(v, "Torso", Torso("Gargoyle", (-0.6f, -0.05f, 0.3f, 0.3f), (-0.3f, 0f, 0.46f, 0.46f), (0.1f, 0.1f, 0.5f, 0.52f), (0.45f, 0.24f, 0.42f, 0.44f), (0.68f, 0.32f, 0.26f, 0.28f)), Vector3.zero, V(-12f, 0f, 0f), Vector3.one, stone);
            for (int i = 0; i < 6; i++)
            {
                var plate = Piece(v, "Plate", RockMesh.Blob(200 + i, 0.3f, 12, 8), V((i % 2 == 0 ? -0.18f : 0.18f), 0.4f + (i % 3) * 0.04f, 0.4f - i * 0.18f), V(10f, i * 40f, 0f), V(0.42f, 0.22f, 0.38f), dark);
                plate.GetComponent<MeshRenderer>().sharedMaterials = new[] { DragonRecipe.Core.TintCache.Get(Mat, dark), DragonRecipe.Core.TintCache.Get(Mat, lichen) };
            }
            b.head = Pivot(v, "Head", V(0f, 0.42f, 0.78f));
            Piece(b.head, "Skull", BeastMesh.Egg(0.1f), V(0f, 0f, 0.06f), Vector3.zero, V(0.4f, 0.34f, 0.4f), stone);
            Piece(b.head, "Brow", BeastMesh.Egg(), V(0f, 0.08f, 0.2f), Vector3.zero, V(0.38f, 0.1f, 0.12f), dark);
            Piece(b.head, "Jaw", BeastMesh.Egg(-0.3f), V(0f, -0.12f, 0.2f), Vector3.zero, V(0.32f, 0.16f, 0.26f), dark);
            foreach (int s in new[] { -1, 1 })
            {
                var hb = Pivot(b.head, "Horn", V(s * 0.14f, 0.14f, 0f), V(-35f, s * 35f, 0f));
                Piece(hb, "Horn", BeastMesh.Taper(0.08f, 0.012f, 0.3f), Vector3.zero, Vector3.zero, V(1f, 1f, 0.55f), dark);
                Piece(b.head, "Tusk", BeastMesh.Taper(0.03f, 0.004f, 0.1f), V(s * 0.12f, -0.16f, 0.26f), V(-70f, s * 10f, 0f), V(1f, 1f, 0.14f), lichen, shadows: false);
                // 굵은 팔: 앞으로 짚은 주먹 같은 앞발
                Leg(v, V(s * 0.38f, 0.08f, 0.45f), s, 0.95f, 0.15f, stone, dark, lean: -12f);
                Leg(v, V(s * 0.3f, -0.18f, -0.4f), s, 0.62f, 0.16f, stone, dark, lean: 18f);
            }
            b.eyes = new[] { Eye(b.head, V(-0.12f, 0.05f, 0.22f), 0.07f, eye), Eye(b.head, V(0.12f, 0.05f, 0.22f), 0.07f, eye) };
            b.tail = Pivot(v, "Tail", V(0f, -0.05f, -0.6f));
            Piece(b.tail, "Tail", BeastMesh.Taper(0.1f, 0.02f, 0.2f), Vector3.zero, V(0f, 180f, 0f), V(1f, 1f, 1f), stone);
            Piece(b.tail, "Spade", BeastMesh.Egg(0.5f), V(0f, 0.2f, -1f), V(0f, 0f, 90f), V(0.05f, 0.2f, 0.16f), dark);
            Wings(b, V(0.3f, 0.48f, 0.2f), BeastMesh.BatWing(1.75f, 1f), 1f, dark, 16f);
            b.flapAmp = 30f;
            b.flapSpeed = 3.4f;
        }
    }
}
