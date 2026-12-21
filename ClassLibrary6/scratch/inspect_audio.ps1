$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$vr = $asm.GetType('VRRig')
$m = $vr.GetMethod('PlayHandTapLocal', [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Host "Method: $($m.Name)"
$body = $m.GetMethodBody()
Write-Host "Local vars: $($body.LocalVariables.Count)"
Write-Host "IL byte length: $($body.GetILAsByteArray().Length)"
