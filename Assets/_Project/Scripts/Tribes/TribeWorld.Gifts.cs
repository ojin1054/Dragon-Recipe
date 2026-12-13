using System.Collections.Generic;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 희귀 동물 선물 (R-407): 희귀 동물을 매달고 마을 광장에 낮게 내려오면 그 마을에 내려놓는다.
    /// 호감도가 오르고(<see cref="TribeGifts"/>), 받은 자리에 금빛 기둥이 솟았다 스러지며, 주민들이 그 자리로 모여든다. 글은 띄우지 않는다.
    /// </summary>
    public partial class TribeWorld
    {
        const float GiftBeamTime = 3.2f;
        static readonly Color GiftBeam = new Color(1f, 0.85f, 0.4f);

        readonly List<CaughtFood> _gifts = new List<CaughtFood>();
        readonly List<(Renderer beam, float born)> _giftBeams = new List<(Renderer, float)>();

        /// <summary>마지막으로 선물을 받은 종족과 오른 호감도 (결과 화면 등에서 쓸 수 있게)</summary>
        public float LastGiftRep { get; private set; }

        void UpdateGifts(bool flying, DragonFlightController dragon, TribeState st)
        {
            UpdateGiftBeams();
            if (!flying || !dragon || dragon.IsScripted || !session || _warMap) return;
            var s = Settings;
            for (int t = 0; t < _villages.Length; t++)
            {
                var v = _villages[t];
                if (v == null || !TribeGifts.InSquare(dragon.Model.Position, dragon.Altitude, v.center, s)) continue;
                var tribe = (Tribe)t;
                if (!TribeGifts.Accepts(TribeLogic.StandingOf(st, tribe, s))) continue;
                _gifts.Clear();
                if (session.GiveRare(_gifts) <= 0) return;
                float gained = 0f;
                foreach (var g in _gifts) gained += DragonCare.ReportGift(tribe, g.food.trait);
                LastGiftRep = gained;
                v.flash = 1f;
                GroundAt(dragon.Model.Position, 40f, out var spot);
                SpawnGiftBeam(spot);
                GatherAt(tribe, v.center, spot);
                return;
            }
        }

        void SpawnGiftBeam(Vector3 at)
        {
            var r = DragonRecipe.UI.ClairvoyanceMarks.MakeBeamRenderer("GiftPillar");
            if (!r) return;
            r.transform.SetParent(transform, true);
            r.transform.position = new Vector3(at.x, 0f, at.z);
            DragonRecipe.UI.ClairvoyanceMarks.TintBeam(r, GiftBeam, 0f);
            _giftBeams.Add((r, Time.time));
        }

        /// <summary>금빛 기둥: 빠르게 밝아졌다가 천천히 스러진다</summary>
        void UpdateGiftBeams()
        {
            for (int i = _giftBeams.Count - 1; i >= 0; i--)
            {
                var (beam, born) = _giftBeams[i];
                float k = (Time.time - born) / GiftBeamTime;
                if (!beam || k >= 1f)
                {
                    if (beam) Destroy(beam.gameObject);
                    _giftBeams.RemoveAt(i);
                    continue;
                }
                float fade = k < .12f ? k / .12f : 1f - Mathf.SmoothStep(0f, 1f, (k - .12f) / .88f);
                DragonRecipe.UI.ClairvoyanceMarks.TintBeam(beam, GiftBeam, fade);
            }
        }

        /// <summary>그 마을 주민(병사 빼고)이 선물을 내려놓은 자리 둘레로 걸어온다</summary>
        void GatherAt(Tribe tribe, Vector3 villageCenter, Vector3 spot)
        {
            foreach (var m in _members)
            {
                if (!m || m.Tribe != tribe || m.IsSoldier || m.sortie || m.IsDown) continue;
                if ((m.villageCenter - villageCenter).sqrMagnitude > 1f) continue;
                var off = Random.insideUnitCircle.normalized * Random.Range(2.5f, 5f);
                m.wanderTarget = new Vector3(spot.x + off.x, m.home.y, spot.z + off.y);
                m.nextWander = Time.time + Random.Range(7f, 10f);
            }
        }
    }
}
