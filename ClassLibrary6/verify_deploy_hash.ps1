$ErrorActionPreference = 'Stop'
$build = Join-Path $PSScriptRoot 'bin\Release\net472\vynscastingmod.dll'
$expected = (Get-FileHash $build -Algorithm SHA256).Hash
$targets = @(
    'C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\vynscastingmod.dll',
    'C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\plugins\vynscastingmod.dll'
)
$failed = 0
foreach ($target in $targets) {
    if (!(Test-Path $target)) {
        Write-Output "MISSING: $target"
        $failed++
        continue
    }
    $actual = (Get-FileHash $target -Algorithm SHA256).Hash
    $stamp = (Get-Item $target).LastWriteTime
    if ($actual -eq $expected) {
        Write-Output "MATCH: $target ($stamp)"
    } else {
        Write-Output "MISMATCH: $target ($stamp)"
        $failed++
    }
}
Write-Output "build sha256: $expected"
if ($failed -gt 0) { exit 1 }
