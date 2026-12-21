$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
Write-Host "=== GTPlayer Fields ==="
$gt.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -like '*Hand*' -or $_.Name -like '*Arm*' -or $_.Name -like '*Controller*' } | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
Write-Host "=== GTPlayer Methods ==="
$gt.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -like '*Hand*' -or $_.Name -like '*Position*' -or $_.Name -like '*Move*' } | ForEach-Object { "$($_.ReturnType.Name) $($_.Name)($([string]::Join(', ', ($_.GetParameters() | ForEach-Object { $_.ParameterType.Name })))" }
