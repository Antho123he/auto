$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaTagger')
Write-Host "GorillaTagger transforms:"
$gt.GetFields([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | Where-Object { $_.FieldType.Name -eq 'Transform' } | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
$cip = $asm.GetType('ControllerInputPoller')
Write-Host "`nControllerInputPoller fields:"
$cip.GetFields([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
