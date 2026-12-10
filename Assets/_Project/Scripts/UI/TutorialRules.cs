using System;

namespace DragonRecipe.UI
{
    /// <summary>
    /// 튜토리얼 (R-400): 처음 날 때 지금 눌러야 할 버튼을 문장 없이 키 모양 아이콘과 누르는 동작으로만 보여 준다.
    /// 한 번 해낸 동작은 다시 보여 주지 않는다 (아이콘이 떠 있지 않을 때 해내도 끝난 것으로 친다).
    /// 이 클래스는 "지금 무엇을 보여 줄지"만 정하는 순수 계산이다. 화면은 <see cref="TutorialPrompts"/>.
    /// </summary>
    public static class TutorialRules
    {
        public enum Step
        {
            None = -1,
            /// <summary>날갯짓 버튼 연타 = 도움닫기</summary>
            Run = 0,
            /// <summary>도약 구간에서 웅크리기 버튼을 꾹 누름</summary>
            Crouch = 1,
            /// <summary>웅크린 채 버튼을 떼면 도약</summary>
            Release = 2,
            /// <summary>공중 날갯짓</summary>
            Flap = 3,
            /// <summary>기수·선회 (이동 키·스틱)</summary>
            Steer = 4,
            /// <summary>매단 먹이 먹기</summary>
            Eat = 5,
            /// <summary>구체 쏘기</summary>
            Bolt = 6,
            /// <summary>브레스 뿜기</summary>
            Breath = 7
        }

        public const int StepCount = 8;
        /// <summary>모든 단계를 끝낸 표시</summary>
        public const int AllDone = (1 << StepCount) - 1;

        /// <summary>날아오른 뒤 공중 날갯짓 아이콘을 띄우기까지 (초)</summary>
        public const float FlapDelay = 1.2f;
        /// <summary>공중 날갯짓을 이만큼 하면 끝</summary>
        public const int FlapsNeeded = 2;
        /// <summary>이동 키·스틱을 이만큼(초) 누르면 끝</summary>
        public const float SteerNeeded = 1.5f;
        /// <summary>먹기 아이콘은 스태미나가 이 비율 아래로 내려갔을 때만</summary>
        public const float EatBelow = 0.6f;

        /// <summary>지금 상황 (컨트롤러·세션에서 읽어 채운다)</summary>
        public struct Context
        {
            /// <summary>둥지에서 출발을 기다리거나 들판에 서 있다 (도움닫기로 난다)</summary>
            public bool onGround;
            public bool runStarted;
            public bool inJumpZone;
            public bool crouching;
            /// <summary>공중을 나는 중 (물속·연출 중 제외)</summary>
            public bool flying;
            /// <summary>이번에 날아오른 뒤 지난 시간 (초)</summary>
            public float airTime;
            public bool carrying;
            /// <summary>스태미나 / 최대 스태미나</summary>
            public float stamina01;
            public bool hasBolt;
            public bool hasBreath;
        }

        public static bool IsDone(int done, Step s) => s != Step.None && (done & (1 << (int)s)) != 0;

        public static int MarkDone(int done, Step s) => s == Step.None ? done : done | (1 << (int)s);

        /// <summary>지금 보여 줄 단계 (없으면 None). 앞 단계부터 차례로 본다</summary>
        public static Step Pick(in Context c, int done)
        {
            if (done == AllDone) return Step.None;

            if (c.onGround)
            {
                if (c.crouching) return IsDone(done, Step.Release) ? Step.None : Step.Release;
                if (!c.runStarted) return IsDone(done, Step.Run) ? Step.None : Step.Run;
                if (c.inJumpZone && !IsDone(done, Step.Crouch)) return Step.Crouch;
                return Step.None;
            }

            if (!c.flying) return Step.None;
            if (!IsDone(done, Step.Flap)) return c.airTime >= FlapDelay ? Step.Flap : Step.None;
            if (!IsDone(done, Step.Steer)) return Step.Steer;
            if (c.carrying && c.stamina01 < EatBelow && !IsDone(done, Step.Eat)) return Step.Eat;
            if (c.hasBolt && !IsDone(done, Step.Bolt)) return Step.Bolt;
            if (c.hasBreath && !IsDone(done, Step.Breath)) return Step.Breath;
            return Step.None;
        }

        /// <summary>단계별 누르는 모양</summary>
        public enum Motion
        {
            /// <summary>톡톡 두 번 누르고 쉰다</summary>
            Tap,
            /// <summary>눌린 채 테가 차오른다</summary>
            Hold,
            /// <summary>눌려 있다가 튀어 오른다</summary>
            Release,
            /// <summary>네 방향 키가 차례로 눌린다</summary>
            Steer
        }

        public static Motion MotionOf(Step s)
        {
            switch (s)
            {
                case Step.Crouch: return Motion.Hold;
                case Step.Release: return Motion.Release;
                case Step.Steer: return Motion.Steer;
                case Step.Breath: return Motion.Hold;
                default: return Motion.Tap;
            }
        }

        /// <summary>
        /// 누르는 모양의 한 순간: 키가 눌린 정도 (0 = 올라옴, 1 = 끝까지 눌림)와 테가 찬 정도 (Hold만, 0~1).
        /// t는 초, 한 번 도는 데 <see cref="Cycle"/>초
        /// </summary>
        public static void Animate(Motion m, float t, out float press, out float ring)
        {
            float u = Cycle > 0f ? (t % Cycle) / Cycle : 0f;
            if (u < 0f) u += 1f;
            ring = 0f;
            switch (m)
            {
                case Motion.Tap:
                    // 0~0.12, 0.22~0.34 두 번 눌렀다 떼고 나머지는 쉰다
                    press = Bump(u, 0f, 0.12f) + Bump(u, 0.22f, 0.34f);
                    break;
                case Motion.Hold:
                    // 0.1에 눌러 0.85까지 버티며 테가 찬다, 그 뒤 떼고 쉰다
                    press = u < 0.1f ? Smooth(u / 0.1f) : u < 0.85f ? 1f : 1f - Smooth((u - 0.85f) / 0.08f);
                    ring = u < 0.1f ? 0f : u < 0.85f ? (u - 0.1f) / 0.75f : 0f;
                    if (press < 0f) press = 0f;
                    break;
                case Motion.Release:
                    // 눌린 채 기다리다 0.55에 톡 튀어 오른다
                    press = u < 0.55f ? 1f : u < 0.62f ? 1f - Smooth((u - 0.55f) / 0.07f) : u < 0.9f ? 0f : Smooth((u - 0.9f) / 0.1f);
                    break;
                default:
                    press = 0f;
                    break;
            }
        }

        public const float Cycle = 1.6f;

        /// <summary>네 방향 키 가운데 지금 눌린 것 (0 위, 1 왼쪽, 2 아래, 3 오른쪽)과 눌린 정도</summary>
        public static int SteerKey(float t, out float press)
        {
            float slot = Cycle / 4f;
            float local = t % Cycle;
            if (local < 0f) local += Cycle;
            int k = Math.Min(3, (int)(local / slot));
            press = Bump((local - k * slot) / slot, 0.05f, 0.75f);
            return k;
        }

        /// <summary>키 이름을 키 모양에 들어가게 줄인다 ("Left Shift" → "Shift")</summary>
        public static string ShortName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "?";
            if (s.StartsWith("Left ")) s = s.Substring(5);
            else if (s.StartsWith("Right ")) s = "R " + s.Substring(6);
            if (s.Length == 1) s = s.ToUpperInvariant();
            return s;
        }

        /// <summary>a~b 동안 올라갔다 내려오는 혹 (양 끝은 0, 가운데는 1)</summary>
        static float Bump(float u, float a, float b)
        {
            if (u <= a || u >= b) return 0f;
            float x = (u - a) / (b - a);
            return x < 0.3f ? Smooth(x / 0.3f) : x < 0.7f ? 1f : Smooth((1f - x) / 0.3f);
        }

        static float Smooth(float x)
        {
            x = x < 0f ? 0f : x > 1f ? 1f : x;
            return x * x * (3f - 2f * x);
        }
    }
}
