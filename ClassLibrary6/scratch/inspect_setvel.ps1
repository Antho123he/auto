$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$method = $gt.GetMethod('SetPlayerVelocity', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
Write-Host "Method: $method"
$body = $method.GetMethodBody()
Write-Host "IL length: $($body.GetILAsByteArray().Length)"
