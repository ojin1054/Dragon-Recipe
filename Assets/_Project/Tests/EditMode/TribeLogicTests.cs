using System;
using DragonRecipe.Farm;
using DragonRecipe.Flight;
using DragonRecipe.Tribes;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class TribeLogicTests
    {
        static TribeSettings Settings() => new TribeSettings
        {
            startHuman = 0f, startOrc = 0f, startElf = 0f,
            warStartChance = 0f
        };

        static Func<float> Always(float v) => () => v;

        static float Rep(TribeState s, Tribe t) => TribeLogic.Reputation(s, t);

        // ───────────── 공격 ─────────────

        [Test]
        public void AttackHuman_OrcUp_ElfSlightlyUp_HumanDown()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            TribeLogic.RegisterAttack(st, s, Tribe.Human);
            Assert.AreEqual(-s.attackedLoss, Rep(st, Tribe.Human), 1e-4f);
            Assert.AreEqual(s.rivalGain, Rep(st, Tribe.Orc), 1e-4f);
            Assert.AreEqual(s.elfSideGain, Rep(st, Tribe.Elf), 1e-4f);
            Assert.Less(s.elfSideGain, s.rivalGain, "엘프는 미약하게");
        }

        [Test]
        public void AttackOrc_HumanUp_ElfSlightlyUp_OrcDown()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            TribeLogic.RegisterAttack(st, s, Tribe.Orc);
            Assert.AreEqual(-s.attackedLoss, Rep(st, Tribe.Orc), 1e-4f);
            Assert.AreEqual(s.rivalGain, Rep(st, Tribe.Human), 1e-4f);
            Assert.AreEqual(s.elfSideGain, Rep(st, Tribe.Elf), 1e-4f);
        }

        [Test]
        public void AttackElf_ElfHostilityRisesSharply_OthersUnchanged()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            TribeLogic.RegisterAttack(st, s, Tribe.Elf);
            Assert.AreEqual(-s.elfAttackedLoss, Rep(st, Tribe.Elf), 1e-4f);
            Assert.Greater(s.elfAttackedLoss, s.attackedLoss);
            Assert.AreEqual(0f, Rep(st, Tribe.Human), 1e-4f);
            Assert.AreEqual(0f, Rep(st, Tribe.Orc), 1e-4f);
            TribeLogic.RegisterAttack(st, s, Tribe.Elf);
            Assert.AreEqual(Standing.Hostile, TribeLogic.StandingOf(st, Tribe.Elf, s), "두 번이면 적대");
        }

        [Test]
        public void AlternatingAttacks_CannotRaiseBothHumansAndOrcs()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            for (int i = 0; i < 5; i++)
            {
                TribeLogic.RegisterAttack(st, s, Tribe.Human);
                TribeLogic.RegisterAttack(st, s, Tribe.Orc);
            }
            Assert.Less(Rep(st, Tribe.Human), 0f);
            Assert.Less(Rep(st, Tribe.Orc), 0f);
        }

        [Test]
        public void Reputation_IsClamped()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            for (int i = 0; i < 20; i++) TribeLogic.RegisterAttack(st, s, Tribe.Elf);
            Assert.AreEqual(s.minReputation, Rep(st, Tribe.Elf), 1e-4f);
        }

        // ───────────── 단계 ─────────────

        [Test]
        public void Standings_FollowThresholds()
        {
            var s = Settings();
            Assert.AreEqual(Standing.Hostile, TribeLogic.StandingOf(s.hostileAt, s));
            Assert.AreEqual(Standing.Wary, TribeLogic.StandingOf(s.waryAt, s));
            Assert.AreEqual(Standing.Neutral, TribeLogic.StandingOf(0f, s));
            Assert.AreEqual(Standing.Friendly, TribeLogic.StandingOf(s.friendlyAt, s));
            Assert.AreEqual(Standing.Revered, TribeLogic.StandingOf(s.reveredAt, s));
        }

        [Test]
        public void Aggression_HostileFull_WaryTerritorial_NeutralNone()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            st.Get(Tribe.Human).reputation = -80f;
            st.Get(Tribe.Orc).reputation = -30f;
            st.Get(Tribe.Elf).reputation = 50f;
            Assert.AreEqual(Aggression.Full, TribeLogic.AggressionOf(st, Tribe.Human, s));
            Assert.AreEqual(Aggression.Territorial, TribeLogic.AggressionOf(st, Tribe.Orc, s));
            Assert.AreEqual(Aggression.None, TribeLogic.AggressionOf(st, Tribe.Elf, s));
            Assert.Greater(TribeLogic.SoldierCount(st, Tribe.Human, s), s.humanCombat.soldiers, "적대하면 병사가 늘어난다");
        }

        [Test]
        public void Blessings_ComeFromFriendlyAndReveredTribes_AndChangeFlight()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            Assert.AreEqual(0, TribeLogic.Blessings(st, s).Count);

            st.Get(Tribe.Elf).reputation = 30f; // 우호: 활공
            st.Get(Tribe.Orc).reputation = 80f; // 숭배: 힘·체력
            var p = FarmBuffs.Apply(new FlightParams(), TribeLogic.Blessings(st, s));
            var basic = new FlightParams();
            Assert.Greater(p.liftCoefficient, basic.liftCoefficient);
            Assert.Greater(p.carryStrength, basic.carryStrength);
            Assert.Greater(p.maxHealth, basic.maxHealth);
        }

        // ───────────── 비행 뒤 ─────────────

        [Test]
        public void AfterFlight_DecaysTowardStart_ElfGrudgeLasts()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            st.Get(Tribe.Human).reputation = -30f;
            st.Get(Tribe.Elf).reputation = -30f;
            TribeLogic.AfterFlight(st, s, Always(0.99f));
            Assert.AreEqual(-30f + s.decayPerFlight, Rep(st, Tribe.Human), 1e-4f);
            Assert.AreEqual(-30f + s.elfGrudgeDecay, Rep(st, Tribe.Elf), 1e-4f);
        }

        [Test]
        public void AfterFlight_ReveredAlwaysSendsOfferings_NeutralNever()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            st.Get(Tribe.Human).reputation = 80f;
            var r = TribeLogic.AfterFlight(st, s, Always(0f));
            Assert.GreaterOrEqual(r.offerings.Count, 1);
            foreach (var o in r.offerings)
            {
                Assert.AreEqual(Tribe.Human, o.from);
                Assert.AreEqual(s.humanOffering, o.foodId);
            }
            Assert.AreEqual(r.offerings.Count, st.altar.Count);
        }

        [Test]
        public void Altar_DoesNotOverflow()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            st.Get(Tribe.Human).reputation = 100f;
            st.Get(Tribe.Orc).reputation = 100f;
            for (int i = 0; i < 10; i++) TribeLogic.AfterFlight(st, s, Always(0f));
            Assert.LessOrEqual(st.altar.Count, s.altarCapacity);
        }

        // ───────────── 전쟁 ─────────────

        [Test]
        public void War_FriendlySideRequests_JoinThenWin_GivesRewards()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            st.Get(Tribe.Human).reputation = 30f;
            TribeLogic.StartWar(st, s, (Tribe.Human, Tribe.Orc));
            Assert.AreEqual(WarStatus.Requested, st.war.status);
            Assert.IsTrue(st.war.requestA);
            Assert.IsFalse(st.war.requestB, "중립인 오크는 요청하지 않는다");

            Assert.IsFalse(TribeLogic.JoinWar(st, s, Tribe.Orc), "요청하지 않은 편에는 못 붙는다");
            Assert.IsTrue(TribeLogic.JoinWar(st, s, Tribe.Human));
            Assert.AreEqual(Aggression.Full, TribeLogic.AggressionOf(st, Tribe.Orc, s), "참전하면 적 편이 공격한다");

            TribeLogic.RegisterAttack(st, s, Tribe.Orc);
            Assert.AreEqual(1f, st.war.contribution, 1e-4f);
            Assert.Greater(TribeLogic.WinChance(st.war, s), s.baseWinChance);

            TribeReport r = null;
            for (int i = 0; i < s.warDuration; i++) r = TribeLogic.AfterFlight(st, s, Always(0f));
            Assert.IsTrue(r.warEnded);
            Assert.IsTrue(r.warJoined);
            Assert.IsTrue(r.warWon);
            Assert.AreEqual(Tribe.Human, r.warWinner);
            Assert.AreEqual(s.victoryFlights, st.victoryFlightsLeft);
            Assert.GreaterOrEqual(st.altar.Count, s.winOfferings);
            Assert.AreEqual(s.weakenedFlights, st.Get(Tribe.Orc).weakenedFlights, "진 쪽은 병력이 준다");
            Assert.IsFalse(st.war.Active);
            Assert.AreEqual(s.warCooldown, st.war.cooldown);
        }

        [Test]
        public void War_JoinThenLose_AllyDisappointed()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            st.Get(Tribe.Orc).reputation = 30f;
            TribeLogic.StartWar(st, s, (Tribe.Human, Tribe.Orc));
            TribeLogic.JoinWar(st, s, Tribe.Orc);
            float before = Rep(st, Tribe.Orc);
            TribeReport r = null;
            for (int i = 0; i < s.warDuration; i++) r = TribeLogic.AfterFlight(st, s, Always(0.99f));
            Assert.IsFalse(r.warWon);
            Assert.Less(Rep(st, Tribe.Orc), before);
            Assert.AreEqual(0, st.victoryFlightsLeft);
        }

        [Test]
        public void War_Decline_RequesterLosesALittle()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            st.Get(Tribe.Elf).reputation = 30f;
            TribeLogic.StartWar(st, s, (Tribe.Orc, Tribe.Elf));
            Assert.IsTrue(TribeLogic.DeclineWar(st, s));
            Assert.AreEqual(30f - s.declineLoss, Rep(st, Tribe.Elf), 1e-4f);
            Assert.AreEqual(WarStatus.Declined, st.war.status);
        }

        [Test]
        public void War_NoFriendlySide_DragonIsBystander()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            TribeLogic.StartWar(st, s, (Tribe.Human, Tribe.Orc));
            Assert.AreEqual(WarStatus.Bystander, st.war.status);
        }

        // ───────────── 방어전 ─────────────

        static TribeState JoinedHumanVsOrc(TribeSettings s)
        {
            var st = TribeLogic.CreateNew(s);
            st.Get(Tribe.Human).reputation = 30f;
            TribeLogic.StartWar(st, s, (Tribe.Human, Tribe.Orc));
            TribeLogic.JoinWar(st, s, Tribe.Human);
            return st;
        }

        [Test]
        public void Breach_LowersWinChance_AndDisappointsAlly()
        {
            var s = Settings();
            var st = JoinedHumanVsOrc(s);
            float chance = TribeLogic.WinChance(st.war, s);
            float rep = Rep(st, Tribe.Human);
            TribeLogic.RegisterBreach(st, s);
            Assert.AreEqual(1, st.war.breaches);
            Assert.AreEqual(chance - s.breachPenalty, TribeLogic.WinChance(st.war, s), 1e-4f);
            Assert.AreEqual(rep - s.breachRepLoss, Rep(st, Tribe.Human), 1e-4f);
        }

        [Test]
        public void WinChance_StaysWithinMinMax()
        {
            var s = Settings();
            var st = JoinedHumanVsOrc(s);
            for (int i = 0; i < 50; i++) TribeLogic.RegisterBreach(st, s);
            Assert.AreEqual(s.minWinChance, TribeLogic.WinChance(st.war, s), 1e-4f);
            st.war.breaches = 0;
            st.war.contribution = 1000f;
            Assert.AreEqual(s.maxWinChance, TribeLogic.WinChance(st.war, s), 1e-4f);
        }

        [Test]
        public void RaiderKills_CountFullyForWar_ButMoveReputationLess()
        {
            var s = Settings();
            var st = JoinedHumanVsOrc(s);
            float human = Rep(st, Tribe.Human);
            TribeLogic.RegisterAttack(st, s, Tribe.Orc, s.raiderRepScale, 3f);
            Assert.AreEqual(3f, st.war.contribution, 1e-4f, "쓰러뜨린 수만큼 승률");
            Assert.AreEqual(human + s.rivalGain * s.raiderRepScale, Rep(st, Tribe.Human), 1e-4f, "호감도는 작게");
        }

        [Test]
        public void Breach_WithoutJoinedWar_DoesNothing()
        {
            var s = Settings();
            var st = TribeLogic.CreateNew(s);
            TribeLogic.RegisterBreach(st, s);
            Assert.AreEqual(0, st.war.breaches);
            Assert.AreEqual(0f, Rep(st, Tribe.Human), 1e-4f);
        }

        [Test]
        public void RaidWaves_GrowEachTime()
        {
            var s = Settings();
            Assert.AreEqual(s.raidBaseSize, TribeLogic.RaidSize(0, s));
            Assert.Greater(TribeLogic.RaidSize(2, s), TribeLogic.RaidSize(1, s));
        }

        [Test]
        public void WarMapWaves_AreLargerThanRaids_AndGrow()
        {
            var s = Settings();
            Assert.AreEqual(s.warBaseSize, TribeLogic.WarRaidSize(0, s));
            Assert.Greater(TribeLogic.WarRaidSize(1, s), TribeLogic.WarRaidSize(0, s));
            for (int w = 0; w < s.warWaves; w++)
                Assert.Greater(TribeLogic.WarRaidSize(w, s), TribeLogic.RaidSize(w, s), $"wave {w}");
        }

        [Test]
        public void War_StartsByChance_AfterCooldown()
        {
            var s = Settings();
            s.warStartChance = 1f;
            var st = TribeLogic.CreateNew(s);
            st.war.cooldown = 1;
            Assert.IsFalse(TribeLogic.AfterFlight(st, s, Always(0f)).warStarted, "쿨다운 중");
            Assert.IsTrue(TribeLogic.AfterFlight(st, s, Always(0f)).warStarted);
            Assert.IsTrue(st.war.Active);
        }

        [Test]
        public void NestRaid_OnlyHostileTribesCome_AndNotDuringAWar()
        {
            var s = new TribeSettings { nestRaidChance = 0.6f };
            var st = TribeLogic.CreateNew(s);
            TribeLogic.Add(st, Tribe.Orc, s.hostileAt - 5f, s);
            var always = TribeLogic.NestRaiders(st, s, () => 0f);
            Assert.AreEqual(1, always.Count, "적대인 종족만 온다");
            Assert.AreEqual(Tribe.Orc, always[0]);
            Assert.AreEqual(0, TribeLogic.NestRaiders(st, s, () => 0.99f).Count, "확률에 걸리지 않으면 오지 않는다");

            st.war.status = WarStatus.Joined;
            Assert.AreEqual(0, TribeLogic.NestRaiders(st, s, () => 0f).Count, "참전 중에는 오지 않는다");
        }

        [Test]
        public void Wars_ComeInThreeSizes()
        {
            Assert.AreEqual(WarScale.Small, TribeLogic.PickWarScale(0.1f));
            Assert.AreEqual(WarScale.Medium, TribeLogic.PickWarScale(0.6f));
            Assert.AreEqual(WarScale.Large, TribeLogic.PickWarScale(0.95f));
            Assert.Less(TribeLogic.WarPartySize(WarScale.Small), TribeLogic.WarPartySize(WarScale.Medium));
            Assert.Less(TribeLogic.WarPartySize(WarScale.Medium), TribeLogic.WarPartySize(WarScale.Large));
            Assert.AreEqual(20, TribeLogic.WarPartySize(WarScale.Small));
            Assert.AreEqual(35, TribeLogic.WarPartySize(WarScale.Medium));
            Assert.AreEqual(50, TribeLogic.WarPartySize(WarScale.Large));

            var s = new TribeSettings();
            var st = TribeLogic.CreateNew(s);
            TribeLogic.StartWar(st, s, (Tribe.Human, Tribe.Orc), WarScale.Large);
            Assert.AreEqual(WarScale.Large, st.war.scale);
        }

        [Test]
        public void TribeLands_AreFarApart()
        {
            var all = new[] { TribeLands.Human, TribeLands.Orc, TribeLands.Elf };
            for (int i = 0; i < all.Length; i++)
            for (int j = i + 1; j < all.Length; j++)
                Assert.Greater((all[i] - all[j]).magnitude, TribeLands.Radius * 2f, "종족 땅끼리 겹치지 않는다");
            foreach (var c in all)
            {
                Assert.IsTrue(TribeLands.Contains(c));
                Assert.IsFalse(DragonRecipe.Nests.NestRivers.NearHomeWater(c, TribeLands.VillageRadius), "마을이 강·바다에 걸치지 않는다");
                Assert.IsTrue(DragonRecipe.Nests.NestScatterLogic.Blocked(c), "마을 자리에는 평지 풍경을 놓지 않는다");
            }
            Assert.IsFalse(TribeLands.Contains(new UnityEngine.Vector3(0f, 0f, 200f)), "고향 구역 한가운데는 종족 땅이 아니다");
        }

        [Test]
        public void NestRaid_StealsOnlyWhatIsStored()
        {
            var s = new TribeSettings { nestRaidLootPerRaider = 1 };
            Assert.AreEqual(3, TribeLogic.NestRaidLoot(3, 10, s));
            Assert.AreEqual(2, TribeLogic.NestRaidLoot(5, 2, s), "창고에 있는 만큼만");
            Assert.AreEqual(0, TribeLogic.NestRaidLoot(0, 10, s));
        }
    }
}
