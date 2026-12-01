using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>종족·호감도 단계를 화면에 보여 줄 때 쓰는 색 (마을 깃발, 게이지 공용)</summary>
    public static class TribeLook
    {
        public static readonly Color HostileColor = new Color(0.85f, 0.18f, 0.14f);
        public static readonly Color WaryColor = new Color(0.95f, 0.55f, 0.2f);
        public static readonly Color NeutralColor = new Color(0.78f, 0.78f, 0.78f);
        public static readonly Color FriendlyColor = new Color(0.35f, 0.82f, 0.35f);
        public static readonly Color ReveredColor = new Color(1f, 0.84f, 0.25f);

        public static Color Of(Standing s) => s switch
        {
            Standing.Hostile => HostileColor,
            Standing.Wary => WaryColor,
            Standing.Friendly => FriendlyColor,
            Standing.Revered => ReveredColor,
            _ => NeutralColor
        };

        /// <summary>종족 대표 색 (얼굴·옷)</summary>
        public static Color Skin(Tribe t) => t switch
        {
            Tribe.Orc => new Color(0.42f, 0.62f, 0.28f),
            Tribe.Elf => new Color(0.96f, 0.88f, 0.78f),
            _ => new Color(0.93f, 0.75f, 0.6f)
        };

        public static string Name(Tribe t) => t switch
        {
            Tribe.Orc => "오크",
            Tribe.Elf => "엘프",
            _ => "사람"
        };

        static Sprite[] _faces;

        public static Sprite Face(Tribe t)
        {
            _faces ??= new Sprite[3];
            int i = (int)t;
            if (!_faces[i]) _faces[i] = Resources.Load<Sprite>("Portraits/" + t);
            return _faces[i];
        }
    }
}
