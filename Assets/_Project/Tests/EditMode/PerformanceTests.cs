using DragonRecipe.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class PerformanceTests
    {
        [Test]
        public void TintKey_SameForNearlySameColors_DifferentForDistinctOnes()
        {
            var a = new Color(0.5f, 0.3f, 0.2f);
            var nearly = new Color(0.5004f, 0.3003f, 0.2002f);
            Assert.AreEqual(TintCache.Pack(a), TintCache.Pack(nearly));
            Assert.AreNotEqual(TintCache.Pack(a), TintCache.Pack(new Color(0.55f, 0.3f, 0.2f)));
            Assert.AreNotEqual(TintCache.Pack(Color.red), TintCache.Pack(Color.green));
        }

        [Test]
        public void TintLerp_KeysStayBounded()
        {
            // 활 시위 끝처럼 매 프레임 조금씩 바뀌는 색도 머티리얼이 끝없이 늘지 않는다
            var keys = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i <= 1000; i++)
                keys.Add(TintCache.Pack(Color.Lerp(new Color(0.55f, 0.55f, 0.6f), new Color(1f, 0.12f, 0.08f), i / 1000f)));
            // 채널마다 많아야 64단계씩 바뀌므로 세 채널을 합쳐도 그 합을 넘지 않는다
            Assert.LessOrEqual(keys.Count, 3 * TintCache.Steps + 1);
        }

        [Test]
        public void Quantize_StaysClose()
        {
            var c = new Color(0.123f, 0.456f, 0.789f, 1f);
            var q = TintCache.Quantize(c);
            Assert.Less(Mathf.Abs(q.r - c.r), 0.5f / TintCache.Steps + 1e-4f);
            Assert.Less(Mathf.Abs(q.g - c.g), 0.5f / TintCache.Steps + 1e-4f);
            Assert.Less(Mathf.Abs(q.b - c.b), 0.5f / TintCache.Steps + 1e-4f);
            Assert.AreEqual(1f, q.a);
        }

        [Test]
        public void Tint_SharesOneMaterialPerColor_AndRepaintsFromOriginal()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var baseMat = new Material(shader) { name = "TintTestBase" };
            var a = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
            try
            {
                a.sharedMaterial = baseMat;
                b.sharedMaterial = baseMat;
                TintCache.Apply(a, Color.red);
                TintCache.Apply(b, Color.red);
                Assert.AreSame(a.sharedMaterial, b.sharedMaterial, "같은 색이면 같은 머티리얼");
                Assert.AreNotSame(baseMat, a.sharedMaterial, "원본은 그대로 둔다");

                TintCache.Apply(a, Color.blue); // 빨강으로 칠한 것을 다시 칠함
                Assert.AreSame(baseMat, TintCache.BaseOf(a.sharedMaterial), "다시 칠해도 원본에서 시작");
                Assert.AreNotSame(a.sharedMaterial, b.sharedMaterial);
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }

        [Test]
        public void WorldBatcher_SkipsScriptedSubtrees()
        {
            var world = new GameObject(WorldBatcher.RootName);
            try
            {
                var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rock.transform.SetParent(world.transform);
                var pen = new GameObject("Pen");
                pen.transform.SetParent(world.transform);
                pen.AddComponent<WorldBatcher>(); // 아무 스크립트: 이 아래는 움직일 수 있다
                var animal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                animal.transform.SetParent(pen.transform);

                var list = WorldBatcher.Collect(world.transform);
                Assert.Contains(rock, list);
                Assert.IsFalse(list.Contains(animal));
            }
            finally
            {
                Object.DestroyImmediate(world);
            }
        }
    }
}
