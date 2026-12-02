#Requires -Version 7.4
param([string] $OutputDirectory)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = 'src/PhoneBox.Wow.csproj'
$addon = 'wow/PhoneBoxSpellbook'
$toc = 'PhoneBoxSpellbook.toc'
$version = ([xml](Get-Content -LiteralPath (Join-Path $root $project) -Raw)).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+-beta\.\d+$') { throw 'Expected a beta version in the connector project.' }
if ((Get-Content -LiteralPath (Join-Path $root "$addon/$toc")) -notcontains "## Version: $version") { throw 'The TOC and connector versions differ.' }
if (!$OutputDirectory) { $OutputDirectory = Join-Path $root "dist/beta/$version" }
$output = [IO.Path]::GetFullPath($OutputDirectory)
$build = Join-Path ([IO.Path]::GetTempPath()) ("spellbox-build-" + [Guid]::NewGuid().ToString('N'))
$stage = Join-Path $build 'source'
$publish = Join-Path $build 'publish'
$windows = Join-Path $build 'windows'
$wow = Join-Path $build 'wow'
New-Item -Type Directory -Path $stage,$publish,$windows,$wow,$output -Force | Out-Null

$sourceFiles = @(
    '.gitignore', '.gitattributes', '.github/workflows/beta.yml', '.github/workflows/curseforge-staging.yml',
    '.github/ISSUE_TEMPLATE/bug.yml', '.github/ISSUE_TEMPLATE/feature.yml',
    'README.md', 'CHANGELOG.md', 'CONTRIBUTING.md', 'LICENSE', 'PRIVACY.md', 'SECURITY.md', 'THIRD-PARTY-NOTICES.md', 'deck.example.json',
    'docs/Install.md', 'docs/Release-Notes.md', 'docs/CurseForge.md', 'docs/CurseForge-Description.md', 'docs/Upstream-Listing.md', 'docs/Verification.md',
    'docs/media/spellbox-icon.png', 'docs/media/landscape-home.png', 'docs/media/portrait-stealth.png', 'docs/media/landscape-pet-journal.png',
    'src/Artwork.cs', 'src/Cinzel-OFL.txt', 'src/Deck.cs', 'src/GameIcons.cs', 'src/GameInput.cs', 'src/GameLaunchers.cs',
    'src/LocalFiles.cs', 'src/MenuEditor.cs', 'src/MenuPackets.cs', $project, 'src/PhoneBoxClient.cs', 'src/Preferences.cs',
    'src/Program.cs', 'src/SettingsPage.cs', 'src/SetupWindow.cs', 'src/Updates.cs', 'src/WowSpellbook.cs', 'src/WowStealth.cs', 'src/launcher-art.css', 'src/spells-folder.jpg', 'src/widget.html',
    'tests/SpellBox.Tests.csproj', 'tests/SpellBoxTests.cs', 'tests/Test-StockPhoneBox.ps1', 'tests/stock-panel.cjs',
    'installer/Install-SpellBox.cmd', 'installer/Install-SpellBox.ps1', 'installer/launchers.example.json', 'tools/Build-Beta.ps1',
    'android-launcher/AndroidManifest.xml', 'android-launcher/LauncherActivity.java', 'android-launcher/Build-Launcher.ps1',
    "$addon/Bindings.xml", "$addon/FormData.lua", "$addon/PhoneBoxSpellbook.lua", "$addon/$toc"
)

function Copy-Files([string] $from, [string] $to, [string[]] $files) {
    foreach ($entry in $files) {
        $destination = Join-Path $to $entry
        New-Item -Type Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $from $entry) -Destination $destination
    }
}
function Assert-Text([string] $file) {
    if ([IO.Path]::GetExtension($file) -in '.png','.jpg') { return }
    $sensitive = @(
        '(?i)[A-Z]:[/\\]Users[/\\][^\s''"<>]+[/\\]', '/(?:Users|home)/[A-Za-z0-9_.-]+/',
        '(?i)\b(?:ghp_|gho_|github_pat_|sk_live_|sk-proj-|akia)[A-Za-z0-9_-]{16,}\b',
        '-----BEGIN (?:[A-Z]+ )?PRIVATE KEY-----',
        '(?i)\b(?:clientSecret|apiKey|pairingKey|password|CURSEFORGE_TOKEN)\s*["'']?\s*[:=]\s*["''][A-Za-z0-9_\-.]{14,}["'']',
        '\b(?:192\.168|10\.\d{1,3}|172\.(?:1[6-9]|2\d|3[01]))\.\d{1,3}\.\d{1,3}\b'
    )
    $contents = Get-Content -LiteralPath $file -Raw
    if ($sensitive | Where-Object { $contents -match $_ }) {
        throw "Potential sensitive content in $([IO.Path]::GetFileName($file)). Review without logging the matching value."
    }
}
function New-VerifiedZip([string] $folder, [string[]] $files, [string] $name) {
    $path = Join-Path $output $name
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
    $zip = [IO.Compression.ZipFile]::Open($path, 'Create')
    try {
        foreach ($file in ($files | Sort-Object -CaseSensitive)) {
            $entry = $zip.CreateEntry($file)
            $entry.LastWriteTime = [DateTimeOffset]'2000-01-01T00:00:00Z'
            $inputFile = [IO.File]::OpenRead((Join-Path $folder $file))
            try {
                $stream = $entry.Open()
                try { $inputFile.CopyTo($stream) } finally { $stream.Dispose() }
            } finally { $inputFile.Dispose() }
        }
    } finally { $zip.Dispose() }
    $unpacked = Join-Path $build ($name + '.check')
    [IO.Compression.ZipFile]::ExtractToDirectory($path, $unpacked)
    $actual = Get-ChildItem -LiteralPath $unpacked -File -Recurse -Force | ForEach-Object {
        [IO.Path]::GetRelativePath($unpacked, $_.FullName).Replace('\','/')
    }
    if (Compare-Object $files @($actual) -CaseSensitive) { throw "Unexpected archive contents in $name." }
    foreach ($file in $files) {
        if ((Get-FileHash -LiteralPath (Join-Path $folder $file)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $unpacked $file)).Hash) {
            throw "Archive verification failed for $file."
        }
    }
    Get-FileHash -LiteralPath $path
}

try {
    Copy-Files $root $stage $sourceFiles
    foreach ($file in $sourceFiles) { Assert-Text (Join-Path $stage $file) }
    dotnet test (Join-Path $stage 'tests/SpellBox.Tests.csproj') -c Release --nologo
    if ($LASTEXITCODE) { throw 'SpellBox tests failed.' }
    dotnet publish (Join-Path $stage $project) -c Release -r win-x64 --self-contained true --nologo -o $publish `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false `
        -p:ContinuousIntegrationBuild=true "-p:PathMap=$stage=/_/SpellBox"
    if ($LASTEXITCODE) { throw 'SpellBox publish failed.' }

    Copy-Item -LiteralPath (Join-Path $publish 'SpellBox.exe') -Destination $windows
    foreach ($name in 'Install-SpellBox.cmd','Install-SpellBox.ps1','launchers.example.json') {
        Copy-Item -LiteralPath (Join-Path $stage "installer/$name") -Destination $windows
    }
    foreach ($name in 'README.md','PRIVACY.md','LICENSE','THIRD-PARTY-NOTICES.md','deck.example.json','src/Cinzel-OFL.txt','docs/Install.md') {
        Copy-Item -LiteralPath (Join-Path $stage $name) -Destination $windows
    }
    $runtimeNotices = @()
    $assets = Get-Content -LiteralPath (Join-Path $stage 'src/obj/project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
    $resolved = dotnet msbuild (Join-Path $stage $project) -nologo -p:RuntimeIdentifier=win-x64 -p:SelfContained=true -t:ResolveFrameworkReferences -getItem:RuntimePack
    if ($LASTEXITCODE) { throw 'Could not resolve Windows runtime licenses.' }
    $packs = ($resolved | ConvertFrom-Json).Items.RuntimePack
    foreach ($id in 'Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64') {
        $pack = $packs | Where-Object NuGetPackageId -eq $id | Select-Object -First 1
        $relative = $id.ToLowerInvariant() + '/' + $pack.NuGetPackageVersion
        $location = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ $relative } |
            Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
        if (!$location) { throw "Could not locate license files for $id." }
        foreach ($notice in Get-ChildItem -LiteralPath $location -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)(\.TXT)?$') {
            $name = "$id-$($notice.Name)"
            Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $windows $name)
            $runtimeNotices += $name
        }
    }
    $exePath = Join-Path $windows 'SpellBox.exe'
    if ((Get-Item -LiteralPath $exePath).VersionInfo.ProductVersion -notlike "$version*") {
        throw 'The Windows binary version differs from the beta metadata.'
    }
    $bytes = [IO.File]::ReadAllBytes($exePath)
    $bin = [Text.Encoding]::Latin1.GetString($bytes)
    $unicode = [Text.Encoding]::Unicode.GetString($bytes)
    if ($bin -match '(?i)spellbox\.pdb|WoWIconIndex|Gethe/wow-ui-textures|render\.worldofwarcraft\.com|spellbox-build-[a-f0-9]{32}[/\\]source' -or
        $bin.Contains($stage, [StringComparison]::OrdinalIgnoreCase) -or $unicode.Contains($stage, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'The binary contains excluded debug or artwork metadata.'
    }

    $addonFiles = @('PhoneBoxSpellbook/Bindings.xml','PhoneBoxSpellbook/FormData.lua','PhoneBoxSpellbook/PhoneBoxSpellbook.lua',"PhoneBoxSpellbook/$toc")
    Copy-Files (Join-Path $stage 'wow') $wow $addonFiles
    Copy-Item -LiteralPath (Join-Path $stage 'LICENSE') -Destination (Join-Path $wow 'PhoneBoxSpellbook/LICENSE')
    $addonFiles += 'PhoneBoxSpellbook/LICENSE'
    $windowsFiles = @('SpellBox.exe','Install-SpellBox.cmd','Install-SpellBox.ps1','launchers.example.json','README.md','PRIVACY.md','LICENSE','THIRD-PARTY-NOTICES.md','deck.example.json','Cinzel-OFL.txt','Install.md') + $runtimeNotices
    $hashes = @(
        New-VerifiedZip $wow $addonFiles "SpellBox-WoW-Forever-$version.zip"
        New-VerifiedZip $windows $windowsFiles "SpellBox-Windows-x64-$version.zip"
        New-VerifiedZip $stage $sourceFiles "SpellBox-Source-$version.zip"
    )
    $hashes | ForEach-Object { "$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))" } |
        Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding ascii
    $hashes | Format-Table -Property Hash,Path -AutoSize
} finally {
    $temporaryRoot = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
    $finalPath = [IO.Path]::GetFullPath($build)
    if ((Split-Path -Parent $finalPath) -eq $temporaryRoot -and (Split-Path -Leaf $finalPath) -match '^spellbox-build-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $finalPath -Recurse -Force
    }
}
