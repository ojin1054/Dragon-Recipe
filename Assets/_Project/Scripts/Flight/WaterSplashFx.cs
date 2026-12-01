using DragonRecipe.Skills;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// [임시 이펙트] 드래곤이 연못에 들어가고 나올 때 물보라, 물속에 있는 동안 수면의 물결.
    /// 물속의 드래곤은 수면에 가려 보이지 않으므로, 물결이 지금 어디 있는지 알려 준다.
    /// 용암: 물보라 대신 튀는 용암 방울과 불티, 거품 대신 몸에서 피어오르는 연기, 나온 뒤엔 물방울 대신 연기가 꼬리를 문다.
    /// </summary>
    public class WaterSplashFx : MonoBehaviour
    {
        public DragonFlightController controller;
        public Color waterColor = new Color(0.55f, 0.8f, 1f);
        [Tooltip("물속에 있는 동안 물결을 만드는 간격 (초)")]
        public float rippleInterval = 0.3f;
        [Tooltip("물속에서 몸에서 거품이 오르는 간격 (초)")]
        public float bubbleInterval = 0.07f;
        [Tooltip("물 밖으로 나온 뒤 몸에서 물방울이 떨어지는 시간 (초)")]
        public float dripTime = 1.4f;

        float _rippleTimer;
        float _bubbleTimer;
        float _drip;
        float _dripTimer;
        bool _lava, _dripLava;
        static readonly Color LavaSplash = new Color(1f, 0.45f, 0.08f);
        static readonly Color LavaSpark = new Color(1f, 0.75f, 0.25f);
        static readonly Color Smoke = new Color(0.27f, 0.23f, 0.22f);

        void Awake()
        {
            if (!controller) controller = GetComponent<DragonFlightController>();
        }

        void OnEnable()
        {
            if (controller) controller.Splashed += OnSplashed;
        }

        void OnDisable()
        {
            if (controller) controller.Splashed -= OnSplashed;
        }

        void OnSplashed(Vector3 at, bool entering, float strength)
        {
            bool lava = entering ? controller.IsInLava : _lava;
            _lava = entering && lava;
            if (lava) { LavaSplashed(at, entering, strength); return; }
            float size = Mathf.Lerp(1.5f, 4f, strength);
            SkillFx.Ring(at + Vector3.up * 0.1f, waterColor, size * 1.6f, 0.6f);
            int drops = Mathf.RoundToInt(Mathf.Lerp(6f, 16f, strength));
            for (int i = 0; i < drops; i++)
            {
                var side = Random.insideUnitCircle * size;
                var vel = new Vector3(side.x, Random.Range(4f, 9f) * (0.6f + strength), side.y);
                SkillFx.Puff(at, vel, 0.45f, 0.05f, 0.7f, SkillFx.Vary(waterColor, 0.1f));
            }
            if (!entering)
            {
                _drip = dripTime;
                _dripLava = false;
                return;
            }
            // 뛰어든 자리에서 거품이 한 번에 쏟아진다
            for (int i = 0; i < drops; i++)
            {
                var b = Random.insideUnitSphere * 0.8f;
                SkillFx.Puff(at + Vector3.down * (0.6f + Random.value * 1.5f) + b, Vector3.up * Random.Range(2f, 5f),
                    0.15f, 0.35f, 1.2f, BubbleColor);
            }
            // 들어갈 때는 물기둥이 한 번 솟는다
            SkillFx.Puff(at, Vector3.up * 5f, size * 0.5f, size * 1.4f, 0.35f, Color.Lerp(waterColor, Color.white, 0.5f));
        }

        /// <summary>용암에 빠지고 나올 때: 끈적한 용암 방울이 튀고, 불티가 솟고, 검은 연기가 피어오른다</summary>
        void LavaSplashed(Vector3 at, bool entering, float strength)
        {
            float size = Mathf.Lerp(1.5f, 4f, strength);
            SkillFx.Ring(at + Vector3.up * 0.1f, LavaSplash, size * 1.4f, 0.7f);
            int drops = Mathf.RoundToInt(Mathf.Lerp(8f, 18f, strength));
            for (int i = 0; i < drops; i++)
            {
                var side = Random.insideUnitCircle * size * 0.7f;
                SkillFx.Puff(at, new Vector3(side.x, Random.Range(3f, 7f) * (0.6f + strength), side.y), 0.4f, 0.1f, 0.8f, SkillFx.Vary(LavaSplash, 0.12f));
                SkillFx.Puff(at, new Vector3(side.x * 0.5f, Random.Range(6f, 11f), side.y * 0.5f), 0.12f, 0.02f, 1.1f, SkillFx.Vary(LavaSpark, 0.1f));
            }
            SkillFx.Puff(at + Vector3.up * 0.5f, Vector3.up * 2.5f, size * 0.6f, size * 1.8f, 1.6f, Smoke);
            if (!entering) { _drip = dripTime * 1.6f; _dripLava = true; }
        }

        static readonly Color BubbleColor = new Color(0.85f, 0.95f, 1f);

        void Update()
        {
            if (Core.GamePause.IsPaused) return;
            Drip();
            if (!controller || !controller.IsFlying || !controller.IsUnderwater)
            {
                _rippleTimer = 0f;
                return;
            }
            _lava = controller.IsInLava;
            Bubbles();
            _rippleTimer -= Time.deltaTime;
            if (_rippleTimer > 0f) return;
            _rippleTimer = rippleInterval;
            var p = controller.Model.Position;
            SkillFx.Ring(new Vector3(p.x, controller.WaterSurfaceY + 0.08f, p.z), _lava ? LavaSplash : waterColor, 1.6f, 0.5f);
        }

        /// <summary>물속: 입과 몸에서 거품이 줄지어 오른다</summary>
        void Bubbles()
        {
            _bubbleTimer -= Time.deltaTime;
            if (_bubbleTimer > 0f) return;
            _bubbleTimer = bubbleInterval;
            var m = controller.Model;
            float scale = Mathf.Max(0.3f, controller.transform.localScale.x);
            if (_lava)
            {
                // 용암 속: 몸이 타며 연기와 불티가 수면 위로 피어오른다
                var top = m.Position + Random.insideUnitSphere * 0.8f * scale;
                top.y = controller.WaterSurfaceY + 0.2f;
                if (Random.value < 0.5f) SkillFx.Puff(top, Vector3.up * Random.Range(1.5f, 3f), 0.4f * scale, 1.4f * scale, 1.3f, Smoke);
                else SkillFx.Puff(top, Vector3.up * Random.Range(4f, 7f) + Random.insideUnitSphere, 0.14f, 0.03f, 0.9f, SkillFx.Vary(LavaSpark, 0.1f));
                return;
            }
            var at = m.Position + m.Forward * (Random.value < 0.4f ? 1.2f * scale : -0.3f * scale) + Random.insideUnitSphere * 0.4f * scale;
            if (at.y > controller.WaterSurfaceY - 0.1f) return;
            SkillFx.Puff(at, Vector3.up * Random.Range(2.5f, 4.5f) - m.Forward * 1.5f, 0.1f, 0.28f, 1.3f, BubbleColor);
        }

        /// <summary>물 밖으로 나온 직후: 몸에서 물방울이 뚝뚝 떨어진다</summary>
        void Drip()
        {
            if (_drip <= 0f) return;
            _drip -= Time.deltaTime;
            if (!controller || !controller.IsFlying) { _drip = 0f; _dripLava = false; return; }
            _dripTimer -= Time.deltaTime;
            if (_dripTimer > 0f) return;
            _dripTimer = Mathf.Lerp(0.12f, 0.03f, _drip / dripTime); // 처음엔 많이, 점점 드문드문
            float scale = Mathf.Max(0.3f, controller.transform.localScale.x);
            var at = controller.Model.Position + Random.insideUnitSphere * 0.9f * scale;
            if (_dripLava) SkillFx.Puff(at, Vector3.up * Random.Range(0.5f, 1.5f), 0.3f * scale, 1f * scale, 1.2f, Smoke); // 몸에서 연기가 꼬리를 문다
            else SkillFx.Puff(at, Vector3.down * Random.Range(3f, 6f), 0.12f, 0.06f, 0.6f, SkillFx.Vary(waterColor, 0.08f));
            if (_drip <= 0f) _dripLava = false;
        }
    }
}
