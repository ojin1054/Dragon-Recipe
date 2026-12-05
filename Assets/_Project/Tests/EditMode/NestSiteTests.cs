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
            var all = NestCatalog.Main;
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
            foreach (var s in NestCatalog.Main)
            {
                if (s.tier < 2) Assert.AreEqual(0, s.griffins, s.id + ": 초반 둥지에는 그리핀이 없다");
                else Assert.Greater(s.griffins, 0, s.id);
            }
        }

        [Test]
        public void FartherNests_AreRarerAndMoreDangerous()
        {
            var all = NestCatalog.Main;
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
            var remote = NestCatalog.Main.Where(s => !s.IsHome).ToList();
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
            foreach (var s in NestCatalog.Main.Where(s => !s.IsHome))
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
            // R-363: 바람길이 있는 둥지는 바람길을 뚫고 안쪽에 들어선 순간 얻는다 (둥지까지 가지 않아도)
            Assert.IsTrue(lake.HasStorm);
            var justInside = lake.areaCenter + new Vector3(lake.stormInner - 5f, 30f, 0f);
            Assert.AreEqual("mirror_lake", NestLogic.FindNear(st, justInside)?.id, "바람길 안쪽에 들어서면 얻는다");
            var inBelt = lake.areaCenter + new Vector3(lake.stormInner + lake.stormWidth * 0.5f, 30f, 0f);
            Assert.IsNull(NestLogic.FindNear(st, inBelt), "바람길 띠 속에서는 아직");
            NestLogic.Discover(st, "mirror_lake");
            Assert.IsNull(NestLogic.FindNear(st, above), "이미 찾은 둥지는 다시 찾지 않는다");
        }

        // 성장 단계별 최고 속도 (Data/Stage_*.asset의 maxSpeed)
        const float HatchlingSpeed = 25f, JuvenileSpeed = 45f, AdultSpeed = 75f;

        [Test]
        public void StormWalls_GateNestsByGrowth()
        {
            Assert.IsFalse(NestCatalog.Home.HasStorm);
            var remote = NestCatalog.Main.Where(s => !s.IsHome).ToList();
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
            var quarter = c + Vector3.right * (lake.stormInner + lake.stormWidth * 0.25f);
            Assert.AreEqual(0.5f, lake.StormStrength(quarter), 0.01f, "가운데로 갈수록 세지는 봉우리 모양 (넓은 최대 구간 없음)");
            Assert.Less(NestStorm.JoltStamina(4), 4f, "난기류가 스태미나를 다 깎아 장벽을 못 넘게 하지 않는다");
        }

        [Test]
        public void Storm_Clears_OnceTheNestIsDiscovered()
        {
            var lake = NestCatalog.Find("mirror_lake");
            var mid = lake.areaCenter + Vector3.right * (lake.stormInner + lake.stormWidth * 0.5f) + Vector3.up * 50f;
            var s = new NestState();
            Assert.IsTrue(NestLogic.StormActive(s, lake));
            Assert.Greater(NestLogic.WindAt(s, mid).magnitude, 1f, "찾기 전에는 바람이 분다");
            Assert.AreSame(lake, NestLogic.StormAt(s, mid, out float k));
            Assert.AreEqual(1f, k, 1e-4f);

            NestLogic.Discover(s, lake.id);
            Assert.IsFalse(NestLogic.StormActive(s, lake));
            Assert.AreEqual(Vector3.zero, NestLogic.WindAt(s, mid), "등록한 둥지는 바람이 없다");
            Assert.IsNull(NestLogic.StormAt(s, mid, out k), "난기류도 없다");

            var moon = NestCatalog.Find("moon_highland");
            var moonMid = moon.areaCenter + Vector3.right * (moon.stormInner + moon.stormWidth * 0.5f);
            Assert.Greater(NestLogic.WindAt(s, moonMid).magnitude, 1f, "다른 둥지의 폭풍은 그대로");
            Assert.IsFalse(NestLogic.StormActive(s, NestCatalog.Home));
        }

        [Test]
        public void Nests_AreFarApart_AndStormsDoNotOverlap()
        {
            var all = NestCatalog.Main;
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
                Assert.Less(s.FlatDistanceToArea(Vector3.zero) + s.StormOuter, 10000f, s.id + ": 넓힌 땅(20km) 안");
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
        public void River_LinksDeepPools_WithANarrowChannel_Smoothly()
        {
            var nodes = new[]
            {
                new RiverNode(-70f, 35f), new RiverNode(-60f, 84f), new RiverNode(-40f, 140f, 31f),
                new RiverNode(8f, 192f), new RiverNode(60f, 260f, 33f), new RiverNode(140f, 365f)
            };
            var course = NestRivers.Course(nodes, 1207);
            Assert.Greater(course.Count, 40);
            foreach (var n in nodes)
                Assert.Less(course.Min(c => (c.pos - n.pos).magnitude), 0.01f, "웅덩이·굽이 점은 정확히 지난다");
            for (int i = 1; i < course.Count; i++)
            {
                float gap = (course[i].pos - course[i - 1].pos).magnitude;
                Assert.Less(gap, Mathf.Min(course[i].radius, course[i - 1].radius) * 1.2f, "이웃한 원이 넉넉히 겹쳐 물이 끊기지 않는다");
                Assert.Less(Mathf.Abs(course[i].radius - course[i - 1].radius), 6f, "폭이 갑자기 바뀌지 않는다 (웅덩이가 물길로 서서히 좁아진다)");
            }
            var pool = course.OrderBy(c => (c.pos - nodes[2].pos).magnitude).First();
            Assert.AreEqual(31f, pool.radius, 0.01f, "웅덩이 가운데는 지정한 크기");
            Assert.Less(course.Min(c => c.radius), NestRivers.Channel * 1.3f, "웅덩이 사이는 좁은 물길");
            Assert.GreaterOrEqual(course.Min(c => c.radius), NestRivers.Channel * 0.8f);

            var discs = NestRivers.Discs(course);
            float deepest = discs.Max(d => d.depth), shallowest = discs.Min(d => d.depth);
            Assert.Greater(deepest, 10f, "웅덩이는 깊다");
            Assert.Less(shallowest, 6f, "물길은 얕다");
            Assert.AreEqual(DragonRecipe.Flight.WaterRules.RiverDepth(31f), DragonRecipe.Flight.WaterRules.DepthAt(discs, nodes[2].pos), 0.5f, "웅덩이 가운데가 가장 깊다");
            Assert.IsTrue(NestRivers.IsRiver(NestRivers.Prefix + "_home_3"));
            Assert.IsFalse(NestRivers.IsRiver("Pond2"));
        }

        [Test]
        public void WaterField_JoinsCircles_WithRoundedCorners()
        {
            var a = new DragonRecipe.Food.PondArea { center = Vector3.zero, radiusX = 10f, radiusZ = 10f };
            var b = new DragonRecipe.Food.PondArea { center = new Vector3(16f, 0f, 0f), radiusX = 10f, radiusZ = 10f };
            var hard = new System.Collections.Generic.List<DragonRecipe.Food.PondArea> { a, b };
            Assert.Less(DragonRecipe.Flight.WaterField.Signed(hard, 8f, 0f), 0f, "겹친 자리는 물 안");
            Assert.Greater(DragonRecipe.Flight.WaterField.Signed(hard, 8f, 14f), 0f, "밖은 물이 아니다");
            Assert.AreEqual(-10f, DragonRecipe.Flight.WaterField.Signed(hard, 0f, 0f), 1e-3f, "가운데에서 물가까지 반지름만큼");
            Assert.Less(DragonRecipe.Flight.WaterField.Signed(hard, 8f, 9f, 5f), 0f, "넓히면(강가) 들어온다");

            // 두 원이 만나는 오목한 모서리 (8, 6): 원 그대로면 정확히 물가, 부드럽게 이으면 물 안쪽으로 메워진다
            Assert.AreEqual(0f, DragonRecipe.Flight.WaterField.Signed(hard, 8f, 6f), 0.01f);
            a.blend = b.blend = 3f;
            var soft = new System.Collections.Generic.List<DragonRecipe.Food.PondArea> { a, b };
            Assert.Less(DragonRecipe.Flight.WaterField.Signed(soft, 8f, 6f), -1f, "모서리가 둥글게 메워진다");
            Assert.Less(DragonRecipe.Flight.WaterField.Signed(soft, 8f, 6.8f), 0f);
            Assert.Greater(DragonRecipe.Flight.WaterField.Signed(soft, 8f, 12f), 0f, "멀리까지 번지지는 않는다");
            Assert.Greater(DragonRecipe.Flight.WaterRules.DepthAt(soft, new Vector3(8f, 0f, 6.8f)), 0f, "메운 자리도 물 판정이 같다 (얕은 물)");
            Assert.AreEqual(0f, DragonRecipe.Flight.WaterRules.DepthAt(soft, new Vector3(8f, 0f, 12f)), 1e-4f);
        }

        [Test]
        public void Barrier_WrapsTheStormBelt_AndScattersPieceByPiece()
        {
            foreach (var s in NestCatalog.Main.Where(s => !s.IsHome))
            {
                float r = NestBarrier.Radius(s);
                Assert.Greater(r, s.StormOuter, s.id + ": 돔이 폭풍 띠를 다 덮는다");
                Assert.Greater(r - NestBarrier.MistThickness(s), s.stormInner, s.id + ": 안개 층은 둥지 구역 안쪽까지 들어오지 않는다");
                foreach (var o in NestCatalog.Main.Where(o => o != s && !o.IsHome))
                    Assert.Greater(s.FlatDistanceToArea(o.areaCenter), r + NestBarrier.Radius(o), s.id + " / " + o.id + ": 돔끼리 겹치지 않는다");
                Assert.Greater(s.FlatDistanceToArea(NestCatalog.Home.areaCenter), r + 300f, s.id + ": 고향 구역에 닿지 않는다");
                Assert.Greater(r, s.FlatDistanceToArea(s.nestFloor) + 50f, "둥지 바위산이 보호막 안에 있다");
                Assert.AreEqual(NestBarrier.Height(s), NestBarrier.Point(r, NestBarrier.Height(s), 0f, Mathf.PI * 0.5f).y, 0.01f);
            }
            // 걷힐 때: 돔은 조각나지 않고 통째로 옅어지고, 바람은 휘감기며 짙어졌다가 사라진다
            Assert.AreEqual(1f, NestBarrier.DomeAlphaAt(0.5f), 1e-4f, "휘감기는 동안 돔은 그대로");
            Assert.AreEqual(0f, NestBarrier.DomeAlphaAt(NestBarrier.UnveilTime - 0.5f), 1e-4f, "끝나기 전에 다 사라진다");
            Assert.Greater(NestBarrier.WindAlphaAt(1.9f), NestBarrier.WindAlphaAt(0.1f), "바람이 휘감기며 짙어진다");
            Assert.AreEqual(0f, NestBarrier.WindAlphaAt(NestBarrier.UnveilTime - 0.3f), 1e-3f, "바람도 흩어져 사라진다");
            Assert.Greater(NestBarrier.WindAlphaAt(3.2f), NestBarrier.DomeAlphaAt(3.2f), "돔이 먼저 옅어지고 바람 줄기가 더 오래 남아 날아간다");
        }

        [Test]
        public void Sea_LiesEastOfHome_DeepAndClearOfNests()
        {
            Assert.IsTrue(NestSea.Contains(new Vector3(700f, 0f, 350f)), "바다 한가운데");
            Assert.IsFalse(NestSea.Contains(new Vector3(0f, 0f, 200f)), "고향 구역은 뭍");
            Assert.IsTrue(NestRivers.NearHomeWater(new Vector3(262f, 0f, 350f)), "고향 강 하구가 바다에 닿는다");
            Assert.IsTrue(NestRivers.NearHomeWater(new Vector3(-40f, 0f, 140f)), "고향 큰 웅덩이");
            Assert.IsFalse(NestRivers.NearHomeWater(new Vector3(0f, 0f, 60f), 5f), "뭍");
            Assert.AreEqual(NestSea.Depth, DragonRecipe.Flight.WaterRules.DepthAt(NestSea.Discs, new Vector3(730f, 0f, 300f)), 0.01f, "강·연못보다 깊다");
            foreach (var s in NestCatalog.Main)
            {
                Assert.IsFalse(NestSea.Contains(s.areaCenter, 100f), s.id + " 구역이 바다에 잠기지 않는다");
                Assert.IsFalse(NestSea.Contains(s.nestFloor, 100f), s.id);
            }
            var home = NestCatalog.Home;
            Assert.IsFalse(NestSea.Contains(home.areaCenter + new Vector3(home.areaSize.x * 0.5f, 0f, 0f), 30f), "고향 구역 동쪽 끝도 뭍");
            Assert.IsTrue(NestScatterLogic.Blocked(new Vector3(700f, 0f, 350f)), "바다에는 나무·바위를 놓지 않는다");
        }

        [Test]
        public void Shoreline_WobblesWithNoise_SameForDrawingAndForRules()
        {
            var smooth = new DragonRecipe.Food.PondArea { center = Vector3.zero, radiusX = 200f, radiusZ = 200f };
            var rough = smooth;
            rough.wobble = DragonRecipe.Food.PondArea.SeaWobble;
            // 해안선을 따라 돌면서 물가까지의 거리를 재면 매끈한 원은 늘 같고, 흔들린 해안은 들고 난다
            float min = float.MaxValue, max = float.MinValue;
            for (int a = 0; a < 360; a += 3)
            {
                var p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad)) * 200f;
                Assert.AreEqual(1f, DragonRecipe.Flight.WaterRules.Distance2(smooth, p), 1e-3f);
                float d = DragonRecipe.Flight.WaterRules.Distance2(rough, p);
                min = Mathf.Min(min, d);
                max = Mathf.Max(max, d);
                // 그리는 쪽(WaterField)과 판정(WaterRules)이 같은 물가를 본다
                Assert.AreEqual(d < 1f, DragonRecipe.Flight.WaterField.Signed(new[] { rough }, p.x, p.z) < 0f);
                Assert.AreEqual(d < 1f, rough.Contains(p));
            }
            Assert.Less(min, 0.95f, "어떤 곳은 물이 뭍 쪽으로 들어오고");
            Assert.Greater(max, 1.05f, "어떤 곳은 뭍이 물 쪽으로 나온다");
            Assert.Less(rough.Dist2(Vector3.zero), 0.01f, "가운데는 그대로 물");
            for (int k = 0; k < 200; k++)
                Assert.LessOrEqual(Mathf.Abs(DragonRecipe.Food.PondArea.Noise(k * 7.3f, k * -3.1f, 5f)), 1f);
        }

        [Test]
        public void RiverFish_FollowRiverLength_NotDiscCount()
        {
            var nodes = new[] { new RiverNode(0f, 0f), new RiverNode(0f, 300f) };
            var radii = NestRivers.Course(nodes, 3).Select(n => n.radius).ToList();
            int fish = DragonRecipe.Food.FishRules.StreamFish(radii);
            Assert.Greater(radii.Count, 40, "강 원판은 수십 개");
            Assert.GreaterOrEqual(fish, 4);
            Assert.LessOrEqual(fish, 14, "원판마다 몇 마리씩이 아니라 300 m 강에 몇 마리");
            Assert.AreEqual(0, DragonRecipe.Food.FishRules.StreamFish(new float[0]));
            Assert.AreEqual(2, DragonRecipe.Food.FishRules.LoneliestIndex(new[] { 4f, 1f, 90f, 30f }), "다른 물고기와 가장 먼 자리");
        }

        [Test]
        public void BarrierMist_IsAThickLayerInsideTheDome()
        {
            var site = NestCatalog.Find("mirror_lake");
            float r = NestBarrier.Radius(site), thick = NestBarrier.MistThickness(site);
            Assert.GreaterOrEqual(thick, 90f, "안개 층은 두껍다");
            Vector3 At(float fromCenter) => site.areaCenter + Vector3.right * fromCenter + Vector3.up * 30f;
            Assert.AreEqual(0f, NestBarrier.MistAt(site, At(r + 200f)), 1e-4f, "돔에서 멀면 맑다");
            float near = NestBarrier.MistAt(site, At(r + 100f));
            Assert.Greater(near, 0.1f, "돔에 닿기 한참 전부터 뿌예지기 시작한다");
            Assert.Less(near, 0.95f);
            Assert.Greater(NestBarrier.MistAt(site, At(r + 40f)), 0.98f, "돔 면에 닿기 전에 이미 다 짙다");
            // 보이는 거리: 다가갈수록 줄고, 다 짙어진 뒤에는 돔 면이 안개 너머에 있다 (벽이 보이지 않는다)
            Assert.AreEqual(1000f, NestBarrier.SightAt(site, At(r + 200f), 1000f), 1e-3f);
            Assert.Less(NestBarrier.SightAt(site, At(r + 100f), 1000f), NestBarrier.SightAt(site, At(r + 140f), 1000f));
            Assert.AreEqual(NestBarrier.MistSight, NestBarrier.SightAt(site, At(r + 40f), 1000f), 0.5f, "다 짙어져도 MistSight만큼은 보인다 (돔 면은 뿌연 막이 가린다)");
            Assert.AreEqual(NestBarrier.MistSight, NestBarrier.SightAt(site, At(r - thick * 0.5f), 1000f), 0.5f, "층 안에서는 가까운 것만 보인다");
            Assert.Greater(NestBarrier.MistAt(site, At(r - 2f)), 0.95f, "돔 면을 지날 때는 이미 짙다");
            Assert.Greater(NestBarrier.MistAt(site, At(r - thick * 0.5f)), 0.95f, "층 한가운데까지 짙게 이어진다");
            Assert.AreEqual(0f, NestBarrier.MistAt(site, At(r - thick - 20f)), 1e-3f, "층을 지나면 걷힌다");
            Assert.AreEqual(0f, NestBarrier.MistAt(site, site.nestFloor), 1e-3f, "둥지 자리는 맑다");
        }

        [Test]
        public void Dome_FadesAway_ButTheInsideNeverShowsThrough()
        {
            Assert.AreEqual(1f, NestBarrier.DomeAlphaFor(0f, 300f), 1e-4f, "멀리서는 불투명하다 (밖에서 안이 안 보인다)");
            Assert.Less(NestBarrier.DomeAlphaFor(0.99f, 50f), 0.07f, "들어서기 전에 거의 다 사라진다 (벽처럼 막지 않는다)");
            Assert.AreEqual(0f, NestBarrier.DomeAlphaFor(1f, -30f), 1e-4f, "안쪽에서는 보이지 않는다");
            // 다가오는 내내: 돔과 둥근 안개 막 둘을 겹쳐 지나온 빛이 6% 미만 → 옅어지는 사이로 안이 비치지 않는다
            for (float m = 0f; m <= 1f; m += 0.02f)
            {
                float through = (1f - NestBarrier.DomeAlphaFor(m, 80f)) * (1f - NestBarrier.VeilAlphaFor(m, 80f, 0.7f));
                Assert.Less(through, 0.06f, "안개 짙기 " + m);
            }
            Assert.AreEqual(1f, NestBarrier.VeilAlphaFor(1f, 0f, 0.7f), 1e-4f, "돔 면을 지나는 순간에는 막이 다 짙다");
            Assert.AreEqual(0.7f, NestBarrier.VeilAlphaFor(1f, -60f, 0.7f), 1e-4f, "안으로 들어오면 조금 옅어져 앞이 비친다");
        }

        [Test]
        public void CaveNest_IsASideNest_FoundOnlyDeepInsideALongCave()
        {
            var cave = NestCatalog.Find(NestCatalog.CaveId);
            Assert.IsNotNull(cave);
            Assert.IsTrue(cave.side, "큰 길에 들지 않는 곁가지 둥지");
            Assert.IsFalse(cave.HasStorm, "바람길은 없다");
            Assert.IsFalse(NestCatalog.Main.Contains(cave));
            Assert.IsTrue(NestCatalog.All.Contains(cave));

            // 굴은 길고 굽어 있다: 탐험하는 느낌
            Assert.Greater(NestCave.Length, 700f, "굴이 길게 이어진다");
            Assert.Greater(NestCave.Path.Max(p => p.x) - NestCave.Path.Min(p => p.x), 100f, "곧지 않고 굽이친다");
            Assert.GreaterOrEqual(NestCave.HalfWidth * 2f, 90f, "드래곤이 날 만큼 넓다");
            Assert.GreaterOrEqual(NestCave.Height, 70f);

            var st = new NestState();
            Assert.IsNull(NestLogic.FindNear(st, cave.nestFloor + Vector3.up * 300f), "산 위를 지나가는 것으로는 찍히지 않는다");
            Assert.AreSame(cave, NestLogic.FindNear(st, cave.nestFloor + Vector3.up * 14f), "맨 안쪽 방까지 들어와야 찍힌다");
            Assert.IsNull(NestLogic.FindNear(st, NestCave.ToWorld(cave, 0f, 20f, NestCave.MouthZ)), "입구에서는 아직 멀다");
            Assert.IsNull(NestLogic.FindNear(st, NestCave.ToWorld(cave, 0f, 20f, 200f)), "통로 중간에서도 아직");
            Assert.IsTrue(NestCave.Near(NestCave.ToWorld(cave, 60f, 0f, 400f)), "통로 둘레는 바위로 덮여 있다");
            Assert.IsFalse(NestCave.Near(cave.areaCenter), "굴 입구 앞 사냥 구역은 열린 들판");

            // 종유석·석순: 통로를 따라 여럿, 한 자리에 하나씩이라 반대쪽은 늘 비어 있다
            var spikes = NestCave.Spikes();
            Assert.GreaterOrEqual(spikes.Count, 15, "피해 날 종유석이 넉넉하다");
            Assert.IsTrue(spikes.Any(k => k.hanging) && spikes.Any(k => !k.hanging), "천장과 바닥 둘 다");
            foreach (var k in spikes)
            {
                var w = NestCave.ToWorld(cave, k.at.x, 0f, k.at.y);
                Assert.Less(NestCave.Distance(cave, w), NestCave.HalfWidth * 0.8f, "통로 안에 있다");
                Assert.Less(k.length, NestCave.Height * 0.65f, "위나 아래로 지나갈 틈이 남는다");
            }
            for (int i = 1; i < spikes.Count; i++)
                Assert.Greater(Vector2.Distance(spikes[i].at, spikes[i - 1].at), 20f, "서로 붙어 길을 막지 않는다");
            // 길목은 큰 길만 잇는다
            foreach (var stop in NestRouteLogic.Stops())
                Assert.IsFalse(stop.from.side || stop.to.side);
        }

        [Test]
        public void Nests_KeepAMinimumDistanceFromEachOther()
        {
            var all = NestCatalog.All;
            for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
                Assert.GreaterOrEqual(all[i].FlatDistance(all[j].nestFloor), NestCatalog.MinNestGap, all[i].id + " / " + all[j].id);
            // 바람길 돔끼리도 넉넉히 떨어져 있다
            var domes = NestCatalog.Main.Where(s => s.HasStorm).ToList();
            for (int i = 0; i < domes.Count; i++)
            for (int j = i + 1; j < domes.Count; j++)
                Assert.Greater(domes[i].FlatDistanceToArea(domes[j].areaCenter), NestBarrier.Radius(domes[i]) + NestBarrier.Radius(domes[j]) + 500f);
        }

        [Test]
        public void Arches_AreScattered_WithAHoleJustWideEnoughToFlyThrough_AndFoothillsRingTheMountains()
        {
            var arches = NestPeaks.All.Where(k => k.kind == PeakKind.Arch).ToList();
            Assert.GreaterOrEqual(arches.Count, 10, "바위 아치가 곳곳에 있다");
            // height = 구멍 반지름: 드래곤이 아슬아슬하게 지나갈 만큼 (6~11.5 m)
            Assert.IsTrue(arches.All(k => k.height >= 5.9f && k.height <= 11.6f));
            Assert.Greater(NestPeaks.ArchClearance, 1f, "구멍 아래가 땅에서 떠 있다");

            // 큰 산 발치에는 둔덕이 둘러 있다: 산자락 가까이에 언덕이 있는 산이 대부분이다
            var hills = NestPeaks.All.Where(k => k.kind == PeakKind.Hill).ToList();
            var mountains = NestPeaks.All.Where(k => k.kind == PeakKind.Mountain).ToList();
            int ringed = mountains.Count(m => hills.Any(h => Mathf.Abs(Vector3.Distance(h.pos, m.pos) - m.radius * 0.88f) < m.radius * 0.15f));
            Assert.GreaterOrEqual(ringed, mountains.Count * 2 / 3);
        }

        [Test]
        public void RingTrails_LineUpRoundStoneRingsAlongACurve()
        {
            var trails = NestPeaks.All.Where(k => k.kind == PeakKind.RingTrail).ToList();
            Assert.GreaterOrEqual(trails.Count, 4, "돌 고리 길이 여럿 있다");
            foreach (var k in trails)
            {
                Assert.IsTrue(k.Long);
                var rings = NestPeaks.RingsOf(k);
                Assert.GreaterOrEqual(rings.Count, 6, "고리가 연달아 선다");
                bool bends = false;
                for (int i = 0; i < rings.Count; i++)
                {
                    var r = rings[i];
                    // 고리는 길 자리 안에 들고, 바깥 테두리까지 길 폭을 넘지 않는다
                    Assert.LessOrEqual(Mathf.Abs(r.at.x) + r.hole * 1.72f, k.radius + 0.5f);
                    Assert.LessOrEqual(Mathf.Abs(r.at.z), k.length * 0.5f);
                    Assert.IsTrue(r.hole >= 5.9f && r.hole <= 13.5f, "드래곤이 빠져나갈 만한 구멍");
                    if (Mathf.Abs(r.yaw) > 8f) bends = true;
                    if (i + 1 >= rings.Count) continue;
                    // 이웃 고리는 몰려 있지 않고 넉넉히 떨어져 있지만, 다음 고리가 보일 만큼은 가깝다. 고리 사이에서 급하게 꺾이지 않는다
                    var next = rings[i + 1];
                    float gap = Vector3.Distance(r.at, next.at);
                    Assert.Greater(gap, 60f, "고리가 몰려 있지 않다");
                    Assert.Less(gap, 125f);
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(r.yaw, next.yaw)), 40f);
                    // 오르내림은 고리 사이에서 완만하다 (고리 하나를 빠져나와 다음 고리 높이로 무리 없이 날 수 있게)
                    Assert.Less(Mathf.Abs(next.CenterHeight - r.CenterHeight) / gap, 0.45f, "높낮이가 너무 가파르지 않다");
                }
                Assert.IsTrue(bends, "길이 굽어 있다");
                // 높낮이가 길을 따라 달라진다: 땅 가까이 선 고리와 기둥 위에 높이 얹힌 고리가 섞인다
                float low = rings.Min(r => r.lift), high = rings.Max(r => r.lift);
                Assert.Greater(high - low, 8f, "고리 높이가 달라진다");
                Assert.IsTrue(rings.Any(r => r.lift > NestPeaks.PillarFrom), "기둥에 얹힌 고리가 있다");
                Assert.IsTrue(rings.All(r => r.lift >= 0f && r.lift < NestPeaks.LiftMax + 3f));
                // 고리는 산·절벽 자락(실제로 퍼지는 범위까지)에 덮이지 않는다
                var others = NestPeaks.All.Where(o => o.kind != PeakKind.RingTrail).ToList();
                Assert.IsTrue(NestPeaks.TrailClear(k, others), "고리가 다른 지형 자락에 걸리지 않는다");
            }
        }

        [Test]
        public void Calderas_AreBluntWithACraterLake()
        {
            // 화구 테두리가 가장 높고, 가운데는 패여 있지만 산 높이의 대부분을 지킨다 (뭉툭한 산)
            Assert.AreEqual(1f, RockMesh.CalderaProfile(RockMesh.CraterRim), 0.02f);
            Assert.AreEqual(RockMesh.CraterFloor, RockMesh.CalderaProfile(0f), 0.001f);
            Assert.Less(RockMesh.CalderaProfile(0.1f), RockMesh.CalderaProfile(0.25f), "화구는 그릇 모양");
            Assert.AreEqual(0f, RockMesh.CalderaProfile(1f), 0.001f);
            // 호수 물높이는 화구 바닥보다 높고 테두리보다 낮다. 물가는 화구 안에 있다
            Assert.Greater(RockMesh.CraterLake, RockMesh.CraterFloor);
            Assert.Less(RockMesh.CraterLake, 0.95f);
            float shore = RockMesh.CraterLakeRadius(400f) / 400f;
            Assert.Less(shore, RockMesh.CraterRim);
            Assert.AreEqual(RockMesh.CraterLake, RockMesh.CalderaProfile(shore), 0.06f, "물가에서 땅 높이가 물높이쯤");

            var calderas = NestPeaks.All.Where(k => k.kind == PeakKind.Caldera).ToList();
            Assert.GreaterOrEqual(calderas.Count, 5, "화구호 산이 여럿 있다");
            Assert.IsTrue(calderas.All(k => k.radius >= 280f && k.height >= 250f), "넓고 높다");
        }

        [Test]
        public void Chains_LinkSeveralMountainsWithSaddles()
        {
            var chains = NestPeaks.All.Where(k => k.kind == PeakKind.Chain).ToList();
            Assert.GreaterOrEqual(chains.Count, 4, "산이 이어진 산줄기가 여럿 있다");
            foreach (var k in chains)
            {
                var peaks = NestPeaks.ChainPeaksOf(k);
                Assert.GreaterOrEqual(peaks.Count, 4, "봉우리 여럿이 이어진다");
                for (int i = 0; i < peaks.Count; i++)
                {
                    var c = peaks[i];
                    // 봉우리는 산줄기의 자리(길이·폭) 안에 든다
                    Assert.LessOrEqual(Mathf.Abs(c.at.y) + c.radius, k.length * 0.5f + 0.5f);
                    Assert.LessOrEqual(Mathf.Abs(c.at.x) + c.radius, k.radius + 0.5f);
                    if (i + 1 >= peaks.Count) continue;
                    var n = peaks[i + 1];
                    // 이웃 봉우리와 자락이 겹치고, 그 사이 고개는 땅까지 꺼지지 않으면서 두 봉우리보다 낮다
                    Assert.Less(Vector2.Distance(c.at, n.at), c.radius + n.radius);
                    var mid = (c.at + n.at) * 0.5f;
                    float saddle = RockMesh.ChainHeight(peaks, mid.x, mid.y, k.seed);
                    Assert.Greater(saddle, Mathf.Min(c.height, n.height) * 0.3f, "고개가 이어져 있다");
                    Assert.Less(saddle, Mathf.Max(c.height, n.height));
                }
                // 산줄기 밖은 땅속 (메시가 땅과 만나 끝난다)
                Assert.Less(RockMesh.ChainHeight(peaks, k.radius * 3f, 0f, k.seed), 0f);
            }
            Assert.IsTrue(chains.Any(k => NestPeaks.ChainPeaksOf(k).Any(c => c.caldera)), "화구호 봉우리가 섞인 산줄기도 있다");
        }

        [Test]
        public void Peaks_AreTall_WithRangesAndCliffs_ButKeepClearOfNestsVillagesWaterAndRoutes()
        {
            var peaks = NestPeaks.All;
            var mountains = peaks.Where(k => k.kind == PeakKind.Mountain).ToList();
            Assert.GreaterOrEqual(mountains.Count, 12, "산이 넉넉히 있다");
            Assert.Greater(mountains.Min(k => k.height), 280f, "산은 드래곤이 나는 높이보다 한참 높다");
            Assert.Greater(mountains.Max(k => k.height), 600f);
            var ranges = peaks.Where(k => k.kind == PeakKind.Range).ToList();
            Assert.GreaterOrEqual(ranges.Count, 4, "산맥이 있다");
            Assert.IsTrue(ranges.All(k => k.Long && k.length >= 1000f), "산맥은 길게 이어진다");
            var cliffs = peaks.Where(k => k.kind == PeakKind.Cliff).ToList();
            Assert.GreaterOrEqual(cliffs.Count, 12, "절벽이 곳곳에 있다");
            Assert.IsTrue(cliffs.All(k => k.Long));
            Assert.GreaterOrEqual(peaks.Count(k => k.kind == PeakKind.Hill), 40, "언덕이 넉넉히 있다");
            Assert.GreaterOrEqual(peaks.Count(k => k.kind == PeakKind.Butte), 12);

            var home = NestCatalog.Home;
            foreach (var k in peaks)
            {
                // 길쭉한 지형은 양 끝과 가운데를 본다
                float half = k.Long ? k.length * 0.5f - k.radius : 0f;
                foreach (float t in new[] { -half, 0f, half })
                {
                    var p = k.pos + k.Along * t;
                    Assert.IsFalse(NestRivers.NearHomeWater(p, k.radius), "물 위에 서지 않는다");
                    Assert.IsFalse(DragonRecipe.Tribes.TribeLands.Contains(p, DragonRecipe.Tribes.TribeLands.Radius + k.radius), "종족 땅을 비운다");
                    foreach (var s in NestCatalog.All.Where(s => !s.IsHome))
                        Assert.Greater(s.FlatDistance(p), 200f + k.radius, s.id + " 둥지 바위산을 덮지 않는다");
                    Assert.IsFalse(NestCave.Near(p, k.radius), "동굴을 덮지 않는다");
                    Assert.IsTrue(NestPeaks.Contains(p));
                    Assert.IsTrue(NestScatterLogic.Blocked(p), "산 위에는 나무·바위를 흩지 않는다");
                    Assert.Less(k.Distance(p), 0f);
                }
                Assert.Greater(k.Distance(k.pos + k.Along * (half + k.radius + 60f)), 50f, "자락 밖은 밖이다");
            }
            Assert.IsFalse(NestPeaks.Contains(home.areaCenter), "고향 구역 한가운데는 평지");
            Assert.AreEqual(1f, RockMesh.PeakProfile(0f), 1e-4f);
            Assert.AreEqual(0f, RockMesh.PeakProfile(1f), 1e-4f);
            Assert.Less(RockMesh.PeakProfile(0.5f), 0.5f, "꼭대기는 뾰족하고 자락은 완만하다");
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
