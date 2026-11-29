using System.Collections;
using DragonRecipe.CameraRig;
using DragonRecipe.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DragonRecipe.Tests
{
    /// <summary>빠르게 날수록 커지는 속도감 연출</summary>
    public class SpeedJuiceTests
    {
        string _savePath;

        [SetUp]
        public void SetUp()
        {
            _savePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"dragon_juice_{System.Guid.NewGuid():N}.json");
            DragonRecipe.Care.SaveSystem.PathOverride = _savePath;
            DragonRecipe.Care.DragonCare.UnloadForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GamePause.Set(false);
            DragonRecipe.Care.DragonCare.UnloadForTests();
            DragonRecipe.Care.SaveSystem.PathOverride = null;
            if (System.IO.File.Exists(_savePath)) System.IO.File.Delete(_savePath);
        }

        /// <summary>seconds 동안 매 프레임 속도를 speed로 맞춘다 (땅에 닿지 않게 계속 띄움)</summary>
        static IEnumerator Fly(DragonRecipe.Flight.FlightModel model, float speed, float seconds, System.Action each = null)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                model.Position += Vector3.up * 2f;
                model.Speed = speed;
                model.VerticalSpeed = 0f;
                each?.Invoke();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Hatchling_NeverReachesSpeedTiers_GrownDragonsDo()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            yield return null;

            var session = Object.FindFirstObjectByType<FlightSession>();
            var follow = Object.FindFirstObjectByType<FollowCamera>();
            var juice = follow.GetComponent<SpeedJuice>();
            Assert.IsNotNull(juice, "카메라에 속도 연출이 붙지 않음");
            Assert.IsNotNull(juice.Streaks, "바람 줄기가 없음");
            Assert.AreEqual(0f, juice.Intensity, "이륙 전에는 연출 없음");

            typeof(FlightSession).GetMethod("Launch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(session, null);
            yield return null;
            var model = session.dragon.Model;
            var cam = follow.GetComponent<Camera>();
            float sonic = juice.tierSpeeds[juice.tierSpeeds.Length - 1];

            // ── 해츨링: 끝까지 내리꽂아도(133 km/h) 어떤 속도 단계에도 못 든다 ──
            float hatchTop = SpeedJuice.OwnTopSpeed(model.Params);
            Assert.Less(hatchTop, juice.tierSpeeds[0], "해츨링 최고 속도가 첫 속도 단계보다 느려야 함");
            Assert.AreEqual(0, juice.ReachableTiers(hatchTop));

            yield return Fly(model, hatchTop, 1f);
            Assert.AreEqual(0, juice.CurrentTier, "해츨링이 최고 속도에서 속도 단계에 듦");

            // 고리·연속 사냥 가속으로 소닉붐 속도를 넘겨도 마찬가지
            yield return Fly(model, sonic + 15f, 1f);
            Assert.AreEqual(0, juice.CurrentTier, "해츨링이 소닉붐 연출에 듦");
            Assert.AreEqual(0, juice.TierHits, "해츨링에게 '펑'이 터짐");
            Assert.Less(juice.Intensity, 0.3f, "해츨링의 속도 연출이 너무 셈");
            Assert.IsFalse(juice.LeftContrail && juice.LeftContrail.emitting, "해츨링에게 비행운이 나옴");

            // ── 내리꽂아 180 km/h까지 나는 드래곤: 첫 단계까지만 ──
            model.Params.maxSpeed = 30f;
            model.Params.diveMaxSpeedBonus = 20f;
            yield return Fly(model, sonic + 15f, 1f);
            Assert.AreEqual(1, juice.CurrentTier, "첫 속도 단계까지만");
            Assert.AreEqual(1, juice.TierHits);
            yield return Fly(model, 8f, 1.5f);
            Assert.AreEqual(0, juice.CurrentTier);
            float slowFov = cam.fieldOfView;

            // ── 드레이크 (수평 162, 내리꽂기 234 km/h): 내리꽂으면 소닉붐까지 ──
            model.Params.maxSpeed = 45f;
            model.Params.diveMaxSpeedBonus = 20f;
            Assert.AreEqual(juice.tierSpeeds.Length, juice.ReachableTiers(SpeedJuice.OwnTopSpeed(model.Params)), "드레이크도 소닉붐에 들 수 있어야 함");
            Assert.Less(model.Params.maxSpeed, sonic, "드레이크는 수평으로는 소닉붐에 못 닿아야 함 (내리꽂아야)");
            yield return Fly(model, sonic + 2f, 1f);
            Assert.AreEqual(juice.tierSpeeds.Length, juice.CurrentTier, "드레이크가 소닉붐에 들지 못함");
            yield return Fly(model, 8f, 1.5f);
            Assert.AreEqual(0, juice.CurrentTier);

            // ── 드래곤 (수평 216, 내리꽂기 300 km/h): 단계마다 '펑', 줄기·떨림·비행운 ──
            model.Params.maxSpeed = 60f;
            model.Params.diveMaxSpeedBonus = 23.4f;
            int hitsBefore = juice.TierHits;
            float maxPunch = 0f, maxShake = 0f;
            yield return Fly(model, 80f, 1.2f, () =>
            {
                maxPunch = Mathf.Max(maxPunch, follow.ExtraFov);
                maxShake = Mathf.Max(maxShake, follow.ShakeOffset.magnitude);
            });
            Assert.Greater(juice.Intensity, 0.9f, "최고 속도인데 연출이 약함");
            Assert.AreEqual(juice.tierSpeeds.Length, juice.CurrentTier, "성체가 초음속에 들지 못함");
            Assert.AreEqual(hitsBefore + juice.tierSpeeds.Length, juice.TierHits, "단계마다 한 번씩만 '펑'");
            Assert.Greater(maxPunch, 1f, "단계를 넘는 순간 시야각 펀치가 없음");
            Assert.Greater(maxShake, 0.01f, "빠른데 카메라가 떨리지 않음");
            Assert.Greater(juice.Streaks.emission.rateOverTime.constant, 10f, "빠른데 바람 줄기가 적음");
            Assert.Greater(juice.Streaks.particleCount, 0, "바람 줄기가 안 보임");
            Assert.IsNotNull(juice.LeftContrail, "날개 끝 비행운이 없음");
            Assert.IsTrue(juice.LeftContrail.emitting && juice.RightContrail.emitting, "빠른데 비행운이 안 나옴");
            Assert.Greater(cam.fieldOfView, slowFov, "빠를수록 시야각이 넓어져야 함");

            // 같은 속도를 유지하면 다시 '펑'하지 않는다
            int hits = juice.TierHits;
            yield return Fly(model, 80f, 0.3f);
            Assert.AreEqual(hits, juice.TierHits);

            // 느려지면 풀리고, 단계도 다시 열린다
            yield return Fly(model, 8f, 1.5f);
            Assert.Less(juice.Intensity, 0.05f, "느려졌는데 연출이 남아 있음");
            Assert.AreEqual(0, juice.CurrentTier);
            Assert.IsFalse(juice.LeftContrail.emitting, "느려졌는데 비행운이 계속 나옴");
        }
    }
}
