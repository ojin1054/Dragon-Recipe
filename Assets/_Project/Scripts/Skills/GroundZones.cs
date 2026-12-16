using System.Collections.Generic;
using DragonRecipe.Core;
using UnityEngine;

namespace DragonRecipe.Skills
{
    /// <summary>
    /// 브레스·볼트가 땅에 닿은 자리에 원소 지대를 남기고(R-431), 0.5초마다 안에 있는 적·먹이에게 효과를 준다.
    /// <see cref="DragonSkills"/>가 붙인다. 규칙은 <see cref="GroundZoneRules"/>·<see cref="GroundZoneSet"/>, 모습은 <see cref="GroundZoneView"/>
    /// </summary>
    public class GroundZones : MonoBehaviour
    {
        DragonSkills _skills;
        readonly GroundZoneSet _set = new GroundZoneSet();
        readonly Dictionary<int, GroundZoneView> _views = new Dictionary<int, GroundZoneView>();
        readonly List<GroundZone> _due = new List<GroundZone>();
        readonly List<GroundZone> _ended = new List<GroundZone>();
        static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>지금 남아 있는 지대 (테스트·디버그용)</summary>
        public IReadOnlyList<GroundZone> Zones => _set.Zones;

        public void Init(DragonSkills skills) => _skills = skills;

        /// <summary>
        /// 땅에 닿은 자리에 지대를 남긴다. point·normal = 닿은 곳 (normal을 모르면 zero: 아래로 땅을 찾는다).
        /// spikeDamage = 얼음송곳이 처음 솟을 때 주는 피해
        /// </summary>
        public void Leave(GroundZoneKind kind, Vector3 point, Vector3 normal, float radius, float duration, float tickDamage, float spikeDamage)
        {
            if (kind == GroundZoneKind.None || !_skills) return;
            if (!FindGround(point, normal, radius, out var ground)) return;
            // 연못·강 위는 남기지 않는다 (물속 바닥에 불이 붙거나 물 위에 물웅덩이가 생기지 않게)
            var dragon = _skills.dragon;
            if (dragon && dragon.Ponds != null && DragonRecipe.Flight.WaterRules.DepthAt(dragon.Ponds, ground) > 0.05f) return;

            _set.Add(kind, ground, radius, duration, tickDamage, Time.time);
            foreach (var z in _set.Ended) EndView(z);
            foreach (var z in _set.Changed)
            {
                // 다른 원소로 바뀐 자리: 원래 모습은 바뀐 원소의 연출(녹음·얼어붙음)로 끝나고, 새 모습이 이어 받는다
                if (_views.TryGetValue(z.id, out var old) && old) old.End(kind);
                _views[z.id] = GroundZoneView.Create(z, DragonTransform, erupt: true);
            }
            if (_set.Grown != null && _views.TryGetValue(_set.Grown.id, out var grown) && grown) grown.Refresh(_set.Grown);
            var made = _set.Created;
            if (made != null)
            {
                _views[made.id] = GroundZoneView.Create(made, DragonTransform, erupt: true);
                if (made.kind == GroundZoneKind.Ice && spikeDamage > 0f)
                {
                    // 얼음송곳이 솟는 순간 위에 있던 것이 찔린다
                    _skills.ZoneHit(SkillArea.Sphere(made.center + Vector3.up * .6f, made.radius),
                        new SkillHit { damage = spikeDamage, stun = GroundZoneRules.SpikeStun }, made.center, 0f, false);
                }
            }
        }

        Transform DragonTransform => _skills && _skills.dragon ? _skills.dragon.transform : null;

        /// <summary>닿은 곳 둘레에서 지대를 깔 땅을 찾는다. 벽·절벽(가파른 면)이나 공중이면 아래로 내려 찾는다</summary>
        bool FindGround(Vector3 point, Vector3 normal, float radius, out Vector3 ground)
        {
            ground = point;
            if (normal.y >= GroundZoneRules.MinGroundUp) return true;
            float reach = radius + 2.5f;
            int n = Physics.RaycastNonAlloc(point + Vector3.up * .5f, Vector3.down, Hits, reach, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (h.normal.y < GroundZoneRules.MinGroundUp || !GroundZoneView.IsGround(h.collider, DragonTransform)) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    ground = h.point;
                    found = true;
                }
            }
            return found;
        }

        void EndView(GroundZone z)
        {
            if (_views.TryGetValue(z.id, out var v) && v) v.End(z.endedBy);
            _views.Remove(z.id);
        }

        void Update()
        {
            if (GamePause.IsPaused || !_skills) return;
            float now = Time.time;
            _ended.Clear();
            _set.Expire(now, _ended);
            foreach (var z in _ended) _views.Remove(z.id); // 모습은 스스로 옅어지며 끝난다
            _due.Clear();
            _set.DueTicks(now, _due);
            foreach (var z in _due)
            {
                var area = SkillArea.Sphere(z.center + Vector3.up * .6f, z.radius);
                float hold = GroundZoneRules.PreyHold(z.kind, out bool scatter);
                _skills.ZoneHit(area, GroundZoneRules.EnemyTick(z), z.center, hold, scatter,
                    z.kind == GroundZoneKind.Poison ? SkillEffect.Bind : SkillEffect.Stun); // 독은 묶임, 얼음은 언 발(기절 표시)
            }
        }

        void OnDestroy()
        {
            foreach (var v in _views.Values)
                if (v) Destroy(v.gameObject);
            _views.Clear();
            _set.Clear();
        }
    }
}
