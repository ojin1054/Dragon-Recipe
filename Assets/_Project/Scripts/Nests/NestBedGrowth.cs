using DragonRecipe.Care;
using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 드래곤이 자라면 둥지(깔개·짚·새둥지·둥지 방 둥지)도 함께 커진다. 크기는 <see cref="NestBed.ScaleFor"/>.
    /// 단계가 바뀌면 드래곤 몸처럼 천천히 자라고, 새 알을 까면 바로 작은 둥지로 돌아간다.
    /// 스크립트가 붙어 있어 정적 배칭(WorldBatcher)에 묶이지 않는다: 묶이면 그 크기로 굳는다.
    /// </summary>
    public class NestBedGrowth : MonoBehaviour
    {
        [Tooltip("높이 방향은 얼마나 따라 커지나 (0 = 그대로, 1 = 옆과 똑같이)")]
        [Range(0f, 1f)] public float upright = 1f;
        [Tooltip("크기가 바뀔 때 부드럽게 변하는 속도 (둥지 드래곤과 같은 값)")]
        public float smoothing = 3f;

        Vector3 _base;
        float _scale = -1f;
        Transform _leaves, _branches;
        GrowthStage? _shown;
        public Vector3 trimOffset { private get; set; }
        public Vector3 trimScale { private get; set; } = Vector3.one;

        void Awake() => _base = transform.localScale;

        void OnEnable() => DragonCare.Hatched += Snap;
        void OnDisable() => DragonCare.Hatched -= Snap;

        /// <summary>천천히 자라지 않고 바로 지금 단계 크기로</summary>
        public void Snap() => _scale = -1f;

        void Update()
        {
            var data = DragonCare.CurrentStageData;
            var stage = DragonCare.IsLoaded ? DragonCare.State.stage : GrowthStage.Hatchling;
            if (_shown != stage)
            {
                SetTrim(ref _leaves, "NestLeafRim", stage >= GrowthStage.Juvenile);
                SetTrim(ref _branches, "NestBranchCrown", stage >= GrowthStage.Adult);
                _shown = stage;
            }
            float target = NestBed.ScaleFor(data ? data.bodyScale : 1f);
            if (_scale >= 0f && Mathf.Abs(_scale - target) < 0.0005f) return;
            _scale = _scale < 0f ? target : Mathf.Lerp(_scale, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
            float up = 1f + (_scale - 1f) * upright;
            transform.localScale = Vector3.Scale(_base, new Vector3(_scale, up, _scale));
        }

        void SetTrim(ref Transform trim, string model, bool visible)
        {
            if (!trim && visible)
                trim = LandscapeArt.Place(model, transform, trimOffset, Quaternion.identity, trimScale);
            if (trim) trim.gameObject.SetActive(visible);
        }
    }
}
