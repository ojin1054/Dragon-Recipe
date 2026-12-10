using System.Collections;
using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Food;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 둥지 구역마다 늘 사는 동물 무리. 야생 동물 구역(먹이 생성기)은 고른 둥지 둘레 하나뿐이라,
    /// 다른 둥지로 날아가면 그 둥지의 동물이 하나도 없었다: 둥지마다 그 둥지 목록(site.foods)대로 무리를 놓는다.
    /// 무리는 길목 동물처럼 제 자리 둘레를 돌아다니고, 잡히면 같은 자리에 다시 나오고, 드래곤이 멀면 쉰다.
    /// 물고기(물속 동물)는 빼고, 용암·연못·산 속에는 놓지 않는다. NestWorld가 지형을 다 세운 뒤에 붙인다.
    /// </summary>
    public class NestFauna : MonoBehaviour
    {
        /// <summary>고르지 않은 둥지 구역 하나에 사는 무리 수</summary>
        public const int HerdsPerSite = 14;
        /// <summary>고른 둥지 구역에 더 놓는 무리 수 (야생 동물 구역과 겹쳐 이미 동물이 있다)</summary>
        public const int HerdsAtStart = 6;
        /// <summary>무리가 머무는 반지름 (m)</summary>
        public const float HerdRadius = 20f;
        /// <summary>둥지 바위산에서 이만큼은 떨어져 산다 (m)</summary>
        public const float NestClear = 45f;
        /// <summary>한 구역 안 무리끼리 적어도 이만큼 떨어진다 (m): 한곳에 몰리지 않게</summary>
        public const float HerdGap = 60f;

        FlightSession _session;
        public int SpawnedPrey { get; private set; }

        public void Setup(FlightSession session) => _session = session;

        IEnumerator Start()
        {
            // 먹이 생성기가 제 야생 동물을 다 놓은 뒤에
            yield return null;
            yield return null;
            Spawn();
        }

        void Spawn()
        {
            var spawner = _session ? _session.spawner : null;
            if (!spawner || spawner.foods == null) return;
            var byId = new Dictionary<string, FoodData>();
            foreach (var f in spawner.foods)
                if (f && HabitatRules.Resolve(f) != Habitat.Water) byId[f.id] = f;
            var map = spawner.Habitats;
            var rng = new System.Random(4242);
            foreach (var site in NestCatalog.All)
            {
                if (site.IsHome || site.foods == null || site.foods.Length == 0) continue;
                int herds = site == NestWorld.Site ? HerdsAtStart : HerdsPerSite;
                var homes = new List<Vector3>();
                for (int h = 0; h < herds; h++)
                {
                    var food = Pick(site.foods, byId, rng);
                    if (!food) continue;
                    if (!FindSpot(site, map, rng, homes, out var at)) continue;
                    homes.Add(at);
                    // 작은 무리로 넓게 (R-401): 둘에서 넷
                    int size = Mathf.Clamp(rng.Next(food.herdMin, Mathf.Max(food.herdMin, food.herdMax) + 1), 2, 4);
                    int herd = spawner.NewHerdId();
                    for (int k = 0; k < size; k++)
                        if (spawner.SpawnRoaming(food, at, HerdRadius, herd)) SpawnedPrey++;
                }
            }
        }

        /// <summary>구역 안에서 무리가 살 자리: 물·용암·산 속이 아니고 둥지 바위산에서 떨어진 평지</summary>
        static bool FindSpot(NestSite site, HabitatMap map, System.Random rng, List<Vector3> homes, out Vector3 at)
        {
            // 구역보다 조금 넓게, 폭풍 띠 안쪽까지 (R-401)
            var half = site.areaSize * 0.62f;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var p = site.areaCenter + new Vector3(((float)rng.NextDouble() * 2f - 1f) * half.x, 0f, ((float)rng.NextDouble() * 2f - 1f) * half.y);
                float dx = p.x - site.nestFloor.x, dz = p.z - site.nestFloor.z;
                if (dx * dx + dz * dz < NestClear * NestClear) continue;
                if (map != null && (map.InPond(p, 1.3f) || map.InLava(p, 1.4f))) continue;
                if (NestPeaks.Contains(p, HerdRadius)) continue;
                if (site.FlatDistanceToArea(p) > site.stormInner - HerdRadius * PreySpawner.RoamLeash) continue;
                if (attempt < 30 && !NestWanderLogic.Spaced(p, homes, HerdGap)) continue;
                at = p;
                return true;
            }
            at = default;
            return false;
        }

        static FoodData Pick(NestFood[] foods, Dictionary<string, FoodData> byId, System.Random rng)
        {
            float total = 0f;
            foreach (var f in foods)
                if (byId.ContainsKey(f.id)) total += f.weight;
            if (total <= 0f) return null;
            float r = (float)rng.NextDouble() * total;
            FoodData last = null;
            foreach (var f in foods)
            {
                if (!byId.TryGetValue(f.id, out var food)) continue;
                last = food;
                r -= f.weight;
                if (r <= 0f) return food;
            }
            return last;
        }
    }
}
