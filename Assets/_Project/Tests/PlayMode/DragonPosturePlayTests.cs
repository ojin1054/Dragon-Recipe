using System.Collections;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DragonRecipe.Tests
{
    /// <summary>날며 선회하면 고개가 도는 쪽을 보고 꼬리가 안쪽으로 휜다. 앉으면 원래대로</summary>
    public class DragonPosturePlayTests
    {
        [UnityTest]
        public IEnumerator Turning_HeadLooksIntoTheTurn_TailCurls_AndSittingResets()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            for (int i = 0; i < 5; i++) yield return null;
            var session = Object.FindFirstObjectByType<FlightSession>();
            var dragon = session.dragon;
            var posture = dragon.GetComponent<DragonPosture>();
            Assert.IsNotNull(posture, "드래곤에 몸 자세가 붙어야 함");
            yield return new WaitForSeconds(0.6f);
            var model = dragon.transform.Find("Model");
            var head = model.Find("Head");
            var headRest = head.localPosition;
            var restRot = head.localRotation;
            Assert.AreEqual(Vector3.zero, posture.HeadAngles, "앉아 있으면 고개는 그대로");
            var rootBoneRest = model.GetComponent<DragonSoftBody>().BonesOf("TailPivot")[1].localRotation;

            session.enabled = false;
            dragon.Launch();
            dragon.Model.Reset(new Vector3(0f, 80f, 200f), 0f, 16f);
            dragon.GetComponent<Rigidbody>().position = dragon.Model.Position;
            dragon.transform.position = dragon.Model.Position;
            typeof(DragonFlightController).GetProperty("IsFlying").SetValue(dragon, true);
            // 오른쪽으로 크게 돈다
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                dragon.Model.Yaw += 90f * Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(dragon.IsFlying);
            Assert.Greater(posture.HeadAngles.y, 8f, "도는 쪽(오른쪽)을 보지 않음");
            Assert.Less(posture.TailBend.y, -5f, "꼬리가 선회 안쪽으로 휘지 않음");
            Assert.Greater(Quaternion.Angle(restRot, head.localRotation), 5f, "머리 모델이 돌지 않음");
            // 꼬리: 뼈 12개가 마디마다 조금씩 나눠 꺾여 활처럼 휜다 (한 마디에서 꺾이지 않게)
            var soft = model.GetComponent<DragonSoftBody>();
            Assert.Less(soft.tailCurl.y, -5f, "꼬리가 선회 안쪽으로 휘지 않음");
            var bones = soft.BonesOf("TailPivot");
            Assert.AreEqual(13, bones.Length, "꼬리 뼈 12개 (점 13개)");
            // 뿌리는 제자리: 꼬리 뿌리(TailPivot)는 돌지 않고, 첫 마디도 몸에 붙은 그대로다
            var tailPivot = model.Find("TailPivot");
            Assert.Less(Quaternion.Angle(Quaternion.identity, tailPivot.localRotation), 0.01f, "꼬리 뿌리가 통째로 돔");
            Assert.Less(Quaternion.Angle(rootBoneRest, bones[1].localRotation), 0.5f, "꼬리 첫 마디가 흔들림");
            float total = 0f, biggest = 0f;
            for (int i = 2; i < bones.Length - 1; i++)
            {
                var a1 = bones[i].position - bones[i - 1].position;
                var a2 = bones[i + 1].position - bones[i].position;
                float ang = Vector3.Angle(a1, a2);
                total += ang;
                biggest = Mathf.Max(biggest, ang);
            }
            Assert.Greater(total, 5f, "꼬리가 휘지 않음");
            Assert.Less(biggest, total * 0.45f, $"한 마디에서 꺾임 (가장 큰 꺾임 {biggest:0.0}도 / 전체 {total:0.0}도)");

            // 내려앉으면(날지 않으면) 고개가 원래 자리로 돌아온다
            typeof(DragonFlightController).GetProperty("IsFlying").SetValue(dragon, false);
            yield return new WaitForSeconds(1.5f);
            Assert.Less((head.localPosition - headRest).magnitude, 0.01f, "앉았는데 머리가 제자리로 안 돌아옴");
            Assert.Less(Quaternion.Angle(restRot, head.localRotation), 0.5f);
        }

        [UnityTest]
        public IEnumerator Tail_SwaysLikeACat_AndStreamsBehind_WhenDiving()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            for (int i = 0; i < 5; i++) yield return null;
            var session = Object.FindFirstObjectByType<FlightSession>();
            var dragon = session.dragon;
            var model = dragon.transform.Find("Model");
            yield return new WaitForSeconds(0.8f);
            var soft = model.GetComponent<DragonSoftBody>();
            var bones = soft.BonesOf("TailPivot");
            Assert.IsNotNull(bones, "꼬리 뼈가 없음");
            var tip = bones[bones.Length - 1];
            var root = bones[1];

            // 앉아 있어도 꼬리 끝이 좌우로 살랑살랑 (뿌리는 제자리)
            float minX = float.MaxValue, maxX = float.MinValue;
            int maxWiggles = 0;
            var rootStart = model.InverseTransformPoint(root.position);
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                var p = model.InverseTransformPoint(tip.position);
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
                Assert.Less((model.InverseTransformPoint(root.position) - rootStart).magnitude, 0.01f, "꼬리 뿌리가 움직임");
                maxWiggles = Mathf.Max(maxWiggles, Wiggles(model, bones));
                yield return null;
            }
            Assert.Greater(maxX - minX, 0.15f, $"꼬리 끝이 살랑이지 않음 (좌우 {maxX - minX:0.00} m)");
            Assert.LessOrEqual(maxWiggles, 2, $"꼬리가 짧은 간격으로 구불거림 (좌우로 꺾이는 방향이 {maxWiggles}번 바뀜)");

            // 기수를 내려 급강하: 꼬리는 진행 반대쪽(위·뒤)으로 곧게 흐른다
            session.enabled = false;
            dragon.Launch();
            dragon.Model.Reset(new Vector3(0f, 300f, 200f), 0f, 30f);
            dragon.GetComponent<Rigidbody>().position = dragon.Model.Position;
            dragon.transform.position = dragon.Model.Position;
            typeof(DragonFlightController).GetProperty("IsFlying").SetValue(dragon, true);
            float worst = 0f;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                dragon.Model.Pitch = -60f;
                yield return null;
                if (t < 1f) continue;
                var v = dragon.Model.Velocity;
                var along = tip.position - root.position;
                worst = Mathf.Max(worst, Vector3.Angle(along, -v));
            }
            Assert.Less(worst, 30f, $"급강하하는데 꼬리가 진행 반대쪽으로 흐르지 않음 ({worst:0}도 어긋남)");
        }

        /// <summary>꼬리를 위에서 봤을 때 좌우로 꺾이는 방향이 몇 번 바뀌는지 (뱀처럼 길게 휘면 0~2번)</summary>
        static int Wiggles(Transform model, Transform[] bones)
        {
            int flips = 0;
            float last = 0f;
            for (int i = 2; i < bones.Length - 1; i++)
            {
                var a = model.InverseTransformVector(bones[i].position - bones[i - 1].position);
                var b = model.InverseTransformVector(bones[i + 1].position - bones[i].position);
                float turn = Vector2.SignedAngle(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                if (Mathf.Abs(turn) < 0.8f) continue;
                if (last != 0f && Mathf.Sign(turn) != Mathf.Sign(last)) flips++;
                last = turn;
            }
            return flips;
        }
    }
}
