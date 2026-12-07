using DragonRecipe.Care;
using DragonRecipe.Farm;
using DragonRecipe.Food;
using DragonRecipe.UI;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class ElementTests
    {
        static float Amount(DragonState s, FoodTrait t) { float n = 0f; foreach (var x in s.traits) if (x.trait == t) n += x.amount; return n; }
        static DragonState NewState() => DragonState.CreateNew(new CareSettings(), System.DateTime.UtcNow);

        [Test]
        public void FourElementsInPlay_KeepOldNumbers_AndPlantsHaveNone()
        {
            Assert.AreEqual(4, FoodElements.All.Length, "빛·어둠은 보류");
            CollectionAssert.DoesNotContain(FoodElements.All, FoodTrait.Light);
            CollectionAssert.DoesNotContain(FoodElements.All, FoodTrait.Dark);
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

            CareLogic.Feed(s, c, 10f, FoodTrait.Wind);
            Assert.IsTrue(CareLogic.DominantTrait(s, out var t, out _));
            Assert.AreEqual(FoodTrait.Wind, t);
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

        [Test]
        public void HeldElements_FoldIntoTheFour_OnOldSaves()
        {
            Assert.AreEqual(FoodTrait.Fire, FoodElements.Fold(FoodTrait.Light));
            Assert.AreEqual(FoodTrait.Earth, FoodElements.Fold(FoodTrait.Dark));
            Assert.AreEqual(FoodTrait.Water, FoodElements.Fold(FoodTrait.Water));
            Assert.AreEqual(FoodTrait.None, FoodElements.Fold(FoodTrait.None));

            var s = NewState();
            s.storage.Add(new StoredFood { id = "moon_deer", trait = FoodTrait.Light });
            s.storage.Add(new StoredFood { id = "old_light", trait = FoodTrait.Light });
            s.farm.animals.Add(new FarmAnimal { id = "hybrid", hybrid = true, trait = FoodTrait.Dark });
            s.AddTrait(FoodTrait.Dark, 30f);
            s.AddTrait(FoodTrait.Earth, 5f);
            s.AddTrait(FoodTrait.Light, 4f);
            s.form = DragonForm.Umbra;

            CareLogic.FoldHeldElements(s, new CareSettings(), id => id == "moon_deer" ? FoodTrait.Water : (FoodTrait?)null);

            Assert.AreEqual(FoodTrait.Water, s.storage[0].trait, "먹이 id로 다시 매김");
            Assert.AreEqual(FoodTrait.Fire, s.storage[1].trait, "모르는 빛 먹이는 불로");
            Assert.AreEqual(FoodTrait.Earth, s.farm.animals[0].trait, "조합 동물의 어둠은 땅으로");
            Assert.AreEqual(35f, Amount(s, FoodTrait.Earth), 0.001f);
            Assert.AreEqual(4f, Amount(s, FoodTrait.Fire), 0.001f);
            Assert.AreEqual(0f, Amount(s, FoodTrait.Dark));
            Assert.AreEqual(0f, Amount(s, FoodTrait.Light));
            Assert.AreNotEqual(DragonForm.Umbra, s.form);
            Assert.AreNotEqual(DragonForm.Radiant, s.form);
        }
    }
}
