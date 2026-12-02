#Requires -Version 7.4
param(
    [Parameter(Mandatory)] [string] $Sdk,
    [Parameter(Mandatory)] [string] $JavaHome,
    [Parameter(Mandatory)] [string] $KeyStore,
    [string] $KeyAlias = 'spellbox-launcher'
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if (!$env:SPELLBOX_APK_SIGNING_PASSWORD) { throw 'Set SPELLBOX_APK_SIGNING_PASSWORD for the launcher signing key.' }

$root = Split-Path -Parent $PSScriptRoot
$buildTools = Join-Path $Sdk 'build-tools/35.0.0'
$platform = Join-Path $Sdk 'platforms/android-35/android.jar'
$key = (Resolve-Path -LiteralPath $KeyStore).Path
$env:JAVA_HOME = (Resolve-Path -LiteralPath $JavaHome).Path
$output = Join-Path $root 'dist/android-launcher'
$work = Join-Path $output ([Guid]::NewGuid().ToString('N'))
$resources = Join-Path $work 'res/drawable-nodpi'
$classes = Join-Path $work 'classes'
New-Item -ItemType Directory -Path $resources, $classes -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'docs/media/spellbox-icon.png') -Destination (Join-Path $resources 'spellbox_logo.png')

$compiled = Join-Path $work 'compiled.zip'
$unsigned = Join-Path $work 'unsigned.apk'
$aligned = Join-Path $work 'aligned.apk'
$apk = Join-Path $output 'SpellBox-Android-Launcher-1.0.0.apk'

& "$buildTools/aapt2.exe" compile --dir (Join-Path $work 'res') -o $compiled
& "$buildTools/aapt2.exe" link -I $platform --manifest (Join-Path $PSScriptRoot 'AndroidManifest.xml') -o $unsigned $compiled
& "$env:JAVA_HOME/bin/javac.exe" --release 8 -classpath $platform -d $classes (Join-Path $PSScriptRoot 'LauncherActivity.java')
& "$buildTools/d8.bat" --min-api 22 --lib $platform --output $work (Join-Path $classes 'io/github/otosanx/spellbox/launcher/LauncherActivity.class')
$zip = [IO.Compression.ZipFile]::Open($unsigned, 'Update')
try {
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $work 'classes.dex'), 'classes.dex')
} finally {
    $zip.Dispose()
}
& "$buildTools/zipalign.exe" -f 4 $unsigned $aligned
& "$buildTools/apksigner.bat" sign --ks $key --ks-key-alias $KeyAlias --ks-pass 'env:SPELLBOX_APK_SIGNING_PASSWORD' --out $apk $aligned
& "$buildTools/apksigner.bat" verify --verbose $apk
Get-FileHash -LiteralPath $apk
