$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
Write-Host "=== Stuck Fields ==="
$gt.GetFields([System.Reflection.BindingFlags]'NonPublic,Public,Instance') | Where-Object { $_.Name -like '*stuck*' -or $_.Name -like '*Stuck*' } | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
Write-Host "=== Climbing Fields ==="
$gt.GetFields([System.Reflection.BindingFlags]'NonPublic,Public,Instance') | Where-Object { $_.Name -like '*climb*' -or $_.Name -like '*Climb*' -or $_.Name -like '*Wall*' } | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
