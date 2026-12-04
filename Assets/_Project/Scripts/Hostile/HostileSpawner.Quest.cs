using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>
    /// 마을 도움 요청(R-338)의 "사냥꾼 쫓아내기": 마을 밖에 사냥꾼 무리를 세운다.
    /// 보통 사냥꾼과 같이 드래곤을 쏘지만, 낮게 덮쳐 한 번 흩어지면 돌아오지 않고 떠난다. 스킬로 쓰러뜨려도 된다.
    /// 다시 날기(ResetAll)에서 모두 치운다.
    /// </summary>
    public partial class HostileSpawner
    {
        int _questGroups;
        readonly List<Transform> _questCamps = new List<Transform>();

        /// <summary>그 자리에 퀘스트 사냥꾼 무리를 세운다. 무리 번호를 돌려준다 (못 세우면 0)</summary>
        public int SpawnQuestHunters(Vector3 center, int count)
        {
            if (!_built || count <= 0) return 0;
            int group = ++_questGroups;
            _questCamps.Add(MakeCamp(center));
            var p = settings;
            for (int i = 0; i < count; i++)
            {
                var off = Random.insideUnitCircle * p.hunterGroupSpread;
                var hunter = MakeHunter(center + new Vector3(off.x, 0f, off.y), center.y);
                hunter.p = settings;
                hunter.quest = group;
                hunter.reload = Random.Range(p.hunterReloadMin, p.hunterReloadMax);
                _hunters.Add(hunter);
            }
            return group;
        }

        /// <summary>그 무리에서 아직 버티는 사냥꾼 수 (떠났거나 쓰러진 사냥꾼은 빼고)</summary>
        public int QuestHuntersLeft(int group)
        {
            int n = 0;
            foreach (var h in _hunters)
            {
                if (h.quest != group || !h.root) continue;
                if (_skill.TryGetValue(h, out var s) && s.down) continue;
                n++;
            }
            return n;
        }

        /// <summary>그 무리의 가운데 (남은 사냥꾼의 평균 자리). 아무도 없으면 false</summary>
        public bool QuestHuntersCenter(int group, out Vector3 center)
        {
            center = Vector3.zero;
            int n = 0;
            foreach (var h in _hunters)
            {
                if (h.quest != group || !h.root) continue;
                if (_skill.TryGetValue(h, out var s) && s.down) continue;
                center += h.root.position;
                n++;
            }
            if (n == 0) return false;
            center /= n;
            return true;
        }

        /// <summary>퀘스트 사냥꾼과 진을 모두 치운다 (다시 날기)</summary>
        void ClearQuestHunters()
        {
            for (int i = _hunters.Count - 1; i >= 0; i--)
            {
                var h = _hunters[i];
                if (h.quest == 0 && h.root) continue;
                if (h.root) Destroy(h.root.gameObject);
                _skill.Remove(h);
                _hunters.RemoveAt(i);
            }
            foreach (var c in _questCamps)
                if (c) Destroy(c.gameObject);
            _questCamps.Clear();
        }
    }
}
