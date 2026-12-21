$data = Get-Content 'C:\Users\awilk\Downloads\drive-download-20260830T201136Z-1-001\branch_offsets.json' | ConvertFrom-Json
$compact = @()
foreach($item in $data) {
    $compact += @{n=$item.name; x=[math]::Round($item.position.x,1); y=[math]::Round($item.position.y,1); z=[math]::Round($item.position.z,1)}
}
$json = $compact | ConvertTo-Json -Compress
[System.IO.File]::WriteAllText('C:\Users\awilk\RiderProjects\ClassLibrary6\AnimationStudio\wwwroot\grapple_embedded.json', $json)
Write-Output "Wrote $($compact.Count) points, $($json.Length) bytes"
