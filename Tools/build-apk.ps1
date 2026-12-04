# 테스트용 APK를 빌드하고 구글 드라이브에 올린다. (이 게임의 본 플랫폼은 Steam PC: Tools/build-exe.ps1)
#
# 사용:
#   .\Toolsuild-apk.ps1 -Background   # 뒤에서 조용히 빌드 -> 업로드 -> 끝나면 알림
#   .\Toolsuild-apk.ps1               # 이 창에서
#   .\Toolsuild-apk.ps1 -NoUpload     # 빌드만
#
# 늘 프로젝트 복사본에서 빌드한다:
#   Assets, Packages, ProjectSettings를 %LOCALAPPDATA%\DragonRecipeBuild 로 복사해서 거기서 빌드한다 (복사본은 늘 Android).
#   원래 프로젝트는 Windows(PC)로 두므로 Android로 바꾸지 않는다 → 플랫폼을 오가며 다시 임포트하는 일이 없고,
#   에디터를 열어 둔 채로 빌드할 수 있다.
#   저장 안 한 씬은 빠지니 먼저 저장할 것. 처음 한 번은 임포트 때문에 오래 걸리고, 다음부터는 빠르다.

param(
    [switch]$NoUpload,
    # 숨은 창에서 -Notify로 다시 실행하고 바로 끝난다
    [switch]$Background,
    # 예전 옵션 (이제 늘 복사본에서 빌드한다)
    [switch]$Mirror,
    # 끝나면 작업 표시줄 알림
    [switch]$Notify
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $root 'Builds\Android'
New-Item -ItemType Directory -Force $outDir | Out-Null

if ($Background) {
    $args2 = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden',
        '-File', "`"$PSCommandPath`"", '-Notify')
    if ($NoUpload) { $args2 += '-NoUpload' }
    Start-Process powershell.exe -WindowStyle Hidden -ArgumentList $args2
    Write-Host "뒤에서 빌드를 시작했어요. 끝나면 알림이 떠요. 진행 기록: $(Join-Path $outDir 'background.log')"
    exit 0
}

function Show-Note([string]$title, [string]$text, [bool]$ok) {
    if (-not $Notify) { return }
    try {
        Add-Type -AssemblyName System.Windows.Forms, System.Drawing
        $n = New-Object System.Windows.Forms.NotifyIcon
        $n.Icon = [System.Drawing.SystemIcons]::Information
        $n.Visible = $true
        $kind = if ($ok) { 'Info' } else { 'Error' }
        $n.ShowBalloonTip(10000, $title, $text, $kind)
        Start-Sleep -Seconds 10
        $n.Dispose()
    } catch { }
}

if ($Notify) { try { Start-Transcript -Path (Join-Path $outDir 'background.log') -Force | Out-Null } catch { } }

$code = 0
try {
    # 프로젝트 버전에 맞는 Unity
    $ver = (Select-String -Path (Join-Path $root 'ProjectSettings\ProjectVersion.txt') -Pattern '^m_EditorVersion:\s*(\S+)').Matches[0].Groups[1].Value
    $unity = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Unity.exe"
    if (-not (Test-Path $unity)) { throw "Unity $ver 를 찾지 못했어요: $unity" }

    # 파일 이름에 붙일 커밋 (복사본에는 .git이 없어서 여기서 넘긴다)
    try { $env:DRAGON_COMMIT = (& git -C $root rev-parse --short HEAD 2>$null) } catch { }

    $Mirror = $true # 원래 프로젝트(PC)를 Android로 바꾸지 않게 늘 복사본에서
    $project = $root
    if ($Mirror) {
        $project = Join-Path $env:LOCALAPPDATA 'DragonRecipeBuild'
        Write-Host "복사본 맞추는 중: $project"
        foreach ($dir in 'Assets', 'Packages', 'ProjectSettings') {
            & robocopy (Join-Path $root $dir) (Join-Path $project $dir) /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "복사 실패: $dir (robocopy $LASTEXITCODE)" }
        }
    }

    # 그 프로젝트를 Unity가 열고 있으면 (에디터, 또는 아직 도는 이전 빌드) 못 한다
    $lock = Join-Path $project 'Temp\UnityLockfile'
    if (Test-Path $lock) {
        try { $s = [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None'); $s.Close() }
        catch {
            if ($Mirror) { throw "이전 빌드가 아직 돌고 있어요. 끝난 뒤 다시 실행하세요." }
            throw "Unity 에디터가 이 프로젝트를 열고 있어요. -Background로 실행하거나 에디터를 닫고 다시 실행하세요."
        }
    }

    $buildDir = Join-Path $project 'Builds\Android'
    New-Item -ItemType Directory -Force $buildDir | Out-Null
    $log = Join-Path $outDir 'build.log'
    $start = Get-Date

    # 지난 빌드가 남긴 출력 지우기 (복사본에서만).
    # 남은 파일(Split의 level·sharedassets, Burst 출력)이 '읽기 전용'이라 Unity가 못 지우고
    # "이미 있음"(IOException)으로 빌드가 멈추는 일이 있다. 컴파일 캐시(ScriptAssemblies 등)는 그대로 둔다.
    #   기본: Temp, Split, AsyncPluginsFromLinker만 / -Full: Android 빌드 산출물 전체와 Burst 캐시까지 (처음부터 다시 빌드)
    function Clear-StaleOutput([bool]$Full) {
        $paths = @(
            (Join-Path $project 'Temp'),
            (Join-Path $project 'Library\Bee\artifacts\Android\Split'),
            (Join-Path $project 'Library\Bee\artifacts\Android\AsyncPluginsFromLinker')
        )
        if ($Full) {
            $paths += (Join-Path $project 'Library\Bee\artifacts\Android')
            $paths += (Join-Path $project 'Library\BurstCache')
        }
        foreach ($p in $paths) {
            if (-not (Test-Path $p)) { continue }
            & cmd /c "attrib -r -s -h `"$p\*`" /s /d" 2>$null | Out-Null
            try { Remove-Item $p -Recurse -Force -ErrorAction Stop }
            catch { Write-Host "지우지 못했어요: $p ($($_.Exception.Message))" -ForegroundColor Yellow }
        }
    }

    function Invoke-UnityBuild {
        $proc = Start-Process -FilePath $unity -Wait -PassThru -NoNewWindow -ArgumentList @(
            '-batchmode', '-quit', '-force-d3d11',
            '-projectPath', "`"$project`"",
            '-buildTarget', 'Android',
            '-executeMethod', 'DragonRecipe.EditorTools.AndroidBuilder.BuildApkBatch',
            '-logFile', "`"$log`""
        )
        return $proc.ExitCode
    }

    if ($Mirror) { Clear-StaleOutput $false }
    Write-Host "빌드 중 (Unity $ver)... 로그: $log"
    $exit = Invoke-UnityBuild
    # 남은 출력 때문에 실패했으면 산출물을 통째로 비우고 한 번 더 (처음부터라 몇 분 더 걸린다)
    if ($exit -ne 0 -and $Mirror -and (Select-String -Path $log -Pattern 'IOException' -Quiet -ErrorAction SilentlyContinue)) {
        Write-Host "지난 빌드 출력과 부딪혀 실패했어요. 산출물을 비우고 다시 빌드합니다..." -ForegroundColor Yellow
        Copy-Item $log (Join-Path $outDir 'build-first-try.log') -Force -ErrorAction SilentlyContinue
        Clear-StaleOutput $true
        $exit = Invoke-UnityBuild
    }
    if ($exit -ne 0) {
        Get-Content $log -Tail 40 -ErrorAction SilentlyContinue
        throw "빌드 실패 (종료 코드 $exit). 로그: $log"
    }

    $apk = Get-ChildItem $buildDir -Filter *.apk | Where-Object { $_.LastWriteTime -ge $start } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $apk) { throw "빌드는 끝났는데 새 APK가 없어요. 로그: $log" }
    if ($Mirror) {
        Copy-Item $apk.FullName $outDir -Force
        $apk = Get-Item (Join-Path $outDir $apk.Name)
    }
    Write-Host "빌드 완료: $($apk.Name)" -ForegroundColor Green

    if (-not $NoUpload) {
        & (Join-Path $PSScriptRoot 'upload-apk.ps1') -Apk $apk.FullName
        if ($LASTEXITCODE -ne 0) { throw "업로드 실패. 위 기록을 확인하세요." }
    }
    Show-Note 'Dragon Recipe' $(if ($NoUpload) { "빌드 완료: $($apk.Name)" } else { "빌드·업로드 완료: $($apk.Name)" }) $true
}
catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    Show-Note 'Dragon Recipe 빌드 실패' $_.Exception.Message $false
    $code = 1
}

if ($Notify) { try { Stop-Transcript | Out-Null } catch { } }
exit $code
