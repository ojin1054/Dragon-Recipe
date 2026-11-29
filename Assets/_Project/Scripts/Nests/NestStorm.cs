using System.Collections.Generic;
using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 먼 둥지 구역을 둘러싼 폭풍 장벽.
    /// - 띠 안에서는 바깥으로 밀어내는 맞바람과 내리바람이 드래곤을 실어 나른다 (<see cref="DragonRecipe.Flight.FlightModel.Wind"/>).
    ///   맞바람보다 빨리 날지 못하면 뚫지 못한다 → 성장 단계(최고 속도)와 속도 업그레이드가 갈 수 있는 둥지를 가른다.
    /// - 난기류가 몸을 흔들고 스태미나를 깎는다. 먼 둥지의 폭풍은 번개처럼 피해도 준다.
    /// - 보이는 것: 띠를 따라 도는 먹구름 벽, 드래곤 둘레로 바깥쪽으로 흘러가는 바람 줄기. 문구는 띄우지 않는다.
    /// NestWorld가 비행 씬에서 붙인다.
    /// </summary>
    public class NestStorm : MonoBehaviour
    {
        const int CloudsPerSite = 34;
        const int StreakCount = 26;
        const float StreakRange = 26f;

        class Wall
        {
            public NestSite site;
            public Transform root;
            public float spin; // deg/s
        }

        FlightSession _session;
        readonly List<Wall> _walls = new List<Wall>();
        readonly List<Transform> _streaks = new List<Transform>();
        Material _streakMat;
        float _nextJolt;

        public void Setup(FlightSession session, Material baseMat)
        {
            _session = session;
            foreach (var site in NestCatalog.All)
                if (site.HasStorm) _walls.Add(BuildWall(site, baseMat));

            _streakMat = new Material(baseMat) { color = new Color(0.92f, 0.95f, 1f), name = "StormStreak" };
            var streakRoot = new GameObject("StormStreaks").transform;
            streakRoot.SetParent(transform, false);
            for (int i = 0; i < StreakCount; i++)
            {
                var s = Prim(PrimitiveType.Cube, "Streak", streakRoot, Vector3.zero, new Vector3(0.06f, 0.06f, 3f), _streakMat);
                s.gameObject.SetActive(false);
                _streaks.Add(s);
            }
        }

        Wall BuildWall(NestSite site, Material baseMat)
        {
            var root = new GameObject("StormWall_" + site.id).transform;
            root.SetParent(transform, false);
            root.position = new Vector3(site.areaCenter.x, 0f, site.areaCenter.z);
            // 먼 둥지일수록 어둡고 높은 구름
            float dark = Mathf.Lerp(0.78f, 0.32f, Mathf.Clamp01((site.tier - 1) / 3f));
            var mat = new Material(baseMat) { color = new Color(dark, dark * 1.02f, dark * 1.08f), name = "StormCloud_" + site.id };
            var rng = new System.Random((site.id + "_storm").GetHashCode() & 0x7fffffff);
            float top = 90f + site.tier * 30f;
            for (int i = 0; i < CloudsPerSite; i++)
            {
                float a = (i + (float)rng.NextDouble() * 0.6f) / CloudsPerSite * Mathf.PI * 2f;
                float r = site.stormInner + site.stormWidth * (0.25f + (float)rng.NextDouble() * 0.5f);
                float y = 15f + (float)rng.NextDouble() * top;
                float size = 40f + (float)rng.NextDouble() * (30f + site.stormWidth * 0.25f);
                var pos = root.position + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
                var puff = Prim(PrimitiveType.Sphere, "Cloud", root, pos, new Vector3(size, size * 0.55f, size * 1.3f), mat);
                puff.rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f); // 띠를 따라 길쭉하게
            }
            // 바람이 셀수록 구름 벽이 빨리 돈다
            return new Wall { site = site, root = root, spin = site.stormWind * 0.12f };
        }

        void Update()
        {
            if (!_session || GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            foreach (var w in _walls) w.root.Rotate(0f, w.spin * dt, 0f, Space.World);

            var dragon = _session.dragon;
            bool flying = dragon && dragon.IsFlying && dragon.Model != null;
            if (!flying)
            {
                if (dragon && dragon.Model != null) dragon.Model.Wind = Vector3.zero;
                ShowStreaks(0f, Vector3.zero, Vector3.zero, dt);
                return;
            }

            var model = dragon.Model;
            var pos = model.Position;
            var site = NestLogic.StormAt(pos, out float k);
            var wind = model.Submerged ? Vector3.zero : NestLogic.WindAt(pos);
            model.Wind = wind;
            ShowStreaks(model.Submerged ? 0f : k, wind, pos, dt);

            // 난기류: 셀수록 자주, 크게 흔들린다
            if (site == null || k < 0.2f || model.Submerged)
            {
                _nextJolt = Mathf.Max(_nextJolt, Time.time + 0.4f);
                return;
            }
            if (Time.time < _nextJolt) return;
            _nextJolt = Time.time + site.stormJoltInterval / Mathf.Lerp(0.6f, 1.2f, k) * Random.Range(0.7f, 1.3f);
            float side = Random.value < 0.5f ? -1f : 1f;
            model.Jolt(side * Random.Range(6f, 16f) * k, -Random.Range(2f, 7f) * k, (2f + site.tier) * k);
            if (site.stormJoltDamage > 0f) dragon.ApplyDamage(site.stormJoltDamage * k);
        }

        /// <summary>바람 줄기: 드래곤 둘레에 흩어 바람 방향으로 흘려보낸다. 세기만큼 많이 보인다</summary>
        void ShowStreaks(float strength, Vector3 wind, Vector3 center, float dt)
        {
            int shown = Mathf.RoundToInt(StreakCount * Mathf.Clamp01(strength));
            var flow = wind.sqrMagnitude > 0.01f ? wind : Vector3.forward;
            var look = Quaternion.LookRotation(flow.normalized);
            float len = Mathf.Lerp(2f, 6f, Mathf.Clamp01(wind.magnitude / 60f));
            for (int i = 0; i < _streaks.Count; i++)
            {
                var s = _streaks[i];
                bool on = i < shown;
                if (s.gameObject.activeSelf != on) s.gameObject.SetActive(on);
                if (!on) continue;
                var p = s.position + flow * (1.6f * dt);
                if ((p - center).sqrMagnitude > StreakRange * StreakRange || !s.gameObject.activeInHierarchy || p == Vector3.zero)
                    p = center + Random.insideUnitSphere * StreakRange * 0.9f - flow.normalized * 6f;
                s.SetPositionAndRotation(p, look);
                s.localScale = new Vector3(0.06f, 0.06f, len);
            }
        }

        static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>());
            var t = go.transform;
            t.SetParent(parent, true);
            t.position = pos;
            t.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return t;
        }
    }
}
