[CmdletBinding()]
param(
    [ValidateRange(1,65535)] [int] $Port = 8765,
    [ValidatePattern('^[A-Za-z0-9_.-]{1,80}$')] [string] $Page,
    [string] $InstallDirectory,
    [switch] $RefreshWidget,
    [switch] $NoStartup,
    [switch] $StartAtSignIn,
    [switch] $RunNow,
    [switch] $OfferLauncherSetup,
    [switch] $Uninstall
)
$ErrorActionPreference = 'Stop'
$defaultRoot = Join-Path $env:LOCALAPPDATA 'SpellBox'
$root = if ($InstallDirectory) { [IO.Path]::GetFullPath($InstallDirectory) } else { $defaultRoot }
$app = Join-Path $root 'app'
$data = Join-Path $root 'data'
$exe = Join-Path $app 'SpellBox.exe'
$source = Join-Path $PSScriptRoot 'SpellBox.exe'
$marker = Join-Path $root 'installed.json'
$register = $root -eq $defaultRoot
$settingsLink = Join-Path ([Environment]::GetFolderPath('Programs')) 'SpellBox Settings.lnk'
$startupLink = Join-Path ([Environment]::GetFolderPath('Startup')) 'SpellBox Connector.lnk'
$address = "http://127.0.0.1:$Port"
if ($NoStartup -and $StartAtSignIn) { throw 'Choose a single startup preference.' }
if ($Page -and $RefreshWidget) { throw 'Choose a destination page or refresh the installed tile.' }
$startup = -not $NoStartup

try {
    $info = Invoke-RestMethod "$address/api/info" -TimeoutSec 3
    if ($info.os -ne 'windows' -or [version]($info.version -split '-', 2)[0] -lt [version]'0.10.4') {
        throw 'Expected official Windows PhoneBox 0.10.4 or later.'
    }
    $config = Invoke-RestMethod "$address/api/settings" -TimeoutSec 3
} catch {
    throw "Start official PhoneBox 0.10.4 or later on Windows at port $Port, then try again."
}
if (Test-Path -LiteralPath $marker) {
    $previous = Get-Content -LiteralPath $marker -Raw | ConvertFrom-Json
    if ($previous.port -ne $Port) { throw "Use -Port $($previous.port) for this SpellBox installation." }
    if (!$NoStartup -and !$StartAtSignIn -and $null -ne $previous.startup) { $startup = [bool]$previous.startup }
} elseif ((Test-Path -LiteralPath $root) -and (Get-ChildItem -LiteralPath $root -Force | Select-Object -First 1)) {
    throw 'Choose an empty installation directory or the existing SpellBox installation.'
}
if ($Uninstall -and -not (Test-Path -LiteralPath $exe)) { return }
if (-not $Uninstall -and -not (Test-Path -LiteralPath $source -PathType Leaf)) {
    throw 'Extract the complete SpellBox Windows ZIP before running setup.'
}
if ($register) {
    foreach ($path in $settingsLink,$startupLink) {
        if ((Test-Path -LiteralPath $path) -and (New-Object -ComObject WScript.Shell).CreateShortcut($path).TargetPath -ne $exe) {
            throw 'A Windows shortcut with the same name already exists.'
        }
    }
}

$shortcut = @($config.shortcuts | Where-Object id -eq 'phonebox-wow-action') | Select-Object -First 1
$tiles = @(
    foreach ($configuredPage in $config.pages) {
        foreach ($widget in $configuredPage.widgets) {
            if ($widget.id -eq 'phonebox-wow-deck' -and ($widget.options.html -like '<!-- phonebox-wow community widget -->*')) {
                @{ pageId = $configuredPage.id; widget = $widget }
            }
        }
    }
)
New-Item -ItemType Directory -Path $app,$data -Force | Out-Null
if (-not (Test-Path -LiteralPath $marker)) { @{ port = $Port } | ConvertTo-Json | Set-Content -LiteralPath $marker -Encoding utf8 }
if ($tiles.Count -eq 1 -and $shortcut -and [IO.Path]::IsPathRooted([string]$shortcut.cmd) -and
    [IO.Path]::GetFileName([string]$shortcut.cmd) -eq 'SpellBox.exe' -and $shortcut.args -like 'run {value} --port *') {
    $oldDirectory = Split-Path -LiteralPath $shortcut.cmd
    $siblingData = Join-Path (Split-Path $oldDirectory -Parent) 'data'
    $oldState = if ((Split-Path $oldDirectory -Leaf) -eq 'app' -and (Test-Path -LiteralPath $siblingData)) { $siblingData } else { $oldDirectory }
    foreach ($name in 'launchers.json','deck.local.json') {
        $from = Join-Path $oldState $name
        $to = Join-Path $data $name
        if ((Test-Path -LiteralPath $from -PathType Leaf) -and !(Test-Path -LiteralPath $to)) {
            Copy-Item -LiteralPath $from -Destination $to
        }
    }
}
$backup = Join-Path (Join-Path $root 'backups') ([DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,6))
New-Item -ItemType Directory -Path $backup -Force | Out-Null
@{ widgets = $tiles; shortcut = $(if ($tiles.Count) { $shortcut }) } | ConvertTo-Json -Depth 25 |
    Set-Content -LiteralPath (Join-Path $backup 'phonebox-spellbox.json') -Encoding utf8
foreach ($name in 'launchers.json','deck.local.json') {
    $file = Join-Path $data $name
    if (Test-Path -LiteralPath $file -PathType Leaf) { Copy-Item -LiteralPath $file -Destination $backup }
}

function Invoke-Connector([string]$arguments) {
    $run = Start-Process -FilePath $exe -ArgumentList "$arguments --port $Port" -Wait -PassThru -NoNewWindow
    if ($run.ExitCode -ne 0) {
        throw 'SpellBox could not update its widget. For an existing page, leave a free 6 x 4 landscape area in Pages > Layout. Run setup without -Page for a dedicated page.'
    }
}
function Set-SpellBoxLink([string]$path, [string]$arguments) {
    if ($arguments) {
        $link = (New-Object -ComObject WScript.Shell).CreateShortcut($path)
        $link.TargetPath = $exe
        $link.IconLocation = "$exe,0"
        $link.Arguments = "$arguments --port $Port"
        $link.WorkingDirectory = $data
        $link.Save()
    } elseif (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
}

$wasRunning = $false
Get-Process -Name SpellBox -ErrorAction SilentlyContinue | Where-Object Path -eq $exe | ForEach-Object {
    $wasRunning = $true
    Stop-Process -InputObject $_
    $_.WaitForExit()
}
if ($Uninstall) {
    Invoke-Connector 'uninstall'
    if ($register) {
        Set-SpellBoxLink $settingsLink ''
        Set-SpellBoxLink $startupLink ''
    }
    Remove-Item -LiteralPath $exe
    Write-Host 'Connector and widget removed. The page, local data, backups and WoW add-on were kept.'
    return
}

$oldExe = Join-Path $backup 'SpellBox.exe'
if (Test-Path -LiteralPath $exe) { Move-Item -LiteralPath $exe -Destination $oldExe }
try {
    Copy-Item -LiteralPath $source -Destination $exe
    $operation = if ($RefreshWidget) { 'refresh-widget' } elseif ($Page) { "install-on $Page" } else { 'install' }
    Invoke-Connector $operation
} catch {
    if (Test-Path -LiteralPath $exe) { Remove-Item -LiteralPath $exe }
    if (Test-Path -LiteralPath $oldExe) {
        Move-Item -LiteralPath $oldExe -Destination $exe
        if ($wasRunning) { Start-Process -FilePath $exe -ArgumentList "watch --port $Port" -WindowStyle Hidden }
    }
    throw
}
if (Test-Path -LiteralPath $oldExe) { Remove-Item -LiteralPath $oldExe }
@{ port = $Port; startup = $startup } | ConvertTo-Json | Set-Content -LiteralPath $marker -Encoding utf8
if ($register) {
    Set-SpellBoxLink $settingsLink 'settings'
    if ($startup) { Set-SpellBoxLink $startupLink 'watch' } else { Set-SpellBoxLink $startupLink '' }
}
if ($startup -or $wasRunning -or $RunNow) {
    Start-Process -FilePath $exe -ArgumentList "watch --port $Port" -WorkingDirectory $data -WindowStyle Hidden
}
Write-Host 'SpellBox is installed. Use Pages > Layout in PhoneBox to move and resize it.'
if ($OfferLauncherSetup) {
    $choice = Read-Host 'Optional WoW launchers. Enter S to open Setup, E to edit the local file, or press Enter to skip'
    switch ($choice.Trim().ToLowerInvariant()) {
        's' { Start-Process -FilePath $exe -ArgumentList "settings --port $Port" -WindowStyle Hidden }
        'e' {
            $localLaunchers = Join-Path $data 'launchers.json'
            if (!(Test-Path -LiteralPath $localLaunchers)) {
                $template = Join-Path $PSScriptRoot 'launchers.example.json'
                [IO.File]::Copy($template, $localLaunchers, $false)
            }
            Start-Process -FilePath 'notepad.exe' -ArgumentList ('"' + $localLaunchers + '"')
        }
    }
}
Write-Host 'Open SpellBox Settings from Start to configure launchers or enable game input.'
