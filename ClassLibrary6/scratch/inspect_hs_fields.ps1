$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$hs = $gt.GetNestedType('HandState', [System.Reflection.BindingFlags]'Public,NonPublic')
Write-Host "HandState fields:"
$hs.GetFields([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
