using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Skills
{
    /// <summary>
    /// 드래곤 피어 파동: 피어를 배운 드래곤이 나는 동안 일정 시간마다 넓게 퍼지는 고리를 내고,
    /// 휩쓸린 동물과 유닛 머리 위에 겁먹은 표시를 붙인다. 느려지는 계산은 <see cref="DragonFear"/>가 맡는다.
    /// 씬에 없으면 비행 씬이 열릴 때 스스로 생긴다.
    /// </summary>
    public class DragonFearPulse : MonoBehaviour
    {
        public static readonly Color PulseColor = new Color(0.62f, 0.3f, 0.85f);

        FlightSession _session;
        float _next;
        readonly List<UnitHealth> _units = new List<UnitHealth>();

        /// <summary>지금까지 낸 파동 수 (테스트용)</summary>
        public int Pulses { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach();

        static void Attach()
        {
            DragonFear.Clear();
            if (FindAnyObjectByType<DragonFearPulse>()) return;
            var session = FindAnyObjectByType<FlightSession>();
            if (!session) return;
            new GameObject("DragonFearPulse").AddComponent<DragonFearPulse>()._session = session;
        }

        void OnDestroy() => DragonFear.Clear();

        void Update()
        {
            if (GamePause.IsPaused) return;
            var dragon = _session ? _session.dragon : null;
            bool flying = dragon && dragon.IsFlying && _session.Current == FlightSession.State.Flying;
            if (!flying || !DragonFear.Learned)
            {
                // 이륙하고 조금 뒤에 첫 파동
                _next = Time.time + DragonFear.Interval * 0.5f;
                return;
            }
            if (Time.time < _next) return;
            _next = Time.time + DragonFear.Interval;
            Emit(dragon.transform.position);
        }

        /// <summary>파동 한 번: 고리가 퍼지고, 닿은 대상에 표시가 붙는다</summary>
        public void Emit(Vector3 at)
        {
            Pulses++;
            DragonFear.Begin(at, DragonFear.Radius, Time.time + DragonFear.Duration);
            SkillFx.Ring(at, PulseColor, DragonFear.Radius, 0.7f);
            SkillFx.Ring(at, Color.Lerp(PulseColor, Color.black, 0.4f), DragonFear.Radius * 0.6f, 0.7f);

            _units.Clear();
            foreach (var t in SkillTargets.All) t.CollectHealth(_units);
            foreach (var u in _units)
                if (u.unit && DragonFear.Feared(u.unit.position, Time.time))
                    SkillFx.Mark(u.unit, SkillEffect.Slow, DragonFear.Duration);

            var spawner = _session ? _session.spawner : null;
            if (!spawner) return;
            foreach (var p in spawner.All)
                if (p && p.IsAvailable && !p.IsHeld && DragonFear.Feared(p.transform.position, Time.time))
                    SkillFx.Mark(p.transform, SkillEffect.Slow, DragonFear.Duration);
        }
    }
}
