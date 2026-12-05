using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>마을이 드래곤에게 청하는 도움</summary>
    public enum TribeQuestKind
    {
        /// <summary>마을 밖에 진을 친 사냥꾼 무리를 쫓아낸다 (낮게 덮쳐 흩어 버리거나 쓰러뜨린다)</summary>
        DriveOffHunters,
        /// <summary>잡은 먹이를 마을에 가져다준다</summary>
        BringFood
    }

    /// <summary>퀘스트 진행 단계</summary>
    public enum TribeQuestStage
    {
        None,
        /// <summary>봉화가 오르고 원이 자리를 알린다. 드래곤이 원 안으로 낮게 내려오길 기다린다</summary>
        Beacon,
        /// <summary>정지 비행으로 청하는 사람의 이야기를 듣는 중</summary>
        Talk,
        /// <summary>도움을 하는 중</summary>
        Active,
        /// <summary>마쳤다 (보상을 받음)</summary>
        Done
    }

    /// <summary>
    /// 마을 도움 요청 규칙 (R-338, 순수 로직). 비행마다 그 구역 마을 하나가 봉화를 올리고,
    /// 드래곤이 원 안으로 낮게 내려오면 정지 비행으로 이야기를 듣고 도움을 맡는다.
    /// 마치면 그 종족 호감도와 경험치를 받는다. 공격으로 오르는 호감도 상한과는 따로다.
    /// </summary>
    public static class TribeQuests
    {
        /// <summary>그 단계의 종족이 도움을 청하는지 (적대는 청하지 않는다)</summary>
        public static bool WillAsk(Standing s) => s != Standing.Hostile;

        /// <summary>
        /// 이번 비행에 도움을 청할 종족을 고른다. 그 구역에 마을이 있는 종족(present) 가운데 적대가 아닌 쪽.
        /// 확률(questChance)에 걸리지 않거나 청할 종족이 없으면 false
        /// </summary>
        public static bool PickAsker(TribeState state, TribeSettings s, IList<Tribe> present, Func<float> rand, out Tribe asker)
        {
            asker = Tribe.Human;
            if (state == null || present == null || present.Count == 0) return false;
            if (rand() >= s.questChance) return false;
            var willing = new List<Tribe>();
            foreach (var t in present)
                if (WillAsk(TribeLogic.StandingOf(state, t, s))) willing.Add(t);
            if (willing.Count == 0) return false;
            int i = Mathf.Min(willing.Count - 1, Mathf.FloorToInt(rand() * willing.Count));
            asker = willing[i];
            return true;
        }

        /// <summary>어떤 도움을 청할지. 사냥꾼을 세울 수 없는 곳이면 먹이 가져다주기</summary>
        public static TribeQuestKind PickKind(float roll, bool huntersAvailable)
            => huntersAvailable && roll < 0.5f ? TribeQuestKind.DriveOffHunters : TribeQuestKind.BringFood;

        /// <summary>원 안(수평 거리 ≤ 반지름)으로 낮게(지면 위 ≤ questTalkAltitude) 들어왔는지</summary>
        public static bool InReach(Vector3 dragon, float altitude, Vector3 spot, TribeSettings s)
        {
            float dx = dragon.x - spot.x, dz = dragon.z - spot.z;
            return dx * dx + dz * dz <= s.questRingRadius * s.questRingRadius && altitude <= s.questTalkAltitude;
        }

        /// <summary>도움의 목표 수 (사냥꾼 수 / 먹이 수)</summary>
        public static int Goal(TribeQuestKind kind, TribeSettings s)
            => Mathf.Max(1, kind == TribeQuestKind.DriveOffHunters ? s.questHunters : s.questFoodCount);

        /// <summary>
        /// 도움 제목 (R-362): 진행 칸에 늘 보이는 짧은 할 일. 조작법은 말하지 않는다
        /// </summary>
        public static string Title(TribeQuestKind kind, int goal)
            => kind == TribeQuestKind.DriveOffHunters ? $"사냥꾼 {goal}명 쫓아내기" : $"먹이 {goal}마리 가져다주기";

        /// <summary>
        /// 청하는 사람의 말 (R-362): 이야기 카드에 뜨는 퀘스트 내용. 종족마다 말투가 다르다.
        /// 무엇을 왜 청하는지만 말하고, 어떻게 조작하라는 말은 하지 않는다
        /// </summary>
        public static string Plea(Tribe tribe, TribeQuestKind kind, int goal)
        {
            bool hunters = kind == TribeQuestKind.DriveOffHunters;
            switch (tribe)
            {
                case Tribe.Orc:
                    return hunters
                        ? $"크르릉! 사냥꾼 놈들 {goal}명이 우리 땅에 진을 쳤다. 놈들을 쫓아내 다오!"
                        : $"사냥이 시원찮아 배가 고프다… 먹이 {goal}마리만 가져다 다오!";
                case Tribe.Elf:
                    return hunters
                        ? $"숲 가장자리에 사냥꾼 {goal}명이 머물며 짐승을 해치고 있어요. 그들을 몰아내 주세요."
                        : $"올해는 숲의 열매가 적어요. 먹이 {goal}마리를 나누어 주실 수 있나요?";
                default:
                    return hunters
                        ? $"드래곤님, 마을 밖에 사냥꾼 {goal}명이 진을 쳤어요. 저들을 쫓아내 주세요!"
                        : $"곳간이 텅 비었어요. 먹이 {goal}마리만 마을에 가져다주세요!";
            }
        }

        /// <summary>도움을 마침: 그 종족 호감도가 오른다 (공격 상한과 따로)</summary>
        public static void Complete(TribeState state, TribeSettings s, Tribe tribe)
            => TribeLogic.Add(state, tribe, s.questRepGain, s);
    }
}
