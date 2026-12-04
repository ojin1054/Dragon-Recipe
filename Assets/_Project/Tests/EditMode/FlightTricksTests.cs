using System;
using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using DragonRecipe.Skills;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>스탯 줄 둘째 칸의 기술들 (R-347): 같은 능력을 다른 방식으로 올린다</summary>
    public class FlightTricksTests
    {
        const float Dt = 0.02f;
        static readonly DateTime T0 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        static FlightModel Model(Action<FlightTricks> setup, float altitude = 50f, float speed = 14f)
        {
            var p = new FlightParams();
            setup?.Invoke(p.Tricks);
            var m = new FlightModel(p);
            m.Reset(new Vector3(0, altitude, 0), 0f, speed);
            return m;
        }

        static void Glide(FlightModel m, float seconds)
        {
            for (float t = 0; t < seconds - 1e-4f; t += Dt) m.Step(Dt, Vector2.zero);
        }

        static LaunchPlan Plan(LaunchGrade grade) =>
            new LaunchPlan { power = 1f, height = 1f, depth = 1f, remaining = 0f, grade = grade };

        // ───────── 두 번째 숨 (무한의 폐) ─────────

        [Test]
        public void SecondWind_RefillsOnce_WhenStaminaRunsOut()
        {
            var tricks = new List<FlightTrick>();
            var m = Model(t => { t.secondWind = 0.3f; t.secondWindCount = 1; });
            m.OnTrick = tricks.Add;
            m.Stamina = 0f;
            m.Step(Dt, Vector2.zero);
            Assert.AreEqual(1, m.SecondWindsUsed);
            Assert.Greater(m.Stamina, m.Params.maxStamina * 0.25f, "최대치의 30%가 다시 찬다");
            Assert.Contains(FlightTrick.SecondWind, tricks);

            m.Stamina = 0f;
            m.Overflow = 0f;
            m.Step(Dt, Vector2.zero);
            Assert.AreEqual(1, m.SecondWindsUsed, "비행마다 정해진 횟수만");
            Assert.Less(m.Stamina, m.Params.maxStamina * 0.1f);
        }

        [Test]
        public void SecondWind_NotLearned_DoesNothing()
        {
            var m = Model(null);
            m.Stamina = 0f;
            m.Step(Dt, Vector2.zero);
            Assert.AreEqual(0, m.SecondWindsUsed);
            Assert.AreEqual(0f, m.Overflow, 1e-5f);
        }

        // ───────── 넘치는 스태미나 (천공 도약) ─────────

        [Test]
        public void Overflow_IsSpentBeforeStamina()
        {
            var m = Model(null);
            float cost = m.Params.flapStaminaCost;
            m.Stamina = m.StaminaCeiling;
            m.Overflow = cost * 3f;
            m.TryFlap();
            Assert.AreEqual(m.StaminaCeiling, m.Stamina, 1e-3f, "넘친 몫이 먼저 닳아 바는 가득 그대로");
            Assert.AreEqual(cost * 2f, m.Overflow, 1e-3f);
        }

        [Test]
        public void PerfectLaunch_FillsOverflow_AndBoosts()
        {
            var tricks = new List<FlightTrick>();
            var m = Model(t => { t.launchOverflow = 0.2f; t.launchBoost = 3f; });
            m.OnTrick = tricks.Add;
            m.Launch(Vector3.zero, 0f, Plan(LaunchGrade.Perfect));
            Assert.AreEqual(m.Params.maxStamina * 0.2f, m.Overflow, 1e-3f, "바 위로 20% 넘친다");
            Assert.IsTrue(m.IsBoosting);
            Assert.Contains(FlightTrick.PerfectLaunch, tricks);

            m.Launch(Vector3.zero, 0f, Plan(LaunchGrade.Good));
            Assert.AreEqual(0f, m.Overflow, 1e-5f, "완벽한 도약이 아니면 없다");
            Assert.IsFalse(m.IsBoosting);
        }

        // ───────── 리듬 날갯짓 (바람의 호흡) ─────────

        [Test]
        public void RhythmFlap_PerfectChain_GivesFreeFlap()
        {
            var m = Model(t => { t.rhythmChain = 2; t.rhythmPower = 1.3f; });
            int steps = Mathf.RoundToInt(m.Params.idealFlapInterval / Dt);
            m.TryFlap(); // 첫 날갯짓은 박자를 잡을 뿐
            for (int i = 0; i < 2; i++)
            {
                for (int k = 0; k < steps; k++) m.Step(Dt, Vector2.zero);
                Assert.AreEqual(FlapOutcome.Perfect, m.TryFlap());
            }
            Assert.IsTrue(m.FreeFlapReady, "완벽한 날갯짓 두 번 이어지면 공짜 날갯짓");
            for (int k = 0; k < steps; k++) m.Step(Dt, Vector2.zero);
            float before = m.Stamina;
            m.TryFlap();
            Assert.AreEqual(before, m.Stamina, 1e-4f, "공짜 날갯짓은 스태미나를 안 쓴다");
            Assert.IsFalse(m.FreeFlapReady);
        }

        // ───────── 튕겨 오르기 (흑요석 비늘) ─────────

        [Test]
        public void Bounce_SendsUp_AndWaitsForCooldown()
        {
            var m = Model(t => { t.bounceCooldown = 20f; }, speed: 20f);
            Assert.IsTrue(m.CanBounce);
            m.Pitch = -40f;
            m.Bounce();
            Assert.GreaterOrEqual(m.Pitch, FlightModel.BouncePitch - 1e-3f, "위로 튕긴다");
            Assert.Greater(m.VerticalSpeed, 0f);
            Assert.AreEqual(20f * FlightTricks.BounceKeepBase, m.Speed, 1e-3f, "속도는 일부만 남는다");
            Assert.IsFalse(m.CanBounce, "다시 튕기려면 기다린다");
            Assert.IsFalse(Model(null).CanBounce, "안 배웠으면 못 튕긴다");
        }

        // ───────── 들판 착지 (맹렬한 돌진) ─────────

        [Test]
        public void Relaunch_KeepsStamina_AndCountsReflights()
        {
            var m = Model(t => { t.reflights = 1; t.groundRest = 4f; });
            Assert.IsTrue(m.CanReflight);
            m.Stamina = 10f;
            m.Fatigue = 20f;
            m.Payload = 3f;
            m.Rest(1f);
            Assert.AreEqual(16f, m.Fatigue, 1e-3f, "땅에 서 있으면 피로가 풀린다");
            float stamina = m.Stamina;
            m.Relaunch(new Vector3(5, 2, 5), 90f, Plan(LaunchGrade.Good));
            Assert.AreEqual(stamina, m.Stamina, 1e-4f, "스태미나는 그대로");
            Assert.AreEqual(3f, m.Payload, 1e-4f, "매단 먹이도 그대로");
            Assert.AreEqual(1, m.ReflightsUsed);
            Assert.IsFalse(m.CanReflight, "처음엔 한 번만");
            Assert.Greater(m.Speed, 0f);
        }

        // ───────── 외골수 사냥 (드는 힘) ─────────

        [Test]
        public void SoloCarry_OnlyForTheFirstCatches()
        {
            var t = new FlightTricks { soloCarry = 0.25f, soloCarryCount = 1 };
            Assert.AreEqual(1.25f, t.CarryBonus(1), 1e-5f);
            Assert.AreEqual(1f, t.CarryBonus(2), 1e-5f, "둘째부터는 그대로");
            Assert.AreEqual(1f, t.CarryBonus(0), 1e-5f);
            t.soloCarryCount = 2;
            Assert.AreEqual(1.25f, t.CarryBonus(2), 1e-5f);
            Assert.AreEqual(1f, new FlightTricks().CarryBonus(1), 1e-5f, "안 배웠으면 1배");

            var m = Model(null);
            m.Payload = m.Params.carryStrength;
            float heavy = m.LoadFactor;
            m.CarryBonus = 1.25f;
            Assert.AreEqual(heavy / 1.25f, m.LoadFactor, 1e-4f, "같은 무게가 가볍게 느껴진다");
        }

        [Test]
        public void SoloCarry_Upgrades_Stack()
        {
            var b = UpgradeTestState.Bonus("h_carry1", "h_carry2", "h_carry3");
            Assert.AreEqual(0.25f + 0.1f + 0.1f + 0.1f, b.tricks.soloCarry, 1e-4f, "외골수 25 + 10 + 10%p, 짐꾼 2레벨 +10%p");
            Assert.AreEqual(2, b.tricks.soloCarryCount, "짐꾼: 두 마리째까지");
        }

        // ───────── 무르익는 들판 (풍요의 사냥터) ─────────

        [Test]
        public void RipenExtra_GrowsWithTime_UpToCap()
        {
            Assert.AreEqual(0, PreySpawner.RipenExtra(20, 0.05f, 0.25f, 30f), "30초: 2.5% → 1마리 미만");
            Assert.AreEqual(1, PreySpawner.RipenExtra(20, 0.05f, 0.25f, 60f), "1분: 5%");
            Assert.AreEqual(3, PreySpawner.RipenExtra(20, 0.05f, 0.25f, 180f), "3분: 15%");
            Assert.AreEqual(5, PreySpawner.RipenExtra(20, 0.05f, 0.25f, 3600f), "최대 25%");
            Assert.AreEqual(0, PreySpawner.RipenExtra(20, 0f, 0.25f, 600f), "안 배웠으면 없다");
        }

        // ───────── 급강하 위압 (드래곤 피어) ─────────

        [Test]
        public void DiveFear_NeedsHighFastDive_NearGround()
        {
            Assert.IsTrue(DiveFearRules.Triggers(30f, 10f, 40f, 40f));
            Assert.IsFalse(DiveFearRules.Triggers(10f, 10f, 40f, 40f), "얕은 내리꽂기");
            Assert.IsFalse(DiveFearRules.Triggers(30f, 40f, 40f, 40f), "아직 높다");
            Assert.IsFalse(DiveFearRules.Triggers(30f, 10f, 20f, 40f), "느리다");
            Assert.IsTrue(DiveFearRules.InReach(new Vector3(0, 30, 0), new Vector3(10, 0, 0), 14f), "높이는 보지 않고 수평 거리만");
            Assert.IsFalse(DiveFearRules.InReach(Vector3.zero, new Vector3(10, 0, 10), 14f));
        }

        // ───────── 든든한 한 끼 (강철 위장) ─────────

        [Test]
        public void BigMeal_StopsHungerForHours()
        {
            var c = new CareSettings { maxHunger = 100f, startingHunger = 80f, hungerDecayPerHour = 10f, offlineCapHours = 8f };
            var s = DragonState.CreateNew(c, T0);
            Assert.IsFalse(CareLogic.BigMeal(s, CareLogic.BigMealSatiety - 1f, false, 2f, 2f, T0), "작은 먹이는 아니다");
            Assert.IsTrue(CareLogic.BigMeal(s, CareLogic.BigMealSatiety, false, 2f, 2f, T0));
            Assert.IsTrue(CareLogic.IsFull(s, T0.AddHours(1)));
            Assert.IsFalse(CareLogic.IsFull(s, T0.AddHours(2.5)));
            float before = s.hunger;
            CareLogic.ApplyElapsed(s, c, T0.AddHours(3));
            Assert.AreEqual(before - 10f, s.hunger, 0.01f, "3시간 중 든든한 2시간은 배가 꺼지지 않는다");

            var rare = DragonState.CreateNew(c, T0);
            CareLogic.BigMeal(rare, 30f, true, 2f, 2f, T0);
            Assert.IsTrue(CareLogic.IsFull(rare, T0.AddHours(3.5)), "희귀 먹이는 두 배 오래");
        }

        // ───────── 모아 쏘기 · 약점 공격 ─────────

        [Test]
        public void ChargeShot_ScalesWithHold()
        {
            Assert.AreEqual(1f, DragonSkills.ChargeScale(0.4f, 0f), 1e-5f);
            Assert.AreEqual(1.2f, DragonSkills.ChargeScale(0.4f, 0.5f), 1e-5f);
            Assert.AreEqual(1.4f, DragonSkills.ChargeScale(0.4f, 3f), 1e-5f, "끝까지 모으면 최대");
            Assert.AreEqual(1f, DragonSkills.ChargeScale(0f, 1f), 1e-5f);
        }

        [Test]
        public void ChargeShot_OrbGrowsToHatchlingSize_WhenFullyLearned()
        {
            Assert.AreEqual(1f, DragonSkills.ChargeSize(0.7f, 0f), 1e-5f, "모으지 않으면 그대로");
            Assert.AreEqual(3f, DragonSkills.ChargeSize(0.7f, 1f), 1e-5f, "다 배우고 끝까지 모으면 3배 (R-348)");
            Assert.AreEqual(3f, DragonSkills.ChargeSize(1.2f, 1f), 1e-5f, "그 위로는 커지지 않는다");
            Assert.AreEqual(1f + 2f * (0.4f / 0.7f), DragonSkills.ChargeSize(0.4f, 1f), 1e-4f, "1레벨만이면 약 2.1배");
            Assert.AreEqual(2f, DragonSkills.ChargeSize(0.7f, 0.5f), 1e-5f);
            Assert.AreEqual(1f, DragonSkills.ChargeSize(0f, 1f), 1e-5f, "안 배웠으면 그대로");

            var fire = new SkillBook().fireOrb;
            float d = fire.BoltDiameter * DragonSkills.ChargeSize(0.7f, 1f);
            Assert.That(d, Is.InRange(3.4f, 4f), "해츨링 몸(코~꼬리 5 m)과 엇비슷한 지름");
            Assert.AreEqual(fire.BoltDiameter, DragonSkills.ChargePushOut(fire.BoltDiameter, 3f), 1e-5f, "커진 반지름만큼 앞에서 나간다");
            Assert.AreEqual(0f, DragonSkills.ChargePushOut(fire.BoltDiameter, 1f), 1e-5f);
        }

        [Test]
        public void ChargeShot_ShakeGrowsWithCharge()
        {
            Assert.AreEqual(0f, DragonSkills.ChargeRumble(0.7f, 0f), 1e-5f);
            Assert.Less(DragonSkills.ChargeRumble(0.7f, 0.3f), DragonSkills.ChargeRumble(0.7f, 0.8f), "모을수록 세게 떤다");
            Assert.AreEqual(1f, DragonSkills.ChargeRumble(0.7f, 1f), 1e-5f);
            Assert.Less(DragonSkills.ChargeRumble(0.4f, 1f), 1f, "덜 배웠으면 덜 떤다");
            Assert.AreEqual(1f, DragonSkills.ReleaseKick(0.7f, 1f), 1e-5f, "다 모아 쏘면 반동이 가장 크다");
            Assert.AreEqual(0f, DragonSkills.ReleaseKick(0.7f, 0f), 1e-5f, "톡 쏘면 반동 없음");
            Assert.Less(DragonSkills.ReleaseKick(0.7f, 0.5f), DragonSkills.ReleaseKick(0.7f, 1f));
        }

        [Test]
        public void WeakPoint_HitsHeldEnemiesHarder()
        {
            var hit = new SkillHit { damage = 10f, weak = 0.3f };
            Assert.AreEqual(13f, hit.DamageTo(true), 1e-4f);
            Assert.AreEqual(10f, hit.DamageTo(false), 1e-4f);
            Assert.AreEqual(10f, new SkillHit { damage = 10f }.DamageTo(true), 1e-4f);
        }
    }

    /// <summary>업그레이드 묶음의 보너스를 바로 계산한다</summary>
    static class UpgradeTestState
    {
        public static Upgrades.UpgradeBonus Bonus(params string[] ids)
        {
            var ts = new Tribes.TribeSettings();
            var s = new DragonState { stage = GrowthStage.Adult, tribes = Tribes.TribeLogic.CreateNew(ts) };
            foreach (var id in ids)
                for (int l = s.upgrades.Level(id); l < Upgrades.UpgradeCatalog.Find(id).maxLevel; l++) s.upgrades.owned.Add(id);
            return Upgrades.UpgradeLogic.BonusOf(s, ts);
        }
    }
}
