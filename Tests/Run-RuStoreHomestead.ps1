#Requires -Version 7.4
# Use the committed Android profile in a private project. No install, signing or device access.
[CmdletBinding()]
param(
    [ValidateSet('Smoke','Full','Film','Admin','Regression')][string]$Suite = 'Full',
    [string]$Unity
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$version = '2022.3.62f2'
if (-not $Unity) { $Unity = Join-Path $root "Builds\Toolchain\Unity$version\Editor\Unity.exe" }
$Unity = (Resolve-Path -LiteralPath $Unity).Path
if ((Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -ne ($version + '_7670c08855a9')) {
    throw "Use exactly Unity $version (7670c08855a9)"
}
$gitHead = git -C $root rev-parse --verify HEAD
if ($LASTEXITCODE -or $gitHead -notmatch '^[a-f0-9]{40}$') { throw 'Expected a Git checkout' }
$changes = git -C $root status --porcelain -- Assets Packages ProjectSettings 'Tests/*.cs'
if ($LASTEXITCODE -or $changes) { throw "This runner uses HEAD. Uncommitted game or test source files detected.`n$changes" }
$builds = Join-Path $root 'Builds'
if (-not (Test-Path -LiteralPath $builds)) { New-Item -ItemType Directory -Path $builds | Out-Null }
if ((Get-Item -LiteralPath $builds).Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw 'Builds must be a project-local folder'
}
$name = 'H' + [Guid]::NewGuid().ToString('N').Substring(0,8)
$fixture = (New-Item -ItemType Directory -Path (Join-Path $builds $name)).FullName
$regression = $Suite -eq 'Regression'
# Legacy checks write to ../ and ../../../Publishing/Previews. Both must stay in the fixture.
$project = if ($regression) { (New-Item -ItemType Directory -Path "$fixture\R\U\P").FullName } else { $fixture }
$report = Join-Path $project 'Builds\Results'
$log = (New-Item -ItemType Directory -Path "$report\log").FullName
New-Item -ItemType Directory -Path "$report\probe" | Out-Null
Write-Output "Source $gitHead, reports $report"
$gitHead | Set-Content -LiteralPath "$report\commit.txt"
# 7.4+ preserves the native binary data between git and tar. No working files are copied.
git -C $root -c core.autocrlf=false archive --format=tar $gitHead -- Assets Packages ProjectSettings Tests |
    tar.exe -xf - -C $project
if ($LASTEXITCODE) { throw 'Could not extract the committed project' }
$settings = Get-Content -Raw -LiteralPath "$project\ProjectSettings\ProjectSettings.asset"
$profile = Get-Content -LiteralPath "$project\ProjectSettings\ProjectVersion.txt"
if ($profile -notcontains "m_EditorVersion: $version" -or
    $settings -notmatch '(?m)^ +Android: com\.joe6355\.lastsoldier\.rustore\s*$' -or
    $settings -notmatch '(?m)^ +Android: [^ \r\n]*\bLAST_SOLDIER_RUSTORE\b' -or
    $settings -match 'LAST_SOLDIER_RUSTORE_QA') { throw 'Unexpected Android profile' }
if ($Suite -eq 'Admin') {
    # The QA symbol belongs only to this disposable Editor project.
    $tail = ';StickyAdv_yg;LAST_SOLDIER_RUSTORE'
    if ($settings.Split($tail).Count -ne 2) { throw 'Expected one Android scripting group' }
    $settings = $settings.Replace($tail, $tail + ';LAST_SOLDIER_RUSTORE_QA')
    if ($settings -notmatch '(?m)^ +Android: [^ \r\n]*LAST_SOLDIER_RUSTORE;LAST_SOLDIER_RUSTORE_QA') {
        throw 'Unexpected QA symbols'
    }
    [IO.File]::WriteAllText("$project\ProjectSettings\ProjectSettings.asset", $settings, [Text.UTF8Encoding]::new($false))
}
$tests = (New-Item -ItemType Directory -Path "$project\Assets\Editor\HomesteadQA").FullName
'Isolated fixture only' | Set-Content -LiteralPath "$project\Builds\.homestead-disposable"
$steps = [ordered]@{ Smoke='smoke' }
if ($regression) {
    $steps = [ordered]@{
        'LegacyFontChecks.Run'='font'
        'ReleaseAssetChecks.Run'='release-asset-checks'
        'SpriteAtlasChecks.Run'='sprite-atlas-v18-checks'
        'RuStoreChecks.Run'='startup'
        'RuStoreChecks.RunGameplayChecks'='gameplay'
        'RuStoreChecks.RunCrossbowChecks'='crossbow'
        'RuStoreChecks.RunSortieChecks'='sorties'
        'RuStoreChecks.RunWinterChecks'='winter'
        'RuStoreChecks.RunHudProfile'='hud'
        'CrimsonArenaChecks.Run'='crimson-v19-checks'
        'HolyEnemyChecks.Run'='holy-v17-checks'
        'ShaulaChecks.Run'='shaula-v24-checks'
        'ShotgunChecks.Run'='shotgun-checks'
        'PortalTutorialChecks.Run'='portal-v20-checks'
        'LocalizationChecks.Run'='localization-checks'
        'FriendlyDefeatChecks.Run'='friendly-defeat-checks'
        'GameplayFixesV16Checks.Run'='gameplay-v16-checks'
        'VisualRestorationChecks.Run'='visual-restoration-runtime'
    }
    New-Item -ItemType Directory -Path "$fixture\Publishing\Previews" | Out-Null
    $manifests = 'Publishing/character-replacements.json','Publishing/interface-sprite-provenance.json','Publishing/holy-enemies-v17-assets.json'
    git -C $root -c core.autocrlf=false archive --format=tar $gitHead -- $manifests | tar.exe -xf - -C $fixture
    if ($LASTEXITCODE) { throw 'Could not extract the committed asset manifests' }
    # This atlas alone was recorded with Windows line endings. ReleaseAssetChecks verifies its exact SHA-256.
    $atlas = Join-Path $project 'Assets\Sprits\SlimeVariantAtlas.png.meta'
    [IO.File]::WriteAllText($atlas, [IO.File]::ReadAllText($atlas).ReplaceLineEndings("`r`n"), [Text.UTF8Encoding]::new($false))
    foreach ($class in ($steps.Keys | ForEach-Object { $_.Split('.')[0] } | Sort-Object -Unique)) {
        Copy-Item -LiteralPath "$project\Tests\$class.cs" -Destination $tests
    }
} elseif ($Suite -eq 'Admin') {
    $steps = [ordered]@{ Admin='admin'; AdminAgain='admin-again' }
} elseif ($Suite -ne 'Smoke') {
    # Week and Again reopen the same isolated save as Skills. Preserve this order.
    $steps += [ordered]@{ Fields='fields'; Paths='brush'; Portals='portals'; Sorties='sorties'; Run='acceptance'; Traversal='traversal'; Skills='skills'; Week='week';
        Again='again'; Dash='dash'; Ambience='ambience'; Arena='arena' }
}
if ($Suite -eq 'Film') { $steps += [ordered]@{ Movie='movie'; Playback='playback' } }
if (-not $regression) {
    foreach ($file in (Get-ChildItem -LiteralPath "$project\Tests" -File)) {
        if ($file.Name -match '^(HomesteadChecks(\.\w+)?|LocalizationChecks|CampLayoutChecks|CabbageMarketChecks)\.cs$') {
            Copy-Item -LiteralPath $file.FullName -Destination $tests
        }
    }
}
foreach ($method in $steps.Keys) {
    $id = $steps[$method]
    $trace = Join-Path $log "$id.log"
    $entry = if ($regression) { $method } else { "HomesteadChecks.$method" }
    $fontCheck = $method -eq 'LegacyFontChecks.Run'
    $argsList = @('-batchmode','-projectPath',('"' + $project + '"'),'-buildTarget','Android',
        '-force-d3d11','-screen-width','1280','-screen-height','720','-job-worker-count','4',
        '-logFile',('"' + $trace + '"'),'-executeMethod',$entry)
    # Only the font check returns synchronously without calling EditorApplication.Exit.
    if ($fontCheck) { $argsList += '-quit' }
    $start = @{
        FilePath = $Unity
        WorkingDirectory = $project
        ArgumentList = $argsList
        Environment = @{ HOMESTEAD_ARTIFACTS = $report }
        WindowStyle = 'Hidden'
        PassThru = $true
    }
    $begin = [DateTime]::UtcNow
    $editor = Start-Process @start
    Write-Output "Running $method (Unity PID $($editor.Id))"
    $editor.WaitForExit()
    $result = Join-Path $report "$id.txt"
    if ($regression -and $editor.ExitCode -eq 0) {
        if ($fontCheck) {
            $pass = Select-String -LiteralPath $trace -SimpleMatch 'LEGACY_FONT_PASS:' | Select-Object -First 1
            if ($pass) { @('PASS',$pass.Line) | Set-Content -LiteralPath $result }
        } else {
            $source = if ($method.StartsWith('RuStoreChecks.')) {
                Join-Path $project 'Builds\RuStoreValidation\editor-checks.txt'
            } else { Join-Path (Split-Path -Parent $project) "$id.txt" }
            # Several methods share a single output path. Never accept the previous result.
            if ((Get-Item -LiteralPath $source).LastWriteTimeUtc -lt $begin) { throw "Stale output: $source" }
            Copy-Item -LiteralPath $source -Destination $result
        }
    }
    if ($editor.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $result) -or
        (Get-Content -LiteralPath $result -TotalCount 1) -cne 'PASS') {
        throw "Check failed at $method. Inspect $trace"
    }
    Write-Output "PASS $result"
}
