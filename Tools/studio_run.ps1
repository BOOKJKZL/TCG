# A separate checkout outside Basic keeps the standalone command contract.
$studioGame = 'universal-gacha-simulator'
$studioTestCompany = 'CodexGachaGalleryQA'
$studioTestProduct = 'StudioGachaQA'
$studioGameRoot = (Get-Item -LiteralPath $PSScriptRoot).Parent
$studioManaged = $studioGameRoot.Parent.Name -eq '001_Games' -or [bool]$env:STUDIO_RESOURCE_RUN
if ($studioManaged) {
    if ($studioGameRoot.Parent.Name -eq '001_Games') {
        $env:STUDIO_BASIC_ROOT = $studioGameRoot.Parent.Parent.FullName
    }
    . (Join-Path $env:STUDIO_BASIC_ROOT '.agents/skills/studio-ops/scripts/game_run.ps1')
    function Assert-StudioProductIdentity {
        if ($env:STUDIO_UNITY_COMPANY -cne 'Personal' -or $env:STUDIO_UNITY_PRODUCT -cne 'Universal Gacha Simulator') {
            throw 'The full product audit and release builds require separately isolated production settings.'
        }
    }
    function Assert-StudioReleaseRun {
        Assert-StudioRun -Resources 'unity','build:gacha-release','interface:gacha-signing'
        Assert-StudioProductIdentity
    }
}
else {
    function Assert-StudioContinue {}
}
