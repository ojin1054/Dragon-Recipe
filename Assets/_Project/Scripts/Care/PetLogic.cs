using System;
using System.Collections.Generic;
using DragonRecipe.Farm;
using UnityEngine;

namespace DragonRecipe.Care
{
    /// <summary>펫이 하는 일</summary>
    public enum PetKind
    {
        /// <summary>가까운 적을 쪼아 공격한다</summary>
        Attack,
        /// <summary>짐을 거든다: 드래곤이 더 무거운 먹이를 든다</summary>
        Cargo,
        /// <summary>비행을 돕는다 (스태미나·속도·선회 중 하나)</summary>
        Utility,
        /// <summary>드래곤을 따라다니며 가까운 야생 먹이를 대신 잡아 온다 (비행 한 번에 value마리, R-346)</summary>
        Hunter
    }

    /// <summary>하늘에서 데려온 펫 한 마리. 효과는 데려올 때 무작위로 정해진다</summary>
    [Serializable]
    public class Pet
    {
        /// <summary>어떤 하늘 동물이었는지 (모습·색)</summary>
        public string species;
        public PetKind kind;
        /// <summary>Cargo·Utility: 올려 주는 비행 수치</summary>
        public BuffStat stat;
        /// <summary>Attack: 한 번 쪼는 피해. Cargo·Utility: 수치 배율 (1.1 = +10%). Hunter: 비행 한 번에 잡아 오는 수</summary>
        public float value;
        /// <summary>네임드 개체 등급 1~5 (0 = 예전 하늘 동물 펫, R-346)</summary>
        public int grade;
        /// <summary>새로 데려와 아직 둥지 펫 창고에서 개체 수치를 확인하지 않음 (?로 보인다)</summary>
        public bool hidden;
        /// <summary>개체 수치가 보이는지</summary>
        public bool revealed => !hidden;
        /// <summary>배고픔 0~100 (낮으면 따라 나오지 않는다)</summary>
        public float hunger = NamedLogic.HungerFull;
        /// <summary>새 규칙(R-346)으로 한 번 정리했는지 (예전 저장 파일 구분용)</summary>
        public bool init;
    }

    /// <summary>펫 둥지 (DragonState에 저장. 새 알을 부화시켜도 이어진다)</summary>
    [Serializable]
    public class PetState
    {
        public List<Pet> pets = new List<Pet>();
        /// <summary>데리고 나가는 펫 (pets의 번호, -1 = 없음)</summary>
        public int active = -1;
    }

    /// <summary>펫 규칙 (순수 함수 → 테스트 가능)</summary>
    public static class PetLogic
    {
        /// <summary>공격 펫이 한 번 쪼고 다시 쪼기까지 (초)</summary>
        public const float AttackInterval = 3f;
        /// <summary>공격 펫이 적을 찾는 거리 (m)</summary>
        public const float AttackRange = 45f;

        /// <summary>
        /// 하늘 동물 종류: 흔한 작은 새는 아니지만, 크거나 강해 보이지도 않는 어수룩한 하늘 생물들.
        /// 둥실가오리(납작한 몸으로 둥실둥실) · 뚱보새(날개가 짧은 뚱뚱한 새) · 꼬마 와이번(머리만 큰 새끼 비룡) · 졸린박쥐(귀가 처진 박쥐).
        /// 종마다 모습·크기·체력이 조금씩 다르다. 펫 효과는 종과 상관없이 무작위
        /// </summary>
        public static readonly string[] Species = { "sky_ray", "storm_roc", "cloud_wyvern", "moon_bat" };

        public static Color SpeciesColor(string species) => NamedLogic.Of(species) is NamedSpecies n ? n.color : species switch
        {
            "storm_roc" => new Color(0.95f, 0.8f, 0.55f),
            "cloud_wyvern" => new Color(0.7f, 0.9f, 0.8f),
            "moon_bat" => new Color(0.75f, 0.68f, 0.92f),
            _ => new Color(0.65f, 0.82f, 1f) // sky_ray
        };

        /// <summary>야생에서의 크기 (모습 배율. 1이면 몸길이 2m쯤). 드래곤보다 작고 만만해 보이는 크기</summary>
        public static float SpeciesSize(string species) => NamedLogic.Of(species) is NamedSpecies n ? n.size : species switch
        {
            "storm_roc" => 2.2f,
            "cloud_wyvern" => 2.4f,
            "moon_bat" => 1.8f,
            _ => 2.4f
        };

        /// <summary>기절시키는 데 드는 체력 (약하다: 구체 한두 방이면 떨어진다)</summary>
        public static float SpeciesHealth(string species) => species switch
        {
            "storm_roc" => 3f,
            "cloud_wyvern" => 4f,
            "moon_bat" => 2f,
            _ => 3f
        };

        /// <summary>펫이 되어 드래곤을 따라다닐 때의 크기 (야생보다 조금 작다)</summary>
        public static float PetSize(string species) => SpeciesSize(species) * (NamedLogic.IsNamed(species) ? NamedPetScale : PetSizeScale);
        public const float PetSizeScale = 0.75f;
        /// <summary>큰 네임드가 펫이 되어 따라다닐 때의 크기 배율 (야생의 절반쯤)</summary>
        public const float NamedPetScale = 0.5f;

        /// <summary>데려온 하늘 동물의 효과를 무작위로 정한다 (네임드면 NamedLogic.Roll: 등급이 붙고 수치가 숨겨진다)</summary>
        public static Pet Roll(string species, System.Random rng)
        {
            if (NamedLogic.IsNamed(species)) return NamedLogic.Roll(species, rng);
            float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float Round(float v, float step) => Mathf.Round(v / step) * step;
            var pet = new Pet { species = species, kind = (PetKind)rng.Next(3), init = true };
            switch (pet.kind)
            {
                case PetKind.Attack:
                    pet.value = Round(Range(1f, 2f), 0.1f);
                    break;
                case PetKind.Cargo:
                    pet.stat = BuffStat.CarryStrength;
                    pet.value = Round(Range(1.1f, 1.25f), 0.01f);
                    break;
                default:
                    switch (rng.Next(4))
                    {
                        case 0: pet.stat = BuffStat.StaminaRegen; pet.value = Round(Range(1.08f, 1.2f), 0.01f); break;
                        case 1: pet.stat = BuffStat.Speed; pet.value = Round(Range(1.04f, 1.1f), 0.01f); break;
                        case 2: pet.stat = BuffStat.MaxStamina; pet.value = Round(Range(1.06f, 1.15f), 0.01f); break;
                        default: pet.stat = BuffStat.Agility; pet.value = Round(Range(1.05f, 1.12f), 0.01f); break;
                    }
                    break;
            }
            return pet;
        }

        /// <summary>펫 둥지에 자리가 남았는지 (extra = 이번 비행에서 이미 잡아 둔 수)</summary>
        public static bool HasRoom(PetState s, int slots, int extra = 0) => s != null && s.pets.Count + extra < slots;

        /// <summary>펫을 둥지에 들인다. 자리가 없으면 false. 데리고 나가는 펫이 없었으면 이 펫을 고른다</summary>
        public static bool Add(PetState s, Pet pet, int slots)
        {
            if (pet == null || !HasRoom(s, slots)) return false;
            s.pets.Add(pet);
            if (s.active < 0 || s.active >= s.pets.Count) s.active = s.pets.Count - 1;
            return true;
        }

        /// <summary>데리고 나가는 펫 (없거나 펫 둥지 칸을 잃어 못 쓰면 null)</summary>
        public static Pet Active(PetState s, int slots)
        {
            if (s == null || slots <= 0 || s.active < 0 || s.active >= s.pets.Count || s.active >= slots) return null;
            return s.pets[s.active];
        }

        /// <summary>이번 비행에 실제로 따라 나오는 펫: 고른 펫이 배가 고프면 둥지에 남는다 (null)</summary>
        public static Pet Sortie(PetState s, int slots)
        {
            var p = Active(s, slots);
            return NamedLogic.CanSortie(p) ? p : null;
        }

        /// <summary>데리고 나갈 펫을 고른다 (이미 고른 펫을 다시 누르면 쉬게 한다)</summary>
        public static void Select(PetState s, int index)
        {
            if (s == null || index < 0 || index >= s.pets.Count) return;
            s.active = s.active == index ? -1 : index;
        }

        /// <summary>펫을 놓아준다 (자리가 난다)</summary>
        public static void Release(PetState s, int index)
        {
            if (s == null || index < 0 || index >= s.pets.Count) return;
            s.pets.RemoveAt(index);
            if (s.active == index) s.active = -1;
            else if (s.active > index) s.active--;
        }

        /// <summary>펫이 주는 비행 버프 (공격 펫이나 펫이 없으면 null)</summary>
        public static ActiveBuff Buff(Pet pet)
        {
            if (pet == null || pet.kind == PetKind.Attack || pet.kind == PetKind.Hunter) return null;
            return new ActiveBuff
            {
                sourceId = "pet",
                effects = new List<BuffEffect> { new BuffEffect { stat = pet.stat, multiplier = Mathf.Max(0f, pet.value) } },
                flightsLeft = 1
            };
        }

        /// <summary>효과 크기를 숫자로 (공격 = 피해량, 사냥 = ×마리, 그 밖 = +몇 %). 둥지에서 확인 전이면 ?</summary>
        public static string EffectText(Pet pet)
        {
            if (pet == null) return "";
            if (!pet.revealed) return "?";
            return pet.kind switch
            {
                PetKind.Attack => $"{pet.value:0.#}",
                PetKind.Hunter => $"×{pet.value:0}",
                _ => $"+{(pet.value - 1f) * 100f:0}%"
            };
        }
    }
}
