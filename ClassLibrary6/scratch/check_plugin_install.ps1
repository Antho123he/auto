$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$installer = Join-Path $project 'deploy_to_plugins.ps1'
$root = Join-Path $PSScriptRoot ('install_fixture_' + [Guid]::NewGuid().ToString('N'))
$build = Join-Path $root 'build'
$plugins = Join-Path $root 'plugins'
$backups = Join-Path $root 'backups'
[void](New-Item -ItemType Directory -Path $build, $plugins)
$dll = Join-Path $build 'vynscastingmod.dll'
[IO.File]::WriteAllText($dll, 'fixture-new-dll')
$installed = Join-Path $plugins 'vynscastingmod.dll'
$json = Join-Path $plugins 'branch_offsets.json'
[IO.File]::WriteAllText($installed, 'fixture-old-dll')
[IO.File]::WriteAllText($json, 'fixture-old-offsets')
$oldDllHash = (Get-FileHash $installed).Hash
$oldJsonHash = (Get-FileHash $json).Hash
& $installer -InstallOnly -BuildDir $build -PluginsDirectory $plugins -BackupDirectory $backups
if ((Get-FileHash $installed).Hash -ne (Get-FileHash $dll).Hash) { throw 'DLL install mismatch' }
if ((Get-FileHash $json).Hash -ne (Get-FileHash (Join-Path $project 'branch_offsets.json')).Hash) { throw 'JSON install mismatch' }
$backupFiles = @(Get-ChildItem $backups -File)
if ($backupFiles.Count -ne 2) { throw 'Both previous files must be backed up' }
$hashes = @($backupFiles | ForEach-Object { (Get-FileHash $_.FullName).Hash })
if ($hashes -notcontains $oldDllHash -or $hashes -notcontains $oldJsonHash) { throw 'Backup bytes changed' }
& $installer -InstallOnly -BuildDir $build -PluginsDirectory $plugins -BackupDirectory $backups
if (@(Get-ChildItem $backups -File).Count -ne 2) { throw 'Unchanged build made redundant backups' }
# Missing input must fail before changing installed bytes.
Remove-Item -LiteralPath $dll
$failed = $false
try { & $installer -InstallOnly -BuildDir $build -PluginsDirectory $plugins -BackupDirectory $backups } catch { $failed = $true }
if (!$failed -or [IO.File]::ReadAllText($installed) -ne 'fixture-new-dll') { throw 'Missing-source safety failure' }
[IO.File]::WriteAllText($dll, 'fixture-newer-dll')
$beforeHash = (Get-FileHash $installed).Hash
# Mock process discovery inside this test only; do not start/stop a real game.
function Get-Process { param($Name, $ErrorAction) [pscustomobject]@{ ProcessName = 'GorillaTest' } }
try {
    $failed = $false
    try { & $installer -InstallOnly -BuildDir $build -PluginsDirectory $plugins -BackupDirectory $backups } catch { $failed = $true }
    if (!$failed -or (Get-FileHash $installed).Hash -ne $beforeHash) { throw 'Running-game guard failed' }
} finally { Remove-Item Function:\Get-Process }
$emptyPlugins = Join-Path $root 'empty_plugins'
[void](New-Item -ItemType Directory -Path $emptyPlugins)
& $installer -InstallOnly -BuildDir $build -PluginsDirectory $emptyPlugins -BackupDirectory $backups
if ((Get-FileHash (Join-Path $emptyPlugins 'vynscastingmod.dll')).Hash -ne (Get-FileHash $dll).Hash) { throw 'Fresh installation failed' }
Write-Host 'Installer checks passed: replacement, first install, DLL/JSON backups, hashes, idempotency, missing input, running-game refusal.'
Write-Host "Fixtures retained at $root"
