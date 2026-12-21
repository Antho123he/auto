$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$m = $gt.GetMethod('PositionWithOffset', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
Write-Host "PositionWithOffset IL:"
$bytes = $m.GetMethodBody().GetILAsByteArray()
Write-Host ([System.BitConverter]::ToString($bytes))

$hs = $gt.GetNestedType('HandState', [System.Reflection.BindingFlags]'Public,NonPublic')
$m2 = $hs.GetMethod('GetCurrentHandPosition', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
Write-Host "GetCurrentHandPosition IL:"
$bytes2 = $m2.GetMethodBody().GetILAsByteArray()
Write-Host ([System.BitConverter]::ToString($bytes2))
