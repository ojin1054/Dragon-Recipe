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
                Assert.IsTrue(n.costs.Count > 0 || n.rareCost > 0, $"{n.id}: 값이 없음");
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
            for (int lv = 1; lv <= 3; lv++)
            {
                s.upgrades.owned.Add("n_heal");
                Assert.AreEqual(0.3f * lv, UpgradeLogic.BonusOf(s, _ts).healChance, 1e-4f, $"{lv}레벨");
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
        public void RareCost_NeedsRareFoodBeyondTraitCost()
        {
            var s = NewState();
            foreach (var id in new[] { "f_glide", "f_speed", "f_agility" }) s.upgrades.owned.Add(id);
            var n = Node("f_health"); // 고기 4 + 희귀 1. 첫 레벨은 고기 4 x 0.4 = 2 (앞서 셋을 배워 x1.24 → 반올림 2)
            int earth = UpgradeLogic.CostNow(n, n.costs[0], s);
            Assert.AreEqual(2, earth);
            Assert.AreEqual(1, UpgradeLogic.RareNow(n, s));
            Stock(s, FoodTrait.Earth, earth);
            Assert.IsFalse(UpgradeLogic.CanAfford(n, s));
            Stock(s, FoodTrait.Wind, 1, rare: true);
            Assert.IsTrue(UpgradeLogic.CanAfford(n, s));
            Assert.IsTrue(UpgradeLogic.Buy(n, s, _ts));
            Assert.AreEqual(0, s.storage.Count);
            // 다음 레벨은 희귀 값 없이 고기만
            Assert.AreEqual(0, UpgradeLogic.RareNow(n, s));
            Stock(s, FoodTrait.Earth, UpgradeLogic.CostNow(n, n.costs[0], s));
            Assert.IsTrue(UpgradeLogic.Buy(n, s, _ts));
            Assert.AreEqual(2, s.upgrades.Level("f_health"));
        }

        [Test]
        public void StageGate_BlocksYoungDragon()
        {
            var s = NewState(GrowthStage.Hatchling);
            Assert.AreEqual(UpgradeStatus.Gated, UpgradeLogic.StatusOf(Node("s_cooldown"), s, _ts));
            s.stage = GrowthStage.Juvenile;
            Assert.AreEqual(UpgradeStatus.Available, UpgradeLogic.StatusOf(Node("s_cooldown"), s, _ts));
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
            Assert.AreEqual(24f, UpgradeLogic.BonusOf(high, _ts).nestLift, 1e-3f, "둥지 높이는 레벨마다 8m씩");

            Own(s, "h_fear1", "h_fear2", "f_rings1", "f_rings2", "f_thrift1", "f_agility", "f_agility2");
            var b = UpgradeLogic.BonusOf(s, _ts);
            Assert.AreEqual(Pow(0.96f, 6), b.fearSpeed, 1e-3f, "드래곤 피어는 곱해진다");
            Assert.AreEqual(18f, b.ringBoost, 1e-3f, "거센 고리는 바람 고리에 더해진다");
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
            Assert.AreEqual(basic.turnRate * Pow(1.05f, 6), p.turnRate, 1e-2f, "선회 업그레이드 두 개(각 3레벨)가 곱해진다");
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
            Assert.AreEqual(basic.rollResponse * Pow(1.1f, 6), p.rollResponse, 1e-2f);
            Assert.AreEqual(basic.rollAcceleration * Pow(1.1f, 6), p.rollAcceleration, 1e-2f);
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
            float m = Pow(1.05f, 6);
            Assert.AreEqual(basic.runTapAccel * m, p.runTapAccel, 1e-3f, "탭 한 번에 더 빨라진다");
            Assert.AreEqual(basic.launchMaxSpeed * m, p.launchMaxSpeed, 1e-3f, "더 빠르게 출발");
            Assert.AreEqual(basic.crouchFullTime / m, p.crouchFullTime, 1e-3f, "더 빨리 끝까지 웅크린다");
            Assert.AreEqual(basic.launchMaxPitch * m, p.launchMaxPitch, 1e-3f, "더 높은 각도로 뛴다");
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
                int cost = -1, rare = -1, effects = -1;
                foreach (var prefix in new[] { "th", "to", "te" })
                {
                    var n = Node($"{prefix}_{slot}");
                    Assert.IsNotNull(n, $"{prefix}_{slot}");
                    int c = 0;
                    foreach (var k in n.costs) c += k.count;
                    // 같은 자리끼리 값(먹이 수 · 희귀 수)과 효과 수가 같다
                    if (cost < 0) { cost = c; rare = n.rareCost; effects = n.effects.Count; }
                    Assert.AreEqual(cost, c, $"{n.id} 값");
                    Assert.AreEqual(rare, n.rareCost, $"{n.id} 희귀");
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
            Stock(s, FoodTrait.Fire, 4); // 불 3이 앞서 다섯을 배워 올라 4
            Stock(s, FoodTrait.Fire, 1, rare: true);
            Assert.IsTrue(UpgradeLogic.Buy(Node("s_power"), s, _ts));
            Assert.AreEqual(UpgradeStatus.Excluded, UpgradeLogic.StatusOf(Node("s_control"), s, _ts));
            Stock(s, FoodTrait.Wind, 4, rare: true);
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
            Assert.AreEqual(book.fireOrb.cooldown * Pow(0.91f, 3), orb.cooldown, 1e-3f);
            Assert.AreEqual(book.fireOrb.burstRadius * Pow(1.1f, 3), orb.burstRadius, 1e-3f);
            Assert.AreEqual(book.fireOrb.damage * Pow(1.12f, 3), orb.damage, 1e-3f);
            var breath = b.Apply(book.fireBreath);
            Assert.AreEqual(book.fireBreath.range * Pow(1.08f, 3), breath.range, 1e-3f);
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
            Assert.AreEqual(105f, p.maxStamina, 1e-3f, "한 레벨");
            Own(s, "f_stamina1");
            p = FarmBuffs.Apply(new FlightParams { maxStamina = 100f }, new[] { UpgradeLogic.BonusOf(s, _ts).AsBuff() });
            Assert.AreEqual(100f * Pow(1.05f, 3), p.maxStamina, 1e-3f, "끝 레벨");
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

            // 강해지는 업그레이드는 하나 배울 때마다 오른다
            foreach (var id in new[] { "f_glide", "f_stamina1", "f_regen", "f_crouch1", "f_run1", "f_roll1", "f_agility" }) s.upgrades.owned.Add(id);
            Assert.AreEqual(7, UpgradeLogic.PricedOwnedCount(s.upgrades));
            float scale = 1f + UpgradeCatalog.CostRisePerUpgrade * 7;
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
            Assert.AreEqual(Pow(1.08f, 6), b.preyCount, 1e-4f);
            Assert.AreEqual(Pow(1.15f, 3), b.preyRare, 1e-4f);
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
            var glide = Node("f_glide"); // 물 2: 레벨별 0.4 · 0.6 · 0.8배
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
            Assert.AreEqual(basic.liftCoefficient * Pow(1.04f, 3), p.liftCoefficient, 1e-4f);
        }

        [Test]
        public void LevelCosts_StartLow_AndClimb()
        {
            var n = Node("f_health"); // 고기 4
            Assert.AreEqual(2, UpgradeLogic.LevelCount(n, 4, 0));
            Assert.AreEqual(2, UpgradeLogic.LevelCount(n, 4, 1));
            Assert.AreEqual(3, UpgradeLogic.LevelCount(n, 4, 2));
            Assert.AreEqual(1, UpgradeLogic.LevelCount(n, 1, 0), "최소 1");
            Assert.AreEqual(1, UpgradeLogic.RareCostAt(n, 0));
            Assert.AreEqual(0, UpgradeLogic.RareCostAt(n, 1));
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
    }
}
