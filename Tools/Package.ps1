# Build a fresh Windows ZIP. This script never pushes or publishes anything.
param([string]$Godot = $env:GODOT_PATH)
$ErrorActionPreference = 'Stop'
if (!$Godot) { throw 'Set GODOT_PATH to the Godot .NET console executable.' }
$Godot = (Resolve-Path -LiteralPath $Godot).Path
Set-Location (Split-Path -Parent $PSScriptRoot)
$version = [regex]::Match((Get-Content project.godot -Raw), '(?m)^config/version="(\d+\.\d+\.\d+)"').Groups[1].Value
if (!$version -or !(Select-String -Path CHANGELOG.md -SimpleMatch "## $version ")) { throw 'Set config/version and add a CHANGELOG entry first.' }
$dir = Join-Path (Get-Location) "Builds/v$version"
$stage = Join-Path $dir 'Windows'
$zip = Join-Path $dir 'SpaceFleetRTS-Windows-x64.zip'
if ((Test-Path $stage) -or (Test-Path $zip)) { throw "Output already exists in $dir. Use a new version or move the previous attempt." }
New-Item -ItemType Directory -Path $stage | Out-Null
# Wait for GUI executables too. A console wrapper may keep the output pipe open.
function Invoke-GodotExportStep([string[]]$Arguments) {
    $process = Start-Process -FilePath $Godot -WindowStyle Hidden -PassThru -Wait -ArgumentList $Arguments
    if ($process.ExitCode -ne 0) { throw "Godot exited with code $($process.ExitCode)." }
}
Invoke-GodotExportStep @('--headless','--path','.','--editor','--export-release','"Windows Desktop"',('"'+$stage+'/SpaceFleetRTS.exe"'))
$data = Join-Path $stage 'data_SpaceFleetRTS_windows_x86_64'
foreach ($file in @('SpaceFleetRTS.dll','GodotSharp.dll','coreclr.dll')) {
    if (!(Test-Path -LiteralPath "$data/$file")) { throw "Missing $file" }
}
Copy-Item Tools/Windows-Readme.txt "$stage/START_HERE.txt"
Copy-Item Tools/Playit-Readme.txt "$stage/PLAYIT.txt"
Copy-Item Tools/Start-Server.cmd $stage
Copy-Item LICENSE.md,LICENSE.ru.md $stage
Set-Content "$stage/VERSION.txt" $version -Encoding ASCII
Invoke-GodotExportStep @('--headless','--path','.','--script','Tools/EngineNotices.gd','--',('"'+$stage+'/GODOT-NOTICES.txt"'))
if ((Get-Item "$stage/GODOT-NOTICES.txt").Length -lt 10000) { throw 'Missing engine notices.' }
$runtime = (Get-Content "$data/SpaceFleetRTS.runtimeconfig.json" -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks |
    Where-Object name -eq 'Microsoft.NETCore.App'
if (!$runtime.version) { throw 'Expected a self-contained .NET runtime.' }
$nuget = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$HOME/.nuget/packages" }
$package = "$nuget/microsoft.netcore.app.runtime.win-x64/$($runtime.version)"
Copy-Item "$package/LICENSE.TXT" "$stage/DOTNET-LICENSE.txt"
Copy-Item "$package/THIRD-PARTY-NOTICES.TXT" "$stage/DOTNET-NOTICES.txt"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip)
Get-FileHash -LiteralPath $zip -Algorithm SHA256
