using System.Collections.Generic;
using DragonRecipe.Farm;
using DragonRecipe.Upgrades;
using UnityEngine;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 업그레이드 노드마다 내용에 맞춘 아이콘 (Resources/UpgradeIcons/u_*.png, ArtSource/build_upgrade_icons.py로 만든다).
    /// 노드 id로 먼저 찾고, 없으면(종족 줄기 등) 첫 효과의 종류로 고른다. 그래도 없으면 null → UIIconSet 아이콘을 쓴다.
    /// </summary>
    public static class UpgradeIcons
    {
        static readonly Dictionary<string, string> ById = new Dictionary<string, string>
        {
            // 비행
            { "f_glide", "membrane" }, { "f_stamina1", "lungs" }, { "f_speed", "gale" }, { "f_stamina2", "lungs_plus" },
            { "f_regen", "breath" }, { "f_agility", "whiptail" }, { "f_tough", "scale" }, { "f_health", "heart" },
            { "f_agility2", "cobra" }, { "f_run1", "legs" }, { "f_run2", "dash" }, { "f_crouch1", "crouch" },
            { "f_crouch2", "leap" }, { "f_roll1", "roll" }, { "f_roll2", "tornado" }, { "f_finblade", "finblade" },
            { "f_spiral", "spiraltip" }, { "f_hover", "hover" }, { "f_tough2", "obsidian" }, { "f_thrift1", "feather" },
            { "f_thrift2", "windbreath" }, { "f_rings1", "ring" }, { "f_rings2", "rings2" }, { "f_wings2", "wings4" },
            { "f_endure", "endure" },
            // 기술
            { "s_cooldown", "orbclock" }, { "s_charge", "orb3" }, { "s_burst", "burst" }, { "s_blast", "bigblast" },
            { "s_breath_range", "breathlong" }, { "s_breath_cost", "breathcalm" }, { "s_power", "slash" }, { "s_control", "brand" },
            // 둥지
            { "n_storage1", "chest" }, { "n_storage2", "chest" }, { "n_pen1", "pen" }, { "n_pen2", "pen" }, { "n_pen3", "pen" },
            { "n_combine", "cauldron" }, { "n_combine2", "cauldron" }, { "n_combine3", "cauldron" },
            { "n_combine_fast1", "alchemy" }, { "n_combine_fast2", "alchemy" }, { "n_pet", "petnest" }, { "n_height", "skynest" },
            { "n_hunger", "meat" }, { "n_heal", "healnest" }, { "n_garden1", "garden" }, { "n_garden2", "compost" }, { "n_garden3", "garden" },
            // 사냥
            { "h_carry1", "grip" }, { "h_carry2", "strength" }, { "h_carry3", "grip" }, { "h_quiet1", "quiet" }, { "h_quiet2", "mist" },
            { "h_belly", "meat" }, { "h_lift", "thunderwing" }, { "h_claw1", "gust" }, { "h_claw2", "shadow" },
            { "h_fear1", "roar" }, { "h_fear2", "roar" }, { "h_eye1", "eye" }, { "h_eye2", "eye" }, { "h_eye3", "eye" },
            { "h_eye_rare", "eyegold" }, { "h_eye_raid", "eyewatch" }, { "h_herd1", "herd" }, { "h_herd2", "herd" },
            { "h_rare", "goldprey" }, { "h_bigprey", "bigprey" },
        };

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>노드에 맞는 아이콘 이름 (u_ 없이). 고를 게 없으면 null</summary>
        public static string KeyOf(UpgradeNode n)
        {
            if (n == null) return null;
            if (n.id != null && ById.TryGetValue(n.id, out var key)) return key;
            if (n.effects == null || n.effects.Count == 0) return null;
            var e = n.effects[0];
            switch (e.kind)
            {
                case UpgradeEffectKind.FlightStat: return StatKey(e.stat);
                case UpgradeEffectKind.StorageSlots: return "chest";
                case UpgradeEffectKind.HungerDecay: return "meat";
                case UpgradeEffectKind.PreyAwareness: return "quiet";
                case UpgradeEffectKind.TimedOffering:
                case UpgradeEffectKind.OfferingInterval: return "offering";
                case UpgradeEffectKind.HealOnReturn: return "healnest";
                case UpgradeEffectKind.PreyCount: return "herd";
                case UpgradeEffectKind.PreyRare: return "goldprey";
                case UpgradeEffectKind.PreySize: return "bigprey";
                case UpgradeEffectKind.Fear: return "roar";
                case UpgradeEffectKind.GardenGrowth:
                case UpgradeEffectKind.GardenPlots: return "garden";
                case UpgradeEffectKind.CombineTime: return "alchemy";
                case UpgradeEffectKind.OrbCooldown: return "orbclock";
                case UpgradeEffectKind.BreathRange: return "breathlong";
                case UpgradeEffectKind.SkillDamage: return "slash";
                default: return null;
            }
        }

        static string StatKey(BuffStat s)
        {
            switch (s)
            {
                case BuffStat.Glide: return "membrane";
                case BuffStat.Speed: return "gale";
                case BuffStat.StaminaRegen: return "breath";
                case BuffStat.MaxStamina: return "lungs";
                case BuffStat.FlapLift: return "thunderwing";
                case BuffStat.StaminaCost: return "feather";
                case BuffStat.CarryStrength: return "grip";
                case BuffStat.DamageTaken: return "scale";
                case BuffStat.MaxHealth: return "heart";
                case BuffStat.Agility: return "whiptail";
                case BuffStat.Fatigue:
                case BuffStat.HungerFatigue:
                case BuffStat.EatRecovery: return "endure";
                default: return null;
            }
        }

        /// <summary>노드 아이콘 스프라이트. 없으면 null</summary>
        public static Sprite Of(UpgradeNode n)
        {
            var key = KeyOf(n);
            if (key == null) return null;
            if (!Cache.TryGetValue(key, out var sp))
            {
                sp = Resources.Load<Sprite>("UpgradeIcons/u_" + key);
                Cache[key] = sp;
            }
            return sp;
        }
    }
}
