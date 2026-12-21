$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$m = $gt.GetMethod('LateUpdate', [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
$body = $m.GetMethodBody()
Write-Host "LateUpdate IL byte length: $($body.GetILAsByteArray().Length)"
Write-Host "Local variables:"
foreach ($l in $body.LocalVariables) {
    Write-Host "  $($l.LocalIndex): $($l.LocalType.FullName)"
}
