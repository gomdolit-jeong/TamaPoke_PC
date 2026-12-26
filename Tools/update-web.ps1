# 웹판(TamaPoke_Web)을 빌드해서 PC판에 넣을 게임 화면 파일(Web 폴더)을 만듭니다.
#
#   .\Tools\update-web.ps1           옆 폴더에 있는 웹판의 마지막 커밋으로 만들고, 그 커밋 번호를 web-version.txt에 적습니다.
#   .\Tools\update-web.ps1 -Pinned   web-version.txt에 적힌 커밋 그대로 만듭니다. (릴리스 빌드용)
#
# 커밋된 내용만 들어갑니다. 웹판 폴더는 읽기만 하고, 빌드는 임시 폴더에서 합니다.
# Web 폴더는 git에 올리지 않습니다. (.gitignore) 로그인을 맡는 js/cloud.js는 빌드할 때 PC용 파일로 바뀝니다. (TamaPoke.csproj)
param(
    [string]$Source = (Join-Path $PSScriptRoot "..\..\TamaPoke_Web"),
    [switch]$Pinned
)
$ErrorActionPreference = "Stop"

$root = Split-Path $PSScriptRoot
$versionFile = Join-Path $root "web-version.txt"
$target = Join-Path $root "Web"
$work = Join-Path ([System.IO.Path]::GetTempPath()) "TamaPokeWeb_$PID"

if (-not (Test-Path (Join-Path $Source ".git"))) { throw "웹판 저장소가 없습니다: $Source`n-Source로 TamaPoke_Web 폴더를 알려 주세요." }

if ($Pinned) { $commit = (Get-Content $versionFile -TotalCount 1).Trim() }
else { $commit = (git -C $Source rev-parse HEAD).Trim() }
if ($commit -notmatch "^[0-9a-f]{40}$") { throw "웹판 커밋 번호를 읽지 못했습니다: $commit" }
if (-not $Pinned -and -not (git -C $Source branch -r --contains $commit)) {
    Write-Warning "이 웹판 커밋은 아직 GitHub에 올라가지 않았습니다. PC판을 릴리스하기 전에 웹판을 푸시하세요."
}

try {
    New-Item -ItemType Directory -Force $work | Out-Null
    git -C $Source archive --format=zip -o "$work\src.zip" $commit
    if ($LASTEXITCODE -ne 0) { throw "웹판에 이 커밋이 없습니다: $commit" }
    Expand-Archive "$work\src.zip" "$work\src"

    # 커밋 번호를 버전에 넣어, 화면이 바뀌면 웹 화면 속 파일 주소(?v=)도 바뀌게 합니다.
    dotnet publish "$work\src\TamaPoke.Web\TamaPoke.Web.csproj" -c Release -o "$work\out" -p:SourceRevisionId=$commit --nologo
    if ($LASTEXITCODE -ne 0) { throw "웹판 빌드에 실패했습니다." }

    # 폴더에서 바로 읽으므로 압축본(.br, .gz)은 쓰지 않습니다.
    Get-ChildItem "$work\out\wwwroot" -Recurse -File -Include *.br, *.gz | Remove-Item -Force
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    Move-Item "$work\out\wwwroot" $target
    [System.IO.File]::WriteAllText((Join-Path $target "version.txt"), $commit)
    if (-not $Pinned) { [System.IO.File]::WriteAllText($versionFile, "$commit`r`n") }

    # 이모지 대신 나오는 도트 그림에 빠진 것이 있으면 알려 줍니다. (Tools/make-icons.mjs, node가 있을 때만)
    if (-not $Pinned -and (Get-Command node -ErrorAction SilentlyContinue)) { node (Join-Path $PSScriptRoot "make-icons.mjs") "$work\src\TamaPoke.Web" }
}
finally {
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
}

$size = (Get-ChildItem $target -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Web 폴더를 만들었습니다. 웹판 커밋 {0}, {1:N1}MB" -f $commit.Substring(0, 7), $size)
