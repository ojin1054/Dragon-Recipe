using DragonRecipe.Care;
using DragonRecipe.Farm;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class PetLogicTests
    {
        [Test]
        public void Roll_GivesEveryKind_WithSensibleValues()
        {
            var rng = new System.Random(7);
            bool attack = false, cargo = false, utility = false;
            for (int i = 0; i < 200; i++)
            {
                var pet = PetLogic.Roll("sky_ray", rng);
                Assert.AreEqual("sky_ray", pet.species);
                switch (pet.kind)
                {
                    case PetKind.Attack:
                        attack = true;
                        Assert.GreaterOrEqual(pet.value, 1f);
                        Assert.LessOrEqual(pet.value, 2.001f);
                        Assert.IsNull(PetLogic.Buff(pet), "공격 펫은 비행 수치를 올리지 않는다");
                        break;
                    case PetKind.Cargo:
                        cargo = true;
                        Assert.AreEqual(BuffStat.CarryStrength, pet.stat);
                        Assert.Greater(pet.value, 1f);
                        break;
                    default:
                        utility = true;
                        Assert.Greater(pet.value, 1f);
                        Assert.Less(pet.value, 1.25f);
                        break;
                }
            }
            Assert.IsTrue(attack && cargo && utility, "효과는 무작위: 세 가지가 다 나온다");
        }

        [Test]
        public void PetNest_HoldsOnlyAsManyAsItsSlots()
        {
            var s = new PetState();
            var rng = new System.Random(1);
            Assert.IsFalse(PetLogic.Add(s, PetLogic.Roll("moon_bat", rng), 0), "펫 둥지가 없으면 못 데려온다");
            Assert.IsTrue(PetLogic.Add(s, PetLogic.Roll("moon_bat", rng), 1));
            Assert.AreEqual(0, s.active, "첫 펫은 바로 데리고 나간다");
            Assert.IsFalse(PetLogic.Add(s, PetLogic.Roll("sky_ray", rng), 1), "한 칸이면 한 마리만");
            Assert.IsTrue(PetLogic.Add(s, PetLogic.Roll("sky_ray", rng), 2));
            Assert.IsFalse(PetLogic.HasRoom(s, 3, extra: 1), "이번 비행에서 잡아 둔 것도 센다");
        }

        [Test]
        public void SelectAndRelease_KeepTheActivePetStraight()
        {
            var s = new PetState();
            var rng = new System.Random(3);
            for (int i = 0; i < 3; i++) PetLogic.Add(s, PetLogic.Roll("storm_roc", rng), 3);
            PetLogic.Select(s, 2);
            Assert.AreSame(s.pets[2], PetLogic.Active(s, 3));
            PetLogic.Release(s, 0);
            Assert.AreEqual(1, s.active, "앞의 펫을 놓아주면 번호가 당겨진다");
            PetLogic.Select(s, 1);
            Assert.IsNull(PetLogic.Active(s, 3), "같은 펫을 다시 누르면 쉬게 한다");
            PetLogic.Select(s, 1);
            PetLogic.Release(s, 1);
            Assert.AreEqual(-1, s.active, "데리고 나가던 펫을 놓아주면 아무도 안 나간다");
            Assert.IsNull(PetLogic.Active(s, 0), "펫 둥지를 잃으면 못 데리고 나간다");
        }

        [Test]
        public void CargoPet_BuffsCarryStrength()
        {
            var pet = new Pet { kind = PetKind.Cargo, stat = BuffStat.CarryStrength, value = 1.2f };
            var buff = PetLogic.Buff(pet);
            var basic = new DragonRecipe.Flight.FlightParams();
            var p = FarmBuffs.Apply(basic, new[] { buff });
            Assert.AreEqual(basic.carryStrength * 1.2f, p.carryStrength, 1e-3f);
            Assert.AreEqual("+20%", PetLogic.EffectText(pet));
        }

        [Test]
        public void SkyBeasts_AreModest_NotBigOrTough()
        {
            Assert.GreaterOrEqual(PetLogic.Species.Length, 4);
            foreach (var species in PetLogic.Species)
            {
                float size = PetLogic.SpeciesSize(species);
                Assert.GreaterOrEqual(size, 1.5f, species + ": 흔한 작은 새보다는 크다");
                Assert.LessOrEqual(size, 3f, species + ": 크고 강해 보이면 안 된다");
                Assert.LessOrEqual(PetLogic.SpeciesHealth(species), 4f, species + ": 약하다");
                Assert.Less(PetLogic.PetSize(species), size);
            }
        }
    }
}
