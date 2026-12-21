$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$m = $gt.GetMethod('LateUpdate', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
$body = $m.GetMethodBody()
Write-Host "LateUpdate IL size: $($body.GetILAsByteArray().Length)"
# Let's inspect local variables or instructions
$instructions = $body.GetILAsByteArray()
Write-Host "First 30 bytes: $([BitConverter]::ToString($instructions, 0, [Math]::Min(30, $instructions.Length)))"
