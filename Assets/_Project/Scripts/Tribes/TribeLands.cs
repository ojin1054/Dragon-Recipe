using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 세 종족의 땅이 어디인지 (순수 데이터). 서로 멀리 떨어진 제 지역에 산다:
    /// 인간은 고향 서쪽 들판, 오크는 북동쪽 바닷가 위 언덕, 엘프는 북쪽 숲.
    /// 마을 세우기(TribeWorld), 평지 풍경 비우기(NestScatter), 가축·주민이 머무는 범위(PreySpawner.ClampToArea)가 같이 쓴다.
    /// </summary>
    public static class TribeLands
    {
        public static readonly Vector3 Human = new Vector3(-280f, 0f, 240f);
        public static readonly Vector3 Orc = new Vector3(250f, 0f, 560f);
        public static readonly Vector3 Elf = new Vector3(-10f, 0f, 600f);

        /// <summary>마을 가운데에서 이 거리까지가 그 종족의 땅 (마을 + 가축이 도는 들판)</summary>
        public const float Radius = 120f;
        /// <summary>마을(성벽 안팎)이 차지하는 반지름. 평지 풍경은 이 안에 놓지 않는다</summary>
        public const float VillageRadius = 64f;

        public static Vector3 Of(Tribe tribe) => tribe == Tribe.Human ? Human : tribe == Tribe.Orc ? Orc : Elf;

        /// <summary>이 자리가 어느 종족 땅(마을 가운데에서 radius 안)인지</summary>
        public static bool Contains(Vector3 p, float radius = Radius)
        {
            foreach (var t in TribeLogic.All)
            {
                var c = Of(t);
                float dx = p.x - c.x, dz = p.z - c.z;
                if (dx * dx + dz * dz <= radius * radius) return true;
            }
            return false;
        }
    }
}
