using System.Collections;
using System.Linq;
using DragonRecipe.Core;
using DragonRecipe.Food;
using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DragonRecipe.Tests
{
    /// <summary>비행 씬에 먼 둥지 랜드마크가 서고, 둥지 사이 길목에 동물 무리가 사는지</summary>
    public class NestRoutesPlayTests
    {
        string _savePath;

        [SetUp]
        public void SetUp()
        {
            _savePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"dragon_play_{System.Guid.NewGuid():N}.json");
            DragonRecipe.Care.SaveSystem.PathOverride = _savePath;
            DragonRecipe.Care.DragonCare.UnloadForTests();
        }

        [TearDown]
        public void TearDown()
        {
            DragonRecipe.Care.DragonCare.UnloadForTests();
            DragonRecipe.Care.SaveSystem.PathOverride = null;
            if (System.IO.File.Exists(_savePath)) System.IO.File.Delete(_savePath);
        }

        [UnityTest]
        public IEnumerator FlightScene_HasLandmarks_AndHerdsAlongTheRoutes()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            for (int i = 0; i < 5; i++) yield return null;

            var world = NestWorld.Active;
            Assert.IsNotNull(world, "NestWorld 없음");
            Assert.AreEqual(4, world.Landmarks.Count, "먼 둥지마다 랜드마크");
            Assert.IsNull(GameObject.Find("Beacon_mist_forest"), "빛기둥은 없어졌다");
            Assert.IsNotNull(world.Routes);
            Assert.IsNull(GameObject.Find("RoutePatch"), "네모 풀밭 판은 없어졌다");

            // 평지 풍경: 드래곤 둘레에 깔리고, 고향 맵·둥지 구역은 건드리지 않는다
            var scatter = world.Scatter;
            Assert.IsNotNull(scatter);
            Assert.Greater(scatter.ActiveItems, 300, "평지에 놓인 것이 너무 적음");
            foreach (Transform t in scatter.transform)
            {
                if (!t.gameObject.activeSelf || !t.name.StartsWith("ScatterTree")) continue;
                Assert.IsFalse(NestScatterLogic.Blocked(t.position), $"나무가 비워 둘 자리에 섬: {t.position}");
            }
            // 멀리 옮겨 가면 그 둘레가 채워지고, 지나온 곳은 거둔다
            int before = scatter.ActiveCells;
            scatter.Refresh(new Vector3(-300f, 50f, 2600f), fillAll: true);
            Assert.Greater(scatter.ActiveItems, 300);
            Assert.Less(scatter.ActiveCells, before * 2, "지나온 칸을 거두지 않음");
            Assert.Greater(world.Routes.SpawnedPrey, 15, "길목 동물이 너무 적음");

            var spawner = Object.FindFirstObjectByType<PreySpawner>();
            int roaming = 0, placed = 0;
            foreach (var p in spawner.All)
            {
                if (!p.Roams) continue;
                roaming++;
                if (!p.IsAvailable) continue;
                placed++;
                Assert.IsNull(p.Owner, "길목 동물은 주인이 없다");
                Assert.IsTrue(NestRouteLogic.IsFree(p.transform.position), "길목 동물이 둥지 구역·폭풍 안에 놓임");
                Assert.LessOrEqual(Vector2.Distance(new Vector2(p.transform.position.x, p.transform.position.z), new Vector2(p.Home.x, p.Home.z)),
                    NestRoutes.HerdRadius * PreySpawner.RoamLeash + 0.1f);
            }
            Assert.AreEqual(world.Routes.SpawnedPrey, roaming);
            Assert.Greater(placed, roaming / 2, "길목 동물 대부분이 땅에 놓여야 함");
        }

        [UnityTest]
        public IEnumerator Gust_PullsNearbyPreyIn_AndShadow_FreezesIt()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            for (int i = 0; i < 5; i++) yield return null;

            var session = Object.FindFirstObjectByType<FlightSession>();
            var zone = session.snatchZone;
            var spawner = Object.FindFirstObjectByType<PreySpawner>();
            Prey Pick(Prey not = null)
            {
                foreach (var p in spawner.All)
                    if (p != not && p.IsAvailable && !p.IsFish && !p.HasHome) return p;
                return null;
            }

            // 날개 돌풍: 낚아채는 범위 바로 밖의 동물이 끌려와 잡힌다
            var prey = Pick();
            Assert.IsNotNull(prey);
            prey.enabled = false; // test: keep it where we put it
            Prey got = null;
            zone.Snatched += p => got = p;
            zone.Armed = true;
            zone.gustReach = 0f;
            prey.transform.position = zone.transform.position + Vector3.right * (zone.WorldRadius + 2f);
            yield return null;
            yield return null;
            Assert.IsNull(got, "돌풍이 없으면 범위 밖 동물은 안 잡힌다");
            zone.gustReach = 3.6f;
            prey.transform.position = zone.transform.position + Vector3.right * (zone.WorldRadius + 2f);
            yield return new WaitForSeconds(0.5f);
            Assert.AreSame(prey, got, "돌풍 거리 안의 동물이 끌려와 잡혀야 함");

            // 그림자 덮치기: 확률 100%면 그림자가 덮는 순간 얼어붙는다
            zone.gustReach = 0f;
            var shadow = ShadowPounce.For(zone);
            shadow.chance = 1f;
            var other = Pick(prey);
            Assert.IsNotNull(other);
            Assert.IsFalse(other.IsHeld);
            other.enabled = false;
            var sun = RenderSettings.sun ? RenderSettings.sun : Object.FindFirstObjectByType<Light>();
            var dragon = zone.transform.parent.position;
            var at = ShadowRules.ShadowPoint(dragon, sun.transform.forward, 0.4f);
            // 드래곤 발(둥지 높이)보다 낮은 땅 위에 놓는다
            other.transform.position = at;
            yield return null;
            yield return null;
            if (dragon.y - at.y <= ShadowRules.MaxHeight)
            {
                Assert.IsTrue(other.IsHeld, "그림자에 덮인 동물이 얼어붙어야 함");
                Assert.GreaterOrEqual(shadow.Frozen, 1); // 마침 그림자 아래 있던 다른 동물도 얼 수 있다
                Assert.IsNotNull(GameObject.Find("ShadowGrip"), "얼어붙은 표시가 없음");
            }
            zone.Armed = false;
        }

        [UnityTest]
        public IEnumerator BigDragon_StandsAndLands_OnItsFeet_NotBuriedInTheGround()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            for (int i = 0; i < 5; i++) yield return null;

            var session = Object.FindFirstObjectByType<FlightSession>();
            var dragon = session.dragon;
            // 서 있는 높이 = 발판 바닥 + 둥지 원판 + 발끝 깊이: 모델의 가장 낮은 점(날개·꼬리 빼고)이 원판 윗면에 닿는다
            Assert.IsTrue(Physics.Raycast(session.nest.position + Vector3.up * 0.5f, Vector3.down, out var floor, 6f, ~0, QueryTriggerInteraction.Ignore));
            float top = floor.point.y + DragonRecipe.Flight.DragonFlightController.NestRingTop;
            yield return new WaitForSeconds(0.6f); // 단계 모델이 붙고 발끝을 다시 잴 때까지
            Assert.AreEqual(top, LowestPoint(dragon.transform), 0.06f, "해츨링 발끝이 둥지 원판 윗면에 닿아야 함");

            // 드래곤(성체)으로 자라면 몸이 커진 만큼 더 높이 선다
            var adult = UnityEngine.Resources.FindObjectsOfTypeAll<DragonRecipe.Flight.DragonStageData>()
                .FirstOrDefault(d => d.stage == DragonRecipe.Flight.GrowthStage.Adult);
            Assert.IsNotNull(adult, "성체 단계 데이터 없음");
            dragon.SetStage(adult);
            yield return new WaitForSeconds(0.8f);
            float clearance = dragon.GroundClearance;
            Assert.Greater(clearance, dragon.collisionRadius + 0.2f, "큰 몸의 발끝 깊이를 재지 못함");
            Assert.AreEqual(top, LowestPoint(dragon.transform), 0.08f, "큰 몸이 둥지 바닥에 묻히거나 떠 있음");

            // 평지 위에서 내려앉으면 몸 가운데가 발끝 높이(clearance)보다 낮아지지 않는다
            dragon.Launch();
            dragon.Model.Reset(new Vector3(0f, 6f, 200f), 0f, 8f);
            dragon.GetComponent<Rigidbody>().position = dragon.Model.Position;
            dragon.transform.position = dragon.Model.Position;
            float lowest = float.MaxValue;
            for (float t = 0f; t < 8f && dragon.IsFlying; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                if (Physics.Raycast(dragon.Model.Position, Vector3.down, out var hit, 50f, ~0, QueryTriggerInteraction.Ignore))
                    lowest = Mathf.Min(lowest, hit.distance);
            }
            Assert.Less(lowest, clearance + 0.3f, "땅에 내려앉지 않음");
            Assert.GreaterOrEqual(lowest, clearance - 0.05f, $"몸이 땅에 묻힘 (가장 낮을 때 {lowest:0.00} m, 발끝 높이 {clearance:0.00} m)");
        }

        /// <summary>드래곤 모델에서 가장 낮은 점의 높이 (날개·꼬리 빼고, 보이는 메시만)</summary>
        static float LowestPoint(Transform dragon)
        {
            var model = dragon.Find("Model");
            float min = float.MaxValue;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled) continue;
                bool skip = false;
                for (var t = r.transform; t && t != model; t = t.parent)
                    if (t.name.StartsWith("Wing") || t.name.StartsWith("Tail")) skip = true;
                if (skip) continue;
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                foreach (var v in mesh.vertices) min = Mathf.Min(min, r.transform.TransformPoint(v).y);
            }
            return min;
        }
    }
}
