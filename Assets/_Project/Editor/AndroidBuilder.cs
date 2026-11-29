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
    /// 상단 메뉴 Dragon Recipe에서 안드로이드 APK를 바로 뽑는다.
    /// 결과물은 프로젝트 폴더의 Builds/Android/ 아래에 생긴다 (git에는 올라가지 않음).
    /// 파일 이름에 날짜와 커밋을 붙인다: DragonRecipe_20261129_2130_0a875e4.apk
    ///
    /// 자동화:
    /// - 에디터 메뉴 "Build APK + 드라이브 업로드": 빌드 후 Tools/upload-apk.ps1로 구글 드라이브에 올린다
    /// - 에디터 없이: Tools/build-apk.ps1 (BuildApkBatch를 -executeMethod로 부른다)
    /// </summary>
    public static class AndroidBuilder
    {
        const string OutputDir = "Builds/Android";
        const string UploadScript = "Tools/upload-apk.ps1";
        const string BuildScript = "Tools/build-apk.ps1";

        [MenuItem("Dragon Recipe/Build Android APK", priority = 100)]
        public static void BuildApk()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var path = Build(out var error);
            if (path == null)
            {
                if (error != null) EditorUtility.DisplayDialog("APK 빌드", error, "확인");
                return;
            }
            EditorUtility.RevealInFinder(path);
        }

        [MenuItem("Dragon Recipe/Build APK + 드라이브 업로드", priority = 101)]
        public static void BuildAndUpload()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var path = Build(out var error);
            if (path == null)
            {
                if (error != null) EditorUtility.DisplayDialog("APK 빌드", error, "확인");
                return;
            }
            // 업로드는 따로 뜨는 PowerShell 창에서 한다 (에디터를 붙잡지 않게)
            var script = Path.GetFullPath(UploadScript);
            if (!File.Exists(script))
            {
                EditorUtility.DisplayDialog("업로드", $"업로드 스크립트가 없습니다: {script}", "확인");
                return;
            }
            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Apk \"{Path.GetFullPath(path)}\" -Pause",
                UseShellExecute = true,
            });
        }

        /// <summary>
        /// 뒤에서 빌드 + 업로드: 프로젝트 복사본으로 빌드하니 에디터는 계속 쓸 수 있다. 끝나면 작업 표시줄 알림.
        /// </summary>
        [MenuItem("Dragon Recipe/백그라운드 빌드 + 드라이브 업로드", priority = 102)]
        public static void BuildInBackground()
        {
            // 복사본은 디스크의 파일을 가져가니 먼저 저장한다
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.SaveAssets();
            var script = Path.GetFullPath(BuildScript);
            if (!File.Exists(script))
            {
                EditorUtility.DisplayDialog("백그라운드 빌드", $"빌드 스크립트가 없습니다: {script}", "확인");
                return;
            }
            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\" -Mirror -Notify",
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            Debug.Log($"[AndroidBuilder] 백그라운드 빌드를 시작했습니다. 끝나면 알림이 뜹니다. 기록: {Path.GetFullPath(Path.Combine(OutputDir, "background.log"))}");
        }

        /// <summary>
        /// 에디터 없이 빌드할 때 (-batchmode -executeMethod). 성공하면 0, 실패하면 1로 끝낸다.
        /// 만든 APK 경로는 로그에 "[AndroidBuilder] APK=" 로 남는다.
        /// </summary>
        public static void BuildApkBatch()
        {
            string path = null;
            string error = null;
            try { path = Build(out error); }
            catch (Exception e) { error = e.ToString(); }
            if (path != null) Debug.Log($"[AndroidBuilder] APK={Path.GetFullPath(path)}");
            else Debug.LogError($"[AndroidBuilder] 빌드 실패: {error}");
            EditorApplication.Exit(path != null ? 0 : 1);
        }

        /// <summary>
        /// 이전 빌드가 남긴 Gradle·Burst 출력 폴더를 지운다.
        /// 남아 있으면 Gradle·Burst가 그 폴더를 지우다 AccessDenied / Unable to delete로 실패할 때가 있다
        /// 빌드마다 다시 만드는 출력이라 지워도 된다. 못 지우면 그대로 빌드한다.
        /// 원인: 이 프로젝트의 Library·Temp 폴더들에 '읽기 전용' 속성이 붙어 있으면 Gradle(Java)·Burst·.NET이 폴더를 못 지운다.
        /// 그래서 먼저 빌드 폴더 아래 모든 폴더의 읽기 전용을 푼다.
        /// </summary>
        static void ClearStaleGradleLibs()
        {
            int cleared = 0;
            foreach (var root in new[] { "Library/Bee/Android", "Temp" })
            {
                if (!Directory.Exists(root)) continue;
                try
                {
                    foreach (var d in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories).Prepend(root))
                    {
                        var info = new DirectoryInfo(d);
                        if ((info.Attributes & FileAttributes.ReadOnly) == 0) continue;
                        info.Attributes &= ~FileAttributes.ReadOnly;
                        cleared++;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[AndroidBuilder] 읽기 전용을 다 풀지 못했습니다: {root} {e.Message}");
                }
            }
            if (cleared > 0) Debug.Log($"[AndroidBuilder] 빌드 폴더 {cleared}개의 읽기 전용을 풀었습니다.");

            string[] dirs =
            {
                // Gradle 출력 전체: 남은 폴더(arm64-v8a, packageRelease/tmp 등)를 못 지워 실패하는 일이 잦다
                "Library/Bee/Android/Prj/IL2CPP/Gradle/unityLibrary/build",
                "Library/Bee/Android/Prj/IL2CPP/Gradle/launcher/build",
                "Temp/BurstOutput", // Burst도 tempburstlibs/arm64-v8a를 못 지워 실패할 때가 있다
            };
            foreach (var dir in dirs)
            {
                try
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                        File.SetAttributes(f, FileAttributes.Normal);
                    Directory.Delete(dir, true);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[AndroidBuilder] 이전 빌드 캐시를 지우지 못했습니다 (빌드는 계속): {dir} {e.Message}");
                }
            }
        }

        /// <summary>APK를 뽑는다. 성공하면 경로, 실패하면 null과 이유</summary>
        static string Build(out string error)
        {
            error = null;
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                error = "빌드에 켜진 씬이 없습니다.";
                return null;
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
            {
                error = "Android로 전환하지 못했습니다.\nUnity Hub에서 Android Build Support 모듈이 설치됐는지 확인하세요.";
                return null;
            }

            // APK로 뽑는다 (Google Play용 AAB가 아님)
            EditorUserBuildSettings.buildAppBundle = false;

            Directory.CreateDirectory(OutputDir);
            var path = Path.Combine(OutputDir, FileName());
            ClearStaleGradleLibs();

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            });
            var summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[AndroidBuilder] APK 빌드 실패: {summary.result}, 오류 {summary.totalErrors}개. Console 창을 확인하세요.");
                error = $"빌드 실패: {summary.result}, 오류 {summary.totalErrors}개. Console 창을 확인하세요.";
                return null;
            }

            var mb = summary.totalSize / (1024f * 1024f);
            Debug.Log($"[AndroidBuilder] APK 빌드 완료: {Path.GetFullPath(path)} ({mb:0.0} MB, {summary.totalTime:mm\\:ss})");
            return path;
        }

        /// <summary>DragonRecipe_날짜_시각_커밋.apk (git이 없으면 커밋은 뺀다)</summary>
        static string FileName()
        {
            var name = $"DragonRecipe_{DateTime.Now:yyyyMMdd_HHmm}";
            // 복사본에서 빌드할 때는 .git이 없어서 스크립트가 넘겨 준다
            var commit = Environment.GetEnvironmentVariable("DRAGON_COMMIT");
            if (string.IsNullOrWhiteSpace(commit)) commit = GitShortHash();
            else commit = commit.Trim();
            if (!string.IsNullOrEmpty(commit)) name += "_" + commit;
            return name + ".apk";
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
