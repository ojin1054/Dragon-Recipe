using System.Collections.Generic;
using DragonRecipe.Care;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 둥지 화면: 펫 창고. 데려온 네임드 펫들을 카드로 보여 주고, 누르면 데리고 나갈 펫을 고른다 (다시 누르면 쉬게 한다).
    /// 카드: 펫 색 동그라미 + 등급 별(1~5) + 하는 일 아이콘(싸움 = 발톱, 사냥 = 과녁, 화물 = 바구니, 유틸 = 올려 주는 수치 아이콘) + 효과 크기 숫자
    /// + 배고픔 게이지. 새로 데려온 펫은 ?로 가려져 있고, 처음 누르면 개체 수치(등급·효과)가 드러난다 (R-346).
    /// 왼쪽 위 고기 = 창고 먹이 하나로 배를 채운다. 배고픈 펫은 흐리게 보이고 따라 나오지 않는다.
    /// 귀퉁이 휴지통 = 놓아주기 (자리가 난다). 위쪽 점 = 펫 창고 칸 수와 쓴 칸. 안내 글자는 쓰지 않는다.
    /// 여는 버튼과 팝업 틀은 NestHudLayout이 만든다.
    /// </summary>
    public class PetPicker : MonoBehaviour
    {
        static readonly Color Box = new Color(0.08f, 0.1f, 0.14f, 0.97f);
        static readonly Color CardColor = new Color(0.16f, 0.19f, 0.25f, 1f);
        static readonly Color Gold = new Color(1f, 0.8f, 0.3f);
        static readonly Color SlotEmpty = new Color(1f, 1f, 1f, 0.18f);
        static readonly Color Soft = new Color(0.85f, 0.88f, 0.95f);

        const float CardWidth = 190f, CardHeight = 280f;
        static readonly Color StarOff = new Color(1f, 1f, 1f, 0.15f);
        static readonly Color HungerBack = new Color(0f, 0f, 0f, 0.45f);

        UIIconSet _icons;
        Sprite _round;
        Font _font;
        RectTransform _box, _slots, _row;
        string _shown;
        int _popIndex = -1;
        float _popT;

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
            var sb = new System.Text.StringBuilder($"{slots}|{s.pets.active}|{s.storage.Count}");
            foreach (var p in s.pets.pets) sb.Append(p.revealed ? 'r' : 'h').Append((int)p.hunger).Append(',');
            string key = sb.ToString();
            if (_popIndex >= 0 && _popIndex < Cards.Count)
            {
                // 개체 수치가 드러나는 순간: 카드가 튀어 오른다
                _popT += Time.unscaledDeltaTime * 3f;
                float k = Mathf.Clamp01(_popT);
                Cards[_popIndex].transform.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(k * Mathf.PI));
                if (k >= 1f) _popIndex = -1;
            }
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

            bool fed = NamedLogic.CanSortie(pet);
            // 펫 모습: 종의 색 동그라미 (배고프면 흐리다). 확인 전이면 ?로 가린다
            var portrait = Resources.Load<Sprite>("Portraits/" + pet.species);
            var faceColor = portrait ? Color.white : PetLogic.SpeciesColor(pet.species);
            if (!fed) faceColor = Color.Lerp(faceColor, new Color(0.3f, 0.3f, 0.32f), 0.6f);
            var face = NewImage("Face", rt, portrait ? portrait : _round, faceColor).rectTransform;
            face.anchorMin = face.anchorMax = new Vector2(0.5f, 1f);
            face.pivot = new Vector2(0.5f, 1f);
            face.anchoredPosition = new Vector2(0f, -16f);
            face.sizeDelta = new Vector2(96f, 96f);
            if (!pet.revealed)
            {
                var hidden = Label(rt, "?", 64, Gold);
                var hr = hidden.rectTransform;
                hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 1f);
                hr.pivot = new Vector2(0.5f, 1f);
                hr.anchoredPosition = new Vector2(0f, -16f);
                hr.sizeDelta = new Vector2(96f, 96f);
                hidden.alignment = TextAnchor.MiddleCenter;
            }

            // 등급 별 (확인한 네임드만)
            if (pet.revealed && pet.grade > 0)
                for (int g = 0; g < NamedLogic.MaxGrade; g++)
                {
                    var star = NewImage("Star", rt, _icons ? _icons.star : _round, g < pet.grade ? Gold : StarOff).rectTransform;
                    star.anchorMin = star.anchorMax = new Vector2(0.5f, 1f);
                    star.pivot = new Vector2(0.5f, 1f);
                    star.anchoredPosition = new Vector2((g - 2) * 28f, -120f);
                    star.sizeDelta = new Vector2(26f, 26f);
                }

            // 하는 일 + 효과 크기
            var kind = NewImage("Kind", rt, KindIcon(pet), Color.white).rectTransform;
            kind.anchorMin = kind.anchorMax = new Vector2(0f, 0f);
            kind.pivot = new Vector2(0f, 0f);
            kind.anchoredPosition = new Vector2(18f, 62f);
            kind.sizeDelta = new Vector2(52f, 52f);
            var text = Label(rt, PetLogic.EffectText(pet), 34, Color.white);
            text.alignment = TextAnchor.MiddleLeft;
            var trt = text.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0f, 0f);
            trt.pivot = new Vector2(0f, 0f);
            trt.anchoredPosition = new Vector2(78f, 62f);
            trt.sizeDelta = new Vector2(110f, 52f);

            // 배고픔 게이지: 고기 아이콘 + 막대 (낮으면 붉다)
            var meat = NewImage("HungerIcon", rt, _icons ? _icons.meat : _round, fed ? Soft : new Color(1f, 0.45f, 0.35f)).rectTransform;
            meat.anchorMin = meat.anchorMax = meat.pivot = new Vector2(0f, 0f);
            meat.anchoredPosition = new Vector2(16f, 18f);
            meat.sizeDelta = new Vector2(30f, 30f);
            var back = NewImage("Hunger", rt, null, HungerBack).rectTransform;
            back.anchorMin = back.anchorMax = back.pivot = new Vector2(0f, 0f);
            back.anchoredPosition = new Vector2(54f, 26f);
            back.sizeDelta = new Vector2(118f, 14f);
            float h = Mathf.Clamp01(pet.hunger / NamedLogic.HungerFull);
            var fill = NewImage("Fill", back, null, Color.Lerp(new Color(0.95f, 0.35f, 0.25f), new Color(0.45f, 0.85f, 0.4f), h)).rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(h, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            // 나갈 수 있는 최소 눈금
            var mark = NewImage("Min", back, null, new Color(1f, 1f, 1f, 0.55f)).rectTransform;
            mark.anchorMin = mark.anchorMax = new Vector2(NamedLogic.SortieMin / NamedLogic.HungerFull, 0.5f);
            mark.sizeDelta = new Vector2(2f, 18f);

            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            button.transition = Selectable.Transition.None;
            int i = index;
            button.onClick.AddListener(() => Press(i));
            Cards.Add(button);

            // 먹이기: 창고 먹이 하나 (창고가 비었거나 배부르면 흐리다)
            bool canFeed = pet.hunger < NamedLogic.HungerFull - 0.001f && DragonCare.IsLoaded && DragonCare.State.storage.Count > 0;
            var feed = NewImage("Feed", rt, _round, canFeed ? new Color(0.25f, 0.55f, 0.3f, 0.9f) : new Color(0f, 0f, 0f, 0.3f));
            feed.raycastTarget = true;
            var fr = feed.rectTransform;
            fr.anchorMin = fr.anchorMax = fr.pivot = new Vector2(0f, 1f);
            fr.anchoredPosition = new Vector2(6f, -6f);
            fr.sizeDelta = new Vector2(44f, 44f);
            var fi = NewImage("Icon", fr, _icons ? _icons.meat : null, canFeed ? Color.white : new Color(1f, 1f, 1f, 0.35f)).rectTransform;
            fi.anchorMin = fi.anchorMax = new Vector2(0.5f, 0.5f);
            fi.sizeDelta = new Vector2(28f, 28f);
            var fb = feed.gameObject.AddComponent<Button>();
            fb.targetGraphic = feed;
            fb.onClick.AddListener(() => Feed(i));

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
                PetKind.Hunter => _icons.target ? _icons.target : _icons.meat,
                PetKind.Cargo => _icons.basket,
                _ => FarmIcons.Buff(_icons, pet.stat)
            };
        }

        /// <summary>카드를 누름: 아직 확인하지 않은 펫이면 개체 수치를 드러내고, 확인한 펫이면 데리고 나갈 펫으로 고른다</summary>
        public void Press(int index)
        {
            if (!DragonCare.IsLoaded) return;
            if (DragonCare.RevealPet(index))
            {
                _shown = null;
                _popIndex = index;
                _popT = 0f;
                return;
            }
            Select(index);
        }

        /// <summary>창고 먹이 하나를 펫에게 먹인다</summary>
        public void Feed(int index)
        {
            if (DragonCare.FeedPet(index)) _shown = null;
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

        Text Label(RectTransform parent, string value, int size, Color color)
        {
            var text = new GameObject("Value", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = _font;
            text.fontSize = size;
            text.color = color;
            text.raycastTarget = false;
            text.text = value;
            return text;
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
