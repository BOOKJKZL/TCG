#requires -Version 5.1
# Local QA only. Initialize once. Pin the public fingerprint in the calling
# build and pass it back for every Sign. No production signing inputs exist here.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Initialize', 'Inspect', 'Sign', 'Verify')][string]$Mode,
    [string]$InputApk,
    [string]$OutputApk,
    [ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCertificateSha256,
    [ValidateRange(1, 2100000000)][int]$MinimumVersionCode = 1
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Windows is required.' }
. (Join-Path $PSScriptRoot '../studio_run.ps1')
if ($Mode -eq 'Verify') {
    if ($studioManaged) { Assert-StudioRun }
} else {
    if (!$env:STUDIO_RESOURCE_RUN) { throw 'Use a managed Windows run with interface:gacha-signing.' }
    Assert-StudioRun -Resources 'interface:gacha-signing' -OutputPath $env:STUDIO_OUTPUT_DIR
}

$packageName = 'com.personal.universalgacha.qa'
$player = 'C:\Program Files\Unity\Hub\Editor\6000.0.73f1\Editor\Data\PlaybackEngines\AndroidPlayer'
$tools = Join-Path $player 'SDK\build-tools\36.0.0'
$java = Join-Path $player 'OpenJDK\bin\java.exe'
$keytool = Join-Path $player 'OpenJDK\bin\keytool.exe'
$signer = Join-Path $tools 'lib\apksigner.jar'
$aapt = Join-Path $tools 'aapt.exe'
$align = Join-Path $tools 'zipalign.exe'
$jvm = @('-XX:-UsePerfData', '-Duser.language=en', '-Duser.country=US',
    "-Djava.io.tmpdir=$env:TEMP", "-Duser.home=$env:TEMP", "-XX:ErrorFile=$env:TEMP\java-%p.log")
$keyOptions = @($jvm | ForEach-Object { '-J' + $_ })

function Assert-QaPrivatePath([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force
    $acl = Get-Acl -LiteralPath $Path
    $rules = $acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])
    if ($item.LinkType -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        $item.PSIsContainer -ne ($Path -eq $vault) -or ($item.PSIsContainer -and !$acl.AreAccessRulesProtected) -or
        $acl.GetOwner([Security.Principal.SecurityIdentifier]).Value -ne $sid.Value -or
        $rules.Count -ne 1 -or $rules[0].IdentityReference.Value -ne $sid.Value -or
        $rules[0].AccessControlType -ne 'Allow' -or $rules[0].FileSystemRights -ne 'FullControl') {
        throw 'QA signing storage requires an ordinary path controlled solely by the current Windows user.'
    }
}

function Write-QaNewFile([string]$Path, [byte[]]$Data) {
    Assert-StudioContinue
    $stream = [IO.File]::Open($Path, 'CreateNew', 'Write', 'None')
    try { $stream.Write($Data, 0, $Data.Length); $stream.Flush($true) }
    finally { $stream.Dispose() }
}

# Supply password bytes only to the two trusted JDK tools on a private pipe.
# Never print their diagnostics or inherit user-supplied JVM startup options.
function Invoke-QaTool([string]$Exe, [string[]]$Arguments, [int]$PasswordLines = 0) {
    Assert-StudioContinue
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $Exe
    $info.WorkingDirectory = [IO.Path]::GetDirectoryName($Exe)
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardInput = $info.RedirectStandardOutput = $info.RedirectStandardError = $true
    foreach ($name in @('JAVA_TOOL_OPTIONS', 'JDK_JAVA_OPTIONS', '_JAVA_OPTIONS', 'CLASSPATH')) {
        $info.EnvironmentVariables.Remove($name)
    }
    $info.Arguments = ($Arguments | ForEach-Object {
        if ($_ -match '["\r\n]|\\$') { throw 'Invalid tool argument.' }
        '"' + $_ + '"'
    }) -join ' '
    $process = [Diagnostics.Process]::Start($info)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        for ($i = 0; $i -lt $PasswordLines; $i++) {
            $process.StandardInput.BaseStream.Write($password, 0, $password.Length)
            $process.StandardInput.BaseStream.WriteByte(10)
        }
        $process.StandardInput.Close()
        $process.WaitForExit()
        $null = $stderr.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) { throw "QA tool failed: $([IO.Path]::GetFileName($Exe)) ($($process.ExitCode))." }
        return $stdout.GetAwaiter().GetResult()
    }
    finally { $process.Dispose() }
}

function Get-QaVersion([string]$Path) {
    $null = Invoke-QaTool $align @('-c', '4', $Path)
    $badging = Invoke-QaTool $aapt @('dump', 'badging', $Path)
    $header = [regex]::Match($badging, "\Apackage: name='([^']+)' versionCode='([0-9]+)'")
    if (!$header.Success -or $header.Groups[1].Value -cne $packageName) { throw 'Wrong QA package ID.' }
    $manifest = Invoke-QaTool $aapt @('dump', 'xmltree', $Path, 'AndroidManifest.xml')
    if ($manifest -notmatch '(?m)^\s*A: android:debuggable\([^)]*\)=\(type 0x12\)0x(?:ffffffff|1)\s*$' -or
        $manifest -match 'android:versionCodeMajor') {
        throw 'Require a debuggable QA application with an ordinary versionCode.'
    }
    $version = [int]$header.Groups[2].Value
    if ($version -lt $MinimumVersionCode -or $version -gt 2100000000) { throw 'Invalid or outdated QA versionCode.' }
    return $version
}

function Get-VerifiedQaApk([string]$Path, [string]$ExpectedPin) {
    $handle = [IO.File]::Open($Path, 'Open', 'Read', 'Read')
    try {
        $verified = Invoke-QaTool $java ($jvm + @('-jar', $signer, 'verify', '--print-certs', $Path))
        $certs = [regex]::Matches($verified, '(?im)^Signer #\d+ certificate SHA-256 digest:\s*([0-9a-f]{64})\s*$')
        if ($certs.Count -ne 1 -or $certs[0].Groups[1].Value -ne $ExpectedPin) { throw 'Signed QA certificate mismatch.' }
        return [ordered]@{
            packageName = $packageName
            certificateSha256 = $ExpectedPin.ToLowerInvariant()
            versionCode = Get-QaVersion $Path
            apkSha256 = (Get-FileHash -InputStream $handle -Algorithm SHA256).Hash.ToLowerInvariant()
        }
    }
    finally { $handle.Dispose() }
}

# Installation gates only need the caller's pin, not the signing lock or vault.
if ($Mode -eq 'Verify') {
    if (!$ExpectedCertificateSha256 -or !$InputApk -or $OutputApk) { throw 'Verification needs an APK and a pinned QA certificate.' }
    $apk = Get-Item -LiteralPath $InputApk
    if ($apk.PSIsContainer -or $apk.Extension -ne '.apk' -or $apk.LinkType) { throw 'Expected an ordinary APK file.' }
    Get-VerifiedQaApk $apk.FullName $ExpectedCertificateSha256 | ConvertTo-Json -Compress
    return
}

Add-Type -AssemblyName System.Security
$vault = 'D:\2_GamesCode\!PrivateSecrets\universal-gacha-simulator\qa-android'
$store = Join-Path $vault 'qa.p12'
$secretFile = Join-Path $vault 'password.dpapi'
$identityFile = Join-Path $vault 'identity.dpapi'
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User
$keys = @('-storetype', 'PKCS12', '-keystore', $store, '-alias', 'gacha-android-qa')

# Store the certificate pin and last accepted input together. A failed replace
# leaves the old record intact and any extra file blocks unattended recovery.
function Save-QaIdentity([int]$Version, [string]$Hash) {
    $bytes = [Text.Encoding]::ASCII.GetBytes("$fingerprint|$Version|$Hash")
    $encrypted = [Security.Cryptography.ProtectedData]::Protect($bytes, $entropy, 'CurrentUser')
    $pending = Join-Path $vault 'identity.new'
    Write-QaNewFile $pending $encrypted
    Assert-QaPrivatePath $pending
    if ($Mode -eq 'Initialize') { [IO.File]::Move($pending, $identityFile) }
    else { [IO.File]::Replace($pending, $identityFile, [System.Management.Automation.Language.NullString]::Value) }
    Assert-QaPrivatePath $identityFile
}

$receipt = Join-Path $env:STUDIO_OUTPUT_DIR ('qa-signing-' + $Mode.ToLowerInvariant() + '.json')
if ($Mode -eq 'Sign') {
    if (!$ExpectedCertificateSha256 -or !$InputApk -or !$OutputApk) { throw 'Signing requires both APK paths and a pinned QA certificate.' }
    foreach ($path in @($InputApk, $OutputApk)) {
        if ($path -notmatch '^D:\\.+\.apk$' -or [IO.Path]::GetFullPath($path) -ne $path) { throw 'Use absolute, canonical APK paths.' }
        Assert-StudioRun -Resources 'interface:gacha-signing' -OutputPath $path
    }
    if (!(Test-Path -LiteralPath $InputApk -PathType Leaf) -or (Test-Path -LiteralPath $OutputApk)) {
        throw 'Require an aligned input APK and a new output path.'
    }
    $receipt = $OutputApk + '.json'
} elseif ($InputApk -or $OutputApk -or ($Mode -eq 'Initialize' -and $ExpectedCertificateSha256)) {
    throw 'Unexpected signing parameters.'
}
Assert-StudioRun -Resources 'interface:gacha-signing' -OutputPath $receipt
if (Test-Path -LiteralPath $receipt) { throw 'The QA receipt already exists.' }
foreach ($tool in @($keytool, $java, $signer, $aapt, $align)) {
    if (!(Test-Path -LiteralPath $tool -PathType Leaf)) { throw 'Missing Unity JDK or Android SDK build tools.' }
}
$parent = [IO.DirectoryInfo]::new($vault).Parent
while ($parent) {
    if (!$parent.Exists -or ($parent.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Test-Path -LiteralPath (Join-Path $parent.FullName '.git'))) { throw 'Unsafe or missing parent of the QA vault.' }
    $parent = $parent.Parent
}

$entropy = [Text.Encoding]::ASCII.GetBytes($packageName)
$password = $null
$inputHandle = $null
try {
    if ($Mode -eq 'Initialize') {
        if (Test-Path -LiteralPath $vault) { throw 'QA storage already exists. Never overwrite or recreate a signing identity.' }
        $acl = [Security.AccessControl.DirectorySecurity]::new()
        $acl.SetOwner($sid)
        $acl.SetAccessRuleProtection($true, $false)
        $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($sid, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow'))
        Assert-StudioContinue
        if ($PSVersionTable.PSEdition -eq 'Desktop') { $null = [IO.Directory]::CreateDirectory($vault, $acl) }
        else { $null = [IO.FileSystemAclExtensions]::CreateDirectory($acl, $vault) }
        Assert-QaPrivatePath $vault
        if ([IO.Directory]::GetFileSystemEntries($vault).Length) { throw 'QA storage is not empty.' }
        $password = [byte[]]::new(48)
        $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
        try { $rng.GetBytes($password) } finally { $rng.Dispose() }
        $alphabet = [Text.Encoding]::ASCII.GetBytes('ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_')
        for ($i = 0; $i -lt $password.Length; $i++) { $password[$i] = $alphabet[$password[$i] -band 63] }
        Write-QaNewFile $secretFile ([Security.Cryptography.ProtectedData]::Protect($password, $entropy, 'CurrentUser'))
        Assert-QaPrivatePath $secretFile
        $null = Invoke-QaTool $keytool ($keyOptions + @('-genkeypair', '-keyalg', 'RSA', '-keysize', '3072',
            '-sigalg', 'SHA256withRSA', '-validity', '10000', '-dname', 'CN=Universal Gacha Offline QA') + $keys) 2
    } else {
        Assert-QaPrivatePath $vault
        if ([IO.Directory]::GetFileSystemEntries($vault).Length -ne 3) { throw 'Incomplete or unexpected QA signing files.' }
        Assert-QaPrivatePath $secretFile
        Assert-QaPrivatePath $identityFile
        $password = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($secretFile), $entropy, 'CurrentUser')
        if ($password.Length -ne 48) { throw 'Invalid QA credential.' }
    }
    Assert-QaPrivatePath $store
    $listing = Invoke-QaTool $keytool ($keyOptions + @('-list', '-v') + $keys) 1
    $pin = [regex]::Match($listing, '(?im)^\s*SHA-?256:\s*((?:[0-9a-f]{2}:){31}[0-9a-f]{2})\s*$')
    if (!$pin.Success -or $listing -notmatch 'Entry type: PrivateKeyEntry') { throw 'Missing QA private key or certificate.' }
    $fingerprint = $pin.Groups[1].Value.Replace(':', '').ToLowerInvariant()
    $version = 0
    $inputHash = ''
    if ($Mode -eq 'Initialize') { Save-QaIdentity 0 '' }
    else {
        $record = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($identityFile), $entropy, 'CurrentUser')
        $fields = [Text.Encoding]::ASCII.GetString($record).Split('|')
        if ($fields.Length -ne 3 -or $fields[0] -cne $fingerprint -or
            ($ExpectedCertificateSha256 -and $ExpectedCertificateSha256 -ne $fingerprint)) { throw 'QA certificate mismatch.' }
        $version = [int]$fields[1]
        $inputHash = $fields[2]
    }
    $result = [ordered]@{ mode = $Mode; packageName = $packageName; certificateSha256 = $fingerprint; versionCode = $version }
    if ($Mode -eq 'Sign') {
        $inputHandle = [IO.File]::Open($InputApk, 'Open', 'Read', 'Read')
        $next = Get-QaVersion $InputApk
        $hash = (Get-FileHash -LiteralPath $InputApk -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($next -lt $version -or ($next -eq $version -and $hash -ne $inputHash)) {
            throw 'QA downgrade or conflicting input for the same versionCode.'
        }
        $stage = Join-Path $env:STUDIO_OUTPUT_DIR ([Guid]::NewGuid().ToString('N') + '.apk')
        $null = Invoke-QaTool $java ($jvm + @('-jar', $signer, 'sign', '--ks', $store, '--ks-type', 'PKCS12',
            '--ks-key-alias', 'gacha-android-qa', '--ks-pass', 'stdin', '--key-pass', 'stdin',
            '--v4-signing-enabled', 'false', '--out', $stage, $InputApk)) 2
        $result = Get-VerifiedQaApk $stage $fingerprint
        if ($result.versionCode -ne $next) { throw 'Signed QA package version mismatch.' }
        $result.mode = $Mode
        $result.inputSha256 = $hash
        $result.debuggable = $true
        if ($next -gt $version) { Save-QaIdentity $next $hash }
        Assert-StudioContinue
        [IO.File]::Move($stage, $OutputApk)
    }
    $json = $result | ConvertTo-Json -Compress
    Write-QaNewFile $receipt ([Text.Encoding]::UTF8.GetBytes($json))
    Write-Output $json
}
finally {
    if ($null -ne $password) { [Array]::Clear($password, 0, $password.Length) }
    if ($null -ne $inputHandle) { $inputHandle.Dispose() }
}
