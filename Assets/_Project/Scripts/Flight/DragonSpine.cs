using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>몸통 휘기 계산 (순수 계산이라 테스트할 수 있다)</summary>
    public static class SpineMath
    {
        public const int Bones = 4; // 0 = 엉덩이 끝, 1 = 엉덩이, 2 = 가슴, 3 = 가슴 앞 끝
        public const float BendLimit = 26f;

        /// <summary>
        /// 몸통이 휘는 각도 (x = 위아래, + = 치고 오르는 쪽으로 활처럼, y = 좌우, + = 오른쪽으로 휨).
        /// 선회하면 선회 중심 쪽으로 C자, 위로 세게 밀리면(날갯짓) 앞뒤 끝이 관성으로 처진다
        /// </summary>
        public static Vector2 Bend(Vector3 localAngular, Vector3 localAccel, float gain)
        {
            float yaw = localAngular.y * gain;
            float pitch = -localAngular.x * gain - Mathf.Clamp(localAccel.y * 0.6f, -10f, 10f);
            return new Vector2(Mathf.Clamp(pitch, -BendLimit, BendLimit), Mathf.Clamp(yaw, -BendLimit, BendLimit));
        }

        /// <summary>앞쪽 뼈 하나의 회전 (휨의 절반씩 두 마디): 앞이 도는 쪽을 향한다</summary>
        public static Quaternion Front(Vector2 bend) => Quaternion.Euler(-bend.x * 0.5f, bend.y * 0.5f, 0f);

        /// <summary>뒤쪽 뼈 하나의 회전: 엉덩이 끝도 같은 쪽(선회 중심)으로 휜다</summary>
        public static Quaternion Rear(Vector2 bend) => Quaternion.Euler(bend.x * 0.5f, -bend.y * 0.5f, 0f);

        /// <summary>몸통 앞뒤 자리 z의 뼈 가중치. 뼈 j의 가운데는 minZ + (j + 0.5)·길이/4, 이웃한 두 뼈를 부드럽게 섞는다</summary>
        public static void Weights(float z, float minZ, float maxZ, out int i0, out float w0, out int i1, out float w1)
        {
            float seg = Mathf.Max(1e-4f, (maxZ - minZ) / Bones);
            float s = z - minZ - seg * 0.5f;
            if (s <= 0f) { i0 = i1 = 0; w0 = 1f; w1 = 0f; return; }
            SoftSkin.Weights(s, seg * Bones, Bones, out i0, out w0, out i1, out w1);
        }
    }

    /// <summary>
    /// 몸통 뼈: 몸통(Body) 메시를 앞뒤로 네 마디로 나눠 휘는 복제본(SkinnedMeshRenderer)을 만들고, 가운데에서 앞뒤로 휜다.
    /// 목·머리·날개·앞발은 앞쪽 마디를, 뒷발·꼬리는 뒤쪽 마디를 따라간다 → 선회하면 머리부터 꼬리까지 한 줄로 휜 C자.
    /// 원래 메시는 그리지 않고(forceRenderingOff) 색·켜짐만 복제본에 옮긴다 (DragonLook 칠하기, 성장 단계 모델이 그대로 동작).
    /// 붙은 부위는 위치를 더하고 빼기만 한다 (발·고개 연출, DragonStageSkin과 꼬이지 않게):
    /// Update에서 지난번 것을 빼고, 발·고개가 자세를 잡은 뒤 LateUpdate에서 다시 더한다
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class DragonSpine : MonoBehaviour
    {
        static readonly string[] FrontParts = { "Neck", "Head", "EyeL", "EyeR", "HornL", "HornR", "ClawL", "ClawR", "WingL", "WingR" };
        static readonly string[] RearParts = { "HindClawL", "HindClawR", "TailPivot" };
        const float CheckInterval = 0.5f;

        public DragonFlightController controller;
        public DragonPosture posture;
        public DragonVisual visual;
        [Tooltip("선회 빠르기(deg/s)당 몸통이 휘는 각도")]
        public float gain = 0.35f;
        [Tooltip("헤엄칠 때 몸통을 물결치는 폭 (deg)")]
        public float swimWag = 14f;

        sealed class Source { public MeshRenderer src; public SkinnedMeshRenderer dst; public Mesh mesh; }
        sealed class Attached { public Transform t; public bool front; public Vector3 applied; public Quaternion turned = Quaternion.identity; }

        Transform _model, _body, _root;
        readonly Transform[] _bones = new Transform[SpineMath.Bones];
        readonly Matrix4x4[] _restInv = new Matrix4x4[SpineMath.Bones]; // 몸통 공간에서 뼈의 원래 자리 (역행렬)
        readonly List<Source> _sources = new();
        readonly List<Attached> _attached = new();
        readonly List<MeshRenderer> _scratch = new();
        MaterialPropertyBlock _block;
        int _signature;
        float _minZ, _maxZ, _nextCheck;
        float _pitch, _pitchV, _yaw, _yawV;

        Vector2 _hipBend;
        float _twist;

        /// <summary>지금 몸통이 휜 각도 (x = 위아래, y = 좌우)</summary>
        public Vector2 Bend => new Vector2(_pitch, _yaw);
        public bool Active => _bones[0];
        public Transform BoneAt(int i) => _bones[i];
        internal Matrix4x4 RestInverse(int i) => _restInv[i];
        internal void ChestWeights(float z, out int a, out float wa, out int b, out float wb)
            => SpineMath.Weights(z, _minZ, _maxZ, out a, out wa, out b, out wb);

        void Awake()
        {
            if (!controller) controller = GetComponent<DragonFlightController>();
            if (!posture) posture = GetComponent<DragonPosture>();
            if (!visual) visual = GetComponent<DragonVisual>();
            _model = transform.Find("Model");
            _block = new MaterialPropertyBlock();
        }

        void OnDisable()
        {
            Undo();
            Clear();
        }

        void OnDestroy() => Clear();

        // 지난 프레임에 더한 것을 뺀다: 이 뒤로 발·고개가 자기 자세를 잡는다
        void Update() => Undo();

        void Undo()
        {
            foreach (var a in _attached)
            {
                if (!a.t) continue;
                a.t.localPosition -= a.applied;
                a.t.localRotation = Quaternion.Inverse(a.turned) * a.t.localRotation;
                a.applied = Vector3.zero;
                a.turned = Quaternion.identity;
            }
        }

        void LateUpdate()
        {
            if (!_model || !controller) return;
            float dt = Time.deltaTime;
            if (Time.time >= _nextCheck)
            {
                _nextCheck = Time.time + CheckInterval;
                if (!_body) _body = _model.Find("Body");
                if (_body)
                {
                    int sig = Signature();
                    if (sig != _signature) Rebuild(sig);
                    FindAttached();
                }
            }
            if (!Active) return;

            // 휘는 정도: 선회·급상승 (고개 자세와 같은 몸 회전 빠르기·가속을 쓴다) + 헤엄칠 때 물결
            bool flying = controller.IsFlying && controller.Model != null;
            var target = Vector2.zero;
            if (flying && posture)
            {
                target = SpineMath.Bend(posture.Angular, posture.Accel, gain);
                // Bank turns continue when the roll rate has already settled.
                float bankTurn = FlightModel.TurnFactor(controller.Model.Bank, controller.Model.Params.maxBank);
                target.y = Mathf.Clamp(target.y + 8f * bankTurn, -SpineMath.BendLimit, SpineMath.BendLimit);
            }
            if (flying && visual && visual.SwimWeight > 0f)
                target.y += Mathf.Sin(visual.SwimPhase - 0.6f) * swimWag * visual.SwimWeight * (1f + 0.6f * visual.Kick);
            PostureMath.Spring(ref _pitch, ref _pitchV, target.x, 10f, 0.82f, dt);
            PostureMath.Spring(ref _yaw, ref _yawV, target.y, 10f, 0.82f, dt);

            var bend = new Vector2(_pitch, _yaw);
            var front = SpineMath.Front(bend);
            // The pelvis follows the rib cage; opposite ends also roll out of phase.
            _hipBend = Vector2.Lerp(_hipBend, bend, 1f - Mathf.Exp(-7f * dt));
            float rollRate = flying && posture ? posture.Angular.z : 0f;
            _twist = Mathf.Lerp(_twist, Mathf.Clamp(rollRate * .10f, -12f, 12f), 1f - Mathf.Exp(-8f * dt));
            var rear = SpineMath.Rear(_hipBend);
            front *= Quaternion.AngleAxis(.45f * _twist, Vector3.forward);
            rear *= Quaternion.AngleAxis(-.55f * _twist, Vector3.forward);
            _bones[2].localRotation = front;
            _bones[3].localRotation = front;
            _bones[1].localRotation = rear;
            _bones[0].localRotation = rear;

            foreach (var s in _sources) Mirror(s);
            Carry();
        }

        /// <summary>붙은 부위를 그 자리의 몸통 마디와 같이 옮기고 돌린다</summary>
        void Carry()
        {
            var bodyLocal = Matrix4x4.TRS(_body.localPosition, _body.localRotation, _body.localScale);
            var toBody = bodyLocal.inverse;
            var toBodyFromWorld = _body.worldToLocalMatrix;
            foreach (var a in _attached)
            {
                if (!a.t) continue;
                var pModel = a.t.localPosition;
                var p = toBody.MultiplyPoint3x4(pModel);
                // 앞쪽 부위는 가슴 마디, 뒤쪽 부위는 엉덩이 마디만 따른다 (가운데에서 양쪽을 섞으면 반쯤 돌아 버린다)
                SpineMath.Weights(p.z, _minZ, _maxZ, out int i0, out float w0, out int i1, out float w1);
                int k = a.front ? Mathf.Max(2, w1 > w0 ? i1 : i0) : Mathf.Min(1, w1 > w0 ? i1 : i0);
                var m = toBodyFromWorld * _bones[k].localToWorldMatrix * _restInv[k];
                var moved = bodyLocal.MultiplyPoint3x4(m.MultiplyPoint3x4(p));
                var turned = _body.localRotation * m.rotation * Quaternion.Inverse(_body.localRotation);
                a.applied = moved - pModel;
                a.turned = turned;
                a.t.localPosition = moved;
                a.t.localRotation = turned * a.t.localRotation;
            }
        }

        void FindAttached()
        {
            _attached.RemoveAll(a => !a.t);
            void Add(string name, bool front)
            {
                var t = _model.Find(name);
                if (!t || _attached.Exists(a => a.t == t)) return;
                _attached.Add(new Attached { t = t, front = front });
            }
            foreach (var n in FrontParts) Add(n, true);
            foreach (var n in RearParts) Add(n, false);
        }

        void Mirror(Source s)
        {
            if (!s.src || !s.dst) return;
            bool visible = s.src.enabled && s.src.gameObject.activeInHierarchy;
            if (s.dst.enabled != visible) s.dst.enabled = visible;
            if (!visible) return;
            if (s.dst.sharedMaterial != s.src.sharedMaterial) s.dst.sharedMaterials = s.src.sharedMaterials;
            s.src.GetPropertyBlock(_block);
            s.dst.SetPropertyBlock(_block);
            s.dst.shadowCastingMode = s.src.shadowCastingMode;
        }

        // ───────── 만들기 ─────────

        /// <summary>뼈를 붙일 몸통 메시 (드래곤 머티리얼, 켜져 있고 읽을 수 있는 것. 상처·갑옷 조각은 빼고)</summary>
        void Candidates(List<MeshRenderer> list)
        {
            list.Clear();
            foreach (var r in _body.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.name.EndsWith("_Spine", System.StringComparison.Ordinal)) continue;
                bool skip = false;
                for (var t = r.transform; t && t != _body; t = t.parent)
                    if (t.name.StartsWith("Wound_", System.StringComparison.Ordinal) || t.name.StartsWith("Armor", System.StringComparison.Ordinal)
                        || t.name.StartsWith("SpineBone", System.StringComparison.Ordinal)) skip = true;
                if (skip) continue;
                var mat = r.sharedMaterial;
                string name = mat ? mat.name : "";
                if (!name.StartsWith("M_Dragon", System.StringComparison.Ordinal) && !name.StartsWith("Apricot_", System.StringComparison.Ordinal)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                list.Add(r);
            }
        }

        int Signature()
        {
            Candidates(_scratch);
            int sig = 17;
            foreach (var r in _scratch) sig += r.GetInstanceID() * 31 + r.GetComponent<MeshFilter>().sharedMesh.GetInstanceID();
            return _scratch.Count == 0 ? 0 : sig;
        }

        void Clear()
        {
            foreach (var s in _sources)
            {
                if (s.src) s.src.forceRenderingOff = false;
                if (s.dst) Destroy(s.dst.gameObject);
                if (s.mesh) Destroy(s.mesh);
            }
            _sources.Clear();
            if (_root) Destroy(_root.gameObject);
            _root = null;
            for (int i = 0; i < _bones.Length; i++) _bones[i] = null;
            _signature = 0;
        }

        void Rebuild(int signature)
        {
            Undo();
            Clear();
            _signature = signature;
            Candidates(_scratch);
            if (_scratch.Count == 0) return;
            var renderers = new List<MeshRenderer>(_scratch);

            // 몸통 공간에서 앞뒤 길이와 가운데 높이를 잰다
            float minZ = float.MaxValue, maxZ = float.MinValue, sumY = 0f;
            int count = 0;
            foreach (var r in renderers)
            {
                var m = _body.worldToLocalMatrix * r.transform.localToWorldMatrix;
                foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    minZ = Mathf.Min(minZ, p.z);
                    maxZ = Mathf.Max(maxZ, p.z);
                    sumY += p.y;
                    count++;
                }
            }
            if (count == 0 || maxZ - minZ < 0.05f) return;
            _minZ = minZ;
            _maxZ = maxZ;
            float seg = (maxZ - minZ) / SpineMath.Bones;
            float mid = (minZ + maxZ) * 0.5f, y = sumY / count;

            // 뼈: 가운데(뿌리)에서 앞으로 가슴 → 가슴 앞 끝, 뒤로 엉덩이 → 엉덩이 끝
            _root = new GameObject("SpineBone_Root").transform;
            _root.SetParent(_body, false);
            _root.localPosition = new Vector3(0f, y, mid);
            Transform Bone(string name, Transform parent, float dz)
            {
                var b = new GameObject(name).transform;
                b.SetParent(parent, false);
                b.localPosition = new Vector3(0f, 0f, dz);
                return b;
            }
            _bones[2] = Bone("SpineBone_Chest", _root, 0f);
            _bones[3] = Bone("SpineBone_ChestTip", _bones[2], seg);
            _bones[1] = Bone("SpineBone_Hip", _root, 0f);
            _bones[0] = Bone("SpineBone_HipTip", _bones[1], -seg);
            for (int i = 0; i < SpineMath.Bones; i++)
                _restInv[i] = (_body.worldToLocalMatrix * _bones[i].localToWorldMatrix).inverse;

            foreach (var r in renderers) _sources.Add(MakeSkinned(r));
        }

        Source MakeSkinned(MeshRenderer r)
        {
            var src = r.GetComponent<MeshFilter>().sharedMesh;
            var toBody = _body.worldToLocalMatrix * r.transform.localToWorldMatrix;
            var pos = new List<Vector3>(src.vertices);
            var nrm = new List<Vector3>(src.normals);
            var uv = new List<Vector2>(src.uv);
            var tris = new List<int>(src.triangles);
            // 메시 공간에서 본 몸통 앞뒤 방향 (dot = 몸통 공간 길이)
            var axis = new Vector3(toBody.m20, toBody.m21, toBody.m22);
            SoftSkin.Subdivide(pos, nrm, uv, tris, axis, (_maxZ - _minZ) / 10f);

            var weights = new BoneWeight[pos.Count];
            for (int i = 0; i < pos.Count; i++)
            {
                SpineMath.Weights(toBody.MultiplyPoint3x4(pos[i]).z, _minZ, _maxZ, out int i0, out float w0, out int i1, out float w1);
                weights[i] = new BoneWeight { boneIndex0 = i0, weight0 = w0, boneIndex1 = i1, weight1 = w1 };
            }
            var bind = new Matrix4x4[SpineMath.Bones];
            for (int k = 0; k < SpineMath.Bones; k++) bind[k] = _bones[k].worldToLocalMatrix * r.transform.localToWorldMatrix;

            var mesh = new Mesh { name = src.name + "_Spine" };
            if (pos.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(pos);
            if (nrm.Count == pos.Count) mesh.SetNormals(nrm);
            if (uv.Count == pos.Count) mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            if (nrm.Count != pos.Count) mesh.RecalculateNormals();
            mesh.boneWeights = weights;
            mesh.bindposes = bind;
            mesh.RecalculateBounds();

            var go = new GameObject(r.name + "_Spine");
            go.transform.SetParent(_body, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.quality = SkinQuality.Bone2;
            smr.sharedMesh = mesh;
            smr.bones = (Transform[])_bones.Clone();
            smr.rootBone = _root;
            smr.sharedMaterials = r.sharedMaterials;
            smr.shadowCastingMode = r.shadowCastingMode;
            smr.receiveShadows = r.receiveShadows;
            smr.updateWhenOffscreen = false;
            float reach = (_maxZ - _minZ) * 0.9f + 0.5f;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * reach * 2f);
            r.forceRenderingOff = true;
            return new Source { src = r, dst = smr, mesh = mesh };
        }
    }
}
