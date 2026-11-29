using System;
using UnityEngine;

namespace DragonRecipe.Food
{
    /// <summary>드래곤 발톱 아래 트리거. 먹이가 들어오면 낚아챈다.</summary>
    [RequireComponent(typeof(Collider))]
    public class SnatchZone : MonoBehaviour
    {
        public event Action<Prey> Snatched;
        public bool Armed { get; set; }

        [Tooltip("발톱 모습 (비우면 드래곤 Model 아래 ClawL · ClawR을 찾는다). 발톱 크기 업그레이드로 커진다")]
        public Transform[] claws;
        [Tooltip("발톱 크기 배율보다 모습을 이만큼 더 키운다 (작은 발톱이 커진 게 눈에 띄도록)")]
        public float clawVisualExaggeration = 2f;

        /// <summary>지금 발톱 크기 배율 (1 = 기본)</summary>
        public float ClawSize { get; private set; } = 1f;

        SphereCollider _sphere;
        float _baseRadius = -1f;
        Vector3[] _clawScale, _clawPos;

        void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (!Armed) return;
            var prey = other.GetComponentInParent<Prey>();
            if (prey != null && prey.IsAvailable)
                Snatched?.Invoke(prey);
        }

        /// <summary>발톱 크기 모습 배율: 업그레이드 배율보다 과장해서 키운다</summary>
        public static float ClawVisualScale(float size, float exaggeration) => Mathf.Max(0.1f, 1f + (size - 1f) * exaggeration);

        /// <summary>발톱 크기 업그레이드: 낚아채는 범위(구 반지름)와 발톱 모습을 함께 키운다</summary>
        public void SetClawSize(float size)
        {
            size = Mathf.Max(0.1f, size);
            ClawSize = size;
            CacheBase();
            if (_sphere) _sphere.radius = _baseRadius * size;

            float k = ClawVisualScale(size, clawVisualExaggeration);
            for (int i = 0; i < claws.Length; i++)
            {
                var c = claws[i];
                if (!c) continue;
                c.localScale = _clawScale[i] * k;
                // 발톱 윗부분(몸에 붙은 곳)은 그대로 두고 아래로 길어진다
                c.localPosition = _clawPos[i] + c.localRotation * Vector3.down * (_clawScale[i].y * 0.5f * (k - 1f));
            }
        }

        void CacheBase()
        {
            if (_baseRadius >= 0f) return;
            _sphere = GetComponent<SphereCollider>();
            _baseRadius = _sphere ? _sphere.radius : 0f;
            if (claws == null || claws.Length == 0)
            {
                var model = transform.parent ? transform.parent.Find("Model") : null;
                var l = model ? model.Find("ClawL") : null;
                var r = model ? model.Find("ClawR") : null;
                claws = l && r ? new[] { l, r } : l ? new[] { l } : r ? new[] { r } : Array.Empty<Transform>();
            }
            _clawScale = new Vector3[claws.Length];
            _clawPos = new Vector3[claws.Length];
            for (int i = 0; i < claws.Length; i++)
            {
                if (!claws[i]) continue;
                _clawScale[i] = claws[i].localScale;
                _clawPos[i] = claws[i].localPosition;
            }
        }
    }
}
