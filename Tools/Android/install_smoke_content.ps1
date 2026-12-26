param(
    [string]$UnityVersion = "6000.0.73f1",
    [string]$ApkPath = "Builds/Android/UniversalGachaSimulator-qa.apk",
    [string]$PackageId = "com.personal.universalgacha.qa",
    [string]$ExpectedCertificateSha256,
    [int]$QaVersionCode,
    [ValidateSet("Local", "Remote")]
    [string]$ContentMode = "Local",
    [string]$RemoteConfigPath = "LocalContent/remote-content.json",
    [ValidateSet("Auto", "Default", "OpenGLES3", "Vulkan")]
    [string]$GraphicsApi = "Auto",
    [switch]$SkipInstall,
    [switch]$ResetDownloadedContent,
    [switch]$ValidateOnly,
    [switch]$SelfTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "../Validation/remote_content_configuration.ps1")
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path

function Assert-PackageId {
    param([string]$Value)

    if ($Value -cne 'com.personal.universalgacha.qa') {
        throw 'The smoke installer only accepts the dedicated QA application ID.'
    }
}

function Get-UnityGraphicsArgument {
    param(
        [string]$Mode,
        [bool]$IsEmulator
    )

    switch ($Mode) {
        "Auto" {
            if ($IsEmulator) {
                return "-force-gles30"
            }
            return $null
        }
        "Default" { return $null }
        "OpenGLES3" { return "-force-gles30" }
        "Vulkan" { return "-force-vulkan" }
        default { throw "Unsupported graphics API mode '$Mode'." }
    }
}

function Start-SmokeApp {
    param(
        [string]$Adb,
        [string]$Serial,
        [string]$PackageId,
        [AllowNull()]
        [string]$GraphicsArgument
    )

    if ($null -ne $GraphicsArgument) {
        $activity = "$PackageId/com.unity3d.player.UnityPlayerGameActivity"
        & $Adb -s $Serial shell am start -n $activity --es unity $GraphicsArgument
    }
    else {
        & $Adb -s $Serial shell monkey -p $PackageId -c android.intent.category.LAUNCHER 1
    }
    Assert-LastExitCode -Message "The smoke app could not be launched."
}

function Wait-ForDeviceDirectory {
    param(
        [string]$Adb,
        [string]$Serial,
        [string]$Path,
        [int]$TimeoutSeconds = 45
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    do {
        & $Adb -s $Serial shell test -d $Path 2>$null
        if ($LASTEXITCODE -eq 0) {
            return $true
        }
        Start-Sleep -Milliseconds 500
    } while ((Get-Date) -lt $deadline)
    return $false
}

function Resolve-AdbPath {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA "Android\Sdk\platform-tools\adb.exe"),
        "C:\Program Files\Unity\Hub\Editor\$UnityVersion\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) {
            return $candidate
        }
    }

    $command = Get-Command adb -ErrorAction SilentlyContinue
    if ($null -ne $command) {
        return $command.Source
    }
    throw "ADB was not found in Unity $UnityVersion, the local Android SDK, or PATH."
}

function Assert-LastExitCode {
    param([string]$Message)

    if ($LASTEXITCODE -ne 0) {
        throw $Message
    }
}

function Get-ConnectedDeviceLines {
    param([string[]]$Lines)

    return @($Lines | Select-Object -Skip 1 | Where-Object { $_ -match "\sdevice(\s|$)" })
}

function Invoke-SelfTest {
    $cases = @(
        [pscustomobject]@{
            Name = "valid public configuration"
            Json = '{"catalogUrl":"https://content.example.test/releases/android/catalog.json","timeoutSeconds":15,"maxCatalogBytes":1048576}'
            ShouldPass = $true
        },
        [pscustomobject]@{
            Name = "reject public HTTP"
            Json = '{"catalogUrl":"http://content.example.test/catalog.json"}'
            ShouldPass = $false
        },
        [pscustomobject]@{
            Name = "reject secret field"
            Json = '{"catalogUrl":"https://content.example.test/catalog.json","accessKey":"must-not-be-on-phone"}'
            ShouldPass = $false
        },
        [pscustomobject]@{
            Name = "reject oversized catalog limit"
            Json = '{"catalogUrl":"https://content.example.test/catalog.json","maxCatalogBytes":4194305}'
            ShouldPass = $false
        }
    )

    $passed = 0
    foreach ($case in $cases) {
        $succeeded = $true
        try {
            $null = Read-RemoteContentConfiguration -Json $case.Json -SourceName $case.Name
        }
        catch {
            $succeeded = $false
        }
        if ($succeeded -ne $case.ShouldPass) {
            throw "Self-test failed: $($case.Name)."
        }
        $passed++
    }

    Assert-PackageId -Value "com.personal.universalgacha.qa"
    $passed++
    foreach ($other in @('com.personal.universalgacha', 'com.personal.universalgacha.qa.other')) {
        $rejected = $false
        try { Assert-PackageId -Value $other } catch { $rejected = $true }
        if (-not $rejected) { throw 'The smoke installer accepted another package.' }
        $passed++
    }
    $invalidPackageRejected = $false
    try {
        Assert-PackageId -Value "com.personal;remove"
    }
    catch {
        $invalidPackageRejected = $true
    }
    if (-not $invalidPackageRejected) {
        throw "Self-test failed: reject unsafe package id."
    }
    $passed++

    $noDevices = @(Get-ConnectedDeviceLines -Lines @("List of devices attached", ""))
    if ($noDevices.Count -ne 0) {
        throw "Self-test failed: empty device list."
    }
    $passed++
    $oneDevice = @(Get-ConnectedDeviceLines -Lines @(
        "List of devices attached",
        "offline-serial`tunauthorized usb:1-1",
        "ready-serial`tdevice product:fixture model:phone"
    ))
    if ($oneDevice.Count -ne 1 -or $oneDevice[0] -notmatch "^ready-serial") {
        throw "Self-test failed: authorized device filtering."
    }
    $passed++

    if ((Get-UnityGraphicsArgument -Mode "Auto" -IsEmulator $true) -ne "-force-gles30") {
        throw "Self-test failed: emulator Auto mode must avoid the SwiftShader Vulkan UI Toolkit path."
    }
    $passed++
    if ($null -ne (Get-UnityGraphicsArgument -Mode "Auto" -IsEmulator $false)) {
        throw "Self-test failed: physical devices must keep the PlayerSettings graphics API order."
    }
    $passed++
    if ((Get-UnityGraphicsArgument -Mode "OpenGLES3" -IsEmulator $false) -ne "-force-gles30") {
        throw "Self-test failed: explicit OpenGLES3 mode."
    }
    $passed++
    if ((Get-UnityGraphicsArgument -Mode "Vulkan" -IsEmulator $true) -ne "-force-vulkan") {
        throw "Self-test failed: explicit Vulkan mode."
    }
    $passed++

    $total = $cases.Count + 10
    Write-Output "Android smoke installer self-test passed: $passed/$total."
}

if ($SelfTest) {
    Invoke-SelfTest
    exit 0
}

Assert-PackageId -Value $PackageId
if ($QaVersionCode -lt 1 -or $QaVersionCode -gt 2100000000 -or $ExpectedCertificateSha256 -notmatch '^[a-fA-F0-9]{64}$') {
    throw 'Supply the pinned QA certificate and exact QA version code.'
}
$candidate = if ([IO.Path]::IsPathRooted($ApkPath)) { $ApkPath } else { Join-Path $repoRoot $ApkPath }
$resolvedApk = (Resolve-Path -LiteralPath $candidate).Path
$verified = & (Join-Path $PSScriptRoot 'qa_signing.ps1') -Mode Verify -InputApk $resolvedApk `
    -ExpectedCertificateSha256 $ExpectedCertificateSha256 -MinimumVersionCode $QaVersionCode | ConvertFrom-Json
if ($verified.packageName -cne $PackageId -or $verified.versionCode -ne $QaVersionCode) {
    throw 'Signed APK does not match the requested QA build.'
}
$contentSource = $null
$remoteConfiguration = $null

if ($ContentMode -eq "Local") {
    $contentSource = (Resolve-Path (Join-Path $repoRoot "LocalContent\Imports")).Path
}
else {
    $remoteConfiguration = (Resolve-Path (Join-Path $repoRoot $RemoteConfigPath)).Path
    $remoteJson = Get-Content -LiteralPath $remoteConfiguration -Raw -Encoding utf8
    $null = Read-RemoteContentConfiguration -Json $remoteJson -SourceName $remoteConfiguration
}

if ($ValidateOnly) {
    $apkSummary = if ($SkipInstall) { "APK reuse selected" } else { "APK and selected content source exist" }
    Write-Output "Validation succeeded for $ContentMode mode. $apkSummary; no device changes were made."
    exit 0
}

. (Join-Path $PSScriptRoot '../studio_run.ps1')
if ($studioManaged) { Assert-StudioRun -Resources 'build:gacha-android' }
$adb = Resolve-AdbPath
$devices = & $adb devices -l
Assert-LastExitCode -Message "ADB could not enumerate Android devices."
$connected = @(Get-ConnectedDeviceLines -Lines $devices)
if ($connected.Count -ne 1) {
    throw "Connect exactly one authorized Android device before running this smoke installer. Found $($connected.Count)."
}

$serial = ($connected[0].Trim() -split "\s+", 2)[0]
if ($studioManaged) {
    Assert-StudioRun -Resources 'build:gacha-android' -Serial $serial -Adb $adb
}

if (-not $SkipInstall) {
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $resolvedApk).Hash -ne $verified.apkSha256) {
        throw 'Signed QA APK changed before installation.'
    }
    & $adb -s $serial install -r $resolvedApk
    Assert-LastExitCode -Message "APK installation failed."
}

# Check the exact installed binary before any content change, also on reuse.
$installedPackage = @(& $adb -s $serial shell pm path $PackageId)
Assert-LastExitCode -Message 'Could not query the installed QA package.'
if ($installedPackage.Count -ne 1 -or $installedPackage[0].Trim() -cnotmatch '^package:(/data/app/[a-zA-Z0-9_~=/.-]+/base\.apk)$') {
    throw 'Expected a standalone QA installation.'
}
$installedHash = & $adb -s $serial shell sha256sum $Matches[1]
Assert-LastExitCode -Message 'Could not verify the installed QA package.'
if (($installedHash -split '\s+')[0] -ne $verified.apkSha256) {
    throw 'Installed QA package does not match the verified APK.'
}

$isEmulator = ((& $adb -s $serial shell getprop ro.kernel.qemu).Trim() -eq "1")
Assert-LastExitCode -Message "Could not identify whether the Android target is an emulator."
$graphicsArgument = Get-UnityGraphicsArgument -Mode $GraphicsApi -IsEmulator $isEmulator
$deviceRoot = "/sdcard/Android/data/$PackageId/files"
& $adb -s $serial shell test -d $deviceRoot 2>$null
if ($LASTEXITCODE -ne 0) {
    # Android 11+ prevents adb shell from creating another app's external files root.
    # Launch once so Unity calls getExternalFilesDir() in the app identity, then stop
    # before installing the selected local/remote content configuration.
    Start-SmokeApp -Adb $adb -Serial $serial -PackageId $PackageId -GraphicsArgument $graphicsArgument
    if (-not (Wait-ForDeviceDirectory -Adb $adb -Serial $serial -Path $deviceRoot)) {
        throw "The app did not create its persistent data directory after first launch: $deviceRoot"
    }
    & $adb -s $serial shell am force-stop $PackageId
    Assert-LastExitCode -Message "Could not stop the app after initializing its persistent data directory."
}

if ($ResetDownloadedContent) {
    Assert-StudioContinue
    & $adb -s $serial shell rm -rf "$deviceRoot/Content" "$deviceRoot/ContentDownloads"
    Assert-LastExitCode -Message "Could not reset the app's downloaded content directories."
}

if ($ContentMode -eq "Local") {
    Assert-StudioContinue
    $deviceContent = "$deviceRoot/Content"
    & $adb -s $serial shell mkdir -p $deviceContent
    Assert-LastExitCode -Message "Could not create the app content directory."
    & $adb -s $serial push (Join-Path $contentSource ".") $deviceContent
    Assert-LastExitCode -Message "Private content transfer failed."
}
else {
    Assert-StudioContinue
    & $adb -s $serial push $remoteConfiguration "$deviceRoot/remote-content.json"
    Assert-LastExitCode -Message "Remote content configuration transfer failed."
}

& $adb -s $serial shell am force-stop $PackageId
Assert-LastExitCode -Message "Could not stop the app before its configured launch."
Assert-StudioContinue
Start-SmokeApp -Adb $adb -Serial $serial -PackageId $PackageId -GraphicsArgument $graphicsArgument

$modeSummary = if ($ContentMode -eq "Local") {
    "copied private local content"
}
else {
    "installed the public remote catalog configuration"
}
$graphicsSummary = if ($null -eq $graphicsArgument) { "default graphics API" } else { $graphicsArgument }
$installSummary = if ($SkipInstall) { "Reused the installed APK" } else { "Installed the APK" }
Write-Output "$installSummary, $modeSummary, and launched $PackageId with $graphicsSummary."
