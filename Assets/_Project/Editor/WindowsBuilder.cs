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
    /// 상단 메뉴 Dragon Recipe에서 Windows용 실행 파일(exe)을 뽑는다.
    /// 결과물은 Builds/Windows/DragonRecipe_날짜_시각_커밋/ 폴더 (DragonRecipe.exe와 함께 쓰는 파일들, 폴더째 옮겨야 실행된다).
    /// git에는 올라가지 않는다.
    /// 에디터 없이: Tools/build-exe.ps1 (BuildExeBatch를 -executeMethod로 부르고, 폴더를 같은 이름의 .zip으로도 묶는다)
    /// </summary>
    public static class WindowsBuilder
    {
        const string OutputDir = "Builds/Windows";
        const string ExeName = "DragonRecipe.exe";

        [MenuItem("Dragon Recipe/Build Windows exe", priority = 110)]
        public static void BuildExe()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64 &&
                !EditorUtility.DisplayDialog("Windows 빌드", "지금 플랫폼이 Windows가 아니라서 전환해야 합니다 (처음 한 번은 다시 임포트하느라 오래 걸립니다).\n" +
                                             "에디터를 계속 쓰려면 Tools/build-exe.ps1 -Background 로 복사본에서 빌드할 수 있습니다.", "전환하고 빌드", "취소"))
                return;
            var path = Build(out var error);
            if (path == null)
            {
                if (error != null) EditorUtility.DisplayDialog("Windows 빌드", error, "확인");
                return;
            }
            EditorUtility.RevealInFinder(path);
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
