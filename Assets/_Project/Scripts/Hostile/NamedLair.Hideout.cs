using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>
    /// 숨은 거처 자리 (R-415): 둥지 구역 평지가 아니라, 구역 밖 산자락이나 바닷가에 등을 붙이고 숨긴다.
    /// - 둥지 구역 안에는 산이 없어서(산은 구역·폭풍 돔 밖 들판에만 선다) 예전 거처는 늘 탁 트인 평지에 섰고, 그 평지에 종족 마을이 있었다.
    /// - 이제 그 둥지에서 가까운 큰 산(산·산맥·바위 봉우리·절벽·화구 산)의 자락, 서펜트는 바닷가를 먼저 찾는다.
    /// - 거처는 바위·물을 등지고 앞이 트인 쪽을 본다. 종족 마을 땅과 길, 착지대, 다른 둥지의 폭풍 돔, 다른 네임드 거처는 멀리 피한다.
    /// </summary>
    public static partial class NamedLair
    {
        /// <summary>거처가 산자락 끝에서 떨어지는 거리 (m): 거처 바닥 반지름 + 조금. 거처 뒤가 바로 바위 비탈이다</summary>
        public const float FootGap = Radius + 4f;
        /// <summary>종족 마을 땅 둘레에서 더 띄우는 거리 (m)</summary>
        public const float VillageClear = 120f;
        /// <summary>둥지 폭풍 돔 밖으로 이만큼 안에서 찾는다 (m). 그 둥지 가까이에 있어야 그 둥지의 네임드다</summary>
        public const float SearchReach = 750f;
        /// <summary>두 거처는 이만큼 떨어진다 (m)</summary>
        public const float LairSpacing = 200f;

        /// <summary>산자락 거처가 될 만한 지형 (언덕·아치·돌 고리는 몸을 숨길 바위가 아니다)</summary>
        public static bool IsRock(PeakKind kind) =>
            kind == PeakKind.Mountain || kind == PeakKind.Range || kind == PeakKind.Chain
            || kind == PeakKind.Butte || kind == PeakKind.Cliff || kind == PeakKind.Caldera;

        /// <summary>숨은 거처 후보 하나: 자리와, 등지는 쪽(바위·물이 있는 쪽, 수평 단위 벡터)</summary>
        public struct Hideout
        {
            public Vector3 point;
            public Vector3 back;
            public bool shore;
        }

        /// <summary>
        /// 한 산의 자락 둘레 후보 (순수 계산). 둥근 산은 8방향, 길쭉한 산은 양 옆 세 군데씩과 양 끝.
        /// 자리는 자락 끝에서 FootGap만큼 밖이고, back은 산 쪽이다.
        /// </summary>
        public static List<Hideout> FootSpots(Peak k)
        {
            var list = new List<Hideout>();
            if (k.Long)
            {
                var a = k.Along;
                var side = new Vector3(a.z, 0f, -a.x);
                float half = k.length * 0.5f - k.radius;
                foreach (float t in new[] { -0.6f, 0f, 0.6f })
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var spine = k.pos + a * (half * t);
                        list.Add(new Hideout { point = Flat(spine + side * (s * (k.radius + FootGap))), back = side * -s });
                    }
                foreach (float s in new[] { -1f, 1f })
                    list.Add(new Hideout { point = Flat(k.pos + a * (s * (half + k.radius + FootGap))), back = a * -s });
            }
            else
            {
                for (int i = 0; i < 8; i++)
                {
                    float ang = i * Mathf.PI / 4f + k.seed * 0.37f;
                    var dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                    list.Add(new Hideout { point = Flat(k.pos + dir * (k.radius + FootGap)), back = -dir });
                }
            }
            return list;
        }

        /// <summary>바다 큰 원 하나의 물가 둘레 후보 (순수 계산, bay = x, z, 반지름). back은 물 쪽</summary>
        public static List<Hideout> ShoreSpots(Vector3 bay)
        {
            var list = new List<Hideout>();
            var c = new Vector3(bay.x, 0f, bay.y);
            for (int i = 0; i < 16; i++)
            {
                float ang = i * Mathf.PI / 8f;
                var dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                list.Add(new Hideout { point = c + dir * (bay.z + FootGap + 6f), back = -dir, shore = true });
            }
            return list;
        }

        /// <summary>
        /// 이 둥지의 네임드가 숨을 자리를 고른다. 폭풍 돔 밖 SearchReach 안의 산자락·물가 중 마을·길·착지대·다른 거처에서 먼 곳,
        /// 그중 둥지 구역에 가장 가까운 곳 (서펜트는 물가 먼저). 못 찾으면 false (예전처럼 구역 안 평지를 쓴다).
        /// face = 거처 앞이 바라볼 곳 (바위·물 반대쪽)
        /// </summary>
        public static bool FindHideout(NamedSpecies sp, NestSite site, IReadOnlyList<Vector3> taken, out Vector3 ground, out Vector3 face)
        {
            ground = default;
            face = default;
            float dome = site.HasStorm ? NestBarrier.Radius(site) : Mathf.Max(site.areaSize.x, site.areaSize.y) * 0.5f + 60f;
            bool waterFirst = sp.id == "named_amphiptere";

            var rocks = new List<Hideout>();
            foreach (var k in NestPeaks.All)
            {
                if (!IsRock(k.kind)) continue;
                if (site.FlatDistanceToArea(k.pos) > dome + SearchReach + k.radius + k.length) continue;
                rocks.AddRange(FootSpots(k));
            }
            var shores = new List<Hideout>();
            foreach (var bay in NestSea.Bays) shores.AddRange(ShoreSpots(bay));

            var first = waterFirst ? shores : rocks;
            var second = waterFirst ? rocks : shores;
            return Pick(first, site, dome, taken, out ground, out face) || Pick(second, site, dome, taken, out ground, out face);
        }

        static bool Pick(List<Hideout> spots, NestSite site, float dome, IReadOnlyList<Vector3> taken, out Vector3 ground, out Vector3 face)
        {
            ground = default;
            face = default;
            float best = float.MaxValue;
            foreach (var h in spots)
            {
                float d = site.FlatDistanceToArea(h.point);
                if (d < dome + 20f || d > dome + SearchReach) continue;
                if (d >= best) continue;
                if (!HideoutFree(h, taken)) continue;
                if (!SettleHideout(h.point, out var g)) continue;
                best = d;
                ground = g;
                face = g - h.back * 20f;
            }
            return best < float.MaxValue;
        }

        /// <summary>마을·길·착지대·폭풍 돔·물·다른 거처를 피하는지 (땅은 안 본다)</summary>
        static bool HideoutFree(Hideout h, IReadOnlyList<Vector3> taken)
        {
            var p = h.point;
            if (DragonRecipe.Tribes.TribeLands.Contains(p, DragonRecipe.Tribes.TribeLands.Radius + VillageClear)) return false;
            if (DragonRecipe.Tribes.TribeRoutes.Occupied(p, Radius + 30f)) return false;
            foreach (var pad in NestPads.All)
                if (new Vector2(pad.center.x - p.x, pad.center.z - p.z).magnitude < 150f) return false;
            foreach (var s in NestCatalog.All)
            {
                float keep = s.HasStorm ? NestBarrier.Radius(s) + 20f : Mathf.Max(s.areaSize.x, s.areaSize.y) * 0.5f + 60f;
                if (s.FlatDistanceToArea(p) < keep) return false;
            }
            if (NestCave.Near(p, Radius + 20f)) return false;
            // 산자락 거처는 다른 산 속에 묻히지 않고, 물가 거처는 물에 잠기지 않는다
            if (NestPeaks.Contains(p, Radius * 0.6f)) return false;
            if (NestSea.Contains(p, Radius * 0.6f) || NestRivers.NearHomeWater(p, Radius * 0.6f)) return false;
            foreach (var t in taken)
                if (new Vector2(t.x - p.x, t.z - p.z).magnitude < LairSpacing) return false;
            return true;
        }

        /// <summary>거처 바닥이 서는 땅: 가운데가 땅 위이고, 거처 둘레 앞쪽 절반쯤은 고르다 (뒤는 비탈이어도 된다)</summary>
        static bool SettleHideout(Vector3 p, out Vector3 ground)
        {
            ground = default;
            if (!Ground(p, out var mid) || mid.y < -0.3f || mid.y > 20f) return false;
            int even = 0;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Radius * 0.7f);
                if (Ground(q, out var h) && h.y > -0.3f && Mathf.Abs(h.y - mid.y) < 3.5f) even++;
            }
            if (even < 5) return false;
            ground = mid;
            return true;
        }

        static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);
    }
}
