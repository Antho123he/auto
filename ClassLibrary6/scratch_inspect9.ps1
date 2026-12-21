$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$m = $gt.GetMethod('stuckHandsCheckLateUpdate', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
if ($m) {
    Write-Host "stuckHandsCheckLateUpdate found"
    $body = $m.GetMethodBody()
    Write-Host "Local vars: $($body.LocalVariables.Count)"
}
$m2 = $gt.GetMethod('PositionWithOffset', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
if ($m2) {
    Write-Host "PositionWithOffset found: $($m2.ToString())"
}
