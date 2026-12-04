using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 앉았을 때 날개를 접는 자세 (<see cref="BirdWing"/> 뼈대의 마디마다). 왼날개 기준이고 오른날개는 좌우 거울.
    /// <c>Resources/WingFoldPose</c> 에셋을 플레이 중에 인스펙터에서 고치면 바로 반영되고, 플레이를 끝내도 남는다.
    /// 좌표: x = 바깥(-) / 몸 쪽(+), y = 위, z = 앞(+) / 뒤(-). 날개 뿌리(WingL) 기준.
    /// </summary>
    [CreateAssetMenu(menuName = "Dragon Recipe/Wing Fold Pose", fileName = "WingFoldPose")]
    public class WingFoldPose : ScriptableObject
    {
        [System.Serializable]
        public struct Segment
        {
            [Tooltip("마디가 향하는 방향")]
            public Vector3 direction;
            [Tooltip("마디에 붙은 날개막의 뒷가장자리가 향하는 쪽 (막을 비트는 정도)")]
            public Vector3 down;

            public Segment(int point)
            {
                BirdWing.DefaultFold(point, out direction, out down);
            }
        }

        [Header("팔")]
        public Segment upperArm = new Segment(BirdWing.Elbow);
        public Segment forearm = new Segment(BirdWing.Wrist);
        [Header("첫째 깃 (손목 → 날개 끝)")]
        public Segment primary = new Segment(BirdWing.LeadMid);
        public Segment primaryTip = new Segment(BirdWing.Tip);
        [Header("바깥 깃대")]
        public Segment outerSpar = new Segment(BirdWing.OuterMid);
        public Segment outerSparTip = new Segment(BirdWing.OuterEnd);
        [Header("안쪽 깃대")]
        public Segment innerSpar = new Segment(BirdWing.InnerMid);
        public Segment innerSparTip = new Segment(BirdWing.InnerEnd);
        [Header("팔꿈치 깃대")]
        public Segment elbowSpar = new Segment(BirdWing.ElbowMid);
        public Segment elbowSparTip = new Segment(BirdWing.ElbowEnd);

        [Header("날갯짓 휘기")]
        [Tooltip("날갯짓할 때 날개 끝이 늦게 따라오며 휘는 가장 큰 각도 (도)")]
        [Range(0f, 60f)] public float flapBend = 30f;
        [Tooltip("이 빠르기(도/초)로 퍼덕이면 다 휜다. 작을수록 살살 퍼덕여도 많이 휜다")]
        [Range(100f, 3000f)] public float flapBendSpeed = 700f;
        [Tooltip("날개를 올릴 때 팔꿈치·손목을 접는 정도 (0 = 안 접음, 1 = 위팔 25°·아래팔 -80°·손 130°까지 꺾음)")]
        [Range(0f, 1f)] public float upstrokeFlex = 0.3f;
        [Tooltip("휘었다가 펴지는 빠르기 (1/s). 클수록 날갯짓을 바로 따라감")]
        [Range(1f, 40f)] public float flapBendFollow = 26f;

        [Header("날갯짓 참여 (마디마다 고정 0 ~ 움직임)")]
        [Tooltip("날갯짓 각도 중 어깨가 맡는 몫. 1 = 어깨에서 날개 전체가 돈다, 0 = 어깨는 고정하고 팔꿈치에서 꺾는다 (나머지는 팔꿈치가 맡음)")]
        [Range(0f, 1f)] public float shoulderShare = 1f;
        [Tooltip("위팔(어깨 → 팔꿈치)이 휘고 접히는 정도. 0 = 고정, 1 = 기본, 2 = 두 배")]
        [Range(0f, 2f)] public float upperArmMove = 1f;
        [Tooltip("아래팔(팔꿈치 → 손목)이 휘고 접히는 정도. 0 = 고정, 1 = 기본, 2 = 두 배")]
        [Range(0f, 2f)] public float forearmMove = 1f;
        [Tooltip("손(손목 너머 깃대 전체)이 휘고 접히는 정도. 0 = 고정, 1 = 기본, 2 = 두 배")]
        [Range(0f, 2f)] public float handMove = 1f;
        [Tooltip("지금은 쓰지 않음 (R-328: 손목 너머 깃대가 한 덩어리로 움직여 날개 끝만 따로 휘지 않는다)")]
        [Range(0f, 2f)] public float fingerMove = 1f;
        [Tooltip("손목이 팔꿈치를 따라오는 빠르기 (1/s). 작을수록 늦게 따라와 채찍처럼 휜다")]
        [Range(1f, 60f)] public float wristFollow = 32f;
        [Tooltip("날개 끝이 손목을 따라오는 빠르기 (1/s). 작을수록 늦게 따라와 채찍처럼 휜다")]
        [Range(1f, 60f)] public float tipFollow = 26f;
        [Tooltip("몸 쪽 날개 막을 몸에 붙여 두는 범위 (날개 길이에 대한 비율). 0 = 붙이지 않음. 이 안쪽 막은 날갯짓해도 몸을 따라 가만히 있다")]
        [Range(0f, 0.6f)] public float rootAnchor = 0f;
        [Tooltip("씬 뷰에서 뼈대를 움직이는 정도로 칠한다: 파랑 = 고정, 주황 = 많이 움직임 (플레이 중 날 때, 씬 뷰 Gizmos를 켜야 보임)")]
        public bool showMotion = true;

        /// <summary>마디별 날갯짓 참여 (<see cref="BirdWing.FlapPose"/>에 넘김)</summary>
        public BirdWing.FlapMix Mix => new BirdWing.FlapMix(upperArmMove, forearmMove, handMove, fingerMove);

        [Header("미리보기")]
        [Tooltip("켜면 아래 값만큼 접어 보여 준다 (자세를 고칠 때). 편집 모드에서는 늘, 플레이 중에는 앉아 있을 때만. 날면 원래대로 편다")]
        public bool preview;
        [Range(0f, 1f)] public float previewFold = 1f;

        static WingFoldPose _loaded, _fallback;

        /// <summary>Resources/WingFoldPose (없으면 기본값으로 만든 것. 에셋이 나중에 생기면 그때부터 에셋을 쓴다)</summary>
        public static WingFoldPose Load()
        {
            if (_loaded) return _loaded;
            _loaded = Resources.Load<WingFoldPose>("WingFoldPose");
            if (_loaded) return _loaded;
            if (!_fallback)
            {
                _fallback = CreateInstance<WingFoldPose>();
                _fallback.name = "WingFoldPose (기본값)";
                _fallback.hideFlags = HideFlags.DontSave;
            }
            return _fallback;
        }

        /// <summary>모든 마디를 코드의 기본값(비둘기 자세)으로 되돌린다</summary>
        public void ResetToDefaults()
        {
            upperArm = new Segment(BirdWing.Elbow);
            forearm = new Segment(BirdWing.Wrist);
            primary = new Segment(BirdWing.LeadMid);
            primaryTip = new Segment(BirdWing.Tip);
            outerSpar = new Segment(BirdWing.OuterMid);
            outerSparTip = new Segment(BirdWing.OuterEnd);
            innerSpar = new Segment(BirdWing.InnerMid);
            innerSparTip = new Segment(BirdWing.InnerEnd);
            elbowSpar = new Segment(BirdWing.ElbowMid);
            elbowSparTip = new Segment(BirdWing.ElbowEnd);
        }

        /// <summary>날갯짓 참여 값만 기본값으로 (마디마다 1, 어깨가 다 맡음, 막은 붙이지 않음)</summary>
        public void ResetFlapMix()
        {
            shoulderShare = 1f;
            upperArmMove = forearmMove = handMove = fingerMove = 1f;
            wristFollow = 32f;
            tipFollow = 26f;
            rootAnchor = 0f;
        }

        public Segment For(int point)
        {
            switch (point)
            {
                case BirdWing.Elbow: return upperArm;
                case BirdWing.Wrist: return forearm;
                case BirdWing.LeadMid: return primary;
                case BirdWing.Tip: return primaryTip;
                case BirdWing.OuterMid: return outerSpar;
                case BirdWing.OuterEnd: return outerSparTip;
                case BirdWing.InnerMid: return innerSpar;
                case BirdWing.InnerEnd: return innerSparTip;
                case BirdWing.ElbowMid: return elbowSpar;
                default: return elbowSparTip;
            }
        }

        /// <summary>
        /// 편 자세의 마디(<paramref name="restSegment"/>, 막은 뒤 -z 쪽)를 접은 자세로 돌리는 회전 (부위 공간).
        /// 방향만 맞추지 않고 막을 비트는 것까지 정해, 접힌 막이 몸 옆에 판판하게 붙는다.
        /// </summary>
        public Quaternion Rotation(int point, int side, Vector3 restSegment)
        {
            if (BirdWing.IsPinned(point)) return Quaternion.identity; // 몸에 고정된 뿌리
            var seg = For(point);
            var dir = BirdWing.Mirror(seg.direction, side);
            var down = BirdWing.Mirror(seg.down, side);
            if (dir.sqrMagnitude < 1e-8f || restSegment.sqrMagnitude < 1e-8f) return Quaternion.identity;
            if (down.sqrMagnitude < 1e-8f || Vector3.Cross(dir, down).sqrMagnitude < 1e-8f) return Quaternion.FromToRotation(restSegment, dir);
            var restDown = Vector3.back;
            if (Vector3.Cross(restSegment, restDown).sqrMagnitude < 1e-8f) restDown = Vector3.down;
            var from = Quaternion.LookRotation(restSegment, restDown);
            var to = Quaternion.LookRotation(dir, down);
            return to * Quaternion.Inverse(from);
        }
    }
}
