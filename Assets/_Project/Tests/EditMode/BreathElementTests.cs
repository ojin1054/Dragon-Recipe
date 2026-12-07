using DragonRecipe.Care;
using DragonRecipe.Skills;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    /// <summary>브레스 모습은 성체 속성을 따른다 (R-376)</summary>
    public class BreathElementTests
    {
        [Test]
        public void EachElementForm_BreathesItsOwnLook()
        {
            Assert.AreEqual(BreathElement.Fire, BreathElements.Of(DragonForm.Ember));
            Assert.AreEqual(BreathElement.Water, BreathElements.Of(DragonForm.Tide));
            Assert.AreEqual(BreathElement.Wind, BreathElements.Of(DragonForm.Grove));
            Assert.AreEqual(BreathElement.Earth, BreathElements.Of(DragonForm.Hunter));
        }

        [Test]
        public void OtherForms_KeepTheWaterLook()
        {
            Assert.AreEqual(BreathElement.Water, BreathElements.Of(DragonForm.None));
            Assert.AreEqual(BreathElement.Water, BreathElements.Of(DragonForm.Radiant));
            Assert.AreEqual(BreathElement.Water, BreathElements.Of(DragonForm.Umbra));
        }
    }
}
