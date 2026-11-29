using System.Collections.Generic;
using DragonRecipe.Core;
using DragonRecipe.Skills;
using UnityEngine;

namespace DragonRecipe.Food
{
    /// <summary>
    /// 물고기가 지나간 수면에 퍼지는 작은 물결. 자주 생기므로 만든 것을 다시 쓴다.
    /// </summary>
    public class FishRipple : MonoBehaviour
    {
        const int Bits = 10;
        static readonly Stack<FishRipple> _free = new Stack<FishRipple>();
        public static readonly Color WaterColor = new Color(0.75f, 0.9f, 1f);

        Transform[] _bits;
        float _age;
        float _time;
        float _radius;

        public static void Spawn(Vector3 at, float radius, float time = 0.9f)
        {
            FishRipple r = null;
            while (_free.Count > 0 && !r) r = _free.Pop(); // 씬이 바뀌어 사라진 것은 버린다
            if (!r)
            {
                var root = new GameObject("FishRipple");
                r = root.AddComponent<FishRipple>();
                r._bits = new Transform[Bits];
                for (int i = 0; i < Bits; i++)
                    r._bits[i] = SkillFx.Shape(PrimitiveType.Cube, "Bit", root.transform, Vector3.zero, Vector3.one * 0.1f,
                        SkillFx.Vary(WaterColor, 0.05f)).transform;
            }
            r.transform.position = at;
            r._age = 0f;
            r._time = Mathf.Max(0.05f, time);
            r._radius = radius;
            r.Layout(0f);
            r.gameObject.SetActive(true);
        }

        void Update()
        {
            if (GamePause.IsPaused) return;
            _age += Time.deltaTime;
            float t = _age / _time;
            if (t >= 1f)
            {
                gameObject.SetActive(false);
                _free.Push(this);
                return;
            }
            Layout(t);
        }

        void Layout(float t)
        {
            float r = Mathf.Lerp(0.25f, _radius, 1f - (1f - t) * (1f - t));
            float s = 1f - t;
            for (int i = 0; i < _bits.Length; i++)
            {
                float a = i / (float)_bits.Length * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                _bits[i].localPosition = dir * r;
                _bits[i].localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir));
                _bits[i].localScale = new Vector3(0.12f, 0.04f, (0.35f + r * 0.5f) * s + 0.05f);
            }
        }
    }
}
