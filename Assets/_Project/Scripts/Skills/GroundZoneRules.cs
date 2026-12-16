using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Skills
{
    /// <summary>브레스·볼트가 땅에 닿은 자리에 남는 원소 지대 (R-431)</summary>
    public enum GroundZoneKind
    {
        None,
        /// <summary>불: 땅이 그을리고 불꽃이 피어오른다. 안에 있으면 화상, 먹이는 놀라 달아난다</summary>
        Fire,
        /// <summary>얼음: 서리 위로 얼음송곳이 솟는다. 솟는 순간 찔리고(피해·기절), 그 뒤로는 발이 얼어 느려진다</summary>
        Ice,
        /// <summary>독: 보랏빛 독웅덩이에서 거품과 독기가 오른다. 안에 있으면 계속 피해·둔화, 먹이는 발이 묶인다</summary>
        Poison,
        /// <summary>물: 물웅덩이에 잔물결이 인다. 안에 있으면 진창에 느려진다. 불을 끄고, 얼음을 만나면 언다</summary>
        Water,
    }

    /// <summary>지대 하나 (순수 값)</summary>
    public class GroundZone
    {
        public int id;
        public GroundZoneKind kind;
        /// <summary>시작점. 띠(브레스로 그은 자국)면 end까지 이어지고, 동그란 지대(볼트)면 end = center</summary>
        public Vector3 center;
        /// <summary>띠의 끝점 (동그란 지대는 center와 같다)</summary>
        public Vector3 end;
        public float radius;
        /// <summary>브레스로 그은 띠: 다음 맞은 자리까지 이어 늘어난다</summary>
        public bool stroke;
        /// <summary>마지막으로 늘어난 때 (띠가 이어지는지 볼 때 쓴다)</summary>
        public float lastExtend;
        /// <summary>생긴 때·끝나는 때 (게임 시간, 초)</summary>
        public float born, ends;
        /// <summary>한 번 효과에 주는 피해 (스킬 피해에서 정한다)</summary>
        public float damage;
        /// <summary>끝나는 방식: 다른 원소에 지워졌으면 그 원소 (김이 오르거나 녹는 연출)</summary>
        public GroundZoneKind endedBy;
        /// <summary>다음 효과 시각</summary>
        public float nextTick;

        public bool Alive(float now) => now < ends;
        /// <summary>띠의 길이 (동그란 지대는 0)</summary>
        public float Length => Flat(end - center).magnitude;
        /// <summary>바닥에서 본 거리: 이 지대(띠는 선분)에서 p까지</summary>
        public float DistanceTo(Vector3 p)
        {
            Vector2 a = Flat(center), b = Flat(end), q = Flat(p);
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
            return (q - (a + ab * t)).magnitude;
        }
        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
        /// <summary>남은 수명 비율 (1 = 막 생김, 0 = 끝)</summary>
        public float Life(float now) => ends <= born ? 0f : Mathf.Clamp01((ends - now) / (ends - born));
    }

    /// <summary>원소 지대 규칙 (크기·수명·합치기·원소끼리 만남·효과)</summary>
    public static class GroundZoneRules
    {
        /// <summary>한꺼번에 남아 있을 수 있는 지대 수 (넘치면 가장 오래된 것부터 사라진다)</summary>
        public const int MaxZones = 40;
        /// <summary>효과 간격 (초)</summary>
        public const float TickInterval = 0.5f;
        /// <summary>지대가 더 커지지 않는 반지름 (m)</summary>
        public const float MaxRadius = 6.5f;
        /// <summary>이보다 가파른 곳(벽·절벽)에는 지대를 남기지 않는다 (땅 법선의 위 성분)</summary>
        public const float MinGroundUp = 0.55f;
        /// <summary>얼음송곳이 솟을 때 주는 피해 배율 (볼트 피해 기준)과 기절 시간</summary>
        public const float SpikeDamage = 1f, SpikeStun = 1.2f;
        /// <summary>브레스 띠 한 토막의 최대 길이 (m). 넘으면 끝에서 새 토막이 이어진다</summary>
        public const float MaxStroke = 8f;
        /// <summary>브레스 띠가 이어지는 조건: 마지막으로 늘어난 뒤 이 시간 안 (초), 반지름의 이 배수 거리 안</summary>
        public const float StrokeGapTime = 0.35f, StrokeGapRadii = 5f;

        public static GroundZoneKind KindOf(BreathElement e) => e switch
        {
            BreathElement.Fire => GroundZoneKind.Fire,
            BreathElement.Ice => GroundZoneKind.Ice,
            BreathElement.Water => GroundZoneKind.Water,
            _ => GroundZoneKind.None, // 바람은 땅에 남기지 않는다
        };

        public static GroundZoneKind KindOf(BoltElement e) => e switch
        {
            BoltElement.Fire => GroundZoneKind.Fire,
            BoltElement.Ice => GroundZoneKind.Ice,
            BoltElement.Poison => GroundZoneKind.Poison,
            _ => GroundZoneKind.Water,
        };

        /// <summary>남아 있는 시간 (초). 볼트가 남긴 것이 브레스보다 오래 간다</summary>
        public static float Duration(GroundZoneKind k, bool bolt) => k switch
        {
            GroundZoneKind.Fire => bolt ? 6f : 3.5f,
            GroundZoneKind.Ice => bolt ? 7f : 4.5f,
            GroundZoneKind.Poison => 8f,
            GroundZoneKind.Water => bolt ? 10f : 7f,
            _ => 0f,
        };

        /// <summary>볼트: 폭발 반지름의 80% (1.5~5m)</summary>
        public static float BoltRadius(float burstRadius) => Mathf.Clamp(burstRadius * 0.8f, 1.5f, 5f);
        /// <summary>브레스: 맞은 자리 판정 반지름의 90% (1.2~4m)</summary>
        public static float BreathRadius(float hitRadius) => Mathf.Clamp(hitRadius * 0.9f, 1.2f, 4f);

        /// <summary>효과 한 번의 피해. 볼트는 한 방 피해, 브레스는 초당 피해에서 나눈다</summary>
        public static float TickDamage(GroundZoneKind k, float skillDamage, bool bolt)
        {
            float d = Mathf.Max(0f, skillDamage) * (bolt ? 1f : 0.5f);
            return k switch
            {
                GroundZoneKind.Fire => d * 0.3f,
                GroundZoneKind.Poison => d * 0.35f,
                _ => 0f,
            };
        }

        /// <summary>지대 안 적에게 주는 효과 한 번</summary>
        public static SkillHit EnemyTick(GroundZone z) => z.kind switch
        {
            GroundZoneKind.Fire => new SkillHit { damage = z.damage, burn = 1.5f },
            GroundZoneKind.Ice => new SkillHit { slow = 1f },
            GroundZoneKind.Poison => new SkillHit { damage = z.damage, slow = 1f },
            GroundZoneKind.Water => new SkillHit { slow = 0.8f },
            _ => default,
        };

        /// <summary>지대 안 먹이에게 주는 효과: 멈춰 있는 시간 (얼음·독), 불은 흩어짐(hold 0, scatter true)</summary>
        public static float PreyHold(GroundZoneKind k, out bool scatter)
        {
            scatter = k == GroundZoneKind.Fire;
            return k switch
            {
                GroundZoneKind.Ice => 0.8f,
                GroundZoneKind.Poison => 0.8f,
                _ => 0f,
            };
        }

        /// <summary>
        /// 원소끼리 만나면: 새로 생기는 것(incoming)이 원래 있던 것(existing)을 어떻게 바꾸는지.
        /// 물은 불을 끈다 · 불은 얼음을 녹여 물웅덩이로 · 얼음은 물웅덩이를 얼린다 · 물은 독을 씻어 낸다.
        /// None = 그대로 둔다, 같은 kind = 지운다, 다른 kind = 그 원소로 바뀐다
        /// </summary>
        public static GroundZoneKind Meet(GroundZoneKind existing, GroundZoneKind incoming, out bool erase)
        {
            erase = false;
            switch (existing, incoming)
            {
                case (GroundZoneKind.Fire, GroundZoneKind.Water): erase = true; return GroundZoneKind.None;
                case (GroundZoneKind.Poison, GroundZoneKind.Water): erase = true; return GroundZoneKind.None;
                case (GroundZoneKind.Ice, GroundZoneKind.Fire): return GroundZoneKind.Water;
                case (GroundZoneKind.Water, GroundZoneKind.Ice): return GroundZoneKind.Ice;
            }
            return GroundZoneKind.None;
        }
    }

    /// <summary>
    /// 남아 있는 지대 모음 (순수 로직). 같은 원소가 가까이 또 닿으면 새로 만들지 않고 키우며 시간을 늘리고,
    /// 다른 원소가 닿으면 <see cref="GroundZoneRules.Meet"/>대로 끄거나 바꾼다
    /// </summary>
    public class GroundZoneSet
    {
        readonly List<GroundZone> _zones = new List<GroundZone>();
        int _nextId = 1;

        public IReadOnlyList<GroundZone> Zones => _zones;

        /// <summary>이번 추가로 새로 생긴 지대 (없으면 null)</summary>
        public GroundZone Created { get; private set; }
        /// <summary>이번 추가로 끝난(지워진) 지대들</summary>
        public readonly List<GroundZone> Ended = new List<GroundZone>();
        /// <summary>이번 추가로 다른 원소로 바뀐 지대들 (kind가 이미 바뀌어 있다)</summary>
        public readonly List<GroundZone> Changed = new List<GroundZone>();
        /// <summary>이번 추가로 커지거나 시간이 늘어난 지대 (없으면 null)</summary>
        public GroundZone Grown { get; private set; }

        public void Add(GroundZoneKind kind, Vector3 center, float radius, float duration, float damage, float now, bool stroke = false)
        {
            Created = null;
            Grown = null;
            Ended.Clear();
            Changed.Clear();
            if (kind == GroundZoneKind.None || duration <= 0f || radius <= 0f) return;

            // 원소끼리 만남: 겹친 다른 원소 지대를 끄거나 바꾼다
            for (int i = _zones.Count - 1; i >= 0; i--)
            {
                var z = _zones[i];
                if (z.kind == kind || z.DistanceTo(center) >= (z.radius + radius) * 0.8f) continue;
                var to = GroundZoneRules.Meet(z.kind, kind, out bool erase);
                if (erase)
                {
                    z.endedBy = kind;
                    z.ends = now;
                    Ended.Add(z);
                    _zones.RemoveAt(i);
                }
                else if (to != GroundZoneKind.None)
                {
                    z.kind = to;
                    z.born = now;
                    z.ends = now + GroundZoneRules.Duration(to, true) * 0.7f;
                    z.damage = 0f;
                    z.nextTick = now;
                    Changed.Add(z);
                }
            }
            // 불이 얼음을 녹이거나 얼음이 물을 얼리면 그 자리에는 새로 만들지 않는다 (바뀐 지대가 대신한다)
            if (Changed.Count > 0) return;

            // 브레스 띠: 방금 그은 같은 원소 띠가 가까이 있으면 그 끝을 여기까지 끌어 이어 긋는다 (끊긴 동그라미가 아니라 한 줄로)
            if (stroke)
            {
                GroundZone last = null;
                foreach (var z in _zones)
                    if (z.stroke && z.kind == kind && now - z.lastExtend <= GroundZoneRules.StrokeGapTime
                        && (last == null || z.lastExtend > last.lastExtend))
                        last = z;
                if (last != null && (Flat(last.end) - Flat(center)).magnitude <= Mathf.Max(last.radius, radius) * GroundZoneRules.StrokeGapRadii)
                {
                    float step = (Flat(last.end) - Flat(center)).magnitude;
                    // 이미 그은 자리 안이면 (한 프레임에 여러 물줄기가 앞뒤로 닿을 때) 늘이지 않고 시간만 채운다
                    bool inside = last.DistanceTo(center) <= Mathf.Max(last.radius, radius) * 0.6f;
                    // 곧게 늘일 수 있는지: 늘인 선분이 지금 끝을 거의 지나야 한다 (휘면 모서리가 비지 않게 새 토막으로 꺾는다)
                    bool straight = last.Length < 0.3f
                        || SegmentDistance(last.center, center, last.end) <= Mathf.Min(last.radius, radius) * 0.35f;
                    if (inside || (straight && last.Length + step <= GroundZoneRules.MaxStroke))
                    {
                        if (!inside) last.end = center;
                        last.radius = Mathf.Max(last.radius, radius);
                        last.ends = Mathf.Max(last.ends, now + duration);
                        last.born = now;
                        last.lastExtend = now;
                        last.damage = Mathf.Max(last.damage, damage);
                        Grown = last;
                        return;
                    }
                    // 토막이 길어지거나 꺾이면 끝에서 새 토막을 잇는다 (빈틈 없이)
                    var next = NewZone(kind, last.end, radius, duration, damage, now, true);
                    next.end = center;
                    Created = next;
                    Cap(now);
                    return;
                }
            }

            // 같은 원소가 가까이 있으면 그 지대를 키우고 시간을 늘린다
            foreach (var z in _zones)
            {
                if (z.kind != kind) continue;
                if (z.DistanceTo(center) > Mathf.Max(z.radius, radius) * 0.7f) continue;
                z.radius = Mathf.Min(GroundZoneRules.MaxRadius, Mathf.Max(z.radius, radius) + radius * 0.1f);
                z.ends = Mathf.Max(z.ends, now + duration);
                z.born = now; // 수명 비율이 다시 차오른다 (연출은 생길 때 애니메이션을 다시 하지 않는다: 보기는 id로 이어진다)
                z.damage = Mathf.Max(z.damage, damage);
                if (z.stroke) z.lastExtend = now;
                Grown = z;
                return;
            }

            Created = NewZone(kind, center, radius, duration, damage, now, stroke);
            Cap(now);
        }

        /// <summary>바닥에서 본, 선분 a-b와 점 p 사이 거리</summary>
        static float SegmentDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector2 fa = Flat(a), ab = Flat(b) - fa, q = Flat(p) - fa;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(q, ab) / ab.sqrMagnitude);
            return (q - ab * t).magnitude;
        }

        GroundZone NewZone(GroundZoneKind kind, Vector3 center, float radius, float duration, float damage, float now, bool stroke)
        {
            var made = new GroundZone
            {
                id = _nextId++, kind = kind, center = center, end = center, radius = radius, stroke = stroke, lastExtend = now,
                born = now, ends = now + duration, damage = damage, nextTick = now,
            };
            _zones.Add(made);
            return made;
        }

        void Cap(float now)
        {
            while (_zones.Count > GroundZoneRules.MaxZones)
            {
                var old = _zones[0];
                old.ends = now;
                Ended.Add(old);
                _zones.RemoveAt(0);
            }
        }

        /// <summary>시간이 다 된 지대를 빼서 ended에 담는다</summary>
        public void Expire(float now, List<GroundZone> ended)
        {
            for (int i = _zones.Count - 1; i >= 0; i--)
            {
                if (_zones[i].Alive(now)) continue;
                ended?.Add(_zones[i]);
                _zones.RemoveAt(i);
            }
        }

        /// <summary>효과를 낼 차례인 지대들 (차례를 다음으로 넘긴다)</summary>
        public void DueTicks(float now, List<GroundZone> due)
        {
            foreach (var z in _zones)
            {
                if (now < z.nextTick || !z.Alive(now)) continue;
                z.nextTick = now + GroundZoneRules.TickInterval;
                due.Add(z);
            }
        }

        public void Clear() => _zones.Clear();

        static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    }
}
