using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Care
{
    /// <summary>
    /// 다친 드래곤에 상처와 드레싱을 표시한다. 살구날개 모델은 눈 거즈와 몸에 맞춘 붕대를 쓴다.
    /// 문구·아이콘 없이 "다쳤다"를 보여 주는 장치. 치료하면 사라진다.
    /// DragonLook이 있는 드래곤(둥지 / 비행)에 스스로 붙는다.
    /// </summary>
    public class DragonWounds : MonoBehaviour
    {
        [Tooltip("드래곤 모델 루트 (비우면 자식 'Model')")]
        public Transform model;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly Color Cut = new Color(0.62f, 0.06f, 0.06f);
        static readonly Color CutDark = new Color(0.36f, 0.04f, 0.05f);
        static readonly Color Bandage = new Color(0.95f, 0.92f, 0.84f);
        static readonly Color Plaster = new Color(0.93f, 0.76f, 0.58f);

        readonly List<GameObject> _parts = new List<GameObject>();
        Material _mat;
        GameObject _coveredEye;
        bool _built;
        bool _shown;

        /// <summary>지금 상처가 보이는지</summary>
        public bool IsShown => _shown;
        /// <summary>붙어 있는 상처·붕대 조각 수</summary>
        public int PartCount => _parts.Count;

        void Start()
        {
            if (!model) model = transform.Find("Model");
            if (!model) model = transform;
        }

        void Update()
        {
            bool injured = DragonCare.IsLoaded && DragonCare.State.injured;
            if (injured == _shown) return;
            _shown = injured;
            if (injured && !_built) Build();
            foreach (var p in _parts)
                if (p) p.SetActive(injured);
            if (_coveredEye) _coveredEye.SetActive(!injured);
        }

        // ───────── 만들기 ─────────

        void Build()
        {
            _built = true;
            if (model.Find("Body/Body_skin") && BuildApricotDressings()) return;
            var any = model.GetComponentInChildren<Renderer>(true);
            _mat = any && any.sharedMaterial ? new Material(any.sharedMaterial) { name = "DragonWound" } : null;

            // 몸통(앞뒤로 긴 통: 좌우 반지름 0.45, 위아래 0.6, 앞뒤 ±0.9): 등과 옆구리에 긁힌 상처
            // 비행 중에는 카메라가 위·뒤에서 보므로 등 쪽에 많이 둔다
            Slashes(model, new Vector3(0.14f, 0.58f, 0.3f), Vector3.up, 30f, 1.1f);
            Slashes(model, new Vector3(-0.14f, 0.58f, -0.4f), Vector3.up, -25f, 1.2f);
            Slashes(model, new Vector3(-0.46f, 0.05f, 0.25f), Vector3.left, 25f);
            Slashes(model, new Vector3(0.46f, 0f, -0.35f), Vector3.right, -30f);
            Slashes(model, new Vector3(0.44f, 0.15f, 0.5f), Vector3.right, 40f, 0.7f);

            // 반창고(X자): 등 왼쪽, 머리 위
            Cross(model, new Vector3(-0.2f, 0.55f, 0.05f), Vector3.up, 0.3f);
            Cross(model, new Vector3(0.08f, 0.86f, 1.42f), Vector3.up, 0.22f);

            // 붕대: 목, 몸통 (몸을 한 바퀴)
            Wrap(model, new Vector3(0f, 0.35f, 1.0f), new Vector3(60f, 0f, 0f), 0.52f, 0.1f);
            Wrap(model, new Vector3(0f, 0f, -0.05f), new Vector3(90f, 0f, 0f), new Vector2(0.97f, 1.27f), 0.16f);

            // 꼬리 붕대 (꼬리와 같이 흔들리게)
            var tail = model.Find("TailPivot");
            if (tail) Wrap(tail, new Vector3(0f, 0f, -0.9f), new Vector3(90f, 0f, 0f), 0.42f, 0.1f);

            // 날개: 막에 긁힌 자국과 찢긴 자리, 팔에 붕대 (날개와 같이 퍼덕이게)
            for (int side = -1; side <= 1; side += 2)
            {
                var wing = model.Find(side < 0 ? "WingL" : "WingR");
                if (!wing) continue;
                Slashes(wing, new Vector3(1.25f * side, 0.03f, -0.45f), Vector3.up, 35f * side, 1.2f);
                Slashes(wing, new Vector3(0.65f * side, -0.03f, -0.6f), Vector3.down, -20f * side);
                // 찢긴 자리: 막 가장자리의 어두운 틈
                Piece(wing, PrimitiveType.Cube, "Tear", new Vector3(1.6f * side, 0f, -0.88f), new Vector3(0f, 20f * side, 0f),
                    new Vector3(0.14f, 0.07f, 0.3f), CutDark);
                Piece(wing, PrimitiveType.Cube, "ArmBandage", new Vector3(0.75f * side, 0f, 0.1f), Vector3.zero,
                    new Vector3(0.26f, 0.17f, 0.27f), Bandage);
            }
        }

        bool BuildApricotDressings()
        {
            var asset = Resources.Load<GameObject>("ApricotDressings");
            // 둥지에서는 쓰다듬기용 피벗이 머리와 눈을 함께 움직인다.
            var headParent = model.Find("HeadPivot") ?? model;
            var head = headParent.Find("Head");
            var eye = headParent.Find("EyeR");
            var body = model.Find("Body");
            var tail = model.Find("TailPivot/Tail");
            var arm = model.Find("WingR/Arm");
            if (!asset || !head || !eye || !body || !tail || !arm) return false;

            AttachDressing(asset.transform, head);
            AttachDressing(asset.transform, body);
            AttachDressing(asset.transform, tail);
            AttachDressing(asset.transform, arm);
            if (eye.gameObject.activeSelf) _coveredEye = eye.gameObject;
            return true;
        }

        void AttachDressing(Transform source, Transform target)
        {
            var dressing = Instantiate(source.Find(target.name).gameObject, target, false);
            dressing.name = "Wound_Dressing";
            _parts.Add(dressing);
        }

        /// <summary>세 줄 긁힌 상처. normal = 몸 바깥쪽, tilt = 줄의 기울기(deg)</summary>
        void Slashes(Transform parent, Vector3 pos, Vector3 normal, float tilt, float size = 1f)
        {
            var rot = Quaternion.LookRotation(normal, Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up)
                      * Quaternion.Euler(0f, 0f, tilt);
            for (int i = -1; i <= 1; i++)
            {
                // 가운데 줄이 가장 길다
                float len = (i == 0 ? 0.36f : 0.27f) * size;
                var p = pos + rot * new Vector3(i * 0.085f * size, i * 0.03f * size, 0.005f);
                var go = Piece(parent, PrimitiveType.Cube, "Cut", p, Vector3.zero, new Vector3(0.035f * size, len, 0.03f), i == 0 ? Cut : CutDark);
                go.transform.localRotation = rot;
            }
        }

        /// <summary>X자 반창고</summary>
        void Cross(Transform parent, Vector3 pos, Vector3 normal, float size)
        {
            var rot = Quaternion.LookRotation(normal, Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up);
            for (int i = -1; i <= 1; i += 2)
            {
                var go = Piece(parent, PrimitiveType.Cube, "Plaster", pos + rot * new Vector3(0f, 0f, 0.01f), Vector3.zero,
                    new Vector3(size * 0.28f, size, 0.03f), Plaster);
                go.transform.localRotation = rot * Quaternion.Euler(0f, 0f, 45f * i);
            }
        }

        /// <summary>둥근 붕대 한 바퀴 (납작한 원기둥)</summary>
        void Wrap(Transform parent, Vector3 pos, Vector3 euler, float diameter, float width)
            => Wrap(parent, pos, euler, new Vector2(diameter, diameter), width);

        void Wrap(Transform parent, Vector3 pos, Vector3 euler, Vector2 diameter, float width)
            => Piece(parent, PrimitiveType.Cylinder, "Bandage", pos, euler, new Vector3(diameter.x, width * 0.5f, diameter.y), Bandage);

        GameObject Piece(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 euler, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = "Wound_" + name;
            DestroyImmediate(go.GetComponent<Collider>()); // 드래곤 충돌은 SphereCast로만
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (_mat) r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var b = new MaterialPropertyBlock();
            b.SetColor(BaseColorId, color);
            b.SetColor(ColorId, color);
            r.SetPropertyBlock(b);
            _parts.Add(go);
            return go;
        }

        void OnDestroy()
        {
            if (_mat) Destroy(_mat);
        }
    }
}
