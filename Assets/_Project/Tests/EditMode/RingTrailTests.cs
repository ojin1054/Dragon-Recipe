using System;
using System.Collections.Generic;
using System.Linq;
using DragonRecipe.Nests;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>돌 고리 길 도전: 끝 고리로 시작, 차례대로 통과, 제한 시간, 하루 한 번 보상</summary>
    public class RingTrailTests
    {
        [Test]
        public void Run_StartsAtEitherEnd_AndCountsOnlyTheNextRing()
        {
            var run = new RingTrailRun();
            Assert.AreEqual(RingPass.Ignored, run.Pass(0, 3, 6, 30f), "가운데 고리로는 시작하지 않는다");
            Assert.IsFalse(run.Active);

            Assert.AreEqual(RingPass.Started, run.Pass(0, 0, 6, 30f));
            Assert.AreEqual(1, run.Next);
            Assert.AreEqual(RingPass.Ignored, run.Pass(0, 2, 6, 30f), "건너뛴 고리는 세지 않는다");
            Assert.AreEqual(RingPass.Ignored, run.Pass(1, 1, 6, 30f), "다른 길의 고리는 세지 않는다");
            Assert.AreEqual(RingPass.Next, run.Pass(0, 1, 6, 30f), "놓친 고리는 돌아와서 지나가면 된다");
            Assert.IsTrue(run.IsPassed(0) && run.IsPassed(1) && !run.IsPassed(2));
            for (int i = 2; i < 5; i++) Assert.AreEqual(RingPass.Next, run.Pass(0, i, 6, 30f));
            Assert.AreEqual(RingPass.Completed, run.Pass(0, 5, 6, 30f));
            Assert.IsFalse(run.Active);
            Assert.AreEqual(6, run.Passed);

            // 반대쪽 끝에서 시작하면 거꾸로 간다
            Assert.AreEqual(RingPass.Started, run.Pass(0, 5, 6, 30f));
            Assert.AreEqual(-1, run.Direction);
            Assert.AreEqual(4, run.Next);
            Assert.IsTrue(run.IsPassed(5) && !run.IsPassed(4));
        }

        [Test]
        public void Run_EndsWhenTimeRunsOut()
        {
            var run = new RingTrailRun();
            run.Pass(0, 0, 4, 10f);
            Assert.IsFalse(run.Tick(9f));
            Assert.AreEqual(1f, run.TimeLeft, 0.001f);
            Assert.IsTrue(run.Tick(1.5f), "시간이 다 되면 끝난다");
            Assert.IsFalse(run.Active);
            Assert.AreEqual(RingPass.Started, run.Pass(0, 0, 4, 10f), "바로 다시 도전할 수 있다");
        }

        [Test]
        public void TimeLimit_FollowsGrowthStageSpeed_ButCapsTheFastest()
        {
            float hatchling = RingTrailRules.TimeLimit(500f, 25f);
            float juvenile = RingTrailRules.TimeLimit(500f, 45f);
            float adult = RingTrailRules.TimeLimit(500f, 75f);
            Assert.Greater(hatchling, juvenile, "느린 단계일수록 시간을 더 준다");
            Assert.GreaterOrEqual(juvenile, adult);
            // 지금 단계의 순항 속도로 다 날 수 있을 만큼은 넉넉하다
            Assert.Greater(hatchling, 500f / (25f * RingTrailRules.CruiseShare));
            Assert.Greater(adult, 500f / RingTrailRules.MaxCruise, "성체도 굽은 길에서 최고 속도를 낼 필요는 없다");
            Assert.Less(hatchling, 60f, "그래도 느긋하게 날면 못 맞춘다");
        }

        [Test]
        public void Crossed_CountsOnlyThroughTheHole_FromEitherSide()
        {
            var c = new Vector3(0f, 10f, 0f);
            var f = Vector3.forward;
            Assert.IsTrue(RingTrailRules.Crossed(new Vector3(1f, 11f, -2f), new Vector3(1f, 11f, 2f), c, f, 8f));
            Assert.IsTrue(RingTrailRules.Crossed(new Vector3(0f, 10f, 3f), new Vector3(0f, 10f, -3f), c, f, 8f), "반대쪽에서 와도 된다");
            Assert.IsFalse(RingTrailRules.Crossed(new Vector3(12f, 10f, -2f), new Vector3(12f, 10f, 2f), c, f, 8f), "구멍 밖");
            Assert.IsFalse(RingTrailRules.Crossed(new Vector3(0f, 10f, 2f), new Vector3(0f, 10f, 5f), c, f, 8f), "고리 면을 안 지남");
        }

        [Test]
        public void Reward_OncePerDayPerTrail_AndBestTimeIsKept()
        {
            var s = new RingTrailState();
            int today = RingTrailRules.Day(new DateTime(2026, 12, 1, 15, 0, 0));
            Assert.IsTrue(RingTrailRules.CanReward(s, 7, today));
            float xp = RingTrailRules.Complete(s, 7, today, 24f, 10, out bool best);
            Assert.AreEqual(RingTrailRules.RewardXp(10), xp);
            Assert.IsTrue(best);
            Assert.IsFalse(RingTrailRules.CanReward(s, 7, today));
            Assert.IsTrue(RingTrailRules.CanReward(s, 8, today), "다른 길은 따로");

            Assert.AreEqual(0f, RingTrailRules.Complete(s, 7, today, 30f, 10, out best), "같은 날 두 번째는 보상 없음");
            Assert.IsFalse(best);
            RingTrailRules.Complete(s, 7, today, 20f, 10, out best);
            Assert.IsTrue(best, "더 빠르면 최고 기록");
            Assert.AreEqual(20f, RingTrailRules.Find(s, 7, false).best);
            Assert.AreEqual(3, RingTrailRules.Find(s, 7, false).clears);

            int tomorrow = RingTrailRules.Day(new DateTime(2026, 12, 2, 0, 5, 0));
            Assert.AreEqual(today + 1, tomorrow);
            Assert.Greater(RingTrailRules.Complete(s, 7, tomorrow, 25f, 10, out _), 0f, "다음 날 다시 받는다");
        }

        [Test]
        public void Trails_HaveATimeLimitThatFitsEveryStage()
        {
            foreach (var k in NestPeaks.All.Where(k => k.kind == PeakKind.RingTrail))
            {
                var pts = NestPeaks.RingsOf(k).Select(r => NestPeaks.TrailToWorld(k, r.at)).ToList();
                float path = RingTrailRules.PathLength(pts);
                Assert.Greater(path, 300f);
                Assert.Less(path, 800f);
                Assert.That(RingTrailRules.TimeLimit(path, 25f), Is.InRange(15f, 60f));
                Assert.That(RingTrailRules.TimeLimit(path, 75f), Is.InRange(10f, 35f));
            }
        }
    }
}
