using System.Collections;
using DragonRecipe.Care;
using DragonRecipe.Tribes;
using DragonRecipe.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace DragonRecipe.Tests
{
    /// <summary>R-355: 종족 호감도 UI는 둥지 HUD 캔버스에 붙어, 씬을 불러오는 동안 로딩 화면 위에 보이지 않는다</summary>
    public class TribePanelPlacementTests
    {
        string _savePath;

        [SetUp]
        public void SetUp()
        {
            _savePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"dragon_tribe_ui_{System.Guid.NewGuid():N}.json");
            SaveSystem.PathOverride = _savePath;
            DragonCare.UnloadForTests();
        }

        [TearDown]
        public void TearDown()
        {
            DragonCare.UnloadForTests();
            SaveSystem.PathOverride = null;
            if (System.IO.File.Exists(_savePath)) System.IO.File.Delete(_savePath);
        }

        [UnityTest]
        public IEnumerator Affinity_StaysOnTheNestHud_WhileLoading()
        {
            LoadingScreen.Load("Nest");
            bool sawLoading = false;
            for (int i = 0; i < 600 && LoadingScreen.IsLoading; i++)
            {
                sawLoading = true;
                var panel = Object.FindAnyObjectByType<TribePanel>();
                if (panel)
                {
                    Assert.IsNull(panel.GetComponentInParent<LoadingScreen>(), "호감도가 로딩 화면 캔버스에 붙음");
                    // 앞 씬(비행)의 호감도는 씬이 바뀔 때까지 남아 있을 수 있다: 둥지 HUD가 생긴 뒤에만 비교한다
                    var nest = Object.FindAnyObjectByType<NestUI>();
                    if (nest) Assert.AreSame(nest.GetComponentInParent<Canvas>().rootCanvas, panel.GetComponentInParent<Canvas>().rootCanvas,
                        "둥지 HUD 캔버스에 붙어야 함");
                }
                yield return null;
            }
            Assert.IsTrue(sawLoading);
            Assert.IsNotNull(Object.FindAnyObjectByType<TribePanel>(), "다 불러오면 호감도가 보여야 함");
        }

        /// <summary>R-392: 로딩 화면이 덮여 있는 동안 키보드는 꺼져 있고, 걷히면 다시 켜진다</summary>
        [UnityTest]
        public IEnumerator Keyboard_IsOff_WhileLoading()
        {
            var kb = InputSystem.AddDevice<Keyboard>();
            try
            {
                LoadingScreen.Load("Nest");
                yield return null;
                bool sawLoading = false;
                for (int i = 0; i < 600 && LoadingScreen.IsLoading; i++)
                {
                    sawLoading = true;
                    // 걷히기 시작하면(아래 화면이 눌리기 시작하면) 입력도 돌아온다: 그 전까지만 본다
                    var group = Object.FindAnyObjectByType<LoadingScreen>().GetComponent<CanvasGroup>();
                    if (group.blocksRaycasts) Assert.IsFalse(kb.enabled, "로딩 중에 키보드가 켜져 있음");
                    yield return null;
                }
                Assert.IsTrue(sawLoading);
                Assert.IsTrue(kb.enabled, "로딩이 끝나면 키보드가 다시 켜져야 함");
            }
            finally
            {
                InputSystem.RemoveDevice(kb);
            }
        }
    }
}
