using System.Linq;
using DragonRecipe.Care;
using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class NestSiteTests
    {
        static readonly Vector3 HomeFloor = new Vector3(0f, 24f, -22f);

        [Test]
        public void FirstSite_IsHome_AndTiersClimbWithDistance()
        {
            var all = NestCatalog.All;
            Assert.AreEqual(NestCatalog.HomeId, all[0].id);
            Assert.IsTrue(all[0].IsHome);
            float last = -1f;
            for (int i = 0; i < all.Count; i++)
            {
                Assert.AreEqual(i, all[i].tier, all[i].id);
                float d = all[i].FlatDistance(HomeFloor);
                Assert.Greater(d, last, "먼 둥지일수록 고향에서 멀어야 한다: " + all[i].id);
                last = d;
            }
        }

        [Test]
        public void Griffins_OnlyFromTheMiddleNests()
        {
            foreach (var s in NestCatalog.All)
            {
                if (s.tier < 2) Assert.AreEqual(0, s.griffins, s.id + ": 초반 둥지에는 그리핀이 없다");
                else Assert.Greater(s.griffins, 0, s.id);
            }
        }

        [Test]
        public void FartherNests_AreRarerAndMoreDangerous()
        {
            var all = NestCatalog.All;
            for (int i = 2; i < all.Count; i++)
            {
                var near = all[i - 1];
                var far = all[i];
                Assert.Greater(far.rareScale, near.rareScale, far.id);
                Assert.Greater(far.damageScale, near.damageScale, far.id);
                Assert.GreaterOrEqual(far.griffins, near.griffins, far.id);
                Assert.GreaterOrEqual(far.hunterGroups, near.hunterGroups, far.id);
                Assert.GreaterOrEqual(far.griffinSpeedScale, near.griffinSpeedScale, far.id);
            }
        }

        [Test]
        public void RemoteNests_HaveTheirOwnAnimals()
        {
            Assert.IsNull(NestCatalog.Home.WeightOf("rabbit"), "고향은 먹이 에셋의 기본 비율");
            var remote = NestCatalog.All.Where(s => !s.IsHome).ToList();
            foreach (var s in remote)
            {
                Assert.IsNotEmpty(s.foods, s.id);
                Assert.IsTrue(s.foods.All(f => f.weight > 0f), s.id);
                Assert.AreEqual(0f, s.WeightOf("cow"), s.id + ": 가축은 야생으로 나오지 않는다");
            }
            // 둥지마다 사는 동물 구성이 다르다
            for (int i = 0; i < remote.Count; i++)
                for (int j = i + 1; j < remote.Count; j++)
                    Assert.IsFalse(remote[i].foods.Select(f => f.id).OrderBy(x => x)
                        .SequenceEqual(remote[j].foods.Select(f => f.id).OrderBy(x => x)), remote[i].id + " / " + remote[j].id);
            // 달사슴은 가장 먼 둥지에만
            var moon = remote.Where(s => s.WeightOf("moon_deer") > 0f).ToList();
            Assert.AreEqual(1, moon.Count);
            Assert.AreEqual(remote.Max(s => s.tier), moon[0].tier);
        }

        [Test]
        public void RemoteNest_FacesItsAnimalArea()
        {
            foreach (var s in NestCatalog.All.Where(s => !s.IsHome))
            {
                var toArea = new Vector3(s.areaCenter.x - s.nestFloor.x, 0f, s.areaCenter.z - s.nestFloor.z);
                Assert.AreEqual(NestCatalog.NestToArea, toArea.magnitude, 0.01f, s.id);
                Assert.Greater(Vector3.Dot(toArea.normalized, s.Forward), 0.999f, s.id);
                Assert.Greater(s.nestFloor.y, 0f, s.id);
            }
        }

        [Test]
        public void OnlyDiscoveredNests_CanBePicked()
        {
            var st = new NestState();
            Assert.IsTrue(NestLogic.IsDiscovered(st, NestCatalog.HomeId));
            Assert.IsFalse(NestLogic.Select(st, "mist_forest"), "못 찾은 둥지는 고를 수 없다");
            Assert.AreEqual(NestCatalog.HomeId, NestLogic.Current(st).id);

            Assert.IsTrue(NestLogic.Discover(st, "mist_forest"));
            Assert.IsFalse(NestLogic.Discover(st, "mist_forest"), "두 번 찾지 않는다");
            Assert.IsFalse(NestLogic.Discover(st, "no_such_nest"));
            Assert.IsTrue(NestLogic.Select(st, "mist_forest"));
            Assert.AreEqual("mist_forest", NestLogic.Current(st).id);
            Assert.AreEqual(2, NestLogic.DiscoveredCount(st));
        }

        [Test]
        public void Current_FallsBackToHome()
        {
            Assert.AreEqual(NestCatalog.HomeId, NestLogic.Current(null).id);
            Assert.AreEqual(NestCatalog.HomeId, NestLogic.Current(new NestState { current = "" }).id);
            Assert.AreEqual(NestCatalog.HomeId, NestLogic.Current(new NestState { current = "nowhere" }).id);
            // 저장에 고른 둥지가 남아 있어도 찾은 목록에 없으면 고향
            Assert.AreEqual(NestCatalog.HomeId, NestLogic.Current(new NestState { current = "moon_highland" }).id);
        }

        [Test]
        public void FindNear_OnlyUndiscoveredNestsInRange()
        {
            var st = new NestState();
            var lake = NestCatalog.Find("mirror_lake");
            Assert.IsNull(NestLogic.FindNear(st, HomeFloor));
            var above = lake.nestFloor + new Vector3(10f, 80f, 0f); // 높이는 상관없다 (수평 거리)
            Assert.AreEqual("mirror_lake", NestLogic.FindNear(st, above)?.id);
            var outside = lake.nestFloor + new Vector3(lake.discoverRadius + 5f, 0f, 0f);
            Assert.IsNull(NestLogic.FindNear(st, outside));
            NestLogic.Discover(st, "mirror_lake");
            Assert.IsNull(NestLogic.FindNear(st, above), "이미 찾은 둥지는 다시 찾지 않는다");
        }

        // 성장 단계별 최고 속도 (Data/Stage_*.asset의 maxSpeed)
        const float HatchlingSpeed = 25f, JuvenileSpeed = 45f, AdultSpeed = 75f;

        [Test]
        public void StormWalls_GateNestsByGrowth()
        {
            Assert.IsFalse(NestCatalog.Home.HasStorm);
            var remote = NestCatalog.All.Where(s => !s.IsHome).ToList();
            Assert.IsTrue(remote.All(s => s.HasStorm));
            for (int i = 1; i < remote.Count; i++)
            {
                Assert.Greater(remote[i].stormWind, remote[i - 1].stormWind, remote[i].id);
                Assert.Greater(remote[i].stormWidth, remote[i - 1].stormWidth, remote[i].id);
            }
            var forest = NestCatalog.Find("mist_forest");
            var lake = NestCatalog.Find("mirror_lake");
            var ember = NestCatalog.Find("ember_peak");
            var moon = NestCatalog.Find("moon_highland");
            Assert.Less(forest.stormWind, HatchlingSpeed, "가까운 숲은 해츨링도 뚫는다");
            Assert.Greater(lake.stormWind, HatchlingSpeed, "거울 호수는 해츨링이 못 뚫는다");
            Assert.Less(lake.stormWind, JuvenileSpeed);
            Assert.Greater(ember.stormWind, JuvenileSpeed, "불꽃 봉우리는 유체가 못 뚫는다");
            Assert.Less(moon.stormWind, AdultSpeed, "성체는 가장 먼 둥지까지 갈 수 있다");
            Assert.Greater(moon.stormWind, ember.stormWind);
        }

        [Test]
        public void StormWind_PushesOutward_OnlyInsideTheBelt()
        {
            var lake = NestCatalog.Find("mirror_lake");
            var c = lake.areaCenter;
            Assert.AreEqual(Vector3.zero, lake.WindAt(c), "구역 안은 고요하다");
            Assert.AreEqual(Vector3.zero, lake.WindAt(lake.nestFloor), "둥지 바위산은 장벽 안쪽");
            Assert.AreEqual(Vector3.zero, lake.WindAt(c + Vector3.right * (lake.StormOuter + 5f)));
            var mid = c + Vector3.right * (lake.stormInner + lake.stormWidth * 0.5f) + Vector3.up * 50f;
            var w = lake.WindAt(mid);
            Assert.AreEqual(lake.stormWind, w.x, 0.01f, "띠 가운데에서 바깥쪽으로 가장 세다");
            Assert.AreEqual(-lake.stormDown, w.y, 0.01f);
            Assert.AreEqual(1f, lake.StormStrength(mid), 1e-4f);
            var edge = c + Vector3.right * (lake.stormInner + lake.stormWidth * 0.05f);
            Assert.Less(lake.StormStrength(edge), 0.3f, "가장자리는 약하다");
        }

        [Test]
        public void Nests_AreFarApart_AndStormsDoNotOverlap()
        {
            var all = NestCatalog.All;
            foreach (var s in all.Where(s => !s.IsHome))
                Assert.AreEqual(0f, NestLogic.WindAt(HomeFloor + Vector3.up * 30f).magnitude, 1e-4f, "고향 둘레에 바람이 없다");
            for (int i = 1; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                {
                    float d = all[i].FlatDistanceToArea(all[j].areaCenter);
                    Assert.Greater(d, all[i].StormOuter + all[j].StormOuter, all[i].id + " / " + all[j].id);
                }
            for (int i = 1; i < all.Count; i++)
            {
                float hop = new Vector2(all[i].nestFloor.x - all[i - 1].nestFloor.x, all[i].nestFloor.z - all[i - 1].nestFloor.z).magnitude;
                Assert.Greater(hop, 1000f, all[i].id + ": 둥지 사이는 1km 넘게 떨어져 있다");
            }
            foreach (var s in all)
                Assert.Less(s.FlatDistanceToArea(Vector3.zero) + s.StormOuter, 5000f, s.id + ": 넓힌 땅(10km) 안");
        }

        [Test]
        public void FlightModel_IsCarriedByWind()
        {
            var calm = new DragonRecipe.Flight.FlightModel(new DragonRecipe.Flight.FlightParams());
            var windy = new DragonRecipe.Flight.FlightModel(new DragonRecipe.Flight.FlightParams());
            calm.Reset(new Vector3(0f, 100f, 0f), 0f, 20f);
            windy.Reset(new Vector3(0f, 100f, 0f), 0f, 20f);
            windy.Wind = new Vector3(0f, 0f, -30f);
            for (int i = 0; i < 50; i++)
            {
                calm.Step(0.02f, Vector2.zero);
                windy.Step(0.02f, Vector2.zero);
            }
            Assert.AreEqual(-30f, windy.Position.z - calm.Position.z, 0.05f, "맞바람만큼 뒤로 밀린다");
        }

        [Test]
        public void NewEgg_KeepsFoundNests()
        {
            var s = DragonState.CreateNew(new CareSettings(), System.DateTime.UtcNow);
            NestLogic.Discover(s.nests, "mist_forest");
            NestLogic.Select(s.nests, "mist_forest");
            var egg = CareLogic.HatchNewEgg(s, new CareSettings(), System.DateTime.UtcNow);
            Assert.IsTrue(NestLogic.IsDiscovered(egg.nests, "mist_forest"));
            Assert.AreEqual("mist_forest", NestLogic.Current(egg.nests).id);
        }
    }
}
