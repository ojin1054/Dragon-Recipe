using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 두 쌍의 날개 업그레이드: 앞날개(WingL·WingR)를 본떠 같은 줄 바로 아래에 같은 크기의 둘째 쌍(WingL2·WingR2)을 단다.
    /// 두 쌍 모두 날개를 얇고 끝이 뾰족하게 뒤로 젖힌 모양으로 바꾸고(R-322), 날 때는 앞뒤 쌍이 엇갈려 X자로 교차하며 친다.
    /// 앞날개 메시를 그대로 복제하므로 모습(성장 단계 · 원소 날개)이 바뀌면 다시 복제한다.
    /// 뼈와 휘기는 DragonSoftBody가 앞날개와 같은 방식으로 붙이고, 날갯짓 각도는 DragonVisual이 넘겨준다.
    /// </summary>
    public class RearWings
    {
        public const string LeftName = "WingL2";
        public const string RightName = "WingR2";

        /// <summary>시안 (R-321): 1 = 정반대 박자 · 얇기 65%, 2 = 정반대 박자 · 얇기 50%, 3 = 반 박자 늦게 · 얇기 65%</summary>
        public static int Draft = 1;

        /// <summary>날개 폭(앞 가장자리에서 뒤 가장자리까지)을 이 비율로 줄인다</summary>
        public static float Thin => Draft == 2 ? 0.5f : 0.65f;
        /// <summary>true = 뒷쌍이 앞쌍과 같은 날갯짓을 반 박자 늦게, false = 앞쌍과 정반대로 (앞이 올라갈 때 뒤는 내려감)</summary>
        public static bool HalfBeat => Draft == 3;
        /// <summary>반 박자 늦게 칠 때 늦추는 시간 (초)</summary>
        public const float BeatDelay = 0.24f;

        /// <summary>앞날개에 대한 크기 (두 쌍이 같다)</summary>
        public const float Scale = 1f;
        /// <summary>
        /// 둘째 쌍은 첫 쌍과 같은 줄(앞뒤 · 좌우 자리 같음)에서 높이만 이만큼 아래 (날개 뿌리 ~ 꼬리 뿌리 거리에 대한 비율, R-323)
        /// </summary>
        public static float Drop = 0.26f;
        /// <summary>활공할 때 두 쌍을 위아래로 살짝 벌리는 각도 (첫 쌍은 위로, 둘째 쌍은 아래로 → 앞에서 보면 얕은 X자, R-324)</summary>
        public const float GlideSpread = 9f;

        const float CheckInterval = 0.5f;

        readonly Transform _model;
        Transform _left, _right;
        int _signature;
        float _nextCheck;
        float _shoulder;
        bool _hasShoulder;
        readonly Queue<(float time, float angle)> _history = new Queue<(float, float)>();
        readonly Dictionary<MeshFilter, (Mesh source, Mesh thin, float amount)> _thinned = new Dictionary<MeshFilter, (Mesh, Mesh, float)>();

        public RearWings(Transform model) => _model = model;

        public bool Active => _left || _right;

        /// <summary>업그레이드를 배웠는가 (둥지·비행 씬 모두)</summary>
        public static bool Wanted => Care.DragonCare.IsLoaded && Care.DragonCare.Upgrades.extraWings;

        /// <summary>
        /// 매 프레임: 필요하면 만들거나 거두고, 앞날개 자리에 맞춰 놓고 돌린다.
        /// <paramref name="shoulder"/> = 앞날개 어깨 각도 (+ = 위로), <paramref name="rest"/> = 활공할 때 어깨 각도,
        /// <paramref name="sweep"/> = 앞뒤로 젖힌 각도
        /// </summary>
        public void Update(Transform frontL, Transform frontR, Transform tail, float sweep, float shoulder, float rest, bool flying, float dt, float glideX = 0f)
        {
            if (!_model || !frontL || !frontR) return;
            if (!Wanted)
            {
                Remove();
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (!Active || now >= _nextCheck)
            {
                _nextCheck = now + CheckInterval;
                ThinWing(frontL);
                ThinWing(frontR);
                int sig = Signature(frontL) * 31 + Signature(frontR);
                if (!Active || sig != _signature)
                {
                    DestroyCopies();
                    _left = Copy(frontL, LeftName);
                    _right = Copy(frontR, RightName);
                    _signature = sig;
                }
            }

            float target = shoulder;
            if (flying)
            {
                if (HalfBeat)
                {
                    // 앞쌍이 친 날갯짓을 반 박자 늦게 그대로 따라 한다: 앞이 내려갈 때 뒤는 아직 올라가 있어 X자로 엇갈린다
                    float t = Time.time;
                    _history.Enqueue((t, shoulder));
                    while (_history.Count > 1 && _history.Peek().time < t - BeatDelay) _history.Dequeue();
                    target = _history.Peek().angle;
                }
                else
                {
                    // 앞쌍과 정반대: 활공 각도를 축으로 뒤집는다 (앞이 위로 가면 뒤는 아래로)
                    target = rest - (shoulder - rest);
                }
                target -= glideX; // 활공할 때 둘째 쌍은 첫 쌍이 올라간 만큼 아래로 벌린다 (얕은 X자)
            }
            else _history.Clear();
            _shoulder = _hasShoulder && dt > 0f ? Mathf.Lerp(_shoulder, target, 1f - Mathf.Exp(-24f * dt)) : target;
            _hasShoulder = true;
            Place(_left, frontL, tail, Quaternion.Euler(0f, -sweep * 0.7f, _shoulder));
            Place(_right, frontR, tail, Quaternion.Euler(0f, sweep * 0.7f, -_shoulder));
        }

        /// <summary>뒷날개를 거두고 앞날개 폭을 되돌린다</summary>
        public void Remove()
        {
            DestroyCopies();
            foreach (var kv in _thinned)
            {
                if (kv.Key && kv.Key.sharedMesh == kv.Value.thin) kv.Key.sharedMesh = kv.Value.source;
                if (kv.Value.thin) Object.Destroy(kv.Value.thin);
            }
            _thinned.Clear();
        }

        void DestroyCopies()
        {
            if (_left) Object.Destroy(_left.gameObject);
            if (_right) Object.Destroy(_right.gameObject);
            _left = _right = null;
            _signature = 0;
            _hasShoulder = false;
            _history.Clear();
        }

        void Place(Transform rear, Transform front, Transform tail, Quaternion rotation)
        {
            if (!rear) return;
            var parent = front.parent;
            var root = front.localPosition;
            var back = tail && parent ? parent.InverseTransformPoint(tail.position) : root + Vector3.back * 0.8f;
            // 같은 줄에서 높이만 다르게: 첫 쌍 바로 아래
            rear.localPosition = root + Vector3.down * (Drop * Vector3.Distance(root, back));
            rear.localRotation = rotation;
            rear.localScale = front.localScale * Scale;
        }

        /// <summary>날개 끝을 뒤로 젖히는 양 (날개 길이에 대한 비율, 끝에서)</summary>
        public const float Sweep = 0.3f;
        /// <summary>날개 끝 폭 (뿌리 쪽 폭에 대한 비율): 작을수록 끝이 뾰족하다</summary>
        public const float TipChord = 0.32f;
        /// <summary>날개 끝을 바깥으로 늘이는 양 (날개 길이에 대한 비율)</summary>
        public const float Stretch = 0.08f;

        /// <summary>
        /// 앞날개 메시를 날카롭고 빠른 모양으로 바꾼다 (날개 공간에서):
        /// ① 폭을 Thin으로 줄이되 그 자리의 앞 가장자리는 그대로 두고 뒤 막을 당겨 붙인다,
        /// ② 끝으로 갈수록 폭이 TipChord까지 좁아져 뾰족해진다, ③ 끝이 뒤로 젖혀지고(Sweep) 조금 길어진다(Stretch).
        /// 원래 메시는 기억해 두고, 모습이 바뀌어 다른 메시가 들어오면 그것을 새 원본으로 다시 바꾼다
        /// </summary>
        void ThinWing(Transform wing)
        {
            Sources(wing, Scratch);
            var mats = new List<Matrix4x4>();
            var srcs = new List<Mesh>();
            var points = new List<Vector3>();
            foreach (var r in Scratch)
            {
                var mf = r.GetComponent<MeshFilter>();
                var src = mf.sharedMesh;
                if (_thinned.TryGetValue(mf, out var e) && src == e.thin) src = e.source;
                var m = wing.worldToLocalMatrix * r.transform.localToWorldMatrix;
                mats.Add(m);
                srcs.Add(src);
                if (!src.isReadable) continue;
                foreach (var v in src.vertices) points.Add(m.MultiplyPoint3x4(v));
            }
            if (points.Count == 0) return;
            // 바깥 방향 (왼날개는 -x, 오른날개는 +x)과 날개 길이
            float mean = 0f;
            foreach (var p in points) mean += p.x;
            float side = mean >= 0f ? 1f : -1f;
            float length = 0.01f;
            foreach (var p in points) length = Mathf.Max(length, p.x * side);
            // 바깥 거리 구간마다 앞 가장자리 (가장 앞 z)
            const int Bins = 24;
            var lead = new float[Bins];
            for (int b = 0; b < Bins; b++) lead[b] = float.MinValue;
            foreach (var p in points)
            {
                int b = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(p.x * side / length) * Bins), 0, Bins - 1);
                lead[b] = Mathf.Max(lead[b], p.z);
            }
            for (int b = 1; b < Bins; b++) if (lead[b] == float.MinValue) lead[b] = lead[b - 1];
            for (int b = Bins - 2; b >= 0; b--) if (lead[b] == float.MinValue) lead[b] = lead[b + 1];
            float LeadAt(float t)
            {
                float f = Mathf.Clamp(t * Bins - 0.5f, 0f, Bins - 1);
                int i0 = Mathf.FloorToInt(f), i1 = Mathf.Min(Bins - 1, i0 + 1);
                return Mathf.Lerp(lead[i0], lead[i1], f - i0);
            }

            float key = Thin * 1000f + Sweep * 100f + TipChord * 10f + Stretch;
            for (int i = 0; i < Scratch.Count; i++)
            {
                var mf = Scratch[i].GetComponent<MeshFilter>();
                var src = srcs[i];
                if (!src.isReadable) continue;
                if (_thinned.TryGetValue(mf, out var e) && mf.sharedMesh == e.thin && Mathf.Approximately(e.amount, key)) continue;
                if (e.thin) Object.Destroy(e.thin);
                var m = mats[i];
                var inv = m.inverse;
                var verts = src.vertices;
                for (int j = 0; j < verts.Length; j++)
                {
                    var p = m.MultiplyPoint3x4(verts[j]);
                    float t = Mathf.Clamp01(p.x * side / length);
                    float le = LeadAt(t);
                    float chord = Thin * Mathf.Lerp(1f, TipChord, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, t)));
                    p.z = le + (p.z - le) * chord - Sweep * length * Mathf.Pow(t, 1.7f);
                    p.x += side * Stretch * length * t * t;
                    verts[j] = inv.MultiplyPoint3x4(p);
                }
                var thin = Object.Instantiate(src);
                thin.name = src.name + "_Swift";
                thin.vertices = verts;
                thin.RecalculateBounds();
                mf.sharedMesh = thin;
                _thinned[mf] = (src, thin, key);
            }
        }

        /// <summary>날개 메시로 쓸 렌더러 (DragonSoftBody가 고르는 것과 같은 기준: 뼈·복사본·상처는 뺀다)</summary>
        static void Sources(Transform wing, List<MeshRenderer> list)
        {
            list.Clear();
            foreach (var r in wing.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || SoftOwned(r.transform, wing)) continue;
                var mat = r.sharedMaterial;
                string name = mat ? mat.name : "";
                if (!name.StartsWith("M_Dragon", System.StringComparison.Ordinal) && !name.StartsWith("Apricot_", System.StringComparison.Ordinal)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                list.Add(r);
            }
        }

        static bool SoftOwned(Transform t, Transform wing)
        {
            for (; t && t != wing; t = t.parent)
                if (t.name.StartsWith("SoftBone", System.StringComparison.Ordinal) || t.name.EndsWith("_Soft", System.StringComparison.Ordinal)
                    || t.name.StartsWith("Wound_", System.StringComparison.Ordinal))
                    return true;
            return false;
        }

        static readonly List<MeshRenderer> Scratch = new List<MeshRenderer>();

        static int Signature(Transform wing)
        {
            Sources(wing, Scratch);
            int sig = 17;
            foreach (var r in Scratch)
                sig = sig * 31 + r.GetComponent<MeshFilter>().sharedMesh.GetInstanceID() + r.sharedMaterial.GetInstanceID() * 7;
            return sig;
        }

        Transform Copy(Transform front, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(front.parent, false);
            root.localPosition = front.localPosition;
            root.localRotation = Quaternion.identity;
            root.localScale = front.localScale;
            // 앞날개 공간의 자리 그대로 복제한다 (날개 회전과 상관없다)
            Sources(front, Scratch);
            var block = new MaterialPropertyBlock();
            foreach (var r in Scratch)
            {
                var m = front.worldToLocalMatrix * r.transform.localToWorldMatrix;
                var part = new GameObject(r.name).transform;
                part.SetParent(root, false);
                part.localPosition = m.GetColumn(3);
                part.localRotation = m.rotation;
                part.localScale = m.lossyScale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                var copy = part.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = r.sharedMaterials;
                copy.shadowCastingMode = r.shadowCastingMode;
                copy.receiveShadows = r.receiveShadows;
                r.GetPropertyBlock(block);
                copy.SetPropertyBlock(block);
            }
            return root;
        }
    }
}
