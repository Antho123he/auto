$src = (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot '..\bin\Release\net472\vynscastingmod.dll')).Hash
$dst = 'C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\vynscastingmod.dll'
if (Test-Path -LiteralPath $dst) {
    $d = (Get-FileHash -LiteralPath $dst).Hash
    Write-Host "release=$src"
    Write-Host "installed=$d"
    Write-Host "MATCH=$($src -eq $d)"
    Write-Host ("installed time=" + (Get-Item -LiteralPath $dst).LastWriteTime)
} else {
    Write-Host 'not installed'
}
