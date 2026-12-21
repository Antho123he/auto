$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$vr = $asm.GetType('VRRig')
Write-Host "=== VRRig Fields ==="
$vr.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match 'tag|infect|lava|skin|mat|color|offline|main' } | ForEach-Object { 
    "$($_.Name) : $($_.FieldType.Name)"
}
Write-Host "=== VRRig Properties ==="
$vr.GetProperties([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match 'tag|infect|lava|skin|mat|color|offline|main' } | ForEach-Object { 
    "$($_.Name) : $($_.PropertyType.Name)"
}
