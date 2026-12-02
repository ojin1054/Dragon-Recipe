using System.Collections;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DragonRecipe.Tests
{
    /// <summary>발 애니메이션: 앉으면 그대로, 달리면 속보로 번갈아, 웅크려도 발은 땅에, 날면 접는다</summary>
    public class DragonLegsPlayTests
    {
        [UnityTest]
        public IEnumerator Legs_Trot_WhenRunning_StayPlanted_WhenCrouching_AndTuck_WhenFlying()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            for (int i = 0; i < 5; i++) yield return null;
            var session = Object.FindFirstObjectByType<FlightSession>();
            var dragon = session.dragon;
            var legs = dragon.GetComponent<DragonLegs>();
            Assert.IsNotNull(legs, "드래곤에 발 애니메이션이 붙어야 함");
            yield return new WaitForSeconds(0.7f); // 단계 모델이 붙고 다리를 다시 찾을 때까지
            Assert.GreaterOrEqual(legs.LegCount, 2, "앞발(ClawL/ClawR)을 찾아야 함");
            Assert.AreEqual(0f, legs.SwingOf("ClawL"), 0.5f, "앉아 있으면 다리는 그대로");
            float floor = LowestFoot(dragon.transform);

            // 달리기: 앞발 둘이 번갈아 앞뒤로 움직인다
            var p = dragon.Model.Params;
            float edge = dragon.RunUp.EdgeDistance;
            float yaw = session.nest.eulerAngles.y;
            bool alternated = false, moved = false;
            float nextTap = 0f;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                if (t >= nextTap) { dragon.RunUp.Tap(p); nextTap = t + 0.15f; }
                yield return null;
                if (dragon.IsFlying) break;
                float l = legs.SwingOf("ClawL"), r = legs.SwingOf("ClawR");
                if (Mathf.Abs(l) > 5f) moved = true;
                if (Mathf.Abs(l) > 4f && Mathf.Abs(r) > 4f && l * r < 0f) alternated = true;
            }
            Assert.IsTrue(moved, "달리는데 다리가 움직이지 않음");
            Assert.IsTrue(alternated, "앞발 둘이 번갈아 움직이지 않음");

            // 웅크리기: 몸은 내려가도 발끝은 땅에 묻히지 않는다 (버튼을 안 누르고 있으면 바로 뛰므로 세션은 멈춘다)
            session.enabled = false;
            dragon.Park(session.nest.position, yaw, edge);
            yield return null;
            var run = dragon.RunUp;
            typeof(RunUpModel).GetProperty("Started").SetValue(run, true);
            typeof(RunUpModel).GetProperty("IsCrouching").SetValue(run, true);
            typeof(RunUpModel).GetProperty("CrouchTime").SetValue(run, p.crouchFullTime);
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(DragonVisualCrouch(dragon), 0.8f, "웅크리지 않음");
            Assert.GreaterOrEqual(LowestFoot(dragon.transform), floor - 0.05f, "웅크릴 때 발이 땅에 묻힘");

            // 날기: 뒷발(없으면 앞발)을 뒤로 접는다
            dragon.Park(session.nest.position, yaw, edge);
            dragon.Launch();
            dragon.Model.Reset(new Vector3(0f, 60f, 200f), 0f, 14f);
            dragon.GetComponent<Rigidbody>().position = dragon.Model.Position;
            dragon.transform.position = dragon.Model.Position;
            typeof(DragonFlightController).GetProperty("IsFlying").SetValue(dragon, true);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(dragon.IsFlying);
            if (DragonRecipe.Care.DragonCare.IsLoaded && DragonRecipe.Care.DragonCare.State.stage == GrowthStage.Adult
                && DragonRecipe.Care.DragonCare.State.form != DragonRecipe.Care.DragonForm.None)
            {
                var model = dragon.transform.Find("Model");
                foreach (string name in new[] { "ClawL", "ClawR", "HindClawL", "HindClawR" })
                {
                    var toe = System.Array.Find(model.Find(name).GetComponentsInChildren<MeshFilter>(),
                        f => f.sharedMesh.name.EndsWith("_ivory") && f.GetComponent<MeshRenderer>().enabled);
                    Assert.IsNotNull(toe, name);
                    Assert.Less(legs.SwingOf(name), -15f);
                    foreach (var v in toe.sharedMesh.vertices)
                        Assert.Less(model.InverseTransformPoint(toe.transform.TransformPoint(v)).y, 0f, name);
                }
                yield break;
            }
            Assert.Less(legs.SwingOf("ClawL"), -35f, "날 때 앞발을 접지 않음");
            if (legs.LegCount >= 4) Assert.Less(legs.SwingOf("HindClawL"), -40f, "날 때 뒷발을 뒤로 뻗지 않음");
        }

        static float DragonVisualCrouch(DragonFlightController dragon) => dragon.GetComponent<DragonVisual>().CrouchAmount;

        /// <summary>발(앞발·뒷발) 메시의 가장 낮은 점</summary>
        static float LowestFoot(Transform dragon)
        {
            var model = dragon.Find("Model");
            float min = float.MaxValue;
            foreach (var name in new[] { "ClawL", "ClawR", "HindClawL", "HindClawR" })
            {
                var leg = model.Find(name);
                if (!leg) continue;
                foreach (var r in leg.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (!r.enabled) continue;
                    foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices)
                        min = Mathf.Min(min, r.transform.TransformPoint(v).y);
                }
            }
            return min;
        }
    }
}
