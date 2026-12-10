using DragonRecipe.UI;
using NUnit.Framework;
using Step = DragonRecipe.UI.TutorialRules.Step;

namespace DragonRecipe.Tests
{
    public class TutorialRulesTests
    {
        static int DoneUpTo(Step s)
        {
            int d = 0;
            for (int i = 0; i <= (int)s; i++) d = TutorialRules.MarkDone(d, (Step)i);
            return d;
        }

        [Test]
        public void LaunchSteps_FollowTheRunUp()
        {
            var c = new TutorialRules.Context { onGround = true };
            Assert.AreEqual(Step.Run, TutorialRules.Pick(c, 0), "서 있으면 달리기부터");

            c.runStarted = true;
            Assert.AreEqual(Step.None, TutorialRules.Pick(c, DoneUpTo(Step.Run)), "도약 구간 전에는 아무것도");
            c.inJumpZone = true;
            Assert.AreEqual(Step.Crouch, TutorialRules.Pick(c, DoneUpTo(Step.Run)));
            c.crouching = true;
            Assert.AreEqual(Step.Release, TutorialRules.Pick(c, DoneUpTo(Step.Crouch)), "웅크렸으면 떼기");
            Assert.AreEqual(Step.None, TutorialRules.Pick(c, DoneUpTo(Step.Release)));
        }

        [Test]
        public void FlightSteps_WaitForAirTime_ThenSteer()
        {
            var c = new TutorialRules.Context { flying = true, airTime = 0.5f, stamina01 = 1f };
            int done = DoneUpTo(Step.Release);
            Assert.AreEqual(Step.None, TutorialRules.Pick(c, done), "날아오르자마자 띄우지 않는다");
            c.airTime = TutorialRules.FlapDelay;
            Assert.AreEqual(Step.Flap, TutorialRules.Pick(c, done));
            Assert.AreEqual(Step.Steer, TutorialRules.Pick(c, DoneUpTo(Step.Flap)));
            Assert.AreEqual(Step.None, TutorialRules.Pick(c, DoneUpTo(Step.Steer)), "스킬이 없으면 더 없다");
        }

        [Test]
        public void Eat_OnlyWhenCarryingAndTired()
        {
            var c = new TutorialRules.Context { flying = true, airTime = 5f, carrying = true, stamina01 = 0.9f };
            int done = DoneUpTo(Step.Steer);
            Assert.AreEqual(Step.None, TutorialRules.Pick(c, done), "지치지 않았으면 먹기를 띄우지 않는다");
            c.stamina01 = 0.3f;
            Assert.AreEqual(Step.Eat, TutorialRules.Pick(c, done));
            c.carrying = false;
            Assert.AreEqual(Step.None, TutorialRules.Pick(c, done));
        }

        [Test]
        public void Skills_ShowOnlyWhenLearned_AndSkipDoneOnes()
        {
            var c = new TutorialRules.Context { flying = true, airTime = 5f, stamina01 = 1f, hasBolt = true, hasBreath = true };
            int done = DoneUpTo(Step.Eat);
            Assert.AreEqual(Step.Bolt, TutorialRules.Pick(c, done));
            done = TutorialRules.MarkDone(done, Step.Bolt);
            Assert.AreEqual(Step.Breath, TutorialRules.Pick(c, done));
            Assert.AreEqual(Step.None, TutorialRules.Pick(c, TutorialRules.MarkDone(done, Step.Breath)));
            Assert.AreEqual(TutorialRules.AllDone, TutorialRules.MarkDone(done, Step.Breath));
        }

        [Test]
        public void DoneStepsStayDone_EvenWhenSkippedAhead()
        {
            // 이미 날 줄 아는 사람: 아이콘이 뜨기 전에 날갯짓·조종을 해 버리면 그 단계는 건너뛴다
            int done = TutorialRules.MarkDone(TutorialRules.MarkDone(DoneUpTo(Step.Release), Step.Steer), Step.Flap);
            var c = new TutorialRules.Context { flying = true, airTime = 5f, stamina01 = 1f };
            Assert.AreEqual(Step.None, TutorialRules.Pick(c, done));
        }

        [Test]
        public void Motions_PressAndRelease()
        {
            TutorialRules.Animate(TutorialRules.Motion.Tap, TutorialRules.Cycle * 0.06f, out float tap, out _);
            Assert.Greater(tap, 0.9f, "톡 누른 순간");
            TutorialRules.Animate(TutorialRules.Motion.Tap, TutorialRules.Cycle * 0.6f, out tap, out _);
            Assert.AreEqual(0f, tap, 1e-4f, "쉬는 동안은 올라와 있다");

            TutorialRules.Animate(TutorialRules.Motion.Hold, TutorialRules.Cycle * 0.5f, out float hold, out float ring);
            Assert.AreEqual(1f, hold, 1e-4f);
            Assert.That(ring, Is.InRange(0.4f, 0.6f), "누르고 있는 동안 테가 차오른다");

            TutorialRules.Animate(TutorialRules.Motion.Release, TutorialRules.Cycle * 0.3f, out float rel, out _);
            Assert.AreEqual(1f, rel, 1e-4f, "떼기 전에는 눌려 있다");
            TutorialRules.Animate(TutorialRules.Motion.Release, TutorialRules.Cycle * 0.75f, out rel, out _);
            Assert.AreEqual(0f, rel, 1e-4f, "떼고 나면 올라와 있다");

            int k = TutorialRules.SteerKey(TutorialRules.Cycle * 0.25f * 2.4f, out float steer);
            Assert.AreEqual(2, k, "세 번째 칸은 아래 키");
            Assert.Greater(steer, 0.9f);
        }

        [Test]
        public void ShortName_FitsInAKey()
        {
            Assert.AreEqual("Shift", TutorialRules.ShortName("Left Shift"));
            Assert.AreEqual("W", TutorialRules.ShortName("w"));
            Assert.AreEqual("Space", TutorialRules.ShortName("Space"));
        }
    }
}
