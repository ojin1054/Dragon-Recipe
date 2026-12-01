using System.Collections.Generic;
using DragonRecipe.Care;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 둥지 화면: 펫 둥지. 하늘에서 데려온 펫들을 카드로 보여 주고, 누르면 데리고 나갈 펫을 고른다 (다시 누르면 쉬게 한다).
    /// 카드: 펫 색 동그라미 + 하는 일 아이콘(공격 = 발톱, 화물 = 바구니, 유틸 = 올려 주는 수치 아이콘) + 효과 크기 숫자.
    /// 귀퉁이 휴지통 = 놓아주기 (자리가 난다). 위쪽 점 = 펫 둥지 칸 수와 쓴 칸. 안내 글자는 쓰지 않는다.
    /// 여는 버튼과 팝업 틀은 NestHudLayout이 만든다.
    /// </summary>
    public class PetPicker : MonoBehaviour
    {
        static readonly Color Box = new Color(0.08f, 0.1f, 0.14f, 0.97f);
        static readonly Color CardColor = new Color(0.16f, 0.19f, 0.25f, 1f);
        static readonly Color Gold = new Color(1f, 0.8f, 0.3f);
        static readonly Color SlotEmpty = new Color(1f, 1f, 1f, 0.18f);
        static readonly Color Soft = new Color(0.85f, 0.88f, 0.95f);

        const float CardWidth = 190f, CardHeight = 210f;

        UIIconSet _icons;
        Sprite _round;
        Font _font;
        RectTransform _box, _slots, _row;
        string _shown;

        /// <summary>지금 그려진 펫 카드 (테스트용: 펫 번호 순서)</summary>
        public readonly List<Button> Cards = new List<Button>();

        public static PetPicker Build(Transform parent, UIIconSet icons, Sprite round, Font font)
        {
            var go = new GameObject("PetPicker", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var p = go.AddComponent<PetPicker>();
            p._icons = icons;
            p._round = round;
            p._font = font;
            p.BuildFrame();
            return p;
        }

        void BuildFrame()
        {
            var box = NewImage("Box", (RectTransform)transform, null, Box);
            box.raycastTarget = true; // 뒤의 드래곤 쓰다듬기로 새지 않게
            _box = box.rectTransform;
            _box.anchorMin = _box.anchorMax = _box.pivot = new Vector2(0.5f, 0.5f);

            var head = NewImage("Nest", _box, _icons ? _icons.egg : null, Soft).rectTransform;
            head.anchorMin = head.anchorMax = head.pivot = new Vector2(0f, 1f);
            head.anchoredPosition = new Vector2(30f, -24f);
            head.sizeDelta = new Vector2(56f, 56f);

            _slots = NewRect("Slots", _box);
            _slots.anchorMin = _slots.anchorMax = _slots.pivot = new Vector2(0f, 1f);
            _slots.anchoredPosition = new Vector2(104f, -38f);

            _row = NewRect("Pets", _box);
            _row.anchorMin = _row.anchorMax = new Vector2(0.5f, 1f);
            _row.pivot = new Vector2(0.5f, 1f);
            _row.anchoredPosition = new Vector2(0f, -106f);
        }

        void OnEnable() => _shown = null;

        void Update()
        {
            if (!DragonCare.IsLoaded || _box == null) return;
            var s = DragonCare.State;
            s.pets ??= new PetState();
            int slots = DragonCare.Upgrades.petSlots;
            string key = $"{slots}|{s.pets.pets.Count}|{s.pets.active}";
            if (key == _shown) return;
            _shown = key;
            Rebuild(s.pets, slots);
        }

        void Rebuild(PetState pets, int slots)
        {
            for (int i = _row.childCount - 1; i >= 0; i--) Destroy(_row.GetChild(i).gameObject);
            for (int i = _slots.childCount - 1; i >= 0; i--) Destroy(_slots.GetChild(i).gameObject);
            Cards.Clear();

            for (int i = 0; i < slots; i++)
            {
                var dot = NewImage("Slot", _slots, _round, i < pets.pets.Count ? Soft : SlotEmpty).rectTransform;
                dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(0f, 1f);
                dot.anchoredPosition = new Vector2(i * 40f, 0f);
                dot.sizeDelta = new Vector2(30f, 30f);
            }

            int n = pets.pets.Count;
            int shown = Mathf.Max(1, Mathf.Max(n, slots));
            float w = shown * CardWidth + (shown - 1) * 14f;
            _row.sizeDelta = new Vector2(w, CardHeight);
            _box.sizeDelta = new Vector2(Mathf.Max(420f, w + 60f), CardHeight + 106f + 30f);
            float x0 = -w * 0.5f + CardWidth * 0.5f;
            var active = PetLogic.Active(pets, slots);
            for (int i = 0; i < n; i++)
                Card(pets.pets[i], i, new Vector2(x0 + i * (CardWidth + 14f), 0f), pets.pets[i] == active, i < slots);
        }

        void Card(Pet pet, int index, Vector2 pos, bool active, bool usable)
        {
            var card = NewImage("Pet_" + index, _row, null, CardColor);
            card.raycastTarget = true;
            var rt = card.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(CardWidth, CardHeight);
            if (active)
            {
                var ring = card.gameObject.AddComponent<Outline>();
                ring.effectColor = Gold;
                ring.effectDistance = new Vector2(4f, -4f);
            }
            if (!usable) card.color = new Color(CardColor.r, CardColor.g, CardColor.b, 0.5f);

            // 펫 모습: 종의 색 동그라미 + 날개
            var face = NewImage("Face", rt, _round, PetLogic.SpeciesColor(pet.species)).rectTransform;
            face.anchorMin = face.anchorMax = new Vector2(0.5f, 1f);
            face.pivot = new Vector2(0.5f, 1f);
            face.anchoredPosition = new Vector2(0f, -16f);
            face.sizeDelta = new Vector2(96f, 96f);
            var wing = NewImage("Wing", face, _icons ? _icons.wing : null, new Color(0.05f, 0.08f, 0.12f)).rectTransform;
            wing.anchorMin = wing.anchorMax = new Vector2(0.5f, 0.5f);
            wing.sizeDelta = new Vector2(60f, 60f);

            // 하는 일 + 효과 크기
            var kind = NewImage("Kind", rt, KindIcon(pet), Color.white).rectTransform;
            kind.anchorMin = kind.anchorMax = new Vector2(0f, 0f);
            kind.pivot = new Vector2(0f, 0f);
            kind.anchoredPosition = new Vector2(18f, 22f);
            kind.sizeDelta = new Vector2(52f, 52f);
            var text = new GameObject("Value", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(rt, false);
            text.font = _font;
            text.fontSize = 34;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = PetLogic.EffectText(pet);
            var trt = text.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0f, 0f);
            trt.pivot = new Vector2(0f, 0f);
            trt.anchoredPosition = new Vector2(78f, 22f);
            trt.sizeDelta = new Vector2(110f, 52f);

            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            button.transition = Selectable.Transition.None;
            int i = index;
            button.onClick.AddListener(() => Select(i));
            Cards.Add(button);

            // 놓아주기
            var release = NewImage("Release", rt, _round, new Color(0f, 0f, 0f, 0.45f));
            release.raycastTarget = true;
            var rr = release.rectTransform;
            rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(1f, 1f);
            rr.anchoredPosition = new Vector2(-6f, -6f);
            rr.sizeDelta = new Vector2(44f, 44f);
            var trash = NewImage("Icon", rr, _icons ? _icons.trash : null, Soft).rectTransform;
            trash.anchorMin = trash.anchorMax = new Vector2(0.5f, 0.5f);
            trash.sizeDelta = new Vector2(28f, 28f);
            var rb = release.gameObject.AddComponent<Button>();
            rb.targetGraphic = release;
            rb.onClick.AddListener(() => Release(i));
        }

        Sprite KindIcon(Pet pet)
        {
            if (!_icons) return null;
            return pet.kind switch
            {
                PetKind.Attack => _icons.claw,
                PetKind.Cargo => _icons.basket,
                _ => FarmIcons.Buff(_icons, pet.stat)
            };
        }

        /// <summary>데리고 나갈 펫을 고르고 저장한다 (같은 펫을 다시 누르면 쉬게 한다)</summary>
        public void Select(int index)
        {
            if (!DragonCare.IsLoaded) return;
            PetLogic.Select(DragonCare.State.pets, index);
            DragonCare.Save();
            _shown = null;
        }

        /// <summary>펫을 놓아주고 저장한다</summary>
        public void Release(int index)
        {
            if (!DragonCare.IsLoaded) return;
            PetLogic.Release(DragonCare.State.pets, index);
            DragonCare.Save();
            _shown = null;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static Image NewImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            ((RectTransform)go.transform).SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = sprite;
            img.raycastTarget = false;
            return img;
        }
    }
}
