# Builds and installs by default; MSBuild calls -InstallOnly after its checks pass.
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string] $Configuration = 'Release',
    [switch] $InstallOnly,
    [string] $BuildDir = '',
    [string] $PluginsDirectory = 'C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins',
    [string] $BackupDirectory = ''
)

$ErrorActionPreference = 'Stop'

if (!$InstallOnly) {
    # The build target owns checks and installation. Do not build/copy twice.
    & dotnet build (Join-Path $PSScriptRoot 'ClassLibrary6.csproj') -c $Configuration -nologo '-p:InstallToPlugins=true' "-p:PluginsDirectory=$PluginsDirectory"
    $buildExitCode = $LASTEXITCODE
    exit $buildExitCode
}

if (!$BuildDir) { $BuildDir = Join-Path $PSScriptRoot "bin\$Configuration\net472" }
if (!$BackupDirectory) { $BackupDirectory = Join-Path $PSScriptRoot 'scratch\installed_plugin_backups' }
if (!(Test-Path -LiteralPath $PluginsDirectory -PathType Container)) {
    throw "Plugins directory does not exist: $PluginsDirectory"
}
if (@(Get-Process -Name 'Gorilla*' -ErrorAction SilentlyContinue).Count -gt 0) {
    throw 'Close Gorilla Tag before installing; this build will not replace a loaded plugin.'
}

$sources = @(
    (Join-Path $BuildDir 'vynscastingmod.dll'),
    (Join-Path $PSScriptRoot 'branch_offsets.json')
)
# Validate all inputs before changing any installed file.
foreach ($source in $sources) {
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Install source missing: $source" }
}

$targetDirs = @($PluginsDirectory)
$metaHorizonPlugins = 'C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\plugins'
if (($PluginsDirectory -ne $metaHorizonPlugins) -and (Test-Path -LiteralPath $metaHorizonPlugins -PathType Container)) {
    $targetDirs += $metaHorizonPlugins
}

foreach ($targetDir in $targetDirs) {
    foreach ($source in $sources) {
        $destination = Join-Path $targetDir ([IO.Path]::GetFileName($source))
        $sourceHash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
        if (Test-Path -LiteralPath $destination) {
            $oldHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
            if ($oldHash -eq $sourceHash) {
                Write-Host "Already installed and verified: $destination"
                continue
            }
            [void](New-Item -ItemType Directory -Path $BackupDirectory -Force)
            $backup = Join-Path $BackupDirectory ("{0}.{1}.backup" -f [IO.Path]::GetFileName($source), [Guid]::NewGuid().ToString('N'))
            Copy-Item -LiteralPath $destination -Destination $backup
            if ((Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash -ne $oldHash) {
                throw "Backup verification failed: $backup"
            }
            Write-Host "Previous file backed up: $backup"
        }
        # Stage beside the destination; only replace after the staged bytes are verified.
        $staged = Join-Path $targetDir ('.install-' + [Guid]::NewGuid().ToString('N') + '.tmp')
        try {
            Copy-Item -LiteralPath $source -Destination $staged
            if ((Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash -ne $sourceHash) {
                throw "Staged copy verification failed: $source"
            }
            if (Test-Path -LiteralPath $destination) {
                [IO.File]::Replace($staged, $destination, [NullString]::Value)
            } else {
                [IO.File]::Move($staged, $destination)
            }
            if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $sourceHash) {
                throw "Installed hash mismatch: $destination"
            }
            Write-Host "Installed and SHA-256 verified: $destination"
            Write-Host "SHA-256: $sourceHash"
        } finally {
            if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
        }
    }
}
