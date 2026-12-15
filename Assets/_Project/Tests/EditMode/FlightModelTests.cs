using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class FlightModelTests
    {
        const float Dt = 0.02f;

        static FlightModel NewHatchling(float altitude = 50f, float speed = 14f)
        {
            var m = new FlightModel(new FlightParams());
            m.Reset(new Vector3(0, altitude, 0), 0f, speed);
            return m;
        }

        static void Run(FlightModel m, float seconds, Vector2 stick, float flapInterval = -1f)
        {
            float nextFlap = 0f;
            for (float t = 0; t < seconds; t += Dt)
            {
                if (flapInterval > 0 && t >= nextFlap)
                {
                    m.TryFlap();
                    nextFlap = t + flapInterval;
                }
                m.Step(Dt, stick);
            }
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void HighGTurn_TightensBankedTurnAndBleedsSpeed(float pitchInput)
        {
            var normal = NewHatchling();
            var turning = NewHatchling();
            normal.Bank = turning.Bank = 90f;
            normal.Params.Tricks.highGPitchBonus = turning.Params.Tricks.highGPitchBonus = 1f;
            var input = new Vector2(0f, pitchInput);
            normal.Step(Dt, input);
            turning.Step(Dt, input, true);

            float yawDifference = Mathf.DeltaAngle(normal.Yaw, turning.Yaw);
            Assert.Greater(yawDifference * pitchInput, 0f);
            Assert.Less(turning.Speed, normal.Speed);
            Assert.IsFalse(turning.IsBoosting);
        }

        [Test]
        public void HighGTurn_CanStartAtStallSpeedAndExitManualHover()
        {
            var m = NewHatchling();
            m.Params.Tricks.highGPitchBonus = 1f;
            m.Params.allowHover = true;
            m.Speed = m.Params.stallSpeed;
            int entries = 0;
            m.OnTrick = trick => { if (trick == FlightTrick.HighGTurn) entries++; };
            m.Step(Dt, Vector2.up, true);
            Assert.AreEqual(1, entries);

            m.WantHover = true;
            m.Step(Dt, Vector2.zero);
            Assert.IsTrue(m.Hovering);
            m.Step(Dt, Vector2.down, true);
            Assert.IsFalse(m.Hovering);
            Assert.AreEqual(2, entries);
            m.Step(Dt, Vector2.down, true);
            Assert.AreEqual(2, entries);
        }

        [Test]
        public void HighGTurn_RequiresUpgradeAndPitchInput()
        {
            var normal = NewHatchling();
            var locked = NewHatchling();
            normal.Step(Dt, Vector2.up);
            locked.Step(Dt, Vector2.up, true);
            Assert.AreEqual(normal.Pitch, locked.Pitch);
            Assert.AreEqual(normal.Speed, locked.Speed);
            locked.Params.Tricks.highGPitchBonus = 1f;
            normal.Step(Dt, Vector2.right);
            locked.Step(Dt, Vector2.right, true);
            Assert.AreEqual(normal.Pitch, locked.Pitch);
            Assert.AreEqual(normal.Speed, locked.Speed);
        }

        [Test]
        public void HighGTurn_DrainsStamina_AndStopsWhenEmpty()
        {
            var m = NewHatchling(altitude: 500f, speed: 30f);
            m.Params.Tricks.highGPitchBonus = 1f;
            m.Params.airFatiguePerSecond = 0f;
            float before = m.Stamina;
            for (int i = 0; i < 50; i++) m.Step(Dt, Vector2.up, true); // 1초
            Assert.AreEqual(before - m.Params.highGStaminaPerSecond, m.Stamina, 0.5f, "하이 G 턴 동안 초당 소모되고, 회복은 멈춘다");

            m.Stamina = 0f;
            m.Step(Dt, Vector2.up, true);
            Assert.IsFalse(m.InHighGTurn, "스태미나가 없으면 하이 G 턴이 풀린다");
        }

        [Test]
        public void Exert_PausesRegenLikeAFlap()
        {
            var m = NewHatchling(altitude: 500f, speed: 30f);
            m.Params.airFatiguePerSecond = 0f;
            m.Stamina = 50f;
            m.Step(Dt, Vector2.zero);
            Assert.Greater(m.Stamina, 50f, "가만히 있으면 찬다");

            m.Stamina = 50f;
            m.Exert();
            m.Step(Dt, Vector2.zero);
            Assert.AreEqual(50f, m.Stamina, 1e-4f, "브레스·구체 같은 힘쓰기 직후에는 차지 않는다");
        }

        [Test]
        public void Diving_IncreasesSpeed()
        {
            var m = NewHatchling();
            Run(m, 2f, new Vector2(0, -1));
            Assert.Greater(m.Speed, 20f);
        }

        [Test]
        public void Climbing_DecreasesSpeed()
        {
            var m = NewHatchling(speed: 20f);
            Run(m, 2f, new Vector2(0, 1));
            Assert.Less(m.Speed, 20f);
        }

        [Test]
        public void Hatchling_WithoutFlapping_LosesAltitude()
        {
            var m = NewHatchling();
            Run(m, 5f, Vector2.zero);
            Assert.Less(m.Position.y, 50f - 8f);
        }

        [Test]
        public void RhythmicFlapping_StaysAirborneLongerThanGliding()
        {
            var glide = NewHatchling();
            var flap = NewHatchling();
            Run(glide, 8f, Vector2.zero);
            Run(flap, 8f, Vector2.zero, flapInterval: 0.6f);
            Assert.Greater(flap.Position.y, glide.Position.y + 10f);
        }

        [Test]
        public void FlapTiming_IsJudged()
        {
            var p = new FlightParams();
            Assert.AreEqual(FlapOutcome.Normal, FlightModel.JudgeFlapTiming(0.05f, p, out float fast), "빨리 파닥여도 실패가 아님");
            Assert.AreEqual(1f, fast, 0.001f, "빨리 파닥여도 효율이 깎이지 않음");
            Assert.AreEqual(FlapOutcome.Perfect, FlightModel.JudgeFlapTiming(p.idealFlapInterval, p, out float e));
            Assert.Greater(e, 1f);
            Assert.AreEqual(FlapOutcome.Normal, FlightModel.JudgeFlapTiming(5f, p, out _));
        }

        [Test]
        public void Flap_FailsWithoutStamina()
        {
            var m = NewHatchling();
            m.Stamina = 0f;
            Assert.AreEqual(FlapOutcome.Failed, m.TryFlap());
        }

        [Test]
        public void Stamina_Regenerates_WhileGliding()
        {
            var m = NewHatchling();
            m.TryFlap();
            float after = m.Stamina;
            Run(m, 2f, Vector2.zero);
            Assert.Greater(m.Stamina, after);
        }

        [Test]
        public void Fatigue_LowersCeiling_SoGlidingCannotRefillForever()
        {
            var m = NewHatchling(altitude: 2000f, speed: 20f);
            float rate = m.Params.airFatiguePerSecond;
            Run(m, 30f, Vector2.zero);
            Assert.AreEqual(m.Params.maxStamina - rate * 30f, m.StaminaCeiling, 0.1f, "공중 30초만큼 상한이 내려간다");
            Assert.LessOrEqual(m.Stamina, m.StaminaCeiling + 1e-4f, "활공해도 상한 위로는 차지 않는다");
            Assert.Less(m.Stamina, m.Params.maxStamina);
        }

        [Test]
        public void Fatigue_EatingInAirEasesIt_AndResetClearsIt()
        {
            var m = NewHatchling(altitude: 2000f, speed: 20f);
            Run(m, 20f, Vector2.zero);
            float before = m.Fatigue;
            m.Eat(20f);
            Assert.AreEqual(before - 20f * m.Params.eatFatigueRecovery, m.Fatigue, 1e-3f);
            m.Reset(Vector3.zero, 0f, 10f);
            Assert.AreEqual(0f, m.Fatigue);
            Assert.AreEqual(m.Params.maxStamina, m.Stamina);
        }

        [Test]
        public void Fatigue_BiggerStaminaFliesLonger()
        {
            var small = NewHatchling(altitude: 5000f, speed: 20f);
            var big = new FlightModel(new FlightParams { maxStamina = 200f });
            big.Reset(new Vector3(0, 5000f, 0), 0f, 20f);
            Run(small, 120f, Vector2.zero);
            Run(big, 120f, Vector2.zero);
            Assert.Greater(big.StaminaCeiling, small.StaminaCeiling, "성체·업그레이드로 최대치가 크면 더 오래 버틴다");
        }

        [Test]
        public void Diving_GoesPastLevelTopSpeed_AndFasterThanWithoutDiveBoost()
        {
            var m = new FlightModel(new FlightParams { allowDownLoops = false });
            m.Reset(new Vector3(0, 1000f, 0), 0f, 14f);
            Run(m, 4f, new Vector2(0, -1));
            Assert.Greater(m.Speed, m.Params.maxSpeed, "깊이 하강해도 수평 최고 속도를 못 넘음");
            Assert.LessOrEqual(m.Speed, m.Params.maxSpeed + m.Params.diveMaxSpeedBonus + 0.01f);

            var plain = new FlightModel(new FlightParams { allowDownLoops = false, diveAcceleration = 1f, diveDragScale = 1f, diveMaxSpeedBonus = 0f });
            plain.Reset(new Vector3(0, 1000f, 0), 0f, 14f);
            Run(plain, 4f, new Vector2(0, -1));
            Assert.Greater(m.Speed, plain.Speed + 5f);
        }

        [Test]
        public void Loop_PullingUpAtSpeed_GoesPastVerticalAndInverts()
        {
            var m = NewHatchling(altitude: 300f, speed: 40f);
            bool inverted = false;
            for (float t = 0; t < 4f && !inverted; t += Dt)
            {
                m.Step(Dt, new Vector2(0, 1));
                inverted |= m.IsInverted;
            }
            Assert.IsTrue(inverted, "기수를 계속 당겨도 수직을 넘어 뒤집히지 않음");
            Assert.LessOrEqual(m.Pitch, 180f);
            Assert.Greater(m.Pitch, -180f);
        }

        [Test]
        public void Loop_DownLoopsOff_PushDownIsLimited()
        {
            var m = new FlightModel(new FlightParams { allowDownLoops = false });
            m.Reset(new Vector3(0, 300f, 0), 0f, 25f);
            Run(m, 3f, new Vector2(0, -1));
            Assert.GreaterOrEqual(m.Pitch, -m.Params.maxPitchDown - 0.01f);
        }

        [Test]
        public void Loop_PushingDown_GoesAllTheWayAround()
        {
            var m = NewHatchling(altitude: 2000f, speed: 30f);
            bool inverted = false, backUpright = false;
            float turned = 0f, last = m.Pitch;
            for (float t = 0; t < 8f && !backUpright; t += Dt)
            {
                m.Step(Dt, new Vector2(0, -1));
                turned += Mathf.DeltaAngle(m.Pitch, last); // 숙인 만큼 쌓인다
                last = m.Pitch;
                inverted |= m.IsInverted;
                backUpright = inverted && turned >= 355f;
            }
            Assert.IsTrue(inverted, "기수를 계속 숙여도 수직을 넘어 뒤집히지 않음");
            Assert.IsTrue(backUpright, "아래로 한 바퀴를 다 돌지 못함");
            Assert.IsFalse(m.IsInverted, "한 바퀴 돌고 나면 다시 똑바로");
        }

        // ───────── 코브라 기동 ─────────

        static FlightModel NewAgile(float speed = 30f, float agility = 1.2f)
        {
            var m = new FlightModel(new FlightParams { agility = agility, allowHover = true });
            m.Reset(new Vector3(0, 500f, 0), 0f, speed);
            return m;
        }

        [Test]
        public void Cobra_NeedsEnoughAgility()
        {
            Assert.IsFalse(NewAgile(agility: 1f).TryCobra(), "선회를 안 올렸으면 못 쓴다");
            Assert.IsTrue(NewAgile(agility: 1.2f).TryCobra());
        }

        [Test]
        public void Cobra_UnlockedByUpgrade_WithoutAgility()
        {
            var m = new FlightModel(new FlightParams { agility = 1f, allowCobra = true });
            m.Reset(new Vector3(0, 500f, 0), 0f, 30f);
            Assert.IsTrue(m.TryCobra(), "코브라 기동 업그레이드를 배우면 선회 배율과 상관없이 쓴다");
        }

        [Test]
        public void Cobra_CostsStamina_AndNoRegenWhileHolding()
        {
            var m = NewAgile();
            m.Params.airFatiguePerSecond = 0f;
            float before = m.Stamina;
            Assert.IsTrue(m.TryCobra());
            Assert.AreEqual(before - m.Params.cobraStaminaCost, m.Stamina, 1e-4f);
            float after = m.Stamina;
            while (m.InCobra) m.Step(Dt, Vector2.zero);
            Assert.AreEqual(after, m.Stamina, 1e-4f, "기동 중에는 스태미나가 다시 차지 않는다");
        }

        [Test]
        public void Slingshot_NeedsAQuarterTurn_FullAtHalfTurn()
        {
            Assert.AreEqual(0f, FlightModel.SlingshotSpeed(5f, 80f), 1e-4f, "90도 안 되게 돌면 없다");
            Assert.AreEqual(2.5f, FlightModel.SlingshotSpeed(5f, 90f), 1e-4f);
            Assert.AreEqual(5f, FlightModel.SlingshotSpeed(5f, 180f), 1e-4f);
            Assert.AreEqual(5f, FlightModel.SlingshotSpeed(5f, 400f), 1e-4f, "반 바퀴 넘게 돌아도 최대까지만");
        }

        [Test]
        public void HungryStart_LowersStaminaCeiling_UpToHalf()
        {
            var m = new FlightModel(new FlightParams { hungerStaminaLoss = 0.9f });
            m.Reset(new Vector3(0, 500f, 0), 0f, 20f);
            Assert.AreEqual(m.Params.maxStamina * 0.5f, m.StaminaCeiling, 1e-3f, "절반까지만 준다");
            Assert.AreEqual(m.StaminaCeiling, m.Stamina, 1e-3f);
            m.Eat(20f);
            Assert.Greater(m.StaminaCeiling, m.Params.maxStamina * 0.5f, "공중에서 먹으면 풀린다");
        }

        [Test]
        public void Cobra_NeedsSpeedAndStamina()
        {
            Assert.IsFalse(NewAgile(speed: 10f).TryCobra(), "느리면 못 쓴다");
            var tired = NewAgile();
            tired.Stamina = 1f;
            Assert.IsFalse(tired.TryCobra(), "스태미나가 없으면 못 쓴다");
        }

        [Test]
        public void Cobra_HoldingKeepsItUp_AndBleedsMoreSpeed()
        {
            float Run(bool hold, out float upFor, out float stamina)
            {
                var m = NewAgile(speed: 30f);
                m.Params.airFatiguePerSecond = 0f;
                m.HoldCobra = hold;
                Assert.IsTrue(m.TryCobra());
                upFor = 0f;
                for (float t = 0; t < 4f && m.InCobra; t += Dt)
                {
                    m.Step(Dt, new Vector2(0f, 1f));
                    if (m.PoseAngle > m.Params.cobraMaxAngle - 1f) upFor += Dt;
                }
                stamina = m.Stamina;
                Assert.IsFalse(m.InCobra, "끝내 몸을 눕힌다");
                Assert.AreEqual(0f, m.Pitch, 1e-3f, "당기고 있어도 가는 방향은 그대로");
                return m.Speed;
            }
            float tapSpeed = Run(false, out float tapUp, out float tapStamina);
            float holdSpeed = Run(true, out float holdUp, out float holdStamina);
            Assert.Greater(holdUp, tapUp + 1f, "누르는 동안 몸을 세운 채 버틴다");
            Assert.Less(holdSpeed, tapSpeed, "오래 버티면 속도가 더 빠진다");
            Assert.Less(holdStamina, tapStamina, "버티는 동안 스태미나가 든다");
        }

        [Test]
        public void Cobra_ReportsItsTimeline_ForTheAnimation()
        {
            var m = NewAgile(speed: 30f);
            Assert.AreEqual(-1f, m.CobraTime, 1e-4f, "기동 전에는 -1");
            m.HoldCobra = true;
            Assert.IsTrue(m.TryCobra());
            m.Step(Dt, Vector2.zero);
            Assert.Greater(m.CobraTime, 0f);
            Assert.AreEqual(0f, m.CobraRecover, 1e-4f, "버티는 동안은 0");
            for (float t = 0; t < 1.5f; t += Dt) m.Step(Dt, Vector2.zero);
            Assert.AreEqual(0f, m.CobraRecover, 1e-4f, "누르고 있으면 계속 버틴다");
            m.HoldCobra = false;
            float last = 0f;
            bool rose = false;
            while (m.InCobra)
            {
                m.Step(Dt, Vector2.zero);
                if (m.InCobra) { Assert.GreaterOrEqual(m.CobraRecover, last - 1e-4f, "돌아오는 진행은 줄지 않는다"); rose |= m.CobraRecover > 0.5f; last = m.CobraRecover; }
            }
            Assert.IsTrue(rose, "놓으면 0에서 1로 돌아온다");
            Assert.AreEqual(-1f, m.CobraTime, 1e-4f);
        }

        [Test]
        public void Cobra_FromBrake_RisesFromTheBrakePose_WithoutDipping()
        {
            var m = NewAgile(speed: 30f);
            m.WantBrake = true;
            for (float t = 0; t < 0.5f; t += Dt) m.Step(Dt, Vector2.zero);
            float brakePose = m.PoseAngle;
            Assert.Greater(brakePose, 10f);
            m.HoldCobra = true;
            Assert.IsTrue(m.TryCobra());
            float last = brakePose;
            for (float t = 0; t < 0.3f; t += Dt)
            {
                m.Step(Dt, Vector2.zero);
                Assert.GreaterOrEqual(m.PoseAngle, last - 1e-3f, "제동하며 든 몸에서 이어서 세운다 (내려갔다 올라가지 않는다)");
                last = m.PoseAngle;
            }
        }

        [Test]
        public void Cobra_OvershootsPastVertical_ThenNoseDipsBelowLevelOnRecovery()
        {
            var m = NewAgile(speed: 30f);
            var p = m.Params;
            m.HoldCobra = true;
            Assert.IsTrue(m.TryCobra());
            float peak = 0f, low = 0f;
            for (float t = 0; t < 1.2f; t += Dt) { m.Step(Dt, Vector2.zero); peak = Mathf.Max(peak, m.PoseAngle); }
            Assert.Greater(peak, 90f, "수직을 넘겨 배를 앞으로 내민다");
            Assert.Greater(peak, p.cobraMaxAngle + 1f, "홱 세운 기수가 조금 넘쳤다가");
            Assert.AreEqual(p.cobraMaxAngle, m.PoseAngle, 0.5f, "자리 잡는다");
            m.HoldCobra = false;
            while (m.InCobra) { m.Step(Dt, Vector2.zero); low = Mathf.Min(low, m.PoseAngle); }
            Assert.Less(low, -p.cobraNoseDip * 0.5f, "놓으면 기수가 수평 아래로 살짝 떨어졌다가");
            for (float t = 0; t < 0.5f; t += Dt) m.Step(Dt, Vector2.zero);
            Assert.AreEqual(0f, m.PoseAngle, 0.01f, "돌아온다");
        }

        [Test]
        public void Kulbit_PullingThroughAfterCobra_FlipsAFullTurnBackwards_InPlace()
        {
            var m = NewAgile(speed: 30f);
            var p = m.Params;
            bool started = false;
            m.KulbitStarted += () => started = true;
            m.HoldCobra = true;
            Assert.IsTrue(m.TryCobra());
            float before = 0f;
            for (float t = 0; t < 0.4f; t += Dt) m.Step(Dt, Vector2.zero);
            before = m.Stamina;
            // 제동만 놓고 계속 당긴다
            m.HoldCobra = false;
            m.PullThrough = true;
            m.Step(Dt, Vector2.zero);
            Assert.IsTrue(m.InKulbit && started, "몸을 세운 뒤 제동을 놓고 당기면 쿨빗");
            Assert.AreEqual(before - p.kulbitStaminaCost, m.Stamina, 0.5f);
            float last = m.PoseAngle, peak = 0f;
            bool monotonic = true;
            while (m.InKulbit)
            {
                m.Step(Dt, Vector2.zero);
                if (!m.InKulbit) break;
                if (m.PoseAngle < last - 1e-3f) monotonic = false;
                last = m.PoseAngle;
                peak = Mathf.Max(peak, m.PoseAngle);
            }
            Assert.IsTrue(monotonic, "한 방향으로 계속 넘어간다");
            Assert.Greater(peak, 350f, "뒤로 한 바퀴를 채운다");
            m.PullThrough = false;
            for (float t = 0; t < 1f; t += Dt) m.Step(Dt, Vector2.zero);
            Assert.IsFalse(m.InCobra);
            Assert.AreEqual(0f, m.PoseAngle, 0.01f, "원래 자세로 돌아온다");
            Assert.AreEqual(0f, m.Yaw, 1e-3f, "가는 방향은 그대로");
            Assert.Less(m.Speed, p.stallSpeed * 1.6f, "거의 실속 직전까지 느려져 나온다");
        }

        [Test]
        public void Kulbit_NeedsPullThrough_AndStamina()
        {
            var m = NewAgile(speed: 30f);
            m.HoldCobra = true;
            Assert.IsTrue(m.TryCobra());
            for (float t = 0; t < 1.5f; t += Dt) { m.Step(Dt, Vector2.zero); Assert.IsFalse(m.InKulbit, "제동하며 버티면 코브라 그대로"); }

            var weak = NewAgile(speed: 30f);
            weak.HoldCobra = true;
            Assert.IsTrue(weak.TryCobra());
            for (float t = 0; t < 0.4f; t += Dt) weak.Step(Dt, Vector2.zero);
            weak.Stamina = weak.Params.kulbitStaminaCost * 0.5f;
            weak.HoldCobra = false;
            weak.PullThrough = true;
            for (float t = 0; t < 0.5f; t += Dt) { weak.Step(Dt, Vector2.zero); Assert.IsFalse(weak.InKulbit, "스태미나가 모자라면 못 돈다"); }

            var early = NewAgile(speed: 30f);
            early.PullThrough = true;
            Assert.IsTrue(early.TryCobra());
            early.Step(Dt, Vector2.zero);
            Assert.IsFalse(early.InKulbit, "몸을 다 세우기 전에는 넘어가지 않는다");
        }

        [Test]
        public void AirBrake_SlowsDown_ButNeverStalls()
        {
            var m = NewAgile(speed: 30f);
            m.WantBrake = true;
            for (float t = 0; t < 1f; t += Dt) m.Step(Dt, Vector2.zero);
            Assert.Less(m.Speed, 24f, "누르는 동안 감속한다");
            Assert.IsTrue(m.Braking, "제동 중임을 연출에 알린다");
            Assert.Greater(m.PoseAngle, 5f, "날개를 펴며 몸을 조금 든다");
            for (float t = 0; t < 10f; t += Dt) m.Step(Dt, Vector2.zero);
            Assert.GreaterOrEqual(m.Speed, m.Params.stallSpeed * 1.2f - 0.5f, "실속 아래로는 줄이지 않는다");
            var glide = NewAgile(speed: m.Speed);
            float g0 = glide.Position.y;
            for (float t = 0; t < 3f; t += Dt) glide.Step(Dt, Vector2.zero);
            var braking = NewAgile(speed: m.Speed);
            braking.WantBrake = true;
            float b0 = braking.Position.y;
            for (float t = 0; t < 3f; t += Dt) braking.Step(Dt, Vector2.zero);
            Assert.Less(b0 - braking.Position.y, g0 - glide.Position.y, "편 날개가 공기를 받아 같은 속도로 그냥 날 때보다 덜 가라앉는다");
            m.WantBrake = false;
            for (float t = 0; t < 1f; t += Dt) m.Step(Dt, Vector2.zero);
            Assert.AreEqual(0f, m.PoseAngle, 0.01f, "놓으면 몸을 다시 눕힌다");
        }

        [Test]
        public void Cobra_RearsUp_BrakesHard_AndKeepsHeading()
        {
            var m = NewAgile(speed: 30f);
            var p = m.Params;
            float stamina = m.Stamina;
            Assert.IsTrue(m.TryCobra());
            Assert.AreEqual(stamina - p.cobraStaminaCost, m.Stamina, 1e-3f);
            Assert.IsFalse(m.TryCobra(), "기동 중에는 다시 못 쓴다");

            float y0 = m.Position.y, peak = 0f;
            for (float t = 0; t < p.cobraDuration + 0.5f; t += Dt)
            {
                m.Step(Dt, Vector2.zero);
                peak = Mathf.Max(peak, m.PoseAngle);
            }
            Assert.Greater(peak, p.cobraMaxAngle - 5f, "몸을 거의 수직 너머로 세운다");
            Assert.IsFalse(m.InCobra);
            Assert.AreEqual(0f, m.PoseAngle, 0.01f, "끝나면 몸을 다시 눕힌다");
            Assert.Less(m.Speed, 30f * 0.6f, "크게 감속한다");
            Assert.GreaterOrEqual(m.Speed, p.stallSpeed, "실속하지는 않는다");
            Assert.AreEqual(0f, m.Yaw, 1e-3f, "가는 방향은 그대로");
            Assert.AreEqual(0f, m.Pitch, 1e-3f);
            Assert.Greater(m.Position.z, 5f, "앞으로 계속 나아간다");
            Assert.Greater(m.Position.y, y0 - 3f, "기동 중에 푹 꺼지지 않는다");
        }

        [Test]
        public void Hover_NeedsTheUpgrade()
        {
            var m = NewHatchling(speed: 25f);
            m.WantHover = true;
            Run(m, 0.5f, Vector2.zero);
            Assert.IsFalse(m.Hovering);
        }

        [Test]
        public void Hover_BrakesFasterWhenFaster_ButNotInstantly()
        {
            var m = NewAgile(speed: 40f);
            m.WantHover = true;
            m.Step(Dt, Vector2.zero);
            Assert.IsTrue(m.Hovering);
            Assert.Greater(m.Speed, 35f, "뚝 멈추지 않는다");
            float lostFast = 40f - m.Speed;

            var slow = NewAgile(speed: 10f);
            slow.WantHover = true;
            slow.Step(Dt, Vector2.zero);
            Assert.Greater(lostFast, (10f - slow.Speed) * 2f, "빠를수록 세게 제동한다");

            Run(m, 3f, Vector2.zero);
            Assert.AreEqual(0f, m.Speed, 0.01f, "결국 멈춘다");
            Assert.IsFalse(m.IsStalling, "정지 비행은 실속이 아니다");
        }

        [Test]
        public void Hover_HoldsAltitude_AndDrainsStamina()
        {
            var m = NewAgile(speed: 20f);
            m.WantHover = true;
            Run(m, 2f, Vector2.zero);
            float y = m.Position.y, stamina = m.Stamina;
            Run(m, 1f, Vector2.zero);
            Assert.AreEqual(y, m.Position.y, 0.05f, "제자리에 떠 있는다");
            Assert.AreEqual(stamina - m.Params.hoverStaminaPerSecond, m.Stamina, 0.5f);
        }

        [Test]
        public void Hover_StickTurnsAndAims()
        {
            var m = NewAgile(speed: 5f);
            m.WantHover = true;
            Run(m, 1f, new Vector2(1f, 0f));
            Assert.AreEqual(m.Params.hoverTurnRate, m.Yaw, 3f, "스틱 좌우로 몸을 돌린다");
            Run(m, 3f, new Vector2(0f, 1f));
            Assert.AreEqual(m.Params.hoverMaxPitch, m.Pitch, 0.5f, "위로 겨누는 것은 한계까지만");
        }

        [Test]
        public void Hover_EndsWhenStaminaRunsOut_OrReleased()
        {
            var m = NewAgile(speed: 20f);
            m.WantHover = true;
            Run(m, 1f, Vector2.zero);
            m.WantHover = false;
            m.Step(Dt, Vector2.zero);
            Assert.IsFalse(m.Hovering);
            Assert.GreaterOrEqual(m.Speed, m.Params.stallSpeed, "풀면 실속하지 않을 속도로 다시 나아간다");

            var spent = NewAgile(speed: 20f);
            spent.WantHover = true;
            Run(spent, spent.Params.maxStamina / spent.Params.hoverStaminaPerSecond + 1f, Vector2.zero);
            Assert.IsFalse(spent.Hovering, "스태미나가 바닥나면 풀린다");
        }

        // ───────── 입력 동작 ─────────

        [Test]
        public void MouseSteer_CenterIsNeutral_EdgesAreFullStick()
        {
            var screen = new Vector2(1920f, 1080f);
            Assert.AreEqual(Vector2.zero, MouseSteer.Stick(screen * 0.5f, screen));
            var right = MouseSteer.Stick(new Vector2(1920f, 540f), screen);
            Assert.AreEqual(1f, right.x, 1e-4f);
            Assert.AreEqual(0f, right.y, 1e-4f);
            var up = MouseSteer.Stick(new Vector2(960f, 540f + 1080f * MouseSteer.RadiusFraction * 0.5f), screen);
            Assert.Greater(up.y, 0.3f);
            Assert.Less(up.y, 0.6f);
            Assert.LessOrEqual(MouseSteer.Stick(Vector2.zero, screen).magnitude, 1f + 1e-4f);
        }

        [Test]
        public void Loop_Disabled_ClampsAtMaxPitchUp()
        {
            var m = new FlightModel(new FlightParams { allowLoops = false });
            m.Reset(new Vector3(0, 300f, 0), 0f, 40f);
            Run(m, 3f, new Vector2(0, 1));
            Assert.LessOrEqual(m.Pitch, m.Params.maxPitchUp + 0.01f);
            Assert.IsFalse(m.IsInverted);
        }

        [Test]
        public void Pitch_IsHeld_AfterReleasingStick()
        {
            var m = NewHatchling(speed: 25f); // 실속하지 않을 속도
            Run(m, 0.5f, new Vector2(0, -1));
            float pitched = m.Pitch;
            Assert.Less(pitched, -20f);
            Run(m, 1f, Vector2.zero);
            Assert.AreEqual(pitched, m.Pitch, 0.01f, "손을 뗐는데 기수가 수평으로 돌아감");
        }

        [Test]
        public void Bank_IsHeld_AndKeepsTurning_AfterReleasingStick()
        {
            var m = NewHatchling(speed: 25f);
            Run(m, 0.3f, new Vector2(1, 0));
            float banked = m.Bank;
            Assert.Greater(banked, 15f);
            float yawBefore = m.Yaw;
            Run(m, 1f, Vector2.zero);
            Assert.AreEqual(banked, m.Bank, 0.01f, "손을 뗐는데 기울기가 수평으로 돌아감");
            Assert.Greater(m.Yaw, yawBefore + 10f, "기울어진 채로 선회가 계속되지 않음");
        }

        [Test]
        public void Bank_ReturnsToLevel_OnlyWithOppositeInput()
        {
            var m = NewHatchling(speed: 25f);
            Run(m, 0.3f, new Vector2(1, 0));
            Run(m, 0.3f, new Vector2(-1, 0));
            Assert.AreEqual(0f, m.Bank, 2f);
        }

        /// <summary>stick으로 seconds 동안 돌리며 몸이 옆으로 돈 총 각도 (deg, + = 오른쪽)</summary>
        static float RollAngle(FlightModel m, float seconds, Vector2 stick)
        {
            float total = 0f;
            for (float t = 0; t < seconds; t += Dt)
            {
                float before = m.Bank;
                m.Step(Dt, stick);
                total += Mathf.DeltaAngle(before, m.Bank);
            }
            return total;
        }

        [Test]
        public void Roll_HoldingFullStick_GoesAllTheWayAround()
        {
            var m = NewHatchling(altitude: 300f, speed: 25f);
            float rolled = RollAngle(m, 4f, new Vector2(1, 0));
            Assert.Greater(rolled, 360f, "스틱을 계속 밀어도 옆으로 한 바퀴를 못 돎");
            Assert.LessOrEqual(Mathf.Abs(m.Bank), 180f);

            var left = NewHatchling(altitude: 300f, speed: 25f);
            Assert.Less(RollAngle(left, 4f, new Vector2(-1, 0)), -360f, "왼쪽으로도 돌아야 함");
        }

        [Test]
        public void Roll_IsSmooth_NeverPausesOrSlowsWhileHeld()
        {
            // 계속 밀면 45도(maxBank)에서 멈칫하지 않고 점점 빨라지며 돈다
            var m = NewHatchling(altitude: 300f, speed: 25f);
            float lastStep = 0f;
            for (float t = 0; t < 2f; t += Dt)
            {
                float before = m.Bank;
                m.Step(Dt, new Vector2(1, 0));
                float step = Mathf.DeltaAngle(before, m.Bank);
                Assert.Greater(step, 0f, $"{t:0.00}초에 멈춤 (기울기 {before:0})");
                Assert.GreaterOrEqual(step, lastStep - 1e-4f, $"{t:0.00}초에 느려짐 (기울기 {before:0})");
                lastStep = step;
            }
        }

        [Test]
        public void Roll_Released_KeepsWhateverAngle_EvenUpsideDown()
        {
            // 손을 떼면 어느 각도든 그대로 유지한다 (저절로 한 바퀴를 마저 돌거나 수평으로 돌아가지 않음)
            foreach (float seconds in new[] { 0.3f, 0.6f, 0.9f, 1.2f })
            {
                var m = NewHatchling(altitude: 300f, speed: 25f);
                Run(m, seconds, new Vector2(1, 0));
                float held = m.Bank;
                Run(m, 2f, Vector2.zero);
                Assert.AreEqual(held, m.Bank, 0.01f, $"{seconds}초 밀고 뗐더니 {held:0}도에서 저절로 움직임");
            }
            var over = NewHatchling(altitude: 300f, speed: 25f);
            for (float t = 0; t < 3f && !over.IsRolledOver; t += Dt) over.Step(Dt, new Vector2(1, 0));
            Run(over, 2f, Vector2.zero);
            Assert.IsTrue(over.IsRolledOver, "뒤집힌 채 손을 떼도 뒤집힌 채로 남아야 함");
        }

        [Test]
        public void Roll_Disabled_ClampsAtMaxBank()
        {
            var m = new FlightModel(new FlightParams { allowRolls = false });
            m.Reset(new Vector3(0, 300f, 0), 0f, 25f);
            Run(m, 3f, new Vector2(1, 0));
            Assert.AreEqual(m.Params.maxBank, m.Bank, 0.01f);
        }

        [Test]
        public void TurnFactor_FullFromMaxBankToKnifeEdge_ZeroUpsideDown()
        {
            Assert.AreEqual(0.5f, FlightModel.TurnFactor(22.5f, 45f), 1e-4f);
            Assert.AreEqual(1f, FlightModel.TurnFactor(45f, 45f), 1e-4f);
            Assert.AreEqual(1f, FlightModel.TurnFactor(90f, 45f), 1e-4f);
            Assert.AreEqual(0f, FlightModel.TurnFactor(180f, 45f), 1e-4f);
            Assert.AreEqual(-1f, FlightModel.TurnFactor(-60f, 45f), 1e-4f);
            Assert.AreEqual(-0.5f, FlightModel.TurnFactor(225f, 45f), 1e-4f, "225 = -135");
        }

        [Test]
        public void BodyAxes_MatchRotation()
        {
            foreach (var (p, y, b) in new[] { (0f, 0f, 0f), (30f, 45f, 0f), (-20f, 200f, 60f), (10f, -30f, -90f), (120f, 10f, 30f) })
            {
                FlightModel.BodyAxes(p, y, b, out var f, out var u, out var r);
                var q = Quaternion.Euler(-p, y, -b);
                Assert.Less(Vector3.Distance(q * Vector3.forward, f), 1e-4f, $"forward {p},{y},{b}");
                Assert.Less(Vector3.Distance(q * Vector3.up, u), 1e-4f, $"up {p},{y},{b}");
                Assert.Less(Vector3.Distance(q * Vector3.right, r), 1e-4f, $"right {p},{y},{b}");
            }
        }

        [Test]
        public void PullUp_WhileBankedLeft90_TurnsLeft_NotSkyward()
        {
            float pitch = 0f, yaw = 0f, bank = -90f;
            for (int i = 0; i < 30; i++) FlightModel.PitchInBody(ref pitch, ref yaw, ref bank, 1f, true);
            Assert.AreEqual(-30f, yaw, 0.1f, "왼쪽으로 90도 기울이고 당기면 왼쪽으로 돌아야 함");
            Assert.AreEqual(0f, pitch, 0.1f, "하늘 쪽으로 들리면 안 됨");
            Assert.AreEqual(-90f, bank, 0.1f);
        }

        [Test]
        public void PullUp_WhileBankedRight45_GoesUpAndRight()
        {
            float pitch = 0f, yaw = 0f, bank = 45f;
            for (int i = 0; i < 20; i++) FlightModel.PitchInBody(ref pitch, ref yaw, ref bank, 1f, true);
            Assert.Greater(pitch, 10f);
            Assert.Greater(yaw, 10f);
        }

        [Test]
        public void PullUp_Level_IsPlainPitch_AndLoopsKeepInvertedForm()
        {
            float pitch = 0f, yaw = 10f, bank = 0f;
            FlightModel.PitchInBody(ref pitch, ref yaw, ref bank, 25f, true);
            Assert.AreEqual(25f, pitch, 1e-4f);
            Assert.AreEqual(10f, yaw, 1e-4f);

            // 살짝 기운 채 공중제비: 수직을 넘어가도 방향이 반 바퀴 돌지 않고 기수가 90을 넘는다 (카메라가 휙 돌지 않게)
            pitch = 80f; yaw = 10f; bank = 5f;
            for (int i = 0; i < 40; i++)
            {
                FlightModel.PitchInBody(ref pitch, ref yaw, ref bank, 1f, true);
                Assert.AreEqual(10f, yaw, 15f, $"{i}걸음: 방향이 휙 돎 ({pitch:0}, {yaw:0}, {bank:0})");
            }
            Assert.Greater(pitch, 110f);
            Assert.Less(Mathf.Abs(bank), 15f);
        }

        [Test]
        public void SplitS_RolledUpsideDown_PullThrough_EndsUprightHeadingBack()
        {
            // 옆으로 뒤집힌 채 당기면 아래로 반 바퀴 돌아 반대 방향으로 똑바로 나온다 (급강하 한계에 막히지 않음)
            var m = NewHatchling(altitude: 500f, speed: 30f);
            m.Bank = 180f;
            float lowest = 0f;
            for (float t = 0; t < 3.2f; t += Dt)
            {
                m.Step(Dt, new Vector2(0, 1));
                lowest = Mathf.Min(lowest, m.Pitch);
            }
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, m.Bank)), 30f, $"똑바로 서야 함 (기울기 {m.Bank:0})");
            Assert.AreEqual(180f, Mathf.Abs(Mathf.DeltaAngle(0f, m.Yaw)), 30f, $"반대 방향 (방향 {m.Yaw:0})");
        }

        [Test]
        public void PullUp_UpsideDownFromRoll_DivesTowardGround()
        {
            float pitch = 0f, yaw = 0f, bank = 180f;
            for (int i = 0; i < 20; i++) FlightModel.PitchInBody(ref pitch, ref yaw, ref bank, 1f, true);
            Assert.AreEqual(-20f, pitch, 0.5f, "뒤집힌 채 당기면 등 쪽 = 땅 쪽");
        }

        [Test]
        public void Immelmann_LoopUpsideDown_ThenHalfRoll_IsUprightAgain()
        {
            // 기수를 올려 뒤집힌 채 날다가 옆으로 반 바퀴 돌면 똑바로 선 자세로 본다 (카메라가 거꾸로 따라가지 않게)
            var m = NewHatchling(altitude: 500f, speed: 30f);
            m.Pitch = 175f; // 공중제비 꼭대기를 지나 뒤집힌 채 거꾸로 날아감
            Assert.IsTrue(m.IsInverted);
            for (float t = 0; t < 3f && (m.IsInverted || Mathf.Abs(m.Bank) > 20f); t += Dt) m.Step(Dt, new Vector2(1, 0));
            Assert.IsFalse(m.IsInverted, "뒤집힌 표현이 남아 있음");
            Assert.Less(Mathf.Abs(m.Bank), 90f);

            FlightModel.BodyAxes(m.Pitch, m.Yaw, m.Bank, out _, out var up, out _);
            Assert.Greater(up.y, 0f, "등이 하늘을 향해야 함");
        }

        [Test]
        public void DoublyFlipped_SwitchKeepsTheSameAttitude()
        {
            var m = NewHatchling(altitude: 500f, speed: 30f);
            m.Pitch = 170f;
            m.Bank = 95f;
            FlightModel.BodyAxes(m.Pitch, m.Yaw, m.Bank, out var f0, out var u0, out _);
            m.Step(Dt, Vector2.zero);
            FlightModel.BodyAxes(m.Pitch, m.Yaw, m.Bank, out var f1, out var u1, out _);
            Assert.IsFalse(m.IsInverted);
            Assert.Less(Vector3.Distance(f0, f1), 0.05f, "같은 쪽을 향해야 함");
            Assert.Less(Vector3.Distance(u0, u1), 0.05f, "같은 쪽이 위여야 함");
        }

        /// <summary>수평으로 날며 interval초마다 날갯짓한 뒤의 속도</summary>
        static float LevelFlightSpeed(FlightParams p, float seconds, float interval)
        {
            var m = new FlightModel(p);
            m.Launch(new Vector3(0, 300f, 0), 0f, new LaunchPlan { power = 1f, height = 0f, grade = LaunchGrade.Good });
            m.Pitch = 0f;
            Run(m, seconds, Vector2.zero, interval);
            return m.Speed;
        }

        [Test]
        public void Adult_JustFlyingLevel_BreaksTheSoundBarrier()
        {
            // 소닉붐 = 61 m/s (SpeedJuice 마지막 단계, 그리핀을 따돌리는 속도). 성체 드래곤은 숙이지 않고 날기만 해도 넘는다
            var adult = UnityEditor.AssetDatabase.LoadAssetAtPath<DragonStageData>("Assets/_Project/Data/Stage_Adult.asset").flight;
            Assert.Greater(LevelFlightSpeed(adult, 7f, 1f), 61f, "1초에 한 번 날갯짓하며 수평으로 7초 날면 소닉붐");
            Assert.Greater(LevelFlightSpeed(adult, 4f, adult.idealFlapInterval), 61f, "박자 맞춰 날갯짓하면 4초 안에");

            var juvenile = UnityEditor.AssetDatabase.LoadAssetAtPath<DragonStageData>("Assets/_Project/Data/Stage_Juvenile.asset").flight;
            Assert.Less(LevelFlightSpeed(juvenile, 10f, juvenile.idealFlapInterval), 61f, "청소년은 수평으로는 못 닿는다");
        }

        [Test]
        public void Turning_ChangesYaw()
        {
            var m = NewHatchling();
            Run(m, 0.4f, new Vector2(1, 0)); // 기울인 뒤 손을 떼도 기울기만큼 돈다
            Run(m, 1f, Vector2.zero);
            Assert.Greater(m.Yaw, 30f);
        }

        [Test]
        public void GentleTouchdown_IsLanding()
        {
            var p = new FlightParams();
            var v = new Vector3(0, -2f, 12f);
            Assert.AreEqual(ImpactType.Landed, FlightRules.ClassifyImpact(v, Vector3.up, p));
        }

        [Test]
        public void SteepDive_IntoGround_IsCrash()
        {
            var p = new FlightParams();
            var v = new Vector3(0, -15f, 20f);
            Assert.AreEqual(ImpactType.Crashed, FlightRules.ClassifyImpact(v, Vector3.up, p));
        }

        [Test]
        public void HittingWall_IsAlwaysCrash()
        {
            var p = new FlightParams();
            var v = new Vector3(0, 0f, 5f);
            Assert.AreEqual(ImpactType.Crashed, FlightRules.ClassifyImpact(v, Vector3.back, p));
        }

        // ── 이륙: 달리기(파워) + 웅크리기(높이) ──

        [Test]
        public void RunUp_TappingBuildsSpeed_AndStoppingSlowsDown()
        {
            var p = new FlightParams();
            var run = new RunUpModel(100f);
            for (int i = 0; i < 3; i++) run.Tap(p);
            Assert.AreEqual(p.runTapAccel * 3f, run.RunSpeed, 1e-4f);
            float before = run.RunSpeed;
            for (int i = 0; i < 25; i++) run.Step(Dt, p);
            Assert.Less(run.RunSpeed, before, "탭을 멈추면 느려져야 함");
            Assert.Greater(run.Distance, 0f);
        }

        [Test]
        public void RunUp_CanOnlyCrouchInJumpZone()
        {
            var p = new FlightParams { jumpZoneLength = 5f };
            var run = new RunUpModel(20f);
            Assert.IsFalse(run.TryCrouch(p), "구간 밖에서는 웅크릴 수 없음");
            run.Tap(p);
            while (!run.InJumpZone(p)) { run.Tap(p); run.Step(Dt, p); }
            Assert.IsTrue(run.TryCrouch(p));
            Assert.IsTrue(run.IsCrouching);
        }

        [Test]
        public void RunUp_CrouchingKeepsTheRunSpeed()
        {
            var p = new FlightParams { jumpZoneLength = 5f };
            var run = new RunUpModel(20f);
            while (!run.InJumpZone(p)) { run.Tap(p); run.Step(Dt, p); }
            float before = run.RunSpeed;
            Assert.Greater(before, 0f);
            Assert.IsTrue(run.TryCrouch(p));
            for (int i = 0; i < 20; i++) run.Step(Dt, p);
            Assert.AreEqual(before, run.RunSpeed, 1e-4f, "웅크리는 동안 달리기 속도가 그대로");
            Assert.AreEqual(run.PowerFraction(p), run.Release(p).power, 1e-4f);
        }

        [Test]
        public void AllPerfect_NeedsTopRunSpeedAndPerfectJump()
        {
            var p = new FlightParams();
            Assert.IsTrue(RunUpModel.IsAllPerfect(RunUpModel.Evaluate(p.runMaxSpeed, 0.5f, p.crouchFullTime, p), p));
            Assert.IsFalse(RunUpModel.IsAllPerfect(RunUpModel.Evaluate(p.runMaxSpeed * 0.7f, 0.5f, p.crouchFullTime, p), p), "덜 달림");
            Assert.IsFalse(RunUpModel.IsAllPerfect(RunUpModel.Evaluate(p.runMaxSpeed, 0.5f, p.crouchFullTime * 0.5f, p), p), "덜 웅크림");
            Assert.IsFalse(RunUpModel.IsAllPerfect(RunUpModel.Evaluate(p.runMaxSpeed, -0.5f, p.crouchFullTime, p), p), "넘어감");
        }

        [Test]
        public void AllPerfectLaunch_GivesOverflowStamina()
        {
            var p = new FlightParams();
            var perfect = new FlightModel(p);
            var good = new FlightModel(p);
            perfect.Launch(Vector3.up * 500f, 0f, RunUpModel.Evaluate(p.runMaxSpeed, 0.5f, p.crouchFullTime, p));
            good.Launch(Vector3.up * 500f, 0f, RunUpModel.Evaluate(p.runMaxSpeed * 0.7f, 0.5f, p.crouchFullTime, p));
            Assert.AreEqual(p.maxStamina * p.perfectLaunchOverflow, perfect.Overflow, 1e-3f, "모두 완벽이면 넘치는 스태미나");
            Assert.AreEqual(0f, good.Overflow, 1e-4f, "덜 달리면 없음");
        }

        [Test]
        public void AllPerfectLaunch_DivesFaster()
        {
            var p = new FlightParams();
            var perfect = new FlightModel(p);
            var good = new FlightModel(p);
            var all = RunUpModel.Evaluate(p.runMaxSpeed, 0.5f, p.crouchFullTime, p);
            var almost = RunUpModel.Evaluate(p.runMaxSpeed * 0.7f, 0.5f, p.crouchFullTime, p);
            perfect.Launch(Vector3.up * 500f, 0f, all);
            good.Launch(Vector3.up * 500f, 0f, almost);
            Assert.IsTrue(perfect.PerfectLaunch);
            Assert.IsFalse(good.PerfectLaunch);

            // 같은 속도 · 같은 자세에서 똑같이 내리꽂는다
            foreach (var m in new[] { perfect, good })
            {
                m.Speed = 20f;
                m.Pitch = -p.maxPitchDown;
                m.VerticalSpeed = 0f;
            }
            for (int i = 0; i < 60; i++)
            {
                perfect.Step(Dt, Vector2.zero);
                good.Step(Dt, Vector2.zero);
            }
            Assert.Greater(perfect.Speed, good.Speed + 1f, "모두 완벽하면 내리꽂을 때 더 빨라진다");

            // 다음 비행에서는 풀린다
            perfect.Reset(Vector3.zero, 0f, 10f);
            Assert.IsFalse(perfect.PerfectLaunch);
        }

        [Test]
        public void RunUp_PassingTheEdge_IsStumble()
        {
            var p = new FlightParams();
            var plan = RunUpModel.Evaluate(p.runMaxSpeed, -0.2f, p.crouchFullTime, p);
            Assert.AreEqual(LaunchGrade.Stumble, plan.grade);
            Assert.AreEqual(0f, plan.height);
        }

        [Test]
        public void Crouch_FullDepthAtEdge_IsPerfect_EarlyOrShallowIsWorse()
        {
            var p = new FlightParams();
            var perfect = RunUpModel.Evaluate(p.runMaxSpeed, 0.5f, p.crouchFullTime, p);
            var early = RunUpModel.Evaluate(p.runMaxSpeed, p.jumpZoneLength, p.crouchFullTime, p);
            var shallow = RunUpModel.Evaluate(p.runMaxSpeed, 0.5f, p.crouchFullTime * 0.3f, p);

            Assert.AreEqual(LaunchGrade.Perfect, perfect.grade);
            Assert.AreEqual(1f, perfect.height, 1e-4f);
            Assert.AreEqual(LaunchGrade.Weak, early.grade);
            Assert.AreEqual(LaunchGrade.Weak, shallow.grade);
            Assert.Less(early.height, perfect.height);
            Assert.Less(shallow.height, perfect.height);
        }

        [Test]
        public void RunPower_OnlyAffectsSpeed_CrouchOnlyAffectsHeight()
        {
            var p = new FlightParams();
            var slow = RunUpModel.Evaluate(0f, 0.5f, p.crouchFullTime, p);
            var fast = RunUpModel.Evaluate(p.runMaxSpeed, 0.5f, p.crouchFullTime, p);
            Assert.AreEqual(0f, slow.power, 1e-4f);
            Assert.AreEqual(1f, fast.power, 1e-4f);
            Assert.AreEqual(slow.height, fast.height, 1e-4f);
        }

        static float LaunchAndMeasure(float power, float height, LaunchGrade grade, out float speed)
        {
            var m = new FlightModel(new FlightParams());
            m.Launch(new Vector3(0, 30f, 0), 0f, new LaunchPlan { power = power, height = height, grade = grade });
            speed = m.Speed;
            float maxY = m.Position.y;
            for (float t = 0; t < 3f; t += Dt)
            {
                m.Step(Dt, Vector2.zero);
                maxY = Mathf.Max(maxY, m.Position.y);
            }
            return maxY;
        }

        [Test]
        public void Launch_PowerGivesSpeed_HeightGivesAltitude()
        {
            LaunchAndMeasure(0f, 0f, LaunchGrade.Weak, out float weakSpeed);
            LaunchAndMeasure(1f, 0f, LaunchGrade.Weak, out float fastSpeed);
            Assert.Greater(fastSpeed, weakSpeed, "잘 달리면 더 빠르게 출발");

            float lowY = LaunchAndMeasure(0.5f, 0f, LaunchGrade.Weak, out _);
            float highY = LaunchAndMeasure(0.5f, 1f, LaunchGrade.Good, out _);
            float perfectY = LaunchAndMeasure(0.5f, 1f, LaunchGrade.Perfect, out _);
            Assert.Greater(highY, lowY + 3f, "잘 웅크리면 확실히 더 높이");
            Assert.Greater(perfectY, highY, "완벽한 도약 보너스");
        }

        [Test]
        public void Stumble_DoesNotGainHeight()
        {
            float stumbleY = LaunchAndMeasure(1f, 1f, LaunchGrade.Stumble, out _);
            Assert.LessOrEqual(stumbleY, 30.01f);
        }

        // ── 지면에 살짝 닿기 ──

        [Test]
        public void GroundAndWall_AreTellApart()
        {
            Assert.IsTrue(FlightRules.IsGround(Vector3.up));
            Assert.IsFalse(FlightRules.IsGround(Vector3.back));
        }

        [Test]
        public void ShallowSkim_CostsLittleHealth()
        {
            var m = NewHatchling(speed: 30f);
            float damage = m.TakeGroundImpact(new Vector3(0, -1f, 30f), Vector3.up); // 빠르지만 거의 수평
            Assert.AreEqual(m.Params.touchDamage, damage, 1e-4f);
            Assert.Greater(m.Health, m.Params.maxHealth * 0.95f);
        }

        [Test]
        public void SteepFastImpact_CostsMuchMore_AndCanKill()
        {
            var p = new FlightParams();
            float shallow = FlightRules.GroundImpactDamage(new Vector3(0, -2f, 20f), Vector3.up, p);
            float steep = FlightRules.GroundImpactDamage(new Vector3(0, -10f, 20f), Vector3.up, p);
            Assert.Greater(steep, shallow * 5f, "가파르게 부딪히면 훨씬 크게 깎임");

            var m = NewHatchling(speed: 35f);
            m.TakeGroundImpact(new Vector3(0, -25f, 25f), Vector3.up); // 거의 내리꽂음
            Assert.IsTrue(m.IsDead);
        }

        [Test]
        public void Skidding_SlowlyDrainsHealth()
        {
            var m = NewHatchling();
            m.Skid(1f);
            Assert.AreEqual(m.Params.maxHealth - m.Params.skidDamagePerSecond, m.Health, 1e-4f);
        }

        [Test]
        public void Skid_StopsSinking_AndSlowsDown()
        {
            var m = NewHatchling(speed: 20f);
            m.Pitch = -10f;
            m.VerticalSpeed = -3f;
            m.Skid(0.5f);
            Assert.AreEqual(0f, m.VerticalSpeed);
            Assert.AreEqual(0f, m.Pitch);
            Assert.Less(m.Speed, 20f);
        }

        [Test]
        public void TouchdownAngle_SteeperLosesMoreSpeed()
        {
            var shallow = NewHatchling(speed: 20f);
            var steep = NewHatchling(speed: 20f);
            float sShallow = shallow.Touchdown(new Vector3(0, -0.5f, 20f), Vector3.up);
            float sSteep = steep.Touchdown(new Vector3(0, -4f, 12f), Vector3.up);

            Assert.Greater(shallow.Speed, steep.Speed, "가파르게 닿을수록 더 많이 감속");
            Assert.Less(sShallow, sSteep, "가파를수록 충격이 큼");
            Assert.Greater(shallow.Speed, 18f, "스치듯 닿으면 거의 그대로");
        }

        [Test]
        public void OnTheGround_StaminaDoesNotRegen()
        {
            var p = new FlightParams();
            var m = new FlightModel(p);
            m.Reset(new Vector3(0, 50, 0), 0f, 20f);
            m.TryFlap();
            float low = m.Stamina;
            m.Grounded = true;
            for (int i = 0; i < 200; i++) m.Step(0.02f, Vector2.zero);
            Assert.AreEqual(low, m.Stamina, 1e-4f, "땅에 닿아 있는 동안은 차지 않는다");
            m.Grounded = false;
            for (int i = 0; i < 100; i++) m.Step(0.02f, Vector2.zero);
            Assert.Greater(m.Stamina, low, "다시 떠오르면 회복된다");
        }

        [Test]
        public void Skid_KeepsGoing_UntilSpeedRunsOut()
        {
            var p = new FlightParams();
            var m = new FlightModel(p);
            m.Reset(Vector3.zero, 0f, 20f);
            m.Skid(1f);
            Assert.IsFalse(m.Stopped, "속도가 남아 있으면 비행이 끝나지 않는다");
            for (int i = 0; i < 20; i++) m.Skid(0.5f);
            Assert.IsTrue(m.Stopped, "마찰로 속도가 다 빠지면 멈춘 것");
        }

        [Test]
        public void ImpactAngle_IsZeroWhenMovingAway()
        {
            Assert.AreEqual(0f, FlightRules.ImpactAngle(new Vector3(0, 2f, 10f), Vector3.up));
            Assert.AreEqual(90f, FlightRules.ImpactAngle(Vector3.down * 5f, Vector3.up), 1e-3f);
        }
    }
}
