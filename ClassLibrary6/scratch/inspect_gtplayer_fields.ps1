$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
Write-Host "=== GTPlayer Fields ==="
foreach ($f in $gt.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance")) {
    if ($f.Name -match 'Hand|Arm|Controller|Follower|left|right') {
        Write-Host "$($f.FieldType.Name) $($f.Name)"
    }
}
Write-Host "=== GTPlayer Properties ==="
foreach ($p in $gt.GetProperties([System.Reflection.BindingFlags]"Public,NonPublic,Instance")) {
    if ($p.Name -match 'Hand|Arm|Controller|Follower|left|right') {
        Write-Host "$($p.PropertyType.Name) $($p.Name)"
    }
}
