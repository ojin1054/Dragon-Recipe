using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>돌 고리 길 도전 기록 (저장된다)</summary>
    [Serializable]
    public class RingTrailState
    {
        public List<RingTrailRecord> trails = new List<RingTrailRecord>();
    }

    /// <summary>고리 길 하나의 기록. id = 고리 길의 seed (자리가 바뀌지 않는 한 같다)</summary>
    [Serializable]
    public class RingTrailRecord
    {
        public int id;
        /// <summary>마지막으로 보상을 받은 날 (<see cref="RingTrailRules.Day"/>). -1 = 받은 적 없음</summary>
        public int rewardDay = -1;
        /// <summary>가장 빨리 다 통과한 시간 (초). 0 = 기록 없음</summary>
        public float best;
        public int clears;
    }

    /// <summary>고리를 지나간 결과</summary>
    public enum RingPass
    {
        /// <summary>순서가 아닌 고리 (세지 않는다)</summary>
        Ignored,
        /// <summary>끝 고리를 지나 도전이 시작됨</summary>
        Started,
        /// <summary>다음 고리를 지나감</summary>
        Next,
        /// <summary>마지막 고리까지 다 지나감</summary>
        Completed
    }

    /// <summary>
    /// 돌 고리 길 도전 한 번: 길 양 끝 어느 고리든 지나가면 시작되고, 제한 시간 안에 반대쪽 끝까지 고리를 차례로 지나가면 성공.
    /// 차례가 아닌 고리는 세지 않는다 (놓친 고리는 돌아와서 지나가면 된다). 순수 계산 (테스트 가능).
    /// </summary>
    public class RingTrailRun
    {
        public int Trail { get; private set; } = -1;
        public int Count { get; private set; }
        /// <summary>진행 방향: +1 = 0번 고리부터, -1 = 마지막 고리부터</summary>
        public int Direction { get; private set; }
        /// <summary>다음에 지나가야 할 고리 번호</summary>
        public int Next { get; private set; }
        /// <summary>지나간 고리 수</summary>
        public int Passed { get; private set; }
        public float TimeLimit { get; private set; }
        public float Elapsed { get; private set; }
        public bool Active => Trail >= 0;
        public float TimeLeft => Mathf.Max(0f, TimeLimit - Elapsed);

        /// <summary>고리 번호(0 = 길 시작 쪽)가 지나간 고리인지</summary>
        public bool IsPassed(int ring) => Active && (Direction > 0 ? ring < Next : ring > Next);

        /// <summary>
        /// trail 길의 ring번 고리를 지나갔다. 도전 중이 아니면 끝 고리일 때 시작한다 (timeLimit은 그때 쓴다).
        /// 다른 길의 고리를 지나가면 지금 도전은 그대로 둔다 (길끼리는 멀리 떨어져 있다).
        /// </summary>
        public RingPass Pass(int trail, int ring, int count, float timeLimit)
        {
            if (!Active)
            {
                if (count < 2 || (ring != 0 && ring != count - 1)) return RingPass.Ignored;
                Trail = trail;
                Count = count;
                Direction = ring == 0 ? 1 : -1;
                Next = ring + Direction;
                Passed = 1;
                TimeLimit = timeLimit;
                Elapsed = 0f;
                return RingPass.Started;
            }
            if (trail != Trail || ring != Next) return RingPass.Ignored;
            Passed++;
            Next += Direction;
            if (Next < 0 || Next >= Count)
            {
                Trail = -1;
                return RingPass.Completed;
            }
            return RingPass.Next;
        }

        /// <summary>시간을 흘린다. 제한 시간이 다 되면 도전이 끝나고 true</summary>
        public bool Tick(float dt)
        {
            if (!Active) return false;
            Elapsed += dt;
            if (Elapsed < TimeLimit) return false;
            Cancel();
            return true;
        }

        public void Cancel() => Trail = -1;
    }

    /// <summary>돌 고리 길 규칙 (순수 함수)</summary>
    public static class RingTrailRules
    {
        /// <summary>제한 시간 계산에 쓰는 순항 속도 = 최고 속도의 이 비율 (고리 사이에서 꺾느라 최고 속도로는 못 난다)</summary>
        public const float CruiseShare = 0.7f;
        /// <summary>순항 속도 상한 (m/s): 성체는 빠르지만 굽은 길에서는 그만큼 못 낸다</summary>
        public const float MaxCruise = 38f;
        /// <summary>여유 배율과 덤으로 주는 시간 (초)</summary>
        public const float Slack = 1.25f, Lead = 4f;
        /// <summary>고리 판정: 고리 면을 지나는 자리가 구멍 반지름 안이면 통과 (조금 넉넉히)</summary>
        public const float HoleTolerance = 0.6f;

        /// <summary>제한 시간 (초): 길 길이를 지금 드래곤의 순항 속도로 나는 시간에 여유를 더한다. 성장 단계마다 달라진다</summary>
        public static float TimeLimit(float pathLength, float maxSpeed)
        {
            float cruise = Mathf.Clamp(maxSpeed * CruiseShare, 8f, MaxCruise);
            return pathLength / cruise * Slack + Lead;
        }

        /// <summary>성공 보상 경험치: 고리가 많은 길일수록 조금 더</summary>
        public static float RewardXp(int rings) => 20f + 3f * Mathf.Max(0, rings);

        /// <summary>고리를 차례로 이은 길이 (m)</summary>
        public static float PathLength(IReadOnlyList<Vector3> rings)
        {
            float sum = 0f;
            for (int i = 0; i + 1 < rings.Count; i++)
                sum += Vector3.Distance(rings[i], rings[i + 1]);
            return sum;
        }

        /// <summary>
        /// prev → cur 로 움직이는 사이에 고리 면(center를 지나고 forward를 보는 면)을 구멍 안으로 지나갔는지.
        /// 어느 쪽에서 지나가도 된다.
        /// </summary>
        public static bool Crossed(Vector3 prev, Vector3 cur, Vector3 center, Vector3 forward, float hole)
        {
            float a = Vector3.Dot(prev - center, forward), b = Vector3.Dot(cur - center, forward);
            if ((a > 0f) == (b > 0f) || Mathf.Approximately(a, b)) return false;
            float t = a / (a - b);
            var hit = prev + (cur - prev) * t;
            return (hit - center).sqrMagnitude <= (hole + HoleTolerance) * (hole + HoleTolerance);
        }

        /// <summary>날짜 번호 (하루 한 번 보상을 가르는 데 쓴다)</summary>
        public static int Day(DateTime local) => (int)(local.Date - new DateTime(2000, 1, 1)).TotalDays;

        public static RingTrailRecord Find(RingTrailState s, int id, bool create)
        {
            if (s == null) return null;
            s.trails ??= new List<RingTrailRecord>();
            foreach (var r in s.trails)
                if (r.id == id) return r;
            if (!create) return null;
            var made = new RingTrailRecord { id = id };
            s.trails.Add(made);
            return made;
        }

        /// <summary>오늘 이 길에서 보상을 받을 수 있는지 (길마다 하루 한 번)</summary>
        public static bool CanReward(RingTrailState s, int id, int today)
        {
            var r = Find(s, id, false);
            return r == null || r.rewardDay != today;
        }

        /// <summary>
        /// 다 통과한 것을 기록한다: 최고 기록을 고치고, 오늘 보상을 아직 안 받았으면 받은 것으로 적는다.
        /// 돌려주는 값 = 이번에 받을 경험치 (이미 받았으면 0). newBest = 최고 기록을 고쳤는지
        /// </summary>
        public static float Complete(RingTrailState s, int id, int today, float time, int rings, out bool newBest)
        {
            var r = Find(s, id, true);
            newBest = r.best <= 0f || time < r.best;
            if (newBest) r.best = time;
            r.clears++;
            if (r.rewardDay == today) return 0f;
            r.rewardDay = today;
            return RewardXp(rings);
        }
    }
}
