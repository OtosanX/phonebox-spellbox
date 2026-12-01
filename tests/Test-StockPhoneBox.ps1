param(
  [Parameter(Mandatory)] [string] $AgentSource,
  [Parameter(Mandatory)] [string] $Companion,
  [ValidateRange(0, 65535)] [int] $Port = 0,
  [string[]] $IgnoreUsbSerial = @(),
  [string] $Installer,
  [switch] $Native
)
$ErrorActionPreference = 'Stop'
if ($Port -eq 8765) { throw 'Use a separate test port.' }
if (!$Port) {
  $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
  $listener.Start()
  $Port = $listener.LocalEndpoint.Port
  $listener.Stop()
}
$stock = (Resolve-Path -LiteralPath $AgentSource).Path
$companionPath = (Resolve-Path -LiteralPath $Companion).Path
$base = "http://127.0.0.1:$Port"
$work = Join-Path $PSScriptRoot ('../dist/test-' + [Guid]::NewGuid().ToString('N'))
$work = (New-Item -ItemType Directory -Path $work).FullName
$agentProject = Join-Path $work 'stock/agent/PhoneBox.Agent'
$panelDir = Join-Path $work 'stock/android/app/src/main/assets'
New-Item -ItemType Directory -Path $agentProject, $panelDir -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $stock 'agent/PhoneBox.Agent') -Exclude bin,obj |
  Copy-Item -Destination $agentProject -Recurse
Copy-Item -LiteralPath (Join-Path $stock 'android/app/src/main/assets/www') -Destination $panelDir -Recurse

# Even with --config, PhoneBox uses the Windows profile for PushStore and logs.
# Redirect those state directories only in the test copy. Keep the agent, public APIs and panel otherwise stock.
$paths = Join-Path $agentProject 'AppPaths.cs'
$source = [IO.File]::ReadAllText($paths)
foreach ($kind in @('ApplicationData', 'LocalApplicationData')) {
  $original = "Environment.GetFolderPath(Environment.SpecialFolder.$kind)"
  if (!$source.Contains($original)) { throw 'Review the stock state paths before using this test harness.' }
  $replacement = 'Path.Combine(Environment.GetEnvironmentVariable("SPELLBOX_TEST_STATE") ?? throw new InvalidOperationException("Missing isolated test state"), "' + $kind + '")'
  $source = $source.Replace($original, $replacement)
}
[IO.File]::WriteAllText($paths, $source)
$agentOutput = Join-Path $work 'agent-build'
dotnet publish (Join-Path $agentProject 'PhoneBox.Agent.csproj') -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained false --nologo -o $agentOutput
if ($LASTEXITCODE -ne 0) { throw 'Could not build the isolated stock agent.' }
$agentPath = Join-Path $agentOutput 'PhoneBoxAgent.exe'
$testCompanion = Join-Path $work 'companion'
New-Item -ItemType Directory -Path $testCompanion | Out-Null
Copy-Item -Path (Join-Path (Split-Path $companionPath) 'SpellBox.*') -Destination $testCompanion
$companionPath = Join-Path $testCompanion 'SpellBox.exe'
$config = Join-Path $work 'config.json'
$fixture = '{"display":{"openOnConnect":false},"night":{"enabled":false},"updates":{"auto":false},"lan":{"enabled":false},"pages":[{"id":"fixture","title":"Other page","enabled":true,"widgets":[{"id":"other","type":"note","x":0,"y":0,"w":4,"h":3}]}],"shortcuts":[]}' | ConvertFrom-Json -AsHashtable
$fixture.ignoredDeviceSerials = $IgnoreUsbSerial
# Gives the test agent a Windows executable that cannot access, pair, or reverse a device.
$fixture.adbPath = (Get-Command where.exe -CommandType Application | Select-Object -First 1).Source
[IO.File]::WriteAllText($config, ($fixture | ConvertTo-Json -Depth 10))
$running = Start-Process -FilePath $agentPath -ArgumentList @('--config', ('"' + $config + '"'), '--port', "$Port") -WindowStyle Hidden -PassThru -Environment @{ SPELLBOX_TEST_STATE = $work }
try {
  $ready = $false
  for ($attempt = 0; $attempt -lt 35 -and !$ready -and !$running.HasExited; $attempt++) {
    try { $ready = (Invoke-WebRequest "$base/api/settings" -TimeoutSec 1).StatusCode -eq 200 }
    catch { Start-Sleep -Milliseconds 300 }
  }
  if (!$ready -or $running.HasExited) { throw 'The isolated official agent did not start.' }
  $initialUpdate = Invoke-RestMethod "$base/api/update"
  $initialUpdatePrefs = (Invoke-RestMethod "$base/api/settings").updates | ConvertTo-Json -Compress
  $initialAgentHash = (Get-FileHash -LiteralPath $agentPath).Hash
  function Assert-PhoneBoxUpdaterUnchanged {
    $update = Invoke-RestMethod "$base/api/update"
    $prefs = (Invoke-RestMethod "$base/api/settings").updates | ConvertTo-Json -Compress
    if ($update.installed -ne $initialUpdate.installed -or $update.auto -ne $initialUpdate.auto -or
        $update.status.agentVersion -ne $initialUpdate.status.agentVersion -or $prefs -ne $initialUpdatePrefs -or
        (Get-FileHash -LiteralPath $agentPath).Hash -ne $initialAgentHash) {
      throw 'A SpellBox operation changed the PhoneBox updater state, settings, or executable.'
    }
  }
  function Invoke-SpellBox([string] $action) {
    $result = Start-Process -FilePath $companionPath -ArgumentList @($action, '--port', "$Port") -WindowStyle Hidden -Wait -PassThru
    if ($result.ExitCode -ne 0) { throw "SpellBox $action exited $($result.ExitCode)" }
  }
  $install = if ($Native) { 'install-native' } else { 'install' }
  if ($Installer) {
    $package = (Resolve-Path -LiteralPath $Installer).Path
    $installedFolder = Join-Path $work 'installed'
    & $package -Port $Port -Page fixture -NoStartup -InstallDirectory $installedFolder
    Assert-PhoneBoxUpdaterUnchanged
    $shared = Invoke-RestMethod "$base/api/settings"
    $sharedTile = ($shared.pages | Where-Object id -eq 'fixture').widgets | Where-Object id -eq 'phonebox-wow-deck'
    if ($sharedTile.x -ne 4 -or $sharedTile.w -ne 6 -or $sharedTile.h -ne 4) { throw 'Installer did not reserve the free grid area.' }
    $userData = Join-Path $installedFolder 'data/launchers.json'
    [IO.File]::WriteAllText($userData, '[{"name":"Fixture only","path":"C:\\Fixture\\wow.exe"}]')
    $edited = Invoke-WebRequest "$base/api/settings"
    $working = $edited.Content | ConvertFrom-Json -AsHashtable
    $placed = ($working.pages | Where-Object id -eq 'fixture').widgets | Where-Object id -eq 'phonebox-wow-deck'
    $placed.options.html += '<!-- fixture edit -->'
    $placed.w = 7
    Invoke-RestMethod -Method Put "$base/api/settings" -Headers @{ 'X-Config-Version' = [string]$edited.Headers['X-Config-Version'][0] } -ContentType 'application/json' -Body ($working | ConvertTo-Json -Depth 40) | Out-Null
    & $package -Port $Port -NoStartup -InstallDirectory $installedFolder
    Assert-PhoneBoxUpdaterUnchanged
    $check = Invoke-RestMethod "$base/api/settings"
    $retained = ($check.pages | Where-Object id -eq 'fixture').widgets | Where-Object id -eq 'phonebox-wow-deck'
    if ($retained.w -ne 7 -or !$retained.options.html.EndsWith('<!-- fixture edit -->') -or !(Test-Path -LiteralPath $userData)) {
      throw 'Installer failed to preserve layout, user HTML or local launchers.'
    }
    & $package -Port $Port -Uninstall -NoStartup -InstallDirectory $installedFolder
    Assert-PhoneBoxUpdaterUnchanged
    if (!(Test-Path -LiteralPath $userData) -or ((Invoke-RestMethod "$base/api/settings").pages.widgets.id -contains 'phonebox-wow-deck')) {
      throw 'Uninstall did not preserve user data or remove the widget.'
    }
    Write-Output 'PASS: packaged installer, shared page placement, customized HTML, and data-preserving uninstall.'
  }
  Invoke-SpellBox $install
  Invoke-SpellBox $install
  $installed = Invoke-RestMethod "$base/api/settings"
  if (@($installed.pages | Where-Object id -eq 'phonebox-wow').Count -ne 1 -or
      @($installed.shortcuts | Where-Object id -eq 'phonebox-wow-action').Count -ne 1) {
    throw 'Expected one widget page and action shortcut after reinstall.'
  }
  if (($installed.pages | Where-Object id -eq 'phonebox-wow').widgets.options.spellBoxInput -ne $false) {
    throw 'New installs must default to game input off.'
  }
  Invoke-SpellBox 'game-input on'
  $public = (Invoke-RestMethod "$base/api/config").config
  if (($public.pages | Where-Object id -eq 'phonebox-wow').widgets.options.spellBoxInput -ne $true) {
    throw 'Opt-in was not preserved in the widget options.'
  }
  if ($Native) {
    $read = Invoke-WebRequest "$base/api/settings"
    $settings = $read.Content | ConvertFrom-Json -AsHashtable
    $widget = ($settings.pages | Where-Object id -eq 'phonebox-wow').widgets[0]
    if ($widget.type -ne 'spellbox') { throw 'Expected a catalog widget.' }
    $widget.options.spellBoxIcons = $true
    $widget.options.spellBoxLaunch = $true
    $widget.options.spellBoxLaunchers = '[{"name":"Fixture","path":"C:\\Fixture\\wow.exe"}]'
    $headers = @{ 'X-Config-Version' = [string]$read.Headers['X-Config-Version'][0] }
    Invoke-RestMethod -Method Put "$base/api/settings" -Headers $headers -ContentType 'application/json' -Body ($settings | ConvertTo-Json -Depth 32) | Out-Null
    $published = (Invoke-RestMethod "$base/api/config").config
    if (($published.pages | Where-Object id -eq 'phonebox-wow').widgets.options.spellBoxLaunchers) {
      throw 'Launcher paths must stay on Windows.'
    }
  }
  function Send-MenuEdit([int] $transaction, [byte[]] $bytes, [string] $expectedError = '') {
    for ($offset = 0; $offset -lt $bytes.Length; $offset += 3) {
      $chunk = 0
      for ($i = 0; $i -lt 3; $i++) {
        $chunk = $chunk * 256
        if ($offset + $i -lt $bytes.Length) { $chunk += $bytes[$offset + $i] }
      }
      $packet = -1 - ([long]($transaction * 28 + $offset / 3) * 16777216) - $chunk
      Invoke-RestMethod -Method Post "$base/api/run/phonebox-wow-action?value=$packet" | Out-Null
      for ($try = 0; $try -lt 30; $try++) {
        $result = (Invoke-RestMethod "$base/api/push").items."phonebox-wow-edit-$transaction".data
        if ($result.packet -eq $packet) { break }
        Start-Sleep -Milliseconds 100
      }
      if ($result.packet -ne $packet -or ($result.error -and !$result.done)) { throw "SpellBox packet failed: $($result.error)" }
      Start-Sleep -Milliseconds 320
    }
    if (!$result.done -or ([string]$result.error -ne $expectedError)) { throw "Unexpected SpellBox result: $($result.error)" }
  }
  Send-MenuEdit 100 ([byte[]]@(8, 1, 0, 1, 67, 97, 109, 112))
  $prefs = Join-Path $testCompanion 'deck.local.json'
  $menu = (Get-Content -LiteralPath $prefs -Raw | ConvertFrom-Json).menus[0]
  if ($menu.name -ne 'Camp' -or $menu.parent -ne 1) { throw 'The new Adventure submenu was not saved.' }
  Send-MenuEdit 101 ([byte[]]@(7, 2, 0, $menu.id, 84, 101, 110))
  if ((Get-Content -LiteralPath $prefs -Raw | ConvertFrom-Json).menus[0].name -ne 'Ten') { throw 'The menu rename was not saved.' }
  Send-MenuEdit 102 ([byte[]]@(4, 3, 0, $menu.id))
  if ((Get-Content -LiteralPath $prefs -Raw | ConvertFrom-Json).menus.Count -ne 0) { throw 'The submenu was not deleted.' }
  Write-Output 'PASS: create, rename and delete round-trip through the official numeric shortcut.'
  Send-MenuEdit 103 ([byte[]]@(9, 5, 0, 0, 0, 0, 0, 0, 0)) 'WoW did not receive the key. Check focus and action availability.'
  Write-Output 'PASS: an invalid queued key receives an explicit rejection from the companion.'
  node (Join-Path $PSScriptRoot 'stock-panel.cjs') $Port $(if ($Native) { 'native' } else { 'stock' })
  $browserResult = $LASTEXITCODE
  Invoke-SpellBox 'game-input off'
  $blocked = Start-Process -FilePath $companionPath -ArgumentList @('run', '-1', '--port', "$Port") -WindowStyle Hidden -Wait -PassThru
  if ($blocked.ExitCode -ne 1) { throw 'The companion accepted a request with input disabled.' }
  $kept = Get-Content -LiteralPath $prefs -Raw | ConvertFrom-Json
  if (!$Native -and ($kept.textScale -ne 140 -or $kept.iconScale -ne 125)) { throw 'The widget appearance was not saved on Windows.' }
  Invoke-SpellBox 'game-icons on'
  Send-MenuEdit 104 ([byte[]]@(8, 6, 0, 0, 130, 1, 0, 125))
  $kept = Get-Content -LiteralPath $prefs -Raw | ConvertFrom-Json
  if ($kept.textScale -ne 130 -or $kept.railSide -ne 'left' -or !$kept.useGameIcons -or $kept.showLaunchers) {
    throw 'The appearance save with game input disabled did not persist.'
  }
  Write-Output 'PASS: widget preferences save locally without enabling game input.'
  Invoke-SpellBox uninstall
  Assert-PhoneBoxUpdaterUnchanged
  $uninstalled = Invoke-RestMethod "$base/api/settings"
  if ($uninstalled.pages.widgets.id -contains 'phonebox-wow-deck' -or $uninstalled.shortcuts.id -contains 'phonebox-wow-action' -or
      $uninstalled.pages.id -notcontains 'fixture') {
    throw 'Uninstall changed unrelated settings or left an owned entry.'
  }
  Write-Output 'PASS: official agent, versioned install, reinstall and uninstall.'
  Write-Output 'PASS: SpellBox preserved the official updater settings, eligibility and agent executable.'
  if ($browserResult -ne 0) { throw 'The browser smoke test failed.' }
} finally {
  if (!$running.HasExited) { Stop-Process -InputObject $running }
}
