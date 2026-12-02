using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 꼬리와 날개를 부드럽게 휘게 한다. 드래곤 모델(Model) 아래 <c>TailPivot</c>·<c>WingL</c>·<c>WingR</c>마다:
    /// 1. 그 아래 몸 메시를 잘게 나누고 뼈에 가중치로 붙인 복제본(SkinnedMeshRenderer)을 만든다.
    ///    원래 메시는 그리지 않고(forceRenderingOff) 색·켜짐만 복제본에 그대로 옮긴다 (DragonLook 칠하기, 단계별 모델이 그대로 동작).
    ///    - 꼬리: 뿌리에서 끝까지 한 줄로 배치한 뼈 (길이 방향으로 이웃한 두 뼈를 섞음)
    ///    - 날개: 새 날개를 본뜬 뼈대 (<see cref="BirdWing"/>: 어깨 → 팔꿈치 → 손목에서 세 갈래). 가까운 마디들을 거리로 섞는다
    /// 2. 뼈는 <see cref="SpringTree"/>로 몸을 한 박자 늦게 따라온다. 뿌리를 돌리는 기존 연출(날갯짓, 꼬리 흔들기)이
    ///    끝으로 갈수록 물결처럼 번진다. 빠르게 날수록 곧게 펴진다.
    /// 3. 앉아 있을 때(<see cref="wingFold"/> = 1) 날개를 새처럼 Z자로 접는다 (위팔 뒤로, 아래팔 앞으로, 깃 세 갈래는 오므려 뒤로).
    /// 단계가 바뀌어 메시가 바뀌면 다시 만든다. 상처 조각(Wound_*)은 가까운 뼈로 옮겨 같이 휜다.
    /// 아트 파일과 임포터는 건드리지 않는다 (어떤 모델이든 실행 중에 뼈를 붙인다).
    /// 편집 모드에서는 <see cref="WingFoldPose.preview"/>를 켰을 때만 동작한다 (만든 것은 씬에 저장되지 않음, WingFoldPreview가 붙였다 뗀다).
    /// </summary>
    [ExecuteAlways]
    public class DragonSoftBody : MonoBehaviour
    {
        [Tooltip("날개를 접을 정도 (0 = 폄, 1 = 앉아서 등에 붙임). DragonVisual이 정한다")]
        [Range(0f, 1f)] public float wingFold;
        [Tooltip("접고 펴는 빠르기 (1/s)")]
        public float foldSpeed = 2.2f;
        [Tooltip("꼬리 뼈 수. 많을수록 부드럽게 휜다 (메시도 그만큼 잘게 나눈다)")]
        public int tailBones = 12;
        /// <summary>꼬리 물결이 뿌리에서 끝까지 가는 동안 밀리는 박자 (rad): 클수록 S자</summary>
        // Let the tip follow the base within a quarter cycle, forming a single broad arc.
        public const float TailWaveLength = 0.95f;
        [Tooltip("꼬리를 활처럼 휘는 각도 (x = 위아래, y = 좌우, 끝 마디 기준 deg). 마디마다 조금씩 나눠 꺾는다. DragonVisual이 정한다")]
        public Vector2 tailCurl;
        internal float restingTail;
        [Tooltip("꼬리 물결: 뿌리에서 끝으로 흘러가는 흔들림의 박자 (rad). DragonVisual이 정한다")]
        public float tailSwayPhase;
        [Tooltip("꼬리 물결 폭 (x = 위아래, y = 좌우, 끝 마디 기준 deg)")]
        public Vector2 tailSway;
        [Tooltip("꼬리가 흘러갈 방향 (월드, 길이 = 0~1 세기): 바람(진행 반대쪽)과 중력. DragonVisual이 정한다")]
        public Vector3 tailTrail;
        [Tooltip("날개 뿌리가 도는 빠르기 (도/초, + = 올라감). DragonVisual이 정한다 → 날개를 휘게 함")]
        public float flapVelocity;
        [Tooltip("접은 자세. 비워 두면 Resources/WingFoldPose")]
        public WingFoldPose foldPose;

        const float CheckInterval = 0.25f;
        const float TeleportDistance = 6f;

        class Source
        {
            public Renderer src;
            public SkinnedMeshRenderer dst;
            public Mesh mesh;
        }

        class Adopted
        {
            public Transform obj, parent;
            public Vector3 pos, scale;
            public Quaternion rot;
        }

        class Chain
        {
            public string path;
            public Vector3 axis; // 뿌리에서 끝 쪽 (꼬리 -z, 왼날개 -x, 오른날개 +x)
            public int side;     // 날개: -1 왼쪽, +1 오른쪽, 꼬리: 0
            public Transform part;
            public int[] parent;          // 점마다 부모 (점 i로 들어가는 마디 = 뼈 i-1)
            public Vector3[] restLocal;   // 점 자리 (부위 공간, 편 자세)
            public Quaternion[] foldFull; // 마디마다 다 접었을 때의 회전 (부위 공간)
            public Transform[] bones;     // 점 i로 들어가는 마디의 뼈 (0번은 없음)
            public Vector2[] segFrom, segTo; // 날개 가중치용: 마디를 위에서 본 선분 (바깥 거리, z)
            public float length, soft, fold;
            public Quaternion[] segRot; // 이번 프레임 마디마다의 회전 (접기 + 날갯짓 휘기, 부위 공간)
            public Vector2[] curl;
            public SpringTree sim;
            public Vector3[] rest;
            public readonly List<Source> sources = new List<Source>();
            public readonly List<Adopted> adopted = new List<Adopted>();
            public int signature;
            public bool Active => sim != null;
            public bool IsWing => side != 0;
            public int BoneCount => parent.Length - 1;
        }

        readonly List<Chain> _chains = new List<Chain>();
        readonly List<MeshRenderer> _scratch = new List<MeshRenderer>();
        MaterialPropertyBlock _block;
        float _fold, _nextCheck, _bend, _wristBend, _tipBend, _flex;
        Vector3 _lastPos;
        bool _hasLast;

        /// <summary>지금 접힌 정도 (0~1, 부드럽게 따라감)</summary>
        public float Fold => _fold;
        public bool HasWings
        {
            get
            {
                foreach (var c in _chains)
                    if (c.IsWing && c.Active) return true;
                return false;
            }
        }
        /// <summary>뼈가 붙은 부위 수 (확인용)</summary>
        public int ActiveChains
        {
            get
            {
                int n = 0;
                foreach (var c in _chains) if (c.Active) n++;
                return n;
            }
        }

        /// <summary>부위의 뼈 (확인용). 없으면 null</summary>
        public Transform[] BonesOf(string path)
        {
            foreach (var c in _chains)
                if (c.path == path && c.Active) return c.bones;
            return null;
        }

        void Awake() => Setup();
        void OnEnable() => Setup();

        void Setup()
        {
            if (_chains.Count > 0) return;
            _block = new MaterialPropertyBlock();
            _chains.Add(new Chain { path = "TailPivot", axis = Vector3.back, side = 0 });
            _chains.Add(new Chain { path = "WingL", axis = Vector3.left, side = -1 });
            _chains.Add(new Chain { path = "WingR", axis = Vector3.right, side = 1 });
            _fold = wingFold;
        }

        void OnDestroy()
        {
            foreach (var c in _chains) Clear(c);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            bool editing = !Application.isPlaying;
            if (editing)
            {
                // 편집 모드: 미리보기를 켰을 때만 뼈를 붙여 접은 자세를 보여 준다 (흔들림 없이 바로)
                var pose = foldPose ? foldPose : WingFoldPose.Load();
                if (!pose.preview)
                {
                    if (ActiveChains > 0) foreach (var c in _chains) Clear(c);
                    return;
                }
                _hasLast = false;
            }
            float now = Time.realtimeSinceStartup;
            if (now >= _nextCheck || editing)
            {
                _nextCheck = now + CheckInterval;
                foreach (var c in _chains)
                {
                    if (!c.part) c.part = transform.Find(c.path);
                    if (!c.part) continue;
                    int sig = Signature(c);
                    if (sig != c.signature) Rebuild(c, sig);
                    if (c.Active && !editing) AdoptWounds(c);
                }
            }

            // 처음 나타날 때는 접고 펴는 연출 없이 바로 그 자세로
            _fold = _hasLast ? Mathf.MoveTowards(_fold, Mathf.Clamp01(wingFold), foldSpeed * dt) : Mathf.Clamp01(wingFold);

            var pos = transform.position;
            bool teleported = !_hasLast || (pos - _lastPos).sqrMagnitude > TeleportDistance * TeleportDistance;
            float speed = _hasLast && dt > 0f ? (pos - _lastPos).magnitude / dt : 0f;
            _lastPos = pos;
            _hasLast = true;
            // 빠르게 날수록 바람에 꼬리·날개 끝이 곧게 펴진다
            float stiff = 1f + Mathf.Clamp(speed / 25f, 0f, 2f);
            // 날개는 바람에 너무 뻣뻣해지면 휘는 게 안 보이므로 조금만
            float wingStiff = 1f + Mathf.Clamp(speed / 50f, 0f, 0.5f);

            // 날갯짓 휘기: 뿌리가 도는 빠르기만큼 끝이 늦게 따라오며 휜다
            {
                var pose = foldPose ? foldPose : WingFoldPose.Load();
                float v = editing ? 0f : flapVelocity;
                float k = 1f - Mathf.Exp(-pose.flapBendFollow * Mathf.Max(dt, 0f));
                _bend = Mathf.Lerp(_bend, BirdWing.FlapBend(v, pose.flapBendSpeed, pose.flapBend), k);
                // 팔꿈치 → 손목 → 날개 끝으로 한 박자씩 늦게 전해진다 (뿌리에서 끝으로 흐르는 물결)
                _wristBend = Mathf.Lerp(_wristBend, _bend, 1f - Mathf.Exp(-32f * Mathf.Max(dt, 0f)));
                _tipBend = Mathf.Lerp(_tipBend, _wristBend, 1f - Mathf.Exp(-26f * Mathf.Max(dt, 0f)));
                _flex = Mathf.Lerp(_flex, BirdWing.UpstrokeFlex(v, pose.flapBendSpeed, pose.upstrokeFlex), k);
            }

            foreach (var c in _chains)
            {
                if (!c.Active || !c.part) continue;
                ComputeRest(c, dt, teleported);
                if (teleported) c.sim.Snap(c.rest);
                else c.sim.Step(c.rest, dt, c.IsWing ? wingStiff : stiff);
                ApplyBones(c);
                Mirror(c);
            }
        }

        // ───────── 자세 ─────────

        void ComputeRest(Chain c, float dt, bool snap)
        {
            float f = 0f;
            if (c.IsWing)
            {
                // 접은 자세는 에셋에서 매번 읽는다 (플레이 중에 인스펙터에서 고치면 바로 반영)
                var pose = foldPose ? foldPose : WingFoldPose.Load();
                // 미리보기: 편집 모드에서는 늘, 플레이 중에는 앉아 있을 때만 (날면 원래대로 편다)
                bool previewing = pose.preview && (!Application.isPlaying || wingFold >= 0.5f);
                f = Mathf.SmoothStep(0f, 1f, !previewing ? _fold : Application.isPlaying ? Mathf.Min(pose.previewFold, _fold) : pose.previewFold);
                for (int i = 1; i < c.parent.Length; i++)
                    c.foldFull[i] = pose.Rotation(i, c.side, c.restLocal[i] - c.restLocal[c.parent[i]]);
            }
            c.fold = f;
            if (c.segRot == null || c.segRot.Length != c.parent.Length) c.segRot = new Quaternion[c.parent.Length];
            float wf = c.IsWing ? f : 0f;
            c.rest[0] = c.part.TransformPoint(c.restLocal[0]);
            for (int i = 1; i < c.parent.Length; i++)
            {
                int p = c.parent[i];
                var q = wf > 0f ? Quaternion.Slerp(Quaternion.identity, c.foldFull[i], wf) : Quaternion.identity;
                // 날갯짓: 관절마다 꺾여 이어진다. 끝 쪽 관절일수록 늦게 따라와 활처럼 휘고,
                // 올릴 때는 팔꿈치·손목을 접어 날개 폭을 줄였다가 내려칠 때 활짝 편다
                if (c.IsWing && f < .99f)
                {
                    var flap = BirdWing.FlapPose(i, c.side, _bend, _wristBend, _tipBend, _flex);
                    q = Quaternion.Slerp(flap, Quaternion.identity, f) * q;
                }
                // 꼬리 휘기: 뿌리에서 끝으로 갈수록 조금씩 더 꺾어 매끄러운 활 모양 (뿌리 한 곳에서 꺾이지 않게)
                float tt = 0f;
                if (!c.IsWing)
                {
                    // 첫 마디(뿌리)는 몸에 붙은 채 곧게, 그 뒤로 갈수록 더 꺾는다
                    tt = (i - 1) / (float)Mathf.Max(1, c.parent.Length - 2);
                    // 고양이 꼬리처럼: 뿌리에서 끝으로 흘러가는 물결 (끝으로 갈수록 크게)
                    // A reversal reaches the thin tip later than the heavier base.
                    float follow = snap ? 1f : 1f - Mathf.Exp(-dt / Mathf.Lerp(.045f, .30f, tt));
                    c.curl[i] = Vector2.Lerp(c.curl[i], tailCurl, follow);
                    float weight = Mathf.SmoothStep(0f, 1f, tt);
                    float yaw = weight * (c.curl[i].y + tailSway.y * Mathf.Sin(tailSwayPhase - TailWaveLength * tt));
                    float pitch = weight * (c.curl[i].x + tailSway.x * Mathf.Sin(tailSwayPhase * 0.7f - TailWaveLength * tt + 1f));
                    // Turn around the haunch early, run along the flank, then hook the tip towards the paw.
                    float aroundHip = 1f - Mathf.Exp(-6.3f * tt);
                    float restYaw = -182f * aroundHip - 22f * tt * tt * tt;
                    float restPitch = -41f * aroundHip * (1f - weight);
                    yaw = Mathf.Lerp(yaw, restYaw + .27f * yaw, restingTail);
                    pitch = Mathf.Lerp(pitch, restPitch + .25f * pitch, restingTail);
                    q = Quaternion.Euler(pitch, yaw, 0f);
                }
                c.segRot[i] = q;
                var seg = c.part.TransformVector(q * (c.restLocal[i] - c.restLocal[p]));
                // 바람과 중력: 끝 쪽 마디일수록 흘러갈 방향으로 눕는다 (기수를 내리면 꼬리가 진행 반대쪽으로 곧게 흐른다)
                float w = tailTrail.magnitude;
                if (!c.IsWing && w > 1e-3f) seg = Vector3.Slerp(seg, tailTrail / w * seg.magnitude, Mathf.Clamp01(w) * Mathf.SmoothStep(0f, 1f, tt));
                c.rest[i] = c.rest[p] + seg;
            }
        }

        void ApplyBones(Chain c)
        {
            // 마디마다: 접은 자세의 회전(막을 비트는 것까지) → 스프링이 늦게 따라온 만큼 방향만 더 돌린다.
            // 부모 마디가 늘 앞 번호라 차례로 정하면 된다 (손목에서 갈라지는 세 갈래는 서로 따로)
            var partRot = c.part.rotation;
            for (int i = 1; i < c.parent.Length; i++)
            {
                int p = c.parent[i];
                var bone = c.bones[i];
                var seg = c.restLocal[i] - c.restLocal[p];
                var q = c.segRot[i];
                var cur = c.part.TransformVector(q * seg);
                var want = c.sim.points[i] - c.sim.points[p];
                var target = partRot * q;
                bone.rotation = cur.sqrMagnitude < 1e-10f || want.sqrMagnitude < 1e-10f ? target : Quaternion.FromToRotation(cur, want) * target;
            }
        }

        void OnDrawGizmosSelected()
        {
            // 씬 뷰에서 뼈대를 본다 (점 = 관절, 선 = 마디)
            foreach (var c in _chains)
            {
                if (!c.Active) continue;
                for (int i = 1; i < c.parent.Length; i++)
                {
                    Gizmos.color = c.IsWing ? Color.Lerp(Color.cyan, Color.magenta, i / (float)c.parent.Length) : Color.yellow;
                    Gizmos.DrawLine(c.sim.points[c.parent[i]], c.sim.points[i]);
                    Gizmos.DrawSphere(c.sim.points[i], c.length * 0.015f);
                }
            }
        }

        /// <summary>원래 메시의 켜짐·머티리얼·색을 복제본에 옮긴다</summary>
        void Mirror(Chain c)
        {
            foreach (var s in c.sources)
            {
                if (!s.src || !s.dst) continue;
                bool visible = s.src.enabled && s.src.gameObject.activeInHierarchy;
                if (s.dst.enabled != visible) s.dst.enabled = visible;
                if (!visible) continue;
                if (s.dst.sharedMaterial != s.src.sharedMaterial) s.dst.sharedMaterials = s.src.sharedMaterials;
                s.src.GetPropertyBlock(_block);
                s.dst.SetPropertyBlock(_block);
                s.dst.shadowCastingMode = s.src.shadowCastingMode;
            }
        }

        // ───────── 만들기 ─────────

        bool IsSoftOwned(Transform t, Chain c)
        {
            for (; t && t != c.part; t = t.parent)
                if (t.name.StartsWith("SoftBone", System.StringComparison.Ordinal) || t.name.EndsWith("_Soft", System.StringComparison.Ordinal)
                    || t.name.StartsWith("Wound_", System.StringComparison.Ordinal))
                    return true;
            return false;
        }

        /// <summary>꼬리·팔을 감싼 붕대(몸 메시를 본뜬 Wound_Dressing): 몸처럼 같이 휘어야 해서 뼈에 붙인다</summary>
        static bool InDressing(Transform t, Chain c)
        {
            for (; t && t != c.part; t = t.parent)
            {
                if (t.name.StartsWith("SoftBone", System.StringComparison.Ordinal) || t.name.EndsWith("_Soft", System.StringComparison.Ordinal)) return false;
                if (t.name == "Wound_Dressing") return true;
            }
            return false;
        }

        /// <summary>뼈를 붙일 몸 메시 (드래곤 머티리얼, 켜져 있고 읽을 수 있는 것)</summary>
        void Candidates(Chain c, List<MeshRenderer> list)
        {
            list.Clear();
            foreach (var r in c.part.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                bool dressing = InDressing(r.transform, c);
                if (!dressing && IsSoftOwned(r.transform, c)) continue;
                var mat = r.sharedMaterial;
                string name = mat ? mat.name : "";
                if (!dressing && !name.StartsWith("M_Dragon", System.StringComparison.Ordinal) && !name.StartsWith("Apricot_", System.StringComparison.Ordinal)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                list.Add(r);
            }
        }

        int Signature(Chain c)
        {
            Candidates(c, _scratch);
            int sig = 17;
            foreach (var r in _scratch) sig += r.GetInstanceID() * 31 + r.GetComponent<MeshFilter>().sharedMesh.GetInstanceID();
            return _scratch.Count == 0 ? 0 : sig;
        }

        void Clear(Chain c)
        {
            foreach (var a in c.adopted)
            {
                if (!a.obj) continue;
                if (a.parent)
                {
                    a.obj.SetParent(a.parent, false);
                    a.obj.localPosition = a.pos;
                    a.obj.localRotation = a.rot;
                    a.obj.localScale = a.scale;
                }
                else Kill(a.obj.gameObject);
            }
            c.adopted.Clear();
            foreach (var s in c.sources)
            {
                if (s.src) s.src.forceRenderingOff = false;
                if (s.dst) Kill(s.dst.gameObject);
                if (s.mesh) Kill(s.mesh);
            }
            c.sources.Clear();
            // 뿌리 마디(점 1)의 뼈 아래에 나머지 뼈가 모두 달려 있다
            if (c.bones != null && c.bones.Length > 1 && c.bones[1]) Kill(c.bones[1].gameObject);
            c.bones = null;
            c.sim = null;
        }

        void Rebuild(Chain c, int signature)
        {
            Clear(c);
            c.signature = signature;
            Candidates(c, _scratch);
            if (_scratch.Count == 0) return;
            var renderers = new List<MeshRenderer>(_scratch);

            // 부위 공간에서 메시 크기를 잰다
            var all = new List<Vector3>();
            foreach (var r in renderers)
            {
                var m = c.part.worldToLocalMatrix * r.transform.localToWorldMatrix;
                foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices) all.Add(m.MultiplyPoint3x4(v));
            }
            float length = 0.05f;
            foreach (var v in all) length = Mathf.Max(length, Vector3.Dot(v, c.axis));
            c.length = length;

            if (c.IsWing) LayoutWing(c, all);
            else LayoutTail(c, all);

            // 뼈: 점 i로 들어가는 마디마다 하나. 부모 점에서 시작하고, 부모 마디의 뼈 아래에 단다
            int n = c.parent.Length;
            c.bones = new Transform[n];
            for (int i = 1; i < n; i++)
            {
                int p = c.parent[i];
                var b = new GameObject("SoftBone_" + (i - 1)).transform;
                b.SetParent(p == 0 ? c.part : c.bones[p], false);
                b.localPosition = p == 0 ? c.restLocal[0] : c.restLocal[p] - c.restLocal[c.parent[p]];
                b.localRotation = Quaternion.identity;
                b.localScale = Vector3.one;
                Temp(b.gameObject);
                c.bones[i] = b;
            }

            foreach (var r in renderers) c.sources.Add(MakeSkinned(c, r));

            c.rest = new Vector3[n];
            if (!c.IsWing) c.curl = new Vector2[n];
            ComputeRest(c, 0f, true);
            c.sim = new SpringTree(c.rest, c.parent);
            if (c.IsWing)
            {
                c.sim.pinned = new bool[n];
                for (int i = 0; i < n; i++) c.sim.pinned[i] = BirdWing.IsPinned(i);
            }
            else if (n > 2)
            {
                // 꼬리 뿌리 마디는 몸에 고정한다 (뿌리는 제자리, 그 뒤 뼈만 흔들린다)
                c.sim.pinned = new bool[n];
                c.sim.pinned[0] = c.sim.pinned[1] = true;
            }
            if (c.IsWing)
            {
                c.sim.rootStiffness = 30f;
                c.sim.tipStiffness = 10f;
                c.sim.damping = 8f;
            }
            else
            {
                // 뱀처럼: 끝까지 한 곡선으로 휘고(휘는 강성), 출렁임은 묵직하게 가라앉는다
                c.sim.rootStiffness = 14f;
                c.sim.tipStiffness = 4f;
                c.sim.damping = 7f;
                c.sim.bendStiffness = 45f;
            }
            if (Application.isPlaying) AdoptWounds(c);
        }

        static void Kill(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        /// <summary>편집 모드에서 만든 것은 씬에 저장하지 않는다</summary>
        static void Temp(Object o)
        {
            if (!Application.isPlaying) o.hideFlags = HideFlags.DontSave;
        }

        /// <summary>꼬리: 뿌리에서 끝까지 한 줄. 점은 그 높이 단면의 가운데</summary>
        void LayoutTail(Chain c, List<Vector3> all)
        {
            int bones = Mathf.Max(2, tailBones);
            c.parent = SpringTree.Line(bones + 1);
            c.restLocal = new Vector3[bones + 1];
            c.foldFull = new Quaternion[bones + 1];
            // 뼈 자리 = 그 길이의 단면 가운데. 폴리곤이 적은 꼬리는 짧은 구간마다 재면 들쭉날쭉하므로
            // 넉넉한 구간의 감싸는 상자 가운데로 잰 뒤 이웃과 고르게 펴서 한 곡선으로 잇는다 (뱀처럼 매끄러운 뼈대)
            var perps = new Vector3[bones + 1];
            var perp = Vector3.zero;
            float window = c.length / bones * 1.25f;
            for (int j = 1; j <= bones; j++)
            {
                float s = c.length * j / bones;
                Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
                int count = 0;
                foreach (var v in all)
                {
                    float vs = Vector3.Dot(v, c.axis);
                    if (Mathf.Abs(vs - s) > window) continue;
                    var q = v - c.axis * vs;
                    lo = Vector3.Min(lo, q);
                    hi = Vector3.Max(hi, q);
                    count++;
                }
                if (count > 0) perp = (lo + hi) * 0.5f;
                perps[j] = perp;
            }
            // 3차 곡선 하나로 맞춘다: 휘는 방향이 많아야 한 번 바뀌어 잔 물결이 생기지 않는다. 뿌리(0)는 꼬리 뿌리 자리에 고정
            var fit = SoftSkin.SmoothCurve(perps);
            for (int j = 1; j <= bones; j++) perps[j] = fit[j];
            for (int j = 0; j <= bones; j++)
            {
                c.foldFull[j] = Quaternion.identity;
                c.restLocal[j] = c.axis * (c.length * j / bones) + perps[j];
            }
        }

        /// <summary>날개: 새 날개 뼈대를 메시 크기(길이, 앞·뒤 가장자리, 날개 끝)에 맞춘다</summary>
        void LayoutWing(Chain c, List<Vector3> all)
        {
            float front = float.MinValue, back = float.MaxValue, y = 0f, tipZ = 0f;
            int tipCount = 0;
            foreach (var v in all)
            {
                front = Mathf.Max(front, v.z);
                back = Mathf.Min(back, v.z);
                y += v.y;
            }
            y /= Mathf.Max(1, all.Count);
            foreach (var v in all)
            {
                if (Vector3.Dot(v, c.axis) < c.length * 0.92f) continue;
                tipZ += v.z;
                tipCount++;
            }
            tipZ = tipCount > 0 ? tipZ / tipCount : (front + back) * 0.5f;

            c.parent = (int[])BirdWing.Parents.Clone();
            c.restLocal = BirdWing.Layout(c.side, c.length, front, back, tipZ, y);
            int n = c.parent.Length;
            c.foldFull = new Quaternion[n];
            c.segFrom = new Vector2[n - 1];
            c.segTo = new Vector2[n - 1];
            for (int i = 1; i < n; i++)
            {
                c.foldFull[i] = Quaternion.identity; // 접은 자세는 매 프레임 에셋에서 (ComputeRest)
                c.segFrom[i - 1] = Top(c, c.restLocal[c.parent[i]]);
                c.segTo[i - 1] = Top(c, c.restLocal[i]);
            }
            c.soft = c.length * 0.03f;
        }

        /// <summary>위에서 본 날개 평면 좌표 (바깥으로 간 거리, 앞뒤)</summary>
        static Vector2 Top(Chain c, Vector3 partPoint) => new Vector2(Vector3.Dot(partPoint, c.axis), partPoint.z);

        /// <summary>부위 공간의 한 점이 따라갈 뼈와 가중치</summary>
        BoneWeight WeightAt(Chain c, Vector3 partPoint)
        {
            // 접으면 마디끼리 크게 엇갈리므로 경계를 좁게 (넓게 섞으면 막이 뭉친다)
            if (c.IsWing) return SoftSkin.Nearest(Top(c, partPoint), c.segFrom, c.segTo, c.soft, 6f);
            SoftSkin.Weights(Vector3.Dot(partPoint, c.axis), c.length, c.BoneCount, out int i0, out float w0, out int i1, out float w1);
            return new BoneWeight { boneIndex0 = i0, weight0 = w0, boneIndex1 = i1, weight1 = w1 };
        }

        Source MakeSkinned(Chain c, MeshRenderer r)
        {
            var src = r.GetComponent<MeshFilter>().sharedMesh;
            var toPart = c.part.worldToLocalMatrix * r.transform.localToWorldMatrix;
            var pos = new List<Vector3>(src.vertices);
            var nrm = new List<Vector3>(src.normals);
            var uv = new List<Vector2>(src.uv);
            var tris = new List<int>(src.triangles);
            // 메시 공간에서 본 부위 방향 (dot = 부위 공간 길이)
            Vector3 InMesh(Vector3 dir) => new Vector3(Vector3.Dot(toPart.GetColumn(0), dir), Vector3.Dot(toPart.GetColumn(1), dir),
                Vector3.Dot(toPart.GetColumn(2), dir));
            if (c.IsWing)
            {
                // 깃대가 앞뒤로도 지나가므로 길이·앞뒤 두 방향 모두 잘게 나눈다
                SoftSkin.Subdivide(pos, nrm, uv, tris, InMesh(c.axis), c.length / 10f);
                SoftSkin.Subdivide(pos, nrm, uv, tris, InMesh(Vector3.forward), c.length / 10f);
            }
            else SoftSkin.Subdivide(pos, nrm, uv, tris, InMesh(c.axis), c.length / c.BoneCount * 0.5f);

            var weights = new BoneWeight[pos.Count];
            for (int i = 0; i < pos.Count; i++) weights[i] = WeightAt(c, toPart.MultiplyPoint3x4(pos[i]));
            int boneCount = c.BoneCount;
            var bind = new Matrix4x4[boneCount];
            var smrBones = new Transform[boneCount];
            for (int k = 0; k < boneCount; k++)
            {
                smrBones[k] = c.bones[k + 1];
                bind[k] = smrBones[k].worldToLocalMatrix * r.transform.localToWorldMatrix;
            }

            var mesh = new Mesh { name = src.name + "_Soft" };
            if (pos.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(pos);
            if (nrm.Count == pos.Count) mesh.SetNormals(nrm);
            if (uv.Count == pos.Count) mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            if (nrm.Count != pos.Count) mesh.RecalculateNormals();
            mesh.boneWeights = weights;
            mesh.bindposes = bind;
            mesh.RecalculateBounds();

            Temp(mesh);
            var go = new GameObject(r.name + "_Soft");
            Temp(go);
            go.transform.SetParent(c.part, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.quality = SkinQuality.Bone4;
            smr.sharedMesh = mesh;
            smr.bones = smrBones;
            smr.rootBone = smrBones[0];
            smr.sharedMaterials = r.sharedMaterials;
            smr.shadowCastingMode = r.shadowCastingMode;
            smr.receiveShadows = r.receiveShadows;
            smr.updateWhenOffscreen = false;
            // 뿌리 뼈 기준, 접거나 휘어도 벗어나지 않게 넉넉히
            float reach = c.length * 1.3f + 0.5f;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * reach * 2f);
            r.forceRenderingOff = true;
            return new Source { src = r, dst = smr, mesh = mesh };
        }

        /// <summary>상처 조각(Wound_*)을 가까운 뼈로 옮겨 꼬리·날개와 같이 휘게 한다</summary>
        void AdoptWounds(Chain c)
        {
            foreach (var t in c.part.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Wound_", System.StringComparison.Ordinal) || t.name == "Wound_Dressing") continue;
                var p = t.parent;
                if (!p || IsSoftOwned(p, c)) continue; // 이미 옮긴 것, 상처 안의 조각
                var rel = c.part.worldToLocalMatrix * t.localToWorldMatrix;
                Vector3 at = rel.GetColumn(3);
                int i = WeightAt(c, at).boneIndex0 + 1; // 가장 무거운 뼈 = 점 i로 들어가는 마디
                c.adopted.Add(new Adopted { obj = t, parent = p, pos = t.localPosition, rot = t.localRotation, scale = t.localScale });
                t.SetParent(c.bones[i], false);
                t.localPosition = at - c.restLocal[c.parent[i]];
                t.localRotation = rel.rotation;
                t.localScale = rel.lossyScale;
            }
        }
    }
}
