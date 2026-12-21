$data = Get-Content 'C:\Users\awilk\Downloads\drive-download-20260830T201136Z-1-001\branch_offsets.json' | ConvertFrom-Json
$near = @()
foreach ($item in $data) {
    if ($item.position.x -gt -90 -and $item.position.x -lt -30 -and $item.position.z -gt -85 -and $item.position.z -lt -35) {
        $near += $item
    }
}
Write-Output "Near gazebo: $($near.Count)"
$small = @()
foreach ($item in $near) {
    $small += @{n=$item.name; x=[math]::Round($item.position.x,1); y=[math]::Round($item.position.y,1); z=[math]::Round($item.position.z,1)}
}
$small | ConvertTo-Json -Compress | Set-Content 'C:\Users\awilk\RiderProjects\ClassLibrary6\AnimationStudio\wwwroot\grapple_near.json'
Write-Output "saved"
