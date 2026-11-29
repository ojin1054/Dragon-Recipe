# APK를 구글 드라이브 폴더에 덮어쓴다 (데스크톱용 Google Drive가 동기화하는 폴더에 복사).
# 항상 같은 이름(DragonRecipe.apk)으로 덮어써서 드라이브의 받는 링크가 바뀌지 않는다.
#
# 처음 한 번만:
#   1) 데스크톱용 Google Drive 설치 후 로그인 (탐색기에 G: 같은 드라이브가 생긴다)
#   2) 올릴 드라이브 폴더를 탐색기에서 찾아 그 경로를 Tools\drive-folder.txt 에 한 줄로 적는다
#      예: G:\내 드라이브\DragonRecipe
#      (이 파일은 git에 올라가지 않는다)
#
# 사용:
#   .\Tools\upload-apk.ps1                 # Builds\Android에서 가장 최근 APK를 올린다
#   .\Tools\upload-apk.ps1 -Apk 경로.apk

param(
    [string]$Apk,
    # 드라이브 폴더 경로 (비우면 Tools\drive-folder.txt 에서 읽는다)
    [string]$DriveDir,
    # 드라이브에 올라갈 이름
    [string]$Name = 'DragonRecipe.apk',
    # 끝나고 창을 바로 닫지 않는다 (에디터 메뉴에서 띄울 때)
    [switch]$Pause
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$code = 0

try {
    if (-not $Apk) {
        $latest = Get-ChildItem (Join-Path $root 'Builds\Android') -Filter *.apk -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($latest) { $Apk = $latest.FullName }
    }
    if (-not $Apk -or -not (Test-Path $Apk)) { throw "올릴 APK가 없습니다. 먼저 빌드하세요." }

    if (-not $DriveDir) {
        $config = Join-Path $PSScriptRoot 'drive-folder.txt'
        if (-not (Test-Path $config)) {
            throw "드라이브 폴더를 모릅니다. 탐색기에서 올릴 드라이브 폴더 경로를 복사해 $config 에 한 줄로 적으세요. (예: G:\내 드라이브\DragonRecipe)"
        }
        $DriveDir = (Get-Content $config -Encoding UTF8 | Where-Object { $_.Trim() } | Select-Object -First 1).Trim().Trim('"')
    }
    if (-not (Test-Path $DriveDir)) {
        throw "드라이브 폴더가 없습니다: $DriveDir  (데스크톱용 Google Drive가 켜져 있는지, 경로가 맞는지 확인하세요)"
    }

    $target = Join-Path $DriveDir $Name
    $mb = [math]::Round((Get-Item $Apk).Length / 1MB, 1)
    Write-Host "복사: $(Split-Path $Apk -Leaf) ($mb MB) -> $target"
    Copy-Item $Apk $target -Force
    Write-Host "완료. 데스크톱용 Google Drive가 곧 올립니다 (작업 표시줄 Drive 아이콘에서 진행 확인)." -ForegroundColor Green
}
catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    $code = 1
}

if ($Pause) { Read-Host '엔터를 누르면 창을 닫습니다' | Out-Null }
exit $code
