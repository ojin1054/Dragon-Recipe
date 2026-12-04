using DragonRecipe.Core;
using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class FreeLookTests
    {
        [Test]
        public void NoTurn_LooksWhereTheBodyGoes()
        {
            var fwd = new Vector3(0f, -0.3f, 1f).normalized;
            Assert.Less(Vector3.Angle(fwd, NeckLook.Direction(fwd, Vector2.zero)), 0.01f);
        }

        [Test]
        public void FlyingNorth_CannotLookSouth()
        {
            var north = Vector3.forward;
            var look = NeckLook.Clamp(new Vector2(180f, 0f));
            Assert.AreEqual(NeckLook.YawLimit, look.x, 1e-4f);
            var dir = NeckLook.Direction(north, look);
            // 남쪽(뒤)과는 늘 180 - 한계(80도) 넘게 떨어져 있다
            Assert.GreaterOrEqual(Vector3.Angle(dir, Vector3.back), 180f - NeckLook.YawLimit - 0.01f);
        }

        [Test]
        public void TurnRight_And_Up_GoRightAndUp()
        {
            var dir = NeckLook.Direction(Vector3.forward, new Vector2(60f, 20f));
            Assert.Greater(dir.x, 0.5f);
            Assert.Greater(dir.y, 0.2f);
        }

        [Test]
        public void PitchLimits_AreUneven()
        {
            var look = NeckLook.Clamp(new Vector2(0f, -200f));
            Assert.AreEqual(-NeckLook.DownLimit, look.y, 1e-4f);
            look = NeckLook.Clamp(new Vector2(0f, 200f));
            Assert.AreEqual(NeckLook.UpLimit, look.y, 1e-4f);
        }

        [Test]
        public void KeyBindings_SameButton_Swaps()
        {
            KeyBindings.ResetAll();
            try
            {
                KeyBindings.Set(KeyBindings.Key.Bolt, KeyBindings.DefaultPath(KeyBindings.Key.Breath));
                Assert.AreEqual("<Mouse>/rightButton", KeyBindings.Path(KeyBindings.Key.Bolt));
                Assert.AreEqual("<Mouse>/leftButton", KeyBindings.Path(KeyBindings.Key.Breath));
            }
            finally
            {
                KeyBindings.ResetAll();
            }
        }
    }
}
