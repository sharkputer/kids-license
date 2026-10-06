<#
.SYNOPSIS
    릴리스 산출물(포터블 zip + MSI 설치파일)을 한 번에 만든다.

.DESCRIPTION
    이 스크립트 하나만 실행하면 아래 순서로 진행된다:
      1) dotnet publish  — .NET이 안 깔린 PC에서도 도는 self-contained win-x64 빌드
                           (키오스크 kids_license + 설정 프로그램 kids_license_config,
                           같은 폴더에 publish — FLOWLAB-175)
      2) zip 압축        — 설치 없이 폴더째 복사해 쓰는 포터블 배포본
      3) MSI 빌드        — 비개발자가 더블클릭으로 설치/제거하는 설치파일

    버전은 kids_license.csproj의 <Version> 한 곳에서만 읽는다. 거기만 고치면
    exe 파일 버전, MSI의 ProductVersion, 산출물 파일명이 전부 따라온다
    (kids_license_config.csproj가 빌드 시점에 그 값을 그대로 읽어가게 돼 있다).

    필요한 것은 .NET SDK와 인터넷(최초 1회 NuGet 복원)뿐이다.
    WiX를 PC에 따로 설치할 필요가 없다 — NuGet 패키지로 받아 쓴다.

.EXAMPLE
    .\build-release.ps1
#>

$ErrorActionPreference = "Stop"

$repo         = $PSScriptRoot
$csprojPath   = Join-Path $repo "src\kids_license\kids_license\kids_license.csproj"
$configCsproj = Join-Path $repo "src\kids_license\kids_license_config\kids_license_config.csproj"
$wixproj      = Join-Path $repo "src\kids_license\installer\installer.wixproj"
$manualPdf  = Join-Path $repo "doc\사용설명서\사용설명서.pdf"
$dist       = Join-Path $repo "dist"
$publishDir = Join-Path $dist "publish"

function Step($msg) { Write-Host ""; Write-Host "==> $msg" -ForegroundColor Cyan }
function Fail($msg) { Write-Host "실패: $msg" -ForegroundColor Red; exit 1 }

# ---------------------------------------------------------------- 버전 읽기
if (-not (Test-Path $csprojPath)) { Fail "csproj를 찾을 수 없습니다: $csprojPath" }
$node = ([xml](Get-Content $csprojPath)).SelectSingleNode("//Version")
if ($null -eq $node) { Fail "csproj에 <Version>이 없습니다. 릴리스 버전을 거기에 적어야 합니다." }
$version = $node.InnerText.Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') {
    Fail "버전 형식이 'major.minor.build'(예: 0.1.0)가 아닙니다: '$version'. MSI는 네 번째 자리를 무시해서 업그레이드가 안 걸립니다."
}

$name       = "kids_license-$version-win-x64"
$zipPath    = Join-Path $dist "$name.zip"
$msiPath    = Join-Path $dist "$name.msi"
# 파일명을 영문으로 두는 이유: GitHub 릴리스에 첨부할 때 한글 파일명이 그대로 살지 않는다.
# MSI·zip 안에 들어가는 설명서는 사용자가 직접 보는 것이라 `사용설명서.pdf` 한글 이름 그대로 둔다.
$distPdf    = Join-Path $dist "kids_license-$version-manual-ko.pdf"

# 설명서 없이 릴리스가 나가지 않도록 시작 전에 막는다(조용히 빼지 않는다).
if (-not (Test-Path $manualPdf)) {
    Fail "사용 설명서 PDF가 없습니다: $manualPdf`n     설명서는 릴리스에 반드시 포함됩니다. 파일을 그 경로에 두고 다시 실행하세요."
}

Write-Host "kids_license 릴리스 빌드" -ForegroundColor Green
Write-Host "  버전     : $version  (출처: kids_license.csproj)"
Write-Host "  산출물   : $dist"

# ---------------------------------------------------------------- 1) publish
Step "1/3 publish (self-contained win-x64)"
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null

dotnet publish $csprojPath -c Release -r win-x64 --self-contained true -o $publishDir --nologo
if ($LASTEXITCODE -ne 0) { Fail "dotnet publish 실패(키오스크)" }

$exePath = Join-Path $publishDir "kids_license.exe"
if (-not (Test-Path $exePath)) { Fail "publish 결과에 kids_license.exe가 없습니다." }

# 설정 프로그램을 같은 폴더에 publish한다 — 둘 다 win-x64/net10.0-windows라 .NET 런타임
# 파일(coreclr.dll 등)이 바이트 단위로 똑같아서 그냥 덮어써진다. 그래서 두 exe를 한 폴더에
# 같이 넣어도 용량은 kids_license_config 고유 파일(exe/dll/pdb, 수백KB대) 만큼만 늘어난다
# — "런타임 공유로 용량이 거의 안 늘어나는지" 확인은 아래 결과 출력에서 눈으로 본다.
dotnet publish $configCsproj -c Release -r win-x64 --self-contained true -o $publishDir --nologo
if ($LASTEXITCODE -ne 0) { Fail "dotnet publish 실패(설정 프로그램)" }

$configExePath = Join-Path $publishDir "kids_license_config.exe"
if (-not (Test-Path $configExePath)) { Fail "publish 결과에 kids_license_config.exe가 없습니다." }

# 배경 GIF와 폰트는 exe 옆 Assets 폴더에 '실제 파일'로 있어야 한다
# (코드가 pack://siteoforigin 경로로 읽기 때문에, 빠지면 화면이 빈 채로 뜬다).
$gifCount  = @(Get-ChildItem (Join-Path $publishDir "Assets") -Filter *.gif -ErrorAction SilentlyContinue).Count
$fontCount = @(Get-ChildItem (Join-Path $publishDir "Assets\Fonts") -Filter *.ttf -ErrorAction SilentlyContinue).Count
if ($gifCount -eq 0 -or $fontCount -eq 0) { Fail "Assets가 publish 결과에 없습니다 (GIF $($gifCount)개, 폰트 $($fontCount)개)." }
# 변수 뒤에 한글이 바로 붙으면 PowerShell이 그것까지 변수 이름으로 읽는다 — $(...)로 끊어줘야 한다
Write-Host "  GIF $($gifCount)개 / 폰트 $($fontCount)개 포함 확인"

# 설명서를 exe 옆에 둔다. zip은 이 폴더를 그대로 압축하고, MSI도 이 폴더를 통째로
# 수집(harvest)하므로 이 복사 한 번으로 양쪽 모두에 들어간다.
Copy-Item $manualPdf (Join-Path $publishDir "사용설명서.pdf") -Force
Write-Host "  사용설명서.pdf 포함"

# ---------------------------------------------------------------- 2) zip
Step "2/3 zip 압축"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path (Join-Path $publishDir "*") -DestinationPath $zipPath
if (-not (Test-Path $zipPath)) { Fail "zip 생성 실패" }

# ---------------------------------------------------------------- 3) MSI
Step "3/3 MSI 빌드 (WiX 5)"
# HEAT5151(어셈블리 메타데이터 못 읽음) / ICE60(폰트 언어 미지정) 경고가 400개쯤 나오는데
# 전부 무해해서 가린다. 진짜 오류는 아래 종료 코드로 걸러진다.
dotnet build $wixproj -c Release --nologo `
    -p:AppPublishDir=$publishDir `
    -p:ProductVersion=$version `
    -p:OutputName=$name |
    Where-Object { $_ -notmatch "HEAT5151" -and $_ -notmatch "ICE60" }
if ($LASTEXITCODE -ne 0) { Fail "MSI 빌드 실패" }

# 설치 화면을 한국어로 만들면(Cultures=ko-KR) 출력이 bin\Release\ko-KR\ 아래로 한 단계 더
# 들어간다. 문화권이 바뀌어도 찾을 수 있게 재귀로 뒤진다.
$builtMsi = Get-ChildItem (Join-Path (Split-Path $wixproj) "bin\Release") -Recurse -Filter "$name.msi" -ErrorAction SilentlyContinue |
            Select-Object -First 1
if ($null -eq $builtMsi) { Fail "MSI가 만들어지지 않았습니다 (bin\Release 아래에서 $name.msi를 찾지 못함)" }
Copy-Item $builtMsi.FullName $msiPath -Force

# 릴리스 페이지에 따로 첨부할 수 있게 설명서도 버전 붙여 복사해 둔다
Copy-Item $manualPdf $distPdf -Force

# ---------------------------------------------------------------- 결과
function MB($p) { "{0:N1} MB" -f ((Get-Item $p).Length / 1MB) }
Write-Host ""
Write-Host "완료" -ForegroundColor Green
Write-Host ("  {0,-42} {1}" -f "$name.zip", (MB $zipPath))
Write-Host ("  {0,-42} {1}" -f "$name.msi", (MB $msiPath))
Write-Host ("  {0,-42} {1}" -f (Split-Path $distPdf -Leaf), (MB $distPdf))
Write-Host ("  {0,-42} {1:N0} MB" -f "publish\ (중간 산출물, 두 exe 합쳐서)", ((Get-ChildItem $publishDir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB))
Write-Host ("  {0,-42} {1}" -f "  ㄴ kids_license.exe", (MB $exePath))
Write-Host ("  {0,-42} {1}" -f "  ㄴ kids_license_config.exe", (MB $configExePath))
Write-Host ""
Write-Host "  위 세 파일이 $dist 에 있습니다. 릴리스에는 zip·msi·pdf를 올리면 됩니다."
Write-Host "  (publish\ 는 만드는 과정에서 생긴 중간 폴더라 올리지 않습니다.)"
