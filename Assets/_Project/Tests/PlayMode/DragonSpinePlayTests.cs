using System.Collections;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DragonRecipe.Tests
{
    /// <summary>몸통 뼈: 휘는 몸통 메시가 생기고, 선회하면 몸통이 휘며 앞뒤 부위가 따라간다. 앉으면 제자리</summary>
    public class DragonSpinePlayTests
    {
        [UnityTest]
        public IEnumerator Turning_BendsTheBody_AndCarriesFrontAndRearParts()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            for (int i = 0; i < 5; i++) yield return null;
            var session = Object.FindFirstObjectByType<FlightSession>();
            var dragon = session.dragon;
            var spine = dragon.GetComponent<DragonSpine>();
            Assert.IsNotNull(spine, "드래곤에 몸통 뼈가 붙어야 함");
            yield return new WaitForSeconds(1.2f); // 단계 모델이 붙고 다시 만들 때까지
            Assert.IsTrue(spine.Active, "몸통 뼈를 만들지 못함");
            var model = dragon.transform.Find("Model");
            var body = model.Find("Body");
            var skinned = body.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.Greater(skinned.Length, 0, "몸통을 휘는 메시로 바꿔야 함");
            foreach (var r in body.GetComponentsInChildren<MeshRenderer>())
                if (r.enabled && r.sharedMaterial && (r.sharedMaterial.name.StartsWith("M_Dragon") || r.sharedMaterial.name.StartsWith("Apricot_"))
                    && !r.transform.parent.name.StartsWith("Wound_") && !r.name.StartsWith("Wound_"))
                    Assert.IsTrue(r.forceRenderingOff, $"원래 몸통 메시({r.name})는 숨겨야 함 (두 번 그려짐)");
            Assert.AreEqual(Vector2.zero, spine.Bend, "앉아 있으면 곧게");

            var tail = model.Find("TailPivot");
            var tailRest = tail.localPosition;

            session.enabled = false;
            dragon.Launch();
            dragon.Model.Reset(new Vector3(0f, 80f, 200f), 0f, 16f);
            dragon.GetComponent<Rigidbody>().position = dragon.Model.Position;
            dragon.transform.position = dragon.Model.Position;
            typeof(DragonFlightController).GetProperty("IsFlying").SetValue(dragon, true);
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                dragon.Model.Yaw += 90f * Time.deltaTime;
                yield return null;
            }
            yield return new WaitForFixedUpdate(); // 몸통 휨이 부위에 얹혀 있을 때 (Update 전). Update와 LateUpdate 사이에는 빼 둔 상태
            Assert.Greater(spine.Bend.y, 4f, "오른쪽으로 도는데 몸통이 휘지 않음");
            Assert.Greater(Quaternion.Angle(Quaternion.identity, spine.BoneAt(3).localRotation), 1f, "가슴 뼈가 돌지 않음");
            // 꼬리 뿌리는 엉덩이를 따라 선회 안쪽(오른쪽)으로 옮겨 간다
            Assert.Greater(tail.localPosition.x - tailRest.x, 0.01f, "꼬리가 엉덩이를 따라가지 않음");

            // 앉으면 다시 곧게, 부위도 제자리
            typeof(DragonFlightController).GetProperty("IsFlying").SetValue(dragon, false);
            yield return new WaitForSeconds(2f);
            Assert.Less(spine.Bend.magnitude, 0.2f);
            Assert.Less((tail.localPosition - tailRest).magnitude, 0.01f, "앉았는데 꼬리가 제자리로 안 돌아옴");
        }
    }
}
