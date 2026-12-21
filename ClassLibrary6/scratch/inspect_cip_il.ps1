$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$cip = $asm.GetType('ControllerInputPoller')
$m = $cip.GetMethod('LateUpdate', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
$bytes = $m.GetMethodBody().GetILAsByteArray()
Write-Host "LateUpdate bytes count: $($bytes.Length)"
# Check string references or member references
$m.GetMethodBody() | Format-List
