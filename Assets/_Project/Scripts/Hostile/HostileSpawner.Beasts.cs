using System.Collections;
using System.Collections.Generic;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Nests;
using DragonRecipe.Skills;
using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>둥지 몬스터가 뱉는 것: 색(조준이 끝나면 목·몸이 이 색으로 달아오른다), 평소 색, 크기</summary>
    public class BeastShot
    {
        public Color color, idle;
        public float size = 0.5f;
    }

    /// <summary>
    /// 둥지마다 그 풍토에 맞는 몬스터가 산다 (고향은 없다). 날아다니는 녀석은 그리핀처럼 맴돌다 쫓아와 물고,
    /// 땅(물)에 있는 녀석은 사냥꾼처럼 목을 달아오르게 한 뒤 덩어리를 뱉는다.
    ///  · 안개 숲: 독침 말벌 떼 · 독두꺼비 (독 덩어리)
    ///  · 거울 호수: 호수 잠자리 · 물뱀 (호수 속에서 목을 내밀고 물덩이)
    ///  · 불꽃 봉우리: 불박쥐 떼 · 용암 도롱뇽 (용암가에서 불덩이)
    ///  · 달빛 고원: 달그림자 올빼미 · 수정 골렘 (수정 조각)
    ///  · 바위굴: 동굴 박쥐 떼 · 바위 거미 (독액)
    /// 둥지가 멀수록(site.damageScale) 세게 문다. 드래곤이 멀면 쉰다. 지형을 다 세운 뒤에 놓는다.
    /// </summary>
    public partial class HostileSpawner
    {
        /// <summary>땅의 둥지 몬스터가 제 자리에서 벗어나지 않는 거리 (m)</summary>
        const float BeastLeash = 30f;
        /// <summary>둥지 바위산에서 이만큼은 떨어져 산다 (m): 출발하자마자 물리지 않게</summary>
        const float BeastNestClear = 70f;

        static readonly Dictionary<Color, Material> Glows = new Dictionary<Color, Material>();

        static Vector3 Leash(Vector3 pos, Vector3 home, float radius)
        {
            var d = new Vector3(pos.x - home.x, 0f, pos.z - home.z);
            if (d.sqrMagnitude <= radius * radius) return pos;
            d = d.normalized * radius;
            return new Vector3(home.x + d.x, pos.y, home.z + d.z);
        }

        IEnumerator SpawnBeasts()
        {
            // 산·바위·용암이 다 선 뒤에 자리를 찾는다
            while (NestWorld.Building) yield return null;
            yield return null;
            Physics.SyncTransforms();
            var oldState = Random.state;
            Random.InitState(9173);
            foreach (var site in NestCatalog.All)
                if (!site.IsHome) Lineup(site);
            Random.state = oldState;
        }

        void Lineup(NestSite site)
        {
            float k = Mathf.Max(1f, site.damageScale);
            switch (site.biome)
            {
                case NestBiome.MistForest:
                    Swarm(site, 2, 4, MakeWasp, FlyerParams(k, hover: 9f, circle: 7f, aggro: 45f, idle: 9f, chase: 23f, lunge: 31f, turn: 170f, bite: 5f), 1.5f, 24f, 46f);
                    for (int i = 0; i < 5; i++) Shooter(site, MakeToad, ShooterParams(k, range: 50f, aim: 0.8f, speed: 30f, damage: 6f, flee: 8f), 1.4f, Spot.Ground);
                    break;
                case NestBiome.MirrorLake:
                    Swarm(site, 3, 2, MakeDragonfly, FlyerParams(k, hover: 6f, circle: 12f, aggro: 50f, idle: 11f, chase: 27f, lunge: 36f, turn: 175f, bite: 6f), 3f, 30f, 60f, overWater: true);
                    for (int i = 0; i < 4; i++) Shooter(site, MakeSerpent, ShooterParams(k, range: 62f, aim: 0.9f, speed: 34f, damage: 8f, flee: -1f), 1.3f, Spot.Water);
                    break;
                case NestBiome.EmberPeak:
                    Swarm(site, 2, 4, MakeFireBat, FlyerParams(k, hover: 10f, circle: 8f, aggro: 50f, idle: 10f, chase: 26f, lunge: 34f, turn: 190f, bite: 5f), 1.4f, 22f, 40f);
                    for (int i = 0; i < 6; i++) Shooter(site, MakeSalamander, ShooterParams(k, range: 60f, aim: 0.85f, speed: 32f, damage: 8f, flee: 7f), 1.5f, Spot.LavaShore);
                    break;
                case NestBiome.MoonHighland:
                    Swarm(site, 5, 1, MakeOwl, FlyerParams(k, hover: 18f, circle: 14f, aggro: 60f, idle: 9f, chase: 25f, lunge: 38f, turn: 125f, bite: 9f), 1.3f, 26f, 80f);
                    for (int i = 0; i < 4; i++) Shooter(site, MakeGolem, ShooterParams(k, range: 66f, aim: 1.1f, speed: 36f, damage: 9f, flee: -1f), 1.2f, Spot.Ground);
                    break;
                case NestBiome.RockCave:
                    Swarm(site, 2, 4, MakeCaveBat, FlyerParams(k, hover: 8f, circle: 7f, aggro: 42f, idle: 9f, chase: 24f, lunge: 32f, turn: 190f, bite: 4f), 1.2f, 20f, 40f);
                    for (int i = 0; i < 5; i++) Shooter(site, MakeSpider, ShooterParams(k, range: 50f, aim: 0.8f, speed: 30f, damage: 6f, flee: 6f), 1.3f, Spot.Ground);
                    break;
            }
        }

        // ───────── 수치 ─────────

        HostileParams FlyerParams(float k, float hover, float circle, float aggro, float idle, float chase, float lunge, float turn, float bite)
        {
            var p = settings.Clone();
            p.monsterHoverHeight = hover;
            p.monsterCircleRadius = circle;
            p.monsterAggroRadius = aggro;
            p.monsterLeashRadius = aggro * 2f;
            p.monsterIdleSpeed = idle;
            p.monsterChaseSpeed = chase;
            p.monsterLungeSpeed = lunge;
            p.monsterTurnRate = turn;
            p.biteDamage = bite * k;
            p.monsterRetreatTime = 1.6f;
            return p;
        }

        HostileParams ShooterParams(float k, float range, float aim, float speed, float damage, float flee)
        {
            var p = settings.Clone();
            p.hunterRange = range;
            p.hunterAimTime = aim;
            p.hunterReloadMin = 2.2f;
            p.hunterReloadMax = 3.8f;
            p.arrowSpeed = speed;
            p.arrowDamage = damage * k;
            p.arrowSpread = 3f;
            p.hunterFleeRadius = flee;
            p.hunterFleeSpeed = 5f;
            p.hunterWalkSpeed = 1f;
            return p;
        }

        // ───────── 놓기 ─────────

        enum Spot { Ground, Water, LavaShore }

        delegate Monster FlyerMaker(Vector3 home, float scale);
        delegate Hunter ShooterMaker(Vector3 at, float groundY, float scale);

        /// <summary>떼 groups개, 떼마다 size마리. 떼 자리 둘레 spread m 안에 흩어져 맴돈다</summary>
        void Swarm(NestSite site, int groups, int size, FlyerMaker make, HostileParams p, float scale, float spread, float minDistance, bool overWater = false)
        {
            for (int g = 0; g < groups; g++)
            {
                Vector3 c;
                if (!(overWater && WaterSpot(site, out c)) && !GroundSpot(site, out c)) continue;
                for (int i = 0; i < size; i++)
                {
                    var off = Random.insideUnitCircle * spread;
                    var home = new Vector3(c.x + off.x, Mathf.Max(0f, c.y) + p.monsterHoverHeight + Random.Range(-2f, 3f), c.z + off.y);
                    var m = make(home, scale);
                    m.p = p;
                    m.beast = true;
                    m.root.position = home;
                    _monsters.Add(m);
                }
            }
        }

        void Shooter(NestSite site, ShooterMaker make, HostileParams p, float scale, Spot where)
        {
            Vector3 at;
            bool ok = where == Spot.Water ? WaterSpot(site, out at)
                : where == Spot.LavaShore ? LavaShoreSpot(site, out at) || GroundSpot(site, out at)
                : GroundSpot(site, out at);
            if (!ok) return;
            float groundY = where == Spot.Water ? WaterSurface - 0.15f : at.y;
            var h = make(at, groundY, scale);
            h.p = p;
            h.home = h.root.position;
            h.reload = Random.Range(0.5f, p.hunterReloadMax);
            h.fleeUntil = -1f;
            _hunters.Add(h);
        }

        const float WaterSurface = 0f;

        HabitatMap Map => area ? area.Habitats : null;

        /// <summary>구역 안 평지 한 자리: 물·용암·산이 아니고 둥지 바위산에서 떨어진 곳</summary>
        bool GroundSpot(NestSite site, out Vector3 point)
        {
            var map = Map;
            var half = site.areaSize * 0.45f;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var p = site.areaCenter + new Vector3(Random.Range(-half.x, half.x), 0f, Random.Range(-half.y, half.y));
                if (Flat(p, site.nestFloor) < BeastNestClear) continue;
                if (map != null && (map.InPond(p, 1.2f) || map.InLava(p, 1.3f))) continue;
                if (NestPeaks.Contains(p, 6f)) continue;
                if (!Physics.Raycast(p + Vector3.up * 300f, Vector3.down, out var hit, 600f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.85f || hit.point.y > 4f) continue; // 나무·바위·절벽 위는 빼고
                point = hit.point;
                return true;
            }
            point = default;
            return false;
        }

        /// <summary>구역 안 깊은 물 한 자리 (호수 가운데 쪽)</summary>
        bool WaterSpot(NestSite site, out Vector3 point)
        {
            point = default;
            var map = Map;
            if (map == null || map.ponds.Count == 0) return false;
            var near = new List<PondArea>();
            foreach (var pond in map.ponds)
                if (Flat(pond.center, site.areaCenter) < site.areaSize.x * 0.62f && Mathf.Min(pond.radiusX, pond.radiusZ) > 9f
                    && Flat(pond.center, site.nestFloor) > BeastNestClear * 0.6f)
                    near.Add(pond);
            if (near.Count == 0) return false;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var p = HabitatMap.SampleInPond(near[Random.Range(0, near.Count)]);
                if (WaterRules.DepthAt(map.ponds, p) < 2.5f) continue;
                point = new Vector3(p.x, WaterSurface, p.z);
                return true;
            }
            return false;
        }

        /// <summary>용암 웅덩이 가장자리 바로 바깥 한 자리</summary>
        bool LavaShoreSpot(NestSite site, out Vector3 point)
        {
            point = default;
            var map = Map;
            if (map == null || map.lavas.Count == 0) return false;
            var near = new List<PondArea>();
            foreach (var lava in map.lavas)
                if (Flat(lava.center, site.areaCenter) < site.areaSize.x * 0.62f && Mathf.Min(lava.radiusX, lava.radiusZ) > 6f) near.Add(lava);
            if (near.Count == 0) return false;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                var d = near[Random.Range(0, near.Count)];
                float a = Random.Range(0f, Mathf.PI * 2f);
                var p = d.center + new Vector3(Mathf.Cos(a) * d.radiusX, 0f, Mathf.Sin(a) * d.radiusZ) * Random.Range(1.25f, 1.5f);
                if (map.InLava(p, 1.15f) || Flat(p, site.nestFloor) < BeastNestClear) continue;
                if (!Physics.Raycast(p + Vector3.up * 300f, Vector3.down, out var hit, 600f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.85f || hit.point.y > 4f) continue;
                point = hit.point;
                return true;
            }
            return false;
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ───────── 뱉기 ─────────

        void FireOrb(Hunter h, Vector3 from, Vector3 target, Vector3 targetVel)
        {
            var p = h.p;
            HostileRules.LeadDirection(from, target, targetVel, p.arrowSpeed, out var dir);
            dir = Quaternion.Euler(Random.Range(-p.arrowSpread, p.arrowSpread), Random.Range(-p.arrowSpread, p.arrowSpread), 0f) * dir;
            float s = h.shot.size;
            var go = Piece(transform, "Spit", BeastMesh.Egg(0.2f), Vector3.zero, Vector3.zero, new Vector3(s, s, s * 1.5f), h.shot.color, glow: true);
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir));
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = TrailMat;
            trail.time = 0.35f;
            trail.widthMultiplier = s * 0.8f;
            trail.startColor = new Color(h.shot.color.r, h.shot.color.g, h.shot.color.b, 0.85f);
            trail.endColor = new Color(h.shot.color.r, h.shot.color.g, h.shot.color.b, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _arrows.Add(new Arrow { t = go.transform, velocity = dir * p.arrowSpeed, damage = p.arrowDamage, orb = h.shot });
            // 뱉는 순간 입에서 한 번 터진다
            SkillFx.Puff(from, dir * 4f, s * 1.2f, s * 0.2f, 0.3f, h.shot.color);
        }

        void Burst(BeastShot shot, Vector3 at)
        {
            SkillFx.Ring(at + Vector3.up * 0.1f, shot.color, 1.6f + shot.size * 2f, 0.4f);
            for (int i = 0; i < 7; i++)
                SkillFx.Puff(at, Random.insideUnitSphere * 4f + Vector3.up * 3f, shot.size * 0.6f, 0.05f, 0.6f, SkillFx.Vary(shot.color, 0.12f));
        }

        /// <summary>땅의 둥지 몬스터: 평소엔 숨 쉬듯 들썩이고, 조준하는 동안 몸을 젖혀 치켜든다</summary>
        void AnimateShooter(Hunter h, float draw)
        {
            if (!h.body) return;
            float phase = h.home.x * 0.37f + h.home.z * 0.21f;
            h.body.localPosition = h.bodyRest + Vector3.up * (Mathf.Sin(Time.time * 2.1f + phase) * 0.04f + draw * 0.12f);
            h.body.localRotation = Quaternion.Euler(-draw * 16f, 0f, 0f);
        }

        // ───────── 조각 ─────────

        GameObject Piece(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 euler, Vector3 scale, Color c, bool glow = false, bool shadows = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            if (glow) r.sharedMaterial = GlowMat(c);
            else
            {
                r.sharedMaterial = Mat;
                SetColor(r, c);
            }
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Material GlowMat(Color c)
        {
            if (Glows.TryGetValue(c, out var m) && m) return m;
            m = new Material(Mat) { name = "BeastGlow", color = c };
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 2.2f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            Glows[c] = m;
            return m;
        }

        Transform Root(string name, Vector3 at, float scale)
        {
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            root.localScale = Vector3.one * scale;
            return root;
        }

        static Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 S(float s) => new Vector3(s, s, s);

        Renderer Eye(Transform parent, Vector3 pos, float size, Color c) =>
            Piece(parent, "Eye", BeastMesh.Egg(), pos, Vector3.zero, V(size, size, size * 0.85f), c, shadows: false).GetComponent<Renderer>();

        // ───────── 날아다니는 녀석 ─────────

        /// <summary>안개 숲 독침 말벌: 검고 노란 줄무늬 배가 아래로 처지고, 끝에 독침. 투명한 날개 두 쌍이 윙윙 떤다</summary>
        Monster MakeWasp(Vector3 home, float scale)
        {
            var root = Root("Wasp", home, scale);
            var black = new Color(0.12f, 0.1f, 0.08f);
            var yellow = new Color(0.95f, 0.72f, 0.12f);
            var wing = new Color(0.82f, 0.9f, 0.95f);
            Piece(root, "Thorax", BeastMesh.Egg(0.1f), V(0f, 0f, 0f), Vector3.zero, V(0.8f, 0.75f, 1.05f), black);
            Piece(root, "Head", BeastMesh.Egg(0.3f), V(0f, 0.08f, 0.9f), V(10f, 0f, 0f), V(0.78f, 0.7f, 0.62f), yellow);
            var eyes = new[] { Eye(root, V(-0.28f, 0.16f, 1f), 0.36f, Color.black), Eye(root, V(0.28f, 0.16f, 1f), 0.36f, Color.black) };
            foreach (int s in new[] { -1, 1 })
            {
                Piece(root, "Mandible", BeastMesh.Taper(0.07f, 0.012f, -0.35f), V(s * 0.12f, -0.16f, 1.12f), V(25f, s * -25f, 0f), V(1f, 1f, 0.35f), black);
                Piece(root, "Antenna", BeastMesh.Taper(0.03f, 0.012f, 0.6f), V(s * 0.12f, 0.36f, 1.08f), V(-45f, s * 28f, 0f), V(1f, 1f, 0.9f), black, shadows: false);
                for (int l = 0; l < 3; l++)
                    Piece(root, "Leg", BeastMesh.Taper(0.05f, 0.018f, -0.5f), V(s * 0.28f, -0.3f, 0.3f - l * 0.3f), V(70f, s * (40f + l * 30f), 0f), V(1f, 1f, 0.85f), black, shadows: false);
            }
            Piece(root, "Waist", BeastMesh.Egg(), V(0f, -0.06f, -0.6f), Vector3.zero, V(0.24f, 0.24f, 0.4f), black);
            var abdomen = Pivot(root, "Abdomen", V(0f, -0.1f, -0.72f));
            abdomen.localRotation = Quaternion.Euler(20f, 0f, 0f);
            float[] widths = { 0.85f, 1f, 0.92f, 0.7f, 0.45f };
            for (int i = 0; i < widths.Length; i++)
                Piece(abdomen, "Band", BeastMesh.Egg(-0.1f), V(0f, 0f, -0.3f - i * 0.32f), Vector3.zero, V(widths[i], widths[i] * 0.92f, 0.62f), i % 2 == 0 ? yellow : black);
            Piece(abdomen, "Stinger", BeastMesh.Taper(0.07f, 0.004f, -0.12f), V(0f, -0.02f, -1.7f), V(0f, 180f, 0f), V(1f, 1f, 0.55f), black);
            var wingL = Pivot(root, "WingL", V(-0.22f, 0.36f, 0.1f));
            var wingR = Pivot(root, "WingR", V(0.22f, 0.36f, 0.1f));
            foreach (var (w, s) in new[] { (wingL, -1), (wingR, 1) })
            {
                Piece(w, "ForeWing", BeastMesh.InsectWing(2.1f, 0.72f), Vector3.zero, V(0f, s * -18f, 0f), V(s, 1f, 1f), wing, shadows: false);
                Piece(w, "HindWing", BeastMesh.InsectWing(1.5f, 0.55f), V(0f, -0.02f, -0.3f), V(0f, s * -38f, 0f), V(s, 1f, 1f), wing, shadows: false);
            }
            return new Monster
            {
                root = root, wingL = wingL, wingR = wingR, eyes = eyes, home = home, forward = root.forward,
                circlePhase = Random.Range(0f, Mathf.PI * 2f), flapSlow = 55f, flapFast = 75f, flapAmp = 28f,
                eyeIdle = new Color(0.15f, 0.08f, 0.04f), eyeAngry = new Color(0.9f, 0.1f, 0.05f)
            };
        }

        /// <summary>거울 호수 잠자리: 마디진 푸른 배가 길게 뻗고, 커다란 겹눈, 가늘고 긴 날개 두 쌍</summary>
        Monster MakeDragonfly(Vector3 home, float scale)
        {
            var root = Root("Dragonfly", home, scale);
            var teal = new Color(0.1f, 0.45f, 0.5f);
            var blue = new Color(0.15f, 0.42f, 0.85f);
            var wing = new Color(0.78f, 0.9f, 0.96f);
            Piece(root, "Thorax", BeastMesh.Egg(0.1f), V(0f, 0f, 0f), Vector3.zero, V(0.6f, 0.62f, 0.95f), teal);
            Piece(root, "Head", BeastMesh.Egg(), V(0f, 0.05f, 0.62f), Vector3.zero, V(0.58f, 0.5f, 0.45f), teal);
            var eyes = new[] { Eye(root, V(-0.2f, 0.12f, 0.7f), 0.38f, teal), Eye(root, V(0.2f, 0.12f, 0.7f), 0.38f, teal) };
            var abdomen = BeastMesh.Tube("DragonflyTail", u => Mathf.Lerp(0.15f, 0.06f, u) * (1f + 0.14f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 9f))),
                u => -0.06f * u + 0.18f * u * u);
            Piece(root, "Abdomen", abdomen, V(0f, 0f, -0.35f), V(0f, 180f, 0f), V(1f, 1f, 3.3f), blue);
            foreach (int s in new[] { -1, 1 })
                for (int l = 0; l < 3; l++)
                    Piece(root, "Leg", BeastMesh.Taper(0.035f, 0.012f, 0.4f), V(s * 0.16f, -0.26f, 0.25f - l * 0.2f), V(80f, s * (20f + l * 20f), 0f), V(1f, 1f, 0.55f), Color.black, shadows: false);
            var wingL = Pivot(root, "WingL", V(-0.16f, 0.28f, 0.1f));
            var wingR = Pivot(root, "WingR", V(0.16f, 0.28f, 0.1f));
            foreach (var (w, s) in new[] { (wingL, -1), (wingR, 1) })
            {
                Piece(w, "ForeWing", BeastMesh.InsectWing(2.6f, 0.5f), V(0f, 0f, 0.15f), V(0f, s * -6f, 0f), V(s, 1f, 1f), wing, shadows: false);
                Piece(w, "HindWing", BeastMesh.InsectWing(2.45f, 0.58f), V(0f, -0.02f, -0.22f), V(0f, s * 8f, 0f), V(s, 1f, 1f), wing, shadows: false);
            }
            return new Monster
            {
                root = root, wingL = wingL, wingR = wingR, eyes = eyes, home = home, forward = root.forward,
                circlePhase = Random.Range(0f, Mathf.PI * 2f), flapSlow = 45f, flapFast = 65f, flapAmp = 22f,
                eyeIdle = new Color(0.25f, 0.85f, 0.65f), eyeAngry = new Color(1f, 0.15f, 0.1f)
            };
        }

        /// <summary>박쥐 (불박쥐·동굴 박쥐): 뾰족한 귀, 송곳니, 손가락 사이가 파인 막 날개. 불박쥐는 날개 앞전이 불씨처럼 빛난다</summary>
        Monster MakeBat(Vector3 home, float scale, Color body, Color wing, Color? ember, Color eye)
        {
            var root = Root("Bat", home, scale);
            Piece(root, "Body", BeastMesh.Egg(0.2f, 0.2f), Vector3.zero, Vector3.zero, V(0.7f, 0.65f, 1.1f), body);
            Piece(root, "Head", BeastMesh.Egg(0.4f), V(0f, 0.15f, 0.66f), Vector3.zero, V(0.56f, 0.5f, 0.55f), body);
            Piece(root, "Snout", BeastMesh.Egg(0.3f), V(0f, 0.08f, 0.94f), Vector3.zero, V(0.26f, 0.22f, 0.3f), body);
            var eyes = new[] { Eye(root, V(-0.13f, 0.24f, 0.9f), 0.11f, eye), Eye(root, V(0.13f, 0.24f, 0.9f), 0.11f, eye) };
            foreach (int s in new[] { -1, 1 })
            {
                Piece(root, "Ear", BeastMesh.Taper(0.12f, 0.01f, 0.18f), V(s * 0.17f, 0.32f, 0.62f), V(-72f, s * 16f, 0f), V(1f, 1f, 0.5f), body);
                Piece(root, "Fang", BeastMesh.Taper(0.026f, 0.003f, 0f), V(s * 0.05f, -0.03f, 1.02f), V(80f, 0f, 0f), V(1f, 1f, 0.13f), new Color(0.95f, 0.93f, 0.88f), shadows: false);
                Piece(root, "Foot", BeastMesh.Taper(0.05f, 0.015f, -0.2f), V(s * 0.15f, -0.18f, -0.55f), V(15f, 180f + s * 12f, 0f), V(1f, 1f, 0.4f), body, shadows: false);
            }
            var wingL = Pivot(root, "WingL", V(-0.3f, 0.12f, 0.1f));
            var wingR = Pivot(root, "WingR", V(0.3f, 0.12f, 0.1f));
            foreach (var (w, s) in new[] { (wingL, -1), (wingR, 1) })
            {
                Piece(w, "Membrane", BeastMesh.BatWing(2.4f, 1.3f), Vector3.zero, Vector3.zero, V(s, 1f, 1f), wing, shadows: true);
                // 날개 뼈: 앞전과 손가락 셋
                Piece(w, "Arm", BeastMesh.Taper(0.07f, 0.03f, 0f), V(0f, 0.16f, 0.35f), V(0f, s * 84f, 0f), V(1f, 1f, 1.15f), ember ?? body, glow: ember.HasValue, shadows: false);
                Piece(w, "Hand", BeastMesh.Taper(0.04f, 0.01f, 0f), V(s * 1.1f, 0.17f, 0.6f), V(0f, s * 100f, 0f), V(1f, 1f, 1.4f), ember ?? body, glow: ember.HasValue, shadows: false);
                for (int f = 0; f < 3; f++)
                    Piece(w, "Finger", BeastMesh.Taper(0.03f, 0.006f, 0f), V(s * 1.1f, 0.17f, 0.6f), V(0f, s * (125f + f * 22f), 0f), V(1f, 1f, 1.25f - f * 0.12f), body, shadows: false);
            }
            return new Monster
            {
                root = root, wingL = wingL, wingR = wingR, eyes = eyes, home = home, forward = root.forward,
                circlePhase = Random.Range(0f, Mathf.PI * 2f), flapSlow = 12f, flapFast = 20f, flapAmp = 48f,
                eyeIdle = eye, eyeAngry = new Color(1f, 0.08f, 0.05f)
            };
        }

        Monster MakeFireBat(Vector3 home, float scale) =>
            MakeBat(home, scale, new Color(0.16f, 0.12f, 0.12f), new Color(0.38f, 0.09f, 0.06f), new Color(1f, 0.45f, 0.08f), new Color(1f, 0.6f, 0.15f));

        Monster MakeCaveBat(Vector3 home, float scale) =>
            MakeBat(home, scale, new Color(0.33f, 0.25f, 0.21f), new Color(0.24f, 0.18f, 0.16f), null, new Color(0.85f, 0.75f, 0.4f));

        /// <summary>달빛 고원 올빼미: 은빛 깃, 둥근 얼굴판에 빛나는 큰 눈, 귀깃, 끝이 갈라진 넓은 깃털 날개와 부채꼴 꽁지</summary>
        Monster MakeOwl(Vector3 home, float scale)
        {
            var root = Root("MoonOwl", home, scale);
            var silver = new Color(0.6f, 0.64f, 0.76f);
            var pale = new Color(0.86f, 0.89f, 0.96f);
            var dark = new Color(0.32f, 0.34f, 0.45f);
            Piece(root, "Body", BeastMesh.Egg(0.35f, 0.1f), Vector3.zero, Vector3.zero, V(1.1f, 1.15f, 1.45f), silver);
            Piece(root, "Chest", BeastMesh.Egg(0.2f), V(0f, -0.08f, 0.42f), Vector3.zero, V(0.92f, 0.98f, 0.62f), pale);
            Piece(root, "Head", BeastMesh.Egg(), V(0f, 0.55f, 0.72f), Vector3.zero, V(1f, 0.9f, 0.9f), silver);
            Piece(root, "FaceDisc", BeastMesh.Egg(), V(0f, 0.52f, 1.08f), Vector3.zero, V(0.86f, 0.76f, 0.26f), pale);
            var eyes = new[] { Eye(root, V(-0.2f, 0.58f, 1.2f), 0.25f, pale), Eye(root, V(0.2f, 0.58f, 1.2f), 0.25f, pale) };
            Piece(root, "Beak", BeastMesh.Taper(0.07f, 0.005f, -0.35f), V(0f, 0.44f, 1.2f), V(30f, 0f, 0f), V(1f, 1f, 0.26f), new Color(0.75f, 0.62f, 0.3f));
            foreach (int s in new[] { -1, 1 })
            {
                Piece(root, "EarTuft", BeastMesh.Taper(0.09f, 0.005f, 0.25f), V(s * 0.3f, 0.9f, 0.66f), V(-58f, s * 22f, 0f), V(1f, 1f, 0.48f), dark);
                Piece(root, "Talon", BeastMesh.Taper(0.07f, 0.01f, -0.45f), V(s * 0.2f, -0.55f, 0.2f), V(95f, 0f, 0f), V(1f, 1f, 0.42f), new Color(0.2f, 0.2f, 0.24f), shadows: false);
            }
            Piece(root, "TailFan", BeastMesh.FeatherWing(0.95f, 0.5f, 6), V(0f, 0.05f, -1.05f), V(0f, 90f, 0f), V(1f, 1f, 1f), dark);
            var wingL = Pivot(root, "WingL", V(-0.48f, 0.25f, 0.12f));
            var wingR = Pivot(root, "WingR", V(0.48f, 0.25f, 0.12f));
            foreach (var (w, s) in new[] { (wingL, -1), (wingR, 1) })
                Piece(w, "Wing", BeastMesh.FeatherWing(3f, 1.3f), Vector3.zero, Vector3.zero, V(s, 1f, 1f), silver);
            return new Monster
            {
                root = root, wingL = wingL, wingR = wingR, eyes = eyes, home = home, forward = root.forward,
                circlePhase = Random.Range(0f, Mathf.PI * 2f), flapSlow = 5f, flapFast = 11f, flapAmp = 34f,
                eyeIdle = new Color(0.55f, 0.95f, 1f), eyeAngry = new Color(1f, 0.12f, 0.1f)
            };
        }

        // ───────── 땅(물)의 녀석 ─────────

        Hunter NewShooter(Transform root, Transform body, Renderer tip, Transform muzzle, BeastShot shot, float groundY) => new Hunter
        {
            root = root, body = body, bodyRest = body.localPosition, tip = tip, muzzle = muzzle, shot = shot,
            home = root.position, groundY = groundY
        };

        /// <summary>안개 숲 독두꺼비: 이끼 낀 펑퍼짐한 몸에 오돌토돌한 혹, 불룩한 눈, 독이 차오르는 목주머니</summary>
        Hunter MakeToad(Vector3 at, float groundY, float scale)
        {
            var root = Root("PoisonToad", new Vector3(at.x, groundY, at.z), scale);
            var body = Pivot(root, "Body", Vector3.zero);
            var moss = new Color(0.3f, 0.42f, 0.2f);
            var belly = new Color(0.74f, 0.7f, 0.48f);
            var wart = new Color(0.22f, 0.3f, 0.14f);
            Piece(body, "Back", BeastMesh.Egg(0.1f, 0.3f), V(0f, 0.65f, 0f), Vector3.zero, V(1.9f, 1.15f, 1.8f), moss);
            Piece(body, "Belly", BeastMesh.Egg(), V(0f, 0.5f, 0.15f), Vector3.zero, V(1.6f, 0.9f, 1.5f), belly);
            Piece(body, "Head", BeastMesh.Egg(0.2f), V(0f, 0.92f, 0.7f), Vector3.zero, V(1.5f, 0.85f, 1f), moss);
            foreach (int s in new[] { -1, 1 })
            {
                Piece(body, "EyeBump", BeastMesh.Egg(), V(s * 0.45f, 1.32f, 0.85f), Vector3.zero, V(0.45f, 0.4f, 0.45f), moss);
                Eye(body, V(s * 0.5f, 1.4f, 1.0f), 0.3f, new Color(0.95f, 0.65f, 0.1f));
                Piece(body, "Thigh", BeastMesh.Egg(0.2f), V(s * 0.8f, 0.45f, -0.45f), V(0f, s * 20f, 0f), V(0.6f, 0.55f, 1.1f), moss);
                Piece(body, "HindFoot", BeastMesh.Egg(), V(s * 0.95f, 0.06f, -0.1f), V(0f, s * 25f, 0f), V(0.45f, 0.12f, 0.62f), wart);
                Piece(body, "Arm", BeastMesh.Taper(0.13f, 0.07f, 0f), V(s * 0.6f, 0.6f, 0.55f), V(70f, s * 15f, 0f), V(1f, 1f, 0.6f), moss);
                Piece(body, "Hand", BeastMesh.Egg(), V(s * 0.7f, 0.05f, 0.85f), Vector3.zero, V(0.36f, 0.1f, 0.36f), wart);
            }
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, r = 0.3f + (i % 3) * 0.2f;
                Piece(body, "Wart", BeastMesh.Egg(), V(Mathf.Cos(a) * r, 1.15f - r * 0.35f, Mathf.Sin(a) * r * 0.9f - 0.15f), Vector3.zero, S(0.14f + (i % 3) * 0.05f), wart, shadows: false);
            }
            var shot = new BeastShot { color = new Color(0.55f, 1f, 0.25f), idle = new Color(0.5f, 0.56f, 0.28f), size = 0.55f };
            var tip = Piece(body, "ThroatSac", BeastMesh.Egg(), V(0f, 0.55f, 1.05f), Vector3.zero, V(0.8f, 0.6f, 0.6f), shot.idle).GetComponent<Renderer>();
            return NewShooter(root, body, tip, Pivot(body, "Mouth", V(0f, 0.9f, 1.35f)), shot, groundY);
        }

        /// <summary>거울 호수 물뱀: 물 위로 굽은 등 두 굽이와, 비늘진 긴 목을 쳐든 머리. 뒤로 뻗은 뿔 볏, 빛나는 목에서 물덩이를 뿜는다</summary>
        Hunter MakeSerpent(Vector3 at, float groundY, float scale)
        {
            var root = Root("LakeSerpent", new Vector3(at.x, groundY, at.z), scale);
            var body = Pivot(root, "Body", Vector3.zero);
            var scales = new Color(0.1f, 0.36f, 0.42f);
            var belly = new Color(0.55f, 0.75f, 0.7f);
            var hump = BeastMesh.Tube("SerpentHump", u => 0.42f * Mathf.Pow(Mathf.Max(0.02f, Mathf.Sin(u * Mathf.PI)), 0.35f), u => Mathf.Sin(u * Mathf.PI) * 1.15f - 0.55f);
            Piece(body, "Hump", hump, V(0f, 0f, -4.4f), Vector3.zero, V(1f, 1f, 3.8f), scales);
            Piece(body, "Hump2", hump, V(0f, 0f, -8.6f), V(0f, 8f, 0f), V(0.8f, 0.8f, 3.4f), scales);
            Piece(body, "TailTip", BeastMesh.Taper(0.2f, 0.01f, 0.6f), V(0f, -0.3f, -9.2f), V(0f, 180f, 0f), V(1f, 1f, 1.4f), scales);
            var neck = BeastMesh.Tube("SerpentNeck", u => Mathf.Lerp(0.5f, 0.3f, u), u => 0.18f * Mathf.Sin(u * Mathf.PI * 1.4f));
            Piece(body, "Neck", neck, V(0f, -0.6f, -0.6f), V(-62f, 0f, 0f), V(1f, 1f, 3.5f), scales);
            Piece(body, "Head", BeastMesh.Egg(0.3f), V(0f, 2.62f, 1.15f), V(12f, 0f, 0f), V(0.78f, 0.6f, 1.25f), scales);
            Piece(body, "Jaw", BeastMesh.Egg(0.2f), V(0f, 2.36f, 1.32f), V(8f, 0f, 0f), V(0.56f, 0.3f, 0.95f), belly);
            foreach (int s in new[] { -1, 1 })
            {
                Eye(body, V(s * 0.3f, 2.82f, 1.45f), 0.17f, new Color(1f, 0.85f, 0.2f));
                for (int k = 0; k < 3; k++)
                    Piece(body, "Spine", BeastMesh.Taper(0.08f - k * 0.015f, 0.004f, 0.3f), V(s * (0.22f + k * 0.04f), 2.85f - k * 0.18f, 0.85f - k * 0.18f),
                        V(-30f + k * 10f, 180f + s * (18f + k * 8f), 0f), V(1f, 1f, 0.95f - k * 0.2f), new Color(0.35f, 0.6f, 0.65f));
            }
            var shot = new BeastShot { color = new Color(0.5f, 0.88f, 1f), idle = new Color(0.25f, 0.5f, 0.55f), size = 0.6f };
            var tip = Piece(body, "Throat", BeastMesh.Egg(), V(0f, 2.2f, 1.55f), Vector3.zero, V(0.36f, 0.26f, 0.42f), shot.idle).GetComponent<Renderer>();
            return NewShooter(root, body, tip, Pivot(body, "Mouth", V(0f, 2.45f, 1.95f)), shot, groundY);
        }

        /// <summary>불꽃 봉우리 용암 도롱뇽: 현무암처럼 검고 납작한 긴 몸에 용암 빛 반점, 등 볏, 옆으로 벌린 다리. 목이 달아오르면 불덩이를 뱉는다</summary>
        Hunter MakeSalamander(Vector3 at, float groundY, float scale)
        {
            var root = Root("LavaSalamander", new Vector3(at.x, groundY, at.z), scale);
            var body = Pivot(root, "Body", Vector3.zero);
            var basalt = new Color(0.14f, 0.1f, 0.1f);
            var glow = new Color(1f, 0.42f, 0.08f);
            var trunk = BeastMesh.Tube("SalamanderBody", u => 0.45f * (0.4f + 0.6f * Mathf.Sin(u * Mathf.PI)), u => 0.5f, flatten: 0.72f);
            Piece(body, "Trunk", trunk, V(0f, 0f, -1.5f), Vector3.zero, V(1f, 1f, 3f), basalt);
            var tail = BeastMesh.Tube("SalamanderTail", u => Mathf.Lerp(0.3f, 0.03f, u), u => 0.45f - 0.3f * u + 0.12f * Mathf.Sin(u * Mathf.PI * 2f), flatten: 0.85f);
            Piece(body, "Tail", tail, V(0f, 0f, -1.35f), V(0f, 180f, 0f), V(1f, 1f, 2.7f), basalt);
            Piece(body, "Head", BeastMesh.Egg(0.1f), V(0f, 0.55f, 1.72f), Vector3.zero, V(0.85f, 0.45f, 1f), basalt);
            Piece(body, "Ridge", BeastMesh.Fin(0.32f, 6), V(0f, 0.72f, -1.25f), V(0f, 0f, 90f), V(1f, 1f, 2.7f), new Color(0.25f, 0.12f, 0.08f));
            for (int i = 0; i < 9; i++)
            {
                float z = 1.1f - i * 0.34f, side = i % 2 == 0 ? 1f : -1f;
                Piece(body, "Ember", BeastMesh.Egg(), V(side * 0.22f, 0.76f - Mathf.Abs(z) * 0.06f, z), V(0f, i * 40f, 0f), V(0.24f - i * 0.012f, 0.07f, 0.32f - i * 0.015f), glow, glow: true, shadows: false);
            }
            foreach (int s in new[] { -1, 1 })
            {
                Eye(body, V(s * 0.3f, 0.75f, 1.88f), 0.16f, new Color(1f, 0.7f, 0.15f));
                foreach (int f in new[] { -1, 1 })
                {
                    Piece(body, "Leg", BeastMesh.Taper(0.14f, 0.08f, -0.35f), V(s * 0.38f, 0.45f, f * 0.9f), V(30f, s * (90f - f * 20f), 0f), V(1f, 1f, 0.62f), basalt);
                    Piece(body, "Foot", BeastMesh.Egg(), V(s * 0.92f, 0.05f, f * 0.9f + f * 0.12f), V(0f, s * 20f, 0f), V(0.32f, 0.08f, 0.38f), basalt, shadows: false);
                }
            }
            var shot = new BeastShot { color = new Color(1f, 0.5f, 0.1f), idle = new Color(0.4f, 0.1f, 0.05f), size = 0.6f };
            var tip = Piece(body, "Throat", BeastMesh.Egg(), V(0f, 0.38f, 1.85f), Vector3.zero, V(0.5f, 0.25f, 0.5f), shot.idle).GetComponent<Renderer>();
            return NewShooter(root, body, tip, Pivot(body, "Mouth", V(0f, 0.55f, 2.35f)), shot, groundY);
        }

        /// <summary>달빛 고원 수정 골렘: 둥근 바위 덩이로 된 몸과 큰 팔, 등과 어깨에 빛나는 수정, 가슴의 수정 심장에서 조각을 쏜다</summary>
        Hunter MakeGolem(Vector3 at, float groundY, float scale)
        {
            var root = Root("CrystalGolem", new Vector3(at.x, groundY, at.z), scale);
            var body = Pivot(root, "Body", Vector3.zero);
            var stone = new Color(0.42f, 0.43f, 0.52f);
            var stoneDark = new Color(0.3f, 0.31f, 0.4f);
            var crystal = new Color(0.66f, 0.45f, 1f);
            Mesh B(int seed) => RockMesh.Blob(seed, 0.16f, 14, 10);
            Piece(body, "Torso", B(501), V(0f, 2.4f, 0f), V(0f, 0f, 0f), V(1.8f, 2f, 1.4f), stone);
            Piece(body, "Hips", B(502), V(0f, 1.35f, -0.05f), Vector3.zero, V(1.4f, 0.8f, 1.1f), stoneDark);
            Piece(body, "Head", B(503), V(0f, 3.6f, 0.3f), Vector3.zero, V(0.8f, 0.7f, 0.75f), stone);
            foreach (int s in new[] { -1, 1 })
            {
                Piece(body, "Eye", BeastMesh.Egg(), V(s * 0.2f, 3.65f, 0.66f), Vector3.zero, V(0.16f, 0.1f, 0.1f), new Color(0.75f, 0.6f, 1f), glow: true, shadows: false);
                Piece(body, "Shoulder", B(510 + s), V(s * 1.1f, 3f, 0f), Vector3.zero, S(0.95f), stoneDark);
                Piece(body, "Arm", B(520 + s), V(s * 1.32f, 2f, 0.2f), V(0f, 0f, s * 8f), V(0.58f, 1.4f, 0.58f), stone);
                Piece(body, "Fist", B(530 + s), V(s * 1.38f, 1.05f, 0.35f), Vector3.zero, S(0.72f), stoneDark);
                Piece(body, "Leg", B(540 + s), V(s * 0.5f, 0.55f, 0f), Vector3.zero, V(0.66f, 1.1f, 0.66f), stoneDark);
            }
            var shard = RockMesh.Crystal(6);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f - 2.7f;
                Piece(body, "Crystal", shard, V(Mathf.Sin(a) * 0.75f, 3.05f + Mathf.Cos(a * 1.3f) * 0.25f, -0.5f - Mathf.Abs(Mathf.Sin(a)) * 0.1f),
                    V(-35f + i * 4f, 0f, -a * 22f), V(0.28f, 0.9f + (i % 3) * 0.35f, 0.28f), crystal, glow: true);
            }
            foreach (int s in new[] { -1, 1 })
                Piece(body, "ShoulderCrystal", shard, V(s * 1.15f, 3.45f, -0.1f), V(-10f, 0f, s * -28f), V(0.24f, 0.75f, 0.24f), crystal, glow: true);
            var shot = new BeastShot { color = new Color(0.78f, 0.58f, 1f), idle = new Color(0.36f, 0.26f, 0.52f), size = 0.5f };
            var tip = Piece(body, "Heart", shard, V(0f, 2.6f, 0.72f), V(90f, 0f, 0f), V(0.38f, 0.45f, 0.38f), shot.idle).GetComponent<Renderer>();
            return NewShooter(root, body, tip, Pivot(body, "Core", V(0f, 2.6f, 1.15f)), shot, groundY);
        }

        /// <summary>바위굴 거미: 바위 빛 몸통과 무늬 진 배, 무릎이 솟은 여덟 다리, 빨간 눈 무리. 독니 아래 독주머니에서 독액을 뱉는다</summary>
        Hunter MakeSpider(Vector3 at, float groundY, float scale)
        {
            var root = Root("RockSpider", new Vector3(at.x, groundY, at.z), scale);
            var body = Pivot(root, "Body", Vector3.zero);
            var rock = new Color(0.3f, 0.27f, 0.24f);
            var dark = new Color(0.18f, 0.16f, 0.15f);
            var mark = new Color(0.58f, 0.52f, 0.4f);
            Piece(body, "Cephalothorax", BeastMesh.Egg(0.2f), V(0f, 0.78f, 0.4f), Vector3.zero, V(1f, 0.6f, 1f), rock);
            Piece(body, "Abdomen", BeastMesh.Egg(-0.2f), V(0f, 1.05f, -0.95f), V(-10f, 0f, 0f), V(1.4f, 1.1f, 1.75f), dark);
            for (int i = 0; i < 4; i++)
                Piece(body, "Mark", BeastMesh.Egg(), V(i % 2 == 0 ? -0.22f : 0.22f, 1.56f - i * 0.05f, -0.55f - i * 0.28f), V(-10f, 0f, 0f), V(0.3f - i * 0.04f, 0.06f, 0.24f), mark, shadows: false);
            var eyeColor = new Color(0.9f, 0.15f, 0.12f);
            for (int i = 0; i < 6; i++)
            {
                float x = (i % 3 - 1) * 0.14f, y = i < 3 ? 1.02f : 0.92f;
                Eye(body, V(x, y, 0.86f), i % 3 == 1 ? 0.15f : 0.1f, eyeColor);
            }
            foreach (int s in new[] { -1, 1 })
            {
                Piece(body, "Fang", BeastMesh.Taper(0.08f, 0.01f, -0.4f), V(s * 0.12f, 0.6f, 0.85f), V(50f, 0f, 0f), V(1f, 1f, 0.35f), dark);
                float[] yaws = { 35f, 75f, 110f, 145f };
                for (int l = 0; l < 4; l++)
                {
                    float yaw = s * yaws[l];
                    var start = V(s * 0.38f, 0.82f, 0.45f - l * 0.18f);
                    var upper = Quaternion.Euler(-38f, yaw, 0f);
                    var knee = start + upper * V(0f, 0f, 1.1f);
                    Piece(body, "Thigh", BeastMesh.Taper(0.09f, 0.06f, 0f), start, upper.eulerAngles, V(1f, 1f, 1.1f), rock);
                    Piece(body, "Shin", BeastMesh.Taper(0.065f, 0.015f, 0f), knee, V(58f, yaw, 0f), V(1f, 1f, 1.55f), dark);
                }
            }
            var shot = new BeastShot { color = new Color(0.72f, 0.95f, 0.2f), idle = new Color(0.32f, 0.36f, 0.15f), size = 0.45f };
            var tip = Piece(body, "VenomSac", BeastMesh.Egg(), V(0f, 0.62f, 0.95f), Vector3.zero, V(0.36f, 0.3f, 0.3f), shot.idle).GetComponent<Renderer>();
            return NewShooter(root, body, tip, Pivot(body, "Mouth", V(0f, 0.62f, 1.25f)), shot, groundY);
        }
    }
}
