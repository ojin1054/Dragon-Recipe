using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Flight
{
    /// <summary>
    /// 두 쌍의 날개 업그레이드: 앞날개(WingL·WingR)를 본떠 등 뒤쪽에 작은 뒷날개 한 쌍(WingL2·WingR2)을 단다.
    /// 앞날개 메시를 그대로 복제하므로 모습(성장 단계 · 원소 날개 · 상처)이 바뀌면 다시 복제한다.
    /// 뼈와 휘기는 DragonSoftBody가 앞날개와 같은 방식으로 붙이고, 날갯짓 각도는 DragonVisual이 앞날개보다 조금 늦게 준다.
    /// </summary>
    public class RearWings
    {
        public const string LeftName = "WingL2";
        public const string RightName = "WingR2";

        /// <summary>앞날개에 대한 크기</summary>
        public const float Scale = 0.62f;
        /// <summary>날개 뿌리에서 꼬리 뿌리까지 중 뒷날개 뿌리가 놓이는 자리 (0 = 앞날개 자리, 1 = 꼬리 뿌리)</summary>
        public const float Along = 0.68f;
        /// <summary>앞날개 뿌리보다 몸 가운데로 들어오는 비율 (몸이 뒤로 갈수록 가늘다)</summary>
        public const float Inset = 0.7f;

        const float CheckInterval = 0.5f;

        readonly Transform _model;
        Transform _left, _right;
        int _signature;
        float _nextCheck;
        float _shoulder;
        bool _hasShoulder;

        public RearWings(Transform model) => _model = model;

        public bool Active => _left || _right;

        /// <summary>업그레이드를 배웠는가 (둥지·비행 씬 모두)</summary>
        public static bool Wanted => Care.DragonCare.IsLoaded && Care.DragonCare.Upgrades.extraWings;

        /// <summary>
        /// 매 프레임: 필요하면 만들거나 거두고, 앞날개 자리에 맞춰 놓고 돌린다.
        /// <paramref name="shoulder"/> = 앞날개 어깨 각도 (+ = 위로), <paramref name="sweep"/> = 앞뒤로 젖힌 각도
        /// </summary>
        public void Update(Transform frontL, Transform frontR, Transform tail, float sweep, float shoulder, float dt)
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
                int sig = Signature(frontL) * 31 + Signature(frontR);
                if (!Active || sig != _signature)
                {
                    Remove();
                    _left = Copy(frontL, LeftName);
                    _right = Copy(frontR, RightName);
                    _signature = sig;
                }
            }

            // 앞날개를 조금 늦게 따라 친다 (두 쌍이 물결처럼 이어서 내려친다)
            _shoulder = _hasShoulder && dt > 0f ? Mathf.Lerp(_shoulder, shoulder, 1f - Mathf.Exp(-13f * dt)) : shoulder;
            _hasShoulder = true;
            Place(_left, frontL, tail, Quaternion.Euler(0f, -sweep * 0.7f, _shoulder));
            Place(_right, frontR, tail, Quaternion.Euler(0f, sweep * 0.7f, -_shoulder));
        }

        public void Remove()
        {
            if (_left) Object.Destroy(_left.gameObject);
            if (_right) Object.Destroy(_right.gameObject);
            _left = _right = null;
            _signature = 0;
            _hasShoulder = false;
        }

        void Place(Transform rear, Transform front, Transform tail, Quaternion rotation)
        {
            if (!rear) return;
            var parent = front.parent;
            var root = front.localPosition;
            var back = tail && parent ? parent.InverseTransformPoint(tail.position) : root + Vector3.back * 0.8f;
            var p = Vector3.Lerp(root, back, Along);
            p.x = root.x * Inset;
            p.y = Mathf.Lerp(root.y, back.y, Along * 0.6f);
            rear.localPosition = p;
            rear.localRotation = rotation;
            rear.localScale = front.localScale * Scale;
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
