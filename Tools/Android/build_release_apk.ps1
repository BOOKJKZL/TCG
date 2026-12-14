param(
    [Parameter(Mandatory = $true)]
    [string]$VersionName,
    [Parameter(Mandatory = $true)]
    [int]$VersionCode,
    [Parameter(Mandatory = $true)]
    [string]$KeystorePath,
    [Parameter(Mandatory = $true)]
    [string]$KeyAlias,
    [Parameter(Mandatory = $true)]
    [string]$ExpectedCertificateSha256,
    [string]$UnityVersion = "6000.0.73f1",
    [string]$UnityPath,
    [switch]$NonInteractive
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot '../studio_run.ps1')
if ($studioManaged) { Assert-StudioReleaseRun }
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$publishedLatestUrl = "https://universal-gacha-content.jiejingleek.chatgpt.site/api/releases/android/latest.json"

function Resolve-RepoPath {
    param([string]$Path)
    if ([IO.Path]::IsPathRooted($Path)) {
        return [IO.Path]::GetFullPath($Path)
    }
    return [IO.Path]::GetFullPath((Join-Path $repoRoot $Path))
}

function Get-ReleaseSecret {
    param([string]$EnvironmentName, [string]$Prompt)
    $existing = [Environment]::GetEnvironmentVariable($EnvironmentName, "Process")
    if (-not [string]::IsNullOrWhiteSpace($existing)) {
        return $existing
    }
    if ($NonInteractive) {
        throw "Required CI secret environment variable is missing: $EnvironmentName"
    }

    $secure = Read-Host -Prompt $Prompt -AsSecureString
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try {
        $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
        if ([string]::IsNullOrWhiteSpace($plain)) {
            throw "$Prompt cannot be empty."
        }
        return $plain
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    }
}

if ($VersionName -notmatch '^[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?$') {
    throw "VersionName must use semantic version form such as 0.1.1 or 0.2.0-rc.1."
}
$fingerprint = ([regex]::Replace($ExpectedCertificateSha256, '[^0-9A-Fa-f]', '')).ToLowerInvariant()
if ($fingerprint -notmatch '^[0-9a-f]{64}$') {
    throw "ExpectedCertificateSha256 must contain exactly 64 hexadecimal characters."
}

try {
    $publishedLatest = Invoke-RestMethod -Uri $publishedLatestUrl -Method Get
}
catch {
    throw "Unable to read the authoritative published Android latest manifest: $($_.Exception.Message)"
}
if ([string]$publishedLatest.productId -ne "universal-gacha-simulator" -or
    [int]$publishedLatest.versionCode -lt 1) {
    throw "The published Android latest manifest is invalid."
}
$publishedVersionCode = [int]$publishedLatest.versionCode
if ($VersionCode -le $publishedVersionCode) {
    throw "VersionCode $VersionCode must be greater than published versionCode $publishedVersionCode."
}

$keystoreFullPath = Resolve-RepoPath $KeystorePath
if (-not (Test-Path -LiteralPath $keystoreFullPath -PathType Leaf)) {
    throw "Release keystore was not found: $keystoreFullPath"
}
$repoPrefix = $repoRoot.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
$privatePrefix = (Join-Path $repoRoot "LocalContent") + [IO.Path]::DirectorySeparatorChar
if ($keystoreFullPath.StartsWith($repoPrefix, [StringComparison]::OrdinalIgnoreCase) -and
    -not $keystoreFullPath.StartsWith($privatePrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw "A repository-local release keystore must be under the Git-ignored LocalContent directory."
}

if ([string]::IsNullOrWhiteSpace($UnityPath)) {
    $UnityPath = "C:\Program Files\Unity\Hub\Editor\$UnityVersion\Editor\Unity.exe"
}
$unityFullPath = [IO.Path]::GetFullPath($UnityPath)
if (-not (Test-Path -LiteralPath $unityFullPath -PathType Leaf)) {
    throw "Unity Editor was not found: $unityFullPath"
}

$projectUnityProcesses = @(Get-CimInstance Win32_Process | Where-Object {
    $_.Name -eq "Unity.exe" -and
    -not [string]::IsNullOrWhiteSpace([string]$_.CommandLine) -and
    ([string]$_.CommandLine).IndexOf($repoRoot, [StringComparison]::OrdinalIgnoreCase) -ge 0
})
if ($projectUnityProcesses.Count -gt 0) {
    throw "This project is already open in Unity. Close it before starting the isolated release build."
}

$keystorePassword = Get-ReleaseSecret "TCG_ANDROID_KEYSTORE_PASSWORD" "Release keystore password"
$keyPassword = Get-ReleaseSecret "TCG_ANDROID_KEY_PASSWORD" "Release key alias password"
$environment = [ordered]@{
    TCG_ANDROID_VERSION_NAME = $VersionName
    TCG_ANDROID_VERSION_CODE = $VersionCode.ToString([Globalization.CultureInfo]::InvariantCulture)
    TCG_ANDROID_PUBLISHED_LATEST_VERSION_CODE = $publishedVersionCode.ToString([Globalization.CultureInfo]::InvariantCulture)
    TCG_ANDROID_KEYSTORE_PATH = $keystoreFullPath
    TCG_ANDROID_KEYSTORE_PASSWORD = $keystorePassword
    TCG_ANDROID_KEY_ALIAS = $KeyAlias
    TCG_ANDROID_KEY_PASSWORD = $keyPassword
}
$originalEnvironment = @{}
foreach ($entry in $environment.GetEnumerator()) {
    $originalEnvironment[$entry.Key] = [Environment]::GetEnvironmentVariable($entry.Key, "Process")
}

$fileVersion = [regex]::Replace($VersionName, '[^0-9A-Za-z.-]', '-')
$outputPath = Join-Path $repoRoot "Builds\Android\Release\UniversalGachaSimulator-release-$fileVersion+$VersionCode.apk"
$logPath = Join-Path $repoRoot "Builds\Android\Release\build-$fileVersion+$VersionCode.log"
if ($studioManaged) {
    $outputPath = Join-Path $env:STUDIO_OUTPUT_DIR "Builds/Android/Release/UniversalGachaSimulator-release-$fileVersion+$VersionCode.apk"
    $logPath = Join-Path $env:STUDIO_LOG_DIR "build-$fileVersion+$VersionCode.log"
    Assert-StudioRun -OutputPath $outputPath -LogPath $logPath
}
$reportPath = [IO.Path]::ChangeExtension($outputPath, ".release-audit.json")
[IO.Directory]::CreateDirectory((Split-Path -Parent $outputPath)) | Out-Null
# Unity rewrites PlayerSettings and generates files under Assets during import and build.
# Run against the current source snapshot without restoring over a concurrent checkout edit.
$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\', '/')
$projectName = "gacha-release-" + [Guid]::NewGuid().ToString("N")
$buildProject = Join-Path $tempRoot $projectName
New-Item -ItemType Directory -Path $buildProject -ErrorAction Stop | Out-Null
try {
    foreach ($directory in @("Assets", "Packages", "ProjectSettings")) {
        Assert-StudioContinue
        Copy-Item -LiteralPath (Join-Path $repoRoot $directory) -Destination $buildProject -Recurse -Force
    }
    if ($studioManaged) { Assert-StudioRun -Project $buildProject }
    foreach ($entry in $environment.GetEnumerator()) {
        [Environment]::SetEnvironmentVariable($entry.Key, [string]$entry.Value, "Process")
    }
    $unityArguments = @(
        "-batchmode",
        "-nographics",
        "-quit",
        "-projectPath", ('"{0}"' -f $buildProject),
        "-buildTarget", "Android",
        "-executeMethod", "Gacha.EditorTools.AndroidReleaseBuilder.BuildBatch",
        "-logFile", ('"{0}"' -f $logPath)
    )
    $unityProcess = Start-Process `
        -FilePath $unityFullPath `
        -ArgumentList $unityArguments `
        -WindowStyle Hidden `
        -Wait `
        -PassThru
    if ($unityProcess.ExitCode -ne 0) {
        throw "Unity release build failed with exit code $($unityProcess.ExitCode). See $logPath"
    }
    $builtApk = Join-Path $buildProject ("Builds/Android/Release/" + [IO.Path]::GetFileName($outputPath))
    if (-not (Test-Path -LiteralPath $builtApk -PathType Leaf)) {
        throw "Unity reported success without producing the release APK."
    }
    Assert-StudioContinue
    Copy-Item -LiteralPath $builtApk -Destination $outputPath -Force
}
finally {
    foreach ($entry in $originalEnvironment.GetEnumerator()) {
        [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value, "Process")
    }
    $keystorePassword = $null
    $keyPassword = $null
    $resolvedProject = (Resolve-Path -LiteralPath $buildProject).Path
    if ([IO.Path]::GetDirectoryName($resolvedProject) -ne $tempRoot -or
        [IO.Path]::GetFileName($resolvedProject) -ne $projectName) {
        throw "Unexpected release scratch directory: $resolvedProject"
    }
    if (-not $studioManaged) { Remove-Item -LiteralPath $resolvedProject -Recurse -Force }
}

& (Join-Path $PSScriptRoot "audit_release_apk.ps1") `
    -ApkPath $outputPath `
    -ExpectedVersionName $VersionName `
    -ExpectedVersionCode $VersionCode `
    -ExpectedCertificateSha256 $fingerprint `
    -UnityVersion $UnityVersion `
    -ReportPath $reportPath
if ($LASTEXITCODE -ne 0) {
    throw "Release APK static audit failed with exit code $LASTEXITCODE."
}

Write-Output "Local signed release candidate: $outputPath"
Write-Output "Static audit report: $reportPath"
Write-Output "No artifact was uploaded or published."
