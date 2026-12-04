# Windows용 게임 실행 파일(exe)을 빌드하고 폴더째 zip으로 묶는다.
#
# 사용:
#   .\Tools\build-exe.ps1               # 이 창에서 (프로젝트 복사본으로 빌드하므로 에디터를 열어 둬도 된다)
#   .\Tools\build-exe.ps1 -Background   # 숨은 창에서 빌드하고 끝나면 작업 표시줄 알림
#
# 결과: Builds\Windows\DragonRecipe_날짜_시각_커밋\DragonRecipe.exe  (폴더째 있어야 실행된다)
#       Builds\Windows\DragonRecipe_날짜_시각_커밋.zip                (다른 PC로 보낼 때는 이것 하나)
#
# 복사본: 마지막 커밋의 Assets, Packages, ProjectSettings를 %LOCALAPPDATA%\DragonRecipeExe 로 꺼내서 거기서 빌드한다.
#   원래 프로젝트의 플랫폼(Android)을 바꾸지 않고, 열려 있는 에디터와 부딪히지 않는다.
#   다른 작업이 파일을 고치는 중이어도(반쯤 고친 코드) 빌드가 깨지지 않게 기본은 커밋 기준이다.
#   처음 한 번은 임포트 때문에 오래 걸리고, 다음부터는 빠르다.

param(
    [switch]$Background,
    # 마지막 커밋 대신 지금 폴더의 파일로 빌드한다
    [switch]$WorkingCopy,
    # 끝나면 작업 표시줄 알림
    [switch]$Notify
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $root 'Builds\Windows'
New-Item -ItemType Directory -Force $outDir | Out-Null

if ($Background) {
    Start-Process powershell.exe -WindowStyle Hidden -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass',
        '-WindowStyle', 'Hidden', '-File', "`"$PSCommandPath`"", '-Notify') + $(if ($WorkingCopy) { @('-WorkingCopy') } else { @() })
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

    # 폴더 이름에 붙일 커밋 (복사본에는 .git이 없어서 여기서 넘긴다)
    try { $env:DRAGON_COMMIT = (& git -C $root rev-parse --short HEAD 2>$null) } catch { }

    $project = Join-Path $env:LOCALAPPDATA 'DragonRecipeExe'
    $lock = Join-Path $project 'Temp\UnityLockfile'
    if (Test-Path $lock) {
        try { $s = [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None'); $s.Close() }
        catch { throw "이전 exe 빌드가 아직 돌고 있어요. 끝난 뒤 다시 실행하세요." }
    }

    $source = $root
    if (-not $WorkingCopy) {
        # 마지막 커밋을 따로 꺼낸다 (파일 시각이 커밋 시각이라 바뀐 파일만 복사본으로 넘어간다)
        $source = Join-Path $env:LOCALAPPDATA 'DragonRecipeExeSource'
        if (Test-Path $source) { Remove-Item $source -Recurse -Force }
        New-Item -ItemType Directory -Force $source | Out-Null
        $tarball = Join-Path $source 'head.tar'
        & git -C $root archive -o $tarball HEAD Assets Packages ProjectSettings
        if ($LASTEXITCODE -ne 0) { throw "마지막 커밋을 꺼내지 못했어요 (git archive $LASTEXITCODE)" }
        & tar -xf $tarball -C $source
        if ($LASTEXITCODE -ne 0) { throw "마지막 커밋을 풀지 못했어요 (tar $LASTEXITCODE)" }
        Remove-Item $tarball -Force
        Write-Host "마지막 커밋 $env:DRAGON_COMMIT 기준으로 빌드해요. (커밋 안 한 변경은 빠짐)"
    }

    Write-Host "복사본 맞추는 중: $project"
    foreach ($dir in 'Assets', 'Packages', 'ProjectSettings') {
        & robocopy (Join-Path $source $dir) (Join-Path $project $dir) /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "복사 실패: $dir (robocopy $LASTEXITCODE)" }
    }

    $buildDir = Join-Path $project 'Builds\Windows'
    New-Item -ItemType Directory -Force $buildDir | Out-Null
    $log = Join-Path $outDir 'build.log'
    $start = Get-Date

    Write-Host "빌드 중 (Unity $ver)... 로그: $log"
    $p = Start-Process -FilePath $unity -Wait -PassThru -NoNewWindow -ArgumentList @(
        '-batchmode', '-quit',
        '-projectPath', "`"$project`"",
        '-buildTarget', 'Win64',
        '-executeMethod', 'DragonRecipe.EditorTools.WindowsBuilder.BuildExeBatch',
        '-logFile', "`"$log`""
    )
    if ($p.ExitCode -ne 0) {
        Get-Content $log -Tail 40 -ErrorAction SilentlyContinue
        throw "빌드 실패 (종료 코드 $($p.ExitCode)). 로그: $log"
    }

    $built = Get-ChildItem $buildDir -Directory | Where-Object { $_.LastWriteTime -ge $start -and (Test-Path (Join-Path $_.FullName 'DragonRecipe.exe')) } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $built) { throw "빌드는 끝났는데 새 exe가 없어요. 로그: $log" }

    $dest = Join-Path $outDir $built.Name
    & robocopy $built.FullName $dest /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "결과 복사 실패 (robocopy $LASTEXITCODE)" }
    Remove-Item $built.FullName -Recurse -Force -ErrorAction SilentlyContinue

    $zip = "$dest.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    # Compress-Archive는 다른 프로그램(백신 검사 등)이 잠깐 열어 둔 파일이 있으면 실패해서 Windows 내장 tar로 묶는다
    & "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C $outDir $built.Name
    if ($LASTEXITCODE -ne 0) { throw "zip으로 묶지 못했어요 (exe 폴더는 그대로 있어요, tar $LASTEXITCODE)" }
    $mb = [math]::Round((Get-Item $zip).Length / 1MB, 1)

    Write-Host "빌드 완료: $(Join-Path $dest 'DragonRecipe.exe')" -ForegroundColor Green
    Write-Host "zip: $zip ($mb MB)" -ForegroundColor Green
    Show-Note 'Dragon Recipe' "exe 빌드 완료: $($built.Name)" $true
}
catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    Show-Note 'Dragon Recipe exe 빌드 실패' $_.Exception.Message $false
    $code = 1
}

if ($Notify) { try { Stop-Transcript | Out-Null } catch { } }
exit $code
