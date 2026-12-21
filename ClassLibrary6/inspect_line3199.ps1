# inspect_line3199.ps1 — dumps the raw bytes of line 3199 of Plugin.cs
param()

$path = "auto branch/ClassLibrary6/Plugin.cs"
$c = Get-Content $path
$line = $c[3198]
Write-Host "LINE3199=[" $line "]"
$bytes = [System.Text.Encoding]::UTF8.GetBytes($line)
Write-Host "BYTES (offset : hex : char):"
for ($i = 0; $i -lt $bytes.Length; $i++) {
    $ch = if ($bytes[$i] -lt 32 -or $bytes[$i] -gt 126) { "." } else { [char]$bytes[$i] }
    Write-Host ("{0:D3} : {1:X2} : {2}" -f $i, $bytes[$i], $ch) -NoNewline
    if ($i % 8 -eq 7) { Write-Host "" }
}
Write-Host ""
Write-Host "contains 2f (literal 2f) ? " -NoNewline
Write-Host ($bytes -contains 0x32 -and $bytes -contains 0x66)
