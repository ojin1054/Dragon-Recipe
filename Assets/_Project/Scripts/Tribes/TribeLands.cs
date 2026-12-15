using System.Collections.Generic;
using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>마을 크기: 수도(종족마다 하나) · 마을 · 전초기지</summary>
    public enum VillageKind
    {
        /// <summary>종족의 수도. 가장 크고, 수호신 석상이 선다</summary>
        Capital,
        /// <summary>보통 마을 (어촌·벌목 캠프·신전 등)</summary>
        Village,
        /// <summary>작은 전초기지 (약탈 캠프·뗏목 캠프)</summary>
        Outpost,
        /// <summary>마을에 딸린 같은 종족의 작은 부락 (R-403). 길로 본 마을과 이어진다</summary>
        Hamlet
    }

    /// <summary>둥지 구역 하나에 있는 마을 자리 (순수 데이터)</summary>
    public readonly struct VillageSite
    {
        public readonly string nestId;
        public readonly Tribe tribe;
        public readonly VillageKind kind;
        /// <summary>그 둥지 동물 구역 가운데에서의 자리 (x, z)</summary>
        public readonly Vector2 offset;
        /// <summary>씬 오브젝트 이름에 붙는 짧은 이름</summary>
        public readonly string name;

        public VillageSite(string nestId, Tribe tribe, VillageKind kind, Vector2 offset, string name)
        {
            this.nestId = nestId;
            this.tribe = tribe;
            this.kind = kind;
            this.offset = offset;
            this.name = name;
        }
    }

    /// <summary>
    /// 종족 마을이 어디에 있는지 (R-334). 수도는 고향에 몰지 않고 둥지 환경에 맞게 두고, 마을은 둥지마다 흩어져 있다.
    /// 종족마다 모든 둥지에 마을이 있지는 않다. 맞닿는 곳이 곧 전선이다:
    /// 고향(사람 수도 · 오크 전초기지) = 사람↔오크, 안개 숲(엘프 수도 · 사람 벌목 캠프) = 사람↔엘프,
    /// 거울 호수(세 종족) = 모든 전쟁, 불꽃 봉우리(오크 수도) = 오크만, 달빛 고원(오크 천막 · 엘프 신전) = 오크↔엘프.
    /// 마을 세우기(TribeWorld: 출발한 둥지 구역의 마을만), 풍경 비우기(NestScatter · NestWorld · NestPeaks),
    /// 가축·주민이 머무는 범위(PreySpawner.ClampToArea)가 같이 쓴다.
    /// </summary>
    public static class TribeLands
    {
        /// <summary>마을 가운데에서 이 거리까지가 그 종족의 땅 (마을 + 가축이 도는 들판)</summary>
        public const float Radius = 150f;
        /// <summary>
        /// 마을(성벽 안팎)이 차지하는 반지름. 평지 풍경은 이 안에 놓지 않는다 (R-403: 수도 성벽이 64m로 넓어짐).
        /// R-412: 성벽이 각지고 굽어 바깥으로 튀어나오므로 72 → 86 (수도 테두리는 84m까지)
        /// </summary>
        public const float VillageRadius = 86f;

        // 먼 둥지 구역 안의 자리: 둥지 바위산(구역 뒤, 남쪽)과 강(구역 동서 끝으로 빠짐)을 피하고,
        // 폭풍 띠 안쪽(300m)에 넓어진 마을 전체가 들어가게 가운데에서 약 212m (R-403: 232 → 210)
        static readonly Vector2 North = new Vector2(0f, 210f);
        static readonly Vector2 SouthEast = new Vector2(185f, -105f);
        static readonly Vector2 SouthWest = new Vector2(-185f, -105f);

        static readonly VillageSite[] _sites =
        {
            // 고향 절벽: 사람 수도(서쪽 들판)와 오크 약탈 전초기지(북동쪽 바닷가 위 언덕). 구역 가운데 (0, 200) 기준
            new VillageSite(NestCatalog.HomeId, Tribe.Human, VillageKind.Capital, new Vector2(-280f, 40f), "HumanCapital"),
            new VillageSite(NestCatalog.HomeId, Tribe.Orc, VillageKind.Outpost, new Vector2(250f, 360f), "OrcRaidCamp"),
            // 안개 숲: 엘프 수도, 고향 쪽(남동)에 사람 벌목 캠프
            new VillageSite("mist_forest", Tribe.Elf, VillageKind.Capital, North, "ElfCapital"),
            new VillageSite("mist_forest", Tribe.Human, VillageKind.Village, SouthEast, "HumanLoggingCamp"),
            // 거울 호수: 세 종족이 호숫가를 나눠 산다 (모든 전쟁의 두 번째 전선)
            new VillageSite("mirror_lake", Tribe.Orc, VillageKind.Outpost, North, "OrcRaftCamp"),
            new VillageSite("mirror_lake", Tribe.Human, VillageKind.Village, SouthEast, "HumanFishingVillage"),
            new VillageSite("mirror_lake", Tribe.Elf, VillageKind.Village, SouthWest, "ElfLakeShrine"),
            // 불꽃 봉우리: 오크 수도 (오크 땅 한가운데)
            new VillageSite("ember_peak", Tribe.Orc, VillageKind.Capital, North, "OrcCapital"),
            // 달빛 고원: 엘프 달 신전, 불꽃 봉우리 쪽(남서)에 오크 유목 천막
            new VillageSite("moon_highland", Tribe.Elf, VillageKind.Village, North, "ElfMoonTemple"),
            new VillageSite("moon_highland", Tribe.Orc, VillageKind.Village, SouthWest, "OrcNomadCamp"),
        };

        /// <summary>모든 마을 자리</summary>
        public static IReadOnlyList<VillageSite> Sites => _sites;

        static Vector3[] _centers;

        /// <summary>마을 자리의 월드 좌표 (y = 0). 모르는 둥지면 원점 기준</summary>
        public static Vector3 CenterOf(VillageSite v)
        {
            var nest = NestCatalog.Find(v.nestId);
            var c = nest != null ? nest.areaCenter : Vector3.zero;
            return new Vector3(c.x + v.offset.x, 0f, c.z + v.offset.y);
        }

        static Vector3[] Centers
        {
            get
            {
                if (_centers != null) return _centers;
                _centers = new Vector3[_sites.Length];
                for (int i = 0; i < _sites.Length; i++) _centers[i] = CenterOf(_sites[i]);
                return _centers;
            }
        }

        /// <summary>그 둥지 구역에 있는 마을들 (수도 → 마을 → 전초기지 순)</summary>
        public static List<VillageSite> In(string nestId)
        {
            var list = new List<VillageSite>();
            foreach (var v in _sites)
                if (v.nestId == nestId) list.Add(v);
            list.Sort((a, b) => a.kind.CompareTo(b.kind));
            return list;
        }

        /// <summary>그 종족의 수도 자리</summary>
        public static bool CapitalOf(Tribe tribe, out VillageSite site)
        {
            foreach (var v in _sites)
                if (v.tribe == tribe && v.kind == VillageKind.Capital)
                {
                    site = v;
                    return true;
                }
            site = default;
            return false;
        }

        /// <summary>그 둥지 구역에 그 종족 마을이 있는지</summary>
        public static bool Has(string nestId, Tribe tribe)
        {
            foreach (var v in _sites)
                if (v.nestId == nestId && v.tribe == tribe) return true;
            return false;
        }

        /// <summary>두 종족이 맞닿는(둘 다 마을이 있는) 둥지들. 두 종족이 전쟁하면 여기서 부딪힌다</summary>
        public static List<string> Frontlines(Tribe a, Tribe b)
        {
            var list = new List<string>();
            foreach (var n in NestCatalog.All)
                if (Has(n.id, a) && Has(n.id, b)) list.Add(n.id);
            return list;
        }

        /// <summary>이 자리가 어느 종족 땅(마을 가운데에서 radius 안)인지. 모든 둥지 구역의 마을을 본다</summary>
        public static bool Contains(Vector3 p, float radius = Radius)
        {
            var centers = Centers;
            for (int i = 0; i < centers.Length; i++)
            {
                float dx = p.x - centers[i].x, dz = p.z - centers[i].z;
                if (dx * dx + dz * dz <= radius * radius) return true;
            }
            return false;
        }
    }
}
