using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 동굴 둥지의 굴 모양 (순수 데이터·계산).
    /// 둥지가 있는 넓은 방에서 굽이굽이 이어진 긴 통로가 입구까지 나 있다. 통로에는 천장에서 내려온 종유석과
    /// 바닥에서 솟은 석순이 번갈아 길을 막아, 좌우·위아래로 피해 날아야 한다.
    /// 좌표는 둥지 기준이다: 원점 = 둥지 바위 턱의 발치(땅), +z = 둥지에서 달려 나가는 쪽(통로가 뻗는 쪽).
    /// </summary>
    public static class NestCave
    {
        /// <summary>통로의 가운데 길 (x, z). 처음이 둥지 방, 마지막이 입구</summary>
        public static readonly Vector2[] Path =
        {
            new Vector2(0f, 0f), new Vector2(0f, 130f), new Vector2(85f, 250f), new Vector2(-45f, 390f),
            new Vector2(60f, 530f), new Vector2(-20f, 660f), new Vector2(0f, 780f)
        };

        /// <summary>통로의 반폭과 높이 (m). 드래곤이 종유석을 피해 날 만큼 넉넉하다</summary>
        public const float HalfWidth = 48f, Height = 78f;
        /// <summary>둥지 방의 반지름과 높이 (m)</summary>
        public const float ChamberRadius = 84f, ChamberHeight = 104f;
        /// <summary>굴을 덮은 바위가 통로 가운데에서 옆으로 뻗는 거리 (m). 이 안에는 다른 지형·풍경을 놓지 않는다</summary>
        public const float Shell = 150f;

        /// <summary>통로 전체 길이 (m)</summary>
        public static float Length
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i + 1 < Path.Length; i++) sum += Vector2.Distance(Path[i], Path[i + 1]);
                return sum;
            }
        }

        /// <summary>입구의 z (둥지 기준)</summary>
        public static float MouthZ => Path[Path.Length - 1].y;

        /// <summary>통로를 따라 dist만큼 간 자리 (x, z)와 그 자리에서 통로가 향하는 방향</summary>
        public static Vector2 PointAt(float dist, out Vector2 dir)
        {
            dist = Mathf.Max(0f, dist);
            for (int i = 0; i + 1 < Path.Length; i++)
            {
                float len = Vector2.Distance(Path[i], Path[i + 1]);
                if (dist <= len || i + 2 == Path.Length)
                {
                    dir = (Path[i + 1] - Path[i]) / Mathf.Max(0.01f, len);
                    return Path[i] + dir * Mathf.Min(dist, len);
                }
                dist -= len;
            }
            dir = Vector2.up;
            return Path[Path.Length - 1];
        }

        /// <summary>둥지 기준 좌표 → 월드 좌표</summary>
        public static Vector3 ToWorld(NestSite site, float x, float y, float z)
        {
            var fwd = site.Forward;
            var right = new Vector3(fwd.z, 0f, -fwd.x);
            return new Vector3(site.nestFloor.x, 0f, site.nestFloor.z) + right * x + fwd * z + Vector3.up * y;
        }

        /// <summary>월드 좌표 p에서 통로 가운데 길까지의 수평 거리 (m)</summary>
        public static float Distance(NestSite site, Vector3 p)
        {
            var fwd = site.Forward;
            var right = new Vector3(fwd.z, 0f, -fwd.x);
            var rel = new Vector3(p.x - site.nestFloor.x, 0f, p.z - site.nestFloor.z);
            var q = new Vector2(Vector3.Dot(rel, right), Vector3.Dot(rel, fwd));
            float best = float.MaxValue;
            for (int i = 0; i + 1 < Path.Length; i++)
            {
                Vector2 a = Path[i], b = Path[i + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
            }
            return best;
        }

        /// <summary>이 자리가 어느 동굴의 바위 덮개(통로에서 Shell + margin m 안)에 드는지</summary>
        public static bool Near(Vector3 p, float margin = 0f)
        {
            foreach (var s in NestCatalog.All)
                if (s.biome == NestBiome.RockCave && Distance(s, p) < Shell + margin) return true;
            return false;
        }

        /// <summary>종유석(천장에서 내려옴)·석순(바닥에서 솟음) 하나. 자리는 둥지 기준 (x, z)</summary>
        public struct Spike
        {
            public Vector2 at;
            public float length;
            public bool hanging;
        }

        /// <summary>둥지 방을 벗어나 종유석이 시작되는 거리, 종유석 사이 간격 (m, 통로를 따라)</summary>
        public const float SpikeFrom = 150f, SpikeStep = 30f;

        /// <summary>
        /// 통로의 종유석·석순 자리 (언제나 같은 자리). 통로를 따라 SpikeStep마다 하나씩,
        /// 왼쪽·오른쪽을 번갈아 가며 놓고 천장·바닥도 섞는다 → 지그재그로, 가끔은 위아래로 피해 난다.
        /// 한 자리에는 하나만 놓으므로 반대쪽은 늘 비어 있다 (막다른 곳이 없다).
        /// </summary>
        public static List<Spike> Spikes(int seed = 5150)
        {
            var list = new List<Spike>();
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float total = Length;
            int n = 0;
            for (float d = SpikeFrom; d < total - 40f; d += SpikeStep, n++)
            {
                var c = PointAt(d, out var dir);
                var side = new Vector2(dir.y, -dir.x);
                // 번갈아 왼쪽·오른쪽. 가끔 가운데에 낮게 매달린 것은 위나 아래로 피한다
                bool middle = n % 5 == 4;
                float off = middle ? R(-6f, 6f) : (n % 2 == 0 ? 1f : -1f) * R(0.3f, 0.72f) * HalfWidth;
                bool hanging = middle ? n % 2 == 0 : rng.NextDouble() < 0.6;
                float len = hanging ? R(22f, middle ? 34f : 48f) : R(14f, middle ? 26f : 38f);
                list.Add(new Spike { at = c + side * off, length = len, hanging = hanging });
            }
            return list;
        }
    }
}
