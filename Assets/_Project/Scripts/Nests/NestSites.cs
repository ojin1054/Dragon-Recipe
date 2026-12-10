using System;
using System.Collections.Generic;
using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>둥지 둘레의 환경. 땅 색·나무·바위·연못 모양과 사는 동물이 달라진다</summary>
    public enum NestBiome
    {
        /// <summary>고향 절벽 (씬 빌더가 만든 원래 맵)</summary>
        Meadow,
        /// <summary>안개 숲: 빽빽한 짙은 숲</summary>
        MistForest,
        /// <summary>거울 호수: 큰 호수 여럿, 흰 자작나무</summary>
        MirrorLake,
        /// <summary>불꽃 봉우리: 검은 바위와 용암 기둥</summary>
        EmberPeak,
        /// <summary>달빛 고원: 은빛 나무와 수정</summary>
        MoonHighland,
        /// <summary>바위굴: 산속 동굴 안에 둥지가 있다</summary>
        RockCave
    }

    /// <summary>그 둥지 둘레에 사는 동물 한 종 (먹이 id, 나오는 비율)</summary>
    [Serializable]
    public struct NestFood
    {
        public string id;
        public float weight;

        public NestFood(string id, float weight)
        {
            this.id = id;
            this.weight = weight;
        }
    }

    /// <summary>
    /// 둥지 하나. 비행 맵 어딘가의 바위산 꼭대기에 있고, 가까이 날아가면 찾는다.
    /// 찾은 둥지는 둥지 화면에서 골라 거기서 날아오를 수 있다. 멀수록(tier) 희귀하고 등급 높은 동물이 나오고 더 위험하다.
    /// </summary>
    public class NestSite
    {
        public string id;
        public string name;
        public NestBiome biome;
        /// <summary>고향에서 얼마나 먼지 (0 = 고향). 멀수록 희귀·위험</summary>
        public int tier;

        /// <summary>둥지 자리 바닥 (y = 바위산 꼭대기 높이). 고향은 씬의 둥지를 그대로 쓴다</summary>
        public Vector3 nestFloor;
        /// <summary>둥지에서 달려 나가는 방향 (deg, 0 = +z)</summary>
        public float yaw;

        /// <summary>동물이 사는 구역의 가운데 (y = 0). 고향은 씬의 먹이 구역을 그대로 쓴다</summary>
        public Vector3 areaCenter;
        public Vector2 areaSize = new Vector2(320f, 320f);

        /// <summary>사는 동물. 비어 있으면(고향) 먹이 에셋의 기본 비율</summary>
        public NestFood[] foods = Array.Empty<NestFood>();
        /// <summary>야생 동물 수 (업그레이드 배율 전)</summary>
        public int preyCount = WildPrey;
        /// <summary>고른 둥지 구역의 기본 야생 동물 수 (R-401에서 30 → 42)</summary>
        public const int WildPrey = 42;
        /// <summary>희귀 동물이 나올 확률 배율</summary>
        public float rareScale = 1f;

        /// <summary>그리핀 수 (중간 둥지부터)</summary>
        public int griffins;
        /// <summary>사냥꾼 무리 수 (종족 마을이 없는 먼 둥지를 지킨다)</summary>
        public int hunterGroups;
        /// <summary>화살·그리핀이 주는 피해 배율</summary>
        public float damageScale = 1f;
        /// <summary>그리핀이 쫓아오고 덤벼드는 속도 배율</summary>
        public float griffinSpeedScale = 1f;

        /// <summary>둥지에서 이 거리 안으로 날아오면 찾은 것 (수평 거리)</summary>
        public float discoverRadius = 70f;
        /// <summary>이 높이보다 낮게 날아야 찾은 것으로 친다 (m). 0이면 높이는 따지지 않는다. 동굴 둥지는 굴 안으로 들어가야 한다</summary>
        public float discoverCeiling;
        /// <summary>
        /// 곁가지 둥지: 고향에서 달빛 고원까지 이어지는 큰 길(멀기 순서·길목·협곡·폭풍·랜드마크·성장 관문)에 들지 않는,
        /// 따로 찾아가는 숨은 둥지 (동굴 둥지 등)
        /// </summary>
        public bool side;

        // ───── 성장 관문: 이 둥지 둘레 동물을 잡아 와야 다음 단계로 자란다 ─────

        /// <summary>이 둥지 둘레에서 사냥해야 넘을 수 있는 성장 단계 (null = 관문 아님)</summary>
        public GrowthStage? growthGate;
        /// <summary>관문을 넘는 데 필요한 사냥 수 (추락으로 떨어뜨린 것은 빼고)</summary>
        public int growthHunts = NestCatalog.GrowthHunts;

        // ───── 폭풍 장벽: 구역을 둘러싼 바람 띠. 바깥으로 밀어내는 맞바람이 드래곤 성장 단계의 최고 속도를 가른다 ─────

        /// <summary>폭풍 띠 안쪽 반지름 (구역 가운데부터, 둥지 바위산을 감싸는 크기)</summary>
        public float stormInner = NestCatalog.StormInner;
        /// <summary>폭풍 띠 두께 (m). 0이면 장벽 없음 (고향)</summary>
        public float stormWidth;
        /// <summary>띠 한가운데의 맞바람 (m/s, 바깥쪽으로). 이보다 빨리 날아야 뚫는다</summary>
        public float stormWind;
        /// <summary>띠 한가운데의 내리바람 (m/s)</summary>
        public float stormDown;
        /// <summary>난기류가 몸을 흔드는 간격 (s)</summary>
        public float stormJoltInterval = 2f;
        /// <summary>난기류 한 번에 받는 피해 (먼 둥지의 번개 폭풍)</summary>
        public float stormJoltDamage;

        public bool HasStorm => stormWidth > 0f && stormWind > 0f;
        public float StormOuter => stormInner + stormWidth;

        /// <summary>구역 가운데에서 이 지점까지의 수평 거리</summary>
        public float FlatDistanceToArea(Vector3 p)
        {
            float dx = p.x - areaCenter.x, dz = p.z - areaCenter.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// 폭풍 세기 0~1: 띠 가장자리에서 0, 한가운데에서만 1인 봉우리 모양.
        /// 넓은 구간이 다 최대 세기면 맞바람보다 조금 빠른 드래곤이 띠 안에 너무 오래 갇혀 난기류에 지쳐 쓰러진다.
        /// </summary>
        public float StormStrength(Vector3 p)
        {
            if (!HasStorm) return 0f;
            float u = (FlatDistanceToArea(p) - stormInner) / stormWidth;
            if (u <= 0f || u >= 1f) return 0f;
            float edge = Mathf.Min(u, 1f - u) / 0.5f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge));
        }

        /// <summary>이 지점의 바람 (m/s). 구역 바깥쪽으로 밀어내고 아래로 누른다</summary>
        public Vector3 WindAt(Vector3 p)
        {
            float k = StormStrength(p);
            if (k <= 0f) return Vector3.zero;
            var outward = new Vector3(p.x - areaCenter.x, 0f, p.z - areaCenter.z);
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.forward;
            return outward * (stormWind * k) + Vector3.down * (stormDown * k);
        }

        public bool IsHome => tier == 0;

        /// <summary>달려 나가는 방향 (수평 단위 벡터)</summary>
        public Vector3 Forward
        {
            get
            {
                float r = yaw * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
            }
        }

        /// <summary>둥지 자리에서 이 지점까지의 수평 거리</summary>
        public float FlatDistance(Vector3 p)
        {
            float dx = p.x - nestFloor.x, dz = p.z - nestFloor.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>이 먹이가 이 둥지 둘레에 나오는 비율 (목록에 없으면 0). 고향은 null = 기본 비율</summary>
        public float? WeightOf(string foodId)
        {
            if (foods == null || foods.Length == 0) return null;
            foreach (var f in foods)
                if (f.id == foodId) return f.weight;
            return 0f;
        }
    }

    /// <summary>둥지 목록. 수치는 여기서 고친다</summary>
    public static class NestCatalog
    {
        public const string HomeId = "home";

        /// <summary>둥지 바위산에서 동물 구역 가운데까지 (구역 뒤쪽 끝 너머에 둥지가 선다)</summary>
        public const float NestToArea = 190f;
        /// <summary>폭풍 띠 안쪽 반지름: 동물 구역(반 변 160)과 바위산(가운데에서 190)을 모두 감싼다</summary>
        public const float StormInner = 300f;
        /// <summary>
        /// 성장 관문 둥지에서 잡아 와야 하는 동물 수. 0이면 관문 없이 경험치만으로 자란다 (R-259: 사냥 조건 없앰).
        /// 다시 켜려면 3 같은 양수로 바꾼다 (HUD 관문 동그라미·경험치 상한이 함께 살아난다)
        /// </summary>
        public const int GrowthHunts = 0;

        static List<NestSite> _all;
        public static IReadOnlyList<NestSite> All => _all ??= Build();

        public static NestSite Home => All[0];

        static List<NestSite> _main;
        /// <summary>큰 길의 둥지들 (고향 → … → 달빛 고원). 곁가지 둥지는 빠진다</summary>
        public static IReadOnlyList<NestSite> Main
        {
            get
            {
                if (_main != null) return _main;
                _main = new List<NestSite>();
                foreach (var s in All)
                    if (!s.side) _main.Add(s);
                return _main;
            }
        }

        public const string CaveId = "deep_cave";
        /// <summary>둥지와 둥지 사이는 적어도 이만큼 떨어져 있다 (m, 둥지 자리끼리). 한 번에 여러 둥지를 훑지 못하게</summary>
        public const float MinNestGap = 1500f;

        public static NestSite Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var s in All)
                if (s.id == id) return s;
            return null;
        }

        static List<NestSite> Build() => new List<NestSite>
        {
            new NestSite
            {
                id = HomeId, name = "고향 절벽", biome = NestBiome.Meadow, tier = 0,
                // 씬 빌더의 둥지 자리 (절벽 높이 24, 절벽 끝 z 6 - 도움닫기 28)
                nestFloor = new Vector3(0f, 24f, -22f), yaw = 0f,
                areaCenter = new Vector3(0f, 0f, 200f), areaSize = new Vector2(300f, 340f),
                // 고향: 그리핀 없음. 사냥꾼 대신 종족 마을의 병사가 지킨다
                griffins = 0, hunterGroups = 0
            },
            // 둥지는 고향에서 북쪽으로 지그재그로 이어진다. 둥지 사이가 1.4~1.6km라 한 번에 다 가기 어렵고,
            // 찾은 둥지에서 다시 출발해 다음 둥지로 간다.
            // 폭풍 맞바람: 해츨링 최고 속도 25 · 유체 45 · 성체 75 사이에 놓아 성장해야 뚫리게 한다.
            //   안개 숲 16 → 해츨링도 간신히 / 거울 호수 34 → 유체부터 / 불꽃 봉우리 52 → 성체부터 / 달빛 고원 64 → 성체 + 속도 업그레이드
            Remote("mist_forest", "안개 숲", NestBiome.MistForest, 1, new Vector3(-900f, 0f, 1500f), 30f,
                new[] { F("rabbit", 2.5f), F("deer", 2f), F("boar", 2f), F("wolf", 1f), F("goblin", 1.5f), F("slime", 1.5f), F("shade_boar", 1.5f), F("lumen_hare", 1f) },
                rare: 1.3f, griffins: 0, hunters: 1, damage: 1.1f, griffinSpeed: 1f,
                storm: new Storm(width: 120f, wind: 16f, down: 1f, jolt: 2.5f, joltDamage: 0f), gate: GrowthStage.Juvenile),
            // 중간 둥지부터 그리핀이 산다
            Remote("mirror_lake", "거울 호수", NestBiome.MirrorLake, 2, new Vector3(700f, 0f, 3100f), 34f,
                new[] { F("salmon", 2.5f), F("lizardman", 3f), F("crab", 1.5f), F("deer", 1.5f), F("boar", 1f), F("rock_tortoise", 1.5f) },
                rare: 1.6f, griffins: 2, hunters: 1, damage: 1.2f, griffinSpeed: 1f,
                storm: new Storm(width: 180f, wind: 34f, down: 3f, jolt: 1.8f, joltDamage: 0f), gate: GrowthStage.Adult),
            Remote("ember_peak", "불꽃 봉우리", NestBiome.EmberPeak, 3, new Vector3(-900f, 0f, 4800f), 40f,
                new[] { F("ember_lizard", 2f), F("fire_goat", 3f), F("wolf", 2f), F("boar", 1.5f), F("goblin", 1f), F("cinder_fox", 2.5f), F("rock_tortoise", 1.5f) },
                rare: 2f, griffins: 4, hunters: 2, damage: 1.35f, griffinSpeed: 1.05f,
                storm: new Storm(width: 240f, wind: 52f, down: 4.5f, jolt: 1.4f, joltDamage: 3f)),
            // 가장 먼 둥지: 다른 데서는 못 보는 달사슴과 야생 들소
            Remote("moon_highland", "달빛 고원", NestBiome.MoonHighland, 4, new Vector3(500f, 0f, 6700f), 46f,
                new[] { F("moon_deer", 2.5f), F("bison", 2f), F("wolf", 2f), F("deer", 1.5f), F("fire_goat", 1f), F("sun_stag", 2.5f), F("lumen_hare", 2f) },
                rare: 2.6f, griffins: 6, hunters: 3, damage: 1.5f, griffinSpeed: 1.1f,
                storm: new Storm(width: 300f, wind: 64f, down: 6f, jolt: 1.1f, joltDamage: 5f)),
            // 곁가지: 고향 서쪽 멀리 바위산 속 동굴. 폭풍은 없지만 굴 입구를 찾아 안으로 날아 들어가야 찍힌다.
            // 둥지는 굴 안 바위 턱 위에 있고, 굴 입구는 고향 반대쪽을 본다 (고향에서 오면 산을 돌아가야 보인다)
            Cave(CaveId, "바위굴", new Vector3(-2500f, 0f, -350f), 16f,
                new[] { F("rabbit", 2f), F("boar", 2f), F("wolf", 1.5f), F("goblin", 2f), F("rock_tortoise", 2.5f), F("shade_boar", 2f) }),
        };

        static NestSite Cave(string id, string name, Vector3 area, float height, NestFood[] foods)
        {
            var site = Remote(id, name, NestBiome.RockCave, 1, area, height, foods,
                rare: 1.5f, griffins: 0, hunters: 1, damage: 1.1f, griffinSpeed: 1f, storm: new Storm(0f, 0f, 0f, 2f, 0f));
            site.side = true;
            // 둥지는 긴 굴의 맨 안쪽 방에 있다: 사냥 구역(굴 입구 앞 들판)에서 굴 길이만큼 물러난 자리
            var back = site.Forward * -(NestCave.MouthZ + 170f);
            site.nestFloor = new Vector3(area.x + back.x, height, area.z + back.z);
            site.discoverRadius = 46f;
            site.discoverCeiling = NestCave.ChamberHeight - 20f;
            return site;
        }

        /// <summary>폭풍 장벽 수치 묶음</summary>
        readonly struct Storm
        {
            public readonly float width, wind, down, jolt, joltDamage;

            public Storm(float width, float wind, float down, float jolt, float joltDamage)
            {
                this.width = width;
                this.wind = wind;
                this.down = down;
                this.jolt = jolt;
                this.joltDamage = joltDamage;
            }
        }

        static NestFood F(string id, float w) => new NestFood(id, w);

        /// <summary>
        /// 먼 둥지: 동물 구역 가운데(area)를 정하면, 고향에서 그쪽을 바라보는 방향으로 구역 뒤쪽에 바위산(높이 height)이 선다.
        /// 둥지에서 달려 나가면 구역 쪽으로 뛰어내린다
        /// </summary>
        static NestSite Remote(string id, string name, NestBiome biome, int tier, Vector3 area, float height, NestFood[] foods,
            float rare, int griffins, int hunters, float damage, float griffinSpeed, Storm storm, GrowthStage? gate = null)
        {
            float yaw = Mathf.Atan2(area.x, area.z) * Mathf.Rad2Deg;
            var site = new NestSite
            {
                id = id, name = name, biome = biome, tier = tier, yaw = yaw,
                areaCenter = new Vector3(area.x, 0f, area.z), foods = foods, rareScale = rare,
                griffins = griffins, hunterGroups = hunters, damageScale = damage, griffinSpeedScale = griffinSpeed,
                stormWidth = storm.width, stormWind = storm.wind, stormDown = storm.down,
                stormJoltInterval = storm.jolt, stormJoltDamage = storm.joltDamage,
                growthGate = gate
            };
            var back = site.Forward * -NestToArea;
            site.nestFloor = new Vector3(area.x + back.x, height, area.z + back.z);
            return site;
        }
    }

    /// <summary>찾은 둥지와 지금 고른 둥지 (DragonState에 저장. 새 알을 부화시켜도 이어진다)</summary>
    [Serializable]
    public class NestState
    {
        /// <summary>찾은 둥지 id (고향은 처음부터 있는 것으로 친다)</summary>
        public List<string> discovered = new List<string>();
        /// <summary>날아오를 둥지 id. 비어 있거나 모르는 둥지면 고향</summary>
        public string current = NestCatalog.HomeId;
        /// <summary>지금 드래곤이 둥지 둘레마다 잡아 온 수 (성장 관문). 새 알을 부화시키면 비운다</summary>
        public List<NestHunt> hunts = new List<NestHunt>();
    }

    /// <summary>한 둥지 둘레에서 잡아 온 동물 수</summary>
    [Serializable]
    public class NestHunt
    {
        public string id;
        public int count;
    }

    /// <summary>둥지 규칙 (순수 함수 → 테스트 가능)</summary>
    public static class NestLogic
    {
        public static bool IsDiscovered(NestState s, string id)
        {
            if (id == NestCatalog.HomeId) return true;
            return s?.discovered != null && s.discovered.Contains(id);
        }

        /// <summary>둥지를 찾았다고 적는다. 처음 찾은 것이면 true</summary>
        public static bool Discover(NestState s, string id)
        {
            if (s == null || NestCatalog.Find(id) == null || IsDiscovered(s, id)) return false;
            s.discovered ??= new List<string>();
            s.discovered.Add(id);
            return true;
        }

        /// <summary>찾은 둥지만 고를 수 있다. 고르면 true</summary>
        public static bool Select(NestState s, string id)
        {
            if (s == null || NestCatalog.Find(id) == null || !IsDiscovered(s, id)) return false;
            s.current = id;
            return true;
        }

        /// <summary>날아오를 둥지 (모르는 값이면 고향)</summary>
        public static NestSite Current(NestState s)
        {
            var site = s != null ? NestCatalog.Find(s.current) : null;
            return site != null && IsDiscovered(s, site.id) ? site : NestCatalog.Home;
        }

        /// <summary>
        /// 이 자리에서 새로 찾은 둥지 (없으면 null). 아직 못 찾은 둥지 가운데
        /// 바람길(폭풍 장벽)이 있는 둥지는 장벽을 뚫고 안쪽(구역 가운데에서 stormInner 안)에 들어선 순간 — 그때 바람길이 걷힌다 (R-363),
        /// 바람길이 없는 둥지는 둥지에서 수평 거리 discoverRadius 안인 것
        /// </summary>
        public static NestSite FindNear(NestState s, Vector3 dragon, IReadOnlyList<NestSite> all = null)
        {
            foreach (var site in all ?? NestCatalog.All)
            {
                if (IsDiscovered(s, site.id)) continue;
                // 동굴 둥지: 산 위를 지나가는 것으로는 안 되고 굴 안(천장 아래)까지 들어와야 한다
                if (site.discoverCeiling > 0f && dragon.y > site.discoverCeiling) continue;
                if (site.HasStorm ? site.FlatDistanceToArea(dragon) <= site.stormInner : site.FlatDistance(dragon) <= site.discoverRadius) return site;
            }
            return null;
        }

        /// <summary>이 자리의 폭풍 바람 (모든 둥지의 장벽을 더한 것)</summary>
        /// <summary>찾아서 등록한 둥지는 폭풍이 걷힌다 (한 번 뚫으면 다음부터는 바람 없이 드나든다). 고향은 원래 폭풍이 없다</summary>
        public static bool StormActive(NestState s, NestSite site)
            => site != null && site.HasStorm && !IsDiscovered(s, site.id);

        /// <summary>아직 못 찾은 둥지의 폭풍만 더한 바람</summary>
        public static Vector3 WindAt(NestState s, Vector3 p, IReadOnlyList<NestSite> all = null)
        {
            var w = Vector3.zero;
            foreach (var site in all ?? NestCatalog.All)
                if (StormActive(s, site)) w += site.WindAt(p);
            return w;
        }

        /// <summary>아직 못 찾은 둥지의 폭풍 가운데 이 자리에서 가장 센 것</summary>
        public static NestSite StormAt(NestState s, Vector3 p, out float strength, IReadOnlyList<NestSite> all = null)
        {
            NestSite best = null;
            strength = 0f;
            foreach (var site in all ?? NestCatalog.All)
            {
                if (!StormActive(s, site)) continue;
                float k = site.StormStrength(p);
                if (k > strength)
                {
                    strength = k;
                    best = site;
                }
            }
            return best;
        }

        public static Vector3 WindAt(Vector3 p, IReadOnlyList<NestSite> all = null)
        {
            var w = Vector3.zero;
            foreach (var site in all ?? NestCatalog.All) w += site.WindAt(p);
            return w;
        }

        /// <summary>이 자리에서 가장 센 폭풍 장벽 (없으면 null)과 그 세기 0~1</summary>
        public static NestSite StormAt(Vector3 p, out float strength, IReadOnlyList<NestSite> all = null)
        {
            NestSite best = null;
            strength = 0f;
            foreach (var site in all ?? NestCatalog.All)
            {
                float k = site.StormStrength(p);
                if (k > strength)
                {
                    strength = k;
                    best = site;
                }
            }
            return best;
        }

        // ───────── 성장 관문 ─────────

        /// <summary>이 자리가 속한 둥지 구역 (폭풍 띠 안쪽). 어느 구역도 아니면 null</summary>
        public static NestSite SiteAt(Vector3 p, IReadOnlyList<NestSite> all = null)
        {
            foreach (var site in all ?? NestCatalog.All)
                if (site.FlatDistanceToArea(p) <= site.stormInner) return site;
            return null;
        }

        public static int HuntCount(NestState s, string id)
        {
            if (s?.hunts == null) return 0;
            foreach (var h in s.hunts)
                if (h != null && h.id == id) return h.count;
            return 0;
        }

        /// <summary>이 둥지 둘레에서 잡아 온 것을 센다</summary>
        public static void RecordHunt(NestState s, string id, int n = 1)
        {
            if (s == null || n <= 0 || NestCatalog.Find(id) == null) return;
            s.hunts ??= new List<NestHunt>();
            foreach (var h in s.hunts)
                if (h != null && h.id == id)
                {
                    h.count += n;
                    return;
                }
            s.hunts.Add(new NestHunt { id = id, count = n });
        }

        /// <summary>이 단계로 자라려면 사냥해야 하는 둥지 (없으면 null)</summary>
        public static NestSite GateFor(GrowthStage stage, IReadOnlyList<NestSite> all = null)
        {
            foreach (var site in all ?? NestCatalog.All)
                if (site.growthGate == stage) return site;
            return null;
        }

        /// <summary>관문 사냥 진행도 0~1 (관문이 없으면 1)</summary>
        public static float GateProgress(NestState s, GrowthStage stage, IReadOnlyList<NestSite> all = null)
        {
            var gate = GateFor(stage, all);
            if (gate == null || gate.growthHunts <= 0) return 1f;
            return Mathf.Clamp01(HuntCount(s, gate.id) / (float)gate.growthHunts);
        }

        /// <summary>이 단계로 자랄 수 있는지 (관문 둥지에서 충분히 잡아 왔는지)</summary>
        public static bool CanGrowTo(NestState s, GrowthStage stage, IReadOnlyList<NestSite> all = null)
            => GateProgress(s, stage, all) >= 1f;

        public static int DiscoveredCount(NestState s)
        {
            int n = 0;
            foreach (var site in NestCatalog.All)
                if (IsDiscovered(s, site.id)) n++;
            return n;
        }
    }
}
