$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$cip = $asm.GetType('ControllerInputPoller')
$m = $cip.GetMethod('LateUpdate', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
# print instructions with dnlib or reflection
try {
    $bytes = $m.GetMethodBody().GetILAsByteArray()
    Write-Host "Length: $($bytes.Length)"
} catch {
    Write-Host $_
}
