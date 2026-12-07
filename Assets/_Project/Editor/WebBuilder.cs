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
    /// 링크로 공유해 브라우저에서 해 보는 테스트용 웹(WebGL) 빌드. 본 플랫폼은 Steam PC이고 이건 APK처럼 테스트 공유용이다.
    /// 메뉴는 Tools/build-web.ps1을 숨은 창에서 돌려 프로젝트 복사본(%LOCALAPPDATA%\DragonRecipeWeb, 늘 WebGL)에서 빌드한다:
    /// 에디터의 플랫폼(Windows)과 PC 설정은 그대로다. 웹 설정(PlayerSettings.WebGL)은 웹 빌드에만 쓰인다.
    /// 결과: Builds/Web/DragonRecipe_날짜_시각_커밋/ (index.html) 과 같은 이름의 .zip (itch.io에 그대로 올리는 파일)
    /// </summary>
    public static class WebBuilder
    {
        const string OutputDir = "Builds/Web";
        const string BuildScript = "Tools/build-web.ps1";

        [MenuItem("Dragon Recipe/Build Web (테스트 공유용)", priority = 111)]
        public static void BuildWeb()
        {
            // 복사본은 디스크의 파일을 가져가니 먼저 저장한다
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.SaveAssets();
            var script = Path.GetFullPath(BuildScript);
            if (!File.Exists(script))
            {
                EditorUtility.DisplayDialog("웹 빌드", $"빌드 스크립트가 없습니다: {script}", "확인");
                return;
            }
            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\" -Notify",
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            Debug.Log($"[WebBuilder] 웹 빌드를 뒤에서 시작했습니다. 끝나면 알림이 뜹니다. 결과: {Path.GetFullPath(OutputDir)} · " +
                      $"기록: {Path.GetFullPath(Path.Combine(OutputDir, "background.log"))}");
        }

        /// <summary>
        /// 웹 전용 설정. 어떤 서버에 올려도 열리게 gzip + 압축 풀기 대비(Decompression Fallback)를 켠다
        /// (itch.io·GitHub Pages처럼 압축 헤더를 못 붙이는 곳에서도 동작). 저장 파일(persistentDataPath)은 브라우저 저장소에 남는다.
        /// </summary>
        public static void ApplyWebSettings()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.template = "APPLICATION:Default";
            PlayerSettings.runInBackground = true;
        }

        /// <summary>
        /// 에디터 없이 빌드할 때 (-batchmode -buildTarget WebGL -executeMethod). 성공하면 0, 실패하면 1로 끝낸다.
        /// 만든 폴더 경로는 로그에 "[WebBuilder] DIR=" 로 남는다.
        /// </summary>
        public static void BuildWebBatch()
        {
            string path = null;
            string error = null;
            try { path = Build(out error); }
            catch (Exception e) { error = e.ToString(); }
            if (path != null) Debug.Log($"[WebBuilder] DIR={Path.GetFullPath(path)}");
            else Debug.LogError($"[WebBuilder] 빌드 실패: {error}");
            EditorApplication.Exit(path != null ? 0 : 1);
        }

        static string Build(out string error)
        {
            error = null;
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                error = "빌드에 켜진 씬이 없습니다.";
                return null;
            }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                // 에디터 플랫폼을 바꾸지 않으려고 복사본(-buildTarget WebGL)에서만 빌드한다
                error = "웹 빌드는 Tools/build-web.ps1(복사본)에서만 합니다. 메뉴 Dragon Recipe → Build Web을 쓰세요.";
                return null;
            }

            ApplyWebSettings();
            var name = $"DragonRecipe_{DateTime.Now:yyyyMMdd_HHmm}";
            var commit = Environment.GetEnvironmentVariable("DRAGON_COMMIT");
            if (!string.IsNullOrWhiteSpace(commit)) name += "_" + commit.Trim();
            var folder = Path.Combine(OutputDir, name);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = folder,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                error = $"빌드 실패: {summary.result}, 오류 {summary.totalErrors}개";
                return null;
            }
            EnableSaveSync(Path.Combine(folder, "index.html"));
            var mb = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / (1024f * 1024f);
            Debug.Log($"[WebBuilder] 웹 빌드 완료: {Path.GetFullPath(folder)} ({mb:0.0} MB, {summary.totalTime:mm\\:ss})");
            return folder;
        }

        /// <summary>
        /// 기본 템플릿은 persistentDataPath 저장을 브라우저 저장소(IndexedDB)에 자동으로 옮기지 않아서(주석 처리됨)
        /// 새로 고치면 세이브가 사라진다. 빌드된 index.html에서 그 줄을 켠다.
        /// </summary>
        internal static bool EnableSaveSync(string indexHtml)
        {
            if (!File.Exists(indexHtml)) return false;
            var html = File.ReadAllText(indexHtml);
            const string off = "// config.autoSyncPersistentDataPath = true;";
            if (html.Contains(off))
                html = html.Replace(off, "config.autoSyncPersistentDataPath = true;");
            else if (!html.Contains("config.autoSyncPersistentDataPath = true;"))
            {
                Debug.LogWarning("[WebBuilder] index.html에서 저장 동기화 설정 자리를 찾지 못했습니다. 새로 고치면 세이브가 사라질 수 있습니다.");
                return false;
            }
            File.WriteAllText(indexHtml, html);
            return true;
        }
    }
}
