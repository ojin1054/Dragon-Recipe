using DragonRecipe.Core;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class DevModeTests
    {
        bool _saved;

        [SetUp]
        public void SetUp()
        {
            _saved = DevMode.Enabled;
            DevMode.Enabled = false;
            DevMode.ResetTaps();
        }

        [TearDown]
        public void TearDown()
        {
            DevMode.ResetTaps();
            DevMode.Enabled = _saved;
        }

        [Test]
        public void FiveQuickTaps_TurnOn_FiveMore_TurnOff()
        {
            for (int i = 0; i < DevMode.TapsNeeded - 1; i++)
                Assert.IsFalse(DevMode.Tap(i * 0.5f));
            Assert.IsTrue(DevMode.Tap(2f));
            Assert.IsTrue(DevMode.Enabled);

            for (int i = 0; i < DevMode.TapsNeeded - 1; i++)
                Assert.IsFalse(DevMode.Tap(10f + i * 0.5f));
            Assert.IsTrue(DevMode.Tap(12f));
            Assert.IsFalse(DevMode.Enabled);
        }

        [Test]
        public void LongPause_StartsCountingAgain()
        {
            for (int i = 0; i < DevMode.TapsNeeded - 1; i++) DevMode.Tap(i * 0.5f);
            Assert.IsFalse(DevMode.Tap(1.5f + DevMode.MaxGap + 0.1f));
            Assert.IsFalse(DevMode.Enabled);
        }

        [Test]
        public void Cheats_FollowDevMode()
        {
            Assert.IsFalse(DragonRecipe.Care.DevCheats.Available);
            DevMode.Enabled = true;
            Assert.IsTrue(DragonRecipe.Care.DevCheats.Available);
        }
    }
}
