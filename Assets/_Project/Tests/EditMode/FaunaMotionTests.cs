using DragonRecipe.Food;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class FaunaMotionTests
    {
        [TestCase("deer", FaunaGait.Walk)]
        [TestCase("goblin", FaunaGait.Biped)]
        [TestCase("lotus_frog", FaunaGait.Hop)]
        [TestCase("crab", FaunaGait.Crab)]
        [TestCase("salmon", FaunaGait.Fish)]
        [TestCase("thunder_eel", FaunaGait.Eel)]
        public void ImportedCycleSharesOneRendererAndKeepsTheRestMesh(string id, FaunaGait expected)
        {
            var prefab = Resources.Load<GameObject>("Fauna/" + id);
            var motion = prefab.GetComponent<FaunaMotion>();
            Assert.AreEqual(expected, motion.gait);
            Assert.AreSame(prefab.GetComponent<MeshFilter>().sharedMesh, motion.rest);
            Assert.AreEqual(1, prefab.GetComponentsInChildren<Renderer>().Length);
            Assert.Greater(motion.poses.Length, 1);
            foreach (var pose in motion.poses)
            {
                Assert.IsNotNull(pose);
                Assert.AreEqual(motion.rest.vertexCount, pose.vertexCount);
                Assert.AreEqual(1, pose.subMeshCount);
            }
        }

        [Test]
        public void EnvironmentMeshesUsingTheSameImporterStayStatic()
        {
            var tree = Resources.Load<GameObject>("Landscape/WindTree");
            Assert.IsNull(tree.GetComponent<FaunaMotion>());
        }
    }
}
