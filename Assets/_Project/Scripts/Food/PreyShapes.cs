using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Food
{
    /// <summary>
    /// [임시 모양] 몬스터 먹이의 몸을 도형으로 짠다. 표에 없는 먹이는 기본 모양(몸통 상자 + 머리 상자)을 쓴다.
    /// 좌표는 몸 가운데 기준 (발바닥 = -bodySize.y / 2), +z = 앞.
    /// 모든 부품은 먹이 색 하나로 칠해진다 (<see cref="Prey"/>가 칠함).
    /// </summary>
    public static class PreyShapes
    {
        /// <summary>부품 하나를 붙인다 (부모, 모양, 자리, 크기)</summary>
        public delegate Renderer AddPart(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale);

        /// <summary>이 먹이만의 모양이 있는지</summary>
        public static bool Has(string id) => id == "slime" || id == "goblin" || id == "lizardman" || id == "wolf";

        /// <summary>모양을 만들어 parts에 담는다. 표에 없으면 false (기본 모양을 쓰면 된다)</summary>
        public static bool TryBuild(FoodData food, Transform root, List<Renderer> parts, AddPart add)
        {
            if (!food || !Has(food.id)) return false;
            var s = food.bodySize;
            switch (food.id)
            {
                case "slime": Slime(root, s, parts, add); break;
                case "goblin": Goblin(root, s, parts, add); break;
                case "lizardman": Lizardman(root, s, parts, add); break;
                case "wolf": Wolf(root, s, parts, add); break;
            }
            return true;
        }

        /// <summary>슬라임: 납작한 젤리 덩어리 + 꼭지. 통통 튀며 다닌다</summary>
        static void Slime(Transform root, Vector3 s, List<Renderer> parts, AddPart add)
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            parts.Add(add(body, PrimitiveType.Sphere, Vector3.zero, s));
            parts.Add(add(body, PrimitiveType.Sphere, new Vector3(0f, s.y * 0.45f, -s.z * 0.05f), s * 0.35f));
            root.gameObject.AddComponent<PreyHop>().body = body;
        }

        /// <summary>고블린: 작고 구부정한 두 발 몸 + 큰 머리 + 옆으로 뻗은 뾰족 귀</summary>
        static void Goblin(Transform root, Vector3 s, List<Renderer> parts, AddPart add)
        {
            float h = s.y, w = s.x, d = s.z;
            float foot = -h * 0.5f;
            float leg = h * 0.32f;
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(-w * 0.22f, foot + leg * 0.5f, 0f), new Vector3(w * 0.3f, leg, d * 0.4f)));
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(w * 0.22f, foot + leg * 0.5f, 0f), new Vector3(w * 0.3f, leg, d * 0.4f)));
            float torso = h * 0.36f;
            var t = add(root, PrimitiveType.Cube, new Vector3(0f, foot + leg + torso * 0.5f, 0f), new Vector3(w * 0.85f, torso, d * 0.8f));
            t.transform.localRotation = Quaternion.Euler(12f, 0f, 0f); // 구부정
            parts.Add(t);
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(-w * 0.55f, foot + leg + torso * 0.4f, d * 0.1f), new Vector3(w * 0.2f, torso * 1.1f, d * 0.3f)));
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(w * 0.55f, foot + leg + torso * 0.4f, d * 0.1f), new Vector3(w * 0.2f, torso * 1.1f, d * 0.3f)));
            float head = w * 0.8f;
            float headY = foot + leg + torso + head * 0.45f;
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(0f, headY, d * 0.15f), Vector3.one * head));
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(0f, headY - head * 0.05f, d * 0.15f + head * 0.55f), new Vector3(head * 0.25f, head * 0.3f, head * 0.25f))); // 코
            for (int side = -1; side <= 1; side += 2)
            {
                var ear = add(root, PrimitiveType.Cube, new Vector3(side * head * 0.75f, headY + head * 0.1f, d * 0.1f), new Vector3(head * 0.6f, head * 0.14f, head * 0.12f));
                ear.transform.localRotation = Quaternion.Euler(0f, side * -15f, side * 20f);
                parts.Add(ear);
            }
        }

        /// <summary>리자드맨: 곧게 선 두 발 몸 + 앞으로 튀어나온 주둥이 + 등 볏 + 바닥에 끌리는 굵은 꼬리</summary>
        static void Lizardman(Transform root, Vector3 s, List<Renderer> parts, AddPart add)
        {
            float h = s.y, w = s.x, d = s.z;
            float foot = -h * 0.5f;
            float leg = h * 0.3f;
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(-w * 0.22f, foot + leg * 0.5f, 0f), new Vector3(w * 0.28f, leg, d * 0.4f)));
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(w * 0.22f, foot + leg * 0.5f, 0f), new Vector3(w * 0.28f, leg, d * 0.4f)));
            float torso = h * 0.42f;
            float torsoY = foot + leg + torso * 0.5f;
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(0f, torsoY, 0f), new Vector3(w * 0.8f, torso, d * 0.7f)));
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(-w * 0.5f, torsoY, d * 0.1f), new Vector3(w * 0.18f, torso * 0.95f, d * 0.25f)));
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(w * 0.5f, torsoY, d * 0.1f), new Vector3(w * 0.18f, torso * 0.95f, d * 0.25f)));
            float headY = foot + leg + torso + h * 0.1f;
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(0f, headY, d * 0.15f), new Vector3(w * 0.55f, h * 0.2f, d * 0.6f)));
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(0f, headY - h * 0.03f, d * 0.6f), new Vector3(w * 0.4f, h * 0.12f, d * 0.55f))); // 주둥이
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(0f, headY + h * 0.12f, 0f), new Vector3(w * 0.08f, h * 0.12f, d * 0.7f))); // 볏
            var tail = add(root, PrimitiveType.Cube, new Vector3(0f, foot + leg * 0.6f, -d * 0.95f), new Vector3(w * 0.28f, w * 0.25f, d * 1.6f));
            tail.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            parts.Add(tail);
        }

        /// <summary>늑대: 네 발 몸 + 앞으로 내민 주둥이 + 쫑긋한 귀 + 위로 들린 꼬리</summary>
        static void Wolf(Transform root, Vector3 s, List<Renderer> parts, AddPart add)
        {
            float h = s.y, w = s.x, d = s.z;
            float foot = -h * 0.5f;
            float leg = h * 0.45f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * w * 0.3f;
                float z = (i < 2 ? 1f : -1f) * d * 0.32f;
                parts.Add(add(root, PrimitiveType.Cube, new Vector3(x, foot + leg * 0.5f, z), new Vector3(w * 0.22f, leg, w * 0.22f)));
            }
            float bodyH = h * 0.42f;
            float bodyY = foot + leg + bodyH * 0.4f;
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(0f, bodyY, 0f), new Vector3(w * 0.9f, bodyH, d * 0.85f)));
            float head = w * 0.7f;
            float headY = bodyY + bodyH * 0.45f;
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(0f, headY, d * 0.5f), new Vector3(head, head * 0.9f, head)));
            parts.Add(add(root, PrimitiveType.Cube, new Vector3(0f, headY - head * 0.2f, d * 0.5f + head * 0.7f), new Vector3(head * 0.5f, head * 0.4f, head * 0.6f))); // 주둥이
            for (int side = -1; side <= 1; side += 2)
                parts.Add(add(root, PrimitiveType.Cube, new Vector3(side * head * 0.3f, headY + head * 0.6f, d * 0.5f - head * 0.1f), new Vector3(head * 0.2f, head * 0.4f, head * 0.12f)));
            var tail = add(root, PrimitiveType.Cube, new Vector3(0f, bodyY + bodyH * 0.25f, -d * 0.6f), new Vector3(w * 0.2f, w * 0.2f, d * 0.45f));
            tail.transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);
            parts.Add(tail);
        }
    }

    /// <summary>슬라임처럼 통통 튀는 몸: 움직일수록 빠르게, 땅에 닿을 때 납작해진다</summary>
    public class PreyHop : MonoBehaviour
    {
        public Transform body;
        public float height = 0.35f;
        public float idleRate = 2.2f;
        public float moveRate = 5.5f;

        Vector3 _last;
        float _phase;
        float _rate;

        void OnEnable() => _last = transform.position;

        void Update()
        {
            if (!body || Core.GamePause.IsPaused) return;
            var p = transform.position;
            var delta = p - _last;
            delta.y = 0f;
            _last = p;
            float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
            _rate = Mathf.Lerp(_rate, speed > 0.2f ? moveRate : idleRate, 6f * Time.deltaTime);
            _phase += Time.deltaTime * _rate;

            float up = Mathf.Abs(Mathf.Sin(_phase));       // 0 = 땅, 1 = 꼭대기
            float squash = Mathf.Pow(1f - up, 4f);           // 땅에 닿는 순간 납작
            body.localPosition = Vector3.up * up * height * (speed > 0.2f ? 1f : 0.35f);
            body.localScale = new Vector3(1f + 0.2f * squash, 1f - 0.25f * squash + 0.08f * up, 1f + 0.2f * squash);
        }
    }
}
