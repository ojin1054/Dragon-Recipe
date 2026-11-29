using DragonRecipe.Care;
using DragonRecipe.Farm;
using DragonRecipe.Food;
using DragonRecipe.UI;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class ElementTests
    {
        static DragonState NewState() => DragonState.CreateNew(new CareSettings(), System.DateTime.UtcNow);

        [Test]
        public void SixElements_KeepOldNumbers_AndPlantsHaveNone()
        {
            Assert.AreEqual(6, FoodElements.All.Length);
            Assert.AreEqual(0, (int)FoodTrait.Earth, "예전 고기");
            Assert.AreEqual(1, (int)FoodTrait.Water, "예전 물고기");
            Assert.AreEqual(2, (int)FoodTrait.Fire);
            Assert.AreEqual(3, (int)FoodTrait.Wind, "예전 식물");
            Assert.IsFalse(FoodElements.IsElement(FoodTrait.None));
            Assert.IsTrue(CodexPanel.IsPlant(FoodTrait.None));
            Assert.IsFalse(CodexPanel.IsPlant(FoodTrait.Light));
            CollectionAssert.AreEquivalent(FoodElements.All, FoodElements.Display);
        }

        [Test]
        public void EachElement_HasItsOwnAdultForm()
        {
            Assert.AreEqual(DragonForm.Hunter, CareLogic.FormOf(FoodTrait.Earth));
            Assert.AreEqual(DragonForm.Tide, CareLogic.FormOf(FoodTrait.Water));
            Assert.AreEqual(DragonForm.Ember, CareLogic.FormOf(FoodTrait.Fire));
            Assert.AreEqual(DragonForm.Grove, CareLogic.FormOf(FoodTrait.Wind));
            Assert.AreEqual(DragonForm.Radiant, CareLogic.FormOf(FoodTrait.Light));
            Assert.AreEqual(DragonForm.Umbra, CareLogic.FormOf(FoodTrait.Dark));
            foreach (var f in CodexPanel.Forms)
            {
                var b = CareLogic.FormStatBonus(f);
                Assert.Greater(b.health + b.stamina + b.strength + b.attack, 0f, $"{f}: 보너스가 없음");
            }
        }

        [Test]
        public void EatingPlants_FillsHunger_ButAddsNoElement()
        {
            var s = NewState();
            var c = new CareSettings();
            s.hunger = 0f;
            CareLogic.Feed(s, c, 10f, FoodTrait.None);
            Assert.Greater(s.hunger, 0f);
            Assert.AreEqual(0f, s.TotalTraits);
            Assert.IsFalse(CareLogic.DominantTrait(s, out _, out _));

            CareLogic.Feed(s, c, 10f, FoodTrait.Dark);
            Assert.IsTrue(CareLogic.DominantTrait(s, out var t, out _));
            Assert.AreEqual(FoodTrait.Dark, t);
        }

        [Test]
        public void OldSave_RetagsStorageAndFarm_ByFoodId()
        {
            var s = NewState();
            s.storage.Add(new StoredFood { id = "rabbit", trait = FoodTrait.Earth }); // 예전 고기
            s.storage.Add(new StoredFood { id = "mushroom", trait = FoodTrait.Wind }); // 예전 식물
            s.storage.Add(new StoredFood { id = "unknown", trait = FoodTrait.Fire });
            s.farm.animals.Add(new FarmAnimal { id = "moon_deer", trait = FoodTrait.Wind });
            s.farm.animals.Add(new FarmAnimal { id = "sea_ox", hybrid = true, trait = FoodTrait.Earth });
            s.farm.jobs.Add(new CombineJob { inputA = new FarmAnimal { id = "sheep", trait = FoodTrait.Earth } });

            CareLogic.RetagElements(s, id => id switch
            {
                "rabbit" => FoodTrait.Wind,
                "sheep" => FoodTrait.Wind,
                "mushroom" => FoodTrait.None,
                "moon_deer" => FoodTrait.Light,
                "sea_ox" => FoodTrait.Water, // 조합 동물은 건드리지 않아야 함
                _ => (FoodTrait?)null
            });

            Assert.AreEqual(FoodTrait.Wind, s.storage[0].trait);
            Assert.AreEqual(FoodTrait.None, s.storage[1].trait);
            Assert.AreEqual(FoodTrait.Fire, s.storage[2].trait, "모르는 id는 그대로");
            Assert.AreEqual(FoodTrait.Light, s.farm.animals[0].trait);
            Assert.AreEqual(FoodTrait.Earth, s.farm.animals[1].trait, "조합 동물은 그대로");
            Assert.AreEqual(FoodTrait.Wind, s.farm.jobs[0].inputA.trait);
        }
    }
}
