using System.IO;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Skills;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class DragonSfxRulesTests
    {
        [Test]
        public void CruisingFlapUsesFirstTakeQuickFlapUsesSecond()
        {
            StringAssert.EndsWith("sfx_wing_leather_juvenile_01", DragonSfxRules.Flap(GrowthStage.Juvenile, FlapOutcome.Normal, false, 0f).clip);
            StringAssert.EndsWith("sfx_wing_leather_juvenile_01", DragonSfxRules.Flap(GrowthStage.Juvenile, FlapOutcome.Perfect, false, 0f).clip);
            StringAssert.EndsWith("sfx_wing_leather_juvenile_02", DragonSfxRules.Flap(GrowthStage.Juvenile, FlapOutcome.Normal, true, 0f).clip);
        }

        [Test]
        public void QuickFlapMeansFasterThanTheRhythm()
        {
            var p = new FlightParams { idealFlapInterval = 0.6f, perfectWindow = 0.2f };
            Assert.IsTrue(DragonSfxRules.IsQuickFlap(0.25f, p), "박자보다 빨리 연타");
            Assert.IsFalse(DragonSfxRules.IsQuickFlap(0.6f, p), "박자에 맞춤");
            Assert.IsFalse(DragonSfxRules.IsQuickFlap(2f, p), "느긋한 날갯짓");
            Assert.IsFalse(DragonSfxRules.IsQuickFlap(float.PositiveInfinity, p), "첫 날갯짓");
        }

        [Test]
        public void FailedFlapIsQuieterAndLowerThanNormal()
        {
            var normal = DragonSfxRules.Flap(GrowthStage.Adult, FlapOutcome.Normal, false, 0f);
            var failed = DragonSfxRules.Flap(GrowthStage.Adult, FlapOutcome.Failed, true, 0f);
            Assert.Less(failed.volume, normal.volume);
            Assert.Less(failed.pitch, normal.pitch);
        }

        [Test]
        public void LaunchGetsLouderWithBetterGrade()
        {
            float stumble = DragonSfxRules.Launch(GrowthStage.Hatchling, LaunchGrade.Stumble, 0f).volume;
            float weak = DragonSfxRules.Launch(GrowthStage.Hatchling, LaunchGrade.Weak, 0f).volume;
            float good = DragonSfxRules.Launch(GrowthStage.Hatchling, LaunchGrade.Good, 0f).volume;
            float perfect = DragonSfxRules.Launch(GrowthStage.Hatchling, LaunchGrade.Perfect, 0f).volume;
            Assert.Less(stumble, weak);
            Assert.Less(weak, good);
            Assert.Less(good, perfect);
        }

        [Test]
        public void PitchJitterStaysSmall()
        {
            float lo = DragonSfxRules.Flap(GrowthStage.Adult, FlapOutcome.Normal, false, -1f).pitch;
            float hi = DragonSfxRules.Flap(GrowthStage.Adult, FlapOutcome.Normal, false, 1f).pitch;
            Assert.AreEqual(1f - DragonSfxRules.PitchJitter, lo, 1e-5f);
            Assert.AreEqual(1f + DragonSfxRules.PitchJitter, hi, 1e-5f);
        }

        [Test]
        public void ChargedShotIsLouderAndLower()
        {
            var plain = DragonSfxRules.OrbShot(BoltElement.Fire, 0f, 0f);
            var full = DragonSfxRules.OrbShot(BoltElement.Fire, 1f, 0f);
            Assert.Greater(full.volume, plain.volume);
            Assert.Less(full.pitch, plain.pitch);
        }

        /// <summary>규칙이 고르는 모든 소리의 파일이 Resources에 있다</summary>
        [Test]
        public void EveryCueHasAClipFile()
        {
            string resources = FindResources();
            foreach (GrowthStage st in System.Enum.GetValues(typeof(GrowthStage)))
            {
                foreach (FlapOutcome o in System.Enum.GetValues(typeof(FlapOutcome)))
                    { AssertClip(resources, DragonSfxRules.Flap(st, o, false, 0f)); AssertClip(resources, DragonSfxRules.Flap(st, o, true, 0f)); }
                foreach (LaunchGrade g in System.Enum.GetValues(typeof(LaunchGrade)))
                    AssertClip(resources, DragonSfxRules.Launch(st, g, 0f));
                AssertClip(resources, DragonSfxRules.HoverBeat(st, 0f));
            }
            foreach (BoltElement e in System.Enum.GetValues(typeof(BoltElement)))
            {
                AssertClip(resources, DragonSfxRules.OrbShot(e, 0f, 0f));
                AssertClip(resources, DragonSfxRules.OrbImpact(e, 0f));
            }
        }

        static void AssertClip(string resources, SfxCue cue)
            => Assert.IsTrue(File.Exists(Path.Combine(resources, cue.clip + ".mp3")), "없는 효과음: " + cue.clip);

        static string FindResources()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (; dir != null; dir = dir.Parent)
            {
                string p = Path.Combine(dir.FullName, "Assets", "_Project", "Resources");
                if (Directory.Exists(p)) return p;
            }
            Assert.Inconclusive("프로젝트 폴더를 찾지 못함");
            return null;
        }
    }
}
