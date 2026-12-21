$asm = [System.Reflection.Assembly]::LoadFrom("C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll")
$vrrig = $asm.GetType("VRRig")
Write-Host "=== VRRig Methods ==="
$vrrig.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match "Update" } | ForEach-Object { $_.Name }

$gtp = $asm.GetType("GorillaLocomotion.GTPlayer")
Write-Host "=== GTPlayer Methods ==="
$gtp.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match "Update" } | ForEach-Object { $_.Name }

Write-Host "=== VRRig Hand Fields ==="
$vrrig.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match "hand|arm|target|transform" } | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
