using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 난투 (R-413): 전쟁터 병사가 한 줄로 맞서 1:1로 고르게 싸우지 않고 뒤엉켜 붙게 한다.
    /// - 병사마다 빠르기·휘어 드는 각도·도는 쪽이 달라서 도착이 엇갈리고 옆구리로 파고든다.
    /// - 적은 가장 가까운 것만 고르지 않는다: 거리에 흔들림을 섞고, 동료가 붙어 있는 적에게 몰려든다.
    /// - 붙으면 적 둘레를 돌며 치고, 가끔 크게 받아쳐 날려 보낸다.
    /// - 기세가 수십 초마다 넘어가서 한쪽이 밀어붙였다가 밀린다.
    /// - 같은 편끼리는 겹치지 않게 조금씩 비켜 선다.
    /// </summary>
    public partial class TribeWorld
    {
        readonly List<TribeMember> _fighters = new List<TribeMember>();
        int _fightersFrame = -1;
        /// <summary>이번 전쟁터 기세 물결의 시작점</summary>
        float _brawlSeed;

        /// <summary>서 있는 전쟁터 병사 (프레임마다 한 번만 모은다)</summary>
        List<TribeMember> WarFighters()
        {
            if (_fightersFrame == Time.frameCount) return _fighters;
            _fightersFrame = Time.frameCount;
            _fighters.Clear();
            foreach (var o in _members)
                if (o && o.IsWarParty && !o.IsDown) _fighters.Add(o);
            return _fighters;
        }

        /// <summary>병사 기질을 정한다 (한 번만)</summary>
        static void Temper(TribeMember m)
        {
            if (m.brawlPace > 0f) return;
            m.brawlPace = Random.Range(0.75f, 1.35f);
            m.brawlFlank = Random.Range(15f, 60f) * (Random.value < 0.5f ? -1f : 1f);
            m.brawlCircle = Random.value < 0.5f ? -1f : 1f;
            m.brawlKeep = Random.Range(12f, 26f);
        }

        /// <summary>이 편의 지금 기세 (-1 ~ 1)</summary>
        float SurgeOf(bool sideA) => TribeLogic.BrawlSurge(Time.time, _brawlSeed) * (sideA ? 1f : -1f);

        float WarSurge(TribeMember m)
        {
            var st = State;
            if (st == null || !st.war.Active) return 0f;
            return SurgeOf(m.Tribe == st.war.sideA);
        }

        /// <summary>
        /// 맞붙을 적 고르기: 거리에 흔들림을 섞어 늘 가장 가까운 적만 고르지 않고,
        /// 동료가 이미 붙어 있는 적에게는 몰려들고(여럿이 하나를 친다), 날랜 병사는 뒷줄 궁수까지 파고든다.
        /// </summary>
        TribeMember PickBrawlFoe(TribeMember m, Vector3 pos, IReadOnlyList<TribeMember> pool, float sight, bool sameTribeIsAlly)
        {
            Temper(m);
            TribeMember best = null;
            float bestScore = float.MaxValue;
            float sight2 = sight * sight;
            for (int i = 0; i < pool.Count; i++)
            {
                var o = pool[i];
                if (!o || o == m || o.IsDown) continue;
                if (sameTribeIsAlly && o.Tribe == m.Tribe) continue;
                Vector3 d = o.transform.position - pos;
                float d2 = d.x * d.x + d.z * d.z;
                if (d2 > sight2) continue;
                float score = Mathf.Sqrt(d2) * Random.Range(0.7f, 1.5f);
                if (!o.melee) score *= m.brawlPace > 1.15f ? 0.85f : 1.5f; // 날랜 병사는 궁수를 노린다
                if (o.foe && o.foe != m && !o.foe.IsDown && o.foe.Tribe == m.Tribe) score *= 0.6f; // 동료가 붙은 적에게 몰려든다
                if (o == m.foe) score *= 0.8f; // 붙던 적은 쉽게 놓지 않는다
                if (score < bestScore) { bestScore = score; best = o; }
            }
            return best;
        }

        /// <summary>
        /// 근접 병사가 적에게 휘어 들어가 붙고, 붙으면 둘레를 돌며 내려친다.
        /// surge는 이 편의 기세 (-1 ~ 1): 높으면 더 빨리·세게 치고, 낮으면 밀린다.
        /// </summary>
        void BrawlStrike(TribeMember m, TribeMember foe, float dt, Vector3 pos, float surge,
            ref Vector3 move, ref float speed, ref Vector3 face, ref float hop)
        {
            Temper(m);
            Vector3 to = foe.transform.position - pos;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 dir = dist > 0.01f ? to / dist : (m.warFacing.sqrMagnitude > 0.01f ? m.warFacing : Vector3.forward);
            face = dir;
            m.aimOffset = dir * 2f + Vector3.up * 0.3f;

            if (dist > meleeReach)
            {
                // 멀면 옆으로 크게 휘어 들어 옆구리로 파고들고, 가까워질수록 곧게 든다
                float bend = m.brawlFlank * Mathf.Clamp01((dist - 2f) / 12f);
                move = Quaternion.Euler(0f, bend, 0f) * dir;
                speed = meleeSpeed * m.brawlPace * (1f + 0.2f * surge);
                hop = Mathf.Abs(Mathf.Sin(Time.time * 11f + m.phase)) * 0.18f;
            }
            else
            {
                // 붙으면 적 둘레를 돌며 빈틈을 노린다 (너무 붙으면 반 걸음 물러난다)
                if (Random.value < dt * 0.5f) m.brawlCircle = -m.brawlCircle;
                Vector3 round = Vector3.Cross(Vector3.up, dir) * m.brawlCircle;
                if (dist < meleeReach * 0.6f) round = (round - dir).normalized;
                move = round;
                speed = 0.9f * m.brawlPace;

                if (Time.time >= m.nextStrike)
                {
                    float gap = Random.Range(0.6f, 1.3f) / m.brawlPace * (1f - 0.35f * surge);
                    m.nextStrike = Time.time + Mathf.Max(0.3f, gap);
                    m.lungeUntil = Time.time + 0.2f;
                    m.aim = 0.3f; // 무기를 앞으로 내지르고 끝이 빨개진다
                    float knock = Random.Range(3.5f, 6f) * (1f + 0.4f * surge);
                    Vector3 kdir = dir;
                    if (Random.value < 0.18f)
                    {
                        // 크게 받아쳐 옆으로 날려 보낸다 (대열이 흐트러진다)
                        knock *= 2f;
                        kdir = Quaternion.Euler(0f, Random.Range(-45f, 45f), 0f) * dir;
                    }
                    Knockback(foe, kdir * knock);
                    if (Random.value < meleeDownChance * (1f + 0.6f * surge)) Fell(foe); // 가끔은 다시 일어나지 못한다 (전사)
                    DragonRecipe.Skills.SkillFx.Burst(foe.transform.position + Vector3.up * 1.2f, new Color(1f, 0.95f, 0.8f), 0.7f);
                }
            }
            if (Time.time < m.lungeUntil)
            {
                hop = 0.3f;
                move = dir;
                speed = 2f; // 내려치며 몸을 내민다
            }
        }

        /// <summary>같은 편 전쟁터 병사끼리 한 자리에 겹치지 않게 비켜 선다</summary>
        void SpreadFromAllies(TribeMember m, Vector3 pos, ref Vector3 move, ref float speed)
        {
            const float Room = 1.3f;
            Vector3 away = Vector3.zero;
            var pool = WarFighters();
            for (int i = 0; i < pool.Count; i++)
            {
                var o = pool[i];
                if (o == m || o.Tribe != m.Tribe) continue;
                Vector3 d = pos - o.transform.position;
                d.y = 0f;
                float dd = d.sqrMagnitude;
                if (dd >= Room * Room) continue;
                float len = Mathf.Sqrt(dd);
                away += (len > 0.01f ? d / len : new Vector3(Mathf.Sin(m.phase), 0f, Mathf.Cos(m.phase))) * (Room - len);
            }
            if (away.sqrMagnitude < 0.0001f) return;
            Vector3 v = move * speed + away * 2.5f;
            speed = v.magnitude;
            move = speed > 0.001f ? v / speed : Vector3.zero;
        }

        /// <summary>
        /// 전쟁터 대형 (R-413): 줄 맞춘 격자 대신 몇 덩어리로 흩어 서고, 앞서 달려 나갈 병사와 처지는 병사를 섞는다.
        /// sign은 A편 -1, B편 +1 (가운데에서 각자 제 마을 쪽)
        /// </summary>
        Vector3 BrawlSpawnSpot(Vector3 mid, Vector3 axis, Vector3 side, float sign, bool melee, int index, int party, Vector3[] clumps)
        {
            var c = clumps[index % clumps.Length];
            float back = Settings.warMarchStart + c.y;
            float lateral = c.x;
            var jitter = Random.insideUnitCircle * (melee ? 4f : 5f);
            if (melee)
            {
                back += 5f;
                if (Random.value < 0.2f) back -= Random.Range(6f, 16f); // 성급한 병사는 앞서 뛰쳐나온다
            }
            else back += 14f + Random.Range(0f, 10f);
            return mid + axis * (sign * (back + jitter.y)) + side * (lateral + jitter.x);
        }

        /// <summary>한 편의 덩어리 자리: x = 옆으로, y = 뒤로 더 처진 거리</summary>
        static Vector3[] BrawlClumps(int party)
        {
            int n = Mathf.Clamp(party / 7, 2, 6);
            float width = 8f + party * 0.45f;
            var clumps = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float lane = n == 1 ? 0f : Mathf.Lerp(-width, width, i / (float)(n - 1));
                clumps[i] = new Vector3(lane + Random.Range(-4f, 4f), Random.Range(0f, 14f), 0f);
            }
            return clumps;
        }
    }
}
