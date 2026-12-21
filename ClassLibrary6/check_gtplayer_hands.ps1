$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$field = $gt.GetField('leftHand', [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Host "Field: $($field.FieldType.FullName)"
$field.FieldType.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
$field.FieldType.GetProperties([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | ForEach-Object { "$($_.PropertyType.Name) $($_.Name)" }
