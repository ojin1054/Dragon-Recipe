using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 같은 머티리얼을 색만 바꿔 쓰는 렌더러(먹이·적·종족 주민)를 위한 색별 머티리얼 모음.
    /// MaterialPropertyBlock으로 색을 칠하면 URP의 SRP Batcher를 못 타서 렌더러마다 느린 경로로 그려진다.
    /// 대신 (원본 머티리얼, 색)마다 머티리얼을 한 번 만들어 두고 같이 쓴다.
    /// 색은 채널마다 64단계로 맞춰서, 매 프레임 조금씩 바뀌는 색(활 시위 끝)도 머티리얼이 끝없이 늘지 않는다.
    /// </summary>
    public static class TintCache
    {
        public const int Steps = 63;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        static readonly Dictionary<(int, int), Material> _byKey = new Dictionary<(int, int), Material>();
        /// <summary>만든 색 머티리얼 → 원본 (다시 칠할 때 원본에서 시작하려고)</summary>
        static readonly Dictionary<Material, Material> _baseOf = new Dictionary<Material, Material>();

        public static int Count => _byKey.Count;

        /// <summary>색을 64단계로 맞춘 값</summary>
        public static Color Quantize(Color c) => new Color(Q(c.r), Q(c.g), Q(c.b), Q(c.a));

        static float Q(float v) => Mathf.Round(Mathf.Clamp01(v) * Steps) / Steps;

        /// <summary>RGBA 각 6비트를 하나의 정수로</summary>
        public static int Pack(Color c)
        {
            int R(float v) => Mathf.RoundToInt(Mathf.Clamp01(v) * Steps);
            return R(c.r) | (R(c.g) << 6) | (R(c.b) << 12) | (R(c.a) << 18);
        }

        /// <summary>원본 머티리얼을 color로 칠한 공유 머티리얼</summary>
        public static Material Get(Material baseMat, Color color)
        {
            if (!baseMat) return null;
            baseMat = BaseOf(baseMat);
            var key = (baseMat.GetInstanceID(), Pack(color));
            if (_byKey.TryGetValue(key, out var m) && m) return m;
            var q = Quantize(color);
            m = new Material(baseMat) { name = baseMat.name + " (tint)" };
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, q);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, q);
            _byKey[key] = m;
            _baseOf[m] = baseMat;
            return m;
        }

        /// <summary>렌더러를 color로 칠한다. 이미 칠한 렌더러면 원본 머티리얼에서 다시 고른다</summary>
        public static void Apply(Renderer r, Color color)
        {
            if (!r) return;
            var current = r.sharedMaterial;
            if (!current) return;
            var m = Get(current, color);
            if (m && r.sharedMaterial != m) r.sharedMaterial = m;
        }

        /// <summary>색 머티리얼이면 그 원본, 아니면 그대로</summary>
        public static Material BaseOf(Material m) => m && _baseOf.TryGetValue(m, out var b) && b ? b : m;
    }
}
