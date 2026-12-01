using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Food
{
    /// <summary>먹이가 사는 곳. 스폰 자리와 돌아다니는 범위를 정한다</summary>
    public enum Habitat
    {
        /// <summary>먹이 id로 정한다 (HabitatRules의 표). 표에 없으면 물고기 = 물, 나머지 = 아무 데나</summary>
        Auto,
        /// <summary>물만 아니면 어디든</summary>
        Anywhere,
        /// <summary>나무·바위에서 떨어진 탁 트인 풀밭</summary>
        Meadow,
        /// <summary>나무 근처</summary>
        Forest,
        /// <summary>연못 안. 물 밖으로 나가지 않는다</summary>
        Water,
        /// <summary>연못 둘레 물가</summary>
        Shore,
        /// <summary>바위 근처</summary>
        Rocky
    }

    /// <summary>타원 연못 하나</summary>
    public struct PondArea
    {
        public Vector3 center;
        public float radiusX;
        public float radiusZ;
        /// <summary>강을 이루는 원판 (웅덩이·물길). 수면·바닥을 원판마다 따로 만들지 않고 강 전체를 한 장으로 만든다</summary>
        public bool stream;
        /// <summary>가운데 깊이 (m). 0이면 기본 연못 깊이. 강은 넓은 웅덩이일수록 깊고 좁은 물길은 얕다</summary>
        public float depth;
        /// <summary>
        /// 물가가 들쭉날쭉한 폭 (m). 0이면 매끈한 타원. 자리마다 노이즈만큼 반지름이 늘었다 줄었다 해서
        /// 원을 겹친 티가 나지 않는 자연스러운 물가가 된다. 그리는 물과 물 판정이 같은 값을 쓴다.
        /// </summary>
        public float wobble;

        /// <summary>
        /// 이웃한 원과 부드럽게 이어지는 폭 (m). 0이면 원 그대로. 원과 원이 만나는 오목한 모서리를 이 폭쯤으로 둥글게 메운다
        /// (<see cref="DragonRecipe.Flight.WaterField"/>).
        /// </summary>
        public float blend;

        /// <summary>강 물가가 흔들리는 폭 (m)</summary>
        public const float RiverWobble = 3f;
        /// <summary>강 원판끼리 둥글게 이어지는 폭 (m)</summary>
        public const float RiverBlend = 3.5f;
        /// <summary>바다 원판끼리 둥글게 이어지는 폭 (m)</summary>
        public const float SeaBlend = 16f;
        /// <summary>바다 해안선이 흔들리는 폭 (m)</summary>
        public const float SeaWobble = 34f;

        static float Hash(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(z * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / (float)0xffffff;
            }
        }

        static float ValueNoise(float x, float z)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx);
            fz = fz * fz * (3f - 2f * fz);
            float a = Mathf.Lerp(Hash(xi, zi), Hash(xi + 1, zi), fx);
            float b = Mathf.Lerp(Hash(xi, zi + 1), Hash(xi + 1, zi + 1), fx);
            return Mathf.Lerp(a, b, fz) * 2f - 1f;
        }

        /// <summary>
        /// 이 자리의 물가 흔들림 (-1 ~ 1). 큰 굴곡 위에 잔굴곡을 얹는다. 굴곡 길이는 흔들리는 폭에 비례한다
        /// (강은 20 m쯤마다, 바다는 170 m쯤마다 들고 난다).
        /// </summary>
        public static float Noise(float x, float z, float wobble)
        {
            if (wobble <= 0f) return 0f;
            // 굴곡이 물가 메시의 칸(2 m)보다 한참 길어야 계단처럼 각지지 않는다: 가장 짧은 굴곡도 17 m 이상
            float len = Mathf.Max(40f, wobble * 8f);
            float n = ValueNoise(x / len, z / len) * 0.6f + ValueNoise(x / len * 2.3f + 31.4f, z / len * 2.3f + 12.9f) * 0.4f;
            if (len < 90f) return n;
            // 넓은 물(바다)은 잔굴곡을 한 겹 더
            return n * 0.85f + ValueNoise(x / len * 5.1f + 7.7f, z / len * 5.1f + 54.2f) * 0.15f;
        }

        /// <summary>
        /// 연못 가운데로부터의 거리² (0 = 가운데, 1 = 물가). grow = 반지름에 더하는 여유 (m),
        /// noise = 이 자리의 <see cref="Noise"/> 값 (여러 연못을 한꺼번에 잴 때 한 번만 구해 넘긴다)
        /// </summary>
        public float Dist2(float x, float z, float grow, float noise)
        {
            float push = wobble * noise;
            float rx = Mathf.Max(radiusX * 0.5f, radiusX + push) + grow, rz = Mathf.Max(radiusZ * 0.5f, radiusZ + push) + grow;
            float dx = (x - center.x) / Mathf.Max(0.01f, rx), dz = (z - center.z) / Mathf.Max(0.01f, rz);
            return dx * dx + dz * dz;
        }

        public float Dist2(Vector3 p, float grow = 0f) => Dist2(p.x, p.z, grow, Noise(p.x, p.z, wobble));

        /// <summary>연못 안인지. scale 1 = 물 가장자리, 1.5 = 반지름을 1.5배로 넓힌 범위</summary>
        public bool Contains(Vector3 p, float scale = 1f)
        {
            if (wobble > 0f) return Dist2(p) <= scale * scale;
            float rx = Mathf.Max(0.01f, radiusX * scale);
            float rz = Mathf.Max(0.01f, radiusZ * scale);
            float dx = (p.x - center.x) / rx;
            float dz = (p.z - center.z) / rz;
            return dx * dx + dz * dz <= 1f;
        }
    }

    public struct RockSpot
    {
        public Vector3 position;
        public float radius;
    }

    /// <summary>씬의 지형지물 (연못·나무·바위) 위치. 먹이를 서식지에 맞게 놓을 때 쓴다</summary>
    public class HabitatMap
    {
        public readonly List<PondArea> ponds = new List<PondArea>();
        /// <summary>용암 웅덩이·용암 강 (물이 아니다: 물고기·헤엄치는 동물·물속 풍경에는 쓰지 않는다)</summary>
        public readonly List<PondArea> lavas = new List<PondArea>();
        /// <summary>용암 판정 원판 이름 앞부분 (스케일 = 지름, y 스케일 = 깊이)</summary>
        public const string LavaPrefix = "Lava_";
        public readonly List<Vector3> trees = new List<Vector3>();
        public readonly List<RockSpot> rocks = new List<RockSpot>();

        /// <summary>물 가장자리 바깥으로 이 배율까지가 물가</summary>
        public const float ShoreScale = 1.45f;
        public const float ForestRadius = 9f;
        public const float RockReach = 7f;
        public const float MeadowTreeGap = 8f;
        public const float MeadowRockGap = 4f;

        /// <summary>씬에서 이름으로 지형지물을 모은다 (씬 빌더가 붙인 이름: Pond*, Tree_*, Rock_*, Spire_*)</summary>
        /// <summary>찾기 전에 부른다: 먼 둥지 구역(NestWorld)의 나무·바위·연못을 먼저 세워 두게</summary>
        public static System.Action BeforeScan;

        public static HabitatMap Scan()
        {
            BeforeScan?.Invoke();
            var map = new HabitatMap();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string n = t.name;
                bool lava = n.StartsWith(LavaPrefix);
                if (n.StartsWith("Pond") || lava)
                {
                    var s = t.lossyScale; // 원기둥 프리미티브: 지름 = 스케일
                    bool stream = n.Contains("River");
                    // 강 원판은 스케일 y에 깊이를 담아 둔다 (그리지 않는 빈 오브젝트)
                    (lava ? map.lavas : map.ponds).Add(new PondArea
                    {
                        center = t.position, radiusX = s.x * 0.5f, radiusZ = s.z * 0.5f, stream = stream, depth = stream ? s.y : 0f,
                        wobble = !stream ? 0f : n.Contains("_sea_") ? PondArea.SeaWobble : PondArea.RiverWobble,
                        blend = !stream ? 0f : n.Contains("_sea_") ? PondArea.SeaBlend : PondArea.RiverBlend
                    });
                }
                else if (n.StartsWith("Tree_")) map.trees.Add(t.position);
                else if (n.StartsWith("Rock_") || n.StartsWith("Spire_"))
                {
                    var s = t.lossyScale;
                    map.rocks.Add(new RockSpot { position = t.position, radius = Mathf.Max(s.x, s.z) * 0.6f });
                }
            }
            return map;
        }

        public bool InPond(Vector3 p, float scale = 1f)
        {
            foreach (var pond in ponds)
                if (pond.Contains(p, scale)) return true;
            return false;
        }

        public bool InLava(Vector3 p, float scale = 1f)
        {
            foreach (var lava in lavas)
                if (lava.Contains(p, scale)) return true;
            return false;
        }

        bool NearTree(Vector3 p, float dist)
        {
            float d2 = dist * dist;
            foreach (var t in trees)
            {
                float dx = t.x - p.x, dz = t.z - p.z;
                if (dx * dx + dz * dz <= d2) return true;
            }
            return false;
        }

        bool NearRock(Vector3 p, float extra)
        {
            foreach (var r in rocks)
            {
                float dx = r.position.x - p.x, dz = r.position.z - p.z;
                float reach = r.radius + extra;
                if (dx * dx + dz * dz <= reach * reach) return true;
            }
            return false;
        }

        /// <summary>
        /// 이 자리가 서식지에 맞는지. 그 서식지에 필요한 지형지물이 씬에 하나도 없으면 맞는 것으로 친다
        /// (연못 없는 씬에서 물고기가 아예 안 나오는 일 방지).
        /// </summary>
        public bool Fits(Habitat h, Vector3 p)
        {
            if (InLava(p, 1.15f)) return false; // 용암 웅덩이·용암 강과 그 가장자리엔 아무도 살지 않는다
            switch (h)
            {
                case Habitat.Water:
                    return ponds.Count == 0 || InPond(p, 0.92f);
                case Habitat.Shore:
                    return ponds.Count == 0 || (!InPond(p, 1.02f) && InPond(p, ShoreScale));
                case Habitat.Forest:
                    return !InPond(p, 1.02f) && (trees.Count == 0 || NearTree(p, ForestRadius));
                case Habitat.Rocky:
                    return !InPond(p, 1.02f) && (rocks.Count == 0 || NearRock(p, RockReach));
                case Habitat.Meadow:
                    return !InPond(p, 1.1f) && !NearTree(p, MeadowTreeGap) && !NearRock(p, MeadowRockGap);
                default:
                    return !InPond(p, 1.02f);
            }
        }

        /// <summary>이 연못 물 안의 자리 하나 (가장자리에서 조금 떨어진 곳)</summary>
        public static Vector3 SampleInPond(PondArea pond)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float r = Mathf.Sqrt(Random.value) * 0.85f;
            return pond.center + new Vector3(Mathf.Cos(angle) * pond.radiusX * r, 0f, Mathf.Sin(angle) * pond.radiusZ * r);
        }

        /// <summary>서식지 안의 후보 자리 하나 (높이는 안 정함). 지형지물이 없어 못 고르면 false → 구역 아무 데나 고른다</summary>
        public bool TrySample(Habitat h, out Vector3 p)
        {
            p = default;
            float angle = Random.Range(0f, Mathf.PI * 2f);
            var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            switch (h)
            {
                case Habitat.Water:
                case Habitat.Shore:
                {
                    if (ponds.Count == 0) return false;
                    var pond = ponds[Random.Range(0, ponds.Count)];
                    if (h == Habitat.Water)
                    {
                        p = SampleInPond(pond);
                        return true;
                    }
                    float r = Random.Range(1.08f, ShoreScale - 0.05f);
                    p = pond.center + new Vector3(dir.x * pond.radiusX * r, 0f, dir.z * pond.radiusZ * r);
                    return true;
                }
                case Habitat.Forest:
                    if (trees.Count == 0) return false;
                    p = trees[Random.Range(0, trees.Count)] + dir * Random.Range(2f, ForestRadius - 1f);
                    return true;
                case Habitat.Rocky:
                {
                    if (rocks.Count == 0) return false;
                    var rock = rocks[Random.Range(0, rocks.Count)];
                    p = rock.position + dir * (rock.radius + Random.Range(1f, RockReach - 1f));
                    return true;
                }
                default:
                    return false;
            }
        }
    }

    public static class HabitatRules
    {
        /// <summary>먹이별 기본 서식지 (FoodData.habitat이 Auto일 때)</summary>
        public static Habitat Resolve(FoodData f)
        {
            if (!f) return Habitat.Anywhere;
            return f.habitat != Habitat.Auto ? f.habitat : DefaultFor(f.id, f.trait);
        }

        public static Habitat DefaultFor(string id, FoodTrait trait)
        {
            switch (id)
            {
                case "sheep":
                case "rabbit":
                case "golden_melon":
                case "cow":
                case "bison":
                case "wolf":
                case "lumen_hare":
                    return Habitat.Meadow;
                case "boar":
                case "deer":
                case "moon_deer":
                case "mushroom":
                case "slime":
                case "sun_stag":
                case "shade_boar":
                    return Habitat.Forest;
                case "salmon":
                    return Habitat.Water;
                case "crab":
                case "lizardman":
                    return Habitat.Shore;
                case "ember_lizard":
                case "fire_goat":
                case "goblin":
                case "rock_tortoise":
                case "cinder_fox":
                    return Habitat.Rocky;
                default:
                    return trait == FoodTrait.Water ? Habitat.Water : Habitat.Anywhere;
            }
        }
    }
}
