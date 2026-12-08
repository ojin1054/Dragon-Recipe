using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Food;
using DragonRecipe.Tribes;
using DragonRecipe.Upgrades;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 천리안: 둥지에서 지정한 동물 (그리고 배웠으면 희귀 동물·침입자)을 비행 중 멀리서도 보여 준다.
    /// - 대상 머리 위로 조금 떠서 하늘로 솟는 빛기둥이 서고(양 끝은 서서히 흐려진다), 하늘 쪽 끝에 그 동물 아이콘이 뜬다.
    ///   희귀 동물도 똑같이 그 동물 아이콘이 뜬다 (기둥 색만 금빛).
    /// - 화면 밖·등 뒤: 화면 가장자리에 아이콘이 붙고, 대상 쪽을 가리키는 화살표가 붙는다.
    /// - 가까이 가면 빛기둥과 표시가 흐려지다 꺼진다 (이제 눈으로 보이는 거리).
    /// 글자는 쓰지 않는다. 비행 씬이 열리면 스스로 생긴다.
    /// </summary>
    public class ClairvoyanceMarks : MonoBehaviour
    {
        [Tooltip("이보다 먼 대상은 표시하지 않는다 (m)")]
        public float maxRange = 260f;
        [Tooltip("이 거리 안으로 들어오면 표시가 흐려지기 시작한다 (m)")]
        public float fadeFar = 45f;
        [Tooltip("이 거리 안에서는 표시가 완전히 사라진다 (m)")]
        public float fadeNear = 25f;
        [Tooltip("지정한 동물 한 종마다 가장 가까운 몇 마리까지 표시할지")]
        public int perKind = 2;
        public int maxRare = 2;
        public int maxRaiders = 4;
        [Tooltip("화면 가장자리에서 띄우는 여백 (픽셀, 1920x1080 기준)")]
        public float edgeMargin = 70f;
        public float ringSize = 78f;
        public float iconSize = 46f;
        [Tooltip("빛기둥 길이 (m)")]
        public float beamHeight = 55f;
        [Tooltip("빛기둥이 대상 위 이만큼 떠서 시작한다 (m)")]
        public float beamGap = 5f;
        [Tooltip("빛기둥 굵기 (m). 멀수록 조금 굵게 보이게 한다")]
        public float beamWidth = 1.6f;
        [Tooltip("아이콘을 빛기둥 하늘 쪽 끝에서 이만큼 더 띄운다 (m)")]
        public float iconLift = 2f;
        /// <summary>빛기둥 양 끝에서 흐려지는 구간 (길이 대비 비율)</summary>
        public const float BeamFade = 0.3f;

        /// <summary>빛기둥 높이 v(0 = 아래 끝, 1 = 하늘 쪽 끝)에서의 진하기: 양 끝은 0, 가운데는 1</summary>
        public static float BeamAlpha(float v) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(v, 1f - v) / BeamFade));

        /// <summary>빛기둥의 하늘 쪽 끝 (대상 자리 기준). 아이콘이 여기에 뜬다</summary>
        public Vector3 BeamTop(Vector3 target) => target + Vector3.up * (beamGap + beamHeight + iconLift);

        public static readonly Color WatchColor = new Color(0.45f, 0.95f, 1f);
        public static readonly Color RareColor = new Color(1f, 0.85f, 0.3f);
        public static readonly Color RaiderColor = new Color(1f, 0.35f, 0.3f);
        public static readonly Color QuestColor = new Color(0.55f, 1f, 0.55f);

        /// <summary>
        /// 모든 빛기둥의 진하기 (R-379, 사용자 요청): 옅고 반투명해서 기둥 건너편이 비쳐 보인다.
        /// 천리안 · 이름 있는 몬스터 착지대 · 마을 퀘스트 빛기둥이 같이 쓴다
        /// </summary>
        public const float BeamOpacity = 0.22f;

        /// <summary>퀘스트 대상은 천리안보다 멀리서도 보인다 (m)</summary>
        public float questRange = 650f;
        /// <summary>퀘스트 동물은 가까운 것부터 이만큼만 표시</summary>
        public int maxQuestAnimals = 4;
        static readonly Color Unknown = new Color(0f, 0f, 0f, 0.85f);

        enum Kind
        {
            Watched,
            Rare,
            Raider,
            /// <summary>마을 퀘스트 대상 (잡아 올 동물, 찾아올 물건, R-379). 업그레이드 없이도 보인다</summary>
            Quest
        }

        struct Target
        {
            public Transform tr;
            public Kind kind;
            public Sprite icon;
            public bool unknown;
            public float dist;
        }

        class Mark
        {
            public RectTransform root;
            public Image ring, icon;
            public RectTransform arrow;
            public Image arrowImage;
            public CanvasGroup group;
        }

        Canvas _canvas;
        RectTransform _rect;
        FlightSession _session;
        UIIconSet _icons;
        readonly List<Mark> _marks = new List<Mark>();
        readonly List<Renderer> _beams = new List<Renderer>();
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>지금 켜져 있는 빛기둥 수 (테스트용)</summary>
        public int ActiveBeams { get; private set; }

        /// <summary>거리별 표시 진하기: fadeNear 안은 0(꺼짐), fadeFar 밖은 1</summary>
        public static float FadeFor(float distance, float near, float far) => Mathf.InverseLerp(near, far, distance);

        readonly List<Target> _found = new List<Target>();
        readonly List<Target> _kind = new List<Target>();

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
            if (FindAnyObjectByType<ClairvoyanceMarks>()) return;
            if (!FindAnyObjectByType<FlightSession>()) return;
            new GameObject("ClairvoyanceMarks").AddComponent<ClairvoyanceMarks>();
        }

        // ───────── 화면 가장자리 (순수 계산) ─────────

        /// <summary>
        /// 스크린 좌표(z = 카메라 앞 거리)를 화면 안 자리로 바꾼다.
        /// 화면 안이면 그대로, 밖이거나 등 뒤면 가운데에서 그 쪽으로 뻗은 선이 여백 안쪽 테두리와 만나는 점.
        /// angle = 가운데에서 대상 쪽 방향 (도, 0 = 오른쪽, 90 = 위)
        /// </summary>
        public static Vector2 EdgePlace(Vector3 screenPoint, Vector2 screen, float margin, out bool onScreen, out float angle)
        {
            var half = screen * 0.5f;
            var p = new Vector2(screenPoint.x - half.x, screenPoint.y - half.y);
            bool behind = screenPoint.z <= 0f;
            if (behind) p = -p; // 카메라 뒤는 화면에 거꾸로 맺힌다
            if (behind && p.sqrMagnitude < 1f) p = Vector2.down; // 바로 등 뒤: 아래쪽
            float hx = Mathf.Max(1f, half.x - margin), hy = Mathf.Max(1f, half.y - margin);
            onScreen = !behind && Mathf.Abs(p.x) <= hx && Mathf.Abs(p.y) <= hy;
            angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
            if (onScreen) return p + half;
            float kx = Mathf.Abs(p.x) > 0.001f ? hx / Mathf.Abs(p.x) : float.MaxValue;
            float ky = Mathf.Abs(p.y) > 0.001f ? hy / Mathf.Abs(p.y) : float.MaxValue;
            return p * Mathf.Min(kx, ky) + half;
        }

        // ───────── 수명 ─────────

        void Awake()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = -8; // 경계 표시(-9) 위, HUD 아래
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _rect = (RectTransform)transform;
        }

        UIIconSet Icons()
        {
            if (_icons) return _icons;
            var hud = FindAnyObjectByType<CarryHUD>();
            if (hud && hud.icons) return _icons = hud.icons;
            var all = Resources.FindObjectsOfTypeAll<UIIconSet>();
            return _icons = all.Length > 0 ? all[0] : null;
        }

        void LateUpdate()
        {
            int used = 0, beams = 0;
            if (!_session) _session = FindAnyObjectByType<FlightSession>();
            var dragon = _session ? _session.dragon : null;
            var cam = Camera.main;
            var icons = Icons();
            if (dragon && dragon.IsFlying && cam && icons && DragonCare.IsLoaded)
            {
                Collect(dragon.transform.position, icons);
                Vector2 screen = _rect.rect.size;
                float scale = _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
                foreach (var t in _found)
                {
                    Draw(t, cam, screen, scale, icons, ref used);
                    Beam(t, cam, ref beams);
                }
            }
            for (int i = used; i < _marks.Count; i++)
                if (_marks[i].root.gameObject.activeSelf) _marks[i].root.gameObject.SetActive(false);
            for (int i = beams; i < _beams.Count; i++)
                if (_beams[i] && _beams[i].gameObject.activeSelf) _beams[i].gameObject.SetActive(false);
            ActiveBeams = beams;
        }

        static Color Tint(Kind kind) => kind switch
        {
            Kind.Rare => RareColor,
            Kind.Raider => RaiderColor,
            Kind.Quest => QuestColor,
            _ => WatchColor
        };

        /// <summary>대상 위에 떠 있는 빛기둥. 양 끝이 서서히 흐려지는 가는 기둥 하나를 세운다</summary>
        void Beam(Target t, Camera cam, ref int used)
        {
            float alpha = FadeFor(t.dist, fadeNear, fadeFar);
            if (alpha <= 0.01f) return;
            var r = used < _beams.Count ? _beams[used] : MakeBeam();
            if (!r) return;
            used++;
            if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);

            // 멀수록 굵게: 화면에서 너무 가늘어지지 않게
            float width = beamWidth * Mathf.Lerp(1f, 3.2f, Mathf.InverseLerp(40f, t.kind == Kind.Quest ? questRange : maxRange, t.dist));
            float pulse = 1f + Mathf.Sin(Time.time * 3f + t.tr.GetInstanceID()) * 0.12f;
            var tr = r.transform;
            tr.position = t.tr.position + Vector3.up * beamGap;
            tr.localScale = new Vector3(width * pulse, beamHeight, width * pulse); // 메시는 지름 1, 높이 0~1
            TintBeam(r, Tint(t.kind), alpha);
        }

        static MaterialPropertyBlock _sharedBlock;
        static Material _sharedBeamMat;
        static Mesh _sharedBeamMesh;

        /// <summary>빛기둥 색 (진하기는 늘 BeamOpacity × fade)</summary>
        public static void TintBeam(Renderer r, Color color, float fade)
        {
            if (!r) return;
            var c = color;
            c.a = BeamOpacity * Mathf.Clamp01(fade);
            _sharedBlock ??= new MaterialPropertyBlock();
            _sharedBlock.SetColor(BaseColor, c);
            _sharedBlock.SetColor(ColorId, c);
            r.SetPropertyBlock(_sharedBlock);
        }

        /// <summary>
        /// 반투명 빛기둥 하나 (지름 1, 높이 0~1, 위아래 끝이 흐려짐). 깊이를 쓰지 않는 투명 재질이라 건너편이 비친다.
        /// 크기·위치는 부르는 쪽이 정한다
        /// </summary>
        public static Renderer MakeBeamRenderer(string name)
        {
            if (!_sharedBeamMat)
            {
                var shader = Shader.Find("Sprites/Default");
                if (!shader) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) return null;
                _sharedBeamMat = new Material(shader) { name = "LightBeam", hideFlags = HideFlags.HideAndDontSave };
            }
            if (!_sharedBeamMesh) _sharedBeamMesh = BeamMesh(16, 16);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = _sharedBeamMesh;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = _sharedBeamMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        Renderer MakeBeam()
        {
            var r = MakeBeamRenderer("ClairvoyanceBeam");
            if (r) _beams.Add(r);
            return r;
        }

        /// <summary>
        /// 빛기둥 메시: 지름 1, 높이 0~1인 기둥. 꼭짓점 색의 알파가 양 끝에서 0으로 떨어져 위아래가 그라데이션으로 사라진다.
        /// </summary>
        public static Mesh BeamMesh(int segments = 12, int rings = 12)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float v = (float)i / rings;
                var c = new Color(1f, 1f, 1f, BeamAlpha(v));
                for (int j = 0; j <= segments; j++)
                {
                    float a = (float)j / segments * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, v, Mathf.Sin(a) * 0.5f));
                    colors.Add(c);
                }
            }
            for (int i = 0; i < rings; i++)
            for (int j = 0; j < segments; j++)
            {
                int a = i * (segments + 1) + j, b = a + 1, c = a + segments + 1, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
            var mesh = new Mesh { name = "ClairvoyanceBeamMesh", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            foreach (var b in _beams)
                if (b) Destroy(b.gameObject);
        }

        void Collect(Vector3 d, UIIconSet icons)
        {
            _found.Clear();
            var bonus = DragonCare.Upgrades;
            var state = DragonCare.State;
            var spawner = _session.spawner;
            float range2 = maxRange * maxRange;

            if (spawner && (bonus.watchSlots > 0 || bonus.seeRare))
            {
                // 지정한 동물: 종마다 가장 가까운 perKind 마리
                if (bonus.watchSlots > 0 && state.upgrades.watched != null)
                    foreach (var id in state.upgrades.watched)
                    {
                        if (!UpgradeLogic.IsWatched(state.upgrades, id, bonus.watchSlots)) continue;
                        _kind.Clear();
                        foreach (var p in spawner.All)
                        {
                            if (!Usable(p) || p.Data.id != id) continue;
                            float d2 = (p.transform.position - d).sqrMagnitude;
                            if (d2 > range2) continue;
                            var entry = state.Codex(id);
                            _kind.Add(new Target
                            {
                                tr = p.transform, kind = Kind.Watched, icon = p.Data.icon ? p.Data.icon : icons.meat,
                                unknown = (entry?.caught ?? 0) == 0, dist = Mathf.Sqrt(d2)
                            });
                        }
                        Keep(perKind);
                    }

                if (bonus.seeRare)
                {
                    _kind.Clear();
                    foreach (var p in spawner.All)
                    {
                        if (!Usable(p) || !p.IsRare) continue;
                        float d2 = (p.transform.position - d).sqrMagnitude;
                        if (d2 > range2) continue;
                        // 희귀 동물도 그 동물 아이콘으로 (기둥 색만 금빛). 아직 못 잡아 본 종은 검은 실루엣
                        _kind.Add(new Target
                        {
                            tr = p.transform, kind = Kind.Rare, icon = p.Data.icon ? p.Data.icon : icons.star,
                            unknown = (state.Codex(p.Data.id)?.caught ?? 0) == 0, dist = Mathf.Sqrt(d2)
                        });
                    }
                    Keep(maxRare);
                }
            }

            var world = TribeWorld.Instance;
            CollectQuest(world, spawner, d, icons);
            if (bonus.seeRaiders && world)
            {
                _kind.Clear();
                foreach (var m in world.Members)
                {
                    if (!m || !m.gameObject.activeInHierarchy || !m.IsRaider || m.IsDown) continue;
                    float d2 = (m.transform.position - d).sqrMagnitude;
                    if (d2 > range2) continue;
                    _kind.Add(new Target { tr = m.transform, kind = Kind.Raider, icon = icons.boom, dist = Mathf.Sqrt(d2) });
                }
                Keep(maxRaiders);
            }
        }

        /// <summary>마을 퀘스트 대상: 땅에 놓인 물건, 잡아 올 동물 (가까운 것부터). 업그레이드와 상관없이 (R-379)</summary>
        void CollectQuest(TribeWorld world, PreySpawner spawner, Vector3 d, UIIconSet icons)
        {
            if (!world) return;
            float range2 = questRange * questRange;
            var item = world.QuestItemOnGround;
            if (item)
            {
                float d2 = (item.position - d).sqrMagnitude;
                if (d2 <= range2)
                    _found.Add(new Target { tr = item, kind = Kind.Quest, icon = icons.basket ? icons.basket : icons.star, dist = Mathf.Sqrt(d2) });
            }
            var id = world.QuestAnimalWanted;
            if (id == null || !spawner) return;
            _kind.Clear();
            foreach (var p in spawner.All)
            {
                if (!Usable(p) || p.Data.id != id) continue;
                float d2 = (p.transform.position - d).sqrMagnitude;
                if (d2 > range2) continue;
                _kind.Add(new Target { tr = p.transform, kind = Kind.Quest, icon = p.Data.icon ? p.Data.icon : icons.meat, dist = Mathf.Sqrt(d2) });
            }
            Keep(maxQuestAnimals);
        }

        static bool Usable(Prey p) => p && p.IsAvailable && !p.IsHeld && p.Data && p.gameObject.activeInHierarchy;

        /// <summary>_kind에서 가까운 것부터 count개를 _found로 옮긴다</summary>
        void Keep(int count)
        {
            _kind.Sort((a, b) => a.dist.CompareTo(b.dist));
            for (int i = 0; i < _kind.Count && i < count; i++) _found.Add(_kind[i]);
        }

        void Draw(Target t, Camera cam, Vector2 screen, float scale, UIIconSet icons, ref int used)
        {
            float alpha = FadeFor(t.dist, fadeNear, fadeFar);
            if (alpha <= 0.01f) return;

            // 아이콘은 빛기둥의 하늘 쪽 끝에 띄운다
            Vector3 sp = cam.WorldToScreenPoint(BeamTop(t.tr.position));
            sp.x /= scale;
            sp.y /= scale;
            var pos = EdgePlace(sp, screen, edgeMargin, out bool onScreen, out float angle);

            var mark = used < _marks.Count ? _marks[used] : MakeMark(icons);
            used++;
            if (!mark.root.gameObject.activeSelf) mark.root.gameObject.SetActive(true);

            Color tint = Tint(t.kind);
            float time = Time.unscaledTime;
            float pulse = 1f + Mathf.Sin(time * 4f + t.tr.GetInstanceID()) * 0.08f;
            // 멀수록 조금 작게 (그래도 알아볼 만큼)
            float size = Mathf.Lerp(1f, 0.7f, Mathf.InverseLerp(30f, maxRange, t.dist));

            mark.root.anchoredPosition = pos;
            mark.root.localScale = Vector3.one * size;
            mark.group.alpha = alpha * (onScreen ? 0.9f : 1f);
            // 화면 안에서는 빛기둥이 자리를 알려 주므로 과녁 고리는 화면 밖(가장자리)에서만 쓴다
            mark.ring.enabled = !onScreen;
            mark.ring.color = new Color(tint.r, tint.g, tint.b, 0.9f);
            mark.ring.rectTransform.localScale = Vector3.one * pulse;
            mark.ring.rectTransform.localEulerAngles = new Vector3(0f, 0f, time * 30f);
            mark.icon.rectTransform.localScale = Vector3.one * (onScreen ? pulse : 1f);
            mark.icon.sprite = t.icon;
            mark.icon.color = t.unknown ? Unknown : Color.white;

            bool showArrow = !onScreen && mark.arrowImage.sprite;
            if (mark.arrow.gameObject.activeSelf != showArrow) mark.arrow.gameObject.SetActive(showArrow);
            if (showArrow)
            {
                float rad = angle * Mathf.Deg2Rad;
                mark.arrow.anchoredPosition = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * (ringSize * 0.5f + 14f);
                mark.arrow.localEulerAngles = new Vector3(0f, 0f, angle); // arrowRight가 오른쪽을 본다
                mark.arrowImage.color = tint;
            }
        }

        Mark MakeMark(UIIconSet icons)
        {
            var go = new GameObject("ClairvoyanceMark", typeof(RectTransform), typeof(CanvasGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(ringSize, ringSize);
            var group = go.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var mark = new Mark { root = rt, group = group };
            mark.ring = Child(rt, "Ring", ringSize, icons.target);
            mark.icon = Child(rt, "Icon", iconSize, null);
            mark.arrowImage = Child(rt, "Arrow", 34f, icons.arrowRight);
            mark.arrow = mark.arrowImage.rectTransform;
            mark.arrow.gameObject.SetActive(false);
            _marks.Add(mark);
            return mark;
        }

        static Image Child(RectTransform parent, string name, float size, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }
    }
}
