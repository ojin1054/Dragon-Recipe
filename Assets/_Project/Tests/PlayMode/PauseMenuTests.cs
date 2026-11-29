using System.Collections;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DragonRecipe.Tests
{
    /// <summary>일시정지 메뉴와 둥지 화면의 설정 (설정 → 조작/그래픽)</summary>
    public class PauseMenuTests
    {
        string _savePath;
        int _view, _quality;
        bool _shake, _invert;

        [SetUp]
        public void SetUp()
        {
            _view = GameOptions.ViewDistance;
            _quality = GameOptions.Quality;
            _shake = GameOptions.CameraShake;
            _invert = DragonInput.InvertPitchSetting;
            GameOptions.ResetDisplay();
            _savePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"dragon_menu_{System.Guid.NewGuid():N}.json");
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
            GameOptions.ViewDistance = _view;
            GameOptions.Quality = _quality;
            GameOptions.CameraShake = _shake;
            DragonInput.InvertPitchSetting = _invert;
        }

        [Test]
        public void FarClip_FollowsTheViewDistance()
        {
            float normal = MobilePerformance.FarFor(true, 600f, 1f);
            Assert.AreEqual(650f, normal, 0.01f, "보통: 안개 끝 조금 너머 (예전과 같음)");
            Assert.Greater(MobilePerformance.FarFor(true, 600f, 2f), normal);
            Assert.Less(MobilePerformance.FarFor(true, 600f, 0.7f), normal);
        }

        [UnityTest]
        public IEnumerator Settings_HaveDepth_AndBackStepsOut()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            yield return null;
            var menu = Object.FindFirstObjectByType<PauseMenu>();
            Assert.IsNotNull(menu.SettingsButton, "설정 버튼이 없음");
            var s = menu.Settings;

            GamePause.Set(true);
            Assert.AreEqual(0, menu.Depth);
            Assert.IsTrue(menu.resumeButton.gameObject.activeInHierarchy);
            Assert.IsFalse(s.InvertButton.gameObject.activeInHierarchy, "상/하 반전은 설정 → 조작 안에");

            menu.SettingsButton.onClick.Invoke();
            Assert.AreEqual(1, menu.Depth);
            Assert.IsFalse(menu.resumeButton.gameObject.activeInHierarchy);

            s.ControlsButton.onClick.Invoke();
            Assert.AreEqual(2, menu.Depth);
            Assert.IsTrue(s.InvertButton.gameObject.activeInHierarchy);
            s.InvertButton.onClick.Invoke();
            Assert.AreEqual(!_invert, DragonInput.InvertPitchSetting);

            // 조이스틱 → 뒤로 → 조작 화면
            s.StickButton.onClick.Invoke();
            Assert.IsTrue(s.StickPanel.IsOpen);
            Assert.IsTrue(menu.PressBack());
            Assert.IsFalse(s.StickPanel.IsOpen);
            Assert.IsTrue(s.InvertButton.gameObject.activeInHierarchy);

            Assert.IsTrue(menu.PressBack());
            Assert.AreEqual(1, menu.Depth);
            Assert.IsTrue(menu.PressBack());
            Assert.AreEqual(0, menu.Depth);
            Assert.IsTrue(menu.resumeButton.gameObject.activeInHierarchy);
            Assert.IsFalse(menu.PressBack(), "첫 화면에서 뒤로 = 게임 종료 팝업");
        }

        [UnityTest]
        public IEnumerator Graphics_ViewDistanceAndQuality_ApplyRightAway()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            yield return null;
            var menu = Object.FindFirstObjectByType<PauseMenu>();
            var s = menu.Settings;
            float fog = RenderSettings.fogEndDistance;
            float far = Camera.main.farClipPlane;

            GamePause.Set(true);
            menu.SettingsButton.onClick.Invoke();
            s.GraphicsButton.onClick.Invoke();
            s.ViewMore.onClick.Invoke();
            Assert.AreEqual(GameOptions.DefaultViewDistance + 1, GameOptions.ViewDistance);
            Assert.Greater(RenderSettings.fogEndDistance, fog + 1f, "안개가 멀어져야 함");
            Assert.Greater(Camera.main.farClipPlane, far + 1f, "카메라가 더 멀리 그려야 함");
            s.ViewLess.onClick.Invoke();
            s.ViewLess.onClick.Invoke();
            Assert.Less(RenderSettings.fogEndDistance, fog - 1f);

            float normalScale = GraphicsQuality.CurrentRenderScale;
            Assert.Greater(GraphicsQuality.CurrentShadowDistance, 0f, "보통: 그림자 있음");
            s.QualityLess.onClick.Invoke();
            Assert.AreEqual(GameOptions.QualityLow, GameOptions.Quality);
            Assert.Less(GraphicsQuality.CurrentRenderScale, normalScale, "저사양: 해상도를 낮춘다");
            Assert.AreEqual(0f, GraphicsQuality.CurrentShadowDistance, "저사양: 그림자 끔");

            GamePause.Set(false);
            Assert.AreEqual(0, menu.Depth, "메뉴를 닫으면 첫 화면으로");
        }

        [UnityTest]
        public IEnumerator Nest_GearButton_OpensTheSameSettings()
        {
            yield return SceneManager.LoadSceneAsync("Nest");
            for (int i = 0; i < 4; i++) yield return null; // NestHudLayout은 한 프레임 기다렸다가 만든다
            var hud = Object.FindFirstObjectByType<NestHudLayout>();
            Assert.IsNotNull(hud);
            var gear = hud.transform.Find("NestHud/SettingsButton");
            Assert.IsNotNull(gear, "둥지 화면에 설정 버튼이 없음");
            var settings = hud.GetComponentInChildren<SettingsMenu>(true);
            Assert.IsNotNull(settings);

            gear.GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, settings.Depth);
            settings.GraphicsButton.onClick.Invoke();
            Assert.AreEqual(2, settings.Depth);
            settings.QualityMore.onClick.Invoke();
            Assert.AreEqual(GameOptions.QualityHigh, GameOptions.Quality);

            Assert.IsTrue(hud.PressBack(), "뒤로가기 한 번 = 설정으로");
            Assert.AreEqual(1, settings.Depth);
            Assert.IsTrue(hud.PressBack());
            Assert.IsFalse(settings.IsOpen, "설정에서 뒤로 = 닫힘");
        }
    }
}
