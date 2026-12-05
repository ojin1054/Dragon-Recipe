using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Food;
using DragonRecipe.Skills;
using DragonRecipe.Upgrades;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 둥지 화면: 목표 동물 펫말. 천리안으로 지켜볼 수 있는 동물 수(지정 칸)만큼 드래곤 옆 땅에 나무 펫말이 선다.
    /// 드래곤을 가리지 않게 둥지 왼쪽 앞(동굴 입구 쪽)의 정해진 자리에 모여 있고, 살짝 삐뚤게 꽂혀 있다.
    /// - 펫말을 누르면 그 펫말의 목표 동물을 고르는 창(WatchPicker)이 열린다.
    /// - 고르면 그 동물이 펫말 판에 그려지고, 펫말 꼭대기에 해골이 올라간다 (사냥감으로 찍었다는 표시).
    /// - 아직 안 고른 펫말은 빈 판이고 해골이 없다.
    /// 예전의 과녁 버튼(HUD)을 대신한다. NestHudLayout이 있는 씬에 스스로 생긴다.
    /// </summary>
    public class WatchSigns : MonoBehaviour
    {
        [Tooltip("펫말 크기 배율")]
        public float size = 1.05f;

        static readonly Color Wood = new Color(0.55f, 0.38f, 0.22f);
        static readonly Color WoodDark = new Color(0.38f, 0.25f, 0.14f);
        static readonly Color Plank = new Color(0.72f, 0.55f, 0.34f);
        static readonly Color Bone = new Color(0.95f, 0.93f, 0.85f);
        static readonly Color Hollow = new Color(0.1f, 0.08f, 0.08f);
        static readonly Color Unknown = new Color(0f, 0f, 0f, 0.8f);

        class Sign
        {
            public Transform root;
            public SpriteRenderer icon;
            public GameObject skull;
            public string shown;
            public float pop; // 눌렀을 때 1 → 0
        }

        NestHudLayout _hud;
        NestDragonView _dragon;
        Camera _cam;
        readonly List<Sign> _signs = new List<Sign>();

        /// <summary>지금 서 있는 펫말 수</summary>
        public int Count => _signs.Count;
        /// <summary>i번째 펫말에 해골이 올라가 있는지 (목표가 정해졌는지)</summary>
        public bool HasSkull(int i) => i >= 0 && i < _signs.Count && _signs[i].skull.activeSelf;
        /// <summary>i번째 펫말에 그려진 먹이 id (없으면 빈 문자열)</summary>
        public string ShownAt(int i) => i >= 0 && i < _signs.Count ? _signs[i].shown ?? "" : "";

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
            if (FindAnyObjectByType<WatchSigns>()) return;
            if (!FindAnyObjectByType<NestUI>()) return;
            new GameObject("WatchSigns").AddComponent<WatchSigns>();
        }

        bool _checkedUnseen;

        void Update()
        {
            if (!DragonCare.IsLoaded) return;
            if (!_hud) _hud = FindAnyObjectByType<NestHudLayout>();
            if (!_dragon) _dragon = FindAnyObjectByType<NestDragonView>();
            if (!_cam) _cam = Camera.main;
            if (!_dragon || !_cam) return;

            int slots = Mathf.Max(0, DragonCare.Upgrades.watchSlots);
            while (_signs.Count < slots) _signs.Add(Build(_signs.Count));
            while (_signs.Count > slots)
            {
                Destroy(_signs[_signs.Count - 1].root.gameObject);
                _signs.RemoveAt(_signs.Count - 1);
            }
            if (slots == 0) return;

            Layout();
            // 못 잡아 본 동물은 목표로 둘 수 없다 (R-361): 예전에 고른 것이 있으면 비운다
            if (!_checkedUnseen)
            {
                _checkedUnseen = true;
                if (UpgradeLogic.DropUnseenWatches(DragonCare.State)) DragonCare.Save();
            }
            var u = DragonCare.State.upgrades;
            for (int i = 0; i < _signs.Count; i++) Refresh(_signs[i], UpgradeLogic.WatchAt(u, i));
            HandleClick();
        }

        // ───────── 자리 ─────────

        // 살짝 삐뚤게: 펫말마다 방향·기울기·크기가 조금씩 다르다 (번호로 정해져 늘 같은 모습)
        static readonly float[] Turn = { -7f, 8f, -3f, 10f };
        static readonly float[] Lean = { 5f, -6f, 3f, -4f };
        static readonly float[] Tilt = { -2f, 2f, 4f, -2f };
        static readonly float[] Grow = { 1f, 0.92f, 1.06f, 0.95f };

        /// <summary>
        /// 펫말 묶음(부모 <c>WatchSigns</c>)의 자리 (월드, m). 사용자가 둥지 화면 Inspector에서 드래곤(성체)일 때 맞춘 값을
        /// 모든 성장 단계에 쓴다 (R-364 후속 4: 단계가 바뀌어도 펫말이 움직이지 않게)
        /// </summary>
        public static readonly Vector3 RootSpot = new Vector3(-0.46f, 0f, 4.32f);

        static Vector3 Root => RootSpot;

        /// <summary>
        /// 펫말이 서는 자리: 묶음(<see cref="RootSpot"/>) 안의 좌표 (m). 2026-12-04에 사용자가 Inspector에서 직접 맞춘 값이다
        /// (R-364: WatchSign_0 (2.66, 24, -7.96) · _1 (1.44, 24, -8.73) · _2 (0.04, 24, -8.69)). 넷째는 셋째 왼쪽 옆에 덧붙인 자리
        /// </summary>
        public static readonly Vector3[] FixedSpots =
        {
            new Vector3(2.66f, 24f, -7.96f),
            new Vector3(1.44f, 24f, -8.73f),
            new Vector3(0.04f, 24f, -8.69f),
            new Vector3(-1.3f, 24f, -8.2f)
        };

        /// <summary>펫말 판이 보는 방향 (도, 월드 y): 사용자가 맞출 때의 방향 (R-364). 여기에 펫말마다 Turn만큼 삐뚤다</summary>
        public const float FixedYaw = -26.565f;

        /// <summary>i번째 펫말의 자리 (월드)</summary>
        public Vector3 SpotOf(int i) => Root + FixedSpots[i % FixedSpots.Length];

        /// <summary>정해 둔 자리·방향에 세운다. 판은 제각각 살짝 삐뚤다</summary>
        void Layout()
        {
            // 묶음(부모)은 사용자가 맞춘 자리에 둔다 (R-364 후속 2). Inspector의 펫말 좌표는 맞출 때처럼 묶음 안 좌표로 보인다
            var rootAt = Root;
            if (transform.position != rootAt || transform.rotation != Quaternion.identity)
                transform.SetPositionAndRotation(rootAt, Quaternion.identity);
            transform.localScale = Vector3.one;
            for (int i = 0; i < _signs.Count; i++)
            {
                var s = _signs[i];
                int k = i % Turn.Length;
                s.root.position = SpotOf(i);
                s.root.rotation = Quaternion.Euler(Tilt[k], FixedYaw + Turn[k], Lean[k]);
                s.pop = Mathf.MoveTowards(s.pop, 0f, Time.deltaTime * 4f);
                s.root.localScale = Vector3.one * size * Grow[k] * (1f + Mathf.Sin(s.pop * Mathf.PI) * 0.18f);
            }
        }

        // ───────── 모습 ─────────

        Sign Build(int index)
        {
            var root = new GameObject("WatchSign_" + index).transform;
            root.SetParent(transform, false);
            var s = new Sign { root = root };

            // 기둥 + 판 (앞면 = -z)
            SkillFx.Shape(PrimitiveType.Cube, "Post", root, new Vector3(0f, 0.75f, 0.04f), new Vector3(0.14f, 1.5f, 0.12f), WoodDark);
            SkillFx.Shape(PrimitiveType.Cube, "Board", root, new Vector3(0f, 1.35f, 0f), new Vector3(1.05f, 0.82f, 0.08f), Wood);
            SkillFx.Shape(PrimitiveType.Cube, "Plank", root, new Vector3(0f, 1.35f, -0.03f), new Vector3(0.94f, 0.74f, 0.04f), Plank);
            // 못
            SkillFx.Shape(PrimitiveType.Sphere, "NailL", root, new Vector3(-0.42f, 1.67f, -0.06f), Vector3.one * 0.06f, WoodDark);
            SkillFx.Shape(PrimitiveType.Sphere, "NailR", root, new Vector3(0.42f, 1.67f, -0.06f), Vector3.one * 0.06f, WoodDark);

            // 판에 그려지는 목표 동물
            var iconGo = new GameObject("Target");
            iconGo.transform.SetParent(root, false);
            iconGo.transform.localPosition = new Vector3(0f, 1.35f, -0.06f);
            iconGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // 스프라이트 앞면이 -z(카메라 쪽)를 보게
            s.icon = iconGo.AddComponent<SpriteRenderer>();
            s.icon.enabled = false;

            // 꼭대기 해골 (목표가 정해지면 올라간다)
            var skull = new GameObject("Skull").transform;
            skull.SetParent(root, false);
            skull.localPosition = new Vector3(0f, 1.98f, 0f);
            SkillFx.Shape(PrimitiveType.Sphere, "Head", skull, Vector3.zero, new Vector3(0.4f, 0.36f, 0.36f), Bone);
            SkillFx.Shape(PrimitiveType.Cube, "Jaw", skull, new Vector3(0f, -0.17f, -0.02f), new Vector3(0.24f, 0.14f, 0.24f), Bone);
            SkillFx.Shape(PrimitiveType.Sphere, "EyeL", skull, new Vector3(-0.09f, 0.01f, -0.15f), Vector3.one * 0.11f, Hollow);
            SkillFx.Shape(PrimitiveType.Sphere, "EyeR", skull, new Vector3(0.09f, 0.01f, -0.15f), Vector3.one * 0.11f, Hollow);
            SkillFx.Shape(PrimitiveType.Cube, "Nose", skull, new Vector3(0f, -0.08f, -0.17f), new Vector3(0.05f, 0.06f, 0.04f), Hollow);
            for (int i = -1; i <= 1; i++)
                SkillFx.Shape(PrimitiveType.Cube, "Tooth", skull, new Vector3(i * 0.07f, -0.22f, -0.12f), new Vector3(0.05f, 0.06f, 0.03f), Bone);
            s.skull = skull.gameObject;
            s.skull.SetActive(false);

            // 누르는 판정 (판과 해골을 덮는 상자)
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.2f, 0f);
            box.size = new Vector3(1.2f, 2.4f, 0.5f);
            return s;
        }

        void Refresh(Sign s, string foodId)
        {
            foodId ??= "";
            if (s.shown == foodId) return;
            s.shown = foodId;
            var food = Find(foodId);
            bool has = food;
            s.skull.SetActive(has);
            s.icon.enabled = has;
            if (!has) return;

            var icons = Icons();
            var sprite = food.icon ? food.icon : icons ? icons.meat : null;
            s.icon.sprite = sprite;
            // 아직 못 잡아 본 동물은 검은 실루엣
            bool seen = (DragonCare.State.Codex(foodId)?.caught ?? 0) > 0;
            s.icon.color = seen ? Color.white : Unknown;
            if (sprite)
            {
                // 판 안에 들어가게 크기를 맞춘다
                float longest = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
                // 판을 거의 꽉 채운다: 멀리서도 어떤 동물인지 잘 보이게
                s.icon.transform.localScale = Vector3.one * (longest > 1e-4f ? 0.7f / longest : 1f);
            }
            s.pop = 1f;
        }

        static FoodData Find(string id)
        {
            if (string.IsNullOrEmpty(id) || DragonCare.Config == null || DragonCare.Config.foods == null) return null;
            foreach (var f in DragonCare.Config.foods)
                if (f && f.id == id) return f;
            return null;
        }

        UIIconSet _icons;

        UIIconSet Icons()
        {
            if (_icons) return _icons;
            var nest = FindAnyObjectByType<NestUI>();
            return _icons = nest ? nest.icons : null;
        }

        // ───────── 누르기 ─────────

        readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
        PointerEventData _ped;

        void HandleClick()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            Vector2 sp = pointer.position.ReadValue();
            if (OverUi(sp)) return;
            if (!Physics.Raycast(_cam.ScreenPointToRay(sp), out var hit, 200f, ~0, QueryTriggerInteraction.Ignore)) return;
            for (int i = 0; i < _signs.Count; i++)
            {
                if (hit.collider.transform != _signs[i].root) continue;
                Press(i);
                return;
            }
        }

        /// <summary>i번째 펫말을 누른다: 그 펫말의 목표 동물을 고르는 창이 열린다</summary>
        public void Press(int index)
        {
            if (index < 0 || index >= _signs.Count) return;
            _signs[index].pop = 1f;
            if (!_hud) _hud = FindAnyObjectByType<NestHudLayout>();
            if (_hud) _hud.OpenWatch(index);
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
    }
}
