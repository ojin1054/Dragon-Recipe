using DragonRecipe.Care;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 동행 펫의 전투 (R-346): 싸움 펫은 평소 마을 사람을 건드리지 않고, 드래곤이 참전한 전쟁에서만 적 편 병사·주민을 공격한다
    /// </summary>
    public partial class TribeWorld
    {
        /// <summary>참전한 전쟁의 적 종족 (참전하지 않았으면 false)</summary>
        public static bool WarEnemy(out Tribe enemy)
        {
            enemy = Tribe.Human;
            if (!DragonCare.IsLoaded || DragonCare.State.tribes == null) return false;
            var war = DragonCare.State.tribes.war;
            if (war == null || war.status != WarStatus.Joined) return false;
            enemy = war.Enemy(war.joined);
            return true;
        }

        /// <summary>펫이 칠 적 편 사람: from에서 range 안 가장 가까운, 쓰러지지 않은 적 종족 사람</summary>
        public bool PetTarget(Vector3 from, float range, out TribeMember target)
        {
            target = null;
            if (!WarEnemy(out var enemy)) return false;
            float best = range * range;
            foreach (var m in MembersIn(from, range))
            {
                if (m.Tribe != enemy) continue;
                float d = (m.transform.position - from).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                target = m;
            }
            return target;
        }

        /// <summary>펫이 적 편 사람을 친다: 쓰러뜨리고 드래곤의 전쟁 기여로 센다. 적 편이 아니면 아무 일 없다</summary>
        public bool PetStrike(TribeMember m)
        {
            if (!m || !WarEnemy(out var enemy) || m.Tribe != enemy) return false;
            return Hit(m);
        }
    }
}
