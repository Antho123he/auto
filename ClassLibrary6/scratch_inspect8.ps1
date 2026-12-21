$asmPath = "C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($asmPath)
$gtPlayer = $asm.GetType("GorillaLocomotion.GTPlayer")
Write-Host "=== GTPlayer Properties with controller ==="
$gtPlayer.GetProperties() | Where-Object { $_.Name -match "controller|hand" } | ForEach-Object { "$($_.PropertyType.Name) $($_.Name)" }
Write-Host "=== GTPlayer Fields with controller ==="
$gtPlayer.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match "controller|hand" } | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
Write-Host "=== HandState Fields ==="
$hs = $gtPlayer.GetNestedType("HandState", [System.Reflection.BindingFlags]"Public,NonPublic")
$hs.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
