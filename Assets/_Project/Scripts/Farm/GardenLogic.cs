using System;
using UnityEngine;

namespace DragonRecipe.Farm
{
    /// <summary>텃밭에서 기르는 식물 한 가지 (먹이 id + 다 자라는 시간)</summary>
    [Serializable]
    public class GardenPlant
    {
        [Tooltip("FoodData.id")]
        public string foodId;
        [Tooltip("심고 나서 다 자라는 시간 (분)")]
        [Min(0.1f)] public float growMinutes = 20f;
    }

    /// <summary>텃밭 한 칸. 씨앗 없이 정해진 식물이 저절로 자라고, 거두면 바로 다시 자란다</summary>
    [Serializable]
    public class GardenPlot
    {
        public string foodId;
        public long startUtcTicks;
        public long readyUtcTicks;

        public bool IsReady(DateTime nowUtc) => nowUtc.Ticks >= readyUtcTicks;

        /// <summary>자란 정도 (0 = 막 심음, 1 = 다 자람)</summary>
        public float Progress(DateTime nowUtc)
        {
            long total = readyUtcTicks - startUtcTicks;
            if (total <= 0) return 1f;
            return Mathf.Clamp01((float)((double)(nowUtc.Ticks - startUtcTicks) / total));
        }
    }

    /// <summary>
    /// 둥지 텃밭 규칙. 식물(버섯 · 멜론 …)은 비행 맵이 아니라 여기서 거둔다.
    /// 칸마다 식물이 정해져 있고(처음에는 설정 순서대로 돌아가며, 플레이어가 칸마다 바꿀 수 있다), 다 자라면 거둬서 바구니에 넣는다.
    /// 자라는 중인 칸에 동물이나 식물을 넣으면 조합처럼 남은 시간이 줄어든다 (등급에 따라 다름).
    /// </summary>
    public static class GardenLogic
    {
        /// <summary>지금 쓸 수 있는 텃밭 칸 수</summary>
        public static int PlotCount(FarmState f, FarmSettings s) => Mathf.Max(0, s.gardenPlots + f.bonusGardenPlots);

        /// <summary>i번째 칸에서 자라는 식물 (설정 순서대로 돌아가며)</summary>
        public static GardenPlant PlantFor(FarmSettings s, int index)
        {
            if (s.gardenPlants == null || s.gardenPlants.Count == 0) return null;
            return s.gardenPlants[((index % s.gardenPlants.Count) + s.gardenPlants.Count) % s.gardenPlants.Count];
        }

        public static GardenPlant Plant(FarmSettings s, string foodId)
        {
            if (s.gardenPlants == null) return null;
            foreach (var p in s.gardenPlants)
                if (p != null && p.foodId == foodId) return p;
            return null;
        }

        /// <summary>업그레이드(growScale)를 반영한 자라는 시간 (분)</summary>
        public static float GrowMinutes(GardenPlant p, float growScale)
            => p == null ? 0f : Mathf.Max(0.1f, p.growMinutes * Mathf.Max(0.05f, growScale));

        /// <summary>
        /// 칸 수만큼 텃밭을 채운다: 새로 생긴 칸은 지금부터 자라기 시작한다.
        /// 식물 설정에서 빠진 식물이 자라던 칸은 그 칸의 식물로 바꿔 다시 심는다. 바뀐 게 있으면 true
        /// </summary>
        public static bool Ensure(FarmState f, FarmSettings s, DateTime nowUtc, float growScale)
        {
            if (f == null || s == null) return false;
            f.garden ??= new System.Collections.Generic.List<GardenPlot>();
            bool changed = false;
            int count = PlotCount(f, s);
            while (f.garden.Count < count)
            {
                var p = PlantFor(s, f.garden.Count);
                if (p == null) break;
                var plot = new GardenPlot();
                Sow(plot, p, nowUtc, growScale);
                f.garden.Add(plot);
                changed = true;
            }
            for (int i = 0; i < f.garden.Count; i++)
            {
                var plot = f.garden[i];
                if (plot != null && Plant(s, plot.foodId) != null) continue;
                var p = PlantFor(s, i);
                if (p == null) continue;
                if (plot == null) f.garden[i] = plot = new GardenPlot();
                Sow(plot, p, nowUtc, growScale);
                changed = true;
            }
            return changed;
        }

        static void Sow(GardenPlot plot, GardenPlant p, DateTime nowUtc, float growScale)
        {
            plot.foodId = p.foodId;
            plot.startUtcTicks = nowUtc.Ticks;
            plot.readyUtcTicks = nowUtc.Ticks + TimeSpan.FromMinutes(GrowMinutes(p, growScale)).Ticks;
        }

        /// <summary>
        /// 칸에 심을 식물을 바꾼다: 자라던 것은 버리고 지금부터 새 식물이 자란다. 거둔 뒤에도 그 식물이 다시 자란다.
        /// 같은 식물이거나 설정에 없는 식물, 다 자란 칸(먼저 거둔다)이면 false
        /// </summary>
        public static bool Replant(FarmState f, FarmSettings s, int index, string foodId, DateTime nowUtc, float growScale)
        {
            if (!Active(f, s, index)) return false;
            var plot = f.garden[index];
            var p = Plant(s, foodId);
            if (p == null || plot.foodId == foodId || plot.IsReady(nowUtc)) return false;
            Sow(plot, p, nowUtc, growScale);
            return true;
        }

        /// <summary>그 칸이 지금 쓰이는가 (칸 수가 줄어든 뒤 남은 칸은 쉰다)</summary>
        public static bool Active(FarmState f, FarmSettings s, int index)
            => f?.garden != null && index >= 0 && index < f.garden.Count && index < PlotCount(f, s) && f.garden[index] != null;

        /// <summary>
        /// 다 자란 칸을 거둔다. 거둔 식물 id와 희귀 여부를 돌려주고, 그 칸은 바로 다시 자란다.
        /// 아직 덜 자랐으면 false (바구니 자리는 부르는 쪽이 먼저 확인한다)
        /// </summary>
        public static bool Harvest(FarmState f, FarmSettings s, int index, DateTime nowUtc, float growScale,
            float rareChance, Func<float> rand, out string foodId, out bool rare)
        {
            foodId = null;
            rare = false;
            if (!Active(f, s, index)) return false;
            var plot = f.garden[index];
            if (!plot.IsReady(nowUtc)) return false;
            foodId = plot.foodId;
            rare = rareChance > 0f && (rand ?? (() => UnityEngine.Random.value))() < rareChance;
            Sow(plot, Plant(s, plot.foodId) ?? PlantFor(s, index), nowUtc, growScale);
            return true;
        }

        /// <summary>
        /// 자라는 중인 칸에 동물(우리 동물이나 바구니 먹이)을 넣어 남은 시간을 줄인다. 줄어드는 양은 조합과 같다.
        /// 우리에 있는 동물이면 우리에서 뺀다. 다 자란 칸이거나 줄일 시간이 없으면 false
        /// </summary>
        public static bool Boost(FarmState f, FarmSettings s, int index, FarmAnimal a, DateTime nowUtc)
        {
            if (a == null || !Active(f, s, index)) return false;
            var plot = f.garden[index];
            if (plot.IsReady(nowUtc)) return false;
            float minutes = s.BoostMinutes(a);
            if (minutes <= 0f) return false;
            plot.readyUtcTicks = Math.Max(nowUtc.Ticks, plot.readyUtcTicks - TimeSpan.FromMinutes(minutes).Ticks);
            f.animals.Remove(a);
            return true;
        }

        /// <summary>다 자란 칸이 있는가 (둥지 버튼 · 탭 점)</summary>
        public static bool AnyReady(FarmState f, FarmSettings s, DateTime nowUtc)
        {
            if (f?.garden == null || s == null) return false;
            for (int i = 0; i < f.garden.Count; i++)
                if (Active(f, s, i) && f.garden[i].IsReady(nowUtc)) return true;
            return false;
        }

        /// <summary>디버그: 텃밭을 그 시간만큼 앞당긴다</summary>
        public static void DebugAdvance(FarmState f, TimeSpan time)
        {
            if (f?.garden == null) return;
            foreach (var p in f.garden)
            {
                if (p == null) continue;
                p.startUtcTicks -= time.Ticks;
                p.readyUtcTicks -= time.Ticks;
            }
        }
    }
}
