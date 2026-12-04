using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DragonRecipe.EditorTools
{
    /// <summary>
    /// 상단 메뉴 Dragon Recipe에서 Windows용 실행 파일(exe)을 뽑는다. 이 게임은 Steam(PC)용이라 본 플랫폼이 Windows다:
    /// 에디터는 늘 Windows로 두고, 테스트용 APK는 <see cref="AndroidBuilder"/>가 복사본에서 따로 빌드한다.
    /// 결과물은 Builds/Windows/DragonRecipe_날짜_시각_커밋/ 폴더 (DragonRecipe.exe와 함께 쓰는 파일들, 폴더째 옮겨야 실행된다).
    /// git에는 올라가지 않는다.
    /// 에디터 없이: Tools/build-exe.ps1 (BuildExeBatch를 -executeMethod로 부르고, 폴더를 같은 이름의 .zip으로도 묶는다)
    /// </summary>
    public static class WindowsBuilder
    {
        const string OutputDir = "Builds/Windows";
        const string ExeName = "DragonRecipe.exe";

        [MenuItem("Dragon Recipe/PC(Windows)로 전환", priority = 109)]
        public static void SwitchToPc()
        {
            ApplyPcSettings();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
        }

        [MenuItem("Dragon Recipe/PC(Windows)로 전환", true)]
        static bool CanSwitchToPc() => EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64;

        [MenuItem("Dragon Recipe/Build Windows exe", priority = 110)]
        public static void BuildExe()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var path = Build(out var error);
            if (path == null)
            {
                if (error != null) EditorUtility.DisplayDialog("Windows 빌드", error, "확인");
                return;
            }
            EditorUtility.RevealInFinder(path);
        }

        /// <summary>
        /// Steam PC 게임의 창·화면 설정. 처음에는 모니터 해상도의 전체 화면(창 테두리 없는 전체 화면)으로 뜨고,
        /// Alt+Enter로 창 모드로 바꾸면 1280×720 창이 되며 크기를 늘리고 줄일 수 있다. 두 번 실행해도 창이 하나만 뜬다.
        /// 빌드할 때마다 맞추니 ProjectSettings를 따로 고치지 않아도 된다.
        /// </summary>
        public static void ApplyPcSettings()
        {
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.forceSingleInstance = true;
        }

        /// <summary>
        /// 에디터 없이 빌드할 때 (-batchmode -executeMethod). 성공하면 0, 실패하면 1로 끝낸다.
        /// 만든 폴더 경로는 로그에 "[WindowsBuilder] DIR=" 로 남는다.
        /// </summary>
        public static void BuildExeBatch()
        {
            string path = null;
            string error = null;
            try { path = Build(out error); }
            catch (Exception e) { error = e.ToString(); }
            if (path != null) Debug.Log($"[WindowsBuilder] DIR={Path.GetFullPath(path)}");
            else Debug.LogError($"[WindowsBuilder] 빌드 실패: {error}");
            EditorApplication.Exit(path != null ? 0 : 1);
        }

        /// <summary>exe를 뽑는다. 성공하면 그 폴더 경로, 실패하면 null과 이유</summary>
        static string Build(out string error)
        {
            error = null;
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                error = "빌드에 켜진 씬이 없습니다.";
                return null;
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64 &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                error = "Windows로 전환하지 못했습니다.\nUnity Hub에서 Windows Build Support 모듈이 설치됐는지 확인하세요.";
                return null;
            }

            ApplyPcSettings();
            // 지난 빌드가 남긴 Burst 출력 폴더(읽기 전용이 붙으면 Burst가 못 지워 빌드가 실패한다)를 미리 정리
            AndroidBuilder.ClearStaleGradleLibs();
            var name = BuildName();
            var folder = Path.Combine(OutputDir, name);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(folder, ExeName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                error = $"빌드 실패: {summary.result}, 오류 {summary.totalErrors}개. Console 창을 확인하세요.";
                Debug.LogError($"[WindowsBuilder] {error}");
                return null;
            }

            // 디버그용 기호 폴더는 플레이에 필요 없고 크기만 크다
            foreach (var dir in Directory.GetDirectories(folder, "*_BurstDebugInformation_DoNotShip"))
                Directory.Delete(dir, true);

            var mb = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / (1024f * 1024f);
            Debug.Log($"[WindowsBuilder] exe 빌드 완료: {Path.GetFullPath(Path.Combine(folder, ExeName))} ({mb:0.0} MB, {summary.totalTime:mm\\:ss})");
            return folder;
        }

        /// <summary>DragonRecipe_날짜_시각_커밋 (git이 없으면 커밋은 뺀다)</summary>
        static string BuildName()
        {
            var name = $"DragonRecipe_{DateTime.Now:yyyyMMdd_HHmm}";
            // 복사본에서 빌드할 때는 .git이 없어서 스크립트가 넘겨 준다
            var commit = Environment.GetEnvironmentVariable("DRAGON_COMMIT");
            if (string.IsNullOrWhiteSpace(commit)) commit = GitShortHash();
            else commit = commit.Trim();
            if (!string.IsNullOrEmpty(commit)) name += "_" + commit;
            return name;
        }

        static string GitShortHash()
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = "rev-parse --short HEAD",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                if (p == null) return null;
                var s = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit(3000);
                return p.ExitCode == 0 ? s : null;
            }
            catch
            {
                return null;
            }
        }
    }
}
