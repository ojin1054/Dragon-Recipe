using System.Collections;
using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DragonRecipe.Tests
{
    /// <summary>꼬리·날개에 실행 중에 뼈가 붙고, 앉아 있으면 날개를 접는다</summary>
    public class SoftBodyPlayTests
    {
        [UnityTest]
        public IEnumerator FlightDragon_GetsBendyTailAndWings()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            for (int i = 0; i < 3; i++) yield return null;
            var visual = Object.FindFirstObjectByType<DragonVisual>();
            Assert.IsNotNull(visual);
            var soft = visual.body.GetComponent<DragonSoftBody>();
            Assert.IsNotNull(soft, "드래곤 모델에 DragonSoftBody가 붙어야 함");
            Assert.AreEqual(3, soft.ActiveChains, "꼬리, 왼날개, 오른날개");
            Assert.IsTrue(soft.HasWings);
            Assert.AreEqual(BirdWing.PointCount, soft.BonesOf("WingL").Length, "새 날개 뼈대: 위팔, 아래팔, 손목에서 세 갈래, 팔꿈치 깃대, 몸에 고정된 뿌리 (마디 11개)");

            var tail = visual.body.Find("TailPivot");
            var skinned = tail.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.Greater(skinned.Length, 0, "꼬리를 휘는 메시로 바꿔야 함");
            foreach (var r in tail.GetComponentsInChildren<MeshRenderer>())
                if (r.sharedMaterial && r.sharedMaterial.name.StartsWith("M_Dragon") && r.enabled)
                    Assert.IsTrue(r.forceRenderingOff, $"원래 메시({r.name})는 숨겨야 함 (두 번 그려짐)");

            bool flying = visual.controller && visual.controller.IsFlying;
            Assert.AreEqual(flying ? 0f : 1f, soft.wingFold, "단계에 맞는 휴식 자세, 비행 중에는 활공 자세");
        }

        [UnityTest]
        public IEnumerator StrokeMovesTheUpperArmAndBendsTheTipAroundAFixedAttachment()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            yield return null;
            var visual = Object.FindFirstObjectByType<DragonVisual>();
            var soft = visual.body.GetComponent<DragonSoftBody>();
            visual.enabled = false;
            soft.wingFold = 0f;
            yield return new WaitForSeconds(.6f);
            var bones = soft.BonesOf("WingR");
            var arm = bones[BirdWing.Elbow];
            var attachment = bones[BirdWing.RootBack];
            var tip = bones[BirdWing.Tip];
            Vector3 attachedAt = attachment.localPosition;
            Quaternion restTip = tip.localRotation;
            soft.shoulderStroke = 30f;
            soft.flapVelocity = 240f;
            yield return new WaitForSeconds(.24f);
            float high = arm.localPosition.y;
            Assert.Greater(Quaternion.Angle(restTip, tip.localRotation), 2f);
            soft.shoulderStroke = -30f;
            soft.flapVelocity = -240f;
            yield return new WaitForSeconds(.24f);
            Assert.Greater(high - arm.localPosition.y, .01f);
            Assert.AreEqual(attachedAt, attachment.localPosition);
        }

        [UnityTest]
        public IEnumerator BankEntryAndRecoveryMoveOppositeShoulders()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            yield return null;
            var visual = Object.FindFirstObjectByType<DragonVisual>();
            var dragon = visual.controller;
            dragon.Launch();
            Assert.IsTrue(dragon.IsFlying);
            dragon.enabled = false; // Keep the flight model at the requested bank for each sample.
            yield return new WaitForSeconds(.8f);
            var soft = visual.body.GetComponent<DragonSoftBody>();
            var left = soft.BonesOf("WingL")[BirdWing.Elbow];
            var right = soft.BonesOf("WingR")[BirdWing.Elbow];
            float neutral = right.localPosition.y - left.localPosition.y;
            foreach (float direction in new[] { 1f, -1f })
            {
                dragon.Model.Bank = direction * dragon.Model.Params.maxBank;
                yield return new WaitForSeconds(.18f);
                Assert.Less(direction * (right.localPosition.y - left.localPosition.y - neutral), -.005f);
                yield return new WaitForSeconds(.45f);
                dragon.Model.Bank = 0f;
                yield return new WaitForSeconds(.18f);
                Assert.Greater(direction * (right.localPosition.y - left.localPosition.y - neutral), .005f);
                yield return new WaitForSeconds(1.3f);
                Assert.AreEqual(neutral, right.localPosition.y - left.localPosition.y, .005f);
            }
        }

        [UnityTest]
        public IEnumerator Tail_LagsBehind_WhenTheRootSwings()
        {
            var root = new GameObject("SoftTest");
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            var pivot = new GameObject("TailPivot").transform;
            pivot.SetParent(model, false);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(cube.GetComponent<Collider>());
            cube.name = "Tail";
            cube.transform.SetParent(pivot, false);
            cube.transform.localPosition = new Vector3(0f, 0f, -1f);
            cube.transform.localScale = new Vector3(0.3f, 0.3f, 2f);
            var mat = new Material(cube.GetComponent<MeshRenderer>().sharedMaterial) { name = "M_DragonBody" };
            cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var soft = model.gameObject.AddComponent<DragonSoftBody>();
            yield return null;
            yield return null;
            Assert.AreEqual(1, soft.ActiveChains);
            var tip = pivot.Find("SoftBone_0");
            Assert.IsNotNull(tip);
            while (tip.childCount > 0 && tip.GetChild(0).name.StartsWith("SoftBone")) tip = tip.GetChild(0);

            // 뿌리를 홱 돌리면 끝 뼈는 바로 따라 돌지 않는다
            pivot.localRotation = Quaternion.Euler(0f, 60f, 0f);
            yield return null;
            var restDir = pivot.TransformDirection(Vector3.back);
            var tipDir = (tip.position - pivot.position).normalized;
            Assert.Greater(Vector3.Angle(restDir, tipDir), 3f, "꼬리 끝이 한 박자 늦게 따라와야 함");

            Object.Destroy(root);
            Object.Destroy(mat);
        }
    }
}
