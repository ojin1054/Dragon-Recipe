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
        public void Buy_TakesCheapCommonFoodFirst_AndFailsWhenShort()
        {
            var s = NewState();
            Stock(s, FoodTrait.Water, 1, rare: true, satiety: 30f);
            Stock(s, FoodTrait.Water, 1, satiety: 20f);
            Assert.IsFalse(UpgradeLogic.CanAfford(Node("f_glide"), new List<StoredFood> { s.storage[0] }));
            Stock(s, FoodTrait.Water, 1, satiety: 5f);
            Stock(s, FoodTrait.Earth, 1);
            Assert.IsTrue(UpgradeLogic.Buy(Node("f_glide"), s, _ts));
            // 희귀 물고기와 고기는 남는다
            Assert.AreEqual(2, s.storage.Count);
            Assert.IsTrue(s.storage.Exists(f => f.rare && f.trait == FoodTrait.Water));
            Assert.IsTrue(s.storage.Exists(f => f.trait == FoodTrait.Earth));
            Assert.IsFalse(UpgradeLogic.Buy(Node("f_glide"), s, _ts), "두 번은 못 배움");
        }

        [Test]
        public void RareCost_NeedsRareFoodBeyondTraitCost()
        {
            var s = NewState();
            foreach (var id in new[] { "f_glide", "f_speed", "f_agility" }) s.upgrades.owned.Add(id);
            var n = Node("f_health"); // 고기 4 + 희귀 1
            Stock(s, FoodTrait.Earth, 4);
            Assert.IsFalse(UpgradeLogic.CanAfford(n, s.storage));
            Stock(s, FoodTrait.Wind, 1, rare: true);
            Assert.IsTrue(UpgradeLogic.CanAfford(n, s.storage));
            Assert.IsTrue(UpgradeLogic.Buy(n, s, _ts));
            Assert.AreEqual(0, s.storage.Count);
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

            foreach (var id in new[] { "h_fear1", "h_fear2", "f_rings1", "f_rings2", "f_thrift1", "f_agility", "f_agility2" }) s.upgrades.owned.Add(id);
            var b = UpgradeLogic.BonusOf(s, _ts);
            Assert.AreEqual(0.81f, b.fearSpeed, 1e-3f, "드래곤 피어는 곱해진다");
            Assert.AreEqual(18f, b.ringBoost, 1e-3f, "거센 고리는 바람 고리에 더해진다");

            var basic = new FlightParams();
            var p = FarmBuffs.Apply(basic, new[] { b.AsBuff() });
            Assert.Less(p.flapStaminaCost, basic.flapStaminaCost, "날갯짓이 스태미나를 덜 쓴다");
            Assert.AreEqual(basic.turnRate * 1.15f * 1.15f, p.turnRate, 1e-2f, "선회 업그레이드 두 개가 곱해진다");
        }

        [Test]
        public void RollUpgrades_SpeedUpBarrelRoll_FromSlowerStart()
        {
            var basic = new FlightParams();
            Assert.Less(basic.rollResponse, 300f, "처음 구르는 속도는 예전보다 느리다");
            Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(Node("f_roll1"), NewState(), _ts), "선회를 먼저 배워야 함");

            var s = NewState();
            foreach (var id in new[] { "f_glide", "f_speed", "f_agility", "f_roll1", "f_roll2" }) s.upgrades.owned.Add(id);
            var p = FarmBuffs.Apply(basic, new[] { UpgradeLogic.BonusOf(s, _ts).AsBuff() });
            Assert.AreEqual(basic.rollResponse * 1.3f * 1.3f, p.rollResponse, 1e-2f);
            Assert.AreEqual(basic.rollAcceleration * 1.3f * 1.3f, p.rollAcceleration, 1e-2f);
        }

        [Test]
        public void RunAndCrouchUpgrades_FasterLaunch_HigherJump()
        {
            var basic = new FlightParams();
            var s = NewState();
            Assert.AreEqual(UpgradeStatus.Locked, UpgradeLogic.StatusOf(Node("f_run1"), s, _ts));
            foreach (var id in new[] { "f_glide", "f_run1", "f_run2", "f_crouch1", "f_crouch2" }) s.upgrades.owned.Add(id);
            var p = FarmBuffs.Apply(basic, new[] { UpgradeLogic.BonusOf(s, _ts).AsBuff() });
            float m = 1.15f * 1.15f;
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

            // 세 종족 모두 같은 호감도에서 첫 스킬이 열린다
            float need = Node("th_a1").minReputation;
            foreach (var prefix in new[] { "th", "to", "te" })
            {
                var n = Node($"{prefix}_a1");
                Assert.AreEqual(need, n.minReputation, 1e-3f, n.id);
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
            Stock(s, FoodTrait.Fire, 3);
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
            foreach (var id in new[] { "s_cooldown", "s_charge", "s_burst", "s_breath_range", "s_power" }) s.upgrades.owned.Add(id);
            var b = UpgradeLogic.BonusOf(s, _ts);
            var book = new SkillBook();
            var orb = b.Apply(book.fireOrb);
            Assert.AreNotSame(book.fireOrb, orb);
            Assert.AreEqual(book.fireOrb.maxCharges + 1, orb.maxCharges);
            Assert.AreEqual(book.fireOrb.cooldown * 0.75f, orb.cooldown, 1e-4f);
            Assert.AreEqual(book.fireOrb.burstRadius * 1.3f, orb.burstRadius, 1e-4f);
            Assert.AreEqual(book.fireOrb.damage * 1.4f, orb.damage, 1e-4f);
            var breath = b.Apply(book.fireBreath);
            Assert.AreEqual(book.fireBreath.range * 1.25f, breath.range, 1e-3f);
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
            Assert.AreEqual(115f, p.maxStamina, 1e-3f);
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
    }
}
