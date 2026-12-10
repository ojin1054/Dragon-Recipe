using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Food
{
    /// <summary>
    /// 비행 구역 지면에 먹이를 뿌리고, 잡히면 다른 곳에 다시 스폰한다.
    /// 무리 짓는 먹이(양)는 몇 마리씩 모여 나오고, 가끔 희귀 개체가 섞인다.
    /// </summary>
    public class PreySpawner : MonoBehaviour
    {
        public FoodData[] foods;
        [Tooltip("모든 먹이가 공유하는 머티리얼 (색은 MaterialPropertyBlock으로)")]
        public Material preyMaterial;
        public Transform threat;
        public int count = 30;
        public Vector3 areaCenter = new Vector3(0, 0, 200);
        public Vector2 areaSize = new Vector2(300, 340);
        [Tooltip("이 반경 안(출발 절벽 근처)에는 스폰하지 않음")]
        public float keepOutRadius = 25f;
        public float respawnDelay = 4f;

        [Header("무리 / 희귀")]
        [Tooltip("무리 구성원이 모여 있는 반경")]
        public float herdSpread = 7f;
        [Tooltip("무리 중 하나가 잡히면 이 반경 안의 같은 무리가 흩어진다")]
        public float scatterRadius = 25f;
        public float scatterTime = 4f;
        [Range(0f, 1f)] public float rareChance = 0.06f;
        /// <summary>야생 동물 수 배율 (들판 업그레이드). 시작 전에 정해야 반영된다</summary>
        [System.NonSerialized] public float countScale = 1f;
        /// <summary>희귀 확률 배율 (황금빛 들판 업그레이드)</summary>
        [System.NonSerialized] public float rareScale = 1f;
        /// <summary>야생 동물 크기 배율 (업그레이드). 먹이 양도 같은 배율로 커진다. 종족 가축은 그대로</summary>
        [System.NonSerialized] public float sizeScale = 1f;

        // ───────── 야생 구역 (고른 둥지 둘레) ─────────
        // 종족 마을·가축은 늘 areaCenter / areaSize(고향 구역)에 있고, 야생 동물은 고른 둥지 둘레의 구역에 산다

        bool _hasWild;
        Vector3 _wildCenter;
        Vector2 _wildSize;
        Vector3 _keepOutCenter;
        Dictionary<string, float> _weights;

        /// <summary>고른 둥지 구역의 희귀 확률 배율 (먼 둥지일수록 크다)</summary>
        [System.NonSerialized] public float siteRareScale = 1f;

        /// <summary>야생 동물이 사는 구역 가운데 (따로 정하지 않으면 고향 구역)</summary>
        public Vector3 WildCenter => _hasWild ? _wildCenter : areaCenter;
        public Vector2 WildSize => _hasWild ? _wildSize : areaSize;
        /// <summary>이 둘레(keepOutRadius)에는 야생 동물·적을 두지 않는다 = 출발 둥지</summary>
        public Vector3 KeepOutCenter => _hasWild ? _keepOutCenter : Vector3.zero;

        /// <summary>
        /// 야생 동물이 사는 구역을 고른 둥지 둘레로 옮긴다 (먹이를 만들기 전에). weights = 먹이 id별 나오는 비율 (null = 먹이 에셋의 기본 비율)
        /// </summary>
        public void SetWildArea(Vector3 center, Vector2 size, Vector3 keepOut, Dictionary<string, float> weights)
        {
            _hasWild = true;
            _wildCenter = new Vector3(center.x, 0f, center.z);
            _wildSize = size;
            _keepOutCenter = new Vector3(keepOut.x, 0f, keepOut.z);
            _weights = weights;
        }

        /// <summary>이 먹이가 야생으로 나오는 비율 (고른 둥지의 동물 목록이 있으면 그것, 없으면 먹이 에셋)</summary>
        public float SpawnWeight(FoodData f)
        {
            if (!f) return 0f;
            if (_weights != null) return _weights.TryGetValue(f.id, out var w) ? Mathf.Max(0f, w) : 0f;
            return Mathf.Max(0f, f.spawnWeight);
        }

        /// <summary>실제로 만드는 야생 동물 수</summary>
        public int WildCount => Mathf.Max(0, Mathf.RoundToInt(count * Mathf.Max(0f, countScale)));

        [Header("물고기")]
        [Tooltip("구역 안의 연못마다 늘 이만큼은 물고기가 있게 한다 (모자라면 야생 먹이 수와 따로 더 만든다)")]
        public int fishPerPond = 3;

        [Header("드래곤 성장")]
        [Tooltip("동물이 드래곤을 알아채는 거리 배율 (성장 단계에서 받아 옴)")]
        public float awarenessScale = 1f;
        /// <summary>활공 은신 (업그레이드): 드래곤이 날갯짓 없이 활공하는 동안 알아채는 거리 배율</summary>
        [System.NonSerialized] public float glideStealth = 1f;
        /// <summary>드래곤이 지금 날갯짓 없이 활공 중 (비행 쪽이 매 프레임 알려 준다)</summary>
        [System.NonSerialized] public bool threatGliding;
        /// <summary>지금 동물이 드래곤을 알아채는 거리 배율 (성장 단계·인기척 업그레이드 · 활공 은신)</summary>
        public float AwarenessNow => awarenessScale * (threatGliding ? Mathf.Clamp(glideStealth, 0.05f, 1f) : 1f);

        /// <summary>무르익는 들판 (업그레이드): 비행 1분마다 늘어나는 들판 동물 비율과 상한 (0 = 없음)</summary>
        [System.NonSerialized] public float ripenPerMinute, ripenCap;
        float _ripenTime;
        /// <summary>무르익어 더 나온 동물 (다음 비행에는 쉬게 두었다가 다시 쓴다)</summary>
        readonly List<Prey> _extra = new List<Prey>();
        readonly HashSet<Prey> _extraSet = new HashSet<Prey>();
        int _extraActive;
        /// <summary>무르익어 지금 더 나와 있는 동물 수</summary>
        public int RipenedCount => _extraActive;

        /// <summary>무르익는 들판: 이번 비행에서 흐른 분만큼 더 나와야 하는 동물 수</summary>
        public static int RipenExtra(int wild, float perMinute, float cap, float seconds)
        {
            if (perMinute <= 0f || cap <= 0f || wild <= 0) return 0;
            float bonus = Mathf.Min(cap, perMinute * Mathf.Max(0f, seconds) / 60f);
            return Mathf.FloorToInt(wild * bonus + 1e-4f);
        }

        /// <summary>비행 중 매 프레임: 무르익는 들판이면 시간이 갈수록 동물이 더 나온다</summary>
        public void TickRipen(float dt)
        {
            if (ripenPerMinute <= 0f || foods == null || foods.Length == 0) return;
            _ripenTime += dt;
            int want = RipenExtra(WildCount, ripenPerMinute, ripenCap, _ripenTime);
            while (_extraActive < want)
            {
                var food = PickFood();
                if (!food) return;
                int size = Mathf.Max(1, Random.Range(food.herdMin, Mathf.Max(food.herdMin, food.herdMax) + 1));
                size = Mathf.Min(size, want - _extraActive);
                int herd = size > 1 ? _nextHerd++ : -1;
                for (int i = 0; i < size; i++)
                {
                    var prey = TakeParkedExtra(food);
                    prey.HerdId = herd;
                    PlaceRandom(prey);
                    _extraActive++;
                }
            }
        }

        /// <summary>쉬고 있는 무르익은 동물 중 같은 먹이를 다시 쓰고, 없으면 새로 만든다</summary>
        Prey TakeParkedExtra(FoodData food)
        {
            foreach (var p in _extra)
                if (p && !p.IsAvailable && p.Data == food && !_busy.Contains(p))
                {
                    _busy.Add(p);
                    return p;
                }
            var made = Create(food);
            _extra.Add(made);
            _extraSet.Add(made);
            _busy.Add(made);
            return made;
        }

        /// <summary>이번 비행에서 나와 있는(잡혀서 다시 나올 차례인 것 포함) 무르익은 동물</summary>
        readonly HashSet<Prey> _busy = new HashSet<Prey>();

        readonly List<Prey> _prey = new List<Prey>();
        int _nextHerd;
        HabitatMap _habitats;

        /// <summary>씬의 연못·나무·바위 (처음 쓸 때 한 번 모은다)</summary>
        public HabitatMap Habitats => _habitats ??= HabitatMap.Scan();

        public IReadOnlyList<Prey> All => _prey;

        /// <summary>새 무리 번호</summary>
        public int NewHerdId() => _nextHerd++;

        /// <summary>
        /// 종족이 기르는 가축 한 마리를 무리 자리(home) 둘레에 만든다. 야생 먹이 수(count)와 따로 센다.
        /// 잡히면 잠시 뒤 무리 곁에 다시 나온다.
        /// </summary>
        public Prey SpawnOwned(FoodData food, DragonRecipe.Tribes.Tribe owner, Vector3 home, float radius, int herdId, Color markColor)
        {
            if (!food) return null;
            var prey = Create(food);
            prey.HerdId = herdId;
            // 종족 색 띠: 몸통을 한 바퀴 두른다 (몸 색을 칠할 때 같이 칠해지지 않게 따로 둔다)
            var mark = AddPart(prey.transform, PrimitiveType.Cube, new Vector3(0f, 0f, food.bodySize.z * 0.12f),
                new Vector3(food.bodySize.x + 0.08f, food.bodySize.y + 0.08f, Mathf.Max(0.14f, food.bodySize.z * 0.16f)));
            mark.name = "OwnerMark";
            prey.SetOwner(owner, home, radius, mark, markColor);
            PlaceRandom(prey);
            return prey;
        }

        /// <summary>
        /// 둥지 사이 길목의 야생 무리 한 마리를 자리(home) 둘레에 만든다. 야생 먹이 수(count)와 따로 센다.
        /// 잡히면 잠시 뒤 같은 자리 둘레에 다시 나온다.
        /// </summary>
        public Prey SpawnRoaming(FoodData food, Vector3 home, float radius, int herdId)
        {
            if (!food) return null;
            var prey = Create(food);
            prey.HerdId = herdId;
            prey.SetRoamHome(home, radius);
            PlaceRandom(prey);
            return prey;
        }

        /// <summary>떠도는 무리가 쉬게 둔 동물: 잡혀도 다시 나오지 않고, 새 비행에도 놓지 않는다 (Rehome으로 다시 쓴다)</summary>
        readonly HashSet<Prey> _held = new HashSet<Prey>();

        /// <summary>동물을 숨겨 쉬게 둔다 (다시 나올 차례였어도 나오지 않는다)</summary>
        public void Hold(Prey prey)
        {
            if (!prey) return;
            _held.Add(prey);
            if (prey.IsAvailable) prey.MarkCaught();
        }

        /// <summary>떠도는 무리를 새 자리(home) 둘레로 옮겨 놓는다</summary>
        public void Rehome(Prey prey, Vector3 home, float radius)
        {
            if (!prey) return;
            _held.Remove(prey);
            prey.SetRoamHome(home, radius);
            PlaceAtHome(prey);
        }

        /// <summary>길목 무리가 도망쳐도 벗어나지 않는 거리 (자리 반지름 배율)</summary>
        public const float RoamLeash = 3f;

        /// <summary>
        /// 씬을 만든 뒤에 추가된 먹이(GameConfig.foods에만 있는 것)를 목록 뒤에 붙인다. 씬을 다시 굽지 않아도 새 동물이 나온다
        /// </summary>
        void MergeConfigFoods()
        {
            var cfg = DragonRecipe.Care.DragonCare.Config;
            if (cfg == null || cfg.foods == null) return;
            var list = new List<FoodData>(foods ?? new FoodData[0]);
            bool added = false;
            foreach (var f in cfg.foods)
            {
                if (!f || list.Contains(f)) continue;
                list.Add(f);
                added = true;
            }
            if (added) foods = list.ToArray();
        }

        /// <summary>무리 구성원이 흩어져 있는 반경의 하한 (R-401: 한 점에 몰려 보이지 않게)</summary>
        public const float MinHerdSpread = 15f;
        /// <summary>새 무리의 첫 마리는 다른 무리 동물과 이만큼은 떨어진 자리를 먼저 찾는다 (m)</summary>
        public const float HerdGap = 38f;

        void Start()
        {
            herdSpread = Mathf.Max(herdSpread, MinHerdSpread);
            MergeConfigFoods();
            if (foods == null || foods.Length == 0) return;
            int wild = WildCount;
            while (_prey.Count < wild)
            {
                var food = PickFood();
                int size = Mathf.Max(1, Random.Range(food.herdMin, Mathf.Max(food.herdMin, food.herdMax) + 1));
                size = Mathf.Min(size, wild - _prey.Count);
                int herd = size > 1 ? _nextHerd++ : -1;
                for (int i = 0; i < size; i++)
                {
                    var prey = Create(food);
                    prey.HerdId = herd;
                    PlaceRandom(prey); // 무리의 두 번째부터는 먼저 놓인 구성원 근처에 놓인다
                }
            }
            EnsureFishPerPond();
        }

        /// <summary>연못마다 물고기가 fishPerPond 마리는 되게 모자란 만큼 더 만든다</summary>
        void EnsureFishPerPond()
        {
            var fish = FishFood();
            if (!fish) return;
            // 따로 떨어진 연못은 연못마다 fishPerPond 마리, 강은 길이·폭에 맞춰 (강 원판 수백 개마다 세 마리씩 넣지 않는다)
            var inArea = PondsInArea();
            if (inArea.Count == 0) return;
            int ponds = 0;
            var stream = new List<float>();
            foreach (int i in inArea)
            {
                var pond = Habitats.ponds[i];
                if (pond.stream) stream.Add(Mathf.Min(pond.radiusX, pond.radiusZ));
                else ponds++;
            }
            int have = 0;
            foreach (var p in _prey)
                if (!p.HasHome && HabitatRules.Resolve(p.Data) == Habitat.Water) have++;
            int add = Mathf.Max(0, ponds * fishPerPond + FishRules.StreamFish(stream) - have);
            for (int i = 0; i < add; i++) PlaceRandom(Create(fish)); // 물고기가 가장 적은 연못부터 채운다
        }

        /// <summary>연못에 사는 먹이 (야생으로 나오는 것 먼저)</summary>
        FoodData FishFood()
        {
            FoodData any = null;
            foreach (var f in foods)
            {
                if (!f || HabitatRules.Resolve(f) != Habitat.Water) continue;
                if (SpawnWeight(f) > 0f) return f;
                if (!any) any = f;
            }
            return any;
        }

        /// <summary>먹이 구역 안에 있는 연못 번호</summary>
        List<int> PondsInArea()
        {
            var list = new List<int>();
            var ponds = Habitats.ponds;
            Vector2 half = WildSize * 0.5f;
            Vector3 center = WildCenter;
            for (int i = 0; i < ponds.Count; i++)
            {
                var c = ponds[i].center;
                if (Mathf.Abs(c.x - center.x) <= half.x && Mathf.Abs(c.z - center.z) <= half.y) list.Add(i);
            }
            return list;
        }

        /// <summary>지금 물고기가 가장 적은 연못 안의 자리 (잡혀서 다시 나올 때도 빈 연못부터 채운다)</summary>
        bool TrySampleFewestPond(Prey self, out Vector3 p)
        {
            p = default;
            var inArea = PondsInArea();
            if (inArea.Count == 0) return false;
            var ponds = Habitats.ponds;
            bool river = false;
            foreach (int i in inArea)
                if (ponds[i].stream) { river = true; break; }
            if (river)
            {
                // 강: 아무 원판 몇 군데를 골라 보고, 다른 물고기와 가장 멀리 떨어진 자리에 놓는다 → 강 전체에 고르게 퍼진다
                const int Tries = 10;
                var spots = new Vector3[Tries];
                var nearest = new float[Tries];
                for (int t = 0; t < Tries; t++)
                {
                    spots[t] = HabitatMap.SampleInPond(ponds[inArea[Random.Range(0, inArea.Count)]]);
                    float best = float.MaxValue;
                    foreach (var other in _prey)
                    {
                        if (other == self || !other.IsAvailable || !other.IsFish) continue;
                        float d = (other.transform.position - spots[t]).sqrMagnitude;
                        if (d < best) best = d;
                    }
                    nearest[t] = best;
                }
                p = spots[FishRules.LoneliestIndex(nearest)];
                return true;
            }
            var counts = new int[inArea.Count];
            foreach (var other in _prey)
            {
                if (other == self || !other.IsAvailable || !other.IsFish) continue;
                for (int i = 0; i < inArea.Count; i++)
                    if (ponds[inArea[i]].Contains(other.transform.position)) { counts[i]++; break; }
            }
            p = HabitatMap.SampleInPond(ponds[inArea[FishRules.FewestIndex(counts)]]);
            return true;
        }

        public void OnCaught(Prey prey)
        {
            ScatterHerd(prey);
            prey.MarkCaught();
            StartCoroutine(RespawnLater(prey));
        }

        /// <summary>잡힌 먹이의 무리가 흩어져 달아난다</summary>
        public void ScatterHerd(Prey caught)
        {
            if (caught.HerdId < 0) return;
            Vector3 at = caught.transform.position;
            foreach (var p in _prey)
            {
                if (p == caught || !p.IsAvailable || p.HerdId != caught.HerdId) continue;
                if ((p.transform.position - at).sqrMagnitude <= scatterRadius * scatterRadius)
                    p.Scatter(at, scatterTime);
            }
        }

        /// <summary>새 비행을 시작할 때 모든 먹이를 다시 배치</summary>
        public void ResetAll()
        {
            StopAllCoroutines();
            foreach (var p in _prey) p.MarkCaught();
            // 무르익어 더 나왔던 동물은 쉬게 둔다 (새 비행은 다시 기본 수에서 시작)
            foreach (var p in _prey)
                if (!_extraSet.Contains(p) && !_held.Contains(p)) PlaceRandom(p);
            _busy.Clear();
            _extraActive = 0;
            _ripenTime = 0f;
        }

        IEnumerator RespawnLater(Prey prey)
        {
            yield return new WaitForSeconds(respawnDelay);
            if (_held.Contains(prey)) yield break;
            PlaceRandom(prey);
        }

        /// <summary>야생 동물은 야생 구역 안, 가축은 고향 구역 안</summary>
        public Vector3 ClampFor(Prey prey, Vector3 p)
        {
            if (!prey || !prey.HasHome) return ClampWild(p);
            return prey.Roams ? ClampCircle(p, prey.Home, prey.HomeRadius * RoamLeash) : ClampToArea(p);
        }

        static Vector3 ClampCircle(Vector3 p, Vector3 center, float radius)
        {
            var d = new Vector2(p.x - center.x, p.z - center.z);
            if (d.sqrMagnitude <= radius * radius) return p;
            d = d.normalized * radius;
            return new Vector3(center.x + d.x, p.y, center.z + d.y);
        }

        public Vector3 ClampWild(Vector3 p)
        {
            Vector2 half = WildSize * 0.5f;
            Vector3 c = WildCenter;
            p.x = Mathf.Clamp(p.x, c.x - half.x, c.x + half.x);
            p.z = Mathf.Clamp(p.z, c.z - half.y, c.z + half.y);
            return p;
        }

        /// <summary>고향 구역 (종족 마을·가축)</summary>
        public Vector3 ClampToArea(Vector3 p)
        {
            // 종족 마을은 고향 구역 밖 제 땅에 있다: 그 땅 안에서는 그대로 둔다
            if (DragonRecipe.Tribes.TribeLands.Contains(p)) return p;
            Vector2 half = areaSize * 0.5f;
            p.x = Mathf.Clamp(p.x, areaCenter.x - half.x, areaCenter.x + half.x);
            p.z = Mathf.Clamp(p.z, areaCenter.z - half.y, areaCenter.z + half.y);
            return p;
        }

        FoodData PickFood()
        {
            float total = 0f;
            foreach (var f in foods) total += SpawnWeight(f);
            float r = Random.value * total;
            FoodData last = null;
            foreach (var f in foods)
            {
                float w = SpawnWeight(f);
                if (w <= 0f) continue; // 가축 등 야생으로 나오지 않는 먹이 (또는 이 둥지 둘레에 살지 않는 동물)
                last = f;
                r -= w;
                if (r <= 0f) return f;
            }
            return last ? last : foods[foods.Length - 1];
        }

        Prey FindHerdmate(Prey prey)
        {
            if (prey.HerdId < 0) return null;
            foreach (var p in _prey)
                if (p != prey && p.IsAvailable && p.HerdId == prey.HerdId) return p;
            return null;
        }

        /// <summary>가축: 무리 둘레의 땅에 놓는다</summary>
        void PlaceAtHome(Prey prey)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                var off = Random.insideUnitCircle * prey.HomeRadius;
                var p = prey.Home + new Vector3(off.x, 0, off.y);
                if (!prey.Roams) p = ClampToArea(p);
                p.y = 200f;
                if (!Physics.Raycast(p, Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.95f || hit.point.y > 1f) continue;
                // 길목 무리도 가끔 희귀 개체가 섞인다
                prey.Place(hit.point, prey.Roams && Random.value < rareChance * rareScale * siteRareScale);
                return;
            }
            prey.Place(new Vector3(prey.Home.x, 0f, prey.Home.z));
        }

        void PlaceRandom(Prey prey)
        {
            if (prey.HasHome)
            {
                PlaceAtHome(prey);
                return;
            }
            bool rare = Random.value < rareChance * rareScale * siteRareScale;
            Vector2 half = WildSize * 0.5f;
            Vector3 center = WildCenter;
            Vector3 keep = KeepOutCenter;
            var mate = FindHerdmate(prey);
            // 동물마다 맞는 곳에만 놓는다 (연어 = 연못, 멧돼지 = 숲, 불꽃도마뱀 = 바위 ...)
            var habitat = HabitatRules.Resolve(prey.Data);
            var map = Habitats;
            for (int attempt = 0; attempt < 50; attempt++)
            {
                Vector3 p;
                if (mate && attempt < 20)
                {
                    var off = Random.insideUnitCircle * herdSpread;
                    p = ClampWild(mate.transform.position + new Vector3(off.x, 0, off.y));
                    p.y = 200f;
                }
                else if ((habitat == Habitat.Water && attempt < 40 && TrySampleFewestPond(prey, out p)) || map.TrySample(habitat, out p))
                {
                    // 구역 밖의 연못·나무·바위는 건너뛴다
                    if (Mathf.Abs(p.x - center.x) > half.x || Mathf.Abs(p.z - center.z) > half.y) continue;
                    p.y = 200f;
                }
                else
                {
                    p = new Vector3(
                        center.x + Random.Range(-half.x, half.x),
                        200f,
                        center.z + Random.Range(-half.y, half.y));
                }
                if (new Vector2(p.x - keep.x, p.z - keep.z).magnitude < keepOutRadius) continue;
                // 무리의 첫 마리(또는 혼자 사는 동물)는 다른 무리와 떨어진 자리부터 (구역 전체에 고르게 퍼진다, R-401)
                if (!mate && habitat != Habitat.Water && attempt < 35 && Crowded(prey, p)) continue;
                if (!Physics.Raycast(p, Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.95f || hit.point.y > 1f) continue; // 나무/바위/절벽 위는 제외
                if (!map.Fits(habitat, hit.point)) continue;
                prey.Place(hit.point, rare);
                prey.SetHabitat(hit.point, pt => map.Fits(habitat, pt), habitat == Habitat.Water,
                    habitat == Habitat.Water ? pt => DragonRecipe.Flight.WaterRules.DepthAt(map.ponds, pt) : null);
                return;
            }
            prey.MarkCaught(); // 자리를 못 찾으면 잠시 숨겨 둠
            StartCoroutine(RespawnLater(prey));
        }

        /// <summary>이 자리 HerdGap 안에 다른 무리의 야생 동물이 있는지 (같은 무리·가축·물고기는 세지 않는다)</summary>
        bool Crowded(Prey self, Vector3 p)
        {
            float g2 = HerdGap * HerdGap;
            foreach (var o in _prey)
            {
                if (o == self || !o.IsAvailable || o.IsFish || (self.HerdId >= 0 && o.HerdId == self.HerdId)) continue;
                if (o.HasHome && !o.Roams) continue;
                var q = o.transform.position;
                float dx = q.x - p.x, dz = q.z - p.z;
                if (dx * dx + dz * dz < g2) return true;
            }
            return false;
        }

        Prey Create(FoodData food)
        {
            var root = new GameObject($"Prey_{food.id}");
            root.transform.SetParent(transform, false);

            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true; // 드래곤 충돌 판정엔 걸리지 않고, 낚아채기 트리거에만 걸린다
            col.size = food.bodySize + Vector3.one * 0.4f;

            var parts = new List<Renderer>();
            var model = FaunaArt.Spawn(food.id, root.transform, food.bodySize);
            if (model) parts.Add(model);
            else if (!PreyShapes.TryBuild(food, root.transform, parts, AddPart))
            {
                parts.Add(AddPart(root.transform, PrimitiveType.Cube, Vector3.zero, food.bodySize));
                float headSize = Mathf.Min(food.bodySize.x, food.bodySize.y) * 0.7f;
                parts.Add(AddPart(root.transform, PrimitiveType.Cube,
                    new Vector3(0, food.bodySize.y * 0.35f, food.bodySize.z * 0.5f + headSize * 0.3f),
                    Vector3.one * headSize));
            }

            // 희귀 개체 표시: 머리 위에서 도는 반짝이
            var sparkle = AddPart(root.transform, PrimitiveType.Cube,
                new Vector3(0, food.bodySize.y + 0.6f, 0), Vector3.one * 0.3f).gameObject;
            sparkle.name = "RareSparkle";
            sparkle.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            var sr = sparkle.GetComponent<Renderer>();
            DragonRecipe.Core.TintCache.Apply(sr, new Color(1f, 0.95f, 0.5f));
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sparkle.SetActive(false);

            // 물고기: 등지느러미와 꼬리지느러미. 수면 바로 아래 헤엄칠 때 등지느러미가 물 위로 나온다
            if (!model && HabitatRules.Resolve(food) == Habitat.Water)
            {
                var b = food.bodySize;
                var fin = AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, b.y * 0.5f, -b.z * 0.05f),
                    new Vector3(FishRules.FinThickness, FishRules.FinSize, FishRules.FinSize));
                fin.name = "DorsalFin";
                fin.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
                parts.Add(fin);
                var tail = AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0f, -b.z * 0.5f - 0.08f),
                    new Vector3(FishRules.FinThickness, b.y * 0.9f, b.y * 0.9f));
                tail.name = "TailFin";
                tail.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
                parts.Add(tail);
            }

            var prey = root.AddComponent<Prey>();
            prey.Init(food, this, threat, parts.ToArray(), sparkle, model != null);
            _prey.Add(prey);
            return prey;
        }

        Renderer AddPart(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(type);
            DestroyImmediate(part.GetComponent<Collider>()); // 즉시 제거해야 같은 프레임의 배치 Raycast에 안 걸림
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;
            var r = part.GetComponent<Renderer>();
            if (preyMaterial) r.sharedMaterial = preyMaterial;
            return r;
        }
    }
}
