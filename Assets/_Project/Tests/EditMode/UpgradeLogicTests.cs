using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Farm;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Skills;
using DragonRecipe.Tribes;
using DragonRecipe.Upgrades;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class UpgradeLogicTests
    {
        readonly TribeSettings _ts = new TribeSettings();

        DragonState NewState(GrowthStage stage = GrowthStage.Adult)
        {
            var s = new DragonState { stage = stage };
            s.tribes = TribeLogic.CreateNew(_ts);
            return s;
        }

        static void Stock(DragonState s, FoodTrait t, int count, bool rare = false, float satiety = 10f)
        {
            for (int i = 0; i < count; i++)
                s.storage.Add(new StoredFood { id = t.ToString().ToLowerInvariant(), trait = t, satiety = satiety, rare = rare });
        }

        static UpgradeNode Node(string id) => UpgradeCatalog.Find(id);

        /// <summary>끝 레벨까지 배운 것으로 둔다</summary>
        static void Own(DragonState s, params string[] ids)
        {
            foreach (var id in ids)
                for (int l = s.upgrades.Level(id); l < UpgradeCatalog.Find(id).maxLevel; l++) s.upgrades.owned.Add(id);
        }

        static float Pow(float v, int n) => UnityEngine.Mathf.Pow(v, n);

        [Test]
        public void Clairvoyance_AddsWatchSlots_AndToggleKeepsNewestWithinSlots()
        {
            var s = NewState();
            Assert.AreEqual(0, UpgradeLogic.BonusOf(s, _ts).watchSlots);
            Assert.IsFalse(UpgradeLogic.ToggleWatch(s.upgrades, "rabbit", 0), "천리안 없으면 지정 못 함");

            s.upgrades.owned.Add("h_eye1");
            var b = UpgradeLogic.BonusOf(s, _ts);
            Assert.AreEqual(1, b.watchSlots);
            Assert.IsFalse(b.seeRare);
            Assert.IsTrue(UpgradeLogic.ToggleWatch(s.upgrades, "rabbit", 1));
            Assert.IsTrue(UpgradeLogic.IsWatched(s.upgrades, "rabbit", 1));
            // 칸이 하나뿐이면 새로 지정한 것이 밀어낸다
            Assert.IsTrue(UpgradeLogic.ToggleWatch(s.upgrades, "fish", 1));
            Assert.IsFalse(UpgradeLogic.IsWatched(s.upgrades, "rabbit", 1));
            Assert.IsTrue(UpgradeLogic.IsWatched(s.upgrades, "fish", 1));
            // 한 번 더 누르면 풀린다
            Assert.IsFalse(UpgradeLogic.ToggleWatch(s.upgrades, "fish", 1));
            Assert.AreEqual(0, s.upgrades.watched.Count);

            s.upgrades.owned.Add("h_eye2");
            s.upgrades.owned.Add("h_eye_rare");
            s.upgrades.owned.Add("h_eye_raid");
            b = UpgradeLogic.BonusOf(s, _ts);
            Assert.AreEqual(2, b.watchSlots);
            Assert.IsTrue(b.seeRare);
            Assert.IsTrue(b.seeRaiders);
            UpgradeLogic.ToggleWatch(s.upgrades, "rabbit", 2);
            UpgradeLogic.ToggleWatch(s.upgrades, "fish", 2);
            Assert.IsTrue(UpgradeLogic.IsWatched(s.upgrades, "rabbit", 2));
            Assert.IsTrue(UpgradeLogic.IsWatched(s.upgrades, "fish", 2));
            // 칸이 줄면 최근 것만
            Assert.IsFalse(UpgradeLogic.IsWatched(s.upgrades, "rabbit", 1));
            Assert.IsTrue(UpgradeLogic.IsWatched(s.upgrades, "fish", 1));
        }

        [Test]
        public void Clairvoyance_BranchesThreeWays()
        {
            int kids = 0;
            foreach (var n in UpgradeCatalog.All)
                if (n.requires.Length > 0 && n.requires[0] == "h_eye1") kids++;
            Assert.AreEqual(3, kids);
            Assert.AreEqual("h_quiet1", Node("h_eye1").requires[0]);
        }

        [Test]
        public void Catalog_IdsAreUnique_AndRequirementsExist()
        {
            var seen = new HashSet<string>();
            foreach (var n in UpgradeCatalog.All)
            {
                Assert.IsTrue(seen.Add(n.id), n.id);
                foreach (var req in n.requires) Assert.IsNotNull(UpgradeCatalog.Find(req), $"{n.id} → {req}");
                Assert.IsTrue(n.costs.Count > 0, $"{n.id}: 값이 없음");
                Assert.IsTrue(n.effects.Count > 0, $"{n.id}: 효과가 없음");
            }
        }

        [Test]
        public void Root_IsAvailable_ChildIsLockedUntilParentOwned()
        {
            var s = NewState();
            Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(Node("f_glide"), s, _ts));
            Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(Node("f_speed"), s, _ts));
            Stock(s, FoodTrait.Water, 2);
            Assert.IsTrue(UpgradeLogic.Buy(Node("f_glide"), s, _ts));
            Assert.AreEqual(UpgradeStatus.Owned, UpgradeLogic.StatusOf(Node("f_glide"), s, _ts));
            Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(Node("f_speed"), s, _ts));
        }

        [Test]
        public void LifeNest_HealChance_GrowsPerLevel()
        {
            var s = NewState();
            Assert.AreEqual(0f, UpgradeLogic.BonusOf(s, _ts).healChance);
            var expected = new[] { 0.2f, 0.5f, 0.9f }; // 레벨마다 커진다: 20 · 30 · 40%p
            for (int lv = 1; lv <= 3; lv++)
            {
                s.upgrades.owned.Add("n_heal");
                Assert.AreEqual(expected[lv - 1], UpgradeLogic.BonusOf(s, _ts).healChance, 1e-4f, $"{lv}레벨");
            }
        }

        [Test]
        public void Buy_Free_NeedsNoFood_ButKeepsTheOrder()
        {
            var s = NewState();
            Stock(s, FoodTrait.Fire, 1);
            Assert.IsFalse(UpgradeLogic.Buy(Node("f_glide"), s, _ts), "값이 모자람");
            Assert.IsTrue(UpgradeLogic.Buy(Node("f_glide"), s, _ts, free: true), "개발자 치트: 값 없이");
            Assert.AreEqual(1, s.storage.Count, "창고는 그대로");
            Assert.IsFalse(UpgradeLogic.Buy(Node("n_combine"), s, _ts, free: true), "선행 업그레이드가 없으면 무료여도 못 배움");
        }

        [Test]
        public void Buy_TakesCheapCommonFoodFirst_AndFailsWhenShort()
        {
            var s = NewState();
            var n = Node("n_storage1"); // 바람 2, 한 번만 배움
            Assert.AreEqual(1, n.maxLevel);
            Stock(s, FoodTrait.Wind, 1, rare: true, satiety: 30f);
            Stock(s, FoodTrait.Wind, 1, satiety: 20f);
            Assert.IsFalse(UpgradeLogic.CanAfford(n, new List<StoredFood> { s.storage[0] }));
            Stock(s, FoodTrait.Wind, 1, satiety: 5f);
            Stock(s, FoodTrait.Earth, 1);
            Assert.IsTrue(UpgradeLogic.Buy(n, s, _ts));
            // 희귀 먹이와 고기는 남는다
            Assert.AreEqual(2, s.storage.Count);
            Assert.IsTrue(s.storage.Exists(f => f.rare && f.trait == FoodTrait.Wind));
            Assert.IsTrue(s.storage.Exists(f => f.trait == FoodTrait.Earth));
            Assert.IsFalse(UpgradeLogic.Buy(n, s, _ts), "두 번은 못 배움");
        }

        [Test]
        public void RareFood_NeverPaysForUpgrades()
        {
            // R-407: 희귀 먹이는 값으로 쓰지 않는다. 흔한 먹이가 모자라면 희귀 먹이가 있어도 못 배운다
            var s = NewState();
            foreach (var id in new[] { "f_glide", "f_speed", "f_agility" }) s.upgrades.owned.Add(id);
            var n = Node("f_health"); // 고기 6, 첫 레벨 0.6배 = 4, 앞서 셋을 배워 x1.15 → 5
            int earth = UpgradeLogic.CostNow(n, n.costs[0], s);
            Assert.AreEqual(5, earth);
            Stock(s, FoodTrait.Earth, earth - 1);
            Stock(s, FoodTrait.Earth, 3, rare: true);
            Assert.AreEqual(earth - 1, UpgradeLogic.CountTrait(s.storage, FoodTrait.Earth), "희귀 먹이는 세지 않는다");
            Assert.IsFalse(UpgradeLogic.CanAfford(n, s));
            Stock(s, FoodTrait.Earth, 1);
            Assert.IsTrue(UpgradeLogic.Buy(n, s, _ts));
            Assert.AreEqual(3, s.storage.Count, "희귀 먹이 셋은 그대로 남는다");
            Assert.IsTrue(s.storage.TrueForAll(f => f.rare));
        }

        [Test]
        public void Catalog_HasNoRareCosts()
        {
            // R-407: 희귀 값이 있던 노드는 그 대신 원소 값이 올랐다 (f_health: 고기 4 + 희귀 1 → 고기 6)
            Assert.AreEqual(6, Node("f_health").costs[0].count);
        }

        [Test]
        public void StageGate_BlocksYoungDragon()
        {
            // 볼트 강화는 해츨링부터, 브레스 강화는 드레이크부터 (R-407)
            var s = NewState(GrowthStage.Hatchling);
            Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(Node("s_cooldown"), s, _ts));
            s.upgrades.owned.Add("s_cooldown");
            s.upgrades.owned.Add("s_charge");
            Assert.AreEqual(UpgradeStatus.Gated, UpgradeLogic.StatusOf(Node("s_breath_range"), s, _ts));
            s.stage = GrowthStage.Juvenile;
            Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(Node("s_breath_range"), s, _ts));
        }

        [Test]
        public void Fear_Rings_AndFlapCost_AddUp()
        {
            var s = NewState();
            var none = UpgradeLogic.BonusOf(s, _ts);
            Assert.AreEqual(1f, none.fearSpeed, 1e-4f);
            Assert.AreEqual(0f, none.ringBoost, 1e-4f, "바람 고리를 안 배웠으면 고리가 없다");
            Assert.IsFalse(none.hover, "정지 비행은 배워야 열린다");
            var hover = NewState();
            Own(hover, "f_hover");
            Assert.IsTrue(UpgradeLogic.BonusOf(hover, _ts).hover);
            Assert.AreEqual(0f, none.nestLift, 1e-4f);
            var high = NewState();
            Own(high, "n_storage1", "n_height");
            Assert.AreEqual(24f, UpgradeLogic.BonusOf(high, _ts).nestLift, 1e-3f, "둥지 높이는 6 · 8 · 10m");

            Own(s, "h_fear1", "f_rings1", "f_rings2", "f_thrift1", "f_agility", "f_agility2");
            var b = UpgradeLogic.BonusOf(s, _ts);
            Assert.AreEqual(0.94f * 0.93f * 0.92f, b.fearSpeed, 1e-3f, "드래곤 피어는 곱해진다 (드래곤 피어 줄 둘째 칸은 급강하 위압, R-347)");
            Assert.AreEqual(18f, b.ringBoost, 1e-3f, "폭풍의 문(1 · 2 · 3 m/s)은 바람 고리에 더해진다");
            Assert.AreEqual(4, b.ringCount, "다 배우면 고리 네 개");
            Assert.AreEqual(0, none.ringCount);
            var one = NewState();
            Own(one, "f_rings1");
            Assert.AreEqual(1, UpgradeLogic.BonusOf(one, _ts).ringCount, "한 번 배우면 고리 하나");
            one.upgrades.owned.Add("f_rings2");
            Assert.AreEqual(2, UpgradeLogic.BonusOf(one, _ts).ringCount, "배울 때마다 하나씩 더");

            var basic = new FlightParams();
            var p = FarmBuffs.Apply(basic, new[] { b.AsBuff() });
            Assert.Less(p.flapStaminaCost, basic.flapStaminaCost, "날갯짓이 스태미나를 덜 쓴다");
            Assert.AreEqual(basic.turnRate * 1.12f, p.turnRate, 1e-2f, "선회는 선회 줄에서 한 번만 오른다 (R-341)");
            Assert.AreEqual(basic.maxBank * 1.1f, p.maxBank, 1e-2f, "채찍 꼬리 3레벨: 최대 기울기");
            Assert.AreEqual(basic.pitchResponse * 1.1f, p.pitchResponse, 1e-2f, "코브라 기동 2레벨: 기수 반응");
            Assert.AreEqual(5f, b.turnSlingshot, 1e-4f, "채찍 꼬리 2 · 3레벨: 선회 탄력 3 + 2 m/s");
            Assert.IsTrue(b.cobra, "코브라 기동을 배웠다");
            Assert.AreEqual(basic.cobraStaminaCost * 0.7f, p.cobraStaminaCost, 1e-3f);
            Assert.AreEqual(basic.cobraSpeedKeep * 1.3f, p.cobraSpeedKeep, 1e-3f);
        }

        [Test]
        public void BodyMorphs_EndTurnAndRollLines()
        {
            var none = NewState();
            Own(none, "f_speed", "f_agility", "f_agility2", "f_roll1", "f_roll2");
            var nb = UpgradeLogic.BonusOf(none, _ts);
            Assert.IsFalse(nb.bladeFin);
            Assert.IsFalse(nb.spiralTips);
            Assert.AreEqual("f_agility2", UpgradeCatalog.Find("f_finblade").requires[0], "칼날 꼬리깃은 선회 줄 끝");
            Assert.AreEqual("f_roll2", UpgradeCatalog.Find("f_spiral").requires[0], "회오리 날개끝은 회전 줄 끝");
            var s = NewState();
            Own(s, "f_speed", "f_agility", "f_agility2", "f_roll1", "f_roll2", "f_finblade", "f_spiral");
            var b = UpgradeLogic.BonusOf(s, _ts);
            Assert.IsTrue(b.bladeFin, "칼날 꼬리깃을 배우면 꼬리 끝 칼날이 돋는다");
            Assert.IsTrue(b.spiralTips, "회오리 날개끝을 배우면 날개 끝 띠 깃이 돋는다");
            var before = FarmBuffs.Apply(new FlightParams(), new[] { nb.AsBuff() });
            var after = FarmBuffs.Apply(new FlightParams(), new[] { b.AsBuff() });
            Assert.AreEqual(before.turnRate * 1.1f, after.turnRate, 1e-2f, "선회 +10%");
        }

        [Test]
        public void ExtraWings_AddRearPair_AndFlyFaster()
        {
            var none = NewState();
            Own(none, "f_speed");
            Assert.IsFalse(UpgradeLogic.BonusOf(none, _ts).extraWings);
            var s = NewState();
            Own(s, "f_speed", "f_wings2");
            var b = UpgradeLogic.BonusOf(s, _ts);
            Assert.IsTrue(b.extraWings, "두 쌍의 날개를 배우면 뒷날개가 돋는다");
            var slow = FarmBuffs.Apply(new FlightParams(), new[] { UpgradeLogic.BonusOf(none, _ts).AsBuff() });
            var fast = FarmBuffs.Apply(new FlightParams(), new[] { b.AsBuff() });
            Assert.AreEqual(slow.maxSpeed * 1.12f, fast.maxSpeed, 1e-2f, "최고 속도 +12%");
            Assert.AreEqual(slow.flapThrust * 1.12f * 1.15f, fast.flapThrust, 1e-2f, "날갯짓 가속: 속도 +12%에 가속 +15%가 곱해진다");
            Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(UpgradeCatalog.Find("f_wings2"), NewState(), _ts), "속도 줄을 먼저 배운다");
            var halfway = NewState();
            Own(halfway, "f_speed", "f_rings1");
            Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(UpgradeCatalog.Find("f_wings2"), halfway, _ts),
                "두 쌍의 날개는 속도 줄 맨 끝: 폭풍의 문까지 배워야 열린다");
            Assert.AreEqual("f_rings2", UpgradeCatalog.Find("f_wings2").requires[0]);
        }

        [Test]
        public void RollUpgrades_SpeedUpBarrelRoll_FromSlowerStart()
        {
            var basic = new FlightParams();
            Assert.Less(basic.rollResponse, 300f, "처음 구르는 속도는 예전보다 느리다");
            Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(Node("f_roll1"), NewState(), _ts), "선회를 먼저 배워야 함");

            var s = NewState();
            s.upgrades.owned.AddRange(new[] { "f_glide", "f_speed", "f_agility" });
            Own(s, "f_roll1", "f_roll2");
            var p = FarmBuffs.Apply(basic, new[] { UpgradeLogic.BonusOf(s, _ts).AsBuff() });
            float roll = 1.11f * 1.13f * 1.15f; // 용오름은 하이 G 턴을 강화한다 (R-347)
            Assert.AreEqual(basic.rollResponse * roll, p.rollResponse, 1e-2f);
            Assert.AreEqual(basic.rollAcceleration * roll, p.rollAcceleration, 1e-2f);
            var t = UpgradeLogic.BonusOf(s, _ts).tricks;
            Assert.AreEqual(1.5f, t.highGPitchBonus, 1e-4f, "용오름: 기수 회전 2.5배");
            Assert.IsTrue(t.highGHandling, "3레벨: 급선회 감속 감소");
        }

        [Test]
        public void RunAndCrouchUpgrades_FasterLaunch_HigherJump()
        {
            var basic = new FlightParams();
            var s = NewState();
            Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(Node("f_run1"), s, _ts));
            s.upgrades.owned.Add("f_glide");
            Own(s, "f_run1", "f_run2", "f_crouch1", "f_crouch2");
            var p = FarmBuffs.Apply(basic, new[] { UpgradeLogic.BonusOf(s, _ts).AsBuff() });
            float run = 1.07f * 1.08f * 1.09f; // 맹렬한 돌진은 들판 착지로 바뀌었다 (R-347)
            float crouch = run; // 웅크린 맹수도 같은 크기
            Assert.AreEqual(basic.runTapAccel * run, p.runTapAccel, 1e-3f, "탭 한 번에 더 빨라진다");
            Assert.AreEqual(basic.launchMaxSpeed * run, p.launchMaxSpeed, 1e-3f, "더 빠르게 출발");
            Assert.AreEqual(basic.crouchFullTime / crouch, p.crouchFullTime, 1e-3f, "더 빨리 끝까지 웅크린다");
            Assert.AreEqual(basic.launchMaxPitch * crouch, p.launchMaxPitch, 1e-3f, "더 높은 각도로 뛴다");
            Assert.AreEqual(basic.runMaxSpeed * 1.1f, p.runMaxSpeed, 1e-3f, "달리기 최고 속도 (뒷다리 2레벨)");
            Assert.AreEqual(basic.launchMaxRise * 1.15f * 1.12f, p.launchMaxRise, 1e-3f, "도약 높이 (뒷다리 · 웅크린 맹수 3레벨)");
            Assert.AreEqual(basic.perfectJumpDistance * 1.15f * 1.25f, p.perfectJumpDistance, 1e-3f, "완벽한 도약 거리");
            var t = UpgradeLogic.BonusOf(s, _ts).tricks;
            Assert.AreEqual(2, t.reflights, "들판 착지: 처음 한 번, 3레벨에 두 번");
            Assert.AreEqual(4f, t.groundRest, 1e-4f);
            Assert.AreEqual(0.4f, t.launchOverflow, 1e-4f, "넘치는 스태미나 20% + 20%p");
            Assert.AreEqual(3f, t.launchBoost, 1e-4f);
            var first = NewState();
            first.upgrades.owned.AddRange(new[] { "f_glide", "f_run1", "f_run2" });
            Assert.AreEqual(1, UpgradeLogic.BonusOf(first, _ts).tricks.reflights, "다시 날기는 처음엔 한 번");
            Assert.AreEqual(0, UpgradeLogic.BonusOf(NewState(), _ts).tricks.reflights);
        }

        [Test]
        public void TribeGate_NeedsStanding_AndGoesDormantWhenRelationsSour()
        {
            var s = NewState();
            var n = Node("th_t2"); // 사람 2단: 호감도 40
            foreach (var id in new[] { "th_a1", "th_a2", "th_t1", "th_b1", "th_b2" }) s.upgrades.owned.Add(id);
            int before = UpgradeLogic.BonusOf(s, _ts).storageSlots;
            s.tribes.Get(Tribe.Human).reputation = 0f; // 0에서 시작
            Assert.AreEqual(UpgradeStatus.Gated, UpgradeLogic.StatusOf(n, s, _ts));
            s.tribes.Get(Tribe.Human).reputation = n.minReputation - 1f;
            Assert.AreEqual(UpgradeStatus.Gated, UpgradeLogic.StatusOf(n, s, _ts), "필요 호감도 바로 아래");
            s.tribes.Get(Tribe.Human).reputation = n.minReputation;
            Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(n, s, _ts));
            Stock(s, FoodTrait.Earth, 3);
            Stock(s, FoodTrait.Wind, 3);
            Assert.IsTrue(UpgradeLogic.Buy(n, s, _ts));
            Assert.AreEqual(before + 6, UpgradeLogic.BonusOf(s, _ts).storageSlots);

            s.tribes.Get(Tribe.Human).reputation = 0f; // 중립으로 내려가도 유지
            Assert.AreEqual(UpgradeStatus.Owned, UpgradeLogic.StatusOf(n, s, _ts));
            s.tribes.Get(Tribe.Human).reputation = _ts.waryAt - 1f;
            Assert.AreEqual(UpgradeStatus.Dormant, UpgradeLogic.StatusOf(n, s, _ts));
            Assert.Less(UpgradeLogic.BonusOf(s, _ts).storageSlots, before + 6, "잠든 동안 효과 없음");
            s.tribes.Get(Tribe.Human).reputation = 0f;
            Assert.AreEqual(before + 6, UpgradeLogic.BonusOf(s, _ts).storageSlots, "사이가 풀리면 다시 켜짐");
        }

        [Test]
        public void TribeTrunk_IsSkillSkillTier_ThreeTimes_WithSideBranches()
        {
            foreach (var prefix in new[] { "th", "to", "te" })
            {
                // 줄기: a1 · a2 · 1단 · b1 · b2 · 2단 · c1 · c2 · 3단
                string[] trunk = { "a1", "a2", "t1", "b1", "b2", "t2", "c1", "c2", "t3" };
                for (int i = 0; i < trunk.Length; i++)
                {
                    var n = Node($"{prefix}_{trunk[i]}");
                    Assert.IsNotNull(n, $"{prefix}_{trunk[i]}");
                    Assert.AreEqual((i + 1) % 3 == 0 ? (i + 1) / 3 : 0, n.tier, n.id);
                    if (i > 0) Assert.AreEqual($"{prefix}_{trunk[i - 1]}", n.requires[0], n.id);
                }
                // 필요 호감도: 줄기를 따라 계속 올라가고, 1단 우호 · 3단 숭배
                for (int i = 1; i < trunk.Length; i++)
                    Assert.Greater(Node($"{prefix}_{trunk[i]}").minReputation, Node($"{prefix}_{trunk[i - 1]}").minReputation, $"{prefix}_{trunk[i]}");
                Assert.Greater(Node($"{prefix}_a1").minReputation, 0f, "첫 스킬도 호감도를 올려야 열림");
                Assert.AreEqual(_ts.friendlyAt, Node($"{prefix}_t1").minReputation, 1e-3f);
                Assert.AreEqual(40f, Node($"{prefix}_t2").minReputation, 1e-3f);
                Assert.AreEqual(_ts.reveredAt, Node($"{prefix}_t3").minReputation, 1e-3f);
                // 곁가지는 갈라져 나온 칸보다 높다
                foreach (var n in UpgradeCatalog.All)
                    if (n.id.StartsWith(prefix + "_s"))
                        Assert.Greater(n.minReputation, Node(n.requires[0]).minReputation, n.id);

                int sides = 0;
                foreach (var n in UpgradeCatalog.All)
                    if (n.id.StartsWith(prefix + "_s")) sides++;
                Assert.GreaterOrEqual(sides, 3, "곁가지가 있어야 함");
            }
        }

        [Test]
        public void TribeTrunks_BranchOffTheCommonTree()
        {
            // 공통 가지의 첫 칸에서 종족 줄기와 공통 가지가 나뉜다
            var forks = new Dictionary<string, string> { { "te_a1", "f_glide" }, { "th_a1", "n_storage1" }, { "to_a1", "h_carry1" } };
            foreach (var kv in forks)
            {
                var a1 = Node(kv.Key);
                var fork = Node(kv.Value);
                Assert.AreEqual(kv.Value, a1.requires[0], kv.Key);
                Assert.IsFalse(fork.tribeGate, kv.Value);
                Assert.AreEqual(0, fork.requires.Length, $"{kv.Value}: 공통 가지의 첫 칸");

                // 공통 칸을 안 배웠으면 호감도가 있어도 잠겨 있고, 배우면 열린다
                var s = NewState();
                s.tribes.Get(a1.tribe).reputation = a1.minReputation;
                Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(a1, s, _ts), kv.Key);
                s.upgrades.owned.Add(fork.id);
                Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(a1, s, _ts), kv.Key);

                // 같은 칸에서 공통 가지도 계속 이어진다
                int common = 0;
                foreach (var n in UpgradeCatalog.All)
                    if (!n.tribeGate && n.requires.Length > 0 && n.requires[0] == fork.id) common++;
                Assert.Greater(common, 0, $"{kv.Value}: 공통 가지가 이어짐");
            }
            // 종족 노드는 더 이상 트리의 뿌리가 아니다
            foreach (var n in UpgradeCatalog.All)
                if (n.tribeGate) Assert.Greater(n.requires.Length, 0, n.id);
        }

        [Test]
        public void TribeSkills_StartLocked_ForEveryTribe_AndOpenAtSameReputation()
        {
            var s = NewState();
            foreach (var t in TribeLogic.All)
                Assert.AreEqual(0f, TribeLogic.Reputation(s.tribes, t), $"{t} 시작 호감도");
            Assert.AreEqual(0f, _ts.StartReputation(Tribe.Human));
            Assert.AreEqual(0f, _ts.StartReputation(Tribe.Orc));
            Assert.AreEqual(0f, _ts.StartReputation(Tribe.Elf));

            // 처음에는 어느 종족 스킬도 열려 있지 않다
            foreach (var n in UpgradeCatalog.All)
                if (n.branch == UpgradeBranch.Tribe)
                    Assert.AreNotEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(n, s, _ts), n.id);

            // 세 종족 모두 같은 호감도에서 첫 스킬이 열린다 (갈라져 나오는 공통 칸을 배운 뒤)
            float need = Node("th_a1").minReputation;
            foreach (var prefix in new[] { "th", "to", "te" })
            {
                var n = Node($"{prefix}_a1");
                Assert.AreEqual(need, n.minReputation, 1e-3f, n.id);
                s.upgrades.owned.Add(n.requires[0]);
                s.tribes.Get(n.tribe).reputation = need;
                Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(n, s, _ts), n.id);
            }

            // 배운 뒤에는 호감도가 0으로 돌아가도 켜져 있고, 경계까지 떨어지면 잠든다
            var a1 = Node("to_a1");
            s.upgrades.owned.Add(a1.id);
            s.tribes.Get(Tribe.Orc).reputation = 0f;
            Assert.AreEqual(UpgradeStatus.Owned, UpgradeLogic.StatusOf(a1, s, _ts));
            s.tribes.Get(Tribe.Orc).reputation = _ts.waryAt - 1f;
            Assert.AreEqual(UpgradeStatus.Dormant, UpgradeLogic.StatusOf(a1, s, _ts));
        }

        [Test]
        public void TribeTrunks_HaveMatchingValue_AndOwnStats()
        {
            string[] slots = { "a1", "a2", "s1", "t1", "b1", "s2", "b2", "t2", "c1", "s3", "s4", "c2", "t3" };
            var statsOf = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<string>>();
            foreach (var slot in slots)
            {
                int cost = -1, effects = -1;
                foreach (var prefix in new[] { "th", "to", "te" })
                {
                    var n = Node($"{prefix}_{slot}");
                    Assert.IsNotNull(n, $"{prefix}_{slot}");
                    int c = 0;
                    foreach (var k in n.costs) c += k.count;
                    // 같은 자리끼리 값(먹이 수)과 효과 수가 같다
                    if (cost < 0) { cost = c; effects = n.effects.Count; }
                    Assert.AreEqual(cost, c, $"{n.id} 값");
                    Assert.AreEqual(effects, n.effects.Count, $"{n.id} 효과 수");

                    if (!statsOf.TryGetValue(prefix, out var set)) statsOf[prefix] = set = new System.Collections.Generic.HashSet<string>();
                    foreach (var e in n.effects)
                    {
                        if (e.kind == UpgradeEffectKind.TimedOffering || e.kind == UpgradeEffectKind.OfferingInterval) continue;
                        set.Add(e.kind == UpgradeEffectKind.FlightStat ? e.stat.ToString() : e.kind.ToString());
                        // 효과 크기: 일반 스킬 3~10%, 단계 노드 10~30%
                        if (e.kind == UpgradeEffectKind.FlightStat || e.kind == UpgradeEffectKind.HungerDecay || e.kind == UpgradeEffectKind.PreyAwareness)
                        {
                            float pct = System.Math.Abs(e.value - 1f);
                            Assert.LessOrEqual(pct, n.tier > 0 ? 0.31f : 0.101f, $"{n.id} 효과가 너무 큼");
                        }
                    }
                }
            }

            // 종족마다 다루는 능력치가 겹치지 않는다 (개성)
            foreach (var a in statsOf)
            foreach (var b in statsOf)
            {
                if (string.CompareOrdinal(a.Key, b.Key) >= 0) continue;
                var common = new System.Collections.Generic.HashSet<string>(a.Value);
                common.IntersectWith(b.Value);
                Assert.IsEmpty(common, $"{a.Key} · {b.Key} 가 같은 능력치를 다룸: {string.Join(", ", common)}");
            }
        }

        [Test]
        public void TimedOffering_AddsToAltar_PerInterval_AndStopsWhenFull()
        {
            var s = NewState();
            foreach (var id in new[] { "th_a1", "th_a2", "th_t1" }) s.upgrades.owned.Add(id);
            var t0 = new System.DateTime(2026, 1, 1, 0, 0, 0, System.DateTimeKind.Utc);
            var bonus = UpgradeLogic.BonusOf(s, _ts);
            Assert.AreEqual(5f, bonus.offeringHours[(int)Tribe.Human], 0.001f);
            Assert.AreEqual(0f, bonus.offeringHours[(int)Tribe.Orc]);

            Assert.AreEqual(0, UpgradeLogic.TickOfferings(s, _ts, bonus, t0), "처음에는 세기 시작만");
            Assert.AreEqual(0, UpgradeLogic.TickOfferings(s, _ts, bonus, t0.AddHours(4.9)));
            Assert.AreEqual(2, UpgradeLogic.TickOfferings(s, _ts, bonus, t0.AddHours(11)), "5시간마다 하나");
            Assert.AreEqual(Tribe.Human, s.tribes.altar[0].from);
            Assert.AreEqual(_ts.OfferingFood(Tribe.Human), s.tribes.altar[0].foodId);

            // 넉넉한 제물: 25% 자주
            s.upgrades.owned.Add("th_b1");
            Assert.AreEqual(3.75f, UpgradeLogic.BonusOf(s, _ts).offeringHours[(int)Tribe.Human], 0.001f);

            // 오래 비워 둬도 제단 크기까지만
            UpgradeLogic.TickOfferings(s, _ts, bonus, t0.AddHours(1000));
            Assert.AreEqual(_ts.altarCapacity, s.tribes.altar.Count);

            // 사이가 틀어지면 멈춘다
            s.tribes.altar.Clear();
            s.tribes.Get(Tribe.Human).reputation = _ts.waryAt - 1f;
            var off = UpgradeLogic.BonusOf(s, _ts);
            Assert.AreEqual(0f, off.offeringHours[(int)Tribe.Human]);
            Assert.AreEqual(0, UpgradeLogic.TickOfferings(s, _ts, off, t0.AddHours(2000)));
        }

        [Test]
        public void Layout_PlacesEveryNode_WithoutOverlap_OutwardFromParent()
        {
            var all = UpgradeCatalog.All;
            var layout = UpgradeLayout.Build(all);
            foreach (var n in all) Assert.IsTrue(layout.positions.ContainsKey(n.id), n.id);

            for (int i = 0; i < all.Count; i++)
            {
                var a = layout[all[i].id];
                Assert.Greater(a.magnitude, 120f, $"{all[i].id}: 심장과 겹침");
                for (int j = i + 1; j < all.Count; j++)
                {
                    float d = UnityEngine.Vector2.Distance(a, layout[all[j].id]);
                    Assert.Greater(d, 100f, $"{all[i].id} 와 {all[j].id} 가 겹침 ({d:0})");
                }
                // 자식은 부모보다 바깥 고리
                if (all[i].requires.Length > 0)
                    Assert.Greater(a.magnitude, layout[all[i].requires[0]].magnitude, all[i].id);
            }
            // 엘프 줄기는 위쪽
            Assert.Greater(layout["te_a1"].y, 0f);
            Assert.AreEqual(0f, layout["te_a1"].x, 1f);
        }

        [Test]
        public void ExclusiveChoice_LocksTheOtherPath()
        {
            var s = NewState();
            foreach (var id in new[] { "s_cooldown", "s_charge", "s_burst", "s_breath_range", "s_breath_cost" }) s.upgrades.owned.Add(id);
            Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(Node("s_control"), s, _ts));
            var power = Node("s_power");
            Stock(s, FoodTrait.Fire, UpgradeLogic.CostNow(power, power.costs[0], s)); // 앞서 다섯을 배워 오른 값
            Assert.IsTrue(UpgradeLogic.Buy(power, s, _ts));
            Assert.AreEqual(UpgradeStatus.Excluded, UpgradeLogic.StatusOf(Node("s_control"), s, _ts));
            Stock(s, FoodTrait.Wind, 60);
            Assert.IsFalse(UpgradeLogic.Buy(Node("s_control"), s, _ts));
        }

        [Test]
        public void Bonus_AppliesToSkills_WithoutTouchingTheOriginal()
        {
            var s = NewState();
            Own(s, "s_cooldown", "s_charge", "s_burst", "s_breath_range", "s_power");
            var b = UpgradeLogic.BonusOf(s, _ts);
            var book = new SkillBook();
            var orb = b.Apply(book.fireOrb);
            Assert.AreNotSame(book.fireOrb, orb);
            Assert.AreEqual(book.fireOrb.maxCharges + 1, orb.maxCharges);
            // 주 효과는 레벨마다 커지고, 2 · 3레벨에 붙는 효과가 다른 스킬 수치에 더해진다
            Assert.AreEqual(book.fireOrb.cooldown * 0.93f * 0.91f * 0.89f * 0.95f, orb.cooldown, 1e-3f, "불씨 응축 · 작열 폭발 2레벨");
            Assert.AreEqual(book.fireOrb.burstRadius * 1.07f * 1.1f * 1.13f * 1.05f, orb.burstRadius, 1e-3f, "작열 폭발 · 불씨 응축 2레벨");
            Assert.AreEqual(book.fireOrb.damage * 1.06f * 1.06f, orb.damage, 1e-3f, "불씨 응축 3레벨 · 천리 숨결 3레벨 (파멸의 분노는 약점 공격, R-347)");
            Assert.AreEqual(0.6f, b.weakPoint, 1e-4f, "약점 공격 30% + 15%p + 15%p");
            Assert.AreEqual(book.fireOrb.effectDuration * 1.08f, orb.effectDuration, 1e-3f, "작열 폭발 3레벨");
            var breath = b.Apply(book.fireBreath);
            Assert.AreEqual(book.fireBreath.range * 1.06f * 1.08f * 1.1f, breath.range, 1e-3f, "천리 숨결");
            Assert.AreEqual(2, new SkillBook().fireOrb.maxCharges, "원본은 그대로");
            Assert.AreSame(book.fireOrb, new UpgradeBonus().Apply(book.fireOrb), "바뀌는 게 없으면 원본");
        }

        [Test]
        public void Bonus_FlightStats_GoThroughBuffs()
        {
            var s = NewState();
            s.upgrades.owned.Add("f_glide");
            s.upgrades.owned.Add("f_stamina1");
            var b = UpgradeLogic.BonusOf(s, _ts);
            var p = FarmBuffs.Apply(new FlightParams { maxStamina = 100f }, new[] { b.AsBuff() });
            Assert.AreEqual(107f, p.maxStamina, 1e-3f, "한 레벨");
            Assert.AreEqual(new FlightParams().staminaRegenDelay, p.staminaRegenDelay, 1e-5f, "2레벨 효과는 아직 없다");
            Own(s, "f_stamina1");
            p = FarmBuffs.Apply(new FlightParams { maxStamina = 100f }, new[] { UpgradeLogic.BonusOf(s, _ts).AsBuff() });
            Assert.AreEqual(100f * 1.07f * 1.08f * 1.09f, p.maxStamina, 1e-3f, "끝 레벨");
            Assert.AreEqual(new FlightParams().staminaRegenDelay * 0.8f, p.staminaRegenDelay, 1e-5f, "2레벨: 회복 대기 -20%");
            Assert.AreEqual(new FlightParams().perfectWindow * 1.2f, p.perfectWindow, 1e-5f, "3레벨: 날갯짓 박자 폭 +20%");
        }

        [Test]
        public void NestUpgrades_ChangeFarmAndStorage()
        {
            var s = NewState();
            s.upgrades.owned.Add("n_storage1");
            Stock(s, FoodTrait.Earth, 2);
            Stock(s, FoodTrait.Wind, 1);
            Assert.IsTrue(UpgradeLogic.Buy(Node("n_pen1"), s, _ts));
            Assert.AreEqual(1, s.farm.penUpgradeLevel);
            Stock(s, FoodTrait.Fire, 2);
            Stock(s, FoodTrait.Water, 2);
            Assert.IsTrue(UpgradeLogic.Buy(Node("n_combine"), s, _ts));
            Assert.AreEqual(1, s.farm.bonusCombineSlots);
            Assert.AreEqual(4, UpgradeLogic.BonusOf(s, _ts).storageSlots);
        }

        [Test]
        public void NewEgg_KeepsUpgrades()
        {
            var s = NewState();
            s.upgrades.owned.Add("f_glide");
            var next = CareLogic.HatchNewEgg(s, new CareSettings(), System.DateTime.UtcNow);
            Assert.IsTrue(next.upgrades.Has("f_glide"));
        }

        // ───────── 배울수록 비싸진다 ─────────

        [Test]
        public void CollectionUpgrades_AreTheGatheringOnes()
        {
            foreach (var id in new[] { "h_carry1", "h_claw1", "h_quiet1", "h_eye1", "h_eye_rare", "h_herd1", "h_herd2", "h_rare",
                         "n_storage1", "n_pen1", "n_garden2", "n_combine", "n_combine_fast1", "th_t1", "te_b1", "th_a2" })
                Assert.IsTrue(UpgradeLogic.IsCollection(Node(id)), id);
            foreach (var id in new[] { "f_glide", "f_speed", "f_health", "s_cooldown", "s_power", "h_lift", "h_fear1", "h_belly",
                         "h_eye_raid", "n_hunger", "n_heal", "th_a1", "to_t2", "te_t2" })
                Assert.IsFalse(UpgradeLogic.IsCollection(Node(id)), id);
        }

        [Test]
        public void PricedUpgrades_GetDearer_CollectionOnesDoNot()
        {
            var s = NewState();
            var speed = Node("f_speed"); // 불 2
            var storage = Node("n_storage2"); // 바람 2 · 물 2
            Assert.AreEqual(1f, UpgradeLogic.CostScale(speed, s.upgrades), 1e-5f);

            // 수집 업그레이드를 아무리 배워도 값이 오르지 않는다
            foreach (var id in new[] { "n_storage1", "n_pen1", "h_carry1", "h_herd1", "h_claw1" }) s.upgrades.owned.Add(id);
            Assert.AreEqual(0, UpgradeLogic.PricedOwnedCount(s.upgrades));
            Assert.AreEqual(1f, UpgradeLogic.CostScale(speed, s.upgrades), 1e-5f);

            // 강해지는 업그레이드는 하나 배울 때마다 오른다.
            // 첫 레벨 값이 1(불 2 × 0.6)이라 5%씩 오르면 11개(×1.55)는 배워야 반올림으로 2가 된다 (R-332)
            foreach (var id in new[] { "f_glide", "f_stamina1", "f_regen", "f_crouch1", "f_run1", "f_roll1", "f_agility",
                                       "f_stamina2", "f_agility2", "f_run2", "f_crouch2" }) s.upgrades.owned.Add(id);
            Assert.AreEqual(11, UpgradeLogic.PricedOwnedCount(s.upgrades));
            float scale = 1f + UpgradeCatalog.CostRisePerUpgrade * 11;
            Assert.AreEqual(scale, UpgradeLogic.CostScale(speed, s.upgrades), 1e-5f);
            int first = UpgradeLogic.LevelCount(speed, 2, 0); // 첫 레벨 값
            Assert.AreEqual(UpgradeLogic.ScaledCount(first, scale), UpgradeLogic.CostNow(speed, speed.costs[0], s));
            Assert.Greater(UpgradeLogic.CostNow(speed, speed.costs[0], s), first);

            // 수집 업그레이드 값은 그대로
            Assert.AreEqual(1f, UpgradeLogic.CostScale(storage, s.upgrades), 1e-5f);
            Assert.AreEqual(2, UpgradeLogic.CostNow(storage, storage.costs[0], s));
        }

        [Test]
        public void ScaledCount_RoundsAndNeverDropsBelowBase()
        {
            Assert.AreEqual(2, UpgradeLogic.ScaledCount(2, 1f));
            Assert.AreEqual(2, UpgradeLogic.ScaledCount(2, 1.16f), "작게 오르면 반올림으로 그대로");
            Assert.AreEqual(3, UpgradeLogic.ScaledCount(2, 1.32f));
            Assert.AreEqual(3, UpgradeLogic.ScaledCount(3, 0.5f), "줄지는 않는다");
        }

        [Test]
        public void Buy_PaysTheRaisedPrice()
        {
            var s = NewState();
            foreach (var id in new[] { "f_glide", "f_stamina1", "f_regen", "f_crouch1", "f_run1", "f_roll1", "f_agility" }) s.upgrades.owned.Add(id);
            var speed = Node("f_speed");
            int need = UpgradeLogic.CostNow(speed, speed.costs[0], s);
            Stock(s, FoodTrait.Fire, need - 1);
            Assert.IsFalse(UpgradeLogic.CanBuy(speed, s, _ts), "원래 값만큼으론 못 산다");
            Assert.IsFalse(UpgradeLogic.Buy(speed, s, _ts));
            Stock(s, FoodTrait.Fire, 2);
            Assert.IsTrue(UpgradeLogic.Buy(speed, s, _ts));
            Assert.AreEqual(1, s.storage.Count, "오른 값만큼 냈다");
        }

        [Test]
        public void FieldUpgrades_RaisePreyCountAndRareChance()
        {
            var s = NewState();
            var b = UpgradeLogic.BonusOf(s, _ts);
            Assert.AreEqual(1f, b.preyCount, 1e-5f);
            Assert.AreEqual(1f, b.preyRare, 1e-5f);
            Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(Node("h_herd1"), s, _ts), "억센 발톱 다음");

            Own(s, "h_carry1", "h_herd1", "h_herd2", "h_rare");
            b = UpgradeLogic.BonusOf(s, _ts);
            // 넓은 사냥터(주 효과) · 황금 사냥터 2레벨(동물 +4%). 풍요의 사냥터는 무르익는 들판 (R-347)
            Assert.AreEqual(1.06f * 1.08f * 1.1f * 1.04f, b.preyCount, 1e-4f);
            // 황금 사냥터(주 효과) · 넓은 사냥터 2레벨(+5%)
            Assert.AreEqual(1.11f * 1.15f * 1.19f * 1.05f, b.preyRare, 1e-4f);
            Assert.AreEqual(0.08f, b.ripenPerMinute, 1e-4f, "무르익는 들판: 1분에 5% + 3%p");
            Assert.AreEqual(0.5f, b.ripenCap, 1e-4f, "최대 25% + 25%p");
        }

        // ───────── 여러 번 배우기 ─────────

        [Test]
        public void CommonUpgrades_LevelUpThreeTimes_TribeOnesOnce()
        {
            foreach (var n in UpgradeCatalog.All)
            {
                if (n.branch == UpgradeBranch.Tribe) Assert.AreEqual(1, n.maxLevel, n.id);
                else if (n.maxLevel > 1) Assert.AreEqual(3, n.maxLevel, n.id);
            }
            foreach (var id in new[] { "f_glide", "f_speed", "s_cooldown", "n_hunger", "h_carry1", "h_claw1", "n_heal" })
                Assert.AreEqual(3, Node(id).maxLevel, id);
            foreach (var id in new[] { "n_storage1", "n_pen1", "n_combine", "s_charge", "f_rings1", "h_eye1" })
                Assert.AreEqual(1, Node(id).maxLevel, id);
        }

        [Test]
        public void LevelUp_StacksTheEffect_UntilMaxed()
        {
            var s = NewState();
            var glide = Node("f_glide"); // 물 2: 레벨별 0.6 · 0.8 · 1.0배
            for (int lv = 0; lv < 3; lv++)
            {
                Assert.IsTrue(UpgradeLogic.IsOpen(glide, s, _ts), "레벨 " + lv);
                Stock(s, FoodTrait.Water, UpgradeLogic.CostNow(glide, glide.costs[0], s));
                Assert.IsTrue(UpgradeLogic.Buy(glide, s, _ts), "레벨 " + lv);
                Assert.AreEqual(0, s.storage.Count);
                Assert.AreEqual(lv + 1, UpgradeLogic.LevelOf(glide, s.upgrades));
                // 첫 레벨만 배워도 다음 노드가 열린다
                Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(Node("f_speed"), s, _ts));
            }
            Assert.IsTrue(UpgradeLogic.IsMaxed(glide, s.upgrades));
            Stock(s, FoodTrait.Water, 10);
            Assert.IsFalse(UpgradeLogic.CanBuy(glide, s, _ts), "끝 레벨");
            Assert.IsFalse(UpgradeLogic.Buy(glide, s, _ts));
            Assert.AreEqual(1, UpgradeLogic.PricedOwnedCount(s.upgrades), "값 오름은 노드 수로 센다");

            var p = FarmBuffs.Apply(new FlightParams(), new[] { UpgradeLogic.BonusOf(s, _ts).AsBuff() });
            var basic = new FlightParams();
            Assert.AreEqual(basic.liftCoefficient * 1.06f * 1.07f * 1.08f, p.liftCoefficient, 1e-4f);
            Assert.AreEqual(basic.maxSinkSpeed * 0.92f, p.maxSinkSpeed, 1e-4f, "2레벨: 천천히 가라앉는다");
            Assert.AreEqual(basic.stallSpeed * 0.9f, p.stallSpeed, 1e-4f, "3레벨: 실속 속도가 낮아진다");
        }

        [Test]
        public void LevelCosts_StartLow_AndClimb()
        {
            var n = Node("f_health"); // 고기 4
            Assert.AreEqual(2, UpgradeLogic.LevelCount(n, 4, 0)); // 0.6배
            Assert.AreEqual(3, UpgradeLogic.LevelCount(n, 4, 1)); // 0.8배
            Assert.AreEqual(4, UpgradeLogic.LevelCount(n, 4, 2)); // 1.0배
            Assert.AreEqual(1, UpgradeLogic.LevelCount(n, 1, 0), "최소 1");
            var once = Node("n_storage2");
            Assert.AreEqual(2, UpgradeLogic.LevelCount(once, 2, 0), "한 번만 배우는 노드는 그대로");
        }

        [Test]
        public void OldSave_OwnedNodesBecomeMaxLevel()
        {
            var u = new UpgradeState();
            u.owned.AddRange(new[] { "f_glide", "n_storage1", "h_claw1" });
            Assert.IsTrue(UpgradeLogic.MigrateLevels(u));
            Assert.AreEqual(3, u.Level("f_glide"));
            Assert.AreEqual(1, u.Level("n_storage1"));
            Assert.AreEqual(3, u.Level("h_claw1"));
            Assert.IsFalse(UpgradeLogic.MigrateLevels(u), "한 번만 옮긴다");
            u.owned.Remove("f_glide");
            UpgradeLogic.MigrateLevels(u);
            Assert.AreEqual(2, u.Level("f_glide"), "옮긴 뒤로는 레벨을 건드리지 않는다");
        }

        [Test]
        public void WindRings_StandOneByOne_NorthFirst_UpToFour()
        {
            var half = new UnityEngine.Vector2(90f, 100f);
            Assert.AreEqual(0, DragonRecipe.Core.SpeedRings.Offsets(0, half).Count);
            var first = DragonRecipe.Core.SpeedRings.Offsets(1, half);
            Assert.AreEqual(1, first.Count, "한 번 배우면 하나만");
            Assert.AreEqual(100f, first[0].z, 1e-4f, "첫 고리는 북쪽");
            Assert.AreEqual(0f, first[0].x, 1e-4f);
            Assert.AreEqual(3, DragonRecipe.Core.SpeedRings.Offsets(3, half).Count);
            Assert.AreEqual(4, DragonRecipe.Core.SpeedRings.Offsets(9, half).Count, "많아야 동서남북 네 개");
        }

        [Test]
        public void WatchTargets_OnlyCaughtAnimals()
        {
            // R-361: 목표 동물은 도감에 모은(한 번이라도 잡은) 동물만
            var s = new DragonState();
            Assert.IsFalse(UpgradeLogic.CanWatch(s, "rabbit"), "못 잡아 본 동물");
            s.codexFoods.Add(new CodexFood { id = "rabbit", caught = 1 });
            s.codexFoods.Add(new CodexFood { id = "deer", caught = 0 });
            Assert.IsTrue(UpgradeLogic.CanWatch(s, "rabbit"));
            Assert.IsFalse(UpgradeLogic.CanWatch(s, "deer"), "도감에 있어도 잡은 적 없으면 안 된다");
            Assert.IsFalse(UpgradeLogic.CanWatch(s, ""));
            // 예전에 고른 못 잡은 동물은 비우고, 칸 자리는 그대로
            s.upgrades.watched = new System.Collections.Generic.List<string> { "deer", "rabbit", "boar" };
            Assert.IsTrue(UpgradeLogic.DropUnseenWatches(s));
            CollectionAssert.AreEqual(new[] { "", "rabbit", "" }, s.upgrades.watched);
            Assert.IsFalse(UpgradeLogic.DropUnseenWatches(s), "더 비울 게 없다");
        }

        [Test]
        public void WatchSigns_EachSlotHoldsItsOwnTarget()
        {
            var u = new UpgradeState();
            Assert.IsFalse(UpgradeLogic.SetWatch(u, 0, "rabbit", 0), "펫말이 없으면 못 정한다");
            Assert.IsTrue(UpgradeLogic.SetWatch(u, 0, "rabbit", 2));
            Assert.IsTrue(UpgradeLogic.SetWatch(u, 1, "deer", 2));
            Assert.AreEqual("rabbit", UpgradeLogic.WatchAt(u, 0));
            Assert.AreEqual("deer", UpgradeLogic.WatchAt(u, 1));
            Assert.IsTrue(UpgradeLogic.IsWatched(u, "rabbit", 2));
            Assert.IsTrue(UpgradeLogic.IsWatched(u, "deer", 2));

            Assert.IsTrue(UpgradeLogic.SetWatch(u, 1, "rabbit", 2), "다른 펫말로 옮기면");
            Assert.AreEqual("", UpgradeLogic.WatchAt(u, 0), "원래 펫말은 비워진다");
            Assert.AreEqual("rabbit", UpgradeLogic.WatchAt(u, 1));
            Assert.IsFalse(UpgradeLogic.IsWatched(u, "deer", 2));

            Assert.IsFalse(UpgradeLogic.SetWatch(u, 1, "rabbit", 2), "같은 동물을 다시 고르면 비운다");
            Assert.AreEqual("", UpgradeLogic.WatchAt(u, 1));
            Assert.IsFalse(UpgradeLogic.IsWatched(u, "", 2), "빈 펫말은 아무것도 지켜보지 않는다");
            Assert.AreEqual("", UpgradeLogic.WatchAt(u, 5));
        }

        // ───────── 레벨마다 커지고 다른 효과가 붙는다 (R-288) ─────────

        /// <summary>효과 하나의 크기: 배율이면 1에서 떨어진 정도(로그), 더하는 값이면 그 값</summary>
        static float Magnitude(UpgradeEffect e)
        {
            switch (e.kind)
            {
                case UpgradeEffectKind.SpeedRings:
                case UpgradeEffectKind.HealOnReturn:
                case UpgradeEffectKind.SnatchGust:
                case UpgradeEffectKind.ShadowFreeze:
                case UpgradeEffectKind.NestHeight:
                case UpgradeEffectKind.GardenRare:
                    return System.Math.Abs(e.value);
                default:
                    return System.Math.Abs(UnityEngine.Mathf.Log(e.value));
            }
        }

        static string KeyOf(UpgradeEffect e) => e.kind == UpgradeEffectKind.FlightStat ? "Stat." + e.stat : e.kind.ToString();

        /// <summary>
        /// 여러 번 배우는 공통 업그레이드는 같은 효과를 같은 크기로 되풀이하지 않는다.
        /// 개수가 하나씩 느는 것(펫 둥지 칸)만 예외
        /// </summary>
        [Test]
        public void LevelledUpgrades_GrowStronger_AndAddANewKindEachLevel()
        {
            var countLike = new HashSet<string> { "n_pet" };
            // 수치를 되풀이하지 않고 기술을 여는 노드 (R-339 · R-340 · R-341 · R-347): 첫 레벨에 기술을 주고 뒤 레벨은 그 기술의 크기·횟수·덤을 키운다.
            // 레벨마다 효과가 있는지만 보고, "주 효과가 커진다 · 레벨마다 새 종류" 규칙은 보지 않는다
            var techniques = new HashSet<string>
            {
                "f_stamina2", "f_tough2", "f_run2", "f_crouch2", "f_roll2", "f_thrift2", "h_carry2", "h_carry3",
                "h_quiet2", "h_fear2", "n_hunger", "h_herd2", "s_blast", "s_power", "n_combine_fast2",
                "f_agility", "f_agility2", "f_endure", "h_bigprey"
            };
            foreach (var n in UpgradeCatalog.All)
            {
                if (n.maxLevel <= 1 || countLike.Contains(n.id)) continue;
                Assert.IsNotNull(n.levelDesc, $"{n.id}: 레벨별 설명이 없음 (같은 효과를 되풀이함)");
                Assert.AreEqual(n.maxLevel, n.levelDesc.Length, n.id);
                for (int lv = 0; lv < n.maxLevel; lv++)
                    Assert.IsFalse(string.IsNullOrEmpty(n.DescAt(lv)), $"{n.id} {lv + 1}레벨 설명");

                // 레벨별 효과 묶음
                var byLevel = new List<UpgradeEffect>[n.maxLevel];
                for (int lv = 0; lv < n.maxLevel; lv++) byLevel[lv] = new List<UpgradeEffect>();
                foreach (var e in n.effects)
                {
                    Assert.GreaterOrEqual(e.level, 0, $"{n.id}: 모든 레벨에 똑같이 붙는 효과가 남아 있음");
                    Assert.Less(e.level, n.maxLevel, n.id);
                    byLevel[e.level].Add(e);
                }

                // 레벨마다 무언가 붙는다
                for (int lv = 0; lv < n.maxLevel; lv++) Assert.IsNotEmpty(byLevel[lv], $"{n.id} {lv + 1}레벨: 효과가 없음");
                if (techniques.Contains(n.id)) continue;

                // 주 효과: 모든 레벨에 있는 효과는 뒤 레벨일수록 크다
                var main = new HashSet<string>();
                foreach (var e in byLevel[0]) main.Add(KeyOf(e));
                for (int lv = 1; lv < n.maxLevel; lv++)
                {
                    var here = new HashSet<string>();
                    foreach (var e in byLevel[lv]) here.Add(KeyOf(e));
                    main.IntersectWith(here);
                }
                foreach (var key in main)
                {
                    float before = -1f;
                    for (int lv = 0; lv < n.maxLevel; lv++)
                    {
                        var e = byLevel[lv].Find(x => KeyOf(x) == key);
                        float m = Magnitude(e);
                        Assert.Greater(m, before, $"{n.id} {lv + 1}레벨 {key}: 앞 레벨보다 커야 함");
                        before = m;
                    }
                }

                // 2레벨부터는 앞 레벨에 없던 방식의 효과가 하나씩 붙는다 (개수만 느는 고리 노드는 고리 하나가 새 효과)
                if (n.id == "f_rings2") continue;
                var seen = new HashSet<string>();
                foreach (var e in byLevel[0]) seen.Add(KeyOf(e));
                for (int lv = 1; lv < n.maxLevel; lv++)
                {
                    bool fresh = false;
                    foreach (var e in byLevel[lv])
                        if (seen.Add(KeyOf(e))) fresh = true;
                    if (n.id == "n_height" || n.id == "n_heal") continue; // 높이·확률만 커지는 노드
                    Assert.IsTrue(fresh, $"{n.id} {lv + 1}레벨: 새 방식의 효과가 없음");
                }
            }
        }

        [Test]
        public void LevelOnlyEffects_ApplyOnlyOnceThatLevelIsLearned()
        {
            var basic = new FlightParams();
            var s = NewState();
            s.upgrades.owned.Add("f_glide");
            var speed = Node("f_speed");
            var p = new FlightParams[4];
            for (int lv = 0; lv <= 3; lv++)
            {
                p[lv] = FarmBuffs.Apply(basic, new[] { UpgradeLogic.BonusOf(s, _ts).AsBuff() });
                if (lv < 3) s.upgrades.owned.Add("f_speed");
            }
            // 1레벨: 최고 속도만
            Assert.AreEqual(basic.maxSpeed * 1.06f, p[1].maxSpeed, 1e-3f);
            Assert.AreEqual(basic.flapThrust * 1.06f, p[1].flapThrust, 1e-4f, "날갯짓 가속은 아직");
            Assert.AreEqual(basic.diveAcceleration, p[1].diveAcceleration, 1e-4f);
            // 2레벨: 날갯짓 가속이 붙는다
            Assert.AreEqual(basic.maxSpeed * 1.06f * 1.07f, p[2].maxSpeed, 1e-3f);
            Assert.AreEqual(basic.flapThrust * 1.06f * 1.07f * 1.1f, p[2].flapThrust, 1e-4f);
            Assert.AreEqual(basic.diveAcceleration, p[2].diveAcceleration, 1e-4f, "내리꽂기는 아직");
            // 3레벨: 내리꽂기 가속까지
            Assert.AreEqual(basic.maxSpeed * 1.06f * 1.07f * 1.08f, p[3].maxSpeed, 1e-3f);
            Assert.AreEqual(basic.diveAcceleration * 1.15f, p[3].diveAcceleration, 1e-4f);
            Assert.AreEqual(basic.diveMaxSpeedBonus * 1.15f, p[3].diveMaxSpeedBonus, 1e-4f);
            // 레벨이 오를수록 한 번에 붙는 최고 속도도 크다
            float gain1 = p[1].maxSpeed / p[0].maxSpeed, gain2 = p[2].maxSpeed / p[1].maxSpeed, gain3 = p[3].maxSpeed / p[2].maxSpeed;
            Assert.Less(gain1, gain2);
            Assert.Less(gain2, gain3);
            Assert.AreEqual("최고 속도 +6%", speed.DescAt(0));
            Assert.AreEqual(speed.levelDesc[2], speed.DescAt(9), "범위를 넘으면 끝 레벨");
        }

        [Test]
        public void OldSave_KeepsLearnedLevels_AndBuffStatNumbers()
        {
            // 예전 저장: id가 레벨 수만큼 들어 있다. id와 레벨 수가 그대로라 배운 단계가 유지된다
            var s = NewState();
            s.upgrades.levelsMigrated = true;
            s.upgrades.owned.AddRange(new[] { "f_glide", "f_glide", "h_carry1", "h_carry1", "h_carry1" });
            Assert.AreEqual(2, UpgradeLogic.LevelOf(Node("f_glide"), s.upgrades));
            Assert.AreEqual(3, UpgradeLogic.LevelOf(Node("h_carry1"), s.upgrades));
            Assert.IsTrue(UpgradeLogic.IsOpen(Node("f_glide"), s, _ts), "3레벨은 계속 배울 수 있다");
            Assert.IsFalse(UpgradeLogic.IsOpen(Node("h_carry1"), s, _ts), "끝 레벨");
            var p = FarmBuffs.Apply(new FlightParams(), new[] { UpgradeLogic.BonusOf(s, _ts).AsBuff() });
            Assert.AreEqual(new FlightParams().carryStrength * 1.06f * 1.07f * 1.08f, p.carryStrength, 1e-3f);

            // 저장된 버프(ActiveBuff)의 수치 번호가 밀리지 않는다: 새 수치는 맨 뒤에만 붙었다
            Assert.AreEqual(11, (int)BuffStat.Run);
            Assert.AreEqual(12, (int)BuffStat.Crouch);
            Assert.AreEqual(13, (int)BuffStat.Thrust);

            // 짐 무게는 수집 업그레이드 효과 (값이 오르지 않는다)
            Assert.IsTrue(UpgradeLogic.IsCollection(Node("h_carry1")));
            Assert.IsTrue(UpgradeLogic.IsCollection(Node("h_carry3")));
        }

        [Test]
        public void TurnLine_NeverRaisesTurnTwice()
        {
            // 선회 줄(채찍 꼬리 → 코브라 기동)에서 선회 배율은 첫 레벨 한 번만 붙는다
            int turnEffects = 0;
            foreach (var id in new[] { "f_agility", "f_agility2" })
                foreach (var e in UpgradeCatalog.Find(id).effects)
                    if (e.kind == UpgradeEffectKind.FlightStat && e.stat == BuffStat.Agility) turnEffects++;
            Assert.AreEqual(1, turnEffects);
        }

        [Test]
        public void Endure_CutsAirHungerAndEatFatigue()
        {
            var s = NewState();
            Own(s, "f_glide", "f_stamina1", "f_regen", "f_endure");
            var basic = new FlightParams { hungerStaminaLoss = 0.5f };
            var none = FarmBuffs.Apply(basic, new[] { UpgradeLogic.BonusOf(NewState(), _ts).AsBuff() });
            var p = FarmBuffs.Apply(basic, new[] { UpgradeLogic.BonusOf(s, _ts).AsBuff() });
            Assert.AreEqual(none.airFatiguePerSecond * 0.8f, p.airFatiguePerSecond, 1e-4f, "1레벨: 공중 피로 -20%");
            Assert.AreEqual(0.35f, p.hungerStaminaLoss, 1e-4f, "2레벨: 배고픔 피로 -30%");
            Assert.AreEqual(UnityEngine.Mathf.Min(1f, none.eatFatigueRecovery * 1.3f), p.eatFatigueRecovery, 1e-4f, "3레벨: 먹어서 풀리는 피로 +30%");
        }

        [Test]
        public void BigPrey_GrowsWildAnimals()
        {
            var none = NewState();
            Assert.AreEqual(1f, UpgradeLogic.BonusOf(none, _ts).preySize, 1e-4f);
            var s = NewState();
            Own(s, "h_carry1", "h_herd1", "h_bigprey");
            Assert.AreEqual(2f * 1.5f, UpgradeLogic.BonusOf(s, _ts).preySize, 1e-4f, "1레벨 +100%, 3레벨 +50%");
        }
    }
}
