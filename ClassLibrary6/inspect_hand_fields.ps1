$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$f = $gt.GetField('rightHand', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
Write-Host "rightHand field type: $($f.FieldType.FullName)"
$f2 = $gt.GetField('leftHand', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
Write-Host "leftHand field type: $($f2.FieldType.FullName)"
