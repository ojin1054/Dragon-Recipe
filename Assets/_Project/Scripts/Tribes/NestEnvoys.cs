using System.Collections.Generic;
using DragonRecipe.Care;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 수호신이 되어 달라고 청하러 온 종족 사절 (둥지 화면, 씬에 스스로 붙음).
    /// 숭배에 닿은 종족이 사절을 보내면(<see cref="TribeLogic.PendingPlea"/>) 그 종족 주민 셋이 절벽 끝에서 걸어와
    /// 둥지 옆에 서서 드래곤을 향해 절한다. 앞장선 사절은 드래곤 문장이 수놓인 금빛 깃발을 세워 들고, 머리 위에 종족 얼굴이 떠 있다.
    /// 사절을 누르면 청하는 카드가 뜬다 (수락 / 거절, 바깥을 누르면 닫히고 사절은 계속 기다린다).
    /// 수락하면 사절이 펄쩍펄쩍 기뻐하고, 거절하면 고개를 떨구고 천천히 돌아간다.
    /// </summary>
    public class NestEnvoys : MonoBehaviour
    {
        enum Mood { Arriving, Waiting, Cheering, Leaving }

        class Envoy
        {
            public Transform root;
            public Vector3 spot;
            public float phase;
        }

        const float WalkIn = 2.6f;
        const float CheerTime = 1.8f;
        const float LeaveTime = 3.2f;
        /// <summary>사절을 누른 것으로 치는 반지름 (m)</summary>
        const float TouchRadius = 1.1f;

        readonly List<Envoy> _envoys = new List<Envoy>();
        Transform _group;
        Tribe _tribe;
        Mood _mood;
        float _t;
        bool _accepted;
        Vector3 _facing, _from;
        /// <summary>앞장선 사절이 서는 자리 (바위 턱 윗면)</summary>
        Vector3 _lead;
        bool _floorReady;
        /// <summary>바위 턱 윗면이 그 자리 절벽보다 얼마나 높은가 (m)</summary>
        const float FloorLift = 0.22f;

        Camera _cam;
        Canvas _canvas;
        Font _font;
        RectTransform _bubble, _card;
        Image _bubbleRing;
        DragonRecipe.UI.FarmPanel _farm;
        PointerEventData _ped;
        readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
        Vector2 _pressAt;

        static readonly Color Gold = new Color(1f, 0.82f, 0.3f);
        static Sprite _white, _round;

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
            if (FindAnyObjectByType<NestEnvoys>() || !FindAnyObjectByType<NestDragonView>()) return;
            new GameObject("NestEnvoys").AddComponent<NestEnvoys>();
        }

        // ───────── 수명 ─────────

        void OnEnable() => DragonCare.TribesChanged += Refresh;
        void OnDisable() => DragonCare.TribesChanged -= Refresh;

        void Start()
        {
            _farm = FindAnyObjectByType<DragonRecipe.UI.FarmPanel>();
            var ui = FindAnyObjectByType<DragonRecipe.UI.NestUI>();
            _canvas = ui ? ui.GetComponentInParent<Canvas>()?.rootCanvas : null;
            var anyText = _canvas ? _canvas.GetComponentInChildren<Text>(true) : null;
            _font = anyText && anyText.font ? anyText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildFloor();
            Refresh();
        }

        /// <summary>청이 새로 왔으면 사절을 부르고, 청이 사라졌으면(다른 곳에서 답함) 돌려보낸다</summary>
        void Refresh()
        {
            if (!DragonCare.IsLoaded) return;
            bool pending = TribeLogic.PendingPlea(DragonCare.Tribes, out var t);
            if (pending && (!_group || (_tribe != t && _mood != Mood.Leaving)))
            {
                if (_group) Destroy(_group.gameObject);
                Spawn(t);
            }
            else if (!pending && _group && _mood != Mood.Leaving && _mood != Mood.Cheering)
            {
                _accepted = TribeLogic.IsAllied(DragonCare.Tribes, _tribe);
                SetMood(_accepted ? Mood.Cheering : Mood.Leaving);
            }
        }

        // ───────── 사절 세우기 ─────────

        /// <summary>
        /// 둥지 옆 절벽 위에 사절이 서는 바위 턱(EnvoyTerrace)을 늘 둔다. 턱은 둥지에서 바깥쪽으로 뻗어
        /// 절벽 끝을 넘어서도 바닥이 이어지고, 사절은 그 위로 걸어 들어와 윗면에 선다
        /// </summary>
        void BuildFloor()
        {
            var ring = GameObject.Find("World/NestRing");
            _cam = Camera.main;
            if (!ring || !_cam) return;
            Vector3 nest = ring.transform.position;
            Vector3 spot = PickSpot(nest);
            _facing = Flat(nest - spot);
            _lead = spot + Vector3.up * FloorLift;
            // 모델의 +x가 둥지 반대쪽(사절이 걸어오는 쪽)을 본다
            var turn = Quaternion.LookRotation(Vector3.Cross(-_facing, Vector3.up));
            var floor = DragonRecipe.Nests.LandscapeArt.Place("EnvoyTerrace", transform, _lead, turn, Vector3.one);
            if (floor) floor.name = "EnvoyTerrace";
            _floorReady = true;
        }

        void Spawn(Tribe t)
        {
            if (!_floorReady) BuildFloor();
            if (!_floorReady) return;
            _tribe = t;
            _accepted = false;

            Vector3 lead = _lead;
            Vector3 side = Vector3.Cross(Vector3.up, _facing);
            _from = -_facing * 6f; // 바위 턱 바깥 끝에서 둥지 쪽으로 걸어 들어온다

            _group = new GameObject($"Envoys_{t}").transform;
            _group.SetParent(transform, false);
            _envoys.Clear();
            // 뒤따르는 둘은 앞장선 사절 뒤에 비스듬히 줄지어 선다 (둥지 반대쪽, 앞장선 사절을 가리지 않게)
            var spots = new[] { lead, lead - _facing * 1.3f + side * 0.75f, lead - _facing * 1.4f - side * 0.85f };
            for (int i = 0; i < spots.Length; i++)
            {
                var root = new GameObject(i == 0 ? "EnvoyLeader" : "Envoy").transform;
                root.SetParent(_group, false);
                var spot = spots[i]; // 셋 다 바위 턱 윗면 (턱 윗면은 평평하다)
                DragonRecipe.Nests.LandscapeArt.Place(t + "Resident", root, Vector3.zero, Quaternion.identity, Vector3.one);
                if (i == 0)
                {
                    // 앞장선 사절이 세워 든 깃발: 천이 카메라 쪽을 본다
                    var banner = DragonRecipe.Nests.LandscapeArt.Place("PleaBanner", root, new Vector3(0.55f, 0f, 0.1f), Quaternion.identity, Vector3.one);
                    if (banner) banner.rotation = Quaternion.LookRotation(Flat(_cam.transform.position - spot));
                }
                _envoys.Add(new Envoy { root = root, spot = spot, phase = i * 0.37f });
            }
            BuildBubble();
            SetMood(Mood.Arriving);
            Place(0f);
        }

        /// <summary>
        /// 둥지에서 6 m쯤 떨어진 둘레를 돌며, 바닥이 둥지 높이와 비슷하고(절벽 밖 허공이 아니고)
        /// 화면 왼쪽 가운데(뷰포트 0.3, 0.4)에 가장 가깝게 보이는 자리: 둥지 왼쪽은 트인 절벽 위,
        /// 오른쪽은 둥지 뒤 바위 기둥에 가린다. 화면 아래 단추 줄(뷰포트 0.26 아래)과 가장자리는 피한다
        /// </summary>
        Vector3 PickSpot(Vector3 nest)
        {
            Vector3 best = nest - Flat(_cam.transform.right) * 6f;
            float bestScore = float.MaxValue;
            for (int i = 0; i < 72; i++)
            {
                float a = i * 5f * Mathf.Deg2Rad;
                for (float r = 5.8f; r <= 7.4f; r += 0.8f)
                {
                    var p = nest + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
                    if (!Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(hit.point.y - nest.y) > 0.9f) continue;
                    var vp = _cam.WorldToViewportPoint(hit.point + Vector3.up);
                    if (vp.z <= 0f || vp.x < 0.2f || vp.x > 0.85f || vp.y < 0.26f || vp.y > 0.8f) continue;
                    float score = Mathf.Abs(vp.x - 0.3f) + Mathf.Abs(vp.y - 0.4f) * 0.7f;
                    if (score < bestScore) { bestScore = score; best = hit.point; }
                }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized;
        }

        void SetMood(Mood m)
        {
            _mood = m;
            _t = 0f;
            if (m == Mood.Cheering || m == Mood.Leaving) CloseCard();
        }

        // ───────── 움직임 ─────────

        void Update()
        {
            if (!_group) return;
            _t += Time.deltaTime;
            switch (_mood)
            {
                case Mood.Arriving:
                    if (_t >= WalkIn) SetMood(Mood.Waiting);
                    break;
                case Mood.Cheering:
                    if (_t >= CheerTime) SetMood(Mood.Leaving);
                    break;
                case Mood.Leaving:
                    if (_t >= LeaveTime)
                    {
                        Destroy(_group.gameObject);
                        _group = null;
                        if (_bubble) Destroy(_bubble.gameObject);
                        Refresh(); // 그사이 다른 종족이 청하러 왔을 수도 있다
                        return;
                    }
                    break;
            }
            Place(_t);
            UpdateBubble();
            if (_mood == Mood.Waiting || _mood == Mood.Arriving) HandleTouch();
        }

        void Place(float t)
        {
            foreach (var e in _envoys)
            {
                Vector3 pos = e.spot;
                Quaternion face = Quaternion.LookRotation(_facing);
                float lean = 0f, hop = 0f;
                switch (_mood)
                {
                    case Mood.Arriving:
                    {
                        float k = Mathf.Clamp01((t - e.phase * 0.6f) / (WalkIn - 0.4f));
                        float eased = 1f - (1f - k) * (1f - k);
                        pos = e.spot + _from * (1f - eased);
                        if (k < 1f)
                        {
                            face = Quaternion.LookRotation(Flat(-_from));
                            hop = Mathf.Abs(Mathf.Sin((t + e.phase) * 9f)) * 0.08f;
                            lean = Mathf.Sin((t + e.phase) * 9f) * 3f;
                        }
                        break;
                    }
                    case Mood.Waiting:
                    {
                        // 드래곤을 향해 천천히 절한다 (사절마다 조금씩 어긋나게)
                        float cycle = Mathf.Repeat(t + e.phase * 1.3f, 3.4f);
                        float bow = cycle < 1.2f ? Mathf.Sin(cycle / 1.2f * Mathf.PI) : 0f;
                        lean = bow * 18f;
                        hop = -bow * 0.06f + Mathf.Sin((t + e.phase) * 1.7f) * 0.015f;
                        break;
                    }
                    case Mood.Cheering:
                        hop = Mathf.Abs(Mathf.Sin((t + e.phase) * 7.5f)) * 0.45f;
                        lean = -6f;
                        break;
                    case Mood.Leaving:
                    {
                        float k = Mathf.Clamp01((t - e.phase * 0.4f) / LeaveTime);
                        pos = e.spot + _from * (k * k) * 1.4f;
                        face = Quaternion.LookRotation(Flat(_from));
                        float pace = _accepted ? 9f : 6f;
                        hop = Mathf.Abs(Mathf.Sin((t + e.phase) * pace)) * (_accepted ? 0.08f : 0.04f);
                        lean = _accepted ? 0f : 14f; // 거절당하면 고개를 떨군다
                        break;
                    }
                }
                e.root.SetPositionAndRotation(pos + Vector3.up * hop, face * Quaternion.Euler(lean, 0f, 0f));
            }
        }

        // ───────── 누르기 ─────────

        void HandleTouch()
        {
            if (_card || !_cam) return;
            if (_farm && _farm.IsOpen) return;
            var pointer = Pointer.current;
            if (pointer == null) return;
            Vector2 sp = pointer.position.ReadValue();
            if (pointer.press.wasPressedThisFrame) _pressAt = sp;
            if (!pointer.press.wasReleasedThisFrame) return;
            if ((sp - _pressAt).sqrMagnitude > 40f * 40f || OverUi(sp)) return; // 끌기·UI 위는 무시
            var ray = _cam.ScreenPointToRay(sp);
            foreach (var e in _envoys)
            {
                // 발끝에서 머리까지 세운 선분과 터치 광선 사이 거리
                Vector3 a = e.root.position + Vector3.up * 0.3f, b = e.root.position + Vector3.up * 1.9f;
                if (SegmentRayDistance(a, b, ray) < TouchRadius) { OpenCard(); return; }
            }
            if (_bubble && RectTransformUtility.RectangleContainsScreenPoint(_bubble, sp, null)) OpenCard();
        }

        static float SegmentRayDistance(Vector3 a, Vector3 b, Ray ray)
        {
            float best = float.MaxValue;
            for (int i = 0; i <= 8; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / 8f);
                float along = Mathf.Max(0f, Vector3.Dot(p - ray.origin, ray.direction));
                best = Mathf.Min(best, Vector3.Distance(ray.GetPoint(along), p));
            }
            return best;
        }

        bool OverUi(Vector2 sp)
        {
            var es = EventSystem.current;
            if (!es) return false;
            _ped ??= new PointerEventData(es);
            _ped.position = sp;
            _uiHits.Clear();
            es.RaycastAll(_ped, _uiHits);
            return _uiHits.Count > 0;
        }

        // ───────── 머리 위 얼굴 ─────────

        void BuildBubble()
        {
            if (_bubble) Destroy(_bubble.gameObject);
            if (!_canvas) return;
            _bubble = Rect("EnvoyBubble", (RectTransform)_canvas.transform, new Vector2(96f, 96f));
            _bubble.SetAsFirstSibling(); // 다른 UI 뒤에 깔린다
            _bubbleRing = Img(_bubble, "Ring", Vector2.zero, new Vector2(96f, 96f), Gold, RoundSprite());
            Img(_bubble, "Back", Vector2.zero, new Vector2(84f, 84f), new Color(0.12f, 0.1f, 0.08f, 0.92f), RoundSprite());
            Img(_bubble, "Face", Vector2.zero, new Vector2(74f, 74f), Color.white, TribeLook.Face(_tribe));
            // 말풍선 꼬리
            var tail = Img(_bubble, "Tail", new Vector2(0f, -50f), new Vector2(20f, 20f), Gold, WhiteSprite());
            tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tail.transform.SetAsFirstSibling();
        }

        void UpdateBubble()
        {
            if (!_bubble || !_cam || _envoys.Count == 0) return;
            bool show = (_mood == Mood.Waiting || _mood == Mood.Arriving) && !_card && !(_farm && _farm.IsOpen);
            var head = _envoys[0].root.position + Vector3.up * 2.75f;
            var sp = _cam.WorldToScreenPoint(head);
            _bubble.gameObject.SetActive(show && sp.z > 0f);
            if (!_bubble.gameObject.activeSelf) return;
            float bob = Mathf.Sin(Time.time * 2.4f) * 6f;
            _bubble.position = new Vector3(sp.x, sp.y + bob, 0f);
            float pulse = 1f + Mathf.Sin(Time.time * 3.1f) * 0.06f;
            _bubble.localScale = Vector3.one * pulse;
            if (_bubbleRing) _bubbleRing.color = Color.Lerp(Gold, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.time * 3.1f));
        }

        // ───────── 청하는 카드 ─────────

        void OpenCard()
        {
            if (_card || !_canvas) return;
            _card = Rect("GuardianPlea", (RectTransform)_canvas.transform, Vector2.zero);
            _card.anchorMin = Vector2.zero;
            _card.anchorMax = Vector2.one;
            _card.sizeDelta = Vector2.zero;
            var sort = _card.gameObject.AddComponent<Canvas>();
            sort.overrideSorting = true;
            sort.sortingOrder = 500;
            _card.gameObject.AddComponent<GraphicRaycaster>();

            // 어두운 바탕: 누르면 닫힌다 (사절은 계속 기다린다)
            var dim = Img(_card, "Dim", Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f), WhiteSprite());
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.raycastTarget = true;
            dim.gameObject.AddComponent<Button>().onClick.AddListener(CloseCard);

            var panel = Img(_card, "Panel", new Vector2(0f, 10f), new Vector2(760f, 470f), new Color(0.13f, 0.1f, 0.07f, 0.96f), WhiteSprite());
            panel.raycastTarget = true; // 판을 누르면 닫히지 않게
            var trim = Img(panel.rectTransform, "Trim", Vector2.zero, new Vector2(744f, 454f), new Color(0f, 0f, 0f, 0f), null);
            var outline = trim.gameObject.AddComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(3f, -3f);

            // 금테 두른 종족 얼굴
            var ring = Img(panel.rectTransform, "FaceRing", new Vector2(0f, 120f), new Vector2(176f, 176f), Gold, RoundSprite());
            Img(ring.rectTransform, "FaceBack", Vector2.zero, new Vector2(160f, 160f), new Color(0.2f, 0.16f, 0.12f), RoundSprite());
            Img(ring.rectTransform, "Face", Vector2.zero, new Vector2(146f, 146f), Color.white, TribeLook.Face(_tribe));

            Label(panel.rectTransform, $"{TribeLook.Name(_tribe)} 마을의 사절", new Vector2(0f, -10f), 40, Gold);
            Label(panel.rectTransform, "\"우리 마을의 수호신이 되어 주십시오\"", new Vector2(0f, -66f), 32, new Color(0.95f, 0.92f, 0.85f));

            var tribe = _tribe;
            CardButton(panel.rectTransform, "수락", new Vector2(-150f, -165f), new Color(0.8f, 0.58f, 0.16f), () =>
            {
                if (DragonCare.AcceptAlliance(tribe)) { _accepted = true; SetMood(Mood.Cheering); }
                CloseCard();
            });
            CardButton(panel.rectTransform, "거절", new Vector2(150f, -165f), new Color(0.32f, 0.3f, 0.3f), () =>
            {
                if (DragonCare.DeclineAlliance(tribe)) { _accepted = false; SetMood(Mood.Leaving); }
                CloseCard();
            });
        }

        void CloseCard()
        {
            if (!_card) return;
            var go = _card.gameObject;
            _card = null;
            go.SetActive(false);
            Destroy(go);
        }

        void CardButton(RectTransform parent, string label, Vector2 pos, Color color, System.Action onClick)
        {
            var img = Img(parent, $"Button_{label}", pos, new Vector2(240f, 84f), color, WhiteSprite());
            img.raycastTarget = true;
            img.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick());
            var t = Label(img.rectTransform, label, Vector2.zero, 38, Color.white);
            t.rectTransform.sizeDelta = new Vector2(240f, 84f);
        }

        // ───────── UI 조각 ─────────

        static RectTransform Rect(string name, RectTransform parent, Vector2 size)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            return rt;
        }

        static Image Img(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color, Sprite sprite)
        {
            var img = Rect(name, parent, size).gameObject.AddComponent<Image>();
            img.rectTransform.anchoredPosition = pos;
            img.color = color;
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        Text Label(RectTransform parent, string text, Vector2 pos, int size, Color color)
        {
            var t = Rect("Text", parent, new Vector2(720f, size * 1.5f)).gameObject.AddComponent<Text>();
            t.rectTransform.anchoredPosition = pos;
            t.font = _font;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.text = text;
            t.raycastTarget = false;
            return t;
        }

        static Sprite WhiteSprite()
        {
            if (_white) return _white;
            var tex = Texture2D.whiteTexture;
            return _white = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        /// <summary>가장자리가 부드러운 동그라미 (얼굴 테·말풍선)</summary>
        internal static Sprite RoundSprite()
        {
            if (_round) return _round;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude;
                byte a = (byte)(Mathf.Clamp01(n * 0.5f - d) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return _round = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
