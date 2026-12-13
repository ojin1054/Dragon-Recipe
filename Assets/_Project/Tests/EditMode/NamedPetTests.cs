using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Farm;
using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>네임드 몬스터와 펫 개체 (R-346): 등급·수치, 들기, 탈출, 다시 나타나기, 배고픔, 확인</summary>
    public class NamedPetTests
    {
        [Test]
        public void HiddenNamed_ComesOut_OnlyWhenTheDragonLooksCloseAndLow()
        {
            // R-410: 거처 위를 높이 지나가거나 멀리서는 나오지 않는다. 가까이 낮게 살피러 와야 튀어나온다
            var lair = new Vector3(100f, 5f, 200f);
            Assert.IsTrue(NamedLogic.ShouldReveal(lair + new Vector3(20f, 25f, -30f), lair), "가까이 낮게");
            Assert.IsFalse(NamedLogic.ShouldReveal(lair + new Vector3(0f, NamedLogic.RevealHeight + 5f, 0f), lair), "바로 위라도 높으면 그대로 숨어 있다");
            Assert.IsFalse(NamedLogic.ShouldReveal(lair + new Vector3(NamedLogic.RevealRange + 5f, 10f, 0f), lair), "조금만 멀어도 나오지 않는다");
            Assert.Less(NamedLogic.RevealRange, NamedLogic.AggroRange * 0.5f, "예전(배회하다 150m에서 덤빔)보다 훨씬 가까이 와야 한다");
            Assert.Greater(NamedLogic.RustleRange, NamedLogic.RevealRange * 2f, "튀어나오기 전에 낌새(흙먼지)를 먼저 본다");
        }

        [Test]
        public void EveryNestHasOneNamed_AndIdsAreUnique()
        {
            var nests = new HashSet<string>();
            var ids = new HashSet<string>();
            foreach (var s in NamedLogic.All)
            {
                Assert.IsTrue(nests.Add(s.nestId), s.nestId);
                Assert.IsTrue(ids.Add(s.id), s.id);
                Assert.Less(s.min, s.max);
                Assert.Greater(s.weight, 0f);
            }
            foreach (var n in new[] { "home", "mist_forest", "mirror_lake", "ember_peak", "moon_highland", "deep_cave" })
                Assert.IsNotNull(NamedLogic.ForNest(n), n);
        }

        [Test]
        public void HigherGrade_GivesHigherValue()
        {
            foreach (var s in NamedLogic.All)
            {
                float prevTop = float.MinValue;
                for (int g = 1; g <= NamedLogic.MaxGrade; g++)
                {
                    float lo = NamedLogic.ValueFor(s, g, 0.0), hi = NamedLogic.ValueFor(s, g, 0.999);
                    Assert.GreaterOrEqual(lo, prevTop - 1e-3f, $"{s.id} {g}등급 최저가 아래 등급 최고보다 낮지 않다");
                    Assert.GreaterOrEqual(hi, lo);
                    Assert.GreaterOrEqual(lo, s.min - 1e-3f);
                    Assert.LessOrEqual(hi, s.max + 1e-3f);
                    prevTop = hi;
                }
                Assert.AreEqual(s.min, NamedLogic.ValueFor(s, 1, 0.0), 0.011f);
                Assert.AreEqual(s.max, NamedLogic.ValueFor(s, 5, 0.999), 0.011f);
            }
        }

        [Test]
        public void HunterValue_IsWholeCatches()
        {
            var s = NamedLogic.ForNest("mist_forest");
            Assert.AreEqual(PetKind.Hunter, s.kind);
            for (int g = 1; g <= 5; g++)
            {
                float v = NamedLogic.ValueFor(s, g, 0.5);
                Assert.AreEqual(Mathf.Round(v), v);
                Assert.That(v, Is.InRange(1f, 4f));
            }
        }

        [Test]
        public void RollGrade_LowCommon_HighRare()
        {
            Assert.AreEqual(1, NamedLogic.RollGrade(0.0));
            Assert.AreEqual(5, NamedLogic.RollGrade(0.999));
            var counts = new int[6];
            var rng = new System.Random(4);
            for (int i = 0; i < 4000; i++) counts[NamedLogic.RollGrade(rng.NextDouble())]++;
            Assert.Greater(counts[1], counts[5] * 3);
        }

        [Test]
        public void Roll_HidesStats_UntilRevealedInNest()
        {
            var pet = PetLogic.Roll("named_chimera", new System.Random(1));
            Assert.AreEqual(PetKind.Utility, pet.kind);
            Assert.AreEqual(BuffStat.Speed, pet.stat);
            Assert.That(pet.grade, Is.InRange(1, 5));
            Assert.IsFalse(pet.revealed);
            Assert.AreEqual("?", PetLogic.EffectText(pet));
            Assert.IsTrue(NamedLogic.Reveal(pet));
            Assert.IsFalse(NamedLogic.Reveal(pet), "두 번 확인하지 않는다");
            StringAssert.StartsWith("+", PetLogic.EffectText(pet));
        }

        [Test]
        public void Snatch_NeedsStrength_WithoutOverload()
        {
            Assert.IsTrue(NamedLogic.CanSnatch(0f, 30f, 35f));
            Assert.IsFalse(NamedLogic.CanSnatch(10f, 30f, 35f), "든 먹이와 합쳐 힘을 넘으면 못 든다");
            Assert.IsFalse(NamedLogic.CanSnatch(0f, 60f, 35f));
        }

        [Test]
        public void EscapeChance_RisesWhenStrengthIsTight()
        {
            float easy = NamedLogic.EscapeChance(30f, 100f);
            float tight = NamedLogic.EscapeChance(58f, 60f);
            Assert.Less(easy, tight);
            Assert.AreEqual(NamedLogic.EscapeChanceMin, easy, 1e-3f);
            Assert.LessOrEqual(tight, NamedLogic.EscapeChanceMax + 1e-3f);
        }

        [Test]
        public void Hatchling_CannotFightNamed()
        {
            Assert.IsFalse(NamedLogic.CanFight(GrowthStage.Hatchling));
            Assert.IsTrue(NamedLogic.CanFight(GrowthStage.Juvenile));
            Assert.IsTrue(NamedLogic.CanFight(GrowthStage.Adult));
        }

        [Test]
        public void Captured_ReturnsAsNewOne_AfterThreeFlights()
        {
            var list = new List<NamedCapture>();
            Assert.IsTrue(NamedLogic.IsHome(list, "named_peryton", 10));
            NamedLogic.RecordCapture(list, "named_peryton", 10);
            Assert.IsFalse(NamedLogic.IsHome(list, "named_peryton", 10));
            Assert.IsFalse(NamedLogic.IsHome(list, "named_peryton", 12));
            Assert.IsTrue(NamedLogic.IsHome(list, "named_peryton", 13));
            Assert.IsTrue(NamedLogic.IsHome(list, "named_manticore", 10), "다른 종은 상관없다");
        }

        [Test]
        public void DropZone_LowFlyOverCounts_HighOrFarDoesNot()
        {
            // R-358: 멈춰 서지 않고 착지대 위를 낮게 스쳐 지나가면 데려간다
            var pad = new Vector3(100f, 2f, 0f);
            Assert.IsTrue(NamedLogic.InDropZone(new Vector3(100f, 30f, 0f), pad, 40f, 35f), "바로 위 28m");
            Assert.IsTrue(NamedLogic.InDropZone(new Vector3(135f, 10f, 0f), pad, 40f, 35f), "옆 35m, 낮게");
            Assert.IsFalse(NamedLogic.InDropZone(new Vector3(100f, 45f, 0f), pad, 40f, 35f), "너무 높이");
            Assert.IsFalse(NamedLogic.InDropZone(new Vector3(145f, 10f, 0f), pad, 40f, 35f), "너무 멀리");
            Assert.IsFalse(NamedLogic.InDropZone(new Vector3(100f, -5f, 0f), pad, 40f, 35f), "단보다 한참 아래 (절벽 밑)");
            Assert.IsFalse(NamedLogic.OnPad(new Vector3(100f, 30f, 0f), pad, 18f), "내려앉기 판정은 그대로 좁다");
        }

        [Test]
        public void OnPad_InsideRadius_AndNotHigh()
        {
            var pad = new Vector3(100f, 2f, 0f);
            Assert.IsTrue(NamedLogic.OnPad(new Vector3(110f, 3f, 5f), pad, 18f));
            Assert.IsFalse(NamedLogic.OnPad(new Vector3(130f, 3f, 0f), pad, 18f));
            Assert.IsFalse(NamedLogic.OnPad(new Vector3(100f, 40f, 0f), pad, 18f), "위로 지나가기만 하면 아니다");
        }

        [Test]
        public void Capture_NeedsPetStorageRoom()
        {
            var s = new PetState();
            Assert.IsFalse(NamedLogic.HasRoom(s, 0), "펫 창고 업그레이드가 없으면 데려와도 소용없다");
            Assert.IsTrue(NamedLogic.HasRoom(s, 1));
            PetLogic.Add(s, PetLogic.Roll("named_gargoyle", new System.Random(2)), 1);
            Assert.IsFalse(NamedLogic.HasRoom(s, 1));
        }

        [Test]
        public void HungryPet_StaysHome_UntilFed()
        {
            var s = new PetState();
            var pet = PetLogic.Roll("named_cockatrice", new System.Random(3));
            PetLogic.Add(s, pet, 2);
            Assert.AreSame(pet, PetLogic.Sortie(s, 2));
            for (int i = 0; i < 3; i++) NamedLogic.AfterSortie(pet);
            Assert.AreSame(pet, PetLogic.Sortie(s, 2), "25 남으면 아직 나간다");
            NamedLogic.AfterSortie(pet);
            Assert.IsNull(PetLogic.Sortie(s, 2), "배고프면 따라 나오지 않는다");
            Assert.IsNull(PetLogic.Buff(PetLogic.Sortie(s, 2)), "버프도 없다");
            Assert.IsTrue(NamedLogic.Feed(pet));
            Assert.AreSame(pet, PetLogic.Sortie(s, 2));
            pet.hunger = NamedLogic.HungerFull;
            Assert.IsFalse(NamedLogic.Feed(pet), "배부르면 먹지 않는다");
        }

        [Test]
        public void CompanionPets_GiveNoFlightBuff()
        {
            Assert.IsNull(PetLogic.Buff(new Pet { kind = PetKind.Hunter, value = 3f }));
            Assert.IsNull(PetLogic.Buff(new Pet { kind = PetKind.Attack, value = 3f }));
            Assert.IsNotNull(PetLogic.Buff(new Pet { kind = PetKind.Cargo, stat = BuffStat.CarryStrength, value = 1.2f }));
        }

        [Test]
        public void OldPets_AreKept_Visible_AndFed()
        {
            var s = new PetState();
            s.pets.Add(new Pet { species = "sky_ray", kind = PetKind.Attack, value = 1.5f, hunger = 0f });
            s.active = 0;
            NamedLogic.Normalize(s);
            Assert.AreEqual(1, s.pets.Count);
            Assert.IsTrue(s.pets[0].revealed);
            Assert.AreEqual(NamedLogic.HungerFull, s.pets[0].hunger);
            s.pets[0].hunger = 10f;
            NamedLogic.Normalize(s);
            Assert.AreEqual(10f, s.pets[0].hunger, "한 번만 고친다");
        }
    }
}
