# 브라우저에서 실행하는 테스트 공유용 웹(WebGL) 빌드를 만들고 zip으로 묶는다.
#
# 사용:
#   .\Toolsuild-web.ps1               # 이 창에서 (프로젝트 복사본으로 빌드하므로 에디터를 열어 둬도 된다)
#   .\Toolsuild-web.ps1 -Background   # 숨은 창에서 빌드하고 끝나면 작업 표시줄 알림
#   .\Toolsuild-web.ps1 -Serve        # 마지막 웹 빌드를 이 PC에서 띄워 브라우저로 열어 본다 (http://localhost:8765)
#
# 결과: Builds\Web\DragonRecipe_날짜_시각_커밋\index.html  (웹 서버에 폴더째 올린다. 파일을 더블클릭하면 안 열린다)
#       Builds\Web\DragonRecipe_날짜_시각_커밋.zip          (itch.io에 그대로 올리는 파일, index.html이 zip 맨 위)
#
# 복사본: 마지막 커밋의 Assets, Packages, ProjectSettings를 %LOCALAPPDATA%\DragonRecipeWeb 로 꺼내 늘 WebGL로 빌드한다.
#   원래 프로젝트의 플랫폼(Windows)과 PC 설정을 바꾸지 않고, 열려 있는 에디터와 부딪히지 않는다.
#   처음 한 번은 임포트 때문에 오래 걸리고, 다음부터는 빠르다.
#   Unity Hub에서 이 Unity 버전에 Web Build Support 모듈이 있어야 한다.

param(
    [switch]$Background,
    # 마지막 커밋 대신 지금 폴더의 파일로 빌드한다
    [switch]$WorkingCopy,
    # 끝나면 작업 표시줄 알림
    [switch]$Notify,
    # 마지막 웹 빌드를 로컬 서버로 띄워 브라우저로 연다
    [switch]$Serve
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $root 'Builds\Web'
New-Item -ItemType Directory -Force $outDir | Out-Null

if ($Serve) {
    $last = Get-ChildItem $outDir -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'index.html') } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $last) { Write-Host "웹 빌드가 아직 없어요." -ForegroundColor Red; exit 1 }
    $py = Get-Command python -ErrorAction SilentlyContinue
    if (-not $py) { Write-Host "python이 없어 로컬 서버를 띄우지 못했어요." -ForegroundColor Red; exit 1 }
    Start-Process 'http://localhost:8765/'
    Write-Host "띄우는 중: $($last.FullName)  (끝내려면 Ctrl+C)"
    & $py.Source -m http.server 8765 --bind 127.0.0.1 --directory $last.FullName
    exit 0
}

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

    $project = Join-Path $env:LOCALAPPDATA 'DragonRecipeWeb'
    $lock = Join-Path $project 'Temp\UnityLockfile'
    if (Test-Path $lock) {
        try { $s = [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None'); $s.Close() }
        catch { throw "이전 웹 빌드가 아직 돌고 있어요. 끝난 뒤 다시 실행하세요." }
    }

    $source = $root
    if (-not $WorkingCopy) {
        # 마지막 커밋을 따로 꺼낸다 (파일 시각이 커밋 시각이라 바뀐 파일만 복사본으로 넘어간다)
        $source = Join-Path $env:LOCALAPPDATA 'DragonRecipeWebSource'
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

    # 한글 글꼴: 브라우저에서는 운영체제 글꼴(맑은 고딕)을 빌려 쓸 수 없어 기본 글꼴(LegacyRuntime)로는 한글이 안 보인다.
    # 복사본에만 Noto Sans KR을 넣고 씬·프리팹·코드의 기본 글꼴을 그것으로 바꾼다 (원래 프로젝트는 그대로, Tools\WebFont\README.md)
    $fontGuid = '5d7c1e0a9b3f4e2a8c6d4b2f1e0a9c73'
    $fontDir = Join-Path $project 'Assets\_Project\Resources\WebFont'
    New-Item -ItemType Directory -Force $fontDir | Out-Null
    Copy-Item (Join-Path $root 'Tools\WebFont\NotoSansKR-Medium.ttf') $fontDir -Force
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    [IO.File]::WriteAllText((Join-Path $fontDir 'NotoSansKR-Medium.ttf.meta'),
        "fileFormatVersion: 2`nguid: $fontGuid`nTrueTypeFontImporter:`n  externalObjects: {}`n  serializedVersion: 4`n  fontSize: 16`n  forceTextureCase: -2`n  characterSpacing: 0`n  characterPadding: 1`n  includeFontData: 1`n  fontNames:`n  - Noto Sans KR`n  fallbackFontReferences: []`n  customCharacters: `n  fontRenderingMode: 0`n  ascentCalculationMode: 1`n  useLegacyBoundsCalculation: 0`n  shouldRoundAdvanceValue: 1`n  userData: `n  assetBundleName: `n  assetBundleVariant: `n", $utf8)
    [IO.File]::WriteAllText((Join-Path $project 'Assets\_Project\Resources\WebFont.meta'),
        "fileFormatVersion: 2`nguid: 7a1f3c5e9d2b4f6a8e0c2d4f6b8a0e13`nfolderAsset: yes`nDefaultImporter:`n  externalObjects: {}`n  userData: `n  assetBundleName: `n  assetBundleVariant: `n", $utf8)
    $builtinFont = 'm_Font: {fileID: 10102, guid: 0000000000000000e000000000000000, type: 0}'
    $webFont = "m_Font: {fileID: 12800000, guid: $fontGuid, type: 3}"
    $builtinCall = 'Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")'
    $webCall = 'Resources.Load<Font>("WebFont/NotoSansKR-Medium")'
    $patched = 0
    foreach ($f in Get-ChildItem (Join-Path $project 'Assets') -Recurse -File -Include *.unity, *.prefab, *.cs) {
        $text = [IO.File]::ReadAllText($f.FullName)
        $new = $text.Replace($builtinFont, $webFont).Replace($builtinCall, $webCall)
        if ($new -ne $text) { [IO.File]::WriteAllText($f.FullName, $new, $utf8); $patched++ }
    }
    Write-Host "웹용 한글 글꼴로 바꾼 파일: $patched 개"

    $buildDir = Join-Path $project 'Builds\Web'
    New-Item -ItemType Directory -Force $buildDir | Out-Null
    $log = Join-Path $outDir 'build.log'
    $start = Get-Date

    Write-Host "빌드 중 (Unity $ver)... 로그: $log"
    $p = Start-Process -FilePath $unity -Wait -PassThru -NoNewWindow -ArgumentList @(
        '-batchmode', '-quit',
        '-projectPath', "`"$project`"",
        '-buildTarget', 'WebGL',
        '-executeMethod', 'DragonRecipe.EditorTools.WebBuilder.BuildWebBatch',
        '-logFile', "`"$log`""
    )
    if ($p.ExitCode -ne 0) {
        if (Select-String -Path $log -Pattern 'WebGL (Build )?Support.*not installed|build target WebGL.*(not supported|not installed)' -Quiet -ErrorAction SilentlyContinue) {
            throw "Unity $ver 에 Web Build Support 모듈이 없어요. Unity Hub에서 모듈을 추가하세요. 로그: $log"
        }
        Get-Content $log -Tail 40 -ErrorAction SilentlyContinue
        throw "빌드 실패 (종료 코드 $($p.ExitCode)). 로그: $log"
    }

    $built = Get-ChildItem $buildDir -Directory | Where-Object { $_.LastWriteTime -ge $start -and (Test-Path (Join-Path $_.FullName 'index.html')) } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $built) { throw "빌드는 끝났는데 새 웹 빌드가 없어요. 로그: $log" }

    $dest = Join-Path $outDir $built.Name
    & robocopy $built.FullName $dest /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "결과 복사 실패 (robocopy $LASTEXITCODE)" }
    Remove-Item $built.FullName -Recurse -Force -ErrorAction SilentlyContinue

    $zip = "$dest.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    # itch.io는 index.html이 zip 맨 위에 있어야 해서 폴더 안쪽을 묶는다
    & "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C $dest @((Get-ChildItem $dest).Name)
    if ($LASTEXITCODE -ne 0) { throw "zip으로 묶지 못했어요 (웹 폴더는 그대로 있어요, tar $LASTEXITCODE)" }
    $mb = [math]::Round((Get-Item $zip).Length / 1MB, 1)

    Write-Host "빌드 완료: $(Join-Path $dest 'index.html')" -ForegroundColor Green
    Write-Host "zip: $zip ($mb MB)" -ForegroundColor Green
    Show-Note 'Dragon Recipe' "웹 빌드 완료: $($built.Name)" $true
}
catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    Show-Note 'Dragon Recipe 웹 빌드 실패' $_.Exception.Message $false
    $code = 1
}

if ($Notify) { try { Stop-Transcript | Out-Null } catch { } }
exit $code
