using DragonRecipe.Care;
using DragonRecipe.Farm;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.UI
{
    /// <summary>농장 동물 · 버프 아이콘 고르기와 그리기</summary>
    public static class FarmIcons
    {
        public static readonly Color BuffTint = new Color(1f, 0.85f, 0.35f);
        public static readonly Color HybridTint = new Color(1f, 0.9f, 0.55f);
        public static readonly Color Unknown = new Color(0f, 0f, 0f, 0.85f);

        public static Sprite Buff(UIIconSet set, BuffStat stat) => stat switch
        {
            BuffStat.MaxStamina => set.potion,
            BuffStat.StaminaRegen => set.clock,
            BuffStat.FlapLift => set.wing,
            BuffStat.Speed => set.arrowRight,
            BuffStat.Glide => set.wind,
            BuffStat.Agility => set.target,
            BuffStat.CarryStrength => set.claw,
            BuffStat.MaxHealth => set.heart ? set.heart : set.bandage,
            BuffStat.StaminaCost => set.stamina ? set.stamina : set.potion,
            BuffStat.Roll => set.wind,
            BuffStat.Run => set.arrowRight,
            BuffStat.Crouch => set.wing,
            BuffStat.Thrust or BuffStat.Dive or BuffStat.RunTop => set.arrowRight,
            BuffStat.Sink or BuffStat.Stall or BuffStat.Climb => set.wind,
            BuffStat.Rhythm or BuffStat.PerfectFlap or BuffStat.Rise or BuffStat.JumpZone => set.wing,
            BuffStat.RegenDelay => set.clock,
            BuffStat.HoverCost => set.stamina ? set.stamina : set.potion,
            BuffStat.Bank or BuffStat.Pitch => set.target,
            BuffStat.Payload => set.claw,
            _ => set.bandage
        };

        public static string BuffName(BuffStat stat) => stat switch
        {
            BuffStat.MaxStamina => "최대 스태미나",
            BuffStat.StaminaRegen => "스태미나 회복",
            BuffStat.FlapLift => "날갯짓 상승력",
            BuffStat.Speed => "속도",
            BuffStat.Glide => "활공",
            BuffStat.Agility => "선회",
            BuffStat.CarryStrength => "드는 힘",
            BuffStat.MaxHealth => "최대 체력",
            BuffStat.DamageTaken => "받는 피해",
            BuffStat.StaminaCost => "날갯짓 소모",
            BuffStat.Roll => "구르기",
            BuffStat.Run => "달리기",
            BuffStat.Crouch => "웅크리기",
            BuffStat.Thrust => "날갯짓 가속",
            BuffStat.Dive => "내리꽂기 가속",
            BuffStat.Sink => "가라앉는 속도",
            BuffStat.Stall => "실속 속도",
            BuffStat.Climb => "오르는 속도",
            BuffStat.Rhythm => "날갯짓 박자 폭",
            BuffStat.PerfectFlap => "완벽한 날갯짓",
            BuffStat.RegenDelay => "회복 대기",
            BuffStat.HoverCost => "정지 비행 소모",
            BuffStat.Landing => "안전 착지",
            BuffStat.Bank => "최대 기울기",
            BuffStat.Pitch => "기수 반응",
            BuffStat.RunTop => "달리기 최고 속도",
            BuffStat.Rise => "도약 높이",
            BuffStat.JumpZone => "완벽한 도약 거리",
            BuffStat.Payload => "짐 무게",
            _ => stat.ToString()
        };

        /// <summary>"속도 +5%" / "받는 피해 -8%"</summary>
        public static string BuffText(BuffEffect e)
        {
            float pct = (e.multiplier - 1f) * 100f;
            return $"{BuffName(e.stat)} {(pct >= 0f ? "+" : "")}{pct:0.#}%";
        }

        /// <summary>버프 하나: 효과 아이콘들 + 남은 비행 횟수 점</summary>
        public static IconFlow.Row Buff(IconFlow.Row row, UIIconSet set, ActiveBuff b, float scale = 1f)
        {
            foreach (var e in b.effects) row.Icon(Buff(set, e.stat), scale, BuffTint);
            return row.Text(new string('•', Mathf.Clamp(b.flightsLeft, 0, 9)), BuffTint).Gap(18f);
        }

        /// <summary>
        /// 농장 동물 아이콘을 parent 안에 꽉 차게 그린다.
        /// 조합 동물에 아이콘이 없으면 성질 아이콘 두 개를 겹쳐 그리고 반짝임을 붙인다.
        /// </summary>
        public static void Draw(RectTransform parent, UIIconSet set, FarmAnimal a, Color? tint = null)
        {
            if (a == null || !set) return;
            var c = tint ?? Color.white;
            if (!a.hybrid)
            {
                var food = DragonCare.FindFood(a.id);
                Layer(parent, food && food.icon ? food.icon : set.Trait(a.trait), new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f), c);
                if (a.rare && set.sparkle && tint == null)
                    Layer(parent, set.sparkle, new Vector2(0.62f, 0.62f), new Vector2(0.98f, 0.98f), Color.white);
                return;
            }
            DrawHybrid(parent, set, DragonCare.CombineTable ? DragonCare.CombineTable.Hybrid(a.id) : null, a.trait, tint);
        }

        public static void DrawHybrid(RectTransform parent, UIIconSet set, HybridAnimalData h, Food.FoodTrait mainTrait,
            Color? tint = null)
        {
            if (!set) return;
            if (h && h.icon)
            {
                Layer(parent, h.icon, new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f), tint ?? Color.white);
                return;
            }
            var c = tint ?? HybridTint;
            var first = mainTrait;
            var second = mainTrait;
            if (h != null && h.traits.Count > 0)
            {
                first = h.traits[0].trait;
                second = h.traits[h.traits.Count - 1].trait;
            }
            if (first == second)
            {
                Layer(parent, set.Trait(first), new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), c);
            }
            else
            {
                Layer(parent, set.Trait(first), new Vector2(0.04f, 0.3f), new Vector2(0.66f, 0.92f), c);
                Layer(parent, set.Trait(second), new Vector2(0.34f, 0.06f), new Vector2(0.96f, 0.68f), c);
            }
            if (set.sparkle && tint == null)
                Layer(parent, set.sparkle, new Vector2(0f, 0f), new Vector2(0.36f, 0.36f), Color.white);
        }

        public static Image Layer(RectTransform parent, Sprite sprite, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(sprite ? sprite.name : "Icon", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = color;
            return img;
        }
    }
}
