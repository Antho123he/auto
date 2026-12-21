$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$m = $gt.GetMethod('PositionWithOffset', [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Host "Parameters:"
foreach ($p in $m.GetParameters()) {
    Write-Host "  $($p.ParameterType.Name) $($p.Name)"
}
$body = $m.GetMethodBody()
Write-Host "IL Length: $($body.GetILAsByteArray().Length)"
