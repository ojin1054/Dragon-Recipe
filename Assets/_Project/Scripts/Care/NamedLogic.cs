using System;
using System.Collections.Generic;
using DragonRecipe.Farm;
using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Care
{
    /// <summary>둥지마다 하나씩 사는 네임드 몬스터 한 종 (R-346)</summary>
    public class NamedSpecies
    {
        /// <summary>펫 종 id로도 쓴다 (named_ 로 시작)</summary>
        public string id;
        /// <summary>사는 둥지 구역 id</summary>
        public string nestId;
        /// <summary>문서용 이름 (화면에는 글자를 띄우지 않는다)</summary>
        public string name;
        /// <summary>펫이 되었을 때 하는 일</summary>
        public PetKind kind;
        /// <summary>버프형(Utility·Cargo)이 올려 주는 비행 수치</summary>
        public BuffStat stat;
        /// <summary>개체 수치 범위: 1등급 최저 ~ 5등급 최고</summary>
        public float min, max;
        /// <summary>낚아채 들고 가는 데 드는 힘 (드래곤 힘이 지금 든 것 + 이만큼 이상이어야 한다)</summary>
        public float weight;
        /// <summary>기절시키는 데 드는 체력</summary>
        public float health;
        /// <summary>야생 모습 배율 (1 = 몸길이 2m쯤)</summary>
        public float size;
        /// <summary>날아들어 물 때의 피해</summary>
        public float bite;
        public Color color;
        /// <summary>강함 단계 (1~5, R-349): 먼 구역일수록 높다. 빠르기·탄·연사가 함께 오른다</summary>
        public int stage = 1;
        /// <summary>하늘에서 싸우는가 (false = 땅을 달리며 탄을 쏘고 뛰어올라 문다)</summary>
        public bool flyer = true;

        // ── 둥지별 레벨 디자인 (R-353): 그 둥지에 오는 드래곤의 최고 속도에 맞춘 빠르기 ──
        /// <summary>이 둥지에서 맞설 드래곤의 최고 속도 (m/s): 유체 45 · 성체 75 · 성체 + 속도 업그레이드 88</summary>
        public float foeSpeed = 45f;
        /// <summary>날짐승: 순찰 속도, 돌진 속도 (m/s), 방향 트는 힘 (도/초)</summary>
        public float cruise, boost, turn;
        /// <summary>땅짐승: 달리는 속도 (m/s), 뛰어오르는 높이 (m)</summary>
        public float run, leap;
    }

    /// <summary>
    /// 네임드 강함 단계별 전투 수치 (R-349). 날짐승은 드래곤과 맞먹는 빠르기로 공격 비행을 하고(에이스 컴뱃처럼 정면으로 달려들어 쏘고, 지나치면 급선회해 빠졌다가 다시 붙는다),
    /// 탄은 드래곤을 따라 휘지만 휘는 힘에 한계가 있어 크게 틀면 피할 수 있다
    /// </summary>
    public struct NamedCombat
    {
        /// <summary>날짐승: 순항·돌진 속도 (m/s), 방향 트는 힘 (도/초)</summary>
        public float cruise, boost, turn;
        /// <summary>땅짐승: 달리는 속도 (m/s)와 뛰어오르는 높이 (m)</summary>
        public float run, leap;
        /// <summary>탄: 피해, 속도 (m/s), 휘는 힘 (도/초), 한 번에 쏘는 수, 쏘는 간격 (초)</summary>
        public float shotDamage, shotSpeed, shotTurn;
        public int volley;
        public float shotInterval;
    }

    /// <summary>네임드를 데려온 기록: 데려간 뒤 몇 번 날아야 새 개체가 굴에 돌아오는지 센다</summary>
    [Serializable]
    public class NamedCapture
    {
        public string id;
        /// <summary>데려온 때의 DragonState.totalFlights</summary>
        public int flight;
    }

    /// <summary>
    /// 네임드 몬스터와 펫 개체 규칙 (R-346, 순수 함수 → 테스트 가능).
    /// - 둥지마다 큰 판타지 몬스터가 하나씩 산다. 쓰러뜨리면 깨어나지 않고 기절해 있고, 낚아채 둥지 착지대에 내려앉으면 펫이 된다.
    /// - 낚아채려면 드래곤 힘이 (지금 든 것 + 네임드 무게) 이상이어야 한다 (일반 먹이처럼 넘치게 들지 못한다).
    /// - 들고 가는 동안 가끔 버둥거리고, 힘이 빠듯할수록 잘 풀려난다. 풀려나면 체력이 조금 남은 채 땅에 내려앉는다.
    /// - 개체마다 등급(1~5)이 무작위이고 등급에 따라 수치가 높거나 낮다. 수치는 둥지 펫 창고에서 처음 눌러 봐야 보인다.
    /// - 펫은 배고픔이 있다: 데리고 나갈 때마다 줄고, 너무 배고프면 따라 나오지 않는다. 창고 먹이로 채운다.
    /// </summary>
    public static class NamedLogic
    {
        public const int MaxGrade = 5;
        /// <summary>등급별로 나올 확률 (1등급이 흔하고 5등급이 드물다)</summary>
        static readonly float[] GradeWeights = { 0.32f, 0.28f, 0.2f, 0.13f, 0.07f };

        /// <summary>데려간 네임드가 굴에 새 개체로 돌아오기까지의 비행 수</summary>
        public const int RespawnFlights = 3;
        /// <summary>들고 가다 풀려난 네임드에게 남는 체력 비율</summary>
        public const float EscapeHealth = 0.25f;
        /// <summary>매달린 네임드가 버둥거리는 간격 (초)</summary>
        public const float StruggleInterval = 2.5f;
        /// <summary>버둥거림 한 번에 풀려날 확률: 힘에 여유가 많을 때 ~ 빠듯할 때</summary>
        public const float EscapeChanceMin = 0.03f, EscapeChanceMax = 0.35f;

        /// <summary>배고픔 (0~100): 가득, 나갈 때마다 줄어드는 양, 나갈 수 있는 최소, 먹이 하나로 차는 양</summary>
        public const float HungerFull = 100f, SortieCost = 25f, SortieMin = 25f, FeedAmount = 40f;

        public static readonly NamedSpecies[] All =
        {
            new NamedSpecies
            {
                id = "named_cockatrice", nestId = "home", name = "돌깃 코카트리스", kind = PetKind.Utility, stat = BuffStat.MaxStamina,
                min = 1.08f, max = 1.30f, weight = 30f, health = 14f, size = 3.2f, bite = 8f, color = new Color(0.78f, 0.62f, 0.42f), stage = 1, flyer = false,
                foeSpeed = 45f, run = 24f, leap = 18f
            },
            new NamedSpecies
            {
                id = "named_peryton", nestId = "mist_forest", name = "이끼뿔 페리톤", kind = PetKind.Hunter,
                min = 1f, max = 4f, weight = 34f, health = 18f, size = 3.4f, bite = 10f, color = new Color(0.42f, 0.6f, 0.38f), stage = 2,
                foeSpeed = 45f, cruise = 30f, boost = 42f, turn = 85f
            },
            new NamedSpecies
            {
                id = "named_amphiptere", nestId = "mirror_lake", name = "물날개 서펜트", kind = PetKind.Attack,
                min = 1.5f, max = 4f, weight = 45f, health = 24f, size = 3.6f, bite = 12f, color = new Color(0.25f, 0.55f, 0.72f), stage = 3,
                foeSpeed = 75f, cruise = 48f, boost = 68f, turn = 95f
            },
            new NamedSpecies
            {
                id = "named_chimera", nestId = "ember_peak", name = "잿불 키메라", kind = PetKind.Utility, stat = BuffStat.Speed,
                min = 1.04f, max = 1.15f, weight = 55f, health = 30f, size = 3.9f, bite = 15f, color = new Color(0.62f, 0.27f, 0.16f), stage = 4, flyer = false,
                foeSpeed = 75f, run = 38f, leap = 30f
            },
            new NamedSpecies
            {
                id = "named_manticore", nestId = "moon_highland", name = "달그림자 만티코어", kind = PetKind.Attack,
                min = 1.5f, max = 4f, weight = 60f, health = 36f, size = 4.2f, bite = 18f, color = new Color(0.4f, 0.36f, 0.6f), stage = 5,
                foeSpeed = 88f, cruise = 58f, boost = 84f, turn = 110f
            },
            new NamedSpecies
            {
                id = "named_gargoyle", nestId = "deep_cave", name = "바위껍질 가고일", kind = PetKind.Cargo, stat = BuffStat.CarryStrength,
                min = 1.10f, max = 1.40f, weight = 40f, health = 26f, size = 3.4f, bite = 12f, color = new Color(0.5f, 0.5f, 0.52f), stage = 3, flyer = false,
                foeSpeed = 45f, run = 27f, leap = 24f
            }
        };

        /// <summary>탄이 날아가는 시간 (초)</summary>
        public const float ShotLife = 5f;
        /// <summary>네임드를 알아채는 거리: 거처 밖에 나와 있을 때 서식지에서 이만큼 안으로 들어오면 덤빈다</summary>
        public const float AggroRange = 150f;
        /// <summary>서식지에서 이만큼 멀어지면 쫓기를 그만두고 돌아간다</summary>
        public const float LeashRange = 380f;

        /// <summary>
        /// 숨은 네임드가 튀어나오는 거리 (R-410): 드래곤이 거처에서 수평으로 이만큼 안, 거처 땅에서 RevealHeight 아래로 와야 한다.
        /// 거처가 수상해서 낮게 살피러 가야 만난다 (높이 지나가기만 해서는 나오지 않는다)
        /// </summary>
        public const float RevealRange = 60f;
        public const float RevealHeight = 70f;
        /// <summary>숨은 네임드의 거처에서 가끔 흙먼지가 이는 거리 (무언가 있다는 낌새)</summary>
        public const float RustleRange = 170f;

        /// <summary>드래곤(위치)이 숨은 네임드를 깨울 만큼 거처(땅 위 자리)에 가까이 낮게 왔는지</summary>
        public static bool ShouldReveal(Vector3 dragon, Vector3 lair)
        {
            float dx = dragon.x - lair.x, dz = dragon.z - lair.z;
            return dx * dx + dz * dz <= RevealRange * RevealRange && dragon.y - lair.y <= RevealHeight;
        }

        /// <summary>단계별 전투 수치 (1~5)</summary>
        public static NamedCombat Combat(int stage)
        {
            float k = (Mathf.Clamp(stage, 1, 5) - 1) / 4f; // 0 ~ 1
            return new NamedCombat
            {
                cruise = Mathf.Lerp(24f, 34f, k),
                boost = Mathf.Lerp(32f, 46f, k),
                turn = Mathf.Lerp(70f, 120f, k),
                run = Mathf.Lerp(14f, 22f, k),
                leap = Mathf.Lerp(14f, 26f, k),
                shotDamage = Mathf.Lerp(5f, 15f, k),
                shotSpeed = Mathf.Lerp(38f, 58f, k),
                shotTurn = Mathf.Lerp(32f, 72f, k),
                volley = 1 + Mathf.FloorToInt(k * 2.01f),
                shotInterval = Mathf.Lerp(3.2f, 1.8f, k)
            };
        }

        /// <summary>
        /// 그 네임드의 전투 수치: 탄 피해·휘는 힘·연사는 강함 단계에서, 빠르기는 둥지별 레벨 디자인(종 표)에서.
        /// 탄은 날짐승이면 돌진 속도 + 28, 땅짐승이면 맞설 드래곤 속도의 70% + 20 m/s (달아나는 드래곤도 따라잡을 만큼)
        /// </summary>
        public static NamedCombat CombatOf(NamedSpecies s)
        {
            var c = Combat(s.stage);
            if (s.cruise > 0f) c.cruise = s.cruise;
            if (s.boost > 0f) c.boost = s.boost;
            if (s.turn > 0f) c.turn = s.turn;
            if (s.run > 0f) c.run = s.run;
            if (s.leap > 0f) c.leap = s.leap;
            c.shotSpeed = Mathf.Max(c.shotSpeed, s.flyer ? c.boost + 28f : s.foeSpeed * 0.7f + 20f);
            return c;
        }

        /// <summary>쫓기를 그만두는 거리: 빠른 녀석일수록 멀리까지 쫓는다 (돌진 속도로 8초쯤)</summary>
        public static float LeashFor(NamedSpecies s) => Mathf.Max(LeashRange, CombatOf(s).boost * 8f);

        /// <summary>배회 반지름: 날짐승은 순찰 속도로 크게 돌 만큼 (순찰 속도 × 3), 땅짐승은 달리기 × 2.2</summary>
        public static float RoamRadius(NamedSpecies s)
        {
            var c = CombatOf(s);
            return s.flyer ? Mathf.Max(95f, c.cruise * 3f) : Mathf.Max(55f, c.run * 2.2f);
        }

        /// <summary>
        /// 땅짐승이 드래곤(땅 위 자리)과 벌리는 거리 (m, R-359): 뛰어올라 무는 거리(22m)보다 넉넉히 멀다.
        /// 코카트리스 37 · 가고일 39 · 키메라 43
        /// </summary>
        public static float KiteRange(NamedSpecies s) => 28f + CombatOf(s).run * 0.4f;

        /// <summary>
        /// 치고 빠지기 (R-359): 땅짐승이 달려갈 방향(수평, 길이 1). 드래곤 밑으로 파고들지 않고
        /// 드래곤 둘레 keep 거리 고리를 side(+1 / -1) 쪽으로 돌며, 가까우면 바깥으로 달아나고 멀면 다가간다.
        /// self·foe는 땅 위 자리 (y는 보지 않는다)
        /// </summary>
        public static Vector3 KiteDirection(Vector3 self, Vector3 foe, float keep, int side)
        {
            var away = new Vector3(self.x - foe.x, 0f, self.z - foe.z);
            float dist = away.magnitude;
            away = dist > 0.01f ? away / dist : new Vector3(side, 0f, 0f);
            var around = new Vector3(-away.z, 0f, away.x) * (side >= 0 ? 1f : -1f);
            // 고리보다 안이면 바깥으로(바짝 붙었으면 거의 똑바로 달아난다), 밖이면 안으로 — 그 위에 옆으로 도는 성분
            float radial = Mathf.Clamp((keep - dist) / (keep * 0.35f), -1f, 1f);
            float spin = 1f - Mathf.Clamp01((keep * 0.6f - dist) / (keep * 0.6f)) * 0.7f;
            var dir = away * (radial * 1.6f) + around * spin;
            return dir.sqrMagnitude > 1e-4f ? dir.normalized : around;
        }

        public static NamedSpecies Of(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var s in All)
                if (s.id == id) return s;
            return null;
        }

        public static NamedSpecies ForNest(string nestId)
        {
            foreach (var s in All)
                if (s.nestId == nestId) return s;
            return null;
        }

        public static bool IsNamed(string species) => Of(species) != null;

        // ───────── 개체 뽑기 ─────────

        /// <summary>0~1 값 하나로 등급을 고른다 (1~5)</summary>
        public static int RollGrade(double r)
        {
            float acc = 0f;
            for (int g = 0; g < GradeWeights.Length; g++)
            {
                acc += GradeWeights[g];
                if (r < acc) return g + 1;
            }
            return MaxGrade;
        }

        /// <summary>등급과 등급 안의 위치(t 0~1)로 수치를 정한다. 등급이 높을수록 범위 위쪽</summary>
        public static float ValueFor(NamedSpecies s, int grade, double t)
        {
            grade = Mathf.Clamp(grade, 1, MaxGrade);
            float u = Mathf.Clamp01((grade - 1 + (float)Math.Max(0.0, Math.Min(0.999, t))) / MaxGrade);
            switch (s.kind)
            {
                case PetKind.Hunter:
                    // 비행 한 번에 대신 잡아 오는 수: 1~4마리
                    return Mathf.Clamp(Mathf.FloorToInt(Mathf.Lerp(s.min, s.max + 1f, u)), (int)s.min, (int)s.max);
                case PetKind.Attack:
                    return Mathf.Round(Mathf.Lerp(s.min, s.max, u) * 10f) / 10f;
                default:
                    return Mathf.Round(Mathf.Lerp(s.min, s.max, u) * 100f) / 100f;
            }
        }

        /// <summary>데려온 네임드를 펫 개체로 만든다: 등급과 수치는 무작위, 둥지에서 확인하기 전까지 숨겨 둔다</summary>
        public static Pet Roll(string id, System.Random rng)
        {
            var s = Of(id);
            if (s == null) return null;
            int grade = RollGrade(rng.NextDouble());
            return new Pet
            {
                species = s.id,
                kind = s.kind,
                stat = s.stat,
                grade = grade,
                value = ValueFor(s, grade, rng.NextDouble()),
                hidden = true,
                hunger = HungerFull,
                init = true
            };
        }

        // ───────── 잡기·들고 가기 ─────────

        /// <summary>해츨링은 네임드와 싸우지 못한다 (공격이 먹히지 않는다)</summary>
        public static bool CanFight(GrowthStage stage) => stage != GrowthStage.Hatchling;

        /// <summary>낚아챌 수 있는지: 지금 든 것 + 네임드 무게가 드래곤 힘 이하 (넘치게 들지 못한다)</summary>
        public static bool CanSnatch(float payload, float weight, float strength)
            => Mathf.Max(0f, payload) + weight <= Mathf.Max(0f, strength) + 0.001f;

        /// <summary>버둥거림 한 번에 풀려날 확률. load = 든 것 전부(네임드 포함). 힘이 빠듯할수록 높다</summary>
        public static float EscapeChance(float load, float strength)
        {
            float ratio = strength > 0.01f ? load / strength : 1f;
            return Mathf.Lerp(EscapeChanceMin, EscapeChanceMax, Mathf.InverseLerp(0.4f, 1f, ratio));
        }

        /// <summary>착지대 위에 내려섰는지 (수평으로 반지름 안, 발판 위로 너무 높지 않게)</summary>
        public static bool OnPad(Vector3 pos, Vector3 padCenter, float radius, float maxAbove = 8f)
        {
            float dx = pos.x - padCenter.x, dz = pos.z - padCenter.z;
            return dx * dx + dz * dz <= radius * radius && pos.y >= padCenter.y - 2f && pos.y <= padCenter.y + maxAbove;
        }

        /// <summary>
        /// 착지대 위를 스쳐 지나가며 내려놓을 수 있는 자리인지 (R-358): 가운데에서 수평 radius 안, 윗면에서 height 아래
        /// (윗면보다 3m 넘게 아래, 즉 땅속·절벽 아래는 아니다)
        /// </summary>
        public static bool InDropZone(Vector3 pos, Vector3 padCenter, float radius, float height)
        {
            float dx = pos.x - padCenter.x, dz = pos.z - padCenter.z;
            return dx * dx + dz * dz <= radius * radius && pos.y >= padCenter.y - 3f && pos.y <= padCenter.y + height;
        }

        /// <summary>둥지로 데려갈 자리가 있는지 (펫 창고 업그레이드 칸 수)</summary>
        public static bool HasRoom(PetState s, int slots) => slots > 0 && PetLogic.HasRoom(s, slots);

        /// <summary>그 네임드가 지금 굴에 있는지 (데려간 뒤 RespawnFlights번 날면 새 개체가 돌아온다)</summary>
        public static bool IsHome(List<NamedCapture> captures, string id, int totalFlights)
        {
            if (captures == null) return true;
            foreach (var c in captures)
                if (c.id == id && totalFlights - c.flight < RespawnFlights) return false;
            return true;
        }

        /// <summary>데려간 것을 적는다 (같은 종의 이전 기록은 덮어쓴다)</summary>
        public static void RecordCapture(List<NamedCapture> captures, string id, int totalFlights)
        {
            if (captures == null) return;
            captures.RemoveAll(c => c.id == id);
            captures.Add(new NamedCapture { id = id, flight = totalFlights });
        }

        // ───────── 배고픔·확인 ─────────

        /// <summary>배가 불러 따라 나올 수 있는지</summary>
        public static bool CanSortie(Pet p) => p != null && p.hunger >= SortieMin - 0.001f;

        /// <summary>한 번 데리고 나갔다 오면 배가 고파진다</summary>
        public static void AfterSortie(Pet p)
        {
            if (p == null) return;
            p.hunger = Mathf.Max(0f, p.hunger - SortieCost);
        }

        /// <summary>창고 먹이 하나를 먹인다. 이미 배부르면 false</summary>
        public static bool Feed(Pet p)
        {
            if (p == null || p.hunger >= HungerFull - 0.001f) return false;
            p.hunger = Mathf.Min(HungerFull, p.hunger + FeedAmount);
            return true;
        }

        /// <summary>둥지에서 처음 눌러 개체 수치를 확인한다. 이미 확인했으면 false</summary>
        public static bool Reveal(Pet p)
        {
            if (p == null || !p.hidden) return false;
            p.hidden = false;
            return true;
        }

        /// <summary>
        /// 불러온 펫을 고친다: 예전 펫(하늘 동물, 등급 없음)은 그대로 두되 수치를 보이게 하고 배를 채운 채 시작한다
        /// </summary>
        public static void Normalize(PetState s)
        {
            if (s == null) return;
            s.pets ??= new List<Pet>();
            s.pets.RemoveAll(p => p == null);
            foreach (var p in s.pets)
            {
                if (p.init) continue;
                p.init = true;
                p.hunger = HungerFull;
                if (p.grade <= 0) p.hidden = false; // 예전 하늘 동물 펫은 수치가 늘 보였다
            }
            if (s.active >= s.pets.Count) s.active = -1;
        }
    }
}
