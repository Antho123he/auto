$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$cip = $asm.GetType('ControllerInputPoller')
$fL = $cip.GetField('leftControllerPosition')
$fR = $cip.GetField('rightControllerPosition')
Write-Host "Fields found: $($fL.Name), $($fR.Name)"
