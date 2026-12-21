$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$props = $gt.GetProperties([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | ForEach-Object { "$($_.PropertyType.Name) $($_.Name)" }
Write-Host "Properties: $props"
