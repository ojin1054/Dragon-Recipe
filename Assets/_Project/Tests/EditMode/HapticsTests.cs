using DragonRecipe.Core;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class HapticsTests
    {
        bool _saved;

        [SetUp]
        public void SetUp() => _saved = GameOptions.Vibration;

        [TearDown]
        public void TearDown() => GameOptions.Vibration = _saved;

        [Test]
        public void StrongerPulse_LastsLonger()
        {
            Assert.AreEqual(Haptics.MinSeconds, Haptics.SecondsFor(0f), 1e-5f);
            Assert.AreEqual(Haptics.MaxSeconds, Haptics.SecondsFor(1f), 1e-5f);
            Assert.Greater(Haptics.SecondsFor(0.8f), Haptics.SecondsFor(0.3f));
        }

        [Test]
        public void BiggerDamage_ShakesHarder()
        {
            Assert.Greater(Haptics.StrengthForDamage(30f), Haptics.StrengthForDamage(5f));
            Assert.AreEqual(1f, Haptics.StrengthForDamage(100f), 1e-5f);
        }

        [Test]
        public void TurnedOff_NeverPulses()
        {
            GameOptions.Vibration = false;
            int before = Haptics.Count;
            Haptics.Pulse(1f);
            Assert.AreEqual(before, Haptics.Count);

            GameOptions.Vibration = true;
            Haptics.Pulse(1f);
            Assert.AreEqual(before + 1, Haptics.Count);
            Assert.AreEqual(1f, Haptics.LastStrength, 1e-5f);
        }

        [Test]
        public void TooWeak_IsIgnored()
        {
            GameOptions.Vibration = true;
            int before = Haptics.Count;
            Haptics.Pulse(0.01f);
            Assert.AreEqual(before, Haptics.Count);
        }
    }
}
